/*-------------------------------------------------------------------------

 게임 화면의 그림 저장(사용자 요청 2026-12-31)
 1. 교역품·아이템의 그림(48x48 칸): temp\items\이름.png
 2. 필드의 측량 지도(양피지 모양): temp\townmaps\장소.png

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace gvtrademap_cs
{
	// 그림의 점들(ARGB)
	public class pixel_map
	{
		public readonly int		w, h;
		public readonly int[]	px;
		public pixel_map(int w, int h){	this.w	= w;	this.h	= h;	px	= new int[w * h];	}
		public pixel_map(Bitmap b, Rectangle r) : this(r.Width, r.Height)
		{
			BitmapData	d	= b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			for(int y=0; y<h; y++)	Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + y * d.Stride), px, y * w, w);
			b.UnlockBits(d);
		}
		public Bitmap Make()
		{
			Bitmap		b	= new Bitmap(w, h, PixelFormat.Format32bppArgb);
			BitmapData	d	= b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
			for(int y=0; y<h; y++)	Marshal.Copy(px, y * w, new IntPtr(d.Scan0.ToInt64() + y * d.Stride), w);
			b.UnlockBits(d);
			return b;
		}
		static public pixel_map Load(string fname)
		{
			using(Bitmap b = safe_file.LoadImage(fname))	return (b == null)? null: new pixel_map(b, new Rectangle(0, 0, b.Width, b.Height));
		}
		public void Save(string fname)
		{
			using(MemoryStream ms = new MemoryStream()){
				using(Bitmap b = Make())	b.Save(ms, ImageFormat.Png);
				safe_file.WriteBytes(fname, ms.ToArray());
			}
		}
		static public int R(int c){	return (c >> 16) & 255;	}
		static public int G(int c){	return (c >> 8) & 255;	}
		static public int B(int c){	return c & 255;	}
	}

	/*-------------------------------------------------------------------------
	 아이템 칸의 그림. 테두리의 밝기는 179 이고, 고른 칸은 흰색이 45/255 만큼 덮여 192 다(실제 화면에서 잰 값)
	---------------------------------------------------------------------------*/
	static public class gvo_icon_reader
	{
		public const int		SIZE	= 48;
		private const byte		HIDDEN	= 254;		// 수량 숫자에 덮인 점(알파에 적는다)
		private const double	COVER	= 45.4 / 255;
		static private object	s_sync	= new object();
		static private Dictionary<string, bool>	s_done	= new Dictionary<string, bool>();	// 숫자 없이 다 모은 것

		static public string GetFileName(string name)
		{
			foreach(char c in Path.GetInvalidFileNameChars())	name	= name.Replace(c, '_');
			return Path.GetFullPath(def.SEAROUTE_PATH + "items\\" + name + ".png");
		}
		static public List<Rectangle> FindBoxes(Bitmap full)
		{
			pixel_map		m	= new pixel_map(full, new Rectangle(0, 0, full.Width, full.Height));
			List<Rectangle>	r	= new List<Rectangle>();
			for(int y=0; y+SIZE<=m.h; y++){
				for(int x=0; x+SIZE<=m.w; x++){
					int	c	= m.px[y * m.w + x];
					if(!is_border(c) || !is_box(m, x, y, c))	continue;
					r.Add(new Rectangle(x, y, SIZE, SIZE));
					x	+= SIZE - 1;
				}
			}
			return r;
		}
		static private bool is_border(int c)
		{
			int	v	= pixel_map.G(c);
			return (pixel_map.R(c) == v) && (pixel_map.B(c) == v) && ((Math.Abs(v - 179) <= 1) || (Math.Abs(v - 192) <= 1));
		}
		static private bool is_box(pixel_map m, int x, int y, int c)
		{
			int	last	= SIZE - 1;
			for(int i=0; i<SIZE; i++){
				if((m.px[y * m.w + x + i] != c) || (m.px[(y + i) * m.w + x] != c))	return false;
				if((m.px[(y + last) * m.w + x + i] != c) || (m.px[(y + i) * m.w + x + last] != c))	return false;
			}
			return true;
		}
		// 칸의 그림. 고른 칸의 밝은 덮개를 걷고, 수량 숫자에 덮인 점을 표시한다
		static public pixel_map Cut(Bitmap full, Rectangle box)
		{
			pixel_map	m	= new pixel_map(full, box);
			if(pixel_map.G(m.px[0]) > 185){
				for(int i=0; i<m.px.Length; i++)	m.px[i]	= Color.FromArgb(uncover(pixel_map.R(m.px[i])), uncover(pixel_map.G(m.px[i])), uncover(pixel_map.B(m.px[i]))).ToArgb();
			}
			bool[]	on	= new bool[m.px.Length];
			for(int y=26; y<SIZE-3; y++){
				for(int x=3; x<SIZE-1; x++){
					int	c	= m.px[y * SIZE + x];
					if(Math.Min(pixel_map.R(c), Math.Min(pixel_map.G(c), pixel_map.B(c))) < 228)	continue;
					for(int q=0; q<25; q++){		// 숫자의 검은 테두리까지
						int	px	= x + q % 5 - 2, py = y + q / 5 - 2;
						if((px > 0) && (py > 0) && (px < SIZE - 1) && (py < SIZE - 1))	on[py * SIZE + px]	= true;
					}
				}
			}
			for(int i=0; i<on.Length; i++)	m.px[i]	= (m.px[i] & 0xffffff) | ((on[i]? HIDDEN: 255) << 24);
			return m;
		}
		static private int uncover(int v){	return Math.Max(0, Math.Min(255, (int)Math.Round((v - 255 * COVER) / (1 - COVER))));	}
		// 저장한다. 처음 저장한 것이면 true. 앞에서 저장한 것이 있으면 숫자에 덮였던 점만 채운다
		static public bool Save(string name, pixel_map m)
		{
			lock(s_sync){
				if((name == "") || s_done.ContainsKey(name))	return false;
				string		fname	= GetFileName(name);
				try{
					pixel_map	old	= pixel_map.Load(fname);
					if((old == null) || (old.w != m.w) || (old.h != m.h)){
						m.Save(fname);
						return true;
					}
					int	left	= 0, filled = 0, bad = 0;
					for(int i=0; i<old.px.Length; i++){
						bool	is_old	= ((old.px[i] >> 24) & 255) != HIDDEN, is_new = ((m.px[i] >> 24) & 255) != HIDDEN;
						if(is_old && is_new){
							if(Math.Abs(pixel_map.G(old.px[i]) - pixel_map.G(m.px[i])) > 24)	bad++;
						}else if(is_new){
							old.px[i]	= m.px[i];
							filled++;
						}else if(!is_old)	left++;
					}
					if(bad > old.px.Length / 20)	return false;		// 다른 그림이다. 섞지 않는다
					if(filled > 0)	old.Save(fname);
					if(left == 0)	s_done[name]	= true;
				}catch(Exception ex){
					Console.WriteLine(ex.ToString());
				}
				return false;
			}
		}
	}

	/*-------------------------------------------------------------------------
	 필드의 측량 지도. 비치지 않는 양피지 색의 덩어리를 어두운 갈색 선이 두르고, 조사 지점은 깃발 네모,
	 내 자리는 초록 화살표다. 지도 밖은 투명하게 저장한다
	---------------------------------------------------------------------------*/
	public class survey_map
	{
		public Rectangle		area;
		public pixel_map		map;
		public List<int>		hidden	= new List<int>();		// 화살표에 덮인 점
		public Point			me		= Point.Empty;			// 내 자리(지도의 픽셀). 모르면 Empty

		static private bool is_paper(int c)
		{
			int	r	= pixel_map.R(c), g = pixel_map.G(c), b = pixel_map.B(c);
			return (r >= 90) && (r - g >= 10) && (r - g <= 34) && (g - b >= 20) && (g - b <= 52);
		}
		static private bool is_line(int c)
		{
			int	r	= pixel_map.R(c), g = pixel_map.G(c), b = pixel_map.B(c);
			return (r < 80) && (b < 32) && (r - g >= 6) && (g - b >= 12);
		}
		static private bool is_near(int c, int r, int g, int b, int d)
		{
			return (Math.Abs(pixel_map.R(c) - r) <= d) && (Math.Abs(pixel_map.G(c) - g) <= d) && (Math.Abs(pixel_map.B(c) - b) <= d);
		}
		// 화면의 오른쪽 위에서 찾는다. 없으면 null
		static public survey_map Find(Bitmap full)
		{
			Rectangle	view	= new Rectangle(full.Width / 2, 30, full.Width / 2, full.Height * 3 / 5);
			pixel_map	m		= new pixel_map(full, view);
			int			w = m.w, h = m.h, n = w * h;
			// 가장 큰 양피지 덩어리
			byte[]		seen	= new byte[n];
			List<int>	paper	= new List<int>();
			for(int y=0; y<h; y+=6){
				for(int x=0; x<w; x+=6){
					int	s	= y * w + x;
					if((seen[s] != 0) || !is_paper(m.px[s]))	continue;
					List<int>	list	= new List<int>();
					list.Add(s);
					seen[s]	= 1;
					for(int k=0; k<list.Count; k++){
						int	i	= list[k], ix = i % w;
						if((ix > 0) && (seen[i - 1] == 0) && is_paper(m.px[i - 1])){	seen[i - 1]	= 1;	list.Add(i - 1);	}
						if((ix < w - 1) && (seen[i + 1] == 0) && is_paper(m.px[i + 1])){	seen[i + 1]	= 1;	list.Add(i + 1);	}
						if((i >= w) && (seen[i - w] == 0) && is_paper(m.px[i - w])){	seen[i - w]	= 1;	list.Add(i - w);	}
						if((i + w < n) && (seen[i + w] == 0) && is_paper(m.px[i + w])){	seen[i + w]	= 1;	list.Add(i + w);	}
					}
					if(list.Count > paper.Count)	paper	= list;
				}
			}
			if(paper.Count < 3000)	return null;
			bool[]	is_in	= new bool[n];
			foreach(int i in paper)	is_in[i]	= true;
			// 둘레에 갈색 선이 있어야 한다(사막의 모래와 가른다)
			int		edge	= 0, lined = 0;
			bool[]	add		= new bool[n];
			foreach(int i in paper){
				int	x	= i % w, y = i / w;
				if((x < 4) || (y < 4) || (x >= w - 4) || (y >= h - 4))	return null;		// 화면 끝에 닿으면 지도가 아니다
				if(is_in[i - 1] && is_in[i + 1] && is_in[i - w] && is_in[i + w])	continue;
				edge++;
				bool	has	= false;
				for(int q=0; q<81; q++){
					int	dx	= q % 9 - 4, dy = q / 9 - 4;
					if(dx * dx + dy * dy > 13)	continue;
					int	k	= i + dy * w + dx;
					if(is_in[k] || !is_line(m.px[k]))	continue;
					add[k]	= true;
					has		= true;
				}
				if(has)	lined++;
			}
			if(lined < edge * 0.8)	return null;
			for(int i=0; i<n; i++)	if(add[i])	is_in[i]	= true;
			// 조사 지점의 깃발: 흰 테두리(229)의 16x16 네모
			bool[]	is_flag	= new bool[n];
			for(int y=0; y+16<=h; y++){
				for(int x=0; x+16<=w; x++){
					if(!is_flag_box(m, x, y))	continue;
					bool	is_touch	= false;
					for(int q=0; (q < 28 * 28) && !is_touch; q++){
						int	qx	= x - 6 + q % 28, qy = y - 6 + q / 28;
						is_touch	= (qx >= 0) && (qy >= 0) && (qx < w) && (qy < h) && is_in[qy * w + qx];
					}
					if(!is_touch)	continue;
					for(int q=0; q<256; q++)	is_flag[(y + q / 16) * w + x + q % 16]	= true;
				}
			}
			for(int i=0; i<n; i++)	if(is_flag[i])	is_in[i]	= true;
			// 화살표(80,211,139): 푸른 기가 도는 초록이고 지도에 둘러싸인 점(풀은 푸른 기가 없다)
			bool[]	arrow	= new bool[n];
			int		core	= 0, me_x = 0, me_y = 0, me_n = 0;
			for(int i=0; i<n; i++){
				if(!is_near(m.px[i], 0, 60, 153, 4) && !is_near(m.px[i], 51, 238, 153, 4))	continue;
				int	x	= i % w, y = i / w;
				bool	is_by	= false;		// 지도에 붙은 것만(게임의 다른 파란 점을 거른다)
				foreach(int d in new int[]{ -9, 9, -9 * w, 9 * w })	if((i + d >= 0) && (i + d < n) && is_in[i + d])	is_by	= true;
				if(!is_by)	continue;
				me_x	+= x;	me_y	+= y;	me_n++;
			}
			for(int i=0; i<n; i++){
				int	c	= m.px[i];
				// 화살표는 꼬리가 파랗고(0,60,153) 머리가 초록이다
				bool	is_blue	= is_near(c, 0, 60, 153, 12);
				if(is_flag[i] || (!is_blue && !is_near(c, 80, 211, 139, 36)))	continue;
				int	x	= i % w, y = i / w, around = 0;
				if((x < 12) || (y < 12) || (x >= w - 12) || (y >= h - 12))	continue;
				foreach(int d in new int[]{ -12, 12, -12 * w, 12 * w })	if(is_in[i + d])	around++;
				if(around < 1)	continue;
				core++;
				for(int q=0; q<81; q++){		// 화살표의 옅은 가장자리까지
					int	k	= i + (q / 9 - 4) * w + q % 9 - 4;
					if(!is_flag[k])	arrow[k]	= true;
				}
			}
			if(core > 400)	return null;
			// 화살표가 선에 걸치면 바깥 점도 덮인다. 양피지에 이웃한 것만 지도로 친다
			for(int i=0; i<n; i++){
				if(!arrow[i])	continue;
				int	near	= 0;
				for(int q=0; q<121; q++){
					int	k	= i + (q / 11 - 5) * w + q % 11 - 5;
					if((k >= 0) && (k < n) && is_in[k] && !arrow[k])	near++;
				}
				int	sides	= 0;		// 화살표의 가운데는 둘레가 모두 화살표다
				foreach(int d in new int[]{ -12, 12, -12 * w, 12 * w })	if((i + d >= 0) && (i + d < n) && is_in[i + d] && !arrow[i + d])	sides++;
				is_in[i]	= is_in[i] || (near >= 28) || (sides >= 3);
			}
			int	x0 = w, y0 = h, x1 = -1, y1 = -1;
			for(int i=0; i<n; i++){
				if(!is_in[i])	continue;
				x0	= Math.Min(x0, i % w);	x1	= Math.Max(x1, i % w);
				y0	= Math.Min(y0, i / w);	y1	= Math.Max(y1, i / w);
			}
			survey_map	r	= new survey_map();
			r.area	= new Rectangle(view.X + x0, view.Y + y0, x1 - x0 + 1, y1 - y0 + 1);
			r.map	= new pixel_map(r.area.Width, r.area.Height);
			if(me_n >= 12)	r.me	= new Point(me_x / me_n - x0, me_y / me_n - y0);
			for(int y=0; y<r.map.h; y++){
				for(int x=0; x<r.map.w; x++){
					int	i	= (y + y0) * w + x + x0;
					if(!is_in[i])	continue;
					r.map.px[y * r.map.w + x]	= m.px[i] | unchecked((int)0xff000000);
					if(arrow[i])	r.hidden.Add(y * r.map.w + x);
				}
			}
			return r;
		}
		/// <summary>앞서 본 지도(map)가 아직 그 자리에 떠 있는가. me 는 내 자리(모르면 Empty)</summary>
		static public bool IsStillAt(Bitmap full, Rectangle area, pixel_map map, out Point me)
		{
			me	= Point.Empty;
			if((map == null) || (area.Width != map.w) || (area.Height != map.h) || !new Rectangle(0, 0, full.Width, full.Height).Contains(area))	return false;
			pixel_map	m	= new pixel_map(full, area);
			int			line = 0, same = 0, x = 0, y = 0, n = 0;
			for(int i=0; i<map.px.Length; i++){
				if((map.px[i] >> 24) == 0)	continue;
				if(is_line(map.px[i])){
					line++;
					if(is_near(m.px[i], pixel_map.R(map.px[i]), pixel_map.G(map.px[i]), pixel_map.B(map.px[i]), 16))	same++;
				}
				if(is_near(m.px[i], 0, 60, 153, 4) || is_near(m.px[i], 51, 238, 153, 4)){	x	+= i % map.w;	y	+= i / map.w;	n++;	}
			}
			if(n >= 12)	me	= new Point(x / n, y / n);
			return (line >= 200) && (same >= line * 0.95);
		}
		/// <summary>땅 밖이면 가장 가까운 땅(경계선에서 3 픽셀 안쪽). 어림한 "북서쪽 구석"이 벽 속에 찍히지 않게</summary>
		static public Point ToLand(pixel_map m, Point p)
		{
			Point	r	= p;
			int		min	= int.MaxValue;
			for(int y=3; y<m.h-3; y++)	for(int x=3; x<m.w-3; x++){
				int	d	= (x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y);
				if((d >= min) || !is_land(m, x, y) || !is_land(m, x - 3, y) || !is_land(m, x + 3, y) || !is_land(m, x, y - 3) || !is_land(m, x, y + 3))	continue;
				min	= d;
				r	= new Point(x, y);
			}
			return r;
		}
		static private bool is_land(pixel_map m, int x, int y)
		{
			int	c	= m.px[y * m.w + x];
			return ((c >> 24) != 0) && !is_line(c);
		}
		/// <summary>게임이 목표 자리에 찍어 주는 금빛 별(지도의 픽셀). 표식 앞에서 관찰한 뒤에 나온다(사용자의 화면으로 확인 2027-01-01). 없으면 Empty</summary>
		static public Point FindStar(Bitmap full, Rectangle area)
		{
			area.Intersect(new Rectangle(0, 0, full.Width, full.Height));
			if((area.Width < 20) || (area.Height < 20))	return Point.Empty;
			pixel_map	m	= new pixel_map(full, area);
			for(int y=7; y<m.h-7; y++)	for(int x=7; x<m.w-7; x++){
				int	c	= m.px[y * m.w + x];
				bool	is_white	= (pixel_map.R(c) >= 248) && (pixel_map.G(c) >= 232) && (pixel_map.B(c) >= 190);
				// 별 위에 서면 내 화살표(파랑·초록)가 가운데와 팔 하나를 덮는다(사용자의 화면 2027-01-02)
				if(!is_white && (pixel_map.B(c) < pixel_map.R(c) + 60))	continue;
				// 가운데는 희고 네 팔은 노랗다. 땅의 밝은 점과 깃발의 흰 테두리는 팔이 없다
				int	arm	= 0;
				foreach(int d in new int[]{ -1, 1, -m.w, m.w }){
					int	yellow	= 0;
					for(int k=2; k<=7; k++)	if(is_gold(m.px[y * m.w + x + d * k]))	yellow++;
					if(yellow >= 3)	arm++;
				}
				if(arm >= (is_white? 4: 3))	return new Point(x, y);
			}
			return Point.Empty;
		}
		/*-------------------------------------------------------------------------
		 걸을 수 있는 땅(양피지)에서 가장 큰 삼각형의 세 꼭짓점(사용자 요청 2027-01-01: 육지조사의 면적).
		 가장자리에서 3 픽셀 안쪽의 점만 쓰고, 이어져 있지 않은 땅은 가장 큰 덩어리만 본다
		---------------------------------------------------------------------------*/
		static public List<Point> GetCorners(pixel_map m)
		{
			int			n	= m.w * m.h;
			bool[]		ok	= new bool[n];
			for(int i=0; i<n; i++)	ok[i]	= ((m.px[i] >> 24) != 0) && !is_line(m.px[i]);
			int[]		mark	= new int[n];
			List<int>	best	= new List<int>();
			for(int s=0; s<n; s++){
				if(!ok[s] || (mark[s] != 0))	continue;
				List<int>	list	= new List<int>();
				list.Add(s);
				mark[s]	= 1;
				for(int k=0; k<list.Count; k++){
					int	x	= list[k] % m.w, y = list[k] / m.w;
					for(int q=0; q<4; q++){
						int	nx	= x + ((q == 0)? 1: (q == 1)? -1: 0), ny = y + ((q == 2)? 1: (q == 3)? -1: 0), i = ny * m.w + nx;
						if((nx < 0) || (ny < 0) || (nx >= m.w) || (ny >= m.h) || !ok[i] || (mark[i] != 0))	continue;
						mark[i]	= 1;
						list.Add(i);
					}
				}
				if(list.Count > best.Count)	best	= list;
			}
			bool[]		land	= new bool[n];
			foreach(int i in best)	land[i]	= true;
			List<Point>	pts	= new List<Point>();
			foreach(int i in best){
				int		x	= i % m.w, y = i / m.w;
				if((x < 3) || (y < 3) || (x >= m.w - 3) || (y >= m.h - 3))	continue;
				if(land[i - 3] && land[i + 3] && land[i - 3 * m.w] && land[i + 3 * m.w])	pts.Add(new Point(x, y));
			}
			List<Point>	hull	= get_hull(pts), res = new List<Point>();
			long		top	= 0;
			for(int a=0; a<hull.Count; a++)	for(int b=a+1; b<hull.Count; b++)	for(int c=b+1; c<hull.Count; c++){
				long	area	= Math.Abs(cross(hull[a], hull[b], hull[c]));
				if(area <= top)	continue;
				top	= area;
				res	= new List<Point>(new Point[]{ hull[a], hull[b], hull[c] });
			}
			return res;
		}
		static private long cross(Point o, Point a, Point b){	return (long)(a.X - o.X) * (b.Y - o.Y) - (long)(a.Y - o.Y) * (b.X - o.X);	}
		static private List<Point> get_hull(List<Point> p)
		{
			p.Sort(delegate(Point a, Point b){	return (a.X != b.X)? a.X.CompareTo(b.X): a.Y.CompareTo(b.Y);	});
			List<Point>	r	= new List<Point>();
			for(int pass=0; pass<2; pass++){
				int	from	= r.Count;
				foreach(Point q in p){
					while((r.Count >= from + 2) && (cross(r[r.Count - 2], r[r.Count - 1], q) <= 0))	r.RemoveAt(r.Count - 1);
					r.Add(q);
				}
				if(r.Count > 0)	r.RemoveAt(r.Count - 1);
				p.Reverse();
			}
			return r;
		}
		static private bool is_gold(int c)
		{
			int	r	= pixel_map.R(c), g = pixel_map.G(c), b = pixel_map.B(c);
			return (r >= 175) && (r - b >= 85) && (r >= g) && (g - b >= 50);
		}
		/// <summary>저장한 측량 지도에 있는 조사 지점(깃발)의 가운데</summary>
		static public List<Point> FindFlags(pixel_map m)
		{
			List<Point>	res	= new List<Point>();
			for(int y=0; y+16<=m.h; y++)	for(int x=0; x+16<=m.w; x++){
				if(!is_flag_box(m, x, y))	continue;
				Point	p	= new Point(x + 8, y + 8);
				if(!res.Exists(delegate(Point o){	return (Math.Abs(o.X - p.X) < 12) && (Math.Abs(o.Y - p.Y) < 12);	}))	res.Add(p);
			}
			return res;
		}
		static private bool is_flag_box(pixel_map m, int x, int y)
		{
			// 테두리 안쪽은 연두색이다. 흰 구름은 테두리로만 보면 모두 깃발이 된다(실제로 섞여 저장됐다, 2026-12-31)
			int	n	= 0;
			foreach(Point p in new Point[]{ new Point(1, 1), new Point(14, 1), new Point(1, 14), new Point(14, 14) })	if(is_near(m.px[(y + p.Y) * m.w + x + p.X], 143, 201, 144, 24))	n++;
			if(n < 3)	return false;
			n	= 0;
			for(int i=0; i<16; i++){
				if(is_near(m.px[y * m.w + x + i], 229, 229, 229, 8))			n++;
				if(is_near(m.px[(y + 15) * m.w + x + i], 229, 229, 229, 8))	n++;
				if(is_near(m.px[(y + i) * m.w + x], 229, 229, 229, 8))		n++;
				if(is_near(m.px[(y + i) * m.w + x + 15], 229, 229, 229, 8))	n++;
				if((i == 3) && (n < 8))	return false;
			}
			return n >= 46;		// 화살표가 조금 덮기도 한다
		}
		// 화살표에 덮인 점을 앞의 그림(같은 크기)이나 둘레의 색으로 채운다. 앞의 그림으로 모두 채웠으면 true
		public bool Fill(pixel_map old)
		{
			Dictionary<int, bool>	left	= new Dictionary<int, bool>();
			bool	is_same	= (old != null) && (old.w == map.w) && (old.h == map.h);
			foreach(int i in hidden){
				if(is_same){
					map.px[i]	= old.px[i];
				}else{
					left[i]	= true;
				}
			}
			while(left.Count > 0){
				Dictionary<int, int>	fill	= new Dictionary<int, int>();
				foreach(int i in left.Keys){
					int	n = 0, r = 0, g = 0, b = 0, x = i % map.w, y = i / map.w;
					for(int q=0; q<9; q++){
						int	qx	= x + q % 3 - 1, qy = y + q / 3 - 1, k = qy * map.w + qx;
						if((qx < 0) || (qy < 0) || (qx >= map.w) || (qy >= map.h) || left.ContainsKey(k) || !is_paper(map.px[k]))	continue;
						n++;	r	+= pixel_map.R(map.px[k]);	g	+= pixel_map.G(map.px[k]);	b	+= pixel_map.B(map.px[k]);
					}
					if(n >= 1)	fill[i]	= Color.FromArgb(r / n, g / n, b / n).ToArgb();
				}
				if(fill.Count == 0)	break;
				foreach(KeyValuePair<int, int> kv in fill){	map.px[kv.Key]	= kv.Value;	left.Remove(kv.Key);	}
			}
			return is_same;
		}
		static public int CountSolid(pixel_map m)
		{
			int	n	= 0;
			foreach(int c in m.px)	if((c >> 24) != 0)	n++;
			return n;
		}
		public int CountDiff(pixel_map old)
		{
			if((old == null) || (old.w != map.w) || (old.h != map.h))	return int.MaxValue;
			int	n	= 0;
			for(int i=0; i<map.px.Length; i++)	if(map.px[i] != old.px[i])	n++;
			return n;
		}
	}
}
