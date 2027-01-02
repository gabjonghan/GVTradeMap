/*-------------------------------------------------------------------------

 소수 좌표와 깊이를 지정하는 문자열 그리기
 좌표는 정수로 잘라 쓴다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System.Drawing;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class d3d_textured_font
	{
		private gv_font		m_font;

		internal d3d_textured_font(gv_font font)
		{
			m_font	= font;
		}

		/*-------------------------------------------------------------------------
		 문자열을 그릴 때의 크기를 얻는다
		---------------------------------------------------------------------------*/
		public Rectangle MeasureText(string str, Color color)
		{
			return m_font.MeasureText(str);
		}

		/*-------------------------------------------------------------------------
		 문자열 그리기
		 DrawTextR 은 x 에서 끝나고, DrawTextC 는 x 가 한가운데이다
		---------------------------------------------------------------------------*/
		public void DrawText(string str, Vector3 pos, Color color)
		{
			m_font.DrawText(str, (int)pos.X, (int)pos.Y, pos.Z, color);
		}
		public void DrawTextR(string str, Vector3 pos, Color color)
		{
			pos.X	-= m_font.MeasureText(str).Right;
			DrawText(str, pos, color);
		}
		public void DrawTextC(string str, Vector3 pos, Color color)
		{
			pos.X	-= m_font.MeasureText(str).Right / 2f;
			DrawText(str, pos, color);
		}
	}
}
