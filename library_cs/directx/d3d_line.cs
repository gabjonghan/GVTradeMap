/*-------------------------------------------------------------------------

 굵기가 있는 선 그리기
 앱에서는 device.line 으로 쓴다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System.Drawing;
using SkiaSharp;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class d3d_line
	{
		private d3d_device	m_device;

		public float Width{			get;	set;	}
		public bool Antialias{		get;	set;	}
		public float[] Dash{		get;	set;	}		// 점선이면 선과 틈의 길이(픽셀). 실선이면 null

		internal d3d_line(d3d_device device)
		{
			m_device	= device;
			Width		= 1;
		}

		/*-------------------------------------------------------------------------
		 이어진 선을 그린다
		---------------------------------------------------------------------------*/
		public void Draw(Vector2[] points, Color color)
		{
			Draw(points, color.ToArgb());
		}
		public void Draw(Vector2[] points, int color)
		{
			if(points.Length < 2)	return;

			// 정수 좌표는 픽셀의 한가운데를 가리킨다
			using(SKPathBuilder builder = new SKPathBuilder()){
				builder.MoveTo(points[0].X + 0.5f, points[0].Y + 0.5f);
				for(int i=1; i<points.Length; i++){
					builder.LineTo(points[i].X + 0.5f, points[i].Y + 0.5f);
				}
				m_device.draw_path(builder.Detach(), Width, Antialias, color, Dash);
			}
		}
	}
}
