/*-------------------------------------------------------------------------

 설정항목

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;

using Utility;
using Utility.Ini;

/*-------------------------------------------------------------------------
 
---------------------------------------------------------------------------*/
namespace gvtrademap_cs
{
	// 지도
	// Map1, Map2 는 기본 지도. Map3 이후는 map\worldmap_N.png 를 넣었을 때만 사용할 수 있다
	// ini 에는 번호로 저장되므로 순서를 바꾸지 말 것
	public enum MapIndex{
		Map1,				// 맵 1번 (worldmap_r.png)
		Map2,				// 맵 2번 (worldmap_c.png)
		Map3,
		Map4,
		Map5,
		Map6,
		Map7,
		Map8,
		Map9,
		Map10,
		Max
	};
	public enum MapIcon{
		Big,				// 큰 아이콘
		Small,              // 작은 아이콘
        CityAndShore,       // 도시와 1차필드만
		OnlyBigCity,		// 대도시 (소아이콘)
        Hide,
		OnlyCity,			// 도시만 (작은 아이콘). ini 의 값이 밀리지 않게 끝에 둔다
	};
	public enum MapDrawNames{
		Draw,			   // 도시명, 해역명, 전체 상륙지명 그리기
        CityAndShore,      // 도시와 해역명, 1차필드까지만
		OnlyCity,          // 도시와 해역명 그리기
		OnlyBigCity,       // 조합도시 그리기
		Hide,			   // 명칭을 그리지 않음
	};
	// 화면캡처간격
	public enum CaptureIntervalIndex{
		Per500ms,		// 0.5초에1회
		Per1000ms,		// 1초에1회
		Per2000ms,		// 2초에1회
		Per250ms,		// 0.25초에1회
	};
	// 위도, 경도그리기간격
	public enum TudeInterval{
		None,			// 없음
		Interval1000,	// 1000 단위
		Interval100,	// 100 단위
		OnlyPoints,		// 좌표값만
	};
	// 검색 필터
	public enum _find_filter{
		world_info,			// 도시 정보에서만
		item_database,		// 아이템 DB 에서만
		both,				// 양쪽 다
	};
	// 검색 필터 2
	public enum _find_filter2{
		name,				// 명칭 등에서
		type,				// 종류별로
	};
	// 검색 필터 3
	public enum _find_filter3{
		full_text_search,	// 전문 검색(부분 일치)
		full_match,			// 완전일치
		prefix_search,		// 앞부분일치
		suffix_search,		// 뒷부분일치
	};

	// 표시 항목 페이지
	public enum DrawSettingPage{
		WebIcons,		// @Web아이콘
		MemoIcons,		// 메모아이콘
		Accidents,		// 재해
		MyShipAngle,	// 예상선
	};
	// @Web icons
	[Flags]
	public enum DrawSettingWebIcons{
		wind				= 1<<0,
		accident_0			= 1<<1,
		accident_1			= 1<<2,
		accident_2			= 1<<3,
		accident_3			= 1<<4,
		accident_4			= 1<<5,
	};
	// Memo icons
	[Flags]
	public enum DrawSettingMemoIcons{
		wind				= 1<<0,
		memo_0				= 1<<1,
		memo_1				= 1<<2,
		memo_2				= 1<<3,
		memo_3				= 1<<4,
		memo_4				= 1<<5,
		memo_5				= 1<<6,
		memo_6				= 1<<7,
		memo_7				= 1<<8,
		memo_8				= 1<<9,
		memo_9				= 1<<10,
		memo_10				= 1<<11,
		memo_11				= 1<<12,
	};
	// accidents
	[Flags]
	public enum DrawSettingAccidents{
		accident_0			= 1<<0,
		accident_1			= 1<<1,
		accident_2			= 1<<2,
		accident_3			= 1<<3,
		accident_4			= 1<<4,
		accident_5			= 1<<5,
		accident_6			= 1<<6,
		accident_7			= 1<<7,
		accident_8			= 1<<8,
		accident_9			= 1<<9,
		accident_10			= 1<<10,
	};
	// myship_angle
	[Flags]
	public enum DrawSettingMyShipAngle{
		draw_0				= 1<<0,
		draw_1				= 1<<1,
	};
	public enum SSFormat{
		Bmp,
		Png,
		Jpeg,
	};
	
	/*-------------------------------------------------------------------------
	 
	---------------------------------------------------------------------------*/
	public class GlobalSettings : IIniSaveLoad
	{
		// 항로도 보관 개수의 초기값
		private const int				DEF_SEAROUTES_GROUP_MAX			= 20;
		private const int				DEF_TRASH_SEAROUTES_GROUP_MAX	= 10000;	// 사용자 결정 2026-12-27: 200 → 10000. 쌓인 항로도로 추천 항로를 다듬으려면 많이 남아야 한다
		private const int				OLD_TRASH_SEAROUTES_GROUP_MAX	= 200;		// 옛 기본값. ini 에 이 값이 있으면 새 기본값으로 올린다
		// 지도 이름의 글자 높이 범위
		public const int				MAP_NAME_SIZE_MIN				= 8;
		public const int				MAP_NAME_SIZE_MAX				= 40;

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		// 윈도우 위치와 크기
		private Point					m_window_location;			// 윈도우위치
		private Size					m_window_size;				// 윈도우사이즈

		private Point					m_find_window_location;		// 검색윈도우위치
		private Size					m_find_window_size;			// 검색윈도우사이즈
		private bool					m_find_window_visible;		// 표시 중일 때 true
	
		private Point					m_sea_routes_window_location;	// 항로목록윈도우위치
		private Size					m_sea_routes_window_size;		// 항로목록윈도우사이즈
		private bool					m_sea_routes_window_visible;	// 항로 목록 표시 중일 때 true

		private	bool					m_save_searoutes;			// 항로기록
		private bool					m_draw_share_routes;		// 항로공유
		private bool					m_draw_icons;				// 메모아이콘그리기
		private bool					m_draw_sea_routes;			// 항로도그리기
		private int						m_draw_popup_day_interval;	// 말풍선표시간격
		private bool					m_draw_accident;			// 재해그리기
		private bool					m_draw_place_links;			// 장소 사이의 연결선 그리기
		private bool					m_map_draw_sea_names;		// 해역 이름과 풍향 그리기
		private string[]				m_map_views;				// 지도 그림별 표시 상태(map_view.Capture 의 글)
		private int						m_tax_rate			= -1;	// 관세율(0.1% 단위). -1 이면 자동(구입 창에서 본 값, 없으면 국가 순위)
		private int						m_tax_rate_seen		= -1;	// 다른 나라 동맹항의 구입 창에서 실제로 본 관세율(0.1% 단위). -1 이면 아직 못 봄
		public int	tax_rate_seen{				get{	return m_tax_rate_seen;		}	set{	m_tax_rate_seen	= value;	}}
		private bool					m_read_game_screen;			// 게임 화면에서 도시·동맹국을 읽는가
		private bool					m_show_toast		= false;	// 읽거나 받은 것을 지도 아래에 잠깐 알리는가
		private bool					m_show_where		= true;	// 오른쪽 아래에 서버와 지금 있는 곳(도시·해역)을 쓰는가
		// 이자일수를 보이는가(사용자 결정 2026-12-31: 기본은 감춘다)
		public bool	show_interest	= false;
		public bool	show_where{					get{	return m_show_where;	}	set{	m_show_where	= value;	}}
		// 알림으로 띄울 것(비트: 1 있는 곳, 2 동맹국, 4 시세, 8 폭락·폭등, 16 조선, 32 공유받은 것. 사용자 요청 2026-12-26)
		private int						m_toast_mask		= 255;
		public int toast_mask{					get{	return m_toast_mask;	}	set{	m_toast_mask	= value;	}}
		public bool	show_toast{					get{	return m_show_toast;	}	set{	m_show_toast	= value;	}}
		// 게임 화면에서 읽어 반영할 것(화면 읽기를 켰을 때)
		private bool					m_read_domain	= true, m_read_price	= true, m_read_state	= true, m_read_build	= true;
		public bool	read_domain{				get{	return m_read_domain;	}	set{	m_read_domain	= value;	}}	// 동맹국·내 나라
		public bool	read_price{					get{	return m_read_price;	}	set{	m_read_price	= value;	}}	// 교역소 시세
		public bool	read_build{					get{	return m_read_build;	}	set{	m_read_build	= value;	}}	// 조선(주문·진수)
		public bool	read_sea{					get;	set;	}	= true;		// 해역 변동(채팅 창의 글)
		// 게임 창 위의 HUD(사용자 요청 2026-12-31). hud_place 는 1P·2P 의 자리(게임 화면에 대한 왼쪽·위의 비율)
		public bool		show_hud{				get;	set;	}	= true;
		public bool		hud_sky{				get;	set;	}	= true;		// 바다에서 화면 위쪽에 지금의 방위각을 띄운다
		public bool		hud_turn{				get;	set;	}	= true;		// 변침할 때 배를 중심으로 각도를 띄운다
		public string	follow_state{			get;	set;	}	= "";	// 따라가는 중인 게임 창 "창/켠 때>상대;…". 앱을 다시 켜도 함대가 이어지게
		public string	first_client{			get;	set;	}	= "";	// 사용자가 1P 로 정한 게임 창(gvo_clients.Pinned)
		public int		fleet_mode{				get;	set;	}	= 0;		// 두 배를 함대로 보는가. 0 저절로, 1 늘, 2 보지 않음
		public PointF[]	hud_place	= new PointF[]{ game_hud.DEFAULT_PLACE, game_hud.DEFAULT_PLACE };
		public string	char_main{				get;	set;	}	= "";		// 옛 판의 주 캐릭터. 명단(char_list)을 처음 만들 때만 읽는다
		public readonly GvoWorldInfo.Server[]	old_server	= new GvoWorldInfo.Server[2];		// 옛 판의 두 캐릭터의 서버·국가. 명단을 처음 만들 때만 쓴다
		public readonly GvoWorldInfo.Country[]	old_country	= new GvoWorldInfo.Country[2];
		public string	char_sub{				get;	set;	}	= "";		// 부 캐릭터(2P)의 이름
		// 1P·2P 의 서버와 국가(사용자 요청 2026-12-31). server·country 는 지금 쓰는 캐릭터의 값이다(메인 창의 apply_char_profile)
		public bool	read_state{					get{	return m_read_state;	}	set{	m_read_state	= value;	}}	// 폭락·폭등
		private bool					m_discord_enable;			// 디스코드 공유
		private string					m_discord_server_fix	= "";	// 올린 사람의 서버 고치기("ID=서버;ID=제외". 내 PC 에서만 쓴다)
		private string					m_discord_user_id	= "";	// 공유에 붙는 내 ID(이름 대신 쓰는 무작위 값. 처음 쓸 때 만든다)
		private string					m_discord_webhook	= "";	// 웹후크 주소(ini 에는 Windows 계정으로 암호화해 둔다)
		private bool					m_discord_post_text	= true;	// 바뀐 내용을 채널에 글로도 올린다
		private bool					m_discord_send		= true;	// 내가 읽은 것을 보낸다(끄면 받기만)
		private bool					m_discord_receive	= true;	// 다른 사람이 올린 것을 받아 반영한다
		private bool					m_discord_auto		= true;	// 읽는 대로 보낸다(끄면 "지금 보내기"를 누를 때만)
		private bool					m_show_spot_list;			// 장소 표시 때 장소 목록 창을 띄우는가(기본은 띄우지 않는다)
		public int	left_view{					get;	set;	}	// 왼쪽 창에 볼 것(item_window.VIEW_*)
		public int	board_open{					get;	set;	}	// 항해·세계 화면에서 "더 보기"를 누른 묶음(비트)
		public int	board_fold{					get;	set;	}	// 항해·세계 화면에서 접은 묶음(비트)
		public int	board_fold_culture{			get;	set;	}	// 세계 화면의 "비싸게 팔 곳"에서 접은 문화권(비트)
		public int	world_sort{					get;	set;	}	// 세계 화면의 정렬(board_window.sort * 2 + 거꾸로)
		public int	nanban_region{				get;	set;	}	// 남만무역 탭에서 보는 지역(nanban_trade.Regions 의 번호)
		public string	world_era{				get;	set;	}	= "";		// 월드 클락: "서버=세기-기@바꾼 때(ticks);…"
		public int	route_mode{					get;	set;	}	// 추천 항로의 기준(route_option)
		public bool	route_avoid{				get;	set;	}	// 유해 회피
		public int	route_rides{				get;	set;	}	= 7;	// 항해 계획에서 쓸 지름길(voyage_rides.KINDS 의 비트. 캐러밴은 랭크 8 부터라 처음에는 끈다)
		public int	route_cargo{				get;	set;	}	// 실은 교역품(voyage_rides.CARGOS)
		public bool	route_timed{				get;	set;	}	// 기한 있는 퀘스트 중(철도·운하를 못 쓴다)
		public int	route_knot{					get;	set;	}	// 지름길을 고를 때의 배의 속도(kt). 0 은 지난 항해의 평균
		public int	route_ride_sec{				get;	set;	}	= 60;	// 지름길 하나를 갈아타는 데 걸리는 시간(초)
		public bool	route_poseidon{				get;	set;	}	// 포세이돈의 가호를 쓴다(교역품을 싣고 운하·마차)
		public int	treasure_filter{			get;	set;	}	= 0;	// 가진 보물지도에서 볼 것(0 모두, 1 발견물 있음, 2 발견물 없음)
		public bool	treasure_new{			get;	set;	}	= false;	// 이미 찾은 발견물의 지도는 뺀다
		public int	sail_tab{				get;	set;	}	= 0;	// 항해 화면의 탭(board_window.SAIL_TABS)
		public int	relic_kind{				get;	set;	}	= 0;	// 렐릭·레거시 탭에서 볼 것(0 렐릭, 1 레거시)
		public bool	relic_new{				get;	set;	}	= false;	// 이미 찾은 렐릭·레거시는 뺀다
		public bool	route_order{				get;	set;	}	= true;	// 항해 계획에 넣을 때 들르는 순서를 저절로 정한다
		public bool	route_quest{				get;	set;	}	= true;	// 게임에서 받은 퀘스트를 항해 계획에 넣는다
		// 화면(왼쪽 창의 세계, 지도의 시세·해역·동맹국)에 보는 서버(사용자 결정 2027-01-01).
		// 평소에는 1P 의 서버(view_auto. 메인 창이 넣는다)이고, 사용자가 고르면(view_lock) 그것으로 고정된다
		public GvoWorldInfo.Server	view_lock	= GvoWorldInfo.Server.Unknown, view_auto = GvoWorldInfo.Server.Unknown;
		public GvoWorldInfo.Server ViewServer{	get{	return (view_lock != GvoWorldInfo.Server.Unknown)? view_lock: (view_auto != GvoWorldInfo.Server.Unknown)? view_auto: (server != GvoWorldInfo.Server.Unknown)? server: GvoWorldInfo.Server.Helene;	}}
		public int	world_tab{					get;	set;	}	// 세계 화면의 탭(board_window.TABS)
		public int	world_top{				get;	set;	}	= 3;	// 세계 화면: 품목마다 보일 도시 수
		public int	world_state_rows{				get;	set;	}	= 5;	// 세계 화면: 폭락·폭등을 접어 보일 줄 수
		public int	world_buy_rows{				get;	set;	}	= 10;	// 세계 화면: 싸게 살 곳을 접어 보일 줄 수
		private bool					m_center_myship;			// 본인 배 중심으로 그리기
		private bool					m_draw_myship_angle;		// 예상선그리기
		private bool					m_draw_web_icons;			// @Web아이콘그리기

		// 대화상자 설정 항목
		private GvoWorldInfo.Server			m_server;					// 서버
		private GvoWorldInfo.Country			m_country;					// 자국
		private MapIndex				m_map_index;				// 지도
		private MapIcon				m_map_icon;					// 지도의 아이콘 크기
		private MapDrawNames			m_map_draw_names;			// 도시명 등을 그릴지 여부
		private string					m_share_group;				// 항로공유그룹명
		private string					m_share_group_myname;		// 항로공유표시명
		private int						m_searoutes_group_max;		// 기억해 둘 항로도의 최대 개수
		private int						m_trash_searoutes_group_max;	// 기억해 둘 휴지통 항로도의 최대 개수
		private bool					m_connect_network;			// 네트워크에 연결한다
		private bool					m_hook_mouse;				// 마우스의 앞으로/뒤로 버튼으로 스킬/도구 창을 연다
		private bool					m_windows_vista_aero;		// Aero모드
		private bool					m_enable_analize_log_chat;	// 재해 확인용으로 로그를 분석한다
		private bool					m_is_share_routes;			// 항로를 공유한다
		private CaptureIntervalIndex	m_capture_interval;			// 화면캡처간격
		private bool					m_connect_web_icon;			// @Web 아이콘을 다운로드한다
		private bool					m_compatible_windows_rclick;	// 우클릭 동작을 windows 호환으로 한다
		private TudeInterval			m_tude_interval;			// 위도, 경도그리기방법
		private bool					m_use_mixed_map;			// 항로도 즐겨찾기와 합성된 지도를 사용한다
		private bool					m_is_shown_first_guide;		// 첫 실행 안내를 보여 주었으면 true
		private bool					m_window_top_most;			// 윈도우를 항상 맨 앞에 표시한다
		private bool					m_enable_line_antialias;	// 선 그리기의 계단 현상을 줄인다
		private bool					m_enable_sea_routes_aplha;	// 활성화된 항로도 이외를 반투명으로 그린다
		private SSFormat				m_ss_format;				// 스크린샷의 기록 포맷
		private bool					m_remove_near_web_icons;	// 거리가 가깝고 종류가 같은 @Web 아이콘을 목록에서 삭제한다
		private bool					m_draw_capture_info;		// 캡처 상세를 그린다
		private bool					m_is_server_mode;			// TCP서버모드
		private int						m_port_index;				// 포트번호
		private bool					m_is_mixed_info_names;		// 도시명을 지도에 합성한다
		private int						m_minimum_draw_days;		// 그릴 최저 항해 일수
		private bool					m_enable_favorite_sea_routes_alpha;	// 즐겨찾기 항로도를 반투명으로 그린다
		private bool					m_draw_favorite_sea_routes_alpha_popup;	// 즐겨찾기 항로도의 재해 팝업을 그린다
		private	bool					m_debug_flag_show_potision;	// 정보 윈도우의 좌표를 지도 좌표계로 표시한다
		private bool					m_enable_dpi_scaling;	   // DPI 스케일링에 대응하는 척한다
		private string					m_map_name_font;			// 지도 이름의 글꼴. 빈 문자열은 기본 글꼴, 파일 이름이면 font 폴더의 파일
		private int						m_map_name_size;			// 지도 이름의 글자 높이(픽셀, 지도 배율 100% 일 때)
		private int						m_map_city_icon_size;		// 도시 아이콘의 크기(%)
		private int						m_map_name_zoom;			// 지도를 확대할 때 이름이 따라 커지는 정도(0~100%)
		private bool					m_map_name_bold;			// 지도 이름을 굵게

		// 표시 관계
		private string					m_select_info;				// 선택 중인 세계 정보
		private float					m_map_pos_x;				// 지도의 그리기 오프셋
		private float					m_map_pos_y;				// 지도의 그리기 오프셋
		private float					m_map_scale;				// 지도의 스케일

		// 윈도우상태
		private bool					m_is_item_window_normal_size;	// 통상 상태일 때 true
		private bool					m_is_setting_window_normal_size;	// 통상 상태일 때 true

		private bool					m_is_border_style_none;		// 윈도우 테두리를 표시하지 않을 때 true

		private UniqueString			m_find_strings;				// 검색 이력
		private _find_filter			m_find_filter;				// 검색 필터
		private _find_filter2			m_find_filter2;				// 검색 필터 2
		private _find_filter3			m_find_filter3;				// 검색 필터 3

		// 이자로부터의 경과 일수
		private int						m_interest_days;

		// 조선으로부터의 경과 일수
		private bool					m_force_show_build_ship;	// 조선 중이 아니어도 윈도우를 표시한다
		private bool					m_is_now_build_ship;		// 조선 중이면 true
		private string					m_build_ship_name;			// 선박명
		private int						m_build_ship_days;			// 조선중일수


		// 표시항목
		private DrawSettingWebIcons		m_draw_setting_web_icons;
		private DrawSettingMemoIcons		m_draw_setting_memo_icons;
		private DrawSettingAccidents		m_draw_setting_accidents;
		private DrawSettingMyShipAngle	m_draw_setting_myship_angle;
		private bool						m_draw_setting_myship_angle_with_speed_pos;
		private bool						m_draw_setting_myship_expect_pos;
		
		// 리퀘스트
		private RequestCtrl			m_req_screen_shot;			// 스크린샷
		private RequestCtrl			m_req_update_map;			// 지도 합성 리퀘스트

		private RequestCtrl			m_req_centering_gpos;		// 특정 게임 좌표를 센터링하는 리퀘스트
		private Point					m_centering_gpos;			// 센터링할 좌표

		private RequestCtrl			m_req_spot_item;			// 장소 리퀘스트
		private RequestCtrl			m_req_spot_item_changed;	// 장소 리퀘스트(대상 변경)

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public Point window_location{			get{	return m_window_location;			}
												set{	m_window_location	= value;		}}
		public Size window_size{				get{	return m_window_size;				}
												set{	m_window_size		= value;		}}
		public Point find_window_location{		get{	return m_find_window_location;		}
												set{	m_find_window_location	= value;	}}
		public Size find_window_size{			get{	return m_find_window_size;			}
												set{	m_find_window_size		= value;	}}
		public bool find_window_visible{		get{	return m_find_window_visible;		}
												set{	m_find_window_visible	= value;	}}

		public Point sea_routes_window_location{	get{	return m_sea_routes_window_location;	}
													set{	m_sea_routes_window_location	= value;	}}
		public Size sea_routes_window_size{		get{	return m_sea_routes_window_size;		}
												set{	m_sea_routes_window_size	= value;	}}
		public bool sea_routes_window_visible{	get{	return m_sea_routes_window_visible;		}
												set{	m_sea_routes_window_visible	= value;	}}
	
		public bool save_searoutes{				get{	return m_save_searoutes;			}
												set{	m_save_searoutes	= value;		}}
		public bool	draw_share_routes{			get{	return m_draw_share_routes;				}
												set{	m_draw_share_routes		= value;		}}
		public bool	draw_icons{					get{	return m_draw_icons;				}
												set{	m_draw_icons		= value;		}}
		public bool	draw_sea_routes{			get{	return m_draw_sea_routes;			}
												set{	m_draw_sea_routes	= value;		}}
		public int	draw_popup_day_interval{	get{	return m_draw_popup_day_interval;	}
												set{
													m_draw_popup_day_interval	= value;
													switch(m_draw_popup_day_interval){
													case 1:
													case 5:
														break;
													default:
														m_draw_popup_day_interval	= 0;	// 표시없음
														break;
													}
												}
											}
		public bool	discord_enable{				get{	return m_discord_enable;				}
												set{	m_discord_enable	= value;			}}
		public const string	SERVER_FIX_SKIP	= "제외";
		public string	discord_server_fix{		get{	return m_discord_server_fix;			}
												set{	m_discord_server_fix	= value ?? "";	}}
		// 그 사람이 올린 것을 어느 서버의 것으로 볼지. 정한 것이 없으면 ""
		public string GetServerFix(string who)
		{
			if(String.IsNullOrEmpty(who))	return "";
			foreach(string part in m_discord_server_fix.Split(';')){
				int	eq	= part.IndexOf('=');
				if((eq > 0) && (part.Substring(0, eq) == who))	return part.Substring(eq + 1);
			}
			return "";
		}
		public void SetServerFix(string who, string server)
		{
			if(String.IsNullOrEmpty(who) || (who.IndexOf('=') >= 0) || (who.IndexOf(';') >= 0))	return;
			string	r	= "";
			foreach(string part in m_discord_server_fix.Split(';')){
				int	eq	= part.IndexOf('=');
				if((eq > 0) && (part.Substring(0, eq) != who))	r	+= ((r != "")? ";": "") + part;
			}
			if(!String.IsNullOrEmpty(server))	r	+= ((r != "")? ";": "") + who + "=" + server;
			m_discord_server_fix	= r;
		}
		public string	discord_user_id{
			get{
				if(m_discord_user_id == "")	m_discord_user_id	= NewUserId();
				return m_discord_user_id;
			}
			set{	m_discord_user_id	= value ?? "";	}
		}
		// 캐릭터 이름이나 PC 정보와 무관한 무작위 6 글자
		static public string NewUserId()
		{
			byte[]	b	= new byte[4];
			using(System.Security.Cryptography.RNGCryptoServiceProvider rng = new System.Security.Cryptography.RNGCryptoServiceProvider()){
				rng.GetBytes(b);
			}
			return BitConverter.ToString(b).Replace("-", "").Substring(0, 6);
		}
		public string	discord_webhook{		get{	return m_discord_webhook;				}
												set{	m_discord_webhook	= value ?? "";		}}
		public bool	discord_post_text{			get{	return m_discord_post_text;				}
												set{	m_discord_post_text	= value;			}}
		public bool	discord_send{				get{	return m_discord_send;					}
												set{	m_discord_send	= value;				}}
		public bool	discord_receive{			get{	return m_discord_receive;				}
												set{	m_discord_receive	= value;			}}
		public bool	discord_auto{				get{	return m_discord_auto;					}
												set{	m_discord_auto	= value;				}}
		public int	tax_rate{					get{	return m_tax_rate;						}
												set{	m_tax_rate	= value;					}}
		public bool	read_game_screen{			get{	return m_read_game_screen;				}
												set{	m_read_game_screen	= value;			}}
		public bool	show_spot_list{				get{	return m_show_spot_list;				}
												set{	m_show_spot_list	= value;			}}
		public bool	draw_place_links{			get{	return m_draw_place_links;				}
												set{	m_draw_place_links	= value;			}}
		// 풍향 화살표 그리기(해역 이름과 따로 켜고 끈다)
		private bool					m_map_draw_wind	= true;
		private bool					m_map_big_badge	= false;
		private bool					m_map_flag_icon	= false;	// 도시 기호 대신 동맹국 국기
		public bool	map_flag_icon{				get{	return m_map_flag_icon;	}	set{	m_map_flag_icon	= value;	}}
		public bool	map_draw_wind{				get{	return m_map_draw_wind;	}	set{	m_map_draw_wind	= value;	}}
		public bool	map_big_badge{				get{	return m_map_big_badge;	}	set{	m_map_big_badge	= value;	}}
		public const int	DEF_ROUTE_COLOR	= 0xFF7A1A;
		public int	route_color{				get;	set;	}	= DEF_ROUTE_COLOR;	// 추천 항로의 색(0xRRGGBB)
		public int	route_clear{				get;	set;	}		// 추천 항로의 투명도(%, 0 이면 불투명)
		public bool	map_draw_sea_names{			get{	return m_map_draw_sea_names;			}
												set{	m_map_draw_sea_names	= value;		}}
		// 지도 그림별 표시 상태. 없으면 ""
		public string GetMapView(MapIndex map)
		{
			if((map < MapIndex.Map1) || (map >= MapIndex.Max))	return "";
			return m_map_views[(int)map] ?? "";
		}
		public void SetMapView(MapIndex map, string view)
		{
			if((map < MapIndex.Map1) || (map >= MapIndex.Max))	return;
			m_map_views[(int)map]	= view ?? "";
		}
		public bool	draw_accident{				get{	return m_draw_accident;					}
												set{	m_draw_accident		= value;			}}
		public bool	center_myship{				get{	return m_center_myship;					}
												set{	m_center_myship		= value;			}}
		public bool	draw_myship_angle{			get{	return m_draw_myship_angle;				}
												set{	m_draw_myship_angle	= value;			}}
		
		public MapIndex	map{				get{	return m_map_index;						}
												set{	m_map_index	= value;					}}
		public MapIcon	map_icon{				get{	return m_map_icon;						}
												set{	m_map_icon	= value;	m_map_icon_mask	= map_view.IconMask(value);	}}
		public MapDrawNames map_draw_names{	get{	return m_map_draw_names;				}
												set{	m_map_draw_names	= value;	m_map_name_mask	= map_view.NameMask(value);	}}
		// 종류별로 따로 켜고 끈다(사용자 요청 2026-12-26). 비트 1 도시, 2 상륙지·교외, 4 2차 필드·농장
		// 옛 값(map_icon, map_draw_names)은 "하나라도 그리는가"만 맞춰 둔다
		private int	m_map_icon_mask	= 7, m_map_name_mask = 7;
		public int	map_icon_mask{			get{	return m_map_icon_mask;		}
												set{	m_map_icon_mask	= value & 7;
														m_map_icon		= (m_map_icon_mask == 0)? MapIcon.Hide: MapIcon.Small;	}}
		public int	map_name_mask{			get{	return m_map_name_mask;		}
												set{	m_map_name_mask	= value & 7;
														if(m_map_name_mask == 0)							m_map_draw_names	= MapDrawNames.Hide;
														else												m_map_draw_names	= MapDrawNames.Draw;	}}	// 옛 "큰 도시만"도 그리기로(고를 자리가 없어졌다)
		public GvoWorldInfo.Server server{			get{	return m_server;						}
												set{	m_server	= value;					}}
		public GvoWorldInfo.Country country{			get{	return m_country;						}
												set{	m_country	= value;					}}
	

		public string share_group{				get{	return m_share_group;					}
												set{	m_share_group	= value;				}}
		public string share_group_myname{		get{	return m_share_group_myname;			}
												set{	m_share_group_myname	= value;		}}
	

		public string select_info{				get{	return m_select_info;					}
												set{	m_select_info	= value;				}}
		public float map_pos_x{					get{	return m_map_pos_x;						}
												set{	m_map_pos_x		= value;				}}
		public float map_pos_y{					get{	return m_map_pos_y;						}
												set{	m_map_pos_y		= value;				}}
		public float map_scale{					get{	return m_map_scale;						}
												set{	m_map_scale		= value;				}}
		public UniqueString find_strings{		get{	return m_find_strings;					}}
		public _find_filter find_filter{		get{	return m_find_filter;					}
												set{	m_find_filter	= value;				}}
		public _find_filter2 find_filter2{		get{	return m_find_filter2;					}
												set{	m_find_filter2	= value;				}}
		public _find_filter3 find_filter3{		get{	return m_find_filter3;					}
												set{	m_find_filter3	= value;				}}
		public int searoutes_group_max{			get{	return m_searoutes_group_max;			}
												set{
													m_searoutes_group_max		= value;
													if(m_searoutes_group_max <= 0)		m_searoutes_group_max		= def_searoutes_group_max;
												}
							}
		public int def_searoutes_group_max{				get{	return DEF_SEAROUTES_GROUP_MAX;		}}
		public int trash_searoutes_group_max{	get{	return m_trash_searoutes_group_max;		}
												set{
													m_trash_searoutes_group_max	= value;
													if(m_trash_searoutes_group_max <= 0)	m_trash_searoutes_group_max	= def_trash_searoutes_group_max;
												}
							}
		public int def_trash_searoutes_group_max{		get{	return DEF_TRASH_SEAROUTES_GROUP_MAX;		}}


		public RequestCtrl req_screen_shot{			get{	return m_req_screen_shot;			}}
		public RequestCtrl req_update_map{				get{	return m_req_update_map;			}}

		public bool	connect_network{			get{	return m_connect_network;				}
												set{	m_connect_network		= value;		}}
		public bool hook_mouse{					get{	return m_hook_mouse;					}
												set{	m_hook_mouse			= value;		}}
		public bool windows_vista_aero{			get{	return m_windows_vista_aero;			}
												set{	m_windows_vista_aero	= value;		}}
		public bool enable_analize_log_chat{	get{	return m_enable_analize_log_chat;		}
												set{	m_enable_analize_log_chat	= value;	}}

		public bool is_share_routes{			get{	return m_is_share_routes;				}
												set{	m_is_share_routes		= value;		}}
		public SSFormat ss_format			{	get{	return m_ss_format;						}
												set{	m_ss_format	= value;					}}

		// 외부에서 항로 공유가 유효한지 확인하기 위한 것
		public bool enable_share_routes{
			get{
				if(!connect_network)			return false;		// 인터넷에 연결하지 않는다
				if(!is_share_routes)			return false;		// 공유무효
				if(share_group == "")			return false;		// 그룹명이 공란
				if(share_group_myname == "")	return false;		// 본인 배의 이름이 공란
				return true;		// 유효
			}
		}

		public int interest_days{				get{	return m_interest_days;					}
												set{	m_interest_days		= value;			}}

		public bool force_show_build_ship{		get{	return m_force_show_build_ship;			}
												set{	m_force_show_build_ship	= value;		}}
		public bool is_now_build_ship{			get{	return m_is_now_build_ship;				}
												set{	m_is_now_build_ship		= value;		}}
		public string build_ship_name{			get{	return m_build_ship_name;				}
												set{	m_build_ship_name		= value;		}}
		public int build_ship_days{				get{	return m_build_ship_days;				}
												set{	m_build_ship_days		= value;		}}

		public CaptureIntervalIndex capture_interval{	get{	return m_capture_interval;			}
													set{	m_capture_interval	= value;		}}

		public bool connect_web_icon{			get{	return m_connect_web_icon;				}
												set{	m_connect_web_icon	= value;			}}
		// @Web 아이콘을 로드할지 여부를 얻는다
		public bool is_load_web_icon{			get{	if(!connect_network)	return false;
														return connect_web_icon;				}}

		public bool compatible_windows_rclick{	get{	return m_compatible_windows_rclick;		}
												set{	m_compatible_windows_rclick	= value;	}}

		public bool is_item_window_normal_size{	get{	return m_is_item_window_normal_size;				}
												set{	m_is_item_window_normal_size	= value;			}}
		public bool is_setting_window_normal_size{	get{	return m_is_setting_window_normal_size;		}
													set{	m_is_setting_window_normal_size	= value;	}}
		public bool is_border_style_none{		get{	return m_is_border_style_none;			}
												set{	m_is_border_style_none	= value;		}}

		public TudeInterval tude_interval{		get{	return m_tude_interval;					}
												set{	m_tude_interval		= value;			}}
		public bool draw_web_icons{				get{	return m_draw_web_icons;				}
												set{	m_draw_web_icons	= value;			}}
		public bool use_mixed_map{				get{	return m_use_mixed_map;					}
												set{	m_use_mixed_map		= value;			}}

		public RequestCtrl req_centering_gpos{	get{	return m_req_centering_gpos;			}}
		public Point centering_gpos{			get{	return m_centering_gpos;				}
												set{	m_centering_gpos	= value;			}}

		public RequestCtrl req_spot_item{		get{	return m_req_spot_item;					}}
		public RequestCtrl req_spot_item_changed{	get{	return m_req_spot_item_changed;		}}

		public bool is_shown_first_guide{		get{	return m_is_shown_first_guide;			}
												set{	m_is_shown_first_guide	= value;		}}
		public bool window_top_most{			get{	return m_window_top_most;				}
												set{	m_window_top_most	= value;			}}
	
		public bool enable_line_antialias{		get{	return m_enable_line_antialias;			}
												set{	m_enable_line_antialias	= value;		}}
		public bool enable_sea_routes_aplha{	get{	return m_enable_sea_routes_aplha;		}
												set{	m_enable_sea_routes_aplha	= value;	}}
		public bool remove_near_web_icons{		get{	return m_remove_near_web_icons;			}
												set{	m_remove_near_web_icons		= value;	}}
		public bool draw_capture_info{			get{	return m_draw_capture_info;				}
												set{	m_draw_capture_info			= value;	}}
		public bool is_server_mode{				get{	return m_is_server_mode;				}
												set{	m_is_server_mode			= value;	}}
		public int port_index{					get{	return m_port_index;					}
												set{	m_port_index				= value;	}}
		public bool is_mixed_info_names{		get{	return m_is_mixed_info_names;			}
												set{	m_is_mixed_info_names		= value;	}}
		public int minimum_draw_days{			get{	return m_minimum_draw_days;				}
												set{
													m_minimum_draw_days			= value;
													if(m_minimum_draw_days < 0)	m_minimum_draw_days	= 0;
												}
									}
		public bool enable_favorite_sea_routes_alpha		{	get{	return m_enable_favorite_sea_routes_alpha;			}
																set{	m_enable_favorite_sea_routes_alpha		= value;	}}
		public bool draw_favorite_sea_routes_alpha_popup	{	get{	return m_draw_favorite_sea_routes_alpha_popup;		}
																set{	m_draw_favorite_sea_routes_alpha_popup	= value;	}}
		public bool debug_flag_show_potision				{	get{	return m_debug_flag_show_potision;		}
																set{	m_debug_flag_show_potision	= value;	}}
		public bool enable_dpi_scaling					  {   get{	return m_enable_dpi_scaling;  }
																set{	m_enable_dpi_scaling = value; }}
		public string map_name_font{			get{	return m_map_name_font;					}
												set{	m_map_name_font		= (value == null)? "": value;	}}
		public int map_name_size{				get{	return m_map_name_size;					}
												set{	m_map_name_size		= Math.Max(MAP_NAME_SIZE_MIN, Math.Min(MAP_NAME_SIZE_MAX, value));	}}
		public int map_city_icon_size{			get{	return m_map_city_icon_size;			}
												set{	m_map_city_icon_size	= Math.Max(icons.CITY_ICON_SIZE_MIN, Math.Min(icons.CITY_ICON_SIZE_MAX, value));	}}
		// 지도를 확대했을 때 이름이 커지는 한도(설정 크기의 100~150%). "확대 따라가기"를 대신한다(사용자 결정 2026-12-26)
		private int						m_map_name_zoom_max	= 150;
		public int map_name_zoom_max{			get{	return m_map_name_zoom_max;	}
												set{	m_map_name_zoom_max	= Math.Max(100, Math.Min(150, value));	}}
		public int map_name_zoom{				get{	return m_map_name_zoom;					}
												set{	m_map_name_zoom		= Math.Max(0, Math.Min(100, value));	}}
		public bool map_name_bold{				get{	return m_map_name_bold;					}
												set{	m_map_name_bold		= value;			}}

		// 표시항목
		public DrawSettingWebIcons draw_setting_web_icons{		get{	return m_draw_setting_web_icons;	}
																	set{	m_draw_setting_web_icons	= value;	}}
		public DrawSettingMemoIcons draw_setting_memo_icons{		get{	return m_draw_setting_memo_icons;	}
																	set{	m_draw_setting_memo_icons	= value;	}}
		public DrawSettingAccidents draw_setting_accidents{		get{	return m_draw_setting_accidents;	}
																	set{	m_draw_setting_accidents	= value;	}}
		public DrawSettingMyShipAngle draw_setting_myship_angle{	get{	return m_draw_setting_myship_angle;	}
																	set{	m_draw_setting_myship_angle	= value;	}}
		public bool draw_setting_myship_angle_with_speed_pos{		get{	return m_draw_setting_myship_angle_with_speed_pos;	}
																	set{	m_draw_setting_myship_angle_with_speed_pos	= value;	}}
		public bool draw_setting_myship_expect_pos{					get{	return m_draw_setting_myship_expect_pos;		}
																	set{	m_draw_setting_myship_expect_pos	= value;	}}

		// 미사용
		public string DefaultIniGroupName			{				get{	return "GlobalSettings";		}}


		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public GlobalSettings()
		{
			// 초기값 설정
			init();
		}

		/*-------------------------------------------------------------------------
		 리퀘스트를 전부 취소한다
		---------------------------------------------------------------------------*/
		public void CancelAllRequests()
		{
			req_screen_shot.CancelRequest();
			req_update_map.CancelRequest();
			req_centering_gpos.CancelRequest();
			req_spot_item.CancelRequest();
			req_spot_item_changed.CancelRequest();
		}
	
		/*-------------------------------------------------------------------------
		 초기값을 설정한다
		---------------------------------------------------------------------------*/
		private void init()
		{
			// 윈도우 위치와 크기
			window_location				= new Point(10, 10);
			window_size					= new Size(640, 400);
			// 검색 윈도우 위치와 크기
			find_window_size			= new Size(468, 320);
			find_window_location		= new Point(window_location.X + ((window_size.Width / 2) - (find_window_size.Width / 2)),
													window_location.Y + ((window_size.Height / 2) - (find_window_size.Height / 2)));
			find_window_visible			= false;
				
			// 항로도 목록 윈도우 위치와 크기
			sea_routes_window_size		= new Size(690, 320);
			sea_routes_window_location	= new Point(window_location.X + ((window_size.Width / 2) - (sea_routes_window_size.Width / 2)),
													window_location.Y + ((window_size.Height / 2) - (sea_routes_window_size.Height / 2)));
			sea_routes_window_visible	= false;
	
			save_searoutes				= true;
			draw_share_routes			= false;
			draw_web_icons				= false;
			draw_icons					= false;
			draw_sea_routes				= true;
			draw_popup_day_interval		= 5;		// 5일
			draw_accident				= false;
			draw_place_links			= true;
			map_draw_sea_names			= true;
			m_map_views					= new string[(int)MapIndex.Max];
			show_spot_list				= false;
			read_game_screen			= false;
			tax_rate					= -1;
			discord_enable				= false;
			discord_webhook				= "";
			discord_post_text			= true;
			discord_send				= true;
			discord_receive				= true;
			discord_auto				= true;
			center_myship				= false;
			draw_myship_angle			= true;

			// 대화상자 설정 항목
			server						= GvoWorldInfo.Server.Helene;
			country						= GvoWorldInfo.Country.England;
			m_map_index					= MapIndex.Map1;
			m_map_icon					= MapIcon.Big;
			m_map_draw_names			= MapDrawNames.Draw;
			share_group					= "";
			share_group_myname			= "";
			searoutes_group_max			= DEF_SEAROUTES_GROUP_MAX;
			trash_searoutes_group_max	= DEF_TRASH_SEAROUTES_GROUP_MAX;
			connect_network				= true;
			hook_mouse					= false;
			windows_vista_aero			= false;
			enable_analize_log_chat		= false;		// 한국판 게임은 채팅 로그를 남기지 않는다
			is_share_routes				= false;
			capture_interval			= CaptureIntervalIndex.Per1000ms;
			connect_web_icon			= false;
			compatible_windows_rclick	= true;
			is_shown_first_guide		= false;
			this.tude_interval			= TudeInterval.OnlyPoints;
			use_mixed_map				= true;
			window_top_most				= false;
			enable_line_antialias		= true;
			enable_sea_routes_aplha		= false;
			m_ss_format					= SSFormat.Bmp;
			remove_near_web_icons		= true;
			draw_capture_info			= false;
			is_server_mode				= false;
			port_index					= def.DEFALUT_PORT_INDEX;
			is_mixed_info_names			= false;
			minimum_draw_days			= 0;
			enable_favorite_sea_routes_alpha		= true;
			draw_favorite_sea_routes_alpha_popup	= false;
			debug_flag_show_potision	= false;
			enable_dpi_scaling		  = true;
			map_name_font				= "";
			map_name_size				= nameTexture.DEFAULT_SIZE;
			map_name_zoom				= 50;
			map_city_icon_size			= icons.DEFAULT_CITY_ICON_SIZE;
			map_name_bold				= true;

			// 표시 관계
			select_info					= "";		// 선택없음
			map_pos_x					= 0;
			map_pos_y					= 0;
			map_scale					= 1;

			// 윈도우상태
			is_item_window_normal_size		= true;
			is_setting_window_normal_size	= true;

			// 윈도우 테두리 표시/비표시
			is_border_style_none		= false;

			// 검색 이력
			m_find_strings				= new UniqueString();
			find_filter					= _find_filter.both;
			find_filter2				= _find_filter2.name;
			find_filter3				= _find_filter3.full_text_search;

			// 이자로부터의 경과 일수
			this.interest_days			= 0;
	
			// 조선으로부터의 경과 일수
			this.force_show_build_ship	= false;
			this.is_now_build_ship		= false;
			this.build_ship_name		= "";
			this.build_ship_days		= 0;
	
			// 리퀘스트
			m_req_screen_shot			= new RequestCtrl();
			m_req_update_map			= new RequestCtrl();
			m_req_centering_gpos		= new RequestCtrl();
			m_req_spot_item				= new RequestCtrl();
			m_req_spot_item_changed		= new RequestCtrl();

			m_centering_gpos			= new Point(-1, -1);

			// 표시항목	
			this.draw_setting_web_icons		= DrawSettingWebIcons.wind
											| DrawSettingWebIcons.accident_0
											| DrawSettingWebIcons.accident_1
											| DrawSettingWebIcons.accident_2
											| DrawSettingWebIcons.accident_3
											| DrawSettingWebIcons.accident_4;
			this.draw_setting_memo_icons	= DrawSettingMemoIcons.wind
											| DrawSettingMemoIcons.memo_0
											| DrawSettingMemoIcons.memo_1
											| DrawSettingMemoIcons.memo_2
											| DrawSettingMemoIcons.memo_3
											| DrawSettingMemoIcons.memo_4
											| DrawSettingMemoIcons.memo_5
											| DrawSettingMemoIcons.memo_6
											| DrawSettingMemoIcons.memo_7
											| DrawSettingMemoIcons.memo_8
											| DrawSettingMemoIcons.memo_9
											| DrawSettingMemoIcons.memo_10
											| DrawSettingMemoIcons.memo_11;
			this.draw_setting_accidents		= DrawSettingAccidents.accident_0
											| DrawSettingAccidents.accident_1
											| DrawSettingAccidents.accident_2
											| DrawSettingAccidents.accident_3
											| DrawSettingAccidents.accident_4
											| DrawSettingAccidents.accident_5
											| DrawSettingAccidents.accident_6
											| DrawSettingAccidents.accident_7
											| DrawSettingAccidents.accident_8
											| DrawSettingAccidents.accident_9
											| DrawSettingAccidents.accident_10;
			this.draw_setting_myship_angle	= DrawSettingMyShipAngle.draw_0
											| DrawSettingMyShipAngle.draw_1;
			draw_setting_myship_angle_with_speed_pos	= true;
			draw_setting_myship_expect_pos				= true;
		}
	
		/*-------------------------------------------------------------------------
		 클론
		---------------------------------------------------------------------------*/
		public GlobalSettings Clone()
		{
			GlobalSettings	s	= new GlobalSettings();

			s.window_location			= window_location;
			s.window_size				= window_size;
			s.find_window_location		= find_window_location;
			s.find_window_size			= find_window_size;
			s.find_window_visible		= find_window_visible;
			s.sea_routes_window_size		= sea_routes_window_size;
			s.sea_routes_window_location	= sea_routes_window_location;
			s.sea_routes_window_visible		= sea_routes_window_visible;

			s.save_searoutes			= save_searoutes;
			s.draw_share_routes			= draw_share_routes;
			s.draw_icons				= draw_icons;
			s.draw_sea_routes			= draw_sea_routes;
			s.draw_popup_day_interval	= draw_popup_day_interval;
			s.draw_accident				= draw_accident;
			s.draw_place_links			= draw_place_links;
			s.map_draw_sea_names		= map_draw_sea_names;
			s.map_draw_wind				= map_draw_wind;
			s.map_big_badge				= map_big_badge;
			s.route_color				= route_color;
			s.route_clear				= route_clear;
			s.map_flag_icon				= map_flag_icon;
			s.m_map_views				= (string[])m_map_views.Clone();
			s.show_spot_list			= show_spot_list;
			s.read_game_screen			= read_game_screen;
			s.show_toast				= show_toast;
			s.toast_mask				= toast_mask;
			s.read_domain				= read_domain;
			s.read_price				= read_price;
			s.read_state				= read_state;
			s.read_build				= read_build;
			s.read_sea					= read_sea;
			s.char_main					= char_main;
			s.char_sub					= char_sub;
			s.show_hud					= show_hud;
			s.hud_turn					= hud_turn;
			s.hud_sky					= hud_sky;
			s.fleet_mode				= fleet_mode;
			s.first_client				= first_client;
			s.follow_state				= follow_state;
			s.hud_place					= (PointF[])hud_place.Clone();
			s.show_where				= show_where;
			s.show_interest				= show_interest;
			s.left_view					= left_view;
			s.board_open				= board_open;
			s.board_fold				= board_fold;
			s.board_fold_culture		= board_fold_culture;
			s.world_sort				= world_sort;
			s.world_tab					= world_tab;
			s.view_lock					= view_lock;
			s.view_auto					= view_auto;
			s.route_mode				= route_mode;
			s.world_era					= world_era;
			s.route_avoid				= route_avoid;
			s.route_rides				= route_rides;
			s.route_cargo				= route_cargo;
			s.route_timed				= route_timed;
			s.route_poseidon			= route_poseidon;
			s.route_order				= route_order;
			s.treasure_filter			= treasure_filter;
			s.treasure_new				= treasure_new;
			s.sail_tab					= sail_tab;
			s.relic_kind				= relic_kind;
			s.relic_new					= relic_new;
			s.route_quest				= route_quest;
			s.route_knot				= route_knot;
			s.route_ride_sec			= route_ride_sec;
			s.nanban_region				= nanban_region;
			s.world_top				= world_top;
			s.world_state_rows				= world_state_rows;
			s.world_buy_rows				= world_buy_rows;
			s.tax_rate					= tax_rate;
			s.tax_rate_seen				= tax_rate_seen;
			s.discord_enable			= discord_enable;
			s.discord_webhook			= discord_webhook;
			s.discord_user_id			= discord_user_id;
			s.discord_server_fix		= discord_server_fix;
			s.discord_post_text			= discord_post_text;
			s.discord_send				= discord_send;
			s.discord_receive			= discord_receive;
			s.discord_auto				= discord_auto;
			s.center_myship				= center_myship;
			s.draw_myship_angle			= draw_myship_angle;

			s.server					= server;
			s.country					= country;
			s.map						= map;
			s.map_icon					= map_icon;
			s.map_draw_names			= map_draw_names;
			s.map_icon_mask				= map_icon_mask;
			s.map_name_mask				= map_name_mask;

			s.share_group				= share_group;
			s.share_group_myname		= share_group_myname;

			s.select_info				= select_info;
			s.map_pos_x					= map_pos_x;
			s.map_pos_y					= map_pos_y;
			s.map_scale					= map_scale;

			s.searoutes_group_max		= searoutes_group_max;
			s.trash_searoutes_group_max	= trash_searoutes_group_max;

			// 복제한다
			s.m_find_strings.Clone(m_find_strings);
			s.find_filter				= find_filter;
			s.find_filter2				= find_filter2;
			s.find_filter3				= find_filter3;

			s.connect_network			= connect_network;
			s.hook_mouse				= hook_mouse;
			s.windows_vista_aero		= windows_vista_aero;
			s.enable_analize_log_chat	= enable_analize_log_chat;
			s.is_share_routes			= is_share_routes;

			s.interest_days				= this.interest_days;
			s.force_show_build_ship		= this.force_show_build_ship;
			s.is_now_build_ship			= this.is_now_build_ship;
			s.build_ship_name			= this.build_ship_name;
			s.build_ship_days			= this.build_ship_days;

			s.capture_interval			= capture_interval;
			s.connect_web_icon			= connect_web_icon;
			s.compatible_windows_rclick	= compatible_windows_rclick;

			s.is_item_window_normal_size	= is_item_window_normal_size;
			s.is_setting_window_normal_size	= is_setting_window_normal_size;
			s.is_border_style_none		= is_border_style_none;
			s.tude_interval				= this.tude_interval;
			s.draw_web_icons			= draw_web_icons;
			s.use_mixed_map				= use_mixed_map;
			s.window_top_most			= window_top_most;
			s.is_shown_first_guide		= is_shown_first_guide;
			s.enable_line_antialias		= enable_line_antialias;
			s.enable_sea_routes_aplha	= enable_sea_routes_aplha;

			s.draw_setting_web_icons	= this.draw_setting_web_icons;
			s.draw_setting_memo_icons	= this.draw_setting_memo_icons;
			s.draw_setting_accidents	= this.draw_setting_accidents;
			s.draw_setting_myship_angle	= this.draw_setting_myship_angle;
			s.draw_setting_myship_angle_with_speed_pos	= this.draw_setting_myship_angle_with_speed_pos;
			s.draw_setting_myship_expect_pos	= this.draw_setting_myship_expect_pos;
			s.ss_format					= this.ss_format;
			s.remove_near_web_icons		= this.remove_near_web_icons;
			s.draw_capture_info			= this.draw_capture_info;
			s.is_server_mode			= this.is_server_mode;
			s.port_index				= this.port_index;
			s.is_mixed_info_names		= this.is_mixed_info_names;
			s.minimum_draw_days			= this.minimum_draw_days;
			s.enable_favorite_sea_routes_alpha		= enable_favorite_sea_routes_alpha;
			s.draw_favorite_sea_routes_alpha_popup	= draw_favorite_sea_routes_alpha_popup;
			s.debug_flag_show_potision	= debug_flag_show_potision;
			s.enable_dpi_scaling		= enable_dpi_scaling;
			s.map_name_font				= map_name_font;
			s.map_name_size				= map_name_size;
			s.map_name_zoom				= map_name_zoom;
			s.map_name_zoom_max			= map_name_zoom_max;
			s.map_city_icon_size		= map_city_icon_size;
			s.map_name_bold				= map_name_bold;

			// 리퀘스트는 전부 취소
			s.CancelAllRequests();
			return s;
		}
		// 지도와 도시명 합성 확인 포함
		public void Clone(GlobalSettings s)
		{
			bool	req		= false;
			if((this.map != s.map)
				||(this.map_icon != s.map_icon)
				||(this.map_draw_names != s.map_draw_names)
				||(this.map_icon_mask != s.map_icon_mask)
				||(this.map_name_mask != s.map_name_mask)
				||(this.map_draw_sea_names != s.map_draw_sea_names)
				||(this.map_draw_wind != s.map_draw_wind)
				||(this.map_big_badge != s.map_big_badge)
				||(this.route_color != s.route_color) || (this.route_clear != s.route_clear)
				||(this.world_top != s.world_top) || (this.world_state_rows != s.world_state_rows) || (this.world_buy_rows != s.world_buy_rows)
				||(this.map_flag_icon != s.map_flag_icon)
				||(this.is_mixed_info_names != s.is_mixed_info_names)
				||(this.map_name_font != s.map_name_font)
				||(this.map_name_size != s.map_name_size)
				||(this.map_city_icon_size != s.map_city_icon_size)
				||(this.map_name_bold != s.map_name_bold) ){
				// 다시 합성할 필요 있음
				req		= true;
			}
	
			window_location				= s.window_location;
			window_size					= s.window_size;
			find_window_location		= s.find_window_location;
			find_window_size			= s.find_window_size;
			find_window_visible			= s.find_window_visible;
			sea_routes_window_size		= s.sea_routes_window_size;
			sea_routes_window_location	= s.sea_routes_window_location;
			sea_routes_window_visible	= s.sea_routes_window_visible;

			save_searoutes				= s.save_searoutes;
			draw_share_routes			= s.draw_share_routes;
			draw_icons					= s.draw_icons;
			draw_sea_routes				= s.draw_sea_routes;
			draw_popup_day_interval		= s.draw_popup_day_interval;
			draw_accident				= s.draw_accident;
			draw_place_links			= s.draw_place_links;
			map_draw_sea_names			= s.map_draw_sea_names;
			map_draw_wind				= s.map_draw_wind;
			map_big_badge				= s.map_big_badge;
			route_color					= s.route_color;
			route_clear					= s.route_clear;
			map_flag_icon				= s.map_flag_icon;
			m_map_views					= (string[])s.m_map_views.Clone();
			show_spot_list				= s.show_spot_list;
			read_game_screen			= s.read_game_screen;
			show_toast					= s.show_toast;
			toast_mask					= s.toast_mask;
			read_domain					= s.read_domain;
			read_price					= s.read_price;
			read_state					= s.read_state;
			read_build					= s.read_build;
			read_sea					= s.read_sea;
			char_main					= s.char_main;
			char_sub					= s.char_sub;
			show_hud					= s.show_hud;
			hud_turn					= s.hud_turn;
			hud_sky						= s.hud_sky;
			fleet_mode				= s.fleet_mode;
			first_client			= s.first_client;
			follow_state			= s.follow_state;
			hud_place					= (PointF[])s.hud_place.Clone();
			show_where					= s.show_where;
			show_interest				= s.show_interest;
			left_view					= s.left_view;
			board_open					= s.board_open;
			board_fold					= s.board_fold;
			board_fold_culture			= s.board_fold_culture;
			world_sort					= s.world_sort;
			world_tab					= s.world_tab;
			view_lock					= s.view_lock;
			view_auto					= s.view_auto;
			route_mode					= s.route_mode;
			world_era					= s.world_era;
			route_avoid					= s.route_avoid;
			route_rides					= s.route_rides;
			route_cargo					= s.route_cargo;
			route_timed					= s.route_timed;
			route_poseidon				= s.route_poseidon;
			route_order					= s.route_order;
			treasure_filter				= s.treasure_filter;
			treasure_new				= s.treasure_new;
			sail_tab					= s.sail_tab;
			relic_kind					= s.relic_kind;
			relic_new					= s.relic_new;
			route_quest					= s.route_quest;
			route_knot					= s.route_knot;
			route_ride_sec				= s.route_ride_sec;
			nanban_region				= s.nanban_region;
			world_top				= s.world_top;
			world_state_rows				= s.world_state_rows;
			world_buy_rows				= s.world_buy_rows;
			tax_rate					= s.tax_rate;
			tax_rate_seen				= s.tax_rate_seen;
			discord_enable				= s.discord_enable;
			discord_webhook				= s.discord_webhook;
			discord_user_id				= s.discord_user_id;
			discord_server_fix			= s.discord_server_fix;
			discord_post_text			= s.discord_post_text;
			discord_send				= s.discord_send;
			discord_receive				= s.discord_receive;
			discord_auto				= s.discord_auto;
			center_myship				= s.center_myship;
			draw_myship_angle			= s.draw_myship_angle;

			server						= s.server;
			country						= s.country;
			map							= s.map;
			map_icon					= s.map_icon;
			map_draw_names				= s.map_draw_names;
			map_icon_mask				= s.map_icon_mask;
			map_name_mask				= s.map_name_mask;
			share_group					= s.share_group;
			share_group_myname			= s.share_group_myname;

			select_info					= s.select_info;
			map_pos_x					= s.map_pos_x;
			map_pos_y					= s.map_pos_y;
			map_scale					= s.map_scale;

			searoutes_group_max			= s.searoutes_group_max;
			trash_searoutes_group_max	= s.trash_searoutes_group_max;

			// 복제한다
			m_find_strings.Clone(s.m_find_strings);
			find_filter					= s.find_filter;
			find_filter2				= s.find_filter2;
			find_filter3				= s.find_filter3;

			connect_network				= s.connect_network;
			hook_mouse					= s.hook_mouse;
			windows_vista_aero			= s.windows_vista_aero;
			enable_analize_log_chat		= s.enable_analize_log_chat;
			is_share_routes				= s.is_share_routes;

			this.interest_days			= s.interest_days;
			this.force_show_build_ship	= s.force_show_build_ship;
			this.is_now_build_ship		= s.is_now_build_ship;
			this.build_ship_name		= s.build_ship_name;
			this.build_ship_days		= s.build_ship_days;
	
			capture_interval			= s.capture_interval;
			connect_web_icon			= s.connect_web_icon;
			compatible_windows_rclick	= s.compatible_windows_rclick;

			is_item_window_normal_size	= s.is_item_window_normal_size;
			is_setting_window_normal_size	= s.is_setting_window_normal_size;
			is_border_style_none		= s.is_border_style_none;
			this.tude_interval			= s.tude_interval;
			draw_web_icons				= s.draw_web_icons;
			use_mixed_map				= s.use_mixed_map;
			window_top_most				= s.window_top_most;
			is_shown_first_guide		= s.is_shown_first_guide;
			enable_line_antialias		= s.enable_line_antialias;
			enable_sea_routes_aplha		= s.enable_sea_routes_aplha;

			this.draw_setting_web_icons		= s.draw_setting_web_icons;
			this.draw_setting_memo_icons	= s.draw_setting_memo_icons;
			this.draw_setting_accidents		= s.draw_setting_accidents;
			this.draw_setting_myship_angle	= s.draw_setting_myship_angle;
			this.draw_setting_myship_angle_with_speed_pos	= s.draw_setting_myship_angle_with_speed_pos;
			this.draw_setting_myship_expect_pos	= s.draw_setting_myship_expect_pos;
			this.ss_format					= s.ss_format;
			this.remove_near_web_icons		= s.remove_near_web_icons;
			this.draw_capture_info			= s.draw_capture_info;
			this.is_server_mode				= s.is_server_mode;
			this.port_index					= s.port_index;
			this.is_mixed_info_names		= s.is_mixed_info_names;
			this.minimum_draw_days			= s.minimum_draw_days;
			this.enable_favorite_sea_routes_alpha		= s.enable_favorite_sea_routes_alpha;
			this.draw_favorite_sea_routes_alpha_popup	= s.draw_favorite_sea_routes_alpha_popup;
			this.debug_flag_show_potision	= s.debug_flag_show_potision;
			this.enable_dpi_scaling		 = s.enable_dpi_scaling;
			this.map_name_font				= s.map_name_font;
			this.map_name_size				= s.map_name_size;
			this.map_name_zoom				= s.map_name_zoom;
			this.map_name_zoom_max			= s.map_name_zoom_max;
			this.map_city_icon_size			= s.map_city_icon_size;
			this.map_name_bold				= s.map_name_bold;

			// 리퀘스트는 전부 취소
			CancelAllRequests();

			// 지도 합성 리퀘스트를 갱신한다
			if(req){
				this.req_update_map.Request();
			}
		}

		/*-------------------------------------------------------------------------
		 설정파일읽기
		---------------------------------------------------------------------------*/
		// 웹후크 주소는 이 Windows 계정에서만 풀 수 있게 암호화해 ini 에 둔다
		static private string protect(string text)
		{
			if(String.IsNullOrEmpty(text))	return "";
			if((text == m_plain) && (m_cipher != ""))	return m_cipher;		// 암호문은 만들 때마다 달라 늘 바뀐 것으로 보인다
			try{
				string	r	= Convert.ToBase64String(System.Security.Cryptography.ProtectedData.Protect(
							System.Text.Encoding.UTF8.GetBytes(text), null, System.Security.Cryptography.DataProtectionScope.CurrentUser));
				m_plain		= text;
				m_cipher	= r;
				return r;
			}catch{
				return "";
			}
		}
		static private string	m_plain = "", m_cipher = "";
		static private string unprotect(string text)
		{
			if(String.IsNullOrEmpty(text))	return "";
			try{
				return System.Text.Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(
							Convert.FromBase64String(text), null, System.Security.Cryptography.DataProtectionScope.CurrentUser));
			}catch{
				return "";
			}
		}

		public void IniLoad(IIni p, string group)
		{
		
			// 윈도우 위치와 크기
			m_window_location.X		= p.GetProfile("window", "pos_x",	window_location.X);
			m_window_location.Y		= p.GetProfile("window", "pos_y",	window_location.Y);
			m_window_size.Width		= p.GetProfile("window", "size_x",	window_size.Width);
			m_window_size.Height	= p.GetProfile("window", "size_y",	window_size.Height);

			m_find_window_location.X	= p.GetProfile("find_window", "pos_x",	find_window_location.X);
			m_find_window_location.Y	= p.GetProfile("find_window", "pos_y",	find_window_location.Y);
			m_find_window_size.Width	= p.GetProfile("find_window", "size_x",	find_window_size.Width);
			m_find_window_size.Height	= p.GetProfile("find_window", "size_y",	find_window_size.Height);
			find_window_visible		= p.GetProfile("find_window", "visible",	find_window_visible);

			m_sea_routes_window_location.X	= p.GetProfile("sea_routes_window", "pos_x",	sea_routes_window_location.X);
			m_sea_routes_window_location.Y	= p.GetProfile("sea_routes_window", "pos_y",	sea_routes_window_location.Y);
			m_sea_routes_window_size.Width	= p.GetProfile("sea_routes_window", "size_x",	sea_routes_window_size.Width);
			m_sea_routes_window_size.Height	= p.GetProfile("sea_routes_window", "size_y",	sea_routes_window_size.Height);
			sea_routes_window_visible		= p.GetProfile("sea_routes_window", "visible",	sea_routes_window_visible);

			save_searoutes			= p.GetProfile("icon", "save_searoutes",			save_searoutes);
			draw_share_routes		= p.GetProfile("icon", "draw_share_routes",			draw_share_routes);
			draw_icons				= p.GetProfile("icon", "draw_icons",				draw_icons);
			draw_sea_routes			= p.GetProfile("icon", "draw_sea_routes",			draw_sea_routes);
			draw_popup_day_interval	= p.GetProfile("icon", "draw_popup_day_interval",	draw_popup_day_interval);
			draw_accident			= p.GetProfile("icon", "draw_accident",				draw_accident);
			draw_place_links		= p.GetProfile("icon", "draw_place_links",			draw_place_links);
			map_draw_sea_names		= p.GetProfile("icon", "map_draw_sea_names",		map_draw_sea_names);
			map_draw_wind			= p.GetProfile("icon", "map_draw_wind",				map_draw_wind);
			map_big_badge			= p.GetProfile("icon", "map_big_badge",				map_big_badge);
			route_color				= p.GetProfile("icon", "route_color",				route_color) & 0xFFFFFF;
			route_clear				= Math.Max(0, Math.Min(90, p.GetProfile("icon", "route_clear", route_clear)));
			map_flag_icon			= p.GetProfile("icon", "map_flag_icon",				map_flag_icon);
			for(int i=0; i<m_map_views.Length; i++){
				m_map_views[i]		= p.GetProfile("map_view", "map" + i.ToString(), "");
			}
			show_spot_list			= p.GetProfile("icon", "show_spot_list",			show_spot_list);
			read_game_screen		= p.GetProfile("icon", "read_game_screen",			read_game_screen);
			show_toast				= p.GetProfile("icon", "show_toast",				show_toast);
			toast_mask				= p.GetProfile("icon", "toast_mask",				toast_mask);
			// 해역 변동의 비트(64)는 뒤에 더했다. 그것을 모르는 옛 값이면 켜 둔다
			if(!p.GetProfile("icon", "toast_has_sea", false))	toast_mask	|= 64;
			if(!p.GetProfile("icon", "toast_has_battle", false))	toast_mask	|= 128;		// 전투도 뒤에 더했다
			read_domain				= p.GetProfile("icon", "read_domain",				read_domain);
			read_price				= p.GetProfile("icon", "read_price",				read_price);
			read_state				= p.GetProfile("icon", "read_state",				read_state);
			read_build				= p.GetProfile("icon", "read_build",				read_build);
			read_sea				= p.GetProfile("icon", "read_sea",				read_sea);
			char_main				= p.GetProfile("icon", "char_main",				char_main);
			char_sub				= p.GetProfile("icon", "char_sub",				char_sub);
			show_hud				= p.GetProfile("icon", "show_hud",				show_hud);
			hud_turn				= p.GetProfile("icon", "hud_turn",				hud_turn);
			hud_sky					= p.GetProfile("icon", "hud_sky",				hud_sky);
			first_client			= p.GetProfile("icon", "first_client",		first_client);
			follow_state			= p.GetProfile("icon", "follow_state",		follow_state);
			fleet_mode				= p.GetProfile("icon", "fleet_mode",			fleet_mode);
			for(int i=0; i<2; i++){
				string[]	v	= p.GetProfile("icon", "hud_place" + (i + 1).ToString(), "").Split('/');
				float		x, y;
				System.Globalization.CultureInfo	c	= System.Globalization.CultureInfo.InvariantCulture;
				if((v.Length == 2) && Single.TryParse(v[0], System.Globalization.NumberStyles.Float, c, out x) && Single.TryParse(v[1], System.Globalization.NumberStyles.Float, c, out y) && (v[0] + v[1] != "0.14000.0200") && (v[0] + v[1] != "0.11900.0000"))	hud_place[i]	= new PointF(x, y);		// 둘은 옛 기본 자리
			}
			show_where				= p.GetProfile("icon", "show_where",				show_where);
			show_interest			= p.GetProfile("icon", "show_interest",			show_interest);
			left_view				= Math.Max(0, Math.Min(2, p.GetProfile("item_window", "view",			left_view)));
			board_open				= p.GetProfile("item_window", "board_open",		board_open);
			board_fold				= p.GetProfile("item_window", "board_fold",		1 << 4);		// 국가 순위는 접어 둔다
			board_fold_culture		= p.GetProfile("item_window", "board_fold_culture",	board_fold_culture);
			world_sort				= Math.Max(0, Math.Min(11, p.GetProfile("item_window", "world_sort",	world_sort)));
			world_tab				= Math.Max(0, p.GetProfile("item_window", "world_tab",	world_tab));
			view_lock				= GvoWorldInfo.GetServerFromString(p.GetProfile("item_window", "view_server", ""));
			route_mode				= p.GetProfile("item_window", "route_mode", route_mode);
			if((route_mode < 0) || (route_mode >= route_option.NAMES.Length))	route_mode	= route_option.TURN;		// 없앤 기준
			world_era				= p.GetProfile("item_window", "world_era",		world_era);
			route_avoid				= p.GetProfile("item_window", "route_avoid",		route_avoid);
			route_rides				= p.GetProfile("item_window", "route_rides",		route_rides);
			route_cargo				= Math.Max(0, Math.Min(voyage_rides.CARGOS.Length - 1, p.GetProfile("item_window", "route_cargo",	route_cargo)));
			route_timed				= p.GetProfile("item_window", "route_timed",		route_timed);
			route_poseidon			= p.GetProfile("item_window", "route_poseidon",	route_poseidon);
			route_order				= p.GetProfile("item_window", "route_order",	route_order);
			treasure_filter			= Math.Max(0, Math.Min(2, p.GetProfile("item_window", "treasure_filter",	treasure_filter)));
			treasure_new			= p.GetProfile("item_window", "treasure_new",	treasure_new);
			sail_tab				= Math.Max(0, Math.Min(3, p.GetProfile("item_window", "sail_tab",	sail_tab)));
			relic_kind				= Math.Max(0, Math.Min(1, p.GetProfile("item_window", "relic_kind",	relic_kind)));
			relic_new				= p.GetProfile("item_window", "relic_new",		relic_new);
			route_quest				= p.GetProfile("item_window", "route_quest",	route_quest);
			route_knot				= Math.Max(0, Math.Min(99, p.GetProfile("item_window", "route_knot",	route_knot)));
			route_ride_sec			= Math.Max(0, Math.Min(999, p.GetProfile("item_window", "route_ride_sec",	route_ride_sec)));
			nanban_region			= Math.Max(0, p.GetProfile("item_window", "nanban_region",	nanban_region));
			world_top				= Math.Max(1, Math.Min(10, p.GetProfile("item_window", "world_top",	world_top)));
			world_state_rows				= Math.Max(1, Math.Min(30, p.GetProfile("item_window", "world_state_rows",	world_state_rows)));
			world_buy_rows				= Math.Max(1, Math.Min(50, p.GetProfile("item_window", "world_buy_rows",	world_buy_rows)));
			tax_rate				= p.GetProfile("icon", "tax_rate",					tax_rate);
			tax_rate_seen			= p.GetProfile("icon", "tax_rate_seen",				tax_rate_seen);
			// 공유는 프로그램을 켤 때마다 꺼진 상태로 시작한다(사용자 결정 2026-12-26: 쓸 때 직접 켠다). 주소 등은 남는다
			discord_enable			= false;
			discord_post_text		= p.GetProfile("discord", "post_text",				discord_post_text);
			discord_send			= p.GetProfile("discord", "send",					discord_send);
			discord_receive			= p.GetProfile("discord", "receive",				discord_receive);
			discord_auto			= p.GetProfile("discord", "auto",					discord_auto);
			discord_webhook			= unprotect(p.GetProfile("discord", "webhook",		""));
			m_discord_user_id		= p.GetProfile("discord", "user_id",				"");
			m_discord_server_fix	= p.GetProfile("discord", "server_fix",				"");
			center_myship			= p.GetProfile("icon", "center_myship",				center_myship);
			draw_myship_angle		= p.GetProfile("icon", "draw_myship_angle",			draw_myship_angle);
			draw_web_icons			= p.GetProfile("icon", "draw_web_icons",			draw_web_icons);

			// 대화상자 설정 항목
			server				  = GvoWorldInfo.GetServerFromString(p.GetProfile("dialog", "server", server.ToString()));
			// 예전 ini 의 일본 서버는 한국 서버로 바꾼다
			if (server == GvoWorldInfo.Server.Unknown) server = GvoWorldInfo.Server.Helene;
			country				 = GvoWorldInfo.GetCountryFromString(p.GetProfile("dialog", "country", country.ToString()));
			for(int i=0; i<2; i++){
				string	key	= (i == 0)? "char_main_": "char_sub_";
				old_server[i]	= GvoWorldInfo.GetServerFromString(p.GetProfile("dialog", key + "server", server.ToString()));
				old_country[i]	= GvoWorldInfo.GetCountryFromString(p.GetProfile("dialog", key + "country", country.ToString()));
				if(old_server[i] == GvoWorldInfo.Server.Unknown)	old_server[i]	= server;
			}
			map						= MapIndex.Map1 + p.GetProfile("dialog", "map_index_new",	(int)map);
			map_icon				= MapIcon.Big + p.GetProfile("dialog", "map_icon",	(int)map_icon);
			map_draw_names			= MapDrawNames.Draw + p.GetProfile("dialog", "map_draw_names",	(int)map_draw_names);
			map_icon_mask			= p.GetProfile("dialog", "map_icon_mask",	map_icon_mask);		// 없으면 옛 값에서 구한 것
			map_name_mask			= p.GetProfile("dialog", "map_name_mask",	map_name_mask);
			share_group				= p.GetProfile("dialog", "share_group",				share_group);
			share_group_myname		= p.GetProfile("dialog", "share_group_myname",		share_group_myname);
			searoutes_group_max		= p.GetProfile("dialog", "searoutes_group_max",		searoutes_group_max);
			trash_searoutes_group_max	= p.GetProfile("dialog", "trash_searoutes_group_max",		trash_searoutes_group_max);
			if(trash_searoutes_group_max == OLD_TRASH_SEAROUTES_GROUP_MAX)	trash_searoutes_group_max	= DEF_TRASH_SEAROUTES_GROUP_MAX;
			connect_network			= p.GetProfile("dialog", "connect_network",			connect_network);
			hook_mouse				= p.GetProfile("dialog", "hook_mouse",				hook_mouse);
			windows_vista_aero		= p.GetProfile("dialog", "windows_vista_aero",		windows_vista_aero);
			enable_analize_log_chat	= p.GetProfile("dialog", "enable_analize_log_chat",	enable_analize_log_chat);
			is_share_routes			= p.GetProfile("dialog", "is_share_routes",			is_share_routes);
			capture_interval		= CaptureIntervalIndex.Per500ms + p.GetProfile("dialog", "capture_interval",	(int)capture_interval);
			connect_web_icon		= p.GetProfile("dialog", "connect_web_icon",	connect_web_icon);
			compatible_windows_rclick	= p.GetProfile("dialog", "compatible_windows_rclick",	compatible_windows_rclick);
			this.tude_interval		= TudeInterval.None + p.GetProfile("dialog", "tude_interval",	(int)this.tude_interval);
			use_mixed_map			= p.GetProfile("dialog", "use_mixed_map",	use_mixed_map);
			window_top_most			= p.GetProfile("dialog", "window_top_most",	window_top_most);
			is_shown_first_guide	= p.GetProfile("dialog", "is_shown_first_guide",	is_shown_first_guide);
			enable_line_antialias	= p.GetProfile("dialog", "enable_line_antialias",	enable_line_antialias);
			enable_sea_routes_aplha	= p.GetProfile("dialog", "enable_sea_routes_aplha",	enable_sea_routes_aplha);
			this.ss_format			= SSFormat.Bmp + p.GetProfile("dialog", "ss_format",	(int)this.ss_format);
			remove_near_web_icons	= p.GetProfile("dialog", "remove_near_web_icons",	remove_near_web_icons);
			draw_capture_info		= p.GetProfile("dialog", "draw_capture_info",	draw_capture_info);
			is_server_mode			= p.GetProfile("dialog", "is_server_mode",	is_server_mode);
			port_index				= p.GetProfile("dialog", "port_index",	port_index);
			// 이름을 지도 그림에 합성하는 옛 방식은 설정에서 없앴다(사용자 결정 2026-12-26: 쓸 일이 없다). 늘 꺼 둔다.
			// 화면 비교의 mixed 장면만 이 값을 읽는다(ini 에 [smoke] 가 있을 때)
			is_mixed_info_names		= (p.GetProfile("smoke", "scene", "") != "") && p.GetProfile("dialog", "is_mixed_info_names", false);
			minimum_draw_days		= p.GetProfile("dialog", "minimum_draw_days",	minimum_draw_days);
			enable_favorite_sea_routes_alpha		= p.GetProfile("dialog", "enable_favorite_sea_routes_alpha",	enable_favorite_sea_routes_alpha);
			draw_favorite_sea_routes_alpha_popup	= p.GetProfile("dialog", "draw_favorite_sea_routes_alpha_popup",	draw_favorite_sea_routes_alpha_popup);
			debug_flag_show_potision	= p.GetProfile("dialog", "debug_flag_show_potision",	debug_flag_show_potision);
			enable_dpi_scaling		  = p.GetProfile("dialog", "enable_dpi_scaling", enable_dpi_scaling);
			map_name_font			= p.GetProfile("dialog", "map_name_font",		map_name_font);
			map_name_size			= p.GetProfile("dialog", "map_name_size",		map_name_size);
			map_name_zoom			= p.GetProfile("dialog", "map_name_zoom",		map_name_zoom);
			map_name_zoom_max		= p.GetProfile("dialog", "map_name_zoom_max",	map_name_zoom_max);
			map_city_icon_size		= p.GetProfile("dialog", "map_city_icon_size",	map_city_icon_size);
			map_name_bold			= p.GetProfile("dialog", "map_name_bold",		map_name_bold);

			// 표시 관계
			m_select_info			= p.GetProfile("map", "select_info",		m_select_info);
			map_pos_x				= p.GetProfile("map", "map_pos_x",			map_pos_x);
			map_pos_y				= p.GetProfile("map", "map_pos_y",			map_pos_y);
			map_scale				= p.GetProfile("map", "map_scale",			map_scale);

			// 윈도우상태
			is_item_window_normal_size		= p.GetProfile("item_window", "is_normal_size",		is_item_window_normal_size);
			is_setting_window_normal_size	= p.GetProfile("setting_window", "is_normal_size",		is_setting_window_normal_size);

			is_border_style_none	= p.GetProfile("setting_window", "is_border_style_none",		is_border_style_none);

			// 이자로부터의 경과 일수
			this.interest_days		= p.GetProfile("interest", "interest_days",	this.interest_days);

			// 조선으로부터의 경과 일수
			this.force_show_build_ship	= p.GetProfile("build_ship", "force_show_build_ship",	this.force_show_build_ship);
			this.is_now_build_ship	= p.GetProfile("build_ship", "is_now_build_ship",	this.is_now_build_ship);
			this.build_ship_name	= p.GetProfile("build_ship", "build_ship_name",	this.build_ship_name);
			this.build_ship_days	= p.GetProfile("build_ship", "build_ship_days",	this.build_ship_days);

			// 검색 이력
			int	index	= 0;
			m_find_strings.Clear();
			while(true){
				string		str		= p.GetProfile("find", String.Format("list{0}", index),	"");
				if(str == "")	break;
				m_find_strings.AddLast(str);
				index++;
			}
			find_filter				= _find_filter.world_info + p.GetProfile("find", "find_filter",		(int)find_filter);
			find_filter2			= _find_filter2.name + p.GetProfile("find", "find_filter2",		(int)find_filter2);
			find_filter3			= _find_filter3.full_text_search + p.GetProfile("find", "find_filter3",		(int)find_filter3);

			// 표시항목
			this.draw_setting_web_icons		= (DrawSettingWebIcons)p.GetProfile("draw_setting", "draw_setting_web_icons",	(int)this.draw_setting_web_icons);
			this.draw_setting_memo_icons	= (DrawSettingMemoIcons)p.GetProfile("draw_setting", "draw_setting_memo_icons",	(int)this.draw_setting_memo_icons);
			this.draw_setting_accidents		= (DrawSettingAccidents)p.GetProfile("draw_setting", "draw_setting_accidents",	(int)this.draw_setting_accidents);
			this.draw_setting_myship_angle	= (DrawSettingMyShipAngle)p.GetProfile("draw_setting", "draw_setting_myship_angle",	(int)this.draw_setting_myship_angle);
			this.draw_setting_myship_angle_with_speed_pos	= p.GetProfile("draw_setting", "draw_setting_myship_angle_with_speed_pos",	this.draw_setting_myship_angle_with_speed_pos);
			this.draw_setting_myship_expect_pos	= p.GetProfile("draw_setting", "draw_setting_myship_expect_pos",	this.draw_setting_myship_expect_pos);
		}

		/*-------------------------------------------------------------------------
		 설정 파일 기록
		---------------------------------------------------------------------------*/
		public void IniSave(IIni p, string group)
		{
			// 윈도우 위치와 크기
			p.SetProfile("window", "pos_x",					window_location.X);
			p.SetProfile("window", "pos_y",					window_location.Y);
			p.SetProfile("window", "size_x",					window_size.Width);
			p.SetProfile("window", "size_y",					window_size.Height);

			p.SetProfile("find_window", "pos_x",				find_window_location.X);
			p.SetProfile("find_window", "pos_y",				find_window_location.Y);
			p.SetProfile("find_window", "size_x",				find_window_size.Width);
			p.SetProfile("find_window", "size_y",				find_window_size.Height);
			p.SetProfile("find_window", "visible",			find_window_visible);

			p.SetProfile("sea_routes_window", "pos_x",		sea_routes_window_location.X);
			p.SetProfile("sea_routes_window", "pos_y",		sea_routes_window_location.Y);
			p.SetProfile("sea_routes_window", "size_x",		sea_routes_window_size.Width);
			p.SetProfile("sea_routes_window", "size_y",		sea_routes_window_size.Height);
			p.SetProfile("sea_routes_window", "visible",		sea_routes_window_visible);

			p.SetProfile("icon", "save_searoutes",			save_searoutes);
			p.SetProfile("icon", "draw_share_routes",			draw_share_routes);
			p.SetProfile("icon", "draw_icons",				draw_icons);
			p.SetProfile("icon", "draw_sea_routes",			draw_sea_routes);
			p.SetProfile("icon", "draw_popup_day_interval",	draw_popup_day_interval);
			p.SetProfile("icon", "draw_accident",				draw_accident);
			p.SetProfile("icon", "draw_place_links",			draw_place_links);
			p.SetProfile("icon", "map_draw_sea_names",		map_draw_sea_names);
			p.SetProfile("icon", "map_draw_wind",			map_draw_wind);
			p.SetProfile("icon", "map_big_badge",			map_big_badge);
			p.SetProfile("icon", "route_color",				route_color);
			p.SetProfile("icon", "route_clear",				route_clear);
			p.SetProfile("icon", "map_flag_icon",			map_flag_icon);
			for(int i=0; i<m_map_views.Length; i++){
				p.SetProfile("map_view", "map" + i.ToString(), m_map_views[i] ?? "");
			}
			p.SetProfile("icon", "show_spot_list",				show_spot_list);
			p.SetProfile("icon", "read_game_screen",			read_game_screen);
			p.SetProfile("icon", "show_toast",				show_toast);
			p.SetProfile("icon", "toast_mask",				toast_mask);
			p.SetProfile("icon", "toast_has_sea",			true);
			p.SetProfile("icon", "toast_has_battle",		true);
			p.SetProfile("icon", "read_domain",				read_domain);
			p.SetProfile("icon", "read_price",				read_price);
			p.SetProfile("icon", "read_state",				read_state);
			p.SetProfile("icon", "read_build",				read_build);
			p.SetProfile("icon", "read_sea",				read_sea);
			p.SetProfile("icon", "show_hud",				show_hud);
			p.SetProfile("icon", "hud_turn",				hud_turn);
			p.SetProfile("icon", "hud_sky",				hud_sky);
			p.SetProfile("icon", "first_client",			first_client);
			p.SetProfile("icon", "follow_state",			follow_state);
			p.SetProfile("icon", "fleet_mode",				fleet_mode);
			for(int i=0; i<2; i++){
				System.Globalization.CultureInfo	c	= System.Globalization.CultureInfo.InvariantCulture;
				p.SetProfile("icon", "hud_place" + (i + 1).ToString(), (hud_place[i] == game_hud.DEFAULT_PLACE)? "": hud_place[i].X.ToString("0.0000", c) + "/" + hud_place[i].Y.ToString("0.0000", c));		// 기본 자리는 적지 않는다(바뀐 기본이 그대로 쓰이게)
			}
			p.SetProfile("icon", "show_where",				show_where);
			p.SetProfile("icon", "show_interest",			show_interest);
			p.SetProfile("item_window", "view",				left_view);
			p.SetProfile("item_window", "board_open",		board_open);
			p.SetProfile("item_window", "board_fold",		board_fold);
			p.SetProfile("item_window", "board_fold_culture",	board_fold_culture);
			p.SetProfile("item_window", "world_sort",		world_sort);
			p.SetProfile("item_window", "world_tab",		world_tab);
			p.SetProfile("item_window", "view_server",		(view_lock == GvoWorldInfo.Server.Unknown)? "": view_lock.ToString());
			p.SetProfile("item_window", "world_era",		world_era);
			p.SetProfile("item_window", "route_mode",		route_mode);
			p.SetProfile("item_window", "route_avoid",		route_avoid);
			p.SetProfile("item_window", "route_rides",		route_rides);
			p.SetProfile("item_window", "route_cargo",		route_cargo);
			p.SetProfile("item_window", "route_timed",		route_timed);
			p.SetProfile("item_window", "route_poseidon",	route_poseidon);
			p.SetProfile("item_window", "route_order",		route_order);
			p.SetProfile("item_window", "treasure_filter",	treasure_filter);
			p.SetProfile("item_window", "treasure_new",		treasure_new);
			p.SetProfile("item_window", "sail_tab",			sail_tab);
			p.SetProfile("item_window", "relic_kind",		relic_kind);
			p.SetProfile("item_window", "relic_new",		relic_new);
			p.SetProfile("item_window", "route_quest",		route_quest);
			p.SetProfile("item_window", "route_knot",		route_knot);
			p.SetProfile("item_window", "route_ride_sec",	route_ride_sec);
			p.SetProfile("item_window", "nanban_region",	nanban_region);
			p.SetProfile("item_window", "world_top",		world_top);
			p.SetProfile("item_window", "world_state_rows",		world_state_rows);
			p.SetProfile("item_window", "world_buy_rows",		world_buy_rows);
			p.SetProfile("icon", "tax_rate",					tax_rate);
			p.SetProfile("icon", "tax_rate_seen",				tax_rate_seen);
			p.SetProfile("discord", "enable",					discord_enable);
			p.SetProfile("discord", "post_text",				discord_post_text);
			p.SetProfile("discord", "send",						discord_send);
			p.SetProfile("discord", "receive",					discord_receive);
			p.SetProfile("discord", "auto",						discord_auto);
			p.SetProfile("discord", "webhook",					protect(discord_webhook));
			p.SetProfile("discord", "user_id",					discord_user_id);
			p.SetProfile("discord", "server_fix",				discord_server_fix);
			p.SetProfile("icon", "center_myship",				center_myship);
			p.SetProfile("icon", "draw_myship_angle",			draw_myship_angle);
			p.SetProfile("icon", "draw_web_icons",			draw_web_icons);

			// 대화상자 설정 항목
			p.SetProfile("dialog", "server",					server.ToString());
			p.SetProfile("dialog", "country",					country.ToString());
			p.SetProfile("dialog", "map_index_new",			(int)map);
			p.SetProfile("dialog", "map_icon",				(int)map_icon);
			p.SetProfile("dialog", "map_draw_names",			(int)map_draw_names);
			p.SetProfile("dialog", "map_icon_mask",			map_icon_mask);
			p.SetProfile("dialog", "map_name_mask",			map_name_mask);
			p.SetProfile("dialog", "share_group",				share_group);
			p.SetProfile("dialog", "share_group_myname",		share_group_myname);
			p.SetProfile("dialog", "searoutes_group_max",		searoutes_group_max);
			p.SetProfile("dialog", "trash_searoutes_group_max",	trash_searoutes_group_max);
			p.SetProfile("dialog", "connect_network",			connect_network);
			p.SetProfile("dialog", "hook_mouse",				hook_mouse);
			p.SetProfile("dialog", "windows_vista_aero",		windows_vista_aero);
			p.SetProfile("dialog", "enable_analize_log_chat",	enable_analize_log_chat);
			p.SetProfile("dialog", "is_share_routes",			is_share_routes);
			p.SetProfile("dialog", "capture_interval",		(int)capture_interval);
			p.SetProfile("dialog", "connect_web_icon",		connect_web_icon);
			p.SetProfile("dialog", "compatible_windows_rclick",	compatible_windows_rclick);
			p.SetProfile("dialog", "tude_interval",			(int)this.tude_interval);
			p.SetProfile("dialog", "use_mixed_map",			use_mixed_map);
			p.SetProfile("dialog", "window_top_most",			window_top_most);
			p.SetProfile("dialog", "is_shown_first_guide",		is_shown_first_guide);
			p.SetProfile("dialog", "enable_line_antialias",	enable_line_antialias);
			p.SetProfile("dialog", "enable_sea_routes_aplha",	enable_sea_routes_aplha);
			p.SetProfile("dialog", "ss_format",				(int)this.ss_format);
			p.SetProfile("dialog", "remove_near_web_icons",	remove_near_web_icons);
			p.SetProfile("dialog", "draw_capture_info",		draw_capture_info);
			p.SetProfile("dialog", "is_server_mode",			is_server_mode);
			p.SetProfile("dialog", "port_index",				port_index);
			p.SetProfile("dialog", "is_mixed_info_names",		is_mixed_info_names);
			p.SetProfile("dialog", "minimum_draw_days",		minimum_draw_days);
			p.SetProfile("dialog", "enable_favorite_sea_routes_alpha",	enable_favorite_sea_routes_alpha);
			p.SetProfile("dialog", "draw_favorite_sea_routes_alpha_popup",	draw_favorite_sea_routes_alpha_popup);
			p.SetProfile("dialog", "debug_flag_show_potision",	debug_flag_show_potision);
			p.SetProfile("dialog", "enable_dpi_scaling", enable_dpi_scaling);
			p.SetProfile("dialog", "map_name_font",				map_name_font);
			p.SetProfile("dialog", "map_name_size",				map_name_size);
			p.SetProfile("dialog", "map_name_zoom",				map_name_zoom);
			p.SetProfile("dialog", "map_name_zoom_max",			map_name_zoom_max);
			p.SetProfile("dialog", "map_city_icon_size",		map_city_icon_size);
			p.SetProfile("dialog", "map_name_bold",				map_name_bold);

			// 표시 관계
			p.SetProfile("map", "select_info",				m_select_info);
			p.SetProfile("map", "map_pos_x",					map_pos_x);
			p.SetProfile("map", "map_pos_y",					map_pos_y);
			p.SetProfile("map", "map_scale",					map_scale);

			// 윈도우상태
			p.SetProfile("item_window", "is_normal_size",		is_item_window_normal_size);
			p.SetProfile("setting_window", "is_normal_size",		is_setting_window_normal_size);

			p.SetProfile("setting_window", "is_border_style_none",		is_border_style_none);

			// 이자로부터의 경과 일수
			p.SetProfile("interest", "interest_days",	this.interest_days);

			// 조선으로부터의 경과 일수
			p.SetProfile("build_ship", "force_show_build_ship",	this.force_show_build_ship);
			p.SetProfile("build_ship", "is_now_build_ship",	this.is_now_build_ship);
			p.SetProfile("build_ship", "build_ship_name",	this.build_ship_name);
			p.SetProfile("build_ship", "build_ship_days",	this.build_ship_days);

			// 검색 이력
			int	index	= 0;
			foreach(string s in m_find_strings){
				p.SetProfile("find", String.Format("list{0}", index),	s);
				index++;
			}
			p.SetProfile("find", "find_filter",		(int)find_filter);
			p.SetProfile("find", "find_filter2",		(int)find_filter2);
			p.SetProfile("find", "find_filter3",		(int)find_filter3);

			// 표시항목
			p.SetProfile("draw_setting", "draw_setting_web_icons",	(int)this.draw_setting_web_icons);
			p.SetProfile("draw_setting", "draw_setting_memo_icons",	(int)this.draw_setting_memo_icons);
			p.SetProfile("draw_setting", "draw_setting_accidents",	(int)this.draw_setting_accidents);
			p.SetProfile("draw_setting", "draw_setting_myship_angle",	(int)this.draw_setting_myship_angle);
			p.SetProfile("draw_setting", "draw_setting_myship_angle_with_speed_pos",	this.draw_setting_myship_angle_with_speed_pos);
			p.SetProfile("draw_setting", "draw_setting_myship_expect_pos",	this.draw_setting_myship_expect_pos);
		}
	}

	/*-------------------------------------------------------------------------
	 지도 그림별 표시 상태(사용자 요청 2026-12-26)
	 이름·기호가 그려진 지도 그림을 쓸 때 겹쳐 그리지 않게, 지도마다 무엇을 그릴지 기억한다
	 글의 형식: 이름·기호 있음/아이콘/이름/해역 이름/연결선/켠 분류|켠 분류 …
	---------------------------------------------------------------------------*/
	static public class map_view
	{
		public class state
		{
			public bool			has_names;		// 지도 그림에 이름·기호가 이미 있다
			public int			icon_mask	= 7;		// 기호: 비트 1 도시, 2 상륙지·교외, 4 2차 필드·농장
			public int			name_mask	= 7;		// 이름: 같은 비트
			public bool			sea_names	= true;
			public bool			wind		= true;		// 풍향 화살표
			public bool			links		= true;
			public List<string>	categories	= new List<string>();	// 켠 발견물·퀘스트 분류
		}

		static public string Pack(state s)
		{
			return String.Format("{0}/{1}/{2}/{3}/{4}/{5}",
						// 기호·이름은 100 + 비트(옛 글은 MapIcon, MapDrawNames 의 번호)
						s.has_names? 1: 0, 100 + s.icon_mask, 100 + s.name_mask,
						// 해역: 0 없음, 1 이름과 풍향(옛 값의 "켬"), 2 이름만, 3 풍향만
						s.sea_names? (s.wind? 1: 2): (s.wind? 3: 0), s.links? 1: 0,
						String.Join("|", s.categories.ToArray()));
		}
		static public state Unpack(string v)
		{
			if(String.IsNullOrEmpty(v))	return null;
			string[]	t	= v.Split(new char[]{'/'}, 6);
			if(t.Length < 6)	return null;
			state	s		= new state();
			int		icon, names;
			if(!int.TryParse(t[1], out icon) || !int.TryParse(t[2], out names))	return null;
			if(icon >= 100)	s.icon_mask	= (icon - 100) & 7;
			else{
				if((icon < 0) || (icon > (int)MapIcon.OnlyCity))	return null;
				s.icon_mask	= IconMask((MapIcon)icon);
			}
			if(names >= 100)	s.name_mask	= (names - 100) & 7;
			else{
				if((names < 0) || (names > (int)MapDrawNames.Hide))	return null;
				s.name_mask	= NameMask((MapDrawNames)names);
			}
			s.has_names		= t[0] == "1";
			s.sea_names		= (t[3] == "1") || (t[3] == "2");
			s.wind			= (t[3] == "1") || (t[3] == "3");
			s.links			= t[4] == "1";
			foreach(string c in t[5].Split('|')){	if(c != "")	s.categories.Add(c);	}
			return s;
		}
		// 옛 설정값이 그리던 종류
		static public int IconMask(MapIcon v)
		{
			switch(v){
			case MapIcon.Hide:			return 0;
			case MapIcon.OnlyCity:
			case MapIcon.OnlyBigCity:	return 1;
			case MapIcon.CityAndShore:	return 3;
			}
			return 7;
		}
		static public int NameMask(MapDrawNames v)
		{
			switch(v){
			case MapDrawNames.Hide:			return 0;
			case MapDrawNames.OnlyCity:
			case MapDrawNames.OnlyBigCity:		return 1;
			case MapDrawNames.CityAndShore:	return 3;
			}
			return 7;
		}
		static public bool HasNames(string v)
		{
			state	s	= Unpack(v);
			return (s != null) && s.has_names;
		}
		// 처음 쓰는 지도의 기본값(사용자 결정 2026-12-26): "지도 그림에 이름·기호가 이미 있음" = 도시·이름·발견물을 모두 끈다
		static public string DefaultView()
		{
			state	st		= new state();
			st.has_names	= true;
			st.icon_mask	= 0;
			st.name_mask	= 0;
			st.sea_names	= false;
			st.wind			= false;
			st.links		= false;
			return Pack(st);
		}
		// 지금의 표시 상태
		static public string Capture(GlobalSettings s, game_info gi, bool has_names)
		{
			state	st		= new state();
			st.has_names	= has_names;
			st.icon_mask	= s.map_icon_mask;
			st.name_mask	= s.map_name_mask;
			st.sea_names	= s.map_draw_sea_names;
			st.wind			= s.map_draw_wind;
			st.links		= s.draw_place_links;
			foreach(game_info.category c in gi.categories){	if(c.visible)	st.categories.Add(c.name);	}
			return Pack(st);
		}
		// 기억해 둔 상태로 돌린다. 글이 없거나 깨졌으면 그대로 둔다
		static public bool Apply(string v, GlobalSettings s, game_info gi)
		{
			state	st	= Unpack(v);
			if(st == null)	return false;
			s.map_icon_mask			= st.icon_mask;
			s.map_name_mask			= st.name_mask;
			s.map_draw_sea_names	= st.sea_names;
			s.map_draw_wind			= st.wind;
			s.draw_place_links		= st.links;
			foreach(game_info.category c in gi.categories){
				if(c.map_count > 0)	c.visible	= st.categories.Contains(c.name);
			}
			return true;
		}
	}
}
