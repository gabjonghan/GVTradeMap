#requires -Version 7
# 같은 장면을 찍어 그리기 계층을 바꾸기 전후를 비교한다.
#   pwsh tools/smoke/scenes.ps1 -App <build_run.py 출력 폴더> -Out <저장 폴더> [-Only world,seam] [-NoPerf]
# 지도 위치·배율·선택 도시는 ini 로 정하므로 장면마다 앱을 새로 띄운다.
# 실제 마우스·키보드 입력은 쓰지 않는다. 앱 창에 메시지를 보내고 PrintWindow 로 찍는다.
# 앱이 이미 떠 있으면 중단한다(단일 실행 앱이라 겹쳐 띄울 수 없고, 남의 앱을 끄지 않기 위해).
param(
	[Parameter(Mandatory)][string]$App,
	[Parameter(Mandatory)][string]$Out,
	[string[]]$Only = @(),
	[switch]$NoPerf
)
$ErrorActionPreference = "Stop"

# 장면: 화면 중심의 게임 좌표, 배율, 선택 도시, 켤 게임 자료 분류, 찍기 전에 누를 클라이언트 좌표(144 DPI 기준)
$SCENES = [ordered]@{
	world        = @{ x = 2048;  y = 3000; scale = 1.0;  city = "" }
	lisbon_trade = @{ x = 15784; y = 3205; scale = 1.0;  city = "리스본" }
	lisbon_ships = @{ x = 15784; y = 3205; scale = 1.0;  city = "리스본"; click = @(100, 792) }
	lisbon_people = @{ x = 15784; y = 3205; scale = 1.0;  city = "리스본"; click = @(165, 792) }   # 도시 창의 "사람" 쪽(스킬·우대 보고·레시피·사람 목록 칩)
	seam         = @{ x = 0;     y = 2900; scale = 2.0;  city = "" }
	gameinfo     = @{ x = 13000; y = 3700; scale = 1.0;  city = ""; info = @("침몰선", "보물지도") }
	routes       = @{ x = 14600; y = 3600; scale = 1.0;  city = ""; routes = $true }
	screenshot   = @{ x = 14600; y = 3600; scale = 1.0;  city = ""; routes = $true; key = 0x78; file = $true }   # 항로 스크린샷(F9 에 할당해 누른다). 저장된 파일을 쓴다
	mixed        = @{ x = 15784; y = 3205; scale = 1.5;  city = ""; mixed = $true }                # 이름을 지도 그림에 합성하는 설정
	resize       = @{ x = 15784; y = 3205; scale = 1.5;  city = ""; resize = @(1300, 800) }        # 창 크기를 바꿔 그리기 장치를 다시 만든 뒤
	ship         = @{ x = 15000; y = 3600; scale = 1.0;  city = ""; ship = $true }                # 가짜 게임 창을 캡처해 배 위치와 각도선을 그린다
	spot         = @{ x = 15784; y = 3205; scale = 1.0;  city = "리스본"; click = @(22, 58); dim = $true }     # 시설(주점)을 누르면 주점이 있는 도시를 밝힌다(국기는 2026-12-25 부터 장소 표시를 하지 않는다)
	shipspot     = @{ x = 15000; y = 3600; scale = 1.0;  city = "리스본"; click = @(22, 58); dim = $true; ship = $true; bright = @(702, 516, 762, 556) }   # 장소를 강조해도 배는 어두워지지 않는다
	zoomin       = @{ x = 15784; y = 3205; scale = 5.0;  city = "" }                                # 확대 한계
	city_icon    = @{ x = 16330; y = 2560; scale = 4.0;  city = ""; click = @(856, 407) }            # 도시가 모인 곳에서 아이콘을 누른다. 로테르담이 선택돼야 한다(암스테르담이 가리던 자리)
	city_name    = @{ x = 16330; y = 2560; scale = 4.0;  city = ""; click = @(860, 358) }            # 이름을 누른다. 헤르데르가 선택돼야 한다
	zoomout      = @{ x = 8192;  y = 4096; scale = 0.3;  city = "" }
}
$WIN_W = 1500; $WIN_H = 950
$BASE_DPI = 144                  # 기준 화면을 찍은 배율(150%). 글자 크기와 창 배치가 달라져 다른 배율과는 비교할 수 없다
$UNITS_PER_PIXEL = 4.0      # 게임 좌표 16384 / 지도 이미지 4096
$TIMEOUT = 90

Add-Type -AssemblyName System.Drawing
Add-Type -Namespace Smoke -Name Native -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
[DllImport("user32.dll")] public static extern uint GetDpiForSystem();
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
[DllImport("user32.dll", CharSet = CharSet.Ansi)] public static extern IntPtr FindWindowA(string c, string t);
[DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
[DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
[DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
public struct RECT { public int L, T, R, B; }
public delegate bool EnumProc(IntPtr h, IntPtr l);
[DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc f, IntPtr l);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
// 그 프로세스의 보이는 창 가운데 클라이언트 너비가 min 이상인 첫 창
public static IntPtr FindProcessWindow(uint pid, int min) {
	IntPtr found = IntPtr.Zero;
	EnumWindows(delegate(IntPtr h, IntPtr l) {
		uint id; GetWindowThreadProcessId(h, out id);
		RECT r;
		if (id == pid && IsWindowVisible(h) && GetClientRect(h, out r) && r.R >= min) { found = h; return false; }
		return true;
	}, IntPtr.Zero);
	return found;
}
'@
[Smoke.Native]::SetProcessDPIAware() | Out-Null

$App = (Resolve-Path $App).Path
$exe = Join-Path $App "gvtrademap_cs.exe"
$ini = Join-Path $App "gvtrademap_cs.ini"
$perf = Join-Path $App "temp\smoke_perf.txt"
$route = Join-Path $App "temp\searoute.txt"
$area = Join-Path $App "temp\seaarea.txt"
$mark = Join-Path $App "map\mapmark.txt"
$visible = Join-Path $App "temp\game_info_visible.txt"
if (-not (Test-Path $exe)) { throw "앱이 없습니다: $exe" }
if ((Test-Path $ini) -and -not (Select-String -Path $ini -Pattern '^\[smoke\]' -Quiet)) {
	throw "검증용이 아닌 설정이 있어 중단합니다: $ini (build_run.py 로 새 폴더에 빌드해 쓰세요)"
}
if (Get-Process gvtrademap_cs_, gvtrademap_cs -ErrorAction SilentlyContinue) { throw "교역Navi 가 실행 중입니다. 종료한 뒤 다시 실행하세요." }
$GAME_CLASS = "Greate Voyages Online Game MainFrame"
if ([Smoke.Native]::FindWindowA($GAME_CLASS, [NullString]::Value) -ne [IntPtr]::Zero) { throw "게임이 실행 중입니다. 앱이 게임 화면을 읽으므로 종료한 뒤 다시 실행하세요." }
$dpi = [Smoke.Native]::GetDpiForSystem()
if ($dpi -ne $BASE_DPI) { throw "화면 배율이 $($dpi / 0.96)% 입니다. 기준 화면은 $($BASE_DPI / 0.96)% 에서 찍었습니다." }
New-Item -ItemType Directory -Force $Out, (Split-Path $perf) | Out-Null
$Out = (Resolve-Path $Out).Path

function Get-Client($h) {
	$r = New-Object Smoke.Native+RECT
	[Smoke.Native]::GetClientRect($h, [ref]$r) | Out-Null
	return $r
}

function Get-Shot($h) {
	$r = Get-Client $h
	if ($r.R -le 0 -or $r.B -le 0) { throw "창 크기가 0 입니다" }
	$b = New-Object System.Drawing.Bitmap $r.R, $r.B, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
	$g = [System.Drawing.Graphics]::FromImage($b); $dc = $g.GetHdc()
	$ok = [Smoke.Native]::PrintWindow($h, $dc, 3)      # PW_CLIENTONLY | PW_RENDERFULLCONTENT
	$g.ReleaseHdc($dc); $g.Dispose()
	if (-not $ok) { throw "PrintWindow 실패" }
	$ms = New-Object System.IO.MemoryStream
	$b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $b.Dispose()
	$bytes = $ms.ToArray()
	return @{ bytes = $bytes; hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) }
}

# 조건이 참이 될 때까지 기다린다. 앱이 먼저 끝나면 바로 실패한다
function Wait-Until($p, $what, $cond) {
	$sw = [Diagnostics.Stopwatch]::StartNew()
	while ($sw.Elapsed.TotalSeconds -lt $TIMEOUT) {
		if ($p.HasExited) { throw "앱이 종료되었습니다(코드 $($p.ExitCode)): $what" }
		$v = & $cond
		if ($v) { return $v }
		Start-Sleep -Milliseconds 100
	}
	throw "시간 초과: $what"
}

# 여섯 번(캡처 간격 0.5초보다 길게) 이어서 같은 화면이 나오면 그 화면을 쓴다. $not 과 같은 화면은 아직 바뀌지 않은 것으로 본다
function Get-StableShot($p, $h, $name, $not = "", $check = $null) {
	$s = @{ last = ""; same = 0 }
	return Wait-Until $p "$name 화면이 멈추지 않음(또는 바뀌지 않음)" {
		$shot = Get-Shot $h
		if ($shot.hash -eq $s.last) { $s.same++ } else { $s.same = 0; $s.last = $shot.hash }
		if ($s.same -ge 5 -and $shot.hash -ne $not -and (-not $check -or (& $check $shot.bytes))) { $shot }
	}
}

# 항로 장면의 자료: 색이 다른 항로 세 개와 날짜·재해, 위험·무법 해역, 메모 아이콘
function Write-RouteData {
	$l = [Collections.Generic.List[string]]::new()
	foreach ($k in 0..2) {
		$l.Add("start routes"); $l.Add("draw,1"); $l.Add("date,2026/01/0$($k + 1) 12:00:00")
		foreach ($i in 0..3) { $l.Add("popup,$(3500 + $i * 90),$(780 + $k * 60 + $i * 10),$(5 + $i * 5),$k") }
		$l.Add("accidents,$(3560 + $k * 80),$(850 + $k * 60),7,$(101 + $k * 3)")
		foreach ($i in 0..60) { $l.Add("routes,$(3450 + $i * 7),$(760 + $k * 60 + [int](25 * [Math]::Sin($i / 5))),$k") }
	}
	[IO.File]::WriteAllLines($route, $l, [Text.UTF8Encoding]::new($false))
	[IO.File]::WriteAllLines($area, [string[]]@("카리브해,1", "남대서양,2", "아프리카 서해안,1"), [Text.UTF8Encoding]::new($false))
	[IO.File]::WriteAllLines($mark, [string[]](0..11 | ForEach-Object { "$(3480 + $_ * 35)`t$(1010 + ($_ % 3) * 25)`t$_`t메모 $_" }), [Text.UTF8Encoding]::new($false))
}

# 지도 쪽(오른쪽 위 1/4 을 뺀 화면 가운데)의 평균 밝기
function Get-Brightness($bytes) {
	$b = [System.Drawing.Bitmap]::FromStream([IO.MemoryStream]::new($bytes)); $t = 0.0; $n = 0
	for ($y = 200; $y -lt 800; $y += 15) { for ($x = 500; $x -lt 1400; $x += 15) { $t += $b.GetPixel($x, $y).GetBrightness(); $n++ } }
	$b.Dispose(); return $t / $n
}

# 앱이 가짜 게임 창의 나침반(노란 사각형)을 읽었는지 본다. 창이 다 그려지기 전의 캡처로 찍지 않기 위해
function Test-Captured($bytes) {
	$b = [System.Drawing.Bitmap]::FromStream([IO.MemoryStream]::new($bytes)); $c = $b.GetPixel(1432, 118); $b.Dispose()
	return $c.R -gt 240 -and $c.G -gt 200 -and $c.B -lt 60
}

# 범위(왼쪽, 위, 오른쪽, 아래) 안에 흰색이 있는지
function Test-White($bytes, $r) {
	$b = [System.Drawing.Bitmap]::FromStream([IO.MemoryStream]::new($bytes)); $found = $false
	for ($y = $r[1]; $y -lt $r[3]; $y++) { for ($x = $r[0]; $x -lt $r[2]; $x++) { $c = $b.GetPixel($x, $y); if ($c.R -gt 240 -and $c.G -gt 240 -and $c.B -gt 240) { $found = $true } } }
	$b.Dispose(); return $found
}

function Read-Perf { if (Test-Path $perf) { @(Get-Content $perf -ErrorAction SilentlyContinue) } else { @() } }

$Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ })      # pwsh -File 은 a,b 를 한 문자열로 넘긴다
$names = @($SCENES.Keys | Where-Object { $Only.Count -eq 0 -or $Only -contains $_ })
if ($names.Count -eq 0) { throw "장면이 없습니다. 쓸 수 있는 이름: $($SCENES.Keys -join ', ')" }
foreach ($name in $names) {
	$s = $SCENES[$name]
	# 화면 중심이 (x, y) 가 되는 지도 오프셋. 클라이언트는 창보다 조금 작지만 장면마다 같으면 된다
	$ox = - ($s.x / $UNITS_PER_PIXEL - $WIN_W / 2 / $s.scale)
	$oy = - ($s.y / $UNITS_PER_PIXEL - $WIN_H / 2 / $s.scale)
	$inv = [Globalization.CultureInfo]::InvariantCulture
	# 이 앱의 ini 는 참·거짓을 0/1 로 읽는다. True/False 로 쓰면 기본값이 된다
	$text = @(
		"[smoke]", "scene=$name",
		"[window]", "pos_x=10", "pos_y=10", "size_x=$WIN_W", "size_y=$WIN_H",
		"[find_window]", "visible=0", "[sea_routes_window]", "visible=0",
		"[dialog]", "server=Helene", "map_index_new=0", "connect_network=0", "is_shown_first_guide=1", "hook_mouse=0",
		"enable_analize_log_chat=0", "is_share_routes=0", "connect_web_icon=0", "window_top_most=0",
		"windows_vista_aero=0", "capture_interval=0", "draw_capture_info=$([int][bool]$s.ship)",
		"ss_format=1", "is_mixed_info_names=$([int][bool]$s.mixed)",
		"tude_interval=$(if ($s.routes) { 2 } else { 3 })",
		"[icon]", "center_myship=0", "save_searoutes=$([int][bool]$s.ship)", "draw_sea_routes=1", "draw_popup_day_interval=1", "draw_accident=1", "draw_icons=1",
		# 지도별 표시는 처음이면 모두 끈 것이 기본값이다. 풀 수 없는 값을 적어 두면 기본값을 넣지 않고 지금 설정대로 그린다
		"[map_view]", "map0=keep", "map1=keep", "map2=keep", "map3=keep",
		"[key_assign]", "setting_window_button_10=120",
		"[map]", "select_info=$($s.city)",
		"map_pos_x=$($ox.ToString($inv))", "map_pos_y=$($oy.ToString($inv))", "map_scale=$($s.scale.ToString($inv))"
	)
	[IO.File]::WriteAllLines($ini, $text, [Text.Encoding]::Unicode)
	[IO.File]::WriteAllLines($visible, [string[]]@($s.info | Where-Object { $_ }), [Text.UTF8Encoding]::new($true))
	foreach ($f in $perf, $route, $area, $mark) { if (Test-Path $f) { Remove-Item $f } }
	if ($s.routes) { Write-RouteData }
	if ($s.file) { Remove-Item (Join-Path $App "SS\searoute*") }

	$p = Start-Process $exe -WorkingDirectory $App -PassThru -ArgumentList "--perf-log", "temp\smoke_perf.txt", "--fixed-time", "2026-01-01T12:00:00", "--ignore-mouse"
	$game = $null
	try {
		Wait-Until $p "$name 로딩" { (Read-Perf) -contains "ready" } | Out-Null
		# MainWindowHandle 은 다른 작은 창(도움말 풍선 등)을 가리킬 때가 있다(마우스가 창 위에 있으면 계속 그렇다).
		# 프로세스의 창 가운데 지도 창 크기인 것을 찾는다
		$h = Wait-Until $p "$name main window" { $w = [Smoke.Native]::FindProcessWindow([uint32]$p.Id, 600); if ($w -ne [IntPtr]::Zero) { $w } }
		$shot = Get-StableShot $p $h $name
		if ($s.click -or $s.key) {
			# 클릭은 그 자리에 창이 보여야 처리된다. 활성화하지 않고 맨 위에 올린다
			[Smoke.Native]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x13) | Out-Null
			if ($s.key) {
				# 단축키. 메시지로 보내므로 맨 앞 창이 아니어도 된다
				[Smoke.Native]::PostMessage($h, 0x100, [IntPtr]$s.key, [IntPtr]1) | Out-Null
			} else {
				$l = [IntPtr](($s.click[1] -shl 16) -bor $s.click[0])
				[Smoke.Native]::PostMessage($h, 0x201, [IntPtr]1, $l) | Out-Null
				[Smoke.Native]::PostMessage($h, 0x202, [IntPtr]0, $l) | Out-Null
			}
			if ($s.file) {
				# 저장 뒤 알림 창이 떠 있는 동안 파일만 가져간다. 알림을 닫으면 탐색기가 열리므로 닫지 않고 앱을 끝낸다
				$png = Wait-Until $p "$name 파일 저장" { if ([Smoke.Native]::IsWindowEnabled($h)) { $null } else { Get-ChildItem (Join-Path $App "SS") -Filter "searoute*.png" } }
				Copy-Item $png.FullName (Join-Path $Out "$name.png") -Force
				"$name ok"; continue
			}
			$before = $shot
			$shot = Get-StableShot $p $h "$name 클릭 뒤" $before.hash
			if ($s.dim -and (Get-Brightness $shot.bytes) -gt 0.7 * (Get-Brightness $before.bytes)) { throw "$name : 지도가 어두워지지 않았습니다" }
		}
		if ($s.resize) {
			[Smoke.Native]::SetWindowPos($h, [IntPtr]::Zero, 0, 0, $s.resize[0], $s.resize[1], 0x16) | Out-Null
			$shot = Get-StableShot $p $h "$name 크기 변경 뒤" $shot.hash
		}
		if ($s.ship) {
			$game = Start-Process pwsh -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile", "-File", "`"$PSScriptRoot\fake_game.ps1`"", "-ParentId", $PID
			Wait-Until $p "가짜 게임 창" { if ($game.HasExited) { throw "fake_game.ps1 이 끝났습니다(코드 $($game.ExitCode))" }; [Smoke.Native]::FindWindowA($GAME_CLASS, [NullString]::Value) -ne [IntPtr]::Zero } | Out-Null
			$shot = Get-StableShot $p $h "$name 캡처 뒤" $shot.hash { param($b) Test-Captured $b }
			if ($s.bright -and -not (Test-White $shot.bytes $s.bright)) { throw "$name : 배가 어두워졌습니다" }
		}
		[IO.File]::WriteAllBytes((Join-Path $Out "$name.png"), $shot.bytes)
		"$name ok"
		if ($name -eq "zoomout" -and -not $NoPerf) {
			# 화면을 찍는 동안의 측정값은 버리고, 그 뒤에 나온 세 값의 가운데 값을 쓴다
			$n = @(Read-Perf | Where-Object { $_ -like "frame_ms*" }).Count + 1
			$v = Wait-Until $p "프레임 시간" { $a = @(Read-Perf | Where-Object { $_ -like "frame_ms*" }); if ($a.Count -ge $n + 3) { , @($a[$n..($n + 2)]) } }
			$med = ($v | ForEach-Object { [double]::Parse($_.Split(" ")[1], $inv) } | Sort-Object)[1]
			"frame_ms $($med.ToString('F3', $inv))" | Tee-Object (Join-Path $Out "perf.txt")
		}
	} finally {
		# 이 스크립트가 띄운 앱만 끝낸다
		if (-not $p.HasExited) { $p.Kill(); $p.WaitForExit() }
		if ($game -and -not $game.HasExited) { $game.Kill(); $game.WaitForExit() }
	}
}
