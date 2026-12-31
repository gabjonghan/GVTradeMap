/*-------------------------------------------------------------------------

 정보표시윈도우

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 define
---------------------------------------------------------------------------*/
// 공유 항로 디버그
//#define	DEBUG_SHARE_ROUTES

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

using directx;
using Utility;
using gvo_base;
using gvo_net_base;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class info_windows {
		// 서브윈도우
		enum window_index {
			speed,	// 속도윈도우
			position,   // 위치윈도우
			share,	// 항로공유윈도우
			interest,   // 이자로부터의 경과 일수 윈도우
			build_ship, // 조선으로부터의 경과 일수 윈도우
			tcp_server, // TCP서버
			where,		// 서버와 지금 있는 곳(도시·해역). 쌓인 창들의 맨 위
		};

		// 화면 배율이 100% 일 때의 크기
		private const int WINDOW_SPACE = 3;		// 창 사이
		private const int PADDING = 4;			// 창 안쪽 여백

		private gvt_lib m_lib;
		private GvoDatabase m_db;
		private myship_info m_myship_info;

		private hittest_list m_windows;	  // 윈도우 사각형 관리
		private Point m_select_pos;  // 십자표시 (이전에 선택한) 위치
		private Point m_mouse_pos;	// 마우스위치

		private float m_scale;			// 화면 배율
		private int m_text_height;		// 글자 높이
		private int m_row_height;		// 한 줄의 높이

		// 배경색
		static private Color m_back_color = Color.FromArgb(220, 80, 80, 80);

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public info_windows(gvt_lib lib, GvoDatabase db, myship_info myship) {
			m_lib = lib;
			m_db = db;
			m_myship_info = myship;

			m_select_pos = new Point(0, 0);
			m_mouse_pos = new Point(0, 0);

			m_windows = new hittest_list();

			// 속도윈도우
			m_windows.Add(new hittest());
			// 위치윈도우
			m_windows.Add(new hittest());
			// 항로공유윈도우
			m_windows.Add(new hittest());
			// 이자로부터의 경과 일수 윈도우
			m_windows.Add(new hittest());
			// 조선으로부터의 경과 일수 윈도우
			m_windows.Add(new hittest());
			// TCP서버
			m_windows.Add(new hittest());
			// 서버와 지금 있는 곳
			m_windows.Add(new hittest());
		}

		/*-------------------------------------------------------------------------
		 위치 창의 너비
		 확대, 축소 단추가 이 창의 왼쪽에 붙는다
		---------------------------------------------------------------------------*/
		public int position_width { get { return m_windows[(int)window_index.position].rect.Width; } }

		/*-------------------------------------------------------------------------
		 오른쪽 아래에 쌓인 창들의 맨 위
		---------------------------------------------------------------------------*/
		public int stack_top {
			get {
				int top = m_windows[(int)window_index.position].rect.Y;
				for (int i = (int)window_index.share; i <= (int)window_index.where; i++) {
					if (m_windows[i].enable && (m_windows[i].rect.Y < top)) top = m_windows[i].rect.Y;
				}
				foreach (Rectangle r in m_timer_rects) if (r.Y < top) top = r.Y;
				return top;
			}
		}

		private int scaled(int size) {
			return (int)Math.Round(size * m_scale);
		}
		private int text_width(string str) {
			return m_lib.device.MeasureText(font_type.ui, str, Color.White).Width;
		}

		/*-------------------------------------------------------------------------
		 업데이트
		 주로 윈도우 위치
		 크기는 화면 배율과 글자 크기를 따른다
		---------------------------------------------------------------------------*/
		public void Update(Point select_pos, Point mouse_pos) {
			// 표시용정보
			m_select_pos = select_pos;
			m_mouse_pos = mouse_pos;

			m_scale = Useful.GetDpiRatio();
			m_text_height = m_lib.device.MeasureText(font_type.ui, "0", Color.White).Height;
			m_row_height = m_text_height + scaled(1);

			Size rect = new Size((int)m_lib.device.client_size.X, (int)m_lib.device.client_size.Y);
			int space = WINDOW_SPACE;
			// 좌표가 가장 길 때에 맞춘 너비
			int width = Math.Max(scaled(78), text_width(((Ships != null) ? "2P " : "") + "16383 , 8191") + scaled(PADDING) * 2);
			int bar_height = m_row_height + scaled(3);

			// 속도윈도우
			{
				hittest ht = m_windows[(int)window_index.speed];
				Size size = new Size(Math.Max(scaled(47), text_width("00.00Kt") + scaled(PADDING) * 2), (m_row_height + scaled(2)) * 3 - scaled(1));
				ht.rect = new Rectangle(rect.Width - size.Width - 3, 3, size.Width, size.Height);
			}

			// 위치윈도우
			{
				hittest ht = m_windows[(int)window_index.position];
				int rows = 5;
				if (Ships != null) {
					// "헬 마르세이유" / "1P 1230 , 4567" 두 줄씩(사용자 결정 2026-12-31)
					rows = m_lib.setting.show_where ? 8 : 6;
					if (m_lib.setting.show_where) for (int i = 0; i < 2; i++) width = Math.Max(width, text_width(place_of(i)) + scaled(PADDING) * 2);
				}
				Size size = new Size(width, m_row_height * rows + scaled(4));
				ht.rect = new Rectangle(rect.Width - size.Width, rect.Height - size.Height, size.Width, size.Height);
			}

			// 항로공유윈도우
			{
				hittest ht = m_windows[(int)window_index.share];

				// 상태에 따라서는 비표시가 된다
				ht.enable = true;
#if !DEBUG_SHARE_ROUTES
				if (!m_lib.setting.enable_share_routes) ht.enable = false;
#endif
				Size size = new Size(width, bar_height);
				Rectangle prect = m_windows[(int)window_index.position].rect;
				ht.rect = new Rectangle(rect.Width - size.Width, prect.Y - size.Height - space, size.Width, size.Height);
			}

			// 이자로부터의 경과 일수 윈도우
			{
				hittest ht = m_windows[(int)window_index.interest];

				// 상태에 따라서는 비표시가 된다
				ht.enable = true;
				if (!m_lib.setting.save_searoutes) ht.enable = false;
				// 서버 모드일 때는 유효
				if (m_lib.setting.is_server_mode) ht.enable = true;

				Size size = new Size(width, bar_height * ((Ships != null) ? 2 : 1));
				Rectangle prect = get_parent_window_rect((int)window_index.interest);
				ht.rect = new Rectangle(rect.Width - size.Width, prect.Y - size.Height - space, size.Width, size.Height);
			}

			// 조선으로부터의 경과 일수
			{
				hittest ht = m_windows[(int)window_index.build_ship];

				// 상태에 따라서는 비표시가 된다
				ht.enable = true;
				if (!m_lib.setting.save_searoutes) ht.enable = false;
				// 서버 모드일 때는 유효
				if (m_lib.setting.is_server_mode) ht.enable = true;
				if (!m_lib.setting.force_show_build_ship) {
					// 조선 중이 아닐 때는 비표시
					ht.enable = (Ships != null) ? (m_db.Chars[0].Build.IsNowBuild || m_db.Chars[1].Build.IsNowBuild) : m_db.Chars[m_myship_info.Slot].Build.IsNowBuild;
				}

				Size size = new Size(width, bar_height * ((Ships != null) ? 2 : 1));
				Rectangle prect = get_parent_window_rect((int)window_index.build_ship);
				ht.rect = new Rectangle(rect.Width - size.Width, prect.Y - size.Height - space, size.Width, size.Height);
			}

			// TCP서버
			{
				hittest ht = m_windows[(int)window_index.tcp_server];

				// 상태에 따라서는 비표시가 된다
				ht.enable = true;
				if (!m_lib.setting.is_server_mode) ht.enable = false;

				Size size = new Size(width, bar_height);
				Rectangle prect = get_parent_window_rect((int)window_index.tcp_server);
				ht.rect = new Rectangle(rect.Width - size.Width, prect.Y - size.Height - space, size.Width, size.Height);
			}

			// 사용자 타이머. 끝나는 순서로 TIMER_BARS 개까지 쌓고, 더 있으면 마지막 줄에 "+N"
			m_timer_rects.Clear();
			m_timer_shown = m_db.Timers.Sorted;
			{
				Rectangle prect = get_parent_window_rect((int)window_index.where);
				int count = Math.Min(m_timer_shown.Count, TIMER_BARS);
				int y = prect.Y;
				for (int i = 0; i < count; i++) {
					y -= bar_height + space;
					m_timer_rects.Add(new Rectangle(rect.Width - width, y, width, bar_height));
				}
			}

			// 서버와 지금 있는 곳. 글이 길면 왼쪽으로 넓힌다
			{
				hittest ht = m_windows[(int)window_index.where];
				ht.enable = m_lib.setting.show_where && (Ships == null) && ((WhereText != "") || (WhereServer != ""));		// 배가 둘이면 아래 좌표와 함께 쓴다
				// 서버는 작게, 있는 곳의 이름은 크게 쓴다
				int height = m_lib.device.MeasureText(font_type.ui_big, "가", Color.White).Height;
				string t = where_short(WhereText);
				int need = text_width(WhereServer) + scaled(PADDING) * 3 + ((t != "") ? m_lib.device.MeasureText(font_type.ui_big, t, Color.White).Width : 0);
				Size size = new Size(Math.Max(width, need), Math.Max(bar_height, height + scaled(2)));
				Rectangle prect = get_parent_window_rect((int)window_index.where);
				if (m_timer_rects.Count > 0) prect = m_timer_rects[m_timer_rects.Count - 1];
				ht.rect = new Rectangle(rect.Width - size.Width, prect.Y - size.Height - space, size.Width, size.Height);
			}
		}
		// 타이머 막대(m_windows 와 따로 둔다. 개수가 바뀐다)
		private const int TIMER_BARS = 4;
		private List<Rectangle> m_timer_rects = new List<Rectangle>();
		private List<user_timers.timer> m_timer_shown = new List<user_timers.timer>();
		private int timer_index(Point point) {
			for (int i = 0; i < m_timer_rects.Count; i++) if (m_timer_rects[i].Contains(point)) return i;
			return -1;
		}
		// 막대에 쓰는 이름. 값이 들어갈 자리를 남기고 넘치면 줄인다
		private string timer_label(user_timers.timer t, string value, int width) {
			int room = width - scaled(PADDING) * 3 - text_width(value);
			string name = m_db.Timers.Who(t) + t.name;
			if (text_width(name) <= room) return name;
			while ((name.Length > 1) && (text_width(name + "…") > room)) name = name.Substring(0, name.Length - 1);
			return name + "…";
		}
		// 서버와 지금 있는 곳의 글(메인 창이 넣는다. 사용자 요청 2026-12-25: 이자일수 위에 같은 모양으로)
		// 막대에는 다섯 글자까지만 쓴다. 넘으면 네 글자 + "…"(말줄임표 한 글자. 사용자 요청 2026-12-26). 온전한 이름은 툴팁에 나온다
		private string where_short(string text) {
			return (text.Length > 5) ? text.Substring(0, 4) + "…" : text;
		}
		// 배가 둘일 때의 "헬 마르세이유". 자리를 모르면 서버만
		private string place_of(int slot) {
			string text = (slot == 0) ? WhereText : WhereText2;
			if (text.Length > 9) text = text.Substring(0, 8) + "…";
			return (((slot == 0) ? WhereServer : WhereServer2) + " " + text).Trim();
		}
		public delegate bool ship_pos(ship_state ship, out Point pos);
		public ship_pos ShipPos;		// 배의 자리(도시에 있으면 그 도시). 메인 창이 넣는다
		// 배가 둘일 때 가리킨 자리가 1P(0)·2P(1)의 줄인가. 아니면 -1
		private int ship_row_at(Point point) {
			if (Ships == null) return -1;
			int row = (point.Y - m_windows[(int)window_index.position].rect.Y - scaled(2)) / Math.Max(1, m_row_height) - 2, each = m_lib.setting.show_where ? 2 : 1;
			return ((row >= 0) && (row < each * 2)) ? row / each : -1;
		}
		public Color WhereColor = Color.White;		// 있는 곳의 종류를 나타내는 색(바다, 도시, 상륙지)
		public string WhereServer2 = "";
		public string WhereText2 = "";		// 2P 가 있는 곳. Ships 가 있을 때만 쓴다
		static private Color ship_color(int slot) { return (slot == 0) ? Color.FromArgb(255, 255, 190, 110) : Color.FromArgb(255, 150, 205, 255); }
		public MethodInvoker ServerMenu;		// 서버를 고르는 메뉴를 띄운다(메인 창이 넣는다)
		public ship_state[] Ships;		// 배가 둘일 때만(1P, 2P). 하나면 null
		public string WhereText = "";		// 있는 곳(도시, 상륙지, 해역)
		public string WhereServer = "";		// 서버의 짧은 이름

		/*-------------------------------------------------------------------------
		 기준이 되는 윈도우 사각형을 얻는다
		 그리기 대상 윈도우 사각형을 반환한다
		---------------------------------------------------------------------------*/
		private Rectangle get_parent_window_rect(int start_index) {
			start_index--;  // 하나 앞의 윈도우
			if (start_index <= (int)window_index.position) {
				return m_windows[(int)window_index.position].rect;
			}
			for (; start_index > (int)window_index.position; start_index--) {
				if (m_windows[start_index].enable) {
					return m_windows[start_index].rect;
				}
			}
			return m_windows[(int)window_index.position].rect;
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		public void Draw() {
			// 현재위치그리기
			draw_gpos();
			// 속도그리기
			draw_speed();
			// 항로공유
			draw_bar(window_index.share, "항로공유", m_db.ShareRoutes.ShareList.Count.ToString());
			// 이자로부터의 경과 일수
			if (Ships != null) draw_bar_two(window_index.interest, "이자", new string[] { m_db.Chars[0].Interest.GetDays().ToString() + "일", m_db.Chars[1].Interest.GetDays().ToString() + "일" });
			else draw_bar(window_index.interest, "이자일수", m_db.Chars[m_myship_info.Slot].Interest.GetDays().ToString() + "일");
			// 조선으로부터의 경과 일수 윈도우
			if (Ships != null) draw_bar_two(window_index.build_ship, "조선", new string[] { m_db.Chars[0].Build.GetBarString(), m_db.Chars[1].Build.GetBarString() });
			else draw_bar(window_index.build_ship, m_db.Chars[m_myship_info.Slot].Build.GetBarLabel(), m_db.Chars[m_myship_info.Slot].Build.GetBarString());
			// TCP서버
			draw_bar(window_index.tcp_server, "TCP SERVER", "");
			// 타이머
			for (int i = 0; i < m_timer_rects.Count; i++) {
				Rectangle r = m_timer_rects[i];
				user_timers.timer t = m_timer_shown[i];
				bool is_more = (i == TIMER_BARS - 1) && (m_timer_shown.Count > TIMER_BARS);
				string value = is_more ? "+" + (m_timer_shown.Count - TIMER_BARS + 1).ToString() : t.RemainShort;
				string label = is_more ? "타이머" : timer_label(t, value, r.Width);
				// 끝난 것은 노랑, 10분 안쪽은 주황
				Color color = Color.White;
				if (!is_more) {
					if (t.IsDone) color = Color.FromArgb(255, 255, 225, 90);
					else if (t.Remain.TotalMinutes < 10) color = Color.FromArgb(255, 255, 170, 80);
				}
				draw_back(r);
				int pos_y = r.Y + (r.Height - m_text_height) / 2;
				draw_text(label, r.X + scaled(PADDING), pos_y, m_label_color);
				draw_text_r(value, r.Right - scaled(PADDING), pos_y, color);
			}
			// 서버와 지금 있는 곳
			{
				hittest ht = m_windows[(int)window_index.where];
				if (ht.enable) {
					draw_back(ht.rect);
					draw_text(WhereServer, ht.rect.X + scaled(PADDING), ht.rect.Y + (ht.rect.Height - m_text_height) / 2, m_label_color);
					string t = where_short(WhereText);
					if (t != "") {
						Rectangle big = m_lib.device.MeasureText(font_type.ui_big, t, Color.White);
						m_lib.device.DrawText(font_type.ui_big, t, ht.rect.Right - scaled(PADDING) - big.Width, ht.rect.Y + (ht.rect.Height - big.Height) / 2 - 1, WhereColor);
					}
				}
			}
		}

		/*-------------------------------------------------------------------------
		 글자 그리기
		---------------------------------------------------------------------------*/
		static private readonly Color m_label_color = Color.FromArgb(255, 200, 200, 200);

		private void draw_text(string str, int x, int y, Color color) {
			m_lib.device.DrawText(font_type.ui, str, x, y - 1, color);
		}
		private void draw_text_r(string str, int right, int y, Color color) {
			draw_text(str, right - text_width(str), y, color);
		}

		/*-------------------------------------------------------------------------
		 창의 배경을 그린다
		---------------------------------------------------------------------------*/
		private void draw_back(Rectangle rect) {
			Vector3 pos = new Vector3(rect.X, rect.Y, 0.1f);
			Vector2 size = new Vector2(rect.Width, rect.Height);

			m_lib.device.DrawFillRect(pos, size, m_back_color.ToArgb());
			m_lib.device.DrawLineRect(pos, size, Color.Black.ToArgb());
		}

		/*-------------------------------------------------------------------------
		 현재 위치 그리기
		 덤으로 확대축소율도 그린다
		---------------------------------------------------------------------------*/
		private void draw_gpos() {
			Rectangle rect = m_windows[(int)window_index.position].rect;
			draw_back(rect);

			int left = rect.X + scaled(PADDING);
			int right = rect.Right - scaled(PADDING);
			int pos_y = rect.Y + scaled(2);

			// 확대축소율 배율
			int scale = (int)Math.Round((double)m_lib.loop_image.ImageScale * 100);
			draw_text("지도", left, pos_y, m_label_color);
			draw_text_r(String.Format("{0}%", scale), right, pos_y, Color.White);

			// 계절
			pos_y += m_row_height;
			draw_text("계절", left, pos_y, m_label_color);
			if (m_db.GvoSeason.now_season == gvo_season.season.summer) {
				draw_text_r("여름", right, pos_y, Color.FromArgb(255, 255, 200, 90));
			} else {
				draw_text_r("겨울", right, pos_y, Color.FromArgb(255, 140, 210, 255));
			}

			// 본인 배의 위치. 배가 둘이면 1P·2P 를 한 줄씩
			Point tmp_p;
			foreach (ship_state ship in Ships ?? new ship_state[] { null }) {
				pos_y += m_row_height;
				string my_pos = "--- , ---";
				if ((ship != null) && m_lib.setting.show_where) {
					draw_text(place_of(ship.slot), left, pos_y, ship_color(ship.slot));
					pos_y += m_row_height;
				}
				Point at = m_myship_info.pos;
				bool is_known = (ship != null) ? ShipPos(ship, out at) : m_myship_info.is_analized_pos;
				tmp_p = game_pos_2_map_pos_for_debug(at);
				if (is_known) {
					my_pos = String.Format("{0} , {1}", tmp_p.X, tmp_p.Y);
				}
				if (ship != null) draw_text(ship.Label, left, pos_y, ship_color(ship.slot));
				draw_text_r(my_pos, right, pos_y, (ship != null) ? ship_color(ship.slot) : Color.White);
			}

			// 좌클릭한 위치
			pos_y += m_row_height;
			tmp_p = game_pos_2_map_pos_for_debug(m_select_pos);
			draw_text_r(String.Format("{0} , {1}", tmp_p.X, tmp_p.Y), right, pos_y, Color.White);

			// 현재 마우스 위치
			pos_y += m_row_height;
			Point gpos = transform.client_pos2_game_pos(m_mouse_pos, m_lib.loop_image);
			tmp_p = game_pos_2_map_pos_for_debug(gpos);
			draw_text_r(String.Format("{0} , {1}", tmp_p.X, tmp_p.Y), right, pos_y, Color.White);

			{
				// 좌클릭한 위치에 십자 커서 표시
				// 지도 좌표로 변환
				Vector2 p = m_lib.loop_image.GlobalPos2LocalPos(transform.game_pos2_map_pos(transform.ToVector2(m_select_pos), m_lib.loop_image));
				// 루프를 고려한다
				p = m_lib.loop_image.AjustLocalPos(p);

				m_lib.device.sprites.BeginDrawSprites(m_lib.icons.texture);
				m_lib.device.sprites.AddDrawSpritesNC(new Vector3(p.X, p.Y, 0.3f),
										m_lib.icons.GetIcon(icons.icon_index.select_cross));
				m_lib.device.sprites.EndDrawSprites();
			}
		}

		/*-------------------------------------------------------------------------
		 디버그용으로 측량 좌표계에서 지도 좌표계로 변환한다
		 디버그 플래그가 서 있지 않을 때는 그대로 반환한다
		---------------------------------------------------------------------------*/
		private Point game_pos_2_map_pos_for_debug(Point p) {
			// 디버그 플래그가 없는 경우에는 그대로 반환한다
			if (!m_lib.setting.debug_flag_show_potision) return p;
			return transform.game_pos2_map_pos(p, m_lib.loop_image);
		}

		/*-------------------------------------------------------------------------
		 속도그리기
		 덤으로 진행 방향도 그린다
		 위에서부터 속도, 측량으로 얻은 각도, 나침반으로 얻은 각도
		---------------------------------------------------------------------------*/
		private void draw_speed() {
			Rectangle rect = m_windows[(int)window_index.speed].rect;
			int step = m_row_height + scaled(2);
			int box_height = step - scaled(1);
			int right = rect.Right - scaled(PADDING);

			for (int i = 0; i < 3; i++) {
				Vector3 pos = new Vector3(rect.X, rect.Y + step * i, 0.3f);
				Vector2 size = new Vector2(rect.Width, box_height);
				m_lib.device.DrawFillRect(pos, size, Color.White.ToArgb());
				if (i == 2) {
					// 각도정확도
					m_lib.device.DrawFillRect(new Vector3(pos.X + 1, pos.Y + 1, 0.25f),
											new Vector2(m_db.SpeedCalculator.angle_precision * (rect.Width - 2), box_height - 2),
											Color.FromArgb(255, 160, 210, 255).ToArgb());
				}
				m_lib.device.DrawLineRect(pos, size, Color.Black.ToArgb());
			}

			// 속도
			draw_text_r(m_db.SpeedCalculator.speed_knot.ToString("0.00") + "Kt", right, rect.Y + scaled(1), Color.Black);
			// 측량으로부터의 각도
			if (m_myship_info.angle >= 0) {
				draw_text_r(m_myship_info.angle.ToString("0.0") + "°", right, rect.Y + step + scaled(1), Color.Black);
			}
			// 나침반으로부터의 각도
			if (m_db.SpeedCalculator.angle >= 0) {
				draw_text_r(m_db.SpeedCalculator.angle.ToString("0.0") + "°", right, rect.Y + step * 2 + scaled(1), Color.Black);
			}
		}

		/*-------------------------------------------------------------------------
		 한 줄짜리 창
		 항로공유, 이자 일수, 조선 일수, TCP서버
		---------------------------------------------------------------------------*/
		// 1P·2P 를 한 줄씩
		private void draw_bar_two(window_index index, string label, string[] values) {
			hittest ht = m_windows[(int)index];
			if (!ht.enable) return;
			draw_back(ht.rect);
			for (int i = 0; i < 2; i++) {
				int x = ht.rect.X + scaled(PADDING), y = ht.rect.Y + ht.rect.Height / 2 * i + (ht.rect.Height / 2 - m_text_height) / 2;
				draw_text((i + 1).ToString() + "P", x, y, ship_color(i));
				draw_text(label, x + text_width("2P") + scaled(PADDING), y, m_label_color);
				draw_text_r(values[i], ht.rect.Right - scaled(PADDING), y, Color.White);
			}
		}
		// 가리킨 줄이 누구의 것인가
		private int slot_at(window_index index, Point point) {
			Rectangle r = m_windows[(int)index].rect;
			return (Ships == null) ? m_myship_info.Slot : (point.Y < r.Y + r.Height / 2) ? 0 : 1;
		}
		private string who_at(window_index index, Point point) { return (Ships == null) ? "" : (slot_at(index, point) + 1).ToString() + "P "; }
		private void draw_bar(window_index index, string label, string value) {
			hittest ht = m_windows[(int)index];

			if (!ht.enable) return;  // 유효하지 않다

			draw_back(ht.rect);
			int pos_y = ht.rect.Y + (ht.rect.Height - m_text_height) / 2;
			draw_text(label, ht.rect.X + scaled(PADDING), pos_y, m_label_color);
			draw_text_r(value, ht.rect.Right - scaled(PADDING), pos_y, Color.White);
		}

		/*-------------------------------------------------------------------------
		 히트 테스트
		---------------------------------------------------------------------------*/
		public bool HitTest(Point point) {
			if (timer_index(point) >= 0) return true;
			switch (m_windows.HitTest_Index(point)) {
				case (int)window_index.position: return true;
				case (int)window_index.speed: return true;
				case (int)window_index.interest: return true;
				case (int)window_index.share: return true;
				case (int)window_index.tcp_server: return true;
				case (int)window_index.where: return true;
			}
			return false;
		}

		/*-------------------------------------------------------------------------
		 마우스클릭
		 대화상자 표시용으로 form 이 필요하다
		---------------------------------------------------------------------------*/
		public bool OnMouseClick(Point point, MouseButtons mouseButtons, Form form) {
			if (timer_index(point) >= 0) {
				// 우클릭으로 타이머 창
				if ((mouseButtons & MouseButtons.Right) != 0) timer_form.Show(form, m_db);
				return true;
			}
			switch (m_windows.HitTest_Index(point)) {
				case (int)window_index.position:
					if ((ship_row_at(point) >= 0) && ((mouseButtons & MouseButtons.Right) != 0) && (ServerMenu != null)) ServerMenu();
					return true;
				case (int)window_index.speed: return true;
				case (int)window_index.tcp_server: return true;
				case (int)window_index.where:
					// 우클릭으로 서버를 바꾼다(사용자 요청 2026-12-31)
					if (((mouseButtons & MouseButtons.Right) != 0) && (ServerMenu != null)) ServerMenu();
					return true;

				case (int)window_index.share:
					if ((mouseButtons & MouseButtons.Left) == 0) return true;
					// 좌클릭
					using (share_routes_form dlg = new share_routes_form(m_db.ShareRoutes.ShareList)) {
						if (dlg.ShowDialog(form) == DialogResult.OK) {
							if (dlg.is_selected) {
								// 선택된 장소를 센터링한다
								m_lib.setting.centering_gpos = dlg.selected_position;
								m_lib.setting.req_centering_gpos.Request();
								// 선택했는데 비표시면 곤란하므로 강제 표시
								m_lib.setting.draw_share_routes = true;
							}
						}
					}
					return true;
				case (int)window_index.interest:
					if ((mouseButtons & MouseButtons.Right) == 0) return true;
					// 우클릭
					build_ship_form.ResetInterest(form, m_db, slot_at(window_index.interest, point), who_at(window_index.interest, point));
					return true;
				case (int)window_index.build_ship:
					if ((mouseButtons & MouseButtons.Right) == 0) return true;
					// 우클릭
					build_ship_form.StartOrResetBuildShip(form, m_db, slot_at(window_index.build_ship, point), who_at(window_index.build_ship, point));
					return true;
			}

			return false;
		}

		/*-------------------------------------------------------------------------
		 툴팁용 문자열을 얻는다
		---------------------------------------------------------------------------*/
		public string OnToolTipString(Point pos) {
			{
				int index = timer_index(pos);
				if (index >= 0) {
					bool is_more = (index == TIMER_BARS - 1) && (m_timer_shown.Count > TIMER_BARS);
					string str = "";
					for (int i = index; i < m_timer_shown.Count; i++) {
						user_timers.timer t = m_timer_shown[i];
						str += m_db.Timers.Who(t) + t.name + " (" + t.kind + ")\n남은 시간: " + t.RemainLong + "\n끝나는 시각: " + t.EndString + "\n";
						if (!is_more) break;
					}
					return str + "(우클릭으로 타이머 창)";
				}
			}
			switch (m_windows.HitTest_Index(pos)) {
				case (int)window_index.position: {
						int ship_row = ship_row_at(pos);
						if (ship_row >= 0) return (ship_row + 1).ToString() + "P " + m_db.Chars[ship_row].FullName + "\n지금 있는 곳: " + (((ship_row == 0) ? WhereText : WhereText2) + "").PadLeft(1) + "\n우클릭으로 서버를 바꿉니다";
						string str = "지도 확대/축소 비율\n계절(";
						str += m_db.GvoSeason.next_season_start_shortstr;
						str += "까지)\n본인 배의 위치\n십자 표시 위치\n마우스 위치";
						if (m_lib.setting.debug_flag_show_potision) {
							str += "\n(디버그 플래그 유효)";
						}
						return str;
					}
				case (int)window_index.speed: return "속도\n측량으로 분석한 각도\n나침반으로 분석한 각도";
				case (int)window_index.share: {
						string str = "";
						foreach (ShareRoutes.ShareShip s in m_db.ShareRoutes.ShareList) {
							if (str != "") str += "\n";
							str += s.Name;
						}
						if (str == "") str = "항로 공유 멤버가 없습니다";
						return str;
					}
				case (int)window_index.where: return ((WhereText.Length > 5) ? "지금 있는 곳: " + WhereText + "\n" : "") + "우클릭으로 서버를 바꿉니다. 로그인할 때의 월드 목록에서도 저절로 읽습니다. \"헬→폴\"은 원래 헬레네인 캐릭터가 폴라리스에 있다는 뜻입니다.\n지금 있는 곳은 게임 화면에서 인식한 위치입니다(측량 좌표의 해역, 또는 도시·상륙지 이름).\n" + "색: 바다 하늘색, 도시 흰색, 상륙지·교외 주황";
				case (int)window_index.interest: return who_at(window_index.interest, pos) + m_db.Chars[slot_at(window_index.interest, pos)].Interest.GetPopupString() + "\n(우클릭으로 초기화)";
				case (int)window_index.build_ship: {
						return who_at(window_index.build_ship, pos) + m_db.Chars[slot_at(window_index.build_ship, pos)].Build.GetPopupString() + "\n(우클릭으로 시작/초기화)";
					}
				case (int)window_index.tcp_server: {
						gvo_server_service server = m_myship_info.server_service;
						gvo_tcp_client client = server.GetClient();
						if (client == null) {
							if (server.is_listening) {
								return "TCP 서버 모드\n연결 대기 중";
							} else {
								return "TCP 서버 모드\n서버 시작 실패";
							}
						} else {
							return "TCP 서버 모드\n연결됨\n통신 대상: " + client.remote_ep.ToString();
						}
					}
			}
			return null;
		}
	}
}
