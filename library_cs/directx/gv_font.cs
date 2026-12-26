/*-------------------------------------------------------------------------

 글꼴
 GDI 로 문자열의 농도를 그려 두고, 그 그림에 색을 입혀 그린다
 글꼴에 없는 글자는 Windows 가 다른 글꼴로 이어 준다
 같은 문자열은 만들어 둔 그림을 다시 쓴다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using SkiaSharp;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class gv_font : IDisposable
	{
		private const int	CACHE_MAX	= 1024;		// 이보다 많이 모이면 프레임을 시작할 때 비운다
		private const int	PAD			= 2;		// 기울거나 튀어나온 획이 잘리지 않게 두는 여백

		private d3d_device						m_device;
		private IntPtr							m_hdc;
		private IntPtr							m_hfont;
		private Dictionary<string, Rectangle>	m_rects;
		private Dictionary<string, SKImage>		m_images;
		private Dictionary<string, SKImage>		m_outlines;		// 테두리용. 키는 두께와 문자열

		/*-------------------------------------------------------------------------
		 height 는 픽셀 높이. 아주 굵은 글꼴로 만든다
		---------------------------------------------------------------------------*/
		internal gv_font(d3d_device device, string face_name, int height)
			: this(device, face_name, height, true)
		{
		}
		internal gv_font(d3d_device device, string face_name, int height, bool is_bold)
		{
			gv_gdi.LOGFONT	font	= new gv_gdi.LOGFONT();
			font.lfFaceName			= face_name;
			font.lfHeight			= height;
			font.lfWeight			= is_bold? 800: 400;
			font.lfCharSet			= 129;		// HANGEUL_CHARSET
			initialize(device, font);
		}
		internal gv_font(d3d_device device, System.Drawing.Font font)
		{
			gv_gdi.LOGFONT	logfont	= new gv_gdi.LOGFONT();
			font.ToLogFont(logfont);
			initialize(device, logfont);
		}

		private void initialize(d3d_device device, gv_gdi.LOGFONT font)
		{
			font.lfQuality	= gv_gdi.ANTIALIASED_QUALITY;

			m_device	= device;
			m_rects		= new Dictionary<string, Rectangle>();
			m_images	= new Dictionary<string, SKImage>();
			m_outlines	= new Dictionary<string, SKImage>();
			m_hdc		= gv_gdi.CreateCompatibleDC(IntPtr.Zero);
			m_hfont		= gv_gdi.CreateFontIndirect(font);
			gv_gdi.SelectObject(m_hdc, m_hfont);
			gv_gdi.SetTextColor(m_hdc, 0xffffff);
			gv_gdi.SetBkMode(m_hdc, 1);			// 배경은 칠하지 않는다
		}

		/*-------------------------------------------------------------------------
		 그릴 때의 크기를 얻는다
		---------------------------------------------------------------------------*/
		public Rectangle MeasureText(string str)
		{
			if(String.IsNullOrEmpty(str))	return new Rectangle();

			Rectangle	rect;
			if(m_rects.TryGetValue(str, out rect))	return rect;

			gv_gdi.RECT	r	= new gv_gdi.RECT();
			gv_gdi.DrawText(m_hdc, str, str.Length, ref r, gv_gdi.DT_CALCRECT | gv_gdi.DT_NOPREFIX);
			rect			= Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
			m_rects[str]	= rect;
			return rect;
		}

		/*-------------------------------------------------------------------------
		 문자열 그리기
		---------------------------------------------------------------------------*/
		public void DrawText(string str, int x, int y, Color color)
		{
			DrawText(str, x, y, 0, color);
		}
		public void DrawText(string str, int x, int y, float z, Color color)
		{
			SKImage	image	= get_image(str);
			if(image != null)	m_device.draw_mask(image, x - PAD, y - PAD, z, color);
		}

		/*-------------------------------------------------------------------------
		 문자열의 테두리 그리기
		 글자를 width 픽셀만큼 부풀려 그린다. 그 위에 DrawText() 로 글자를 그릴 것
		---------------------------------------------------------------------------*/
		public void DrawTextOutline(string str, int x, int y, int width, Color color)
		{
			SKImage	image	= get_outline_image(str, width);
			if(image != null)	m_device.draw_mask(image, x - PAD - width, y - PAD - width, 0, color);
		}

		/*-------------------------------------------------------------------------
		 문자열의 농도만 가진 그림을 얻는다
		 그릴 것이 없으면 null
		---------------------------------------------------------------------------*/
		private SKImage get_image(string str)
		{
			SKImage		image;
			if(String.IsNullOrEmpty(str))				return null;
			if(m_images.TryGetValue(str, out image))	return image;

			int		width, height;
			byte[]	alpha	= render_alpha(str, out width, out height);
			if(alpha == null)	return null;

			image			= to_image(alpha, width, height);
			m_images[str]	= image;
			return image;
		}

		/*-------------------------------------------------------------------------
		 문자열을 사방으로 width 픽셀만큼 부풀린 그림을 얻는다
		 그림은 문자열의 그림보다 사방으로 width 픽셀씩 크다
		---------------------------------------------------------------------------*/
		private SKImage get_outline_image(string str, int width)
		{
			string		key		= width.ToString() + "\n" + str;
			SKImage		image;
			if(m_outlines.TryGetValue(key, out image))	return image;

			int		w, h;
			byte[]	alpha	= render_alpha(str, out w, out h);
			if(alpha == null)	return null;
			if(!m_images.ContainsKey(str))	m_images[str]	= to_image(alpha, w, h);

			// 가로, 세로의 순서로 둘레에서 가장 진한 값을 고른다
			int		ow		= w + width * 2;
			int		oh		= h + width * 2;
			byte[]	tmp		= new byte[ow * h];
			for(int y=0; y<h; y++){
				for(int x=0; x<ow; x++){
					int		from	= Math.Max(0, x - width * 2);
					int		to		= Math.Min(w - 1, x);
					byte	max		= 0;
					for(int i=from; i<=to; i++){
						byte	a	= alpha[y * w + i];
						if(a > max)	max	= a;
					}
					tmp[y * ow + x]	= max;
				}
			}
			byte[]	dst		= new byte[ow * oh];
			for(int y=0; y<oh; y++){
				int		from	= Math.Max(0, y - width * 2);
				int		to		= Math.Min(h - 1, y);
				for(int x=0; x<ow; x++){
					byte	max		= 0;
					for(int i=from; i<=to; i++){
						byte	a	= tmp[i * ow + x];
						if(a > max)	max	= a;
					}
					dst[y * ow + x]	= max;
				}
			}

			image			= to_image(dst, ow, oh);
			m_outlines[key]	= image;
			return image;
		}

		/*-------------------------------------------------------------------------
		 문자열을 그려 농도를 얻는다
		 그릴 것이 없으면 null
		---------------------------------------------------------------------------*/
		private byte[] render_alpha(string str, out int width, out int height)
		{
			width	= 0;
			height	= 0;
			Rectangle	rect	= MeasureText(str);
			if((rect.Right <= 0) || (rect.Bottom <= 0))	return null;

			width	= rect.Right + PAD * 2;
			height	= rect.Bottom + PAD * 2;
			gv_gdi.BITMAPINFO	info	= new gv_gdi.BITMAPINFO(width, height);
			IntPtr				bits;
			IntPtr				bitmap	= gv_gdi.CreateDIBSection(m_hdc, ref info, 0, out bits, IntPtr.Zero, 0);
			if(bitmap == IntPtr.Zero)	return null;

			IntPtr				old		= gv_gdi.SelectObject(m_hdc, bitmap);
			gv_gdi.RECT			r		= new gv_gdi.RECT();
			r.left		= PAD;
			r.top		= PAD;
			r.right		= width;
			r.bottom	= height;
			gv_gdi.DrawText(m_hdc, str, str.Length, ref r, gv_gdi.DT_NOCLIP | gv_gdi.DT_NOPREFIX);
			gv_gdi.GdiFlush();

			// 검은 바탕에 흰 글자이므로 한 색의 밝기가 농도이다
			int[]	pixels	= new int[width * height];
			Marshal.Copy(bits, pixels, 0, pixels.Length);
			byte[]	alpha	= new byte[pixels.Length];
			for(int i=0; i<pixels.Length; i++)	alpha[i]	= (byte)(pixels[i] >> 8);
			gv_gdi.SelectObject(m_hdc, old);
			gv_gdi.DeleteObject(bitmap);
			return alpha;
		}

		static private SKImage to_image(byte[] alpha, int width, int height)
		{
			using(SKData data = SKData.CreateCopy(alpha)){
				return SKImage.FromPixels(new SKImageInfo(width, height, SKColorType.Alpha8, SKAlphaType.Premul), data, width);
			}
		}

		/*-------------------------------------------------------------------------
		 만들어 둔 그림이 너무 많으면 비운다
		 그리기를 기다리는 문자열이 없을 때 호출할 것
		---------------------------------------------------------------------------*/
		internal void Trim()
		{
			if(m_rects.Count > CACHE_MAX)	clear();
		}
		private void clear()
		{
			foreach(SKImage i in m_images.Values)	i.Dispose();
			foreach(SKImage i in m_outlines.Values)	i.Dispose();
			m_images.Clear();
			m_outlines.Clear();
			m_rects.Clear();
		}

		public void Dispose()
		{
			if(m_hdc == IntPtr.Zero)	return;
			clear();
			gv_gdi.DeleteDC(m_hdc);
			gv_gdi.DeleteObject(m_hfont);
			m_hdc		= IntPtr.Zero;
			m_hfont		= IntPtr.Zero;
		}
	}
}
