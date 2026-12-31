/*-------------------------------------------------------------------------

 무역 상인의 "남만무역정보" 창에서 도시 상태를 읽는다(사용자 요청 2026-12-31. 화면은 사용자가 준 캡처로 정했다)
 오른쪽 위의 "도시 상태 [그림] 불경기" 가 왼쪽 목록에서 고른(청록색) 도시의 상태다.
 목록에는 상태가 있는 도시에만 이름 앞에 그림이 있다. 그림이 없으면 보통이고, 그림이 있으면
 고른 도시에서 본 그림(temp\nanban\상태.png 에 배워 둔다)과 견주어 안다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace gvtrademap_cs
{
	public class gvo_nanban_reader
	{
		public const string	NORMAL		= "보통";
		private const int	ICON		= 16;
		private const int	LIST_X		= -281;		// "도시 상태" 글자에서 목록의 도시 이름까지
		private const int	ICON_X		= -20;		// 도시 이름에서 그림까지
		private const int	ROW_H		= 20;
		private const int	ICON_DIFF	= 30;		// 평균 차이가 이보다 작으면 같은 그림

		// 재고 변동 그래프: 고른 도시·분류의 점 11개. 값은 그래프 높이의 %(화면에 숫자는 없다)
		public class stock
		{
			public string	city, type;
			public int[]	points;
		}
		public const int	POINTS		= 11;
		private const int	POINT_X		= 7;		// "도시 상태" 글자에서 첫 점까지
		private const int	POINT_STEP	= 24;
		private const int	GRAPH_H		= 160;

		private string						m_folder;
		private Dictionary<string, Bitmap>	m_icons	= new Dictionary<string, Bitmap>();

		public gvo_nanban_reader(string folder)
		{
			m_folder	= folder;
			try{
				if(!Directory.Exists(folder))	return;
				foreach(string f in Directory.GetFiles(folder, "*.png")){
					using(Bitmap b = new Bitmap(f)){
						if((b.Width == ICON) && (b.Height == ICON))	m_icons[Path.GetFileNameWithoutExtension(f)]	= new Bitmap(b);
					}
				}
			}catch{
				// 배운 그림이 없는 것으로 본다
			}
		}

		// 도시 → 상태. 이 창이 아니거나 읽지 못했으면 빈 것
		public Dictionary<string, string> Read(Bitmap full, string[] cities, string[] states, string[] types, out stock found)
		{
			found	= null;
			Dictionary<string, string>	list	= new Dictionary<string, string>();
			Point	at;
			// 창은 가운데에 뜨고 글자는 가운데에서 조금 오른쪽이다
			if(!gvo_text_match.FindText(full, new Rectangle(full.Width / 2, 60, 130, full.Height - 260), "도시 상태", out at))	return list;
			string	state	= gvo_text_match.MatchText(full, new Rectangle(at.X + 76, at.Y - 2, 104, 18), states);

			int		name_x	= at.X + LIST_X;
			int		row_y	= find_selected_row(full, name_x, at.Y + 26, at.Y + 136);
			if(row_y < 0)	return list;		// 고른 도시가 목록에서 밀려나 보이지 않는다
			string	selected	= read_city(full, name_x, row_y, cities);
			if((selected == null) || (state == null))	return list;
			// 도시를 바꿔 누른 순간에는 고른 줄만 먼저 옮겨 가고 오른쪽은 앞 도시의 상태다(사용자 지적 2026-12-31:
			// 포항의 불경기가 부산에 적혔다). 줄의 그림과 오른쪽의 그림이 맞지 않으면 버린다
			if(has_icon(full, name_x, row_y) != (state != NORMAL))	return list;
			if((state != NORMAL) && !is_same_icon(full, icon_rect(name_x, row_y), at))	return list;
			list[selected]	= state;
			if(state != NORMAL)	learn(full, name_x, row_y, state);

			// 고르지 않은 줄
			for(int k=-4; k<=4; k++){
				int	y	= row_y + k * ROW_H;
				if((k == 0) || (y < at.Y + 26) || (y > at.Y + 124))	continue;
				string	city	= read_city(full, name_x, y, cities);
				if((city == null) || list.ContainsKey(city))	continue;
				string	s	= has_icon(full, name_x, y)? find_icon(full, name_x, y): NORMAL;
				if(s != null)	list[city]	= s;
			}

			int		type_y	= find_selected_row(full, name_x, at.Y + 166, at.Y + 280);
			string	type	= (type_y < 0)? null: read_city(full, name_x, type_y, types);
			int[]	points	= (type == null)? null: read_graph(full, at);
			if(points != null){
				found			= new stock();
				found.city		= selected;
				found.type		= type;
				found.points	= points;
			}
			return list;
		}
		// 목록에서 고른 줄(바탕이 청록색)의 위쪽 끝. 없으면 -1
		static private int find_selected_row(Bitmap full, int name_x, int top, int bottom)
		{
			for(int y=top; y<bottom; y++){
				if(!is_selected(full, name_x + 160, y))	continue;
				int	h	= 0;
				while(is_selected(full, name_x + 160, y + h))	h++;
				return ((h >= 17) && (h <= 23))? y: -1;
			}
			return -1;
		}
		// 그래프의 점들. 하나라도 못 찾으면 null
		static private int[] read_graph(Bitmap full, Point at)
		{
			// 아래쪽 축
			int		axis	= -1;
			for(int y=at.Y+212; (y<at.Y+232) && (y<full.Height); y++){
				int	n	= 0;
				for(int x=at.X+10; x<at.X+240; x+=10){
					Color	c	= full.GetPixel(Math.Min(full.Width - 1, x), y), u = full.GetPixel(Math.Min(full.Width - 1, x), y - 1);
					if(c.R - u.R > 60)	n++;
				}
				if(n >= 18){	axis	= y;	break;	}
			}
			if(axis < 0)	return null;
			int[]	points	= new int[POINTS];
			for(int i=0; i<POINTS; i++){
				int	x	= at.X + POINT_X + i * POINT_STEP, top = -1;
				if(x + 2 >= full.Width)	return null;
				for(int y=axis-GRAPH_H-4; (y<axis) && (top<0); y++){
					int	h	= 0;
					while((h < 8) && is_white(full, x, y + h) && is_white(full, x + 1, y + h))	h++;
					if((h >= 5) && (h <= 7))	top	= y;
					else if(h > 0)				y	+= h;
				}
				if(top < 0)	return null;
				points[i]	= Math.Max(0, Math.Min(100, (int)Math.Round((axis - top - 2.5) * 100 / GRAPH_H)));
			}
			return points;
		}
		static private bool is_white(Bitmap b, int x, int y)
		{
			if((y < 0) || (y >= b.Height))	return false;
			Color	c	= b.GetPixel(x, y);
			return Math.Min(c.R, Math.Min(c.G, c.B)) > 200;
		}
		static private bool is_selected(Bitmap b, int x, int y)
		{
			if((x < 0) || (y < 0) || (x >= b.Width) || (y >= b.Height))	return false;
			Color	c	= b.GetPixel(x, y);
			return (Math.Abs(c.R - 55) < 20) && (Math.Abs(c.G - 154) < 20) && (Math.Abs(c.B - 145) < 20);
		}
		static private string read_city(Bitmap full, int x, int y, string[] cities)
		{
			return gvo_text_match.MatchText(full, new Rectangle(x - 3, y, 130, ROW_H + 1), cities);
		}
		static private Rectangle icon_rect(int name_x, int row_y){	return new Rectangle(name_x + ICON_X, row_y + 2, ICON, ICON);	}
		// 목록의 바탕은 어두운 남색이다. 밝거나 붉은 점이 많으면 그림이 있다
		static private bool has_icon(Bitmap full, int name_x, int row_y)
		{
			Rectangle	r	= icon_rect(name_x, row_y);
			int			n	= 0;
			for(int y=r.Top; y<r.Bottom; y++){
				for(int x=Math.Max(0, r.Left); x<r.Right; x++){
					if(is_selected(full, x, y))	continue;		// 고른 줄의 청록색 바탕은 그림이 아니다
					Color	c	= full.GetPixel(x, y);
					if((c.R < 70) && (Math.Abs(c.G - c.B) < 24))	continue;	// 그 바탕의 가장자리는 반쯤 섞인 청록이다
					if((c.R > 110) || (c.G > 110) || (c.B > 150))	n++;
				}
			}
			return n >= 12;
		}
		// 고른 줄의 그림이 "도시 상태" 옆의 그림과 같은가
		static private bool is_same_icon(Bitmap full, Rectangle r, Point at)
		{
			for(int dy=-4; dy<=4; dy++){
				for(int dx=72; dx<=80; dx++){
					int	sum	= 0, n	= 0;
					for(int y=0; y<ICON; y++){
						for(int x=0; x<ICON; x++){
							int	px	= at.X + dx + x, py	= at.Y + dy + y;
							if((px >= full.Width) || (py < 0) || (py >= full.Height) || is_selected(full, r.X + x, r.Y + y))	continue;
							Color	a	= full.GetPixel(r.X + x, r.Y + y), b	= full.GetPixel(px, py);
							sum	+= Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
							n	+= 3;
						}
					}
					if((n > 0) && (sum / n < ICON_DIFF))	return true;
				}
			}
			return false;
		}
		private void learn(Bitmap full, int name_x, int row_y, string state)
		{
			if(m_icons.ContainsKey(state))	return;
			Bitmap	icon	= full.Clone(icon_rect(name_x, row_y), PixelFormat.Format32bppArgb);
			m_icons[state]	= icon;
			try{
				Directory.CreateDirectory(m_folder);
				icon.Save(Path.Combine(m_folder, state + ".png"), ImageFormat.Png);
			}catch{
				// 이번 실행에서만 쓴다
			}
		}
		// 모르는 그림이면 null
		private string find_icon(Bitmap full, int name_x, int row_y)
		{
			Rectangle	r		= icon_rect(name_x, row_y);
			string		best	= null;
			int			min		= ICON_DIFF;
			foreach(KeyValuePair<string, Bitmap> kv in m_icons){
				int	sum	= 0, n	= 0;
				for(int y=0; y<ICON; y++){
					for(int x=0; x<ICON; x++){
						if(is_selected(kv.Value, x, y))	continue;		// 배울 때의 줄 바탕(그림의 투명한 곳)
						Color	a	= kv.Value.GetPixel(x, y), b	= full.GetPixel(r.X + x, r.Y + y);
						sum	+= Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
						n	+= 3;
					}
				}
				if((n > 0) && (sum / n < min)){	min	= sum / n;	best	= kv.Key;	}
			}
			return best;
		}
	}
}
