/*-------------------------------------------------------------------------

 선 그리기
 D3DX 의 Line 을 감싼다. 앱에서는 device.line 으로 쓴다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Drawing;
using Microsoft.DirectX.Direct3D;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class d3d_line : IDisposable
	{
		private Line	m_line;

		public float Width{			get{	return m_line.Width;		}	set{	m_line.Width		= value;	}}
		public bool Antialias{		get{	return m_line.Antialias;	}	set{	m_line.Antialias	= value;	}}
		public int Pattern{			get{	return m_line.Pattern;		}	set{	m_line.Pattern		= value;	}}
		public float PatternScale{	get{	return m_line.PatternScale;	}	set{	m_line.PatternScale	= value;	}}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		internal d3d_line(Device device)
		{
			m_line	= new Line(device);
		}

		public void Begin()	{	m_line.Begin();	}
		public void End()	{	m_line.End();	}

		/*-------------------------------------------------------------------------
		 이어진 선을 그린다
		---------------------------------------------------------------------------*/
		public void Draw(Vector2[] points, Color color)
		{
			Draw(points, color.ToArgb());
		}
		public void Draw(Vector2[] points, int color)
		{
			Microsoft.DirectX.Vector2[]	list	= new Microsoft.DirectX.Vector2[points.Length];
			for(int i=0; i<points.Length; i++){
				list[i]	= new Microsoft.DirectX.Vector2(points[i].X, points[i].Y);
			}
			m_line.Draw(list, color);
		}

		public void Dispose()
		{
			if(m_line != null)	m_line.Dispose();
			m_line	= null;
		}
	}
}
