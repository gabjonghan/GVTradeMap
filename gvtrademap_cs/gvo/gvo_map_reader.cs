/*-------------------------------------------------------------------------

 게임 화면의 지도 읽기
 1. 도시·육지 지도(오른쪽 위에 크게 펼친 것): 그 자리의 그림을 저장한다
 2. 침몰선의 조각지도: 땅 모양을 세계지도의 땅 자료와 맞춰 어디인지 찾는다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;

namespace gvtrademap_cs
{
	static public class gvo_map_reader
	{
		/*-------------------------------------------------------------------------
		 펼친 도시 지도. 창의 오른쪽 위에서 잰 자리에 뜬다. 없으면 빈 사각형
		 지도는 반투명이라 색으로 알 수 없고, 네 변의 안쪽에 있는 어두운 띠로 안다
		---------------------------------------------------------------------------*/
		static public Rectangle FindTownMap(Bitmap full)
		{
			Rectangle	r	= new Rectangle(full.Width - 474, 40, 378, 294);
			if((r.X < 8) || (r.Bottom + 8 > full.Height))	return Rectangle.Empty;
			double	sum	= 0;
			for(int side=0; side<4; side++){
				double	rate	= edge_rate(full, r, side);
				if(rate < 0.65)	return Rectangle.Empty;
				sum	+= rate;
			}
			return (sum >= 3.3)? r: Rectangle.Empty;
		}
		/*-------------------------------------------------------------------------
		 도시 지도에서 내 자리를 나타내는 초록 화살표를 지운다(사용자 요청 2026-12-31).
		 가려진 것은 알 수 없으므로 둘레의 색으로 메운다. 지웠으면 true
		---------------------------------------------------------------------------*/
		static public bool EraseArrow(Bitmap b)
		{
			int	x0	= int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1, core = 0;
			for(int y=0; y<b.Height; y++){
				for(int x=0; x<b.Width; x++){
					Color	c	= b.GetPixel(x, y);
					if(Math.Abs(c.R - 51) + Math.Abs(c.G - 238) + Math.Abs(c.B - 153) > 40)	continue;
					core++;
					x0	= Math.Min(x0, x);	x1	= Math.Max(x1, x);
					y0	= Math.Min(y0, y);	y1	= Math.Max(y1, y);
				}
			}
			if((core < 10) || (x1 - x0 > 24) || (y1 - y0 > 24))	return false;		// 화살표 하나가 아니다
			List<Point>	left	= new List<Point>();
			for(int y=Math.Max(0, y0-4); y<=Math.Min(b.Height-1, y1+4); y++){
				for(int x=Math.Max(0, x0-4); x<=Math.Min(b.Width-1, x1+4); x++){
					Color	c	= b.GetPixel(x, y);
					if(c.G - Math.Max(c.R, c.B) >= 16)	left.Add(new Point(x, y));
				}
			}
			// 가장자리부터 이미 아는 이웃의 평균으로 메워 들어간다
			while(left.Count > 0){
				Dictionary<Point, bool>	unknown	= new Dictionary<Point, bool>();
				foreach(Point p in left)	unknown[p]	= true;
				Dictionary<Point, Color>	fill	= new Dictionary<Point, Color>();
				foreach(Point p in left){
					int	n	= 0, r = 0, g = 0, bl = 0;
					for(int j=-1; j<=1; j++){
						for(int i=-1; i<=1; i++){
							Point	q	= new Point(p.X + i, p.Y + j);
							if((q.X < 0) || (q.Y < 0) || (q.X >= b.Width) || (q.Y >= b.Height) || unknown.ContainsKey(q))	continue;
							Color	c	= b.GetPixel(q.X, q.Y);
							if(c.R + c.G + c.B < 200)	continue;		// 다른 기호의 검은 테두리는 번지지 않게
							n++;	r	+= c.R;	g	+= c.G;	bl	+= c.B;
						}
					}
					if(n >= 2)	fill[p]	= Color.FromArgb(r / n, g / n, bl / n);
				}
				if(fill.Count == 0)	break;
				foreach(KeyValuePair<Point, Color> kv in fill)	b.SetPixel(kv.Key.X, kv.Key.Y, kv.Value);
				left.RemoveAll(delegate(Point p){	return fill.ContainsKey(p);	});
			}
			return true;
		}
		static private double edge_rate(Bitmap b, Rectangle r, int side)
		{
			int	n	= (side < 2)? r.Height: r.Width, count = 0, dark = 0;
			for(int i=8; i<n-8; i+=2){
				int	line	= int.MaxValue, inner = 0;
				for(int d=0; d<8; d++){
					int	x	= (side == 0)? r.X + d: (side == 1)? r.Right - 1 - d: r.X + i;
					int	y	= (side == 2)? r.Y + d: (side == 3)? r.Bottom - 1 - d: r.Y + i;
					Color	c	= b.GetPixel(x, y);
					int	v	= c.R + c.G + c.B;
					if(d < 4)			line	= Math.Min(line, v);
					else if(d > 4)		inner	+= v;
				}
				count++;
				if(line * 3 < inner - 36)	dark++;
			}
			return (double)dark / count;
		}

		// 찾은 자리(게임 좌표)
		public class wreck
		{
			public RectangleF	area;		// 조각지도가 나타내는 범위
			public int			stars;
			public double		score;		// 맞는 정도(1 이 같음)
		}
		private const int	PIECE_W	= 244, PIECE_H = 205;
		private const int	WORLD_W	= 4096, WORLD_H = 2048, HEAD = 12;

		// 침몰선 창의 조각지도에서 땅의 그림을 얻는다. 그 창이 아니면 null
		static public bool[] ReadWreckPiece(Bitmap full, out int stars)
		{
			stars	= 0;
			Point	at;
			if(!gvo_text_match.FindText(full, new Rectangle(full.Width / 2 + 60, 300, 200, Math.Min(200, full.Height - 300)), "누적인양수", out at))	return null;
			int		left	= at.X - 400, top = at.Y - 209;
			if((left < 0) || (top < 0) || (left + PIECE_W > full.Width))	return null;
			for(int i=0; i<10; i++){
				Color	c	= full.GetPixel(Math.Min(full.Width - 1, at.X - 58 + i * 20), at.Y - 172);
				if((c.R > 200) && (c.G > 120))	stars++;
			}
			bool[]	m	= new bool[PIECE_W * PIECE_H];
			int		n	= 0;
			for(int y=0; y<PIECE_H; y++){
				for(int x=0; x<PIECE_W; x++){
					Color	c	= full.GetPixel(left + x, top + y);
					if((c.G - c.B > 25) && (c.G > 110)){	m[y * PIECE_W + x]	= true;	n++;	}
				}
			}
			return ((n > 1500) && (n < PIECE_W * PIECE_H * 9 / 10))? m: null;
		}

		private struct hit{	public double score, scale;	public int x, y;	}
		static private int by_score(hit a, hit b){	return b.score.CompareTo(a.score);	}

		/*-------------------------------------------------------------------------
		 세계지도에서 같은 땅 모양을 찾는다. 확실하지 않으면 null. 몇 초 걸리므로 뒤에서 부를 것
		---------------------------------------------------------------------------*/
		static public wreck FindWreck(bool[] piece, int stars, string land_file)
		{
			byte[]	land	= File.ReadAllBytes(land_file);
			if(land.Length < HEAD + WORLD_W * WORLD_H / 8)	return null;
			const int	C	= 8, CW = WORLD_W / C, CH = WORLD_H / C;
			float[]	world	= new float[CW * CH];
			for(int y=0; y<WORLD_H; y++){
				for(int x=0; x<WORLD_W; x++){
					if(is_land(land, x, y))	world[(y / C) * CW + x / C]	+= 1f / (C * C);
				}
			}
			// 가장자리는 찢어진 종이라 빼고 띄엄띄엄 뽑는다
			List<int[]>	pts	= new List<int[]>();
			for(int y=22; y<PIECE_H-14; y+=11){
				for(int x=28; x<PIECE_W-28; x+=11){
					int	n	= 0;
					for(int j=-5; j<=5; j++)	for(int i=-5; i<=5; i++)	if(piece[(y + j) * PIECE_W + x + i])	n++;
					pts.Add(new int[]{ x - PIECE_W / 2, y - PIECE_H / 2, n });
				}
			}
			List<double>	scales	= new List<double>();
			for(double s=0.45; s<1.2; s*=1.05)	scales.Add(s);
			List<hit>		all		= new List<hit>();
			ParallelOptions	opt		= new ParallelOptions();
			opt.MaxDegreeOfParallelism	= 2;		// 게임이 끊기지 않게
			Parallel.ForEach(scales, opt, delegate(double s){
				List<hit>	list	= scan(world, CW, CH, C, pts, s);
				lock(all){	all.AddRange(list);	}
			});
			all.Sort(by_score);
			List<hit>	seen	= new List<hit>();
			foreach(hit h in all){
				bool	is_near	= false;
				foreach(hit q in seen){	if((Math.Abs(q.x - h.x) < 60) && (Math.Abs(q.y - h.y) < 60))	is_near	= true;	}
				if(!is_near)	seen.Add(refine(land, piece, h));
				if(seen.Count >= 6)	break;
			}
			seen.Sort(by_score);
			// 둘째와 뚜렷이 차이 날 때만
			if((seen.Count < 2) || (seen[0].score < 0.8) || (seen[0].score - seen[1].score < 0.12))	return null;
			hit		best	= seen[0];
			wreck	r		= new wreck();
			float	gw		= (float)(PIECE_W * best.scale * 4), gh = (float)(PIECE_H * best.scale * 4);
			r.area	= new RectangleF(best.x * 4 - gw / 2, best.y * 4 - gh / 2, gw, gh);
			r.stars	= stars;
			r.score	= best.score;
			return r;
		}
		static private bool is_land(byte[] land, int x, int y)
		{
			int	i	= y * WORLD_W + (x & (WORLD_W - 1));
			return (land[HEAD + (i >> 3)] >> (i & 7) & 1) != 0;
		}
		static private List<hit> scan(float[] world, int cw, int ch, int c, List<int[]> pts, double s)
		{
			int		n	= pts.Count;
			int[]	ox	= new int[n], oy = new int[n];
			float[]	v	= new float[n];
			float	mean	= 0, vv = 0;
			for(int i=0; i<n; i++){
				ox[i]	= (int)Math.Round(pts[i][0] * s / c);
				oy[i]	= (int)Math.Round(pts[i][1] * s / c);
				v[i]	= pts[i][2] / 121f;
				mean	+= v[i] / n;
			}
			for(int i=0; i<n; i++){	v[i]	-= mean;	vv	+= v[i] * v[i];	}
			List<hit>	list	= new List<hit>();
			int			margin	= (int)(PIECE_H / 2 * s / c) + 1;
			for(int y=margin; y<ch-margin; y++){
				for(int x=0; x<cw; x++){
					float	sum	= 0, sq = 0, cross = 0;
					for(int i=0; i<n; i++){
						float	p	= world[(y + oy[i]) * cw + ((x + ox[i] + cw) & (cw - 1))];
						sum		+= p;
						sq		+= p * p;
						cross	+= p * v[i];
					}
					float	va	= sq - sum * sum / n;
					if(va < 1)	continue;
					double	score	= cross / Math.Sqrt(va * vv);
					if(score < 0.4)	continue;
					hit	h	= new hit();
					h.score	= score;	h.scale	= s;	h.x	= x * c + c / 2;	h.y	= y * c + c / 2;
					list.Add(h);
				}
			}
			list.Sort(by_score);
			if(list.Count > 40)	list.RemoveRange(40, list.Count - 40);
			return list;
		}
		// 둘레를 지도의 픽셀 단위로 다시 맞춘다
		static private hit refine(byte[] land, bool[] piece, hit h)
		{
			hit	best	= h;
			best.score	= -1;
			for(int pass=0; pass<2; pass++){
				hit		from	= (pass == 0)? h: best;
				int		range	= (pass == 0)? 12: 3, step = (pass == 0)? 3: 1, skip = (pass == 0)? 6: 4;
				double	width	= (pass == 0)? 0.08: 0.03;
				for(double s=from.scale*(1-width); s<=from.scale*(1+width); s*=1.01){
					for(int dy=-range; dy<=range; dy+=step){
						for(int dx=-range; dx<=range; dx+=step){
							double	n = 0, sp = 0, sq = 0, spq = 0;
							for(int y=22; y<PIECE_H-14; y+=skip){
								int	wy	= from.y + dy + (int)Math.Round((y - PIECE_H / 2) * s);
								if((wy < 0) || (wy >= WORLD_H))	continue;
								for(int x=28; x<PIECE_W-28; x+=skip){
									bool	p	= piece[y * PIECE_W + x], q = is_land(land, from.x + dx + (int)Math.Round((x - PIECE_W / 2) * s) + WORLD_W, wy);
									n++;
									if(p)		sp++;
									if(q)		sq++;
									if(p && q)	spq++;
								}
							}
							double	d	= (sp - sp * sp / n) * (sq - sq * sq / n);
							double	score	= (d > 0)? (spq - sp * sq / n) / Math.Sqrt(d): -1;
							if((score > best.score) || ((pass == 1) && (dx == 0) && (dy == 0) && (best.score < 0))){
								best.score	= score;	best.scale	= s;	best.x	= from.x + dx;	best.y	= from.y + dy;
							}
						}
					}
				}
			}
			return best;
		}
	}
}
