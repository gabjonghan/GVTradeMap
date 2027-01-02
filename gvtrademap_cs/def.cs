/*-------------------------------------------------------------------------

 상수 정의

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System.IO;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public static partial class def {
		// HP (한국어판 저장소)
		// 원본 HP(http://www.geocities.jp/cookiezephyros/)는 geocities.jp 서비스 종료로 사라졌다
		public const string URL_HP = @"https://github.com/gabjonghan/GVTradeMap";

		// 업데이트확인용
		// VERSION_URL 의 1행째와 VERSION 을 비교한다. 릴리스 시 저장소 루트의 version.dat 도 함께 갱신할 것
		static public int VERSION = 1050000;
		static public string VERSION_URL = @"https://raw.githubusercontent.com/gabjonghan/GVTradeMap/master/version.dat";
		static public string VERSION_FNAME = "version.txt";
		static public string DOWNLOAD_URL = URL_HP + @"/releases";

		// Window title 및 버전 정보
		//		public const string		WINDOW_TITLE				= "대항해시대Online 교역MAP C# ver.1.22β1";
		// 업데이트 확인(시작할 때·설정 창의 단추)을 막아 둔다(사용자 결정 2026-12-26: 기능은 남기고 동작만 막는다.
		// 다른 사람의 판과 버전이 엇갈려 잘못 알리지 않게). true 로 바꾸면 종전처럼 동작한다
		public const bool ENABLE_UPDATE_CHECK = false;
		public const string WINDOW_TITLE = "대항해 교역Navi ver.1.5.0";

		// 해역 변동 수집 애플리케이션

		// 경로
		public const string DB_PATH = "database\\";
		public const string MAP_PATH = "map\\";
		public const string SEAROUTE_PATH = "temp\\";
		public const string MEMO_PATH = "memo\\";
		public const string SS_PATH = "SS\\";

		// 파일명(경로 포함)
		public const string WEB_ICONS_FULLFNAME = DB_PATH + "world\\webicons.txt";
		public const string MAPICONS_PATH = DB_PATH + "world\\mapicons";	// 도시 지도의 건물 그림(게임 화면에서 뗀 14x15. 건물 이름.png)
		public const string FLAGS_PATH = DB_PATH + "world\\flags";		// 일곱 나라의 기본 국기(게임 화면에서 배운 24x16 그림. 나라 이름.png)
		// 게임 자료(지도의 점, 글 자료). 뿌리가 <gameinfo> 인 xml 을 읽는다. 마지막은 옛 형식(.txt)을 넣는 폴더
		public static readonly string[] GAME_INFO_PATHS = new string[] { DB_PATH + "discovery", DB_PATH + "guide", DB_PATH + "gameinfo" };
		public const string GAME_INFO_SETTING_FULLFNAME = SEAROUTE_PATH + "game_info_visible.txt";
		public const string ITEMDB_FULLNAME = DB_PATH + "item\\items.xml";
		// 배의 성능·조선 정보, 레시피 책의 내용. tools/make_item_extra.py 가 만든다
		public static readonly string[] ITEM_EXTRA_FULLNAMES = new string[] { DB_PATH + "ship\\ship.xml", DB_PATH + "item\\recipebook.xml" };
		public const string INFO_FULLNAME = DB_PATH + "place\\city.xml";
		public const string ITEM_TYPE_DB = DB_PATH + "item\\itemtype.xml";
		public const string WORLDINFOS_FULLNAME = DB_PATH + "world\\worldinfos.xml";
		public const string SEA_REGIONS_FULLNAME = DB_PATH + "world\\sea_regions.xml";			// 해역 번호와 이름. tools/make_sea_regions.py 가 만든다
		// 관리 창의 상세 정보(퀘스트, 지도, 발견물). tools/make_details.py 가 만든다
		public static readonly string[] DETAILS_FULLNAMES = new string[] { DB_PATH + "quest\\quest.xml", DB_PATH + "discovery\\treasuremap.xml", DB_PATH + "discovery\\discovery.xml" };
		public const string SEA_REGIONS_MAP_FULLNAME = "map\\worldmap_sea_regions.png";			// 해역의 범위(픽셀 값이 해역 번호)
		public const string DONE_RENAMES_FULLNAME = DB_PATH + "manual\\renames.xml";	// 이름이 바뀐 자료(끝냄 기록을 새 이름으로 옮긴다)
		public const string EXTRA_INFOS_FULLNAME = DB_PATH + "manual\\extra.xml";		// 스크립트가 만들지 않는 장소의 자료(손으로 적는다)
		// city.xml 뒤에 덧붙여 읽는 파일(던전·유적·보상, 서고 지도, 퀘스트 목록: tools/make_place_info.py. 해역의 해상 NPC: tools/make_joy_sea.py)
		public static readonly string[] PLACE_INFOS_FULLNAMES = new string[] { DB_PATH + "place\\place.xml", DB_PATH + "discovery\\library_maps.xml", DB_PATH + "quest\\quest_list.xml", DB_PATH + "place\\sea.xml" };
		public const string FIELD_MAPS_PATH = DB_PATH + "place\\fieldmaps";		// 필드·던전 지도 그림. tools/make_field_maps.py 가 만든다
		public const string JOY_PAGES_FULLNAME = DB_PATH + "world\\joy_pages.xml";	// 장소의 조이 페이지 번호. tools/make_joy_pages.py 가 만든다
		public const string STEP_SPOTS_FULLNAME = DB_PATH + "world\\step_spots.xml";	// 공략의 글("나일강을 따라 올라가다가 첫번째 코너")이 가리키는 자리. 손으로 적는다
		public const string PORTS_FULLNAME = DB_PATH + "world\\ports.xml";	// 배가 입항하는 자리. tools/make_ports.py 가 만든다
		public const string SHORTCUTS_FULLNAME = DB_PATH + "world\\shortcuts.xml";	// 배가 함께 옮겨지는 지름길(마차, 철도, 운하, 캐러밴). 손으로 적는다
		public const string EVENTS_FULLNAME = DB_PATH + "world\\events.xml";	// 철도 이벤트의 차례. 손으로 적는다
		public const string NANBAN_FULLNAME = DB_PATH + "world\\nanban.xml";	// 남만무역. tools/make_nanban.py 가 만든다
		public const string RECOMMEND_FULLNAME = DB_PATH + "world\\recommend.xml";	// 문화권마다 팔기 좋은 교역품. tools/make_recommend.py 가 만든다
		public const string FIELD_STEPS_FULLNAME = DB_PATH + "world\\field_steps.xml";	// 필드에서 할 일의 추정 자리(tools/make_field_steps.py)
		public const string FIELD_OBJECTS_FULLNAME = DB_PATH + "world\\field_objects.xml";	// 필드의 조사 지점과 드나드는 곳(손으로 적는다)
		public const string PLACE_LINKS_FULLNAME = DB_PATH + "world\\links.xml";		// 장소 사이의 육로 연결. tools/make_links.py 가 만든다
		public const string SHIP_PARTS_FULLNAME = DB_PATH + "ship\\shipparts.xml";
		public const string NEW_DOMAINS_INDEX_FULLFNAME = DB_PATH + "world\\domaininfo.xml";
		public const string LOCAL_NEW_DOMAINS_INDEX_FULLFNAME = SEAROUTE_PATH + "domaininfo.xml";
		public const string LEARNED_PRICE_FULLFNAME = SEAROUTE_PATH + "learned_price.txt";	// 시세로 구한 100% 가격(자료가 없는 품목)
		// 서버마다 따로 두는 것(사용자 결정 2027-01-01): temp\servers\서버\파일
		public const string MARKET_PRICE_FNAME = "market_price.txt", MARKET_STATE_FNAME = "market_state.txt", NANBAN_FNAME = "nanban.txt", NANBAN_STOCK_FNAME = "nanban_stock.txt", SEAAREA_FNAME = "seaarea.txt";
		static public readonly GvoWorldInfo.Server[] SERVERS = new GvoWorldInfo.Server[] { GvoWorldInfo.Server.Helene, GvoWorldInfo.Server.Polaris, GvoWorldInfo.Server.Eirene };
		static public string ServerPath(GvoWorldInfo.Server server) { return SEAROUTE_PATH + "servers\\" + server.ToString() + "\\"; }
		static public string[] ServerFiles(params string[] names) {
			System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string>();
			foreach (GvoWorldInfo.Server v in SERVERS) foreach (string n in names) list.Add(ServerPath(v) + n);
			return list.ToArray();
		}
		public const string NATION_RANK_FULLFNAME = SEAROUTE_PATH + "nation_rank.txt";	// 국가 순위·개척도시(공식 홈페이지에서 받은 것)
		public const string OFFICIAL_URL = "https://dho.papayaplay.co.kr/";			// 공식 홈페이지(국가 순위, 중심도시)
		public const string CITY_MODELS_FULLFNAME = SEAROUTE_PATH + "city_models.txt";	// 바다에서 보이는 도시의 자리(화면에서 배운 것)
		public const string CITY_RAYS_FULLFNAME = SEAROUTE_PATH + "city_rays.txt";
		public const string QUESTS_FULLFNAME = SEAROUTE_PATH + "quests.txt";	// 받은 퀘스트의 기록
		public const string TREASURE_MAPS_FULLFNAME = SEAROUTE_PATH + "treasure_maps.txt";	// 가진 보물지도의 기록(quest_log 와 같은 형식. 도시 칸에 지도의 번호)
		public const string TIMERS_FULLFNAME = SEAROUTE_PATH + "timers.txt";	// 사용자 타이머
		public const string INVEN_EVENTS_FULLFNAME = SEAROUTE_PATH + "inven_events.txt";	// 인벤 글에서 얻은 이벤트, 철도의 차례를 맞춘 것
		public const string FOUND_LOG_FULLFNAME = SEAROUTE_PATH + "found_log.txt";	// 발견·조사 때의 글과 자리(좌표를 고치는 데 쓴다)
		public const string EVENTS_FULLFNAME = SEAROUTE_PATH + "events.txt";	// 게임 이벤트의 일정
		public const string VOYAGE_PLAN_FULLFNAME = SEAROUTE_PATH + "voyage_plan.txt";	// 항해 계획(출발지, 중계지, 목적지)
		public const string VOYAGE_PLAN2_FULLFNAME = SEAROUTE_PATH + "voyage_plan_2p.txt";	// 두 번째 캐릭터의 항해 계획
		public const string VOYAGE_PLANS_PATH = SEAROUTE_PATH + "plans\\";	// 그다음 캐릭터들의 항해 계획
		public const string CHARACTERS_FULLFNAME = SEAROUTE_PATH + "characters.txt";	// 캐릭터 명단과 캐릭터마다의 카운터
		public const string WATCH_ITEMS_FULLFNAME = SEAROUTE_PATH + "watch_items.txt";	// 문화권별 관심 품목(watch_prices)
		public const string SAIL_LOG_FULLFNAME = SEAROUTE_PATH + "sail_log.txt";		// 항해 중의 자리·방향 기록(변침 손실을 재는 데 쓴다. tools/analyze_sail_log.py)
		public const string SEAROUTE_FULLFNAME = SEAROUTE_PATH + "searoute.txt";
		public const string FAVORITE_SEAROUTE_FULLFNAME = SEAROUTE_PATH + "favorite_searoute.txt";
		public const string TRASH_SEAROUTE_FULLFNAME = SEAROUTE_PATH + "trash_searoute.txt";
		public const string SEAROUTE_FULLFNAME1 = SEAROUTE_PATH + "searoute_temp.txt";
		public const string SEAROUTE_FULLFNAME2 = SEAROUTE_PATH + "searoute_temp2.txt";
		public const string MEMO_ICONS_FULLFNAME = MAP_PATH + "mapmark.txt";

		/*
		  public const string		DOMAINS_INFO_FULLFNAME		= INFO_PATH + "domaininfo.txt";
		  public const string		DOMAINS_INDEX_FULLFNAME		= MAP_PATH + "domainsindex.txt";
		  public const string		SEA_INFO_FULL_NAME			= MAP_PATH + "seainfo.txt";
		  public const string		FISHING_RANKS_FULLFNAME		= INFO_PATH + "낚시R.txt";
		  public const string		COLLECT_RANKS_FULLFNAME		= INFO_PATH + "채집R.txt";
		  public const string		SUPPLY_RANKS_FULLFNAME		= INFO_PATH + "조달R.txt";
		  public const string		BONUS_ITEMS_FULLFNAME		= INFO_PATH + "특산품.txt";
		  public const string		NANBAN_TRADE_ITEMS_FULLFNAME	= INFO_LOCAL_PATH + "남만품.txt";
		  */

		// 설정파일
		public const string INI_FNAME = "gvtrademap_cs.ini";

		// 지도 파일(경로 포함)
		public const string MAP_FULLFNAME1 = MAP_PATH + "worldmap_r.png";
		public const string MAP_FULLFNAME2 = MAP_PATH + "worldmap_c.png";
		// 지도 1 의 땅 윤곽선. tools/make_map_outline.py 가 worldmap_r.png 에서 만든다. 있으면 지도 1 을 윤곽선으로 그린다
		public const string MAP_OUTLINE_FULLFNAME = MAP_PATH + "worldmap_outline.dat";
		// 해역의 범위(도형). tools/make_sea_mask.py 가 만든다. 윤곽선 지도에서 해역 변동의 색을 이 도형으로 칠한다
		public const string MAP_SEA_MASK_FULLFNAME = MAP_PATH + "worldmap_sea_mask.dat";
		// 땅인지 바다인지의 표. tools/make_map_outline.py 가 만든다. 도시 이름을 땅 쪽에 놓는 데 쓴다
		public const string MAP_LAND_FULLFNAME = MAP_PATH + "worldmap_land.dat";
		public const string MIX_MAP_FULLFNAME1 = MAP_PATH + "worldmap_r_mix.png";
		public const string MIX_MAP_FULLFNAME2 = MAP_PATH + "worldmap_c_mix.png";

		/*-------------------------------------------------------------------------
		 지도 번호로 지도 파일명을 얻는다
		 Map3 이후는 worldmap_3.png ~ worldmap_10.png
		---------------------------------------------------------------------------*/
		static public string GetMapFileName(MapIndex index) {
			switch (index) {
				case MapIndex.Map1: return MAP_FULLFNAME1;
				case MapIndex.Map2: return MAP_FULLFNAME2;
				default: return MAP_PATH + "worldmap_" + ((int)index + 1).ToString() + ".png";
			}
		}

		/*-------------------------------------------------------------------------
		 지도 번호로 항로도 즐겨찾기 합성 후의 지도 파일명을 얻는다
		---------------------------------------------------------------------------*/
		static public string GetMixMapFileName(MapIndex index) {
			switch (index) {
				case MapIndex.Map1: return MIX_MAP_FULLFNAME1;
				case MapIndex.Map2: return MIX_MAP_FULLFNAME2;
				default: return MAP_PATH + "worldmap_" + ((int)index + 1).ToString() + "_mix.png";
			}
		}

		/*-------------------------------------------------------------------------
		 지도 파일이 있는지 확인한다
		 범위 밖의 번호(ini 의 값이 깨진 경우 등)는 false
		---------------------------------------------------------------------------*/
		static public bool IsMapExists(MapIndex index) {
			if ((index < MapIndex.Map1) || (index >= MapIndex.Max)) return false;
			return File.Exists(GetMapFileName(index));
		}

		public const string FAVORITEROUTE_FULLFNAME = MAP_PATH + "favoriteroute.bmp";
		public const string MAP_MASK_FULLFNAME = MAP_PATH + "worldmap_mask.png";
		public const string MAP_SAFE_MASK_FNAME = "worldmap_safe_mask.png";		// 늘 안전한 해역. tools/make_safe_mask.py 가 만든다

		public const string INFONAMEIMAGE_FULLNAME = MAP_PATH + "infonames.dds";
		public const string SEAINFONAMEIMAGE_FULLNAME = MAP_PATH + "seainfonames.dds";
		public const string ICONSIMAGE_FULLNAME = MAP_PATH + "gv_pics20.png";

		// 스프라이트그리기용쉐이더
		// 쉐이더는 임베드된 리소스
		public const string SPRITE_SHADER_RESOURCENAME = "gvtrademap_cs.fx.sprite.fxo";

		// 상세 정보 페이지
		// worldinfos.xml 의 url_index 는 인벤 지리 DB 의 code
		// (원본의 dol.egret.jp·atwiki·livedoor wiki 링크는 일본어판용이라 교체)
		public const string INVEN_AREACITY_URL = @"https://dho.inven.co.kr/dataninfo2/areacity/detail.php?code=";
		public const string INVEN_AREACITY_LIST_URL = @"https://dho.inven.co.kr/dataninfo2/areacity/";
		// 오류 보고처
		public const string URL4 = URL_HP + @"/issues";
		public const string JOY_URL = @"https://www.ssjoy.org/dho/";
		public const string INVEN_URL = @"https://dho.inven.co.kr/";

		public const string URL_HP_ORIGINAL = @"http://gvtrademap.daa.jp/";
		public const string URL_SRC_ORIGINAL = @"https://github.com/xia-sava/gvtrademap_cs";		// 원본의 소스코드

		// 게임 내 좌표의 한계
		public const int GAME_WIDTH = 16384;
		public const int GAME_HEIGHT = 8192;

		// 세율
		public const float TAX = 0.143f;

		// 아이콘사이즈
		public const int ICON_SIZE_X = 16;
		public const int ICON_SIZE_Y = 16;

		// 메이리오 폰트의 기본 크기
		// MS 고딕 UI 와 비슷한 크기가 되도록 하는 값
		public const float MEIRYO_POINT = 8f;

		// 그리기 스킵의 최대
		public const int SKIP_DRAW_FRAME_MAX = 5;

		// 연결 대상 포트 번호
		public const int DEFALUT_PORT_INDEX = 16612;
	}
}
