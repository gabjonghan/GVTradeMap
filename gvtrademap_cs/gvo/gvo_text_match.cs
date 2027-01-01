/*-------------------------------------------------------------------------

 게임 화면의 글자를 그림으로 맞춘다
 게임의 글자는 굴림 14 픽셀(윤곽을 다듬지 않은 것)이다(2026-12-25 에 구입·매각 창의 품목 이름으로 확인:
 굴림으로 그린 점이 모두 화면의 글자 위에 놓였다). 이름이 정해진 목록 안에 있으므로, 후보를 같은 글꼴로
 그려 화면의 밝은 점과 겹쳐 보면 글자 인식보다 정확하다(두 글자 이름, ㅁ·ㅇ 처럼 닮은 글자).

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace gvtrademap_cs
{
	static public class gvo_text_match
	{
		public const string	FONT_NAME	= "굴림";
		public const float	FONT_PIXELS	= 14;

		// 그린 글자. 점이 있는 범위만 잘라 둔다
		public class glyphs
		{
			public string	text;
			public int		width, height;
			public bool[,]	on;
			public int		count;
			public int		left, top;		// 글자 칸의 왼쪽 위에서 첫 점까지
		}
		static private object						s_sync	= new object();
		static private Dictionary<string, glyphs>	s_cache	= new Dictionary<string, glyphs>();
		static private Font							s_font, s_font_fixed;

		static public glyphs Render(string text)
		{
			lock(s_sync){
				glyphs	g;
				if(s_cache.TryGetValue(text, out g))	return g;
				if(s_font == null)	s_font	= new Font(FONT_NAME, FONT_PIXELS, FontStyle.Regular, GraphicsUnit.Pixel);
				g	= render(text, s_font);
				s_cache[text]	= g;
				return g;
			}
		}
		static private glyphs render(string text, Font font)
		{
			int	w	= Math.Max(16, text.Length * 16 + 8), h	= 24;
			glyphs	r	= new glyphs();
			r.text	= text;
			using(Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb)){
				using(Graphics g = Graphics.FromImage(bmp)){
					g.Clear(Color.Black);
					TextRenderer.DrawText(g, text, font, new Point(2, 2), Color.White, Color.Black, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
				}
				int	x0	= w, y0	= h, x1	= -1, y1	= -1;
				bool[,]	all	= new bool[w, h];
				for(int y=0; y<h; y++){
					for(int x=0; x<w; x++){
						all[x, y]	= bmp.GetPixel(x, y).G > 128;
						if(!all[x, y])	continue;
						if(x < x0)	x0	= x;
						if(x > x1)	x1	= x;
						if(y < y0)	y0	= y;
						if(y > y1)	y1	= y;
					}
				}
				if(x1 < 0){	r.on	= new bool[1, 1];	r.width	= 1;	r.height	= 1;	return r;	}
				r.left		= x0 - 2;	r.top	= y0 - 2;
				r.width		= x1 - x0 + 1;
				r.height	= y1 - y0 + 1;
				r.on		= new bool[r.width, r.height];
				for(int y=0; y<r.height; y++){
					for(int x=0; x<r.width; x++){
						r.on[x, y]	= all[x0 + x, y0 + y];
						if(r.on[x, y])	r.count++;
					}
				}
			}
			return r;
		}

		/*-------------------------------------------------------------------------
		 화면의 한 줄(밝은 점)에서 후보 가운데 맞는 이름을 찾는다
		 on: 밝은 점. 줄의 왼쪽 위 글자가 시작하는 곳 둘레에서 조금씩 옮겨 가며 겹쳐 본다
		 맞는 것이 없거나 둘이 비슷하게 맞으면 null
		---------------------------------------------------------------------------*/
		static public string Match(bool[,] on, string[] names)
		{
			int	w	= on.GetLength(0), h	= on.GetLength(1);
			// 글자가 있는 범위
			int	x0	= w, y0	= h, x1	= -1, y1	= -1, count	= 0;
			for(int y=0; y<h; y++){
				for(int x=0; x<w; x++){
					if(!on[x, y])	continue;
					count++;
					if(x < x0)	x0	= x;
					if(x > x1)	x1	= x;
					if(y < y0)	y0	= y;
					if(y > y1)	y1	= y;
				}
			}
			if(count < 8)	return null;
			// 열마다의 점 수(그 열부터 오른쪽의 합). 글자 왼쪽에 아이콘 테두리 같은 밝은 것이 있어도
			// 글자가 시작하는 곳부터만 세려고 쓴다
			int[]	right_sum	= new int[w + 1];
			for(int x=w-1; x>=0; x--){
				int	c	= 0;
				for(int y=0; y<h; y++){
					if(on[x, y])	c++;
				}
				right_sum[x]	= right_sum[x + 1] + c;
			}
			const int	SLIDE_X	= 36;		// 글자가 시작할 수 있는 범위(줄의 왼쪽 끝에서)
			string	best	= null;
			double	best_score	= 0, second	= 0;
			foreach(string name in names){
				double	score	= 0;
				foreach(glyphs g in new glyphs[]{ RenderGame(name), Render(name) }){
				if((g.count < 8) || (g.height > h))	continue;
				for(int ox=0; (ox<=SLIDE_X) && (ox+g.width<=w); ox++){
					if(right_sum[ox] == right_sum[ox + 1])	continue;		// 그린 글자의 첫 열에는 점이 있다. 화면의 이 열이 비었으면 아니다
					int	screen	= right_sum[Math.Max(0, ox - 1)];		// 이 자리부터 오른쪽에 있는 화면의 점
					if(screen < g.count * 0.9)	break;
					if(screen > g.count * 2)	continue;				// 화면의 글이 훨씬 길다
					for(int oy=0; oy+g.height<=h; oy++){
						int	hit	= 0, miss	= 0, miss_max	= g.count / 10;
						for(int y=0; (y<g.height) && (miss<=miss_max); y++){
							for(int x=0; x<g.width; x++){
								if(!g.on[x, y])	continue;
								if(on[ox + x, oy + y])	hit++;
								else					miss++;
							}
						}
						if(miss > miss_max)	continue;		// 그린 점의 대부분이 화면에 있어야 한다
						// 겹친 점 / (그린 점 + 화면의 점 - 겹친 점). 화면에만 있는 점이 많으면(더 긴 이름) 낮아진다
						double	sc	= hit / (double)(g.count + screen - hit);
						if(sc > score)	score	= sc;
					}
				}
				}
				if(score > best_score){	second	= best_score;	best_score	= score;	best	= name;	}
				else if(score > second)	second	= score;
			}
			if((best == null) || (best_score < 0.55) || (best_score - second < 0.05))	return null;
			return best;
		}

		/*-------------------------------------------------------------------------
		 글자 인식이 읽은 이름과 한 글자만 다른 이름(칼비 ↔ 칼레) 가운데 화면의 그림과 맞는 것을 고른다
		 다른 이름이 뚜렷이 더 잘 맞을 때만 바꾸고, 가릴 수 없으면 읽은 이름을 그대로 둔다
		---------------------------------------------------------------------------*/
		static public string Distinguish(Bitmap bmp, Rectangle area, string read, string[] names)
		{
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width <= 0) || (area.Height <= 0))	return read;
			List<string>	similar	= new List<string>();
			foreach(string n in names){
				if((n.Length != read.Length) || (n == read))	continue;
				int		diff	= 0;
				for(int i=0; i<n.Length; i++){
					if(n[i] != read[i])	diff++;
				}
				if((diff == 1) && !similar.Contains(n))	similar.Add(n);
			}
			if(similar.Count == 0)	return read;

			bool[,]	on	= new bool[area.Width, area.Height];
			for(int y=0; y<area.Height; y++){
				for(int x=0; x<area.Width; x++){
					Color	c	= bmp.GetPixel(area.X + x, area.Y + y);
					on[x, y]	= Math.Min(c.R, Math.Min(c.G, c.B)) > 200;
				}
			}
			// 도시 이름 줄은 목록의 글자보다 글자 사이가 2 픽셀 넓다. 두 간격으로 견준다
			int		best_score	= Math.Min(get_error(on, Render(read)), get_error(on, RenderGame(read)));
			int		limit		= best_score - 3;		// 획 하나(가 ↔ 카)만큼은 더 잘 맞아야 한다
			string	best		= read;
			foreach(string n in similar){
				int	score	= Math.Min(get_error(on, Render(n)), get_error(on, RenderGame(n)));
				if((score > Render(n).count * 0.3) || (score > limit) || (score >= best_score))	continue;
				best_score	= score;
				best		= n;
			}
			return best;
		}
		// 게임이 쓰는 글자: 고정폭 굴림체의 글자를 한글 16, 숫자·기호·빈칸 8 픽셀 간격으로 놓는다
		// (도시 이름 줄과 시세 창의 캡처로 확인, 2026-12-31. 그냥 굴림으로 그리면 숫자의 모양과 글자 사이가 다르다)
		static public glyphs RenderGame(string text)
		{
			lock(s_sync){
				string	key	= "\t" + text;
				glyphs	r;
				if(s_cache.TryGetValue(key, out r))	return r;
				if(s_font_fixed == null)	s_font_fixed	= new Font("굴림체", FONT_PIXELS, FontStyle.Regular, GraphicsUnit.Pixel);
				List<Point>	dots	= new List<Point>();
				int		pos	= 0;
				foreach(char c in text){
					glyphs	g;
					string	ck	= "\t\t" + c.ToString();
					if(!s_cache.TryGetValue(ck, out g)){
						g	= render(c.ToString(), s_font_fixed);
						s_cache[ck]	= g;
					}
					for(int y=0; y<g.height; y++){
						for(int x=0; x<g.width; x++){
							if(g.on[x, y])	dots.Add(new Point(pos + g.left + x, g.top + y));
						}
					}
					pos	+= (c < 0x100)? 8: 16;
				}
				r		= new glyphs();
				r.text	= text;
				int	x0	= int.MaxValue, y0	= int.MaxValue, x1	= -1, y1	= -1;
				foreach(Point d in dots){
					x0	= Math.Min(x0, d.X);	x1	= Math.Max(x1, d.X);
					y0	= Math.Min(y0, d.Y);	y1	= Math.Max(y1, d.Y);
				}
				if(dots.Count == 0){	x0	= y0	= x1	= y1	= 0;	}
				r.left		= x0;			r.top		= y0;
				r.width		= x1 - x0 + 1;	r.height	= y1 - y0 + 1;
				r.count		= dots.Count;
				r.on		= new bool[r.width, r.height];
				foreach(Point d in dots)	r.on[d.X - x0, d.Y - y0]	= true;
				s_cache[key]	= r;
				return r;
			}
		}
		/*-------------------------------------------------------------------------
		 게임 글꼴의 한 줄을 한 글자씩 그대로 맞춰 읽는다. 글꼴이 늘 같은 점으로 찍히므로 점이 모두 같은 글자를 찾으면 된다
		 (Windows 글자 인식은 "마르티넹고"를 "마르EI벨구"로 읽었다, 2027-01-02). box 는 글자 점을 꼭 맞게 두른 네모.
		 한 글자라도 모르면 null. at 은 첫 글자 칸의 왼쪽 위
		---------------------------------------------------------------------------*/
		static private Dictionary<string, char>	s_cells;
		static private string cell_key(Predicate<Point> is_on, int width)
		{
			char[]	k	= new char[20];
			for(int y=0; y<20; y++){
				int	v	= 0;
				for(int x=0; x<width; x++)	if(is_on(new Point(x, y)))	v	|= 1 << x;
				k[y]	= (char)v;
			}
			return ((width == 8)? "8": "") + new string(k);
		}
		static private Dictionary<string, char> get_cells()
		{
			lock(s_sync){
				if(s_cells != null)	return s_cells;
				if(s_font_fixed == null)	s_font_fixed	= new Font("굴림체", FONT_PIXELS, FontStyle.Regular, GraphicsUnit.Pixel);
				Dictionary<string, char>	r	= new Dictionary<string, char>();
				List<char>	all	= new List<char>();
				for(char c=' '; c<127; c++)	all.Add(c);
				System.Text.Encoding	kr	= System.Text.Encoding.GetEncoding(51949);		// 완성형 한글 2350 자
				for(int a=0xB0; a<=0xC8; a++)	for(int b=0xA1; b<=0xFE; b++)	all.Add(kr.GetString(new byte[]{ (byte)a, (byte)b })[0]);
				foreach(char c in all){
					glyphs	g	= render(c.ToString(), s_font_fixed);
					string	key	= cell_key(delegate(Point p){
						int	x	= p.X - g.left, y = p.Y - g.top;
						return (g.count > 0) && (x >= 0) && (y >= 0) && (x < g.width) && (y < g.height) && g.on[x, y];
					}, (c < 0x100)? 8: 16);
					if(!r.ContainsKey(key))	r[key]	= c;
					if(c != ',')	continue;
					// 게임은 쉼표를 한 픽셀 왼쪽에 찍는다(소유물품 창의 설명에서 확인 2027-01-02)
					key	= cell_key(delegate(Point p){
						int	x	= p.X + 1 - g.left, y = p.Y - g.top;
						return (x >= 0) && (y >= 0) && (x < g.width) && (y < g.height) && g.on[x, y];
					}, 8);
					if(!r.ContainsKey(key))	r[key]	= c;
				}
				return s_cells	= r;
			}
		}
		static public string ReadGameText(Bitmap bmp, Rectangle box, out Point at)
		{
			Dictionary<string, char>	cells	= get_cells();
			Rectangle	area	= Rectangle.Intersect(new Rectangle(box.X - 8, box.Y - 8, box.Width + 32, box.Height + 24), new Rectangle(0, 0, bmp.Width, bmp.Height));
			bool[,]		on		= get_white(bmp, area, 235);
			for(int oy=box.Y-8; oy<=box.Y; oy++)	for(int ox=box.X-8; ox<=box.X; ox++){
				string	text	= "";
				int		x		= ox;
				while(x < box.Right){
					Predicate<Point>	is_on	= delegate(Point p){
						int	px	= x + p.X - area.X, py = oy + p.Y - area.Y;
						return (px >= 0) && (py >= 0) && (px < area.Width) && (py < area.Height) && on[px, py];
					};
					char	c;
					if(cells.TryGetValue(cell_key(is_on, 16), out c))		x	+= 16;
					else if(cells.TryGetValue(cell_key(is_on, 8), out c))	x	+= 8;
					else	break;
					text	+= c;
				}
				if((x < box.Right) || (text.Trim() != text) || (text == ""))	continue;
				at	= new Point(ox, oy);
				return text;
			}
			at	= Point.Empty;
			return null;
		}
		/*-------------------------------------------------------------------------
		 첫 글자 칸의 자리를 아는 한 줄을 읽는다. 둘레 slip 까지 어긋나도 찾는다. 모르는 글자를 만나면 거기까지.
		 어긋난 자리에서 우연히 맞는 것이 없게 가장 길게 읽힌 것을 쓴다
		---------------------------------------------------------------------------*/
		static public string ReadGameLine(Bitmap bmp, Point at, int width, int slip)
		{
			Dictionary<string, char>	cells	= get_cells();
			Rectangle	area	= Rectangle.Intersect(new Rectangle(at.X - slip, at.Y - slip, width + slip * 2 + 16, 20 + slip * 2), new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width <= 0) || (area.Height <= 0))	return "";
			bool[,]		on		= get_white(bmp, area, 235);
			string		best	= "";
			for(int oy=at.Y-slip; oy<=at.Y+slip; oy++)	for(int ox=at.X-slip; ox<=at.X+slip; ox++){
				System.Text.StringBuilder	text	= new System.Text.StringBuilder();
				for(int x=ox; x<ox+width; ){
					Predicate<Point>	is_on	= delegate(Point p){
						int	px	= x + p.X - area.X, py = oy + p.Y - area.Y;
						return (px >= 0) && (py >= 0) && (px < area.Width) && (py < area.Height) && on[px, py];
					};
					char	c;
					if(cells.TryGetValue(cell_key(is_on, 16), out c) && (c != ' '))	x	+= 16;
					else if(cells.TryGetValue(cell_key(is_on, 8), out c))			x	+= 8;
					else	break;
					text.Append(c);
				}
				string	s	= text.ToString().Trim();
				if(s.Length > best.Length)	best	= s;
			}
			return best;
		}
		// 흰 글자만 가려낸다
		static private bool[,] get_white(Bitmap bmp, Rectangle area, int over = 200)
		{
			bool[,]	on	= new bool[area.Width, area.Height];
			for(int y=0; y<area.Height; y++){
				for(int x=0; x<area.Width; x++){
					Color	c	= bmp.GetPixel(area.X + x, area.Y + y);
					on[x, y]	= Math.Min(c.R, Math.Min(c.G, c.B)) > over;
				}
			}
			return on;
		}
		// 내 캐릭터 머리 위의 이름. 초록 글자이거나(2026-12-31) 흰 글자다(새싹이 붙은 캐릭터로 확인 2027-01-01)
		static private bool is_own_green(Color c){	return (c.G > 190) && (c.R < 120) && (c.B < 100);	}
		static public bool FindOwnName(Bitmap bmp, Rectangle area, string text, out Point at)
		{
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
			bool[,]	on	= new bool[Math.Max(0, area.Width), Math.Max(0, area.Height)];
			for(int y=0; y<area.Height; y++){
				for(int x=0; x<area.Width; x++)	on[x, y]	= is_own_green(bmp.GetPixel(area.X + x, area.Y + y));
			}
			return find_text(on, area, text, out at) || find_text(get_white(bmp, area, 244), area, text, out at);		// 밝은 땅과 가르게 새하얀 점만
		}
		// 화면에서 글자의 칸이 시작하는 자리를 찾는다
		static public bool FindText(Bitmap bmp, Rectangle area, string text, out Point at)
		{
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width <= 0) || (area.Height <= 0)){	at	= Point.Empty;	return false;	}
			return find_text(get_white(bmp, area), area, text, out at);
		}
		// 검은 글자(큰 창의 맨 위 하늘색 줄에 나오는 설명)
		static public bool FindDarkText(Bitmap bmp, Rectangle area, string text)
		{
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width <= 0) || (area.Height <= 0))	return false;
			bool[,]	on	= new bool[area.Width, area.Height];
			for(int y=0; y<area.Height; y++){
				for(int x=0; x<area.Width; x++){
					Color	c	= bmp.GetPixel(area.X + x, area.Y + y);
					on[x, y]	= Math.Max(c.R, Math.Max(c.G, c.B)) < 60;
				}
			}
			Point	at;
			return find_text(on, area, text, out at);
		}
		static private bool find_text(bool[,] on, Rectangle area, string text, out Point at)
		{
			at	= Point.Empty;
			glyphs	g	= RenderGame(text);
			if((area.Width < g.width) || (area.Height < g.height) || (g.count <= 0))	return false;
			int		max	= g.count / 12;
			for(int oy=0; oy+g.height<=area.Height; oy++){
				for(int ox=0; ox+g.width<=area.Width; ox++){
					int	bad	= 0;
					for(int y=0; (y<g.height) && (bad<=max); y++){
						for(int x=0; x<g.width; x++){
							if(g.on[x, y] != on[ox + x, oy + y])	bad++;
						}
					}
					if(bad > max)	continue;
					at	= new Point(area.X + ox - g.left, area.Y + oy - g.top);
					return true;
				}
			}
			return false;
		}
		// 글자 한 칸(왼쪽 위가 x, y)이 text 와 어긋난 점의 수. 칸 안의 다른 점도 센다
		static private int cell_error(bool[,] on, int x0, int y0, int width, string text)
		{
			glyphs	g	= RenderGame(text);
			int		bad	= 0;
			for(int y=0; y<20; y++){
				for(int x=0; x<width; x++){
					int		gx	= x - g.left, gy = y - g.top, px = x0 + x, py = y0 + y;
					bool	a	= (g.count > 0) && (gx >= 0) && (gy >= 0) && (gx < g.width) && (gy < g.height) && g.on[gx, gy];
					bool	b	= (px >= 0) && (py >= 0) && (px < on.GetLength(0)) && (py < on.GetLength(1)) && on[px, py];
					if(a != b)	bad++;
				}
			}
			return bad;
		}
		// 8 픽셀 간격의 숫자·기호를 count 자 읽는다. at 은 FindText 와 같은 칸의 왼쪽 위
		static public string ReadCells(Bitmap bmp, Point at, int count, string chars)
		{
			Rectangle	area	= Rectangle.Intersect(new Rectangle(at.X, at.Y, count * 8, 20), new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width < count * 8) || (area.Height < 20))	return "";
			bool[,]	on	= get_white(bmp, area);
			string	r	= "";
			for(int i=0; i<count; i++){
				int		min		= 12;		// 이보다 많이 어긋나면 읽지 못한 것이다
				char	best	= '?';
				foreach(char c in chars){
					int	bad	= cell_error(on, i * 8, 0, 8, c.ToString());
					if(bad < min){	min	= bad;	best	= c;	}
				}
				r	+= best;
			}
			return r;
		}
		// 글자 인식이 비슷한 글자로 잘못 읽은 것(콩이 → 콤이)을 그림으로 고친다. 자모가 하나만 다른 글자를 견준다
		static public string FixHangul(Bitmap bmp, Rectangle area, string text)
		{
			Point	at;
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
			if(!FindText(bmp, area, text, out at))	return text;
			bool[,]	on	= get_white(bmp, area);
			char[]	r	= text.ToCharArray();
			int		x	= at.X - area.X, y = at.Y - area.Y;
			for(int i=0; i<r.Length; i++){
				int	code	= r[i] - 0xAC00;
				if((code >= 0) && (code < 11172)){
					int	min	= cell_error(on, x, y, 16, r[i].ToString());
					if(min > 0){
						int	a	= code / 588, b = code / 28 % 21, c = code % 28;
						for(int k=0; k<19+21+28; k++){
							int		n	= (k < 19)? k * 588 + b * 28 + c: (k < 40)? a * 588 + (k - 19) * 28 + c: a * 588 + b * 28 + (k - 40);
							char	ch	= (char)(0xAC00 + n);
							int		bad	= cell_error(on, x, y, 16, ch.ToString());
							if(bad < min){	min	= bad;	r[i]	= ch;	}
						}
					}
				}
				x	+= (text[i] < 0x100)? 8: 16;
			}
			return new string(r);
		}
		static private bool is_beside(glyphs g, int x, int y)
		{
			return ((x > 0) && g.on[x - 1, y]) || ((x < g.width - 1) && g.on[x + 1, y]) || ((y > 0) && g.on[x, y - 1]) || ((y < g.height - 1) && g.on[x, y + 1]);
		}
		// 글자 칸의 왼쪽 위가 at 인 줄에서 후보 가운데 같은 것(가장 긴 것). 자리를 알아 MatchText 보다 훨씬 빠르다
		static public string MatchAt(Bitmap bmp, Point at, string[] names)
		{
			Rectangle	area	= Rectangle.Intersect(new Rectangle(at.X, at.Y, 260, 20), new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width < 20) || (area.Height < 20))	return null;
			// 글자는 새하얗고 검은 테두리가 있다. 글자의 점과 거기에 붙은 점만 본다(밝은 구름 앞에서는 배경도 희다)
			int[,]	v		= new int[area.Width, area.Height];
			for(int y=0; y<area.Height; y++){
				for(int x=0; x<area.Width; x++){
					Color	c	= bmp.GetPixel(area.X + x, area.Y + y);
					v[x, y]	= Math.Min(c.R, Math.Min(c.G, c.B));
				}
			}
			string	best	= null;
			foreach(string n in names){
				if((best != null) && (n.Length <= best.Length))	continue;
				glyphs	g	= RenderGame(n);
				int		limit	= g.count / 12;
				bool	is_hit	= false;
				for(int oy=Math.Max(0, g.top-2); (oy<=g.top+2) && (oy+g.height<=area.Height) && !is_hit; oy++){
					for(int ox=Math.Max(0, g.left-2); (ox<=g.left+2) && (ox+g.width<=area.Width) && !is_hit; ox++){
						int	bad	= 0;
						for(int y=0; (y<g.height) && (bad<=limit); y++){
							for(int x=0; x<g.width; x++){
								if(g.on[x, y]? (v[ox + x, oy + y] < 245): (is_beside(g, x, y) && (v[ox + x, oy + y] > 200)))	bad++;
							}
						}
						is_hit	= bad <= limit;
					}
				}
				if(is_hit)	best	= n;
			}
			return best;
		}
		// 줄이 pitch 픽셀마다 되풀이되는 목록에서 첫 글자 줄의 위쪽(area 의 위에서 몇 픽셀, 0 ~ pitch-1). 글자가 없으면 -1
		// 목록의 막대를 끌면 줄이 픽셀 단위로 어긋난다(사용자 지적 2027-01-01)
		static public int FindRowTop(Bitmap bmp, Rectangle area, int pitch, int height)
		{
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width <= 0) || (area.Height < pitch))	return -1;
			bool[,]	on		= get_white(bmp, area);
			int[]	sum		= new int[pitch];
			int		total	= 0;
			for(int y=0; y<area.Height; y++)	for(int x=0; x<area.Width; x++)	if(on[x, y]){	sum[y % pitch]++;	total++;	}
			if(total < 10)	return -1;
			// 글자 높이만큼의 띠에 점이 가장 많이 드는 자리. 똑같은 자리가 이어지면 그 가운데
			int[]	band	= new int[pitch];
			int		max		= 0, at = 0;
			for(int k=0; k<pitch; k++){
				for(int j=0; j<height; j++)	band[k]	+= sum[(k + j) % pitch];
				if(band[k] > max){	max	= band[k];	at	= k;	}
			}
			int		a	= at, b = at;
			while((b - a < pitch) && (band[(a - 1 + pitch) % pitch] == max))	a	= (a - 1 + pitch) % pitch + ((a == 0)? -pitch: 0);
			while((b - a < pitch) && (band[(b + 1) % pitch] == max))			b++;
			return ((a + b) / 2 % pitch + pitch) % pitch;
		}
		/*-------------------------------------------------------------------------
		 한 줄에 그 말만 있을 때 가장 똑같은 것. 줄 전체를 견주므로 앞부분만 같은 이름과 헷갈리지 않는다
		 at 은 글자 칸의 왼쪽 위(±2). 후보가 수천 개여도 글자의 점 수로 먼저 거른다. 없으면 null
		---------------------------------------------------------------------------*/
		static public string MatchLine(Bitmap bmp, Point at, int width, List<string> names, int part = 12)
		{
			Rectangle	area	= Rectangle.Intersect(new Rectangle(at.X - 2, at.Y - 2, width, 22), new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width < 20) || (area.Height < 20))	return null;
			bool[,]	on		= get_white(bmp, area);
			int		total	= 0, x0 = area.Width, x1 = -1, y0 = area.Height, y1 = -1;
			for(int y=0; y<area.Height; y++)	for(int x=0; x<area.Width; x++)	if(on[x, y]){
				total++;
				x0	= Math.Min(x0, x);	x1	= Math.Max(x1, x);	y0	= Math.Min(y0, y);	y1	= Math.Max(y1, y);
			}
			if(total < 10)	return null;
			string	best	= null;
			int		min		= int.MaxValue;
			foreach(string n in names){
				glyphs	g	= RenderGame(n);
				int		gw		= g.width, count = g.count;
				if(gw > area.Width - x0){
					// 칸보다 긴 이름은 게임에서도 칸의 끝에서 잘린다. 보이는 데까지만 견준다
					gw		= area.Width - x0;
					count	= 0;
					for(int y=0; y<g.height; y++)	for(int x=0; x<gw; x++)	if(g.on[x, y])	count++;
				}
				int		limit	= Math.Min(count / part, min - 1);
				if((Math.Abs(count - total) > limit) || (Math.Abs(gw - (x1 - x0 + 1)) > 2) || (Math.Abs(g.height - (y1 - y0 + 1)) > 2))	continue;
				for(int oy=y0-1; oy<=y0+1; oy++)	for(int ox=x0-1; ox<=x0+1; ox++){
					int	bad	= 0, hit = 0;
					for(int y=0; (y<g.height) && (bad<=limit); y++)	for(int x=0; x<gw; x++){
						int		px	= ox + x, py = oy + y;
						bool	b	= (px >= 0) && (py >= 0) && (px < area.Width) && (py < area.Height) && on[px, py];
						if(b)	hit++;
						if(b != g.on[x, y])	bad++;
					}
					bad	+= total - hit;		// 글자 밖에 남은 점
					if(bad > limit)	continue;
					best	= n;
					min		= bad;
					limit	= bad - 1;
				}
			}
			return best;
		}
		// 정해진 말 가운데 화면의 글자와 같은 것(가장 긴 것). 없으면 null
		static public string MatchText(Bitmap bmp, Rectangle area, string[] names)
		{
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width <= 0) || (area.Height <= 0))	return null;
			bool[,]	on		= get_white(bmp, area);
			string	best	= null;
			foreach(string n in names){
				glyphs	g	= RenderGame(n);
				if((g.width > area.Width) || (g.height > area.Height) || (get_error(on, g) > g.count / 12))	continue;
				if((best == null) || (n.Length > best.Length))	best	= n;
			}
			return best;
		}
		// 그린 글자와 가장 잘 겹치는 자리에서 어긋난 점의 수(0 이면 똑같다)
		static private int get_error(bool[,] on, glyphs g)
		{
			int	w	= on.GetLength(0), h	= on.GetLength(1);
			int	min	= g.count;
			for(int oy=0; oy+g.height<=h; oy++){
				for(int ox=0; ox+g.width<=w; ox++){
					int	bad	= 0;
					for(int y=0; (y<g.height) && (bad<min); y++){
						for(int x=0; x<g.width; x++){
							if(g.on[x, y] != on[ox + x, oy + y])	bad++;
						}
					}
					if(bad < min)	min	= bad;
				}
			}
			return min;
		}
		/*-------------------------------------------------------------------------
		 "( 86%)" 의 숫자를 읽는다. 읽지 못하면 0. "%" 는 게임이 따로 그린 모양이라 견주지 않는다
		---------------------------------------------------------------------------*/
		static public int MatchPercent(Bitmap bmp, Rectangle area, int bright)
		{
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, bmp.Width, bmp.Height));
			if((area.Width <= 0) || (area.Height <= 0))	return 0;
			bool[,]	on	= new bool[area.Width, area.Height];
			for(int y=0; y<area.Height; y++){
				for(int x=0; x<area.Width; x++){
					Color	c	= bmp.GetPixel(area.X + x, area.Y + y);
					on[x, y]	= Math.Min(c.R, Math.Min(c.G, c.B)) > bright;
				}
			}
			int	best	= 0, best_error	= int.MaxValue, second	= int.MaxValue;
			for(int p=10; p<=300; p++){
				glyphs	g	= RenderGame("(" + p.ToString().PadLeft(3));
				int		e	= get_error(on, g);
				if(e < best_error){	second	= best_error;	best_error	= e;	best	= p;	}
				else if(e < second)	second	= e;
			}
			if((best_error > RenderGame("(" + best.ToString().PadLeft(3)).count * 0.15) || (second - best_error < 3))	return 0;
			return best;
		}
	}
}
