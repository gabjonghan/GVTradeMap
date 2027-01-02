/*-------------------------------------------------------------------------

 텍스쳐
 d3d_device 의 CreateTexture() 계열로 만든다. 안의 SkiaSharp 비트맵은 앱에서 직접 만지지 않는다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------
	 픽셀 포맷
	---------------------------------------------------------------------------*/
	public enum gv_pixel_format
	{
		r5g6b5,			// 16비트, 불투명
		a1r5g5b5,		// 16비트, 최상위 비트가 0 이면 투명
	}

	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class gv_texture : IDisposable
	{
		private SKBitmap	m_bitmap;
		private SKImage		m_image;		// m_bitmap 의 픽셀을 그대로 가리킨다
		private int[]		m_source;		// 덧그린 내용을 지우고 되돌릴 원본. 없으면 null

		public Vector2 size{			get;	private set;	}
		internal SKImage image{			get{	return m_image;		}}
		internal SKBitmap bitmap{		get{	return m_bitmap;	}}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		internal gv_texture(SKBitmap bitmap)
		{
			m_bitmap	= bitmap;
			using(SKPixmap pixels = bitmap.PeekPixels()){
				m_image	= SKImage.FromPixels(pixels);
			}
			size		= new Vector2(bitmap.Width, bitmap.Height);
		}

		/*-------------------------------------------------------------------------
		 빈 텍스쳐
		---------------------------------------------------------------------------*/
		internal gv_texture(int width, int height, bool has_alpha)
			: this(new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, has_alpha? SKAlphaType.Premul: SKAlphaType.Opaque)))
		{
			m_bitmap.Erase(has_alpha? SKColors.Transparent: SKColors.Black);
		}

		/*-------------------------------------------------------------------------
		 픽셀을 지정해서 만든다
		 pixels 는 투명도를 곱해 둔 0xAARRGGBB
		 keep_source 면 Restore() 로 되돌릴 수 있게 pixels 를 가지고 있는다
		---------------------------------------------------------------------------*/
		internal gv_texture(int[] pixels, int width, int height, bool has_alpha, bool keep_source)
			: this(width, height, has_alpha)
		{
			Marshal.Copy(pixels, 0, m_bitmap.GetPixels(), width * height);
			if(keep_source)	m_source	= pixels;
		}

		/*-------------------------------------------------------------------------
		 그림 파일(png 등)을 읽는다
		---------------------------------------------------------------------------*/
		static internal gv_texture Load(Stream stream)
		{
			using(SKBitmap src = SKBitmap.Decode(stream)){
				if(src == null)	throw new InvalidDataException();
				return new gv_texture(src.Copy(SKColorType.Bgra8888));
			}
		}

		/*-------------------------------------------------------------------------
		 덧그린 내용을 지우고 만들 때의 그림으로 되돌린다
		 원본이 없으면 아무것도 하지 않는다
		---------------------------------------------------------------------------*/
		public void Restore()
		{
			if(m_source != null)	Marshal.Copy(m_source, 0, m_bitmap.GetPixels(), m_source.Length);
		}

		public void Dispose()
		{
			if(m_bitmap == null)	return;
			m_image.Dispose();
			m_bitmap.Dispose();
			m_image		= null;
			m_bitmap	= null;
			m_source	= null;
		}
	}
}
