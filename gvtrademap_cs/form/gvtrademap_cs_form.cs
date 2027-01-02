/*-------------------------------------------------------------------------

 main form

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 define
---------------------------------------------------------------------------*/
// CPU 사용 상태를 표시한다
//#define	DEBUG_DRAW_CPU_BAR
// 나침반 분석 디버그
//#define	DEBUG_COMPASS
// 공유 항로 디버그
//#define	DEBUG_SHARE_ROUTES
// 진행 방향선 디버그
//#define	DEBUG_ANGLE_LINE
// 디버그 문자열 표시
//#define	DEBUG_DRAW_DEBUG_STRING

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

using directx;
using gvo_base;
using Utility;
using win32;

using net_base;
using gvo_net_base;
using Utility.KeyAssign;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public partial class gvtrademap_cs_form : Form {
		// 타이머 간격
		private const int CHAT_LOG_TIMER_INTERVAL = 5100;	   // 5.1초간격
		private const int SHARE_TIMER_INTERVAL = 60 * 1000; // 1분간격

		// 툴팁 표시까지의 시간
		//		private const int			TOOLTIP_INITIAL			= 7;		// 1/60 단위
		private const int TOOLTIP_INITIAL = 15;	 // 1/60 단위

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		// 현재 경로
		private string m_current_path;

		// 위치정보
		private Point m_old_mouse_pos;  // 지난번 마우스 위치
		private Point m_mouse_move;	 // 마우스 이동량
		private myship_info m_myship_info;	  // 본인 배의 정보

		private Point m_select_pos;	 // 마커를 놓은 위치

		// 현재 지도 정보
		private MapIndex m_map_index;	   // 지도번호
		private bool m_use_mixed_map;   // 항로도 즐겨찾기와 합성한 지도를 사용한다

		private bool m_pause;		   // 최소화 중에는 true

		// 	
		private gvt_lib m_lib;			  // 자주 쓰는 기능을 모아 놓은 것
		private GvoDatabase m_db;			   // 정보관리

		// 윈도우관리
		// 그리기 관계
		private d3d_windows m_windows;		  // 윈도우관리
		private item_window m_item_window;	  // 왼쪽 윈도우
		private setting_window m_setting_window;	// 설정 버튼 윈도우
		private spot m_spot;				// 장소표시
		private info_windows m_info_windows;		// 정보표시윈도우관리

		// 검색 대화상자
		private discord_share m_discord;			// 디스코드 채널로 정보 나누기
		private wreck_map m_wreck_map;		// 침몰선 조각지도의 자리
		public wreck_map WreckMap { get { return m_wreck_map; } }
		/*-------------------------------------------------------------------------
		 캐릭터 둘(1P 주, 2P 부). 추천 항로, 항해 계획, 있는 곳, 읽은 자리를 따로 둔다(사용자 요청 2026-12-31)
		   m_cur: 지금 다루는 캐릭터. 평소에는 항해 화면에서 고른 쪽이고, 읽기·갱신·그리기를 하는 동안만 바꾼다(with_ship)
		   m_rec: 항로를 기록하는 캐릭터. 1P 의 게임 창이 있으면 1P, 2P 만 켜져 있으면 2P
		---------------------------------------------------------------------------*/
		private ship_state[] m_ships;
		private ship_state m_cur, m_rec;
		private int m_selected_ship;
		private gvo_clients m_clients;
		private const int ROUTE_COLOR_2P = 0x2F8FE0;		// 2P 의 항로와 배: 파랑
		private gvo_screen_reader m_screen_reader { get { return (m_cur.client != null) ? m_cur.client.reader : null; } }	// 게임 화면의 글자 읽기(도시, 동맹국)
		private route_planner m_route_planner { get { return m_cur.planner; } }		// 추천 항로
		private voyage_plan m_voyage { get { return m_cur.voyage; } }					// 항해 계획(출발지, 중계지, 목적지)
		private string m_game_city { get { return m_cur.city; } set { m_cur.city = value; } }		// 게임 화면에서 읽은 지금 있는 도시
		private string m_where_sea { get { return m_cur.sea; } set { m_cur.sea = value; } }		// 있는 해역
		public ship_state[] Ships { get { return m_ships; } }
		public ship_state SelectedShip { get { return m_ships[m_selected_ship]; } }
		public ship_state RecordedShip { get { return m_rec; } }
		// 배가 둘이면 어느 쪽인지 적는다
		// 두 캐릭터가 함께 하는 중인가: 남은 항해 계획이 완전히 같다. 이때만 하나로 보인다(사용자 결정 2027-01-01)
		public bool IsSamePlan { get { return IsTwoShips && m_ships[0].voyage.IsSameAs(m_ships[1].voyage); } }
		public string LandPlace { get { return m_cur.LandPlace; } }		// 보고 있는 캐릭터가 있는 도시나 필드. 바다면 ""
		public bool IsTwoShips { get { return (m_ships != null) && ((m_ships[1].client != null) || (m_rec == m_ships[1])); } }
		// 누구의 끝낸 기록을 볼지 고른다(명단의 번호)
		public void SelectDone(int id) {
			if ((m_db.GameInfo.DoneChar == id) && !m_db.GameInfo.IsDoneMany) return;
			m_db.GameInfo.DoneChar = id;
			refresh_done();
		}
		private void select_done_many(List<int> ids, bool is_all) {
			m_db.GameInfo.SetDoneChars(ids, is_all);
			refresh_done();
		}
		private void refresh_done() {
			UpdateGameInfoDone();
			if (m_item_window != null) m_item_window.RefreshList();
			m_lib.device.SetMustDrawFlag();
		}
		// 2P 를 쓴 적이 있는가(누구의 것인지 화면에 나누어 보인다)
		public bool HasSecondChar { get { return IsTwoShips || (m_db.Chars.Named > 1) || !m_ships[1].voyage.IsEmpty || (m_selected_ship != 0); } }
		public void SelectShip(int slot) {
			m_selected_ship = slot;
			m_cur = m_ships[slot];
			SelectDone(m_ships[slot].Profile.id);		// 끝낸 기록도 고른 캐릭터의 것을 보인다
			m_lib.device.SetMustDrawFlag();
		}
		// 짧은 이름. 지금 자리에 있으면 1P·2P, 아니면 이름(길면 자른다)
		public string CharLabel(int id) {
			foreach (ship_state s in m_ships) if ((s.Profile.id == id) && ((s.client != null) || (s == SelectedShip) || (s == m_rec))) return s.Label;
			char_profile p = m_db.Chars.Get(id);
			if (p == null) return "";
			return (p.DisplayName.Length > 6) ? p.DisplayName.Substring(0, 5) + "…" : p.DisplayName;
		}
		// 누구의 끝낸 기록을 보는가: "1P", "1P and 2P", "1P or 2P"
		public string DoneShortLabel() {
			List<string> names = new List<string>();
			foreach (char_profile p in m_db.Chars.List) if (m_db.GameInfo.IsDoneChar(p.id)) names.Add(CharLabel(p.id));
			names.Sort(String.CompareOrdinal);
			return String.Join(m_db.GameInfo.IsDoneAll ? " and " : " or ", names.ToArray());
		}
		// 게임이 켜져 있는 캐릭터(1P·2P). 하나도 없으면 고른 쪽
		public List<char_profile> ActiveChars() {
			List<char_profile> res = new List<char_profile>();
			foreach (ship_state s in m_ships) if ((s.client != null) && (s.Profile.name != "") && !res.Contains(s.Profile)) res.Add(s.Profile);
			if ((res.Count == 0) && (SelectedShip.Profile.name != "")) res.Add(SelectedShip.Profile);
			return res;
		}
		private bool is_active_ship(ship_state s) { return (s == m_rec) || (s.client != null) || (s == SelectedShip); }
		private void with_ship(ship_state s, Action proc) {
			ship_state old = m_cur;
			m_cur = s;
			try {
				proc();
			} finally {
				m_cur = old;
			}
		}
		private ToolStripMenuItem m_voyage_start_menu, m_voyage_via_menu, m_voyage_goal_menu, m_voyage_clear_menu;
		private find_form2 m_find_form;	 // 검색 대화상자
		private field_map_form m_field_map_form;	// 필드·던전 지도 보기(처음 열 때 만든다)
		private RequestCtrl m_req_show_find_form;
		// 항로도 목록 대화상자
		private sea_routes_form2 m_sea_routes_form;
		private game_info_form m_game_info_form;
		private RequestCtrl m_req_sea_routes_form;

		// 마우스훅
		private globalmouse_hook m_mouse_hook;	  // 마우스훅

		// 툴팁
		private ToolTip m_tooltip;		  // 툴팁
		private int m_tooltip_interval; // 툴팁 표시까지의 카운터
		private bool m_show_tooltip;		// 툴팁 표시 중일 때 true
		private Point m_tooltip_old_mouse_pos;

		// 스레드
		private ManualResetEvent m_exit_thread_event;   // 스레드 종료 이벤트 관리
		private Thread m_load_map_t;		// 지도읽기스레드
		private Thread m_load_info_t;	   // 정보읽기스레드
		private Thread m_share_t;		   // 항로공유스레드
		private Thread m_chat_log_t;		// 채팅 분석 스레드
		private Thread m_update_check_t;	// 업데이트 확인 스레드
		private string[] m_update_notice;	// 새 버전이 있을 때 업데이트 내용, 없으면 null
		private readonly object m_update_notice_sync = new object();

		// ***
		private LoadInfosStatus _LoadInfosStatus;

		// 타이머
		private System.Windows.Forms.Timer m_share_timer;	   // 항로 공유 타이머

#if DEBUG_DRAW_CPU_BAR
		// for debug
		private qpctimer			m_qpct;				// 퍼포먼스 측정용
		private cpubar				m_cpubar;
#endif
		//
		private Point m_memo_icon_pos;  // 메모아이콘추가용좌표
		private map_mark.data m_memo_icon_data;

#if DEBUG_ANGLE_LINE
		private float m_debug_angle = 0;
		private int m_debug_angle_i = 0;
#endif
		private string m_device_info_string;

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		private bool is_load_map {
			get {
				if (m_load_map_t == null) return false;
				else return m_load_map_t.IsAlive;
			}
		}
		private bool is_load_info {
			get {
				if (m_load_info_t == null) return false;
				else return m_load_info_t.IsAlive;
			}
		}
		private bool is_load {
			get {
				if (is_load_map) return true;
				if (is_load_info) return true;
				return false;
			}
		}
		private bool is_chat_log_t {
			get {
				if (m_chat_log_t == null) return false;
				else return m_chat_log_t.IsAlive;
			}
		}
		// 항로 공유 스레드가 동작 중인지 여부를 얻는다
		private bool is_share {
			get {
				if (m_share_t == null) return false;
				else return m_share_t.IsAlive;
			}
		}
		// 스레드가 동작 중인지 여부를 얻는다
		private bool is_run_thread {
			get {
				if (is_load) return true;
				if (is_share) return true;
				if (is_chat_log_t) return true;
				return false;
			}
		}
		private Rectangle main_window_crect { get { return this.ClientRectangle; } }

		private bool is_show_menu_strip {
			get {
				if (contextMenuStrip1.Visible) return true;
				if (contextMenuStrip2.Visible) return true;
				if (contextMenuStrip3.Visible) return true;
				return false;
			}
		}
		public string device_info_string { get { return m_device_info_string; } }

		/*-------------------------------------------------------------------------
		 다음 갱신에서 반드시 그리게 한다 (프레임 시간 측정용)
		 로딩 중이거나 최소화 중이면 false 를 반환한다
		---------------------------------------------------------------------------*/
		public bool request_draw_for_perf() {
			if (is_load || m_pause) return false;
			m_lib.device.SetMustDrawFlag();
			return true;
		}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public gvtrademap_cs_form() {
			InitializeComponent();
			Useful.SetDoubleBuffered(this);		// 목록이 깜박이지 않게
			openpathlogToolStripMenuItem.Visible = false;		// 한국판 게임은 채팅 로그 폴더가 없다(사용자 요청 2026-12-25)
			init_manual_menu();

			// 타이틀
			this.Text = def.WINDOW_TITLE;
#if DEBUG_SHARE_ROUTES
			this.Text	+= " 항로 공유 디버그";
#endif
			Useful.SetFontMeiryo(this, def.MEIRYO_POINT);
		}

		/*-------------------------------------------------------------------------
		 초기화
		---------------------------------------------------------------------------*/
		public bool Initialize() {
			// 애플리케이션이 저장된 경로
			m_current_path = Path.GetDirectoryName(Application.ExecutablePath);
			// 현재 디렉터리를 설정한다
			System.Environment.CurrentDirectory = m_current_path;

			// 필요한 경로 작성
			file_ctrl.CreatePath(def.MAP_PATH);
			file_ctrl.CreatePath(def.SEAROUTE_PATH);
			file_ctrl.CreatePath(def.SS_PATH);
			file_ctrl.CreatePath(def.MEMO_PATH);

			// 마우스 드래그용
			m_old_mouse_pos = new Point(0, 0);
			m_mouse_move = new Point(0, 0);

			// 정보
			m_select_pos = new Point(0, 0);

			// 메모아이콘설정용	
			m_memo_icon_pos = new Point(0, 0);
			m_memo_icon_data = null;

			// 스레드종료관리
			m_exit_thread_event = new ManualResetEvent(false);

			// 그리기 관계
			m_lib = new gvt_lib(this, Path.Combine(m_current_path, def.INI_FNAME));
			// 그리기 장치를 만들지 못하면 안내는 이미 나왔으므로 그대로 끝낸다
			if (!m_lib.device.is_created) return false;
			// 디바이스 정보를 얻어 둔다
			// 예기치 못한 오류 표시 시용
			m_device_info_string = m_lib.device.deviec_info_string_short;

			// Cmd 델리게이트
			m_lib.KeyAssignManager.OnProcessCmdKey += new OnProcessCmdKey(process_cnd_key);
			m_lib.KeyAssignManager.OnUpdateAssignList += new EventHandler(update_menu_shortcut);
			// 메뉴의 태그를 설정한다
			init_menu_tag();

			// ini 읽기
			m_lib.IniManager.Load();

			// 단축키 표시를 메뉴에 반영시킨다
			update_menu_shortcut(null, EventArgs.Empty);

			// GvoDatabase
			m_db = new GvoDatabase(m_lib);
			m_db.GameInfo.QuestDoneChanged = quest_done_changed;

			// 본인 배의 정보
			m_myship_info = new myship_info(m_lib, m_db);

			// ***
			_LoadInfosStatus = new LoadInfosStatus();

			// 장소표시
			m_spot = new spot(m_lib, m_db.World);
			// 윈도우관리
			m_windows = new d3d_windows(m_lib.device);
			m_item_window = new item_window(m_lib, m_db, m_spot, textBox1, listView1, this);
			Useful.NoFollowDpi(listView1);		// 배율이 바뀌면 도시 창이 칸을 다시 만든다
			m_setting_window = new setting_window(m_lib, m_db, this, m_myship_info);
			// 아이템 윈도우를 먼저 등록한다
			m_windows.Add(m_setting_window);
			m_windows.Add(m_item_window);
			// 서브윈도우
			m_info_windows = new info_windows(m_lib, m_db, m_myship_info);
			m_price_bubbles = new price_bubbles(m_lib, m_db);
			m_watch_prices = new watch_prices(m_lib, m_db, def.WATCH_ITEMS_FULLFNAME);
			m_wreck_map = new wreck_map(m_lib);
			m_ships = new ship_state[] { new ship_state(0, m_lib, m_db, -1), new ship_state(1, m_lib, m_db, ROUTE_COLOR_2P) };
			m_cur = m_rec = m_ships[0];
			m_clients = new gvo_clients(create_reader);
			m_clients.Pinned = m_lib.setting.first_client;
			if (m_db.World.DrawNames != null) {
				m_db.World.DrawNames.LabelSize = m_watch_prices.GetLabelSize;
				m_watch_prices.Changed = delegate { if (m_db.World.DrawNames != null) m_db.World.DrawNames.Invalidate(); };
			}
			// 항해·세계 화면은 도시 창 위에 놓이므로 마우스를 먼저 받게 앞에 넣는다
			m_windows.window_list.Insert(0, m_board = new board_window(m_lib, m_db, this, m_item_window, m_info_windows, m_myship_info, m_watch_prices));
			m_windows.Add(new zoom_window(m_lib, this, m_info_windows, m_spot));

			// 마우스훅
			// 사용할 때만 훅한다
			m_mouse_hook = null;

			// 툴팁
			m_tooltip = new ToolTip();
			m_tooltip.SetToolTip(listView1, "더미");
			m_tooltip.AutoPopDelay = 30 * 1000;	 // 30초표시
			m_tooltip.BackColor = Color.LightYellow;
			m_show_tooltip = false;
			m_tooltip_old_mouse_pos = new Point(0, 0);

			// 설정 정보 초기화
			// 윈도우 위치 등을 반영
			init_setting();

			// 검색 대화상자
			m_find_form = new find_form2(m_lib, m_db, m_spot, m_item_window);
			m_find_form.Location = m_lib.setting.find_window_location;
			m_find_form.Size = m_lib.setting.find_window_size;
			Useful.KeepSizeOnDpiFix(m_find_form);
			m_find_offset = get_dialog_offset(m_lib.setting.find_window_location);
			m_find_form.Move += delegate { if (m_find_form.Visible) m_find_offset = get_dialog_offset(m_find_form.Location); };
			m_req_show_find_form = new RequestCtrl();
			// 검색으로 좌표를 검색하고 있으면 시작 시에 그곳이 센터링되어 버린다
			// 그래서 리퀘스트를 비워 읽어 건너뛴다
			m_lib.setting.req_centering_gpos.IsRequest();

			// 항로도 목록 대화상자
			m_sea_routes_form = new sea_routes_form2(m_lib, m_db);
			m_sea_routes_form.Location = m_lib.setting.sea_routes_window_location;
			m_sea_routes_form.Size = m_lib.setting.sea_routes_window_size;
			Useful.KeepSizeOnDpiFix(m_sea_routes_form);
			m_sea_routes_offset = get_dialog_offset(m_lib.setting.sea_routes_window_location);
			m_sea_routes_form.Move += delegate { if (m_sea_routes_form.Visible) m_sea_routes_offset = get_dialog_offset(m_sea_routes_form.Location); };
			m_req_sea_routes_form = new RequestCtrl();

			// 지도읽기
			m_map_index = MapIndex.Max;			 // 처음에는 반드시 읽는다
			m_use_mixed_map = m_lib.setting.use_mixed_map;  // 설정을 로드
			load_map();												 // 읽기스레드시작

			// 타이머
			m_share_timer = new System.Windows.Forms.Timer();
			m_share_timer.Interval = SHARE_TIMER_INTERVAL;
			m_share_timer.Tick += new EventHandler(share_timer_Tick);
			m_share_timer.Start();

			// 디테일정보읽기스레드
			m_load_info_t = new Thread(new ThreadStart(load_info_proc));
			m_load_info_t.Name = "load info";
			m_load_info_t.Start();
			// 로그분석스레드
			m_chat_log_t = new Thread(new ThreadStart(chat_log_proc));
			m_chat_log_t.Name = "analize chat log";
			m_chat_log_t.Start();
			// 업데이트 확인스레드
			// 인터넷 연결 설정이 켜져 있을 때만, 결과는 do_tasks() 에서 표시한다
			// 응답이 늦어도 종료를 막지 않도록 백그라운드 스레드로 하고 종료 대기도 하지 않는다
			if (m_lib.setting.connect_network) {
				m_update_check_t = new Thread(new ThreadStart(update_check_proc));
				m_update_check_t.Name = "update check";
				m_update_check_t.IsBackground = true;
				m_update_check_t.Start();
			}

#if DEBUG_DRAW_CPU_BAR
			// for debug
			m_cpubar					= new cpubar(m_lib.device);
			m_qpct						= new qpctimer();
#endif
			// 일시정지 플래그
			m_pause = false;
			return true;
		}

		/*-------------------------------------------------------------------------
		 설정정보설정
		---------------------------------------------------------------------------*/
		private void init_setting() {
			// 윈도우 위치, 크기 복원
			// 내부에서 OnMove() 가 호출되므로, 조금 께름칙하게 설정한다
			Size size = m_lib.setting.window_size;
			this.Location = m_lib.setting.window_location;
			this.Size = size;

			// 윈도우 테두리 없음
			if (m_lib.setting.is_border_style_none) {
				ExecFunction(KeyFunction.window_change_border_style);
			}

			// 선택한 도시
			m_item_window.SetInfoKeepView(m_db.World.FindInfo(m_lib.setting.select_info));
			m_item_window.EnableItemWindow(false);

			// 위치
			m_lib.loop_image.OffsetPosition = new Vector2(m_lib.setting.map_pos_x, m_lib.setting.map_pos_y);
			// 스케일
			m_lib.loop_image.SetScale(m_lib.setting.map_scale, new Point(0, 0), false);

			// 아이템윈도우상태
			// 최소화와 통상화
			if (!m_lib.setting.is_item_window_normal_size) {
				m_item_window.window_mode = d3d_windows.window.mode.small;
			}
			if (!m_lib.setting.is_setting_window_normal_size) {
				m_setting_window.window_mode = d3d_windows.window.mode.small;
			}
		}

		/*-------------------------------------------------------------------------
		 메뉴의 태그를 설정한다
		 Tag 에 KeyFunction 을 지정해서 자동으로 커맨드가 실행되도록 한다
		---------------------------------------------------------------------------*/
		private void init_menu_tag() {
			m_lib.KeyAssignManager.BindTagForMenuItem(openpathscreenshot2ToolStripMenuItem, KeyFunction.folder_open_00);
			m_lib.KeyAssignManager.BindTagForMenuItem(openpathmailToolStripMenuItem, KeyFunction.folder_open_02);
			m_lib.KeyAssignManager.BindTagForMenuItem(openpathscreenshotToolStripMenuItem, KeyFunction.folder_open_03);
			m_lib.KeyAssignManager.BindTagForMenuItem(opensite_inven_ToolStripMenuItem, KeyFunction.site_open_inven);
			m_lib.KeyAssignManager.BindTagForMenuItem(opensite_joy_ToolStripMenuItem, KeyFunction.site_open_joy);
			m_lib.KeyAssignManager.BindTagForMenuItem(changeBorderStyleToolStripMenuItem, KeyFunction.window_change_border_style);
			m_lib.KeyAssignManager.BindTagForMenuItem(closeFormToolStripMenuItem, KeyFunction.window_close);
			m_lib.KeyAssignManager.BindTagForMenuItem(clear_spotToolStripMenuItem, KeyFunction.cancel_spot);
		}

		/*-------------------------------------------------------------------------
		 키 할당을 메뉴에 반영시킨다
		 KeyAssignManager.OnUpdateAssignList용
		---------------------------------------------------------------------------*/
		private void update_menu_shortcut(object sender, EventArgs e) {
			m_lib.KeyAssignManager.UpdateMenuShortcutKeys(contextMenuStrip1);
			m_lib.KeyAssignManager.UpdateMenuShortcutKeys(contextMenuStrip2);
			m_lib.KeyAssignManager.UpdateMenuShortcutKeys(contextMenuStrip3);
		}

		/*-------------------------------------------------------------------------
		 Closed
		---------------------------------------------------------------------------*/
		private void gvtrademap_cs_form_FormClosed(object sender, FormClosedEventArgs e) {
			// 스레드를 종료시킨다
			finish_all_threads();

			// 마우스 훅을 종료한다
			dispose_mouse_hook();

			if (m_display_menu != null) m_display_menu.Dispose();
			m_display_menu = null;

			store_view();
			// ini 기록
			m_lib.IniManager.Save();

			// GvoDatabase 에서 기록해야 하는 정보의 기록
			// 화면 읽기를 기다리는 데 몇 초 걸릴 수 있으므로 저장이 먼저다(Windows 를 끌 때는 5초쯤 뒤에 강제로 닫힌다)
			m_db.WriteSettings();
			wait_finish_thread(m_share_t);		// 통신이 끝나기를 오래 기다리기도 한다
			foreach (game_hud h in m_huds) if (h != null) h.Dispose();
			foreach (game_hud h in m_dials) if (h != null) h.Dispose();
			foreach (game_hud h in m_spot_huds) if (h != null) h.Dispose();
			foreach (game_hud h in m_skies) if (h != null) h.Dispose();
			m_clients.Dispose();
			if (m_discord != null) m_discord.Dispose();
			m_discord = null;
		}
		// 창의 자리와 화면의 상태를 설정에 옮긴다
		private void store_view() {
			// 메모를 갱신한다
			m_item_window.UpdateMemo();

			// 검색 대화상자의 위치와 크기
			// 메인 창 기준으로 기억한 위치를 화면 좌표로 바꿔 저장한다
			Point origin = (this.WindowState == FormWindowState.Normal) ? this.Location : this.RestoreBounds.Location;
			m_lib.setting.find_window_location = new Point(origin.X + m_find_offset.X, origin.Y + m_find_offset.Y);
			m_lib.setting.find_window_size = m_find_form.Size;
			m_lib.setting.find_window_visible = m_find_form.Visible;

			// 항로도 목록 대화상자의 위치와 크기
			m_lib.setting.sea_routes_window_location = new Point(origin.X + m_sea_routes_offset.X, origin.Y + m_sea_routes_offset.Y);
			m_lib.setting.sea_routes_window_size = m_sea_routes_form.Size;
			m_lib.setting.sea_routes_window_visible = m_sea_routes_form.Visible;

			// 선택한 도시
			if (m_item_window.info != null) m_lib.setting.select_info = m_item_window.info.Name;
			else m_lib.setting.select_info = "";

			// 위치
			m_lib.setting.map_pos_x = m_lib.loop_image.OffsetPosition.X;
			m_lib.setting.map_pos_y = m_lib.loop_image.OffsetPosition.Y;

			// 스케일
			m_lib.setting.map_scale = m_lib.loop_image.ImageScale;

			// 아이템윈도우상태
			m_lib.setting.is_item_window_normal_size = m_item_window.window_mode == d3d_windows.window.mode.normal;
			m_lib.setting.is_setting_window_normal_size = m_setting_window.window_mode == d3d_windows.window.mode.normal;

			// 지금 지도의 표시 상태를 적어 둔다(표시 메뉴에서 바꾼 것도 다음에 그대로 나오게)
			if ((m_view_map >= MapIndex.Map1) && (m_db != null) && (m_db.GameInfo != null)) {
				m_lib.setting.SetMapView(m_view_map, map_view.Capture(m_lib.setting, m_db.GameInfo, map_view.HasNames(m_lib.setting.GetMapView(m_view_map))));
			}
		}
		/*-------------------------------------------------------------------------
		 켜 둔 동안에도 저장한다(2027-01-02: 저장 없이 닫혀 20분의 기록이 사라졌다. 게임의 보안 모듈 안에서 튕기기도 한다).
		 3초에 하나씩 돌아가며 써서 모두 도는 데 30초쯤 걸린다
		---------------------------------------------------------------------------*/
		private const int SAVE_STEP = 3000;
		private List<Action> m_save_jobs;
		private int m_save_index;
		private int m_save_tick = Environment.TickCount;
		private void auto_save() {
			if (is_load || smoke_option.is_perf_log || (Environment.TickCount - m_save_tick < SAVE_STEP)) return;
			if (m_save_jobs == null) {
				m_save_jobs = m_db.GetSaveJobs(true);
				m_save_jobs.Add(delegate { store_view(); m_lib.IniManager.SaveChanged(); });
				m_lib.IniManager.SaveChanged();
			}
			try {
				m_save_jobs[m_save_index]();
			} catch (Exception ex) {
				Console.WriteLine(ex.ToString());		// 다음 차례에 다시 쓴다
			}
			m_save_index = (m_save_index + 1) % m_save_jobs.Count;
			m_save_tick = Environment.TickCount;
		}

		/*-------------------------------------------------------------------------
		 스레드 종료 시그널을 설정하고, 스레드 종료를 기다린다
		---------------------------------------------------------------------------*/
		private void finish_all_threads() {
			// 스레드 종료 이벤트를 설정한다
			if (m_exit_thread_event != null) {
				m_exit_thread_event.Set();
			}

			wait_finish_thread(m_load_map_t);
			wait_finish_thread(m_load_info_t);
			wait_finish_thread(m_chat_log_t);
		}

		/*-------------------------------------------------------------------------
		 스레드 종료를 기다린다
		---------------------------------------------------------------------------*/
		private void wait_finish_thread(Thread t) {
			if (t == null) return;
			if (!t.IsAlive) return;	 // 동작하지 않는다
			t.Join();				   // 종료대기
		}

		/*-------------------------------------------------------------------------
		 OnPaint
		---------------------------------------------------------------------------*/
		private void m_main_window_Paint(object sender, PaintEventArgs e) {
			// 메인 윈도우 갱신
			// 대화상자 그리기 시에 대비해 준비해 둔다
			// 배경을 그리는 함수를 알 수 없어서, 한 번 배경색으로 전체를 칠한다
			m_lib.device.SetMustDrawFlag();
			update_main_window();
		}

		/*-------------------------------------------------------------------------
		 배경 지우기
		 클라이언트 전체를 직접 그리므로 지우지 않는다. 지우면 다시 그릴 때마다 깜빡인다
		---------------------------------------------------------------------------*/
		// 모니터마다 화면 배율이 다를 때: 창이 놓인 모니터의 배율로 그린다(사용자 요청 2026-12-27)
		protected override void OnHandleCreated(EventArgs e) {
			base.OnHandleCreated(e);
			Useful.KeepSizeOnDpiFix(this);
			Useful.SetDpiRatio(Useful.GetWindowDpiRatio(this.Handle));
		}
		protected override void OnDpiChanged(DpiChangedEventArgs e) {
			base.OnDpiChanged(e);
			Useful.SetDpiRatio(e.DeviceDpiNew / 96f);
		}
		protected override void OnPaintBackground(PaintEventArgs e) {
			if ((m_lib != null) && (m_lib.device != null) && m_lib.device.is_created) return;
			base.OnPaintBackground(e);
		}

		/*-------------------------------------------------------------------------
		 지도읽기
		---------------------------------------------------------------------------*/
		private void load_map() {
			if (is_load) return;		// 무언가 로딩 중
			// 매 프레임 불리므로 바뀌었을 때만 파일을 확인한다
			if ((m_map_index == m_lib.setting.map)
			   && (m_use_mixed_map == m_lib.setting.use_mixed_map)) return;	 // 변경없음
			// 지도 파일이 없는 번호(추가 지도를 지운 경우, ini 가 깨진 경우 등)는 지도1로 되돌린다
			if (!def.IsMapExists(m_lib.setting.map)) {
				m_lib.setting.map = MapIndex.Map1;
				if ((m_map_index == m_lib.setting.map)
				   && (m_use_mixed_map == m_lib.setting.use_mixed_map)) return;
			}

			m_load_map_t = new Thread(new ThreadStart(load_map_proc));
			m_load_map_t.Name = "load map";
			m_load_map_t.Start();
		}

		/*-------------------------------------------------------------------------
		 좌표변환
		 주로 도시 추가 시용
		 측량 좌표를 지도 좌표로 변환해서 디버그 출력한다
		---------------------------------------------------------------------------*/
		private void debug_transform_pos(int x, int y) {
			Point pos = transform.game_pos2_map_pos(new Point(x, y), m_lib.loop_image);
			Debug.WriteLine(String.Format("{0},{1}", pos.X, pos.Y));
		}

		/*-------------------------------------------------------------------------
		 메인 윈도우 갱신
		---------------------------------------------------------------------------*/
		public void update_main_window() {
			if (!m_lib.device.is_created) return;

			// 최소화되었거나 보이지 않으면 그리지 않는다. 크기가 바뀔 때만 보면, 창이 뜨기 전에 크기가 바뀐 경우
			// (배율이 다른 모니터에서 시작할 때) 보이게 된 뒤에도 멈춘 채로 남는다
			m_pause = ((this.WindowState == FormWindowState.Minimized) || !this.Visible);

			// 맨 앞 표시
			if (this.TopMost != m_lib.setting.window_top_most) {
				this.TopMost = m_lib.setting.window_top_most;
			}

			// 지도 변경 확인
			load_map();

			if (is_load) {
				// 무언가 로딩 중

				// 최소화 중에는 그리지 않음
				if (m_pause) return;

				update_main_window_load();
			} else {
				// 통상 시

				// 태스크 실행
				do_tasks();

				// 최소화 중에는 그리지 않음
				if (m_pause) return;

				// 그리기
				if (m_lib.device.IsNeedDraw()) {
					do_draw();
				}
			}
		}

		/*-------------------------------------------------------------------------
		 정례 처리
		---------------------------------------------------------------------------*/
		/*-------------------------------------------------------------------------
		 게임 화면에서 읽은 것을 반영한다
		 도시 안에 들어가면 그 도시의 동맹국을 읽은 값으로 바꾼다(설정을 켰을 때)
		---------------------------------------------------------------------------*/
		private string[] m_known_chars;
		private gvo_screen_reader create_reader() {
			List<string> names = new List<string>();
			foreach (GvoWorldInfo.Info i in m_db.World.World) {
				if (i.CityInfo != null) names.Add(i.Name);
			}
			gvo_screen_reader reader = new gvo_screen_reader(m_lib, names.ToArray(), def.SEAROUTE_PATH + "flags");
			// 구입·매각 창의 품목 이름을 그림으로 맞출 때 쓰는 교역품 이름
			List<string> trade = new List<string>();
			foreach (ItemDatabaseCustom.Data d in m_db.ItemDatabase) {
				if ((d.TypeGroup == ItemDatabase.TypeGroup.Trade) && !trade.Contains(d.Name)) trade.Add(d.Name);
			}
			gvo_screen_reader.SetItemNames(trade.ToArray());
			List<string> all = new List<string>();
			foreach (ItemDatabaseCustom.Data d in m_db.ItemDatabase) all.Add(d.Name);
			reader.AllItemNames = all.ToArray();
			if (m_known_chars == null) m_known_chars = gvo_clients.GetKnownNames().ToArray();
			List<string> chars = new List<string>(m_known_chars);
			foreach (char_profile p in m_db.Chars.List) if ((p.name != "") && !chars.Contains(p.name)) chars.Add(p.name);
			reader.KnownNames = chars.ToArray();
			return reader;
		}
		/*-------------------------------------------------------------------------
		 켜져 있는 게임 창을 1P·2P 에 붙인다. 항로를 기록할 창도 여기서 정한다
		---------------------------------------------------------------------------*/
		private void update_clients() {
			GlobalSettings s = m_lib.setting;
			if (s.is_server_mode) return;
			m_clients.Update(s.read_game_screen);
			bool is_moved = false;
			read_login();
			foreach (ship_state ship in m_ships) ship.client = m_clients.List.Find(delegate(gvo_client x) { return x.slot == ship.slot; });
			foreach (ship_state ship in m_ships) {
				gvo_client c = ship.client;
				if (c == null) { ship.is_held = false; ship.last_hwnd = IntPtr.Zero; m_db.Chars.IsRead[ship.slot] = false; continue; }
				ship_state other = m_ships[1 - ship.slot];
				if (ship.last_hwnd != c.hwnd) {
					// 창이 바뀌었다. 같은 이름이라도 그 사이에 자리의 캐릭터가 바뀌었을 수 있으므로 다시 맞춘다
					ship.last_hwnd = c.hwnd;
					if (ship.read_name != "") ship.last_name = ship.read_name;
					ship.read_name = "";
					ship.read_country = GvoWorldInfo.Country.Unknown;
				}
				m_db.Chars.IsRead[ship.slot] = ship.read_name != "";
				// 누구인지 읽기 전에는 카운터를 세지 않는다. 30초가 지나도 읽지 못하면 마지막에 이 자리에 있던 캐릭터로 본다
				ship.is_held = s.read_game_screen && (ship.is_full || ship.is_refused || ((c.name == "") && ((DateTime.Now - c.found).TotalSeconds < 30)));
				bool is_same = (other.client != null) && (other.client.name == c.name);
				if ((c.name == "") || ((ship.read_name == c.name) && (!ship.is_refused || is_same))) continue;
				if (ship.is_full && (DateTime.Now < ship.retry_time)) continue;
				if (ship.read_name != "") ship.last_name = ship.read_name;
				bool is_forget = (ship.last_name != "") && (ship.last_name != c.name);		// 같은 자리에 다른 캐릭터로 들어왔다
				ship.read_name = c.name;
				ship.read_country = GvoWorldInfo.Country.Unknown;
				char_profile added;
				char_profile old = ship.Profile;
				bool is_set = m_db.Chars.SetSlot(ship.slot, c.name, is_same, out added);
				ship.is_full = m_db.Chars.Find(c.name) == null;
				if (ship.is_full) {
					ship.read_name = "";
					ship.is_held = true;
					ship.retry_time = DateTime.Now.AddSeconds(30);
					add_toast(c.name + ": 캐릭터 명단이 차서 넣지 못함 (메뉴 > 캐릭터에서 지우세요)", TOAST_ALWAYS);
					continue;
				}
				ship.is_refused = is_same && (ship.name != c.name);
				if (is_set) {
					reload_char(ship);
					if (other.Profile == old) reload_char(other);		// 두 자리를 맞바꾸었다
				}
				if (added != null) {
					GvoWorldInfo.Server mail = gvo_clients.FindServer(c.name);
					if (mail != GvoWorldInfo.Server.Unknown) added.home = added.server = mail;
					add_toast("새 캐릭터: " + c.name, TOAST_ALWAYS);
					UpdateGameInfoDone();
				}
				if (!ship.is_refused) {		// 이름이 같아 자리를 못 바꿨으면 이 자리의 명단은 다른 사람이다
					if (c.world != GvoWorldInfo.Server.Unknown) ship.Profile.server = c.world;		// 로그인할 때 고른 월드
					ship.Profile.seen = DateTime.Now;
				}
				if (added != null) m_db.SaveChars(); else m_db.Chars.Save();
				if (is_forget) {
					ship.ForgetPlace();
					m_db.SeaRoute.BreakVoyage(ship.slot);
					if (ship == m_rec) is_moved = true;
				}
				if (c.reader != null) c.reader.Resend();
			}
			ship_state rec = (m_ships[0].client != null) ? m_ships[0] : (m_ships[1].client != null) ? m_ships[1] : m_rec;
			if (rec != m_rec) {
				m_rec = rec;
				is_moved = true;
				SelectShip(rec.slot);
			}
			if (is_moved) {
				m_myship_info.Forget(m_rec.pos, m_rec.angle);
				// 속도는 앞 배의 것과 이어지지 않는다
				m_db.SpeedCalculator.Reset();
			}
			m_myship_info.Slot = m_rec.slot;
			m_myship_info.Who = (m_db.Chars.Named > 1) ? m_rec.name : "";
			update_borrow();
			m_db.Capture.Window = m_is_borrow ? m_ships[1 - m_rec.slot].client.hwnd : (m_rec.client != null) ? m_rec.client.hwnd : IntPtr.Zero;
			if (is_moved) m_lib.device.SetMustDrawFlag();
			check_chars();
			check_cross();
			m_myship_info.IsHeld = m_rec.is_held || m_is_borrow;		// 빌린 화면의 일수로 이 캐릭터의 이자·조선을 세지 않는다
			apply_char_profile();
			if (m_db.GameInfo.SelectDone == null) {
				m_db.GameInfo.SelectDone = SelectDone;
				m_db.GameInfo.SelectDoneMany = select_done_many;
				m_db.GameInfo.ActiveChars = ActiveChars;
				m_db.GameInfo.CharLabel = CharLabel;
			}
		}
		/*-------------------------------------------------------------------------
		 게임 화면의 국기가 명단의 국가와 다르면 묻는다(사용자 결정 2026-12-31).
		 이름은 명단에 저절로 넣고, 서버는 로그인할 때의 목록에서 저절로 맞춘다
		---------------------------------------------------------------------------*/
		private board_window m_board;
		private char_ask_form m_char_ask;
		private Dictionary<string, bool> m_char_keep = new Dictionary<string, bool>();		// "그대로"라고 답한 것(이번 실행 동안)
		// 크로스 서버인지를 머리 위 국기의 별로 가린다. 로그인 화면이나 "서버 정보" 창을 보지 못했을 때 쓴다
		private char_ask_form m_cross_ask;
		private void check_cross() {
			if ((m_cross_ask != null) && m_cross_ask.IsDisposed) m_cross_ask = null;
			foreach (ship_state ship in m_ships) {
				if ((ship.client == null) || (ship.client.reader == null) || (ship.read_name == "") || (ship.read_name != ship.name)) continue;
				char_profile p = ship.Profile;
				int cross = ship.client.reader.Cross;
				if ((cross < 0) || (p.home == GvoWorldInfo.Server.Unknown) || ((cross == 1) == p.IsCross)) continue;
				if (cross == 0) { set_server(p, p.home); continue; }
				if ((ship.client.world != GvoWorldInfo.Server.Unknown) && (ship.client.world != p.home)) { set_server(p, ship.client.world); continue; }
				string key = "cross/" + p.name;
				if ((m_cross_ask != null) || m_char_keep.ContainsKey(key) || !this.Visible) continue;
				List<GvoWorldInfo.Server> others = new List<GvoWorldInfo.Server>(new GvoWorldInfo.Server[] { GvoWorldInfo.Server.Helene, GvoWorldInfo.Server.Polaris, GvoWorldInfo.Server.Eirene });
				others.Remove(p.home);
				m_char_keep[key] = true;		// 한 번만 묻는다. 정보 창의 우클릭으로도 고친다
				m_cross_ask = new char_ask_form(key, p.name + " 는 크로스 서버로 접속했습니다(원래 " + GvoWorldInfo.GetServerString(p.home) + ").\n지금 서버는 어디입니까?",
					GvoWorldInfo.GetServerString(others[0]), GvoWorldInfo.GetServerString(others[1]), delegate(bool is_first) { set_server(p, is_first ? others[0] : others[1]); });
				m_cross_ask.ShowOver(this);
			}
		}
		private void set_server(char_profile p, GvoWorldInfo.Server server) {
			p.server = server;
			m_db.Chars.Save();
			apply_char_profile();
			add_toast(p.name + ": " + GvoWorldInfo.GetServerString(server) + (p.IsCross ? " (원래 " + GvoWorldInfo.GetServerString(p.home) + ")" : ""), TOAST_ALWAYS);
			m_lib.device.SetMustDrawFlag();
		}
		private void check_chars() {
			ship_state ship = Array.Find(m_ships, delegate(ship_state x) {
				return (x.client != null) && (x.read_name != "") && (x.read_name == x.name) && (x.read_country != GvoWorldInfo.Country.Unknown)
					&& (x.read_country != x.Profile.country) && !m_char_keep.ContainsKey(x.name + "/" + x.read_country.ToString());
			});
			// 새로 넣은 캐릭터는 읽은 그대로 적는다
			if ((ship != null) && (ship.Profile.country == GvoWorldInfo.Country.Unknown)) { ship.Profile.country = ship.read_country; m_db.Chars.Save(); return; }
			string key = (ship == null) ? "" : ship.name + "/" + ship.read_country.ToString();
			if ((m_char_ask != null) && (m_char_ask.IsDisposed || (m_char_ask.Key != key))) {
				if (!m_char_ask.IsDisposed) m_char_ask.Dispose();
				m_char_ask = null;
			}
			if ((ship == null) || (m_char_ask != null) || !this.Visible) return;
			char_profile p = ship.Profile;
			GvoWorldInfo.Country country = ship.read_country;
			string now = GvoWorldInfo.GetCountryString(country);
			m_char_ask = new char_ask_form(key, p.name + " 의 국가가 게임에서는 " + now + ", 캐릭터 명단에서는 " + GvoWorldInfo.GetCountryString(p.country) + " 입니다.\n" + now + " 로 바꿀까요?", "바꾸기", delegate(bool is_yes) {
				if (is_yes) { p.country = country; m_db.Chars.Save(); apply_char_profile(); } else m_char_keep[key] = true;
				m_lib.device.SetMustDrawFlag();
			});
			m_char_ask.ShowOver(this);
		}
		// 로그인할 때의 월드·캐릭터 목록: 보이는 캐릭터를 명단에 넣고 원래 서버·지금 서버·국가를 맞춘다
		private void read_login() {
			// 게임의 "서버 정보" 창: 지금 월드와 출신 월드, 고른 월드의 월드 클락
			foreach (ship_state ship in m_ships) {
				gvo_world_reader.info w = ((ship.client == null) || (ship.client.reader == null)) ? null : ship.client.reader.TakeWorld();
				if (w == null) continue;
				if ((w.current != GvoWorldInfo.Server.Unknown) && (ship.read_name != "") && !ship.is_refused) {
					char_profile p = ship.Profile;
					GvoWorldInfo.Server home = (w.home != GvoWorldInfo.Server.Unknown) ? w.home : p.home;
					if ((p.server != w.current) || (p.home != home)) {
						p.server = w.current;
						p.home = home;
						m_db.Chars.Save();
						add_toast(p.name + ": " + GvoWorldInfo.GetServerString(p.server) + (p.IsCross ? " (원래 " + GvoWorldInfo.GetServerString(p.home) + ")" : ""), TOAST_ALWAYS);
					}
				}
				if ((w.selected != GvoWorldInfo.Server.Unknown) && (w.century > 0) && m_board.SetEra(w.selected, w.century, w.period, w.next))
					add_toast("월드 클락: " + GvoWorldInfo.GetServerString(w.selected) + " " + w.century.ToString() + "세기 " + w.period.ToString() + "기" + ((w.next != DateTime.MinValue) ? " · " + w.next.ToString("M/d HH:mm") + " 까지" : ""), TOAST_ALWAYS);
			}
			foreach (gvo_client c in m_clients.List) {
				gvo_screen_reader.login_info fresh = (c.reader == null) ? null : c.reader.TakeLogin();
				gvo_screen_reader.login_info info = fresh ?? c.login_wait;
				if (info == null) continue;
				// 이름을 모른 채 쌓인 기록은 처음 접속하는 캐릭터의 것이 된다(SetSlot). 그 전에 목록으로 새로 넣으면 이어지지 않는다
				bool is_wait = (m_db.Chars[0].name == "") || ((c.slot >= 0) && (c.slot < 2) && (m_db.Chars[c.slot].name == ""));
				if ((fresh == null) && is_wait) continue;
				c.login_wait = null;
				// 로그인 화면이다. 앞서 있던 자리로 안내를 내지 않는다
				ship_state here = Array.Find(m_ships, delegate(ship_state x) { return x.client == c; });
				if ((here != null) && (fresh != null)) {
					here.city = here.sea = here.guide = "";
					here.follow = null;
				}
				bool is_known = info.world != GvoWorldInfo.Server.Unknown;
				if (is_known) c.world = info.world;
				List<string> added = new List<string>();
				foreach (gvo_login_reader.row row in info.rows) {
					char_profile p = m_db.Chars.Find(row.name);
					if (p == null) {
						if (is_wait) { c.login_wait = info; continue; }		// 이름을 읽은 뒤에 넣는다
						if (m_db.Chars.List.Count >= char_list.MAX) continue;		// 목록에 보이기만 한 캐릭터 때문에 있던 것을 지우지는 않는다
						p = m_db.Chars.List.Find(delegate(char_profile x) { return (x.name == "") && (m_db.Chars.SlotOf(x) < 0); }) ?? m_db.Chars.Add(row.name);
						p.name = row.name;
						added.Add(row.name);
					}
					p.country = row.country;
					if (row.home != GvoWorldInfo.Server.Unknown) p.home = row.home;
					else if (is_known) p.home = info.world;
					if (is_known) p.server = info.world;
				}
				if (added.Count > 0) m_db.SaveChars(); else if (info.rows.Count > 0) m_db.Chars.Save();
				if (added.Count > 0) { add_toast("새 캐릭터: " + String.Join(", ", added.ToArray()), TOAST_ALWAYS); UpdateGameInfoDone(); }
			}
		}
		/*-------------------------------------------------------------------------
		 1P 와 2P 를 맞바꾼다(사용자 요청 2027-01-01: 두 번째로 뜬 창을 1P 로).
		 배의 상태를 통째로 바꾸므로 있는 곳, 항해 계획, 추천 항로, 기록 중인 항해가 그 캐릭터를 따라간다.
		 색과 HUD 의 자리는 1P·2P 의 것이라 그대로 둔다. 기록하는 배와 고른 배는 update_clients 가 새 1P 로 바꾼다
		---------------------------------------------------------------------------*/
		public bool CanSwap { get { return (m_ships[0].client != null) && (m_ships[1].client != null); } }
		public void SwapClients() { swap_clients(); }
		private void swap_clients() {
			if (!m_clients.Swap()) {
				add_toast("1P·2P 바꾸기: 게임 창이 둘일 때 쓸 수 있습니다");
				return;
			}
			m_lib.setting.first_client = m_clients.Pinned;
			m_db.Chars.Swap();
			m_db.Chars.Save();
			m_db.SeaRoute.SwapSlots();
			int color = m_ships[0].planner.FixedColor;
			m_ships[0].planner.FixedColor = m_ships[1].planner.FixedColor;
			m_ships[1].planner.FixedColor = color;
			Array.Reverse(m_ships);
			for (int i = 0; i < 2; i++) {
				m_ships[i].slot = i;
				m_ships[i].speed = new speed_calculator(def.GAME_WIDTH);		// 기록하는 배의 속도는 다른 곳에서 재어 이어지지 않는다
				m_hud_lines[i] = m_hud_shown[i] = null;
				m_hud_ok_time[i] = DateTime.MaxValue;
			}
			Array.Reverse(m_hud_news);
			Array.Reverse(m_hud_news_time);
			Array.Reverse(m_hud_urgent);
			m_is_borrow = false;
			update_clients();
			add_toast("1P " + m_ships[0].Profile.DisplayName + " · 2P " + m_ships[1].Profile.DisplayName);
			m_lib.device.SetMustDrawFlag();
		}
		// 그 자리의 캐릭터가 바뀌었다
		private void reload_char(ship_state x) {
			x.LoadPlan();
			m_db.SeaRoute.BreakVoyage(x.slot);
			x.Profile.Interest.Rebase();		// 앞에 센 항해 일수와 잇지 않는다
			x.Profile.Build.Rebase();
			if (x == SelectedShip) SelectDone(x.Profile.id);
		}
		// 설정 창에서 주·부 캐릭터를 골랐다. 게임에서 이름을 읽은 자리는 그대로 둔다
		private void pick_chars(int[] ids) {
			for (int i = 0; i < 2; i++) {
				char_profile p = m_db.Chars.Get(ids[i]);
				if ((p == null) || !m_db.Chars.Put(i, p)) continue;
				foreach (ship_state x in m_ships) reload_char(x);
			}
		}
		// 캐릭터 창(명단을 고친다)
		public void ShowChars(IWin32Window owner) {
			using (char_form dlg = new char_form(m_db, delegate {
				apply_char_profile();
				UpdateGameInfoDone();
				if (m_item_window != null) m_item_window.RefreshList();
				m_lib.device.SetMustDrawFlag();
			}, update_clients)) dlg.ShowDialog(owner);
		}
		// 정보 창에 쓰는 서버의 짧은 이름. 크로스 서버로 가 있으면 "헬→폴"
		static private string server_text(ship_state ship) {
			char_profile p = ship.Profile;
			return (p.IsCross ? GvoWorldInfo.GetServerShortString(p.home) + "→" : "") + GvoWorldInfo.GetServerShortString(p.server);
		}
		// 지금 쓰는(기록하는) 캐릭터의 서버·국가를 전체 설정으로 삼는다
		private GvoWorldInfo.Server m_view_server = GvoWorldInfo.Server.Unknown;		// 지금 화면에 반영한 서버
		private void apply_char_profile() {
			GlobalSettings s = m_lib.setting;
			char_profile p = m_rec.Profile;
			GvoWorldInfo.Country country = (p.country != GvoWorldInfo.Country.Unknown) ? p.country : s.country;
			// 화면에 보는 서버는 기록하는 배가 아니라 1P 를 따라간다(사용자 결정 2027-01-01. 사용자가 고정할 수 있다)
			s.view_auto = m_ships[0].Profile.server;
			if ((s.server == p.server) && (s.country == country) && (m_view_server == s.ViewServer)) return;
			s.server = p.server;
			s.country = country;
			m_view_server = s.ViewServer;
			apply_tax_rate();
			m_db.World.SetServerAndCountry(m_view_server, s.country);
			m_db.SeaArea.SetView(m_view_server);
			if (m_item_window != null) m_item_window.RefreshList();
			m_lib.device.SetMustDrawFlag();
		}
		// 정보 창의 서버 막대 우클릭
		private ContextMenuStrip m_server_menu;
		private void show_server_menu() {
			if (m_server_menu != null) m_server_menu.Dispose();
			m_server_menu = new ContextMenuStrip();
			foreach (ship_state ship in IsTwoShips ? m_ships : new ship_state[] { m_rec }) {
				int slot = ship.slot;
				if (m_server_menu.Items.Count > 0) m_server_menu.Items.Add(new ToolStripSeparator());
				foreach (GvoWorldInfo.Server v in Enum.GetValues(typeof(GvoWorldInfo.Server))) {
					if (v == GvoWorldInfo.Server.Unknown) continue;
					GvoWorldInfo.Server server = v;
					ToolStripMenuItem item = new ToolStripMenuItem((IsTwoShips ? ship.FullLabel + ": " : "") + GvoWorldInfo.GetServerString(v) + ((v == ship.Profile.home) ? " (원래 서버)" : ""));
					item.Checked = (v == ship.Profile.server);
					item.Click += delegate {
						m_db.Chars[slot].server = server;
						m_db.Chars.Save();
						apply_char_profile();
						m_lib.device.SetMustDrawFlag();
					};
					m_server_menu.Items.Add(item);
				}
			}
			m_server_menu.Items.Add(new ToolStripSeparator());
			if (IsTwoShips) m_server_menu.Items.Add("1P·2P 바꾸기", null, delegate { ExecFunction(KeyFunction.swap_clients); });
			m_server_menu.Items.Add("캐릭터...", null, delegate { ShowChars(this); });
			m_server_menu.Show(Cursor.Position);
		}
		/*-------------------------------------------------------------------------
		 읽은 자리를 1P·2P 에 옮긴다. 항로를 기록하지 않는 쪽은 여기서 따로 캡처한다
		---------------------------------------------------------------------------*/
		/*-------------------------------------------------------------------------
		 함대(따라가기): 두 배를 같은 자리로 본다(사용자 요청 2026-12-31)
		 채팅의 "홍이를 따라가기 시작했습니다."를 읽으면 바로 함대이고, 따라가는 상대가 이끄는 배다.
		 그 글을 못 보았으면(앱을 나중에 켰을 때) 가까이에서(150 안) 같은 방향으로(30도 안) 10초 넘게 갈 때 함대로 본다(어림값).
		 300 넘게 벌어지거나 한쪽만 항구에 들어가 10초가 지나면 푼다
		---------------------------------------------------------------------------*/
		private const float FLEET_NEAR = 150, FLEET_FAR = 300, FLEET_ANGLE = 30;
		private const int FLEET_SECONDS = 10;
		private bool m_is_fleet;
		private DateTime m_fleet_time = DateTime.MinValue;		// 바꿀 까닭이 이어지기 시작한 때
		private ship_state lead_of(ship_state ship) {
			if (!m_is_fleet) return ship;
			ship_state follower = find_follower();
			if (follower != null) return m_ships[1 - follower.slot];
			// 항로 안내를 켠 배가 이끈다. 둘 다이거나 둘 다 아니면 항로를 기록하는 배
			ship_state other = m_ships[1 - m_rec.slot];
			return (other.planner.IsOn && !m_rec.planner.IsOn) ? other : m_rec;
		}
		// 있는 곳을 알 배. 함대면 이끄는 배인데, 그쪽 화면이 큰 창에 가려 못 읽었으면 함께 다니는 배의 것을 쓴다
		public ship_state GetPlaceShip(ship_state ship) {
			ship_state lead = lead_of(ship);
			return (m_is_fleet && (lead.Where == "") && (m_ships[1 - lead.slot].Where != "")) ? m_ships[1 - lead.slot] : lead;
		}
		// 다른 배를 따라가고 있는 배. 글자 인식이 이름의 한 글자를 달리 읽어도 받는다
		// 두 배가 함께 있는가: 함대, 같은 곳에 정박, 바다에서 가까이(60. 측량 좌표)
		private bool is_ships_together() {
			if (m_is_fleet) return true;
			ship_state a = m_ships[0], b = m_ships[1];
			if ((a.LandPlace != "") || (b.LandPlace != "")) return a.LandPlace == b.LandPlace;
			return a.HasPos && b.HasPos && (transform.SubVector_LoopX(a.pos, b.pos, def.GAME_WIDTH).Length() <= 60);
		}
		private ship_state find_follower() {
			return Array.Find(m_ships, delegate(ship_state x) {
				return is_name_like(x.follow, m_ships[1 - x.slot].name);
			});
		}
		static private bool is_name_like(string read, string n) {
			if (String.IsNullOrEmpty(read) || (n == "")) return false;
			int same = 0;
			for (int i = 0; i < Math.Min(n.Length, read.Length); i++) if (n[i] == read[i]) same++;
			return (read.Length == n.Length) && (same >= Math.Max(1, n.Length - 1));
		}
		// 앱을 다시 켜기 전에 따라가던 창이면 그대로 이어 간다(사용자 지적 2027-01-01: 바꿔 띄우면 함대가 풀려 HUD 가 나오지 않았다)
		private void restore_follow(ship_state x) {
			if ((x.client == null) || x.client.is_follow_read || (x.client.start == DateTime.MinValue)) return;
			x.client.is_follow_read = true;
			if (x.follow != null) return;
			foreach (string s in m_lib.setting.follow_state.Split(';')) {
				string[] v = s.Split('>');
				if ((v.Length == 2) && (v[0] == x.client.Key) && (v[1] != "")) x.follow = v[1];
			}
		}
		private void save_follow() {
			string state = "";
			foreach (ship_state x in m_ships) {
				if (x.client == null) continue;
				if (!x.client.is_follow_read) return;		// 아직 되살리기 전이다. 앞의 것을 지우지 않는다
				if (!String.IsNullOrEmpty(x.follow)) state += x.client.Key + ">" + x.follow + ";";
			}
			if (Array.Exists(m_ships, delegate(ship_state x) { return x.client != null; })) m_lib.setting.follow_state = state;
		}
		/*-------------------------------------------------------------------------
		 함대일 때의 항로 기록(사용자 결정 2026-12-31: 따라가는 것으로 보일 때만 합친다)
		 함대인 동안은 항로를 기록하는 배(m_rec)의 항해 한 줄로만 적고, 함께 간 캐릭터의 이름을 남긴다. 풀리면 다시 따로 적는다.
		 측량을 한쪽만 켜 두었으면 켜 둔 쪽의 창에서 읽은 좌표를 두 배가 함께 쓴다
		---------------------------------------------------------------------------*/
		private bool m_is_borrow;		// m_rec 의 창에 좌표가 없어 다른 배의 창에서 읽는 중
		private DateTime m_probe_time;
		private const int BORROW_SECONDS = 5;
		private void update_borrow() {
			ship_state other = m_ships[1 - m_rec.slot];
			DateTime now = DateTime.Now;
			bool is_other = m_is_fleet && (other.client != null) && (m_rec.client != null) && ((now - other.own_time).TotalSeconds < BORROW_SECONDS) && m_lib.setting.save_searoutes;
			if (!is_other || m_rec.IsInTown) { m_is_borrow = false; return; }
			if (!m_is_borrow) {
				if ((now - m_rec.own_time).TotalSeconds < BORROW_SECONDS) return;
				m_is_borrow = true;
				m_probe_time = DateTime.MinValue;
			}
			if ((now - m_probe_time).TotalMilliseconds < m_myship_info.CaptureInterval) return;
			// 자기 창의 나침반(화면이 보는 방향)은 자기 것을 쓴다. 측량이 켜졌는지도 본다. 일수는 측량 없이도 보이므로 이자·조선은 여기서 센다
			m_probe_time = now;
			if (!capture_ship(m_rec)) return;
			m_rec.own_time = now;
			m_is_borrow = false;
		}
		/*-------------------------------------------------------------------------
		 뒤따르는 배의 좌표로 이끄는 배의 자리를 구한다(사용자 지적 2027-01-01: 2P 의 좌표로 1P 의 변침을 안내하면 조금씩 늦다).
		 따라가는 배는 늘 FOLLOW_GAP 만큼 뒤에 있다. 값은 두 창을 함께 찍은 화면에서 쟀다(1P 의 화면에서 2.7, 2P 의 화면에서 2.5. 측량 좌표)
		---------------------------------------------------------------------------*/
		private const float FOLLOW_GAP = 2.6f;
		private Point lead_pos(ship_state source, Point pos, course_tracker track) {
			if ((find_follower() != source) || (track.Angle < 0) || !(track.Speed > 0.5f)) return pos;
			double a = track.Angle * Math.PI / 180;
			return new Point(((int)Math.Round(pos.X + Math.Sin(a) * FOLLOW_GAP) + def.GAME_WIDTH) % def.GAME_WIDTH, (int)Math.Round(pos.Y - Math.Cos(a) * FOLLOW_GAP));
		}
		// 그 배의 창에서 일수와 좌표를 읽는다. 좌표까지 읽었으면 true
		private bool capture_ship(ship_state ship) {
			if (ship.capture == null) ship.capture = new gvo_base.gvo_capture_base();
			ship.capture.capture_mode = m_lib.setting.windows_vista_aero ? gvo_base.gvo_capture_base.mode.vista : gvo_base.gvo_capture_base.mode.xp;
			ship.capture.Window = ship.client.hwnd;
			ship.capture.CaptureAll();
			if (ship.capture.capture_days_success) ship.days_time = DateTime.Now;
			if (ship.capture.capture_days_success && !ship.is_held) {
				m_db.Chars[ship.slot].Interest.Update(ship.capture.days, false);
				m_db.Chars[ship.slot].Build.Update(ship.capture.days);
			}
			return ship.capture.capture_days_success && ship.capture.capture_success;
		}
		private void update_fleet() {
			foreach (ship_state x in m_ships) {
				string f = ((x.client == null) || (x.client.reader == null)) ? null : x.client.reader.TakeFollow();
				if (f != null) x.follow = f;
				if (x.client == null) x.follow = null;
				restore_follow(x);
			}
			// 이끄는 쪽의 창에서 읽은 글. 상대가 내 다른 창일 때만
			foreach (ship_state x in m_ships) {
				string by = ((x.client == null) || (x.client.reader == null)) ? null : x.client.reader.TakeFollowed();
				ship_state other = m_ships[1 - x.slot];
				if ((by != null) && (x.name != "") && (other.client != null) && is_name_like(by.Substring(1), other.name)) other.follow = (by[0] == '+') ? x.name : "";
			}
			save_follow();
			ship_state a = m_ships[0], b = m_ships[1];
			bool is_on = m_is_fleet, is_both = (a.client != null) && (b.client != null) && (a.Profile.server == b.Profile.server);
			if (!is_both || (m_lib.setting.fleet_mode == 2)) is_on = false;
			else if (m_lib.setting.fleet_mode == 1) is_on = true;
			else {
				bool is_change = false;
				if (a.IsAtSea && b.IsAtSea) {
					float len = transform.SubVector_LoopX(a.pos, b.pos, def.GAME_WIDTH).Length();
					float turn = Math.Abs(((a.Course - b.Course) % 360 + 540) % 360 - 180);
					is_change = m_is_fleet ? len > FLEET_FAR : (len <= FLEET_NEAR) && (a.Course >= 0) && (b.Course >= 0) && (turn <= FLEET_ANGLE);
				} else if (m_is_fleet) {
					// 좌표가 없는 것만으로는 풀지 않는다(측량을 한쪽만 켰을 수 있다). 도시 이름 줄이 보일 때만 항구로 본다
					is_change = (a.IsInTown && b.IsInTown) ? (a.city != b.city) : (a.IsInTown && b.IsAtSea) || (b.IsInTown && a.IsAtSea);
				}
				ship_state follower = find_follower();
				if (!m_is_fleet && (follower != null)) is_on = true;
				else if (m_is_fleet && (follower == null) && ((a.follow == "") || (b.follow == ""))) is_on = false;		// 따라가기를 끝냈다는 글을 보았다
				else if (!m_is_fleet && ((a.follow == "") || (b.follow == ""))) m_fleet_time = DateTime.MinValue;		// 어림하지 않는다
				else if (!is_change) m_fleet_time = DateTime.MinValue;
				else if (m_fleet_time == DateTime.MinValue) m_fleet_time = DateTime.Now;
				else if ((DateTime.Now - m_fleet_time).TotalSeconds >= FLEET_SECONDS) {
					is_on = !m_is_fleet;
					if (!is_on) a.follow = b.follow = null;
				}
			}
			if (is_on == m_is_fleet) return;
			m_is_fleet = is_on;
			m_fleet_time = DateTime.MinValue;
			if (is_both && (m_lib.setting.fleet_mode == 0)) add_toast(is_on ? "1P·2P 를 함대로 봅니다" : "함대가 풀렸습니다", TOAST_WHERE);
			m_lib.device.SetMustDrawFlag();
		}
		private void update_ships() {
			GlobalSettings s = m_lib.setting;
			m_myship_info.Track = m_rec.track;
			m_myship_info.IsFrozen = m_rec.IsInBattle;
			foreach (ship_state ship in m_ships) {
				ship.captured = false;
				float compass = -1;
				Point raw = ship.pos;
				if (ship == m_rec) {
					ship.captured = m_myship_info.capture_sucess;
					raw = ship.pos = m_myship_info.pos;
					compass = m_myship_info.angle;
					if (!m_is_borrow) ship.angle = compass;
					else {
						if ((ship.capture != null) && (ship.capture.angle >= 0)) ship.angle = ship.capture.angle;
						ship.pos = lead_pos(m_ships[1 - ship.slot], raw, ship.track);
					}
					ship.is_merged = false;
					if (ship.captured && !m_is_borrow) ship.own_time = DateTime.Now;
					if (ship.captured && m_is_fleet) m_db.SeaRoute.SetWith(m_ships[1 - ship.slot].name, ship.slot);
				} else if ((ship.client != null) && s.save_searoutes && !s.is_server_mode) {
					int past = (int)(DateTime.Now - ship.capture_time).TotalMilliseconds;
					if ((past >= 0) && (past < m_myship_info.CaptureInterval)) continue;
					ship.capture_time = DateTime.Now;
					bool is_read = capture_ship(ship);
					if (ship.capture.angle >= 0) ship.angle = ship.capture.angle;		// 측량을 끈 창에도 나침반은 있다
					ship.speed.AddIntervalOnly(Math.Max(0, Math.Min(past, 60000)));
					if (is_read) {
						ship.captured = true;
						ship.own_time = DateTime.Now;
						raw = ship.pos = ship.capture.point;
						ship.angle = compass = ship.capture.angle;
						ship.speed.Add(ship.pos, 0);
						if (ship.is_merged != m_is_fleet) {
							ship.is_merged = m_is_fleet;
							m_db.SeaRoute.BreakVoyage(ship.slot);		// 함대인 동안은 m_rec 의 항해에 적는다. 풀리면 새 줄로 시작한다
						}
						if (!ship.is_merged) {
							m_db.SeaRoute.AddPoint(ship.pos, ship.capture.days, -1, ship.slot, ship.name);
							m_db.SeaRoute.NoteSpeed(ship.speed.speed_knot, ship.slot);
						}
						m_lib.device.SetMustDrawFlag();
					}
				}
				if (ship.captured) {
					ship.captured_time = DateTime.Now;
					ship.track.Add(raw, Environment.TickCount, compass);
					string sea = m_db.GameInfo.GetSeaRegionName(ship.pos) ?? "";
					if (sea != "") ship.sea = sea;
				}
				// 출항했는데 측량 좌표가 아직 없으면 그 항구의 해역으로 바꾼다(사용자 지적 2026-12-31: 도시 이름으로 남는다).
				// 항해 일수는 바다에서만 보인다. 잘못 읽은 것에 속지 않게 3초 이어질 때만
				if ((ship == m_rec) && (m_myship_info.DaysTime > ship.days_time)) ship.days_time = m_myship_info.DaysTime;
				if ((DateTime.Now - ship.days_time).TotalSeconds > 2.5) ship.days_from = DateTime.MinValue;
				else if (ship.days_from == DateTime.MinValue) ship.days_from = DateTime.Now;
				else if ((ship.sea == "") && !ship.IsInTown && ship.IsDaysOn) {
					GvoWorldInfo.Info port = m_db.World.FindInfo((ship.field != "") ? ship.field : ship.city);
					if (port != null) { ship.sea = m_db.GameInfo.GetSeaRegionName(ship.voyage.Make(port).port_pos) ?? ""; ship.field = ""; m_lib.device.SetMustDrawFlag(); }
				}
			}
			// 측량을 끈 쪽(항로를 기록하지 않는 배)도 함께 가는 배의 자리에 있다
			ship_state off = m_ships[1 - m_rec.slot];
			if (m_is_fleet && m_rec.captured && !off.captured && (off.client != null) && !off.IsInTown && ((DateTime.Now - off.own_time).TotalSeconds >= BORROW_SECONDS)) {
				off.pos = lead_pos(m_rec, m_rec.pos, m_rec.track);
				off.sea = m_rec.sea;
				off.captured_time = DateTime.Now;
				off.track.Add(m_rec.pos, Environment.TickCount);
			}
			foreach (ship_state ship in m_ships) {
				ship_state lead = lead_of(ship);
				voyage_plan.stop next = lead.voyage.Next;
				ship.near_sec = m_myship_info.NearMs / 1000f;
				ship.is_port_near = lead.planner.IsOn && (next != null) && !next.is_sea && ship.HasPos && (ship.sea != "") && (transform.SubVector_LoopX(ship.pos, lead.planner.Goal, def.GAME_WIDTH).Length() <= ENTER_NEAR);
			}
			m_myship_info.IsPortNear = m_rec.is_port_near;
		}
		private void do_screen_reader() {
			if (!m_lib.setting.read_game_screen) { foreach (ship_state ship in m_ships) ship.battle_time = DateTime.MinValue; return; }
			foreach (ship_state ship in m_ships) {
				if ((ship.client == null) || (ship.client.reader == null)) { ship.battle_time = DateTime.MinValue; continue; }
				with_ship(ship, delegate {
					m_toast_tag = IsTwoShips ? ship.Label + " " : "";
					try { read_client(); } finally { m_toast_tag = ""; }
				});
			}
		}
		/*-------------------------------------------------------------------------
		 전투의 시작과 끝(사용자 요청 2026-12-31). 시작은 채팅의 글, 못 보았으면 좌표가 끊긴 채 작은 지도가 전장으로 바뀐 것으로 안다.
		 끝은 채팅의 글, 못 보았으면 측량 좌표나 도시 이름이 다시 읽힌 것으로 안다. m_cur 가 그 배인 동안 부른다
		---------------------------------------------------------------------------*/
		private void update_battle() {
			ship_state ship = m_cur;
			string text = m_screen_reader.TakeBattle();
			DateTime now = DateTime.Now;
			if (!ship.IsInBattle) {
				// 끝난 뒤에도 전장의 지도가 잠깐 남는다. 좌표를 다시 읽은 뒤부터 본다
				bool is_map = m_screen_reader.IsBattleMap && (ship.sea != "") && !ship.IsInTown && (ship.own_time > ship.battle_end) && ((now - ship.own_time).TotalSeconds > 3);
				if (string.IsNullOrEmpty(text) && !is_map) return;
				ship.battle_time = now;
				ship.battle_name = text ?? "";
				if (ship.guide != "") ship.guide = "";
				add_toast("전투 시작" + ((ship.battle_name != "") ? ": " + ship.battle_name : ""), TOAST_BATTLE);
			} else {
				if (!string.IsNullOrEmpty(text)) ship.battle_name = text;		// 지도로 먼저 알고 글은 뒤에 읽었다
				double sec = (now - ship.battle_time).TotalSeconds;
				// 측량을 끈 배는 끊겼던 항해 일수가 다시 이어지는 것으로 안다(전투 중에도 일수가 보이면 끊기지 않으므로 끝으로 보지 않는다)
				bool is_back = (sec > 5) && (((now - ship.own_time).TotalSeconds < 1) || (ship.IsDaysOn && (ship.days_from > ship.battle_time) && !m_screen_reader.IsBattleMap));
				if ((text != "") && !is_back && !ship.IsInTown) return;
				ship.battle_time = DateTime.MinValue;
				ship.battle_end = now;
				ship.battle_name = "";
				add_toast("전투 끝 (" + time_text((float)sec) + ")", TOAST_BATTLE);
			}
			m_lib.device.SetMustDrawFlag();
		}
		private void read_client() {
			update_battle();
			m_screen_reader.AtSea = m_cur.IsAtSea || m_cur.IsSailing || m_cur.IsInBattle;
			// 시세·폭락·남만무역·해역은 읽은 캐릭터가 있는 서버의 것으로 적는다(화면에 보는 서버와 다를 수 있다)
			// 머리 위의 별이 명단의 서버와 맞지 않으면(방금 서버를 옮겼다) 정해질 때까지 받지 않는다
			GvoWorldInfo.Server seen = m_cur.Profile.server;
			int cross = m_screen_reader.Cross;
			// 누구인지 아직 확인하는 중(읽은 이름을 아직 이 자리에 반영하지 않은 한 순간도)
			bool is_who = m_screen_reader.IsNamePending || (!m_cur.is_full && (m_screen_reader.CharName != "") && (m_screen_reader.CharName != m_cur.read_name));
			// 이름이 큰 창에 가려진 채 켰으면 창을 닫고 이름을 읽을 때까지 기다린다(앞에 있던 캐릭터에게 적혔다, 2027-01-01)
			if ((m_screen_reader.CharName == "") && m_screen_reader.IsBigWindow) m_cur.name_wait = DateTime.Now.AddSeconds(30);
			if (m_cur.is_refused) { m_screen_reader.DropPersonal(); m_screen_reader.TakeBuildEvents(); }		// 누구의 기록에도 적을 수 없다
			// 누구인지, 어느 서버인지 아직 확인하는 중
			bool is_wait = is_who || m_screen_reader.IsCrossPending || m_cur.is_held || ((m_screen_reader.CharName == "") && (DateTime.Now < m_cur.name_wait));
			bool is_sure = !m_cur.is_refused && !m_screen_reader.IsCrossPending && ((cross < 0) || ((cross == 1) == m_cur.Profile.IsCross));
			if (is_sure && m_cur.is_unsure) m_screen_reader.Resend();
			m_cur.is_unsure = !is_sure;
			bool is_here = is_sure && (seen != GvoWorldInfo.Server.Unknown);
			// 캐릭터 이름이 바뀌었는데 아직 확정되지 않았으면 도시를 넘기지 않는다(앞 캐릭터의 도착항이 된다).
			// 어느 서버인지는 기다리지 않는다: 있는 곳은 서버와 상관없고, 동맹국은 is_sure 가 막는다(2P 의 도시가 1분 늦게 나왔다, 2027-01-01)
			gvo_screen_reader.result r = is_who ? null : m_screen_reader.TakeResult();
			if (r != null) {
				// 내 캐릭터의 나라(관세 계산에 쓴다)
				if (!m_lib.setting.read_domain) r.has_my_country = r.has_country = false;		// 동맹국·내 나라는 읽지 않는 설정
				if (!is_sure || (seen == GvoWorldInfo.Server.Unknown)) r.has_country = false;
				if (r.has_my_country) m_cur.read_country = r.my_country;		// 설정과 다르면 check_chars 가 묻는다
				if ((r.city != "") && (r.city != m_game_city)) add_toast("게임 화면: " + r.city + (r.is_in_town ? "" : " 항구 앞"), TOAST_WHERE);
				// 구입·매각 창이 뜨면 도시 이름 줄이 가려진다. 그동안에는 마지막에 읽은 도시를 그대로 둔다
				if (r.city != "") {
					m_game_city = r.city;
					m_db.SeaRoute.SetPort(r.city, m_cur.slot);		// 항해 기록의 도착항·다음 출발항
					m_where_sea = "";		// 도시 이름 줄이 읽혔으면 바다가 아니다(입항하면 바로 도시 이름으로 바뀌게)
				}
				GvoWorldInfo.Info info = m_db.World.FindInfo(r.city);
				// 동맹국은 서버마다 따로 있다. 읽은 캐릭터가 있는 서버의 것으로 적는다(사용자 지적 2026-12-31)
				if (r.has_country && (info != null) && m_db.World.SetDomain(seen, r.city, r.country)) {
					m_lib.device.SetMustDrawFlag();
					add_toast(r.city + " 동맹국: " + GvoWorldInfo.GetCountryString(r.country), TOAST_DOMAIN);
				}
				if (r.has_country) report_domain(r.city, r.country, false, seen);
			}
			// 상륙지·교외·2차 필드. 도시와 따로 둔다(시세·동맹국은 앞의 도시 것이 아니다)
			string field = (is_who || m_cur.IsSailing) ? "" : m_screen_reader.FieldName;
			if (field != "") {
				if (field != m_cur.field) { add_toast("게임 화면: " + field, TOAST_WHERE); m_lib.device.SetMustDrawFlag(); }
				m_cur.field = field;
				m_where_sea = "";
			} else if ((r != null) && (r.city != "") || m_cur.IsAtSea) m_cur.field = "";		// 출항한 것만 알 때는 update_ships 가 필드의 해역을 정한 뒤에 비운다
			List<string> pictures = m_screen_reader.TakeNewPictures();
			if (pictures.Count > 0) add_toast("그림 저장: " + pictures[0] + ((pictures.Count > 1) ? " 외 " + (pictures.Count - 1).ToString() : ""), TOAST_WHERE);
			// 교역품 구입 창의 시세
			List<gvo_screen_reader.trade_row> rows = m_screen_reader.TakeTradeRows();
			if ((rows != null) && is_here && m_lib.setting.read_price) read_buy_rows(rows);
			gvo_screen_reader.rare_goods rare = m_screen_reader.TakeRare();
			if ((rare != null) && is_here && m_lib.setting.read_price) read_rare(rare);
			if (m_screen_reader.QuestNames == null) {
				load_quests();
				Dictionary<string, bool> names = new Dictionary<string, bool>();
				foreach (game_quest x in m_quests) names[x.name] = true;
				string[] all = new string[names.Count];
				names.Keys.CopyTo(all, 0);
				m_screen_reader.QuestNames = all;
			}
			gvo_screen_reader.quest_text quest = m_screen_reader.TakeQuest();
			if (quest != null) read_quest(quest);
			// 큰 창이 이름을 가렸던 동안에는 누구인지 다시 확인한다. 그때 꺼내면 버려지므로 두었다가 받는다(2P 의 것을 놓쳤다, 2027-01-01)
			if (!is_wait) foreach (gvo_screen_reader.quest_text q in m_screen_reader.TakeQuestTaken()) take_quest(FindGameQuest(q));
			if (!is_wait) for (int i = 0, n = m_screen_reader.TakeQuestDone(); i < n; i++) finish_quest("", i > 0);
			// 누구인지 확실해지면 그동안 본 것을 모두 적는다
			if (!is_wait) foreach (string own in m_screen_reader.TakeOwnQuests()) see_own_quest(own);
			if (m_screen_reader.SurveyNames == null) {
				List<string> lands = new List<string>();
				foreach (game_info.category c in m_db.GameInfo.categories) if (c.name == game_info_form.SURVEY_LAND) foreach (game_info.point p in c.points) lands.Add(p.name);
				m_screen_reader.SurveyNames = lands.ToArray();
			}
			if (!is_wait && (m_cur.read_name != "") && (m_cur.read_name == m_cur.Profile.name)) {
				gvo_screen_reader.land_survey land = m_screen_reader.TakeLandSurvey();
				if (land != null) see_land_survey(land);
				string surveyed = m_screen_reader.TakeSurveyed();
				if (surveyed != "") finish_land_survey(surveyed);
			}
			if (!is_wait) foreach (gvo_screen_reader.quest_progress p in m_screen_reader.TakeProgress((m_cur.read_name != "") && (m_cur.read_name == m_cur.Profile.name))) see_progress(p);
			string given = is_wait ? null : m_screen_reader.TakeGivenUp();
			if (!String.IsNullOrEmpty(given)) give_up_quest(given);
			string hint = is_wait ? null : m_screen_reader.TakeGiveUpHint();
			if (!String.IsNullOrEmpty(hint) && m_db.QuestLog.IsActive(m_cur.Profile.id, hint)) add_toast("「" + hint + "」 포기했다면: 항해 화면의 수행 중인 퀘스트에서 우클릭 > 포기함", TOAST_ALWAYS);
			if (!is_wait) count_talks(m_screen_reader.TakeTalkers());
			// 큰 창이 이름을 가려 누구인지 아직 모르면 꺼내지 않고 두었다가 이름이 읽힌 뒤에 적는다
			List<game_details.discovery> found = (is_wait || (m_cur.read_name == "") || (m_cur.read_name != m_cur.Profile.name)) ? null : m_screen_reader.TakeDiscoveries(m_cur.Profile.name);
			if (found != null) mark_discoveries(found);
			List<gvo_treasure_reader.item> maps = (is_wait || (m_cur.read_name == "") || (m_cur.read_name != m_cur.Profile.name)) ? null : m_screen_reader.TakeTreasures(m_cur.Profile.name);
			if (maps != null) foreach (gvo_treasure_reader.item t in maps) see_treasure(t);
			// 채팅 창의 교역소 주인의 말(대폭락 → 폭락 → 남아돎, 대폭등 → 폭등)
			foreach (gvo_screen_reader.market_talk t in m_screen_reader.TakeTalks()) { if (is_here && m_lib.setting.read_state) read_market_talk(t); }
			// 남만무역 도시의 상태(무역 상인의 "남만무역정보" 창)
			if (m_screen_reader.NanbanCities == null) {
				List<string> cities = new List<string>(), states = new List<string>();
				foreach (nanban_trade.region a in m_db.Nanban.Regions) foreach (nanban_trade.city c in a.cities) cities.Add(c.name);
				foreach (nanban_trade.state s in m_db.Nanban.States) states.Add(s.name);
				states.Add(gvo_nanban_reader.NORMAL);
				List<string> types = new List<string>();
				foreach (ItemDatabaseCustom.Data d in m_db.ItemDatabase) {
					if ((d.TypeGroup == ItemDatabase.TypeGroup.Trade) && !types.Contains(d.Type)) types.Add(d.Type);
				}
				m_screen_reader.NanbanTypes = types.ToArray();
				m_screen_reader.NanbanStates = states.ToArray();
				m_screen_reader.NanbanCities = cities.ToArray();
			}
			Dictionary<string, string> nanban = m_screen_reader.TakeNanban();
			if ((nanban != null) && is_here && m_lib.setting.read_state) {
				string text = "";
				foreach (KeyValuePair<string, string> kv in nanban) {
					DateTime time;
					nanban_trade.state old = m_db.NanbanOf(seen).GetState(kv.Key, out time);
					string old_name = (old != null) ? old.name : (time != DateTime.MinValue) ? gvo_nanban_reader.NORMAL : "";
					if (old_name != kv.Value) text += ((text != "") ? ", " : "") + kv.Key + " " + kv.Value;
					m_db.NanbanOf(seen).SetState(kv.Key, kv.Value);
				}
				if (text != "") add_toast("남만무역: " + text, TOAST_STATE);
				m_lib.device.SetMustDrawFlag();
			}
			// 고른 분류의 재고(그래프). 앞서 본 것보다 많이 줄었으면 알린다
			gvo_nanban_reader.stock nanban_stock = m_screen_reader.TakeNanbanStock();
			if ((nanban_stock != null) && is_here && m_lib.setting.read_state) {
				nanban_trade.stock st = m_db.NanbanOf(seen).SetStock(nanban_stock.city, nanban_stock.type, nanban_stock.points);
				if ((st.Change <= -5) && (st.ChangeHours < 24)) add_toast("남만무역: " + st.city + " " + st.type + " 재고 " + (st.Percent - st.Change).ToString() + "% → " + st.Percent.ToString() + "%", TOAST_STATE);
				m_lib.device.SetMustDrawFlag();
			}
			// 해역 변동(채팅 창의 글). 손으로도 고칠 수 있고, 나중에 바뀐 쪽이 남는다
			if (m_screen_reader.FieldNames == null) {
				List<string> fields = new List<string>();
				foreach (GvoWorldInfo.Info i in m_db.World.World) {
					if ((i.CityInfo == null) && (i.InfoType != GvoWorldInfo.InfoType.Sea)) fields.Add(i.Name);
				}
				m_screen_reader.FieldNames = fields.ToArray();
			}
			foreach (string text in m_screen_reader.TakeFoundLines()) {
				// 자리: 바다에서는 측량 좌표, 아니면 마지막으로 읽은 도시
				string where = m_cur.IsAtSea ? m_cur.pos.X.ToString() + "," + m_cur.pos.Y.ToString() : m_cur.Where;
				try {
					File.AppendAllText(def.FOUND_LOG_FULLFNAME, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + where + "\t" + text + "\r\n", Encoding.UTF8);
				} catch {
					// 적지 못해도 계속한다
				}
			}
			if (is_sure && !is_wait && m_screen_reader.TakeInterest()) {
				m_cur.Profile.Interest.ManualReset();
				add_toast("이자 들어옴: 일수를 0 부터", TOAST_ALWAYS);
				m_lib.device.SetMustDrawFlag();
			}
			string town_map = m_screen_reader.TakeTownMap();
			if (town_map != null) {
				m_db.FieldMaps.ReloadMine();
				add_toast(town_map + " 지도 저장", TOAST_WHERE);
				m_lib.device.SetMustDrawFlag();
			}
			gvo_map_reader.wreck wreck;
			if (m_screen_reader.TakeWreck(out wreck)) {
				if (wreck != null) {
					Point p = m_wreck_map.Add(wreck).Center;
					add_toast("침몰선: " + (m_db.GameInfo.GetSeaRegionName(p) ?? "바다") + " " + p.X.ToString() + "," + p.Y.ToString(), TOAST_WHERE);
				} else {
					add_toast("침몰선 위치를 찾지 못함", TOAST_WHERE);
				}
			}
			if (m_screen_reader.SeaNames == null) {
				List<string> seas = new List<string>();
				foreach (sea_area.sea_area_once s in m_db.SeaArea.groups) seas.Add(s.name);
				m_screen_reader.SeaNames = seas.ToArray();
			}
			// 어느 서버의 누구인지 정해지기 전에 읽은 글은 버리지 않고 두었다가 정해진 뒤에 받는다
			if (is_sure && !is_wait) foreach (gvo_sea_reader.change c in m_screen_reader.TakeSeaChanges()) {
				if (!is_here || !m_lib.setting.read_sea) continue;
				sea_area.sea_area_once area = m_db.SeaArea.groups.Find(delegate(sea_area.sea_area_once s) { return s.name == c.sea; });
				if (area == null) continue;
				sea_area.sea_area_once.state now = area.Of(seen);
				if ((int)now.type == c.type) {
					// 이미 그 상태로 적혀 있어도(앞의 변동을 못 본 때) 지금 바뀐 것은 알리고 시각을 적는다(사용자 지적 2026-12-31).
					// 켤 때 이미 떠 있던 글은 적힌 시각이 없을 때만, 다른 게임 창이 방금 읽은 같은 글은 받지 않는다
					bool is_known = now.changed != DateTime.MinValue;
					if (is_known && (c.is_first || ((DateTime.Now - now.changed).TotalMinutes < 10))) continue;
					now.changed = DateTime.Now;
					now.source = "인식";
				}
				m_db.SeaArea.SetType(c.sea, (sea_area.sea_area_once.sea_type)c.type, "인식", seen);
				add_toast("해역 변동: " + c.sea + " → " + now.type_str, TOAST_SEA);
				m_lib.device.SetMustDrawFlag();
			}
			// 조선: 주문하면 카운터를 시작하고, 배를 받으면 끝낸다
			gvo_build_ship_counter build = m_db.Chars[m_cur.slot].Build;
			if (!m_cur.is_held) foreach (gvo_screen_reader.build_event e in m_screen_reader.TakeBuildEvents()) {
				if (!m_lib.setting.read_build) continue;
				if (e.is_start) {
					// 카운터는 이름에 들어 있는 "N일"로 완성 일수를 안다
					string name = (e.ship_type != "") ? e.ship_type : "배";
					if (e.ship_name != "") name += " '" + e.ship_name + "'";
					if (e.days > 0) name += " (" + e.days.ToString() + "일)";
					build.StartBuildShip(name);
					add_toast("조선 시작: " + name, TOAST_BUILD);
				} else if (build.IsNowBuild) {
					build.FinishBuildShip();
					add_toast("조선 끝", TOAST_BUILD);
				}
				m_lib.device.SetMustDrawFlag();
			}
			// 해역 정보 툴팁에서 읽은 다른 도시의 동맹국
			foreach (gvo_screen_reader.tip t in m_screen_reader.TakeTips()) {
				if (!m_lib.setting.read_domain || !is_here) continue;
				if (m_db.World.SetDomain(seen, t.city, t.country)) {
					m_lib.device.SetMustDrawFlag();
					add_toast(t.city + " 동맹국: " + GvoWorldInfo.GetCountryString(t.country), TOAST_DOMAIN);
				}
				report_domain(t.city, t.country, false, seen);
			}
			gvo_screen_reader.unknown_flag f = m_screen_reader.TakeUnknownFlag();
			// 모르는 국기를 그림으로 띄워 묻지 않는다(사용자 결정 2026-12-26). 국기는 게임 지도의 툴팁
			// ("도시 / 동맹국 [국기] 나라", "나라영지")에서 저절로 배운다. 묻는 창(ask_flag)은 코드만 남겨 둔다
			if (f != null) f.image.Dispose();
		}

		/*-------------------------------------------------------------------------
		 디스코드 공유
		---------------------------------------------------------------------------*/
		private void report_domain(string city, GvoWorldInfo.Country country, bool is_manual, GvoWorldInfo.Server server) {
			if (m_discord == null) return;
			if ((int)country >= GvoWorldInfo.PLAYER_COUNTRY_COUNT) return;
			// 본거지·영지는 동맹국이 바뀌지 않으므로 알리지 않는다
			GvoWorldInfo.Info info = m_db.World.FindInfo(city);
			if ((info == null) || (info.CityInfo == null) || (info.CityInfo.AllianceType != GvoWorldInfo.AllianceType.Alliance)) return;
			m_discord.Report(discord_share.KIND_ALLY, GvoWorldInfo.GetServerString(server), city, "", GvoWorldInfo.GetCountryString(country), is_manual);
		}
		private void do_discord() {
			if (!m_lib.setting.discord_enable) return;
			if (m_discord == null) m_discord = new discord_share(m_lib.setting);
			bool is_changed = false;
			foreach (discord_share.entry e in m_discord.TakeReceived()) {
				if (!m_lib.setting.discord_receive) continue;		// 보내기만 한다
				// 올린 사람의 서버를 고쳐 두었으면 그 서버의 것으로 본다(받지 않기로 했으면 버린다)
				string server_fix = m_lib.setting.GetServerFix(e.who);
				if (server_fix == GlobalSettings.SERVER_FIX_SKIP) continue;
				GvoWorldInfo.Server server = GvoWorldInfo.GetServerFromString((server_fix != "") ? server_fix : e.server);
				if (server == GvoWorldInfo.Server.Unknown) continue;
				if (e.kind == discord_share.KIND_SEA) {
					// 해역 변동(안전·무법)
					for (int t = 0; t <= (int)sea_area.sea_area_once.sea_type.lawless; t++) {
						if (sea_area.sea_area_once.ToString((sea_area.sea_area_once.sea_type)t) != e.value) continue;
						if (m_db.SeaArea.SetType(e.city, (sea_area.sea_area_once.sea_type)t, "공유", server)) {
							if (m_sea_shared != null) m_sea_shared[server.ToString() + "/" + e.city] = e.value;
							is_changed = true;
							if (server == m_lib.setting.ViewServer) add_toast("공유받음: " + e.city + " " + e.value, TOAST_SHARED, server);
						}
					}
					continue;
				}
				if (e.kind == discord_share.KIND_ALLY) {
					// 이름이 나라 목록에 없으면 무소속으로 풀리므로, 풀린 이름이 받은 값과 같을 때만 쓴다
					GvoWorldInfo.Country country = GvoWorldInfo.GetCountryFromString(e.value);
					if (GvoWorldInfo.GetCountryString(country) != e.value) continue;
					if ((int)country >= GvoWorldInfo.PLAYER_COUNTRY_COUNT) continue;
					if (m_db.World.SetDomain(server, e.city, country)) {
						is_changed = true;
						if (server == m_lib.setting.ViewServer) add_toast("공유받음: " + e.city + " 동맹국 " + e.value, TOAST_SHARED, server);
					}
				} else if (e.kind == discord_share.KIND_PRICE) {
					// 시세. 값에 가격을 본 사람의 나라가 함께 온다(가격은 같은 나라일 때만 그대로 쓴다)
					if (m_db.World.FindInfo(e.city) == null) continue;
					int bar = e.key.LastIndexOf('|');
					if (bar <= 0) continue;
					string kind = e.key.Substring(bar + 1);
					if ((kind != "매입") && (kind != "매각")) continue;
					int price, percent;
					market_price.trend tr;
					string country, grade;
					if (!market_price.TryParseShareValue(e.value, out price, out percent, out tr, out country, out grade)) continue;
					m_db.MarketPriceOf(server).Set(e.city, e.key.Substring(0, bar), kind == "매각", price, percent, tr, e.time.ToLocalTime(), (e.who == m_lib.setting.discord_user_id) ? "" : (e.who != "") ? e.who : "공유", country, grade);		// 다시 켠 뒤 내가 올린 것을 받으면 내 것이다
					is_changed = true;
				} else if (e.kind == discord_share.KIND_MARKET) {
					market_state.state st;
					if (m_db.World.FindInfo(e.city) == null) continue;
					if (!market_state.TryParseState(e.value, out st)) continue;
					m_db.MarketStateOf(server).Set(e.city, e.key, st, e.time.ToLocalTime());
					is_changed = true;
				}
			}
			if (is_changed) {
				m_item_window.RefreshList();
				m_lib.device.SetMustDrawFlag();
			}
			report_sea_area();
		}
		// 해역 변동을 바꿨으면 공유에 넣는다. 손으로 바꾸는 값이므로 "지금 보내기"를 눌러야 나간다
		private Dictionary<string, string> m_sea_shared = null;		// 마지막으로 알고 있는 상태(서버/해역 이름 → 상태)
		private void report_sea_area() {
			bool is_first = (m_sea_shared == null);
			if (is_first) m_sea_shared = new Dictionary<string, string>();
			foreach (GvoWorldInfo.Server v in def.SERVERS) foreach (sea_area.sea_area_once g in m_db.SeaArea.groups) {
				if (String.IsNullOrEmpty(g.name)) continue;
				string now = g.Of(v).type_str, old, key = v.ToString() + "/" + g.name;
				if (m_sea_shared.TryGetValue(key, out old) && (old == now)) continue;
				m_sea_shared[key] = now;
				if (is_first) continue;
				m_discord.Report(discord_share.KIND_SEA, GvoWorldInfo.GetServerString(v), g.name, "", now, true);
			}
		}
		// 폴더를 연다. 없으면 오류 창 대신 알려 준다(한국판 게임은 로그·메일 폴더를 만들지 않는다)
		private void open_folder(string path) {
			try {
				if (!Directory.Exists(path)) {
					MessageBox.Show(this, "폴더가 없습니다.\n" + path + "\n\n한국판 게임은 채팅 로그·메일 폴더를 만들지 않습니다.", "폴더 열기", MessageBoxButtons.OK, MessageBoxIcon.Information);
					return;
				}
				Process.Start(path);
			} catch (Exception ex) {
				MessageBox.Show(this, "폴더를 열지 못했습니다.\n" + path + "\n" + ex.Message, "폴더 열기", MessageBoxButtons.OK, MessageBoxIcon.Information);
			}
		}
		// 관세율을 설정에 맞춘다(가격을 다시 계산하기 전에 부른다)
		private void apply_tax_rate() {
			// 관세를 더한 가격은 보이지 않는다(사용자 결정 2026-12-26: 관세율은 나라·작위·투자 순위·적대도에 따라 달라 맞추기 어렵다)
			// 목록의 가격은 늘 기본 가격이고, 실제 가격은 게임에서 읽은 시세로 보인다
			GvoWorldInfo.TaxRate = 0;
		}
		private int get_my_rank() {
			return nation_rank.Instance.GetRank(GvoWorldInfo.GetServerString(m_lib.setting.server), GvoWorldInfo.GetCountryString(m_lib.setting.country));
		}
		// 자동 관세율: 다른 나라 동맹항의 구입 창에서 실제로 본 값(사용자 결정 2026-12-25: 내 캐릭터가 기본 가격보다
		// 얼마 더 내는지로 추정한다). 아직 못 봤으면 국가 순위로 어림한다
		private int get_auto_tax_rate() {
			if (m_lib.setting.tax_rate_seen >= 0) return m_lib.setting.tax_rate_seen;
			return get_rank_tax_rate();
		}
		private int get_rank_tax_rate() {
			return nation_rank.GetTaxRate(get_my_rank());
		}
		// 공식 홈페이지에서 받은 국가 순위와 개척도시의 나라를 반영한다(받았을 때와 시작할 때 한 번)
		private bool m_is_nation_rank_applied = false;
		private void do_nation_rank() {
			bool is_new = nation_rank.Instance.TakeNew();
			if (m_is_nation_rank_applied && !is_new) return;
			m_is_nation_rank_applied = true;
			if (!nation_rank.Instance.HasData) return;
			foreach (GvoWorldInfo.Server sv in Enum.GetValues(typeof(GvoWorldInfo.Server))) {
				foreach (nation_rank.city c in nation_rank.Instance.GetCities(GvoWorldInfo.GetServerString(sv))) {
					m_db.World.SetDomain(sv, c.name, GvoWorldInfo.GetCountryFromString(c.nation));		// "중립"은 무소속이 된다
				}
			}
			apply_tax_rate();
			m_db.World.SetServerAndCountry(m_lib.setting.ViewServer, m_lib.setting.country);
			m_item_window.RefreshList();
			m_lib.device.SetMustDrawFlag();
		}
		private void set_tax_rate(int rate) {
			m_lib.setting.tax_rate = rate;
			apply_tax_rate();
			m_db.World.SetServerAndCountry(m_lib.setting.ViewServer, m_lib.setting.country);
			m_item_window.RefreshList();		// 목록을 다시 만든다
			m_lib.device.SetMustDrawFlag();
		}
		// 교역품 구입 창에서 읽은 줄을 지금 도시의 교역소 품목과 맞춰 시세로 기록한다.
		// 이름은 짧으면 글자 인식이 빠뜨리므로 가격으로도 맞춘다: 줄의 "가격 ÷ 시세"는 그 품목의 100% 가격에
		// 관세·회계가 곱해진 값이고, 이 배율은 한 창 안의 모든 줄이 같다.
		// 회계로 깎으면 배율이 내려간다. 그 도시에서 본 가장 큰 배율을 깎기 전의 것으로 보고 가격을 되돌려 적는다.
		private string m_buy_city { get { return m_cur.buy_city; } set { m_cur.buy_city = value; } }
		private double m_buy_ratio { get { return m_cur.buy_ratio; } set { m_cur.buy_ratio = value; } }
		// 퀘스트 의뢰 창에서 고른 퀘스트를 자료에서 찾아 항해 화면에 목적지와 공략을 보인다(사용자 요청 2026-12-31)
		private void read_quest(gvo_screen_reader.quest_text q) {
			if (q.is_own) restore_quest(q.name);
			game_quest found = FindGameQuest(q);
			if ((found != null) && (m_cur.quest != null) && (m_cur.quest.name == found.name) && (m_cur.quest.id == found.id)) return;
			m_cur.quest = found;
			if (found != null) set_quest_way(found);
			m_lib.device.SetMustDrawFlag();
			if (found == null) { add_toast("퀘스트: " + q.name + " (자료에서 찾지 못함)", TOAST_WHERE); return; }
			// 받아 둔 퀘스트면 길이 아니라 진행(몇째 일인지, 현재·다음 작업)을 보인다(사용자 지적 2027-01-02: 진행 상황이 안 나온다)
			if (m_db.QuestLog.IsActive(m_cur.Profile.id, found.name)) {
				if ((m_cur.hud_quests != null) && m_cur.hud_quests.ContainsKey(found.name)) { m_cur.hud_quests[found.name] = ""; return; }		// get_hud_pages 가 그 퀘스트의 쪽을 낸다
				if (m_voyage.HasQuest(found.name)) return;
			}
			add_toast("퀘스트: " + found.name + ((found.via != "") ? " · " + found.via : ""), TOAST_WHERE);
		}
		// 퀘스트의 들르는 곳과 목적지(사용자 요청 2027-01-01). 항해 계획과 같은 방법으로 공략의 단계에서 찾는다
		private void set_quest_way(game_quest q) {
			Point from;
			string name;
			bool has_from = get_route_start(out from, out name);
			List<voyage_plan.stop> stops = m_voyage.FromQuest(q.name, voyage_plan.KIND_QUEST, q.id, q.place, q.price, from, has_from);
			q.way = stops;
			List<string> names = new List<string>();
			if (stops != null) foreach (voyage_plan.stop s in stops) {
				if (s.note == voyage_plan.TAKE_QUEST) continue;		// 지금 받으려는 곳
				if ((names.Count == 0) || (names[names.Count - 1] != s.name)) names.Add(s.name);
			}
			if (names.Count == 0) return;
			q.goal_text = names[names.Count - 1];
			names.RemoveAt(names.Count - 1);
			if (names.Count > 4) names.RemoveRange(3, names.Count - 4);		// 앞의 셋과 마지막 하나
			q.via_text = String.Join(" → ", names.ToArray());
		}
		// 게임의 발견물 목록에서 읽은 것을 그 캐릭터의 끝낸 것으로 적는다(이미 적힌 것은 두므로, 사용자가 퀘스트의 체크를 풀면 풀린 채로 있다)
		private void mark_discoveries(List<game_details.discovery> found) {
			int count = 0, quests = 0, done = 0, total = 0, all_done = 0, all = 0;
			string kind = found[found.Count - 1].kind;
			game_info info = m_db.GameInfo;
			info.WithChar(m_cur.Profile.id, delegate {
				foreach (game_details.discovery d in found) {
					if (info.IsDoneName(game_details.KIND_DISCOVERY, d.key)) continue;
					quests += m_db.MarkDiscovery(d);
					count++;
				}
				foreach (game_details.discovery d in game_details.GetDiscoveries()) {
					bool is_done = info.IsDoneName(game_details.KIND_DISCOVERY, d.key);
					all++;
					if (is_done) all_done++;
					if (d.kind != kind) continue;
					total++;
					if (is_done) done++;
				}
			});
			// 새로 적을 것이 없어도 목록을 열거나 분류를 바꾸면 개수를 한 번 알린다(사용자 요청 2027-01-01). 굴리는 동안에는 되풀이하지 않는다
			bool is_new_list = (m_cur.found_kind != kind) || ((DateTime.Now - m_cur.found_time).TotalSeconds > 30);
			m_cur.found_kind = kind;
			m_cur.found_time = DateTime.Now;
			string sum = String.Format("{0} {1}/{2} · 전체 {3}/{4}", kind, done, total, all_done, all);
			if (count == 0) {
				if (is_new_list) add_toast("발견물 " + sum, TOAST_WHERE);
				return;
			}
			if (!info.SaveDone()) add_toast("끝낸 것을 저장하지 못했습니다. 디스크 공간을 확인해 주세요", TOAST_ALWAYS);
			m_lib.device.SetMustDrawFlag();
			add_toast(String.Format("발견물 +{0} ({1})", count, sum) + ((quests > 0) ? String.Format(", 퀘스트 완료 +{0}", quests) : ""), TOAST_WHERE);
		}
		private List<game_quest> m_quests;
		private void load_quests() {
			if (m_quests == null) {
				m_quests = new List<game_quest>();
				foreach (GvoWorldInfo.Info i in m_db.World.World) {
					int count = i.GetCount(GvoWorldInfo.Info.GroupIndex._14);
					for (int k = 0; k < count; k++) {
						GvoWorldInfo.Info.Group.Data d = i.GetData(GvoWorldInfo.Info.GroupIndex._14, k);
						m_quests.Add(new game_quest() { name = d.Name, id = d.PageId, place = i.Name, price = d.Price, via = d.Via });
					}
				}
			}
		}
		private game_quest FindGameQuest(gvo_screen_reader.quest_text q) {
			load_quests();
			// 이름이 같은 것이 먼저. 글자를 잘못 읽었으면 의뢰 내용이 비슷한 것
			List<game_quest> list = m_quests.FindAll(delegate(game_quest x) { return quest_key(x.name) == quest_key(q.name); });
			if (list.Count == 0) list = m_quests;
			// 같은 퀘스트를 주는 도시가 여럿이면 지금 있는 도시의 것
			List<game_quest> here = list.FindAll(delegate(game_quest x) { return (x.place == m_game_city) || ((x.place.Length >= 2) && q.office.StartsWith(x.place.Replace(" ", ""), StringComparison.Ordinal)); });
			if (here.Count > 0) list = here;
			if ((list.Count == 1) && !ReferenceEquals(list, m_quests)) return list[0];
			List<string> docs = new List<string>();
			foreach (game_quest x in list) {
				string t = game_details.GetById(game_details.KIND_QUEST, x.id) ?? "";
				int at = t.IndexOf("[의뢰 내용]", StringComparison.Ordinal);
				t = (at < 0) ? "" : t.Substring(at + 7);
				at = t.IndexOf("\n[", StringComparison.Ordinal);
				docs.Add((at < 0) ? t : t.Substring(0, at));
			}
			int no = (q.body.Length >= 8) ? gvo_screen_reader.MatchDocument(q.body, docs) : -1;
			if (no >= 0) return list[no];
			return (quest_key(list[0].name) == quest_key(q.name)) ? list[0] : null;
		}
		static private string quest_key(string s) {
			System.Text.StringBuilder r = new System.Text.StringBuilder();
			foreach (char c in s) if (Char.IsLetterOrDigit(c)) r.Append(c);
			return r.ToString();
		}
		// 게임에서 본 퀘스트를 항해 계획에 넣는다
		public void PlanGameQuest(ship_state ship) {
			game_quest q = ship.quest;
			if (SelectedShip != ship) SelectShip(ship.slot);		// 그 배의 계획에 넣고 보인다
			add_voyage_quest(q.name, voyage_plan.KIND_QUEST, q.id, q.place, q.price, false);
		}
		// 희귀 교역 물품: 설명으로 이름을 찾아 파는 곳과 함께 알린다
		private void read_rare(gvo_screen_reader.rare_goods rare) {
			List<ItemDatabaseCustom.Data> goods = new List<ItemDatabaseCustom.Data>();
			List<string> docs = new List<string>();
			// 먼저 알려진 희귀 교역품(guide/88_rare_goods.xml)에서만 찾고, 없으면 모든 교역품에서 찾는다
			game_info.category list = m_db.GameInfo.categories.Find(delegate(game_info.category c) { return c.name == "희귀 교역품"; });
			if (list != null) {
				foreach (game_info.point p in list.points) {
					ItemDatabaseCustom.Data d = m_db.ItemDatabase.Find(p.name) as ItemDatabaseCustom.Data;
					if (d == null) continue;
					goods.Add(d);
					docs.Add(d.Document);
				}
			}
			int no = gvo_screen_reader.MatchDocument(rare.text, docs);
			if (no < 0) {
				goods.Clear();
				docs.Clear();
				foreach (ItemDatabaseCustom.Data d in m_db.ItemDatabase) {
					if (d.TypeGroup != ItemDatabase.TypeGroup.Trade) continue;
					goods.Add(d);
					docs.Add(d.Document);
				}
				no = gvo_screen_reader.MatchDocument(rare.text, docs);
			}
			string head = "희귀 교역품" + ((m_game_city != "") ? "(" + m_game_city + ")" : "") + ": ";
			if (no < 0) {
				add_toast(head + "이름을 찾지 못함" + ((rare.type != "") ? " (" + rare.type + ")" : ""), TOAST_PRICE);
				return;
			}
			m_screen_reader.SavePicture(goods[no].Name, rare.picture);
			string shops = "";
			int n = 0;
			foreach (GvoWorldInfo.Info i in m_db.World.World) {
				int count = i.GetCount(GvoWorldInfo.Info.GroupIndex._0);
				for (int k = 0; k < count; k++) {
					if (i.GetData(GvoWorldInfo.Info.GroupIndex._0, k).Name != goods[no].Name) continue;
					if (n++ < 3) shops += ((shops != "") ? ", " : "") + i.Name;
					break;
				}
			}
			game_info.point info = (list == null) ? null : list.points.Find(delegate(game_info.point p) { return p.name == goods[no].Name; });
			if ((n == 0) && (info != null)) add_toast(head + goods[no].Name + " · " + info.note, TOAST_PRICE);
			else add_toast(head + goods[no].Name + ((n > 0) ? " · " + shops + ((n > 3) ? " 외 " + (n - 3).ToString() + "곳" : "") : ""), TOAST_PRICE);
		}
		private void read_buy_rows(List<gvo_screen_reader.trade_row> rows) {
			m_cur.trade_batch++;
			if ((rows.Count > 0) && rows[0].is_sell) {
				read_sell_rows(rows);
				return;
			}
			bool is_buy = (rows.Count > 0) && rows[0].is_buy;
			rows.RemoveAll(delegate(gvo_screen_reader.trade_row r) { return r.percent <= 0; });		// 말로 된 시세("보통가")로는 100% 가격을 셈할 수 없다
			GvoWorldInfo.Info info = m_db.World.FindInfo(m_game_city);
			string head = "구입 창 " + rows.Count.ToString() + "줄 읽음 (" + DateTime.Now.ToString("HH:mm:ss") + "): ";
			int matched = (info != null) ? match_buy_rows(info, rows, true) : 0;
			if (matched > 0) {
				gvo_screen_reader.SetTradeStatus(head + info.Name + " 의 품목 " + matched.ToString() + "개를 기록");
				add_toast(info.Name + " 구입 시세 " + matched.ToString() + "개", TOAST_PRICE);
				return;
			}
			// 도시를 모르거나(구입 창이 도시 이름 줄을 가린다) 맞지 않으면, 줄이 가장 많이 맞는 도시를 찾는다.
			// 세 줄 이상 맞고 그런 도시가 하나뿐일 때만 쓴다
			// 제목을 "구입"으로 읽은 때만 한다. 가진 물품의 창이면 그것을 파는 먼 도시로 안다(칼리아리에서 암보이나로 바뀌었다, 2026-12-31)
			if (!is_buy) {
				gvo_screen_reader.SetTradeStatus(head + "구입 창인지 확인하지 못해 기록하지 않음");
				return;
			}
			GvoWorldInfo.Info best = null;
			int best_n = 0;
			bool is_tie = false;
			foreach (GvoWorldInfo.Info i in m_db.World.World) {
				if (i.InfoType != GvoWorldInfo.InfoType.City) continue;
				int n = match_buy_rows(i, rows, false);
				if (n > best_n) { best_n = n; best = i; is_tie = false; }
				else if ((n == best_n) && (n > 0)) is_tie = true;
			}
			if ((best == null) || (best_n < 3) || is_tie) {
				gvo_screen_reader.SetTradeStatus(head + "어느 도시의 품목인지 맞추지 못함"
					+ ((best != null) ? " (가장 비슷한 곳 " + best.Name + " " + best_n.ToString() + "개" + (is_tie ? ", 같은 곳이 더 있음" : "") + ")" : ""));
				return;
			}
			m_game_city = best.Name;
			m_where_sea = "";		// 품목으로 도시를 알아냈다. 바다가 아니다
			match_buy_rows(best, rows, true);
			gvo_screen_reader.SetTradeStatus(head + best.Name + " 의 품목 " + best_n.ToString() + "개를 기록");
			add_toast(best.Name + " 구입 시세 " + best_n.ToString() + "개", TOAST_PRICE);
		}
		private string[] m_trade_types = null;
		private void read_market_talk(gvo_screen_reader.market_talk t) {
			GvoWorldInfo.Info info = m_db.World.FindInfo(m_game_city);
			if ((info == null) || (info.InfoType != GvoWorldInfo.InfoType.City)) return;
			if (m_trade_types == null) {
				List<string> types = new List<string>();
				foreach (ItemDatabaseCustom.Data d in m_db.ItemDatabase) {
					if ((d.TypeGroup == ItemDatabase.TypeGroup.Trade) && !types.Contains(d.Type)) types.Add(d.Type);
				}
				m_trade_types = types.ToArray();
			}
			string category = gvo_screen_reader.MatchName(t.category, m_trade_types);
			market_state.state st;
			if ((category == null) || !market_state.TryParseState(t.word, out st)) return;
			m_db.MarketStateOf(m_cur.Profile.server).Set(info.Name, category, st);
			add_toast(info.Name + " " + category + " " + market_state.GetName(st), TOAST_STATE);
			m_lib.device.SetMustDrawFlag();
			if (m_lib.setting.discord_enable && (m_discord != null)) {
				m_discord.Report(discord_share.KIND_MARKET, GvoWorldInfo.GetServerString(m_cur.Profile.server), info.Name, category, market_state.GetName(st));
			}
		}
		// 매각 창의 줄. 이름이 교역품 이름으로 읽힌 줄만 기록한다(가격으로는 어느 품목인지 알 수 없다).
		// 도시는 창을 열기 전에 읽은 도시다(매각 창이 도시 이름 줄을 가린다)
		private string[] m_trade_names = null;
		// 교역소 "시세" 창의 인근 도시 시세. 도시가 화면에 적혀 있으므로 지금 있는 도시를 몰라도 기록한다
		private void read_nearby_rows(List<gvo_screen_reader.trade_row> rows) {
			string text = "";
			foreach (gvo_screen_reader.trade_row r in rows) {
				if (r.city == "") continue;
				report_price(r.city, r.name, true, 0, r.percent, (market_price.trend)r.trend);
				text += ((text != "") ? ", " : r.name + " ") + r.city + " " + r.percent.ToString() + "%";
			}
			if (text == "") return;
			string near = "";
			foreach (gvo_screen_reader.trade_row r in rows) if (r.city != "") near += ((near != "") ? " · " : r.name + "  ") + r.city + " " + trade_text(r.percent, r.grade, (market_price.trend)r.trend);
			m_cur.trade_near = near;
			add_toast("인근 도시: " + text, TOAST_PRICE);
			m_item_window.RefreshList();
			m_lib.device.SetMustDrawFlag();
		}
		private void read_sell_rows(List<gvo_screen_reader.trade_row> rows) {
			string head = "매각 창 " + rows.Count.ToString() + "줄 읽음 (" + DateTime.Now.ToString("HH:mm:ss") + "): ";
			read_nearby_rows(rows);
			GvoWorldInfo.Info info = m_db.World.FindInfo(m_game_city);
			if ((info == null) || (info.InfoType != GvoWorldInfo.InfoType.City)) {
				gvo_screen_reader.SetTradeStatus(head + "어느 도시인지 몰라 기록하지 않음 (창을 닫았다가 다시 열어 주세요)");
				return;
			}
			if (m_trade_names == null) {
				List<string> names = new List<string>();
				foreach (ItemDatabaseCustom.Data d in m_db.ItemDatabase) {
					if ((d.TypeGroup == ItemDatabase.TypeGroup.Trade) && !names.Contains(d.Name)) names.Add(d.Name);
				}
				m_trade_names = names.ToArray();
			}
			int n = 0;
			string text = "";
			foreach (gvo_screen_reader.trade_row r in rows) {
				if ((r.name == "") || (r.city != "")) continue;
				string item = gvo_screen_reader.MatchName(r.name, m_trade_names);
				if (item == null) continue;
				report_price(info.Name, item, true, r.price, r.percent, (market_price.trend)r.trend, r.grade);
				text += ((n > 0) ? ", " : "") + item + " " + ((r.percent > 0) ? r.percent.ToString() + "%" : r.grade);
				n++;
			}
			gvo_screen_reader.SetTradeStatus(head + ((n > 0) ? info.Name + " 의 품목 " + n.ToString() + "개를 기록" : "이름을 읽은 줄이 없음"));
			if (n > 0) {
				add_toast(info.Name + " 매각: " + text, TOAST_PRICE);
				m_item_window.RefreshList();
				m_lib.device.SetMustDrawFlag();
			}
		}

		/*-------------------------------------------------------------------------
		 알림(토스트). 게임 화면에서 무엇을 읽었는지 지도 아래쪽에 잠깐 보인다(사용자 요청 2026-12-25)
		 같은 글은 1분 안에 다시 띄우지 않는다
		---------------------------------------------------------------------------*/
		private class toast { public string text; public DateTime time; }
		private List<toast> m_toasts = new List<toast>();
		private Dictionary<string, DateTime> m_toast_last = new Dictionary<string, DateTime>();
		private const double TOAST_SECONDS = 5;
		// kind: 알림의 종류(GlobalSettings.toast_mask 의 비트). 0 은 사용자가 직접 한 일의 응답이라 늘 띄운다
		private const int TOAST_WHERE = 1, TOAST_DOMAIN = 2, TOAST_PRICE = 4, TOAST_STATE = 8, TOAST_BUILD = 16, TOAST_SHARED = 32, TOAST_SEA = 64, TOAST_BATTLE = 128;
		private const int TOAST_ALWAYS = -1;		// 알림을 꺼 두어도 띄운다(사용자가 맞춰 둔 타이머)
		private string m_toast_tag = "";		// 두 캐릭터를 함께 할 때 누구의 일인지("2P ")
		private void add_toast(string text, int kind = 0, GvoWorldInfo.Server server = GvoWorldInfo.Server.Unknown, string hud_more = "") {
			if ((kind > 0) && ((m_lib.setting.toast_mask & kind) == 0)) return;
			string news = text;
			// 어느 서버의 일인지 함께 적는다(서버 설정이 틀렸으면 여기서 알아챈다. 사용자 요청 2026-12-25)
			text = m_toast_tag + text;
			text = "[" + GvoWorldInfo.GetServerString((server != GvoWorldInfo.Server.Unknown) ? server : (m_toast_tag != "") ? m_cur.Profile.server : m_lib.setting.server) + "] " + text;
			DateTime last;
			if (m_toast_last.TryGetValue(text, out last) && ((DateTime.Now - last).TotalSeconds < 60)) return;
			m_toast_last[text] = DateTime.Now;
			add_hud_news(news, kind, hud_more);
			if ((kind != TOAST_ALWAYS) && !m_lib.setting.show_toast) return;
			toast t = new toast();
			t.text = text;
			t.time = DateTime.Now;
			m_toasts.Add(t);
			if (m_toasts.Count > 4) m_toasts.RemoveAt(0);
			m_lib.device.SetMustDrawFlag();
		}
		/*-------------------------------------------------------------------------
		 게임 창 위 안내에도 띄울 소식(사용자 요청 2026-12-31): 해역 변동, 폭락·폭등, 남만무역, 조선, 동맹국,
		 타이머, 이벤트, 함대, 지도 저장, 침몰선. 누구의 일인지 정해져 있으면(m_toast_tag) 그 창에만 띄운다
		---------------------------------------------------------------------------*/
		private class hud_news { public string text, more; public DateTime time; public string[] lines; }		// lines 가 있으면 도착 알림
		private List<hud_news>[] m_hud_news = new List<hud_news>[] { new List<hud_news>(), new List<hud_news>() };
		private DateTime[] m_hud_news_time = new DateTime[2];		// 맨 앞의 소식을 띄운 때
		private string[][] m_hud_shown = new string[2][];
		private const double HUD_NEWS_WAIT = 120;		// 볼 수 없는 동안 이만큼(초) 지난 소식은 버린다
		private void add_hud_news(string text, int kind, string more) {
			if (!m_lib.setting.show_hud) return;
			if ((kind == 0) || (kind == TOAST_PRICE) || (kind == TOAST_SHARED)) return;		// 직접 한 일의 응답, 시세(따로 보인다), 공유받은 것
			if (text.StartsWith("퀘스트: ") && !text.EndsWith("찾지 못함)")) return;		// 의뢰 창 위에 이미 보였다
			if (text.StartsWith("도착: ")) return;		// add_hud_arrive 가 따로 띄운다
			if (text.StartsWith("게임 화면: ") || text.EndsWith("(해역 정보)")) return;		// 입항은 따로 보인다. 해역 정보는 한꺼번에 여럿이 온다
			foreach (ship_state ship in m_ships) {
				if ((ship.client == null) || ((m_toast_tag != "") && (ship != m_cur))) continue;
				List<hud_news> list = m_hud_news[ship.slot];
				list.Add(new hud_news() { text = text, more = more, time = DateTime.Now });
				if (list.Count > 3) { list.RemoveAt(0); m_hud_news_time[ship.slot] = DateTime.MinValue; }
			}
		}
		/*-------------------------------------------------------------------------
		 도착 알림(사용자 요청 2027-01-01: 거리만 보이지 말고 도착하면 HUD 로 띄워야 안다)
		 바다의 찾는 자리에 왔을 때, 항구에 들어갈 수 있게 됐을 때, 도시에 들어왔을 때. 다른 소식보다 먼저, 더 오래 보인다
		---------------------------------------------------------------------------*/
		private const double HUD_ARRIVE_MS = 10000;
		private void add_hud_arrive(ship_state ship, string title, string todo, string more = "") {
			if (!m_lib.setting.show_hud || (ship.client == null)) return;
			List<hud_news> list = m_hud_news[ship.slot];
			list.RemoveAll(delegate(hud_news n) { return n.lines != null; });
			list.Insert(0, new hud_news() { text = title, more = "", time = DateTime.Now, lines = (todo == "") ? new string[] { title } : (more == "") ? new string[] { title, voyage_plan.NOW + todo } : new string[] { title, voyage_plan.NOW + todo, more } });
			m_hud_news_time[ship.slot] = DateTime.MinValue;
		}
		// 항구에 들어갈 수 있는 거리에 처음 들어왔다. 함대면 따라오는 배에도 띄운다
		private void check_enter(ship_state ship, float dist) {
			Point goal = m_route_planner.Goal;
			if (dist > 60) ship.enter_at = Point.Empty;
			if (!is_goal_port || (to_port(dist) > 0) || (ship.enter_at == goal)) return;
			ship.enter_at = goal;
			voyage_plan.stop s = m_voyage_ports[0];
			string todo = ((s.note == "") || (s.note == voyage_plan.TAKE_QUEST)) ? "" : (s.IsWalk ? voyage_plan.WalkText(s, "") + "  " : "") + s.FirstNote;
			foreach (ship_state o in m_ships) if (lead_of(o) == ship) add_hud_arrive(o, "입항 가능   ·   " + m_route_planner.Destination, todo);
		}
		// 지금 띄울 소식. 없으면 null. is_seen 은 앞서 정한 "볼 수 있는가"
		private string[] get_hud_news(int i, bool is_seen) {
			List<hud_news> list = m_hud_news[i];
			while (list.Count > 0) {
				bool is_started = m_hud_news_time[i] != DateTime.MinValue;
				if (is_started ? ((DateTime.Now - m_hud_news_time[i]).TotalMilliseconds < ((list[0].lines != null) ? HUD_ARRIVE_MS : HUD_PAGE_MS)) : ((DateTime.Now - list[0].time).TotalSeconds < HUD_NEWS_WAIT)) {
					if (!is_started && is_seen) m_hud_news_time[i] = DateTime.Now;
					if (list[0].lines != null) return list[0].lines;
					int p = list[0].text.IndexOf(": ");
					List<string> lines = new List<string>((p > 0) ? new string[] { list[0].text.Substring(0, p), list[0].text.Substring(p + 2) } : new string[] { list[0].text });
					if (list[0].more != "") lines.Add(list[0].more);
					return lines.ToArray();
				}
				list.RemoveAt(0);
				m_hud_news_time[i] = DateTime.MinValue;
			}
			return null;
		}
		// 올린 사람의 서버 고치기 창
		private void do_discord_fix_dlg() {
			string[] servers = new string[] {
				GvoWorldInfo.GetServerString(GvoWorldInfo.Server.Helene),
				GvoWorldInfo.GetServerString(GvoWorldInfo.Server.Polaris),
				GvoWorldInfo.GetServerString(GvoWorldInfo.Server.Eirene) };
			List<discord_share.entry> others = (m_discord != null) ? m_discord.GetOthers() : new List<discord_share.entry>();
			using (discord_fix_form dlg = new discord_fix_form(m_lib.setting, others, servers)) {
				if (dlg.ShowDialog(this) != DialogResult.OK) return;
				bool is_changed = false;
				foreach (KeyValuePair<string, string> f in dlg.Fixes) {
					if (m_lib.setting.GetServerFix(f.Key) == (f.Value ?? "")) continue;
					m_lib.setting.SetServerFix(f.Key, f.Value);
					foreach (GvoWorldInfo.Server v in def.SERVERS) m_db.MarketPriceOf(v).RemoveSource(f.Key);		// 잘못 들어온 시세는 지우고 아래에서 다시 받는다
					is_changed = true;
				}
				if (!is_changed) return;
				if (m_discord != null) m_discord.Requeue();
				m_item_window.RefreshList();
				m_lib.device.SetMustDrawFlag();
			}
		}
		// 서버와 지금 있는 곳(도시, 바다에서는 해역). 게임 화면에서 읽은 값이고 오른쪽 아래 정보 창에 나온다
		private string get_where_text(ship_state ship, out Color color) {
			ship = GetPlaceShip(ship);
			string where = ship.sea;		// update_ships 가 측량 좌표로 정한다
			// 측량 좌표는 읽혔다 안 읽혔다 한다. 잠깐 못 읽었다고 글을 지우면 깜빡인다(사용자 지적 2026-12-26).
			// 새 값(다른 해역, 또는 도시 이름 줄)이 들어올 때까지 마지막 값을 그대로 둔다(사용자 결정 2026-12-26: 빈 값은 기존 값 유지)
			// 색으로 종류를 구분한다(사용자 요청 2026-12-26): 바다 하늘색, 도시 흰색, 상륙지·교외 등 주황
			if (where != "") {
				color = Color.FromArgb(255, 130, 200, 255);
				return where;
			}
			where = (ship.field != "") ? ship.field : ship.city;
			GvoWorldInfo.Info here = (where != "") ? m_db.World.FindInfo(where) : null;
			bool is_city = (here == null) || (here.InfoType == GvoWorldInfo.InfoType.City) || (here.InfoType == GvoWorldInfo.InfoType.InlandCity)
							|| (here.InfoType == GvoWorldInfo.InfoType.GuildCity) || (here.InfoType == GvoWorldInfo.InfoType.VirtualCity);
			color = is_city ? Color.White : Color.FromArgb(255, 255, 180, 90);
			return where;
		}
		private void draw_toasts() {
			if (m_toasts.Count <= 0) return;
			m_toasts.RemoveAll(delegate(toast t) { return (DateTime.Now - t.time).TotalSeconds > TOAST_SECONDS; });
			float dpi = Useful.GetDpiRatio();
			Vector2 client = m_lib.device.client_size;
			int pad = (int)(8 * dpi);
			int y = (int)client.Y - (int)(70 * dpi);
			for (int i = m_toasts.Count - 1; i >= 0; i--) {
				Rectangle r = m_lib.device.MeasureText(font_type.ui, m_toasts[i].text, Color.White);
				int w = r.Width + pad * 2, h = r.Height + pad;
				int x = ((int)client.X - w) / 2;
				y -= h + (int)(4 * dpi);
				m_lib.device.DrawFillRect(new Vector3(x, y, 0.01f), new Vector2(w, h), Color.FromArgb(225, 30, 40, 60).ToArgb());
				m_lib.device.DrawLineRect(new Vector3(x, y, 0.01f), new Vector2(w, h), Color.FromArgb(255, 255, 210, 90).ToArgb());
				m_lib.device.DrawText(font_type.ui, m_toasts[i].text, x + pad, y + pad / 2, Color.White);
			}
			m_lib.device.SetMustDrawFlag();		// 사라질 때까지 다시 그린다
		}
		// 맞은 줄 수를 돌려준다(구입 창으로 볼 수 없으면 0). is_apply 면 시세로 기록한다
		private int match_buy_rows(GvoWorldInfo.Info info, List<gvo_screen_reader.trade_row> rows, bool is_apply) {
			if (info.InfoType != GvoWorldInfo.InfoType.City) return 0;
			List<string> names = new List<string>();
			List<int> bases = new List<int>();
			List<string> no_price = new List<string>();		// 가격 자료가 없는 품목(이름으로만 맞추고, 본 값으로 100% 가격을 채운다)
			int count = info.GetCount(GvoWorldInfo.Info.GroupIndex._0);
			for (int i = 0; i < count; i++) {
				GvoWorldInfo.Info.Group.Data d = info.GetData(GvoWorldInfo.Info.GroupIndex._0, i);
				int p;
				if (!Int32.TryParse(d.Tag2, out p) || (p <= 0) || d.IsLearnedPrice) { no_price.Add(d.Name); continue; }
				names.Add(d.Name);
				bases.Add(p);
			}
			if (names.Count <= 0) return 0;
			string[] name_array = names.ToArray();

			// 배율 후보마다 맞는 줄을 세어 가장 많이 맞는 것을 고른다
			double best_ratio = 0;
			int best_count = 0;
			int[] best_match = null;
			foreach (gvo_screen_reader.trade_row r0 in rows) {
				for (int b0 = 0; b0 < bases.Count; b0++) {
					double ratio = r0.price * 100.0 / r0.percent / bases[b0];
					if ((ratio < 0.7) || (ratio > 1.3)) continue;
					int[] match = new int[rows.Count];
					int n = 0;
					for (int i = 0; i < rows.Count; i++) {
						match[i] = -1;
						double implied = rows[i].price * 100.0 / rows[i].percent / ratio;
						double best = 0.03;
						for (int b = 0; b < bases.Count; b++) {
							double diff = Math.Abs(implied / bases[b] - 1);
							if (diff < best) { best = diff; match[i] = b; }
						}
						// 이름이 이 도시의 품목으로 읽혔으면 가격이 안 맞아도 그 품목이다
						// (앱의 100% 가격이 낡은 품목이 있다. 리스본의 도자기는 앱 1252, 게임 약 1320)
						string by_name = (rows[i].name != "") ? gvo_screen_reader.MatchName(rows[i].name, name_array) : null;
						if (by_name != null) match[i] = names.IndexOf(by_name);
						if (match[i] < 0) continue;
						n++;
					}
					if ((n > best_count) || ((n == best_count) && (Math.Abs(ratio - 1) < Math.Abs(best_ratio - 1)))) {
						best_count = n; best_ratio = ratio; best_match = match;
					}
				}
			}
			// 두 줄 이상 맞아야 구입 창으로 본다(매각 창·인근 도시 시세와 가르기 위해)
			if ((best_match == null) || (best_count < 2) || (best_count * 2 < rows.Count)) return 0;
			if (!is_apply) return best_count;

			// 남은 줄(이름도 안 읽히고 가격도 안 맞는 줄): 다른 줄이 차지하지 않은 품목 가운데 10% 안에 드는 것이
			// 하나뿐이면 그 품목으로 본다(100% 가격이 조금 낡은 품목)
			for (int i = 0; i < rows.Count; i++) {
				if (best_match[i] >= 0) continue;
				double implied = rows[i].price * 100.0 / rows[i].percent / best_ratio;
				int found = -1, found_count = 0;
				for (int b = 0; b < bases.Count; b++) {
					if (Array.IndexOf(best_match, b) >= 0) continue;
					if (Math.Abs(implied / bases[b] - 1) >= 0.10) continue;
					found = b;
					found_count++;
				}
				if (found_count == 1) best_match[i] = found;
			}

			if (m_buy_city != info.Name) { m_buy_city = info.Name; m_buy_ratio = 0; }
			if (best_ratio > m_buy_ratio) m_buy_ratio = best_ratio;
			// 가격은 읽은 그대로 적는다. 깎은 값이면 되돌리던 셈은 뺐다(사용자 지적 2027-01-01): 배율은 보이는 줄이 바뀔 때마다
			// 기본 가격의 어긋남만큼 2~3% 흔들리는데 그것을 깎은 것으로 알고 화승총 1,880 을 1,934 로 적었다
			// 관세가 붙는 도시면 "기본 가격보다 얼마 더 내는가"가 내 관세율이다(깎기 전의 배율로)
			if (info.IsTax && (m_buy_ratio > 0.99) && (m_buy_ratio < 1.25)) {
				int seen = Math.Max(0, (int)Math.Round((m_buy_ratio - 1) * 1000));
				if (seen != m_lib.setting.tax_rate_seen) {
					m_lib.setting.tax_rate_seen = seen;
					apply_tax_rate();
					m_db.World.SetServerAndCountry(m_lib.setting.ViewServer, m_lib.setting.country);
				}
			}
			// 가격 자료가 없는 품목: 이름이 읽혔으면 시세를 기록하고, 본 값에서 100% 가격을 구해 채운다
			for (int i = 0; (i < rows.Count) && (no_price.Count > 0); i++) {
				if ((best_match[i] >= 0) || (rows[i].name == "")) continue;
				string np = gvo_screen_reader.MatchName(rows[i].name, no_price.ToArray());
				if (np == null) continue;
				int price = rows[i].price;
				report_price(info.Name, np, false, price, rows[i].percent, (market_price.trend)rows[i].trend);
				m_db.LearnedPrice.Set(info, np, (int)Math.Round(price * 100.0 / rows[i].percent / best_ratio));
			}
			for (int i = 0; i < rows.Count; i++) {
				if (best_match[i] < 0) continue;
				report_price(info.Name, names[best_match[i]], false, rows[i].price, rows[i].percent, (market_price.trend)rows[i].trend);
			}
			m_item_window.RefreshList();
			m_lib.device.SetMustDrawFlag();
			return best_count;
		}
		static private string trade_text(int percent, string grade, market_price.trend tr) {
			return ((percent > 0) ? percent.ToString() + "%" : (grade != "") ? grade : "보통가") + ((tr == market_price.trend.up) ? "↑" : (tr == market_price.trend.down) ? "↓" : (tr == market_price.trend.flat) ? "→" : "");
		}
		// 교역 창이 떠 있는 동안 게임 창 위에 보일 글: 살 만한 것(팔 만한 것), 그 밖에 읽은 것, 인근 도시
		private const int TRADE_GOODS = 4, TRADE_OTHERS = 5;
		private string[] get_trade_lines(ship_state ship) {
			List<string> r = new List<string>();
			if (ship.trades.Count > 0) {
				List<KeyValuePair<int, string>> good = new List<KeyValuePair<int, string>>();
				List<string> picked = new List<string>(), others = new List<string>();
				foreach (ship_state.trade_seen t in ship.trades) {
					string where, text = (m_watch_prices.IsPicked(t.name) ? "★" : "") + t.name + " " + t.text;
					if (m_watch_prices.IsGood(m_db.MarketPriceOf(ship.Profile.server), ship.trade_city, t.name, ship.trade_is_sell, t.percent, out where))
						good.Add(new KeyValuePair<int, string>(ship.trade_is_sell ? -t.percent : t.percent, text + ((where != "") ? " (" + where + "에 팔림)" : "")));
					else (text.StartsWith("★") ? picked : others).Add(text);
				}
				good.Sort(delegate(KeyValuePair<int, string> a, KeyValuePair<int, string> b) { return a.Key - b.Key; });
				picked.AddRange(others);
				string head = ship.trade_is_sell ? game_hud.GOOD_SELL : game_hud.GOOD_BUY;
				r.Add(ship.trade_city + (ship.trade_is_sell ? " 매각" : " 구입") + " 시세   ·   읽은 것 " + ship.trades.Count.ToString() + "개");
				if (good.Count == 0) r.Add(head.Trim() + " 것 없음");
				else r.Add(head + String.Join(" · ", good.GetRange(0, Math.Min(TRADE_GOODS, good.Count)).ConvertAll(delegate(KeyValuePair<int, string> k) { return k.Value; }).ToArray()) + ((good.Count > TRADE_GOODS) ? "  외 " + (good.Count - TRADE_GOODS).ToString() + "개" : ""));
				if (picked.Count > 0) r.Add("그 밖  " + String.Join(" · ", picked.GetRange(0, Math.Min(TRADE_OTHERS, picked.Count)).ToArray()) + ((picked.Count > TRADE_OTHERS) ? "  외 " + (picked.Count - TRADE_OTHERS).ToString() + "개" : ""));
			}
			if (ship.trade_near != "") r.Add("인근  " + ship.trade_near);
			return r.ToArray();
		}
		// 내가 읽은 시세를 기록하고 공유에 넣는다(화면 읽기가 부른다)
		private void report_price(string city, string item, bool is_sell, int price, int percent, market_price.trend tr, string grade = "") {
			string country = GvoWorldInfo.GetCountryString((m_cur.Profile.country != GvoWorldInfo.Country.Unknown) ? m_cur.Profile.country : m_lib.setting.country);
			if (city == m_game_city) {
				if ((m_cur.trade_city != city) || (m_cur.trade_is_sell != is_sell)) { m_cur.trade_city = city; m_cur.trade_is_sell = is_sell; m_cur.trades.Clear(); }
				m_cur.trades.RemoveAll(delegate(ship_state.trade_seen t) { return t.name == item; });
				int at = m_cur.trades.FindIndex(delegate(ship_state.trade_seen t) { return t.batch != m_cur.trade_batch; });
				m_cur.trades.Insert((at < 0) ? m_cur.trades.Count : at, new ship_state.trade_seen() { name = item, text = trade_text(percent, grade, tr), percent = percent, batch = m_cur.trade_batch });
			}
			m_db.MarketPriceOf(m_cur.Profile.server).Set(city, item, is_sell, price, percent, tr, DateTime.Now, "", country, grade);
			if (!m_lib.setting.discord_enable || (m_discord == null)) return;
			m_discord.Report(discord_share.KIND_PRICE, GvoWorldInfo.GetServerString(m_cur.Profile.server), city, item + "|" + (is_sell ? "매각" : "매입"),
								market_price.ToShareValue(price, percent, tr, country, grade));
		}
		private void show_discord_form() {
			GlobalSettings s = m_lib.setting;
			using (discord_form dlg = new discord_form(s, m_discord, this.Font)) {
				if (dlg.ShowDialog(this) != DialogResult.OK) return;
				s.discord_webhook = dlg.Webhook;
				if (dlg.UserId != "") s.discord_user_id = dlg.UserId;
				s.discord_post_text = dlg.PostText;
				s.discord_send = dlg.Send;
				s.discord_receive = dlg.Receive;
				s.discord_auto = dlg.Auto;
				s.discord_enable = dlg.Enable;
			}
		}

		// 처음 보는 국기가 어느 나라인지 묻는다
		private void ask_flag(gvo_screen_reader.unknown_flag f) {
			float dpi = Useful.GetSystemDpiRatio();
			using (Form dlg = new Form()) {
				dlg.Text = "이 국기는 어느 나라입니까?";
				dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
				dlg.MaximizeBox = false;
				dlg.MinimizeBox = false;
				dlg.StartPosition = FormStartPosition.CenterParent;
				dlg.Font = this.Font;
				FlowLayoutPanel panel = new FlowLayoutPanel();
				panel.FlowDirection = FlowDirection.TopDown;
				panel.WrapContents = false;
				panel.AutoSize = true;
				panel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
				panel.Padding = new Padding((int)(10 * dpi));
				Label label = new Label();
				label.AutoSize = true;
				if (f.is_mine) label.Text = "게임 화면에서 내 캐릭터 이름 옆의 국기를 읽었습니다. 처음 보는 국기입니다.\n어느 나라인지 고르면 내 나라(관세 계산)를 자동으로 맞춥니다.";
				else label.Text = "게임 화면의 \"" + f.city + "\" 에서 처음 보는 동맹국 국기를 읽었습니다.\n어느 나라인지 고르면 다음부터는 자동으로 알아봅니다.";
				PictureBox pic = new PictureBox();
				pic.Image = f.image;
				pic.SizeMode = PictureBoxSizeMode.Zoom;
				pic.Size = new Size((int)(96 * dpi), (int)(64 * dpi));
				pic.Margin = new Padding(0, (int)(8 * dpi), 0, (int)(8 * dpi));
				panel.Controls.Add(label);
				panel.Controls.Add(pic);
				GvoWorldInfo.Country picked = GvoWorldInfo.Country.Unknown;
				foreach (GvoWorldInfo.Country c in Enum.GetValues(typeof(GvoWorldInfo.Country))) {
					if (c == GvoWorldInfo.Country.Unknown) continue;
					if ((int)c >= GvoWorldInfo.PLAYER_COUNTRY_COUNT) continue;	// 본거지·해적섬은 동맹국이 되지 않는다
					GvoWorldInfo.Country country = c;
					Button b = new Button();
					b.Text = GvoWorldInfo.GetCountryString(c);
					b.AutoSize = true;
					b.MinimumSize = new Size((int)(160 * dpi), 0);
					b.Click += delegate { picked = country; dlg.DialogResult = DialogResult.OK; };
					panel.Controls.Add(b);
				}
				bool is_other = false;
				Button other = new Button();
				other.Text = "그 밖의 나라 (제노바·러시아·스웨덴 등)";
				other.AutoSize = true;
				other.MinimumSize = new Size((int)(160 * dpi), 0);
				other.Click += delegate { is_other = true; dlg.DialogResult = DialogResult.OK; };
				panel.Controls.Add(other);
				Button skip = new Button();
				skip.Text = "모르겠음 (건너뛰기)";
				skip.AutoSize = true;
				skip.MinimumSize = new Size((int)(160 * dpi), 0);
				skip.DialogResult = DialogResult.Cancel;
				panel.Controls.Add(skip);
				dlg.Controls.Add(panel);
				dlg.AutoSize = true;
				dlg.AutoSizeMode = AutoSizeMode.GrowAndShrink;
				dlg.CancelButton = skip;
				if (dlg.ShowDialog(this) == DialogResult.OK) {
					if (is_other) m_screen_reader.LearnOtherFlag(f.image);
					else m_screen_reader.LearnFlag(f.image, picked);
				}
			}
		}

		private bool m_is_learned_applied;
		/*-------------------------------------------------------------------------
		 지도 그림을 바꾸면 그 지도의 표시 상태로 돌린다(지도별로 기억한다)
		---------------------------------------------------------------------------*/
		private MapIndex m_view_map = (MapIndex)(-1);
		private void update_map_view() {
			GlobalSettings s = m_lib.setting;
			if (m_view_map < MapIndex.Map1) {
				m_view_map = s.map;
				setting_form2.GameInfo = m_db.GameInfo;
				// 기억해 둔 것이 없는 지도는 모두 끈 것으로 시작한다
				if (String.IsNullOrEmpty(s.GetMapView(s.map))) {
					s.SetMapView(s.map, map_view.DefaultView());
					if (map_view.Apply(s.GetMapView(s.map), s, m_db.GameInfo) && s.is_mixed_info_names) s.req_update_map.Request();
					m_lib.device.SetMustDrawFlag();
				} else {
					// 기억해 둔 것이 있으면 그것대로(새로 생긴 항목의 값이 여기서 맞춰진다)
					map_view.Apply(s.GetMapView(s.map), s, m_db.GameInfo);
				}
				return;
			}
			if (s.map == m_view_map) return;
			// 떠나는 지도의 상태를 적어 두고, 새 지도의 것이 있으면 그것으로 돌린다
			s.SetMapView(m_view_map, map_view.Capture(s, m_db.GameInfo, map_view.HasNames(s.GetMapView(m_view_map))));
			m_view_map = s.map;
			if (String.IsNullOrEmpty(s.GetMapView(s.map))) s.SetMapView(s.map, map_view.DefaultView());
			if (map_view.Apply(s.GetMapView(s.map), s, m_db.GameInfo)) {
				if (s.is_mixed_info_names) s.req_update_map.Request();
				if ((m_game_info_form != null) && !m_game_info_form.IsDisposed) m_game_info_form.UpdateVisible();
			}
			m_lib.device.SetMustDrawFlag();
		}

		private void do_tasks() {
#if DEBUG_DRAW_CPU_BAR
			m_qpct.GetElapsedTime();
#endif

			// 확대, 축소가 멈췄으면 이름을 그 크기로 다시 만들어 그린다
			if (m_lib.nameTexture.IsDeferEnd()) m_lib.device.SetMustDrawFlag();
			if (!is_load) update_map_view();
			// 시세로 구한 100% 가격을 품목에 넣는다(품목 자료를 다 읽은 뒤 한 번)
			if (!m_is_learned_applied && !is_load) {
				m_is_learned_applied = true;
				m_db.LearnedPrice.ApplyAll(m_db.World);
			}

			//
			// 리퀘스트 실행
			//

			// 게임 화면에서 읽은 도시·동맹국
			do_screen_reader();
			auto_save();
			do_nation_rank();
			do_discord();

			// 검색 대화상자 표시
			// 시작 시 한 번만
			if (m_req_show_find_form.IsRequest()) {
				show_find_dialog();
				this.Activate();
			}
			// 항로도 목록 대화상자 표시
			// 시작 시 한 번만
			if (m_req_sea_routes_form.IsRequest()) {
				show_sea_routes_dialog();
				this.Activate();
			}
			// 새 버전 알림
			// 시작 시 한 번만
			string[] update_notice = null;
			lock (m_update_notice_sync) {
				update_notice = m_update_notice;
				m_update_notice = null;
			}
			if (update_notice != null) {
				check_update_result dlg = new check_update_result(update_notice);
				dlg.ShowDialog(this);
				dlg.Dispose();
			}

			// 첫 실행 안내
			// 한 번만
			if (smoke_option.show_linked != null) {
				// 화면 검증용: 관리 창에 연결을 띄우고 첫 줄을 고른다
				string linked = smoke_option.show_linked;
				smoke_option.show_linked = null;
				if (linked.StartsWith("바꾸기:")) {
					// 게임 창이 둘이 될 때까지 기다렸다가 1P·2P 를 바꾼다(화면 확인용). "바꾸기:20" 은 20초 뒤에
					int wait;
					int.TryParse(linked.Substring(4), out wait);
					System.Windows.Forms.Timer t = new System.Windows.Forms.Timer() { Interval = Math.Max(1, wait) * 1000 };
					t.Tick += delegate { t.Dispose(); ExecFunction(KeyFunction.swap_clients); };
					t.Start();
				} else if (linked.StartsWith("캐릭터:")) {
					ShowChars(this);
				} else if (linked.StartsWith("설정:")) {
					// "설정:번호" 는 설정 창의 그 쪽(화면 확인용. 창을 닫을 때까지 멈춘다)
					int page, tab;
					string[] nums = linked.Substring(3).Split(',');
					int.TryParse(nums[0], out page);
					if ((nums.Length > 1) && int.TryParse(nums[1], out tab)) setting_form2.SmokeTab = tab;
					do_setting_dlg((setting_form2.tab_index)page);
				} else if (linked.StartsWith("타이머:")) {
					// "타이머:" 는 타이머 창, "타이머:추가" 는 추가 창(화면 확인용. 창을 닫을 때까지 멈춘다)
					if (linked.EndsWith("추가")) using (timer_edit_form dlg = new timer_edit_form(m_db, null)) dlg.ShowDialog(this);
					else timer_form.Show(this, m_db);
				} else if (linked == "기록:내보내기") {
					ExportUserData(this);
				} else if (linked.StartsWith("기록:")) {
					ImportUserData(linked.Substring(3), this);
					if (IsRestartRequested) Close();		// "기록:파일" 은 가져오기 창(화면 확인용)
				} else if (linked.StartsWith("발견위치:")) {
					// "발견위치:파일" 은 모든 발견물의 자리를 찾아 파일로 적는다(확인용)
					List<string> spots = new List<string>();
					foreach (game_details.discovery d in game_details.GetDiscoveries()) {
						voyage_plan.stop s = m_voyage.FindDiscovery(d);
						spots.Add(d.kind + "\t" + d.key + "\t" + ((s == null) ? "-" : s.name + "\t" + s.note.Replace("\n", " | ")));
					}
					System.IO.File.WriteAllLines(linked.Substring(5), spots.ToArray());
				} else if (linked.StartsWith("공략위치:")) {
					// "공략위치:파일" 은 모든 퀘스트의 들를 곳을 파일로 적는다(확인용)
					List<string> steps = new List<string>();
					Dictionary<int, bool> seen = new Dictionary<int, bool>();
					foreach (GvoWorldInfo.Info i in m_db.World.World) for (int k = 0; k < i.GetCount(GvoWorldInfo.Info.GroupIndex._14); k++) {
						GvoWorldInfo.Info.Group.Data d = i.GetData(GvoWorldInfo.Info.GroupIndex._14, k);
						if (seen.ContainsKey(d.PageId)) continue;
						seen[d.PageId] = true;
						List<voyage_plan.stop> stops = m_voyage.FromQuest(d.Name, voyage_plan.KIND_QUEST, d.PageId, i.Name, d.Price, Point.Empty, false);
						if (stops != null) foreach (voyage_plan.stop s in stops) {
							// 좌표가 적힌 단계는 글로만 어림하면 얼마나 어긋나는지도 적는다
							Point rough;
							string sea = System.Text.RegularExpressions.Regex.Replace(s.name, @" ?\d+, \d+$", "");
							string guess = ((sea != "") && (sea != s.name)) ? m_voyage.FindRough(s.note, sea, out rough) + "\t" + (int)voyage_plan.Distance(rough, s.pos) : "\t";
							steps.Add(d.Name + "\t" + s.name + "\t" + s.pos.X + "\t" + s.pos.Y + "\t" + (s.is_sea ? "바다" : "") + "\t" + s.note.Replace("\n", " | ") + "\t" + guess);
						}
					}
					System.IO.File.WriteAllLines(linked.Substring(5), steps.ToArray());
				} else if (linked.StartsWith("항로시험:")) {
					m_route_planner.WriteTest(m_db, linked.Substring(5));
				} else if (linked.StartsWith("항로:")) {
					// "항로:출발>중계>도착" 은 항해 계획과 추천 항로(화면 확인용)
					string[] ends = linked.Substring(3).Split('>');
					GvoWorldInfo.Info a = m_db.World.FindInfo(ends[0]), b = (ends.Length > 1) ? m_db.World.FindInfo(ends[1]) : null;
					if ((a != null) && (b != null)) {
						m_voyage.Clear();
						m_voyage.SetStart(m_voyage.Make(a));
						for (int k = 1; k < ends.Length; k++) if (m_db.World.FindInfo(ends[k]) != null) m_voyage.AddQuest(new List<voyage_plan.stop> { m_voyage.Make(m_db.World.FindInfo(ends[k])) }, false);
						m_item_window.SetView(item_window.VIEW_SAIL);
						// 화면 확인용이라 출발지가 보이게 옮긴다
						m_lib.setting.centering_gpos = new Point(a.position.X * 4, a.position.Y * 4);
						m_lib.setting.req_centering_gpos.Request();
					}
				} else if (linked.StartsWith("게임퀘스트:")) {
					// "게임퀘스트:이름" 은 의뢰 창에서 그 퀘스트를 고른 것처럼(화면 확인용)
					// 쉼표 뒤의 것은 2P 의 것
					string[] two = linked.Substring(6).Split(',');
					for (int k = 0; (k < two.Length) && (k < m_ships.Length); k++) with_ship(m_ships[k], delegate { read_quest(new gvo_screen_reader.quest_text() { name = two[k] }); });
					m_item_window.SetView(item_window.VIEW_SAIL);
				} else if (linked.StartsWith("받은퀘스트:")) {
					// "받은퀘스트:이름,이름@목적지" 는 게임에서 그 퀘스트들을 받은 것처럼(화면 확인용)
					string[] t = linked.Substring(6).Split('@');
					if ((t.Length > 1) && (m_db.World.FindInfo(t[1]) != null)) m_voyage.SetGoal(m_voyage.Make(m_db.World.FindInfo(t[1])));
					foreach (string n in t[0].Split(',')) take_quest(FindGameQuest(new gvo_screen_reader.quest_text() { name = n }));
					m_item_window.SetView(item_window.VIEW_SAIL);
				} else if (linked.StartsWith("보물지도:")) {
					// "보물지도:번호,번호" 는 그 지도들을 읽은 것처럼. 뒤에 "@" 를 붙이면 첫 지도를 계획에 넣는다(화면 확인용. 실제 기록에 적힌다)
					foreach (string n in linked.Substring(5).TrimEnd('@').Split(',')) {
						int no;
						treasure_maps.map m = int.TryParse(n, out no) ? treasure_maps.FindId(no) : null;
						if (m == null) continue;
						see_treasure(new gvo_treasure_reader.item() { name = m.name, text = m.letters });
						if (linked.EndsWith("@") && !m_voyage.Stops.Exists(delegate(voyage_plan.stop s) { return s.kind == voyage_plan.KIND_MAP; })) PlanTreasure(SelectedShip, m);
					}
					m_item_window.SetView(item_window.VIEW_SAIL);
				} else if (linked.StartsWith("추천:")) {
					// "추천:도시[,보고 있는 퀘스트]" 는 그 도시에 있는 것처럼(화면 확인용)
					string[] t = linked.Substring(3).Split(',');
					m_game_city = t[0];
					m_where_sea = "";
					m_item_window.SetView(item_window.VIEW_SAIL);
				} else if (linked.StartsWith("남만:")) {
					// "남만:도시,품목" 은 어디서 사서 갈지 고르는 창(화면 확인용)
					string[] n = linked.Substring(3).Split(',');
					ShowNanbanRoute(n[0], (n.Length > 1) ? n[1] : "");
				} else if (linked.StartsWith("항해:")) {
					// "항해:퀘스트 이름" 은 그 퀘스트의 항해 계획(지금 고른 도시에서 출발). "항해:넣기" 는 장소 넣기 창, "항해:수단" 은 이동 수단 창(화면 확인용)
					string q = linked.Substring(3);
					if (q == "넣기") ShowVoyagePlaces();
					else if (q == "수단") ShowVoyageRides();
					else if (q.StartsWith("조사:")) {		// "항해:조사:해역"
						m_voyage.Clear();
						add_voyage_survey(q.Substring(3), true);
						if (m_voyage.Next != null) CenterMap(m_voyage.Next.pos);
					}
					else foreach (GvoWorldInfo.Info i in m_db.World.World) {
						for (int k = 0; k < i.GetCount(GvoWorldInfo.Info.GroupIndex._14); k++) {
							GvoWorldInfo.Info.Group.Data d = i.GetData(GvoWorldInfo.Info.GroupIndex._14, k);
							if ((d.Name != q) || m_voyage.HasQuest(q)) continue;
							add_voyage_quest(d.Name, voyage_plan.KIND_QUEST, d.PageId, i.Name, d.Price, true);
							CenterMap(m_voyage.Stops[0].pos);
						}
					}
				} else if (linked.StartsWith("관심:")) {
					// "관심:" 은 관심 품목 설정 창(화면 확인용). "관심:살"은 살 품목, "관심:키"는 키를 누르고 있는 것처럼
					if (linked == "관심:키") m_watch_prices.StartPeek(Keys.None);
					else if (linked == "관심:살") ShowWatchItems(watch_items_form.BUY);
					else if (linked == "관심:화남") {
						watch_items_form.TestMenu = true;
						ShowWatchItems((int)GvoWorldInfo.CulturalSphere.China);
					}
					else ShowWatchItems();
				} else if (linked.StartsWith("시세:")) {
					// "시세:품목" 은 그 품목의 시세를 지도에 말풍선으로(화면 확인용)
					show_price_bubbles(linked.Substring(3));
				} else if (linked.StartsWith("지도:")) {
					// "지도:장소" 는 그 장소의 필드·던전 지도 창
					ShowFieldMaps(linked.Substring(3));
				} else if (linked.StartsWith("침몰선:")) {
					if (m_wreck_map.List.Count > 0) ShowWreck(m_wreck_map.List[0]);
				} else if (linked.StartsWith("백과:")) {
					// "백과:묶음" 은 관리 창의 백과사전
					ShowLinked("");
					if (linked == "백과:누구") {		// 누구의 완료 표시인지 고르는 메뉴(화면 확인용)
						m_game_info_form.ShowCategory("사적");
						m_game_info_form.BeginInvoke(new MethodInvoker(m_game_info_form.ShowWhoMenu));
					} else m_game_info_form.ShowDict(linked.Substring(3));
					m_game_info_form.SelectFirstRow();
				} else if (linked.StartsWith("장소:")) {
					// "장소:이름,쪽" 은 그 장소를 도시 창에 열고 쪽(0 아이템 … 2 인물)을 고른다
					string[] parts = linked.Substring(3).Split(',');
					GvoWorldInfo.Info place = m_db.World.FindInfo(parts[0]);
					int place_page;
					if (place != null) {
						m_item_window.info = place;
						if ((parts.Length > 1) && int.TryParse(parts[1], out place_page)) m_item_window.SmokeSelectPage(place_page);
					}
				} else if (linked.StartsWith("보기:")) {
					// "보기:항해", "보기:세계" 는 왼쪽 창의 화면. 뒤에 "+" 를 붙이면 묶음을 모두 펼치고 "-" 는 모두 접는다(화면 확인용)
					m_item_window.SetView(linked.Contains("항해") ? item_window.VIEW_SAIL : linked.Contains("세계") ? item_window.VIEW_WORLD : item_window.VIEW_CITY);
					// "보기:세계1" 은 세계 화면의 1번 탭(0 시세, 1 정세, 2 이벤트, 3 남만무역), "보기:이벤트적기" 는 그 창
					// 뒤에 "@헬레네" 를 붙이면 그 서버로 고정한다
					if (linked.Contains("@")) { m_lib.setting.view_lock = GvoWorldInfo.GetServerFromString(linked.Substring(linked.IndexOf('@') + 1)); linked = linked.Substring(0, linked.IndexOf('@')); }
					if (linked.StartsWith("보기:세계")) m_lib.setting.world_tab = linked.Contains("1") ? 1 : linked.Contains("2") ? 2 : linked.Contains("3") ? 3 : 0;
					// "보기:항해2" 는 항해 화면의 탭(0 계획, 1 퀘스트, 2 지도, 3 렐릭·레거시. 4 는 레거시)
					if (linked.StartsWith("보기:항해")) {
						m_lib.setting.sail_tab = linked.Contains("1") ? 1 : linked.Contains("2") ? 2 : (linked.Contains("3") || linked.Contains("4")) ? 3 : 0;
						m_lib.setting.relic_kind = linked.Contains("4") ? 1 : 0;
						if (linked.Contains("=")) m_board.SmokeOpenRelic(linked.Substring(linked.IndexOf('=') + 1));		// "보기:항해4=테마" 는 그 테마를 펼친다
					}
					if (linked == "보기:이벤트적기") event_edit_form.Edit(this, m_db.Events, null, m_lib.setting.ViewServer);
					m_lib.setting.board_open = linked.EndsWith("+") ? 0xFFFF : 0;
					m_lib.setting.board_fold = linked.EndsWith("+") ? 0 : linked.EndsWith("-") ? 0xFFFF : 1 << 4;
				} else if (linked.StartsWith("호칭:")) {
					// "호칭:15세기-1" 은 그 시대의 호칭을 주는 퀘스트
					ShowEraQuests(linked.Substring(3));
					m_game_info_form.SelectFirstRow();
				} else if (linked.StartsWith("분류:")) {
					// "분류:이름" 은 백과사전에서 게임 자료의 그 분류(직업, 레거시 …)
					ShowLinked("");
					m_game_info_form.ShowCategory(linked.Substring(3));
					m_game_info_form.SelectFirstRow();
				} else if (linked.StartsWith("검색:")) {
					// "검색:말" 은 백과사전의 전체 검색 + 장소 표시
					ShowLinked("");
					m_game_info_form.ShowSearch(linked.Substring(3), true);
					m_game_info_form.SelectFirstRow();
				} else if (linked.StartsWith("퀘스트:")) {
					// "퀘스트:분류" 는 관리 창의 퀘스트 목록을 그 분류 + 발견물 있는 것만으로
					ShowLinked("");
					m_game_info_form.ShowQuests(linked.Substring(4));
					m_game_info_form.SelectFirstRow();
				} else {
					ShowLinked(linked);		// 이름이 같은 줄을 골라 준다
				}
			}
			if (!m_lib.setting.is_shown_first_guide) {
				m_lib.setting.is_shown_first_guide = true;
				MessageBox.Show(this,
					"처음 쓰시는 분을 위한 안내입니다.\n\n"
					+ "■ 내 배 위치와 항로 기록\n"
					+ "게임에서 바다에 나가 측량 스킬을 쓰면 자동으로 잡힙니다.\n"
					+ "단추 위의 상태 줄이 \"항로 기록 중\"이면 정상입니다.\n"
					+ "도시 이름과 시세 등도 게임 화면에서 읽습니다(설정의 \"게임 화면 자동 인식\").\n\n"
					+ "■ 지도\n"
					+ "끌어서 이동, 마우스 휠로 확대·축소합니다.\n"
					+ "도시를 누르면 왼쪽 창에 파는 물건과 정보가 나옵니다.\n"
					+ "스페이스를 누르고 있으면 관심 품목의 시세가 보입니다.\n"
					+ (m_lib.setting.compatible_windows_rclick
						? "지도를 우클릭하면 출발지·중계지·목적지를 정하는 메뉴가 열립니다.\n\n"
						: "지도를 Ctrl+우클릭하면 출발지·중계지·목적지를 정하는 메뉴가 열립니다.\n(설정에서 그냥 우클릭으로 바꿀 수 있습니다)\n\n")
					+ "■ 왼쪽 아래 단추\n"
					+ "검색: 장소, 발견물, 퀘스트, 아이템을 한꺼번에 찾는 백과사전\n"
					+ "도시: 누른 도시의 교역품, 인물, 퀘스트\n"
					+ "항해: 항해 계획과 추천 항로, 내 배, 남은 날, 지난 항해\n"
					+ "세계: 시세, 남만무역, 정세, 이벤트\n"
					+ "메뉴: 지도에 표시할 것과 설정\n\n"
					+ "이 안내는 한 번만 나옵니다.",
					def.WINDOW_TITLE, MessageBoxButtons.OK, MessageBoxIcon.Information);
			}

			// 본인 배의 위치 등 갱신
			update_clients();
			m_myship_info.Update();
			update_ships();
			update_fleet();

			// 현재 배의 위치를 중심으로 이동한다
			if (m_lib.setting.center_myship) {
				if (m_myship_info.capture_sucess) {   // 캡처가 성공했을 때만
					centering_pos(transform.game_pos2_map_pos(m_myship_info.pos, m_lib.loop_image));
				}
			}

			// 장소
			do_spot_request();

			// 특정 게임 좌표를 센터링한다
			if (m_lib.setting.req_centering_gpos.IsRequest()) {
				centering_pos(transform.game_pos2_map_pos(m_lib.setting.centering_gpos, m_lib.loop_image));
				m_select_pos = m_lib.setting.centering_gpos;
			}

			// 
			// 설정 반영
			// 

			// 서버와 베이스 국가 설정
			apply_tax_rate();
			m_db.World.SetServerAndCountry(m_lib.setting.ViewServer, m_lib.setting.country);
			// 최적화 갱신
			// 설정 대화상자에서 내용이 변경된 경우 그리기 목록을 다시 만든다
			m_db.WebIcons.Update();
			// 지도 오프셋 갱신
			m_lib.loop_image.AddOffset(new Vector2(m_mouse_move.X, m_mouse_move.Y));

			// 정보표시윈도우
			// 확대, 축소 단추가 이 창들의 위치를 따르므로 먼저 갱신한다
			{
				List<string> alerts = m_db.Timers.TakeAlerts();
				if (alerts != null) foreach (string a in alerts) add_toast(a, TOAST_ALWAYS);
				alerts = m_db.Events.TakeAlerts(delegate(game_events.entry e) {
					return e.IsFor(m_lib.setting.ViewServer) || Array.Exists(m_ships, delegate(ship_state x) { return is_active_ship(x) && e.IsFor(x.Profile.server); });
				});
				if (alerts != null) foreach (string a in alerts) add_toast(a, TOAST_ALWAYS);
			}
			foreach (ship_state ship in m_ships) {
				if (!is_active_ship(ship)) continue;
				with_ship(ship, delegate {
					m_toast_tag = IsTwoShips ? ship.Label + " " : "";
					try {
						update_voyage();
						update_route_plan();
					} finally { m_toast_tag = ""; }
				});
			}
			foreach (ship_state ship in m_ships) if (m_db.Chars[ship.slot].Build.TakeJustDone()) add_toast((IsTwoShips ? ship.Label + " " : "") + "조선 완성: " + m_db.Chars[ship.slot].Build.ShipName, TOAST_BUILD);		// 손으로 시작한 조선도 알린다
			Color other;
			m_info_windows.ShipPos = GetShipPos;
			m_info_windows.ServerMenu = show_server_menu;
			m_info_windows.WhereText = get_where_text(IsTwoShips ? m_ships[0] : m_rec, out m_info_windows.WhereColor);
			m_info_windows.Ships = IsTwoShips ? m_ships : new ship_state[] { m_rec };
			m_info_windows.WhereText2 = IsTwoShips ? get_where_text(m_ships[1], out other) : "";
			m_info_windows.WhereServer = server_text(IsTwoShips ? m_ships[0] : m_rec);
			m_info_windows.WhereServer2 = IsTwoShips ? server_text(m_ships[1]) : "";
			m_info_windows.Update(m_select_pos, m_old_mouse_pos);
			// 관심 품목의 시세(키를 뗐는지도 본다)
			m_watch_prices.Update();
			update_huds();
			// 아이템윈도우
			m_windows.Update();
			// tooltip
			update_tooltip();

			// 드래그량을 0 으로 되돌린다
			if ((m_mouse_move.X != 0) || (m_mouse_move.Y != 0)) {
				// 드래그 중에는 그리기 스킵 없음
				m_lib.device.SetMustDrawFlag();
			}

			m_mouse_move = new Point(0, 0);

			// 마우스 훅 시작과 종료
			// 설정에 따라 시작과 종료를 전환한다
			do_mouse_hook();

			// 위험해역변동시스템
			if (m_map_index == MapIndex.Map2) m_db.SeaArea.color = sea_area.color_type.type1;
			else m_db.SeaArea.color = sea_area.color_type.type2;
			m_db.SeaArea.Update();

			// 스크린샷
			if (m_lib.setting.req_screen_shot.IsRequest()) {
				screen_shot();
			}

			// 항로도 목록 갱신
			if (m_db.SeaRoute.req_update_list.IsRequest()) {
				// 다시구축
				m_sea_routes_form.UpdateAllList();
				m_db.SeaRoute.req_redraw_list.IsRequest();	  // 비워 읽기
			}
			if (m_db.SeaRoute.req_redraw_list.IsRequest()) {
				// 다시그리기
				// 최신 항로도만 다시 그리기
				m_sea_routes_form.RedrawNewestSeaRoutes();
			}
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		private void do_draw() {
			// 화면 클리어
			m_lib.device.Clear(Color.Black);
			//			m_lib.Device.Clear(Color.FromArgb(255,152,176,190));

			// 그리기 시작
			if (!m_lib.device.Begin()) return;	  // 디바이스 로스트 중

			// 지도그리기
			draw_map();

			// GvoDatabase
			m_db.Draw();

			// 본인 배의 위치 등 그리기
			m_myship_info.ArrowColor = (m_rec.slot == 0) ? route_planner.GetColor(m_ships[0].planner.BaseColor, 0, 1) : route_planner.GetColor(ROUTE_COLOR_2P, 0, 1);
			// 장소. 둘레를 어둡게 하므로 배는 그 뒤에 그린다(화살표는 모아 두지 않고 바로 그려져 막에 덮였다)
			m_spot.Draw();
			m_myship_info.Draw();
			// 품목 시세의 말풍선
			bool is_same = IsSamePlan;
			// 계획이 같고 함께 있으면 한 줄만 그린다. 항로는 저마다 계산해 변침점이 조금씩 다르므로 선이 같은지만 보면 두 줄이 된다(사용자 지적 2027-01-01)
			// 떨어져 있어 길이 다르면 둘 다 그린다
			bool is_one_line = is_same && (is_ships_together() || m_ships[0].planner.IsSameLine(m_ships[1].planner));
			ship_state line_ship = (is_one_line && m_is_fleet) ? lead_of(SelectedShip) : SelectedShip;		// 함대면 안내에 쓰는, 이끄는 배의 길
			if (is_one_line && !line_ship.planner.IsOn && m_ships[1 - line_ship.slot].planner.IsOn) line_ship = m_ships[1 - line_ship.slot];
			foreach (ship_state ship in m_ships) if (is_active_ship(ship) && (!is_one_line || (ship == line_ship))) ship.planner.Draw();
			draw_other_ship();
			draw_route_guide();
			m_watch_prices.Draw();
			m_price_bubbles.Draw();
			List<KeyValuePair<string, route_planner>> marks = new List<KeyValuePair<string, route_planner>>();
			if (is_same) marks.Add(new KeyValuePair<string, route_planner>(m_ships[0].Label + "·" + m_ships[1].Label, line_ship.planner));		// 번호는 항해 화면에 보이는 쪽
			else foreach (ship_state ship in m_ships) if (is_active_ship(ship)) marks.Add(new KeyValuePair<string, route_planner>(ship.Label, ship.planner));
			route_planner.DrawMarks(marks, m_db.World);
			m_wreck_map.Draw();
			// 여기까지를 먼저 그려 창 위로 지도의 글이 올라오지 않게 한다
			m_lib.device.SetDepthTest(false);
			m_lib.device.SetDepthTest(true);

			// 위도와 경도 그리기
			// 좌표
			if (m_lib.setting.tude_interval != TudeInterval.None) {
				latitude_longitude.DrawPoints(m_lib);
			}

			// 아이템윈도우
			m_windows.Draw();
			draw_toasts();

			if (!m_lib.setting.is_server_mode) {
				// 캡처 상세를 그리기
				m_db.Capture.DrawCapturedTexture();
			}

#if DEBUG_DRAW_DEBUG_STRING
			debug_draw_debug_string();
#endif
#if DEBUG_COMPASS
			debug_compass();
#endif
#if DEBUG_ANGLE_LINE
			debug_angle_line();
#endif
			// 정보표시윈도우
			m_info_windows.Draw();

			// 화면 테두리
			draw_frame();

#if DEBUG_DRAW_CPU_BAR
			float check	= m_qpct.GetElapsedTime();
			m_cpubar.Update(check, 1f/60);
#endif
			m_lib.device.End();

			// 화면을 전송
			m_lib.device.Present();
		}

		/*-------------------------------------------------------------------------
		 지도를 그린다
		 해역 변동, 위도, 경도선 그리기 포함
		---------------------------------------------------------------------------*/
		private void draw_map() {
			// 지도 합성 갱신
			m_lib.loop_image.MergeImage(new LoopXImage.DrawHandler(m_db.DrawForMargeInfoNames),
										m_lib.setting.req_update_map.IsRequest());
			// 지도그리기
			m_lib.loop_image.Draw();

			// 위도와 경도 그리기
			switch (m_lib.setting.tude_interval) {
				case TudeInterval.Interval1000:
					latitude_longitude.DrawLines(m_lib);
					break;
				case TudeInterval.Interval100:
					latitude_longitude.DrawLines100(m_lib);
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 프레임을 그린다
		 windows Vista aero 일 때는 그리지 않는다
		---------------------------------------------------------------------------*/
		private void draw_frame() {
			if (m_lib.setting.windows_vista_aero) return;

			Vector2 size = m_lib.device.client_size;
			size.X -= 1;
			size.Y -= 1;
			m_lib.device.DrawLineRect(new Vector3(0, 0, 0.0001f), size, Color.Black.ToArgb());
		}

		/*-------------------------------------------------------------------------
		 메인 윈도우에 마우스 커서가 있는지 조사
		---------------------------------------------------------------------------*/
		private bool is_inside_mouse_cursor_main_window() {
			Point pos = this.PointToClient(MousePosition);
			hittest test = new hittest(this.ClientRectangle);

			return test.HitTest(pos);
		}

		#region 로딩시의 그리기
		/*-------------------------------------------------------------------------
		 로딩시의 그리기
		---------------------------------------------------------------------------*/
		public void update_main_window_load() {
			// 메모윈도우를 비표시
			m_item_window.EnableMemoWindow(false);
			m_item_window.EnableItemWindow(false);

			// 마우스 드래그시 무효
			m_mouse_move = new Point(0, 0);

			try {
				m_lib.device.Clear(Color.White);
				if (!m_lib.device.Begin()) return;	  // 디바이스 로스트 중

				// 로딩 진행정도를 표시함
				// 화면 가로사이즈/2 를 최대로 함
				float size_x = (float)(main_window_crect.Width / 2);
				float y = (float)(main_window_crect.Height / 2) - ((((16 + 8) + 8) * 4) / 2);
				float x = size_x - (size_x / 2);

				// 도시디테일
				draw_progress("도시 상세 정보...", _LoadInfosStatus.StatusMessage,
								x, y, size_x,
								_LoadInfosStatus.NowStep,
								_LoadInfosStatus.MaxStep, Color.Tomato.ToArgb());

				// 지도읽기
				y += 16 + 8 + 8;
				draw_progress("지도...", m_lib.loop_image.LoadStr,
								x, y, size_x,
								m_lib.loop_image.LoadCurrent,
								m_lib.loop_image.LoadMax, Color.SkyBlue.ToArgb());

				// 마스크
				y += 16 + 8 + 8;
				draw_progress("육지 마스킹...", m_db.SeaArea.progress_info_str,
								x, y, size_x,
								m_db.SeaArea.progress_current,
								m_db.SeaArea.progress_max, Color.SkyBlue.ToArgb());

				// 화면 테두리
				draw_frame();
				m_lib.device.End();
			} catch (Exception ex) {
				Console.WriteLine("그리는 중 예외를 캐치(로딩중)\n" + ex.StackTrace);
			}

			// 화면을 전송
			m_lib.device.Present();
		}

		/*-------------------------------------------------------------------------
		 프로그래스 바 그리기
		---------------------------------------------------------------------------*/
		private void draw_progress(string str, string str2, float x, float y, float size_x, int current, int max, int color) {
			m_lib.device.DrawText(font_type.normal, str, (int)x, (int)y, Color.Black);
			m_lib.device.DrawTextR(font_type.normal, String.Format("{0} {1}/{2}", str2, current, max),
									(int)x + (int)size_x, (int)y, Color.Black);

			// 프로그레스 바
			float percent;
			if (max > 0) percent = (float)current / max;
			else percent = 0;
			m_lib.device.DrawFillRect(new Vector3(x, y + 16, 0.1f),
										new Vector2(size_x * percent, 8),
										color);
			m_lib.device.DrawLineRect(new Vector3(x, y + 16, 0.1f),
										new Vector2(size_x, 8), Color.Black.ToArgb());
		}
		#endregion

		#region 스레드
		/*-------------------------------------------------------------------------
		 지도읽기스레드
		---------------------------------------------------------------------------*/
		private void load_map_proc() {
			// 진척 상태 취득용으로 초기화
			m_lib.loop_image.InitializeCreateImage();
			if (!m_db.SeaArea.IsLoadedMask) {
				m_db.SeaArea.InitializeFromMaskInfo();
			}

			// 지도 읽기
			m_map_index = m_lib.setting.map;
			m_use_mixed_map = m_lib.setting.use_mixed_map;
			string map_fname = def.GetMapFileName(m_map_index);
			string mix_map_fname = def.GetMixMapFileName(m_map_index);

			if (m_use_mixed_map) {
				// 합성한 지도를 사용한다

				// 합성하지 않았으면 합성한다
				favoriteroute.MixMap(map_fname,
										def.FAVORITEROUTE_FULLFNAME,
										mix_map_fname,
										ImageFormat.Png);
				//										ImageFormat.Jpeg);
				//										ImageFormat.Bmp);

				if (File.Exists(mix_map_fname)) {
					// 항로도 즐겨찾기 합성 후의 지도가 있다
					m_lib.loop_image.CreateImage(mix_map_fname);
				} else {
					// 항로도 즐겨찾기 합성 후의 지도가 없다
					m_lib.loop_image.CreateImage(map_fname);
				}
			} else {
				// 항로도 즐겨찾기 합성 후의 지도를 사용하지 않는다
				m_lib.loop_image.CreateImage(map_fname);
			}

			// 지도 1 은 윤곽선으로 그린다(파일이 있을 때). 그림에 다른 것을 합성해 쓰는 설정에서는 그림을 그대로 쓴다
			vector_map old_vector = m_lib.loop_image.VectorMap;
			vector_map vector = null;
			// (항로도 즐겨찾기를 합성한 그림이 있으면 그 그림을 쓴다. 설정은 기본으로 켜져 있지만 그 파일은 즐겨찾기가 있을 때만 생긴다)
			bool is_mixed = m_use_mixed_map && File.Exists(mix_map_fname);
			if ((m_map_index == MapIndex.Map1) && !is_mixed && !m_lib.setting.is_mixed_info_names) {
				vector = new vector_map(m_lib.device);
				if (!vector.Load(def.MAP_OUTLINE_FULLFNAME)) vector = null;
				else vector.LoadSeaMask(def.MAP_SEA_MASK_FULLFNAME);
			}
			m_lib.loop_image.VectorMap = vector;
			if (old_vector != null) old_vector.Dispose();

			// 해역군을 마스크에서 작성
			if (!m_db.SeaArea.IsLoadedMask) {
				m_db.SeaArea.CreateFromMask(def.MAP_MASK_FULLFNAME);
			}

			// 지도 합성 리퀘스트
			m_lib.setting.req_update_map.Request();

			// 종료 후 잠깐만 100% 표시
			Thread.Sleep(100);	  // 0.1초
			Debug.WriteLine("finish load map.");

			// 좌표변환
			//			debug_transform_pos(13283, 2173);
			//			debug_transform_pos(13086, 2797);
			//			debug_transform_pos(12714, 3565);
		}

		/*-------------------------------------------------------------------------
		 업데이트확인스레드
		 새 버전이 있을 때만 알림 내용을 남긴다
		 실패해도 아무것도 표시하지 않는다 (수동 확인은 설정 대화상자에서)
		---------------------------------------------------------------------------*/
		private void update_check_proc() {
			// 국가 순위·개척도시(공식 홈페이지). 반영은 do_nation_rank() 가 한다
			try { nation_rank.Instance.Download(def.NATION_RANK_FULLFNAME); } catch { }
			// 철도·아틀란티스·호경기 글(인벤). 이벤트 탭이 1초마다 다시 만들어지므로 따로 알리지 않는다
			try { m_db.InvenEvents.Download(); } catch { }
			if (!def.ENABLE_UPDATE_CHECK) return;
			string[] data;
			if (update_checker.Check(out data) != update_checker.result.updated) return;
			lock (m_update_notice_sync) {
				m_update_notice = data;
			}
		}

		/*-------------------------------------------------------------------------
		 디테일정보읽기스레드
		---------------------------------------------------------------------------*/
		private void load_info_proc() {
			// 일본 서버 동맹 정보는 한국 서버와 다르므로 받지 않는다. 동맹국은 지도에서 직접 바꾼 값을 저장해 쓴다
			_LoadInfosStatus.Start(2, "도시 정보 가져오기");

			// 디테일정보읽기
			m_db.World.Load(def.INFO_FULLNAME, def.NEW_DOMAINS_INDEX_FULLFNAME, def.LOCAL_NEW_DOMAINS_INDEX_FULLFNAME);

			// 아이템 DB 와 링크시킨다
			m_db.World.LinkItemDatabase(m_db.ItemDatabase);

			// Web아이콘읽기
			// 네트워크에서 가져올지 여부와 관계없이 읽으려 한다
			_LoadInfosStatus.IncStep("@Web 아이콘 가져오기");
			m_db.WebIcons.Load(def.WEB_ICONS_FULLFNAME);

			// 검색 대화상자를 표시한다
			// 옛 검색 창은 이제 장소 목록 창으로만 쓰므로 시작할 때 되살리지 않는다
			if (m_lib.setting.sea_routes_window_visible) m_req_sea_routes_form.Request();

			// 종료 후 잠깐만 100% 표시
			_LoadInfosStatus.IncStep("완료");
			Thread.Sleep(100);
			Debug.WriteLine("finish load info.");
		}

		/*-------------------------------------------------------------------------
		 로그분석스레드
		---------------------------------------------------------------------------*/
		private void chat_log_proc() {
			int total_sleep = 0;
			bool old_analize = true;
			while (!m_exit_thread_event.WaitOne(0, false)) {
				Thread.Sleep(200);
				total_sleep += 200;
				if (total_sleep > CHAT_LOG_TIMER_INTERVAL) {
					total_sleep -= CHAT_LOG_TIMER_INTERVAL;

					if ((m_lib.setting.is_server_mode)
						|| (!m_lib.setting.enable_analize_log_chat)
						|| (!m_lib.setting.save_searoutes)) {
						// 분석하지 않았다
						old_analize = false;
						continue;
					}

					// 로그 분석 유효 시에만
					m_db.GvoChat.AnalyzeNewestChatLog();	// 로그분석을실시
					m_db.GvoChat.Request();				 // 해역 변동을 반영시켜 달라는 리퀘스트

					// 지난번에 분석하지 않았을 경우에는 분석 결과를 버린다
					// 해역 변동은 반영시킨다
					// 스레드 관계로 버리지 못하는 경우가 있다
					// 그다지 문제가 되지 않으므로 방치하고 있다
					if (!old_analize) {
						m_db.GvoChat.ResetAccident();
						m_db.GvoChat.ResetInterest();
						m_db.GvoChat.ResetBuildShip();
					}

					// 분석했다
					old_analize = true;
				}
			}
			Debug.WriteLine("finish analize chat log.");
		}

		/*-------------------------------------------------------------------------
		 항로공유스레드
		---------------------------------------------------------------------------*/
		private void share_proc() {
#if DEBUG_SHARE_ROUTES
			m_db.share_routes.Share();
#else
			if (!m_myship_info.is_analized_pos) {
				// 본인의 위치를 알 수 없다
				m_db.ShareRoutes.Share(0, 0, ShareRoutes.State.outof_sea);
			} else {
				// 나침반 각도를 얻었다면 해상
				ShareRoutes.State _state = (m_myship_info.is_in_the_sea)
													? ShareRoutes.State.in_the_sea
													: ShareRoutes.State.outof_sea;
				m_db.ShareRoutes.Share((int)m_myship_info.pos.X, (int)m_myship_info.pos.Y, _state);
			}
#endif
		}
		#endregion

		#region 타이머 콜백
		/*-------------------------------------------------------------------------
		 항로 공유 타이머 콜백
		 덤으로 계절 확인도 수행
		---------------------------------------------------------------------------*/
		private void share_timer_Tick(object sender, EventArgs e) {
			// 계절 확인 갱신
			if (m_db.GvoSeason.UpdateSeason()) {
				// 계절이 바뀌었다
				// 지도 갱신을 리퀘스트한다
				m_lib.setting.req_update_map.Request();
			}

#if !DEBUG_SHARE_ROUTES
			// 공유가 유효하지 않으면 아무것도 하지 않는다
			if (!m_lib.setting.enable_share_routes) return;

			// 대항해시대Online 이 실행 중이 아니면 공유하지 않는다
			if (!gvo_capture.IsFoundGvoWindow()) return;

			// 스레드가 동작 중인 경우에는 아무것도 하지 않는다
			// 1 분 이상 스레드가 동작 중인 것은 무언가 문제를 안고 있는 것
			if (is_share) return;
#endif
			if (m_exit_thread_event.WaitOne(0, false)) return;		  // 종료하려고 하고 있다

			// 네트워크 연결은 시간이 걸리므로 스레드로 수행한다
			m_share_t = new Thread(new ThreadStart(share_proc));
			m_share_t.Name = "share network";
			m_share_t.Start();
		}
		#endregion

		#region 마우스 관계
		/*-------------------------------------------------------------------------
		 메인 윈도우 안에서 마우스 버튼 누름
		---------------------------------------------------------------------------*/
		private void MainWindowMouseDown(object sender, MouseEventArgs e) {
			Point pos = new Point(e.X, e.Y);

			// 이번 위치를 기억해 둔다
			m_old_mouse_pos = pos;
			m_lib.device.SetMustDrawFlag();

			if (!m_item_window.HitTest_ItemList(pos)) {
				// 컨트롤의 포커스를 뺀다
				ActiveControl = null;
			}

			// 윈도우 관리 확인
			if (m_windows.OnMouseDown(pos, e.Button)) {
				this.Capture = false;
				return;
			}

			// 정보 표시 윈도우 관리 확인
			if (m_info_windows.HitTest(pos)) {
				this.Capture = false;
				return;
			}

			// 설정에 따라 동작이 다르다
			if (m_lib.setting.compatible_windows_rclick) {
				// 우클릭으로 메뉴가 열리는 버전

				// 선택 등은 좌클릭이나 우클릭
				if (((e.Button & MouseButtons.Left) != 0)
					|| ((e.Button & MouseButtons.Right) != 0)) {
					m_select_pos = transform.client_pos2_game_pos(pos, m_lib.loop_image);

					if (!m_spot.is_spot) {
						// 무언가 있으면 선택한다
						select_at(pos);
					}
				}
			} else {
				// Ctrl+우클릭으로 메뉴가 열리는 버전

				// 선택 등은 좌클릭만
				if ((e.Button & MouseButtons.Left) != 0) {
					m_select_pos = transform.client_pos2_game_pos(pos, m_lib.loop_image);

					// 무언가 있으면 선택한다
					select_at(pos);
				}
			}

			// 마우스 캡처 시작
			this.Capture = true;
		}

		// 누른 자리의 것을 고른다. 게임 자료의 점(침몰선 등)을 눌렀으면 그 점이 속한 장소·해역의 "발견물" 쪽을 연다
		// (사용자 지적 2026-12-26: 침몰선을 눌렀는데 교역품이 나왔다)
		private void select_at(Point pos) {
			string owner = m_db.GameInfo.FindOwnerAt(m_lib.loop_image.MousePos2GlobalPos(pos));
			GvoWorldInfo.Info found = (owner != null) ? m_db.World.FindInfo(owner) : null;
			if (found != null) {
				m_item_window.info = found;
				m_item_window.ShowFound();
				return;
			}
			m_item_window.info = m_db.World.FindInfoAt(m_lib.loop_image.MousePos2GlobalPos(transform.ToVector2(pos)), m_lib.loop_image.ImageScale);
		}

		/*-------------------------------------------------------------------------
		 메인 윈도우 안에서 마우스 클릭
		---------------------------------------------------------------------------*/
		private void gvtrademap_cs_form_MouseClick(object sender, MouseEventArgs e) {
			Point pos = new Point(e.X, e.Y);

			// 이번 위치를 기억해 둔다
			m_old_mouse_pos = pos;

			// 윈도우 관리 확인
			if (m_windows.OnMouseClick(pos, e.Button)) {
				return;
			}

			// 정보 표시 윈도우 관리 확인
			if (m_info_windows.OnMouseClick(pos, e.Button, this)) {
				return;
			}

			// 설정에 따라 동작이 다르다
			if (m_lib.setting.compatible_windows_rclick) {
				// 우클릭으로 메뉴가 열리는 버전
				// 메모아이콘
				if ((e.Button & MouseButtons.Right) != 0) {
					main_window_context_menu(pos);
					return;
				}
			} else {
				// Ctrl+우클릭으로 메뉴가 열리는 버전
				// 메모아이콘
				if (((e.Button & MouseButtons.Right) != 0)
					&& ((user32.GetKeyState(user32.VK_CONTROL) & 0x8000) != 0)) {
					main_window_context_menu(pos);
					return;
				}
			}
		}

		/*-------------------------------------------------------------------------
		 메인 윈도우 안에서 마우스 버튼 뗌
		---------------------------------------------------------------------------*/
		private void MainWindowMouseUp(object sender, MouseEventArgs e) {
			// 마우스 캡처 종료
			this.Capture = false;
		}

		/*-------------------------------------------------------------------------
		 메인 윈도우 안에서 마우스 이동
		---------------------------------------------------------------------------*/
		private void MainWindowMouseMove(object sender, MouseEventArgs e) {
			if (smoke_option.ignore_mouse) return;
			// 마우스 캡처 중이면
			if (this.Capture) {
				// 이동량을 가산한다
				// 지도이동용
				m_mouse_move.X += e.X - m_old_mouse_pos.X;
				m_mouse_move.Y += e.Y - m_old_mouse_pos.Y;
			}

			// 이번 위치를 기억해 둔다
			m_old_mouse_pos.X = e.X;
			m_old_mouse_pos.Y = e.Y;
		}

		/*-------------------------------------------------------------------------
		 메인 윈도우 안에서 마우스 더블 클릭
		---------------------------------------------------------------------------*/
		private void m_main_window_MouseDoubleClick(object sender, MouseEventArgs e) {
			// 윈도우 관리가 먼저 확인
			if (m_windows.OnMouseDoubleClick(new Point(e.X, e.Y), e.Button)) return;

			// 윈도우에서는 처리되지 않았다
		}

		/*-------------------------------------------------------------------------
		 마우스 휠
		---------------------------------------------------------------------------*/
		private void FormMouseWheel(object sender, MouseEventArgs e) {
			if (!is_inside_mouse_cursor_main_window()) return;

			// 메인 윈도우 안
			// 윈도우 관리가 먼저 확인
			Point client_mouse_pos = this.PointToClient(MousePosition);
			if (m_windows.OnMouseWheel(client_mouse_pos, e.Delta)) return;

			// 윈도우에서는 처리되지 않았다
			// 메인 윈도우의 스케일 변경
			zoom_map((e.Delta > 0) ? true : false, client_mouse_pos);
		}
		#endregion

		#region 윈도우 크기 변경과 이동
		/*-------------------------------------------------------------------------
		 윈도우사이즈변경
		---------------------------------------------------------------------------*/
		private void gvtrademap_cs_form_Resize(object sender, EventArgs e) {
			// InitializeComponent() 안에서 호출된 사례가 보고되었으므로,
			// m_lib 가 작성되었는지 확인한다
			// 이 PC 에서는 InitializeComponent() 안에서 호출되지 않으므로, 디버그 불가능
			if (m_lib == null) return;
			if (m_lib.setting == null) return;

			// 윈도우가 최소화되었는지 표시되고 있는지 확인
			m_pause = ((this.WindowState == FormWindowState.Minimized) || !this.Visible);

			// 설정 정보를 갱신한다
			update_windows_position();
		}

		/*-------------------------------------------------------------------------
		 윈도우이동
		---------------------------------------------------------------------------*/
		private void gvtrademap_cs_form_Move(object sender, EventArgs e) {
			// 설정 정보를 갱신한다
			update_windows_position();
		}

		/*-------------------------------------------------------------------------
		 설정정보용윈도우사이즈업데이트
		 통상 시에만 갱신된다
		---------------------------------------------------------------------------*/
		private void update_windows_position() {
			// 최대화 및 최소화가 아닐 때만
			if (this.WindowState != FormWindowState.Normal) return;

			if (m_lib == null) return;
			if (m_lib.setting == null) return;
			m_lib.setting.window_location = this.Location;
			m_lib.setting.window_size = this.Size;
		}
		#endregion

		#region 마우스훅관계
		/*-------------------------------------------------------------------------
		 마우스 훅 시작과 종료
		 설정에 따라 시작과 종료를 전환한다
		 사용하지 않을 경우 후킹하지 않는 편이 좋다.
		---------------------------------------------------------------------------*/
		private void do_mouse_hook() {
			// 버그로 기능을 막아둠
			/*if (m_lib.setting.hook_mouse) {
				// 사용
				if (m_mouse_hook != null) return;	   // 이미 시작 중

				// 마우스 훅 시작
				m_mouse_hook = new globalmouse_hook();
			} else {
				// 미사용
				// 쓰고 있으면 훅을 뺀다
				dispose_mouse_hook();
			}*/
		}

		/*-------------------------------------------------------------------------
		 마우스훅종료
		---------------------------------------------------------------------------*/
		private void dispose_mouse_hook() {
			if (m_mouse_hook == null) return;

			// 마우스 훅을 종료한다
			m_mouse_hook.Dispose();
			m_mouse_hook = null;
		}
		#endregion

		#region 툴팁 관계
		/*-------------------------------------------------------------------------
		 툴팁 갱신
		---------------------------------------------------------------------------*/
		private void update_tooltip() {
			// 툴팁 위치가 윈도우 위치 기준이므로 Location 을 기준으로 삼는다
			Point mpos = new Point(MousePosition.X - Location.X,
									MousePosition.Y - Location.Y);

			if (m_show_tooltip) {
				// tooltip표시중
				if (is_show_menu_strip) {
					try {
						m_tooltip.Hide(this);
					} catch {
						//						MessageBox.Show("Hide() 오류를 캐치");
					}
					m_show_tooltip = false;
					m_tooltip_interval = 0;
				} else {
					Vector2 v1 = new Vector2(mpos.X, mpos.Y);
					Vector2 v2 = new Vector2(m_tooltip_old_mouse_pos.X, m_tooltip_old_mouse_pos.Y);

					v1 -= v2;
					if (v1.LengthSq() >= 8f * 8f) {	   // 8dot 이상 움직였다면
														  // 표시종료
						try {
							m_tooltip.Hide(this);
						} catch {
							//							MessageBox.Show("Hide() 오류를 캐치");
						}
						m_show_tooltip = false;
						m_tooltip_old_mouse_pos = mpos;
					}
					m_tooltip_interval = 0;
				}
			} else {
				if (m_tooltip_old_mouse_pos == mpos) {
					if (is_show_menu_strip) {
						m_tooltip_interval = 0;
					} else {
						// 마우스 이동 없음
						if (!is_inside_mouse_cursor_main_window()) {
							// 윈도우외
							m_tooltip_old_mouse_pos = mpos;
							m_tooltip_interval = 0;
						} else {
							if (++m_tooltip_interval >= TOOLTIP_INITIAL) {
								// 클라이언트 좌표
								Point pos = this.PointToClient(MousePosition);
								// 아이템 윈도우에서 툴팁을 얻는다
								string str = m_windows.GetToolTipString(pos);
								// 메인 윈도우에서 툴팁을 얻는다
								if (str == null) str = get_tooltip_string(pos);
								if (str != null) {
									// 무언가 툴팁이 있으면 표시한다
									// 마우스를 그린 뒤의 크기만큼 어긋나게 하고 싶지만, 가져오는 방법을 모르겠다
									try {
										m_tooltip.Show(str, this, mpos.X + 10, mpos.Y, 40000000);
									} catch {
									}
									m_show_tooltip = true;
								} else {
									// 없으므로 넘어간다
									m_tooltip_interval = TOOLTIP_INITIAL;
								}
							}
						}
					}
				} else {
					// 마우스 이동 있음
					m_tooltip_old_mouse_pos = mpos;
					m_tooltip_interval = 0;
				}
			}
		}

		/*-------------------------------------------------------------------------
		 툴팁 문자열을 얻는다
		 정보 표시 윈도우와의 판정
		 장소 지정 시에는 장소에서 툴팁 문자열을 얻는다
		---------------------------------------------------------------------------*/
		private string get_tooltip_string(Point pos) {
			// 정보표시윈도우
			string tip = m_info_windows.OnToolTipString(pos);
			if (tip == null) tip = m_price_bubbles.GetToolTipString(pos);
			if (tip == null) tip = m_watch_prices.GetToolTipString(pos);

			// 장소
			Point gpos = m_lib.loop_image.MousePos2GlobalPos(pos);
			if (tip == null) tip = m_spot.GetToolTipString(gpos);

			// 메모아이콘
			if (tip == null) tip = m_db.MapMark.GetToolTip(gpos);
			if (tip == null) tip = m_db.GameInfo.GetToolTip(gpos);

			// 도시명
			/*			if(m_lib.setting.map_draw_names == map_draw_names.draw){
							// 그리는 설정이므로 팝업하지 않는다
							return tip;
						}
						if(tip == null){
							GvoWorldInfo.Info		Info	= m_db.World.FindInfo(gpos);
							if(Info != null){
								if(Info.InfoType != GvoWorldInfo.InfoType.SEA){
									// 해역은 팝업하지 않는다
									tip	= Info.Name;
								}
							}
						}
			*/
			if (tip == null) {
				GvoWorldInfo.Info info = m_db.World.FindInfoAt(m_lib.loop_image.MousePos2GlobalPos(transform.ToVector2(pos)), m_lib.loop_image.ImageScale);
				if (info != null) {
					// 이름을 그리는 설정이어도 자리가 없어 그리지 못한 것이 있으므로 항상 팝업한다
					tip = info.TooltipString;
				}
			}

			return tip;
		}
		#endregion

		#region 스크린샷
		/*-------------------------------------------------------------------------
		 스크린샷
		 비디오 메모리에서 메인 메모리로의 전송 속도 관계로
		 풀 크기면 상당히 시간이 걸린다
		 
		 512*512 의 렌더링용 서페이스를 작성
		 렌더링
		 꺼내기
		 연결
		 을 필요한 크기만큼 수행한다
		---------------------------------------------------------------------------*/
		private void screen_shot() {
			const int RENDER_TARGET_SIZE_X = 512;
			const int RENDER_TARGET_SIZE_Y = 512;

			// 렌더링 시작 위치와 크기
			Point tmp;
			Size size;
			m_db.SeaRoute.CalcScreenShotBoundingBox(out tmp, out size);
			if ((size.Width <= 0) || (size.Height <= 0)) {
				MessageBox.Show("항로 정보가 없으므로 SS 를 작성할 수 없습니다. ",
								"보고", MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}

			gv_texture target = null;
			try {
				target = m_lib.device.CreateRenderTexture(RENDER_TARGET_SIZE_X, RENDER_TARGET_SIZE_Y, false);
			} catch {
				// 렌더링용 버퍼 작성에 실패
				MessageBox.Show("스크린샷 저장에 실패하였습니다. \n스크린샷 정보 작성에 실패하였습니다. ",
								"보고", MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return;
			}

			Cursor = Cursors.WaitCursor;

			// 그리기 대상을 변경한다
			m_lib.device.BeginRenderTo(target, true);

			// 그리기 위치와 스케일을 대피
			m_lib.loop_image.PushDrawParams();

			Vector2 offset = new Vector2(tmp.X, tmp.Y);
			UInt16[] buffer = new UInt16[size.Width * size.Height];

			// 스케일은 등배
			m_lib.loop_image.SetScale(1, new Point(0, 0), false);

			Vector2 pos = new Vector2(0, 0);

			// 렌더링 후 꺼내서 연결한다
			for (; pos.Y < size.Height; pos.Y += RENDER_TARGET_SIZE_Y) {
				for (pos.X = 0; pos.X < size.Width; pos.X += RENDER_TARGET_SIZE_X) {
					// 오프셋 설정
					m_lib.loop_image.OffsetPosition = -(offset + pos);
					// 렌더링
					screen_shot_draw();
					// 결과를 꺼낸다
					// 렌더링 종료까지 대기하게 된다
					UInt16[] pixels = m_lib.device.ReadPixels(target);
					// 연결한다
					screen_shot_chain_image(buffer,
											size.Width, size.Height, size.Width,
											(int)pos.X, (int)pos.Y,
											pixels, RENDER_TARGET_SIZE_X, RENDER_TARGET_SIZE_Y);
				}
			}

			// 그리기 위치와 스케일을 원래대로 되돌린다
			m_lib.loop_image.PopDrawParams();

			// 그리기 대상을 원래대로 되돌린다
			m_lib.device.EndRenderTo();
			target.Dispose();

			try {
				// UInt16[] 을 bitmap 으로 변환해서 jpg 로 기록
				GCHandle handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
				Bitmap bitmap = new Bitmap(size.Width, size.Height, size.Width * 2,
													PixelFormat.Format16bppRgb565,
													handle.AddrOfPinnedObject());
				string fname = "searoute" + DateTime.Now.ToString("yyyyMMddHHmmss");
				switch (m_lib.setting.ss_format) {
					case SSFormat.Png:
						fname = Path.Combine(m_current_path, def.SS_PATH + fname + ".png");
						bitmap.Save(fname, ImageFormat.Png);
						break;
					case SSFormat.Jpeg:
						fname = Path.Combine(m_current_path, def.SS_PATH + fname + ".jpg");
						bitmap.Save(fname, ImageFormat.Jpeg);
						break;
					case SSFormat.Bmp:
					default:
						fname = Path.Combine(m_current_path, def.SS_PATH + fname + ".bmp");
						bitmap.Save(fname, ImageFormat.Bmp);
						break;
				}
				handle.Free();
				bitmap.Dispose();
				buffer = null;
				System.GC.Collect();

				Cursor = Cursors.Default;
				MessageBox.Show("스크린샷을 저장하였습니다. \n" + fname,
								"보고", MessageBoxButtons.OK, MessageBoxIcon.Information);
				open_folder(Path.Combine(m_current_path, def.SS_PATH));
			} catch {
				Cursor = Cursors.Default;
				buffer = null;
				System.GC.Collect();
				MessageBox.Show("스크린샷 저장에 실패하였습니다. \n파일 작성에 실패하였습니다. ",
								"보고", MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}

		/*-------------------------------------------------------------------------
		 스크린샷
		 그리기
		 지도와 항로도만
		 항로도는 표시 설정이 그대로 반영된다
		---------------------------------------------------------------------------*/
		private void screen_shot_draw() {
			// 화면 클리어
			m_lib.device.Clear(Color.Black);

			// 그리기 시작
			if (!m_lib.device.Begin()) return;	  // 디바이스 로스트 중

			// 지도그리기
			draw_map();

			// GvoDatabase
			m_db.DrawForScreenShot();
			m_lib.device.End();
		}

		/*-------------------------------------------------------------------------
		 스크린샷
		 얻어진 이미지를 연결한다
		 stride 는 보통 size_x 와 같은 값이 된다
		---------------------------------------------------------------------------*/
		private void screen_shot_chain_image(UInt16[] image, int size_x, int size_y, int stride, int offset_x, int offset_y, UInt16[] src, int src_width, int src_height) {
			// 전송 대상 사각형 밖일 때는 그대로 돌아간다
			if (offset_x >= size_x) return;
			if (offset_y >= size_y) return;
			if (offset_x + src_width < 0) return;
			if (offset_y + src_height < 0) return;

			// 전송 대상 사각형에 들어가도록 크기를 수정한다
			int src_size_x = src_width;
			int src_size_y = src_height;
			if (offset_x + src_size_x > size_x) src_size_x -= (offset_x + src_size_x) - size_x;
			if (offset_y + src_size_y > size_y) src_size_y -= (offset_y + src_size_y) - size_y;

			// 마이너스 오프셋에 대응
			int start_x = 0;
			int start_y = 0;
			if (offset_x < 0) {
				start_x = -offset_x;
				offset_x = 0;
				src_size_x -= start_x;
			}
			if (offset_y < 0) {
				start_y = -offset_y;
				offset_y = 0;
				src_size_y -= start_y;
			}

			// 전송
			int index = (offset_y * stride) + offset_x;
			for (int y = 0; y < src_size_y; y++) {
				for (int x = 0; x < src_size_x; x++) {
					image[index + x] = src[(start_y + y) * src_width + start_x + x];
				}
				index += stride;
			}
		}
		#endregion

		#region 표시 항목 메뉴
		/*-------------------------------------------------------------------------
		 지도에 표시할 항목을 고르는 메뉴를 연다
		 pos 의 위쪽으로 열린다
		 체크 항목은 눌러도 메뉴가 닫히지 않으므로 여러 개를 이어서 바꿀 수 있다
		---------------------------------------------------------------------------*/
		private ContextMenuStrip m_display_menu;
		private bool m_is_keep_display_menu;

		public void ShowDisplayMenu(Point pos) {
			if (m_display_menu != null) m_display_menu.Dispose();
			m_display_menu = new ContextMenuStrip();
			m_display_menu.Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e) {
				if (m_is_keep_display_menu && (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked)) e.Cancel = true;
				// 하위 메뉴도 같은 표시를 보므로 이번 닫힘 처리가 모두 끝난 뒤에 푼다
				if (m_is_keep_display_menu) BeginInvoke((MethodInvoker)delegate { m_is_keep_display_menu = false; });
			};

			GlobalSettings s = m_lib.setting;
			ToolStripItemCollection items = m_display_menu.Items;
			// 줄이 너무 많아 묶음(하위 메뉴)으로 나눈다(사용자 요청 2026-12-26)
			//   발견물·퀘스트의 점 ▸ / 항로 ▸ / 지도 ▸ / 백과사전 / 범례 ▸ / 설정 ▸
			ToolStripMenuItem points_menu = add_display_sub(items, "발견물·퀘스트의 점");
			ToolStripMenuItem route_menu = add_display_sub(items, "항로");
			ToolStripMenuItem setting_menu = new ToolStripMenuItem("바로 가기 설정");
			keep_open(setting_menu);
			ToolStripItemCollection top_items = items;
			items = route_menu.DropDownItems;
			add_display_check(items, "항로선", KeyFunction.setting_window_button_04, delegate { return s.draw_sea_routes; });

			// 날짜 말풍선은 세 가지 중 하나
			ToolStripMenuItem popup = new ToolStripMenuItem("날짜 말풍선");
			add_display_popup_interval(popup, "표시 안 함", 0);
			add_display_popup_interval(popup, "매일", 1);
			add_display_popup_interval(popup, "5일마다", 5);
			items.Add(popup);

			add_display_check(items, "재해", KeyFunction.setting_window_button_06, delegate { return s.draw_accident; });
			add_display_check(items, "나침반 각도선, 진로 예상선", KeyFunction.setting_window_button_08, delegate { return s.draw_myship_angle; });
			items.Add(new ToolStripSeparator());
			add_display_check(items, "항로 기록 (측량 필요)", KeyFunction.setting_window_button_00, delegate { return s.save_searoutes; });
			add_display_command(items, "항로도 스크린샷 저장", delegate { ExecFunction(KeyFunction.setting_window_button_10); });
			items = top_items;
			add_display_check(items, "메모 아이콘", KeyFunction.setting_window_button_03, delegate { return s.draw_icons; });
			add_display_toggle(items, "서버·지금 있는 곳 (오른쪽 아래)", delegate { return s.show_where; }, delegate {
				s.show_where = !s.show_where;
				m_lib.device.SetMustDrawFlag();
			});
			add_display_toggle(items, "장소 연결선 (교외, 내륙)", delegate { return s.draw_place_links; }, delegate {
				s.draw_place_links = !s.draw_place_links;
				s.req_update_map.Request();		// 이름을 지도에 합성하는 설정이면 지도를 다시 만든다
			});
			add_display_toggle(items, "도시 기호를 동맹국 국기로", delegate { return s.map_flag_icon; }, delegate { ExecFunction(KeyFunction.flag_icon_toggle); });
			add_display_command(items, "캐릭터...", delegate { ShowChars(this); });
			ToolStripMenuItem hud_menu = add_display_sub(items, "게임 창 위 안내");
			add_display_toggle(hud_menu.DropDownItems, "안내 띄우기", delegate { return s.show_hud; }, delegate { s.show_hud = !s.show_hud; });
			add_display_toggle(hud_menu.DropDownItems, "바다에서 위쪽에 방위각 띄우기", delegate { return s.hud_sky; }, delegate { s.hud_sky = !s.hud_sky; });
			add_display_toggle(hud_menu.DropDownItems, "변침할 때 배를 중심으로 각도 띄우기", delegate { return s.hud_turn; }, delegate { s.hud_turn = !s.hud_turn; });
			add_display_toggle(hud_menu.DropDownItems, "자리 옮기기 (끌어서 옮긴 뒤 다시 끄기)", delegate { return m_is_hud_moving; }, delegate { m_is_hud_moving = !m_is_hud_moving; });
			if (IsTwoShips) {
				ToolStripMenuItem fleet_menu = add_display_sub(items, "함대(따라가기)로 보기" + (m_is_fleet ? " (지금 함대)" : ""));
				string[] fleet_names = new string[] { "저절로 (가까이에서 같은 방향)", "늘 같은 위치로", "보지 않음" };
				for (int i = 0; i < fleet_names.Length; i++) {
					int mode = i;
					add_display_toggle(fleet_menu.DropDownItems, fleet_names[i], delegate { return s.fleet_mode == mode; }, delegate { s.fleet_mode = mode; });
				}
			}
			ToolStripMenuItem price_menu = add_display_sub(items, "시세");
			add_display_toggle(price_menu.DropDownItems, "지도의 도시 이름 곁에 시세", delegate { return m_watch_prices.IsShow; }, delegate {
				m_watch_prices.SetShow(!m_watch_prices.IsShow);
				m_watch_prices.Apply();
			});
			add_display_command(price_menu.DropDownItems, "관심 품목 고르기...", delegate { ShowWatchItems(); });
			add_display_command(price_menu.DropDownItems, "시세 설정...", delegate { ShowPriceSettings(); });
			// 화면 읽기·알림·관세율·디스코드 설정·장소 목록 창은 설정 창에 있다(사용자 요청 2026-12-25: 설정으로 옮길 수 있는 것은 옮긴다)
			if (s.discord_enable && s.discord_send && (m_discord != null) && (!s.discord_auto || (m_discord.HeldCount > 0))) {
				// 수동 보내기
				int pending = m_discord.PendingCount;
				ToolStripMenuItem send_now = new ToolStripMenuItem("디스코드로 지금 보내기 (" + pending.ToString() + " 건)");
				send_now.Enabled = pending > 0;
				send_now.Click += delegate { m_discord.SendNow(); };
				items.Add(send_now);
			}
			// 게임 자료(침몰선, 낚시, 발견물 …) 가운데 지도에 찍을 좌표가 있는 분류. 점의 색을 함께 보여 준다
			items = points_menu.DropDownItems;
			int shown = 0, kinds = 0;
			foreach (game_info.category c in m_db.GameInfo.categories) {
				if (c.map_count <= 0) continue;
				add_display_game_info(items, c);
				kinds++;
				if (c.visible) shown++;
			}
			points_menu.Text += "  (" + shown.ToString() + " / " + kinds.ToString() + " 종류 켜짐)";
			items.Add(new ToolStripSeparator());
			if (m_db.GameInfo.HasMany) {
				ToolStripMenuItem who_menu = add_display_sub(items, "누구의 끝낸 기록 (" + m_db.GameInfo.DoneLabel + ")");
				foreach (char_profile x in m_db.Chars.List) {
					int id = x.id;
					if (x.name != "") add_display_toggle(who_menu.DropDownItems, x.FullName, delegate { return m_db.GameInfo.IsDoneChar(id); }, delegate { SelectDone(id); });
				}
			}
			add_display_toggle(items, "끝낸 것은 숨기기 (" + m_db.GameInfo.DoneCount.ToString() + " 건 표시됨)", delegate { return m_db.GameInfo.HideDone; }, delegate {
				m_db.GameInfo.HideDone = !m_db.GameInfo.HideDone;
			});
			items = top_items;
			items.Add(new ToolStripSeparator());
			add_display_command(items, "백과사전 열기...", delegate { show_game_info_form(); });
			// 범례는 설정 창의 기본 설정 쪽에 있다(사용자 결정 2026-12-26: 범례가 곧 표시 선택지)
			add_display_command(items, "범례·표시 설정...", delegate { do_setting_dlg(setting_form2.tab_index.draw_flags); });
			items.Add(setting_menu);
			add_display_command(items, "설정 창 열기...", delegate { ExecFunction(KeyFunction.setting_window_button_13); });
			items = setting_menu.DropDownItems;
			add_display_toggle(items, "장소 표시 때 장소 목록 창 띄우기", delegate { return s.show_spot_list; }, delegate {
				s.show_spot_list = !s.show_spot_list;
				if (s.show_spot_list && m_spot.is_spot) UpdateSpotList();
			});
			items.Add(new ToolStripSeparator());
			add_display_command(items, "화면 읽기 설정...", delegate { do_setting_dlg(setting_form2.tab_index.capture_log); });
			add_display_command(items, "디스코드 공유 설정..." + (s.discord_enable ? " (켜짐)" : ""), delegate { do_setting_dlg(setting_form2.tab_index.access_network); });
			if (s.discord_enable) add_display_command(items, "공유한 사람의 서버 고치기...", delegate { do_discord_fix_dlg(); });
			add_display_command(items, "위험 해역 설정...", delegate { ExecFunction(KeyFunction.setting_window_button_09); });

			m_display_menu.Show(this, pos, ToolStripDropDownDirection.AboveRight);
		}

		/*-------------------------------------------------------------------------
		 기록 내보내기·가져오기 (user_backup). 설정 창의 "기록 저장·가져오기" 쪽에서 부른다(사용자 결정 2026-12-31)
		 돌려주는 글은 그 쪽에 적을 결과이고, 취소했으면 null
		---------------------------------------------------------------------------*/
		static public bool IsRestartRequested;		// 창이 닫힌 뒤 Program 이 다시 켠다
		public string ExportUserData(IWin32Window owner) {
			// 메모리에만 있는 것을 먼저 쓴다
			m_item_window.UpdateMemo();
			m_db.GameInfo.SaveDone();
			m_db.WriteSettings();
			m_lib.IniManager.Save();
			using (backup_form dlg = new backup_form(m_current_path, null)) {
				if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
				using (SaveFileDialog save = new SaveFileDialog()) {
					save.Filter = "교역Navi 기록 (*.zip)|*.zip";
					save.FileName = "교역Navi 기록 " + DateTime.Now.ToString("yyyy-MM-dd") + ".zip";
					save.RestoreDirectory = true;
					if (save.ShowDialog(owner) != DialogResult.OK) return null;
					try {
						int count = user_backup.Export(m_current_path, save.FileName, dlg.Selected);
						return "저장했습니다: " + save.FileName + " (파일 " + count.ToString() + "개)";
					} catch (Exception ex) {
						MessageBox.Show(owner, "기록을 내보내지 못했습니다.\n" + ex.Message, "기록 내보내기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
						return null;
					}
				}
			}
		}
		public string ImportUserData(string fname, IWin32Window owner) {
			if (fname == null) using (OpenFileDialog open = new OpenFileDialog()) {
				open.Filter = "교역Navi 기록 (*.zip)|*.zip";
				open.RestoreDirectory = true;
				if (open.ShowDialog(owner) != DialogResult.OK) return null;
				fname = open.FileName;
			}
			try {
				user_backup.archive a = user_backup.Read(fname);
				using (backup_form dlg = new backup_form(m_current_path, a)) {
					if (dlg.ShowDialog(owner) != DialogResult.OK) return null;
					string result = "";
					List<user_backup.part> parts = dlg.Selected;
					user_backup.part done = user_backup.PARTS[0];
					byte[] done_data = null, chars_data = null;
					if (parts.Contains(done)) a.files.TryGetValue(user_backup.DONE_FILE, out done_data);
					if (parts.Contains(user_backup.FindPart(def.CHARACTERS_FULLFNAME))) a.files.TryGetValue(def.CHARACTERS_FULLFNAME, out chars_data);
					int people = m_db.GameInfo.CountCharsAfterImport((done_data == null) ? null : user_backup.Lines(done_data), (chars_data == null) ? null : user_backup.Lines(chars_data));
					if (people > char_list.MAX) {
						MessageBox.Show(owner, "지금 명단과 가져올 명단을 합치면 " + people.ToString() + "명이라 " + char_list.MAX.ToString() + "명을 넘습니다.\n넘치는 캐릭터의 끝낸 기록이 사라지므로 가져오지 않았습니다.\n\n메뉴 > 캐릭터에서 쓰지 않는 캐릭터를 지우고 다시 가져오세요.", "기록 가져오기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
						return null;
					}
					if (parts.Remove(done)) {
						m_db.GameInfo.SaveDone();
						user_backup.BackupNow(m_current_path);
						byte[] data;
						a.files.TryGetValue(user_backup.DONE_FILE, out data);
						int count = m_db.GameInfo.ImportDone(user_backup.Lines(data ?? new byte[0]), dlg.IsMergeDone);
						UpdateGameInfoDone();
						m_item_window.RefreshList();
						m_lib.device.SetMustDrawFlag();
						result = "끝낸 것을 가져왔습니다: 새로 " + count.ToString("#,0") + "건";
					}
					if (parts.Count == 0) return result;
					user_backup.Stage(m_current_path, a, parts);
				}
				IsRestartRequested = true;		// 설정 창이 닫힌 뒤 do_setting_dlg 가 끝낸다
				return "";
			} catch (Exception ex) {
				MessageBox.Show(owner, "기록을 가져오지 못했습니다.\n" + ex.Message, "기록 가져오기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return null;
			}
		}

		// 하위 메뉴. 안의 체크 항목을 눌러도 닫히지 않게 한다
		private ToolStripMenuItem add_display_sub(ToolStripItemCollection items, string text) {
			ToolStripMenuItem sub = new ToolStripMenuItem(text);
			keep_open(sub);
			items.Add(sub);
			return sub;
		}
		private void keep_open(ToolStripMenuItem sub) {
			sub.DropDown.Closing += delegate(object sender, ToolStripDropDownClosingEventArgs e) {
				if (m_is_keep_display_menu && (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked)) e.Cancel = true;
			};
		}
		private delegate bool GetFlagHandler();
		private void add_display_check(ToolStripItemCollection items, string text, KeyFunction function, GetFlagHandler get_flag) {
			ToolStripMenuItem item = new ToolStripMenuItem(text);
			item.Checked = get_flag();
			item.ShortcutKeyDisplayString = m_lib.KeyAssignManager.List.GetAssignShortcutText(function);
			item.Click += delegate {
				m_is_keep_display_menu = true;
				ExecFunction(function);
				item.Checked = get_flag();
			};
			items.Add(item);
		}
		// 단축키 기능이 없는 표시 항목
		private void add_display_toggle(ToolStripItemCollection items, string text, GetFlagHandler get_flag, MethodInvoker toggle) {
			ToolStripMenuItem item = new ToolStripMenuItem(text);
			item.Checked = get_flag();
			item.Click += delegate {
				m_is_keep_display_menu = true;
				toggle();
				m_lib.device.SetMustDrawFlag();
				item.Checked = get_flag();
			};
			items.Add(item);
		}
		// 게임 자료의 분류 하나. 왼쪽에 점의 색, 오른쪽에 좌표 수를 보여 준다
		private void add_display_game_info(ToolStripItemCollection items, game_info.category c) {
			ToolStripMenuItem item = new ToolStripMenuItem(c.name);
			item.ShortcutKeyDisplayString = c.map_count.ToString() + " 곳";
			item.Checked = c.visible;
			item.Image = create_legend_image(game_info.GetShapePoints(m_db.GameInfo.GetShape(c)), m_db.GameInfo.GetColor(c), 0);
			item.Click += delegate {
				m_is_keep_display_menu = true;
				c.visible = !c.visible;
				item.Checked = c.visible;
				if ((m_game_info_form != null) && !m_game_info_form.IsDisposed) m_game_info_form.UpdateVisible();
				m_lib.device.SetMustDrawFlag();
			};
			item.Disposed += delegate { if (item.Image != null) item.Image.Dispose(); };
			items.Add(item);
		}
		// 지도의 점이 무엇인지 알려 주는 범례. 모양은 종류, 색은 세부 분류다
		private ToolStripMenuItem create_legend_menu() {
			ToolStripMenuItem legend = new ToolStripMenuItem("범례 (지도의 기호와 점)");
			Color red = Color.FromArgb(255, 222, 50, 43);
			Color blue = Color.FromArgb(255, 40, 110, 200);
			add_legend(legend, "본거지 (원 안의 별)", null, red, 3);
			add_legend(legend, "조합이 있는 도시 (겹원)", null, red, 2);
			add_legend(legend, "도시 (네모)", RECT_POINTS, red, 0);
			add_legend(legend, "이슬람권 도시 (파란색)", RECT_POINTS, blue, 0);
			add_legend(legend, "항구가 없는 내륙 도시 (작은 네모)", SMALL_RECT_POINTS, Color.FromArgb(255, 240, 50, 220), 0);
			add_legend(legend, "길드 개척도시 (작은 네모)", SMALL_RECT_POINTS, Color.FromArgb(255, 20, 140, 40), 0);
			legend.DropDownItems.Add(new ToolStripSeparator());
			add_legend(legend, "상륙지 (원)", null, Color.FromArgb(255, 0, 230, 240), 1);
			add_legend(legend, "교외", null, Color.FromArgb(255, 255, 160, 20), 1);
			add_legend(legend, "보급항, 가상 도시 (아크로폴리스)", SMALL_RECT_POINTS, Color.FromArgb(255, 245, 245, 245), 0);
			add_legend(legend, "2차 필드 (내륙 도시와 같은 색)", null, Color.FromArgb(255, 240, 50, 220), 1);
			add_legend(legend, "개인 농장 (개척도시와 같은 색)", null, Color.FromArgb(255, 20, 140, 40), 1);
			legend.DropDownItems.Add(new ToolStripSeparator());
			foreach (game_info.category c in m_db.GameInfo.categories) {
				if (c.map_count <= 0) continue;
				add_legend(legend, c.name + "  (확대하면 \"" + m_db.GameInfo.GetLetter(c) + "\")", game_info.GetShapePoints(m_db.GameInfo.GetShape(c)), m_db.GameInfo.GetColor(c), 0);
			}
			legend.DropDownItems.Add(new ToolStripSeparator());
			add_legend(legend, "끝낸 것 (지도에서 우클릭해 표시)", CHECK_POINTS, Color.FromArgb(255, 24, 160, 60), 0);
			return legend;
		}
		private static readonly PointF[] CHECK_POINTS = new PointF[] { new PointF(-1, .05f), new PointF(-.55f, -.35f), new PointF(-.2f, .15f), new PointF(.6f, -.85f), new PointF(1, -.45f), new PointF(-.15f, .9f) };
		internal static readonly PointF[] RECT_POINTS = new PointF[] { new PointF(-0.9f, -0.9f), new PointF(0.9f, -0.9f), new PointF(0.9f, 0.9f), new PointF(-0.9f, 0.9f) };
		internal static readonly PointF[] SMALL_RECT_POINTS = new PointF[] { new PointF(-0.65f, -0.65f), new PointF(0.65f, -0.65f), new PointF(0.65f, 0.65f), new PointF(-0.65f, 0.65f) };
		private void add_legend(ToolStripMenuItem parent, string text, PointF[] shape, Color color, int circle_kind) {
			ToolStripMenuItem item = new ToolStripMenuItem(text);
			item.Image = create_legend_image(shape, color, circle_kind);
			item.Disposed += delegate { if (item.Image != null) item.Image.Dispose(); };
			parent.DropDownItems.Add(item);
		}
		// 메뉴에 넣는 기호 그림. 지도와 같은 방식: 흰 테두리 + 진한 띠 + 색
		// shape 가 null 이면 원: circle_kind 1 점, 2 겹원, 3 원 안의 별
		internal static Bitmap create_legend_image(PointF[] shape, Color color, int circle_kind) {
			const int SIZE = 32;		// 메뉴가 화면 배율에 맞춰 줄여 쓴다
			Bitmap bmp = new Bitmap(SIZE, SIZE);
			Color dark = Color.FromArgb(255, color.R * 55 / 100, color.G * 55 / 100, color.B * 55 / 100);
			using (Graphics g = Graphics.FromImage(bmp)) {
				g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
				float c = SIZE / 2f;
				Color[] colors = new Color[] { Color.FromArgb(110, 0, 0, 0), Color.White, dark, color };
				float[] radius = new float[] { 14f, 14f, 11.5f, 9f };
				if (circle_kind == 1) radius = new float[] { 11f, 11f, 9f, 7f };
				for (int i = 0; i < colors.Length; i++) {
					float r = radius[i];
					float dy = (i == 0) ? 1.5f : 0;
					using (Brush b = new SolidBrush(colors[i])) {
						if (shape == null) {
							g.FillEllipse(b, c - r, c - r + dy, r * 2, r * 2);
						} else {
							PointF[] pts = new PointF[shape.Length];
							for (int k = 0; k < shape.Length; k++) pts[k] = new PointF(c + shape[k].X * r, c + shape[k].Y * r + dy);
							g.FillPolygon(b, pts);
						}
					}
				}
				if (circle_kind == 2) {
					g.FillEllipse(Brushes.White, c - 5, c - 5, 10, 10);
				} else if (circle_kind == 3) {
					PointF[] star = game_info.GetShapePoints(3);
					PointF[] pts = new PointF[star.Length];
					for (int k = 0; k < star.Length; k++) pts[k] = new PointF(c + star[k].X * 8, c + star[k].Y * 8);
					g.FillPolygon(Brushes.White, pts);
				}
			}
			return bmp;
		}
		private void add_display_popup_interval(ToolStripMenuItem parent, string text, int interval) {
			ToolStripMenuItem item = new ToolStripMenuItem(text);
			item.Checked = m_lib.setting.draw_popup_day_interval == interval;
			item.Click += delegate {
				m_lib.setting.draw_popup_day_interval = interval;
				m_lib.device.SetMustDrawFlag();
			};
			parent.DropDownItems.Add(item);
		}
		private void add_display_command(ToolStripItemCollection items, string text, EventHandler handler) {
			ToolStripMenuItem item = new ToolStripMenuItem(text);
			item.Click += handler;
			items.Add(item);
		}
		#endregion

		#region 동맹국 변경용 메뉴 관계
		/*-------------------------------------------------------------------------
		 동맹국 변경용 메뉴를 연다
		---------------------------------------------------------------------------*/
		public void ShowChangeDomainsMenuStrip(Point pos) {
			contextMenuStrip1.Show(this, pos);
		}

		/*-------------------------------------------------------------------------
		 동맹국변경
		---------------------------------------------------------------------------*/
		private void ToolStripMenuItem_country0_Click(object sender, EventArgs e) { set_domain(GvoWorldInfo.Country.England); }
		private void ToolStripMenuItem_country1_Click(object sender, EventArgs e) { set_domain(GvoWorldInfo.Country.Spain); }
		private void ToolStripMenuItem_country2_Click(object sender, EventArgs e) { set_domain(GvoWorldInfo.Country.Portugal); }
		private void ToolStripMenuItem_country3_Click(object sender, EventArgs e) { set_domain(GvoWorldInfo.Country.Netherlands); }
		private void ToolStripMenuItem_country4_Click(object sender, EventArgs e) { set_domain(GvoWorldInfo.Country.France); }
		private void ToolStripMenuItem_country5_Click(object sender, EventArgs e) { set_domain(GvoWorldInfo.Country.Venezia); }
		private void ToolStripMenuItem_country6_Click(object sender, EventArgs e) { set_domain(GvoWorldInfo.Country.Turkey); }
		private void ToolStripMenuItem_country00_Click(object sender, EventArgs e) { set_domain(GvoWorldInfo.Country.Unknown); }

		// 도시 창의 국기를 좌클릭: 다음 나라로 바로 바꾼다(잉글랜드 → … → 오스만 투르크 → 잉글랜드. 사용자 요청 2026-12-25)
		public void CycleDomain() {
			if (m_item_window.info == null) return;
			int now = (int)m_item_window.info.MyCountry;
			int next = (now <= 0 || now >= GvoWorldInfo.PLAYER_COUNTRY_COUNT - 1) ? 1 : now + 1;
			set_domain((GvoWorldInfo.Country)next);
			m_lib.device.SetMustDrawFlag();
		}


		/*-------------------------------------------------------------------------
		 동맹국변경
		---------------------------------------------------------------------------*/
		private void set_domain(GvoWorldInfo.Country country) {
			if (m_item_window.info == null) return;

			// 업데이트
			if (!m_db.World.SetDomain(m_item_window.info.Name, country)) return;
			report_domain(m_item_window.info.Name, country, true, m_db.World.MyServer);		// 화면에 보는 서버의 것을 바꾼다

			// 갱신되었다
			string str = m_db.World.GetNetUpdateString(m_item_window.info.Name);
			if (str == null) return;

			// 서버에 갱신 정보를 보낸다
			// 오프라인 모드일 때는 보내지 않는다
			if (!m_lib.setting.connect_network) return;

			// 아무래도 변경할 수 없게 된 듯?
			// 오리지널 교역Map 에서도 변경할 수 없다
			//			str	= Useful.UrlEncodeShiftJis(str);
			Console.WriteLine("동맹국변경:" + HttpDownload.Download(def.URL_HP_ORIGINAL + @"/gvgetdomain.cgi?" + str, Encoding.UTF8));

			//			str				= "/gvgetdomain.cgi?" + str;
			//			string	Data	= tcp_text.Download("gvtrademap.daa.jp", str, Encoding.UTF8);
		}
		#endregion

		#region 메인 윈도우 우클릭 메뉴
		/*-------------------------------------------------------------------------
		 메인 윈도우
		 우클릭 메뉴
		---------------------------------------------------------------------------*/
		private void main_window_context_menu(Point p) {
			m_memo_icon_pos = m_lib.loop_image.MousePos2GlobalPos(p);
			m_memo_icon_data = m_db.MapMark.FindData(m_memo_icon_pos);

			if (m_memo_icon_data == null) {
				edit_memo_icon_ToolStripMenuItem.Enabled = false;
				remove_memo_icon_ToolStripMenuItem.Enabled = false;
			} else {
				edit_memo_icon_ToolStripMenuItem.Enabled = true;
				remove_memo_icon_ToolStripMenuItem.Enabled = true;
			}

			// 해역 변동 시스템 갱신
			string name = m_db.SeaArea.Find(m_memo_icon_pos);
			if (name == null) {
				normal_sea_area_ToolStripMenuItem.Text = "--을 위험해역(일반 상태)으로 설정";
				normal_sea_area_ToolStripMenuItem.Enabled = false;
				safty_sea_area_ToolStripMenuItem.Text = "--을 안전해역으로 설정";
				safty_sea_area_ToolStripMenuItem.Enabled = false;
				lawless_sea_area_ToolStripMenuItem.Text = "--을 무법해역으로 설정";
				lawless_sea_area_ToolStripMenuItem.Enabled = false;
			} else {
				normal_sea_area_ToolStripMenuItem.Text = name + "을 위험해역(일반 상태)으로 설정";
				normal_sea_area_ToolStripMenuItem.Enabled = true;
				safty_sea_area_ToolStripMenuItem.Text = name + "을 안전해역으로 설정";
				safty_sea_area_ToolStripMenuItem.Enabled = true;
				lawless_sea_area_ToolStripMenuItem.Text = name + "을 무법해역으로 설정";
				lawless_sea_area_ToolStripMenuItem.Enabled = true;
			}
			// 게임 자료의 점
			if (m_game_info_done_menu != null) {
				bool is_done;
				string marker = m_db.GameInfo.FindMarker(m_memo_icon_pos, out is_done);
				m_game_info_done_menu.Enabled = marker != null;
				m_game_info_done_menu.Visible = marker != null;		// 해당하는 점이 없으면 메뉴에 두지 않는다
				if (marker == null) m_game_info_done_menu.Text = "게임 자료의 점을 끝낸 것으로 표시";
				else m_game_info_done_menu.Text = "[" + marker + "] " + (is_done ? "끝낸 표시 지우기" : "끝낸 것으로 표시");
			}
			// 항해 계획: 누른 자리에 장소가 있으면 그 장소, 없으면 그 좌표
			if (m_voyage_goal_menu != null) {
				m_voyage_place = m_db.World.FindInfoAt(m_lib.loop_image.MousePos2GlobalPos(transform.ToVector2(p)), m_lib.loop_image.ImageScale);
				Point gpos = transform.map_pos2_game_pos(m_memo_icon_pos, m_lib.loop_image);
				string at = "  (" + ((m_voyage_place != null) ? m_voyage_place.Name : gpos.X.ToString() + ", " + gpos.Y.ToString()) + ")";
				m_voyage_start_menu.Text = "출발지로 설정" + at;
				m_voyage_via_menu.Text = "중계지로 추가" + at;
				m_voyage_goal_menu.Text = "목적지로 설정" + at;
				m_voyage_clear_menu.Visible = !m_voyage.IsEmpty;
			}
			contextMenuStrip2.Show(this, p);
		}

		/*-------------------------------------------------------------------------
		 항해 계획(voyage_plan)과 추천 항로(route_planner)
		 출발지는 정해 둔 곳, 게임 화면에서 읽은 도시, 내 배의 측량 좌표, 계획에서 도착해 있는 곳, 앱을 끄기 전에 있던 곳,
		 마지막에 들른 곳 순이다. 아무것도 모를 때만 왼쪽 창에 열린 장소를 쓴다(다시 켤 때마다 그 도시로 바뀌었다, 사용자 지적 2027-01-01)
		---------------------------------------------------------------------------*/
		public voyage_plan Voyage { get { return m_voyage; } }
		public bool IsRouteBusy { get { return m_route_planner.IsBusy || (m_ride_wait != null); } }
		public string VoyageFrom { get { return m_voyage_from; } }		// 지금 그린 항로의 출발지
		private string m_voyage_from { get { return m_cur.voyage_from; } set { m_cur.voyage_from = value; } }
		private string m_voyage_key { get { return m_cur.voyage_key; } set { m_cur.voyage_key = value; } }
		private List<voyage_plan.stop> m_voyage_ports { get { return m_cur.ports; } set { m_cur.ports = value; } }
		private DateTime m_route_replan_time { get { return m_cur.replan_time; } set { m_cur.replan_time = value; } }
		private GvoWorldInfo.Info m_voyage_place;		// 지도 메뉴를 띄운 자리의 장소
		// 바다나 필드가 아니라 도시에 있으면 그 이름(필드에 있는 동안 m_game_city 는 떠나온 도시다)
		private string town_name { get { return ((m_where_sea == "") && (m_cur.field == "")) ? m_game_city : ""; } }

		private bool get_route_start(out Point pos, out string name) {
			pos = Point.Empty;
			name = "";
			if (m_voyage.Start != null) { pos = m_voyage.Start.port_pos; name = m_voyage.Start.port; return true; }
			ship_state at = (m_cur.Where == "") ? GetPlaceShip(m_cur) : m_cur;		// 함대로 함께 다니면 읽힌 쪽의 자리
			GvoWorldInfo.Info info = m_db.World.FindInfo(at.LandPlace);		// 필드면 그 필드로 들어가는 항구(측량 좌표는 앞 항해의 것일 수 있다)
			if ((info == null) && at.HasPos) { pos = at.pos; name = "내 배"; return true; }
			voyage_plan.stop here = m_voyage.Next;
			if ((info == null) && (here != null) && here.is_here) { pos = here.port_pos; name = here.port; return true; }
			char_profile last = m_cur.Profile;
			if (info == null) info = m_db.World.FindInfo(last.last_place);
			if ((info == null) && (last.last_pos.X >= 0)) { pos = last.last_pos; name = "내 배 (지난 자리)"; return true; }
			if ((info == null) && (m_voyage.LastDone != null)) { pos = m_voyage.LastDone.port_pos; name = m_voyage.LastDone.port; return true; }
			if (info == null) info = m_item_window.info;
			if (info == null) return false;
			voyage_plan.stop s = m_voyage.Make(info);
			pos = s.port_pos;
			name = s.port;
			return true;
		}
		private void set_voyage_from_map(voyage_place_form.role role) {
			set_voyage(role, (m_voyage_place != null) ? m_voyage.Make(m_voyage_place) : voyage_plan.Make(transform.map_pos2_game_pos(m_memo_icon_pos, m_lib.loop_image)));
		}
		private void set_voyage(voyage_place_form.role role, voyage_plan.stop s) {
			if (role == voyage_place_form.role.start) m_voyage.SetStart(s);
			else if (role == voyage_place_form.role.goal) m_voyage.SetGoal(s);
			else {
				Point from;
				string name;
				bool has_from = get_route_start(out from, out name);
				m_voyage.AddVia(s, from, has_from);
			}
			m_item_window.SetView(item_window.VIEW_SAIL);
		}
		private void add_voyage_quest(string name, string kind, int id, string places, string dest, bool is_replace) {
			treasure_maps.map m = (kind == voyage_plan.KIND_MAP) ? treasure_maps.FindId(id) : null;
			if (m != null) name = m.key;		// 백과사전과 도시 창은 이름만 준다. 가진 보물지도와 같은 이름으로 넣는다
			if (!is_replace && m_voyage.HasQuest(name)) { add_toast("이미 항해 계획에 있습니다: " + name); return; }
			Point from;
			string from_name;
			bool has_from = get_route_start(out from, out from_name);
			List<voyage_plan.stop> stops = m_voyage.FromQuest(name, kind, id, places, dest, from, has_from);
			if (stops == null) { add_toast("항해 계획: 「" + name + "」의 자료에서 갈 곳을 찾지 못했습니다"); return; }
			m_voyage.AddQuest(stops, is_replace);
			m_item_window.SetView(item_window.VIEW_SAIL);
			add_toast("항해 계획에 넣음: 「" + name + "」 " + stops.Count.ToString() + "곳");
		}
		// 해역조사의 필수 지점을 차례대로
		private void add_voyage_survey(string sea, bool is_replace) {
			string name = game_info_form.SURVEY_SEA + ": " + sea;
			if (!is_replace && m_voyage.HasQuest(name)) { add_toast("이미 항해 계획에 있습니다: " + name); return; }
			List<voyage_plan.stop> stops = new List<voyage_plan.stop>();
			foreach (KeyValuePair<game_info.category, game_info.point> p in survey_points(sea)) {
				if (!p.Value.note.StartsWith("필수")) continue;
				voyage_plan.stop s = voyage_plan.Make(p.Value.gpos);
				s.name = s.port = p.Value.name;
				s.quest = name;
				s.kind = voyage_plan.KIND_SURVEY;
				s.note = ((stops.Count == 0) ? "항해도에서 " + sea + "의 조사를 시작하고 " : "") + p.Value.gpos.X.ToString() + "," + p.Value.gpos.Y.ToString() + " 근처에서 인식";
				stops.Add(s);
			}
			if (stops.Count == 0) return;
			m_voyage.AddQuest(stops, is_replace);
			m_item_window.SetView(item_window.VIEW_SAIL);
			add_toast("항해 계획에 넣음: " + name + " " + stops.Count.ToString() + "곳");
		}
		private List<KeyValuePair<game_info.category, game_info.point>> survey_points(string sea) {
			List<KeyValuePair<game_info.category, game_info.point>> res = new List<KeyValuePair<game_info.category, game_info.point>>();
			foreach (game_info.category c in m_db.GameInfo.categories) {
				if (c.name != game_info_form.SURVEY_SEA) continue;
				foreach (game_info.point p in c.points) { if (p.has_pos && (p.group == sea)) res.Add(new KeyValuePair<game_info.category, game_info.point>(c, p)); }
			}
			return res;
		}
		static private string survey_sea(string name) { return name.StartsWith(game_info_form.SURVEY_SEA + ": ") ? name.Substring(game_info_form.SURVEY_SEA.Length + 2) : name; }
		public void ShowVoyagePlaces() {
			using (voyage_place_form dlg = new voyage_place_form(m_db, delegate(voyage_place_form.role role, GvoWorldInfo.Info i) { set_voyage(role, m_voyage.Make(i)); })) dlg.ShowDialog(this);
		}
		// 남만무역에 가져갈 것을 어디서 사서 갈지 고르는 창(사용자 요청 2026-12-31)
		public void ShowNanbanRoute(string city, string item) {
			Point from;
			string from_name;
			bool has_from = get_route_start(out from, out from_name);
			using (nanban_route_form dlg = new nanban_route_form(m_db, m_voyage, m_route_planner, from, from_name, has_from, city, item, make_nanban_plan)) dlg.ShowDialog(this);
		}
		private void make_nanban_plan(List<voyage_plan.stop> stops, bool is_replace, string text) {
			// 교역품을 싣고 가는 계획이다. "교역품 없음"인 채로 두면 싣고는 못 가는 운하·마차를 고른다
			if (m_lib.setting.route_cargo == 0) {
				m_lib.setting.route_cargo = voyage_rides.CARGOS.Length - 1;
				add_toast("실은 교역품: " + voyage_rides.CARGOS[m_lib.setting.route_cargo]);
			}
			if (is_replace) {
				voyage_plan.stop start = m_voyage.Start;		// 정해 둔 출발지는 그대로 둔다
				m_voyage.AddQuest(stops, true);
				if (start != null) m_voyage.SetStart(start);
			} else {
				// 이미 그 도시로 가는 계획이면 살 곳만 덜 돌아가는 자리에 넣는다
				voyage_plan.stop goal = stops[stops.Count - 1], old = m_voyage.Stops.Find(delegate(voyage_plan.stop s) { return !s.is_done && (s.name == goal.name); });
				if ((old != null) && (m_voyage.Stops.IndexOf(old) == m_voyage.Stops.Count - 1)) {
					old.is_goal = true;
					if (old.note.IndexOf(goal.note) < 0) old.note += ((old.note != "") ? "\n" : "") + goal.note;
					stops.RemoveAt(stops.Count - 1);
					Point from;
					string from_name;
					bool has_from = get_route_start(out from, out from_name);
					foreach (voyage_plan.stop s in stops) {
						m_voyage.AddVia(s, from, has_from);
						from = s.port_pos;
					}
				} else m_voyage.AddQuest(stops, false);
			}
			m_item_window.SetView(item_window.VIEW_SAIL);
			add_toast("항해 계획에 넣음: " + text);
		}
		public void ShowVoyageRides() {		// 항해 계획의 이동 수단·조건 고르기
			using (voyage_ride_form dlg = new voyage_ride_form(m_lib.setting, m_voyage.Rides)) dlg.ShowDialog(this);
		}
		public void ShowEraQuests(string era) {		// 백과사전에서 그 시대의 호칭을 주는 퀘스트("15세기-1")
			ShowLinked("");
			m_game_info_form.ShowEraQuests(era);
		}
		public void ShowInfoCategory(string name) {
			ShowLinked("");
			m_game_info_form.ShowCategory(name);
		}
		public void ShowVoyageQuests() {
			ShowLinked("");
			m_game_info_form.ShowQuests("", false);
			add_toast("퀘스트를 골라 오른쪽 위의 단추를 누르세요");
		}
		/*-------------------------------------------------------------------------
		 가진 보물지도(사용자 요청 2027-01-02). 소유물품·보관함 창에서 고른 것을 그 캐릭터의 것으로 적어 두고
		 항해 화면에 갈 곳과 계획에 더하면 늘어나는 뱃길을 보인다. 기록은 quest_log 를 쓴다(name 은 treasure_maps.map.key)
		---------------------------------------------------------------------------*/
		private void see_treasure(gvo_treasure_reader.item t) {
			treasure_maps.map m = treasure_maps.Match(t.name, t.text);
			m_cur.seen_map = m;
			m_cur.seen_map_name = t.name;
			m_lib.device.SetMustDrawFlag();
			if (m == null) { add_toast("보물지도: " + t.name + " (자료에서 가리지 못함)", TOAST_WHERE); return; }
			if (!m_db.MapLog.Take(m_cur.Profile.id, m.key, m.id.ToString())) return;
			add_toast("보물지도 +1: " + m.key + "  →  " + m.Where + (m.HasDiscovery ? " · 발견물 " + m.discovery + " (" + TreasureFoundText(m_cur, m) + ")" : " · 발견물 없음"), TOAST_WHERE);
		}
		// 발견물을 이미 찾았는가(그 캐릭터의 끝낸 기록). 이름이 같은 발견물이 둘이면 하나라도 찾았을 때
		public bool IsTreasureFound(ship_state ship, treasure_maps.map m) {
			if (!m.HasDiscovery) return false;
			bool r = false;
			m_db.GameInfo.WithChar(ship.Profile.id, delegate {
				foreach (game_details.discovery d in game_details.GetDiscoveries()) if ((d.name == m.discovery) && m_db.GameInfo.IsDoneName(game_details.KIND_DISCOVERY, d.key)) r = true;
			});
			return r;
		}
		// 지도의 발견물을 찾았는가. 배가 둘이면 누구의 지도든 둘 다("1P O  2P X". 사용자 요청 2027-01-02)
		public string TreasureFoundText(ship_state ship, treasure_maps.map m) {
			if (!m.HasDiscovery) return "";
			return found_text(ship, delegate(ship_state x) { return IsTreasureFound(x, m); });
		}
		private string found_text(ship_state ship, Predicate<ship_state> is_found) {
			if (!IsTwoShips) return "발견 " + (is_found(ship) ? "O" : "X");
			string r = "";
			foreach (ship_state x in m_ships) if (x.client != null) r += ((r != "") ? "  " : "") + x.Label + (is_found(x) ? " O" : " X");
			return r;
		}
		/*-------------------------------------------------------------------------
		 렐릭·레거시(사용자 요청 2027-01-02. database/relic_book.cs)
		---------------------------------------------------------------------------*/
		private Dictionary<string, bool> m_quest_names;
		private ICollection<string> quest_names {
			get {
				if (m_quest_names == null) {
					load_quests();
					m_quest_names = new Dictionary<string, bool>();
					foreach (game_quest q in m_quests) m_quest_names[q.name] = true;
				}
				return m_quest_names.Keys;
			}
		}
		public List<relic_book.theme> GetRelicThemes() { return relic_book.Get(m_db.GameInfo, quest_names); }
		// 레거시는 발견물 목록에도 나오므로 둘 가운데 하나라도 적혀 있으면 찾은 것이다
		public bool IsRelicFound(ship_state ship, relic_book.item t) {
			bool r = false;
			m_db.GameInfo.WithChar(ship.Profile.id, delegate { r = is_relic_done(t); });
			return r;
		}
		private bool is_relic_done(relic_book.item t) {
			if (m_db.GameInfo.IsDone(t.c, t.p)) return true;
			return (t.kind == relic_book.LEGACY) && game_details.GetDiscoveries().Exists(delegate(game_details.discovery d) { return (d.name == t.name) && m_db.GameInfo.IsDoneName(game_details.KIND_DISCOVERY, d.key); });
		}
		public string RelicFoundText(relic_book.item t) {
			return found_text(SelectedShip, delegate(ship_state x) { return IsRelicFound(x, t); });
		}
		public void SetRelicFound(ship_state ship, relic_book.item t, bool is_found) {
			m_db.GameInfo.WithChar(ship.Profile.id, delegate {
				m_db.GameInfo.SetDone(t.c, t.p, is_found);
				if (t.kind != relic_book.LEGACY) return;
				List<game_details.discovery> list = game_details.GetDiscoveries().FindAll(delegate(game_details.discovery d) { return d.name == t.name; });
				if (!is_found) foreach (game_details.discovery d in list) m_db.GameInfo.SetDoneName(game_details.KIND_DISCOVERY, d.key, false);
				else if (list.Count == 1) m_db.MarkDiscovery(list[0]);
			});
			if (is_found && ship.voyage.HasQuest(t.name)) ship.voyage.FinishQuest(t.name);
			m_db.GameInfo.SaveDone();
			UpdateGameInfoDone();
			m_item_window.RefreshList();
		}
		public void PlanRelic(ship_state ship, relic_book.item t) {
			with_ship(ship, delegate {
				if (m_voyage.HasQuest(t.name)) return;
				List<voyage_plan.stop> stops = m_voyage.FromRelic(t);
				if (stops == null) { add_toast("항해 계획: 「" + t.name + "」의 자료에서 갈 곳을 찾지 못했습니다"); return; }
				m_voyage.AddQuest(stops, false);
				add_toast("항해 계획에 넣음: 「" + t.name + "」 → " + stops[stops.Count - 1].name);
			});
		}
		public void PlanQuest(ship_state ship, string name) { with_ship(ship, delegate { PlanTakenQuest(name); }); }
		// 가진 것 가운데 고른 조건에 맞는 것을 가까운 순으로. 거리를 모르면 맨 뒤
		public List<KeyValuePair<treasure_maps.map, float>> GetTreasures(ship_state ship) {
			List<KeyValuePair<treasure_maps.map, float>> r = new List<KeyValuePair<treasure_maps.map, float>>();
			List<quest_advice.item> far = (ship.map_work != null) ? ship.map_work.result : null;
			foreach (quest_log.entry e in m_db.MapLog.GetActive(ship.Profile.id)) {
				treasure_maps.map m = find_treasure(e);
				if (m == null) continue;
				if ((m_lib.setting.treasure_filter != 0) && (m.HasDiscovery != (m_lib.setting.treasure_filter == 1))) continue;
				if (m_lib.setting.treasure_new && IsTreasureFound(ship, m)) continue;
				quest_advice.item t = (far == null) ? null : far.Find(delegate(quest_advice.item x) { return x.quest.id == m.id; });
				r.Add(new KeyValuePair<treasure_maps.map, float>(m, ship.voyage.HasQuest(m.key) ? -1 : (t != null) ? t.extra : float.MaxValue));
			}
			r.Sort(delegate(KeyValuePair<treasure_maps.map, float> a, KeyValuePair<treasure_maps.map, float> b) {
				int c = a.Value.CompareTo(b.Value);
				return (c != 0) ? c : String.CompareOrdinal(a.Key.key, b.Key.key);
			});
			return r;
		}
		static private treasure_maps.map find_treasure(quest_log.entry e) {
			int id;
			return (int.TryParse(e.city, out id) ? treasure_maps.FindId(id) : null) ?? treasure_maps.Find(e.name);
		}
		public bool PlanTreasure(ship_state ship, treasure_maps.map m) {
			bool r = false;
			with_ship(ship, delegate {
				if (m_voyage.HasQuest(m.key)) return;
				Point from;
				string name;
				bool has_from = get_route_start(out from, out name);
				List<voyage_plan.stop> stops = m_voyage.FromQuest(m.key, voyage_plan.KIND_MAP, m.id, "", "", from, has_from);
				if (stops == null) { add_toast("항해 계획: 「" + m.key + "」의 자료에서 갈 곳을 찾지 못했습니다"); return; }
				m_voyage.AddQuest(stops, false);
				add_toast("항해 계획에 넣음: 「" + m.key + "」 → " + stops[stops.Count - 1].name);
				r = true;
			});
			return r;
		}
		// 지도를 썼다: 가진 목록에서 빼고 발견물을 찾은 것으로 적는다
		public void UseTreasure(ship_state ship, treasure_maps.map m) {
			string found = finish_treasure(ship, m);
			if (ship.voyage.HasQuest(m.key)) ship.voyage.FinishQuest(m.key);
			m_db.GameInfo.SaveDone();
			UpdateGameInfoDone();
			m_item_window.RefreshList();
			add_toast("보물지도를 썼음: 「" + m.key + "」" + found);
		}
		// 지도를 끝냈다: 가진 목록에서 빼고, 서고 지도와 발견물을 그 캐릭터의 끝낸 것으로 적는다. 발견물을 적었는지의 글을 돌려준다
		// 서고 지도의 기록은 백과사전과 같은 이름(name)으로 한다. 계획과 가진 목록의 이름(key)에는 발견물이 붙어 있을 수 있다
		private string finish_treasure(ship_state ship, treasure_maps.map m) {
			m_db.MapLog.End(ship.Profile.id, m.key, quest_log.DONE);
			List<game_details.discovery> found = m.HasDiscovery ? game_details.GetDiscoveries().FindAll(delegate(game_details.discovery d) { return d.name == m.discovery; }) : new List<game_details.discovery>();
			m_db.GameInfo.WithChar(ship.Profile.id, delegate {
				m_db.GameInfo.SetDoneName(voyage_done_kind(voyage_plan.KIND_MAP), m.name, true);
				if ((found.Count == 1) && !m_db.GameInfo.IsDoneName(game_details.KIND_DISCOVERY, found[0].key)) m_db.MarkDiscovery(found[0]);
			});
			if (!m.HasDiscovery) return "";
			if (found.Count == 1) return " · 발견물 " + m.discovery;
			return " · 발견물 " + m.discovery + ((found.Count > 1) ? "은(는) 이름이 같은 것이 여럿이라 적지 못했습니다. 백과사전에서 체크하세요" : "은(는) 발견물 목록에 없어 적지 못했습니다");
		}
		private string[] get_treasure_lines(ship_state ship) {
			treasure_maps.map m = ship.seen_map;
			int count = m_db.MapLog.GetActive(ship.Profile.id).Count;
			string head = "보물지도   ·   " + ((m != null) ? m.name : ship.seen_map_name) + "      읽은 지도 " + count.ToString() + "장";
			if (m == null) return new string[] { head, "이름이 같은 지도가 여럿이거나 자료에 없어 가리지 못했습니다" };
			List<string> r = new List<string>();
			r.Add(head);
			r.Add((m.HasDiscovery ? "발견물  " + m.discovery + "      " + TreasureFoundText(ship, m) : "발견물 없음") + "      목적지  " + m.Where);
			quest_advice.item t = ((ship.map_work == null) || (ship.map_work.result == null)) ? null : ship.map_work.result.Find(delegate(quest_advice.item x) { return x.quest.id == m.id; });
			r.Add("스킬  " + ((m.skill != "") ? m.skill : "모름") + (ship.voyage.HasQuest(m.key) ? "      항해 계획에 있음" : (t != null) ? "      지금 계획에 +" + t.extra.ToString("#,0") : ""));
			string guide = (m.guide != "") ? m.guide.Replace("\n", "  ") : m.hint;
			if (guide != "") r.Add(guide);
			return r.ToArray();
		}
		// 가진 지도마다 지금 계획에 더하면 늘어나는 뱃길을 뒤에서 잰다
		private void update_treasures() {
			ship_state ship = m_cur;
			if (unchecked(Environment.TickCount - ship.map_tick) < 1000) return;
			ship.map_tick = Environment.TickCount;
			List<quest_log.entry> own = m_db.MapLog.GetActive(ship.Profile.id);
			Point start;
			string name;
			if ((own.Count == 0) || !get_route_start(out start, out name)) {
				if (ship.map_work != null) { ship.map_work.is_stop = true; ship.map_work = null; }
				return;
			}
			// 항해하는 동안 조금 움직일 때마다 다시 재지 않는다
			if ((ship.map_start.X >= 0) && (Math.Abs(ship.map_start.X - start.X) < 150) && (Math.Abs(ship.map_start.Y - start.Y) < 150)) start = ship.map_start;
			ship.map_start = start;
			quest_advice.work w = new quest_advice.work() { is_all = true, start = start };
			foreach (voyage_plan.stop s in m_voyage.Stops) {
				if (s.is_done || s.is_auto) continue;
				if (s.is_goal) w.goal = s.port_pos;
				else if ((w.plan.Count == 0) || (w.plan[w.plan.Count - 1] != s.port_pos)) w.plan.Add(s.port_pos);
			}
			int begin = Environment.TickCount;
			w.key = ship.Profile.id.ToString() + "/" + start.ToString() + "/" + m_voyage.Version.ToString();
			foreach (quest_log.entry e in own) {
				treasure_maps.map m = find_treasure(e);
				if ((m == null) || m_voyage.HasQuest(m.key)) continue;
				List<Point> ports;
				if (!ship.map_ports.TryGetValue(m.id, out ports)) {
					if (unchecked(Environment.TickCount - begin) >= 20) { ship.map_tick -= 900; return; }		// 나머지는 다음에
					List<voyage_plan.stop> stops = m_voyage.FromQuest(m.key, voyage_plan.KIND_MAP, m.id, "", "", start, true);
					if (stops != null) {
						m.place = stops[stops.Count - 1].name;
						ports = new List<Point>();
						foreach (voyage_plan.stop s in stops) if ((ports.Count == 0) || (ports[ports.Count - 1] != s.port_pos)) ports.Add(s.port_pos);
					}
					ship.map_ports[m.id] = ports;
				}
				if (ports == null) continue;
				w.key += "," + m.id.ToString();
				w.quests.Add(new KeyValuePair<game_quest, List<Point>>(new game_quest() { name = m.key, id = m.id }, ports));
			}
			if (quest_advice.IsSame(ship.map_work, w.key)) return;
			if (ship.map_work != null) { ship.map_work.is_stop = true; w.result = ship.map_work.result; }		// 새로 잴 때까지 앞의 값을 보인다
			ship.map_work = w;
			quest_advice.Start(ship.planner, w);
		}
		// 퀘스트의 끝냄(백과사전의 체크 상자와 같은 기록)
		static private string voyage_done_kind(string kind) { return (kind == voyage_plan.KIND_MAP) ? "서고 지도" : "퀘스트"; }
		// 퀘스트를 끝낸 것으로(지금 보는 캐릭터의 기록. WithChar 안에서 부른다). 트레져 헌트는 백과사전의 그 줄과 같은 기록이다
		public void SetQuestDone(string name) {
			if (!relic_book.IsHunt(m_db.GameInfo, name)) { m_db.GameInfo.SetDoneName(voyage_done_kind(voyage_plan.KIND_QUEST), name, true); return; }
			relic_book.SetHuntDone(m_db.GameInfo, name, true);
			quest_done_changed(1u << m_db.GameInfo.DoneChar, name, true);		// 수행 중인 목록과 계획도 따라간다
		}
		public bool IsVoyageQuestDone(string kind, string name) {
			bool r = false;
			m_db.GameInfo.WithChar(SelectedShip.Profile.id, delegate { r = is_quest_done(kind, name); });		// 항해 화면에서 고른 캐릭터의 기록
			return r;
		}
		public bool IsQuestDone(ship_state ship, string name) {
			bool r = false;
			m_db.GameInfo.WithChar(ship.Profile.id, delegate { r = is_quest_done(voyage_plan.KIND_QUEST, name); });
			return r;
		}
		// 게임에서 고른 퀘스트를 끝냈는가. 배가 둘이면 둘 다("1P O · 2P X". 사용자 결정: 같은 모양의 O·X 로)
		public string QuestDoneText(ship_state ship, string name) {
			if (!IsTwoShips) return IsQuestDone(ship, name) ? "O" : "X";
			string r = "";
			foreach (ship_state x in m_ships) if (x.client != null) r += ((r != "") ? "  " : "") + x.Label + (IsQuestDone(x, name) ? " O" : " X");
			return r;
		}
		private bool is_quest_done(string kind, string name) {
			if (kind == voyage_plan.KIND_SURVEY) return !survey_points(survey_sea(name)).Exists(delegate(KeyValuePair<game_info.category, game_info.point> p) { return !m_db.GameInfo.IsDone(p.Key, p.Value); });
			if (relic_book.IsKind(kind)) {
				relic_book.item t = relic_book.Find(m_db.GameInfo, quest_names, kind, name);
				return (t != null) && is_relic_done(t);
			}
			if ((kind == voyage_plan.KIND_QUEST) && relic_book.IsHunt(m_db.GameInfo, name)) return relic_book.IsHuntDone(m_db.GameInfo, name);
			treasure_maps.map m = (kind == voyage_plan.KIND_MAP) ? treasure_maps.Find(name) : null;
			if (m != null) {
				// 같은 지도를 또 얻을 수 있고 이름이 같은 다른 지도도 있어, 아직 가지고 있으면 끝낸 것이 아니다
				if (m_db.MapLog.IsActive(m_db.GameInfo.DoneChar, m.key)) return false;
				name = m.name;
			}
			return m_db.GameInfo.IsDoneName(voyage_done_kind(kind), name);
		}
		public void SetVoyageQuestDone(string kind, string name) {
			if (relic_book.IsKind(kind)) {
				relic_book.item t = relic_book.Find(m_db.GameInfo, quest_names, kind, name);
				if (t != null) SetRelicFound(SelectedShip, t, true);
				add_toast("끝낸 것으로 표시: 「" + name + "」");
				return;
			}
			treasure_maps.map m = (kind == voyage_plan.KIND_MAP) ? treasure_maps.Find(name) : null;
			string found = (m != null) ? finish_treasure(SelectedShip, m) : "";
			if (m == null) m_db.GameInfo.WithChar(SelectedShip.Profile.id, delegate {
				if (kind == voyage_plan.KIND_QUEST) SetQuestDone(name);
				else if (kind == voyage_plan.KIND_SURVEY) { foreach (KeyValuePair<game_info.category, game_info.point> p in survey_points(survey_sea(name))) m_db.GameInfo.SetDone(p.Key, p.Value, true); }
				else m_db.GameInfo.SetDoneName(voyage_done_kind(kind), name, true);
			});
			m_db.GameInfo.SaveDone();
			UpdateGameInfoDone();
			m_item_window.RefreshList();
			add_toast("끝낸 것으로 표시: 「" + name + "」" + found);
		}
		// 침몰선 조각지도의 범위가 모두 보이게 옮긴다
		public void ShowWreck(wreck_map.entry w) {
			if (!w.is_shown) m_wreck_map.Show(w, true);
			Vector2 size = m_lib.device.client_size;
			float rate = m_lib.loop_image.ImageSize.X / (float)def.GAME_WIDTH;
			float left = setting_window.BASE_WIDTH * Useful.GetDpiRatio();
			float fit = Math.Min((size.X - left * 2) / (w.area.Width * rate), size.Y / (w.area.Height * rate)) * 0.9f;
			float scale = ZOOM_SCALES[0];
			foreach (float z in ZOOM_SCALES) if (z <= fit) scale = z;
			m_lib.loop_image.SetScale(scale, client_center(), true);
			CenterMap(w.Center);
			m_lib.device.SetMustDrawFlag();
		}
		public void CenterMap(Point gpos) {
			m_lib.setting.centering_gpos = gpos;
			m_lib.setting.req_centering_gpos.Request();
		}
		// 앞의 곳에서 이곳까지의 뱃길. 모르거나 배로 가지 않으면 -1
		public float GetVoyageLeg(voyage_plan.stop s) {
			int i = m_voyage_ports.IndexOf(s);
			if ((i >= 0) && is_ride(i)) return -1;
			return (i < 0) ? -1 : (i > 0) ? m_route_planner.GetRestLength(i - 1) : m_route_planner.Length;
		}
		// i 번째 항구까지 지름길로 가는가. 타는 항구를 지나쳐 바다에 나왔으면 배로 간다
		private bool is_ride(int i) {
			voyage_plan.stop s = m_voyage_ports[i];
			return (s.ride != null) && (s.ride_from == ((i > 0) ? m_voyage_ports[i - 1].port : m_voyage_from));
		}
		// 지름길(마차, 철도, 운하, 캐러밴)을 다시 고른다. 뒤에서 계산하는 동안은 true
		private string m_ride_key { get { return m_cur.ride_key; } set { m_cur.ride_key = value; } }
		private string m_ride_from { get { return m_cur.ride_from; } set { m_cur.ride_from = value; } }
		private List<voyage_rides.node> m_ride_wait { get { return m_cur.ride_wait; } set { m_cur.ride_wait = value; } }
		private bool update_rides() {
			GlobalSettings s = m_lib.setting;
			voyage_rides rides = m_voyage.Rides;
			rides.Nation = (m_cur.Profile.country != GvoWorldInfo.Country.Unknown) ? m_cur.Profile.country : s.country;
			Point from;
			string from_name;
			bool has_from = get_route_start(out from, out from_name);
			// 배의 자리를 모를 때는 왼쪽 창의 도시에서 어림한 것이라 그 도시가 바뀌면 다시 고른다
			bool is_sure = (m_voyage.Start != null) || (town_name != "") || m_cur.HasPos || (m_voyage.LastDone != null);
			if (update_order(rides, from, from_name, has_from)) return true;
			string opt = s.route_rides.ToString() + "/" + s.route_cargo.ToString() + "/" + s.route_timed.ToString() + "/" + s.route_poseidon.ToString() + "/" + s.route_knot.ToString() + "/" + s.route_ride_sec.ToString() + "/" + rides.Nation.ToString() + "/" + (is_sure ? "" : from_name) + "/";
			if (m_ride_key != opt + m_voyage.Shape.ToString()) {
				m_voyage.DropAuto();
				m_ride_key = opt + m_voyage.Shape.ToString();
				m_ride_wait = null;
				List<voyage_rides.ride> usable = rides.Usable(s);
				rides.SetCost(s);
				List<voyage_rides.node> nodes = m_voyage.PendingPorts().ConvertAll<voyage_rides.node>(delegate(voyage_plan.stop p) { return rides.Make(p, usable); });
				m_ride_from = has_from ? from_name : "";
				if ((nodes.Count == 0) || voyage_rides.IsPlain(nodes, usable)) {
					rides.SetSaved(nodes);
					m_voyage.ApplyRides(nodes, m_ride_from);
					return false;
				}
				m_ride_wait = nodes;
				ship_state ship = m_cur;		// 뒤에서 도는 동안 m_cur 가 바뀐다
				System.Threading.ThreadPool.QueueUserWorkItem(delegate {
					try {
						rides.Solve(ship.planner, from, from_name, has_from, nodes, usable);
					} catch {
						// 못 고르면 뱃길로만 간다
						foreach (voyage_rides.node n in nodes) { n.hops.Clear(); n.saved = 0; }
					}
					if (ship.ride_wait == nodes) ship.ride_done = nodes;		// 늦게 끝난 옛 계산이 새 것을 덮지 않게
				});
			}
			if (m_ride_wait == null) return false;
			// 잠그지 않는다. Solve 가 계산하는 내내 rides 를 잡고 있어 화면이 멈춘다
			if (m_cur.ride_done != m_ride_wait) return true;
			rides.SetSaved(m_ride_wait);
			m_voyage.ApplyRides(m_ride_wait, m_ride_from);
			m_ride_wait = null;
			return false;
		}
		// 새로 넣은 것이 있으면 들르는 순서를 다시 정한다(사용자 요청 2027-01-01). 뒤에서 계산하는 동안은 true
		private bool update_order(voyage_rides rides, Point from, string from_name, bool has_from) {
			voyage_rides.order_job job = m_cur.order_job;
			if ((job != null) && !job.is_done) return true;
			if (job != null) {
				m_cur.order_job = null;
				if (job.shape != m_voyage.Shape) m_voyage.WantOrder();		// 그동안 계획이 바뀌었다
				else if (m_voyage.ApplyOrder(job)) add_toast("항해 순서를 바꿈" + ((job.saved >= 1) ? ": " + job.saved.ToString("#,0") + " 짧아짐" : ""));
			}
			if (!m_lib.setting.route_order) return false;
			// 지금 있는 도시에서 할 수 있는 일이 뒤에 있으면 앞으로 당긴다(사용자 지적 2027-01-01)
			string town = m_cur.LandPlace;
			if (m_voyage.HasWorkAt(town)) {
				string key = town + "\n" + m_voyage.PendingKey;
				if (key != m_cur.order_key) { m_cur.order_key = key; m_voyage.WantOrder(); }
			}
			if (!m_voyage.IsOrderWanted) {
				m_voyage.ScholarFirst();
				return false;
			}
			m_voyage.DropAuto();
			List<voyage_rides.ride> usable = rides.Usable(m_lib.setting);
			rides.SetCost(m_lib.setting);
			job = m_voyage.MakeOrder(usable, town);
			if (job == null) return false;
			m_cur.order_job = job;
			ship_state ship = m_cur;		// 뒤에서 도는 동안 m_cur 가 바뀐다
			System.Threading.ThreadPool.QueueUserWorkItem(delegate {
				try {
					rides.Order(ship.planner, from, from_name, has_from, job, usable);
				} catch {
					job.result = null;		// 못 정하면 지금 차례를 둔다
				}
				job.is_done = true;
			});
			return true;
		}
		// 백과사전이나 도시 창에서 퀘스트를 체크했다: 수행 중인 목록과 항해 계획, HUD 도 함께 바꾼다(사용자 요청 2027-01-01)
		private void quest_done_changed(uint mask, string name, bool is_done) {
			for (int id = 0; id < 32; id++) {
				if ((mask & (1u << id)) == 0) continue;
				if (!(is_done ? m_db.QuestLog.End(id, name, quest_log.DONE) : m_db.QuestLog.Reopen(id, name))) continue;
				m_lib.device.SetMustDrawFlag();
				foreach (ship_state x in m_ships) {
					if (x.Profile.id != id) continue;
					if (is_done && x.voyage.HasQuest(name)) x.voyage.FinishQuest(name);
					with_ship(x, delegate {
						string old = m_toast_tag;
						m_toast_tag = IsTwoShips ? x.Label + " " : "";
						try { add_toast((is_done ? "퀘스트 달성: 「" : "다시 수행 중: 「") + name + "」", TOAST_ALWAYS, GvoWorldInfo.Server.Unknown, active_text()); } finally { m_toast_tag = old; }
					});
				}
			}
		}
		// HUD 의 소식 아래에 붙이는, 지금 캐릭터가 수행 중인 퀘스트
		private string active_text() {
			List<quest_log.entry> list = m_db.QuestLog.GetActive(m_cur.Profile.id);
			if (list.Count == 0) return "수행 중인 퀘스트 없음";
			string r = "";
			for (int i = 0; i < Math.Min(3, list.Count); i++) r += ((i > 0) ? " · " : "") + list[i].name;
			return "수행 중 " + list.Count.ToString() + "건  " + r + ((list.Count > 3) ? " 외" : "");
		}
		// 게임에서 퀘스트를 달성했다(사용자 요청 2027-01-01). 글에 이름이 없어 계획에서 고른다. 퀘스트와 그 발견물을 끝낸 것으로 적는다
		// 내 퀘스트 창의 "진행"에서 읽은 것(사용자 요청 2027-01-01). 채팅의 글을 놓쳤어도 이 창을 열면 맞춰진다
		private void see_progress(gvo_screen_reader.quest_progress p) {
			if (p.is_done) {
				// 이미 적은 것은 창을 열 때마다 또 알리지 않는다
				bool is_known = false;
				m_db.GameInfo.WithChar(m_cur.Profile.id, delegate { is_known = m_db.GameInfo.IsDoneName(voyage_done_kind(voyage_plan.KIND_QUEST), p.name); });
				if (!is_known || m_db.QuestLog.IsActive(m_cur.Profile.id, p.name)) finish_quest(p.name);
				return;
			}
			if (!m_voyage.SetProgress(p.name, p.count, p.is_all, m_cur.LandPlace)) return;
			m_cur.step_owed = 0;
			m_cur.step_time = DateTime.Now;
			voyage_plan.stop next = m_voyage.Next;
			add_toast("「" + p.name + "」 정보 " + (p.is_all ? "모두 입수" : p.count.ToString() + "개 입수") + ((next != null) ? "  →  다음 " + next.name : ""), TOAST_ALWAYS);
			m_lib.device.SetMustDrawFlag();
		}
		private void finish_quest(string name = "", bool is_strict = false) {
			if (name == "") {
				// 받아 둔 것 가운데서만 고른다. 계획에만 넣어 둔 것이 달성한 것으로 적혔다(2027-01-01)
				List<string> active = m_db.QuestLog.GetActive(m_cur.Profile.id).ConvertAll(delegate(quest_log.entry e) { return e.name; });
				name = m_voyage.FindAchieved(active, m_cur.LandPlace, m_cur.pos, m_cur.HasPos, is_strict);
				if (name == "") {
					add_toast("퀘스트 달성: 어느 것인지 몰라 적지 않음. " + ((active.Count > 0) ? "내 퀘스트 창에서 그 퀘스트를 열면 적습니다" : "백과사전의 퀘스트에서 체크해 주세요"), TOAST_ALWAYS, GvoWorldInfo.Server.Unknown, active_text());
					return;
				}
			}
			load_quests();
			game_quest q = m_quests.Find(delegate(game_quest x) { return x.name == name; });
			List<game_details.discovery> found = (q == null) || (q.Discovery == "") ? new List<game_details.discovery>() : game_details.GetDiscoveries().FindAll(delegate(game_details.discovery d) { return d.name == q.Discovery; });
			game_info info = m_db.GameInfo;
			m_db.QuestLog.End(m_cur.Profile.id, name, quest_log.DONE);		// 먼저 적는다. 알림은 아래에서 한 번만 낸다
			info.WithChar(m_cur.Profile.id, delegate {
				SetQuestDone(name);
				if ((found.Count == 1) && !info.IsDoneName(game_details.KIND_DISCOVERY, found[0].key)) m_db.MarkDiscovery(found[0]);		// 이름이 같은 발견물이 둘이면 어느 것인지 모른다
			});
			if (!info.SaveDone()) add_toast("끝낸 것을 저장하지 못했습니다. 디스크 공간을 확인해 주세요", TOAST_ALWAYS);
			m_voyage.FinishQuest(name);
			UpdateGameInfoDone();
			m_item_window.RefreshList();
			add_toast("퀘스트 달성: 「" + name + "」" + ((found.Count == 1) ? " · 발견물 " + found[0].name : ""), TOAST_ALWAYS, GvoWorldInfo.Server.Unknown, active_text());
		}
		/*-------------------------------------------------------------------------
		 와 있는 곳의 할 일을 차례로 끝낸다(사용자 요청 2027-01-01). 채팅에 나온 말로 안다:
		 말한 사람("학자와 4번 대화"의 횟수를 센다), "퀘스트 정보를 입수했습니다"(지금 할 일 끝), "필요한 정보가 갖추어졌습니다"(대화는 모두 끝)
		---------------------------------------------------------------------------*/
		private void count_talks(List<string> talkers) {
			foreach (string t in talkers.FindAll(delegate(string x) { return x.StartsWith(gvo_screen_reader.QUEST_TARGET); })) {
				talkers.Remove(t);
				string quest = m_voyage.SetTarget(t.Substring(gvo_screen_reader.QUEST_TARGET.Length));
				if (quest == "") continue;
				m_cur.step_time = DateTime.Now;
				voyage_plan.stop n = m_voyage.Stops.Find(delegate(voyage_plan.stop o) { return (o.quest == quest) && !o.is_done; });
				add_toast("「" + quest + "」" + ((n != null) ? "  다음 " + n.name + ((n.note != "") ? ": " + n.FirstNote : "") : ""), TOAST_ALWAYS);
			}
			if (talkers.Remove(gvo_screen_reader.QUEST_INFO_OLD)) m_cur.old_info = DateTime.Now;
			if (m_cur.old_info != DateTime.MinValue) {
				voyage_plan.stop s = m_voyage.Next;
				if ((DateTime.Now - m_cur.old_info).TotalSeconds > 60) m_cur.old_info = DateTime.MinValue;
				else if ((s != null) && s.is_here && (m_cur.LandPlace == s.name)) {
					m_cur.old_info = DateTime.MinValue;
					// 이 도시에서 이미 끝낸 곳이 있으면 그것의 글일 수 있다
					if (!m_voyage.Stops.Exists(delegate(voyage_plan.stop o) { return o.is_done && (o.name == s.name); })) talkers.Insert(0, gvo_screen_reader.QUEST_INFO_ALL);
				}
			}
			foreach (string t in talkers) {
				bool is_info = (t == gvo_screen_reader.QUEST_INFO) || (t == gvo_screen_reader.QUEST_INFO_ALL);
				if (t == gvo_screen_reader.QUEST_INFO) {
					// 대화 한 번에 정보 하나다(사용자의 화면 2027-01-01: 2번 대화에 두 번). 말한 사람으로 이미 끝낸 것을 다음 할 일로 또 세지 않는다
					if ((DateTime.Now - m_cur.step_time).TotalSeconds > 15) m_cur.step_owed = 0;
					if (m_cur.step_owed > 0) { m_cur.step_owed--; continue; }
				}
				bool is_recent = (DateTime.Now - m_cur.talk_time).TotalSeconds < 30;
				voyage_plan.stop s = voyage_plan.PickTalk(talk_stops(), is_info ? "" : t, is_recent ? m_cur.talk_stop : null);
				if (s == null) continue;
				if (!is_info) { m_cur.talk_stop = s; m_cur.talk_time = DateTime.Now; }
				string[] steps = s.Steps;
				int step = s.step;
				if (s.count_step != step) { s.count_step = step; s.talks = s.infos = s.talked; }
				if (t == gvo_screen_reader.QUEST_INFO_ALL) {
					while ((step < steps.Length) && (voyage_plan.TalkCount(steps[step]) > 0)) step++;
				} else if (t == gvo_screen_reader.QUEST_INFO) {
					int need = (step < steps.Length) ? voyage_plan.TalkCount(steps[step]) : 0;
					if (need == 0) continue;
					s.talked = Math.Max(s.talked, ++s.infos);
					if (s.talked < need) { m_voyage.Save(); continue; }
					m_cur.step_owed = 0;
					step++;
				} else {
					int i = step;
					while ((i < steps.Length) && ((voyage_plan.TalkCount(steps[i]) == 0) || !voyage_plan.IsTalkWith(steps[i], t))) i++;
					if (i >= steps.Length) continue;
					if (i != step) { s.step = s.count_step = step = i; s.talked = s.talks = s.infos = 0; }
					int need = voyage_plan.TalkCount(steps[i]);
					s.talked = Math.Max(s.talked, ++s.talks);
					if (s.talked < need) { m_voyage.Save(); continue; }		// 횟수는 HUD 의 할 일에 보인다
					m_cur.step_owed = Math.Max(0, need - s.infos);
					step++;
				}
				if (step == s.step) continue;
				m_cur.step_time = DateTime.Now;
				m_voyage.SetStep(s, step);
				if (!s.is_done) continue;
				voyage_plan.stop next = m_voyage.Next;
				add_toast("할 일 끝냄: " + s.name + ((next != null) ? "  →  다음 " + next.name : ""), TOAST_ALWAYS);
			}
		}
		// 지금 있는 도시에서 퀘스트마다 바로 할 차례인 곳. 받지 않고 계획에만 있는 퀘스트는 받은 것이 있으면 뺀다
		private List<voyage_plan.stop> talk_stops() {
			string place = m_cur.LandPlace;
			List<voyage_plan.stop> all = m_voyage.Stops;
			List<voyage_plan.stop> r = (place == "") ? new List<voyage_plan.stop>() : all.FindAll(delegate(voyage_plan.stop s) {
				return !s.is_done && !s.is_sea && !s.is_auto && (s.name == place) && ((s.quest == "") || (all.Find(delegate(voyage_plan.stop o) { return !o.is_done && !o.is_auto && (o.quest == s.quest) && (o.kind == s.kind); }) == s));
			});
			Predicate<voyage_plan.stop> is_taken = delegate(voyage_plan.stop s) { return (s.kind == voyage_plan.KIND_QUEST) && m_db.QuestLog.IsActive(m_cur.Profile.id, s.quest); };
			if (r.Exists(is_taken)) r.RemoveAll(delegate(voyage_plan.stop s) { return (s.kind == voyage_plan.KIND_QUEST) && !is_taken(s); });
			return r;
		}
		// 지금 있는 곳에서 잇달아 할 일이 있는 곳들(퀘스트가 여럿이면 여럿)
		private List<voyage_plan.stop> here_stops(ship_state ship, string place) {
			List<voyage_plan.stop> r = new List<voyage_plan.stop>();
			foreach (voyage_plan.stop s in ship.voyage.Stops) {
				if (s.is_done) continue;
				if (s.name != place) break;
				if (s.step < s.Steps.Length) r.Add(s);
			}
			return r;
		}
		/*-------------------------------------------------------------------------
		 함께 받기 좋은 퀘스트(quest_advice). 도시에 있는 동안 m_cur 의 것을 셈한다.
		 공략에서 들를 곳을 읽는 데 시간이 들어 매 프레임 조금씩 하고, 거리는 뒤에서 구한다
		---------------------------------------------------------------------------*/
		private readonly Dictionary<string, string> m_field_ports = new Dictionary<string, string>();
		// 걸어 들어가는 곳이면 배를 대는 도시, 배를 바로 대는 상륙지면 가장 가까운 도시. 모르면 ""
		private string field_port(string place) {
			if (String.IsNullOrEmpty(place)) return "";
			string r;
			if (m_field_ports.TryGetValue(place, out r)) return r;
			GvoWorldInfo.Info i = m_db.World.FindInfo(place);
			r = ((i == null) || (i.InfoType == GvoWorldInfo.InfoType.Sea)) ? "" : m_voyage.Make(i).port;
			i = (r != "") ? m_db.World.FindInfo(r) : null;
			if ((i == null) || (i.InfoType != GvoWorldInfo.InfoType.City)) {
				r = "";
				float best = float.MaxValue;
				if (i != null) foreach (GvoWorldInfo.Info c in m_db.World.World) {
					if ((c.InfoType != GvoWorldInfo.InfoType.City) || (c.GetCount(GvoWorldInfo.Info.GroupIndex._14) == 0)) continue;
					float len = (float)voyage_plan.Distance(voyage_plan.PortPos(c), voyage_plan.PortPos(i));
					if (len < best) { best = len; r = c.Name; }
				}
			}
			return m_field_ports[place] = r;
		}
		private void update_advice() {
			ship_state ship = m_cur;
			string city = town_name;
			// 켠 뒤 아직 있는 곳을 읽지 못했으면 마지막에 있던 도시
			if ((city == "") && (ship.Where == "")) {
				GvoWorldInfo.Info i = m_db.World.FindInfo(ship.Profile.last_place);
				if ((i != null) && (i.InfoType == GvoWorldInfo.InfoType.City)) city = ship.Profile.last_place;
			}
			if (city == "") {
				// 항해 중이나 필드에서는 계획에서 다음에 들를 도시에서 받을 것을 보인다(사용자 요청 2027-01-01: 항상 표시)
				foreach (voyage_plan.stop s in m_voyage.Stops) {
					if (s.is_done || s.is_auto || s.is_sea) continue;
					GvoWorldInfo.Info i = m_db.World.FindInfo(s.port);
					if ((i != null) && (i.InfoType == GvoWorldInfo.InfoType.City)) { city = s.port; break; }
				}
			}
			// 계획도 없이 필드에 있으면 걸어 들어온 항구의 것을 보인다
			if (city == "") city = field_port((ship.Where != "") ? ship.LandPlace : ship.Profile.last_place);
			if (city == "") {
				if (ship.advice != null) { ship.advice.is_stop = true; ship.advice = null; }
				ship.advice_city = "";
				return;
			}
			GvoWorldInfo.Info info = m_db.World.FindInfo(city);
			if (info == null) return;
			load_quests();
			if (ship.advice_city != city) {
				ship.advice_city = city;
				ship.advice_at = 0;
				ship.advice_stops.Clear();
				ship.active_stops.Clear();
				if (ship.advice != null) { ship.advice.is_stop = true; ship.advice = null; }
			}
			Point start = voyage_plan.PortPos(info);
			int begin = Environment.TickCount;
			for (; ship.advice_at < m_quests.Count; ship.advice_at++) {
				if (unchecked(Environment.TickCount - begin) >= 4) return;		// 다음 프레임에 이어서
				game_quest q = m_quests[ship.advice_at];
				if ((q.place != city) || (q.Discovery == "")) continue;
				List<Point> ports = get_quest_ports(q, start);
				if (ports != null) ship.advice_stops[q] = ports;
			}
			if (unchecked(Environment.TickCount - ship.advice_tick) < 1000) return;
			ship.advice_tick = Environment.TickCount;

			quest_advice.work w = new quest_advice.work();
			w.start = start;
			foreach (voyage_plan.stop s in m_voyage.Stops) {
				if (s.is_done || s.is_auto) continue;
				if (s.is_goal) w.goal = s.port_pos;
				else if ((w.plan.Count == 0) || (w.plan[w.plan.Count - 1] != s.port_pos)) w.plan.Add(s.port_pos);
			}
			// 받아 두었지만 계획에 없는 것도 함께 도는 것으로 셈한다
			string active = "";
			foreach (quest_log.entry e in m_db.QuestLog.GetActive(ship.Profile.id)) {
				if (m_voyage.HasQuest(e.name)) continue;
				List<Point> ports;
				if (!ship.active_stops.TryGetValue(e.name, out ports)) {
					game_quest q = m_quests.Find(delegate(game_quest x) { return x.name == e.name; });
					ports = (q != null) ? get_quest_ports(q, start) : null;
					ship.active_stops[e.name] = ports;
				}
				if (ports == null) continue;
				active += e.name + ",";
				foreach (Point p in ports) if ((w.plan.Count == 0) || (w.plan[w.plan.Count - 1] != p)) w.plan.Add(p);
			}
			game_quest seen = ((ship.quest != null) && (ship.client != null) && (ship.client.reader != null) && ship.client.reader.IsQuestOpen && !m_voyage.HasQuest(ship.quest.name)) ? ship.quest : null;
			if (seen != null) w.seen = get_quest_ports(seen, start);
			m_db.GameInfo.WithChar(ship.Profile.id, delegate {
				foreach (KeyValuePair<game_quest, List<Point>> q in ship.advice_stops)
					if (((seen == null) || (q.Key.name != seen.name)) && !m_voyage.HasQuest(q.Key.name) && !m_db.QuestLog.IsActive(ship.Profile.id, q.Key.name) && !is_quest_done(voyage_plan.KIND_QUEST, q.Key.name)) w.quests.Add(q);
			});
			w.key = city + "/" + ship.Profile.id.ToString() + "/" + m_voyage.Version.ToString() + "/" + active + "/" + ((w.seen != null) ? seen.id.ToString() : "") + "/" + w.quests.Count.ToString();
			if (quest_advice.IsSame(ship.advice, w.key)) return;
			if (ship.advice != null) { ship.advice.is_stop = true; w.result = quest_advice.Keep(ship.advice, w); }		// 새로 잴 때까지 앞의 값을 보인다(도시가 바뀌면 위에서 지웠다)
			ship.advice = w;
			quest_advice.Start(ship.planner, w);
		}
		// 그 퀘스트를 받은 뒤 배를 대는 곳들. 모르면 null
		private List<Point> get_quest_ports(game_quest q, Point start) {
			List<voyage_plan.stop> stops = m_voyage.FromQuest(q.name, voyage_plan.KIND_QUEST, q.id, q.place, q.price, start, true);
			if (stops == null) return null;
			voyage_plan.DropTake(stops);
			List<Point> r = new List<Point>();
			foreach (voyage_plan.stop s in stops) if ((r.Count == 0) ? (s.port_pos != start) : (r[r.Count - 1] != s.port_pos)) r.Add(s.port_pos);
			return (r.Count == 0) ? null : r;
		}
		// 게임에서 퀘스트를 받았다(의뢰 창에서 고르기만 한 것은 넣지 않는다. 사용자 결정 2027-01-01)
		private void take_quest(game_quest q) {
			if (q == null) return;
			string got = town_name;
			if ((got == "") && !String.IsNullOrEmpty(q.place) && (q.place.IndexOf(',') < 0)) got = q.place.Trim();		// 받는 곳이 하나뿐인 퀘스트
			m_db.QuestLog.Take(m_cur.Profile.id, q.name, got, true);
			m_lib.device.SetMustDrawFlag();
			if (m_lib.setting.route_quest) plan_quest(q, got);
			else add_toast("퀘스트 받음: 「" + q.name + "」", TOAST_WHERE);
		}
		// 내 퀘스트 창에 보이는 것은 받아 둔 퀘스트다. 앱을 꺼 둔 동안 받았으면 이때 적고 계획에 넣는다(사용자 요청 2027-01-01).
		// 이미 적혀 있으면 계획은 그대로 둔다(사용자가 계획에서 뺀 것일 수 있다)
		private void see_own_quest(string name) {
			gvo_screen_reader.quest_text t = new gvo_screen_reader.quest_text();
			t.name = name;
			game_quest q = FindGameQuest(t);
			if (q == null) return;
			string got = (!String.IsNullOrEmpty(q.place) && (q.place.IndexOf(',') < 0)) ? q.place.Trim() : "";
			if (!m_db.QuestLog.Take(m_cur.Profile.id, q.name, got)) return;
			m_lib.device.SetMustDrawFlag();
			if (m_lib.setting.route_quest) plan_quest(q, got);
			else add_toast("받아 둔 퀘스트: 「" + q.name + "」", TOAST_WHERE);
		}
		// 받은 퀘스트의 목록에서 고른 것을 계획에 넣는다
		public void PlanTakenQuest(string name) {
			load_quests();
			game_quest q = m_quests.Find(delegate(game_quest x) { return x.name == name; });
			if (q != null) add_voyage_quest(q.name, voyage_plan.KIND_QUEST, q.id, q.place, q.price, false);
			else if (relic_book.IsHunt(m_db.GameInfo, name)) add_voyage_quest(name, voyage_plan.KIND_QUEST, 0, "", "", false);
		}
		private void plan_quest(game_quest q, string got) {
			if (m_voyage.TakeQuest(q.name)) { m_voyage.SetGot(q.name, got); return; }		// 이미 계획에 있다
			Point from;
			string from_name;
			bool has_from = get_route_start(out from, out from_name);
			List<voyage_plan.stop> stops = m_voyage.FromQuest(q.name, voyage_plan.KIND_QUEST, q.id, q.place, q.price, from, has_from);
			if (stops == null) { add_toast("「" + q.name + "」의 갈 곳을 찾지 못했습니다", TOAST_WHERE); return; }
			voyage_plan.DropTake(stops);
			if (m_voyage.HasQuest(q.name)) m_voyage.RemoveQuest(q.name);		// 전에 끝낸 것
			m_voyage.AddQuest(stops, false);
			m_voyage.SetGot(q.name, got);
			add_toast("항해 계획에 넣음: 「" + q.name + "」 " + stops.Count.ToString() + "곳", TOAST_WHERE, GvoWorldInfo.Server.Unknown, active_text());
		}
		/// <summary>수행 중인 퀘스트의 메뉴에서 "포기함"을 골랐다. 그 캐릭터의 계획에서도 뺀다</summary>
		public void GiveUpQuest(int chr, string name) {
			foreach (ship_state x in m_ships) {
				if (x.Profile.id != chr) continue;
				with_ship(x, delegate {
					string old = m_toast_tag;
					m_toast_tag = IsTwoShips ? x.Label + " " : "";
					try { give_up_quest(name); } finally { m_toast_tag = old; }
				});
				return;
			}
			m_db.QuestLog.End(chr, name, quest_log.GIVEN_UP);
		}
		// 게임에서 퀘스트를 포기했다(사용자 요청 2027-01-01). 그 캐릭터의 계획에서 뺀다. 끝낸 것으로는 적지 않는다
		private void give_up_quest(string name) {
			if ((m_cur.quest != null) && (m_cur.quest.name == name)) m_cur.quest = null;
			m_lib.device.SetMustDrawFlag();
			m_db.QuestLog.End(m_cur.Profile.id, name, quest_log.GIVEN_UP);
			List<voyage_plan.stop> stops = m_voyage.Stops.FindAll(delegate(voyage_plan.stop s) { return (s.quest == name) && (s.kind == voyage_plan.KIND_QUEST); });
			if (stops.Count == 0) { add_toast("의뢰 포기: 「" + name + "」", TOAST_WHERE); return; }
			m_cur.given_up = stops;
			m_voyage.RemoveQuest(name);
			m_voyage.WantOrder();
			add_toast("의뢰 포기: 「" + name + "」 항해 계획에서 뺌", TOAST_WHERE, GvoWorldInfo.Server.Unknown, active_text());
		}
		// 포기한 줄 알았던 퀘스트가 내 퀘스트 창에 다시 보인다
		private void restore_quest(string name) {
			List<voyage_plan.stop> stops = m_cur.given_up;
			if ((stops == null) || (stops[0].quest != name)) return;
			m_cur.given_up = null;
			if (m_voyage.HasQuest(name)) return;		// 그 사이에 다시 받았다
			m_voyage.AddQuest(stops, false);
			add_toast("「" + name + "」 포기하지 않아 항해 계획에 되돌림", TOAST_WHERE);
		}
		// 계획이나 있는 도시가 바뀌었으면 항로를 다시 계산한다
		// 캐릭터가 마지막으로 있던 곳을 명단에 적는다. 육지는 바뀔 때, 바다는 1분마다
		private void save_last_place() {
			if (m_cur.is_held || (m_cur.read_name == "")) return;
			char_profile p = m_cur.Profile;
			// 건물 안에서 켰다: 어느 도시인지 화면에 없으므로 마지막에 있던 도시로 본다(사용자의 화면 2027-01-01)
			if ((m_cur.LandPlace == "") && (m_cur.sea == "") && (m_screen_reader != null) && m_screen_reader.IsBuilding && (p.last_place != "")) {
				GvoWorldInfo.Info at = m_db.World.FindInfo(p.last_place);
				if ((at != null) && (at.CityInfo != null)) m_cur.city = p.last_place;
			}
			string place = m_cur.LandPlace;
			if (place != "") {
				if (p.last_place == place) return;
				p.last_place = place;
				p.last_pos = new Point(-1, -1);
			} else {
				if ((m_where_sea == "") || !m_cur.captured) return;
				if ((p.last_place == "") && ((DateTime.Now - p.last_save).TotalSeconds < 60)) return;
				p.last_place = "";
				p.last_pos = m_cur.pos;
			}
			p.last_save = DateTime.Now;
			m_db.Chars.Save();
		}
		public void CenterMapTo(string place) {
			GvoWorldInfo.Info i = m_db.World.FindInfo(place);
			if (i != null) CenterMap(voyage_plan.GamePos(i));
		}
		// 도착한 도시에서 갈 건물을 게임의 지도 위에 찍는다(사용자 요청 2027-01-01)
		private game_hud[] m_spot_huds = new game_hud[4];		// 1P 의 큰 지도, 작은 지도, 2P 의 큰 지도, 작은 지도
		// is_near: 자리가 아니라 기준이 되는 것의 근처다(사용자 요청 2027-01-02: 분명한 공략은 그 자리, 아니면 오브젝트를 기준으로 어림)
		private List<Point> find_spots(string step, string field, List<gvo_field_spots.spot> spots, out bool is_near) {
			is_near = false;
			Point told = gvo_field_spots.Recall(field, step, spots);
			if (!told.IsEmpty) return new List<Point>() { told };
			List<Point> r = gvo_field_spots.Find(step, spots, field);
			if (r.Count == 1) return r;
			bool is_exact;
			Point guess = gvo_field_spots.FindGuess(field, step, spots, out is_exact);
			if (!guess.IsEmpty) { is_near = !is_exact; return new List<Point>() { guess }; }
			if (r.Count > 0) return r;
			bool is_ruin = m_voyage.FindDungeon(step) == field;
			is_near = !is_ruin;
			return gvo_field_spots.FindNear(step, spots, is_ruin);
		}
		/*-------------------------------------------------------------------------
		 마지막 곳(필드)에 들어서면 거기서 할 일을, 측량 지도에서 찾는 자리에 닿으면 "여기"를 HUD 에 띄운다(사용자 요청 2027-01-01).
		 항구에 닿은 것으로 이미 도착이 된 곳이라 voyage_plan.Update 로는 알 수 없다
		---------------------------------------------------------------------------*/
		private const int SPOT_NEAR = 15;		// 이 안(미터)이면 닿은 것으로 본다. 화살표의 한 픽셀이 2.6m 이고 깃발의 가운데는 바위 안이라 바위 앞에 서도 10m 가 남는다
		static private string near_meters(Point at, Point me, string field) {
			if (me.IsEmpty) return "";
			int m = gvo_field_spots.Meters(at, me, field);
			return (m <= SPOT_NEAR) ? " · 바로 앞" : " " + (m / 5 * 5).ToString() + "m";
		}
		/*-------------------------------------------------------------------------
		 게임이 알려 준 목표의 자리(사용자 요청 2027-01-01). 공략에는 "바위에서 북동쪽 갈림길"처럼 글로만 있는 것이 많아
		 기준이 되는 바위를 "바로 앞"이라고 했다. 별이나 거리의 글을 보면 그 자리를 쓴다
		---------------------------------------------------------------------------*/
		private void see_told(ship_state ship, string key, string todo, gvo_field_spots.view v) {
			Point move;
			bool is_new = ship.client.reader.TakeTold(out move);
			if (ship.told_key != key) { ship.told_key = key; ship.told_at = ship.told_from = ship.told_move = Point.Empty; ship.told_wait = null; }
			if (is_new) { ship.told_wait = move; ship.told_time = DateTime.Now; }
			if (v == null) return;
			if (ship.told_wait.HasValue && !v.me.IsEmpty) {
				ship.told_move = move = ship.told_wait.Value;
				ship.told_wait = null;
				ship.told_from = get_told_from(todo, v);
				// 지도를 닫은 채 읽고 걸어간 뒤에 펼쳤으면 곁의 깃발이 그때의 표식인지 모른다. 할 일에 나오는 표식이 그것 하나일 때만 믿는다
				List<Point> named = gvo_field_spots.FindNear(todo, v.spots, false, true);
				ship.is_told_sure = is_new || ((named.Count == 1) && (named[0] == ship.told_from));
				// 확실하지 않아도 읽은 지 얼마 안 되었고 곁에 그런 표식이 있으면 보인다. 아니면 엉뚱한 곳을 가리키느니 공략으로 어림한 자리를 둔다
				bool is_shown = ship.is_told_sure || (((DateTime.Now - ship.told_time).TotalSeconds < TOLD_FRESH) && (gvo_field_spots.GetMarker(v) != v.me) && ((named.Count == 0) || named.Contains(ship.told_from)));
				ship.told_at = is_shown ? gvo_field_spots.FromTold(v, move, ship.told_from) : Point.Empty;
				ship.spot_here = "";
				if (ship.is_told_sure) gvo_field_spots.Remember(v.field, todo, v.spots, ship.told_from, move);
				m_lib.device.SetMustDrawFlag();
			}
			if (v.star.IsEmpty) return;
			if (ship.told_at == v.star) return;
			if (!ship.told_from.IsEmpty) {
				// 별이 표식에서 그쪽에 있으면 맞는 표식이다(1m 의 픽셀도 바뀌었을 수 있어 다시 적는다). 어긋나면 적은 것을 지운다
				bool? is_same = gvo_field_spots.SetScale(v.field, ship.told_from, v.star, ship.told_move);
				if (is_same == true) gvo_field_spots.Remember(v.field, todo, v.spots, ship.told_from, ship.told_move);
				else if ((is_same == false) && ship.is_told_sure) gvo_field_spots.Forget(v.field, todo);
			}
			ship.told_at = v.star;
			ship.spot_here = "";
		}
		private const int TOLD_FRESH = 20;		// 초. 어림값
		// 거리를 잰 표식: 곁의 깃발. 걷다가 지도를 펼쳐 곁에 없으면 할 일에 나오는 바위 가운데 가장 가까운 것
		static private Point get_told_from(string todo, gvo_field_spots.view v) {
			Point r = gvo_field_spots.GetMarker(v);
			if (r != v.me) return r;
			double min = double.MaxValue;
			foreach (Point p in gvo_field_spots.FindNear(todo, v.spots, false, true)) {
				double d = Math.Sqrt((p.X - v.me.X) * (p.X - v.me.X) + (p.Y - v.me.Y) * (p.Y - v.me.Y));
				if (d < min) { min = d; r = p; }
			}
			return r;
		}
		// 끝나지 않은 첫 할 일의 자리로 본다. 한 필드에 퀘스트가 둘이면 어느 것의 별인지는 모른다
		static private bool is_told(ship_state ship, voyage_plan.stop s, int step) {
			return !ship.told_at.IsEmpty && (ship.told_key == s.name + "/" + s.quest + "/" + step.ToString());
		}
		// 육지조사 창을 닫았다: 남은 일을 보이고, 완성했으면 그 캐릭터의 끝낸 것으로 적는다
		private void see_land_survey(gvo_screen_reader.land_survey s) {
			if (s.IsDone) { finish_land_survey(s.field); return; }
			List<string> lines = new List<string>();
			foreach (string item in s.items) {
				string p = "";
				foreach (KeyValuePair<string, string> x in s.progress) if (x.Key == item) p = "  " + x.Value;
				lines.Add("· " + System.Text.RegularExpressions.Regex.Replace(item, "^이?육지내?에서", "") + p);
			}
			add_hud_arrive(m_cur, "육지조사   ·   " + s.field + ((s.cap >= 0) ? "   완성도 " + s.now.ToString() + "% (지금 상한 " + s.cap.ToString() + "%)" : ""), "");
			if (m_hud_news[m_cur.slot].Count > 0 && (m_hud_news[m_cur.slot][0].lines != null)) { lines.Insert(0, m_hud_news[m_cur.slot][0].text); m_hud_news[m_cur.slot][0].lines = lines.ToArray(); }
		}
		private void finish_land_survey(string field) {
			game_info info = m_db.GameInfo;
			foreach (game_info.category c in info.categories) {
				if (c.name != game_info_form.SURVEY_LAND) continue;
				foreach (game_info.point p in c.points) {
					if (p.name != field) continue;
					bool is_new = false;
					info.WithChar(m_cur.Profile.id, delegate { if (!info.IsDone(c, p)) { info.SetDone(c, p, true); is_new = true; } });
					if (!is_new) return;
					if (!info.SaveDone()) add_toast("끝낸 것을 저장하지 못했습니다. 디스크 공간을 확인해 주세요", TOAST_ALWAYS);
					UpdateGameInfoDone();
					add_toast("육지조사 완료: " + field, TOAST_ALWAYS);
					return;
				}
			}
		}
		private void check_field(ship_state ship) {
			string place = ship.LandPlace;
			voyage_plan.stop s = null;
			if (place != "") foreach (voyage_plan.stop o in ship.voyage.Stops) if (!o.is_done && o.IsWalk && (o.name == place) && (o.step < o.Steps.Length)) { s = o; break; }
			if (s == null) { if ((place != "") || ship.IsAtSea) ship.field_here = ship.spot_here = ""; return; }
			string todo = s.Steps[s.step];
			string key = place + "/" + s.quest + "/" + s.step.ToString();
			gvo_field_spots.view v = ((ship.client != null) && (ship.client.reader != null)) ? ship.client.reader.SurveyView : null;
			if ((ship.client != null) && (ship.client.reader != null)) see_told(ship, key, todo, ((v != null) && (v.field == place)) ? v : null);
			if (ship.field_here != key) {
				ship.field_here = key;
				ship.spot_here = "";
				add_hud_arrive(ship, "도착   ·   " + place, todo, (v == null) ? "측량을 켜면 찾는 자리를 지도에 표시합니다" : "지도의 고리가 찾는 자리입니다");
			}
			if ((v == null) || (v.field != place) || v.me.IsEmpty || (ship.spot_here == key)) return;
			bool is_near = false;
			foreach (Point p in is_told(ship, s, s.step) ? new List<Point>() { ship.told_at } : find_spots(todo, place, v.spots, out is_near)) {
				if (gvo_field_spots.Meters(p, v.me, place) > (is_near ? SPOT_NEAR * 2 : SPOT_NEAR)) continue;
				ship.spot_here = key;
				add_hud_arrive(ship, (is_near ? "이 근처입니다   ·   " : "여기입니다   ·   ") + ((s.quest != "") ? s.quest : place), todo);
				break;
			}
		}
		// 필드에서 찾아갈 자리: 계획에 남은 이 필드의 것("남서쪽 기울어진 바위로부터 동으로 8m"), 거쳐 가는 길이면 넘어가는 자리
		private List<field_maps.mark> field_targets(ship_state ship, string field, List<gvo_field_spots.spot> spots) {
			List<field_maps.mark> r = new List<field_maps.mark>();
			foreach (voyage_plan.stop s in ship.voyage.Stops) {
				if (s.is_done || (s.name != field)) continue;
				string[] steps = s.Steps;
				for (int i = s.step; i < steps.Length; i++) {
					bool is_near = false;
					foreach (Point p in is_told(ship, s, i) ? new List<Point>() { ship.told_at } : find_spots(steps[i], field, spots, out is_near))
						r.Add(new field_maps.mark() { name = ((s.quest != "") ? s.quest : "찾는 자리") + (is_near ? " 근처" : ""), at = p, is_label = true });
				}
			}
			voyage_plan.stop next = ship.voyage.Next;
			if (next == null) return r;
			List<KeyValuePair<string, string>> walk = voyage_plan.GetWalk(next);
			int k = walk.FindIndex(delegate(KeyValuePair<string, string> x) { return x.Key == field; });
			if ((k < 0) || (k + 1 >= walk.Count)) return r;
			foreach (gvo_field_spots.spot o in spots) if (o.item.is_exit && (o.item.name == walk[k + 1].Key)) r.Add(new field_maps.mark() { name = "→ " + o.item.name, at = o.at });
			return r;
		}
		// 이 도시에서 걸어 나갈 차례면 바로 다음 필드의 이름. 아니면 ""
		private string next_field(ship_state ship, string city) {
			voyage_plan.stop s = ship.voyage.Next;
			if ((s == null) || !s.IsWalk || (here_stops(ship, city).Count > 0)) return "";
			List<KeyValuePair<string, string>> walk = voyage_plan.GetWalk(s);
			int k = walk.FindIndex(delegate(KeyValuePair<string, string> x) { return x.Key == city; });
			return ((k >= 0) && (k + 1 < walk.Count)) ? walk[k + 1].Key : "";
		}
		// 지금 갈 건물의 자리를 모르면 지도에서 마우스를 올려 달라고 한 번 알리고, 기억하면 기억했다고 알린다(사용자 요청 2027-01-02)
		private void ask_place(ship_state ship, gvo_client c, gvo_town_spots.view v) {
			string learned = ((c != null) && (c.reader != null)) ? c.reader.LearnedPlace : null;
			if (learned != null) {
				c.reader.LearnedPlace = null;
				string[] a = learned.Split('\t');
				string to = gvo_town_spots.GateTo(a[1]), exit = next_field(ship, a[0]);
				if ((to != "") && (to.Replace(" ", "") == exit.Replace(" ", ""))) {
					add_hud_arrive(ship, "위치 기억   ·   " + exit + "(으)로 나가는 문지기", voyage_plan.WalkText(ship.voyage.Next, a[0]), "지도의 고리가 그 자리입니다");
					return;
				}
				foreach (voyage_plan.stop s in ship.voyage.Stops) {
					if (s.is_done || (s.name != a[0])) continue;
					string[] left = s.Steps;
					for (int i = s.step; i < left.Length; i++) {
						if (gvo_town_spots.FromNote(left[i], new string[] { a[1] }).Count == 0) continue;
						add_hud_arrive(ship, "위치 기억   ·   " + a[1], voyage_plan.stop.Tidy(s.name, left[i]), "지도의 고리가 그 자리입니다");
						return;
					}
				}
			}
			if ((v == null) || (v.spots == null) || m_hud_news[ship.slot].Exists(delegate(hud_news n) { return n.lines != null; })) return;
			string field = next_field(ship, v.city);
			if ((field != "") && v.spots.ContainsKey(gvo_town_spots.GATE) && (gvo_town_spots.FindGate(v.spots.Keys, field) == null) && (ship.place_asked != v.city + "/" + field)) {
				ship.place_asked = v.city + "/" + field;
				add_hud_arrive(ship, "위치를 모름   ·   " + field + "(으)로 나가는 문지기", voyage_plan.WalkText(ship.voyage.Next, v.city), "펼친 지도에서 문지기에 마우스를 올리면 기억합니다");
				return;
			}
			foreach (voyage_plan.stop s in here_stops(ship, v.city)) {
				string step = s.Steps[s.step], place = gvo_town_spots.PlaceOf(step, v.city), key = v.city + "/" + place;
				if ((place == "") || (gvo_town_spots.FromNote(step, v.spots.Keys).Count > 0)) continue;
				if (ship.place_asked == key) return;
				ship.place_asked = key;
				add_hud_arrive(ship, "위치를 모름   ·   " + place, voyage_plan.stop.Tidy(s.name, step), (v.spots.Count == 0) ? "게임의 도시 지도를 한 번 펼쳐 주세요" : "펼친 지도에서 그 건물에 마우스를 올리면 기억합니다");
				return;
			}
		}
		private void update_spots(ship_state ship, gvo_client c, bool is_on) {
			gvo_town_spots.view v = (is_on && (c != null) && (c.reader != null)) ? c.reader.TownView : null;
			List<KeyValuePair<string, string>> want = new List<KeyValuePair<string, string>>();
			List<List<Point>> want_at = new List<List<Point>>();
			if ((v != null) && (v.spots != null) && (v.spots.Count > 0)) {
				// 지금 할 일의 건물만(사용자 요청 2027-01-01: 차례로). 끝난 것을 알 수 없는 할 일(탐색 등)이면 그다음 것도 함께
				foreach (voyage_plan.stop s in here_stops(ship, v.city)) {
					string[] steps = s.Steps;
					for (int i = s.step; i < steps.Length; i++) {
						int need = voyage_plan.TalkCount(steps[i]);
						foreach (KeyValuePair<string, string> n in gvo_town_spots.FromNote(steps[i], v.spots.Keys)) {
							if (want.Exists(delegate(KeyValuePair<string, string> x) { return x.Key == n.Key; })) continue;
							want.Add(new KeyValuePair<string, string>(n.Key, n.Value + (((i == s.step) && (need > 1)) ? " " + Math.Min(s.talked, need).ToString() + "/" + need.ToString() : "")));
							want_at.Add(gvo_town_spots.Choose(steps[i], n.Key, v.spots[n.Key]));
						}
						if (need > 0) break;
					}
				}
				// 도시에서 할 일이 없고 걸어서 나갈 차례면 그쪽으로 나가는 문지기(사용자 요청 2027-01-02)
				string exit = next_field(ship, v.city), gate = (exit != "") ? gvo_town_spots.FindGate(v.spots.Keys, exit) : null;
				if (gate != null) {
					want.Add(new KeyValuePair<string, string>(gate, "→ " + exit));
					want_at.Add(v.spots[gate]);
				}
				// 게임이 지도에 찍어 준 퀘스트 인물(사용자 요청 2027-01-01). 지도를 접은 뒤에도 그 할 일을 마칠 때까지 작은 지도에 보인다
				string task = "";
				foreach (voyage_plan.stop s in here_stops(ship, v.city)) { task = v.city + "/" + s.quest + "/" + s.step.ToString() + "/" + s.Steps[s.step]; break; }
				if (v.people != null) { ship.people = v.people; ship.people_task = task; }
				else if (ship.people_task != task) ship.people = null;
				if ((ship.people != null) && (ship.people.Count > 0) && (task != "")) {
					want.Add(new KeyValuePair<string, string>("!사람", voyage_plan.TalkName(task.Substring(task.LastIndexOf('/') + 1))));
					want_at.Add(ship.people);
				}
			}
			ask_place(ship, c, v);
			// 필드의 측량 지도: 공략이 짚은 자리와 다음 필드로 넘어가는 자리(사용자 요청 2027-01-01)
			gvo_field_spots.view f = (is_on && (c != null) && (c.reader != null)) ? c.reader.SurveyView : null;
			Size map = gvo_map_reader.TOWN_MAP;
			if (f != null) {
				want.Clear();
				want_at.Clear();
				map = f.size;
				// 육지조사의 면적을 재는 동안에는 가장 큰 삼각형이 되는 세 곳을 찍는다. 필요한 넓이는 게임의 글에만 나온다
				if (c.reader.IsMarking) foreach (Point p in f.corners) {
					want.Add(new KeyValuePair<string, string>("면적" + want.Count.ToString(), "면적" + near_meters(p, f.me, f.field)));
					want_at.Add(new List<Point>() { p });
				}
				foreach (field_maps.mark m in field_targets(ship, f.field, f.spots)) {
					int at = want.FindIndex(delegate(KeyValuePair<string, string> x) { return x.Key == m.name; });
					// 내 자리를 알면 남은 거리도(5m 단위)
					if (at < 0) { at = want.Count; want.Add(new KeyValuePair<string, string>(m.name, m.name + near_meters(m.at, f.me, f.field))); want_at.Add(new List<Point>()); }
					want_at[at].Add(m.at);
				}
			}
			for (int k = 0; k < 2; k++) {
				int at = ship.slot * 2 + k;
				RectangleF area = (f != null) ? ((k == 0) ? f.area : RectangleF.Empty) : (v == null) ? RectangleF.Empty : (k == 0) ? v.big : v.mini;
				bool is_show = (want.Count > 0) && (area.Width > 0);
				if (m_spot_huds[at] == null) {
					if (!is_show) continue;
					m_spot_huds[at] = game_hud.CreateMap(ship.slot, k == 1);
				}
				if (is_show) {
					List<KeyValuePair<PointF, string>> marks = new List<KeyValuePair<PointF, string>>();
					for (int i = 0; i < want.Count; i++) foreach (Point p in want_at[i])
						marks.Add(new KeyValuePair<PointF, string>(new PointF((float)p.X / map.Width, (float)p.Y / map.Height), ((want.Count > 1) ? (i + 1).ToString() + " " : "") + want[i].Value + (((want_at[i].Count > 1) && (want[i].Key != "!사람")) ? ((f != null) ? " ?" : " (둘 중 하나)") : "")));
					m_spot_huds[at].SetMarks(area, marks);
				}
				m_spot_huds[at].SetState((c != null) ? c.hwnd : IntPtr.Zero, ship.Label, SPOT_LINES, is_show);
			}
		}
		static private readonly string[] SPOT_LINES = new string[] { "건물" };
		private void update_voyage() {
			save_last_place();
			update_advice();
			update_treasures();
			string town = town_name;
			voyage_plan.stop came = m_voyage.Next;
			string msg = m_voyage.Update(m_cur.LandPlace, m_where_sea, m_cur.pos, m_cur.captured, m_lib.setting.read_game_screen);
			if (msg != null) add_toast(msg, TOAST_ALWAYS);
			string walk = ((msg != null) && (came != null)) ? voyage_plan.WalkText(came, m_cur.LandPlace) : "";
			if ((walk != "") && msg.StartsWith("도착: ")) add_hud_arrive(m_cur, "도착   ·   " + m_cur.LandPlace, walk);		// 아직 항구다
			else if ((msg != null) && (came != null) && msg.StartsWith("도착: "))
				add_hud_arrive(m_cur, "도착   ·   " + (voyage_plan.IsRough(came.name) ? came.name.Substring(0, came.name.Length - voyage_plan.ROUGH.Length) + " 근처 (어림한 자리)" : came.name), (came.note == voyage_plan.TAKE_QUEST) ? "" : came.FirstNote);
			// 모두 돌았으면 안내를 끝내고 계획을 비운다(사용자 요청 2026-12-31). 끝낸 것으로 표시할 퀘스트가 남았으면 그 줄을 누를 때까지 둔다
			if ((m_voyage.Stops.Count > 0) && (m_voyage.Next == null)) {
				bool is_left = false;
				m_db.GameInfo.WithChar(m_cur.Profile.id, delegate {
					foreach (KeyValuePair<string, string> q in m_voyage.FinishedQuests()) if (!is_quest_done(q.Key, q.Value)) is_left = true;
				});
				if (!is_left) m_voyage.Clear();
			}
			if (update_rides()) return;
			string key = m_voyage.Version.ToString() + "/" + ((m_voyage.Start == null) ? town : "");
			if (key == m_voyage_key) return;
			// 항구를 나선 것만으로는 다시 계산하지 않는다(항해 중에는 update_route_plan 이 배 자리에서 계산한다)
			bool is_same_plan = m_voyage_key.StartsWith(m_voyage.Version.ToString() + "/");
			m_voyage_key = key;
			if (is_same_plan && (town == "")) return;
			Point from;
			string from_name;
			bool has_from = get_route_start(out from, out from_name);
			m_voyage_from = has_from ? from_name : "모름";
			List<voyage_plan.stop> ports = m_voyage.PendingPorts();
			if (has_from && (ports.Count > 0) && (ports[0].port == from_name)) ports.RemoveAt(0);		// 이미 와 있다
			m_voyage_ports = ports;
			m_route_planner.Clear();
			// 지도에 붙이는 번호는 항해 화면의 번호와 같다. 같은 항구에 여러 번 들르면 "2·5"
			List<KeyValuePair<Point, string>> marks = new List<KeyValuePair<Point, string>>();
			for (int i = 0; i < m_voyage.Stops.Count; i++) {
				voyage_plan.stop s = m_voyage.Stops[i];
				if (s.is_done) continue;
				string no = (i + 1).ToString();
				int at = marks.FindIndex(delegate(KeyValuePair<Point, string> m) { return m.Key == s.pos; });
				if (at < 0) marks.Add(new KeyValuePair<Point, string>(s.pos, no));
				else marks[at] = new KeyValuePair<Point, string>(s.pos, marks[at].Value + "·" + no);
			}
			m_route_planner.Marks = marks;
			m_cur.alert_at = Point.Empty;
			m_lib.device.SetMustDrawFlag();
			if (ports.Count == 0) return;
			route_option opt = new route_option(m_db, m_lib.setting.route_mode, m_lib.setting.route_avoid, m_cur.Profile.server);
			bool is_first_ride = has_from && is_ride(0);
			if (has_from && !is_first_ride) m_route_planner.Plan(from, from_name, ports[0].port_pos, ports[0].port, !is_same_plan, opt);
			m_route_replan_time = DateTime.Now;
			List<List<Point>> lines = new List<List<Point>>();
			for (int i = 0; i < ports.Count; i++) {
				List<Point> line = null;
				if (is_ride(i)) {
					// 타는 곳 → 지나는 내륙 도시 → 내리는 곳
					voyage_rides.ride r = ports[i].ride;
					List<string> names = new List<string>(r.via);
					if (r.from != ports[i].ride_from) names.Reverse();
					names.Insert(0, ports[i].ride_from);
					names.Add(ports[i].port);
					line = new List<Point>();
					foreach (string n in names) {
						GvoWorldInfo.Info info = m_db.World.FindInfo(n);
						if (info != null) line.Add(voyage_plan.GamePos(info));
					}
				}
				lines.Add(line);
			}
			m_route_planner.PlanRest(ports.ConvertAll<Point>(delegate(voyage_plan.stop s) { return s.port_pos; }), lines, opt);
		}
		// 추천 항로의 기준을 바꾼다(항해 화면)
		public void SetRouteOption(int mode, bool is_avoid) {
			m_lib.setting.route_mode = mode;
			m_lib.setting.route_avoid = is_avoid;
			foreach (ship_state ship in m_ships) ship.voyage_key = "";		// 다시 계산한다
		}
		// 계산이 끝났으면 알리고, 항해 중에는 내 배 자리에서 가끔 다시 계산한다
		private void update_route_plan() {
			string msg = m_route_planner.TakeMessage();
			if (msg != null) add_toast(msg);
			m_route_guide = "";
			voyage_plan.stop next_stop = m_voyage.Next;
			if ((next_stop != null) && next_stop.is_here) {
				// 도착해 있으면 할 일을 적는다
				voyage_plan.stop after = m_voyage.Stops.Find(delegate(voyage_plan.stop s) { return !s.is_done && (s != next_stop); });
				string walk = voyage_plan.WalkText(next_stop, m_cur.LandPlace);
				if ((walk != "") && (m_cur.sea == "")) { m_route_guide = voyage_plan.WALK + walk; return; }
				m_route_guide = next_stop.name + ": " + ((next_stop.note != "") ? next_stop.FirstNote : "도착") + ((after != null) ? "   (다음 " + after.name + ")" : "");
				return;
			}
			// 도시나 필드에 있으면 배 자리로 안내하지 않는다
			if (m_cur.LandPlace != "") return;
			// 전투 중이거나, 입항하는 동안처럼 좌표가 끊겼거나, 목적지 항구 앞에 서 있으면 안내를 멈춘다(사용자 지적 2026-12-31)
			if (m_cur.IsInBattle) { m_route_guide = m_cur.BattleText; return; }
			if (is_at_goal(m_cur)) { m_route_guide = m_route_planner.Destination + ": 항구 앞"; return; }
			if (m_cur.IsLost) return;
			if (!m_route_planner.IsOn || !m_cur.HasPos) return;
			// 다음 변침점: 배의 자리로 지금 있는 토막을 찾는다. 거리는 측량 좌표, 시간은 지금 속도로 어림한다
			int next;
			float dist, head_to, turn_to, off;
			bool is_goal, is_ok = true;
			if ((m_voyage.Start == null) && m_cur.captured) {
				is_ok = m_route_planner.Follow(m_cur.pos, is_leg_new(m_cur, LEG_TURN));
				if (m_cur.leg_no != m_route_planner.Passed) { m_cur.leg_no = m_route_planner.Passed; m_cur.leg_time = DateTime.Now; }
				// 돌고 있지 않으면(2초 넘게 같은 방향) 지금 방향에 변침점을 맞춘다
				float course = m_cur.Course;
				if ((course >= 0) && (m_cur.turn_last >= 0) && (Math.Abs(turn_of(m_cur.turn_last, course)) < 3) && ((DateTime.Now - m_cur.turn_time).TotalSeconds >= 2)) {
					bool is_fresh = is_leg_new(m_cur, LEG_HOLD) || ((DateTime.Now - m_cur.turn_time).TotalSeconds < 4);
					if (m_route_planner.HoldCourse(course, is_fresh)) is_ok = true;
				} else if ((!is_leg_new(m_cur, LEG_HOLD) || is_leg_new(m_cur, 1)) && m_route_planner.SkipStray(course)) is_ok = true;		// 조금씩 돌고 있을 때도
				else m_route_planner.Unhold(course);
			}
			bool is_guide = m_route_planner.GetGuide(m_cur.pos, out next, out dist, out head_to, out turn_to, out off, out is_goal);
			if (m_voyage.Start != null) {
				// 출발지를 정해 둔 계획은 배가 그 항로에 들어오면 그때부터 내 배에서 출발한다(사용자 지적 2026-12-31: 실제 위치로 다시 계산해야 한다).
				// 배가 다른 곳에 있으면 미리 세우는 계획이므로 그대로 둔다
				if (!is_guide || (off > ROUTE_JOIN_MAX) || !m_cur.captured) return;
				add_toast("내 배의 위치로 안내합니다", TOAST_ALWAYS);
				m_voyage.SetStart(null);
				return;
			}
			if (is_guide) {
				float speed = speed_of(m_cur);		// 초당 측량 좌표
				float left = is_goal ? to_port(dist) : dist;		// 항구는 입항할 수 있는 곳까지
				float sec = (speed > 0.2f) ? left / speed : -1;
				m_route_guide = (is_goal ? ((m_voyage_ports.Count > 1) ? "중계지 " : "목적지 ") + m_route_planner.Destination : "다음 변침") + "  " + head_to.ToString("0") + "° 쪽  거리 " + left.ToString("#,0")
								+ ((sec >= 0) ? "  약 " + ((sec >= 90) ? (sec / 60).ToString("0.0") + "일" : sec.ToString("0") + "초") : "")
								+ (is_goal ? "" : "  →  " + turn_to.ToString("0") + "° 로 변침");
				// 변침점이 가까우면 한 번 알린다
				// 5초마다 다시 계산해 변침점의 번호가 바뀌므로 자리로 견준다
				Point turn_at = m_route_planner.GetTurnPoint(next);
				float gap;
				route_planner.GetBearing(m_cur.alert_at, turn_at, out gap);
				if (!is_goal && (sec >= 0) && (sec < 12) && (m_cur.alert_at.IsEmpty || (gap > 15))) {
					m_cur.alert_at = turn_at;
					add_toast("곧 변침: " + turn_to.ToString("0") + "° · " + sec.ToString("0") + "초 뒤");
				}
			}
			if (is_guide && m_cur.captured && check_land_ahead(dist, head_to)) return;
			// 다음 체크포인트까지 땅이 막고 있거나 거기서 멀어지고 있을 때만 배 자리에서 다시 계산한다.
			// 그 밖에는 체크포인트를 그대로 두고 배에서 거기까지의 방향만 고친다(사용자 요청 2026-12-31)
			if (is_ok || !m_cur.captured) return;
			// 벗어났으면 2초, 땅이 막았으면 5초마다(사용자 요청 2026-12-31. 30초였다)
			double since = (DateTime.Now - m_route_replan_time).TotalSeconds;
			bool is_off = is_guide && (off > ROUTE_OFF_MAX);
			// 먼 항로는 계산이 몇 초 걸린다. 게임이 끊기지 않게 그만큼 드물게 한다(계산에 쓰는 시간이 1/10 을 넘지 않게)
			if (m_route_planner.IsBusy || (since * 1000 < Math.Max(is_off ? 2000 : 5000, m_route_planner.LastMs * (is_off ? 4 : 10)))) return;
			if (is_off) m_cur.alert_at = Point.Empty;
			replan_from_ship();
		}
		// 변침점을 지난 지 얼마 안 되었다: 안내대로 도는 중으로 본다. 변침점은 그대로 가면 땅에 닿는 자리에 있으므로 이때
		// 읽힌 옛 방향으로 육지를 따지면 돌고 있는데도 항로를 새로 냈다(사용자 지적 2027-01-02). 도는 데 10초쯤 걸렸다(항해 기록)
		private const float LEG_TURN = 12, LEG_HOLD = 8;		// 초
		static private bool is_leg_new(ship_state ship, float sec) {
			return (DateTime.Now - ship.leg_time).TotalSeconds < sec;
		}
		// 배의 자리에서 다시 계산한다. 나아가던 방향에서 꺾는 것도 변침으로 친다
		private void replan_from_ship() {
			m_route_replan_time = DateTime.Now;
			m_route_planner.Plan(m_cur.pos, "내 배", m_route_planner.Goal, m_route_planner.Destination, false,
				new route_option(m_db, m_lib.setting.route_mode, m_lib.setting.route_avoid, m_cur.Profile.server), m_cur.Course);
		}
		/*-------------------------------------------------------------------------
		 지금 나아가는 방향으로 그대로 가면 육지나 섬에 닿는가(사용자 요청 2027-01-01). 닿으면 알리고 새 항로를 낸다.
		 다음 체크포인트를 향하고 있고 땅이 그 뒤에 있으면 거기서 꺾을 것이므로 알리지 않는다.
		 도는 중에는 방향이 계속 바뀌므로 같은 방향으로 2초 갔을 때만 본다. 새 항로를 냈으면 true
		---------------------------------------------------------------------------*/
		private const float LAND_SECONDS = 30;
		private bool check_land_ahead(float dist, float head_to) {
			ship_state x = m_cur;
			float course = x.Course, speed = speed_of(x), land = -1;
			if ((course >= 0) && (speed > 0.5f) && (lead_of(x) == x)) {
				land = m_route_planner.LandAhead(x.pos, course, speed * LAND_SECONDS);
				if ((land >= dist) && (Math.Abs(turn_of(course, head_to)) <= 15)) land = -1;
			}
			if (land < 0) { x.land_sec = -1; x.land_since = DateTime.MinValue; return false; }
			if ((x.land_since == DateTime.MinValue) || (Math.Abs(turn_of(x.land_course, course)) >= 3)) { x.land_since = DateTime.Now; x.land_course = course; }
			if (!x.IsLandAhead && ((DateTime.Now - x.land_since).TotalSeconds < 2)) return false;
			x.land_sec = land / speed;
			x.land_seen = DateTime.Now;
			m_route_guide = "그대로 가면 " + x.land_sec.ToString("0") + "초 뒤 육지  →  " + head_to.ToString("0") + "° 로";
			if (is_leg_new(x, LEG_TURN)) return false;		// 알리기만 하고 항로는 그대로 둔다
			if (m_route_planner.IsBusy || ((DateTime.Now - x.land_plan).TotalMilliseconds < Math.Max(15000, m_route_planner.LastMs * 10))) return false;
			x.land_plan = DateTime.Now;
			x.alert_at = Point.Empty;
			add_toast("그대로 가면 약 " + x.land_sec.ToString("0") + "초 뒤 육지에 닿습니다. 새 항로로 안내합니다");
			replan_from_ship();
			return true;
		}
		// 목적지 바로 앞에서 배가 섰다. 도시 이름이 읽히기 전이라도 다 온 것이다
		private const float GOAL_NEAR = 24;		// 측량 좌표
		private const float ENTER_NEAR = 19;	// 이 안에서 좌표가 끊기면 입항한 것이다. 실제로 들어간 자리는 13~16 이었다(24 에서는 입항할 수 없는데 안내가 사라질 수 있다)
		private bool is_at_goal(ship_state ship) {
			if (!m_route_planner.IsOn || !ship.HasPos || (ship.sea == "") || (m_voyage.Start != null)) return false;
			if (!ship.IsLost && (ship.track.Speed != 0)) return false;
			return transform.SubVector_LoopX(ship.pos, m_route_planner.Goal, def.GAME_WIDTH).Length() <= GOAL_NEAR;
		}
		private const float ROUTE_OFF_MAX = route_planner.LOST_MAX;		// 다음 체크포인트에서 이만큼(측량 좌표) 도로 멀어지면 벗어난 것이다
		private const float ROUTE_JOIN_MAX = 60;	// 출발지를 정해 둔 항로에 이만큼 가까이 오면 항해를 시작한 것으로 본다
		private string m_route_guide { get { return m_cur.guide; } set { m_cur.guide = value; } }			// 지도 위에 적는 안내 한 줄

		/*-------------------------------------------------------------------------
		 게임 창 위의 HUD(사용자 요청 2026-12-31. docs/hud-design.md). 창은 form/game_hud.cs, 여기서는 쓸 글만 만든다
		---------------------------------------------------------------------------*/
		private game_hud[] m_huds = new game_hud[2];
		private string[][] m_hud_lines = new string[2][];
		private DateTime[] m_hud_ok_time = new DateTime[] { DateTime.MaxValue, DateTime.MaxValue };
		private int m_hud_tick = Environment.TickCount - 100000;
		private bool m_is_hud_moving;
		/*-------------------------------------------------------------------------
		 변침 각도(사용자 요청 2026-12-31): 변침할 때마다 배를 중심으로 세 방향을 보인다
		 나아가는 방향(위쪽 점선), 가야 할 방향(추천 항로), 바라보는 방향(나침반으로 돌려놓은 각도)
		 추천 항로가 있으면 돌릴 각도(변침점 12초 전부터, 또는 방향이 5도 넘게 어긋난 동안), 없으면 손으로 돌린 각도
		---------------------------------------------------------------------------*/
		private game_hud[] m_dials = new game_hud[2], m_skies = new game_hud[2];
		private string[][] m_dial_text = new string[2][];
		private DateTime[] m_hud_urgent = new DateTime[2];		// 급한 안내(변침, 항로에서 벗어남)가 마지막으로 있던 때
		static private float turn_of(float from, float to) { return ((to - from) % 360 + 540) % 360 - 180; }
		static private readonly string[] SKY_LINES = new string[] { "방위각" };		// 글은 SetHeading 의 값으로 그린다
		// 남은 시간을 셈하는 속력(1초에 가는 측량 좌표). 필터의 값을 쓰고, 아직 모르면 20초 평균
		private float speed_of(ship_state ship) {
			return (ship.track.Speed >= 0) ? ship.track.Speed : ((ship == m_rec) ? m_db.SpeedCalculator : ship.speed).speed_map;
		}
		private const float TURN_STEP = 2;			// 도
		private const float PORT_NEAR = 13;			// 측량 좌표. 입항할 수 있는 거리. 알렉산드리아와 사그레스에서 입항 자리까지 13.5 남았을 때 들어갔다(항해 기록)
		// 목적지가 항구면 입항할 수 있는 곳까지의 거리(사용자 요청 2027-01-01). 바다 위의 자리면 거기까지
		private bool is_goal_port { get { return (m_voyage_ports.Count > 0) && !m_voyage_ports[0].is_sea; } }
		// 목적지(항구, 찾는 자리)의 근처에 왔는가(사용자 요청 2027-01-01: 근처에서는 방향을 따지지 말고 근처라고 보인다)
		private const float NEAR_PORT = 33, NEAR_SEA = 40, NEAR_ROUGH = 100;		// 측량 좌표. 뒤의 둘은 항해 계획이 도착으로 보는 거리와 같다
		private bool is_near_goal(float dist) {
			return dist <= (is_goal_port ? NEAR_PORT : voyage_plan.IsRough(m_route_planner.Destination) ? NEAR_ROUGH : NEAR_SEA);
		}
		// 남은 거리와 시간은 입항할 수 있을 때까지 계속 보인다(사용자 지적 2027-01-02: 근처에 오면 몇 초 뒤 도착이 사라진다).
		// "근처"는 바짝 왔을 때만 붙인다. eta 는 " · 6초 뒤 도착"
		private const float NEAR_NAME = 20;		// 측량 좌표
		private string near_text(string name, float dist, string eta = "") {
			if (is_goal_port && (to_port(dist) <= 0)) return name + " · 입항 가능";
			bool is_rough = voyage_plan.IsRough(name);
			return name + ((is_rough || (dist <= NEAR_NAME)) ? " 근처" : "") + (is_rough ? "" : " · " + to_port(dist).ToString("0") + eta);
		}
		// 그리는 방향을 가야 할 방향으로 서서히 옮긴다. 1초쯤이면 거의 다 간다
		static private float ease_to(float show, float to, float sec) {
			if (to < 0) return -1;
			if ((show < 0) || (sec > 1)) return to;
			float d = turn_of(show, to);
			if (Math.Abs(d) < 0.6f) return to;
			return (show + d * (1 - (float)Math.Exp(-sec / 0.35f)) + 360) % 360;
		}
		private float to_port(float dist) { return is_goal_port ? Math.Max(0, dist - PORT_NEAR) : dist; }
		private const float CHECKPOINT_NEAR = 5;		// 측량 좌표
		/*-------------------------------------------------------------------------
		 바다에서 보이는 도시의 건물을 화면에서 찾아 그 자리를 배운다(사용자 요청 2027-01-01. gvo_city_finder, city_models).
		 나침반이 2초 넘게 그대로일 때만 본다(도는 중에는 화면과 나침반이 어긋난다)
		---------------------------------------------------------------------------*/
		private readonly city_models m_city_models = new city_models(def.CITY_MODELS_FULLFNAME, def.CITY_RAYS_FULLFNAME);
		private const float CITY_LOOK_MIN = 14, CITY_LOOK_MAX = 60;		// 측량 좌표
		private void look_cities(ship_state ship) {
			gvo_screen_reader reader = (ship.client != null) ? ship.client.reader : null;
			if (reader == null) return;
			List<gvo_city_finder.seen> seen = reader.TakeCities();
			if (seen != null) foreach (gvo_city_finder.seen o in seen)
				if (m_city_models.Add(o.city.name, o.city.at, o.pos, o.bearing, o.view.ToString("0") + "\t" + o.at.x.ToString("0") + "," + o.at.y.ToString("0") + "\t" + o.at.density.ToString("0.00"))) m_lib.device.SetMustDrawFlag();
			DateTime now = DateTime.Now;
			if ((ship.look_view < 0) || (ship.angle < 0) || (Math.Abs(turn_of(ship.look_view, ship.angle)) >= 1)) { ship.look_view = ship.angle; ship.look_time = now; }
			// 측량을 한쪽만 켠 함대에서는 따라가는 배의 자리를 이끄는 배의 자리에서 구한다. 이끄는 배의 화면은 도시를 보지 않을 때가 많아
			// 그쪽만 보니 한 번도 배우지 못했다(아테네, 2027-01-02)
			bool is_own = (now - ship.own_time).TotalSeconds < 1;
			ship_state follower = is_own ? null : find_follower();
			bool is_ok = ship.IsAtSea && !ship.IsInBattle && ((now - ship.captured_time).TotalSeconds < 0.6) && (ship.angle >= 0) && ((now - ship.look_time).TotalSeconds >= 2)
				&& (is_own || (m_is_fleet && (follower != null) && (ship.Course >= 0)));
			if (!is_ok) { reader.CityAsk = null; return; }
			Point from = ship.pos;
			if (follower == ship) {
				double back = ship.Course * Math.PI / 180;
				from = new Point(((int)Math.Round(from.X - Math.Sin(back) * FOLLOW_GAP) + def.GAME_WIDTH) % def.GAME_WIDTH, (int)Math.Round(from.Y + Math.Cos(back) * FOLLOW_GAP));
			}
			gvo_city_finder.ask a = new gvo_city_finder.ask() { pos = from, view = ship.angle };
			foreach (GvoWorldInfo.Info i in m_db.World.World) {
				if ((i.InfoType != GvoWorldInfo.InfoType.City) && (i.InfoType != GvoWorldInfo.InfoType.Shore)) continue;
				Point at = voyage_plan.SeenPos(i);
				if (voyage_plan.Distance(from, at) > CITY_LOOK_MAX) continue;
				PointF p = m_city_models.Get(i.Name, at);
				float dist, b = route_planner.GetBearing(from, Point.Round(p), out dist);
				if (dist >= CITY_LOOK_MIN) a.targets.Add(new gvo_city_finder.target() { name = i.Name, at = at, bearing = b, dist = dist });
			}
			// 방향이 비슷한 도시가 둘이면 어느 것인지 모른다
			a.targets.RemoveAll(delegate(gvo_city_finder.target t) { return a.targets.Exists(delegate(gvo_city_finder.target o) { return (o != t) && (Math.Abs(turn_of(o.bearing, t.bearing)) < 20); }); });
			reader.CityAsk = (a.targets.Count > 0) ? a : null;
		}
		// 목적지 항구의 건물이 보이는 방향. 뱃자리는 건물에서 바다 쪽으로 떨어져 있어 가까이서는 표시가 건물에서 벗어난다(야파 3도, 리스본 14도). 모르면 -1
		private const float SEEN_NEAR = 90;
		private float get_seen_bearing(ship_state ship) {
			if (!is_goal_port || (m_voyage_ports[0].port != m_route_planner.Destination)) return -1;
			GvoWorldInfo.Info i = m_db.World.FindInfo(m_route_planner.Destination);
			if ((i == null) || ((i.InfoType != GvoWorldInfo.InfoType.City) && (i.InfoType != GvoWorldInfo.InfoType.Shore))) return -1;
			PointF p = m_city_models.Get(i.Name, voyage_plan.SeenPos(i));
			float dx = ((p.X - ship.pos.X) % def.GAME_WIDTH + def.GAME_WIDTH * 1.5f) % def.GAME_WIDTH - def.GAME_WIDTH / 2, dy = p.Y - ship.pos.Y;
			return (dx * dx + dy * dy > SEEN_NEAR * SEEN_NEAR) ? -1 : (float)((Math.Atan2(dx, -dy) * 180 / Math.PI + 360) % 360);
		}
		private void update_turn(ship_state ship) {
			look_cities(ship);
			ship.head_to = ship.set_to = ship.city_to = -1;
			ship.goal_name = ship.point_name = "";
			float course = ship.Course;		// 나침반(화면이 보는 방향)이 아니라 배가 나아가는 방향이 기준이다(사용자 요청 2026-12-31)
			if (ship.IsAtSea && (course >= 0)) ship.sky_time = DateTime.Now;
			else if (ship.is_port_near || ship.IsInTown) ship.sky_time = DateTime.MinValue;		// 입항했다. 바로 감춘다
			ship.goal_dist = 9999;
			if (ship.IsAtSea && (course >= 0) && (lead_of(ship) == ship) && is_at_goal(ship)) {
				// 목적지 앞에 섰다: 항구가 내 배의 어느 쪽에 있는지만 보인다(사용자 요청 2027-01-01)
				ship.goal_to = (int)Math.Round(route_planner.GetBearing(ship.pos, m_route_planner.Goal, out ship.goal_dist)) % 360;
				ship.head_to = ship.goal_to;
				ship.point_name = near_text(m_route_planner.Destination, ship.goal_dist);
				check_enter(ship, ship.goal_dist);
			}
			if (!ship.IsAtSea || (course < 0) || (lead_of(ship) != ship) || is_at_goal(ship)) { ship.turn_base = ship.turn_last = ship.view_last = -1; ship.turn_text = null; return; }
			DateTime now = DateTime.Now;
			if ((ship.turn_last < 0) || (Math.Abs(turn_of(ship.turn_last, course)) >= 3)) { ship.turn_last = course; ship.turn_time = now; }
			if ((ship.turn_base < 0) || ((now - ship.turn_time).TotalSeconds > 4)) ship.turn_base = ship.turn_last;		// 방향이 자리잡았다
			// 바라보는 방향(나침반으로 돌려놓은 각도. 사용자 설명 2026-12-31)은 눈금에 늘 보인다.
			// 배를 중심으로 한 화살표는 변침하는 동안만 띄운다: 막 돌려놓았거나 배가 따라 도는 중. 배가 8초 넘게 곧게 가면 시점만 돌려 둔 것이다
			if ((ship.angle >= 0) && ((ship.view_last < 0) || (Math.Abs(turn_of(ship.view_last, ship.angle)) >= 3))) { ship.view_last = ship.angle; ship.view_time = now; }
			if (ship.angle >= 0) ship.set_to = (int)Math.Round(ship.angle) % 360;
			bool is_set = (ship.angle >= 0) && (Math.Abs(turn_of(course, ship.angle)) >= 5) && (((now - ship.view_time).TotalSeconds <= 12) || ((now - ship.turn_time).TotalSeconds <= 8));
			float speed = speed_of(ship);
			int next;
			float dist, head, turn, off, d;
			bool is_goal;
			string[] text = null;
			int to_degree = game_hud.NO_TURN;
			if (m_route_planner.IsOn && ship.HasPos && (m_voyage.Start == null)) {
				ship.goal_name = m_route_planner.Destination + " · " + to_port(m_route_planner.Length).ToString("#,0") + eta_text(ref ship.goal_eta, to_port(m_route_planner.Length), speed, "도착");
			}
			if (m_route_planner.IsOn && ship.HasPos && (m_voyage.Start == null) && m_route_planner.GetGuide(ship.pos, out next, out dist, out head, out turn, out off, out is_goal)) {
				ship.goal_dist = dist;
				float seen_to = get_seen_bearing(ship);
				if (is_goal && (seen_to >= 0)) head = seen_to;
				bool is_near = !is_goal && (turn >= 0) && (speed > 0.2f) && (dist / speed <= 12);
				// 눈금 위의 표시는 최종 목적지가 아니라 다음 체크포인트다(사용자 요청 2026-12-31). 좌표가 정수라 가까울수록 1 의 차이가 크게 돌아간다
				if (Math.Abs(turn_of(ship.goal_to, head)) >= Math.Max(1, 60 / Math.Max(1, dist))) ship.goal_to = (int)Math.Round(head) % 360;
				// 체크포인트의 이름(사용자 요청 2026-12-31). 마지막 토막이면 목적지가 곧 체크포인트라 위의 줄은 비운다
				string name = is_goal ? m_route_planner.Destination : "다음 변침점";		// 번호는 다시 계산할 때마다 1 이 되어 헷갈린다(사용자 지적 2027-01-02)
				float left = is_goal ? to_port(dist) : dist;
				bool is_close = is_goal && is_near_goal(dist);
				if (is_goal) check_enter(ship, dist);
				ship.point_name = is_close ? near_text(name, dist, eta_text(ref ship.point_eta, left, speed, "도착")) : name + " · " + left.ToString("#,0") + eta_text(ref ship.point_eta, left, speed, is_goal ? "도착" : "변침");
				if (is_goal) ship.goal_name = "";
				else {
					float city = (seen_to >= 0) ? seen_to : m_route_planner.GetGoalBearing(ship.pos);		// 반올림의 경계에서 1도씩 오가지 않게
					if ((ship.city_old < 0) || (Math.Abs(turn_of(ship.city_old, city)) >= 1)) ship.city_old = (int)Math.Round(city) % 360;
					ship.city_to = ship.city_old;
				}
				ship.turn_name = (!is_goal && (dist < CHECKPOINT_NEAR)) ? "다음 방향" : name;
				// 체크포인트에 바짝 붙어 가도록 넘기 전에는 그 점을 가리킨다. 거의 닿으면 방향이 뜻이 없어 다음 방향을 가리킨다
				float to = (!is_goal && (dist < CHECKPOINT_NEAR)) ? turn : ship.goal_to;
				d = turn_of(course, to);
				// 배의 방향은 2도 단위로만 바뀐다(항해 기록). 그만큼은 맞출 수 없으니 맞은 것으로 본다(사용자 지적 2027-01-01)
				if (Math.Abs(d) <= TURN_STEP) { to = course; d = 0; ship.goal_to = (int)Math.Round(course) % 360; }
				// 항구는 바로 그 자리가 아니라 곁을 지나면 들어갈 수 있다. 가까울수록 크게 꺾으라고 하지 않게 그만큼은 봐준다(사용자 요청 2027-01-01)
				else if (is_goal && is_goal_port && (Math.Abs(d) < 90)) {
					float ease = (dist <= PORT_NEAR) ? 90 : (float)(Math.Asin(PORT_NEAR / dist) * 180 / Math.PI);
					// 곁을 지나지 못하면 덜어 내지 않고 항구를 똑바로 가리킨다(덜어 낸 각도를 보이면 화살표대로 돌려도 늘 모자랐다)
					if (Math.Abs(d) <= ease) { d = 0; to = course; }
				}
				// 어림한 자리의 근처에서는 방향을 따지지 않는다. 정확한 자리를 모른다
				if (is_close && voyage_plan.IsRough(name)) { d = 0; to = course; }
				ship.head_to = (int)Math.Round(to) % 360;
				to_degree = (int)Math.Round(d);
				// 좌표가 정수라 가까울수록 1 의 차이가 크게 돌아간다(거리 13 이면 9도)
				if (ship.IsLandAhead && (Math.Abs(d) >= 3)) text = new string[] { (d > 0 ? "오른쪽 " : "왼쪽 ") + Math.Abs(d).ToString("0") + "°", "그대로 가면 " + time_text(ship.land_sec) + " 뒤 육지" };
				else if (is_close && !is_set) {
					// 근처에서는 1도까지 맞추라고 하지 않는다. 크게 어긋났을 때만 10도 단위로 알린다(사용자 요청 2027-01-01)
					if (Math.Abs(d) >= 20) text = new string[] { (d > 0 ? "오른쪽 약 " : "왼쪽 약 ") + (Math.Round(Math.Abs(d) / 10) * 10).ToString("0") + "°", name + " 근처" };
				}
				else if (is_set || ((Math.Abs(d) >= Math.Max(5, 115 / Math.Max(1, dist))) && (is_near || (dist >= 10))))		// 변침점에 붙으면 방향이 크게 흔들린다
					text = new string[] { (Math.Abs(d) < 3) ? "이대로" : (d > 0 ? "오른쪽 " : "왼쪽 ") + Math.Abs(d).ToString("0") + "°", get_turn_hint(d, (ship.angle >= 0) ? turn_of(ship.angle, to) : 99) + (is_near ? "  " + time_text(dist / speed) + " 뒤 " + turn.ToString("0") + "°" : "") };
			} else if (is_set) {
				d = turn_of(course, ship.set_to);
				text = new string[] { (d > 0 ? "오른쪽 " : "왼쪽 ") + Math.Abs(d).ToString("0") + "° 남음", course.ToString("0") + "° → " + ship.set_to.ToString() + "°" };
			} else {
				d = turn_of(ship.turn_last, ship.turn_base);		// 돌리기 전의 방향이 지금 어디에 있나
				if (Math.Abs(d) >= 8) text = new string[] { (d < 0 ? "오른쪽 " : "왼쪽 ") + Math.Abs(d).ToString("0") + "° 돌림", ship.turn_base.ToString("0") + "° → " + ship.turn_last.ToString("0") + "°" };
			}
			if (text != null) {
				ship.turn_text = text;
				ship.turn_degree = to_degree;
				ship.turn_show = now;
			} else if ((now - ship.turn_show).TotalSeconds > 1.5) ship.turn_text = null;		// 바로 지우면 깜빡인다
		}
		// 어떻게 돌릴지(사용자 설명 2026-12-31: 각도가 좁으면 옆을 더블클릭해도 잘 돌지 않아, 화면을 먼저 돌려 놓고 정면으로 변침한다)
		// d 는 돌릴 각도, view 는 바라보는 방향에서 갈 방향까지
		static private string get_turn_hint(float d, float view) {
			if (Math.Abs(d) < 3) return "";
			if (Math.Abs(view) <= 2) return "정면 더블클릭";
			return (Math.Abs(d) <= 12) || (Math.Abs(view) > 29) ? "화면을 돌려 맞추기" : "기둥 더블클릭";
		}
		private int m_turn_tick;
		// 의뢰 창에서 고른 퀘스트: 제목 / 완료 · 발견물 / 경유지 / 목적지(사용자 결정 2027-01-01)
		// 퀘스트의 길과 남은 작업. 계획에 있으면 그 진행대로, 없으면 공략에서 찾은 것. 갈 곳을 모르면 null
		private voyage_plan.quest_view get_quest_view(ship_state ship, game_quest q) {
			List<voyage_plan.stop> list = ship.voyage.Stops.FindAll(delegate(voyage_plan.stop s) { return (s.quest == q.name) && (s.kind == voyage_plan.KIND_QUEST); });
			string start = "";
			if (list.Count == 0) {
				list = q.way;
				start = (ship.city != "") ? ship.city : "";
			}
			return ((list == null) || (list.Count == 0)) ? null : voyage_plan.GetQuestView(list, start, ship.LandPlace);
		}
		/*-------------------------------------------------------------------------
		 HUD 의 쪽(사용자 결정 2027-01-01): 늘 띄우지 않고 일이 생겼을 때만 그 일의 것을 차례로 보인다.
		   도시에 들어옴: 시장 → 항해 계획.  시장이 바뀜: 시장
		   퀘스트를 받음·진행이 바뀜: 그 퀘스트 → 항해 계획.  출항, 찾는 자리에 옴, 계획이 바뀜: 항해 계획
		 place 는 있는 곳(바다면 "바다", 찾는 자리에 왔으면 그 이름). 한 쪽이 6초이고 항해 계획은 두 쪽
		---------------------------------------------------------------------------*/
		private List<string[]> get_hud_pages(ship_state ship, string place, string market) {
			Dictionary<string, string> quests = new Dictionary<string, string>();
			foreach (voyage_plan.stop s in ship.voyage.Stops) {
				if ((s.quest == "") || (s.kind != voyage_plan.KIND_QUEST)) continue;
				string old;
				quests.TryGetValue(s.quest, out old);
				quests[s.quest] = old + (s.is_done ? "d" : s.step.ToString() + "," + s.talked.ToString()) + "/";
			}
			string changed = "";
			if ((ship.hud_quests != null) && (ship.hud_char == ship.Profile.id)) foreach (KeyValuePair<string, string> q in quests) {
				string old;
				if (!ship.hud_quests.TryGetValue(q.Key, out old) || (old != q.Value)) changed = q.Key;
			}
			List<string> plan = voyage_plan.GetPlanLines(ship.voyage.Stops, ship.LandPlace);
			string plan_key = String.Join("\n", plan.ToArray());
			bool is_arrived = ship.hud_town != place, is_market = ship.hud_market != market, is_plan = ship.hud_plan_key != plan_key;
			if (is_arrived || is_market || is_plan || (changed != "")) {
				ship.hud_show_market = is_arrived || (is_market && !is_plan && (changed == ""));
				ship.hud_show_plan = is_arrived || is_plan || (changed != "");
				ship.hud_show_quest = changed;
				ship.hud_plan_no++;
			}
			ship.hud_quests = quests;
			ship.hud_char = ship.Profile.id;
			ship.hud_town = place;
			ship.hud_market = market;
			ship.hud_plan_key = plan_key;
			List<string[]> pages = new List<string[]>();
			if (ship.hud_show_market && (market != "")) pages.Add(new string[] { ship.Where + "  시장", market });
			if (ship.hud_show_quest != "") {
				string name = ship.hud_show_quest;
				voyage_plan.quest_view v = voyage_plan.GetQuestView(ship.voyage.Stops.FindAll(delegate(voyage_plan.stop s) { return (s.quest == name) && (s.kind == voyage_plan.KIND_QUEST); }), "", ship.LandPlace);
				if (v.all > 0) pages.Add(quest_lines(name, v));
			}
			if (ship.hud_show_plan && (plan.Count > 0)) { pages.Add(plan.ToArray()); pages.Add(plan.ToArray()); }
			return pages;
		}
		// 지금 보일 쪽. 다 보였으면 null
		private string[] get_hud_page(ship_state ship, List<string[]> pages) {
			double past = (ship.hud_key != ship.hud_old) ? 0 : (DateTime.Now - ship.hud_since).TotalMilliseconds;
			int i = (int)Math.Max(0, past / HUD_PAGE_MS);
			return (i < pages.Count) ? pages[i] : null;
		}
		// 받은 퀘스트 하나: 이름과 진행 / 길 / 현재 작업 / 다음 작업
		static private string[] quest_lines(string name, voyage_plan.quest_view v) {
			List<string> r = new List<string>();
			r.Add("퀘스트   ·   " + name + "   " + v.done.ToString() + "/" + v.all.ToString());
			r.Add(v.WayLine);
			if (v.todo.Count == 0) r.Add("남은 작업 없음");
			voyage_plan.AddTodo(r, v);
			return r.ToArray();
		}
		private string[] get_quest_lines(ship_state ship) {
			game_quest q = ship.quest;
			List<string> r = new List<string>();
			bool is_active = m_db.QuestLog.IsActive(ship.Profile.id, q.name);
			voyage_plan.quest_view view = get_quest_view(ship, q);
			if (is_active && (view != null)) return quest_lines(q.name, view);
			// 받기 전에는 끝냈는지와 발견물이 중요하다. 작업은 쓰지 않는다(사용자 결정 2027-01-01)
			r.Add(q.name);
			r.Add("완료  " + QuestDoneText(ship, q.name) + "      발견물  " + q.DiscoveryText);
			if (view != null) {
				string[] way = view.WayLines();
				r.Add(way[0] + ((ship.advice != null) && (ship.advice.result != null) && (ship.advice.seen_extra >= 0) ? "      지금 계획에 +" + ship.advice.seen_extra.ToString("#,0") : ""));
				if (way.Length > 1) r.Add(view.ViaLine);
			} else r.Add("목적지  " + ((q.goal_text != "") ? q.goal_text : "모름"));
			return r.ToArray();
		}
		private void update_huds() {
			GlobalSettings s = m_lib.setting;
			bool is_new = unchecked(Environment.TickCount - m_hud_tick) >= 250;
			if (is_new) m_hud_tick = Environment.TickCount;
			// 퀘스트 의뢰 창의 "확인"을 눌러 닫는지 본다
			foreach (gvo_client c in m_clients.List) {
				Rectangle area;
				if ((c.reader != null) && c.reader.IsQuestOpen && game_hud.IsForeground(c.hwnd) && game_hud.GetGameArea(c.hwnd, out area)) c.reader.WatchQuestButton(Cursor.Position, area);
			}
			bool is_turn = unchecked(Environment.TickCount - m_turn_tick) >= 80;		// 방향은 좌표를 읽는 대로 따라간다
			if (is_turn) m_turn_tick = Environment.TickCount;
			foreach (ship_state ship in m_ships) {
				int i = ship.slot;
				gvo_client c = ship.client;
				// Aero 설정은 화면을 그대로 읽어 HUD 가 게임 그림에 섞인다
				bool is_on = s.show_hud && (c != null) && !s.windows_vista_aero && !s.is_server_mode;
				if (m_huds[i] == null) {
					if (!is_on) continue;
					m_huds[i] = new game_hud(i);
					m_huds[i].Place = s.hud_place[i];
					m_huds[i].PlaceChanged += delegate { m_lib.setting.hud_place[i] = m_huds[i].Place; };
				}
				if (is_on && is_turn) with_ship(ship, delegate { update_turn(ship); });
				if (is_on && (is_new || (m_hud_lines[i] == null))) with_ship(ship, delegate { m_hud_lines[i] = get_hud_lines(ship).ToArray(); });
				// 의뢰 창이 떠 있는 동안에는 고른 퀘스트를 끝냈는지만 보인다(사용자 요청 2027-01-01)
				bool is_quest = is_on && (c.reader != null) && c.reader.IsQuestOpen && (ship.quest != null) && !m_is_hud_moving;
				if (is_quest) {
					if (is_new || (m_hud_lines[i] == null)) m_hud_lines[i] = get_quest_lines(ship);
					m_hud_urgent[i] = DateTime.MinValue;
				}
				// 소유물품·보관함 창에서 보물지도를 고른 동안에는 그 지도(사용자 요청 2027-01-02)
				if (is_on && !is_quest && (c.reader != null) && c.reader.IsTreasureOpen && (ship.seen_map_name != "") && !m_is_hud_moving) {
					m_hud_lines[i] = get_treasure_lines(ship);
					m_hud_urgent[i] = DateTime.MinValue;
					is_quest = true;
				}
				// 교역 창이 떠 있는 동안에는 읽은 시세(사용자 요청 2027-01-01)
				bool is_trade = is_on && !is_quest && (c.reader != null) && c.reader.IsTradeOpen && !m_is_hud_moving;
				if (!is_trade && ((c == null) || (c.reader == null) || !c.reader.IsBigWindow)) { ship.trades.Clear(); ship.trade_near = ""; }
				if (is_trade) {
					string[] trade = get_trade_lines(ship);
					if (trade.Length > 0) {
						m_hud_lines[i] = trade;
						m_hud_urgent[i] = DateTime.MinValue;
						is_quest = true;		// 큰 창 위에 늘 띄우는 것은 퀘스트 창과 같다
					}
				}
				m_huds[i].IsMoving = m_is_hud_moving;
				m_huds[i].IsOverQuest = is_quest;
				m_huds[i].IsUnderSky = s.hud_sky && ship.IsAtSea;
				bool is_big = (c != null) && (c.reader != null) && c.reader.IsBigWindow, is_big_hud = is_big && !is_quest;
				// 게임 화면을 1초쯤마다 읽으므로 보일 까닭이 잠깐 들락거린다. 그대로 따르면 창이 깜빡인다(사용자 지적 2026-12-31).
				// 감추는 것은 바로 하고, 다시 보이는 것은 2초 동안 그대로일 때만 한다
				// 알릴 것이 바뀌면 띄우고, 다 보이면 서서히 감춘다. 볼 수 없는 동안(큰 창, 다른 프로그램)에는 시간을 세지 않는다
				if (ship.hud_key != ship.hud_old) { ship.hud_old = ship.hud_key; ship.hud_since = DateTime.Now; }
				bool is_ok = is_on && ((!is_big_hud && (m_hud_lines[i] != null) && (m_hud_lines[i].Length > 0)) || m_is_hud_moving);
				if (!is_ok) m_hud_ok_time[i] = DateTime.MaxValue;
				else if (m_hud_ok_time[i] == DateTime.MaxValue) m_hud_ok_time[i] = DateTime.Now;
				bool is_ready = is_ok && ((DateTime.Now - m_hud_ok_time[i]).TotalSeconds >= 2) && m_huds[i].IsSeen;
				string[] news = (is_ok && !is_quest) ? get_hud_news(i, is_ready) : null;
				if ((!is_ready || (news != null)) && ((DateTime.Now - ship.hud_since).TotalMilliseconds < ship.hud_pages * HUD_PAGE_MS)) ship.hud_since = DateTime.Now;
				if (ship.hud_urgent) m_hud_urgent[i] = DateTime.Now;
				bool is_idle = !is_quest && !m_is_hud_moving && (news == null) && ((DateTime.Now - ship.hud_since).TotalMilliseconds >= ship.hud_pages * HUD_PAGE_MS) && ((DateTime.Now - m_hud_urgent[i]).TotalSeconds >= 3);
				m_huds[i].IsIdle = is_idle;
				if (!is_idle || (m_hud_shown[i] == null)) m_hud_shown[i] = news ?? m_hud_lines[i];		// 흐려지는 동안에는 글을 바꾸지 않는다
				m_huds[i].SetState((c != null) ? c.hwnd : IntPtr.Zero, ship.Label, m_hud_shown[i] ?? new string[0], is_ok && (m_is_hud_moving || is_quest || ((DateTime.Now - m_hud_ok_time[i]).TotalSeconds >= 2)));
				// 게임 화면의 가운데는 나침반이 가리키는, 바라보는 방향이다. 못 읽으면 진행 방향으로 본다
				int view = (int)Math.Round((ship.angle >= 0) ? ship.angle : Math.Max(0, ship.Course)) % 360;
				// 바다에 있는 동안 늘 보이는 방위각. 잠깐 못 읽어도 2초는 그대로 둔다
				if ((m_skies[i] == null) && s.hud_sky) m_skies[i] = game_hud.CreateSky(i);
				float ease_sec = unchecked(Environment.TickCount - ship.ease_tick) / 1000f;
				ship.ease_tick = Environment.TickCount;
				ship.head_show = ease_to(ship.head_show, ship.head_to, ease_sec);
				ship.goal_show = (ship.point_name == "") ? -1 : ease_to(ship.goal_show, ship.goal_to, ease_sec);
				ship.city_show = ease_to(ship.city_show, ship.city_to, ease_sec);
				bool is_dial_to = (ship.turn_text != null) && (ship.turn_degree != game_hud.NO_TURN) && (ship.Course >= 0);
				ship.dial_show = ease_to(ship.dial_show, is_dial_to ? (ship.Course + ship.turn_degree + 360) % 360 : -1, ease_sec);
				if (m_skies[i] != null) {
					if (ship.IsAtSea && (ship.Course >= 0)) m_skies[i].SetHeading(view, (int)Math.Round(ship.head_show), (int)Math.Round(ship.Course) % 360, ship.goal_name, ship.point_name, (ship.goal_show < 0) ? ship.goal_to : (int)Math.Round(ship.goal_show), (int)Math.Round(ship.city_show));
					m_skies[i].SetNear(ship.goal_dist);
					float hud_speed = (ship.track.ShowSpeed >= 0) ? ship.track.ShowSpeed : speed_of(ship), hud_knot = ship.IsLost ? -1 : speed_calculator.MapToKnotSpeed(hud_speed);
					// 0.1 의 경계에서 숫자가 떨리지 않게 0.15 넘게 달라졌을 때만 고친다
					if ((hud_knot < 0) || (ship.knot_show < 0) || (Math.Abs(hud_knot - ship.knot_show) > 0.15f)) ship.knot_show = hud_knot;
					m_skies[i].SetSpeed((ship.knot_show >= 0) ? ship.knot_show.ToString("0.0") + "kt" : "");
					m_skies[i].IsIdle = (DateTime.Now - ship.sky_time).TotalSeconds > 2;
					m_skies[i].SetState((c != null) ? c.hwnd : IntPtr.Zero, ship.Label, SKY_LINES, is_on && s.hud_sky && !is_big && !m_is_hud_moving);
				}
				check_field(ship);
				update_spots(ship, c, is_on && !is_big && !m_is_hud_moving);
				if (m_skies[i] != null) m_skies[i].SetHorizon((c != null) && (c.reader != null) ? c.reader.Horizon : 0);
				if ((m_dials[i] == null) && s.hud_turn) m_dials[i] = new game_hud(i, true);
				if (m_dials[i] != null) {
					if (ship.turn_text != null) {
						int go = (ship.Course >= 0) ? (int)Math.Round(turn_of(view, ship.Course)) : 0;
						m_dials[i].SetTurn((ship.turn_degree == game_hud.NO_TURN) ? game_hud.NO_TURN : go + (is_dial_to ? (int)Math.Round(turn_of(ship.Course, ship.dial_show)) : ship.turn_degree), go, ship.turn_name);
						m_dial_text[i] = ship.turn_text;
					}
					m_dials[i].SetHorizon((c != null) && (c.reader != null) ? c.reader.Horizon : 0);
					m_dials[i].IsIdle = ship.turn_text == null;
					m_dials[i].SetState((c != null) ? c.hwnd : IntPtr.Zero, ship.Label, m_dial_text[i] ?? new string[0], is_on && s.hud_turn && !is_big && !m_is_hud_moving);
				}
			}
		}
		// " · 25초 뒤 변침". 속도가 조금 흔들릴 때마다 초가 오르내리지 않게 닿을 때를 정해 두고, 어림이 크게 달라졌을 때만 고친다
		static private string eta_text(ref DateTime eta, float dist, float speed, string what) {
			if (!(speed > 0.2f) || !(dist >= 0) || (dist / speed > 86400)) { eta = DateTime.MinValue; return ""; }		// NaN 도 여기서 걸린다
			DateTime now = DateTime.Now;
			double sec = dist / speed;
			if ((eta == DateTime.MinValue) || (Math.Abs((eta - now).TotalSeconds - sec) > Math.Max(1.5, sec * 0.08))) eta = now.AddSeconds(sec);
			double left = Math.Max(0, (eta - now).TotalSeconds);
			if (left >= 120) left = Math.Round(left / 10) * 10;
			return (left < 1) ? " · 곧 " + what : " · " + time_text((float)Math.Floor(left)) + " 뒤 " + what;
		}
		static private string time_text(float sec) {
			return (sec < 0) ? "" : (sec < 60) ? sec.ToString("0") + "초" : (sec < 600) ? ((int)sec / 60).ToString() + "분 " + ((int)sec % 60).ToString() + "초" : (sec / 60).ToString("0") + "분";
		}
		// from 에서 to 로 가는 방향(0 이 북쪽, 시계 방향)
		static private string arrow(float degree) {
			return "↑↗→↘↓↙←↖".Substring((int)Math.Round((((degree % 360) + 360) % 360) / 45) % 8, 1);
		}
		// m_cur 가 ship 인 동안 부른다
		private List<string> get_hud_lines(ship_state ship) {
			List<string> r = new List<string>();
			ship_state lead = lead_of(ship);
			if ((lead != ship) && ((ship.sea != "") || (ship.city == ""))) {		// 함대로 따라가는 배: 이끄는 배와 같은 안내. 도시에서는 할 일을 저마다 한다
				with_ship(lead, delegate { r = get_hud_lines(lead); });
				ship.hud_key = lead.hud_key;
				ship.hud_urgent = lead.hud_urgent;
				ship.hud_pages = lead.hud_pages;
				return r;
			}
			voyage_plan.stop stop = m_voyage.Next;
			ship.hud_urgent = false;
			if (ship.sea == "") {
				if (ship.city == "") return r;
				// 도시: 할 일 → 시장(폭락·폭등). 팔 것·살 것·더 비싼 곳과 남은 날은 띄우지 않는다(사용자 결정 2026-12-31: 불필요한 정보)
				bool is_field = ship.field != "";
				string market = "";
				if (!is_field) foreach (market_state.entry e in m_db.MarketStateOf(ship.Profile.server).Get(ship.city)) market += ((market != "") ? " · " : "") + e.Text;
				List<string[]> pages = get_hud_pages(ship, ship.Where, market);
				ship.hud_key = ship.Where + "\n" + ship.hud_plan_no.ToString();
				if (pages.Count == 0) return r;
				ship.hud_pages = pages.Count;
				r.AddRange(get_hud_page(ship, pages) ?? pages[pages.Count - 1]);
				return r;
			}
			// 전투 중에는 전투라고만 한 번 띄우고, 좌표가 끊겼거나 항구 앞에 섰으면 옛 자리로 만든 안내를 내지 않는다
			if (ship.IsInBattle) {
				ship.hud_pages = 1;
				ship.hud_key = "전투\n" + ship.battle_time.Ticks.ToString();
				r.Add(ship.BattleText);
				r.Add(ship.sea + " · 끝나면 안내를 이어 갑니다");
				return r;
			}
			if (is_at_goal(ship)) {
				ship.hud_pages = 1;
				ship.hud_key = "도착\n" + m_route_planner.Destination;
				r.Add(m_route_planner.Destination + (is_goal_port ? " 항구 앞" : " 근처"));
				return r;
			}
			if (ship.IsLost) return r;
			// 바다
			float speed = speed_of(ship), knot = speed_calculator.MapToKnotSpeed(speed);
			string state = m_db.SeaArea.GetStateString(ship.sea, ship.Profile.server);
			string sea = ((ship.Course >= 0) && !m_lib.setting.hud_sky ? "방향 " + ship.Course.ToString("0") + "° · " : "") + ship.sea + ((state != "") ? " · " + state : "") + ((knot > 0) ? " · " + knot.ToString("0.0") + "kt" : "");
			// 해역·해역의 안전, 다음 갈 곳과 할 일이 바뀌면 다시 띄운다
			// 계획의 할 일은 출항하거나 찾는 자리에 왔거나 진행이 바뀌었을 때만. 해역만 바뀌었으면 해역만 쓴다
			int event_no = ship.hud_plan_no;
			List<string[]> sea_pages = get_hud_pages(ship, ((stop != null) && stop.is_here) ? "도착 " + stop.name : "바다", "");
			string sea_key = ship.sea + "\n" + state;
			if (event_no != ship.hud_plan_no) ship.hud_plan_at = sea_key;
			if (ship.hud_plan_at != sea_key) { ship.hud_plan_at = ""; sea_pages.Clear(); }
			ship.hud_key = sea_key + "\n" + ship.hud_plan_no.ToString();
			ship.hud_pages = Math.Max(1, sea_pages.Count);
			string[] sea_page = get_hud_page(ship, sea_pages);
			// 나침반이 떠 있으면 그 위에 두 줄만 들어간다: 현재 작업과 다음 작업(사용자 요청 2027-01-01: 가운데 위로)
			if (m_lib.setting.hud_sky && (sea_page != null) && (sea_page.Length > 2)) {
				int now = Array.FindIndex(sea_page, delegate(string s) { return s.StartsWith(voyage_plan.NOW, StringComparison.Ordinal); });
				sea_page = Array.FindAll(sea_page, delegate(string s) { return !s.StartsWith(voyage_plan.WALK, StringComparison.Ordinal); });
				if (now >= 0) sea_page = (now + 1 < sea_page.Length) ? new string[] { sea_page[now], sea_page[now + 1] } : new string[] { sea_page[now] };
				else sea_page = new string[] { sea_page[0], sea_page[sea_page.Length - 1] };
			}
			int next;
			float dist, head, turn, off;
			bool is_goal;
			if (m_route_planner.IsOn && ship.HasPos && (m_voyage.Start == null) && m_route_planner.GetGuide(ship.pos, out next, out dist, out head, out turn, out off, out is_goal)) {
				float sec = (speed > 0.2f) ? dist / speed : -1;
				// 나침반이 떠 있으면 변침점·거리·목적지는 거기에 나온다. 막대에는 벗어났을 때와 해역만 쓴다(둘이 겹쳐 가린다)
				bool is_short = m_lib.setting.hud_sky;
				ship.hud_urgent = ship.IsLandAhead || (off > ROUTE_OFF_MAX) || (!is_short && (sec >= 0) && (sec <= HUD_TURN_SEC));		// 변침점·도착지가 가깝거나 벗어났다
				string left = (sec >= 0) ? " · " + time_text(sec) + " 뒤" : " · 거리 " + dist.ToString("#,0");
				if (off > ROUTE_OFF_MAX) r.Add(arrow(head) + " 항로에서 벗어남 · " + head.ToString("0") + "° 쪽으로");
				else if (is_short) { }
				else if (is_goal) r.Add(arrow(head) + " " + m_route_planner.Destination + left);
				else {
					float d = ((turn - head) % 360 + 540) % 360 - 180;
					r.Add((Math.Abs(d) < 2) ? "↑ 이대로 " + turn.ToString("0") + "°" + left : ((d >= 0) ? "↗ 오른쪽 " : "↖ 왼쪽 ") + Math.Abs(d).ToString("0") + "° (" + turn.ToString("0") + "°)" + left);
				}
				if (!is_goal && !is_short) {
					float all = to_port(m_route_planner.Length);
					r.Add(m_route_planner.Destination + "까지 " + all.ToString("#,0") + ((speed > 0.2f) ? " · 약 " + time_text(all / speed) : ""));
				}
				if ((sea_page == null) || (r.Count > 0)) r.Add(sea);
				if (sea_page != null) r.AddRange(sea_page);
				return r;
			}
			// 계획이 없는 배: 상대가 바다에 있으면 상대까지의 방향과 거리(따라가기)
			ship_state other = m_ships[1 - ship.slot];
			if (IsTwoShips && !m_is_fleet && (other.client != null) && (other.sea != "") && other.HasPos && ship.HasPos && m_voyage.IsEmpty) {
				Vector2 v = transform.SubVector_LoopX(other.pos, ship.pos, def.GAME_WIDTH);
				float degree = (float)(Math.Atan2(v.X, -v.Y) * 180 / Math.PI), len = v.Length();
				r.Add(other.Label + "까지 " + len.ToString("#,0") + ((len >= 2) ? " · " + arrow(degree) + " " + ((degree + 360) % 360).ToString("0") + "°" : ""));
			}
			if ((sea_page == null) || (r.Count > 0)) r.Add(sea);
			if (sea_page != null) r.AddRange(sea_page);
			return r;
		}
		private const uint HUD_PAGE_MS = 6000;
		private const float HUD_TURN_SEC = 30;
		// 추천 항로의 안내 한 줄(지도 위 가운데)
		private void draw_route_guide() {
			float y = 8 * Useful.GetDpiRatio();
			foreach (ship_state ship in m_ships) {
				if (!is_active_ship(ship) || String.IsNullOrEmpty(ship.guide)) continue;
				y += draw_route_guide((IsTwoShips ? ship.Label + "  " : "") + ship.guide, ship.planner.BaseColor, y) + 4 * Useful.GetDpiRatio();
			}
		}
		private float draw_route_guide(string text, int rgb, float y) {
			float dpi = Useful.GetDpiRatio();
			Rectangle size = m_lib.device.MeasureText(font_type.ui, text, Color.Black);
			float pad = 6 * dpi;
			float w = size.Width + pad * 2, h = size.Height + pad;
			float x = (m_lib.device.client_size.X - w) / 2;
			m_lib.device.DrawFillRect(new Vector3(x - dpi, y - dpi, 0.1f), new Vector2(w + dpi * 2, h + dpi * 2), route_planner.GetColor(rgb, 0, 1f));
			m_lib.device.DrawFillRect(new Vector3(x, y, 0.1f), new Vector2(w, h), unchecked((int)0xF0FFFFFF));
			m_lib.device.DrawText(font_type.ui, text, (int)(x + pad), (int)(y + pad / 2 - 1), Color.FromArgb(255, 20, 20, 20));
			return h + dpi * 2;
		}
		/*-------------------------------------------------------------------------
		 항로를 기록하지 않는 쪽의 배와, 배가 둘일 때의 이름표("1P 이름")
		---------------------------------------------------------------------------*/
		private ship_state m_draw_ship;
		private void draw_other_ship() {
			if (!IsTwoShips) return;
			foreach (ship_state ship in m_ships) {
				if (lead_of(ship) != ship) continue;		// 함대로 따라가는 배는 이끄는 배와 한 이름표로 보인다
				if ((ship != m_rec) && (ship.client == null)) continue;
				Point pos;
				if (!GetShipPos(ship, out pos)) continue;
				m_draw_ship = ship;
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_ship_proc), 200);
			}
		}
		// 지도에 그릴 자리. 도시에 있으면 그 도시(마지막 측량 좌표는 떠나온 바다일 수 있다)
		public bool GetShipPos(ship_state ship, out Point pos) {
			ship = GetPlaceShip(ship);
			pos = ship.pos;
			if (ship.LandPlace != "") {
				GvoWorldInfo.Info info = m_db.World.FindInfo(ship.LandPlace);
				if (info != null) { pos = voyage_plan.GamePos(info); return true; }
			}
			return ship.HasPos;
		}
		private void draw_ship_proc(Vector2 offset, LoopXImage image) {
			Point gpos;
			if (!GetShipPos(m_draw_ship, out gpos)) return;
			Vector2 p = image.GlobalPos2LocalPos(transform.game_pos2_map_pos(transform.ToVector2(gpos), m_lib.loop_image), offset);
			float dpi = Useful.GetDpiRatio();
			int color = (m_draw_ship.slot == 0) ? route_planner.GetColor(m_ships[0].planner.BaseColor, 0, 0.8f) : route_planner.GetColor(ROUTE_COLOR_2P, 0, 0.85f);
			if (m_draw_ship != m_rec) {
				if ((m_draw_ship.sea != "") && (m_draw_ship.Course >= 0)) {
					m_lib.device.SetDepthTest(false);
					m_lib.device.line.Width = 2f * dpi;
					m_lib.device.line.Antialias = true;
					m_lib.device.line.Draw(new Vector2[] { p, p + transform.ToVector2(gvo_capture.AngleToVector(m_draw_ship.Course)) * (60 * dpi) }, color);
					m_lib.device.SetDepthTest(true);
				}
				myship_info.DrawArrow(m_lib, p, Math.Max(0, m_draw_ship.Course), color);
			}
			string text = m_is_fleet ? "1P·2P" : m_draw_ship.FullLabel;
			// 자리: 바다에서는 측량 좌표, 도시에서는 도시 이름(사용자 요청 2026-12-31)
			string place = GetPlaceShip(m_draw_ship).LandPlace;
			if ((m_draw_ship.sea != "") || (place == "")) text += "  " + gpos.X.ToString() + "," + gpos.Y.ToString();
			else text += "  " + place;
			Rectangle size = m_lib.device.MeasureText(font_type.ui, text, Color.White);
			float w = size.Width + 8 * dpi, h = size.Height + 2 * dpi;
			// 1P 는 배의 위, 2P 는 아래. 두 배가 가까우면 1P 는 두 배보다 위, 2P 는 두 배보다 아래에 둔다(사용자 요청 2026-12-31: 겹치지 않게)
			float top = p.Y, bottom = p.Y;
			ship_state other = m_ships[1 - m_draw_ship.slot];
			Point opos;
			if (!m_is_fleet && ((other == m_rec) || (other.client != null)) && GetShipPos(other, out opos)) {
				Vector2 near = image.GlobalPos2LocalPos(transform.game_pos2_map_pos(transform.ToVector2(opos), m_lib.loop_image), offset);
				if ((Math.Abs(near.X - p.X) < w + 40 * dpi) && (Math.Abs(near.Y - p.Y) < (h + 16 * dpi) * 2)) {
					top = Math.Min(top, near.Y);
					bottom = Math.Max(bottom, near.Y);
				}
			}
			float x = (int)(p.X - w / 2), y = (int)((m_draw_ship.slot == 0) ? top - 14 * dpi - h : bottom + 14 * dpi);
			m_lib.device.DrawFillRect(new Vector3(x - dpi, y - dpi, 0.2f), new Vector2(w + dpi * 2, h + dpi * 2), unchecked((int)0xE0FFFFFF));
			m_lib.device.DrawFillRect(new Vector3(x, y, 0.2f), new Vector2(w, h), color);
			m_lib.device.DrawText(font_type.ui, text, (int)(x + 4 * dpi), (int)(y + dpi), Color.White);
		}

		/*-------------------------------------------------------------------------
		 메모아이콘
		 목적지 아이콘을 추가
		---------------------------------------------------------------------------*/
		private void set_target_memo_icon_ToolStripMenuItem_Click(object sender, EventArgs e) {
			m_db.MapMark.Add(m_memo_icon_pos,
							map_mark.map_mark_type.icon11,
							"목적지 주변입니다");
			m_memo_icon_data = null;

			// 추가됐는데 비표시면 곤란하므로 강제 표시로 한다
			m_lib.setting.draw_icons = true;
		}

		/*-------------------------------------------------------------------------
		 메모아이콘
		 메모 아이콘을 추가
		---------------------------------------------------------------------------*/
		private void add_memo_icon_ToolStripMenuItem_Click(object sender, EventArgs e) {
			using (map_mark_form dlg = new map_mark_form(transform.map_pos2_game_pos(m_memo_icon_pos, m_lib.loop_image))) {
				if (dlg.ShowDialog(this) == DialogResult.OK) {
					// 추가한다
					m_db.MapMark.Add(transform.game_pos2_map_pos(dlg.position, m_lib.loop_image),
									map_mark.map_mark_type.axis0 + dlg.icon_index,
									dlg.memo);

					// 추가됐는데 비표시면 곤란하므로 강제 표시로 한다
					m_lib.setting.draw_icons = true;
				}
			}
			m_memo_icon_data = null;
		}

		/*-------------------------------------------------------------------------
		 메모아이콘
		 메모 아이콘을 편집
		---------------------------------------------------------------------------*/
		private void edit_memo_icon_ToolStripMenuItem_Click(object sender, EventArgs e) {
			if (m_memo_icon_data == null) return;

			using (map_mark_form dlg = new map_mark_form(m_memo_icon_data.gposition, (int)m_memo_icon_data.type, m_memo_icon_data.memo)) {
				if (dlg.ShowDialog(this) == DialogResult.OK) {
					m_memo_icon_data.position = transform.game_pos2_map_pos(dlg.position, m_lib.loop_image);
					m_memo_icon_data.type = map_mark.map_mark_type.axis0 + dlg.icon_index;
					m_memo_icon_data.memo = dlg.memo;

					// 추가됐는데 비표시면 곤란하므로 강제 표시로 한다
					m_lib.setting.draw_icons = true;
				}
			}
			m_memo_icon_data = null;		// 참조를 끊는다
		}

		/*-------------------------------------------------------------------------
		 메모아이콘
		 메모 아이콘을 삭제
		---------------------------------------------------------------------------*/
		private void remove_memo_icon_ToolStripMenuItem_Click(object sender, EventArgs e) {
			if (m_memo_icon_data == null) return;
			m_db.MapMark.RemoveData(m_memo_icon_data);
			m_memo_icon_data = null;		// 참조를 끊는다
		}

		/*-------------------------------------------------------------------------
		 메모아이콘
		 전체 목적지 메모 아이콘을 삭제
		---------------------------------------------------------------------------*/
		private void remove_all_target_memo_icon_ToolStripMenuItem_Click(object sender, EventArgs e) {
			m_db.MapMark.RemoveAllTargetData();
			m_memo_icon_data = null;

			// 비표시면 곤란하므로 강제 표시로 한다
			m_lib.setting.draw_icons = true;
		}

		/*-------------------------------------------------------------------------
		 메모아이콘
		 전부삭제
		---------------------------------------------------------------------------*/
		private void remove_all_memo_icon_ToolStripMenuItem_Click(object sender, EventArgs e) {
			m_db.MapMark.RemoveAllData();
			m_memo_icon_data = null;
		}
		/*-------------------------------------------------------------------------
		 마우스 위치의 해역군을 위험해역으로 설정한다
		---------------------------------------------------------------------------*/
		private void normal_sea_area_ToolStripMenuItem_Click(object sender, EventArgs e) {
			set_sea_area_rclick(sea_area.sea_area_once.sea_type.normal);
		}
		/*-------------------------------------------------------------------------
		 마우스 위치의 해역군을 안전해역으로 설정한다
		---------------------------------------------------------------------------*/
		private void safty_sea_area_ToolStripMenuItem_Click(object sender, EventArgs e) {
			set_sea_area_rclick(sea_area.sea_area_once.sea_type.safty);
		}
		/*-------------------------------------------------------------------------
		 마우스 위치의 해역군을 무법해역으로 설정한다
		---------------------------------------------------------------------------*/
		private void lawless_sea_area_ToolStripMenuItem_Click(object sender, EventArgs e) {
			set_sea_area_rclick(sea_area.sea_area_once.sea_type.lawless);
		}
		/*-------------------------------------------------------------------------
		 마우스 위치의 해역군을 설정한다
		---------------------------------------------------------------------------*/
		private void set_sea_area_rclick(sea_area.sea_area_once.sea_type type) {
			m_db.SeaArea.SetType(m_db.SeaArea.Find(m_memo_icon_pos),
									type);
		}
		#endregion

		#region 아이템목록 우클릭
		/*-------------------------------------------------------------------------
		 아이템 목록을 클릭
		 현재는 우클릭만
		---------------------------------------------------------------------------*/
		// 품목 시세를 지도에 말풍선으로(price_bubbles)
		private price_bubbles m_price_bubbles;
		// 관심 품목의 시세 칸(watch_prices). 문화권마다 5개까지
		private watch_prices m_watch_prices;
		public void ShowWatchItems() {
			GvoWorldInfo.Info info = m_item_window.info;
			ShowWatchItems((info != null) ? (int)info.CulturalSphere : -1);
		}
		// 설정 창의 "세계 화면·시세" 쪽
		public void ShowPriceSettings() { do_setting_dlg(setting_form2.tab_index.price); }
		public void ShowWatchItems(int culture) {
			watch_items_form.Show(this, m_db, m_watch_prices, culture);
			m_item_window.RefreshList();		// 시세 쪽 맨 위의 관심 품목 줄
		}
		// 도시 창에 열고 지도를 그리로 옮긴다
		public void ShowPlace(GvoWorldInfo.Info i) {
			m_item_window.SetInfoKeepView(i);
			m_lib.setting.centering_gpos = transform.map_pos2_game_pos(i.position, m_lib.loop_image);
			m_lib.setting.req_centering_gpos.Request();
		}
		// 살 품목(문화권과 상관없이 한 목록)에 넣거나 뺀다
		private void toggle_buy_item(string item) {
			bool? res = m_watch_prices.ToggleBuy(item);
			if (res == null) add_toast("살 품목은 " + watch_prices.MAX_BUYS.ToString() + "개까지입니다");
			else add_toast("살 품목" + (res.Value ? "에 넣음: " : "에서 뺌: ") + item);
		}
		private void update_buy_menu(ToolStripMenuItem menu, string item) {
			menu.Checked = m_watch_prices.ContainsBuy(item);
			menu.Text = menu.Checked ? "살 품목에서 빼기" : "살 품목에 넣기";
		}
		private ToolStripMenuItem m_buy_menu;
		// 지금 도시 창에 열린 도시의 문화권에 품목을 넣거나 뺀다
		private void toggle_watch_item(string item) {
			GvoWorldInfo.Info info = m_item_window.info;
			if ((info == null) || (info.CulturalSphere == GvoWorldInfo.CulturalSphere.Unknown)) { add_toast("문화권을 모르는 장소입니다. 관심 품목 창에서 넣어 주세요"); return; }
			bool? res = m_watch_prices.Toggle((int)info.CulturalSphere, item);
			string sphere = info.CulturalSphereStr;
			if (res == null) add_toast(sphere + " 관심 품목은 " + watch_prices.MAX_ITEMS.ToString() + "개까지입니다");
			else add_toast(sphere + " 관심 품목" + (res.Value ? "에 넣음: " : "에서 뺌: ") + item);
			m_item_window.RefreshList();
		}
		// 목록 우클릭 메뉴의 관심 품목 항목. 넣어진 상태면 체크 + "빼기", 아니면 "넣기"(사용자 요청 2026-12-27)
		private void update_watch_menu(ToolStripMenuItem menu, string item) {
			GvoWorldInfo.Info info = m_item_window.info;
			bool known = (info != null) && (info.CulturalSphere != GvoWorldInfo.CulturalSphere.Unknown);
			bool on = known && m_watch_prices.Contains((int)info.CulturalSphere, item);
			menu.Checked = on;
			menu.Text = (on ? "팔 품목에서 빼기" : "팔 품목에 넣기") + (known ? " (" + info.CulturalSphereStr + ")" : "");
		}
		private ToolStripMenuItem m_watch_menu;
		public price_bubbles PriceBubbles { get { return m_price_bubbles; } }
		private ToolStripMenuItem m_price_bubble_menu;
		private string m_price_bubble_item = "";
		// 아이템 목록의 우클릭 메뉴에 넣는 항목
		private ToolStripMenuItem get_price_bubble_menu() {
			if (m_price_bubble_menu != null) return m_price_bubble_menu;
			m_price_bubble_menu = new ToolStripMenuItem("이 품목의 시세를 지도에 표시");
			m_price_bubble_menu.Click += delegate { show_price_bubbles(m_price_bubble_item); };
			contextMenuStrip3.Items.Insert(contextMenuStrip3.Items.IndexOf(toolStripSeparator4), m_price_bubble_menu);
			m_watch_menu = new ToolStripMenuItem("팔 품목에 넣기", null, delegate { toggle_watch_item(m_price_bubble_item); });
			contextMenuStrip3.Items.Insert(contextMenuStrip3.Items.IndexOf(toolStripSeparator4), m_watch_menu);
			m_buy_menu = new ToolStripMenuItem("살 품목에 넣기", null, delegate { toggle_buy_item(m_price_bubble_item); });
			contextMenuStrip3.Items.Insert(contextMenuStrip3.Items.IndexOf(toolStripSeparator4), m_buy_menu);
			contextMenuStrip3.Items.Insert(contextMenuStrip3.Items.IndexOf(toolStripSeparator4), new ToolStripMenuItem("관심 품목 설정...", null, delegate { ShowWatchItems(); }));
			return m_price_bubble_menu;
		}
		private void show_price_bubbles(string item) {
			m_price_bubbles.Show(item, m_item_window.info);
			if (m_price_bubbles.TotalCount == 0) add_toast(item + ": 아는 시세가 없습니다");
		}
		// 단추를 눌렀을 때: 문화권 고르기와 끄기
		public void ShowPriceBubbleMenu() {
			ContextMenuStrip menu = new ContextMenuStrip();
			ToolStripMenuItem all = new ToolStripMenuItem("전체 (" + m_price_bubbles.TotalCount.ToString() + "곳)");
			all.Checked = m_price_bubbles.Culture == price_bubbles.ALL;
			all.Click += delegate { m_price_bubbles.SetCulture(price_bubbles.ALL); };
			menu.Items.Add(all);
			foreach (KeyValuePair<int, int> c in m_price_bubbles.Cultures) {
				int culture = c.Key;
				ToolStripMenuItem item = new ToolStripMenuItem(price_bubbles.CultureName(culture) + " (" + c.Value.ToString() + "곳)");
				item.Checked = m_price_bubbles.Culture == culture;
				item.Click += delegate { m_price_bubbles.SetCulture(culture); };
				menu.Items.Add(item);
			}
			menu.Items.Add(new ToolStripSeparator());
			menu.Items.Add("× 시세 표시 끄기", null, delegate { m_price_bubbles.Clear(); });
			menu.Show(Cursor.Position);
		}

		private void listView1_MouseClick(object sender, MouseEventArgs e) {
			if ((e.Button & MouseButtons.Right) == 0) return;	   // 우클릭만

			if (listView1.SelectedItems.Count > 0) {
				// 시세 쪽의 줄은 아이템이 아니라 시세다. 지도에 표시하는 메뉴만 낸다
				market_price.entry mp = listView1.SelectedItems[0].Tag as market_price.entry;
				if (mp != null) {
					string name = mp.item;
					ContextMenuStrip menu = new ContextMenuStrip();
					menu.Items.Add("이 품목의 시세를 지도에 표시", null, delegate { show_price_bubbles(name); });
					ToolStripMenuItem watch = new ToolStripMenuItem("팔 품목에 넣기", null, delegate { toggle_watch_item(name); });
					update_watch_menu(watch, name);
					menu.Items.Add(watch);
					ToolStripMenuItem buy = new ToolStripMenuItem("", null, delegate { toggle_buy_item(name); });
					update_buy_menu(buy, name);
					menu.Items.Add(buy);
					menu.Items.Add("관심 품목 설정...", null, delegate { ShowWatchItems(); });
					menu.Show(listView1, new Point(e.X, e.Y));
					return;
				}
			}

			GvoWorldInfo.Info.Group.Data d = get_selected_item();
			if (d == null) return;
			m_price_bubble_item = d.Name;
			get_price_bubble_menu().Enabled = true;
			update_watch_menu(m_watch_menu, d.Name);
			update_buy_menu(m_buy_menu, d.Name);

			// 퀘스트·서고 지도의 줄은 아이템이 아니다. 항해 계획의 메뉴만 낸다
			string voyage_kind = m_item_window.VoyageKind;
			if ((voyage_kind != "") && (m_item_window.info != null)) {
				string places = (d.ViaFrom != "") ? d.ViaFrom : m_item_window.info.Name;
				string found = d.Name;
				ContextMenuStrip voyage_menu = new ContextMenuStrip();
				voyage_menu.Items.Add("새 항해 계획으로 (지금 계획은 지움)", null, delegate { add_voyage_quest(d.Name, voyage_kind, d.PageId, places, d.Price, true); });
				voyage_menu.Items.Add("지금 항해 계획 뒤에 잇기", null, delegate { add_voyage_quest(d.Name, voyage_kind, d.PageId, places, d.Price, false); });
				voyage_menu.Items.Add("백과사전에서 보기", null, delegate { ShowLinked(found); });
				voyage_menu.Show(listView1, new Point(e.X, e.Y));
				return;
			}

			// 표시위치조정
			Point pos = new Point(e.X, e.Y);

			ItemDatabaseCustom.Data db = d.ItemDb;
			get_item_page_menu().Enabled = (db != null) && db.HasItemPage;
			if (db == null) {
				// 아이템 DB 와 일치하지 않는다
				open_recipe_wiki0_ToolStripMenuItem.Enabled = false;
				open_recipe_wiki1_ToolStripMenuItem.Enabled = false;
				copy_all_to_clipboardToolStripMenuItem.Enabled = false;
			} else {
				copy_all_to_clipboardToolStripMenuItem.Enabled = true;
				if (db.IsSkill || db.IsReport) {
					// 스킬 아니면 보고
					open_recipe_wiki0_ToolStripMenuItem.Enabled = false;
					open_recipe_wiki1_ToolStripMenuItem.Enabled = false;
				} else {
					if (db.IsRecipe) {
						// 레시피
						open_recipe_wiki0_ToolStripMenuItem.Enabled = true;
						open_recipe_wiki1_ToolStripMenuItem.Enabled = false;
					} else {
						// 레시피 이외. 배는 레시피로 만들지 않는다
						open_recipe_wiki0_ToolStripMenuItem.Enabled = false;
						open_recipe_wiki1_ToolStripMenuItem.Enabled = !db.IsShip;
					}
				}
			}
			contextMenuStrip3.Show(listView1, pos);
		}

		/*-------------------------------------------------------------------------
		 아이템의 페이지를 여는 메뉴 항목
		 처음 쓸 때 레시피 검색 항목의 위에 넣는다
		---------------------------------------------------------------------------*/
		private ToolStripMenuItem m_item_page_menu;
		private ToolStripMenuItem get_item_page_menu() {
			if (m_item_page_menu != null) return m_item_page_menu;

			m_item_page_menu = new ToolStripMenuItem(ItemDatabaseCustom.Data.ItemPageMenuText);
			m_item_page_menu.Click += delegate {
				GvoWorldInfo.Info.Group.Data item = get_selected_item();
				if ((item == null) || (item.ItemDb == null)) return;
				item.ItemDb.OpenItemPage();
			};
			int index = contextMenuStrip3.Items.IndexOf(open_recipe_wiki0_ToolStripMenuItem);
			contextMenuStrip3.Items.Insert(Math.Max(0, index), m_item_page_menu);
			return m_item_page_menu;
		}

		/*-------------------------------------------------------------------------
		 레시피 정보 wiki 를 연다
		 레시피검색
		---------------------------------------------------------------------------*/
		private void open_recipe_wiki0_toolStripMenuItem_Click(object sender, EventArgs e) {
			GvoWorldInfo.Info.Group.Data item = get_selected_item();
			if (item == null) return;
			ItemDatabaseCustom.Data db = item.ItemDb;
			if (db == null) return;

			db.OpenRecipeWiki0();
		}

		/*-------------------------------------------------------------------------
		 레시피 정보 wiki 를 연다
		 작성 가능한지 검색
		---------------------------------------------------------------------------*/
		private void open_recipe_wiki1_ToolStripMenuItem_Click(object sender, EventArgs e) {
			GvoWorldInfo.Info.Group.Data item = get_selected_item();
			if (item == null) return;
			ItemDatabaseCustom.Data db = item.ItemDb;
			if (db == null) return;

			db.OpenRecipeWiki1();
		}

		/*-------------------------------------------------------------------------
		 명칭을 클립보드에 복사한다
		---------------------------------------------------------------------------*/
		private void copy_name_to_clipboardToolStripMenuItem_Click(object sender, EventArgs e) {
			GvoWorldInfo.Info.Group.Data item = get_selected_item();
			if (item == null) return;
			ItemDatabaseCustom.Data db = item.ItemDb;
			if (db == null) {
				// 아이템 DB 에 없으므로 아이템명을 복사한다
				Clipboard.SetText(item.Name);
			} else {
				// 아이템 DB 의 명칭을 사용한다
				// 아이템 DB 의 명칭이 올바르다
				Clipboard.SetText(db.Name);
			}
		}

		/*-------------------------------------------------------------------------
		 상세를 클립보드에 복사한다
		---------------------------------------------------------------------------*/
		private void copy_all_to_clipboardToolStripMenuItem_Click(object sender, EventArgs e) {
			GvoWorldInfo.Info.Group.Data item = get_selected_item();
			if (item == null) return;
			Clipboard.SetText(item.TooltipString);
		}

		/*-------------------------------------------------------------------------
		 선택되어 있는 아이템을 얻는다
		---------------------------------------------------------------------------*/
		private GvoWorldInfo.Info.Group.Data get_selected_item() {
			if (listView1.SelectedItems.Count <= 0) return null;

			ListViewItem item = listView1.SelectedItems[0];
			if (item.Tag == null) return null;
			// 발견물 목록의 줄은 아이템이 아니다
			return item.Tag as GvoWorldInfo.Info.Group.Data;
		}

		/*-------------------------------------------------------------------------
		 장소표시
		---------------------------------------------------------------------------*/
		private void spotToolStripMenuItem1_Click(object sender, EventArgs e) {
			GvoWorldInfo.Info.Group.Data d = get_selected_item();
			if (d == null) return;
			m_spot.SetSpot(spot.type.has_item, d.Name);
			UpdateSpotList();
		}

		/*-------------------------------------------------------------------------
		 장소표시해제
		---------------------------------------------------------------------------*/
		private void reset_spot() {
			m_spot.SetSpot(spot.type.none, "");
			UpdateSpotList();
		}
		#endregion

		#region 드래그 앤 드롭
		/*-------------------------------------------------------------------------
		 DragEnter
		---------------------------------------------------------------------------*/
		private void gvtrademap_cs_form_DragEnter(object sender, DragEventArgs e) {
			// Text 의 드롭을 받아들인다
			if (e.Data.GetDataPresent(DataFormats.Text)) {
				e.Effect = DragDropEffects.Copy;
			} else {
				e.Effect = DragDropEffects.None;
			}
		}

		/*-------------------------------------------------------------------------
		 채팅 로그 없이 쓰는 수동 조작 메뉴를 추가한다
		---------------------------------------------------------------------------*/
		private ToolStripMenuItem m_game_info_done_menu;
		private void init_manual_menu() {
			ToolStripItemCollection sea = setseaareastateToolStripMenuItem.DropDownItems;
			sea.Add(new ToolStripSeparator());
			sea.Add("해역 변동 설정 창 열기...", null, new EventHandler(open_sea_area_dlg_menu_Click));
			sea.Add("클립보드에서 해역 정보 읽기...", null, new EventHandler(read_sea_area_clipboard_menu_Click));

			int index = contextMenuStrip2.Items.IndexOf(toolStripSeparator7);
			contextMenuStrip2.Items.Insert(index, new ToolStripMenuItem("조선 카운터 시작/초기화...", null, new EventHandler(build_ship_menu_Click)));
			contextMenuStrip2.Items.Insert(index + 1, new ToolStripMenuItem("이자 카운터 초기화...", null, new EventHandler(reset_interest_menu_Click)));
			contextMenuStrip2.Items.Insert(index + 2, new ToolStripMenuItem("타이머(타로·기간제 아이템)...", null, delegate { timer_form.Show(this, m_db); }));
			contextMenuStrip2.Items.Insert(index + 3, new ToolStripMenuItem("관심 품목(문화권별 시세 칸)...", null, delegate { ShowWatchItems(); }));
			contextMenuStrip2.Items.Insert(index + 3, new ToolStripMenuItem("백과사전...", null, new EventHandler(game_info_menu_Click)));
			// 누른 자리에 게임 자료의 점이 있을 때만 켜진다(main_window_context_menu 가 글자를 바꾼다)
			m_game_info_done_menu = new ToolStripMenuItem("게임 자료의 점을 끝낸 것으로 표시", null, delegate {
				if (m_db.GameInfo.ToggleDone(m_memo_icon_pos) && (m_game_info_form != null) && !m_game_info_form.IsDisposed) m_game_info_form.UpdateDone();
			});
			contextMenuStrip2.Items.Insert(index + 4, m_game_info_done_menu);
			// 항해 계획(글자는 main_window_context_menu 가 누른 자리에 맞춰 바꾼다)
			m_voyage_start_menu = new ToolStripMenuItem("출발지로 설정", null, delegate { set_voyage_from_map(voyage_place_form.role.start); });
			m_voyage_via_menu = new ToolStripMenuItem("중계지로 추가", null, delegate { set_voyage_from_map(voyage_place_form.role.via); });
			m_voyage_goal_menu = new ToolStripMenuItem("목적지로 설정", null, delegate { set_voyage_from_map(voyage_place_form.role.goal); });
			m_voyage_clear_menu = new ToolStripMenuItem("항해 계획 지우기", null, delegate { m_voyage.Clear(); });
			contextMenuStrip2.Items.Insert(0, m_voyage_start_menu);
			contextMenuStrip2.Items.Insert(1, m_voyage_via_menu);
			contextMenuStrip2.Items.Insert(2, m_voyage_goal_menu);
			contextMenuStrip2.Items.Insert(3, m_voyage_clear_menu);
			contextMenuStrip2.Items.Insert(4, new ToolStripSeparator());
		}

		private void open_sea_area_dlg_menu_Click(object sender, EventArgs e) {
			edit_sea_area_dlg();
		}

		private void read_sea_area_clipboard_menu_Click(object sender, EventArgs e) {
			update_sea_area_from_text(Clipboard.GetText());
		}

		private void build_ship_menu_Click(object sender, EventArgs e) {
			build_ship_form.StartOrResetBuildShip(this, m_db, SelectedShip.slot, IsTwoShips ? SelectedShip.Label + " " : "");
		}

		private void reset_interest_menu_Click(object sender, EventArgs e) {
			build_ship_form.ResetInterest(this, m_db, SelectedShip.slot, IsTwoShips ? SelectedShip.Label + " " : "");
		}

		private void game_info_menu_Click(object sender, EventArgs e) {
			show_game_info_form();
		}

		/*-------------------------------------------------------------------------
		 게임 자료 창을 연다
		---------------------------------------------------------------------------*/
		// 도시 창의 목록에서 더블클릭한 것을 자료 창에 이어 보인다
		public void ShowLinked(string name) {
			show_game_info_form();
			m_game_info_form.ShowLinked(name);
		}
		public void ShowLinkedPoint(game_info.category c, game_info.point p) {
			show_game_info_form();
			m_game_info_form.ShowLinkedPoint(c, p);
		}
		public void UpdateGameInfoDone() {
			if ((m_game_info_form != null) && !m_game_info_form.IsDisposed) m_game_info_form.UpdateDone();
		}
		private void show_game_info_form() {
			if (m_game_info_form == null) {
				m_game_info_form = new game_info_form(m_lib, m_db);
				// 자료 창에서 고른 장소를 도시 창에 열고 지도를 그리로 옮긴다
				m_game_info_form.OnSelectPlace = delegate(string place) {
					GvoWorldInfo.Info i = m_db.World.FindInfo(place);
					if (i == null) return;
					m_item_window.info = i;
					m_lib.setting.centering_gpos = transform.map_pos2_game_pos(i.position, m_lib.loop_image);
					m_lib.setting.req_centering_gpos.Request();
				};
				// 백과사전의 "장소 표시": 목록에 나온 것의 장소를 지도에 밝힌다
				m_game_info_form.OnSpotPlaces = delegate(List<GvoWorldInfo.Info> places, string title) {
					if (places == null) m_spot.SetSpot(spot.type.none, "");
					else m_spot.SetSpotList(places, title);
					m_lib.device.SetMustDrawFlag();
				};
				m_game_info_form.OnVoyageQuest = add_voyage_quest;
				m_game_info_form.OnVoyageSurvey = add_voyage_survey;
				m_game_info_form.OnVoyagePlace = delegate(voyage_place_form.role role, string place, Point gpos) {
					GvoWorldInfo.Info i = (place != "") ? m_db.World.FindInfo(place) : null;
					set_voyage(role, (i != null) ? m_voyage.Make(i) : voyage_plan.Make(gpos));
				};
				m_game_info_form.OnCenter = delegate(Point gpos) {
					m_lib.setting.centering_gpos = gpos;
					m_lib.setting.req_centering_gpos.Request();
				};
			}
			if (m_game_info_form.Visible) {
				m_game_info_form.Activate();
			} else {
				m_game_info_form.Show(this);
			}
		}

		/*-------------------------------------------------------------------------
		 해역 정보 문자열을 반영한다
		 한 줄에 하나씩 "서버,해역군,상태,날짜"
		---------------------------------------------------------------------------*/
		private void update_sea_area_from_text(string data) {
			try {
				List<sea_area_once_from_dd> list = sea_area.AnalizeFromDD(data);
				sea_area_dd_form dlg = new sea_area_dd_form(m_lib, m_db, list);
				if (dlg.ShowDialog(this) == DialogResult.OK) {
					// 반영시킨다
					// 필터 내용을 반영한 목록을 사용한다
					// 해역 정보는 전부 초기화한 뒤 반영된다
					m_db.SeaArea.UpdateFromDD(dlg.filterd_list, true);
				}
			} catch {
				MessageBox.Show("해역 정보 수신에 실패하였습니다. ");
			}
		}

		/*-------------------------------------------------------------------------
		 DragDrop
		---------------------------------------------------------------------------*/
		private void gvtrademap_cs_form_DragDrop(object sender, DragEventArgs e) {
			AllowDrop = false;
			update_sea_area_from_text(e.Data.GetData(DataFormats.Text) as string);
			AllowDrop = true;
		}
		#endregion

		#region 정례 처리 관계
		/*-------------------------------------------------------------------------
		 장소 리퀘스트를 실행한다
		---------------------------------------------------------------------------*/
		private void do_spot_request() {
			if (m_lib.setting.req_spot_item.IsRequest()) {
				// 장소 시작
				GvoDatabase.Find item = m_lib.setting.req_spot_item.Arg1 as GvoDatabase.Find;
				m_item_window.SpotItem(item);
			} else if (m_lib.setting.req_spot_item_changed.IsRequest()) {
				// 장소 대상 변경
				spot.spot_once item = m_lib.setting.req_spot_item_changed.Arg1 as spot.spot_once;
				m_item_window.SpotItemChanged(item);
			}
		}

		/*-------------------------------------------------------------------------
		 지정된 위치를 센터링
		---------------------------------------------------------------------------*/
		private void centering_pos(Point pos) {
			Point offset = new Point(0, 0);
			if (m_item_window.window_mode == d3d_windows.window.mode.normal) {
				offset = new Point((int)(m_item_window.pos.X + m_item_window.size.X), 0);
			}
			m_lib.loop_image.MoveCenterOffset(pos, offset);
			m_lib.device.SetMustDrawFlag();
		}
		#endregion

		#region 키입력관계
		/*-------------------------------------------------------------------------
		 키가 눌렸다
		---------------------------------------------------------------------------*/
		private void gvtrademap_cs_form_KeyDown(object sender, KeyEventArgs e) {
#if DEBUG_COMPASS
			// 나침반 분석 디버그용
			switch(e.KeyData){
			case Keys.Up:
				m_db.capture.m_angle_x	-= 0.5f;
				break;
			case Keys.Down:
				m_db.capture.m_angle_x	+= 0.5f;
				break;
			case Keys.Left:
				m_db.capture.m_factor	-= 0.5f;
				break;
			case Keys.Right:
				m_db.capture.m_factor	+= 0.5f;
				break;
			case Keys.NumPad1:
				m_db.capture.m_l		-= 0.5f;
				break;
			case Keys.NumPad2:
				m_db.capture.m_l		+= 0.5f;
				break;
			}
#endif
		}

		/*-------------------------------------------------------------------------
		 Cmd 실행
		---------------------------------------------------------------------------*/
		private Keys m_last_key = Keys.None;
		protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
			// 포커스가 TextBox 일 때는 우선적으로 TextBox 에 키를 넘긴다
			if (this.ActiveControl != textBox1) {
				m_last_key = keyData & Keys.KeyCode;		// 누르는 동안만 도는 기능이 뗐는지 볼 키
				// 키 할당 관리를 호출한다
				if (m_lib.KeyAssignManager.ProcessCmdKey(keyData)) {
					// 키 할당 관리에서 처리되었다
					return true;
				}
			}
			return base.ProcessCmdKey(ref msg, keyData);
		}

		/*-------------------------------------------------------------------------
		 Cmd 실행 콜백
		---------------------------------------------------------------------------*/
		private void process_cnd_key(object sender, KeyAssignEventArg arg) {
			if (!(arg.Tag is KeyFunction)) return;
			ExecFunction((KeyFunction)arg.Tag);
		}
		#endregion

		#region 기능 실행
		/*-------------------------------------------------------------------------
		 기능 실행
		---------------------------------------------------------------------------*/
		public void ExecFunction(KeyFunction func) {
			switch (func) {
				case KeyFunction.map_change:
					// 지도바꾸기
					// 지도 파일이 있는 번호만 순서대로 돈다
					if (!is_load) {
						MapIndex next = m_lib.setting.map;
						do {
							if (++next >= MapIndex.Max) next = MapIndex.Map1;
						} while ((next != m_lib.setting.map) && !def.IsMapExists(next));
						m_lib.setting.map = next;
					}
					break;
				case KeyFunction.map_reset_scale:
					// 스케일 리셋
					// 메인 윈도우의 중심을 중심으로 스케일 변경
					m_lib.loop_image.SetScale(1, client_center(), true);
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.blue_line_reset:
					// 각도 계산 리셋
					m_db.SpeedCalculator.ResetAngle();
					m_rec.track.Reset();
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.map_zoom_in:
					// 확대
					zoom_map(true, client_center());
					break;
				case KeyFunction.map_zoom_out:
					// 축소
					zoom_map(false, client_center());
					break;
				case KeyFunction.window_top_most:
					// 맨 앞 표시 전환
					m_lib.setting.window_top_most = !m_lib.setting.window_top_most;
					break;
				case KeyFunction.window_maximize:
					// 최대화
					switch (this.WindowState) {
						case FormWindowState.Normal:
							this.WindowState = FormWindowState.Maximized;
							break;
						case FormWindowState.Maximized:
							this.WindowState = FormWindowState.Normal;
							break;
						case FormWindowState.Minimized:
							this.WindowState = FormWindowState.Normal;
							break;
					}
					break;
				case KeyFunction.window_minimize:
					// 최소화
					if (this.WindowState != FormWindowState.Minimized) {
						this.WindowState = FormWindowState.Minimized;
					}
					break;
				case KeyFunction.folder_open_01:
					// 로그 폴더를 연다
					open_folder(gvo_def.GetGvoLogPath());
					break;
				case KeyFunction.folder_open_02:
					// 메일 폴더를 연다
					open_folder(gvo_def.GetGvoMailPath());
					break;
				case KeyFunction.folder_open_03:
					// 스크린샷 폴더를 연다
					open_folder(gvo_def.GetGvoScreenShotPath());
					break;
				case KeyFunction.folder_open_00:
					// 항로도 스크린샷 폴더를 연다
					open_folder(Path.Combine(m_current_path, def.SS_PATH));
					break;
				case KeyFunction.site_open_inven:
					// 대항해시대 인벤을 연다
					Process.Start(def.INVEN_URL);
					break;
				case KeyFunction.site_open_joy:
					// 대항해시대 조이를 연다
					Process.Start(def.JOY_URL);
					break;
				case KeyFunction.cancel_spot:
					// 장소 중지
					reset_spot();
					break;
				case KeyFunction.cancel_select_sea_routes:
					// 항로도 선택을 리셋한다
					m_db.SeaRoute.ResetSelectFlag();
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.item_window_show_min:
					// 아이템 윈도우 표시, 최소화
					m_item_window.ToggleWindowMode();
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.item_window_next_tab:
					// 아이템 윈도우의 다음 탭
					m_item_window.ChangeTab(true);
					break;
				case KeyFunction.item_window_prev_tab:
					// 아이템 윈도우의 이전 탭
					m_item_window.ChangeTab(false);
					break;
				case KeyFunction.setting_window_show_min:
					// 설정 윈도우 표시, 최소화
					m_setting_window.ToggleWindowMode();
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_00:
					m_lib.setting.save_searoutes = (m_lib.setting.save_searoutes) ? false : true;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_01:
					m_lib.setting.draw_share_routes = (m_lib.setting.draw_share_routes) ? false : true;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_02:
					m_lib.setting.draw_web_icons = (m_lib.setting.draw_web_icons) ? false : true;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_03:
					m_lib.setting.draw_icons = (m_lib.setting.draw_icons) ? false : true;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_04:
					m_lib.setting.draw_sea_routes = (m_lib.setting.draw_sea_routes) ? false : true;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_05:
					if (m_lib.setting.draw_popup_day_interval == 0) m_lib.setting.draw_popup_day_interval = 1;
					else if (m_lib.setting.draw_popup_day_interval == 1) m_lib.setting.draw_popup_day_interval = 5;
					else m_lib.setting.draw_popup_day_interval = 0;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_06:
					m_lib.setting.draw_accident = (m_lib.setting.draw_accident) ? false : true;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_07:
					m_lib.setting.center_myship = (m_lib.setting.center_myship) ? false : true;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_08:
					m_lib.setting.draw_myship_angle = (m_lib.setting.draw_myship_angle) ? false : true;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.setting_window_button_09:
					// 위험해역변동시스템설정
					edit_sea_area_dlg();
					break;
				case KeyFunction.setting_window_button_10:
					// 스크린샷 리퀘스트
					m_lib.setting.req_screen_shot.Request();
					break;
				case KeyFunction.setting_window_button_11:
					// 항로목록표시
					show_sea_routes_dialog();
					break;
				case KeyFunction.setting_window_button_12:
					// 검색: 백과사전의 전체 검색을 연다(사용자 결정 2026-12-24: 검색 창을 백과사전에 합친다)
					show_game_info_form();
					m_game_info_form.ShowSearch(null, false);
					break;
				case KeyFunction.game_info_dlg:
					show_game_info_form();
					break;
				case KeyFunction.read_screen_toggle:
					m_lib.setting.read_game_screen = !m_lib.setting.read_game_screen;
					add_toast("게임 화면 읽기 " + (m_lib.setting.read_game_screen ? "켬" : "끔"));
					break;
				case KeyFunction.swap_clients: swap_clients(); break;
				case KeyFunction.price_peek:
					if (!m_watch_prices.HasPeek) {
						if (!m_watch_prices.IsPeek) add_toast("관심 품목의 아는 시세가 없습니다");
					} else m_watch_prices.StartPeek(m_last_key);
					break;
				case KeyFunction.view_city: m_item_window.SetView(item_window.VIEW_CITY); break;
				case KeyFunction.view_sail: m_item_window.SetView(item_window.VIEW_SAIL); break;
				case KeyFunction.view_world: m_item_window.SetView(item_window.VIEW_WORLD); break;
				case KeyFunction.flag_icon_toggle:
					m_lib.setting.map_flag_icon = !m_lib.setting.map_flag_icon;
					m_lib.setting.req_update_map.Request();
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.place_links_toggle:
					m_lib.setting.draw_place_links = !m_lib.setting.draw_place_links;
					m_lib.device.SetMustDrawFlag();
					break;
				case KeyFunction.discord_send_now:
					if (m_lib.setting.discord_enable && (m_discord != null)) {
						m_discord.SendNow();
						add_toast("디스코드 공유: 지금 보냅니다");
					} else {
						add_toast("디스코드 공유가 꺼져 있습니다");
					}
					break;
				case KeyFunction.setting_window_button_13:
					// 설정 대화상자를 연다
					do_setting_dlg();
					break;
				case KeyFunction.window_change_border_style:
					// 윈도우 테두리 표시/비표시
					{
						Size size = this.Size;
						this.FormBorderStyle = (this.FormBorderStyle == FormBorderStyle.None)
													? FormBorderStyle.Sizable
													: FormBorderStyle.None;
						this.Size = size;
						m_lib.setting.is_border_style_none = this.FormBorderStyle == FormBorderStyle.None;
					}
					break;
				case KeyFunction.window_close:
					// 종료
					this.Close();
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 지도 확대축소
		---------------------------------------------------------------------------*/
		// 지도 배율의 칸. 알아보기 쉬운 값만 쓴다
		// 100% 까지는 10% 씩, 그 뒤는 약 1.2 배씩이며 5% 나 10% 단위로 맞춘다 (200%, 400% 를 지난다)
		static private readonly float[] ZOOM_SCALES = new float[] {
			0.3f, 0.4f, 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1.0f,
			1.2f, 1.45f, 1.7f, 2.0f, 2.4f, 2.9f, 3.4f, 4.0f, 5.0f,
		};
		private void zoom_map(bool is_zoom_in, Point center) {
			// 메인 윈도우의 스케일 변경
			// 지금 배율과 가장 가까운 칸에서 한 칸 옮긴다
			float now = m_lib.loop_image.ImageScale;
			int index = 0;
			for (int i = 1; i < ZOOM_SCALES.Length; i++) {
				if (Math.Abs(ZOOM_SCALES[i] - now) < Math.Abs(ZOOM_SCALES[index] - now)) index = i;
			}
			index = Math.Max(0, Math.Min(ZOOM_SCALES.Length - 1, index + (is_zoom_in ? 1 : -1)));
			float scale = ZOOM_SCALES[index];
			m_lib.loop_image.SetScale(scale, center, true);

			// 이어서 확대, 축소하는 동안에는 이름을 다시 만들지 않는다
			m_lib.nameTexture.DeferBuild();

			m_lib.device.SetMustDrawFlag();
		}

		/*-------------------------------------------------------------------------
		 클라이언트 사각형의 중심을 얻는다
		---------------------------------------------------------------------------*/
		private Point client_center() {
			Rectangle rect = this.ClientRectangle;
			return new Point(rect.Width / 2, rect.Height / 2);
		}

		/*-------------------------------------------------------------------------
		 검색 대화상자를 표시한다
		---------------------------------------------------------------------------*/
		private void show_find_dialog() {
			show_find_dialog(true);
		}
		private void show_find_dialog(bool is_active_find_mode) {
			if (is_active_find_mode) m_find_form.SetFindMode();

			if (!m_find_form.Visible) {
				// 표시되어 있지 않으므로 표시한다
				place_dialog(m_find_form, m_find_offset);
				m_find_form.Show(this);
			} else {
				// 표시되어 있으므로 활성화한다
				// 검색 시에만이고 장소 지정 시에는 포커스를 옮기지 않는다
				if (is_active_find_mode) m_find_form.Activate();
			}
			m_lib.device.SetMustDrawFlag();
		}

		/*-------------------------------------------------------------------------
		 검색, 항로도 목록 대화상자의 위치
		 화면의 고정된 자리가 아니라 메인 창을 기준으로 기억한다
		 메인 창을 옮기거나 다른 모니터로 보내도 그 곁에 뜬다
		---------------------------------------------------------------------------*/
		private Point m_find_offset;
		private Point m_sea_routes_offset;

		/*-------------------------------------------------------------------------
		 장소의 필드·던전 지도 그림을 보여 준다
		---------------------------------------------------------------------------*/
		public void ShowFieldMaps(string place) {
			if (m_db.FieldMaps.Get(place).Count <= 0) return;
			bool is_first = (m_field_map_form == null) || m_field_map_form.IsDisposed;
			if (is_first) m_field_map_form = new field_map_form(m_db.FieldMaps);
			m_field_map_form.SetPlace(place);
			if (!m_field_map_form.Visible) {
				// 처음에는 도시 창 오른쪽에 띄운다. 그 뒤로는 사용자가 둔 자리를 따른다
				if (is_first) {
					Point p = this.PointToScreen(new Point((int)(setting_window.BASE_WIDTH * Useful.GetDpiRatio()) + 16, 16));
					Point origin = get_dialog_origin();
					place_dialog(m_field_map_form, new Point(p.X - origin.X, p.Y - origin.Y));
				}
				m_field_map_form.Show(this);
			}
			m_field_map_form.Activate();
		}

		// 기준점. 기억할 때와 띄울 때 같은 점을 써야 한다(최대화 중에는 Location 과 RestoreBounds 가 다르다)
		private Point get_dialog_origin() {
			Point origin = (this.WindowState == FormWindowState.Normal) ? this.Location : this.RestoreBounds.Location;
			// 설정을 읽은 직후에는 창이 아직 그 자리에 없을 수 있다
			if (!this.Visible) origin = m_lib.setting.window_location;
			return origin;
		}
		private Point get_dialog_offset(Point location) {
			Point origin = get_dialog_origin();
			return new Point(location.X - origin.X, location.Y - origin.Y);
		}
		private void place_dialog(Form dlg, Point offset) {
			Point origin = get_dialog_origin();
			Point pos = new Point(origin.X + offset.X, origin.Y + offset.Y);

			// 메인 창이 있는 화면을 벗어나지 않게 한다
			Rectangle area = Screen.FromControl(this).WorkingArea;
			if (pos.X + dlg.Width > area.Right) pos.X = area.Right - dlg.Width;
			if (pos.Y + dlg.Height > area.Bottom) pos.Y = area.Bottom - dlg.Height;
			if (pos.X < area.Left) pos.X = area.Left;
			if (pos.Y < area.Top) pos.Y = area.Top;
			dlg.Location = pos;
		}

		/*-------------------------------------------------------------------------
		 항로도 목록 대화상자를 표시한다
		---------------------------------------------------------------------------*/
		private void show_sea_routes_dialog() {
			if (!m_sea_routes_form.Visible) {
				place_dialog(m_sea_routes_form, m_sea_routes_offset);
				m_sea_routes_form.Show(this);
			} else {
				m_sea_routes_form.Activate();
			}
		}

		/*-------------------------------------------------------------------------
		 위험해역 변경 시스템 설정 대화상자를 연다
		---------------------------------------------------------------------------*/
		private void edit_sea_area_dlg() {
			using (setting_sea_area_form dlg = new setting_sea_area_form(m_db.SeaArea)) {
				dlg.Text += " - " + GvoWorldInfo.GetServerString(m_lib.setting.ViewServer);		// 보고 있는 서버의 것을 고친다
				if (dlg.ShowDialog(this) == DialogResult.OK) {
					// 갱신한다
					dlg.Update(m_db.SeaArea);
				}
			}
		}

		/*-------------------------------------------------------------------------
		 설정 대화상자를 연다
		---------------------------------------------------------------------------*/
		private void do_setting_dlg() {
			do_setting_dlg(setting_form2.tab_index.general);
		}
		public void do_setting_dlg(setting_form2.tab_index page) {
			string info = m_lib.device.deviec_info_string;
			using (setting_form2 dlg = new setting_form2(m_lib.setting, m_lib.KeyAssignManager.List, info, page)) {
				// "적용"을 누르면 창을 둔 채 반영한다. 창이 떠 있는 동안에는 평소의 갱신 루프가 돌지 않으므로
				// 여기서 화면을 다시 그린다(지도를 바꿨으면 다 읽을 때까지. 오래 걸려도 20초에서 그친다)
				dlg.Applied = delegate(setting_form2 d) {
					UpdateSettings(d);
					int start = Environment.TickCount;
					for (int n = 0; (n < 10) || (is_load && (Environment.TickCount - start < 20000)); n++) {
						update_main_window();
						Application.DoEvents();
						System.Threading.Thread.Sleep(15);
					}
				};
				dlg.Export = delegate { return ExportUserData(dlg); };
				dlg.Import = delegate { return ImportUserData(null, dlg); };
				dlg.Chars = delegate { ShowChars(dlg); };
				update_clients();		// 켜자마자 연 때에도 게임 창을 안다
				dlg.SetSwap(CanSwap, swap_clients);
				if (dlg.ShowDialog(this) == DialogResult.OK) {
					// 설정 항목을 반영시킨다
					UpdateSettings(dlg);
				}
			}
			if (IsRestartRequested) Close();
		}

		/*-------------------------------------------------------------------------
		 설정 내용을 갱신한다
		---------------------------------------------------------------------------*/
		public void UpdateSettings(setting_form2 dlg) {
			GlobalSettings live = m_lib.setting;
			GvoWorldInfo.Server server = live.server;		// 서버·국가는 캐릭터 명단이 정한다
			GvoWorldInfo.Country country = live.country;
			live.Clone(dlg.setting);
			live.server = server;
			live.country = country;
			live.follow_state = m_lib.setting.follow_state;
			live.first_client = m_clients.Pinned;		// 창이 떠 있는 동안 1P·2P 를 바꿨을 수 있다
			pick_chars(dlg.PickedChars);
			// 창의 목록을 그대로 넘기면 "적용" 뒤에 창에서 고친 것이 취소해도 남는다. 사본을 넘긴다
			m_lib.KeyAssignManager.List = dlg.KeyAssignList.DeepClone();
			// 범례에서 고른 발견물·퀘스트 분류. 지도를 바꿨어도 창이 그 지도의 상태로 맞춰 두었다
			dlg.ApplyGameInfo(m_db.GameInfo);
			m_view_map = m_lib.setting.map;
			if ((m_game_info_form != null) && !m_game_info_form.IsDisposed) m_game_info_form.UpdateVisible();
			m_lib.device.SetMustDrawFlag();
			// 관세율·나라가 바뀌었을 수 있다
			apply_tax_rate();
			m_db.World.SetServerAndCountry(m_lib.setting.ViewServer, m_lib.setting.country);
			if (m_item_window != null) m_item_window.RefreshList();
		}

		/*-------------------------------------------------------------------------
		 장소 목록을 표시한다
		 장소 목록 갱신도 포함
		---------------------------------------------------------------------------*/
		public void UpdateSpotList() {
			if (m_spot == null) return;
			if (m_find_form == null) return;

			// 장소 목록 창은 설정을 켰을 때만 저절로 뜬다(사용자 요청 2026-12-24). 이미 떠 있으면 내용만 바뀐다
			if (m_spot.is_spot && m_lib.setting.show_spot_list) {
				show_find_dialog(false);
			}
			// 숨어 있는 목록 창을 갱신하면 그 창이 고른 줄로 지도가 옮겨진다. 보일 때만 갱신한다
			if (m_find_form.Visible) {
				m_find_form.UpdateSpotList();
			} else if (m_spot.is_spot && (m_item_window.info != null)) {
				// 목록 창이 떠 있을 때와 같게: 고른 장소가 표시 대상이면 그리로 지도를 옮긴다
				foreach (spot.spot_once s in m_spot.list) {
					if (s.info != m_item_window.info) continue;
					m_lib.setting.req_spot_item_changed.Request(s);
					break;
				}
			}
			this.Activate();
			m_lib.device.SetMustDrawFlag();
		}
		#endregion

		/*-------------------------------------------------------------------------
		 다중 실행 시에 이미 실행 중인 교역MAP C# 을 활성화한다
		 아직 윈도우를 작성하지 않았을 것
		---------------------------------------------------------------------------*/
		public static void ActiveGVTradeMap() {
			IntPtr hwnd = user32.FindWindowA(null, def.WINDOW_TITLE);
			if (hwnd == IntPtr.Zero) return;		// 찾지 못했다

			// 활성화한다
			user32.SetForegroundWindow(hwnd);
		}

#if DEBUG_COMPASS
		/*-------------------------------------------------------------------------
		 나침반 디버그
		---------------------------------------------------------------------------*/
		private void debug_compass()
		{
			m_lib.device.DrawText(font_type.normal,
									String.Format("angle={0}, fov={1}, l={2}", m_db.capture.m_angle_x, m_db.capture.m_factor, m_db.capture.m_l),
									10, 32, Color.Black);
		}
#endif

#if DEBUG_ANGLE_LINE
		/*-------------------------------------------------------------------------
		 진행방향선 디버그
		---------------------------------------------------------------------------*/
		private void debug_angle_line() {
			Vector2 pos = new Vector2(this.ClientRectangle.Width / 2,
													this.ClientRectangle.Height / 2);
			// 속도(측량좌표계)
			float speed_map = speed_calculator.KnotToMapSpeed(10.0f);
			//			float		speed_map	= speed_calculator.KmToMapSpeed(1);

			++m_debug_angle_i;
			if (m_debug_angle_i < 60) {
			} else if (m_debug_angle_i < 60 * 2) {
				speed_map = speed_calculator.KnotToMapSpeed(10.5f);
			} else if (m_debug_angle_i < 60 * 3) {
				speed_map = speed_calculator.KnotToMapSpeed(10.2f);
			} else {
				m_debug_angle_i = 0;
			}

			m_lib.device.DrawText(font_type.normal,
									String.Format("angle={0}, speed={1}, {2}knt, {3}km/h",
													m_debug_angle,
													speed_map,
													speed_calculator.MapToKnotSpeed(speed_map),
													speed_calculator.MapToKmSpeed(speed_map)),
									10, 32, Color.Black);

			//draw_angle_line(pos, m_lib.loop_image, m_debug_angle, Color.Black);
			//draw_step_position2(pos, m_lib.loop_image, m_debug_angle, speed_map);

			m_debug_angle += 1.0f;
			if (m_debug_angle >= 360) m_debug_angle -= 360;
		}
#endif

#if DEBUG_DRAW_DEBUG_STRING
		/*-------------------------------------------------------------------------
		 디버그용 문자열 그리기
		---------------------------------------------------------------------------*/
		private void debug_draw_debug_string() {
			m_lib.device.systemfont.locate = new Vector3(10, 100, 0.1f);
			m_lib.device.systemfont.Puts(String.Format("Marge map = {0}msec\n", m_lib.loop_image.MargeImageMS), Color.Black);
			/*			m_lib.device.systemfont.Puts(String.Format("sprites = {0}\n", m_lib.device.sprites.draw_sprites_in_frame), Color.Black);
						m_lib.device.systemfont.Puts(String.Format("texturedfont cash = {0}\n", m_lib.device.textured_font.cash_count), Color.Black);
						m_lib.device.systemfont.Puts(String.Format("share BB = {0}\n", m_db.share_routes.share_bb.Count), Color.Black);

						// 마우스 커서의 위치
						// 게임 좌표와 맵 좌표
						Point	map_pos		= m_lib.loop_image.MousePos2GlobalPos(m_old_mouse_pos);
						Point	game_pos	= transform.client_pos2_game_pos(m_old_mouse_pos, m_lib.loop_image);
						m_lib.device.systemfont.Puts(String.Format("game({0},{1}) map({2},{3})\n", game_pos.X, game_pos.Y, map_pos.X, map_pos.Y), Color.Black);
			*/
		}
#endif
	}
}
