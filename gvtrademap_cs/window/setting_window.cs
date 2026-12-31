/*-------------------------------------------------------------------------

 왼쪽 아래 윈도우
 항로 기록 상태와 자주 쓰는 단추를 그린다
 켜 두고 쓰는 표시 항목은 "표시" 단추의 메뉴에 모았다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System.Drawing;
using System.Collections.Generic;
using System;
using System.Windows.Forms;

using directx;
using Utility;
using System.Diagnostics;
using gvo_base;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	class setting_window : d3d_windows.window {
		// 화면 배율이 100% 일 때의 창 너비. 아이템 창도 이 너비에 맞춘다
		public const int BASE_WIDTH = 274;		// 254 에서 늘렸다(사용자 요청 2026-12-31: 목록의 이름 칸이 좁다)

		// 위치와 크기(크기는 자동으로 조정된다)
		private const int WINDOW_POS_X = 3;
		private const int WINDOW_POS_Y = 3;
		private const float WINDOW_POS_Z = 0.2f;

		// 화면 배율이 100% 일 때의 크기
		private const int BUTTON_HEIGHT = 24;	// 단추의 최소 높이
		private const int BUTTON_SPACE = 2;		// 단추 사이
		private const int BUTTON_PADDING = 4;	// 단추 안쪽 여백

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		private gvtrademap_cs_form m_form;
		private gvt_lib m_lib;					  //
		private GvoDatabase m_db;					   // DB
		private myship_info m_myship_info;

		private enum button_index {
			find,			// 검색(백과사전)
			city,			// 왼쪽 창에 도시
			sail,			// 왼쪽 창에 항해
			world,			// 왼쪽 창에 세계
			menu,			// 표시 항목과 설정
			max
		};
		static private readonly string[] m_button_names = new string[] { "검색", "도시", "항해", "세계", "메뉴 ▾" };

		private hittest[] m_buttons;				// 단추의 사각형
		private hittest m_status;					// 항로 기록 상태
		private d3d_sprite_rects.rect m_find_icon;	// 검색 단추의 돋보기

		private float m_scale;						// 화면 배율
		private int m_text_height;

		private record_status m_record_status;		// 항로 기록 상태
		private int m_status_tick;					// 상태를 마지막으로 조사한 때
		private bool m_is_captured;					// 측량 좌표를 얻은 적이 있으면 true
		private int m_capture_tick;					// 측량 좌표를 마지막으로 얻은 때

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public setting_window(gvt_lib lib, GvoDatabase db, gvtrademap_cs_form form, myship_info myship)
			: base(lib.device, new Vector2(WINDOW_POS_X, WINDOW_POS_Y), new Vector2(BASE_WIDTH, 60), WINDOW_POS_Z) {
			base.title = "설정 창";

			m_form = form;
			m_lib = lib;
			m_db = db;
			m_myship_info = myship;

			m_buttons = new hittest[(int)button_index.max];
			for (int i = 0; i < m_buttons.Length; i++) m_buttons[i] = new hittest();
			m_status = new hittest();

			// 돋보기는 설정 단추 그림의 왼쪽 16 픽셀이다
			Rectangle r = m_lib.icons.GetIcon(icons.icon_index.setting_button).rectangle;
			m_find_icon = m_lib.icons.CreateRect(new Vector2(0, 0), new Rectangle(r.X, r.Y, def.ICON_SIZE_X, def.ICON_SIZE_Y));
			m_scale = 1;
			m_record_status = record_status.off;
			m_status_tick = Environment.TickCount - STATUS_INTERVAL;
		}

		/*-------------------------------------------------------------------------
		 단추의 아이콘을 얻는다. 없으면 null
		---------------------------------------------------------------------------*/
		private d3d_sprite_rects.rect get_icon(button_index index) {
			switch (index) {
				case button_index.find: return m_find_icon;
			}
			return null;
		}
		private int scaled(int size) {
			return (int)Math.Round(size * m_scale);
		}

		/*-------------------------------------------------------------------------
		 업데이트
		 창과 단추의 크기는 화면 배율과 글자 크기를 따른다
		---------------------------------------------------------------------------*/
		override protected void OnUpdateClient() {
			update_record_status();

			m_scale = Useful.GetDpiRatio();
			m_text_height = base.device.MeasureText(font_type.ui, "가", Color.Black).Height;

			int width = scaled(BASE_WIDTH) - 4 * 2;
			int status_height = m_text_height + scaled(4);
			int button_height = Math.Max(scaled(BUTTON_HEIGHT), m_text_height + scaled(8));
			base.client_size = new Vector2(width, status_height + scaled(BUTTON_SPACE) + button_height);

			// 좌하단 고정
			base.pos = new Vector2(WINDOW_POS_X, screen_size.Y - base.size.Y - 4);

			Point offset = transform.ToPoint(base.client_pos);
			m_status.position = offset;
			m_status.rect = new Rectangle(0, 0, width, status_height);

			// 단추는 내용에 맞춘 너비에 남는 너비를 고루 나눈다
			int[] widths = new int[m_buttons.Length];
			int space = scaled(BUTTON_SPACE);
			int total = space * (m_buttons.Length - 1);
			for (int i = 0; i < m_buttons.Length; i++) {
				widths[i] = scaled(BUTTON_PADDING) * 2 + base.device.MeasureText(font_type.ui, m_button_names[i], Color.Black).Width;
				if (get_icon((button_index)i) != null) widths[i] += scaled(def.ICON_SIZE_X) + scaled(2);
				total += widths[i];
			}
			if (total > width) {
				// 들어가지 않으면 창 밖으로 나가지 않게 고루 줄인다
				int over = total - width;
				for (int i = 0; i < m_buttons.Length; i++) {
					int cut = over / (m_buttons.Length - i);
					over -= cut;
					widths[i] -= cut;
				}
				total = width;
			}
			int extra = Math.Max(0, width - total);
			int x = 0;
			for (int i = 0; i < m_buttons.Length; i++) {
				int add = extra / (m_buttons.Length - i);
				extra -= add;
				m_buttons[i].position = offset;
				m_buttons[i].rect = new Rectangle(x, status_height + space, widths[i] + add, button_height);
				x += widths[i] + add + space;
			}
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		override protected void OnDrawClient() {
			draw_status();

			Point mouse = base.device.GetClientMousePosition();
			for (int i = 0; i < m_buttons.Length; i++) {
				Rectangle rect = m_buttons[i].CalcRect();
				Vector3 pos = new Vector3(rect.X, rect.Y, base.z);
				Vector2 size = new Vector2(rect.Width, rect.Height);

				// 켜져 있는 단추는 색을 바꾼다
				bool is_on = i - (int)button_index.city == m_lib.setting.left_view;
				base.device.DrawFillRect(pos, size, (is_on ? Color.FromArgb(255, 150, 205, 255) : Color.FromArgb(255, 236, 236, 236)).ToArgb());
				base.device.DrawLineRect(pos, size, (is_on ? Color.FromArgb(255, 0, 80, 200) : Color.FromArgb(255, 110, 110, 110)).ToArgb());
				if (m_buttons[i].HitTest(mouse)) base.DrawCurrentButtonBack(pos, size);
			}

			// 아이콘
			base.device.sprites.BeginDrawSprites(m_lib.icons.texture, new Vector2(0, 0), 1, new Vector2(m_scale, m_scale));
			for (int i = 0; i < m_buttons.Length; i++) {
				d3d_sprite_rects.rect icon = get_icon((button_index)i);
				if (icon == null) continue;
				Rectangle rect = m_buttons[i].CalcRect();
				Point p = get_content_pos(i, rect);
				base.device.sprites.AddDrawSpritesNC(new Vector3(p.X, rect.Y + (rect.Height - scaled(def.ICON_SIZE_Y)) / 2, base.z), icon);
			}
			base.device.sprites.EndDrawSprites();

			// 글자
			for (int i = 0; i < m_buttons.Length; i++) {
				Rectangle rect = m_buttons[i].CalcRect();
				Point p = get_content_pos(i, rect);
				if (get_icon((button_index)i) != null) p.X += scaled(def.ICON_SIZE_X) + scaled(2);
				base.device.DrawText(font_type.ui, m_button_names[i], p.X, rect.Y + (rect.Height - m_text_height) / 2 - 1, Color.Black);
			}
		}

		/*-------------------------------------------------------------------------
		 단추 안의 내용(아이콘과 글자)을 가운데에 놓을 때의 왼쪽 위치
		---------------------------------------------------------------------------*/
		private Point get_content_pos(int index, Rectangle rect) {
			int width = base.device.MeasureText(font_type.ui, m_button_names[index], Color.Black).Width;
			if (get_icon((button_index)index) != null) width += scaled(def.ICON_SIZE_X) + scaled(2);
			return new Point(rect.X + (rect.Width - width) / 2, rect.Y);
		}

		/*-------------------------------------------------------------------------
		 항로 기록 상태
		 기록이 쌓이지 않을 때 이유를 알 수 있게 한다
		---------------------------------------------------------------------------*/
		private const int STATUS_INTERVAL = 500;	// 상태를 조사하는 간격(ms)
		private enum record_status {
			off,		// 기록하지 않는 설정
			no_game,	// 게임 창이 없음
			no_client,	// TCP 서버 모드에서 받은 것이 없음
			wait,		// 게임 화면에서 좌표를 읽지 못함
			recording,	// 기록 중
		};
		// 측량 좌표를 얻은 뒤 이 시간(ms) 동안은 기록 중으로 본다. 캡처 간격은 가장 길 때 2초다
		private const int RECORDING_TIME = 5000;
		private record_status get_record_status() {
			// 기록을 끄면 서버 모드에서도 받은 것을 버린다
			if (!m_lib.setting.save_searoutes) return record_status.off;
			// 날짜만 읽히는 동안에는 항로가 쌓이지 않으므로, 좌표를 실제로 얻었는지로 판단한다
			if (m_is_captured && (unchecked(Environment.TickCount - m_capture_tick) < RECORDING_TIME)) return record_status.recording;
			if (m_lib.setting.is_server_mode) return record_status.no_client;
			if (!gvo_capture_base.IsFoundGvoWindow()) return record_status.no_game;
			return record_status.wait;
		}
		// 상태가 바뀌면 다시 그리게 한다
		private void update_record_status() {
			int tick = Environment.TickCount;
			// 이 값은 좌표를 얻은 다음 갱신 때까지만 true 이므로 매번 본다
			if (m_myship_info.capture_sucess) {
				m_is_captured = true;
				m_capture_tick = tick;
			}
			if (unchecked(tick - m_status_tick) < STATUS_INTERVAL) return;
			m_status_tick = tick;

			record_status status = get_record_status();
			// 배가 둘이면 1P·2P 를 따로 적는다(사용자 요청 2026-12-31)
			string two = "";
			if (m_form.IsTwoShips && ((status == record_status.recording) || (status == record_status.wait) || (status == record_status.no_game))) {
				foreach (ship_state s in m_form.Ships) {
					bool is_on = (DateTime.Now - s.captured_time).TotalMilliseconds < RECORDING_TIME;
					string rest = is_on ? "" : rest_text(s);
					two += (is_on ? "+" : (rest != "") ? "=" : "-") + s.Label + ((s.client == null) ? " 게임 꺼짐" : s.IsInBattle ? " 전투 중" : is_on ? " 기록 중" : (rest != "") ? " " + rest : " 좌표 없음") + "\n";
				}
			}
			if ((status == m_record_status) && (two == m_two_status)) return;
			m_record_status = status;
			m_two_status = two;
			base.device.SetMustDrawFlag();
		}
		// 바다에 있지 않은 것을 아는 배. 좌표가 없는 것이 당연하므로 고장처럼 보이지 않게 한다(사용자 결정 2026-12-31)
		private string rest_text(ship_state ship) {
			if ((ship.client == null) || ship.IsInBattle) return "";
			ship = m_form.GetPlaceShip(ship);
			return (ship.sea != "") ? "" : (ship.field != "") ? "육지" : (ship.city != "") ? "정박 중" : "";
		}
		private string m_two_status = "";		// 배마다 한 줄. 맨 앞은 기록 중(+)인가
		private void draw_status() {
			Rectangle rect = m_status.CalcRect();
			base.device.DrawFillRect(new Vector3(rect.X, rect.Y, base.z), new Vector2(rect.Width, rect.Height), Color.FromArgb(255, 70, 70, 70).ToArgb());

			if (m_two_status != "") {
				int px = rect.X + scaled(4), size = Math.Max(6, m_text_height / 2);
				foreach (string line in m_two_status.Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
					Color c = (line[0] == '+') ? Color.FromArgb(255, 90, 220, 90) : (line[0] == '=') ? Color.FromArgb(255, 150, 190, 220) : Color.FromArgb(255, 255, 190, 60);
					base.device.DrawFillRect(new Vector3(px, rect.Y + (rect.Height - size) / 2, base.z), new Vector2(size, size), c.ToArgb());
					base.device.DrawText(font_type.ui, line.Substring(1), px + size + scaled(4), rect.Y + (rect.Height - m_text_height) / 2 - 1, Color.White);
					px += size + scaled(4) + base.device.MeasureText(font_type.ui, line.Substring(1), Color.White).Width + scaled(12);
				}
				return;
			}
			string str;
			Color color;
			switch (m_record_status) {
				case record_status.recording:
					str = "항로 기록 중";
					color = Color.FromArgb(255, 90, 220, 90);
					break;
				case record_status.wait:
					str = rest_text(m_form.RecordedShip);
					color = (str != "") ? Color.FromArgb(255, 150, 190, 220) : Color.FromArgb(255, 255, 190, 60);
					str = "기록 대기 · " + ((str != "") ? str : m_form.RecordedShip.IsInBattle ? "전투 중" : "측량 좌표 없음");
					break;
				case record_status.no_game:
					str = "기록 대기 · 게임 창 없음";
					color = Color.FromArgb(255, 255, 120, 90);
					break;
				case record_status.no_client:
					str = "TCP 서버 · 수신 대기";
					color = Color.FromArgb(255, 255, 190, 60);
					break;
				default:
					str = "항로 기록 꺼짐 · 누르면 켬";
					color = Color.FromArgb(255, 190, 190, 190);
					break;
			}

			// 상태를 나타내는 점
			int dot = Math.Max(6, m_text_height / 2);
			int x = rect.X + scaled(4);
			base.device.DrawFillRect(new Vector3(x, rect.Y + (rect.Height - dot) / 2, base.z), new Vector2(dot, dot), color.ToArgb());
			base.device.DrawText(font_type.ui, str, x + dot + scaled(4), rect.Y + (rect.Height - m_text_height) / 2 - 1, Color.White);
		}

		/*-------------------------------------------------------------------------
		 위치에 있는 단추를 얻는다. 없으면 max
		---------------------------------------------------------------------------*/
		private button_index get_button(Point pos) {
			for (int i = 0; i < m_buttons.Length; i++) {
				if (m_buttons[i].HitTest(pos)) return (button_index)i;
			}
			return button_index.max;
		}

		/*-------------------------------------------------------------------------
		 실행할 기능을 얻는다
		---------------------------------------------------------------------------*/
		private KeyFunction get_extc_function(button_index index) {
			switch (index) {
				case button_index.find: return KeyFunction.setting_window_button_12;
				case button_index.city: return KeyFunction.view_city;
				case button_index.sail: return KeyFunction.view_sail;
				case button_index.world: return KeyFunction.view_world;
			}

			// 정의되지 않은 기능을 반환한다
			return KeyFunction.unknown_function;
		}

		/*-------------------------------------------------------------------------
		 마우스클릭
		---------------------------------------------------------------------------*/
		override protected void OnMouseClikClient(Point pos, MouseButtons button) {
			button_index index = get_button(pos);

			if ((button & MouseButtons.Left) != 0) {
				if (index == button_index.menu) {
					// 단추 위쪽으로 메뉴를 연다
					Rectangle rect = m_buttons[(int)index].CalcRect();
					m_form.ShowDisplayMenu(new Point(rect.X, rect.Y));
				} else if (index != button_index.max) {
					m_form.ExecFunction(get_extc_function(index));
				} else if (m_status.HitTest(pos) && (m_record_status == record_status.off) && !m_lib.setting.save_searoutes) {
					// 꺼져 있을 때만 켠다. 실수로 끄지 않게 끄기는 표시 메뉴에 둔다
					m_form.ExecFunction(KeyFunction.setting_window_button_00);
					m_status_tick = Environment.TickCount - STATUS_INTERVAL;
				}
			} else if ((button & MouseButtons.Right) != 0) {
				if (index == button_index.sail) {
					// 항로도 설정
					m_form.do_setting_dlg(setting_form2.tab_index.sea_routes);
				}
			}
		}

		/*-------------------------------------------------------------------------
		 툴팁 표시용 문자열을 얻는다
		 표시할 문자열이 없는 경우에는 null 을 반환한다
		---------------------------------------------------------------------------*/
		override protected string OnToolTipStringClient(Point pos) {
			button_index index = get_button(pos);
			switch (index) {
				case button_index.find:
					return "전체 검색 창 열기" + get_assign_shortcut_text(get_extc_function(index));
				case button_index.city:
					return "왼쪽 창에 고른 도시 보기" + get_assign_shortcut_text(get_extc_function(index)) + "\n아이템, 선박, 인물, 발견물, 퀘스트, 메모";
				case button_index.sail:
					return "왼쪽 창에 내 항해 보기" + get_assign_shortcut_text(get_extc_function(index)) + "\n내 배, 추천 항로, 이자·조선·타이머, 지난 항해\n우클릭으로 항로도 설정";
				case button_index.world:
					return "왼쪽 창에 세계 보기" + get_assign_shortcut_text(get_extc_function(index)) + "\n폭락·폭등, 비싸게 팔 곳, 싸게 살 곳, 해역 변동, 국가 순위";
				case button_index.menu:
					return "지도에 표시할 항목과 설정\n항로선, 날짜 말풍선, 재해, 메모 아이콘 등";
			}

			if (m_status.HitTest(pos)) {
				switch (m_record_status) {
					case record_status.recording:
						return "게임 화면에서 좌표를 읽어 항로를 기록하고 있습니다";
					case record_status.wait:
						return "게임 화면에서 좌표와 항해 일수를 읽으면 기록을 시작합니다\n바다에서 측량 스킬을 사용해 주십시오";
					case record_status.no_game:
						return "대항해시대 Online 창을 찾지 못했습니다\n게임을 실행하면 자동으로 찾습니다";
					case record_status.no_client:
						return "TCP 서버 모드입니다\n내비게이션 클라이언트의 데이터를 기다리고 있습니다";
					default:
						return "항로를 기록하지 않습니다\n누르면 기록을 켭니다";
				}
			}
			return null;
		}

		/*-------------------------------------------------------------------------
		 할당된 키의 문자열을 얻는다
		 할당되어 있지 않으면 "" 를 반환한다
		---------------------------------------------------------------------------*/
		private string get_assign_shortcut_text(KeyFunction function) {
			string shortcut = m_lib.KeyAssignManager.List.GetAssignShortcutText(function);
			if (String.IsNullOrEmpty(shortcut)) return "";

			return "(" + shortcut + ")";
		}
	}
}
