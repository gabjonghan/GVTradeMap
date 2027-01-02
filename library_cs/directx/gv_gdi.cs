/*-------------------------------------------------------------------------

 글자를 그림으로 바꾸고 완성된 화면을 창으로 옮기는 데 쓰는 GDI 함수

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Runtime.InteropServices;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	static internal class gv_gdi
	{
		public const byte	ANTIALIASED_QUALITY	= 4;
		public const uint	DT_NOCLIP			= 0x100;
		public const uint	DT_CALCRECT			= 0x400;
		public const uint	DT_NOPREFIX			= 0x800;
		public const uint	DCX_CACHE			= 0x2;
		public const uint	DCX_CLIPCHILDREN	= 0x8;
		public const uint	DCX_CLIPSIBLINGS	= 0x10;

		[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
		public class LOGFONT
		{
			public int		lfHeight;
			public int		lfWidth;
			public int		lfEscapement;
			public int		lfOrientation;
			public int		lfWeight;
			public byte		lfItalic;
			public byte		lfUnderline;
			public byte		lfStrikeOut;
			public byte		lfCharSet;
			public byte		lfOutPrecision;
			public byte		lfClipPrecision;
			public byte		lfQuality;
			public byte		lfPitchAndFamily;
			[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
			public string	lfFaceName;
		}

		[StructLayout(LayoutKind.Sequential)]
		public struct RECT
		{
			public int		left, top, right, bottom;
		}

		// 32비트, 위에서 아래로 저장되는 그림의 BITMAPINFOHEADER
		[StructLayout(LayoutKind.Sequential)]
		public struct BITMAPINFO
		{
			public int		biSize;
			public int		biWidth;
			public int		biHeight;
			public short	biPlanes;
			public short	biBitCount;
			public int		biCompression;
			public int		biSizeImage;
			public int		biXPelsPerMeter;
			public int		biYPelsPerMeter;
			public int		biClrUsed;
			public int		biClrImportant;

			public BITMAPINFO(int width, int height)
			{
				this		= new BITMAPINFO();
				biSize		= Marshal.SizeOf(typeof(BITMAPINFO));
				biWidth		= width;
				biHeight	= -height;
				biPlanes	= 1;
				biBitCount	= 32;
			}
		}

		[DllImport("gdi32.dll")]	public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
		[DllImport("gdi32.dll")]	public static extern bool DeleteDC(IntPtr hdc);
		[DllImport("gdi32.dll")]	public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
		[DllImport("gdi32.dll")]	public static extern bool DeleteObject(IntPtr obj);
		[DllImport("gdi32.dll")]	public static extern bool GdiFlush();
		[DllImport("gdi32.dll")]	public static extern int SetTextColor(IntPtr hdc, int color);
		[DllImport("gdi32.dll")]	public static extern int SetBkMode(IntPtr hdc, int mode);
		[DllImport("gdi32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateFontIndirectW")]
		public static extern IntPtr CreateFontIndirect([In] LOGFONT font);
		[DllImport("gdi32.dll")]
		public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO info, uint usage, out IntPtr bits, IntPtr section, uint offset);
		[DllImport("gdi32.dll")]
		public static extern int SetDIBitsToDevice(IntPtr hdc, int x, int y, uint width, uint height, int src_x, int src_y,
													uint start_scan, uint scan_lines, IntPtr bits, ref BITMAPINFO info, uint usage);
		[DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "DrawTextW")]
		public static extern int DrawText(IntPtr hdc, string str, int length, ref RECT rect, uint format);
		[DllImport("user32.dll")]	public static extern IntPtr GetDCEx(IntPtr hwnd, IntPtr clip, uint flags);
		[DllImport("user32.dll")]	public static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
	}
}
