/*-------------------------------------------------------------------------

 채팅 창에서 새로 나온 줄을 글자의 그림으로 가려낸다

 글자 인식으로 읽은 글끼리 견주면 같은 모양의 글이 되풀이될 때 틀렸다(사용자의 화면 2027-01-01: 학생과 2번, 교사와 2번
 이야기한 다섯 줄이 마지막 줄만 달라서 새 글이 아니라고 보았다). 게임의 글자는 점이 늘 똑같아서, 같은 줄은 그림이
 모두 겹치고(1.0) 다른 줄은 0.2 도 겹치지 않는다(실제 화면으로 쟀다)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;

namespace gvtrademap_cs
{
	public class gvo_chat_rows
	{
		public const int	ROWS = 5, PITCH = 20;
		private const int	TOP = -135, LEFT = 8, RIGHT = 586;		// 첫 줄의 위(화면의 아래에서), 글자의 범위
		private const double	SAME = 0.6;
		static private readonly Rectangle	TAB	= new Rectangle(54, -159, 36, 18);		// 탭의 이름(화면의 왼쪽 아래에서)

		private bool[][]	m_rows;
		private bool[]		m_tab;
		private const int	NO_BAR	= -1000;
		private int			m_bar	= NO_BAR;		// 막대 손잡이의 위쪽. 올려 보면 작아진다
		public bool		WasFirst{	get;	private set;	}		// 처음 본 화면이거나 탭을 바꿨다(언제 나온 글인지 모른다)

		public void Reset(){	m_rows	= null;	}
		/// <summary>새로 나온 줄의 수(아래에서부터. 0~ROWS)</summary>
		public int Read(Bitmap full)
		{
			WasFirst	= false;
			if((full.Width < RIGHT + 30) || (full.Height < 300))	return 0;
			bool[][]	rows	= new bool[ROWS][];
			int			count	= 0;
			for(int i=0; i<ROWS; i++){
				rows[i]	= get(full, new Rectangle(LEFT, full.Height + TOP + i * PITCH, RIGHT - LEFT, PITCH), 430);
				foreach(bool b in rows[i])	if(b)	count++;
			}
			if(count < 40)	return 0;		// 채팅 창이 안 보인다
			bool[]	tab	= get(full, new Rectangle(TAB.X, full.Height + TAB.Y, TAB.Width, TAB.Height), 600);
			int		bar	= get_bar(full);
			int		k	= 0;
			if((m_rows == null) || (same(tab, m_tab) < SAME)){
				WasFirst	= true;
				k			= ROWS;
			}else{
				// 줄이 올라간 만큼 밀어 본다. 겹치는 줄이 모두 같은 가장 적은 수가 새 줄의 수다
				for(; k<ROWS; k++){
					bool	is_ok	= true;
					for(int i=0; is_ok && (i<ROWS-k); i++)	is_ok	= same(m_rows[i + k], rows[i]) >= SAME;
					if(is_ok)	break;
				}
				// 겹치는 줄이 없다. 막대가 그대로 맨 아래면 글이 한꺼번에 지나간 것이고, 올라갔으면 옛 글을 보는 중이다
				if((k == ROWS) && ((bar == NO_BAR) || (bar < m_bar)))	return 0;
			}
			m_rows	= rows;
			m_tab	= tab;
			m_bar	= bar;
			return k;
		}
		/// <summary>아래에서 count 줄의 자리</summary>
		static public Rectangle Area(Bitmap full, int count)
		{
			return new Rectangle(0, full.Height + TOP + (ROWS - count) * PITCH - 3, 620, count * PITCH + 8);
		}
		/// <summary>아래에서 count 줄 가운데 text 로 시작하는 줄의 수. 글자 인식을 거치지 않는다</summary>
		static public int Count(Bitmap full, int count, string text)
		{
			gvo_text_match.glyphs	g	= gvo_text_match.RenderGame(text);
			int		res	= 0;
			if(g.count <= 0)	return 0;
			for(int i=ROWS-count; i<ROWS; i++){
				int		top	= full.Height + TOP + i * PITCH;
				bool	is_hit	= false;
				for(int oy=-1; !is_hit && (oy + g.height <= PITCH + 1); oy++)	for(int ox=3; !is_hit && (ox<=9); ox++){
					int	hit	= 0, all = 0;
					for(int y=0; y<g.height; y++)	for(int x=0; x<g.width; x++){
						bool	b	= is_text(full.GetPixel(ox + x, top + oy + y), 430);
						if(b && g.on[x, y])	hit++;
						if(b || g.on[x, y])	all++;
					}
					is_hit	= hit >= all * 0.8;
				}
				if(is_hit)	res++;
			}
			return res;
		}
		static private bool is_text(Color c, int sum){	return (c.R + c.G + c.B > sum) && (Math.Max(c.R, Math.Max(c.G, c.B)) > 190);	}
		static private bool[] get(Bitmap full, Rectangle r, int sum)
		{
			bool[]	on	= new bool[r.Width * r.Height];
			for(int y=0; y<r.Height; y++)	for(int x=0; x<r.Width; x++)	on[y * r.Width + x]	= is_text(full.GetPixel(r.X + x, r.Y + y), sum);
			return on;
		}
		static private double same(bool[] a, bool[] b)
		{
			int	hit	= 0, all = 0;
			for(int i=0; i<a.Length; i++){
				if(a[i] && b[i])	hit++;
				if(a[i] || b[i])	all++;
			}
			return (all < 8)? 1: (double)hit / all;		// 둘 다 빈 줄
		}
		static private int get_bar(Bitmap full)
		{
			for(int y=full.Height-108; y<full.Height-48; y++){
				Color	c	= full.GetPixel(600, y);
				if(Math.Min(c.R, Math.Min(c.G, c.B)) > 110)	return y - full.Height;
			}
			return NO_BAR;
		}
	}
}
