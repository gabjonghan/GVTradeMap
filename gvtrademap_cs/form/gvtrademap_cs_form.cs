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
		private gvo_screen_reader m_screen_reader;	// 게임 화면의 글자 읽기(도시, 동맹국)
		private route_planner m_route_planner;		// 추천 항로
		private voyage_plan m_voyage;					// 항해 계획(출발지, 중계지, 목적지)
		private ToolStripMenuItem m_voyage_start_menu, m_voyage_via_menu, m_voyage_goal_menu, m_voyage_clear_menu;
		private DateTime m_route_replan_time = DateTime.MinValue;
		private string m_game_city = "";			// 게임 화면에서 읽은 지금 있는 도시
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
			m_route_planner = new route_planner(m_lib);
			m_voyage = new voyage_plan(m_db);
			m_voyage.Load(def.VOYAGE_PLAN_FULLFNAME);
			if (m_db.World.DrawNames != null) {
				m_db.World.DrawNames.LabelSize = m_watch_prices.GetLabelSize;
				m_watch_prices.Changed = delegate { if (m_db.World.DrawNames != null) m_db.World.DrawNames.Invalidate(); };
			}
			// 항해·세계 화면은 도시 창 위에 놓이므로 마우스를 먼저 받게 앞에 넣는다
			m_windows.window_list.Insert(0, new board_window(m_lib, m_db, this, m_item_window, m_info_windows, m_myship_info, m_watch_prices));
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
			// ini 기록
			m_lib.IniManager.Save();

			// GvoDatabase 에서 기록해야 하는 정보의 기록
			if (m_screen_reader != null) m_screen_reader.Dispose();
			m_screen_reader = null;
			if (m_discord != null) m_discord.Dispose();
			m_discord = null;
			m_db.WriteSettings();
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
			wait_finish_thread(m_share_t);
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
		private void do_screen_reader() {
			if (!m_lib.setting.read_game_screen) return;
			if (m_screen_reader == null) {
				List<string> names = new List<string>();
				foreach (GvoWorldInfo.Info i in m_db.World.World) {
					if (i.CityInfo != null) names.Add(i.Name);
				}
				m_screen_reader = new gvo_screen_reader(m_lib, names.ToArray(), def.SEAROUTE_PATH + "flags");
				// 구입·매각 창의 품목 이름을 그림으로 맞출 때 쓰는 교역품 이름
				List<string> trade = new List<string>();
				foreach (ItemDatabaseCustom.Data d in m_db.ItemDatabase) {
					if ((d.TypeGroup == ItemDatabase.TypeGroup.Trade) && !trade.Contains(d.Name)) trade.Add(d.Name);
				}
				gvo_screen_reader.SetItemNames(trade.ToArray());
			}
			m_screen_reader.AtSea = m_myship_info.capture_sucess;
			gvo_screen_reader.result r = m_screen_reader.TakeResult();
			if (r != null) {
				// 내 캐릭터의 나라(관세 계산에 쓴다)
				if (!m_lib.setting.read_domain) r.has_my_country = r.has_country = false;		// 동맹국·내 나라는 읽지 않는 설정
				if (r.has_my_country && (m_lib.setting.country != r.my_country)) {
					m_lib.setting.country = r.my_country;
					apply_tax_rate();
					m_db.World.SetServerAndCountry(m_lib.setting.server, m_lib.setting.country);
					m_lib.device.SetMustDrawFlag();
				}
				if ((r.city != "") && (r.city != m_game_city)) add_toast("게임 화면: " + r.city + (r.is_in_town ? "" : " 항구 앞"), TOAST_WHERE);
				// 구입·매각 창이 뜨면 도시 이름 줄이 가려진다. 그동안에는 마지막에 읽은 도시를 그대로 둔다
				if (r.city != "") {
					m_game_city = r.city;
					m_db.SeaRoute.SetPort(r.city);		// 항해 기록의 도착항·다음 출발항
					m_where_sea = "";		// 도시 이름 줄이 읽혔으면 바다가 아니다(입항하면 바로 도시 이름으로 바뀌게)
				}
				GvoWorldInfo.Info info = m_db.World.FindInfo(r.city);
				if (r.has_country && (info != null) && (info.MyCountry != r.country)) {
					if (m_db.World.SetDomain(r.city, r.country)) {
						m_lib.device.SetMustDrawFlag();
						add_toast(r.city + " 동맹국: " + GvoWorldInfo.GetCountryString(r.country), TOAST_DOMAIN);
					}
				}
				if (r.has_country) report_domain(r.city, r.country);
			}
			// 교역품 구입 창의 시세
			List<gvo_screen_reader.trade_row> rows = m_screen_reader.TakeTradeRows();
			if ((rows != null) && m_lib.setting.read_price) read_buy_rows(rows);
			// 채팅 창의 교역소 주인의 말(대폭락 → 폭락 → 남아돎, 대폭등 → 폭등)
			foreach (gvo_screen_reader.market_talk t in m_screen_reader.TakeTalks()) { if (m_lib.setting.read_state) read_market_talk(t); }
			// 해역 변동(채팅 창의 글). 손으로도 고칠 수 있고, 나중에 바뀐 쪽이 남는다
			if (m_screen_reader.SeaNames == null) {
				List<string> seas = new List<string>();
				foreach (sea_area.sea_area_once s in m_db.SeaArea.groups) seas.Add(s.name);
				m_screen_reader.SeaNames = seas.ToArray();
			}
			foreach (gvo_sea_reader.change c in m_screen_reader.TakeSeaChanges()) {
				if (!m_lib.setting.read_sea) continue;
				sea_area.sea_area_once area = m_db.SeaArea.groups.Find(delegate(sea_area.sea_area_once s) { return s.name == c.sea; });
				if ((area == null) || ((int)area.type == c.type)) continue;
				m_db.SeaArea.SetType(c.sea, (sea_area.sea_area_once.sea_type)c.type, "인식");
				add_toast("해역 변동: " + c.sea + " → " + area.type_str, TOAST_SEA);
				m_lib.device.SetMustDrawFlag();
			}
			// 조선: 주문하면 카운터를 시작하고, 배를 받으면 끝낸다
			foreach (gvo_screen_reader.build_event e in m_screen_reader.TakeBuildEvents()) {
				if (!m_lib.setting.read_build) continue;
				if (e.is_start) {
					// 카운터는 이름에 들어 있는 "N일"로 완성 일수를 안다
					string name = (e.ship_type != "") ? e.ship_type : "배";
					if (e.ship_name != "") name += " '" + e.ship_name + "'";
					if (e.days > 0) name += " (" + e.days.ToString() + "일)";
					m_db.BuildShipCounter.StartBuildShip(name);
					add_toast("조선 시작: " + name, TOAST_BUILD);
				} else if (m_db.BuildShipCounter.IsNowBuild) {
					m_db.BuildShipCounter.FinishBuildShip();
					add_toast("조선 끝: 배를 받았습니다", TOAST_BUILD);
				}
				m_lib.device.SetMustDrawFlag();
			}
			// 해역 정보 툴팁에서 읽은 다른 도시의 동맹국
			foreach (gvo_screen_reader.tip t in m_screen_reader.TakeTips()) {
				if (!m_lib.setting.read_domain) continue;
				GvoWorldInfo.Info info = m_db.World.FindInfo(t.city);
				if ((info != null) && (info.MyCountry != t.country)) {
					if (m_db.World.SetDomain(t.city, t.country)) {
						m_lib.device.SetMustDrawFlag();
						add_toast(t.city + " 동맹국: " + GvoWorldInfo.GetCountryString(t.country) + " (해역 정보)", TOAST_DOMAIN);
					}
				}
				report_domain(t.city, t.country);
			}
			gvo_screen_reader.unknown_flag f = m_screen_reader.TakeUnknownFlag();
			// 모르는 국기를 그림으로 띄워 묻지 않는다(사용자 결정 2026-12-26). 국기는 게임 지도의 툴팁
			// ("도시 / 동맹국 [국기] 나라", "나라영지")에서 저절로 배운다. 묻는 창(ask_flag)은 코드만 남겨 둔다
			if (f != null) f.image.Dispose();
		}

		/*-------------------------------------------------------------------------
		 디스코드 공유
		---------------------------------------------------------------------------*/
		private void report_domain(string city, GvoWorldInfo.Country country) {
			report_domain(city, country, false);
		}
		private void report_domain(string city, GvoWorldInfo.Country country, bool is_manual) {
			if (m_discord == null) return;
			if ((int)country >= GvoWorldInfo.PLAYER_COUNTRY_COUNT) return;
			// 본거지·영지는 동맹국이 바뀌지 않으므로 알리지 않는다
			GvoWorldInfo.Info info = m_db.World.FindInfo(city);
			if ((info == null) || (info.CityInfo == null) || (info.CityInfo.AllianceType != GvoWorldInfo.AllianceType.Alliance)) return;
			m_discord.Report(discord_share.KIND_ALLY, GvoWorldInfo.GetServerString(m_lib.setting.server), city, "", GvoWorldInfo.GetCountryString(country), is_manual);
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
					// 해역 변동(안전·무법). 서버마다 다르므로 내 서버의 것만 쓴다
					if (server != m_lib.setting.server) continue;
					for (int t = 0; t <= (int)sea_area.sea_area_once.sea_type.lawless; t++) {
						if (sea_area.sea_area_once.ToString((sea_area.sea_area_once.sea_type)t) != e.value) continue;
						if (m_db.SeaArea.SetType(e.city, (sea_area.sea_area_once.sea_type)t, "공유")) {
							if (m_sea_shared != null) m_sea_shared[e.city] = e.value;
							is_changed = true;
							add_toast("공유받음: " + e.city + " " + e.value, TOAST_SHARED);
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
						if (server == m_lib.setting.server) add_toast("공유받음: " + e.city + " 동맹국 " + e.value, TOAST_SHARED);
					}
				} else if (e.kind == discord_share.KIND_PRICE) {
					// 시세. 값에 가격을 본 사람의 나라가 함께 온다(가격은 같은 나라일 때만 그대로 쓴다)
					if (server != m_lib.setting.server) continue;
					if (m_db.World.FindInfo(e.city) == null) continue;
					int bar = e.key.LastIndexOf('|');
					if (bar <= 0) continue;
					string kind = e.key.Substring(bar + 1);
					if ((kind != "매입") && (kind != "매각")) continue;
					int price, percent;
					market_price.trend tr;
					string country;
					if (!market_price.TryParseShareValue(e.value, out price, out percent, out tr, out country)) continue;
					m_db.MarketPrice.Set(e.city, e.key.Substring(0, bar), kind == "매각", price, percent, tr, e.time.ToLocalTime(), (e.who != "") ? e.who : "공유", country);
					is_changed = true;
				} else if (e.kind == discord_share.KIND_MARKET) {
					market_state.state st;
					if (server != m_lib.setting.server) continue;
					if (m_db.World.FindInfo(e.city) == null) continue;
					if (!market_state.TryParseState(e.value, out st)) continue;
					m_db.MarketState.Set(e.city, e.key, st, e.time.ToLocalTime());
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
		private Dictionary<string, string> m_sea_shared = null;		// 마지막으로 알고 있는 상태(해역 이름 → 상태)
		private void report_sea_area() {
			bool is_first = (m_sea_shared == null);
			if (is_first) m_sea_shared = new Dictionary<string, string>();
			foreach (sea_area.sea_area_once g in m_db.SeaArea.groups) {
				if (String.IsNullOrEmpty(g.name)) continue;
				string now = g.type_str, old;
				if (m_sea_shared.TryGetValue(g.name, out old) && (old == now)) continue;
				m_sea_shared[g.name] = now;
				if (is_first) continue;
				m_discord.Report(discord_share.KIND_SEA, GvoWorldInfo.GetServerString(m_lib.setting.server), g.name, "", now, true);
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
			m_db.World.SetServerAndCountry(m_lib.setting.server, m_lib.setting.country);
			m_item_window.RefreshList();
			m_lib.device.SetMustDrawFlag();
		}
		private void set_tax_rate(int rate) {
			m_lib.setting.tax_rate = rate;
			apply_tax_rate();
			m_db.World.SetServerAndCountry(m_lib.setting.server, m_lib.setting.country);
			m_item_window.RefreshList();		// 목록을 다시 만든다
			m_lib.device.SetMustDrawFlag();
		}
		// 교역품 구입 창에서 읽은 줄을 지금 도시의 교역소 품목과 맞춰 시세로 기록한다.
		// 이름은 짧으면 글자 인식이 빠뜨리므로 가격으로도 맞춘다: 줄의 "가격 ÷ 시세"는 그 품목의 100% 가격에
		// 관세·회계가 곱해진 값이고, 이 배율은 한 창 안의 모든 줄이 같다.
		// 회계로 깎으면 배율이 내려간다. 그 도시에서 본 가장 큰 배율을 깎기 전의 것으로 보고 가격을 되돌려 적는다.
		private string m_buy_city = "";
		private double m_buy_ratio = 0;
		private void read_buy_rows(List<gvo_screen_reader.trade_row> rows) {
			if ((rows.Count > 0) && rows[0].is_sell) {
				read_sell_rows(rows);
				return;
			}
			GvoWorldInfo.Info info = m_db.World.FindInfo(m_game_city);
			string head = "구입 창 " + rows.Count.ToString() + "줄 읽음 (" + DateTime.Now.ToString("HH:mm:ss") + "): ";
			int matched = (info != null) ? match_buy_rows(info, rows, true) : 0;
			if (matched > 0) {
				gvo_screen_reader.SetTradeStatus(head + info.Name + " 의 품목 " + matched.ToString() + "개를 기록");
				add_toast(info.Name + " 구입 시세 " + matched.ToString() + "개를 읽었습니다", TOAST_PRICE);
				return;
			}
			// 도시를 모르거나(구입 창이 도시 이름 줄을 가린다) 맞지 않으면, 줄이 가장 많이 맞는 도시를 찾는다.
			// 세 줄 이상 맞고 그런 도시가 하나뿐일 때만 쓴다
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
			add_toast(best.Name + " 구입 시세 " + best_n.ToString() + "개를 읽었습니다", TOAST_PRICE);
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
			m_db.MarketState.Set(info.Name, category, st);
			add_toast(info.Name + " " + category + " " + market_state.GetName(st), TOAST_STATE);
			m_lib.device.SetMustDrawFlag();
			if (m_lib.setting.discord_enable && (m_discord != null)) {
				m_discord.Report(discord_share.KIND_MARKET, GvoWorldInfo.GetServerString(m_lib.setting.server), info.Name, category, market_state.GetName(st));
			}
		}
		// 매각 창의 줄. 이름이 교역품 이름으로 읽힌 줄만 기록한다(가격으로는 어느 품목인지 알 수 없다).
		// 도시는 창을 열기 전에 읽은 도시다(매각 창이 도시 이름 줄을 가린다)
		private string[] m_trade_names = null;
		private void read_sell_rows(List<gvo_screen_reader.trade_row> rows) {
			string head = "매각 창 " + rows.Count.ToString() + "줄 읽음 (" + DateTime.Now.ToString("HH:mm:ss") + "): ";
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
				if (r.name == "") continue;
				string item = gvo_screen_reader.MatchName(r.name, m_trade_names);
				if (item == null) continue;
				report_price(info.Name, item, true, r.price, r.percent, (market_price.trend)r.trend);
				text += ((n > 0) ? ", " : "") + item + " " + r.percent.ToString() + "%";
				n++;
			}
			gvo_screen_reader.SetTradeStatus(head + ((n > 0) ? info.Name + " 의 품목 " + n.ToString() + "개를 기록" : "이름을 읽은 줄이 없음"));
			if (n > 0) {
				add_toast(info.Name + " 매각 시세: " + text, TOAST_PRICE);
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
		private const int TOAST_WHERE = 1, TOAST_DOMAIN = 2, TOAST_PRICE = 4, TOAST_STATE = 8, TOAST_BUILD = 16, TOAST_SHARED = 32, TOAST_SEA = 64;
		private const int TOAST_ALWAYS = -1;		// 알림을 꺼 두어도 띄운다(사용자가 맞춰 둔 타이머)
		private void add_toast(string text, int kind = 0) {
			if ((kind != TOAST_ALWAYS) && !m_lib.setting.show_toast) return;
			if ((kind > 0) && ((m_lib.setting.toast_mask & kind) == 0)) return;
			// 어느 서버의 일인지 함께 적는다(서버 설정이 틀렸으면 여기서 알아챈다. 사용자 요청 2026-12-25)
			text = "[" + GvoWorldInfo.GetServerString(m_lib.setting.server) + "] " + text;
			DateTime last;
			if (m_toast_last.TryGetValue(text, out last) && ((DateTime.Now - last).TotalSeconds < 60)) return;
			m_toast_last[text] = DateTime.Now;
			toast t = new toast();
			t.text = text;
			t.time = DateTime.Now;
			m_toasts.Add(t);
			if (m_toasts.Count > 4) m_toasts.RemoveAt(0);
			m_lib.device.SetMustDrawFlag();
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
					m_db.MarketPrice.RemoveSource(f.Key);		// 잘못 들어온 시세는 지우고 아래에서 다시 받는다
					is_changed = true;
				}
				if (!is_changed) return;
				if (m_discord != null) m_discord.Requeue();
				m_item_window.RefreshList();
				m_lib.device.SetMustDrawFlag();
			}
		}
		// 서버와 지금 있는 곳(도시, 바다에서는 해역). 게임 화면에서 읽은 값이고 오른쪽 아래 정보 창에 나온다
		private string m_where_sea = "";
		private string get_where_text() {
			string where = "";
			if (m_myship_info.capture_sucess) where = m_db.GameInfo.GetSeaRegionName(m_myship_info.pos) ?? "";
			// 측량 좌표는 읽혔다 안 읽혔다 한다. 잠깐 못 읽었다고 글을 지우면 깜빡인다(사용자 지적 2026-12-26).
			// 새 값(다른 해역, 또는 도시 이름 줄)이 들어올 때까지 마지막 값을 그대로 둔다(사용자 결정 2026-12-26: 빈 값은 기존 값 유지)
			if (where != "") {
				m_where_sea = where;
			} else if (m_where_sea != "") {
				where = m_where_sea;
			}
			// 색으로 종류를 구분한다(사용자 요청 2026-12-26): 바다 하늘색, 도시 흰색, 상륙지·교외 등 주황
			if (where != "") {
				m_info_windows.WhereColor = Color.FromArgb(255, 130, 200, 255);
				return where;
			}
			where = m_game_city;
			GvoWorldInfo.Info here = (where != "") ? m_db.World.FindInfo(where) : null;
			bool is_city = (here == null) || (here.InfoType == GvoWorldInfo.InfoType.City) || (here.InfoType == GvoWorldInfo.InfoType.InlandCity)
							|| (here.InfoType == GvoWorldInfo.InfoType.GuildCity) || (here.InfoType == GvoWorldInfo.InfoType.VirtualCity);
			m_info_windows.WhereColor = is_city ? Color.White : Color.FromArgb(255, 255, 180, 90);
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
			double back = (best_ratio < m_buy_ratio - 0.01) ? m_buy_ratio / best_ratio : 1;		// 깎은 값이면 되돌린다
			// 관세가 붙는 도시면 "기본 가격보다 얼마 더 내는가"가 내 관세율이다(깎기 전의 배율로)
			if (info.IsTax && (m_buy_ratio > 0.99) && (m_buy_ratio < 1.25)) {
				int seen = Math.Max(0, (int)Math.Round((m_buy_ratio - 1) * 1000));
				if (seen != m_lib.setting.tax_rate_seen) {
					m_lib.setting.tax_rate_seen = seen;
					apply_tax_rate();
					m_db.World.SetServerAndCountry(m_lib.setting.server, m_lib.setting.country);
				}
			}
			// 가격 자료가 없는 품목: 이름이 읽혔으면 시세를 기록하고, 본 값에서 100% 가격을 구해 채운다
			for (int i = 0; (i < rows.Count) && (no_price.Count > 0); i++) {
				if ((best_match[i] >= 0) || (rows[i].name == "")) continue;
				string np = gvo_screen_reader.MatchName(rows[i].name, no_price.ToArray());
				if (np == null) continue;
				int price = (int)Math.Round(rows[i].price * back);
				report_price(info.Name, np, false, price, rows[i].percent, (market_price.trend)rows[i].trend);
				m_db.LearnedPrice.Set(info, np, (int)Math.Round(price * 100.0 / rows[i].percent / m_buy_ratio));
			}
			for (int i = 0; i < rows.Count; i++) {
				if (best_match[i] < 0) continue;
				report_price(info.Name, names[best_match[i]], false, (int)Math.Round(rows[i].price * back), rows[i].percent, (market_price.trend)rows[i].trend);
			}
			m_item_window.RefreshList();
			m_lib.device.SetMustDrawFlag();
			return best_count;
		}
		// 내가 읽은 시세를 기록하고 공유에 넣는다(화면 읽기가 부른다)
		private void report_price(string city, string item, bool is_sell, int price, int percent, market_price.trend tr) {
			string country = GvoWorldInfo.GetCountryString(m_lib.setting.country);
			m_db.MarketPrice.Set(city, item, is_sell, price, percent, tr, DateTime.Now, "", country);
			if (!m_lib.setting.discord_enable || (m_discord == null)) return;
			m_discord.Report(discord_share.KIND_PRICE, GvoWorldInfo.GetServerString(m_lib.setting.server), city, item + "|" + (is_sell ? "매각" : "매입"),
								market_price.ToShareValue(price, percent, tr, country));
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
				if (linked.StartsWith("설정:")) {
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
				} else if (linked.StartsWith("항해:")) {
					// "항해:퀘스트 이름" 은 그 퀘스트의 항해 계획(지금 고른 도시에서 출발). "항해:넣기" 는 장소 넣기 창(화면 확인용)
					string q = linked.Substring(3);
					if (q == "넣기") ShowVoyagePlaces();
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
					else ShowWatchItems();
				} else if (linked.StartsWith("시세:")) {
					// "시세:품목" 은 그 품목의 시세를 지도에 말풍선으로(화면 확인용)
					show_price_bubbles(linked.Substring(3));
				} else if (linked.StartsWith("지도:")) {
					// "지도:장소" 는 그 장소의 필드·던전 지도 창
					ShowFieldMaps(linked.Substring(3));
				} else if (linked.StartsWith("백과:")) {
					// "백과:묶음" 은 관리 창의 백과사전
					ShowLinked("");
					m_game_info_form.ShowDict(linked.Substring(3));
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
					if (linked.StartsWith("보기:세계")) m_lib.setting.world_tab = linked.Contains("1") ? 1 : linked.Contains("2") ? 2 : linked.Contains("3") ? 3 : 0;
					if (linked == "보기:이벤트적기") event_edit_form.Edit(this, m_db.Events, null);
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
					+ "왼쪽 아래 상태 줄이 초록색(항로 기록 중)이면 정상입니다.\n\n"
					+ "■ 지도\n"
					+ "끌어서 이동, 마우스 휠로 확대·축소합니다.\n"
					+ "도시를 누르면 왼쪽 창에 파는 물건과 정보가 나옵니다.\n"
					+ (m_lib.setting.compatible_windows_rclick
						? "지도를 우클릭하면 메모 아이콘 등의 메뉴가 열립니다.\n\n"
						: "지도를 Ctrl+우클릭하면 메모 아이콘 등의 메뉴가 열립니다.\n(설정에서 그냥 우클릭으로 바꿀 수 있습니다)\n\n")
					+ "■ 왼쪽 아래 단추\n"
					+ "검색, 항로 목록, 내 배 따라가기, 표시 항목, 설정\n\n"
					+ "이 안내는 한 번만 나옵니다.",
					def.WINDOW_TITLE, MessageBoxButtons.OK, MessageBoxIcon.Information);
			}

			// 본인 배의 위치 등 갱신
			m_myship_info.Update();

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
			m_db.World.SetServerAndCountry(m_lib.setting.server, m_lib.setting.country);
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
				alerts = m_db.Events.TakeAlerts();
				if (alerts != null) foreach (string a in alerts) add_toast(a, TOAST_ALWAYS);
			}
			update_voyage();
			update_route_plan();
			if (m_db.BuildShipCounter.TakeJustDone()) add_toast("조선 완성: " + m_lib.setting.build_ship_name + " - 조선소에서 배를 받으세요", TOAST_BUILD);		// 손으로 시작한 조선도 알린다
				m_info_windows.WhereText = get_where_text();
			m_info_windows.WhereServer = GvoWorldInfo.GetServerShortString(m_lib.setting.server);
			m_info_windows.Update(m_select_pos, m_old_mouse_pos);
			// 관심 품목의 시세(키를 뗐는지도 본다)
			m_watch_prices.Update();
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
			m_myship_info.Draw();

			// 장소
			m_spot.Draw();
			// 품목 시세의 말풍선
			m_route_planner.Draw();
			draw_route_guide();
			m_watch_prices.Draw();
			m_price_bubbles.Draw();
			m_route_planner.DrawMarks();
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
			report_domain(m_item_window.info.Name, country, true);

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
		 출발지는 정해 둔 곳, 내 배의 측량 좌표, 게임 화면에서 읽은 도시, 마지막에 들른 곳, 왼쪽 창에 열린 장소 순이다
		---------------------------------------------------------------------------*/
		public voyage_plan Voyage { get { return m_voyage; } }
		public bool IsRouteBusy { get { return m_route_planner.IsBusy; } }
		public string VoyageFrom { get { return m_voyage_from; } }		// 지금 그린 항로의 출발지
		private string m_voyage_from = "내 배";
		private string m_voyage_key = "";
		private List<voyage_plan.stop> m_voyage_ports = new List<voyage_plan.stop>();
		private GvoWorldInfo.Info m_voyage_place;		// 지도 메뉴를 띄운 자리의 장소
		// 바다가 아니라 도시에 있으면 그 이름
		private string town_name { get { return (m_where_sea == "") ? m_game_city : ""; } }

		private bool get_route_start(out Point pos, out string name) {
			pos = Point.Empty;
			name = "";
			if (m_voyage.Start != null) { pos = m_voyage.Start.port_pos; name = m_voyage.Start.port; return true; }
			GvoWorldInfo.Info info = m_db.World.FindInfo(town_name);
			if ((info == null) && m_myship_info.is_analized_pos) { pos = m_myship_info.pos; name = "내 배"; return true; }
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
		public void ShowVoyagePlaces() {
			using (voyage_place_form dlg = new voyage_place_form(m_db, delegate(voyage_place_form.role role, GvoWorldInfo.Info i) { set_voyage(role, m_voyage.Make(i)); })) dlg.ShowDialog(this);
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
			add_toast("퀘스트를 고르고 오른쪽 위의 \"이 퀘스트로 항해 계획 만들기\"를 누르거나 우클릭하세요");
		}
		// 퀘스트의 끝냄(백과사전의 체크 상자와 같은 기록)
		static private string voyage_done_kind(string kind) { return (kind == voyage_plan.KIND_MAP) ? "서고 지도" : "퀘스트"; }
		public bool IsVoyageQuestDone(string kind, string name) { return m_db.GameInfo.IsDoneName(voyage_done_kind(kind), name); }
		public void SetVoyageQuestDone(string kind, string name) {
			m_db.GameInfo.SetDoneName(voyage_done_kind(kind), name, true);
			m_db.GameInfo.SaveDone();
			UpdateGameInfoDone();
			m_item_window.RefreshList();
			add_toast("끝낸 것으로 표시: 「" + name + "」");
		}
		public void CenterMap(Point gpos) {
			m_lib.setting.centering_gpos = gpos;
			m_lib.setting.req_centering_gpos.Request();
		}
		// 앞의 곳에서 이곳까지의 뱃길. 모르거나 배로 가지 않으면 -1
		public float GetVoyageLeg(voyage_plan.stop s) {
			int i = m_voyage_ports.IndexOf(s);
			return (i < 0) ? -1 : (i > 0) ? m_route_planner.GetRestLength(i - 1) : m_route_planner.Length;
		}
		// 계획이나 있는 도시가 바뀌었으면 항로를 다시 계산한다
		private void update_voyage() {
			string town = town_name;
			string msg = m_voyage.Update(town, m_where_sea, m_myship_info.pos, m_myship_info.capture_sucess, m_lib.setting.read_game_screen);
			if (msg != null) add_toast(msg, TOAST_ALWAYS);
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
			m_route_alert_next = -1;
			m_lib.device.SetMustDrawFlag();
			if (ports.Count == 0) return;
			route_option opt = new route_option(m_db, m_lib.setting.route_mode, m_lib.setting.route_avoid);
			if (has_from) m_route_planner.Plan(from, from_name, ports[0].port_pos, ports[0].port, !is_same_plan, opt);
			m_route_replan_time = DateTime.Now;
			m_route_planner.PlanRest(ports.ConvertAll<Point>(delegate(voyage_plan.stop s) { return s.port_pos; }), opt);
		}
		// 추천 항로의 기준을 바꾼다(항해 화면)
		public void SetRouteOption(int mode, bool is_avoid) {
			m_lib.setting.route_mode = mode;
			m_lib.setting.route_avoid = is_avoid;
			m_voyage_key = "";		// 다시 계산한다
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
				m_route_guide = next_stop.name + ": " + ((next_stop.note != "") ? next_stop.FirstNote : "도착") + ((after != null) ? "   (다음 " + after.name + ")" : "");
				return;
			}
			// 도시에 있으면 배 자리로 안내하지 않는다
			if (town_name != "") return;
			if (!m_route_planner.IsOn || !m_myship_info.is_analized_pos) return;
			// 다음 변침점: 배의 자리로 지금 있는 토막을 찾는다. 거리는 측량 좌표, 시간은 지금 속도로 어림한다
			int next;
			float dist, head_to, turn_to, off;
			bool is_goal;
			bool is_guide = m_route_planner.GetGuide(m_myship_info.pos, out next, out dist, out head_to, out turn_to, out off, out is_goal);
			if (m_voyage.Start != null) {
				// 출발지를 정해 둔 계획은 배가 그 항로에 들어오면 그때부터 내 배에서 출발한다(사용자 지적 2026-12-31: 실제 위치로 다시 계산해야 한다).
				// 배가 다른 곳에 있으면 미리 세우는 계획이므로 그대로 둔다
				if (!is_guide || (off > ROUTE_JOIN_MAX) || !m_myship_info.capture_sucess) return;
				add_toast("배가 " + m_voyage.Start.name + "에서 출발하는 항로에 들어와 이제 내 배의 위치로 안내합니다", TOAST_ALWAYS);
				m_voyage.SetStart(null);
				return;
			}
			if (is_guide) {
				float speed = m_db.SpeedCalculator.speed_map;		// 초당 측량 좌표
				float sec = (speed > 0.2f) ? dist / speed : -1;
				m_route_guide = (is_goal ? ((m_voyage_ports.Count > 1) ? "중계지 " : "목적지 ") + m_route_planner.Destination : "다음 변침") + "  " + head_to.ToString("0") + "° 쪽  거리 " + dist.ToString("#,0")
								+ ((sec >= 0) ? "  약 " + ((sec >= 90) ? (sec / 60).ToString("0.0") + "일" : sec.ToString("0") + "초") : "")
								+ (is_goal ? "" : "  →  " + turn_to.ToString("0") + "° 로 변침");
				// 변침점이 가까우면 한 번 알린다
				if (!is_goal && (sec >= 0) && (sec < 12) && (m_route_alert_next != next)) {
					m_route_alert_next = next;
					add_toast("곧 변침: " + turn_to.ToString("0") + "° 로 (약 " + sec.ToString("0") + "초 뒤)");
				}
			}
			// 실제 항해가 추천과 달라지면 배 자리에서 다시 계산한다(사용자 요청 2026-12-27).
			// 벗어났으면 5초, 아니면 30초마다. 다시 계산하면 변침점 번호가 바뀌므로 알림 기억도 지운다
			double since = (DateTime.Now - m_route_replan_time).TotalSeconds;
			bool is_off = is_guide && (off > ROUTE_OFF_MAX);
			// 바람을 보는 먼 항로는 계산이 몇 초 걸린다. 그만큼 드물게 한다
			if (since * 1000 < Math.Max(is_off ? 5000 : 30000, m_route_planner.LastMs * (is_off ? 4 : 20))) return;
			m_route_replan_time = DateTime.Now;
			if (is_off) m_route_alert_next = -1;
			m_route_planner.Plan(m_myship_info.pos, "내 배", m_route_planner.Goal, m_route_planner.Destination, false,
				new route_option(m_db, m_lib.setting.route_mode, m_lib.setting.route_avoid));
		}
		private const float ROUTE_OFF_MAX = 40;		// 항로에서 이만큼(측량 좌표) 벗어나면 다시 계산한다
		private const float ROUTE_JOIN_MAX = 60;	// 출발지를 정해 둔 항로에 이만큼 가까이 오면 항해를 시작한 것으로 본다
		private string m_route_guide = "";			// 지도 위에 적는 안내 한 줄
		public string RouteGuide { get { return m_route_guide ?? ""; } }
		private int m_route_alert_next = -1;

		// 추천 항로의 안내 한 줄(지도 위 가운데)
		private void draw_route_guide() {
			if (String.IsNullOrEmpty(m_route_guide)) return;
			float dpi = Useful.GetDpiRatio();
			Rectangle size = m_lib.device.MeasureText(font_type.ui, m_route_guide, Color.Black);
			float pad = 6 * dpi;
			float w = size.Width + pad * 2, h = size.Height + pad;
			float x = (m_lib.device.client_size.X - w) / 2, y = 8 * dpi;
			m_lib.device.DrawFillRect(new Vector3(x - dpi, y - dpi, 0.1f), new Vector2(w + dpi * 2, h + dpi * 2), route_planner.GetColor(m_lib.setting.route_color, 0, 1f));
			m_lib.device.DrawFillRect(new Vector3(x, y, 0.1f), new Vector2(w, h), unchecked((int)0xF0FFFFFF));
			m_lib.device.DrawText(font_type.ui, m_route_guide, (int)(x + pad), (int)(y + pad / 2 - 1), Color.FromArgb(255, 20, 20, 20));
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
			if (res == null) add_toast("살 품목이 이미 " + watch_prices.MAX_BUYS.ToString() + "개입니다. 하나를 뺀 뒤에 넣어 주세요");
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
			if ((info == null) || (info.CulturalSphere == GvoWorldInfo.CulturalSphere.Unknown)) { add_toast("문화권을 모르는 장소입니다. 관심 품목 설정 창에서 문화권을 골라 넣어 주세요"); return; }
			bool? res = m_watch_prices.Toggle((int)info.CulturalSphere, item);
			string sphere = info.CulturalSphereStr;
			if (res == null) add_toast(sphere + " 문화권의 관심 품목이 이미 " + watch_prices.MAX_ITEMS.ToString() + "개입니다. 하나를 뺀 뒤에 넣어 주세요");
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
			if (m_price_bubbles.TotalCount == 0) add_toast(item + ": 시세를 아는 도시가 없습니다 (게임 화면에서 읽거나 공유받은 시세만 나옵니다)");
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
			build_ship_form.StartOrResetBuildShip(this, m_db);
		}

		private void reset_interest_menu_Click(object sender, EventArgs e) {
			build_ship_form.ResetInterest(this, m_db);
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
		private void do_setting_dlg(setting_form2.tab_index page) {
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
				if (dlg.ShowDialog(this) == DialogResult.OK) {
					// 설정 항목을 반영시킨다
					UpdateSettings(dlg);
				}
			}
		}

		/*-------------------------------------------------------------------------
		 설정 내용을 갱신한다
		---------------------------------------------------------------------------*/
		public void UpdateSettings(setting_form2 dlg) {
			m_lib.setting.Clone(dlg.setting);
			// 창의 목록을 그대로 넘기면 "적용" 뒤에 창에서 고친 것이 취소해도 남는다. 사본을 넘긴다
			m_lib.KeyAssignManager.List = dlg.KeyAssignList.DeepClone();
			// 범례에서 고른 발견물·퀘스트 분류. 지도를 바꿨어도 창이 그 지도의 상태로 맞춰 두었다
			dlg.ApplyGameInfo(m_db.GameInfo);
			m_view_map = m_lib.setting.map;
			if ((m_game_info_form != null) && !m_game_info_form.IsDisposed) m_game_info_form.UpdateVisible();
			m_lib.device.SetMustDrawFlag();
			// 관세율·나라가 바뀌었을 수 있다
			apply_tax_rate();
			m_db.World.SetServerAndCountry(m_lib.setting.server, m_lib.setting.country);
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
