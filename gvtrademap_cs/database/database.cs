/*-------------------------------------------------------------------------

 정보관리

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using gvo_base;
using Utility;
using System.IO;
using System.Diagnostics;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class GvoDatabase : IDisposable {
		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		private GvoWorldInfo m_world_info;	  // 세계 정보
		private gvo_capture m_capture;		  // 캡처
		private learned_price m_learned_price = new learned_price();	// 시세로 구한 100% 가격
		// 서버마다 다른 것(사용자 결정 2027-01-01)은 서버의 수만큼 둔다. 번호는 GvoWorldInfo.Server
		private market_price[] m_market_prices = new market_price[def.SERVERS.Length];	// 교역품 시세
		private market_state[] m_market_states = new market_state[def.SERVERS.Length];	// 도시의 폭락·폭등
		private nanban_trade[] m_nanbans = new nanban_trade[def.SERVERS.Length];		// 남만무역
		private user_timers m_timers = new user_timers();		// 사용자 타이머(타로, 기간제 아이템)
		private quest_log m_quest_log = new quest_log();		// 받은 퀘스트의 기록
		public quest_log QuestLog { get { return m_quest_log; } }
		private quest_log m_map_log = new quest_log();			// 가진 보물지도. name 은 treasure_maps.map.key, city 는 번호
		public quest_log MapLog { get { return m_map_log; } }
		public user_timers Timers { get { return m_timers; } }
		private game_events m_events = new game_events();		// 게임 이벤트의 일정
		public game_events Events { get { return m_events; } }
		private inven_events m_inven_events = new inven_events();	// 인벤 글에서 얻는 이벤트(철도, 아틀란티스, 호경기)
		public inven_events InvenEvents { get { return m_inven_events; } }
		private SeaRoutes m_searoute;		   // 항로도
		private speed_calculator m_speed;		   // 속도
		private ShareRoutes m_share_routes;	 // 항로공유
		private WebIcons m_web_icons;	   // @web icon
		private gvo_chat m_gvochat;		 // 로그분석
		private char_list m_chars = new char_list();		// 캐릭터 명단. 이자일수·조선도 캐릭터마다 있다
		private map_mark m_map_mark;			// 메모아이콘
		private game_info m_game_info;			// 게임 자료
		private field_maps m_field_maps;		// 필드·던전 지도 그림
		private ItemDatabaseCustom m_item_database; // 아이템DB
		private ShipPartsDataBase m_ship_parts_database;	// 배부품DB
		private sea_area m_sea_area;			// 위험해역변동시스템
		private gvo_season m_season;			// 계절 확인

		private gvt_lib m_lib;

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public GvoWorldInfo World { get { return m_world_info; } }
		public gvo_capture Capture { get { return m_capture; } }
		// 이름만 부르면 화면에 보는 서버의 것이다. 게임에서 읽은 것을 적을 때는 그 캐릭터의 서버를 넘긴다
		public market_state MarketState { get { return MarketStateOf(m_lib.setting.ViewServer); } }
		public market_price MarketPrice { get { return MarketPriceOf(m_lib.setting.ViewServer); } }
		public nanban_trade Nanban { get { return NanbanOf(m_lib.setting.ViewServer); } }
		public market_state MarketStateOf(GvoWorldInfo.Server server) { return m_market_states[(int)server]; }
		public market_price MarketPriceOf(GvoWorldInfo.Server server) { return m_market_prices[(int)server]; }
		public nanban_trade NanbanOf(GvoWorldInfo.Server server) { return m_nanbans[(int)server]; }
		public learned_price LearnedPrice { get { return m_learned_price; } }
		private trade_recommend m_recommend;		// 처음 쓸 때 읽는다
		public trade_recommend Recommend {
			get {
				if (m_recommend == null) {
					m_recommend = new trade_recommend();
					m_recommend.Load(def.RECOMMEND_FULLNAME);
					m_recommend.SetEast(Nanban.Regions);
				}
				return m_recommend;
			}
		}
		public SeaRoutes SeaRoute { get { return m_searoute; } }
		public speed_calculator SpeedCalculator { get { return m_speed; } }
		public ShareRoutes ShareRoutes { get { return m_share_routes; } }
		public WebIcons WebIcons { get { return m_web_icons; } }
		public gvo_chat GvoChat { get { return m_gvochat; } }
		public char_list Chars { get { return m_chars; } }
		public map_mark MapMark { get { return m_map_mark; } }
		public game_info GameInfo { get { return m_game_info; } }
		public field_maps FieldMaps { get { return m_field_maps; } }
		public ItemDatabaseCustom ItemDatabase { get { return m_item_database; } }
		public sea_area SeaArea { get { return m_sea_area; } }
		public gvo_season GvoSeason { get { return m_season; } }

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public GvoDatabase(gvt_lib lib) {
			m_lib = lib;

			// 계절 확인
			m_season = new gvo_season();

			// 세계 정보
			m_world_info = new GvoWorldInfo(lib, m_season, def.WORLDINFOS_FULLNAME, def.MEMO_PATH);

			// 아이템DB
			m_item_database = new ItemDatabaseCustom(def.ITEMDB_FULLNAME);
			item_extra.Load(def.ITEM_EXTRA_FULLNAMES);

			// 선박 재료
			m_ship_parts_database = new ShipPartsDataBase(def.SHIP_PARTS_FULLNAME);
			m_item_database.MergeShipPartsDatabase(m_ship_parts_database);

			// 속도
			m_speed = new speed_calculator(def.GAME_WIDTH);

			// 항로도
			m_searoute = new SeaRoutes(lib, def.SEAROUTE_FULLFNAME, def.FAVORITE_SEAROUTE_FULLFNAME, def.TRASH_SEAROUTE_FULLFNAME);

			// @web icons
			m_web_icons = new WebIcons(lib);
			// 메모아이콘
			m_map_mark = new map_mark(lib, def.MEMO_ICONS_FULLFNAME);
			m_chars.Load(def.CHARACTERS_FULLFNAME, lib.setting);		// 끝낸 기록이 명단의 번호를 쓰므로 먼저 읽는다
			m_game_info = new game_info(lib, def.GAME_INFO_PATHS, def.GAME_INFO_SETTING_FULLFNAME);
			m_game_info.World = m_world_info;
			m_world_info.SeaRegionOf = m_game_info.GetSeaRegionName;
			m_field_maps = new field_maps(def.FIELD_MAPS_PATH);
			// 항로공유
			m_share_routes = new ShareRoutes(lib);
			// 화면캡처
			m_capture = new gvo_capture(lib);
			put_away_old();
			foreach (GvoWorldInfo.Server v in def.SERVERS) {
				string path = def.ServerPath(v);
				try {
					Directory.CreateDirectory(path);
				} catch (Exception ex) {
					Console.WriteLine(ex.ToString());
				}
				(m_market_states[(int)v] = new market_state()).Load(path + def.MARKET_STATE_FNAME);
				(m_market_prices[(int)v] = new market_price()).Load(path + def.MARKET_PRICE_FNAME);
				(m_nanbans[(int)v] = new nanban_trade()).Load(def.NANBAN_FULLNAME, path + def.NANBAN_FNAME);
			}
			m_timers.Load(def.TIMERS_FULLFNAME);
			m_quest_log.Load(def.QUESTS_FULLFNAME);
			m_map_log.Load(def.TREASURE_MAPS_FULLFNAME);
			m_chars.Removed = delegate(char_profile p) {		// 지울 캐릭터의 비트와 타이머를 치운다
				// 가득 차서 저절로 지울 때도 되돌릴 수 있게 먼저 백업한다. 백업하지 못했으면 지우지 않는다
				if (!SaveChars()) return false;
				try {
					user_backup.BackupNow(Environment.CurrentDirectory);
				} catch (Exception ex) {
					Console.WriteLine(ex.ToString());
					return false;
				}
				m_game_info.ClearDone(p.id);
				m_timers.List.RemoveAll(delegate(user_timers.timer t) { return t.chr == p.id; });
				m_timers.Save();
				m_quest_log.RemoveChar(p.id);
				m_map_log.RemoveChar(p.id);
				return true;
			};
			m_events.Load(def.EVENTS_FULLFNAME);
			m_inven_events.Load(def.EVENTS_FULLNAME, def.INVEN_EVENTS_FULLFNAME);
			m_learned_price.Load(def.LEARNED_PRICE_FULLFNAME);
			nation_rank.Instance.Load(def.NATION_RANK_FULLFNAME);

			// 위험해역변동시스템
			m_sea_area = new sea_area(lib);

			// 로그분석
			m_gvochat = new gvo_chat(m_sea_area);
			// 로그 분석을 한 번 해 둔다
			// 분석 내용은 버린다
			m_gvochat.AnalyzeNewestChatLog();
			m_gvochat.ResetAll();
		}

		// 전에는 네 가지를 서버를 가리지 않고 한 파일에 적어 나눌 수 없다. 비우고 새로 시작한다(사용자 결정 2027-01-01). 지우지는 않고 옮겨 둔다
		static private void put_away_old() {
			foreach (string name in new string[] { def.MARKET_PRICE_FNAME, def.MARKET_STATE_FNAME, def.NANBAN_FNAME, def.NANBAN_STOCK_FNAME, def.SEAAREA_FNAME }) {
				try {
					string old = def.SEAROUTE_PATH + name, dir = def.SEAROUTE_PATH + "backup\\before_servers\\";
					if (!File.Exists(old)) continue;
					Directory.CreateDirectory(dir);
					string to = dir + name;
					for (int i = 2; File.Exists(to); i++) to = dir + i.ToString() + "_" + name;
					File.Move(old, to);
				} catch (Exception ex) {
					Console.WriteLine(ex.ToString());
				}
			}
		}
		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public void Dispose() {
			if (m_world_info != null) m_world_info.Dispose();
			if (m_sea_area != null) m_sea_area.Dispose();
			if (m_capture != null) m_capture.Dispose();

			m_world_info = null;
			m_sea_area = null;
			m_capture = null;
		}

		/*-------------------------------------------------------------------------
		 발견물 하나를 지금 고른 캐릭터의 끝낸 것으로 적는다(사용자 요청 2026-12-31)
		 그 발견물의 점(도시 발견물, 낚시, 기상, 천문)과 그 발견물을 주는 퀘스트도 함께 적는다. 새로 적은 퀘스트의 수를 돌려준다
		---------------------------------------------------------------------------*/
		private Dictionary<string, List<string>> m_discovery_quests;		// 발견물 → 퀘스트 이름들
		public int MarkDiscovery(game_details.discovery d) {
			m_game_info.SetDoneName(game_details.KIND_DISCOVERY, d.key, true);
			bool is_double = d.key != d.name;		// 이름이 같은 발견물이 또 있다
			foreach (game_info.category c in m_game_info.categories) {
				bool is_city = c.name == "도시 발견물";
				if (!is_city && (is_double || !(c.name.Contains("낚시") || c.name.Contains("기상") || c.name.Contains("천문")))) continue;
				foreach (game_info.point p in c.points) {
					if (!p.name.StartsWith(d.name, StringComparison.Ordinal)) continue;
					string rest = p.name.Substring(d.name.Length);
					if ((rest != "") && !rest.StartsWith(" [") && !rest.StartsWith("(") && !rest.StartsWith(" (")) continue;
					if (is_double && (rest.IndexOf("[" + d.kind + "]", StringComparison.Ordinal) < 0)) continue;
					if (!m_game_info.IsDone(c, p)) m_game_info.SetDone(c, p, true);
				}
			}
			if (is_double) return 0;		// 어느 쪽을 주는 퀘스트인지 모른다
			if (m_discovery_quests == null) {
				m_discovery_quests = new Dictionary<string, List<string>>();
				const string KEY = "발견물: ";
				foreach (GvoWorldInfo.Info i in m_world_info.World) {
					int count = i.GetCount(GvoWorldInfo.Info.GroupIndex._14);
					for (int k = 0; k < count; k++) {
						GvoWorldInfo.Info.Group.Data q = i.GetData(GvoWorldInfo.Info.GroupIndex._14, k);
						foreach (string part in q.Price.Split(new string[] { " / " }, StringSplitOptions.None)) {
							if (!part.StartsWith(KEY, StringComparison.Ordinal)) continue;
							List<string> list;
							string name = part.Substring(KEY.Length).Trim();
							if (!m_discovery_quests.TryGetValue(name, out list)) m_discovery_quests.Add(name, list = new List<string>());
							if (!list.Contains(q.Name)) list.Add(q.Name);
						}
					}
				}
			}
			List<string> quests;
			int r = 0;
			if (m_discovery_quests.TryGetValue(d.name, out quests)) foreach (string q in quests) {
				if (m_game_info.IsDoneName("퀘스트", q)) continue;
				m_game_info.SetDoneName("퀘스트", q, true, false);
				r++;
			}
			return r;
		}
		// 명단과 끝낸 것을 함께 쓴다. 끝낸 것은 이름으로 명단과 맞추므로, 이름이 바뀌었는데 한쪽만 쓰고 꺼지면 다른 캐릭터의 것이 된다
		public bool SaveChars() {
			bool is_ok = m_chars.Save();
			return m_game_info.SaveDone() && is_ok;
		}
		/*-------------------------------------------------------------------------
		 설정 항목 기록
		---------------------------------------------------------------------------*/
		public void WriteSettings() {
			foreach (Action a in GetSaveJobs(false)) a();
		}
		/// <summary>저장할 것을 하나씩 나눈 것. 켜 둔 동안에는 한꺼번에 쓰면 화면이 멈칫하므로 하나씩 돌아가며 쓴다</summary>
		public List<Action> GetSaveJobs(bool is_auto) {
			List<Action> r = new List<Action>();
			// 휴지통, 즐겨찾기, 항로도. 항해가 이 셋을 오가므로 나누지 않고, 밀려난 항해가 빠지지 않게 받는 쪽부터 쓴다
			r.Add(delegate {
				if (is_auto) m_searoute.WriteTrashIfChanged(def.TRASH_SEAROUTE_FULLFNAME);
				else m_searoute.WriteTrash(def.TRASH_SEAROUTE_FULLFNAME);
				m_searoute.WriteFavorite(def.FAVORITE_SEAROUTE_FULLFNAME);
				m_searoute.Write(def.SEAROUTE_FULLFNAME);
			});

			// 상세 정보
			r.Add(delegate { m_world_info.WriteDomains(def.LOCAL_NEW_DOMAINS_INDEX_FULLFNAME); });
			r.Add(delegate {
				foreach (GvoWorldInfo.Server v in def.SERVERS) {
					m_market_states[(int)v].Save(def.ServerPath(v) + def.MARKET_STATE_FNAME);
					m_market_prices[(int)v].Save(def.ServerPath(v) + def.MARKET_PRICE_FNAME);
				}
			});
			r.Add(delegate { m_chars.Save(); m_timers.Save(); m_learned_price.Save(def.LEARNED_PRICE_FULLFNAME); });

			// 메모, 메모 아이콘
			r.Add(delegate { m_world_info.WriteMemo(def.MEMO_PATH); });
			r.Add(delegate { m_map_mark.Write(def.MEMO_ICONS_FULLFNAME); m_game_info.WriteSetting(); });

			// 위험해역 변동 시스템 정보
			r.Add(delegate { m_sea_area.WriteSetting(); });
			return r;
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		public void Draw() {
			DrawForScreenShot();
			// 공유배그리기
			m_share_routes.Draw();
		}

		/*-------------------------------------------------------------------------
		 스크린샷용그리기
		---------------------------------------------------------------------------*/
		public void DrawForScreenShot() {
			// @web icons
			m_web_icons.Draw();
			// 항로도그리기
			m_searoute.DrawRoutesLines();

			if (!m_lib.setting.is_mixed_info_names) {
				// 해역명과 풍향 그리기
				m_world_info.DrawSeaName();
				// 도시명과 상륙 지점명 그리기
				m_world_info.DrawCityName();
			}

			// 말풍선 그리기
			m_searoute.DrawPopups();

			// 메모아이콘
			m_map_mark.Draw();
			m_game_info.Draw();
		}

		/*-------------------------------------------------------------------------
		 지도와 도시명 합성용
		 도시명을 합성하지 않는 경우에는 해역 변동 시스템만 합성한다
		---------------------------------------------------------------------------*/
		public void DrawForMargeInfoNames(Vector2 draw_offset, LoopXImage image) {
			// 해역변동시스템
			m_sea_area.Draw();

			if (m_lib.setting.is_mixed_info_names) {
				// 해역명과 풍향 그리기
				m_world_info.DrawSeaName();
				// 도시명과 상륙 지점명 그리기
				m_world_info.DrawCityName();
			}
		}

		/*-------------------------------------------------------------------------
		 전체검색
		---------------------------------------------------------------------------*/
		public List<Find> FindAll(string find_string) {
			List<Find> list = new List<Find>();

			Find.FindHandler handler;

			// 검색방법
			// 부분일치도
			switch (m_lib.setting.find_filter3) {
				case _find_filter3.full_match:
					handler = new Find.FindHandler(Find.FindHander2);
					break;
				case _find_filter3.prefix_search:
					handler = new Find.FindHandler(Find.FindHander3);
					break;
				case _find_filter3.suffix_search:
					handler = new Find.FindHandler(Find.FindHander4);
					break;
				case _find_filter3.full_text_search:
				default:
					handler = new Find.FindHandler(Find.FindHander1);
					break;
			}

			// 검색
			if (m_lib.setting.find_filter2 == _find_filter2.name) {
				// 명칭 등에서 검색
				// 세계 정보에서 검색
				if (m_lib.setting.find_filter == _find_filter.both
					|| m_lib.setting.find_filter == _find_filter.world_info) {
					World.FindAll(find_string, list, handler);
				}
				// 아이템 DB 에서 검색
				if (m_lib.setting.find_filter == _find_filter.both
					|| m_lib.setting.find_filter == _find_filter.item_database) {
					m_item_database.FindAll(find_string, list, handler);
				}
			} else {
				// 종류별로검색
				// 세계 정보에서 검색
				if (m_lib.setting.find_filter == _find_filter.both
					|| m_lib.setting.find_filter == _find_filter.world_info) {
					World.FindAll_FromType(find_string, list, handler);
				}
				// 아이템 DB 에서 검색
				if (m_lib.setting.find_filter == _find_filter.both
					|| m_lib.setting.find_filter == _find_filter.item_database) {
					m_item_database.FindAll_FromType(find_string, list, handler);
				}
			}
			return list;
		}

		/*-------------------------------------------------------------------------
		 문화권 목록을 얻는다
		---------------------------------------------------------------------------*/
		public List<Find> GetCulturalSphereList() {
			// 문화권검색
			// 반드시 특정 목록을 얻을 수 있다
			return new List<Find>(World.CulturalSphereList());
		}

		/*-------------------------------------------------------------------------
		 전체검색
		---------------------------------------------------------------------------*/
		public class Find {
			public enum FindType {
				Data,			   // 아이템
				DataPrice,		  // 아이템 가격 내
				Database,		   // 아이템DB
				InfoName,		   // 도시명
				Lang,			   // 사용언어
				CulturalSphere,	 // 문화권
			};

			private FindType m_type;				// 발견된 종류

			private GvoWorldInfo.Info.Group.Data m_data;				// 아이템
			private ItemDatabase.Data m_database;		   // 아이템DB
			private string m_info_name;	 // 도시명
											// 장소용으로 Type 이 database 이외이면 내용이 들어간다
			private string m_lang;			  // 사용언어
			private GvoWorldInfo.CulturalSphere m_cultural_sphere;  // 문화권 검색 시
			private string m_cultural_sphere_tool_tip;

			// str1 에 str2 가 포함되는지 여부를 반환한다
			public delegate bool FindHandler(string str1, string str2);

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public FindType Type { get { return m_type; } }
			public GvoWorldInfo.Info.Group.Data Data { get { return m_data; } }
			public ItemDatabaseCustom.Data Database { get { return m_database; } }
			public string InfoName { get { return m_info_name; } }
			public string Lang { get { return m_lang; } }
			public GvoWorldInfo.CulturalSphere CulturalSphere { get { return m_cultural_sphere; } }

			// 목록 표시용
			public string NameString {
				get {
					switch (Type) {
						case FindType.Data:
							if (Data == null) break;
							return Data.Name + "[" + Data.Price + "]";
						case FindType.DataPrice:
							if (Data == null) break;
							return Data.Price + "[" + Data.Name + "]";
						case FindType.Database:
							if (Database == null) break;
							return Database.Name;
						case FindType.InfoName:
							if (InfoName == null) break;
							return InfoName;
						case FindType.Lang:
							if (Lang == null) break;
							return Lang;
						case FindType.CulturalSphere:
							return GvoWorldInfo.GetCulturalSphereString(CulturalSphere);
					}
					return "불명";
				}
			}
			public string TypeString {
				get {
					switch (Type) {
						case FindType.Data:
							if (Data == null) break;
							if (Data.ItemDb != null) return Data.ItemDb.Type;
							return Data.GroupIndexString;
						case FindType.DataPrice:
							if (Data == null) break;
							if (Data.ItemDb != null) return Data.ItemDb.Type + "[TAG]";
							return Data.GroupIndexString + "[TAG]";
						case FindType.Database:
							if (Database == null) break;
							return Database.Type;
						case FindType.InfoName:
							return "도시명";
						case FindType.Lang:
							return "사용언어";
						case FindType.CulturalSphere:
							return "문화권";
					}
					return "불명";
				}
			}
			public string SpotString {
				get {
					switch (Type) {
						case FindType.Data:
						case FindType.DataPrice:
						case FindType.Lang:
						case FindType.InfoName:
							if (InfoName == null) break;
							return InfoName;
						case FindType.Database:
							return "아이템DB";
						case FindType.CulturalSphere:
							return "";
					}
					return "불명";
				}
			}
			public string TooltipString {
				get {
					switch (Type) {
						case FindType.Database:
							if (Database == null) break;
							return Database.GetToolTipString();
						case FindType.Data:
						case FindType.DataPrice:
							if (Data == null) break;
							return Data.TooltipString;
						case FindType.InfoName:
						case FindType.Lang:
							break;
						case FindType.CulturalSphere:
							return m_cultural_sphere_tool_tip;
					}
					return "";
				}
			}

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			private Find() {
				this.m_type = FindType.InfoName;
				this.m_data = (GvoWorldInfo.Info.Group.Data)null;
				this.m_database = (ItemDatabase.Data)null;
				this.m_info_name = "";
				this.m_lang = (string)null;
				this.m_cultural_sphere = GvoWorldInfo.CulturalSphere.Unknown;
				this.m_cultural_sphere_tool_tip = "";
			}

			public Find(string _info_name) : this() {
				m_type = FindType.InfoName;
				m_info_name = _info_name;
			}
			public Find(FindType _type, string _info_name, GvoWorldInfo.Info.Group.Data _data) : this() {
				m_type = _type;

				m_data = _data;
				if (m_data != null) {
					m_database = m_data.ItemDb;
				}
				m_info_name = _info_name;
			}
			public Find(string _info_name, string _lang) : this() {
				m_type = FindType.Lang;
				m_info_name = _info_name;
				m_lang = _lang;
			}
			public Find(ItemDatabaseCustom.Data _database) {
				m_type = FindType.Database;
				m_database = _database;
			}
			public Find(GvoWorldInfo.CulturalSphere cs, string tooltip_str) : this() {
				m_type = FindType.CulturalSphere;
				m_info_name = GvoWorldInfo.GetCulturalSphereString(cs);
				m_cultural_sphere = cs;
				m_cultural_sphere_tool_tip = tooltip_str;
			}

			/*-------------------------------------------------------------------------
			 일치 판정
			 부분일치
			---------------------------------------------------------------------------*/
			static public bool FindHander1(string str1, string str2) {
				if (str1.IndexOf(str2) >= 0) {
					return true;
				}
				return false;
			}

			/*-------------------------------------------------------------------------
			 일치 판정
			 완전일치
			---------------------------------------------------------------------------*/
			static public bool FindHander2(string str1, string str2) {
				return str1 == str2;
			}

			/*-------------------------------------------------------------------------
			 일치 판정
			 앞부분일치
			---------------------------------------------------------------------------*/
			static public bool FindHander3(string str1, string str2) {
				return str1.StartsWith(str2);
			}

			/*-------------------------------------------------------------------------
			 일치 판정
			 뒷부분일치
			---------------------------------------------------------------------------*/
			static public bool FindHander4(string str1, string str2) {
				return str1.EndsWith(str2);
			}
		}
	}
}
