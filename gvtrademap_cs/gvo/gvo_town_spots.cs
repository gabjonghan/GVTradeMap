/*-------------------------------------------------------------------------

 도시 지도에서 건물의 자리를 찾는다(사용자 요청 2027-01-01: 갈 건물을 게임의 지도 위에 찍어 준다)

   큰 지도	오른쪽 위에 펼치는 지도(gvo_map_reader.FindTownMap)
   작은 지도	도시에서 늘 오른쪽 아래에 있는 것. 큰 지도를 줄인 같은 그림이라 자리를 그대로 옮긴다
 자리는 저장해 둔 도시 지도(temp\townmaps\도시.png)에서 건물의 그림을 찾아 안다. 그래서 그 도시의 지도를 한 번은 펼쳐야 한다.
 건물의 그림은 database\world\mapicons\이름.png 이고(사용자의 게임 화면에서 뗀 14x15. 땅이 비치는 점은 투명하고 견주지 않는다), 지도에서 아이콘에 마우스를 올려
 이름이 뜨면 모르던 그림만 temp\mapicons 에 저절로 더한다(이름은 늘 아이콘 아래의 같은 자리에 뜬다)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace gvtrademap_cs
{
	public class gvo_town_spots
	{
		public const int	ICON_W	= 14, ICON_H = 15;
		private const double	SAME	= 0.8;		// 닮은 정도(-1~1). 저장한 지도 여섯 장에서 맞는 곳 0.81 이상, 그 도시에 없는 건물 0.76 이하
		private const double	SAME_SOLID	= 0.7;		// 땅이 비치는 점을 가려내지 않은 그림(마우스를 올려 배운 것)
		private const double	LEARN_SAME	= 0.75, LEARN_SOLID = 0.6;		// 마우스를 올린 아이콘은 밝아지므로 넉넉히 본다
		private const double	MINI_SAME	= 0.6;
		static public readonly string	MY_PATH	= def.SEAROUTE_PATH + "mapicons\\";
		// 작은 지도: 창의 오른쪽 아래에서 잰 자리와 크기
		static public readonly Rectangle	MINI	= new Rectangle(-184, -140, 183, 138);

		private class icon
		{
			public string	name;
			public int[]	at;		// 견줄 점(y * ICON_W + x)
			public float[]	v;		// 그 점들의 색. 평균을 빼고 길이를 1 로 맞췄다
			public bool IsSolid{	get{	return at.Length == ICON_W * ICON_H;	}}
		}
		private readonly List<icon>		m_icons	= new List<icon>();
		private string					m_key	= "";		// 마지막으로 찾은 지도
		private Dictionary<string, List<Point>>	m_spots	= new Dictionary<string, List<Point>>();
		private byte[]					m_map;
		private int						m_mini_x	= -1;

		public gvo_town_spots()
		{
			load(def.MAPICONS_PATH);
			load(MY_PATH);
		}
		public bool Has(string name){	return m_icons.Exists(delegate(icon i){	return i.name == name;	});	}
		private void load(string path)
		{
			if(!Directory.Exists(path))	return;
			foreach(string f in Directory.GetFiles(path, "*.png")){
				try{
					using(Bitmap b = new Bitmap(f)){
						string	name	= Path.GetFileNameWithoutExtension(f);
						bool	is_other	= name.EndsWith("_2");		// 같은 이름의 다른 그림(교회는 둘이다. 사용자 지적 2027-01-01)
						if(is_other)	name	= name.Substring(0, name.Length - 2);
						if((b.Width == ICON_W) && (b.Height == ICON_H) && (is_other || !Has(name)))	add(name, b);
					}
				}catch(Exception ex){
					Console.WriteLine(ex.ToString());
				}
			}
		}
		private void add(string name, Bitmap b)
		{
			icon	i	= new icon();
			i.name	= name;
			byte[]	px	= get_pixels(b);
			List<int>	at	= new List<int>();
			for(int k=0; k<ICON_W*ICON_H; k++)	if(px[k * 4 + 3] > 127)	at.Add(k);
			if(at.Count < 40)	return;		// 너무 적으면 아무 데나 맞는다
			i.at	= at.ToArray();
			i.v		= new float[i.at.Length * 3];
			if(normalize(px, ICON_W, 0, 0, i.at, i.v))	m_icons.Add(i);
		}
		static private byte[] get_pixels(Bitmap b)
		{
			BitmapData	d	= b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			try{
				byte[]	px	= new byte[b.Width * b.Height * 4];
				Marshal.Copy(d.Scan0, px, 0, px.Length);		// 32 비트라 줄 사이가 비지 않는다
				return px;
			}finally{
				b.UnlockBits(d);
			}
		}
		static private bool normalize(byte[] px, int w, int x0, int y0, int[] at, float[] v)
		{
			double	sum	= 0, sq = 0;
			int		n	= 0;
			foreach(int k in at)	for(int c=0; c<3; c++){
				float	p	= px[((y0 + k / ICON_W) * w + x0 + k % ICON_W) * 4 + c];
				v[n++]	= p;
				sum	+= p;
				sq	+= p * p;
			}
			double	mean	= sum / n, len = Math.Sqrt(Math.Max(0, sq - sum * mean));
			if(len < 1)	return false;
			for(int i=0; i<n; i++)	v[i]	= (float)((v[i] - mean) / len);
			return true;
		}
		/// <summary>그 도시의 건물 이름과 자리(지도 그림의 픽셀. 아이콘의 가운데). 저장한 지도가 없으면 빈 것</summary>
		public Dictionary<string, List<Point>> Find(string city)
		{
			string	fname	= field_maps.GetMyFileName(city);
			string	key		= File.Exists(fname)? city + "/" + File.GetLastWriteTimeUtc(fname).Ticks.ToString() + "/" + m_icons.Count.ToString(): city;
			if(key == m_key)	return m_spots;
			Dictionary<string, List<Point>>	res	= new Dictionary<string, List<Point>>();
			m_map	= null;
			if(key != city){
				try{
					using(MemoryStream ms = new MemoryStream(File.ReadAllBytes(fname)))		// 파일을 잡고 있지 않게
					using(Bitmap b = new Bitmap(ms)){
						if(b.Size == gvo_map_reader.TOWN_MAP){
							m_map	= get_pixels(b);
							foreach(icon i in m_icons){
								List<Point>	at	= find(m_map, b.Width, b.Height, i);
								if((at.Count > 1) && (Array.IndexOf(MANY, i.name) < 0))	at.RemoveRange(1, at.Count - 1);		// 하나뿐인 건물은 가장 닮은 곳만
								if(at.Count == 0)	continue;
								List<Point>	old;
								if(res.TryGetValue(i.name, out old))	old.AddRange(at);
								else									res[i.name]	= at;
							}
						}
					}
				}catch(Exception ex){
					Console.WriteLine(ex.ToString());
					return m_spots	= res;		// 쓰는 중일 수 있다. 다음에 다시 읽는다
				}
			}
			m_key	= key;
			m_spots	= res;
			if(m_map != null)	save_table(city, res);
			return res;
		}
		static private List<Point> find(byte[] px, int w, int h, icon t)
		{
			// 드문드문한 점으로 먼저 거르고 남은 자리만 모두 견준다
			List<int>	few	= new List<int>();		// t.at 의 차례
			for(int k=0; k<t.at.Length; k+=Math.Max(1, t.at.Length / 20))	few.Add(k);
			double	same	= t.IsSolid? SAME_SOLID: SAME;
			List<KeyValuePair<double, Point>>	hits	= new List<KeyValuePair<double, Point>>();
			float[]	v	= new float[t.v.Length];
			for(int y=0; y<=h-ICON_H; y++)	for(int x=0; x<=w-ICON_W; x++){
				double	sp = 0, sq = 0, st = 0, tq = 0, pt = 0;
				foreach(int f in few){
					int	i	= ((y + t.at[f] / ICON_W) * w + x + t.at[f] % ICON_W) * 4, k = f * 3;
					for(int c=0; c<3; c++){
						double	p	= px[i + c], q = t.v[k + c];
						sp	+= p;	sq	+= p * p;	st	+= q;	tq	+= q * q;	pt	+= p * q;
					}
				}
				int		n	= few.Count * 3;
				double	a	= (sq - sp * sp / n) * (tq - st * st / n);
				if((a <= 0) || ((pt - sp * st / n) < 0.6 * Math.Sqrt(a)))	continue;
				if(!normalize(px, w, x, y, t.at, v))	continue;
				double	s	= 0;
				for(int i=0; i<v.Length; i++)	s	+= v[i] * t.v[i];
				if(s >= same)	hits.Add(new KeyValuePair<double, Point>(s, new Point(x + ICON_W / 2, y + ICON_H / 2)));
			}
			hits.Sort(delegate(KeyValuePair<double, Point> a, KeyValuePair<double, Point> b){	return b.Key.CompareTo(a.Key);	});
			List<Point>	res	= new List<Point>();
			foreach(KeyValuePair<double, Point> hit in hits){
				if(!res.Exists(delegate(Point p){	return (Math.Abs(p.X - hit.Value.X) < 10) && (Math.Abs(p.Y - hit.Value.Y) < 10);	}))	res.Add(hit.Value);
			}
			return res;
		}
		/*-------------------------------------------------------------------------
		 작은 지도가 보이는가: Find 로 읽은 지도를 줄인 것과 밝기를 견준다. 건물 안이나 다른 도시면 다르다
		---------------------------------------------------------------------------*/
		public double MiniScore(Bitmap full)
		{
			if((m_map == null) || (full.Width < 800) || (full.Height < 600))	return 0;
			int		w	= gvo_map_reader.TOWN_MAP.Width, h = gvo_map_reader.TOWN_MAP.Height, n = 0;
			double	sx = 0, sy = 0, xx = 0, yy = 0, xy = 0;
			for(int y=6; y<MINI.Height-6; y+=4)	for(int x=6; x<MINI.Width-6; x+=4){
				Color	c	= full.GetPixel(full.Width + MINI.X + x, full.Height + MINI.Y + y);
				int		i	= (y * h / MINI.Height * w + x * w / MINI.Width) * 4;
				double	p	= c.R + c.G + c.B, q = 0;
				for(int k=0; k<3; k++)	q	+= m_map[i + k] + m_map[i + 4 + k] + m_map[i + w * 4 + k] + m_map[i + w * 4 + 4 + k];
				n++;	sx	+= p;	sy	+= q;	xx	+= p * p;	yy	+= q * q;	xy	+= p * q;
			}
			double	a	= (xx - sx * sx / n) * (yy - sy * sy / n);
			return (a <= 0)? 0: (xy - sx * sy / n) / Math.Sqrt(a);
		}
		public bool IsMini(Bitmap full){	return MiniScore(full) >= MINI_SAME;	}

		/*-------------------------------------------------------------------------
		 아이콘에 마우스를 올려 뜬 이름을 읽고 그 그림을 배운다. map 은 펼친 지도의 자리. 새로 배운 이름이 없으면 null
		---------------------------------------------------------------------------*/
		private int	m_learn_sum;
		public volatile string	Learned;		// 자리를 새로 기억했거나 고친 건물의 이름. 쓰는 쪽이 비운다
		// 아이콘이 있는 자리인가. 밋밋한 길바닥을 건물의 그림으로 배워 엉뚱한 곳에 이름이 붙었다("조합", 2027-01-02)
		static private bool is_icon(Bitmap b, Rectangle r)
		{
			int	dark = 0, light = 0;
			for(int y=r.Y; y<r.Bottom; y++)	for(int x=r.X; x<r.Right; x++){
				Color	c	= b.GetPixel(x, y);
				int		v	= c.R + c.G + c.B;
				if(v < 150)	dark++;
				if(v > 560)	light++;
			}
			return dark + light >= 15;
		}
		// 한 도시에 여럿인 건물인가(항구, 저택, 그림이 둘인 교회). 그 밖의 이름은 하나뿐이다
		static private bool is_many(string name, Dictionary<string, List<Point>> spots)
		{
			return (Array.IndexOf(MANY, name) >= 0) || (spots.ContainsKey(name) && (spots[name].Count > 1));
		}
		public string Learn(Bitmap full, string city, Rectangle map, Utility.WinOcr ocr)
		{
			Point	at;
			string	name	= ReadTip(full, map, ocr, ref m_learn_sum, out at);
			if((name != null) && !snap(city, map, full.Width, name, ref at))	return null;		// 어느 아이콘의 이름인지 알 수 없다
			if((name != null) && remember(city, name, new Point(at.X - map.X, at.Y - map.Y), is_many(name, Find(city)))){
				Learned	= name;
				save_table(city, Find(city));
			}
			// "항구(광장)"처럼 자리를 덧붙인 이름은 아는 그림이다
			if((name == null) || (name.IndexOf('(') >= 0) || Has(name))	return null;
			// 개인 저택처럼 이름만 다르고 그림이 같은 것은 더하지 않는다. 마우스를 올리면 밝아져 그림으로는 알기 어려워 자리로 본다
			foreach(List<Point> l in Find(city).Values)	foreach(Point k in l)	if((Math.Abs(k.X + map.X - at.X) <= 5) && (Math.Abs(k.Y + map.Y - at.Y) <= 5))	return null;
			Rectangle	r	= new Rectangle(at.X - ICON_W / 2, at.Y - ICON_H / 2, ICON_W, ICON_H);
			if(!map.Contains(r) || !is_icon(full, r))	return null;
			using(Bitmap b = full.Clone(r, PixelFormat.Format32bppArgb)){
				byte[]	px	= get_pixels(b);
				foreach(icon i in m_icons){
					float[]	v	= new float[i.v.Length];
					if(!normalize(px, ICON_W, 0, 0, i.at, v))	return null;
					double	s	= 0;
					for(int k=0; k<v.Length; k++)	s	+= v[k] * i.v[k];
					if(s >= (i.IsSolid? LEARN_SOLID: LEARN_SAME))	return null;
				}
				Directory.CreateDirectory(MY_PATH);
				b.Save(MY_PATH + name + ".png", ImageFormat.Png);
				add(name, b);
			}
			return name;
		}
		// 화면의 오른쪽 끝에서는 이름이 왼쪽으로 밀려 아이콘의 바로 아래가 아니다. 그때는 이름 위에 있는 아이콘 가운데 높이가 맞는 것이 하나일 때만 그 자리로 한다
		private bool snap(string city, Rectangle map, int width, string name, ref Point at)
		{
			int	w	= 0;
			foreach(char c in name)	w	+= (c < 128)? 8: 16;
			if(at.X - TIP_X + w < width - 24)	return true;
			List<Point>	hit	= new List<Point>();
			foreach(List<Point> l in Find(city).Values)	foreach(Point k in l){
				if((Math.Abs(k.Y + map.Y - at.Y) <= 5) && (k.X + map.X >= at.X - 5) && (k.X + map.X <= at.X + w))	hit.Add(k);
			}
			if(hit.Count == 0)	return false;
			int	y	= at.Y - map.Y;
			hit.Sort(delegate(Point a, Point b){	return Math.Abs(a.Y - y).CompareTo(Math.Abs(b.Y - y));	});
			if((hit.Count > 1) && (Math.Abs(hit[1].Y - y) - Math.Abs(hit[0].Y - y) < 3))	return false;		// 높이로도 가릴 수 없다
			at	= new Point(hit[0].X + map.X, hit[0].Y + map.Y);
			return true;
		}
		// 뜬 이름과 그 아이콘의 가운데(화면의 픽셀)
		static public string ReadTip(Bitmap full, Rectangle map, Utility.WinOcr ocr, ref int last, out Point icon_at)
		{
			icon_at	= Point.Empty;
			// 새하얀 글자가 어두운 바탕 위에 있는 줄을 찾는다
			int	x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1, count = 0, sum = 0;
			List<Point>	dots	= new List<Point>();
			for(int y=map.Y+4; y<map.Bottom-4; y++)	for(int x=map.X+4; x<map.Right-4; x++){
				if(!is_white(full.GetPixel(x, y)))	continue;
				// 이름의 바탕은 어둡다. 아이콘의 흰 점과 가른다
				int	dark	= 0;
				for(int d=1; d<=9; d++){
					if(is_back(full.GetPixel(x, y - Math.Min(d + 5, y - map.Y))))	dark++;
					if(is_back(full.GetPixel(x, Math.Min(map.Bottom - 1, y + d + 5))))	dark++;
				}
				if(dark < 6)	continue;
				dots.Add(new Point(x, y));
			}
			// 바로 위의 아이콘에도 흰 점이 있다(교회의 창문). 줄이 끊긴 곳에서 나눠 점이 가장 많은 묶음만 글자로 본다
			List<Point>	text_dots	= new List<Point>(), part = new List<Point>();
			foreach(Point p in dots){		// 위에서부터 담겨 있다
				if((part.Count > 0) && (p.Y - part[part.Count - 1].Y > 2))	part	= new List<Point>();
				part.Add(p);
				if(part.Count > text_dots.Count)	text_dots	= part;
			}
			// 같은 높이에 있는 다른 아이콘의 흰 점(조선소의 돛)도 가로로 끊어 뺀다
			List<Point>	row	= new List<Point>(text_dots);
			row.Sort(delegate(Point a, Point b){	return a.X.CompareTo(b.X);	});
			text_dots	= new List<Point>();
			part		= new List<Point>();
			foreach(Point p in row){
				if((part.Count > 0) && (p.X - part[part.Count - 1].X > 20))	part	= new List<Point>();
				part.Add(p);
				if(part.Count > text_dots.Count)	text_dots	= part;
			}
			foreach(Point p in text_dots){
				count++;
				x0	= Math.Min(x0, p.X);	x1	= Math.Max(x1, p.X);	y0	= Math.Min(y0, p.Y);	y1	= Math.Max(y1, p.Y);
				sum	= unchecked(sum * 31 + p.X * 977 + p.Y);
			}
			if((count < 20) || (y1 - y0 > 22) || (x1 - x0 > 150))	return null;
			if(x1 > map.Right - 24){		// 이름이 지도의 오른쪽 밖으로 이어진다("파르네제 공작저택")
				for(int x=map.Right-4; (x<full.Width-1) && (x<=x1+20) && (x<=x0+220); x++){
					for(int y=y0; y<=y1; y++)	if(is_white(full.GetPixel(x, y))){	x1	= x;	break;	}
				}
			}
			if(sum == last)	return null;		// 같은 이름은 한 번만 읽는다
			last	= sum;
			Rectangle	area	= Rectangle.Intersect(new Rectangle(x0 - 8, y0 - 6, x1 - x0 + 17, y1 - y0 + 13), new Rectangle(0, 0, full.Width, full.Height));
			Point	cell;
			string	exact	= gvo_text_match.ReadGameText(full, new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1), out cell);
			if((exact != null) && (exact.Replace(" ", "").Length >= 2) && (exact.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)){
				icon_at	= new Point(cell.X + TIP_X, cell.Y + TIP_Y);
				return exact;
			}
			using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb)){
				foreach(int scale in new int[]{ 3, 4, 2 }){
					string	text	= "";
					using(Bitmap big = Utility.WinOcr.Enlarge(crop, scale, 40)){
						foreach(Utility.WinOcr.Line l in ocr.Read(big))	text	+= l.text;
					}
					text	= text.Trim();
					if(text.Replace(" ", "").Length < 2)	continue;
					// 같은 글꼴로 그려 맞는 것만 받는다. 이름의 앞부분만 읽은 것을 거르게 글자가 끝나는 자리도 맞아야 한다
					Point	at;
					foreach(string s in new string[]{ text, text.Replace(" ", ""), gvo_text_match.FixHangul(full, area, text.Replace(" ", "")) }){
						if(String.IsNullOrEmpty(s) || (s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) || (s.IndexOf('\t') >= 0) || !gvo_text_match.FindText(full, area, s, out at))	continue;
						int	w	= 0;
						foreach(char c in s)	w	+= (c < 128)? 8: 16;
						if((Math.Abs(at.X + w - 1 - x1) > 7) || (Math.Abs(at.X - x0) > 7))	continue;		// 뒷부분만 읽은 것도 거른다
						icon_at	= new Point(at.X + TIP_X, at.Y + TIP_Y);
						return s;
					}
				}
			}
			return null;
		}
		private const int	TIP_X	= -1, TIP_Y = -21;		// 글자 칸의 왼쪽 위에서 아이콘의 가운데까지
		static private bool is_white(Color c){	return (c.R > 235) && (c.G > 235) && (c.B > 235);	}
		static private bool is_back(Color c){	return c.R + c.G + c.B < 340;	}		// 바탕이 비쳐 밝은 길 위에서는 밝고 밭 위에서는 붉다(아테네의 저택, 2027-01-02)

		/*-------------------------------------------------------------------------
		 할 일의 글에서 갈 건물을 나온 순서대로. 줄마다 하나("서고, 학자와 4번 대화" → 서고)
		---------------------------------------------------------------------------*/
		static private readonly string[][]	OTHER	= {		// 글의 말, 건물의 그림, 보일 이름
			new string[]{ "사제", "교회", "교회" }, new string[]{ "성당", "교회", "교회" }, new string[]{ "학자", "서고", "서고" }, new string[]{ "사서", "서고", "서고" }, new string[]{ "주점", "휴게소", "주점" }, new string[]{ "술집", "휴게소", "주점" },
			new string[]{ "여급", "휴게소", "주점" }, new string[]{ "대장장이", "대장간", "대장간" }, new string[]{ "공방", "대장간", "대장간" }, new string[]{ "조선공", "조선소", "조선소" },
			new string[]{ "모험조합", "모험가조합", "모험가조합" }, new string[]{ "해양가조합", "해양조합", "해양조합" },
		};
		static private readonly string[]	MANY	= { "항구", "저택" };		// 한 도시에 여럿이라 어느 것인지 알 수 없다
		/// <summary>건물의 그림 이름과 보일 이름</summary>
		/*-------------------------------------------------------------------------
		 마우스를 올려 본 건물의 온전한 이름과 자리(사용자 요청 2027-01-01: 어느 저택, 어느 교회인지 정확히). 도시마다 기억한다
		 temp\town_places.txt: 도시<탭>이름<탭>x<탭>y (지도 그림의 픽셀). 게임 창이 둘이면 함께 쓴다
		---------------------------------------------------------------------------*/
		static private readonly string	PLACES_FNAME	= def.SEAROUTE_PATH + "town_places.txt";
		static private readonly object	m_places_lock	= new object();
		static private Dictionary<string, Dictionary<string, Point>>	m_places;
		static private void load_places()
		{
			if(m_places != null)	return;
			m_places	= new Dictionary<string, Dictionary<string, Point>>();
			try{
				foreach(string l in safe_file.ReadLines(PLACES_FNAME)){
					string[]	a	= l.Split('\t');
					int			x, y;
					if((a.Length < 4) || !int.TryParse(a[2], out x) || !int.TryParse(a[3], out y))	continue;
					if(!m_places.ContainsKey(a[0]))	m_places[a[0]]	= new Dictionary<string, Point>();
					m_places[a[0]][a[1]]	= new Point(x, y);
				}
			}catch(Exception ex){
				safe_file.MarkUnread(PLACES_FNAME);
				Console.WriteLine(ex.ToString());
			}
		}
		static private bool remember(string city, string name, Point at, bool is_many)
		{
			if((at.X < 0) || (at.Y < 0) || (at.X >= gvo_map_reader.TOWN_MAP.Width) || (at.Y >= gvo_map_reader.TOWN_MAP.Height))	return false;
			lock(m_places_lock){
				load_places();
				Dictionary<string, Point>	d;
				if(!m_places.TryGetValue(city, out d))	d	= m_places[city]	= new Dictionary<string, Point>();
				// 이름이 같은 건물이 둘이면(교회) 뒤의 것에 번호를 붙인다
				string	key	= name;
				bool	is_twin	= is_many || (name == CHURCH) || d.ContainsKey(name + "#2");		// 그림으로는 하나만 찾았어도 둘일 수 있다
				for(int i=2; d.ContainsKey(key); i++){
					if(is_near(d[key], at))	return false;		// 이미 안다
					if(!is_twin || is_same(d[key], at))	break;		// 하나뿐인 건물이면 새로 본 자리로 고친다(사용자 요청 2027-01-02)
					key	= name + "#" + i.ToString();
				}
				d[key]	= at;
				try{
					List<string>	lines	= new List<string>();
					foreach(KeyValuePair<string, Dictionary<string, Point>> c in m_places)	foreach(KeyValuePair<string, Point> p in c.Value)	lines.Add(c.Key + "\t" + p.Key + "\t" + p.Value.X.ToString() + "\t" + p.Value.Y.ToString());
					safe_file.WriteLines(PLACES_FNAME, lines);
				}catch(Exception ex){
					Console.WriteLine(ex.ToString());
				}
				return true;
			}
		}
		/*-------------------------------------------------------------------------
		 도시 지도와 함께 건물의 표를 저장한다(사용자 요청 2027-01-01): temp\townmaps\도시.txt 에 종류<탭>이름<탭>x<탭>y(지도 그림의 픽셀).
		 이름은 마우스를 올려 본 것만 안다. 어느 그림에도 들지 않는 곳은 종류가 "그 밖"이다. 읽지는 않는다
		---------------------------------------------------------------------------*/
		static private void save_table(string city, Dictionary<string, List<Point>> spots)
		{
			List<KeyValuePair<string, Point>>	left	= new List<KeyValuePair<string, Point>>(get_places(city));
			List<string>	lines	= new List<string>();
			lines.Add("#종류\t이름\tx\ty");
			foreach(KeyValuePair<string, List<Point>> k in spots)	foreach(Point p in k.Value){
				int		i	= left.FindIndex(delegate(KeyValuePair<string, Point> n){	return is_near(n.Value, p);	});
				lines.Add(k.Key + "\t" + ((i < 0)? "": left[i].Key.Split('#')[0]) + "\t" + p.X.ToString() + "\t" + p.Y.ToString());
				if(i >= 0)	left.RemoveAt(i);
			}
			foreach(KeyValuePair<string, Point> n in left)	lines.Add("그 밖\t" + n.Key.Split('#')[0] + "\t" + n.Value.X.ToString() + "\t" + n.Value.Y.ToString());
			try{
				lock(m_places_lock)	safe_file.WriteLines(Path.ChangeExtension(field_maps.GetMyFileName(city), ".txt"), lines);
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}
		private const string	CHURCH	= "교회";		// 한 도시에 둘이 있기도 하다(초록 지붕, 빨간 지붕)
		static private bool is_same(Point a, Point b){	return (Math.Abs(a.X - b.X) <= 15) && (Math.Abs(a.Y - b.Y) <= 15);	}		// 다른 건물일 수 없게 가깝다(그림의 크기가 14x15)
		static private bool is_near(Point a, Point b){	return (Math.Abs(a.X - b.X) <= 7) && (Math.Abs(a.Y - b.Y) <= 7);	}
		/// <summary>기억한 온전한 이름의 자리.</summary>
		static private Dictionary<string, Point> get_places(string city)
		{
			lock(m_places_lock){
				load_places();
				Dictionary<string, Point>	d;
				return m_places.TryGetValue(city, out d)? new Dictionary<string, Point>(d): new Dictionary<string, Point>();
			}
		}
		// 찾은 건물에 기억한 이름을 더한다. 교회 그림인데 다른 이름으로 아는 곳은 "교회"에서 뺀다
		static private Dictionary<string, List<Point>> with_places(string city, Dictionary<string, List<Point>> spots)
		{
			Dictionary<string, List<Point>>	res	= new Dictionary<string, List<Point>>();
			Dictionary<string, Point>		known	= get_places(city);
			foreach(KeyValuePair<string, List<Point>> k in spots){
				List<Point>	at	= new List<Point>(k.Value);
				if(at.Count > 1)	at.RemoveAll(delegate(Point p){
					foreach(KeyValuePair<string, Point> n in known)	if(is_near(n.Value, p) && (n.Key.Split('#')[0].Replace(" ", "") != k.Key))	return true;
					return false;
				});
				res[k.Key]	= (at.Count > 0)? at: new List<Point>(k.Value);
			}
			foreach(KeyValuePair<string, Point> n in known){
				string	name	= n.Key.Split('#')[0];
				if((Array.IndexOf(MANY, name) >= 0))	continue;
				// 그림으로 찾은 것보다 사람이 마우스를 올려 본 자리가 먼저다(사용자 요청 2027-01-02)
				// 교회처럼 둘일 수 있는 것은 그 자리의 것만 바꾸고 다른 하나는 둔다
				bool	is_twin	= (name == CHURCH) || known.ContainsKey(name + "#2");
				if(!res.ContainsKey(name) || (!is_twin && (res[name].Count <= 1)))	res[name]	= new List<Point>();
				if(is_twin)	res[name].RemoveAll(delegate(Point p){	return is_same(p, n.Value);	});
				if(!res[name].Exists(delegate(Point p){	return is_near(p, n.Value);	}))	res[name].Add(n.Value);
			}
			return res;
		}
		public const string	GATE	= "문지기";
		/// <summary>"문지기(아테네 서쪽)" → 아테네 서쪽. 문지기가 아니거나 어디로 가는지 모르면 ""</summary>
		static public string GateTo(string name)
		{
			return (name.StartsWith(GATE + "(", StringComparison.Ordinal) && name.EndsWith(")", StringComparison.Ordinal))? name.Substring(GATE.Length + 1, name.Length - GATE.Length - 2).Trim(): "";
		}
		/// <summary>field 로 나가는 문지기의 이름. 모르면 null</summary>
		static public string FindGate(ICollection<string> names, string field)
		{
			foreach(string n in names)	if((GateTo(n) != "") && (GateTo(n).Replace(" ", "") == field.Replace(" ", "")))	return n;
			return null;
		}
		static private readonly string[]	BUILDINGS	= { "저택", "집무실", "사무소", "교회", "성당", "사원", "모스크", "수도원", "왕궁", "궁전", "궁", "성", "관저", "여관", "상관", "조합", "서고", "주점", "휴게소", "은행", "조선소", "교역소", "도구점", "대장간", "관리국", "본부", "사령부" };
		/// <summary>할 일의 글이 가리키는 건물의 이름("마르티넹고 저택(아테네), 기사 마르티넹고와 대화" → 마르티넹고 저택). 건물이 아니면 ""</summary>
		static public string PlaceOf(string step, string city)
		{
			int		at	= step.IndexOf(',');
			if(at <= 0)	return "";
			string	r	= System.Text.RegularExpressions.Regex.Replace(step.Substring(0, at), @"\([^)]*\)", "").Trim();
			if((city != "") && r.StartsWith(city + " ", StringComparison.Ordinal))	r	= r.Substring(city.Length + 1).Trim();
			return Array.Exists(BUILDINGS, delegate(string b){	return r.EndsWith(b, StringComparison.Ordinal);	})? r: "";
		}
		static public List<KeyValuePair<string, string>> FromNote(string note, ICollection<string> names)
		{
			List<KeyValuePair<string, string>>	res	= new List<KeyValuePair<string, string>>();
			foreach(string raw in (note ?? "").Split('\n')){
				string	line	= raw.Replace(" ", "");
				int		best	= int.MaxValue, len = 0;
				KeyValuePair<string, string>	found	= new KeyValuePair<string, string>();
				Action<string, string, string>	look	= delegate(string word, string name, string label){
					int	at	= line.IndexOf(word, StringComparison.Ordinal);
					if((at < 0) || (at > best) || ((at == best) && (word.Length <= len)) || !names.Contains(name))	return;
					best	= at;
					len		= word.Length;
					found	= new KeyValuePair<string, string>(name, label);
				};
				foreach(string n in names)	if((Array.IndexOf(MANY, n) < 0) || (find_side(line, n) != ""))	look(n.Replace(" ", ""), n, n);
				foreach(string[] o in OTHER)	look(o[0], o[1], o[2]);
				if((found.Key != null) && !res.Exists(delegate(KeyValuePair<string, string> x){	return x.Key == found.Key;	}))	res.Add(found);
			}
			return res;
		}

		// "서쪽 교회", "북쪽에 있는 저택"의 방향. 없으면 ""
		static private string find_side(string line, string name)
		{
			System.Text.RegularExpressions.Match	m	= System.Text.RegularExpressions.Regex.Match(line.Replace(" ", ""), "(북서|북동|남서|남동|동|서|남|북)쪽(?:에있는|의)?" + System.Text.RegularExpressions.Regex.Escape(name.Replace(" ", "")));
			return m.Success? m.Groups[1].Value: "";
		}
		/// <summary>같은 건물이 여럿이면 글의 방향에 맞는 하나. 방향이 없으면 모두</summary>
		static public List<Point> Choose(string line, string name, List<Point> at)
		{
			string	side	= find_side(line, name);
			if((side == "") || (at.Count < 2))	return at;
			int		vx	= (side.IndexOf('동') >= 0)? 1: (side.IndexOf('서') >= 0)? -1: 0, vy = (side.IndexOf('남') >= 0)? 1: (side.IndexOf('북') >= 0)? -1: 0;
			Point	best	= at[0];
			foreach(Point p in at)	if(p.X * vx + p.Y * vy > best.X * vx + best.Y * vy)	best	= p;
			List<Point>	res	= new List<Point>();
			res.Add(best);
			return res;
		}
		/// <summary>화면에서 읽은 것. 지도의 자리는 게임 화면에 대한 비율이다. 그 지도가 안 보이면 폭이 0</summary>
		public class view
		{
			public string		city	= "";
			public RectangleF	big, mini;
			public Dictionary<string, List<Point>>	spots;
			public List<Point>	people;		// 게임이 지도에 찍어 준 퀘스트 인물의 자리. 지도를 펼치지 않았으면 null
		}
		/*-------------------------------------------------------------------------
		 퀘스트에서 만날 사람을 게임이 지도에 하늘색 사람으로 찍어 준다(사용자의 화면 2027-01-01. 이야기를 마치면 없어진다)
		 몸통은 같은 하늘색의 8x7 쯤 되는 덩어리다
		---------------------------------------------------------------------------*/
		static public List<Point> FindPeople(Bitmap full, Rectangle map)
		{
			List<Point>	res	= new List<Point>();
			map	= Rectangle.Intersect(map, new Rectangle(0, 0, full.Width, full.Height));
			bool[,]	on	= new bool[map.Width, map.Height];
			for(int y=0; y<map.Height; y++)	for(int x=0; x<map.Width; x++){
				Color	c	= full.GetPixel(map.X + x, map.Y + y);
				on[x, y]	= (c.B > 190) && (c.G > 170) && (c.R < 130) && (c.B - c.R > 90);
			}
			for(int y=0; y<map.Height; y++)	for(int x=0; x<map.Width; x++){
				if(!on[x, y])	continue;
				int				count	= 0, x0 = x, x1 = x, y0 = y, y1 = y;
				Queue<Point>	q	= new Queue<Point>();
				on[x, y]	= false;
				q.Enqueue(new Point(x, y));
				while(q.Count > 0){
					Point	p	= q.Dequeue();
					count++;
					x0	= Math.Min(x0, p.X);	x1	= Math.Max(x1, p.X);	y0	= Math.Min(y0, p.Y);	y1	= Math.Max(y1, p.Y);
					for(int dy=-1; dy<=1; dy++)	for(int dx=-1; dx<=1; dx++){
						int	nx	= p.X + dx, ny = p.Y + dy;
						if((nx < 0) || (ny < 0) || (nx >= map.Width) || (ny >= map.Height) || !on[nx, ny])	continue;
						on[nx, ny]	= false;
						q.Enqueue(new Point(nx, ny));
					}
				}
				int	w	= x1 - x0 + 1, h = y1 - y0 + 1;
				if((w >= 6) && (w <= 11) && (h >= 5) && (h <= 15) && (count * 10 >= w * h * 6))	res.Add(new Point((x0 + x1) / 2, (y0 + y1) / 2));
			}
			return res;
		}
		public view Read(Bitmap full, string city, Rectangle map)
		{
			view	v	= new view();
			v.city	= city;
			v.spots	= with_places(city, Find(city));
			if(v.spots.Count == 0)	return v;
			v.big	= rate(map, full);
			if(map.Width > 0)	v.people	= FindPeople(full, map);
			if(IsMini(full))	v.mini	= rate(new Rectangle(full.Width + MINI.X, full.Height + MINI.Y, MINI.Width, MINI.Height), full);
			return v;
		}
		static private RectangleF rate(Rectangle r, Bitmap b)
		{
			return new RectangleF((float)r.X / b.Width, (float)r.Y / b.Height, (float)r.Width / b.Width, (float)r.Height / b.Height);
		}
	}
}
