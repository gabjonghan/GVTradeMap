/*-------------------------------------------------------------------------

 윤곽선(벡터)
 점을 이은 선을 부드러운 곡선으로 만들어 두고 채우거나 테두리를 그린다
 지도의 땅처럼 어느 배율에서도 또렷해야 하는 것에 쓴다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using SkiaSharp;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class gv_path : IDisposable
	{
		private SKPath	m_path;

		internal SKPath path{		get{	return m_path;	}}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public gv_path()
		{
			m_path			= new SKPath();
			m_path.FillType	= SKPathFillType.EvenOdd;		// 구멍(호수)은 안쪽 선으로 뚫린다
		}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public void Dispose()
		{
			if(m_path != null)	m_path.Dispose();
			m_path	= null;
		}

		/*-------------------------------------------------------------------------
		 닫힌 선을 곧은 변으로 넣는다(모서리를 둥글리지 않는다)
		---------------------------------------------------------------------------*/
		public void AddPolygon(float[] xy, float offset_x)
		{
			int	n	= xy.Length / 2;
			if(n < 3)	return;
			m_path.MoveTo(xy[0] + offset_x, xy[1]);
			for(int i=1; i<n; i++)	m_path.LineTo(xy[i * 2] + offset_x, xy[i * 2 + 1]);
			m_path.Close();
		}

		/*-------------------------------------------------------------------------
		 닫힌 선을 넣는다. xy 는 x, y 가 번갈아 든 배열
		 점과 점의 가운데를 지나고 점을 조절점으로 하는 2차 곡선으로 잇는다(모서리가 둥글어진다)
		---------------------------------------------------------------------------*/
		public void AddClosed(float[] xy, float offset_x)
		{
			int	n	= xy.Length / 2;
			if(n < 3)	return;

			float	lx	= xy[(n - 1) * 2] + offset_x, ly	= xy[(n - 1) * 2 + 1];
			float	fx	= xy[0] + offset_x, fy	= xy[1];
			m_path.MoveTo((lx + fx) * 0.5f, (ly + fy) * 0.5f);
			for(int i=0; i<n; i++){
				float	x	= xy[i * 2] + offset_x, y	= xy[i * 2 + 1];
				int		j	= (i + 1) % n;
				float	nx	= xy[j * 2] + offset_x, ny	= xy[j * 2 + 1];
				m_path.QuadTo(x, y, (x + nx) * 0.5f, (y + ny) * 0.5f);
			}
			m_path.Close();
		}

		/*-------------------------------------------------------------------------
		 닫힌 선의 한 토막을 넣는다(start 번째 점부터 count 개). AddClosed() 와 같은 곡선의 일부다
		 긴 선의 테두리를 화면에 걸친 토막만 그리려고 쓴다
		---------------------------------------------------------------------------*/
		public void AddClosedSpan(float[] xy, int start, int count)
		{
			int	n	= xy.Length / 2;
			if(n < 3)	return;

			int		p	= (start + n - 1) % n;
			int		s	= start % n;
			m_path.MoveTo((xy[p * 2] + xy[s * 2]) * 0.5f, (xy[p * 2 + 1] + xy[s * 2 + 1]) * 0.5f);
			for(int k=0; k<count; k++){
				int		i	= (start + k) % n;
				int		j	= (i + 1) % n;
				float	x	= xy[i * 2], y	= xy[i * 2 + 1];
				m_path.QuadTo(x, y, (x + xy[j * 2]) * 0.5f, (y + xy[j * 2 + 1]) * 0.5f);
			}
		}

		/*-------------------------------------------------------------------------
		 열린 선을 넣는다. 처음과 끝 점은 그대로 지난다
		 close_y 를 주면 양 끝에서 그 높이까지 곧게 이어 닫는다(채우는 용도. 테두리에는 NaN)
		---------------------------------------------------------------------------*/
		public void AddOpen(float[] xy, float offset_x, float close_y)
		{
			int	n	= xy.Length / 2;
			if(n < 2)	return;

			m_path.MoveTo(xy[0] + offset_x, xy[1]);
			for(int i=1; i<n-1; i++){
				float	x	= xy[i * 2] + offset_x, y	= xy[i * 2 + 1];
				float	nx	= xy[i * 2 + 2] + offset_x, ny	= xy[i * 2 + 3];
				if(i == n - 2)	m_path.QuadTo(x, y, nx, ny);
				else			m_path.QuadTo(x, y, (x + nx) * 0.5f, (y + ny) * 0.5f);
			}
			if(n == 2)	m_path.LineTo(xy[2] + offset_x, xy[3]);
			if(!float.IsNaN(close_y)){
				m_path.LineTo(xy[(n - 1) * 2] + offset_x, close_y);
				m_path.LineTo(xy[0] + offset_x, close_y);
				m_path.Close();
			}
		}
	}
}
