/*-------------------------------------------------------------------------

 왼쪽 윈도우
 아이템 정보를 그린다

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
using Utility.KeyAssign;
using System.Diagnostics;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class item_window : d3d_windows.window {
		// 위치와 크기(크기는 자동으로 조정된다)
		private const int WINDOW_POS_X = 3;
		private const int WINDOW_POS_Y = 3;
		private const float WINDOW_POS_Z = 0.2f;
		private const int WINDOW_SIZE_X = 250;  // 초기 크기
		private const int WINDOW_SIZE_Y = 200;  // 초기 크기

		// 배치 간격
		// 줄 높이·너비는 글자 크기에서 계산한다(update_rects). 고정 픽셀 값을 쓰지 않는다
		private float m_scale = 1;				// 화면 배율
		private int m_text_height = 16;			// font_type.ui 의 글자 높이
		private int m_row_h = 18;				// 위쪽 줄(이름, 시설, 칩)의 높이
		private int m_tab_h = 20;				// 아래쪽 탭의 높이
		// 시설 표시(주점 인덱스 비트 순서). 아이콘만으로는 뜻을 알 수 없어 글자로 쓴다
		// 시설 줄(사용자 요청 2026-12-24: 한 명뿐인 조선공은 칩으로 두지 않고 여기에 함께 보인다.
		// 번역가·무역상인은 쓸모가 없어 뺐고, 그 오른쪽에 폭락·폭등을 색 띠로 오른쪽 맞춤해 보인다)
		private static readonly string[] FACILITY_NAMES = new string[] { "주점", "서고", "조선공" };
		// 주점 플래그(Info.Sakaba)의 비트 번호. -1 은 조선공([조선공] 그룹에 항목이 있는가)
		private static readonly int[] FACILITY_BITS = new int[] { 0, 1, -1 };
		private const int GROUP_SHIPWRIGHT = 5;		// [조선공] 그룹
		private int[] m_facility_x = new int[FACILITY_NAMES.Length + 1];	// 각 칸의 왼쪽 끝(마지막은 오른쪽 끝)
		private int m_facility_icon = 16;		// 시설 아이콘의 화면 크기
		private int m_facility_pad = 3;			// 시설 칸의 좌우 여백
		private bool m_facility_with_name = true;	// 시설 이름을 함께 쓰는가(자리가 모자라면 아이콘만)
		private const string WEB_NAME = "인벤";
		private const string JOY_NAME = "조이";
		private const string FIELD_MAP_NAME = "지도";

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		private gvt_lib m_lib;					  // 
		private GvoDatabase m_db;					   // DB
		private spot m_spot;						// 장소 표시
		private gvtrademap_cs_form m_form;					  // 우클릭 메뉴 전용

		private GvoWorldInfo.Info m_info;					   // 그리기대상
		// 그룹 번호(GroupIndex 순서). 메모는 그룹 다음 번호를 쓴다
		private const int TAB_STAFF = 11;		// 주점 종업원
		private const int TAB_ADJUTANT = 12;	// 부관
		private const int TAB_TODO = 13;		// 보상·던전(그룹 이름은 [할 일])
		private const int TAB_LIBRARY = 14;		// 서고 지도
		private const int TAB_QUEST = 15;		// 퀘스트
		private const int TAB_FOUND = 16;		// 발견물. 그룹이 아니라 게임 자료(지도의 점)에서 이 장소 둘레의 것을 모은다
		private const int TAB_MEMO = 17;		// 메모
		// [인물] 그룹을 종류별로 나눠 보이는 탭(사용자 요청 2026-12-24). 그룹 3 의 탭은 사람 목록이다
		private const int TAB_PERSON = 3;		// 사람 목록(NPC 이름)
		private const int TAB_SKILL = 18;		// 배우는 스킬
		private const int TAB_REPORT = 19;		// 우대 보고
		private const int TAB_RECIPE = 20;		// 레시피·물건
		private const int TAB_PRICE = 21;		// 시세. 그룹이 아니라 읽거나 공유받은 시세(market_price)를 보인다
		private const int TAB_VIA = 22;			// 경유 퀘스트. 다른 곳에서 받아 이 장소를 거쳐 가는 퀘스트(GroupIndex.via. 퀘스트의 via 에서 만든다)
		private const int TAB_MAX = 23;
		private const string DONE_KIND_QUEST = "퀘스트";	// 끝낸 퀘스트를 기록하는 이름(game_info.IsDoneName)

		// 아래쪽 탭은 목적별로 묶은 쪽(page)이고, 목록 위의 칩이 쪽 안의 그룹이다
		// (사용자 결정 2026-12: 배·장비·도구는 "아이템" 하나로, 지도의 점으로 나오는 것은 "발견물"로 모은다)
		private static readonly string[] PAGE_NAMES = new string[] { "아이템", "선박", "인물", "발견물", "퀘스트", "메모" };
		private static readonly int[][] PAGE_GROUPS = new int[][] {
			// 사용자 결정 2026-12-24: 사는 것(교역소·도구·행상)은 "아이템", 배와 배의 장비는 "선박"으로 나눈다
			// 2026-12-25: 공방은 "선박"으로 옮기고, 교역소 바로 옆에 시세를 둔다
			new int[] { 0, TAB_PRICE, 1, 10 },				// 교역소, 시세, 도구점, 행상인
			new int[] { 4, 2, 6, 7, 8, 9 },					// 선박, 공방, 대포, 추가장갑, 돛, 선수상
			new int[] { TAB_PERSON, TAB_SKILL, TAB_REPORT, TAB_RECIPE, 11, 12 },	// 인물 목록(맨 앞. 사용자 요청), 스킬, 우대 보고, 레시피, 주점 종업원, 부관. 조선공(5)은 시설 줄에 있다
			new int[] { TAB_FOUND, TAB_LIBRARY },
			new int[] { TAB_QUEST, TAB_VIA, TAB_TODO },
			new int[] { TAB_MEMO },
		};
		// 칩이 많은 쪽이 있어 이름을 짧게 쓴다
		private static readonly string[] CHIP_NAMES = new string[] {
			"교역품", "도구점", "공방", "NPC", "배", "조선공", "대포", "장갑",
			"돛", "선수상", "행상인", "종업원", "부관", "보상·던전", "서고 지도", "퀘스트", "발견물", "메모",
			"스킬", "우대보고", "레시피", "시세", "경유 퀘스트",
		};
		private const int CHIPS_MAX = 5;		// 이보다 칩이 많은 쪽은 항목이 있는 칩만 보인다

		private int m_tab_index;				// 현재 그룹 번호

		private hittest_list m_hittest_list;				// 사각형 관리
		private Vector2 m_window_size;			  // 윈도우사이즈

		private TextBox m_memo_text_box;			// 메모용 텍스트 BOX
		private ListView m_list_view;			   // 아이템 표시용 목록 뷰

		private bool m_is_1st_draw;

		private enum item_index {
			item_list,		  // 아이템목록
			country,			// 국아이콘
			icons,			  // 위쪽 아이콘
			tabs,			   // 탭
			web,				// web아이콘
			county_name,		// 국명
			lang1,			  // 언어1
			lang2,			  // 언어2
			chips,			  // 그룹 칩
			field_map,		  // 필드·던전 지도 단추
			filter,			  // 목록 필터 줄
			joy,			  // 조이 단추
			max
		};

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public GvoWorldInfo.Info info {
			get { return m_info; }
			set { set_info(value, true); }
		}

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public item_window(gvt_lib lib, GvoDatabase db, spot _spot, TextBox memo_text_box, ListView list_view, gvtrademap_cs_form form)
			: base(lib.device, new Vector2(WINDOW_POS_X, WINDOW_POS_Y), new Vector2(WINDOW_SIZE_X, WINDOW_SIZE_Y), WINDOW_POS_Z) {
			base.title = "아이템 창";

			m_window_size = new Vector2(0, 0);
			m_memo_text_box = memo_text_box;
			m_list_view = list_view;
			m_list_view.ItemChecked += new ItemCheckedEventHandler(list_view_ItemChecked);
			m_list_view.ItemCheck += new ItemCheckEventHandler(list_view_ItemCheck);
			m_list_view.MouseDown += new MouseEventHandler(list_view_MouseDown);
			m_list_view.DoubleClick += new EventHandler(list_view_DoubleClick);
			m_form = form;

			m_lib = lib;

			m_db = db;
			m_spot = _spot;

			m_tab_index = 0;
			m_info = null;

			m_is_1st_draw = true;

			// 아이템추가
			m_hittest_list = new hittest_list();

			// 아이템목록
			m_hittest_list.Add(new hittest());
			// 국아이콘
			m_hittest_list.Add(new hittest());
			// 아이콘들
			m_hittest_list.Add(new hittest());
			// 탭
			m_hittest_list.Add(new hittest());
			// web아이콘
			m_hittest_list.Add(new hittest());
			// 국명
			m_hittest_list.Add(new hittest());
			// 언어1
			m_hittest_list.Add(new hittest());
			// 언어2
			m_hittest_list.Add(new hittest());
			// 그룹 칩
			m_hittest_list.Add(new hittest());
			// 필드·던전 지도 단추
			m_hittest_list.Add(new hittest());
			// 목록 필터 줄
			m_hittest_list.Add(new hittest());
			// 조이 단추
			m_hittest_list.Add(new hittest());
		}

		/*-------------------------------------------------------------------------
		 info설정
		---------------------------------------------------------------------------*/
		// 같은 장소의 목록을 다시 만든다(시세·관세율처럼 목록에 나오는 값이 바뀌었을 때).
		// info 에 같은 값을 넣는 것으로는 다시 만들어지지 않는다
		public void RefreshList() {
			if (m_info == null) return;
			if (!patch_item_list()) update_item_list();
			base.device.SetMustDrawFlag();
		}
		// 목록을 비우고 다시 채우면 시세를 읽을 때마다 깜빡이고 굴린 자리도 풀린다(사용자 지적 2027-01-01).
		// 보이지 않는 목록에 새로 만들어 견주고, 달라진 칸만 고친다. 칸의 구성이 다르면 false(종전처럼 다시 만든다)
		private ListView m_shadow_list;
		private bool patch_item_list() {
			if (m_list_view.Columns.Count == 0) return false;
			ListView real = m_list_view;
			if (m_shadow_list == null) {
				m_shadow_list = new ListView();
				m_shadow_list.View = System.Windows.Forms.View.Details;
			}
			m_shadow_list.Font = real.Font;
			m_list_view = m_shadow_list;
			try {
				update_item_list();
			} finally {
				m_list_view = real;
				m_is_updating_list = false;
			}
			if ((m_shadow_list.CheckBoxes != real.CheckBoxes) || (m_shadow_list.Columns.Count != real.Columns.Count)) return false;
			for (int i = 0; i < real.Columns.Count; i++) if (m_shadow_list.Columns[i].Text != real.Columns[i].Text) return false;
			List<ListViewItem> rows = new List<ListViewItem>();
			foreach (ListViewItem item in m_shadow_list.Items) rows.Add(item);
			if (m_tab_index == TAB_PRICE) rows = keep_order(real, rows);

			bool is_changed = false;
			m_is_updating_list = true;
			real.BeginUpdate();
			try {
				while (real.Items.Count > rows.Count) { real.Items.RemoveAt(real.Items.Count - 1); is_changed = true; }
				for (int i = 0; i < rows.Count; i++) {
					ListViewItem src = rows[i];
					if (i >= real.Items.Count) { real.Items.Add((ListViewItem)src.Clone()); is_changed = true; continue; }
					ListViewItem dst = real.Items[i];
					if (dst.SubItems.Count != src.SubItems.Count) { real.Items[i] = (ListViewItem)src.Clone(); is_changed = true; continue; }
					dst.Tag = src.Tag;
					if (dst.Checked != src.Checked) dst.Checked = src.Checked;
					if (dst.ToolTipText != src.ToolTipText) dst.ToolTipText = src.ToolTipText;
					for (int k = 0; k < src.SubItems.Count; k++) {
						ListViewItem.ListViewSubItem a = dst.SubItems[k], b = src.SubItems[k];
						if (a.Text != b.Text) { a.Text = b.Text; is_changed = true; }
						if (a.ForeColor != b.ForeColor) a.ForeColor = b.ForeColor;
						if (a.BackColor != b.BackColor) a.BackColor = b.BackColor;
					}
				}
			} finally {
				real.EndUpdate();
				m_is_updating_list = false;
			}
			m_shadow_list.Clear();
			if (is_changed) ajust_item_columns_width();
			return true;
		}
		// 시세는 새로 읽은 것이 앞이라 읽을 때마다 줄이 뒤바뀐다. 이미 보이는 줄은 그 차례를 지키고 새 줄만 끼운다
		static private List<ListViewItem> keep_order(ListView real, List<ListViewItem> rows) {
			Dictionary<string, int> old = new Dictionary<string, int>();
			for (int i = 0; i < real.Items.Count; i++) old[real.Items[i].Text + "\t" + real.Items[i].SubItems[1].Text] = i;
			List<ListViewItem> res = new List<ListViewItem>();
			foreach (ListViewItem item in rows) if (old.ContainsKey(item.Text + "\t" + item.SubItems[1].Text)) res.Add(item);
			res.Sort(delegate(ListViewItem a, ListViewItem b) { return old[a.Text + "\t" + a.SubItems[1].Text] - old[b.Text + "\t" + b.SubItems[1].Text]; });
			for (int i = 0; i < rows.Count; i++) if (!old.ContainsKey(rows[i].Text + "\t" + rows[i].SubItems[1].Text)) res.Insert(Math.Min(i, res.Count), rows[i]);
			return res;
		}
		private void set_info(GvoWorldInfo.Info _info, bool with_spot_reset) {
			if (_info == null) return;

			if (with_spot_reset) {
				// 무조건 장소 종료
				m_spot.SetSpot(spot.type.none, "");
				m_form.UpdateSpotList();
			}

			// 지도나 검색에서 장소를 고르면 도시 화면으로 돌아온다
			m_lib.setting.left_view = VIEW_CITY;

			// 내용이 같은 경우에는 아무것도 하지 않는다
			if (m_info == _info) return;

			// 메모
			// 텍스트 박스의 내용을 DB 에 대피
			UpdateMemo();	   // 업데이트

			// 업데이트
			m_info = _info;
			// 메모용 텍스트 박스 갱신
			m_memo_text_box.Text = m_info.Memo;
			// 아이템목록업데이트
			update_item_list();
		}

		/*-------------------------------------------------------------------------
		 마우스 누르기 시작
		---------------------------------------------------------------------------*/
		override protected void OnMouseDownClient(Point pos, MouseButtons button) {
			if ((button & MouseButtons.Left) != 0) {
				_window_on_mouse_l_down(pos);
			} else if ((button & MouseButtons.Right) != 0) {
				_window_on_mouse_r_down(pos);
			}
		}

		/*-------------------------------------------------------------------------
		 마우스 좌클릭 누르기 시작
		---------------------------------------------------------------------------*/
		private void _window_on_mouse_l_down(Point pos) {
			switch (m_hittest_list.HitTest_Index(pos)) {
				case (int)item_index.filter:
					show_filter_menu();
					break;
				case (int)item_index.tabs:
					on_mouse_l_click_item_tabs(pos);
					break;
				case (int)item_index.chips:
					on_mouse_l_click_chips(pos);
					break;
				default:
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 마우스 우클릭 누르기 시작
		---------------------------------------------------------------------------*/
		private void _window_on_mouse_r_down(Point pos) {
			switch (m_hittest_list.HitTest_Index(pos)) {
				case (int)item_index.tabs:
					on_mouse_l_click_item_tabs(pos);
					break;
				case (int)item_index.chips:
					on_mouse_l_click_chips(pos);
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 마우스클릭
		---------------------------------------------------------------------------*/
		override protected void OnMouseClikClient(Point pos, MouseButtons button) {
			if ((button & MouseButtons.Left) != 0) {
				_window_on_mouse_l_click(pos);
			} else if ((button & MouseButtons.Right) != 0) {
				_window_on_mouse_r_click(pos);
			}
		}

		/*-------------------------------------------------------------------------
		 마우스좌클릭
		---------------------------------------------------------------------------*/
		private void _window_on_mouse_l_click(Point pos) {
			switch (m_hittest_list.HitTest_Index(pos)) {
				case (int)item_index.country:
					on_mouse_l_click_country(pos);
					break;
				case (int)item_index.icons:
					on_mouse_l_click_icons(pos);
					break;
				case (int)item_index.county_name:
					on_mouse_l_click_country_name(pos);
					break;
				case (int)item_index.lang1:
					on_mouse_l_click_lang(pos, 0);
					break;
				case (int)item_index.lang2:
					on_mouse_l_click_lang(pos, 1);
					break;
				case (int)item_index.web:
					on_mouse_l_click_web(pos);
					break;
				case (int)item_index.field_map:
					if (has_field_map()) m_form.ShowFieldMaps(info.Name);
					break;
				case (int)item_index.joy:
					if ((info != null) && (info.JoyId > 0)) Process.Start(gvo_base.gvo_def.URL_ITEM + info.JoyId.ToString());
					break;
				default:
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 마우스우클릭
		---------------------------------------------------------------------------*/
		private void _window_on_mouse_r_click(Point pos) {
			switch (m_hittest_list.HitTest_Index(pos)) {
				case (int)item_index.tabs:
				case (int)item_index.chips:
					on_mouse_r_click_item_tabs(pos);
					break;
				case (int)item_index.country:
					on_mouse_r_click_country(pos);
					break;
				case (int)item_index.county_name:
					on_mouse_r_click_country_name(pos);
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 마우스 휠
		---------------------------------------------------------------------------*/
		protected override void OnMouseWheelClient(Point pos, int delta) {
			switch (m_hittest_list.HitTest_Index(pos)) {
				case (int)item_index.tabs:
					on_mouse_wheel_item_tabs(pos, delta);
					break;
				case (int)item_index.chips:
					on_mouse_wheel_chips(pos, delta);
					break;
				default:
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 업데이트
		---------------------------------------------------------------------------*/
		// 시세 쪽의 "언제"와 흐림은 시간이 지나면 바뀐다. 목록을 다시 만들면 고른 줄과 굴린 자리가 풀리므로 그 칸만 고친다
		private int m_elapsed_tick;
		private void update_elapsed() {
			if ((m_tab_index != TAB_PRICE) || !m_list_view.Visible || (unchecked(Environment.TickCount - m_elapsed_tick) < 20000)) return;
			m_elapsed_tick = Environment.TickCount;
			foreach (ListViewItem item in m_list_view.Items) {
				market_price.entry e = item.Tag as market_price.entry;
				if ((e == null) || (e.time == DateTime.MinValue) || (item.SubItems.Count < 5)) continue;
				string text = e.ElapsedText.Replace(" 전", "");
				if (item.SubItems[4].Text != text) item.SubItems[4].Text = text;
				if (e.IsOld && (item.ForeColor != Color.Gray)) item.ForeColor = item.SubItems[2].ForeColor = item.SubItems[3].ForeColor = Color.Gray;
			}
		}
		override protected void OnUpdateClient() {
			update_elapsed();
			// 최소화 시에는 메모 윈도우를 비표시로 한다
			if (base.window_mode == d3d_windows.window.mode.small) {
				EnableMemoWindow(false);
				EnableItemWindow(false);
				return;
			}

			// 8dot 만큼의 갭을 가진다
			// 너비는 설정 창과 같다. WinForms 목록은 DPI 만큼 글자가 커지므로 너비도 함께 늘린다
			float width = (float)Math.Round(setting_window.BASE_WIDTH * Useful.GetDpiRatio());
			base.size = new Vector2(width, base.screen_size.Y - 4 * 2);

			// 사각형을 다시 설정한다
			update_rects();

			if (base.size != m_window_size) {
				// 메모
				hittest ht = m_hittest_list[(int)item_index.item_list];
				Rectangle rect = ht.CalcRect();
				m_memo_text_box.Location = new Point(rect.Left, rect.Top);
				m_memo_text_box.Size = new Size(rect.Width, rect.Height + 1);
				m_list_view.Location = m_memo_text_box.Location;
				m_list_view.Size = m_memo_text_box.Size;
				// 컬럼 크기 조정
				ajust_item_columns_width();
			}
			update_memo_window();

			m_window_size = base.size;
		}

		/*-------------------------------------------------------------------------
		 사각형을 다시 설정한다
		---------------------------------------------------------------------------*/
		private int scaled(int size) {
			return (int)Math.Round(size * m_scale);
		}
		private int text_width(string str) {
			return base.device.MeasureText(font_type.ui, str, Color.Black).Width;
		}
		// 줄 안에서 글자를 세로 가운데에 놓는 y
		private int text_y(Rectangle rect) {
			return rect.Y + (rect.Height - m_text_height) / 2 - 1;
		}
		private bool has_field_map() {
			return (info != null) && (m_db.FieldMaps.Get(info.Name).Count > 0);
		}
		private bool has_facility(int i) {
			if (info == null) return false;
			if (FACILITY_BITS[i] < 0) return info.GetCount(GvoWorldInfo.Info.GroupIndex._0 + GROUP_SHIPWRIGHT) > 0;
			return (info.Sakaba & (1 << FACILITY_BITS[i])) != 0;
		}
		private icons.icon_index facility_icon(int i, bool has) {
			if (FACILITY_BITS[i] < 0) return (has ? icons.icon_index.tab_0 : icons.icon_index.tab_gray_0) + GROUP_SHIPWRIGHT;
			return (has ? icons.icon_index.tab2_0 : icons.icon_index.tab2_gray_0) + FACILITY_BITS[i];
		}
		// 시설 표시는 도시에서만 보인다
		private bool is_show_facility() {
			return (info != null) && (info.InfoType == GvoWorldInfo.InfoType.City);
		}

		private float m_list_scale = 0;		// 목록을 만든 화면 배율
		private System.Drawing.Font m_list_font = null;		// 목록을 만든 글꼴(배율이 바뀌면 WinForms 가 새 글꼴로 바꾼다)
		private void update_rects() {
			Point offset = transform.ToPoint(base.client_pos);

			// 오프셋 갱신
			foreach (hittest h in m_hittest_list) {
				h.position = offset;
			}

			m_scale = Useful.GetDpiRatio();
			if ((m_list_scale != m_scale) || !Object.ReferenceEquals(m_list_font, m_list_view.Font)) {
				// 창이 배율이 다른 모니터로 옮겨졌다. 목록의 칸 너비와 글꼴이 옛 배율의 것이라 다시 만든다
				bool is_first = (m_list_scale <= 0);
				m_list_scale = m_scale;
				m_list_font = m_list_view.Font;
				if (!is_first) update_item_list();
			}
			m_text_height = base.device.MeasureText(font_type.ui, "가", Color.Black).Height;
			m_row_h = m_text_height + scaled(5);
			m_tab_h = m_text_height + scaled(8);
			int client_w = (int)base.client_size.X;

			hittest ht;
			int pos_y = 0;

			// 국아이콘(화면 배율만큼 키워 그린다)
			int flag_w = scaled(24);
			int flag_h = scaled(def.ICON_SIZE_Y);
			ht = m_hittest_list[(int)item_index.country];
			ht.rect = new Rectangle(0, pos_y + (m_row_h - flag_h) / 2, flag_w, flag_h);

			// 이름 줄의 오른쪽: 언어 - 지도 - 인벤 - 조이 (사용자 요청 2026-12-24). 없는 단추는 자리를 차지하지 않는다
			string lang1, lang2;
			get_lang_strings(out lang1, out lang2);
			int w2 = (lang2 != "") ? text_width(lang2) : 0;
			int w1 = (lang1 != "") ? text_width(lang1) : 0;
			int gap = (w2 > 0) ? scaled(8) : 0;
			int name_w = (info != null) ? text_width(info.Name) : 0;
			m_lang_text = new string[] { lang1, lang2 };
			int right = client_w;
			// 자리가 모자라면 단추의 여백을 줄인다
			for (int pad = scaled(10); ; pad = scaled(3)) {
				right = client_w;
				right = set_button_rect(item_index.joy, right, pos_y, ((info != null) && (info.JoyId > 0)) ? text_width(JOY_NAME) + pad : 0);
				right = set_button_rect(item_index.web, right, pos_y, ((info != null) && info.IsUrl) ? text_width(WEB_NAME) + pad : 0);
				right = set_button_rect(item_index.field_map, right, pos_y, has_field_map() ? text_width(FIELD_MAP_NAME) + pad : 0);
				if (pad <= scaled(3)) break;
				if (right - scaled(6) - w2 - gap - w1 >= flag_w + scaled(4) + name_w + scaled(6)) break;
			}
			if (right < client_w) right -= scaled(6);
			// 그래도 모자라면 언어를 줄여 쓴다: "이탈리아어" → "이탈리아" → "이탈"(겹쳐 보였다, 2026-12-31. 온전한 이름은 툴팁)
			for (int step = 0; (step < 2) && (right - w2 - gap - w1 < flag_w + scaled(4) + name_w + scaled(4)); step++) {
				if ((info != null) && (info.SeaInfo != null)) break;		// 해역의 이 칸은 언어가 아니라 속도 상승이다
				for (int i = 0; i < 2; i++) {
					string l = m_lang_text[i];
					if ((step == 0) && l.EndsWith("어") && (l.Length > 2)) m_lang_text[i] = l.Substring(0, l.Length - 1);
					if ((step == 1) && (l.Length > 2)) m_lang_text[i] = l.Substring(0, 2);
				}
				w1 = (m_lang_text[0] != "") ? text_width(m_lang_text[0]) : 0;
				w2 = (m_lang_text[1] != "") ? text_width(m_lang_text[1]) : 0;
			}
			ht = m_hittest_list[(int)item_index.lang2];
			ht.rect = new Rectangle(right - w2, pos_y, w2, m_row_h);
			ht = m_hittest_list[(int)item_index.lang1];
			ht.rect = new Rectangle(right - w2 - gap - w1, pos_y, w1, m_row_h);

			// 국명
			ht = m_hittest_list[(int)item_index.county_name];
			ht.rect = new Rectangle(flag_w + scaled(4), pos_y, Math.Max(1, right - w2 - gap - w1 - flag_w - scaled(8)), m_row_h);
			pos_y += m_row_h;
			int web_w = 0;		// 시설 줄의 오른쪽에는 이제 아무것도 없다

			// 시설(아이콘 + 글자). 있는 시설은 이름을 함께 쓰고 없는 시설은 흐린 아이콘만 둔다
			// 오른쪽 단추와 겹칠 만큼 길면 이름을 빼고 아이콘만 둔다
			m_facility_icon = Math.Min(m_row_h - scaled(3), scaled(def.ICON_SIZE_Y));
			int x = 0;
			// 넉넉한 여백 → 좁은 여백 → 이름 없이
			for (int pass = 0; pass < 3; pass++) {
				m_facility_with_name = (pass < 2);
				m_facility_pad = (pass == 1) ? scaled(1) : scaled(3);
				x = 0;
				for (int i = 0; i < FACILITY_NAMES.Length; i++) {
					m_facility_x[i] = x;
					x += m_facility_icon + m_facility_pad * 2;
					// 없는 시설도 이름은 흐리게 쓴다(사용자 요청 2026-12: 무엇이 없는지 알아야 한다)
					if (m_facility_with_name) x += text_width(FACILITY_NAMES[i]) + scaled(2);
				}
				if (x <= client_w - web_w) break;
			}
			m_facility_x[FACILITY_NAMES.Length] = x;
			ht = m_hittest_list[(int)item_index.icons];
			// 폭락·폭등이 오른쪽에 그려지므로 툴팁을 위해 줄 전체를 잡는다
			ht.rect = new Rectangle(0, pos_y, is_show_facility() ? client_w : 0, m_row_h - 1);
			pos_y += m_row_h;

			// 그룹 칩
			ht = m_hittest_list[(int)item_index.chips];
			ht.rect = new Rectangle(0, pos_y, client_w, m_row_h);
			pos_y += m_row_h;

			// 목록 필터 줄
			ht = m_hittest_list[(int)item_index.filter];
			ht.rect = new Rectangle(0, pos_y, client_w, m_row_h);
			pos_y += m_row_h;

			// 아이템목록
			// 아이템 개수가 잘 들어가도록 크기를 조정한다
			int size_y = (int)base.client_size.Y - (pos_y + m_tab_h) - (int)base.pos.Y;
			d3d_windows.window iw = base.FindWindow("설정 창");
			if (iw != null) size_y -= (int)iw.size.Y;

			ht = m_hittest_list[(int)item_index.item_list];
			ht.rect = new Rectangle(0, pos_y, client_w, size_y);
			pos_y += size_y + 2;

			// 탭
			ht = m_hittest_list[(int)item_index.tabs];
			ht.rect = new Rectangle(0, pos_y, client_w, m_tab_h - 4);
			pos_y += m_tab_h;

			// 세로 크기를 갱신한다
			base.client_size = new Vector2(base.client_size.X, pos_y);
		}

		// 이름 줄의 글자 단추 하나의 자리를 정하고 그 왼쪽 끝을 돌려준다(너비 0 이면 없는 단추)
		private int set_button_rect(item_index index, int right, int pos_y, int w) {
			hittest ht = m_hittest_list[(int)index];
			if (w <= 0) {
				ht.rect = new Rectangle(right, pos_y, 0, m_row_h - 1);
				return right;
			}
			ht.rect = new Rectangle(right - w, pos_y + 1, w, m_row_h - 2);
			return right - w - scaled(3);
		}

		// 언어 칸에 쓸 문자열(해역은 최대 속도 상승)
		private void get_lang_strings(out string lang1, out string lang2) {
			lang1 = "";
			lang2 = "";
			if (info == null) return;
			if ((info.InfoType != GvoWorldInfo.InfoType.Sea) && (info.CityInfo != null)) {
				// 내륙 도시·가상 도시도 언어가 있다
				lang1 = info.Lang1 ?? "";
				lang2 = info.Lang2 ?? "";
			} else if ((info.InfoType == GvoWorldInfo.InfoType.Sea) && (info.SeaInfo != null)) {
				lang1 = info.SeaInfo.SpeedUpRateString ?? "";
			}
		}

		// 시설 칸 번호. 없으면 -1
		private int facility_index(Point pos) {
			if (!is_show_facility()) return -1;
			int x = pos.X - m_hittest_list[(int)item_index.icons].CalcRect().X;
			for (int i = 0; i < FACILITY_NAMES.Length; i++) {
				if ((x >= m_facility_x[i]) && (x < m_facility_x[i + 1])) return i;
			}
			return -1;
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		override protected void OnDrawClient() {
			if (m_is_1st_draw) {
				update_item_list();
				m_is_1st_draw = false;
			}
			if (View != VIEW_CITY) return;		// board_window 가 덮는다. 글자는 늘 맨 앞에 그려지므로 여기서 그리지 않는다

			// 아이템목록
			// 탭의 현재 상태를 그린다
			draw_current_tab();

			// 국명
			draw_country_name();

			// 언어
			draw_lang();

			// 마우스가 있는 위치의 배경
			draw_current_back();

			// 탭과 칩, 시설, web 단추
			draw_tabs();
			draw_chips();
			draw_filter();
			draw_icons();
			draw_web();
			draw_field_map();
			draw_joy();

			base.device.sprites.BeginDrawSprites(m_lib.icons.texture);
			{

				// 국아이콘
				draw_country();

			}
			base.device.sprites.EndDrawSprites();

			// 선택중아이콘
			//			draw_select_cursor();
		}

		/*-------------------------------------------------------------------------
		 선택중아이콘
		---------------------------------------------------------------------------*/
		/*
				private void draw_select_cursor()
				{
					if(Info == null)				return;

					int			Index	= m_select_index - m_draw_top_item_index;
					if(Index < 0)					return;
					if(Index >= m_item_list_max)	return;

					hittest		ht		= m_hittest_list[(int)item_index.item_list];
					Rectangle	rect	= ht.CalcRect();

					Viewport	view	= base.SetViewport(rect.X, rect.Y,
															rect.Width + 1, rect.Height);

					Vector3		pos		= new Vector3(rect.X, rect.Y, base.z);

					pos.X	+= 2;
					pos.Y	+= Index * STEP_Y;
					pos.Y	+= STEP_Y / 2;
					base.Device.sprites.BeginDrawSprites(m_lib.icons.Texture);
					base.Device.sprites.AddDrawSprites(pos, m_lib.icons.GetIcon(icons.IconIndex.select_0));
					base.Device.sprites.EndDrawSprites();
					base.SetViewport(view);
				}
		*/
		/*-------------------------------------------------------------------------
		 현재 마우스가 있는 위치 설정
		---------------------------------------------------------------------------*/
		private void draw_current_back() {
			Point pos = base.device.GetClientMousePosition();

			switch (m_hittest_list.HitTest_Index(pos)) {
				case (int)item_index.icons:
					draw_current_back_icons(pos);
					break;
				case (int)item_index.web:
					draw_current_back_web(pos);
					break;
				case (int)item_index.field_map:
				case (int)item_index.joy: {
						Rectangle r = m_hittest_list[m_hittest_list.HitTest_Index(pos)].CalcRect();
						if (r.Width > 0) base.DrawCurrentButtonBack(new Vector3(r.X, r.Y, base.z), new Vector2(r.Width, r.Height));
					}
					break;
				case (int)item_index.tabs:
					draw_current_back_tabs(pos);
					break;
				case (int)item_index.chips:
					draw_current_back_chips(pos);
					break;
				case (int)item_index.filter: {
						Rectangle r = m_hittest_list[(int)item_index.filter].CalcRect();
						base.DrawCurrentButtonBack(new Vector3(r.X, r.Y, base.z), new Vector2(r.Width, r.Height));
					}
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 현재 마우스가 있는 위치 설정
		 아이콘들
		---------------------------------------------------------------------------*/
		private void draw_current_back_icons(Point pos) {
			int i = facility_index(pos);
			if (i < 0) return;
			Rectangle rect = m_hittest_list[(int)item_index.icons].CalcRect();
			base.DrawCurrentButtonBack(new Vector3(rect.X + m_facility_x[i], rect.Y, base.z),
										new Vector2(m_facility_x[i + 1] - m_facility_x[i], rect.Height));
		}

		/*-------------------------------------------------------------------------
		 현재 마우스가 있는 위치 설정
		 Web아이콘
		---------------------------------------------------------------------------*/
		private void draw_current_back_web(Point pos) {
			if (info == null) return;
			if (!info.IsUrl) return;

			Rectangle rect = m_hittest_list[(int)item_index.web].CalcRect();
			base.DrawCurrentButtonBack(new Vector3(rect.X, rect.Y, base.z), new Vector2(rect.Width, rect.Height));
		}

		/*-------------------------------------------------------------------------
		 현재 마우스가 있는 위치 설정
		 탭
		---------------------------------------------------------------------------*/
		private void draw_current_back_tabs(Point pos) {
			hittest ht = m_hittest_list[(int)item_index.tabs];
			Rectangle rect = ht.CalcRect();
			int w = page_width();
			int i = (pos.X - rect.X) / w;
			if (i < 0 || i >= PAGE_NAMES.Length) return;
			base.DrawCurrentButtonBack(new Vector3(rect.X + w * i, rect.Y - 1, base.z), new Vector2(w, m_tab_h - 2));
		}

		/*-------------------------------------------------------------------------
		 현재 마우스가 있는 칩의 배경
		---------------------------------------------------------------------------*/
		private void draw_current_back_chips(Point pos) {
			hittest ht = m_hittest_list[(int)item_index.chips];
			Rectangle rect = ht.CalcRect();
			int i = chip_index(pos);
			if (i < 0) return;
			int[] edges = chip_edges();
			base.DrawCurrentButtonBack(new Vector3(rect.X + edges[i], rect.Y, base.z), new Vector2(edges[i + 1] - edges[i], m_row_h - 1));
		}

		/*-------------------------------------------------------------------------
		 쪽·칩 너비와 현재 쪽
		---------------------------------------------------------------------------*/
		private int page_width() {
			return Math.Max(1, (int)base.client_size.X / PAGE_NAMES.Length);
		}
		private string chip_text(int group) {
			return chip_text(group, !is_chips_compact());
		}
		private string chip_text(int group, bool with_count) {
			int count = get_item_list_count(group);
			string str = CHIP_NAMES[group];
			if (with_count && group != TAB_MEMO && count > 0) str += " " + count.ToString();
			return str;
		}
		// 칩이 많아 개수까지 쓰면 넘치는 쪽은 이름만 쓴다(개수는 목록에 보인다)
		// 여백을 줄이면 들어가는 동안은 개수를 남긴다(칩 너비는 chip_edges 가 고르게 줄인다)
		private bool is_chips_compact() {
			int total = 0;
			foreach (int g in chip_groups()) total += text_width(chip_text(g, true)) + scaled(3);
			return total > (int)base.client_size.X;
		}
		// 칩의 왼쪽 끝들(마지막은 오른쪽 끝). 너비는 글자에 맞추고, 넘치면 고르게 줄인다
		// 지금 쪽에 보이는 칩의 그룹들. 칩이 많은 쪽은 항목이 있는 것(과 보고 있는 것)만
		private int[] chip_groups() {
			int[] groups = PAGE_GROUPS[current_page()];
			if (groups.Length <= CHIPS_MAX) return groups;
			List<int> list = new List<int>();
			foreach (int g in groups) {
				if ((g == m_tab_index) || (get_item_list_count(g) > 0)) list.Add(g);
			}
			return list.ToArray();
		}
		private int[] chip_edges() {
			int[] groups = chip_groups();
			int[] edges = new int[groups.Length + 1];
			for (int i = 0; i < groups.Length; i++) {
				edges[i + 1] = edges[i] + text_width(chip_text(groups[i])) + scaled(12);
			}
			int max = (int)base.client_size.X;
			int total = edges[groups.Length];
			if (total > max) {
				for (int i = 1; i <= groups.Length; i++) edges[i] = edges[i] * max / total;
			}
			return edges;
		}
		// 칩 번호. 없으면 -1
		private int chip_index(Point pos) {
			int x = pos.X - m_hittest_list[(int)item_index.chips].CalcRect().X;
			int[] edges = chip_edges();
			for (int i = 0; i + 1 < edges.Length; i++) {
				if ((x >= edges[i]) && (x < edges[i + 1])) return i;
			}
			return -1;
		}
		private static int page_of(int group) {
			for (int p = 0; p < PAGE_GROUPS.Length; p++) {
				if (Array.IndexOf(PAGE_GROUPS[p], group) >= 0) return p;
			}
			return 0;
		}
		private int current_page() {
			return page_of(m_tab_index);
		}

		/*-------------------------------------------------------------------------
		 국명
		---------------------------------------------------------------------------*/
		private void draw_country_name() {
			if (info == null) return;

			Rectangle rect = m_hittest_list[(int)item_index.county_name].CalcRect();
			base.device.DrawText(font_type.ui, info.Name, rect.X, text_y(rect), Color.Black);
		}

		/*-------------------------------------------------------------------------
		 언어
		---------------------------------------------------------------------------*/
		private string[] m_lang_text = new string[] { "", "" };		// 자리에 맞게 줄인 언어(update_rects)
		private void draw_lang() {
			string lang1 = m_lang_text[0], lang2 = m_lang_text[1];
			Rectangle rect = m_hittest_list[(int)item_index.lang1].CalcRect();
			if (lang1 != "") base.device.DrawText(font_type.ui, lang1, rect.X, text_y(rect), Color.Black);
			rect = m_hittest_list[(int)item_index.lang2].CalcRect();
			if (lang2 != "") base.device.DrawText(font_type.ui, lang2, rect.X, text_y(rect), Color.Black);
		}

		/*-------------------------------------------------------------------------
		 web아이콘
		---------------------------------------------------------------------------*/
		private void draw_web() {
			if (info == null) return;
			if (!info.IsUrl) return;

			Rectangle rect = m_hittest_list[(int)item_index.web].CalcRect();
			Vector3 pos = new Vector3(rect.X, rect.Y, base.z);
			base.device.DrawFillRect(pos, new Vector2(rect.Width, rect.Height), Color.FromArgb(160, 255, 255, 255).ToArgb());
			base.device.DrawLineRect(pos, new Vector2(rect.Width, rect.Height), Color.Gray.ToArgb());
			base.device.DrawTextC(font_type.ui, WEB_NAME, rect.X + rect.Width / 2, text_y(rect), Color.FromArgb(255, 0, 64, 160));
		}

		// 조이 단추
		private void draw_joy() {
			Rectangle rect = m_hittest_list[(int)item_index.joy].CalcRect();
			if (rect.Width <= 0) return;
			Vector3 pos = new Vector3(rect.X, rect.Y, base.z);
			base.device.DrawFillRect(pos, new Vector2(rect.Width, rect.Height), Color.FromArgb(160, 255, 255, 255).ToArgb());
			base.device.DrawLineRect(pos, new Vector2(rect.Width, rect.Height), Color.Gray.ToArgb());
			base.device.DrawTextC(font_type.ui, JOY_NAME, rect.X + rect.Width / 2, text_y(rect), Color.FromArgb(255, 128, 64, 0));
		}

		// 필드·던전 지도 단추
		private void draw_field_map() {
			Rectangle rect = m_hittest_list[(int)item_index.field_map].CalcRect();
			if (rect.Width <= 0) return;
			Vector3 pos = new Vector3(rect.X, rect.Y, base.z);
			base.device.DrawFillRect(pos, new Vector2(rect.Width, rect.Height), Color.FromArgb(160, 255, 255, 255).ToArgb());
			base.device.DrawLineRect(pos, new Vector2(rect.Width, rect.Height), Color.Gray.ToArgb());
			base.device.DrawTextC(font_type.ui, FIELD_MAP_NAME, rect.X + rect.Width / 2, text_y(rect), Color.FromArgb(255, 0, 96, 48));
		}

		/*-------------------------------------------------------------------------
		 현재 탭을 그린다
		---------------------------------------------------------------------------*/
		private void draw_current_tab() {
			// 아래쪽 탭. 지도 글자가 비치지 않도록 바탕을 깐다
			Rectangle rect = m_hittest_list[(int)item_index.tabs].CalcRect();
			base.device.DrawFillRect(new Vector3(rect.X, rect.Y - 2, base.z), new Vector2(rect.Width, m_tab_h), Color.FromArgb(255, 212, 212, 212).ToArgb());
			int w = page_width();
			Vector3 pos = new Vector3(rect.X + w * current_page(), rect.Y - 2, base.z);
			base.device.DrawFillRect(pos, new Vector2(w, m_tab_h), Color.FromArgb(128, 255, 255, 255).ToArgb());
			base.device.DrawLineRect(pos, new Vector2(w, m_tab_h + 1), Color.Black.ToArgb());

			// 칩의 현재 그룹
			rect = m_hittest_list[(int)item_index.chips].CalcRect();
			int ci = Array.IndexOf(chip_groups(), m_tab_index);
			if (ci < 0) return;
			int[] edges = chip_edges();
			int cw = edges[ci + 1] - edges[ci];
			pos = new Vector3(rect.X + edges[ci], rect.Y, base.z);
			base.device.DrawFillRect(pos, new Vector2(cw, m_row_h - 1), Color.FromArgb(128, 255, 255, 255).ToArgb());
			base.device.DrawLineRect(pos, new Vector2(cw, m_row_h - 1), Color.Gray.ToArgb());
		}

		/*-------------------------------------------------------------------------
		 아이템 목록 개수를 얻는다
		---------------------------------------------------------------------------*/
		private int get_item_list_count() {
			return get_item_list_count(m_tab_index);
		}
		private int get_item_list_count(int index) {
			if (info == null) return 0;
			if (index == TAB_MEMO) return info.GetMemoLines();		// 메모
			if (index == TAB_FOUND) return get_found().Count;
			if (index == TAB_PRICE) return m_db.MarketPrice.Count(info.Name);
			if (index == TAB_PERSON) return get_persons().Count;
			string option = person_option(index);
			if (option != null) {
				int n = 0;
				int max = info.GetCount(GvoWorldInfo.Info.GroupIndex._3);
				for (int i = 0; i < max; i++) {
					if (info.GetData(GvoWorldInfo.Info.GroupIndex._3, i).Option == option) n++;
				}
				return n;
			}
			if ((index == 0) && (info.InfoType != GvoWorldInfo.InfoType.City)) {
				// 채집·조달·낚시로 얻는 같은 품목은 목록에서 한 줄로 묶으므로 개수도 묶은 뒤로 센다
				int n = 0;
				int max = info.GetCount(GvoWorldInfo.Info.GroupIndex._0);
				Dictionary<string, bool> seen = new Dictionary<string, bool>();
				for (int i = 0; i < max; i++) {
					GvoWorldInfo.Info.Group.Data d = info.GetData(GvoWorldInfo.Info.GroupIndex._0, i);
					if (!is_skill_price(d.Price)) { n++; continue; }
					if (seen.ContainsKey(d.Name)) continue;
					seen.Add(d.Name, true);
					n++;
				}
				return n;
			}
			return info.GetCount(GvoWorldInfo.Info.GroupIndex._0 + data_group(index));
		}
		// 얻는 방법(스킬)을 적은 줄인가: "채집R1", "조달R3", "낚시R2", "탐색"
		static private bool is_skill_price(string price) {
			return price.StartsWith("채집R") || price.StartsWith("조달R") || price.StartsWith("낚시R") || (price == "탐색");
		}
		// 탭이 읽는 그룹 번호. 스킬·우대 보고·레시피 탭은 [인물] 그룹을 나눠 보인다
		static private int data_group(int tab) {
			if (tab == TAB_PRICE) return 0;		// 그룹이 없다. 교역소 그룹을 가리키게 해 둔다
			if (tab == TAB_VIA) return (int)GvoWorldInfo.Info.GroupIndex.via;
			return (person_option(tab) != null) ? TAB_PERSON : tab;
		}
		static private string person_option(int tab) {
			switch (tab) {
				case TAB_SKILL: return "s";
				case TAB_REPORT: return "h";
				case TAB_RECIPE: return "%";
			}
			return null;
		}
		// 이 장소의 사람들: 이름 → 그 사람에게서 얻는 것(종류별 이름들)
		private List<KeyValuePair<string, string>> get_persons() {
			List<KeyValuePair<string, string>> list = new List<KeyValuePair<string, string>>();
			if (info == null) return list;
			List<string> names = new List<string>();
			Dictionary<string, List<string>[]> map = new Dictionary<string, List<string>[]>();
			string[] options = new string[] { "s", "h", "%" };
			int max = info.GetCount(GvoWorldInfo.Info.GroupIndex._3);
			for (int i = 0; i < max; i++) {
				GvoWorldInfo.Info.Group.Data d = info.GetData(GvoWorldInfo.Info.GroupIndex._3, i);
				if (d.IsSeaNpc) {
					// 해역의 해상 NPC: 이름과 함대 수를 그대로 한 줄로
					list.Add(new KeyValuePair<string, string>(d.Name, (d.Price != "") ? d.Price : GvoWorldInfo.Info.Group.Data.SEA_NPC_KIND));
					continue;
				}
				int k = Array.IndexOf(options, d.Option);
				if (k < 0) continue;
				List<string>[] v;
				if (!map.TryGetValue(d.Price, out v)) {
					v = new List<string>[] { new List<string>(), new List<string>(), new List<string>() };
					map.Add(d.Price, v);
					names.Add(d.Price);
				}
				v[k].Add(d.Name);
			}
			foreach (string n in names) {
				List<string> parts = new List<string>();
				for (int k = 0; k < options.Length; k++) {
					if (map[n][k].Count > 0) parts.Add(GvoWorldInfo.Info.Group.Data.GetPersonKind(options[k]) + ": " + String.Join(", ", map[n][k].ToArray()));
				}
				list.Add(new KeyValuePair<string, string>(n, String.Join("\n", parts.ToArray())));
			}
			return list;
		}

		/*-------------------------------------------------------------------------
		 국아이콘그리기
		---------------------------------------------------------------------------*/
		private void draw_country() {
			if (info == null) return;

			hittest ht = m_hittest_list[(int)item_index.country];
			Rectangle rect = ht.CalcRect();
			Vector3 pos = new Vector3(rect.X, rect.Y, base.z);

			icons.icon_index index;
			switch (info.InfoType) {
				case GvoWorldInfo.InfoType.PF:
					index = icons.icon_index.country_0;
					break;
				case GvoWorldInfo.InfoType.Sea:
					index = icons.icon_index.country_2;
					break;
				case GvoWorldInfo.InfoType.Shore:
				case GvoWorldInfo.InfoType.OutsideCity:
					index = icons.icon_index.country_3;
					break;
				case GvoWorldInfo.InfoType.Shore2:
					index = icons.icon_index.country_1;
					break;
				case GvoWorldInfo.InfoType.City:
				default:
					index = icons.icon_index.country_4;
					// 동맹 관계에 따라 깃발을 선택한다
					index += (int)info.MyCountry;
					break;
			}

			// 아이콘
			base.device.sprites.AddDrawSpritesNC(pos, m_lib.icons.GetIcon(index), new Vector2(m_scale, m_scale));
		}

		/*-------------------------------------------------------------------------
		 아이콘들 그리기
		---------------------------------------------------------------------------*/
		private void draw_icons() {
			if (!is_show_facility()) return;
			Rectangle rect = m_hittest_list[(int)item_index.icons].CalcRect();
			// 있는 시설의 바탕
			for (int i = 0; i < FACILITY_NAMES.Length; i++) {
				if (!has_facility(i)) continue;
				int w = m_facility_x[i + 1] - m_facility_x[i];
				Vector3 pos = new Vector3(rect.X + m_facility_x[i] + 1, rect.Y + 1, base.z);
				base.device.DrawFillRect(pos, new Vector2(w - 2, rect.Height - 2), Color.FromArgb(160, 255, 255, 255).ToArgb());
				base.device.DrawLineRect(pos, new Vector2(w - 2, rect.Height - 2), Color.Gray.ToArgb());
			}
			// 아이콘. 없는 시설은 흐린 그림
			float icon_scale = (float)m_facility_icon / def.ICON_SIZE_Y;
			base.device.sprites.BeginDrawSprites(m_lib.icons.texture);
			for (int i = 0; i < FACILITY_NAMES.Length; i++) {
				Vector3 pos = new Vector3(rect.X + m_facility_x[i] + m_facility_pad, rect.Y + (rect.Height - m_facility_icon) / 2, base.z);
				base.device.sprites.AddDrawSpritesNC(pos, m_lib.icons.GetIcon(facility_icon(i, has_facility(i))), new Vector2(icon_scale, icon_scale));
			}
			base.device.sprites.EndDrawSprites();
			// 이름
			if (m_facility_with_name) {
				for (int i = 0; i < FACILITY_NAMES.Length; i++) {
					base.device.DrawText(font_type.ui, FACILITY_NAMES[i], rect.X + m_facility_x[i] + m_facility_pad + m_facility_icon + scaled(2), text_y(rect),
											has_facility(i) ? Color.Black : Color.FromArgb(255, 150, 150, 150));
				}
			}
			draw_market_state(rect);
		}

		/*-------------------------------------------------------------------------
		 폭락·폭등을 시설 줄의 오른쪽 끝부터 색 띠로 그린다(새 것이 오른쪽)
		 자리가 모자라면 오래된 것은 그리지 않는다(툴팁에는 모두 나온다)
		---------------------------------------------------------------------------*/
		private List<market_state.entry> m_market_shown = new List<market_state.entry>();
		private List<Rectangle> m_market_rects = new List<Rectangle>();
		private void draw_market_state(Rectangle rect) {
			m_market_shown.Clear();
			m_market_rects.Clear();
			if (info == null) return;
			int right = rect.Right - scaled(2);
			int left = rect.X + m_facility_x[FACILITY_NAMES.Length] + scaled(6);
			// 개척도시의 중심도시 표시(공식 홈페이지)
			if (nation_rank.Instance.IsCentral(GvoWorldInfo.GetServerString(m_lib.setting.ViewServer), info.Name)) {
				int cw = text_width("중심도시") + scaled(8);
				if (right - cw >= left) {
					base.device.DrawFillRect(new Vector3(right - cw, rect.Y + 1, base.z), new Vector2(cw, rect.Height - 2), Color.FromArgb(255, 232, 80, 32).ToArgb());
					base.device.DrawText(font_type.ui, "중심도시", right - cw + scaled(4), text_y(rect), Color.White);
					right -= cw + scaled(3);
				}
			}
			List<market_state.entry> list = m_db.MarketState.Get(info.Name);
			for (int k = 0; k < list.Count; k++) {
				market_state.entry e = list[k];
				string band = e.Text;		// 지난 시간은 툴팁에 나온다. 띠는 오래될수록 흐려진다
				int w = text_width(band) + scaled(8);
				// 남은 것이 있으면 "+N" 을 쓸 자리를 남긴다
				int more_w = (k < list.Count - 1) ? text_width("+9") + scaled(4) : 0;
				if (right - w - more_w < left) {
					string more = "+" + (list.Count - k).ToString();
					int mw = text_width(more) + scaled(2);
					if (right - mw >= left) {
						base.device.DrawText(font_type.ui, more, right - mw, text_y(rect), Color.Black);
						m_market_rects.Add(new Rectangle(right - mw, rect.Y, mw, rect.Height));
					}
					break;
				}
				Rectangle r = new Rectangle(right - w, rect.Y + 1, w, rect.Height - 2);
				base.device.DrawFillRect(new Vector3(r.X, r.Y, base.z), new Vector2(r.Width, r.Height), e.FadedColor.ToArgb());
				base.device.DrawText(font_type.ui, band, r.X + scaled(4), text_y(rect), Color.White);
				m_market_shown.Add(e);
				m_market_rects.Add(r);
				right -= w + scaled(3);
			}
		}

		/*-------------------------------------------------------------------------
		 탭들 그리기
		---------------------------------------------------------------------------*/
		private void draw_tabs() {
			Rectangle rect = m_hittest_list[(int)item_index.tabs].CalcRect();
			int w = page_width();
			for (int p = 0; p < PAGE_NAMES.Length; p++) {
				bool enable = (p == page_of(TAB_MEMO)) || (page_count(p) > 0);
				base.device.DrawTextC(font_type.ui, PAGE_NAMES[p], rect.X + w * p + w / 2, text_y(rect), enable ? Color.Black : Color.Gray);
			}
		}

		/*-------------------------------------------------------------------------
		 칩들 그리기
		 쪽 안의 그룹 이름과 개수
		---------------------------------------------------------------------------*/
		private void draw_chips() {
			Rectangle rect = m_hittest_list[(int)item_index.chips].CalcRect();
			int[] edges = chip_edges();
			int[] groups = chip_groups();
			for (int i = 0; i < groups.Length; i++) {
				int count = get_item_list_count(groups[i]);
				base.device.DrawTextC(font_type.ui, chip_text(groups[i]), rect.X + (edges[i] + edges[i + 1]) / 2, text_y(rect), (count > 0) ? Color.Black : Color.Gray);
			}
		}

		/*-------------------------------------------------------------------------
		 쪽 안의 항목 수 합계
		---------------------------------------------------------------------------*/
		private int page_count(int page) {
			int count = 0;
			foreach (int g in PAGE_GROUPS[page]) count += get_item_list_count(g);
			return count;
		}

		/*-------------------------------------------------------------------------
		 쪽을 고른다
		 항목이 있는 첫 그룹을 연다. 같은 쪽을 다시 누르면 그대로 둔다
		---------------------------------------------------------------------------*/
		// 화면 확인용(--show-linked 장소:이름,쪽): 쪽을 바꾼다
		public void SmokeSelectPage(int page) { select_page(page); }
		private void select_page(int page) {
			if (page < 0) page = PAGE_NAMES.Length - 1;
			if (page >= PAGE_NAMES.Length) page = 0;
			if (page == current_page()) return;
			int[] groups = PAGE_GROUPS[page];
			int group = groups[0];
			foreach (int g in groups) {
				if (get_item_list_count(g) > 0) { group = g; break; }
			}
			ajust_tab_index(group);
		}

		/*-------------------------------------------------------------------------
		 마우스좌클릭
		 탭
		---------------------------------------------------------------------------*/
		private void on_mouse_l_click_item_tabs(Point pos) {
			Rectangle rect = m_hittest_list[(int)item_index.tabs].CalcRect();
			select_page((pos.X - rect.X) / page_width());
		}

		/*-------------------------------------------------------------------------
		 마우스좌클릭
		 칩
		---------------------------------------------------------------------------*/
		private void on_mouse_l_click_chips(Point pos) {
			Rectangle rect = m_hittest_list[(int)item_index.chips].CalcRect();
			int i = chip_index(pos);
			int[] groups = chip_groups();
			if (i < 0 || i >= groups.Length) return;
			ajust_tab_index(groups[i]);
		}

		/*-------------------------------------------------------------------------
		 마우스우클릭
		 탭
		---------------------------------------------------------------------------*/
		private void on_mouse_r_click_item_tabs(Point pos) {
			// 할 일은 장소 표시 종류가 없다
			int tab = data_group(m_tab_index);
			if ((tab >= TAB_TODO) && (tab != TAB_MEMO)) return;

			// 그룹을 장소 표시
			m_spot.SetSpot((tab == TAB_MEMO) ? spot.type.tab_10 : spot.type.tab_0 + tab, "");
			m_form.UpdateSpotList();
		}

		/*-------------------------------------------------------------------------
		 마우스 휠
		 탭
		---------------------------------------------------------------------------*/
		private void on_mouse_wheel_item_tabs(Point pos, int delta) {
			select_page(current_page() + ((delta > 0) ? -1 : 1));
		}

		/*-------------------------------------------------------------------------
		 마우스 휠
		 칩
		---------------------------------------------------------------------------*/
		private void on_mouse_wheel_chips(Point pos, int delta) {
			int[] groups = chip_groups();
			int i = Array.IndexOf(groups, m_tab_index) + ((delta > 0) ? -1 : 1);
			if (i < 0) i = groups.Length - 1;
			if (i >= groups.Length) i = 0;
			ajust_tab_index(groups[i]);
		}

		/*-------------------------------------------------------------------------
		 왼쪽 창에 볼 것(아래 단추 줄의 도시 / 항해 / 세계. 사용자 결정 2026-12-30)
		 도시가 아닌 화면은 board_window 가 이 창의 안쪽 전체(BoardRect)에 그린다
		---------------------------------------------------------------------------*/
		public const int VIEW_CITY = 0, VIEW_SAIL = 1, VIEW_WORLD = 2;
		public int View { get { return m_lib.setting.left_view; } }
		// 최소화해 두었으면 편다
		public void SetView(int view) {
			if (base.window_mode == d3d_windows.window.mode.small) base.ToggleWindowMode();
			m_lib.setting.left_view = view;
			base.device.SetMustDrawFlag();
		}
		public Rectangle BoardRect {
			get {
				if ((View == VIEW_CITY) || (base.window_mode == d3d_windows.window.mode.small)) return Rectangle.Empty;
				return new Rectangle((int)base.client_pos.X, (int)base.client_pos.Y, (int)base.client_size.X, (int)base.client_size.Y);
			}
		}
		// 화면을 바꾸지 않고 장소만 고른다(세계 화면의 줄을 눌렀을 때. 목록을 이어서 볼 수 있게)
		public void SetInfoKeepView(GvoWorldInfo.Info _info) {
			int view = View;
			set_info(_info, true);
			m_lib.setting.left_view = view;
		}

		// "발견물" 쪽을 연다(지도에서 게임 자료의 점을 눌렀을 때)
		public void ShowFound() {
			ajust_tab_index(TAB_FOUND);
		}
		/*-------------------------------------------------------------------------
		 탭 위치 설정과 조정
		---------------------------------------------------------------------------*/
		private void ajust_tab_index(int index) {
			// 루프시킨다
			if (index < 0) index = TAB_MAX - 1;
			if (index >= TAB_MAX) index = 0;

			m_tab_index = index;

			// 메모 윈도우 상태 갱신
			// 깜빡이는 문제로 여기서 update_memo_window() 를 호출하는 것은 중단
			//			update_memo_window();
			// 아이템목록업데이트
			update_item_list();
		}

		/*-------------------------------------------------------------------------
		 검색된 아이템을 장소 표시한다
		---------------------------------------------------------------------------*/
		public void SpotItem(GvoDatabase.Find select) {
			if (select == null) {
				// 선택이 없으면 장소를 해제한다
				m_spot.SetSpot(spot.type.none, "");
				m_form.UpdateSpotList();
				return;
			}
			// 아이템 DB 는 장소 지정 불가능
			if (select.Type == GvoDatabase.Find.FindType.Database) return;

			GvoWorldInfo.Info _info = m_db.World.FindInfo(select.InfoName);
			if (_info != null) {
				// 장소 리셋 없이 설정
				set_info(_info, false);
				// 센터링하도록 한다
				req_centering_info();
			}

			switch (select.Type) {
				case GvoDatabase.Find.FindType.Data:
				case GvoDatabase.Find.FindType.DataPrice:
					// 아이템에서 선택한 것을 검색한다
					find_item_for_selected(select.Data.Name);
					// 아이템을 장소 지정
					m_spot.SetSpot(spot.type.has_item, select.Data.Name);
					break;
				case GvoDatabase.Find.FindType.Database:
					// 아이템 DB 는 장소 지정 불가능
					break;
				case GvoDatabase.Find.FindType.InfoName:
					// 도시를 장소 지정
					m_spot.SetSpot(spot.type.city_name, select.InfoName);
					break;
				case GvoDatabase.Find.FindType.Lang:
					// 언어를 장소 지정
					m_spot.SetSpot(spot.type.language, select.Lang);
					break;
				case GvoDatabase.Find.FindType.CulturalSphere:
					// 문화권
					m_spot.SetSpot(spot.type.cultural_sphere, select.InfoName);
					break;
			}
			m_form.UpdateSpotList();
		}

		/*-------------------------------------------------------------------------
		 장소 아이템 변경
		 장소 정보는 변경되지 않는다
		---------------------------------------------------------------------------*/
		public void SpotItemChanged(spot.spot_once select) {
			if (select == null) return;
			if (select.info == null) return;

			GvoWorldInfo.Info _info = select.info;
			if (_info != null) {
				// 장소 리셋 없이 설정
				set_info(_info, false);
				// 센터링하도록 한다
				req_centering_info();
			}

			// 아이템에서 선택한 것을 검색한다
			find_item_for_selected(select.name);
		}

		/*-------------------------------------------------------------------------
		 아이템에서 선택한 것을 검색한다
		---------------------------------------------------------------------------*/
		private void find_item_for_selected(string find_item) {
			if (info == null) return;

			for (GvoWorldInfo.Info.GroupIndex i = GvoWorldInfo.Info.GroupIndex._0; i < GvoWorldInfo.Info.GroupIndex.max; i++) {
				for (int s = 0; s < info.GetCount(i); s++) {
					GvoWorldInfo.Info.Group.Data d = info.GetData(i, s);
					if (d == null) continue;
					if (d.Name != find_item) continue;

					// 선택한 아이템이 보이도록 스크롤 위치를 조정
					ajust_tab_index((int)i);

					// 표시 위치를 조정
					if (m_list_view.Items.Count >= s) {
						m_list_view.Items[s].Selected = true;
						m_list_view.Items[s].EnsureVisible();
						m_list_view.Items[s].Focused = true;
					}
					return;
				}
			}
		}

		/*-------------------------------------------------------------------------
		 센터링되어 있는 도시를 센터링한다
		 리퀘스트
		---------------------------------------------------------------------------*/
		private void req_centering_info() {
			if (info == null) return;

			m_lib.setting.centering_gpos = transform.map_pos2_game_pos(info.position, m_lib.loop_image);
			m_lib.setting.req_centering_gpos.Request();
		}

		/*-------------------------------------------------------------------------
		 국기를 좌클릭
		---------------------------------------------------------------------------*/
		private void on_mouse_l_click_country(Point pos) {
			// 국기를 눌러도 장소 표시는 하지 않는다(사용자 요청 2026-12-25). 동맹항이면 다음 나라로 바꾼다
			if (info == null) return;
			if (info.InfoType != GvoWorldInfo.InfoType.City) return;
			if (info.AllianceType != GvoWorldInfo.AllianceType.Alliance) return;
			m_form.CycleDomain();
		}

		/*-------------------------------------------------------------------------
		 국기를 우클릭
		---------------------------------------------------------------------------*/
		private void on_mouse_r_click_country(Point pos) {
			// 도시만
			if (info == null) return;
			if (info.InfoType != GvoWorldInfo.InfoType.City) return;
			// 동맹할 수 있는 도시만
			if (info.AllianceType != GvoWorldInfo.AllianceType.Alliance) return;

			// 우클릭 메뉴를 연다
			m_form.ShowChangeDomainsMenuStrip(pos);
		}

		/*-------------------------------------------------------------------------
		 이름을 우클릭
		---------------------------------------------------------------------------*/
		private void on_mouse_r_click_country_name(Point pos) {
			// 도시만
			if (info == null) return;
			if (info.InfoType != GvoWorldInfo.InfoType.City) return;
			if (info.CulturalSphere == GvoWorldInfo.CulturalSphere.Unknown) return;

			// 장소 표시
			SpotItem(new GvoDatabase.Find(info.CulturalSphere, ""));
		}

		/*-------------------------------------------------------------------------
		 아이콘들을 좌클릭
		---------------------------------------------------------------------------*/
		private void on_mouse_l_click_icons(Point pos) {
			int i = facility_index(pos);
			if (i < 0) return;

			// 시설을 장소 표시
			if (FACILITY_BITS[i] < 0) m_spot.SetSpot(spot.type.tab_0 + GROUP_SHIPWRIGHT, "");
			else m_spot.SetSpot(spot.type.icons_0 + FACILITY_BITS[i], "");
			m_form.UpdateSpotList();
		}

		/*-------------------------------------------------------------------------
		 국명을 좌클릭
		---------------------------------------------------------------------------*/
		private void on_mouse_l_click_country_name(Point pos) {
			if (info == null) return;

			// 센터링 리퀘스트
			req_centering_info();

			// 장소
			m_spot.SetSpot(spot.type.city_name, info.Name);
			m_form.UpdateSpotList();
		}

		/*-------------------------------------------------------------------------
		 언어를 좌클릭
		---------------------------------------------------------------------------*/
		private void on_mouse_l_click_lang(Point pos, int index) {
			if (info == null) return;

			// 언어를 장소 표시
			string lang = (index == 0) ? info.Lang1 : info.Lang2;
			if (lang == "") return;

			m_spot.SetSpot(spot.type.language, lang);
			m_form.UpdateSpotList();
		}

		/*-------------------------------------------------------------------------
		 Web 아이콘을 좌클릭
		---------------------------------------------------------------------------*/
		private void on_mouse_l_click_web(Point pos) {
			if (info == null) return;
			if (!info.IsUrl) return;

			if (info.UrlIndex != -1) {
				// 인벤 지리 DB 의 도시·상륙지 상세
				Process.Start(def.INVEN_AREACITY_URL + info.UrlIndex.ToString());
			} else {
				// 번호가 없는 옛 데이터(url_string)는 지리 DB 목록을 연다
				Process.Start(def.INVEN_AREACITY_LIST_URL);
			}
		}

		/*-------------------------------------------------------------------------
		 tab 을 전환한다
		---------------------------------------------------------------------------*/
		public void ChangeTab(bool is_next) {
			if (View != VIEW_CITY) SetView(VIEW_CITY);
			else select_page(current_page() + (is_next ? 1 : -1));
			m_lib.device.SetMustDrawFlag();
		}

		/*-------------------------------------------------------------------------
		 툴팁 표시용 문자열을 얻는다
		 표시할 문자열이 없는 경우에는 null 을 반환한다
		---------------------------------------------------------------------------*/
		override protected string OnToolTipStringClient(Point pos) {
			switch (m_hittest_list.HitTest_Index(pos)) {
				case (int)item_index.icons: return get_tooltip_string_icons(pos);
				case (int)item_index.tabs: return get_tooltip_string_tabs(pos);
				case (int)item_index.chips: return get_tooltip_string_chips(pos);
			}

			// 아래는 info 를 참조해야 하는 것들
			if (info == null) return null;

			switch (m_hittest_list.HitTest_Index(pos)) {
				case (int)item_index.web:
					return info.GetToolTipString_HP();
				case (int)item_index.field_map:
					return has_field_map() ? "지도 그림 보기(도시, 필드, 던전)\n" + m_db.FieldMaps.Get(info.Name).Count.ToString() + " 장" : null;
				case (int)item_index.joy:
					return (info.JoyId > 0) ? "대항해시대 조이\n클릭으로 브라우저 열기" : null;
				case (int)item_index.county_name: {
						string tmp = info.TooltipString;
						tmp += "\n좌클릭으로 중심 이동";
						if (info.InfoType == GvoWorldInfo.InfoType.City) {
							tmp += "\n우클릭으로 소속 문화권의 장소 표시";
						}
						return tmp;
					}
				case (int)item_index.lang1:
				case (int)item_index.lang2:
					if ((info.Lang1 != "")
						|| (info.Lang2 != "")) {
						return "사용 언어: " + info.Lang1 + (((info.Lang1 != "") && (info.Lang2 != "")) ? ", " : "") + info.Lang2 + "\n좌클릭으로 장소 표시";
					}
					break;
				case (int)item_index.country:
					switch (info.InfoType) {
						case GvoWorldInfo.InfoType.City:
							switch (info.AllianceType) {
								case GvoWorldInfo.AllianceType.Piratical:
								case GvoWorldInfo.AllianceType.Unknown: return info.AllianceTypeStr;
								case GvoWorldInfo.AllianceType.Alliance: return info.AllianceTypeStr + " " + info.CountryStr + "\n좌클릭으로 다음 나라, 우클릭으로 고르기";

								case GvoWorldInfo.AllianceType.Capital:
								case GvoWorldInfo.AllianceType.Territory:
									return info.CountryStr + " " + info.AllianceTypeStr;
							}
							break;
						case GvoWorldInfo.InfoType.OutsideCity:
						case GvoWorldInfo.InfoType.PF:
						case GvoWorldInfo.InfoType.Sea:
						case GvoWorldInfo.InfoType.Shore:
						case GvoWorldInfo.InfoType.Shore2:
							//					return Info.InfoTypeStr + "\n좌클릭으로 장소 표시";
							return info.InfoTypeStr;
					}
					break;
			}
			return null;
		}

		/*-------------------------------------------------------------------------
		 툴팁 표시용 문자열을 얻는다
		 표시할 문자열이 없는 경우에는 null 을 반환한다
		 아이템목록
		---------------------------------------------------------------------------*/
		private string get_tooltip_string_item_list(GvoWorldInfo.Info.Group.Data d) {
			if (d == null) return null;

			string str = d.TooltipString;

			// 도움말을 포함한다
			//			if((!db.IsSkill)&&(!db.IsReport)){
			str += "\n(우클릭으로 메뉴 열기)";
			//			}
			return str;
		}

		/*-------------------------------------------------------------------------
		 툴팁 표시용 문자열을 얻는다
		 표시할 문자열이 없는 경우에는 null 을 반환한다
		 아이콘들
		---------------------------------------------------------------------------*/
		private string get_tooltip_string_icons(Point pos) {
			int i = facility_index(pos);
			if (i < 0) {
				// 폭락·폭등 띠 위면 그 도시의 상태를 모두 적는다
				for (int k = 0; k < m_market_rects.Count; k++) {
					if (!m_market_rects[k].Contains(pos)) continue;
					string tip = "교역소 주인의 말에서 읽은 상태";
					foreach (market_state.entry e in m_db.MarketState.Get(info.Name)) tip += "\n" + e.Text + " (" + e.ElapsedText + ")";
					return tip;
				}
				return null;
			}
			string has = has_facility(i) ? "이 도시에 있음" : "이 도시에 없음";
			string str;
			switch (FACILITY_BITS[i]) {
				case 0: str = "주점 (의뢰 중개인/주점 아가씨/판매원)"; break;
				case 1: str = "서고"; break;
				default: {
						str = "조선공";
						// 어디에 있는지(조선소, 항구 앞)
						GvoWorldInfo.Info.Group.Data d = (info.GetCount(GvoWorldInfo.Info.GroupIndex._0 + GROUP_SHIPWRIGHT) > 0) ? info.GetData(GvoWorldInfo.Info.GroupIndex._0 + GROUP_SHIPWRIGHT, 0) : null;
						if ((d != null) && !String.IsNullOrEmpty(d.Price)) str += " (" + d.Price + ")";
					}
					break;
			}
			return str + "\n" + has + "\n좌클릭으로 이 시설이 있는 도시를 지도에 표시";
		}

		/*-------------------------------------------------------------------------
		 툴팁 표시용 문자열을 얻는다
		 표시할 문자열이 없는 경우에는 null 을 반환한다
		 탭
		---------------------------------------------------------------------------*/
		private string get_tooltip_string_tabs(Point pos) {
			Rectangle rect = m_hittest_list[(int)item_index.tabs].CalcRect();
			int p = (pos.X - rect.X) / page_width();
			if (p < 0 || p >= PAGE_NAMES.Length) return null;
			string str = PAGE_NAMES[p];
			if (PAGE_GROUPS[p].Length > 1) {
				List<string> names = new List<string>();
				foreach (int g in PAGE_GROUPS[p]) names.Add(CHIP_NAMES[g]);
				str += "\n" + String.Join(", ", names.ToArray());
			}
			return str + "\n휠로 탭 전환";
		}

		/*-------------------------------------------------------------------------
		 툴팁 표시용 문자열을 얻는다
		 칩
		---------------------------------------------------------------------------*/
		private string get_tooltip_string_chips(Point pos) {
			Rectangle rect = m_hittest_list[(int)item_index.chips].CalcRect();
			int i = chip_index(pos);
			int[] groups = chip_groups();
			if (i < 0 || i >= groups.Length) return null;
			int g = groups[i];
			if (g == TAB_PRICE) return "시세 (게임 화면에서 읽었거나 공유로 받은 매입·매각 시세)\n3시간이 넘은 값은 흐리게 보이고, 이레가 지나면 빠집니다";
			if (g == TAB_FOUND) return "발견물 (이 장소·해역의 침몰선, 낚시, 기상, 천문, 발견물, 보물지도 등 지도에 점으로 나오는 것)\n체크하면 끝낸 것으로 표시됩니다";
			if (g == TAB_QUEST) return "퀘스트 (이 도시에서 받는 퀘스트)\n체크하면 끝낸 것으로 표시됩니다";
			if (g == TAB_VIA) return "경유 퀘스트 (다른 곳에서 받아 이 장소를 거쳐 가는 퀘스트. 공략에 이 장소가 나오는 것)\n내용의 처음이 받는 곳과 경로입니다. 체크하면 끝낸 것으로 표시됩니다";
			if (g == TAB_SKILL) return "이 도시의 사람에게서 배우는 스킬\n더블클릭하면 그 스킬을 배우는 모든 곳이 관리 창에 나옵니다";
			if (g == TAB_REPORT) return "발견물을 보고하면 우대받는 사람과 그 종류\n더블클릭하면 같은 종류를 우대하는 모든 곳이 관리 창에 나옵니다";
			if (g == TAB_RECIPE) return "이 도시의 사람에게서 얻는 레시피·물건\n더블클릭하면 같은 것을 얻는 모든 곳이 관리 창에 나옵니다";
			if (g == TAB_PERSON) return "이곳의 NPC\n더블클릭하면 그 사람에게서 얻는 것이 관리 창에 나옵니다";
			string str = GvoWorldInfo.Info.GetGroupName((GvoWorldInfo.Info.GroupIndex)g);
			if ((g < TAB_TODO) || (g == TAB_MEMO)) str += "\n우클릭으로 장소 표시";
			return str;
		}

		/*-------------------------------------------------------------------------
		 메모 윈도우 상태 갱신
		---------------------------------------------------------------------------*/
		private void update_memo_window() {
			if (View != VIEW_CITY) {
				EnableMemoWindow(false);
				EnableItemWindow(false);
			} else if (m_tab_index == TAB_MEMO) {
				EnableMemoWindow(true);
				EnableItemWindow(false);
			} else {
				EnableMemoWindow(false);
				EnableItemWindow(true);
			}
		}

		/*-------------------------------------------------------------------------
		 메모 윈도우 상태 설정
		---------------------------------------------------------------------------*/
		public void EnableMemoWindow(bool is_enable) {
			enable_ctrl(m_memo_text_box, is_enable);
		}

		/*-------------------------------------------------------------------------
		 아이템 윈도우 상태 설정
		---------------------------------------------------------------------------*/
		public void EnableItemWindow(bool is_enable) {
			enable_ctrl(m_list_view, is_enable);
		}

		/*-------------------------------------------------------------------------
		 컨트롤 상태 설정
		---------------------------------------------------------------------------*/
		private void enable_ctrl(Control ctrl, bool is_enable) {
			// 표시설정
			if (is_enable) {
				if (!ctrl.Visible) {
					ctrl.Visible = true;
				}

				// 편집 가능/불가능 설정
				if (m_info == null) {
					if (ctrl.Enabled) ctrl.Enabled = false;
				} else {
					if (!ctrl.Enabled) ctrl.Enabled = true;
				}
			} else {
				if (ctrl.Visible) {
					ctrl.Visible = false;
					base.device.form.Focus();	   // 포커스를 되돌린다
				}
			}
		}

		/*-------------------------------------------------------------------------
		 메모를 갱신한다
		 종료 시 갱신용
		---------------------------------------------------------------------------*/
		public void UpdateMemo() {
			if (info == null) return;
			info.Memo = m_memo_text_box.Text;
		}

		/*-------------------------------------------------------------------------
		 목록 필터(사용자 요청 2026-12)
		 검색어, 끝낸 것 빼기, 퀘스트의 계열, 발견물이 있는 서고 지도만
		 쪽을 바꿔도 유지된다. 필터 줄을 누르면 메뉴가 뜬다
		---------------------------------------------------------------------------*/
		private string m_filter_text = "";
		private bool m_filter_hide_done;
		private string m_filter_series = "";			// "" 는 전부. 모험, 상인, 해양, 그 밖
		private bool m_filter_discovery_only;
		private bool m_filter_mine;						// 시세 쪽: 공유받은 시세는 빼고 내가 읽은 값만
		private bool m_filter_recent;					// 시세 쪽: 3시간 넘은 시세는 감춘다
		private int m_filter_trade;						// 시세 쪽: 0 전부, 1 매입만, 2 매각만
		private int m_filter_hidden;					// 걸러진 줄 수(필터 줄에 보인다)
		private static readonly string[] QUEST_SERIES = new string[] { "모험", "상인", "해양" };
		private const string SERIES_ETC = "그 밖";
		private const string DONE_KIND_LIBRARY = "서고 지도";

		private bool is_checkable_tab {
			get { return (m_tab_index == TAB_FOUND) || (is_quest_tab) || (m_tab_index == TAB_LIBRARY); }
		}
		// 퀘스트의 줄을 보이는 칩(받는 퀘스트, 경유 퀘스트). 끝냄·계열 필터가 같다
		private bool is_quest_tab {
			get { return (m_tab_index == TAB_QUEST) || (m_tab_index == TAB_VIA); }
		}
		// 고른 줄로 항해 계획을 만들 수 있으면 그 종류, 아니면 ""
		public string VoyageKind {
			get { return is_quest_tab ? voyage_plan.KIND_QUEST : (m_tab_index == TAB_LIBRARY) ? voyage_plan.KIND_MAP : ""; }
		}
		private string done_kind {
			get { return (m_tab_index == TAB_LIBRARY) ? DONE_KIND_LIBRARY : DONE_KIND_QUEST; }
		}
		private bool match_text(params string[] strs) {
			if (m_filter_text == "") return true;
			foreach (string s in strs) {
				if (!String.IsNullOrEmpty(s) && (s.IndexOf(m_filter_text, StringComparison.OrdinalIgnoreCase) >= 0)) return true;
			}
			return false;
		}
		// 목록에 보일 줄인지
		private bool is_filtered_in(GvoWorldInfo.Info.Group.Data d) {
			if (!match_text(d.Name, d.Price, d.Kind, d.Npc, d.Type)) return false;
			if (is_quest_tab) {
				if (m_filter_series != "") {
					// 계열은 구분 칸이거나(일반 퀘스트) 내용의 "모험 · 칙명" 에 있다
					string series = "";
					foreach (string s in QUEST_SERIES) {
						if ((d.Kind == s) || (d.Price.IndexOf(s + " · ", StringComparison.Ordinal) >= 0)) { series = s; break; }
					}
					if (m_filter_series == SERIES_ETC) { if (series != "") return false; }
					else if (series != m_filter_series) return false;
				}
			}
			if ((m_tab_index == TAB_LIBRARY) && m_filter_discovery_only && !d.Price.TrimEnd().EndsWith(")")) return false;
			// 퀘스트는 내용에 "발견물: 이름" 이 있다
			if (is_quest_tab && m_filter_discovery_only && (d.Price.IndexOf("발견물: ", StringComparison.Ordinal) < 0)) return false;
			if (m_filter_hide_done && ((is_quest_tab) || (m_tab_index == TAB_LIBRARY))
				&& m_db.GameInfo.IsDoneName(done_kind, d.Name)) return false;
			return true;
		}
		private string filter_text(out bool is_on) {
			List<string> parts = new List<string>();
			if (m_filter_text != "") parts.Add("\"" + m_filter_text + "\"");
			if ((is_quest_tab) && (m_filter_series != "")) parts.Add(m_filter_series);
			if (((m_tab_index == TAB_LIBRARY) || is_quest_tab) && m_filter_discovery_only) parts.Add("발견물 O");
			if ((m_tab_index == TAB_PRICE) && (m_filter_trade != 0)) parts.Add((m_filter_trade == 1) ? "매입" : "매각");
			if ((m_tab_index == TAB_PRICE) && m_filter_recent) parts.Add("3시간");
			if ((m_tab_index == TAB_PRICE) && m_filter_mine) parts.Add("공유 X");
			if (is_checkable_tab && m_filter_hide_done) parts.Add("종료 X");
			is_on = parts.Count > 0;
			// 이름은 길 수 있어 1P·2P 로 쓰고 조건은 짧게 쓴다(사용자 요청 2027-01-01)
			string who = (is_checkable_tab && m_db.GameInfo.HasMany) ? m_form.DoneShortLabel() + " · " : "";
			return who + "필터 ▾" + (is_on ? "  " + String.Join(" · ", parts.ToArray()) : "") + ((is_on && (m_filter_hidden > 0)) ? "  (-" + m_filter_hidden.ToString() + ")" : "");
		}
		private void draw_filter() {
			if ((info == null) || (m_tab_index == TAB_MEMO)) return;
			Rectangle rect = m_hittest_list[(int)item_index.filter].CalcRect();
			bool is_on;
			string text = filter_text(out is_on);
			// 창 밖으로 나가지 않게 자른다(찾는 말이 긴 때)
			int max = rect.Width - scaled(8);
			if (base.device.MeasureText(font_type.ui, text, Color.White).Width > max) {
				while ((text.Length > 1) && (base.device.MeasureText(font_type.ui, text + "…", Color.White).Width > max)) text = text.Substring(0, text.Length - 1);
				text += "…";
			}
			// 창 바탕은 여기까지 칠해지지 않으므로 늘 칠한다
			base.device.DrawFillRect(new Vector3(rect.X, rect.Y, base.z), new Vector2(rect.Width, rect.Height),
										(is_on ? Color.FromArgb(255, 255, 240, 170) : Color.FromArgb(255, 245, 245, 245)).ToArgb());
			base.device.DrawText(font_type.ui, text, rect.X + scaled(4), text_y(rect), is_on ? Color.Black : Color.FromArgb(255, 90, 90, 90));
		}
		private ContextMenuStrip m_filter_menu;
		private void show_filter_menu() {
			if ((info == null) || (m_tab_index == TAB_MEMO)) return;
			if (m_filter_menu != null) m_filter_menu.Dispose();
			m_filter_menu = new ContextMenuStrip();
			ToolStripItemCollection items = m_filter_menu.Items;

			items.Add(new ToolStripLabel("목록 안에서 찾기 (이름·내용)"));
			ToolStripTextBox box = new ToolStripTextBox();
			box.Text = m_filter_text;
			box.AutoSize = false;
			box.Width = scaled(160);
			box.TextChanged += delegate {
				m_filter_text = box.Text.Trim();
				update_item_list();
			};
			box.KeyDown += delegate(object s, KeyEventArgs e) {
				if (e.KeyCode == Keys.Enter) m_filter_menu.Close();
			};
			items.Add(box);
			if (is_quest_tab) {
				items.Add(new ToolStripSeparator());
				add_filter_series(items, "모든 퀘스트", "");
				foreach (string s in QUEST_SERIES) add_filter_series(items, s + " 퀘스트만", s);
				add_filter_series(items, "그 밖의 것만 (공통, 계열 없는 것)", SERIES_ETC);
				items.Add(new ToolStripSeparator());
				add_filter_check(items, "발견물이 있는 퀘스트만", m_filter_discovery_only, delegate { m_filter_discovery_only = !m_filter_discovery_only; });
			}
			if (m_tab_index == TAB_PRICE) {
				items.Add(new ToolStripSeparator());
				string[] trade_names = new string[] { "매입·매각 모두", "매입만", "매각만" };
				for (int k = 0; k < trade_names.Length; k++) {
					int kind = k;
					ToolStripMenuItem t = new ToolStripMenuItem(trade_names[k]);
					t.Checked = m_filter_trade == kind;
					t.Click += delegate { m_filter_trade = kind; update_item_list(); };
					items.Add(t);
				}
				add_filter_check(items, "공유받은 시세 제외 (내가 읽은 값만)", m_filter_mine, delegate { m_filter_mine = !m_filter_mine; });
				add_filter_check(items, "3시간 넘은 시세 감추기", m_filter_recent, delegate { m_filter_recent = !m_filter_recent; });
			}
			if (m_tab_index == TAB_LIBRARY) {
				items.Add(new ToolStripSeparator());
				add_filter_check(items, "발견물이 있는 지도만", m_filter_discovery_only, delegate { m_filter_discovery_only = !m_filter_discovery_only; });
			}
			if (is_checkable_tab) {
				items.Add(new ToolStripSeparator());
				// 지금 켜져 있는 캐릭터만(사용자 요청 2027-01-01). 다른 캐릭터의 것은 메뉴 > 누구의 끝낸 기록에서 고른다
				List<char_profile> chars = m_form.ActiveChars();
				bool is_many = m_db.GameInfo.IsDoneMany;
				if ((chars.Count > 1) || ((chars.Count == 1) && (is_many || (chars[0].id != m_db.GameInfo.DoneChar)))) foreach (char_profile x in chars) {
					int id = x.id;
					add_filter_check(items, "끝낸 기록: " + m_form.CharLabel(id) + " " + x.name, !is_many && (m_db.GameInfo.DoneChar == id), delegate { m_db.GameInfo.SelectDone(id); });
				}
				// 둘을 함께 보는 두 가지도 늘 내어 넷 가운데 하나를 고르게 한다(사용자 요청 2027-01-01: 숨어 있으면 있는지 모른다)
				if (chars.Count > 1) {
					List<int> ids = chars.ConvertAll<int>(delegate(char_profile c) { return c.id; });
					add_filter_check(items, "끝낸 기록: 1P and 2P (둘 다 끝낸 것만)", is_many && m_db.GameInfo.IsDoneAll, delegate { m_db.GameInfo.SelectDoneMany(ids, true); });
					add_filter_check(items, "끝낸 기록: 1P or 2P (하나라도 끝낸 것)", is_many && !m_db.GameInfo.IsDoneAll, delegate { m_db.GameInfo.SelectDoneMany(ids, false); });
					items.Add(new ToolStripSeparator());
				}
				add_filter_check(items, "끝낸 것 제외", m_filter_hide_done, delegate { m_filter_hide_done = !m_filter_hide_done; });
			}
			items.Add(new ToolStripSeparator());
			ToolStripMenuItem clear = new ToolStripMenuItem("필터 모두 지우기");
			clear.Click += delegate {
				m_filter_text = "";
				m_filter_series = "";
				m_filter_trade = 0;
				m_filter_recent = false;
				m_filter_mine = false;
				m_filter_discovery_only = false;
				m_filter_hide_done = false;
				update_item_list();
			};
			items.Add(clear);

			Rectangle rect = m_hittest_list[(int)item_index.filter].CalcRect();
			m_filter_menu.Show(m_list_view.Parent, new Point(rect.X, rect.Bottom));
			box.Focus();
		}
		private void add_filter_series(ToolStripItemCollection items, string text, string series) {
			ToolStripMenuItem item = new ToolStripMenuItem(text);
			item.Checked = m_filter_series == series;
			item.Click += delegate {
				m_filter_series = series;
				update_item_list();
			};
			items.Add(item);
		}
		private void add_filter_check(ToolStripItemCollection items, string text, bool is_checked, EventHandler toggle) {
			ToolStripMenuItem item = new ToolStripMenuItem(text);
			item.Checked = is_checked;
			item.Click += delegate(object s, EventArgs e) {
				toggle(s, e);
				update_item_list();
			};
			items.Add(item);
		}

		/*-------------------------------------------------------------------------
		 목록의 더블클릭
		 발견물은 그 자리로 지도를 옮기고, 그 밖의 것은 자료 창에 이어진 내용(파는 곳, 받는 곳)을 보인다
		 끝냄 표시는 체크 상자로만 한다(더블클릭으로는 바뀌지 않게 막는다)
		---------------------------------------------------------------------------*/
		private bool m_is_dclick;
		private void list_view_MouseDown(object sender, MouseEventArgs e) {
			m_is_dclick = e.Clicks >= 2;
		}
		private void list_view_ItemCheck(object sender, ItemCheckEventArgs e) {
			if (m_is_dclick && !m_is_updating_list) e.NewValue = e.CurrentValue;
		}
		private void list_view_DoubleClick(object sender, EventArgs e) {
			m_is_dclick = false;
			if (m_list_view.SelectedItems.Count <= 0) return;
			object tag = m_list_view.SelectedItems[0].Tag;
			game_info.found f = tag as game_info.found;
			if (f != null) {
				if (f.p.has_pos) {
					m_lib.setting.centering_gpos = f.p.gpos;
					m_lib.setting.req_centering_gpos.Request();
				}
				m_form.ShowLinkedPoint(f.c, f.p);
				return;
			}
			GvoWorldInfo.Info.Group.Data d = tag as GvoWorldInfo.Info.Group.Data;
			if (d != null) m_form.ShowLinked(d.Name);
			// 사람 목록의 줄은 사람 이름
			string person_name = tag as string;
			if (person_name != null) m_form.ShowLinked(person_name);
		}

		/*-------------------------------------------------------------------------
		 이 장소 둘레의 게임 자료(발견물 쪽)
		---------------------------------------------------------------------------*/
		private bool m_is_updating_list;
		private List<game_info.found> get_found() {
			if (info == null) return new List<game_info.found>();
			return m_db.GameInfo.GetPointsFor(info.Name);
		}
		private void list_view_ItemChecked(object sender, ItemCheckedEventArgs e) {
			if (m_is_updating_list) return;
			if ((is_quest_tab) || (m_tab_index == TAB_LIBRARY)) {
				// 퀘스트·서고 지도는 이름으로 기록한다(여러 도시에 있는 같은 것은 함께 끝난다)
				GvoWorldInfo.Info.Group.Data d = e.Item.Tag as GvoWorldInfo.Info.Group.Data;
				if (d == null) return;
				if (m_db.GameInfo.IsDoneName(done_kind, d.Name) == e.Item.Checked) return;
				m_db.GameInfo.SetDoneName(done_kind, d.Name, e.Item.Checked);
				m_db.GameInfo.SaveDone();
				e.Item.ForeColor = e.Item.Checked ? Color.Gray : d.Color;
				return;
			}
			if (m_tab_index != TAB_FOUND) return;
			game_info.found f = e.Item.Tag as game_info.found;
			if (f == null) return;
			if (m_db.GameInfo.IsDone(f.c, f.p) == e.Item.Checked) return;
			m_db.GameInfo.SetDone(f.c, f.p, e.Item.Checked);
			e.Item.ForeColor = e.Item.Checked ? Color.Gray : m_list_view.ForeColor;
			m_db.GameInfo.SaveDone();
			base.device.SetMustDrawFlag();
		}

		/*-------------------------------------------------------------------------
		 아이템목록업데이트
		---------------------------------------------------------------------------*/
		private void update_item_list() {
			if (info == null) {
				// 내용 초기화
				m_list_view.Clear();
				return;
			}

			// 갱신 시작
			m_list_view.BeginUpdate();

			// 내용 초기화
			m_is_updating_list = true;
			m_list_view.Clear();
			m_list_view.CheckBoxes = is_checkable_tab;
			m_filter_hidden = 0;

			float dpi = Useful.GetDpiRatio();
			// 투자·발전도·시대 조건이 걸린 품목이 있는 탭에만 "투자" 칸을 둔다(교역 탭은 늘 둔다)
			bool has_condition = false;
			bool is_default_columns = false;
			{
				GvoWorldInfo.Info.Group cg = info.GetGroup(GvoWorldInfo.Info.GroupIndex._0 + data_group(m_tab_index));
				int cn = info.GetCount(GvoWorldInfo.Info.GroupIndex._0 + data_group(m_tab_index));
				for (int i = 0; i < cn; i++) {
					if (cg.GetData(i).ConditionString != "") { has_condition = true; break; }
				}
			}
			// 헤더
			switch (m_tab_index) {
				case 0:
					m_list_view.Columns.Add("명칭", (int)(80 * dpi));
					m_list_view.Columns.Add("★", (int)(25 * dpi), HorizontalAlignment.Center);
					m_list_view.Columns.Add("종류", (int)(52 * dpi), HorizontalAlignment.Center);
					if (info.InfoType == GvoWorldInfo.InfoType.City) {
						// 본 시세("108상", "90하")와 가격. 가격은 시세를 봤으면 그 가격, 아니면 100% 가격이다(사용자 요청 2026-12-25)
						// 투자·발전도 조건은 칸을 두지 않고 툴팁에만 둔다(조건이 걸린 품목은 흐리게 나온다)
						m_list_view.Columns.Add("가격", (int)(50 * dpi), HorizontalAlignment.Right);
						m_list_view.Columns.Add("추이", (int)(44 * dpi), HorizontalAlignment.Right);
					} else {
						m_list_view.Columns.Add("스킬", (int)(110 * dpi), HorizontalAlignment.Center);		// "채집R1, 조달R3" 이 들어가게
					}
					break;
				case TAB_SKILL:
				case TAB_REPORT:
				case TAB_RECIPE:
					m_list_view.Columns.Add("명칭", (int)(140 * dpi));
					m_list_view.Columns.Add("인물", (int)(120 * dpi));
					break;
				case TAB_PERSON:
					m_list_view.Columns.Add("인물", (int)(100 * dpi));
					m_list_view.Columns.Add("얻는 것", (int)(160 * dpi));
					break;
				case 10:	// 행상인
					m_list_view.Columns.Add("명칭", (int)(120 * dpi));
					m_list_view.Columns.Add("NPC", (int)(70 * dpi));
					if (has_condition) m_list_view.Columns.Add("투자", (int)(46 * dpi), HorizontalAlignment.Right);
					m_list_view.Columns.Add("가격", (int)(55 * dpi), HorizontalAlignment.Right);
					break;
				case TAB_PRICE:
					m_list_view.Columns.Add("명칭", (int)(90 * dpi));
					m_list_view.Columns.Add("구분", (int)(38 * dpi), HorizontalAlignment.Center);
					m_list_view.Columns.Add("가격", (int)(52 * dpi), HorizontalAlignment.Right);
					m_list_view.Columns.Add("추이", (int)(52 * dpi), HorizontalAlignment.Right);
					m_list_view.Columns.Add("언제", (int)(58 * dpi), HorizontalAlignment.Right);
					break;
				case TAB_FOUND:
					m_list_view.Columns.Add("명칭 (체크: 끝냄)", (int)(170 * dpi));
					m_list_view.Columns.Add("구분", (int)(72 * dpi), HorizontalAlignment.Center);
					break;
				case TAB_TODO:
				case TAB_LIBRARY:
				case TAB_QUEST:
				case TAB_VIA:
					m_list_view.Columns.Add("명칭", (int)(110 * dpi));
					m_list_view.Columns.Add("구분", (int)(38 * dpi), HorizontalAlignment.Center);
					m_list_view.Columns.Add("내용", (int)(95 * dpi));
					break;
				case 4:		// 배. 필요 레벨과 건조 일수를 함께 보인다(성능·조선 조건은 툴팁)
					m_list_view.Columns.Add("명칭", (int)(120 * dpi));
					m_list_view.Columns.Add("모/교/전", (int)(56 * dpi), HorizontalAlignment.Center);	// 필요 레벨(모험/교역/전투)
					m_list_view.Columns.Add("건조", (int)(34 * dpi), HorizontalAlignment.Right);		// 일수
					if (has_condition) m_list_view.Columns.Add("투자", (int)(40 * dpi), HorizontalAlignment.Right);
					m_list_view.Columns.Add("가격", (int)(64 * dpi), HorizontalAlignment.Right);
					break;
				case 5:		// 조선공
					m_list_view.Columns.Add("명칭", (int)(120 * dpi));
					m_list_view.Columns.Add("위치", (int)(120 * dpi));
					break;
				case TAB_STAFF:
					m_list_view.Columns.Add("명칭", (int)(160 * dpi));
					m_list_view.Columns.Add("구분", (int)(80 * dpi));
					break;
				case TAB_ADJUTANT:
					m_list_view.Columns.Add("명칭", (int)(75 * dpi));
					m_list_view.Columns.Add("직업, 스킬", (int)(165 * dpi));
					break;
				default:
					m_list_view.Columns.Add("명칭", (int)(160 * dpi));
					if (has_condition) m_list_view.Columns.Add("투자", (int)(46 * dpi), HorizontalAlignment.Right);
					m_list_view.Columns.Add("가격", (int)(80 * dpi), HorizontalAlignment.Right);
					is_default_columns = true;
					break;
			}

			// 추가
			int count = info.GetCount(GvoWorldInfo.Info.GroupIndex._0 + data_group(m_tab_index));
			GvoWorldInfo.Info.Group g = info.GetGroup(GvoWorldInfo.Info.GroupIndex._0 + data_group(m_tab_index));
			System.Drawing.Font font = m_list_view.Font;
			string option = person_option(m_tab_index);
			if (m_tab_index == TAB_PRICE) {
				// 시세. 매입 먼저, 새 것부터
				// 이 문화권의 관심 품목은 맨 위에 관심 품목 순서로 놓고, 시세가 없어도 줄을 낸다(사용자 요청 2026-12-27)
				count = 0;
				List<string> watch = ((watch_prices.Instance != null) && (info.CulturalSphere != GvoWorldInfo.CulturalSphere.Unknown))
										? watch_prices.Instance.GetItems((int)info.CulturalSphere) : new List<string>();
				List<ListViewItem>[] watch_rows = new List<ListViewItem>[watch.Count];
				for (int w = 0; w < watch.Count; w++) watch_rows[w] = new List<ListViewItem>();
				List<ListViewItem> rows = new List<ListViewItem>();
				Color watch_back = Color.FromArgb(255, 248, 214);
				foreach (market_price.entry e0 in m_db.MarketPrice.Get(info.Name)) {
					// 공유받은 것을 빼면 내가 마지막으로 읽은 값을 보인다(없으면 줄을 뺀다)
					market_price.entry e = m_filter_mine ? e0.LatestMine() : e0;
					if (e == null) { m_filter_hidden++; continue; }
					if (!match_text(e.item, e.KindText, "") || ((m_filter_trade == 1) && e.is_sell) || ((m_filter_trade == 2) && !e.is_sell)
						|| (m_filter_recent && ((DateTime.Now - e.time).TotalHours > 3))) { m_filter_hidden++; continue; }
					int wi = watch.IndexOf(e.item);
					Color c = e.IsOld ? Color.Gray : Color.Black;
					ListViewItem item = new ListViewItem(e.item, 0);
					item.Tag = e;		// 우클릭 메뉴(지도에 시세 표시)가 품목 이름을 얻는다
					item.UseItemStyleForSubItems = false;
					item.ForeColor = c;
					if (wi >= 0) item.BackColor = watch_back;
					item.SubItems.Add(e.KindText, e.is_sell ? Color.SaddleBrown : Color.DimGray, item.BackColor, font);
					item.SubItems.Add(e.PriceText, c, item.BackColor, font);
					item.SubItems.Add(e.PercentText, e.IsOld ? Color.Gray : e.Color, item.BackColor, font);
					item.SubItems.Add(e.ElapsedText.Replace(" 전", ""), Color.DimGray, item.BackColor, font);		// 툴팁에는 온전히
					item.ToolTipText = e.item + " " + e.KindText + ((wi >= 0) ? "  (관심 품목)" : "") + "\n" + e.time.ToString("M/d HH:mm") + " (" + e.ElapsedText + ")"
										+ "\n" + ((e.source == "") ? "내가 읽음" : "공유: " + e.source)
										+ ((e.history.Count > 0) ? "\n\n변한 내역\n" + e.HistoryText : "");
					if (wi >= 0) watch_rows[wi].Add(item); else rows.Add(item);
				}
				for (int w = 0; w < watch.Count; w++) {
					if ((watch_rows[w].Count == 0) && match_text(watch[w], "", "")) {
						// 시세를 모르는 관심 품목
						market_price.entry e = new market_price.entry();
						e.city = info.Name;
						e.item = watch[w];
						ListViewItem item = new ListViewItem(watch[w], 0);
						item.Tag = e;
						item.UseItemStyleForSubItems = false;
						item.ForeColor = Color.Gray;
						item.BackColor = watch_back;
						item.SubItems.Add("", Color.Gray, watch_back, font);
						item.SubItems.Add("", Color.Gray, watch_back, font);
						item.SubItems.Add("-", Color.Gray, watch_back, font);
						item.SubItems.Add("모름", Color.Gray, watch_back, font);
						item.ToolTipText = watch[w] + "  (관심 품목)\n이 도시의 시세를 아직 모릅니다";
						watch_rows[w].Add(item);
					}
					foreach (ListViewItem item in watch_rows[w]) m_list_view.Items.Add(item);
				}
				foreach (ListViewItem item in rows) m_list_view.Items.Add(item);
			}
			if (m_tab_index == TAB_PERSON) {
				// 사람 목록. 줄은 사람 이름이고, 그 사람에게서 얻는 것을 옆에 적는다
				count = 0;
				foreach (KeyValuePair<string, string> person in get_persons()) {
					if (!match_text(person.Key, person.Value, "")) { m_filter_hidden++; continue; }
					ListViewItem item = new ListViewItem(person.Key, 0);
					item.UseItemStyleForSubItems = false;
					item.Tag = person.Key;
					item.SubItems.Add(person.Value.Replace("\n", " / "), Color.DimGray, item.BackColor, font);
					item.ToolTipText = person.Key + "\n" + person.Value + "\n더블클릭: 이 사람에게서 얻는 것을 관리 창에서 보기";
					m_list_view.Items.Add(item);
				}
			}
			// 채집·조달·낚시로 얻는 같은 품목은 한 줄로 묶고 스킬을 쉼표로 잇는다("채집R1, 조달R3". 사용자 요청 2026-12-26)
			Dictionary<string, ListViewItem> skill_rows = new Dictionary<string, ListViewItem>();
			for (int i = 0; i < count; i++) {
				GvoWorldInfo.Info.Group.Data d = g.GetData(i);
				if ((option != null) && (d.Option != option)) continue;
				if (!is_filtered_in(d)) { m_filter_hidden++; continue; }
				bool is_skill_row = (m_tab_index == 0) && (info.InfoType != GvoWorldInfo.InfoType.City)
									&& is_skill_price(d.Price);
				ListViewItem same;
				if (is_skill_row && skill_rows.TryGetValue(d.Name, out same)) {
					ListViewItem.ListViewSubItem cell = same.SubItems[same.SubItems.Count - 1];
					if ((", " + cell.Text + ", ").IndexOf(", " + d.Price + ", ", StringComparison.Ordinal) < 0) cell.Text += ", " + d.Price;
					continue;
				}
				ListViewItem item = new ListViewItem(d.Name, 0);
				if (is_skill_row) skill_rows.Add(d.Name, item);
				item.UseItemStyleForSubItems = false;
				item.ForeColor = d.Color;
				item.Tag = d;
				if (((is_quest_tab) || (m_tab_index == TAB_LIBRARY)) && m_db.GameInfo.IsDoneName(done_kind, d.Name)) {
					// 끝낸 것
					item.Checked = true;
					item.ForeColor = Color.Gray;
				}
				string tt = get_tooltip_string_item_list(d);
				if (tt != null) item.ToolTipText = tt;
				if (m_tab_index == 0) {
					item.SubItems.Add((d.IsBonusItem) ? "★" : "", Color.Tomato, item.BackColor, font);
					item.SubItems.Add(d.Type,
										d.CategolyColor, item.BackColor, font);
				}
				if (m_tab_index == 10) {
					item.SubItems.Add(d.Npc, Color.DimGray, item.BackColor, font);
				} else if ((m_tab_index == TAB_TODO) || (m_tab_index == TAB_LIBRARY) || (is_quest_tab)) {
					item.SubItems.Add(d.Kind, Color.DimGray, item.BackColor, font);
				}
				if (m_tab_index == 4) {
					item.SubItems.Add(item_extra.GetShort(d.Name, 0), Color.DimGray, item.BackColor, font);
					item.SubItems.Add(item_extra.GetShort(d.Name, 1), Color.DimGray, item.BackColor, font);
				}
				if (has_condition && ((m_tab_index == 10) || is_default_columns || (m_tab_index == 4))) {
					item.SubItems.Add(d.ConditionString, Color.SaddleBrown, item.BackColor, font);
				}
				bool is_trade = (m_tab_index == 0) && (info.InfoType == GvoWorldInfo.InfoType.City);
				if (!is_trade) item.SubItems.Add(d.Price, d.PriceColor, item.BackColor, font);
				if (is_trade) {
					// 본 시세와 그것을 적용한 가격. 없으면 빈칸
					market_price.entry mp = m_db.MarketPrice.Find(info.Name, d.Name, false);
					string text = "";
					if (mp != null) {
						int base_price;
						string digits = System.Text.RegularExpressions.Regex.Replace(d.Price, "[^0-9]", "");
						// 게임에서 읽은 가격이 있으면 그것을 쓴다(실제 관세가 들어간 값. 사용자 요청 2026-12-25).
						// %만 아는 값은 100% 가격에 곱한다(이때의 관세는 def.TAX 로 어림한 것)
						// 공유받은 가격은 본 사람의 나라가 내 나라와 같을 때만 그대로 쓴다(관세가 다르다)
						bool is_same = (mp.source == "") || (mp.country == "") || (mp.country == GvoWorldInfo.GetCountryString(m_lib.setting.country));
						if ((mp.price > 0) && is_same) {
							text = mp.PriceText;
						} else if ((mp.percent > 0) && int.TryParse(digits, out base_price)) {
							text = "~" + ((int)Math.Round(base_price * mp.percent / 100.0)).ToString("#,0");
						}
						item.ToolTipText = ((tt != null) ? tt + "\n\n" : "") + "시세 " + mp.PercentText + " " + text + " (" + mp.ElapsedText + ((mp.source == "") ? "" : ", 공유: " + mp.source + ((mp.country != "") ? " " + mp.country + " " + mp.PriceText : "")) + ")";
					}
					Color mc = ((mp != null) && !mp.IsOld) ? mp.Color : Color.Gray;
					if (text != "") item.SubItems.Add(text, mc, item.BackColor, font);
					else item.SubItems.Add(d.Price, d.PriceColor, item.BackColor, font);		// 시세를 모르면 100% 가격
					item.SubItems.Add((mp != null) ? mp.PercentText : "", mc, item.BackColor, font);
				}
				m_list_view.Items.Add(item);
			}

			if (m_tab_index == TAB_FOUND) {
				// 게임 자료의 점. 체크는 끝낸 것 표시이고 지도의 체크와 같은 값이다
				foreach (game_info.found f in get_found()) {
					if (!match_text(f.p.name, f.c.name, f.p.group)
						|| (m_filter_hide_done && m_db.GameInfo.IsDone(f.c, f.p))) { m_filter_hidden++; continue; }
					ListViewItem item = new ListViewItem(f.p.name, 0);
					item.UseItemStyleForSubItems = false;
					item.Tag = f;
					item.Checked = m_db.GameInfo.IsDone(f.c, f.p);
					if (item.Checked) item.ForeColor = Color.Gray;
					item.ToolTipText = f.c.name + ((f.p.group != "") ? "\n" + f.p.group : "") + "\n" + f.p.name
										+ String.Format("\n{0}, {1}", f.p.gpos.X, f.p.gpos.Y) + "\n체크하면 끝낸 것으로 표시됩니다";
					item.SubItems.Add(f.c.name, m_db.GameInfo.GetColor(f.c), item.BackColor, font);
					m_list_view.Items.Add(item);
				}
			}
			m_is_updating_list = false;

			// 업데이트종료
			m_list_view.EndUpdate();

			// 컬럼 크기 조정
			if (m_list_view != m_shadow_list) ajust_item_columns_width();
		}

		/*-------------------------------------------------------------------------
		 아이템 목록의 컬럼 폭 조정
		 첫 컬럼의 크기를 조정해서 가로 스크롤바가 나오지 않도록 한다
		---------------------------------------------------------------------------*/
		private int list_text_width(string text) {
			return TextRenderer.MeasureText(text, m_list_view.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
		}
		private void ajust_item_columns_width() {
			if (m_list_view.Columns.Count < 1) return;
			if (data_group(m_tab_index) == TAB_PERSON) return;	   // 인물 탭은 특별히 아무것도 하지 않는다

			if (m_tab_index == TAB_PRICE) {
				// 나머지 칸은 글이 들어갈 만큼만 쓰고 남는 폭을 모두 이름에 준다(사용자 지적 2026-12-31: 이름이 한 글자만 보였다)
				for (int i = 1; i < m_list_view.Columns.Count; i++) {
					int w = list_text_width(m_list_view.Columns[i].Text);
					foreach (ListViewItem item in m_list_view.Items) {
						if ((i < item.SubItems.Count) && (item.SubItems[i].Text != "")) w = Math.Max(w, list_text_width(item.SubItems[i].Text));
					}
					w += 12 + (int)(2 * Useful.GetDpiRatio());
					if (m_list_view.Columns[i].Width != w) m_list_view.Columns[i].Width = w;		// 목록은 글의 양쪽에 6 픽셀씩 비운다. 모자라면 "…"로 잘린다
				}
			}
			Size size = m_list_view.ClientSize;
			// 첫 컬럼 이외 컬럼들의 폭 합계를 구한다
			int width = 0;
			for (int i = 1; i < m_list_view.Columns.Count; i++) {
				width += m_list_view.Columns[i].Width;
			}
			// 나머지를 첫 컬럼의 폭으로 삼는다
			width = size.Width - width;
			if (width <= 0) width = 20;
			if (m_list_view.Columns[0].Width != width) m_list_view.Columns[0].Width = width;
		}

		/*-------------------------------------------------------------------------
		 아이템 목록에 마우스가 있는지 여부를 반환한다
		 포커스 판정용
		---------------------------------------------------------------------------*/
		public bool HitTest_ItemList(Point pos) {
			if ((base.window_mode == mode.small) || (View != VIEW_CITY)) return false;   // 최소화중
			if (m_hittest_list.HitTest_Index(pos) == (int)item_index.item_list) {
				return true;
			}
			return false;
		}
	}
}
