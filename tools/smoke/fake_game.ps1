#requires -Version 7
# 게임 창 흉내. 앱은 게임 창을 클래스 이름으로만 찾으므로, 같은 클래스의 창에 측량 좌표·항해 일수·나침반을 그려 둔다.
# scenes.ps1 의 ship 장면에서 쓴다. 활성화하지 않고 다른 창들 뒤에 띄우며, 부모 프로세스(-ParentId)가 끝나면 함께 끝난다.
param([Parameter(Mandatory)][int]$ParentId, [string]$Point = "15000,3600")
$ErrorActionPreference = "Stop"
Add-Type -TypeDefinition @'
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
public static class FakeGame {
	const string CLASS = "Greate Voyages Online Game MainFrame";
	const int W = 400, H = 400;
	// gvo_capture_base.cs 의 인식 표와 같은 모양(열 우선, 4열 x 9행)
	static readonly string[] DIGIT = {
		"011111110100000001100000001011111110", "000000000010000000111111111000000000", "011000011100001101100010001011100001",
		"011000110100010001100010001011101110", "000001100000110100011000100111111111", "111110110100100001100100001100011110",
		"011111110100010001100010001011001110", "100000000100000111100111000111000000", "011101110100010001100010001011101110",
		"011100110100010001100010001011111110" };
	const string DAY5 = "101011101001000110";		// 항해 일수 5 (3열 x 6행, 2픽셀 간격)
	delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)] struct WC { public uint style; public Proc proc; public int a, b; public IntPtr inst, icon, cursor, back; public string menu, cls; }
	[StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
	[StructLayout(LayoutKind.Sequential)] struct PS { public IntPtr dc; public int erase, l, t, r, b, x, y; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] z; }
	[StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
	[DllImport("user32.dll", CharSet = CharSet.Ansi)] static extern ushort RegisterClassA(ref WC c);
	[DllImport("user32.dll", CharSet = CharSet.Ansi)] static extern IntPtr CreateWindowExA(uint ex, string c, string t, uint s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr l);
	[DllImport("user32.dll", CharSet = CharSet.Ansi)] public static extern IntPtr FindWindowA(string c, string t);
	[DllImport("user32.dll")] static extern IntPtr DefWindowProcA(IntPtr h, uint m, IntPtr w, IntPtr l);
	[DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint f);
	[DllImport("user32.dll")] static extern bool UpdateWindow(IntPtr h);
	[DllImport("user32.dll")] static extern int GetMessageA(out MSG m, IntPtr h, uint a, uint b);
	[DllImport("user32.dll")] static extern IntPtr DispatchMessageA(ref MSG m);
	[DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, IntPtr p);
	[DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr h, out PS p);
	[DllImport("user32.dll")] static extern bool EndPaint(IntPtr h, ref PS p);
	[DllImport("user32.dll")] static extern bool SetProcessDPIAware();
	[DllImport("gdi32.dll")] static extern uint SetPixel(IntPtr dc, int x, int y, uint c);
	[DllImport("gdi32.dll")] static extern IntPtr CreateSolidBrush(uint c);
	[DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
	[DllImport("user32.dll")] static extern int FillRect(IntPtr dc, ref RECT r, IntPtr b);
	static Proc keep; static string point; static int parent;
	static void Fill(IntPtr dc, int x, int y, int w, int h, uint c) { RECT r = new RECT { L = x, T = y, R = x + w, B = y + h }; IntPtr b = CreateSolidBrush(c); FillRect(dc, ref r, b); DeleteObject(b); }
	static void Paint(IntPtr dc) {
		Fill(dc, 0, 0, W, H, 0x503010);
		Fill(dc, W - 72, H - 272, 60, 11, 0); Fill(dc, 14, 19, 21, 11, 0); Fill(dc, W - 152, H - 108, 113, 107, 0x302010);
		for (int i = 0; i < point.Length; i++) {
			if (point[i] < '0' || point[i] > '9') continue;		// 숫자가 아니면 빈칸. 앱은 구분자로 본다
			string d = DIGIT[point[i] - '0'];
			for (int k = 0; k < 36; k++) if (d[k] == '1') SetPixel(dc, W - 72 + i * 6 + 1 + k / 9, H - 272 + k % 9, 0xFFFFFF);
		}
		for (int k = 0; k < 18; k++) if (DAY5[k] == '1') SetPixel(dc, 14 + 8 + k / 6 * 2, 19 + k % 6 * 2, 0xFFFFFF);
		// 나침반: 오른쪽 위에 노란 화살표
		Fill(dc, W - 152 + 78, H - 108 + 10, 24, 26, 0x00E0FF);
	}
	static IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l) {
		if (m == 0x0F) { PS p; Paint(BeginPaint(h, out p)); EndPaint(h, ref p); return IntPtr.Zero; }
		if (m == 0x113) { try { Process.GetProcessById(parent); } catch (ArgumentException) { Environment.Exit(0); } return IntPtr.Zero; }
		return DefWindowProcA(h, m, w, l);
	}
	public static void Run(string pt, int pid) {
		SetProcessDPIAware(); point = pt; parent = pid; keep = WndProc;
		if (FindWindowA(CLASS, null) != IntPtr.Zero) throw new Exception("게임 창이 이미 있습니다");
		WC c = new WC { proc = keep, cls = CLASS }; if (RegisterClassA(ref c) == 0) throw new Exception("RegisterClass 실패");
		// 테두리 없는 도구 창(작업 표시줄에 나오지 않음). 화면 밖으로 나간 부분은 GetDC 로 읽히지 않으므로
		// 주 화면 안에 두되 다른 창들 맨 뒤로 보낸다. 가려지는 것은 상관없다(DWM 이 창마다 그림을 보관한다)
		IntPtr h = CreateWindowExA(0x08000080, CLASS, "fake game", 0x80000000, 0, 0, W, H, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
		if (h == IntPtr.Zero) throw new Exception("CreateWindow 실패");
		SetWindowPos(h, (IntPtr)1, 0, 0, 0, 0, 0x53); UpdateWindow(h);		// NOSIZE | NOMOVE | NOACTIVATE | SHOWWINDOW
		SetTimer(h, (IntPtr)1, 500, IntPtr.Zero);		// 부모가 끝났는지 확인한다
		MSG m; while (GetMessageA(out m, IntPtr.Zero, 0, 0) > 0) DispatchMessageA(ref m);
	}
}
'@
[FakeGame]::Run($Point, $ParentId)
