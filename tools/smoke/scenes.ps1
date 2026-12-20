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
	lisbon_ships = @{ x = 15784; y = 3205; scale = 1.0;  city = "리스본"; click = @(109, 839) }
	seam         = @{ x = 0;     y = 2900; scale = 2.0;  city = "" }
	gameinfo     = @{ x = 13000; y = 3700; scale = 1.0;  city = ""; info = @("침몰선", "보물지도") }
	zoomout      = @{ x = 8192;  y = 4096; scale = 0.25; city = "" }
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
[DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
public struct RECT { public int L, T, R, B; }
'@
[Smoke.Native]::SetProcessDPIAware() | Out-Null

$App = (Resolve-Path $App).Path
$exe = Join-Path $App "gvtrademap_cs_.exe"
$ini = Join-Path $App "gvtrademap_cs.ini"
$perf = Join-Path $App "temp\smoke_perf.txt"
$visible = Join-Path $App "temp\game_info_visible.txt"
if (-not (Test-Path $exe)) { throw "앱이 없습니다: $exe" }
if ((Test-Path $ini) -and -not (Select-String -Path $ini -Pattern '^\[smoke\]' -Quiet)) {
	throw "검증용이 아닌 설정이 있어 중단합니다: $ini (build_run.py 로 새 폴더에 빌드해 쓰세요)"
}
if (Get-Process gvtrademap_cs_, gvtrademap_cs -ErrorAction SilentlyContinue) { throw "교역MAP 이 실행 중입니다. 종료한 뒤 다시 실행하세요." }
$dpi = [Smoke.Native]::GetDpiForSystem()
if ($dpi -ne $BASE_DPI) { throw "화면 배율이 $($dpi / 0.96)% 입니다. 기준 화면은 $($BASE_DPI / 0.96)% 에서 찍었습니다." }
New-Item -ItemType Directory -Force $Out | Out-Null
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

# 세 번 이어서 같은 화면이 나오면 그 화면을 쓴다. $not 과 같은 화면은 아직 바뀌지 않은 것으로 본다
function Get-StableShot($p, $h, $name, $not = "") {
	$s = @{ last = ""; same = 0 }
	return Wait-Until $p "$name 화면이 멈추지 않음(또는 바뀌지 않음)" {
		$shot = Get-Shot $h
		if ($shot.hash -eq $s.last) { $s.same++ } else { $s.same = 0; $s.last = $shot.hash }
		if ($s.same -ge 2 -and $shot.hash -ne $not) { $shot }
	}
}

function Read-Perf { if (Test-Path $perf) { @(Get-Content $perf -ErrorAction SilentlyContinue) } else { @() } }

$names = @($SCENES.Keys | Where-Object { $Only.Count -eq 0 -or $Only -contains $_ })
if ($names.Count -eq 0) { throw "장면이 없습니다. 쓸 수 있는 이름: $($SCENES.Keys -join ', ')" }
foreach ($name in $names) {
	$s = $SCENES[$name]
	# 화면 중심이 (x, y) 가 되는 지도 오프셋. 클라이언트는 창보다 조금 작지만 장면마다 같으면 된다
	$ox = - ($s.x / $UNITS_PER_PIXEL - $WIN_W / 2 / $s.scale)
	$oy = - ($s.y / $UNITS_PER_PIXEL - $WIN_H / 2 / $s.scale)
	$inv = [Globalization.CultureInfo]::InvariantCulture
	$text = @(
		"[smoke]", "scene=$name",
		"[window]", "pos_x=10", "pos_y=10", "size_x=$WIN_W", "size_y=$WIN_H",
		"[find_window]", "visible=False", "[sea_routes_window]", "visible=False",
		"[dialog]", "server=Helene", "map_index_new=0", "connect_network=False", "hook_mouse=False",
		"enable_analize_log_chat=False", "is_share_routes=False", "connect_web_icon=False", "window_top_most=False",
		"[icon]", "center_myship=False", "save_searoutes=False",
		"[map]", "select_info=$($s.city)",
		"map_pos_x=$($ox.ToString($inv))", "map_pos_y=$($oy.ToString($inv))", "map_scale=$($s.scale.ToString($inv))"
	)
	[IO.File]::WriteAllLines($ini, $text, [Text.Encoding]::Unicode)
	[IO.File]::WriteAllLines($visible, [string[]]@($s.info | Where-Object { $_ }), [Text.UTF8Encoding]::new($true))
	if (Test-Path $perf) { Remove-Item $perf }

	$p = Start-Process $exe -WorkingDirectory $App -PassThru -ArgumentList "--perf-log", "temp\smoke_perf.txt", "--fixed-time", "2026-01-01T12:00:00", "--ignore-mouse"
	try {
		Wait-Until $p "$name 로딩" { (Read-Perf) -contains "ready" } | Out-Null
		$p.Refresh(); $h = $p.MainWindowHandle
		$shot = Get-StableShot $p $h $name
		if ($s.click) {
			$l = [IntPtr](($s.click[1] -shl 16) -bor $s.click[0])
			[Smoke.Native]::PostMessage($h, 0x201, [IntPtr]1, $l) | Out-Null
			[Smoke.Native]::PostMessage($h, 0x202, [IntPtr]0, $l) | Out-Null
			$shot = Get-StableShot $p $h "$name 클릭 뒤" $shot.hash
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
	}
}
