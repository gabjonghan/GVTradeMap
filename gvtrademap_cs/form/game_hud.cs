/*-------------------------------------------------------------------------

 게임 창 위에 띄우는 HUD (사용자 결정 2026-12-31. docs/hud-design.md)

 게임 창마다 하나씩 둔다. 왼쪽에 색 띠와 "1P 이름", 오른쪽에 세 줄까지의 글.
 마우스는 통과하고 포커스를 받지 않는다. 게임에 키·클릭을 보내지 않고 화면도 읽지 않는다.

   - 메인 루프가 매 프레임 SetState 를 부른다. 내용·크기가 바뀔 때만 다시 그리고, 자리만 바뀌면 옮기기만 한다
   - 게임 창이나 이 프로그램이 앞에 있을 때만 보인다. 게임이 최소화·가려짐·닫힘이면 숨긴다
   - 좌표와 크기는 모두 화면의 픽셀이다. 게임을 Windows 가 늘여 보이게 해도(DPIUNAWARE)
     모니터별 배율(v2) 문맥에서 재면 화면에 보이는 크기가 나온다. 메인 창의 배율(Useful.GetDpiRatio)은 쓰지 않는다
   - 창을 SetWindowPos 로 직접 띄우고 OnLoad 도 비워 두어 Application.OpenForms 에 들지 않는다.
     그래서 Useful.FixNewFormsDpi 가 건드리지 않는다. Show()·Visible 로 띄우지 말 것

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace gvtrademap_cs
{
	public class game_hud : Form
	{
		private const int		MAX_LINES		= 3;
		private const float		BASE_WIDTH		= 1280;		// 글자 크기의 기준이 되는 게임 창의 폭
		private const float		MIN_SCALE		= 0.8f;		// 창이 작아도 이보다 작은 글자는 읽을 수 없다
		private const float		MAX_WIDTH		= 0.57f;	// 게임 창 폭에 대한 비율
		private const float		COVER_LIMIT		= 0.1f;		// 다른 창이 이만큼 덮으면 숨긴다
		private const int		CHECK_MS		= 100;		// 가려졌는지 살피는 간격
		// 1280 폭에서의 크기(픽셀)
		private const float		FONT_FIRST		= 20, FONT_REST	= 15, FONT_LABEL	= 15, FONT_NAME	= 12;
		private const float		BAR				= 5, PAD_X	= 10, PAD_Y	= 6, NAME_MAX	= 110;
		private const float		STEP			= 16;		// 폭은 이 단위로 올린다(숫자가 바뀔 때마다 떨리지 않게)

		private static readonly Color[]	COLORS	= { Color.FromArgb(0xFF, 0xB0, 0x2E), Color.FromArgb(0x5C, 0xC6, 0xE8) };
		private static readonly PointF	DEFAULT_PLACE	= new PointF(0.14f, 0.02f);

		private readonly int	m_slot;
		private readonly Color	m_color;
		private readonly Timer	m_timer;					// 메인 루프가 멈춘 동안(대화상자)에도 숨길 수 있게
		private readonly enum_proc	m_enum;

		private IntPtr			m_game;
		private string			m_name			= "";
		private List<string>	m_lines			= new List<string>();
		private bool			m_want;						// 부른 쪽이 보이라고 했다
		private bool			m_shown;
		private bool			m_dirty			= true;		// 다시 그려야 한다
		private Rectangle		m_area;						// 게임 화면의 자리(화면 픽셀)
		private Rectangle		m_bounds;					// HUD 의 자리(화면 픽셀)
		private PointF			m_place			= DEFAULT_PLACE;

		private bool			m_moving, m_drag;
		private Point			m_drag_offset;
		private PointF			m_drag_from;

		private IntPtr			m_front, m_front_game;		// 앞의 창을 살핀 결과를 기억한다
		private bool			m_is_front;
		private int				m_check_tick;
		private bool			m_is_covered	= true;
		private double			m_covered_area;

		private float			m_font_scale;
		private Font			m_font_first, m_font_rest, m_font_label, m_font_name;

		/// <summary>끌어서 자리를 옮겼다(놓았을 때 한 번)</summary>
		public event EventHandler	PlaceChanged;

		/// <summary>지금 화면에 나와 있는가. 창을 Win32 로 직접 띄우므로 Visible 은 늘 false 다</summary>
		public bool IsShown{	get{	return m_shown;	}}

		/// <summary>0 이 1P, 1 이 2P</summary>
		public int Slot{	get{	return m_slot;	}}

		/// <summary>왼쪽 위의 자리. 게임 화면의 폭·높이에 대한 비율(0~1)</summary>
		[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public PointF Place
		{
			get{	return m_place;	}
			set{
				PointF	p	= new PointF(clamp_rate(value.X, DEFAULT_PLACE.X), clamp_rate(value.Y, DEFAULT_PLACE.Y));
				if(p == m_place)	return;
				m_place	= p;
				refresh_state(true);
			}
		}
		/// <summary>true 이면 마우스를 받아 끌어서 옮길 수 있다. 보일 글이 없어도 자리를 알 수 있게 띄운다</summary>
		[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public bool IsMoving
		{
			get{	return m_moving;	}
			set{
				if(value == m_moving)	return;
				if(!value)	end_drag();
				m_moving	= value;
				m_dirty		= true;
				if(IsHandleCreated)	UpdateStyles();		// WS_EX_TRANSPARENT 를 넣고 뺀다
				refresh_state(true);
			}
		}

		/*-------------------------------------------------------------------------
		 변침 각도(사용자 요청 2026-12-31): 게임 화면의 가운데(내 배)를 중심으로 그린다.
		 위쪽 점선이 지금의 진행 방향, 색 선이 거기서 turn 도(오른쪽이 +) 돌린 방향이다.
		 글은 SetState 의 lines 두 줄까지
		---------------------------------------------------------------------------*/
		private readonly bool	m_is_dial;
		public const int		NO_TURN	= 999;		// 그 방향이 없다
		private int				m_turn	= NO_TURN, m_set = NO_TURN;
		private const float		DIAL	= 400;		// 1280 폭에서의 크기
		static private readonly Color	SET_COLOR	= Color.FromArgb(255, 255, 120, 215);		// 바라보는(돌려놓은) 방향
		/// <summary>나아가는 방향에서 가야 할 방향까지(turn), 돌려놓은 방향까지(set)의 각도. 오른쪽이 +</summary>
		private string			m_turn_name	= "";		// 갈 방향 화살표의 이름(변침점 N, 목적지)
		public void SetTurn(int turn, int set, string name)
		{
			if((turn == m_turn) && (set == m_set) && (name == m_turn_name))	return;
			m_turn_name	= name;
			m_turn	= turn;
			m_set	= set;
			m_dirty	= true;
		}
		private Bitmap draw_dial()
		{
			float	s	= Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH);
			make_fonts(s);
			int		size	= (int)(DIAL * s), text_h = (int)(52 * s);
			Bitmap	bmp	= new Bitmap(size, size, PixelFormat.Format32bppPArgb);		// 원의 가운데가 창의 가운데에 온다
			using(Graphics g = Graphics.FromImage(bmp))
			using(StringFormat fmt = new StringFormat(StringFormat.GenericTypographic))
			using(Pen dark = new Pen(Color.FromArgb(150, 10, 14, 22), 7 * s))
			using(Pen now = new Pen(Color.FromArgb(230, 255, 255, 255), 2.5f * s))
			using(SolidBrush back = new SolidBrush(Color.FromArgb(190, 16, 22, 32)))
			using(SolidBrush white = new SolidBrush(Color.White))
			using(SolidBrush color = new SolidBrush(m_color)){
				g.SmoothingMode		= SmoothingMode.AntiAlias;
				g.TextRenderingHint	= TextRenderingHint.AntiAlias;
				g.Clear(Color.Transparent);
				PointF	c	= new PointF(size / 2f, size / 2f);
				now.DashStyle	= DashStyle.Dash;
				PointF	n0	= dial_point(c, 50 * s, 0), n1 = dial_point(c, 132 * s, 0);		// 배를 가리지 않게 가운데는 비운다
				g.DrawLine(dark, n0, n1);
				g.DrawLine(now, n0, n1);
				draw_arrow(g, c, m_set, 112, 84, SET_COLOR, "바라보는 쪽", s, fmt, (m_turn == NO_TURN) || (Math.Abs(m_set - m_turn) >= 16));
				draw_arrow(g, c, m_turn, 132, 100, m_color, (m_turn_name != "")? m_turn_name: "갈 방향", s, fmt, true);
				// 글은 원의 위에
				float	top	= c.Y - 150 * s - text_h, y	= top + 2 * s, w = 0;
				for(int i=0; (i<m_lines.Count) && (i<2); i++)	w	= Math.Max(w, measure(g, m_lines[i], (i == 0)? m_font_first: m_font_rest, fmt));
				g.FillRectangle(back, c.X - w / 2 - 8 * s, top, w + 16 * s, text_h);
				for(int i=0; (i<m_lines.Count) && (i<2); i++){
					Font	f	= (i == 0)? m_font_first: m_font_rest;
					g.DrawString(m_lines[i], f, (i == 0)? color: white, c.X - measure(g, m_lines[i], f, fmt) / 2, y, fmt);
					y	+= f.GetHeight(96);
				}
			}
			return bmp;
		}
		// 가운데에서 degree 쪽으로 화살표와, 위쪽에서 거기까지의 호
		private void draw_arrow(Graphics g, PointF c, int degree, float r1, float ra, Color color, string label, float s, StringFormat fmt, bool is_label)
		{
			if(degree == NO_TURN)	return;
			using(Pen dark = new Pen(Color.FromArgb(150, 10, 14, 22), 7 * s))
			using(Pen to = new Pen(color, 4 * s))
			using(Pen thin = new Pen(color, 3 * s))
			using(AdjustableArrowCap cap = new AdjustableArrowCap(3.5f, 4)){
				to.CustomEndCap	= cap;
				PointF	t0	= dial_point(c, 50 * s, degree), t1 = dial_point(c, r1 * s, degree);
				if(degree != 0){
					RectangleF	arc	= new RectangleF(c.X - ra * s, c.Y - ra * s, ra * s * 2, ra * s * 2);
					g.DrawArc(dark, arc, -90, degree);
					g.DrawArc(thin, arc, -90, degree);
				}
				g.DrawLine(dark, t0, t1);
				g.DrawLine(to, t0, t1);
				if(!is_label || (Math.Abs(degree) < 12))	return;
				float	w	= measure(g, label, m_font_label, fmt);
				PointF	at	= dial_point(c, (r1 + 8) * s, degree);
				draw_outlined(g, label, m_font_label, (degree > 0)? at.X: at.X - w, at.Y - m_font_label.GetHeight(96) / 2, s, fmt, color);
			}
		}
		/*-------------------------------------------------------------------------
		 방위각(사용자 요청 2026-12-31): 화면 위쪽 가운데의 하늘에 지금의 진행 방향을 숫자와 눈금으로 보인다.
		 눈금의 가운데가 지금 방향이고, 갈 방향이 있으면(SkyTo) 그 자리에 색 표시를 둔다
		---------------------------------------------------------------------------*/
		private bool			m_is_sky;
		private int				m_heading, m_sky_to	= -1, m_sky_set	= -1, m_goal_to;
		private string			m_goal	= "", m_point	= "";
		private bool			m_is_left;			// 체크포인트의 이름이 표시의 왼쪽에 있다
		static public game_hud CreateSky(int slot)
		{
			game_hud	h	= new game_hud(slot, true);
			h.m_is_sky	= true;
			return h;
		}
		public void SetHeading(int heading, int to, int set, string goal, string point, int goal_to)
		{
			if((heading == m_heading) && (to == m_sky_to) && (set == m_sky_set) && (goal == m_goal) && (point == m_point) && (goal_to == m_goal_to))	return;
			m_point		= point;
			m_goal		= goal;
			m_sky_set	= set;
			m_goal_to	= goal_to;
			m_heading	= heading;
			m_sky_to	= to;
			m_dirty		= true;
		}
		static public string GetDirectionName(float degree)
		{
			string[]	names	= new string[]{ "북", "북동", "동", "남동", "남", "남서", "서", "북서" };
			return names[(int)Math.Round((((degree % 360) + 360) % 360) / 45) % 8];
		}
		private Bitmap draw_sky()
		{
			float	s	= Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH);
			make_fonts(s);
			// 항공기의 HUD 처럼(사용자가 고른 모양): 가로선 위에 10도마다 숫자, 아래의 꺾쇠가 지금 값. 바탕은 칠하지 않는다
			const float	RANGE	= 27;		// 가운데에서 양쪽으로 보이는 각도
			int		w	= (int)(290 * s), h = (int)(93 * s);		// 맨 위 두 줄은 목적지와 다음 체크포인트
			float	cx	= w / 2f, px = (w / 2f - 14 * s) / RANGE, base_y = 61 * s;
			Bitmap	bmp	= new Bitmap(w, h, PixelFormat.Format32bppPArgb);
			using(Graphics g = Graphics.FromImage(bmp))
			using(StringFormat fmt = new StringFormat(StringFormat.GenericTypographic))
			using(Pen dark = new Pen(Color.FromArgb(170, 0, 20, 10), 4 * s))
			using(Pen line = new Pen(SKY_COLOR, 1.6f * s))
			using(SolidBrush color = new SolidBrush(m_color)){
				g.SmoothingMode		= SmoothingMode.AntiAlias;
				g.TextRenderingHint	= TextRenderingHint.AntiAlias;
				g.Clear(Color.Transparent);
				float	x0	= cx - RANGE * px, x1 = cx + RANGE * px;
				List<PointF[]>	lines	= new List<PointF[]>();
				lines.Add(new PointF[]{ new PointF(x0, base_y - 5 * s), new PointF(x0, base_y), new PointF(x1, base_y), new PointF(x1, base_y - 5 * s) });
				lines.Add(new PointF[]{ new PointF(cx - 5 * s, base_y + 10 * s), new PointF(cx, base_y + 3 * s), new PointF(cx + 5 * s, base_y + 10 * s) });
				for(int d=(int)Math.Ceiling((m_heading - RANGE) / 5) * 5; d<=m_heading+RANGE; d+=5){
					float	x	= cx + (d - m_heading) * px;
					lines.Add(new PointF[]{ new PointF(x, base_y), new PointF(x, base_y - ((d % 10 == 0)? 7: 4) * s) });
				}
				foreach(PointF[] l in lines)	g.DrawLines(dark, l);
				foreach(PointF[] l in lines)	g.DrawLines(line, l);
				for(int d=(int)Math.Ceiling((m_heading - RANGE) / 10) * 10; d<=m_heading+RANGE; d+=10){
					string	name	= (((d % 360) + 360) % 360).ToString("00");
					draw_outlined(g, name, m_font_label, cx + (d - m_heading) * px - measure(g, name, m_font_label, fmt) / 2, base_y - 8 * s - m_font_label.GetHeight(96), s, fmt);
				}
				string	text	= m_heading.ToString("00") + "° " + GetDirectionName(m_heading);
				draw_outlined(g, text, m_font_rest, cx - measure(g, text, m_font_rest, fmt) / 2, base_y + 10 * s, s, fmt);
				// 목적지까지 남은 항로의 거리는 맨 위 가운데에
				if(m_goal != "")	draw_outlined(g, m_goal, m_font_label, Math.Max(2 * s, cx - measure(g, m_goal, m_font_label, fmt) / 2), 0, s, fmt);
				if(m_point != ""){
					// 다음 체크포인트: 그 방향의 눈금 위에 세모와 이름(사용자 요청 2026-12-31). 눈금 밖이면 가까운 쪽 끝에
					float	gd	= ((m_goal_to - m_heading) % 360 + 540) % 360 - 180, ty = 15 * s, th = m_font_label.GetHeight(96), e = 5 * s;
					float	mx	= (gd < -RANGE)? 2 * s + e: (gd > RANGE)? w - 2 * s - e: cx + gd * px, tw = measure(g, m_point, m_font_label, fmt);
					// 이름은 세모의 오른쪽, 자리가 모자라면 왼쪽. 자리가 넉넉해져야 되돌린다(경계에서 좌우로 뒤집히지 않게)
					float	over	= mx + e + 4 * s + tw - (w - 2 * s);
					m_is_left	= (Math.Abs(gd) <= RANGE)? (m_is_left? (over > -14 * s): (over > 0)): (gd > 0);
					PointF[]	mark;
					if(gd < -RANGE)		mark	= new PointF[]{ new PointF(mx - e, ty + th / 2), new PointF(mx + e, ty + th / 2 - e), new PointF(mx + e, ty + th / 2 + e) };
					else if(gd > RANGE)	mark	= new PointF[]{ new PointF(mx + e, ty + th / 2), new PointF(mx - e, ty + th / 2 - e), new PointF(mx - e, ty + th / 2 + e) };
					else				mark	= new PointF[]{ new PointF(mx, ty + th - 1 * s), new PointF(mx - e, ty + 3 * s), new PointF(mx + e, ty + 3 * s) };
					using(Pen edge = new Pen(Color.FromArgb(170, 0, 20, 10), 3 * s))	g.DrawPolygon(edge, mark);
					g.FillPolygon(color, mark);
					draw_outlined(g, m_point, m_font_label, m_is_left? mx - e - 4 * s - tw: mx + e + 4 * s, ty, s, fmt, m_color);
				}
				draw_mark(g, m_sky_set, SET_COLOR, cx, x0, x1, px, base_y, RANGE, s);
				draw_mark(g, m_sky_to, m_color, cx, x0, x1, px, base_y, RANGE, s);
			}
			return bmp;
		}
		// 눈금 아래의 세모. 눈금 밖이면 가까운 쪽 끝에 화살표로
		private void draw_mark(Graphics g, int to, Color c, float cx, float x0, float x1, float px, float y, float range, float s)
		{
			if(to < 0)	return;
			float	d	= ((to - m_heading) % 360 + 540) % 360 - 180, e = 6 * s;
			PointF[]	mark;
			if(d > range)		mark	= new PointF[]{ new PointF(x1 + 2 * s + e * 1.6f, y), new PointF(x1 + 2 * s, y - e), new PointF(x1 + 2 * s, y + e) };
			else if(d < -range)	mark	= new PointF[]{ new PointF(x0 - 2 * s - e * 1.6f, y), new PointF(x0 - 2 * s, y - e), new PointF(x0 - 2 * s, y + e) };
			else				mark	= new PointF[]{ new PointF(cx + d * px, y + 1 * s), new PointF(cx + d * px - e, y + 11 * s), new PointF(cx + d * px + e, y + 11 * s) };
			using(Pen dark = new Pen(Color.FromArgb(170, 0, 20, 10), 3 * s))	g.DrawPolygon(dark, mark);
			using(SolidBrush b = new SolidBrush(c))	g.FillPolygon(b, mark);
		}
		static private readonly Color	SKY_COLOR	= Color.FromArgb(255, 110, 255, 160);
		// 어느 하늘에서도 읽히게 어두운 테두리를 두른 글자
		static private void draw_outlined(Graphics g, string text, Font font, float x, float y, float s, StringFormat fmt){	draw_outlined(g, text, font, x, y, s, fmt, SKY_COLOR);	}
		static private void draw_outlined(Graphics g, string text, Font font, float x, float y, float s, StringFormat fmt, Color c)
		{
			using(SolidBrush dark = new SolidBrush(Color.FromArgb(150, 0, 20, 10)))
			using(SolidBrush color = new SolidBrush(c)){
				for(int j=-1; j<=1; j++)	for(int i=-1; i<=1; i++)	if((i != 0) || (j != 0))	g.DrawString(text, font, dark, x + i * s, y + j * s, fmt);
				g.DrawString(text, font, color, x, y, fmt);
			}
		}
		static private PointF dial_point(PointF c, float r, float degree)
		{
			double	a	= degree * Math.PI / 180;
			return new PointF(c.X + (float)(Math.Sin(a) * r), c.Y - (float)(Math.Cos(a) * r));
		}

		public game_hud(int slot) : this(slot, false){}
		public game_hud(int slot, bool is_dial)
		{
			m_is_dial			= is_dial;
			m_slot				= (slot == 1)? 1: 0;
			m_color				= COLORS[m_slot];
			m_enum				= new enum_proc(check_window);
			AutoScaleMode		= AutoScaleMode.None;
			FormBorderStyle		= FormBorderStyle.None;
			StartPosition		= FormStartPosition.Manual;
			ShowInTaskbar		= false;
			ControlBox			= false;
			Text				= "교역Navi HUD " + (m_slot + 1).ToString() + "P";
			Cursor				= Cursors.SizeAll;
			m_timer				= new Timer();
			m_timer.Interval	= 200;
			m_timer.Tick		+= delegate{	refresh_state(false);	};
		}
		protected override void Dispose(bool disposing)
		{
			if(disposing){
				m_timer.Dispose();
				if(m_last != null)	m_last.Dispose();
				dispose_fonts();
			}
			base.Dispose(disposing);
		}

		/*-------------------------------------------------------------------------
		 보일 것을 알린다. 매 프레임 불러도 된다
		 title 은 "1P 이름"이나 이름만. lines 는 급한 것부터 세 줄까지. 비면 숨긴다
		---------------------------------------------------------------------------*/
		public void SetState(IntPtr game, string title, IList<string> lines, bool visible)
		{
			if(IsDisposed || Disposing)	return;
			bool	is_new	= (game != m_game);
			m_game	= game;
			m_want	= visible;
			string	name	= get_name(title);
			if(name != m_name){
				m_name	= name;
				m_dirty	= true;
			}
			if(!is_same(lines)){
				m_lines.Clear();
				for(int i=0; (lines != null) && (i < lines.Count) && (m_lines.Count < MAX_LINES); i++){
					if(!is_blank(lines[i]))	m_lines.Add(lines[i]);
				}
				m_dirty	= true;
			}
			refresh_state(is_new);
		}
		// "1P 이름"에서 이름만
		private string get_name(string title)
		{
			string	label	= (m_slot == 0)? "1P": "2P";
			if(title == null)	return "";
			if(title.StartsWith(label, StringComparison.Ordinal))	title	= title.Substring(label.Length);
			return title.Trim();
		}
		static private bool is_blank(string s)
		{
			return string.IsNullOrWhiteSpace(s);
		}
		// 지금 보이는 글과 같은가(빈 줄은 세지 않는다)
		private bool is_same(IList<string> lines)
		{
			int		n	= 0;
			for(int i=0; (lines != null) && (i < lines.Count) && (n < MAX_LINES); i++){
				if(is_blank(lines[i]))	continue;
				if((n >= m_lines.Count) || (m_lines[n] != lines[i]))	return false;
				n++;
			}
			return n == m_lines.Count;
		}
		static private float clamp_rate(float v, float def_value)
		{
			if(float.IsNaN(v) || float.IsInfinity(v))	return def_value;
			return Math.Max(0, Math.Min(1, v));
		}

		/*-------------------------------------------------------------------------
		 보일지, 어디에 둘지를 정한다
		---------------------------------------------------------------------------*/
		private void refresh_state(bool is_force)
		{
			if(IsDisposed || Disposing)	return;
			IntPtr	old	= enter_dpi();
			try{
				Rectangle	area;
				if(!m_want || ((m_lines.Count == 0) && !m_moving) || !get_game_area(out area) || !is_front() || fade()){
					hide_hud();
					return;
				}
				if(area.Size != m_area.Size)	m_dirty	= true;
				bool	is_moved	= is_force || (area != m_area);
				m_area	= area;

				Bitmap	bmp	= null;
				try{
					if(m_dirty){
						bmp			= m_is_sky? draw_sky(): m_is_dial? draw_dial(): draw();
						m_bounds.Size	= bmp.Size;
						is_moved	= true;
					}
					if(is_moved && m_is_sky)	m_bounds.Location	= new Point(m_area.X + (m_area.Width - m_bounds.Width) / 2, m_area.Y + (int)(63 * m_area.Width / BASE_WIDTH));		// 변침 각도의 글 바로 위
					else if(is_moved)	m_bounds.Location	= m_is_dial? new Point(m_area.X + (m_area.Width - m_bounds.Width) / 2, m_area.Y + (m_area.Height - m_bounds.Height) / 2): get_location();
					if(!m_drag && (is_moved || !m_shown || (unchecked(Environment.TickCount - m_check_tick) >= CHECK_MS))){
						m_check_tick	= Environment.TickCount;
						m_is_covered	= is_covered();
					}
					if(bmp != null){
						if(!put_bitmap(bmp))	return;		// 다음에 다시 그린다
						m_dirty	= false;
						if(m_last != null)	m_last.Dispose();
						m_last	= bmp;
						bmp		= null;
					}
				}finally{
					if(bmp != null)	bmp.Dispose();
				}
				if(m_is_covered){
					hide_hud();
					return;
				}
				if(m_moving && !IsWindowEnabled(Handle))	EnableWindow(Handle, true);		// 대화상자가 떠 있어도 끌 수 있게
				if(is_moved || !m_shown){
					SetWindowPos(Handle, HWND_TOPMOST, m_bounds.X, m_bounds.Y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_SHOWWINDOW);
				}
				if(!m_shown){
					m_shown	= true;
					m_timer.Start();
				}
			}finally{
				leave_dpi(old);
			}
		}
		/*-------------------------------------------------------------------------
		 서서히 감추기(사용자 요청 2026-12-31: 늘 띄우지 말고 필요 없어지면 사라지게)
		 IsIdle 이 true 가 되면 FADE_MS 동안 흐려지다가 숨는다. false 가 되면 바로 다시 보인다
		---------------------------------------------------------------------------*/
		private const int		FADE_MS		= 900;
		private bool			m_idle;
		private int				m_idle_tick;
		private byte			m_alpha		= 255;
		private Bitmap			m_last;			// 흐리게 할 때 다시 올릴 그림
		public bool IsIdle
		{
			set{
				if(value == m_idle)	return;
				m_idle		= value;
				m_idle_tick	= Environment.TickCount;
				if(value)	m_timer.Interval	= 40;
				else{
					m_timer.Interval	= 200;
					if(m_alpha != 255){	m_alpha	= 255;	m_dirty	= true;	}
				}
			}
		}
		/// <summary>게임이나 이 프로그램이 앞에 있어 사용자가 볼 수 있는가</summary>
		public bool IsSeen{	get{	return (m_game != IntPtr.Zero) && IsWindow(m_game) && !IsIconic(m_game) && is_front();	}}
		// 다 흐려졌으면 true
		private bool fade()
		{
			if(!m_idle || m_moving)	return false;
			if(!m_shown)	return true;
			int	past	= unchecked(Environment.TickCount - m_idle_tick);
			if(past >= FADE_MS){
				if(m_timer.Interval != 200)	m_timer.Interval	= 200;
				return true;
			}
			byte	alpha	= (byte)(255 - 255 * Math.Max(0, past) / FADE_MS);
			if((m_last != null) && (alpha != m_alpha)){
				m_alpha	= alpha;
				put_bitmap(m_last);
			}
			return false;
		}
		private void hide_hud()
		{
			if(!m_shown)	return;
			end_drag();
			m_shown	= false;
			m_timer.Stop();
			if(IsHandleCreated)	SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_HIDEWINDOW);
		}
		// 게임 화면(클라이언트 영역)의 자리. 화면에 보이는 픽셀이다
		private bool get_game_area(out Rectangle area)
		{
			area	= Rectangle.Empty;
			if((m_game == IntPtr.Zero) || !IsWindow(m_game) || !IsWindowVisible(m_game) || IsIconic(m_game) || is_cloaked(m_game))	return false;
			RECT	r;
			if(!GetClientRect(m_game, out r))	return false;
			POINT	a	= new POINT(), b	= new POINT();
			b.x	= r.right;
			b.y	= r.bottom;
			// 늘여 보이는 창에서도 화면의 자리가 나오게 두 귀퉁이를 따로 옮긴다
			if(!ClientToScreen(m_game, ref a) || !ClientToScreen(m_game, ref b))	return false;
			area	= Rectangle.FromLTRB(a.x, a.y, b.x, b.y);
			return (area.Width >= 200) && (area.Height >= 150);
		}
		private Point get_location()
		{
			int	x	= m_area.X + (int)Math.Round(m_area.Width * m_place.X);
			int	y	= m_area.Y + (int)Math.Round(m_area.Height * m_place.Y);
			// 게임 화면 밖으로 나가지 않게
			x	= Math.Max(m_area.X, Math.Min(m_area.Right - m_bounds.Width, x));
			y	= Math.Max(m_area.Y, Math.Min(m_area.Bottom - m_bounds.Height, y));
			return new Point(x, y);
		}
		// 게임 창(둘 가운데 어느 것이든)이나 이 프로그램이 앞에 있는가
		private bool is_front()
		{
			IntPtr	front	= GetForegroundWindow();
			if(front == IntPtr.Zero)	return m_is_front;		// 창을 바꾸는 순간에는 없을 수 있다
			if((front == m_front) && (m_game == m_front_game))	return m_is_front;
			m_front			= front;
			m_front_game	= m_game;
			uint	pid, game_pid;
			GetWindowThreadProcessId(front, out pid);
			GetWindowThreadProcessId(m_game, out game_pid);
			m_is_front		= (pid == GetCurrentProcessId()) || (pid == game_pid) || (get_class(front) == get_class(m_game));
			return m_is_front;
		}
		static private string get_class(IntPtr hwnd)
		{
			StringBuilder	b	= new StringBuilder(256);
			GetClassName(hwnd, b, b.Capacity);
			return b.ToString();
		}
		static private bool is_cloaked(IntPtr hwnd)
		{
			int	v;
			return (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out v, 4) == 0) && (v != 0);
		}
		// 게임 창보다 앞에 있는 창이 HUD 의 자리를 덮는가
		private bool is_covered()
		{
			m_covered_area	= 0;
			EnumWindows(m_enum, IntPtr.Zero);		// 앞의 창부터 나온다
			return m_covered_area > (double)m_bounds.Width * m_bounds.Height * COVER_LIMIT;
		}
		private bool check_window(IntPtr hwnd, IntPtr param)
		{
			if(hwnd == m_game)	return false;
			RECT	r;
			if(!IsWindowVisible(hwnd) || !GetWindowRect(hwnd, out r))	return true;
			Rectangle	hit	= Rectangle.Intersect(m_bounds, Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom));
			if((hit.Width <= 0) || (hit.Height <= 0) || IsIconic(hwnd) || is_cloaked(hwnd))	return true;
			if((IsHandleCreated && (hwnd == Handle)) || (Control.FromHandle(hwnd) is game_hud))	return true;
			// 마우스가 통과하는 투명 창(다른 프로그램의 오버레이)은 가린 것으로 보지 않는다
			const int	OVERLAY	= WS_EX_LAYERED | WS_EX_TRANSPARENT;
			if((GetWindowLong(hwnd, GWL_EXSTYLE) & OVERLAY) == OVERLAY)	return true;
			m_covered_area	= Math.Max(m_covered_area, (double)hit.Width * hit.Height);
			return true;
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		private void dispose_fonts()
		{
			foreach(Font f in new Font[]{ m_font_first, m_font_rest, m_font_label, m_font_name }){
				if(f != null)	f.Dispose();
			}
			m_font_first	= m_font_rest	= m_font_label	= m_font_name	= null;
		}
		private void make_fonts(float scale)
		{
			if((m_font_first != null) && (scale == m_font_scale))	return;
			dispose_fonts();
			m_font_scale	= scale;
			m_font_first	= new Font("맑은 고딕", FONT_FIRST * scale, FontStyle.Bold, GraphicsUnit.Pixel);
			m_font_rest		= new Font("맑은 고딕", FONT_REST * scale, FontStyle.Bold, GraphicsUnit.Pixel);
			m_font_label	= new Font("맑은 고딕", FONT_LABEL * scale, FontStyle.Bold, GraphicsUnit.Pixel);
			m_font_name		= new Font("맑은 고딕", FONT_NAME * scale, FontStyle.Bold, GraphicsUnit.Pixel);
		}
		private Bitmap draw()
		{
			float	s	= Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH);
			make_fonts(s);
			List<string>	lines	= m_lines;
			if(lines.Count == 0)	lines	= new List<string>(new string[]{ "끌어서 옮기세요" });
			string	label	= (m_slot == 0)? "1P": "2P";

			using(StringFormat fmt = new StringFormat(StringFormat.GenericTypographic)){
				fmt.FormatFlags		= StringFormatFlags.NoWrap;
				fmt.Trimming		= StringTrimming.EllipsisCharacter;
				float	left_w, left_h, text_w	= 0, text_h	= 0;
				float[]	heights	= new float[lines.Count];
				float	label_h	= m_font_label.GetHeight(96), name_h	= m_font_name.GetHeight(96);
				using(Bitmap tmp = new Bitmap(1, 1))
				using(Graphics g = Graphics.FromImage(tmp)){
					g.TextRenderingHint	= TextRenderingHint.AntiAlias;
					left_w	= measure(g, label, m_font_label, fmt);
					left_h	= label_h;
					if(m_name != ""){
						left_w	= Math.Max(left_w, Math.Min(NAME_MAX * s, measure(g, m_name, m_font_name, fmt)));
						left_h	+= name_h;
					}
					for(int i=0; i<lines.Count; i++){
						Font	f	= (i == 0)? m_font_first: m_font_rest;
						text_w		= Math.Max(text_w, measure(g, lines[i], f, fmt));
						heights[i]	= f.GetHeight(96);
						text_h		+= heights[i];
					}
				}
				float	text_x	= (BAR + PAD_X) * s + left_w + PAD_X * 2 * s;
				float	step	= STEP * s;
				int		w		= (int)Math.Ceiling(Math.Ceiling((text_x + text_w + PAD_X * s) / step) * step);
				w	= Math.Min(w, (int)(m_area.Width * MAX_WIDTH));
				int		h		= (int)Math.Ceiling(Math.Max(left_h, text_h) + PAD_Y * 2 * s);

				Bitmap	bmp	= new Bitmap(w, h, PixelFormat.Format32bppPArgb);
				using(Graphics g = Graphics.FromImage(bmp)){
					// ClearType 은 투명한 바탕에서 글자 둘레가 물든다
					g.TextRenderingHint	= TextRenderingHint.AntiAlias;
					g.Clear(Color.FromArgb(m_moving? 225: 190, 16, 22, 32));
					using(SolidBrush color = new SolidBrush(m_color))
					using(SolidBrush first = new SolidBrush(Color.White))
					using(SolidBrush rest = new SolidBrush(Color.FromArgb(0xDC, 0xE3, 0xEA)))
					using(SolidBrush name = new SolidBrush(Color.FromArgb(0xB8, 0xC2, 0xCC)))
					using(Pen split = new Pen(Color.FromArgb(70, 255, 255, 255), Math.Max(1, (int)s))){
						g.FillRectangle(color, 0, 0, (int)Math.Round(BAR * s), h);
						float	x	= (BAR + PAD_X) * s, y	= (h - left_h) / 2;
						g.DrawString(label, m_font_label, color, new RectangleF(x, y, left_w + 1, label_h), fmt);
						if(m_name != "")	g.DrawString(m_name, m_font_name, name, new RectangleF(x, y + label_h, left_w + 1, name_h), fmt);
						int		sx	= (int)(x + left_w + PAD_X * s);
						g.DrawLine(split, sx, PAD_Y * s, sx, h - PAD_Y * s);
						y	= (h - text_h) / 2;
						for(int i=0; i<lines.Count; i++){
							g.DrawString(lines[i], (i == 0)? m_font_first: m_font_rest, (i == 0)? first: rest,
										new RectangleF(text_x, y, Math.Max(1, w - text_x - PAD_X * s / 2), heights[i] + 1), fmt);
							y	+= heights[i];
						}
					}
					if(m_moving){
						int		t	= Math.Max(2, (int)Math.Round(2 * s));
						using(Pen p = new Pen(ControlPaint.Light(m_color, 0.6f), t)){
							p.Alignment	= PenAlignment.Inset;
							g.DrawRectangle(p, 0, 0, w, h);
						}
					}
				}
				return bmp;
			}
		}
		static private float measure(Graphics g, string s, Font f, StringFormat fmt)
		{
			return (float)Math.Ceiling(g.MeasureString(s, f, new SizeF(100000, 1000), fmt).Width) + 1;
		}
		// 투명도가 있는 그림을 창에 올린다. 크기도 함께 바뀐다
		private bool put_bitmap(Bitmap bmp)
		{
			IntPtr	hwnd	= Handle;
			IntPtr	screen	= GetDC(IntPtr.Zero);
			IntPtr	mem		= CreateCompatibleDC(screen);
			IntPtr	hbmp	= IntPtr.Zero, old	= IntPtr.Zero;
			try{
				hbmp	= bmp.GetHbitmap(Color.FromArgb(0));
				old		= SelectObject(mem, hbmp);
				POINT	dst	= new POINT(), src	= new POINT();
				dst.x	= m_bounds.X;
				dst.y	= m_bounds.Y;
				SIZE	size;
				size.cx	= bmp.Width;
				size.cy	= bmp.Height;
				BLENDFUNCTION	blend	= new BLENDFUNCTION();
				blend.alpha		= m_alpha;
				blend.format	= 1;		// AC_SRC_ALPHA
				return UpdateLayeredWindow(hwnd, screen, ref dst, ref size, mem, ref src, 0, ref blend, 2);	// ULW_ALPHA
			}finally{
				if(old != IntPtr.Zero)	SelectObject(mem, old);
				if(hbmp != IntPtr.Zero)	DeleteObject(hbmp);
				DeleteDC(mem);
				ReleaseDC(IntPtr.Zero, screen);
			}
		}

		/*-------------------------------------------------------------------------
		 끌어서 옮기기
		---------------------------------------------------------------------------*/
		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if(!m_moving || (e.Button != MouseButtons.Left))	return;
			m_drag			= true;
			m_drag_offset	= e.Location;
			m_drag_from		= m_place;
			Capture			= true;
		}
		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if(!m_drag || (m_area.Width <= 0) || (m_area.Height <= 0))	return;
			Point	p	= new Point(m_bounds.X + e.X - m_drag_offset.X, m_bounds.Y + e.Y - m_drag_offset.Y);
			p.X	= Math.Max(m_area.X, Math.Min(m_area.Right - m_bounds.Width, p.X));
			p.Y	= Math.Max(m_area.Y, Math.Min(m_area.Bottom - m_bounds.Height, p.Y));
			Place	= new PointF((float)(p.X - m_area.X) / m_area.Width, (float)(p.Y - m_area.Y) / m_area.Height);
		}
		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			if(e.Button == MouseButtons.Left)	end_drag();
		}
		protected override void OnMouseCaptureChanged(EventArgs e)
		{
			base.OnMouseCaptureChanged(e);
			if(!Capture)	end_drag();
		}
		private void end_drag()
		{
			if(!m_drag)	return;
			m_drag	= false;
			Capture	= false;
			if((m_place != m_drag_from) && (PlaceChanged != null))	PlaceChanged(this, EventArgs.Empty);
		}

		/*-------------------------------------------------------------------------
		 창의 성질
		---------------------------------------------------------------------------*/
		protected override bool ShowWithoutActivation{	get{	return true;	}}
		protected override CreateParams CreateParams
		{
			get{
				CreateParams	p	= base.CreateParams;
				p.ExStyle	|= WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST;
				if(!m_moving)	p.ExStyle	|= WS_EX_TRANSPARENT;
				return p;
			}
		}
		protected override void CreateHandle()
		{
			// 창의 배율 문맥은 만들 때의 것으로 굳는다
			IntPtr	old	= enter_dpi();
			try{
				base.CreateHandle();
			}finally{
				leave_dpi(old);
			}
			m_dirty	= true;		// 창이 새로 만들어지면 올려 둔 그림이 없다
		}
		// base 를 부르지 않는다. 부르면 Application.OpenForms 에 들어 Useful.FixNewFormsDpi 가 크기를 바꾼다
		protected override void OnLoad(EventArgs e)
		{
		}
		protected override void OnPaintBackground(PaintEventArgs e)
		{
		}
		protected override void WndProc(ref Message m)
		{
			switch(m.Msg){
			case 0x0021:		// WM_MOUSEACTIVATE: 눌러도 앞의 창을 바꾸지 않는다
				m.Result	= new IntPtr(3);		// MA_NOACTIVATE
				return;
			case 0x02E0:		// WM_DPICHANGED: 크기는 게임 창의 폭으로만 정한다
				m.Result	= IntPtr.Zero;
				return;
			}
			base.WndProc(ref m);
		}

		/*-------------------------------------------------------------------------
		 모니터별 배율(v2) 문맥. Windows 10 1703 보다 옛 것이면 프로그램의 문맥 그대로
		---------------------------------------------------------------------------*/
		static private IntPtr enter_dpi()
		{
			try{
				return SetThreadDpiAwarenessContext(new IntPtr(-4));
			}catch(EntryPointNotFoundException){
				return IntPtr.Zero;
			}
		}
		static private void leave_dpi(IntPtr old)
		{
			if(old != IntPtr.Zero)	SetThreadDpiAwarenessContext(old);
		}

		/*-------------------------------------------------------------------------
		 Win32
		---------------------------------------------------------------------------*/
		private const int	WS_EX_TOPMOST		= 0x00000008;
		private const int	WS_EX_TRANSPARENT	= 0x00000020;
		private const int	WS_EX_TOOLWINDOW	= 0x00000080;
		private const int	WS_EX_LAYERED		= 0x00080000;
		private const int	WS_EX_NOACTIVATE	= 0x08000000;
		private const int	GWL_EXSTYLE			= -20;
		private const int	DWMWA_CLOAKED		= 14;
		private const uint	SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;
		private const uint	SWP_SHOWWINDOW = 0x0040, SWP_HIDEWINDOW = 0x0080, SWP_NOOWNERZORDER = 0x0200;
		private static readonly IntPtr	HWND_TOPMOST	= new IntPtr(-1);

		[StructLayout(LayoutKind.Sequential)]	private struct RECT{	public int left, top, right, bottom;	}
		[StructLayout(LayoutKind.Sequential)]	private struct POINT{	public int x, y;	}
		[StructLayout(LayoutKind.Sequential)]	private struct SIZE{	public int cx, cy;	}
		[StructLayout(LayoutKind.Sequential, Pack = 1)]
		private struct BLENDFUNCTION{	public byte op, flags, alpha, format;	}
		private delegate bool enum_proc(IntPtr hwnd, IntPtr param);

		[DllImport("user32.dll")]	private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
		[DllImport("user32.dll")]	private static extern bool IsWindow(IntPtr hwnd);
		[DllImport("user32.dll")]	private static extern bool IsWindowVisible(IntPtr hwnd);
		[DllImport("user32.dll")]	private static extern bool IsWindowEnabled(IntPtr hwnd);
		[DllImport("user32.dll")]	private static extern bool EnableWindow(IntPtr hwnd, bool enable);
		[DllImport("user32.dll")]	private static extern bool IsIconic(IntPtr hwnd);
		[DllImport("user32.dll")]	private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
		[DllImport("user32.dll")]	private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
		[DllImport("user32.dll")]	private static extern bool ClientToScreen(IntPtr hwnd, ref POINT p);
		[DllImport("user32.dll")]	private static extern IntPtr GetForegroundWindow();
		[DllImport("user32.dll")]	private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
		[DllImport("user32.dll", CharSet = CharSet.Unicode)]	private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
		[DllImport("user32.dll")]	private static extern int GetWindowLong(IntPtr hwnd, int index);
		[DllImport("user32.dll")]	private static extern bool EnumWindows(enum_proc proc, IntPtr param);
		[DllImport("user32.dll")]	private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
		[DllImport("user32.dll")]	private static extern IntPtr GetDC(IntPtr hwnd);
		[DllImport("user32.dll")]	private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
		[DllImport("user32.dll")]	private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr screen, ref POINT dst, ref SIZE size, IntPtr mem, ref POINT src, int key, ref BLENDFUNCTION blend, int flags);
		[DllImport("kernel32.dll")]	private static extern uint GetCurrentProcessId();
		[DllImport("gdi32.dll")]	private static extern IntPtr CreateCompatibleDC(IntPtr dc);
		[DllImport("gdi32.dll")]	private static extern bool DeleteDC(IntPtr dc);
		[DllImport("gdi32.dll")]	private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
		[DllImport("gdi32.dll")]	private static extern bool DeleteObject(IntPtr obj);
		[DllImport("dwmapi.dll")]	private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
	}
}
