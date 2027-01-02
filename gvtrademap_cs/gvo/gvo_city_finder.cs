/*-------------------------------------------------------------------------

 바다에서 보이는 도시(건물 그림)를 화면에서 찾는다

 뭍과 바다는 매끈하고 건물 그림은 옆 점과 명암이 뚝뚝 끊긴다. 수평선 둘레의 띠에서 그런 점이 모인 네모를 찾는다.
 뭍의 윤곽선은 한 줄에 한두 점뿐이라 모이지 않는다. 배(다른 배, 내 돛)도 명암이 끊기지만 수평선 아래로 이어지므로
 바로 아래가 매끈한 것만 도시로 본다(사용자 요청 2027-01-01)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace gvtrademap_cs
{
	public class gvo_city_finder
	{
		public class hit
		{
			public float	x, y;		// 건물의 가운데(그림의 픽셀)
			public float	density;	// 네모 안에서 끊긴 점의 비율
			public float	around;		// 띠의 다른 곳(가운데 값)
		}
		private const int	BOX_W = 40, BOX_H = 24;		// 1280x720 에서
		// 한 번에 견줄 것: 배의 자리, 화면이 보는 방향, 둘레의 도시(이름과 있어야 할 방향)
		public class ask
		{
			public Point			pos;
			public float			view;
			public List<target>		targets	= new List<target>();
		}
		public class target
		{
			public string	name;
			public Point	at;			// 도시의 자리(측량 좌표)
			public float	bearing, dist;
		}
		public class seen
		{
			public Point	pos;
			public target	city;
			public float	view, bearing;		// 보인 방향
			public hit		at;
		}
		private const float	FOCAL	= 595;		// game_hud 와 같다
		private const int	UNSURE	= 10;		// 도시의 자리가 이만큼 틀릴 수 있다고 보고 찾는다(측량 좌표)
		/// <summary>도시마다 있어야 할 곳의 둘레를 본다. horizon 은 수평선의 높이(픽셀)</summary>
		static public List<seen> Look(Bitmap full, int horizon, ask a)
		{
			List<seen>	r	= new List<seen>();
			if((full.Width != 1280) || (full.Height != 720) || (horizon < 80) || (horizon > 440))	return r;
			foreach(target t in a.targets){
				float	side	= ((t.bearing - a.view) % 360 + 540) % 360 - 180;
				if(Math.Abs(side) > 24)	continue;
				int		x		= 640 + (int)(FOCAL * Math.Tan(side * Math.PI / 180)), half = (int)Math.Max(70, Math.Min(200, FOCAL * UNSURE / t.dist));
				hit		h		= Find(full, Rectangle.FromLTRB(Math.Max(170, x - half), horizon - 50, Math.Min(1040, x + half), horizon + 34));		// 왼쪽 위의 상태, 오른쪽의 단추를 뺀다. 가까운 해안의 건물은 수평선보다 아래에 그려진다(알렉산드리아 2027-01-01)
				if((h == null) || (h.density < 0.14f) || (h.density < h.around * 2))	continue;
				hit		under	= Find(full, new Rectangle((int)h.x - 45, (int)h.y + 20, 90, 30));
				if((under != null) && (under.density > h.density * 0.4f))	continue;
				seen	o	= new seen();
				o.pos		= a.pos;
				o.view		= a.view;
				o.city		= t;
				o.at		= h;
				o.bearing	= (float)(a.view + Math.Atan((h.x - 640) / FOCAL) * 180 / Math.PI + 360) % 360;
				r.Add(o);
			}
			return r;
		}
		/// <summary>band 안에서 가장 그럴듯한 곳. 그림이 1280x720 이 아니면 쓰지 않는다</summary>
		static public hit Find(Bitmap bmp, Rectangle band)
		{
			band	= Rectangle.Intersect(band, new Rectangle(0, 0, bmp.Width, bmp.Height));
			int		w	= band.Width - 1, h = band.Height;
			if((w < BOX_W * 2) || (h < BOX_H))	return null;
			int[,]	c	= new int[h + 1, w + 1];		// 왼쪽 위부터의 합
			BitmapData	d	= bmp.LockBits(band, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			try{
				byte[]	row	= new byte[band.Width * 4];
				for(int y=0; y<h; y++){
					Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)d.Stride * y), row, 0, row.Length);
					int	sum	= 0;
					for(int x=0; x<w; x++){
						int	k	= x * 4, diff = Math.Max(Math.Abs(row[k] - row[k + 4]), Math.Max(Math.Abs(row[k + 1] - row[k + 5]), Math.Abs(row[k + 2] - row[k + 6])));
						int	lum	= (row[k] + row[k + 1] + row[k + 2] + row[k + 4] + row[k + 5] + row[k + 6]) / 6;
						if(diff > Math.Max(7, lum * 16 / 100))	sum++;
						c[y + 1, x + 1]	= c[y, x + 1] + sum;
					}
				}
			}finally{
				bmp.UnlockBits(d);
			}
			int			best = -1, bx = 0, by = 0;
			List<int>	all	= new List<int>();
			for(int x=0; x+BOX_W<=w; x++){
				int	top	= 0;
				for(int y=0; y+BOX_H<=h; y++){
					int	s	= c[y + BOX_H, x + BOX_W] - c[y, x + BOX_W] - c[y + BOX_H, x] + c[y, x];
					if(s > top)	top	= s;
					if(s > best){	best	= s;	bx	= x;	by	= y;	}
				}
				all.Add(top);
			}
			all.Sort();
			// 넓은 도시는 네모보다 크다. 둘레까지 넓혀 무게 중심을 잡는다
			float	sx = 0, n = 0;
			for(int x=Math.Max(0, bx-BOX_W); x<Math.Min(w, bx+BOX_W*2); x++){
				int	v	= c[by + BOX_H, x + 1] - c[by, x + 1] - c[by + BOX_H, x] + c[by, x];
				if(v < 2)	continue;
				sx	+= v * (x + 0.5f);	n	+= v;
			}
			hit	r	= new hit();
			r.x			= band.X + ((n > 0)? sx / n: bx + BOX_W / 2f);
			r.y			= band.Y + by + BOX_H / 2f;
			r.density	= best / (float)(BOX_W * BOX_H);
			r.around	= all[all.Count / 2] / (float)(BOX_W * BOX_H);
			return r;
		}
	}
}
