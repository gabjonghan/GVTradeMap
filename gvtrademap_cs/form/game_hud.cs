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
		private const int		MAX_LINES		= 5;	// 사용자 결정 2027-01-01. 나침반이 있으면 두 줄, 퀘스트 창 위에는 네 줄까지라야 들어간다
		private const float		BASE_WIDTH		= 1280;		// 글자 크기의 기준이 되는 게임 창의 폭
		private const float		MIN_SCALE		= 0.8f;		// 창이 작아도 이보다 작은 글자는 읽을 수 없다
		private const float		MAX_WIDTH		= 0.57f;	// 게임 창 폭에 대한 비율
		private const float		COVER_LIMIT		= 0.1f;		// 다른 창이 이만큼 덮으면 숨긴다
		private const int		CHECK_MS		= 100;		// 가려졌는지 살피는 간격
		// 1280 폭에서의 크기(픽셀)
		private const float		FONT_FIRST		= 20, FONT_REST	= 15, FONT_LABEL	= 15, FONT_NAME	= 12;
		private const float		GLASS_EDGE		= 5, PAD_X	= 8, PAD_Y	= 6, NAME_MAX	= 110;
		private const float		STEP			= 16;		// 폭은 이 단위로 올린다(숫자가 바뀔 때마다 떨리지 않게)

		private static readonly Color[]	COLORS	= { Color.FromArgb(0xFF, 0xB0, 0x2E), Color.FromArgb(0x5C, 0xC6, 0xE8) };
		public static readonly PointF	DEFAULT_PLACE	= new PointF(0.145f, 0);		// 게임의 제목 명패("퀘스트정보") 바로 오른쪽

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

		/// <summary>왼쪽 위의 자리. 왼쪽을 맞추므로 글의 길이가 달라도 같은 자리에 뜬다(사용자 결정 2027-01-01. 가운데에 두면 펼친 도시 지도와 겹친다). 게임 화면의 폭·높이에 대한 비율(0~1)</summary>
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
		/// <summary>퀘스트 창이 떠 있는 동안: 늘 맨 위에 둔다(퀘스트 창의 제목을 가리지 않게)</summary>
		[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public bool IsOverQuest
		{
			get{	return m_is_over_quest;	}
			set{
				if(value == m_is_over_quest)	return;
				m_is_over_quest	= value;
				m_dirty			= true;
			}
		}
		private bool			m_is_over_quest;
		/// <summary>위쪽 나침반이 떠 있다. 그 위에 두 줄까지 들어간다</summary>
		[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public bool IsUnderSky
		{
			get{	return m_is_under_sky;	}
			set{
				if(value == m_is_under_sky)	return;
				m_is_under_sky	= value;
				m_dirty			= true;
			}
		}
		private bool			m_is_under_sky;
		private const float		TOP_EDGE	= -3, BOX_RIGHT	= 800;		// 맨 위(그림자만큼 올린다), 제목 줄의 설명 글은 가려도 된다: 사용자 결정 2027-01-01. 퀘스트 창은 122 부터라 다섯 줄까지 들어간다), 오른쪽 끝(펼친 도시 지도는 806 부터다). 1280 폭 기준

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
		 게임 화면의 가운데는 늘 바라보는 방향이다. 진행 방향을 위에 두면 시점을 돌렸을 때 모두 그만큼 어긋난다(사용자 지적 2026-12-31)
		 글은 SetState 의 lines 두 줄까지
		---------------------------------------------------------------------------*/
		private readonly bool	m_is_dial;
		public const int		NO_TURN	= 999;		// 그 방향이 없다
		private int				m_turn	= NO_TURN, m_go = NO_TURN;
		private const float		DIAL_W	= 620, DIAL_H = 320, DIAL_C = 170, RING_X = 150, RING_Y = 110;		// 1280 폭에서의 크기와, 위에서 내 배의 자리(SHIP_DOWN)까지
		/*-------------------------------------------------------------------------
		 게임 화면의 원근(사용자 지적 2026-12-31: 화살표를 더블클릭해도 그만큼 돌지 않는다. 위에서 내려다본 각도로 그렸었다).
		 바라보는 방향에서 d 도인 곳은 수평선에서 가운데로부터 FOCAL x tan(d) 떨어져 있다.
		 FOCAL 은 해안 곶 열 곳의 지도 방위와 화면의 자리를 견줘 쟀다(1280 폭. 570~710, 맞춘 값 595 에서 어긋남 15 픽셀)
		---------------------------------------------------------------------------*/
		private const float		FOCAL	= 595, RANGE = 29;
		private float			m_horizon	= 195;		// 가운데에서 수평선까지(720 높이에서). 시점에 따라 다르다
		/// <summary>게임 화면에서 찾은 수평선의 높이(720 높이에서 위부터). 0 이면 앞의 값을 둔다</summary>
		public void SetHorizon(int y)
		{
			if((y <= 0) || (Math.Abs(360 - y - m_horizon) < 2))	return;
			m_horizon	= 360 - y;
			m_dirty		= true;
		}
		// 가까운 곳은 수평선이 아니라 내 배 둘레의 바다 위에 찍는다(사용자 요청 2027-01-01). 배까지 거리 CAMERA 인 눈에서 본 자리다.
		// CAMERA 는 어림값(측량 좌표). 멀면 저절로 수평선에 붙는다
		private const float		CAMERA	= 6;
		// 내 배가 바다에 떠 있는 자리는 화면의 가운데보다 아래다(시점을 바꿔 가며 네 화면에서 400~410. 720 높이). 가운데에서 그리면
		// 화살촉을 더블클릭했을 때 몇 도씩 모자라게 돈다(사용자 지적 2027-01-01. 17도를 가리킨 곳이 12도였다)
		private const float		SHIP_DOWN	= 45;
		private float			m_near	= 9999;			// 다음 목표까지의 거리(측량 좌표)
		public void SetNear(float dist)
		{
			dist	= (dist < 60)? (float)Math.Round(dist): 9999;
			if(dist == m_near)	return;
			m_near	= dist;
			m_dirty	= true;
		}
		// 가운데에서 오른쪽으로, 수평선에서 아래로(720 높이에서의 픽셀). 배의 앞이 아니면 배 바로 앞까지만 내린다
		private PointF sea_point(float degree, float dist)
		{
			double	a	= degree * Math.PI / 180, deep = Math.Max(CAMERA * 0.5, CAMERA + dist * Math.Cos(a));
			return new PointF((float)(FOCAL * Math.Sin(a) * dist / deep), (float)Math.Max(0, Math.Min(m_horizon + SHIP_DOWN - 44, (m_horizon + SHIP_DOWN) * CAMERA / deep)));
		}
		static private float screen_x(float degree){	return FOCAL * (float)Math.Tan(degree * Math.PI / 180);	}
		/// <summary>바라보는 방향에서 가야 할 방향까지(turn), 나아가는 방향까지(go)의 각도. 오른쪽이 +</summary>
		private string			m_turn_name	= "";		// 갈 방향 화살표의 이름(변침점 N, 목적지)
		public void SetTurn(int turn, int go, string name)
		{
			if((turn == m_turn) && (go == m_go) && (name == m_turn_name))	return;
			m_turn_name	= name;
			m_turn	= turn;
			m_go	= go;
			m_dirty	= true;
		}
		/*-------------------------------------------------------------------------
		 배를 중심으로 진행 방향(민트)에서 갈 방향(1P·2P 색)까지 휘는 화살표와 돌릴 각도(사용자 결정 2026-12-31. 시안 "휘어진 화살")
		 바다 위에 놓인 원이 원근으로 보이는 모양(타원)을 따라간다
		---------------------------------------------------------------------------*/
		private float seen_angle(float degree)
		{
			double	a	= degree * Math.PI / 180;
			return (float)(Math.Atan2(FOCAL * Math.Sin(a), Math.Max(40, m_horizon + SHIP_DOWN) * Math.Cos(a)) * 180 / Math.PI);
		}
		static private PointF ring_point(PointF c, float seen, float add, float s)
		{
			double	a	= seen * Math.PI / 180, x = Math.Sin(a) / RING_X, y = Math.Cos(a) / RING_Y;
			return dial_point(c, (float)(1 / Math.Sqrt(x * x + y * y) + add) * s, seen);
		}
		private Bitmap draw_dial()
		{
			float	s	= Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH);
			make_fonts(s, text_zoom(s));
			Bitmap	bmp	= new Bitmap((int)(DIAL_W * s), (int)(DIAL_H * s), PixelFormat.Format32bppPArgb);
			using(Graphics g = Graphics.FromImage(bmp))
			using(StringFormat fmt = new StringFormat(StringFormat.GenericTypographic)){
				g.SmoothingMode		= SmoothingMode.AntiAlias;
				g.TextRenderingHint	= TextRenderingHint.AntiAlias;
				g.Clear(Color.Transparent);
				PointF	c		= new PointF(bmp.Width / 2f, DIAL_C * s);
				float	from	= (m_go == NO_TURN)? 0: seen_angle(m_go), to = (m_turn == NO_TURN)? from: seen_angle(m_turn);
				float	turn	= to - from;
				while(turn > 180)	turn	-= 360;
				while(turn < -180)	turn	+= 360;
				PointF	p0	= ring_point(c, from, 0, s), p1 = ring_point(c, from + turn, 0, s);
				// 진행 방향: 배에서 고리까지의 짧은 선과 점
				using(Pen line = new Pen(Color.FromArgb(150, SKY_COLOR), 1.5f * s))	g.DrawLine(line, ring_point(c, from, -34, s), p0);
				if(Math.Abs(turn) >= 6){
					// 뒤로 갈수록 가늘고 옅은 띠. 끝은 화살촉
					const int	N	= 40;
					float		tip	= Math.Min(11, Math.Abs(turn) * 0.45f) * Math.Sign(turn), body = turn - tip;
					PointF[]	ribbon	= new PointF[N * 2 + 2];
					for(int k=0; k<=N; k++){
						float	a	= from + body * k / N, w = 0.6f + 3.6f * k / N;
						ribbon[k]				= ring_point(c, a, w, s);
						ribbon[N * 2 + 1 - k]	= ring_point(c, a, -w, s);
					}
					PointF[]	head	= new PointF[]{ ring_point(c, from + body, 10, s), p1, ring_point(c, from + body, -10, s), ring_point(c, from + body + tip * 0.25f, 0, s) };
					using(Pen dark = new Pen(Color.FromArgb(70, 4, 12, 28), 4 * s)){
						dark.LineJoin	= LineJoin.Round;
						g.DrawPolygon(dark, ribbon);
						g.DrawPolygon(dark, head);
					}
					using(LinearGradientBrush b = new LinearGradientBrush(p0, new PointF(p1.X + 0.1f, p1.Y + 0.1f), Color.FromArgb(120, SKY_COLOR), m_color)){
						b.WrapMode	= WrapMode.TileFlipXY;
						g.FillPolygon(b, ribbon);
					}
					using(SolidBrush b = new SolidBrush(m_color))	g.FillPolygon(b, head);
				}
				draw_dot(g, p0, 3.8f, SKY_COLOR, s);
				if(m_lines.Count > 0){
					// 글은 화살표가 휘는 쪽의 바깥. 각도가 작으면 진행 방향 쪽에 비켜 써서 항로를 가리지 않는다
					float	sign	= (turn < 0)? -1: 1, w0 = measure(g, m_lines[0], m_font_first, fmt), w1 = (m_lines.Count > 1)? measure(g, m_lines[1], m_font_name, fmt): 0;
					float	tw		= Math.Max(w0, w1), x, y;
					bool	is_wide	= Math.Abs(m_turn - m_go) >= 45;
					PointF	at		= ring_point(c, is_wide? from + turn / 2: from - sign * 16, 16, s);
					x	= is_wide? ((at.X >= c.X)? at.X: at.X - tw): (sign > 0)? at.X - tw: at.X;
					y	= at.Y - m_font_first.GetHeight(96) * (is_wide? 0.9f: 0.5f);
					x	= Math.Max(3 * s, Math.Min(bmp.Width - tw - 3 * s, x));
					y	= Math.Max(2 * s, y);
					bool	is_right	= is_wide? (at.X < c.X): (sign > 0);
					draw_outlined(g, m_lines[0], m_font_first, is_right? x + tw - w0: x, y, s, fmt, Color.White);
					if(m_lines.Count > 1)	draw_outlined(g, m_lines[1], m_font_name, is_right? x + tw - w1: x, y + m_font_first.GetHeight(96) * 0.95f, s, fmt, DIM_COLOR);
				}
			}
			return bmp;
		}
		static private void draw_dot(Graphics g, PointF p, float r, Color color, float s)
		{
			using(SolidBrush dark = new SolidBrush(Color.FromArgb(150, 4, 12, 28)))	g.FillEllipse(dark, p.X - (r + 1.6f) * s, p.Y - (r + 1.6f) * s, (r + 1.6f) * 2 * s, (r + 1.6f) * 2 * s);
			using(SolidBrush b = new SolidBrush(color))	g.FillEllipse(b, p.X - r * s, p.Y - r * s, r * 2 * s, r * 2 * s);
		}
		/*-------------------------------------------------------------------------
		 방위각(사용자 요청 2026-12-31): 화면 위쪽 가운데의 하늘에 방위를 숫자와 눈금으로 보인다.
		 눈금의 가운데(흰 선)는 게임 화면이 바라보는 방향이고, 꺾쇠와 숫자가 진행 방향, 색 세모가 갈 방향이다
		---------------------------------------------------------------------------*/
		private bool			m_is_sky;
		private int				m_heading, m_sky_to	= -1, m_sky_go	= -1, m_goal_to, m_city_to = -1;
		private string			m_goal	= "", m_point	= "";
		/*-------------------------------------------------------------------------
		 게임의 도시 지도 위에 갈 건물을 찍는다. area 는 지도의 자리(게임 화면에 대한 비율), 표시의 자리는 지도에 대한 비율
		---------------------------------------------------------------------------*/
		private bool			m_is_map, m_is_mini;
		private RectangleF		m_map_area;
		private List<KeyValuePair<PointF, string>>	m_marks	= new List<KeyValuePair<PointF, string>>();
		private const float		MAP_MARGIN	= 40;
		static public game_hud CreateMap(int slot, bool is_mini)
		{
			game_hud	h	= new game_hud(slot, true);
			h.m_is_map	= true;
			h.m_is_mini	= is_mini;
			return h;
		}
		public void SetMarks(RectangleF area, List<KeyValuePair<PointF, string>> marks)
		{
			bool	is_same	= (area == m_map_area) && (marks.Count == m_marks.Count);
			for(int i=0; is_same && (i<marks.Count); i++)	is_same	= (marks[i].Key == m_marks[i].Key) && (marks[i].Value == m_marks[i].Value);
			if(is_same)	return;
			m_map_area	= area;
			m_marks		= marks;
			m_dirty		= true;
		}
		private Point get_map_location()
		{
			float	s	= Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH);
			return new Point(m_area.X + (int)(m_map_area.X * m_area.Width - MAP_MARGIN * s), m_area.Y + (int)(m_map_area.Y * m_area.Height - MAP_MARGIN * s));
		}
		private Bitmap draw_map()
		{
			float	s	= Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH), m = MAP_MARGIN * s, r = (m_is_mini? 8: 14) * s;
			make_fonts(s, text_zoom(s));
			float	w	= m_map_area.Width * m_area.Width, h = m_map_area.Height * m_area.Height;
			Bitmap	bmp	= new Bitmap(Math.Max(1, (int)(w + m * 2)), Math.Max(1, (int)(h + m * 2)), PixelFormat.Format32bppPArgb);
			using(Graphics g = Graphics.FromImage(bmp))
			using(StringFormat fmt = new StringFormat(StringFormat.GenericTypographic))
			using(Pen dark = new Pen(Color.FromArgb(170, 4, 12, 28), (m_is_mini? 4: 6) * s))
			using(Pen color = new Pen(m_color, (m_is_mini? 2: 3) * s))
			using(SolidBrush fill = new SolidBrush(m_color))
			using(Pen edge = new Pen(Color.FromArgb(200, 4, 12, 28), 1.5f * s)){
				g.SmoothingMode		= SmoothingMode.AntiAlias;
				g.TextRenderingHint	= TextRenderingHint.AntiAlias;
				g.Clear(Color.Transparent);
				fmt.Alignment		= StringAlignment.Center;
				foreach(KeyValuePair<PointF, string> k in m_marks){
					float	x	= m + k.Key.X * w, y = m + k.Key.Y * h, t = 9 * s;
					g.DrawEllipse(dark, x - r, y - r, r * 2, r * 2);
					g.DrawEllipse(color, x - r, y - r, r * 2, r * 2);
					// 고리 위의 세모와 이름
					PointF[]	tip	= new PointF[]{ new PointF(x, y - r - 2 * s), new PointF(x - t * 0.8f, y - r - 2 * s - t), new PointF(x + t * 0.8f, y - r - 2 * s - t) };
					g.FillPolygon(fill, tip);
					g.DrawPolygon(edge, tip);
					Font	f	= m_is_mini? m_font_label: m_font_name;
					// 지도 끝에서 이름이 잘리지 않게 안으로 들인다
					float	half	= g.MeasureString(k.Value, f).Width / 2 + 4 * s;
					draw_outlined(g, k.Value, f, Math.Max(half, Math.Min(bmp.Width - half, x)), y - r - 3 * s - t - f.GetHeight(g), s, fmt, Color.White);
				}
			}
			return bmp;
		}
		static public game_hud CreateSky(int slot)
		{
			game_hud	h	= new game_hud(slot, true);
			h.m_is_sky	= true;
			return h;
		}
		public void SetHeading(int view, int to, int go, string goal, string point, int goal_to, int city_to)
		{
			if((view == m_heading) && (to == m_sky_to) && (go == m_sky_go) && (goal == m_goal) && (point == m_point) && (goal_to == m_goal_to) && (city_to == m_city_to))	return;
			m_city_to	= city_to;
			m_point		= point;
			m_goal		= goal;
			m_sky_go	= go;
			m_goal_to	= goal_to;
			m_heading	= view;
			m_sky_to	= to;
			m_dirty		= true;
		}
		/// <summary>지금 속도(사용자 요청 2027-01-01). 진행 방향 숫자의 곁에 쓴다. 모르면 ""</summary>
		public void SetSpeed(string speed)
		{
			if(speed == m_speed)	return;
			m_speed	= speed;
			m_dirty	= true;
		}
		private string			m_speed	= "";
		static public string GetDirectionName(float degree)
		{
			string[]	names	= new string[]{ "북", "북동", "동", "남동", "남", "남서", "서", "북서" };
			return names[(int)Math.Round((((degree % 360) + 360) % 360) / 45) % 8];
		}
		/*-------------------------------------------------------------------------
		 바다에 있는 동안의 그림(사용자 결정 2026-12-31. 시안 "휜 나침반" + "빛기둥" + "바다 위 항로")
		 위: 휜 나침반. 가운데의 흰 세모가 바라보는 방향, 민트 점이 진행 방향, 1P·2P 색 점이 갈 방향이고 둘 사이를 띠로 잇는다
		 수평선: 다음 체크포인트와 목적지의 방향에 빛기둥. 화면 밖이면 가까운 쪽 끝에 화살표
		 바다: 배 앞에서 체크포인트까지의 항로
		 좌우의 자리는 게임 화면의 원근과 같다(screen_x): 나침반의 눈금 바로 아래 수평선이 그 방향이다
		---------------------------------------------------------------------------*/
		private const float		SKY_W	= 740, SKY_TOP = 46, ARC_R = 900, ARC_Y = 54;		// SKY_TOP: 게임 화면 위에서 그림의 위까지, ARC_Y: 그림의 위에서 나침반 꼭대기까지
		private const float		EDGE	= 345;		// 가운데에서 이보다 멀면 게임의 단추와 겹친다
		static private float arc_y(float x){	return ARC_R - (float)Math.Sqrt(ARC_R * ARC_R - x * x);	}
		static private float to_side(float degree){	return ((degree % 360) + 540) % 360 - 180;	}
		static private int fade_alpha(float d, int max){	return (int)(max * Math.Max(0, Math.Min(1, (RANGE + 1 - Math.Abs(d)) / 9)));	}
		private Bitmap draw_sky()
		{
			float	s	= Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH);
			make_fonts(s, text_zoom(s));
			int		w	= (int)(SKY_W * s);
			float	cx	= w / 2f, ship_y = m_area.Height / 2f - SKY_TOP * s, sea_y = ship_y - m_horizon * s, top = ARC_Y * s;
			Bitmap	bmp	= new Bitmap(w, Math.Max(1, (int)Math.Max(ship_y - 30 * s, sea_y + 50 * s)), PixelFormat.Format32bppPArgb);
			using(Graphics g = Graphics.FromImage(bmp))
			using(StringFormat fmt = new StringFormat(StringFormat.GenericTypographic)){
				g.SmoothingMode		= SmoothingMode.AntiAlias;
				g.TextRenderingHint	= TextRenderingHint.AntiAlias;
				g.Clear(Color.Transparent);
				float	go	= to_side(m_sky_go - m_heading), to = to_side(m_sky_to - m_heading), goal = to_side(m_goal_to - m_heading), city = to_side(m_city_to - m_heading);

				if(m_sky_to >= 0){
					PointF	at	= sea_point(goal, m_near);
					bool	is_near	= (m_near < 9999) && (Math.Abs(at.X) <= EDGE);
					if(is_near)	draw_route(g, cx, ship_y, sea_y, go, to, s, sea_point(to, m_near));
					else		draw_route(g, cx, ship_y, sea_y, go, to, s, new PointF(screen_x(to), 0));
					if((m_city_to >= 0) && (m_goal != ""))		// 화면 밖이면 끝의 흰 화살표. 변침점도 같은 쪽 밖이면 그 아래에
						draw_pillar(g, cx, sea_y, city, 74, Color.White, m_goal, city >= goal, (Math.Abs(city) > RANGE) && (Math.Abs(goal) > RANGE) && ((city > 0) == (goal > 0)), s, fmt, null, true);
					draw_pillar(g, cx, sea_y, goal, 112, m_color, m_point, goal > city, false, s, fmt, is_near? at: (PointF?)null);
				}

				// 휜 나침반
				Func<float, float, PointF>	arc	= delegate(float d, float up){	float x = screen_x(d); return new PointF(cx + x * s, top + (arc_y(x) - up) * s);	};
				for(int pass=0; pass<2; pass++){
					for(float d=-RANGE; d<RANGE; d+=1){
						using(Pen p = new Pen(Color.FromArgb(fade_alpha(d + 0.5f, (pass == 0)? 110: 245), (pass == 0)? Color.FromArgb(4, 12, 28): Color.White), (pass == 0)? 4.5f * s: line_w(1.3f, s)))
							g.DrawLine(p, arc(d, 0), arc(d + 1, 0));
					}
				}
				for(int d=(int)Math.Ceiling(m_heading - RANGE); d<=m_heading+RANGE; d++){
					bool	is_ten	= d % 10 == 0;
					if((d % 2 != 0) && (d % 5 != 0))	continue;
					float	o	= d - m_heading;
					float	tick	= is_ten? -9: (d % 5 == 0)? -6: -3;
					using(Pen p = new Pen(Color.FromArgb(fade_alpha(o, 90), 4, 12, 28), 3.6f * s))	g.DrawLine(p, arc(o, 0), arc(o, tick - 1));
					using(Pen p = new Pen(Color.FromArgb(fade_alpha(o, is_ten? 255: 190), Color.White), is_ten? line_w(1.3f, s): 1.2f * s))	g.DrawLine(p, arc(o, 0), arc(o, tick));
					if(!is_ten)	continue;
					int		v		= ((d % 360) + 360) % 360;
					string	name	= (v % 90 == 0)? GetDirectionName(v): v.ToString();
					PointF	at		= arc(o, -11);
					draw_outlined(g, name, m_font_name, at.X - measure(g, name, m_font_name, fmt) / 2, at.Y, s, fmt, Color.FromArgb(fade_alpha(o, 255), (v % 90 == 0)? Color.White: DIM_COLOR));
				}
				// 진행 방향에서 갈 방향까지의 띠
				float	gc	= Math.Max(-RANGE, Math.Min(RANGE, go)), tc = Math.Max(-RANGE, Math.Min(RANGE, to));
				if((m_sky_to >= 0) && (Math.Abs(tc - gc) >= 1)){
					const int	N	= 24;
					for(int k=0; k<N; k++){
						using(Pen p = new Pen(Color.FromArgb(70 + 185 * k / N, m_color), 3 * s))	g.DrawLine(p, arc(gc + (tc - gc) * k / N, 5), arc(gc + (tc - gc) * (k + 1.1f) / N, 5));
					}
				}
				PointF	v0	= arc(0, 3);
				using(SolidBrush b = new SolidBrush(Color.White))	g.FillPolygon(b, new PointF[]{ v0, new PointF(v0.X - 4.5f * s, v0.Y - 8 * s), new PointF(v0.X + 4.5f * s, v0.Y - 8 * s) });
				if((m_sky_to >= 0) && (m_city_to >= 0) && (Math.Abs(city) <= RANGE))	draw_dot(g, arc(city, 5), 4, Color.White, s);		// 목적지의 방향
				draw_dot(g, arc(gc, 5), 4, SKY_COLOR, s);
				if(m_sky_to >= 0)	draw_dot(g, arc(tc, 5), 4.6f, m_color, s);
				// 숫자는 점의 위에: 진행 방향, 갈 방향. 가까우면 서로 바깥쪽으로
				string	t0	= m_sky_go.ToString() + "°" + ((m_speed != "")? " · " + m_speed: ""), t1 = m_sky_to.ToString() + "°";
				float	w0	= measure(g, t0, m_font_label, fmt), w1 = measure(g, t1, m_font_label, fmt), x0 = arc(gc, 0).X - w0 / 2, x1 = arc(tc, 0).X - w1 / 2;
				if((m_sky_to >= 0) && (Math.Abs(x1 + w1 / 2 - x0 - w0 / 2) < (w0 + w1) / 2 + 8 * s)){
					float	mid	= (x0 + w0 / 2 + x1 + w1 / 2) / 2;
					if(to >= go){	x0	= mid - w0 - 5 * s;	x1	= mid + 5 * s;	}
					else{			x1	= mid - w1 - 5 * s;	x0	= mid + 5 * s;	}
				}
				float	ty	= 12 * s + m_font_label.GetHeight(96);
				draw_outlined(g, t0, m_font_label, clamp(x0, 3 * s, w - w0 - 3 * s), arc(gc, 0).Y - ty, s, fmt, SKY_COLOR);
				if(m_sky_to >= 0)	draw_outlined(g, t1, m_font_label, clamp(x1, 3 * s, w - w1 - 3 * s), arc(tc, 0).Y - ty, s, fmt, m_color);
				// 목적지까지 남은 거리
				if((m_goal != "") && (m_city_to < 0))	draw_outlined(g, m_goal, m_font_label, cx - measure(g, m_goal, m_font_label, fmt) / 2, 2 * s, s, fmt, Color.White);
			}
			return bmp;
		}
		static private float clamp(float v, float min, float max){	return Math.Max(min, Math.Min(max, v));	}
		// 수평선의 그 방향에 선 빛기둥과 이름. 화면 밖이면 끝에 화살표
		private void draw_pillar(Graphics g, float cx, float sea_y, float d, float h, Color color, string name, bool is_right, bool is_low, float s, StringFormat fmt, PointF? near = null, bool is_city = false)
		{
			if(near != null)	sea_y	+= near.Value.Y * s;
			float	th	= m_font_label.GetHeight(96), tw = measure(g, name, m_font_label, fmt);
			if((near == null) && (Math.Abs(d) > RANGE)){
				float		side	= Math.Sign(d), ex = cx + side * EDGE * s, ey = Math.Max(sea_y - 6 * s, (ARC_Y + arc_y(EDGE) + 26) * s) + (is_low? 24 * s: 0);
				PointF[]	mark	= new PointF[]{ new PointF(ex + side * 12 * s, ey), new PointF(ex, ey - 9 * s), new PointF(ex + side * 3 * s, ey), new PointF(ex, ey + 9 * s) };
				using(Pen dark = new Pen(Color.FromArgb(80, 4, 12, 28), 4 * s))	g.DrawPolygon(dark, mark);
				using(SolidBrush b = new SolidBrush(color))	g.FillPolygon(b, mark);
				draw_outlined(g, name, m_font_label, (side > 0)? ex - tw - 8 * s: ex + 8 * s, ey - th / 2, s, fmt, color);
				return;
			}
			float	px	= (near != null)? near.Value.X: screen_x(d), x = cx + px * s, under = (ARC_Y + arc_y(px)) * s;		// under: 나침반의 선
			h	= Math.Max(14, Math.Min(h, (sea_y - under) / s - 26));
			foreach(float[] p in new float[][]{ new float[]{ 15, 34 }, new float[]{ 8, 75 }, new float[]{ 3, 255 } }){
				RectangleF	r	= new RectangleF(x - p[0] / 2 * s, sea_y - h * s, p[0] * s, h * s);
				using(LinearGradientBrush b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(0, color), Color.FromArgb((int)p[1], color), 90f))	g.FillRectangle(b, r);
			}
			// 수평선의 높이는 시점에 따라 조금 다르다. 바다에 비친 빛으로 이어 어긋나 보이지 않게 한다
			using(LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x - 4 * s, sea_y - 1, 8 * s, 26 * s + 2), Color.FromArgb(90, color), Color.FromArgb(0, color), 90f))	g.FillRectangle(b, x - 4 * s, sea_y, 8 * s, 26 * s);
			if(is_city){		// 도시는 고리를 둘러 변침점과 구분한다(사용자 요청 2027-01-01)
				using(Pen dark = new Pen(Color.FromArgb(110, 4, 12, 28), 4.5f * s))	g.DrawEllipse(dark, x - 7.5f * s, sea_y - 7.5f * s, 15 * s, 15 * s);
				using(Pen ring = new Pen(color, 2.2f * s))	g.DrawEllipse(ring, x - 7.5f * s, sea_y - 7.5f * s, 15 * s, 15 * s);
			}
			draw_dot(g, new PointF(x, sea_y), 3.4f, Color.White, s);
			// 이름과 거리·시간을 두 줄로 쓴다. 한 줄이면 길어서 반대쪽으로 넘어가 다른 기둥과 겹쳤다(사용자 지적 2027-01-01)
			int		cut	= name.IndexOf(" · ");
			string	sub	= (cut < 0)? "": name.Substring(cut + 3);
			if(cut >= 0)	name	= name.Substring(0, cut);
			float	nh	= m_font_label.GetHeight(96), w0 = measure(g, name, m_font_label, fmt), w1 = (sub == "")? 0: measure(g, sub, m_font_name, fmt), gap = 13 * s;
			float	sh	= m_font_name.GetHeight(96);
			tw	= Math.Max(w0, w1);
			bool	is_out	= is_right? (x + gap + tw > cx + (SKY_W / 2 - 4) * s): (x - gap - tw < cx - (SKY_W / 2 - 4) * s);
			bool	is_r	= is_right != is_out;
			float	ny	= sea_y - nh - sh - 6 * s;
			// 반대쪽으로 넘어갔거나 나침반의 숫자와 겹칠 만큼 수평선이 높으면 수평선 아래에
			if(is_out || (ny < under + 27 * s))	ny	= sea_y + 9 * s;
			float	tx	= is_r? x + gap: x - gap - tw;
			draw_outlined(g, name, m_font_label, is_r? tx: tx + tw - w0, ny, s, fmt, color);
			if(sub != "")	draw_outlined(g, sub, m_font_name, is_r? tx: tx + tw - w1, ny + nh, s, fmt, color);
		}
		// 배 앞에서 진행 방향으로 나가 갈 방향의 수평선으로 휘는 항로. 멀수록 가늘다
		private void draw_route(Graphics g, float cx, float ship_y, float sea_y, float go, float to, float s, PointF at)
		{
			sea_y	+= at.Y * s;
			if((ship_y - sea_y < 60 * s) || (Math.Abs(to) > 60) || (Math.Abs(go) > 80))	return;
			float		y0		= ship_y - 34 * s;		// 배 위에는 그리지 않는다
			ship_y	+= SHIP_DOWN * s;
			float		depth	= ship_y - sea_y, reach = (ship_y - y0) / depth;
			PointF		p0	= new PointF(cx + screen_x(go) * s * reach, y0);
			PointF		p2	= new PointF(cx + at.X * s, sea_y);
			PointF		p1	= new PointF(cx + screen_x(go) * s * 0.55f + (p2.X - cx) * 0.12f, ship_y - depth * 0.6f);
			const int	N	= 30;
			PointF[]	road	= new PointF[N * 2 + 2];
			for(int k=0; k<=N; k++){
				float	t	= (float)k / N, x = (1 - t) * (1 - t) * p0.X + 2 * t * (1 - t) * p1.X + t * t * p2.X, y = (1 - t) * (1 - t) * p0.Y + 2 * t * (1 - t) * p1.Y + t * t * p2.Y;
				float	half	= Math.Max(0.6f * s, 15 * s * (y - sea_y) / depth);
				road[k]					= new PointF(x - half, y);
				road[N * 2 + 1 - k]		= new PointF(x + half, y);
			}
			using(LinearGradientBrush b = new LinearGradientBrush(new PointF(0, y0 + 1), new PointF(0, sea_y - 1), Color.FromArgb(15, m_color), Color.FromArgb(190, m_color)))	g.FillPolygon(b, road);
		}
		static private readonly Color	SKY_COLOR	= Color.FromArgb(255, 150, 240, 215), DIM_COLOR = Color.FromArgb(255, 214, 224, 238);
		/*-------------------------------------------------------------------------
		 어느 하늘에서도 읽히게 진한 테두리를 두른 글자. 1P·2P 색은 하늘·바다와 비슷해(하늘색) 흰색을 섞어 밝게 쓴다
		 윤곽선으로 그린다: 맑은 고딕은 작은 크기에서 글자 그림으로 찍으면 획이 뭉개진다
		---------------------------------------------------------------------------*/
		static private void draw_outlined(Graphics g, string text, Font font, float x, float y, float s, StringFormat fmt, Color c)
		{
			if(string.IsNullOrEmpty(text))	return;
			Color	light	= Color.FromArgb(c.A, c.R + (255 - c.R) * 11 / 20, c.G + (255 - c.G) * 11 / 20, c.B + (255 - c.B) * 11 / 20);
			using(GraphicsPath p = new GraphicsPath(FillMode.Winding))
			using(Pen dark = new Pen(Color.FromArgb(c.A * 200 / 255, 4, 12, 28), Math.Max(2.6f * s, 3.2f)))
			using(SolidBrush color = new SolidBrush(light)){
				p.AddString(text, font.FontFamily, (int)font.Style, font.Size, new PointF(x, y), fmt);
				dark.LineJoin	= LineJoin.Round;
				g.DrawPath(dark, p);
				g.FillPath(color, p);
			}
		}
		// 유리 막대 위의 글자. 글자 그림으로 찍으면 배율 100% 에서 획이 깨져 보인다(사용자 지적 2027-01-02)
		static private void draw_plain(Graphics g, string text, Font font, Brush brush, RectangleF r, StringFormat fmt)
		{
			if(string.IsNullOrEmpty(text))	return;
			using(GraphicsPath p = new GraphicsPath(FillMode.Winding)){
				p.AddString(text, font.FontFamily, (int)font.Style, font.Size, r, fmt);
				g.FillPath(brush, p);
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
						bmp			= m_is_map? draw_map(): m_is_sky? draw_sky(): m_is_dial? draw_dial(): draw();
						m_bounds.Size	= bmp.Size;
						is_moved	= true;
					}
					if(is_moved && m_is_map)	m_bounds.Location	= get_map_location();
					else if(is_moved && m_is_sky)	m_bounds.Location	= new Point(m_area.X + (m_area.Width - m_bounds.Width) / 2, m_area.Y + (int)(SKY_TOP * Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH)));
					else if(is_moved)	m_bounds.Location	= m_is_dial? new Point(m_area.X + (m_area.Width - m_bounds.Width) / 2, m_area.Y + m_area.Height / 2 - (int)((DIAL_C - SHIP_DOWN) * Math.Max(MIN_SCALE, m_area.Width / BASE_WIDTH))): get_location();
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
		private bool get_game_area(out Rectangle area){	return GetGameArea(m_game, out area);	}
		static public bool IsForeground(IntPtr game){	return (game != IntPtr.Zero) && (GetForegroundWindow() == game);	}
		static public bool GetGameArea(IntPtr game, out Rectangle area)
		{
			area	= Rectangle.Empty;
			if((game == IntPtr.Zero) || !IsWindow(game) || !IsWindowVisible(game) || IsIconic(game) || is_cloaked(game))	return false;
			RECT	r;
			if(!GetClientRect(game, out r))	return false;
			POINT	a	= new POINT(), b	= new POINT();
			b.x	= r.right;
			b.y	= r.bottom;
			// 늘여 보이는 창에서도 화면의 자리가 나오게 두 귀퉁이를 따로 옮긴다
			if(!ClientToScreen(game, ref a) || !ClientToScreen(game, ref b))	return false;
			area	= Rectangle.FromLTRB(a.x, a.y, b.x, b.y);
			return (area.Width >= 200) && (area.Height >= 150);
		}
		private Point get_location()
		{
			float	s	= m_area.Width / BASE_WIDTH;
			bool	is_default	= m_place == DEFAULT_PLACE;
			int	x	= m_area.X + (int)Math.Round(m_area.Width * m_place.X);
			int	y	= m_area.Y + (int)Math.Round((is_default || (m_is_over_quest && !m_moving))? TOP_EDGE * s: m_area.Height * m_place.Y);
			// 게임 화면 밖으로 나가지 않게
			x	= Math.Max(m_area.X, Math.Min(m_area.Right - m_bounds.Width, x));
			y	= Math.Max(m_area.Y + (int)Math.Floor(Math.Min(0, TOP_EDGE * s)), Math.Min(m_area.Bottom - m_bounds.Height, y));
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
		/*-------------------------------------------------------------------------
		 바탕 없이 게임 화면 위에 바로 쓰는 글자를 얼마나 키울지(사용자 지적 2027-01-02: 배율 100% 화면에서 잘 안 보인다)
		 HUD 는 게임 창의 폭에 맞춰 그리므로 1280 폭에서는 글자가 12~15 픽셀뿐이다. 1920 폭(1.5)부터는 그대로 둔다
		---------------------------------------------------------------------------*/
		private const float		SMALL_ZOOM	= 1.25f;
		static private float text_zoom(float s)
		{
			return 1 + (SMALL_ZOOM - 1) * Math.Max(0, Math.Min(1, (1.5f - s) / 0.5f));
		}
		// 선은 작은 창에서도 이보다 가늘지 않게(픽셀)
		static private float line_w(float w, float s){	return Math.Max(w * s, 1.8f);	}
		private void make_fonts(float scale, float zoom = 1)
		{
			scale	*= zoom;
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
			make_fonts(s, 1 + (text_zoom(s) - 1) / 2);		// 바탕이 있으니 조금만 키운다
			List<string>	lines	= m_lines;
			if(lines.Count == 0)	lines	= new List<string>(new string[]{ "끌어서 옮기세요" });
			List<string>	source	= lines;
			string	label	= (m_slot == 0)? "1P": "2P";

			using(StringFormat fmt = new StringFormat(StringFormat.GenericTypographic)){
				fmt.FormatFlags		= StringFormatFlags.NoWrap;
				fmt.Trimming		= StringTrimming.EllipsisCharacter;
				float	left_w, text_w	= 0, text_h	= 0;
				List<float>	heights	= new List<float>();
				List<Font>	fonts	= new List<Font>();
				List<int>	from	= new List<int>();		// 그 줄이 나온 글(넘친 글은 여러 줄이 된다)
				int			limit	= (int)(m_area.Width * (m_is_over_quest? 0.84f: (m_place == DEFAULT_PLACE)? (m_is_under_sky? 920: BOX_RIGHT) / BASE_WIDTH - DEFAULT_PLACE.X: MAX_WIDTH));
				float	label_h	= m_font_label.GetHeight(96), name_h	= m_font_name.GetHeight(96);
				using(Bitmap tmp = new Bitmap(1, 1))
				using(Graphics g = Graphics.FromImage(tmp)){
					g.TextRenderingHint	= TextRenderingHint.AntiAlias;
					left_w	= (m_name != "")? Math.Min(NAME_MAX * s, measure(g, m_name, m_font_name, fmt)): 0;
					// 넘치는 글은 끊지 않고 다음 줄로 넘긴다(사용자 지적 2027-01-02). 제목이 길면 작은 글씨로
					float			room	= limit - (GLASS_EDGE * 2 + PAD_X * 4.5f + 6) * s - Math.Max(24 * s, label_h + 8 * s) - ((m_name != "")? left_w + PAD_X * s: 0);
					List<string>	show	= new List<string>();
					for(int i=0; i<lines.Count; i++){
						Font	f		= is_title(lines, i) && (measure(g, lines[i], m_font_first, fmt) <= room)? m_font_first: m_font_rest;
						string	rest	= lines[i];
						while(rest != ""){
							int		cut		= rest.Length, left = lines.Count - 1 - i;		// left: 뒤에 남은 글. 그 자리는 남겨 둔다
							if((measure(g, rest, f, fmt) > room) && (show.Count + 1 + left < MAX_LINES)){
								cut	= 1;
								while((cut < rest.Length) && (measure(g, rest.Substring(0, cut + 1), f, fmt) <= room))	cut++;
								int	space	= rest.LastIndexOf(' ', Math.Min(cut, rest.Length - 1));
								if(space > cut / 2)	cut	= space;
							}
							string	part	= rest.Substring(0, cut).TrimEnd();
							rest	= rest.Substring(cut).TrimStart();
							show.Add(part);
							fonts.Add(f);
							from.Add(i);
							heights.Add(f.GetHeight(96));
							text_w	= Math.Max(text_w, measure(g, part, f, fmt));
							text_h	+= heights[heights.Count - 1];
						}
					}
					source	= lines;
					lines	= show;
				}
				// 유리 막대(사용자 결정 2026-12-31: 네모 상자보다 낫다): 둥근 반투명 막대에 색 동그라미(1P·2P), 이름, 글
				float	badge	= Math.Max(24 * s, label_h + 8 * s), edge = GLASS_EDGE * s, name_w = (m_name != "")? left_w + PAD_X * s: 0;
				float	text_x	= edge + PAD_X * s + badge + PAD_X * s + name_w + PAD_X * s;
				float	step	= STEP * s;
				int		w		= (int)Math.Ceiling(Math.Ceiling((text_x + text_w + (PAD_X + 6) * s + edge) / step) * step);
				w	= Math.Min(w, limit);
				int		h		= (int)Math.Ceiling(Math.Max(badge, text_h) + PAD_Y * 2 * s + edge * 2);

				Bitmap	bmp	= new Bitmap(w, h, PixelFormat.Format32bppPArgb);
				using(Graphics g = Graphics.FromImage(bmp)){
					// ClearType 은 투명한 바탕에서 글자 둘레가 물든다
					g.TextRenderingHint	= TextRenderingHint.AntiAlias;
					g.SmoothingMode		= SmoothingMode.AntiAlias;
					g.Clear(Color.Transparent);
					RectangleF	box		= new RectangleF(edge, edge, w - edge * 2, h - edge * 2);
					float		round	= Math.Min(box.Height / 2, 24 * s);
					for(int k=(int)GLASS_EDGE; k>=1; k--){		// 옅은 그림자
						RectangleF	shade	= box;
						shade.Inflate(k * s, k * s);
						using(GraphicsPath p = round_rect(shade, round + k * s))
						using(SolidBrush b = new SolidBrush(Color.FromArgb(14, 4, 12, 28)))	g.FillPath(b, p);
					}
					using(GraphicsPath p = round_rect(box, round))
					using(LinearGradientBrush glass = new LinearGradientBrush(new PointF(0, box.Y - 1), new PointF(0, box.Bottom + 1), Color.FromArgb(m_moving? 215: 150, 46, 66, 100), Color.FromArgb(m_moving? 235: 185, 14, 24, 44)))
					using(LinearGradientBrush rim = new LinearGradientBrush(new PointF(0, box.Y - 1), new PointF(0, box.Bottom + 1), Color.FromArgb(150, Color.White), Color.FromArgb(35, Color.White))){
						g.FillPath(glass, p);
						if(m_moving)	using(Pen pen = new Pen(ControlPaint.Light(m_color, 0.6f), 2 * s))	g.DrawPath(pen, p);
						else			using(Pen pen = new Pen(rim, 1.2f * s))	g.DrawPath(pen, p);
					}
					using(SolidBrush color = new SolidBrush(m_color))
					using(SolidBrush dark = new SolidBrush(Color.FromArgb(255, 14, 24, 44)))
					using(SolidBrush first = new SolidBrush(Color.White))
					using(SolidBrush rest = new SolidBrush(DIM_COLOR))
					using(SolidBrush now = new SolidBrush(Color.FromArgb(255, 255, 226, 110)))
					using(Pen split = new Pen(Color.FromArgb(60, 255, 255, 255), Math.Max(1, (int)s))){
						float	mid	= h / 2f, bx = edge + PAD_X * s, x = bx + badge + PAD_X * s;
						g.FillEllipse(color, bx, mid - badge / 2, badge, badge);
						draw_plain(g, label, m_font_label, dark, new RectangleF(bx + (badge - measure(g, label, m_font_label, fmt)) / 2 + 0.5f * s, mid - label_h / 2, badge, label_h + 1), fmt);
						if(m_name != ""){
							draw_plain(g, m_name, m_font_name, rest, new RectangleF(x, mid - name_h / 2, left_w + 1, name_h + 1), fmt);
							float	sx	= x + name_w;
							g.DrawLine(split, sx, mid - badge * 0.42f, sx, mid + badge * 0.42f);
						}
						float	y	= (h - text_h) / 2;
						for(int i=0; i<lines.Count; i++){
							draw_plain(g, lines[i], fonts[i], is_now(source[from[i]])? now: (from[i] == 0)? first: rest,
										new RectangleF(text_x, y, Math.Max(1, w - text_x - PAD_X * s / 2 - edge), heights[i] + 1), fmt);
							y	+= heights[i];
						}
					}
				}
				return bmp;
			}
		}
		// 큰 글씨로 쓸 줄
		static private bool is_title(List<string> lines, int i){	return (i == 0) && !is_now(lines[i]);	}
		public const string	GOOD_BUY	= "살 만한  ", GOOD_SELL	= "팔 만한  ";		// 교역 창이 떠 있을 때의 노란 줄
		static private bool is_now(string s){	return s.StartsWith(voyage_plan.NOW, StringComparison.Ordinal) || s.StartsWith(GOOD_BUY, StringComparison.Ordinal) || s.StartsWith(GOOD_SELL, StringComparison.Ordinal);	}
		static private GraphicsPath round_rect(RectangleF r, float round)
		{
			GraphicsPath	p	= new GraphicsPath();
			float			d	= Math.Min(round * 2, Math.Min(r.Width, r.Height));
			p.AddArc(r.X, r.Y, d, d, 180, 90);
			p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
			p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
			p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
			p.CloseFigure();
			return p;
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
