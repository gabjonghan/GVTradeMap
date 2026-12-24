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
		}
		static private object						s_sync	= new object();
		static private Dictionary<string, glyphs>	s_cache	= new Dictionary<string, glyphs>();
		static private Font							s_font;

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
				glyphs	g	= Render(name);
				if((g.count < 8) || (g.height > h))	continue;
				double	score	= 0;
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
				if(score > best_score){	second	= best_score;	best_score	= score;	best	= name;	}
				else if(score > second)	second	= score;
			}
			if((best == null) || (best_score < 0.55) || (best_score - second < 0.05))	return null;
			return best;
		}
	}
}
