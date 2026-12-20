/*-------------------------------------------------------------------------

 글꼴
 텍스쳐에 이름을 그려 둘 때처럼 글꼴을 직접 고를 때 쓴다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Drawing;
using Microsoft.DirectX.Direct3D;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class gv_font : IDisposable
	{
		private Microsoft.DirectX.Direct3D.Font		m_font;

		/*-------------------------------------------------------------------------
		 height 는 픽셀 높이. 아주 굵은 글꼴로 만든다
		---------------------------------------------------------------------------*/
		internal gv_font(Device device, string face_name, int height)
		{
			FontDescription	desc	= new FontDescription();
			desc.FaceName			= face_name;
			desc.CharSet			= CharacterSet.Hangul;
			desc.Height				= height;
			desc.PitchAndFamily		= PitchAndFamily.DefaultPitch;
			desc.Quality			= FontQuality.Proof;
			desc.OutputPrecision	= Precision.Default;
			desc.Weight				= FontWeight.ExtraBold;
			m_font					= new Microsoft.DirectX.Direct3D.Font(device, desc);
		}

		public Rectangle MeasureText(string str)
		{
			return m_font.MeasureString(null, str, DrawTextFormat.Left, Color.White);
		}
		public void DrawText(string str, int x, int y, Color color)
		{
			m_font.DrawText(null, str, x, y, color);
		}

		public void Dispose()
		{
			if(m_font != null)	m_font.Dispose();
			m_font	= null;
		}
	}
}
