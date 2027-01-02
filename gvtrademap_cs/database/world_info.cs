/*-------------------------------------------------------------------------

 도시나 해역, 상륙 지점 정보

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Drawing;

using directx;
using Utility;
using gvo_base;
using System.Diagnostics;
using System.Xml;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class GvoWorldInfo : IDisposable {
		public enum InfoType {
			City,           // 도시
			Sea,            // 해역
			Shore,          // 상륙지점
			Shore2,         // 2차 필드
			OutsideCity,    // 교외
			PF,             // 개인농장
			InlandCity,     // 내륙도시
			GuildCity,      // 길드개척도시
			VirtualCity,    // 가상 도시(아크로폴리스처럼 자리가 정해지지 않은 도시. 자료의 좌표에 표시만 한다)
		};

		// 서버
		public enum Server {
			Helene,
			Polaris,
			Eirene,
			Unknown,
		};
		// 국
		public enum Country {
			Unknown,            // 무소속(보급항등)
			England,
			Spain,
			Portugal,
			Netherlands,
			France,
			Venezia,
			Turkey,
			// 아래는 플레이어의 나라가 아니다(동맹항이 되지 않는 본거지와 해적섬. 사용자 요청 2026-12-25)
			Genoa,
			Russia,
			Sweden,
			Pirate,
		};
		// 플레이어가 고를 수 있는 나라의 수(무소속 포함)
		public const int PLAYER_COUNTRY_COUNT = 8;
		// 늘 같은 나라인 도시(게임의 해역 정보에 "○○본거지", "해적섬"으로 나온다)
		private static readonly string[] SPECIAL_CITY_NAMES = new string[] { "제노바", "상트 페테르부르크", "스톡홀름", "나소" };
		private static readonly Country[] SPECIAL_CITY_COUNTRIES = new Country[] { Country.Genoa, Country.Russia, Country.Sweden, Country.Pirate };

		// 도시의 종류
		public enum CityType {
			Capital,            // 수도
			City,               // 도시
			CapitalIslam,       // 수도(이슬람)
			CityIslam,          // 도시(이슬람)
		};
		// 동맹의 종류
		public enum AllianceType {
			Unknown,            // 없음(보급항등)
			Alliance,           // 동맹
			Capital,            // 수도
			Territory,          // 영지
			Piratical,          // 해적섬
		};

		// 문화권
		public enum CulturalSphere {
			Unknown,            // 불명
			NorthEurope,        // 북유럽
			Germany,            // 독일
			Netherlands,        // 네덜란드
			Britain,            // 브리튼 섬
			NorthFrance,        // 프랑스 북부
			Iberian,            // 이베리아
			Atlantic,         // 대서양
			ItalySouthFrance,   // 이탈리아/남프랑스
			Balkan,       // 발칸
			Turkey,       // 터키
			NearEast,         // 서아시아
			NorthAfrica,        // 북아프리카
			WestAfrica,   // 서아프리카
			EastAfrica,   // 동아프리카
			Arab,             // 아랍
			Persia,       // 페르시아
			India,          // 인도
			Indochina,      // 인도차이나
			SoutheastAsia,  // 동남아시아
			Oceania,            // 오세아니아
			Caribbean,      // 카리브
			EastLatinAmerica,   // 중남미 동해안
			WestLatinAmerica,   // 중남미 서해안
			China,          // 화남
			Japan,          // 일본
			Taiwan,       // 대만
			Korea,          // 조선
			EastNorthAmerica,   // 북미 동해안
			WestNorthAmerica    // 북미 서해안
		};


		private static EnumParser<GvoWorldInfo.InfoType>[] m_infotype_enum_param = new EnumParser<GvoWorldInfo.InfoType>[9]
	{
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.City, "도시"),
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.Sea, "해역"),
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.Shore, "상륙지"),
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.Shore2, "2차 필드"),
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.OutsideCity, "교외"),
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.PF, "개인농장"),
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.InlandCity, "내륙도시"),
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.GuildCity, "길드개척도시"),
	  new EnumParser<GvoWorldInfo.InfoType>(GvoWorldInfo.InfoType.VirtualCity, "가상도시")
	};
		private static EnumParser<GvoWorldInfo.Server>[] m_server_enum_param = new EnumParser<GvoWorldInfo.Server>[3]
	{
	  new EnumParser<GvoWorldInfo.Server>(GvoWorldInfo.Server.Helene, "헬레네"),
	  new EnumParser<GvoWorldInfo.Server>(GvoWorldInfo.Server.Polaris, "폴라리스"),
	  new EnumParser<GvoWorldInfo.Server>(GvoWorldInfo.Server.Eirene, "에이레네")
	};
		private static EnumParser<GvoWorldInfo.Country>[] m_country_enum_param = new EnumParser<GvoWorldInfo.Country>[12]
	{
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Unknown, "무소속"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.England, "잉글랜드"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Spain, "에스파니아"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Portugal, "포르투갈"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Netherlands, "네덜란드"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.France, "프랑스"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Venezia, "베네치아"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Turkey, "오스만 투르크"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Genoa, "제노바"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Russia, "러시아"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Sweden, "스웨덴"),
	  new EnumParser<GvoWorldInfo.Country>(GvoWorldInfo.Country.Pirate, "해적섬")
	};
		private static EnumParser<GvoWorldInfo.CityType>[] m_citytype_enum_param = new EnumParser<GvoWorldInfo.CityType>[4]
	{
	  new EnumParser<GvoWorldInfo.CityType>(GvoWorldInfo.CityType.Capital, "수도"),
	  new EnumParser<GvoWorldInfo.CityType>(GvoWorldInfo.CityType.City, "도시"),
	  new EnumParser<GvoWorldInfo.CityType>(GvoWorldInfo.CityType.CapitalIslam, "수도(이슬람)"),
	  new EnumParser<GvoWorldInfo.CityType>(GvoWorldInfo.CityType.CityIslam, "도시(이슬람)")
	};
		private static EnumParser<GvoWorldInfo.AllianceType>[] m_alliancetype_enum_param = new EnumParser<GvoWorldInfo.AllianceType>[5]
	{
	  new EnumParser<GvoWorldInfo.AllianceType>(GvoWorldInfo.AllianceType.Unknown, "동맹없음"),
	  new EnumParser<GvoWorldInfo.AllianceType>(GvoWorldInfo.AllianceType.Alliance, "동맹국"),
	  new EnumParser<GvoWorldInfo.AllianceType>(GvoWorldInfo.AllianceType.Capital, "본거지"),
	  new EnumParser<GvoWorldInfo.AllianceType>(GvoWorldInfo.AllianceType.Territory, "영지"),
	  new EnumParser<GvoWorldInfo.AllianceType>(GvoWorldInfo.AllianceType.Piratical, "해적섬")
	};
		private static EnumParser<GvoWorldInfo.CulturalSphere>[] m_culturalsphere_enum_param = new EnumParser<GvoWorldInfo.CulturalSphere>[30]
	{
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Unknown, "불명"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.NorthEurope, "북유럽"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Germany, "독일"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Netherlands, "네덜란드"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Britain, "브리튼 섬"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.NorthFrance, "프랑스 북부"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Iberian, "이베리아"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Atlantic, "대서양"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.ItalySouthFrance, "이탈리아/남프랑스"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Balkan, "발칸"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Turkey, "터키"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.NearEast, "서아시아"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.NorthAfrica, "북아프리카"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.WestAfrica, "서아프리카"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.EastAfrica, "동아프리카"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Arab, "아랍"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Persia, "페르시아"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.India, "인도"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Indochina, "인도차이나"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.SoutheastAsia, "동남아시아"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Oceania, "오세아니아"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Caribbean, "카리브"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.EastLatinAmerica, "중남미 동해안"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.WestLatinAmerica, "중남미 서해안"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.China, "화남"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Japan, "일본"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Taiwan, "대만"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.Korea, "조선"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.EastNorthAmerica, "북미 동해안"),
	  new EnumParser<GvoWorldInfo.CulturalSphere>(GvoWorldInfo.CulturalSphere.WestNorthAmerica, "북미 서해안")
	};

		/*-------------------------------------------------------------------------
		 GvoWorldInfo
		---------------------------------------------------------------------------*/
		private gvt_lib m_lib;
		private gvo_season m_season;

		private draw_infonames m_draw_infonames;        // 도시명 등의 그리기

		private hittest_list m_world;            // 세계 정보
		private MultiDictionary<string, GvoWorldInfo.Info> m_world_hash_table;
		private GvoItemTypeDatabase m_item_type_db;   // 아이템의 종류 정보

		private hittest_list m_seas;        // 해역목록
		private hittest_list m_cities;      // 도시목록
		private hittest_list m_shores;      // 1차상륙지, 개인농장
		private hittest_list m_nonseas;     // 위 3가지에 해당하지 않는 모두 

		private GvoWorldInfo.Server m_server;            // 현재서버
		private GvoWorldInfo.Country m_my_country;    // 현재국가

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public hittest_list World { get { return m_world; } }

		public GvoWorldInfo.Server MyServer { get { return m_server; } }
		public GvoWorldInfo.Country MyCountry { get { return m_my_country; } }

		public hittest_list Seas { get { return m_seas; } }
		// 게임 좌표가 속한 해역의 이름(해역 이름을 제 해역 안에 놓는 데 쓴다). 없으면 null
		public Func<Point, string> SeaRegionOf;
		public hittest_list Cities { get { return m_cities; } }
		public hittest_list Shores { get { return m_shores; } }
		public hittest_list NoSeas { get { return m_nonseas; } }

		public gvo_season Season { get { return m_season; } }

		/*-------------------------------------------------------------------------
		 세계 정보 관리
		---------------------------------------------------------------------------*/
		public GvoWorldInfo(gvt_lib lib, gvo_season season, string world_info_fname, string memo_path) {
			m_lib = lib;
			m_season = season;
			m_world = new hittest_list();
			m_world_hash_table = new MultiDictionary<string, GvoWorldInfo.Info>();
			m_item_type_db = new GvoItemTypeDatabase();
			m_seas = new hittest_list();
			m_cities = new hittest_list();
			m_shores = new hittest_list();
			m_nonseas = new hittest_list();

			m_draw_infonames = new draw_infonames(lib, this);

			// 서버와 국가를 초기화
			// 오류 번호로 해 둔다
			m_server = GvoWorldInfo.Server.Unknown;
			m_my_country = GvoWorldInfo.Country.Unknown;

			// XML 정보를 로드
			Stopwatch stopwatch = new Stopwatch();
			stopwatch.Start();
			load_info_xml(world_info_fname);
			Console.WriteLine("load_info_xml()=" + stopwatch.ElapsedMilliseconds.ToString());

			// 메모를 로드
			load_memo(memo_path);

			// GvoDomains, GvoItemTypeDatabase 등의 DB 와 링크한다
			link_database();

			// 해역 목록과 그 외 목록을 구축한다
			create_seas_list();
		}

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public void Dispose() {
			m_draw_infonames = null;
		}

		/*-------------------------------------------------------------------------
		 그리기용 사각형을 다시 얻는다
		 도시 기호의 크기를 바꾼 뒤에 부른다
		---------------------------------------------------------------------------*/
		public void RefreshDrawRects() {
			foreach (Info i in m_world) {
				if (i.InfoType != InfoType.Sea) i.UpdateDrawRects(m_lib, i.Name);
			}
		}

		/*-------------------------------------------------------------------------
		 GvoDomains, GvoItemTypeDatabase 등의 DB 와 링크
		---------------------------------------------------------------------------*/
		private void link_database() {
			int index = 0;
			foreach (Info i in m_world) {
				if (i.InfoType != InfoType.Sea) {
					// 해역 이외
					bool has_name_image = true;

					if (i.CityInfo != null) {
						has_name_image = i.CityInfo.HasNameImage;
					}

					// 그리기용 사각형을 갱신한다
					i.UpdateDrawRects(m_lib, i.Name);
					if (has_name_image) index++;
				}
			}
		}

		/*-------------------------------------------------------------------------
		 해역 목록과 그 외 목록을 구축한다
		---------------------------------------------------------------------------*/
		private void create_seas_list() {
			m_seas.Clear();
			m_cities.Clear();
			m_shores.Clear();
			m_nonseas.Clear();

			foreach (Info i in m_world) {
				if (i.InfoType == InfoType.Sea) {
					// 해역
					if (i.SeaInfo != null) m_seas.Add(i);
				} else if (i.InfoType == InfoType.City) {
					m_cities.Add(i);
				} else if (i.InfoType == InfoType.Shore || i.InfoType == InfoType.PF || i.InfoType == InfoType.GuildCity) {
					m_shores.Add(i);
				} else {
					// 해역이외 도시제외
					m_nonseas.Add(i);
				}
			}
		}

		/*-------------------------------------------------------------------------
		 메모를 로드
		---------------------------------------------------------------------------*/
		private void load_memo(string path) {
			foreach (Info i in m_world) {
				i.LoadMemo(path);
			}
		}

		/*-------------------------------------------------------------------------
		 메모를 기록한다
		---------------------------------------------------------------------------*/
		public void WriteMemo(string path) {
			foreach (Info i in m_world) {
				i.WriteMemo(path);
			}
		}

		/*-------------------------------------------------------------------------
		 맵 좌표로 검색
		---------------------------------------------------------------------------*/
		private const float CHECK_MARGIN_MAX = 10;		// Info 의 판정 사각형(CHECK_MARGIN)과 같다
		private const float CHECK_MARGIN_MIN = 2;
		private const float CHECK_SCREEN_MARGIN = 16;	// 화면에서의 판정 범위(픽셀)
		public Info FindInfo(Point map_pos) {
			return find_nearest(map_pos, false, CHECK_MARGIN_MAX);
		}

		/*-------------------------------------------------------------------------
		 맵 좌표로 검색
		 화면에서 누른 자리로 찾을 때 쓴다
		 그려진 아이콘과 이름 위에서만 잡힌다 (draw_infonames.HitTest)
		 좌표만으로 찾으면 도시가 모인 곳에서 먼저 등록된 도시가 둘레를 모두 차지한다
		 자리를 정하지 않는 설정에서는 좌표로 찾되, 확대해도 범위가 화면에서 아이콘 크기 정도가 되게 한다
		---------------------------------------------------------------------------*/
		internal draw_infonames DrawNames { get { return m_draw_infonames; } }
		public bool GetIconBoxes(List<RectangleF> boxes, out int serial) {
			serial = 0;
			return (m_draw_infonames != null) && m_draw_infonames.GetIconBoxes(boxes, out serial);
		}

		public Info FindInfoAt(Vector2 map_pos, float map_scale) {
			Info info;
			if (m_draw_infonames.HitTest(map_pos, out info)) return info;
			float margin = CHECK_SCREEN_MARGIN / Math.Max(map_scale, 0.01f);
			return find_nearest(transform.ToPoint(map_pos), false, Math.Max(CHECK_MARGIN_MIN, Math.Min(CHECK_MARGIN_MAX, margin)));
		}

		/*-------------------------------------------------------------------------
		 맵 좌표로 검색
		 해역을 포함하지 않는다
		---------------------------------------------------------------------------*/
		public Info FindInfo_WithoutSea(Point map_pos) {
			return find_nearest(map_pos, true, CHECK_MARGIN_MAX);
		}

		/*-------------------------------------------------------------------------
		 판정 사각형에 든 것 가운데 가장 가까운 것을 얻는다
		 도시가 모여 있으면 사각형이 서로 겹친다 (암스테르담, 로테르담, 헤르데르, 앤트워프)
		 먼저 등록된 것을 돌려주면 나머지는 고를 수 없다
		---------------------------------------------------------------------------*/
		private Info find_nearest(Point map_pos, bool is_without_sea, float margin) {
			Info best = null;
			long best_length = long.MaxValue;
			foreach (hittest h in m_world) {
				if (!h.HitTest(map_pos)) continue;
				Info i = (Info)h;
				if (is_without_sea && (i.InfoType == InfoType.Sea)) continue;
				long x = h.position.X - map_pos.X;
				long y = h.position.Y - map_pos.Y;
				if ((Math.Abs(x) > margin) || (Math.Abs(y) > margin)) continue;
				long length = x * x + y * y;
				if (length >= best_length) continue;
				best = i;
				best_length = length;
			}
			return best;
		}

		/*-------------------------------------------------------------------------
		 이름으로 검색
		---------------------------------------------------------------------------*/
		public Info FindInfo(string name) {
			if (string.IsNullOrEmpty(name)) return null;
			return m_world_hash_table.GetValue(name);
		}
		// 띄어쓰기를 보지 않고 찾은 해역의 이름("중부인도양" → "중부 인도양"). 없으면 ""
		public string FindSea(string name) {
			string key = name.Replace(" ", "");
			foreach (Info i in m_world) {
				if ((i.InfoType == InfoType.Sea) && (i.Name.Replace(" ", "") == key)) return i.Name;
			}
			return "";
		}

		/*-------------------------------------------------------------------------
		 전체검색
		 검색할 문자를 포함하는 것을 전체 검색한다
		---------------------------------------------------------------------------*/
		public void FindAll(string find_string, List<GvoDatabase.Find> list, GvoDatabase.Find.FindHandler handler) {
			// 품목 설명에 섞여 묻히지 않도록 장소 이름을 먼저 넣는다
			foreach (Info _info in m_world) {
				if (handler(_info.Name, find_string)) {
					list.Add(new GvoDatabase.Find(_info.Name));
				}
			}
			foreach (Info _info in m_world) {
				_info.FindAll(find_string, list, handler);
			}
		}

		/*-------------------------------------------------------------------------
		 종류로 검색
		 검색할 문자를 포함하는 것을 전체 검색한다
		 예를 들어 식료품 등으로 검색할 때 사용
		---------------------------------------------------------------------------*/
		public void FindAll_FromType(string find_string, List<GvoDatabase.Find> list, GvoDatabase.Find.FindHandler handler) {
			foreach (Info _info in m_world) {
				_info.FindAll_FromType(find_string, list, handler);
			}
		}

		/*-------------------------------------------------------------------------
		 문화권 목록을 작성한다
		---------------------------------------------------------------------------*/
		public GvoDatabase.Find[] CulturalSphereList() {
			List<GvoDatabase.Find> list = new List<GvoDatabase.Find>();
			foreach (GvoWorldInfo.CulturalSphere cs in Enum.GetValues(typeof(GvoWorldInfo.CulturalSphere))) {
				if (cs != GvoWorldInfo.CulturalSphere.Unknown) {
					string culturalSphereTooltip = get_cultural_sphere_tooltip(cs);
					list.Add(new GvoDatabase.Find(cs, culturalSphereTooltip));
				}
			}
			return list.ToArray();
		}

		private string get_cultural_sphere_tooltip(GvoWorldInfo.CulturalSphere cs) {
			string str = "";
			foreach (GvoWorldInfo.Info info in m_world) {
				if (info.CulturalSphere == cs)
					str = str + info.Name + "\n";
			}
			return str;
		}

		/*-------------------------------------------------------------------------
		 상세 정보 읽기
		 스레드 읽기에 대응
		---------------------------------------------------------------------------*/
		public bool Load(string info_file_name, string domaininfo_file_name, string local_domaininfo_file_name) {
			// 동맹현황읽기
			load_domains_xml(domaininfo_file_name, local_domaininfo_file_name);
			// 특수 국가의 본거지와 해적섬은 바뀌지 않으므로 저장된 값과 상관없이 맞춰 둔다
			for (int i = 0; i < SPECIAL_CITY_NAMES.Length; i++) {
				GvoWorldInfo.Info info = FindInfo(SPECIAL_CITY_NAMES[i]);
				if (info != null && info.CityInfo != null) info.CityInfo.ForceDomain(SPECIAL_CITY_COUNTRIES[i]);
			}
			// 해적섬은 모두 해적섬 깃발로 둔다
			foreach (GvoWorldInfo.Info i in m_world) {
				if ((i.CityInfo != null) && (i.CityInfo.AllianceType == GvoWorldInfo.AllianceType.Piratical)) i.CityInfo.ForceDomain(Country.Pirate);
			}

			// 아이템 분류 정보 읽기
			m_item_type_db.Load();
			load_items_xml(info_file_name, false);
			// 던전·유적·진입 퀘스트·재조사 보상은 따로 만든 파일에서 덧붙인다
			foreach (string f in def.PLACE_INFOS_FULLNAMES) {
				if (File.Exists(f)) load_items_xml(f, true);
			}
			if (File.Exists(def.EXTRA_INFOS_FULLNAME)) load_items_xml(def.EXTRA_INFOS_FULLNAME, true);
			build_via_quests();
			load_links(def.PLACE_LINKS_FULLNAME);
			load_joy_pages(def.JOY_PAGES_FULLNAME);

			// 서버와 국가를 반영함
			SetServerAndCountry(GvoWorldInfo.Server.Polaris, GvoWorldInfo.Country.France);
			return true;
		}

		/*-------------------------------------------------------------------------
		 아이템 DB 와 링크시킨다
		---------------------------------------------------------------------------*/
		public void LinkItemDatabase(ItemDatabaseCustom item_db) {
			foreach (Info _info in m_world) {
				_info.LinkItemDatabase(item_db);
			}
		}

		/*-------------------------------------------------------------------------
		 서버와 국가를 설정
		---------------------------------------------------------------------------*/
		public void SetServerAndCountry(GvoWorldInfo.Server server, GvoWorldInfo.Country country) {
			if ((m_server == server)
				&& (m_my_country == country)) {
				// 이전과 같을 경우 아무것도 하지 않음
				return;
			}

			// 설정 업데이트
			m_server = server;
			m_my_country = country;

			// 설정을 반영해둠
			update_domains();
		}

		/*-------------------------------------------------------------------------
		 서버와 국가를 설정
		---------------------------------------------------------------------------*/
		private void update_domains() {
			foreach (Info _info in m_world) {
				// DB 를 갱신한다
				_info.UpdateDomains(m_item_type_db, m_server, m_my_country);
			}
		}

		// 서버를 지정해 동맹국을 바꾼다(다른 사람이 알려 준 값). 바뀌었으면 true
		public bool SetDomain(GvoWorldInfo.Server server, string city_name, GvoWorldInfo.Country country) {
			GvoWorldInfo.Info info = FindInfo(city_name);
			if (info == null || info.CityInfo == null) return false;
			if (info.CityInfo.GetDomain(server) == country) return false;
			info.CityInfo.SetDomain(server, country);
			if (info.CityInfo.GetDomain(server) != country) return false;
			update_domains();
			return true;
		}

		/*-------------------------------------------------------------------------
		 동맹국을 변경한다
		---------------------------------------------------------------------------*/
		public bool SetDomain(string city_name, GvoWorldInfo.Country country) {
			GvoWorldInfo.Info info = FindInfo(city_name);
			if (info == null || info.CityInfo == null) {
				return false;
			}

			// 변경
			info.CityInfo.SetDomain(m_server, country);

			// 설정을 반영해 둔다
			update_domains();
			return true;
		}

		/*-------------------------------------------------------------------------
		 도시명그리기
		 상륙 지점도 포함
		---------------------------------------------------------------------------*/
		public void DrawCityName() {
			m_draw_infonames.DrawCityName();
		}

		/*-------------------------------------------------------------------------
		 해역명그리기
		---------------------------------------------------------------------------*/
		public void DrawSeaName() {
			m_draw_infonames.DrawSeaName();
		}

		/*-------------------------------------------------------------------------
		 동맹국 갱신용 문자열을 얻는다
		 "서버번호"+"도시번호"+"동맹국번호"
		---------------------------------------------------------------------------*/
		public string GetNetUpdateString(string city_name) {
			GvoWorldInfo.Info info = FindInfo(city_name);
			if (info == null)
				return (string)null;
			if (info.CityInfo == null)
				return (string)null;
			else
				return info.CityInfo.GetNetUpdateString(m_server);
		}

		/*-------------------------------------------------------------------------
		 세율을 고려한 가격을 얻는다
		---------------------------------------------------------------------------*/
		static public int GetTaxPrice(int price) {
			return price + (int)(TaxRate * price);
		}
		// 다른 나라 동맹항에서 붙는 관세율. 내 나라·작위·투자 순위·우호도에 따라 달라서 사용자가 고른다(표시 메뉴의 "관세율")
		// 관세율은 나라가 아니라 내 나라의 순위(국력)로 정해진다(사용자 확인 2026-12-25). 순위는 서버마다 바뀌므로 자동으로 정하지 않는다
		// 근거(인벤 팁 게시판 2005~2006, 질문 게시판 2013, 넷마블 노하우 게시판 2015. 지금 서버의 값은 확인하지 못했다):
		//   순위 1~3위는 14% 안팎, 그 아래는 순위에 따라 5~12%,
		//   우호도에 따라 ±1~5%, 투자 순위 1~5위는 10/8/6/4/2% 감면, 백작 이상 + 그 항구의 자국 점유율 10% 이상이면 면제
		static public float TaxRate = 0;
		static public readonly int[] TAX_RATES = new int[] { 143, 134, 120, 100, 80, 67, 50, 0 };	// 고를 수 있는 값(0.1% 단위)
		public const int DEFAULT_TAX_RATE = 0;		// 기본은 관세 없는 값. 실제 가격은 게임에서 읽은 시세로 보인다(사용자 결정 2026-12-25)

		/*-------------------------------------------------------------------------
		 장소 사이의 육로 연결
		 도시 → 교외 → 2차 필드처럼 걸어서 들어가는 곳과, 도시 사이의 육로
		---------------------------------------------------------------------------*/
		public class Link {
			public Info from;
			public Info to;
			public bool is_road;		// 도시 사이의 육로면 true(점선으로 그린다)
			public string gate = "";	// from 에서 to 로 넘어가는 자리("서쪽 끝 삼나무"). 모르면 ""
		}
		private List<Link> m_links = new List<Link>();
		public List<Link> Links { get { return m_links; } }

		// 한 줄: 종류(path, road),들어가는 곳,장소
		// 파일이 없거나 이름을 찾지 못하면 그 연결만 빠진다
		private void load_links(string file_name) {
			m_links.Clear();
			foreach (Info i in m_world) i.ClearLinks();
			try {
				if (!File.Exists(file_name)) return;
				// <links><link type="path|road" from="들어가는 곳" to="장소" /></links>
				XmlDocument doc = new XmlDocument();
				doc.Load(file_name);
				foreach (XmlNode n in doc.DocumentElement.ChildNodes) {
					if (n.Name != "link") continue;
					Link link = new Link();
					link.from = FindInfo(Useful.XmlGetAttribute(n, "from", ""));
					link.to = FindInfo(Useful.XmlGetAttribute(n, "to", ""));
					link.is_road = Useful.XmlGetAttribute(n, "type", "") == "road";
					string at = Useful.XmlGetAttribute(n, "gate_at", ""), by = Useful.XmlGetAttribute(n, "gate_by", "");
					link.gate = (at == "") ? by : at + " 끝" + ((by != "") ? " " + by : "");
					if ((link.from == null) || (link.to == null)) continue;
					m_links.Add(link);
					link.to.AddLinkFrom(link.from.Name);
					link.from.AddLinkTo(link.to.Name);
					if (link.is_road) {
						// 도시 사이의 육로는 어느 쪽에서든 갈 수 있다
						link.from.AddLinkFrom(link.to.Name);
						link.to.AddLinkTo(link.from.Name);
					}
				}
			} catch (Exception ex) {
				Console.WriteLine("load_links()");
				Console.WriteLine(ex.ToString());
			}
		}

		// 장소의 조이 페이지 번호: <pages><page name="장소" kind="city|field|sea" id="번호" /></pages>
		private void load_joy_pages(string file_name) {
			try {
				if (!File.Exists(file_name)) return;
				XmlDocument doc = new XmlDocument();
				doc.Load(file_name);
				foreach (XmlNode n in doc.DocumentElement.ChildNodes) {
					if (n.Name != "page") continue;
					Info i = FindInfo(Useful.XmlGetAttribute(n, "name", ""));
					if (i != null) i.JoyId = Useful.ToInt32(Useful.XmlGetAttribute(n, "id", ""), 0);
				}
			} catch (Exception ex) {
				Console.WriteLine("load_joy_pages()");
				Console.WriteLine(ex.ToString());
			}
		}

		private void load_info_xml(string file_name) {
			m_world.Clear();
			m_world_hash_table.Clear();
			try {
				XmlDocument xmlDocument = new XmlDocument();
				xmlDocument.Load(file_name);
				if (xmlDocument.DocumentElement == null || xmlDocument.DocumentElement.ChildNodes.Count <= 0)
					return;
				foreach (XmlNode n in xmlDocument.DocumentElement.ChildNodes) {
					GvoWorldInfo.Info t = GvoWorldInfo.Info.FromXml(n);
					if (t != null) {
						m_world.Add((hittest)t);
						m_world_hash_table.Add(t);
					}
				}
			} catch (Exception ex) {
				Console.WriteLine("load_info_xml()");
				Console.WriteLine(ex.ToString());
			}
		}

		private void write_info_xml(string file_name) {
			XmlDocument xmlDocument = new XmlDocument();
			xmlDocument.AppendChild((XmlNode)xmlDocument.CreateXmlDeclaration("1.0", "UTF-8", (string)null));
			xmlDocument.AppendChild((XmlNode)xmlDocument.CreateElement("info_root"));
			foreach (GvoWorldInfo.Info info in m_world)
				info.WriteInfoXml(xmlDocument.DocumentElement);
			xmlDocument.Save(file_name);
		}

		/*-------------------------------------------------------------------------
		 경유 퀘스트: 퀘스트의 중간 목적지(via. 공략에 나오는 장소)마다 그 장소의 "경유 퀘스트"에 넣는다
		 받는 도시의 [퀘스트] 줄이 원본이고, 여기서 만드는 것은 그 사본이다(파일에는 없다)
		---------------------------------------------------------------------------*/
		public const string VIA_SEPARATOR = " → ";
		private void build_via_quests() {
			foreach (Info from in m_world) {
				Info.Group g = from.GetGroup(Info.GroupIndex._14);
				if (g == null) continue;
				for (int k = 0; k < g.GetCount(); k++) {
					Info.Group.Data d = g.GetData(k);
					if (d.Via == "") continue;
					foreach (string place in d.Via.Split(new string[] { VIA_SEPARATOR }, StringSplitOptions.RemoveEmptyEntries)) {
						if (place == from.Name) continue;		// 받는 도시에는 이미 있다
						Info to = FindInfo(place);
						if (to != null) to.AddViaQuest(d, from.Name);
					}
				}
			}
		}

		// is_append 면 이미 읽은 항목을 지우지 않고 뒤에 붙인다
		private void load_items_xml(string file_name, bool is_append) {
			try {
				XmlDocument xmlDocument = new XmlDocument();
				xmlDocument.Load(file_name);
				if (xmlDocument.DocumentElement == null || xmlDocument.DocumentElement.ChildNodes.Count <= 0)
					return;
				foreach (XmlNode n in xmlDocument.DocumentElement.ChildNodes) {
					if (n.Attributes != null && n.Attributes["name"] != null) {
						GvoWorldInfo.Info info = FindInfo(n.Attributes["name"].Value);
						if (info != null)
							info.LoadItemsXml(n, is_append);
					}
				}
			} catch (Exception ex) {
				Console.WriteLine("load_items_xml()");
				Console.WriteLine(ex.ToString());
			}
		}

		private void write_items_xml(string file_name) {
			XmlDocument xmlDocument = new XmlDocument();
			xmlDocument.AppendChild((XmlNode)xmlDocument.CreateXmlDeclaration("1.0", "UTF-8", (string)null));
			xmlDocument.AppendChild((XmlNode)xmlDocument.CreateElement("cityinfo_root"));
			foreach (GvoWorldInfo.Info info in m_world)
				info.WriteItemsXml(xmlDocument.DocumentElement);
			xmlDocument.Save(file_name);
		}

		private void load_domains_xml(string init_file_name, string local_domaininfo_file_name) {
			string filename = !File.Exists(local_domaininfo_file_name) ? init_file_name : local_domaininfo_file_name;
			try {
				XmlDocument xmlDocument = new XmlDocument();
				xmlDocument.LoadXml(safe_file.ReadText(filename));
				if (xmlDocument.DocumentElement == null || xmlDocument.DocumentElement.ChildNodes.Count <= 0)
					return;
				foreach (XmlNode node in xmlDocument.DocumentElement.ChildNodes) {
					if (node.Attributes["name"] != null) {
						GvoWorldInfo.Info info = FindInfo(node.Attributes["name"].Value);
						if (info != null && info.CityInfo != null)
							info.CityInfo.LoadDomainXml(node);
					}
				}
			} catch (Exception ex) {
				if (filename == local_domaininfo_file_name) safe_file.MarkUnread(filename);
				Console.WriteLine("load_domains_xml()");
				Console.WriteLine(ex.ToString());
			}
		}

		public bool WriteDomains(string file_name) {
			try {
				XmlDocument xmlDocument = new XmlDocument();
				xmlDocument.AppendChild((XmlNode)xmlDocument.CreateXmlDeclaration("1.0", "UTF-8", (string)null));
				xmlDocument.AppendChild((XmlNode)xmlDocument.CreateElement("domaininfo_root"));
				foreach (GvoWorldInfo.Info info in m_world) {
					if (info.CityInfo != null)
						info.CityInfo.WriteDomainXml((XmlNode)xmlDocument.DocumentElement);
				}
				using (MemoryStream ms = new MemoryStream()) {
					xmlDocument.Save(ms);
					safe_file.WriteBytes(file_name, ms.ToArray());
				}
			} catch (Exception ex) {
				Console.WriteLine("WriteDomains()");
				Console.WriteLine(ex.ToString());
				return false;
			}
			return true;
		}

		/*-------------------------------------------------------------------------
		 InfoType
		---------------------------------------------------------------------------*/
		public static string GetInfoTypeString(GvoWorldInfo.InfoType __type) {
			return EnumParserUtility<GvoWorldInfo.InfoType>.ToString(GvoWorldInfo.m_infotype_enum_param, __type, "불명");
		}

		public static GvoWorldInfo.InfoType GetInfoTypeFromString(string str) {
			return EnumParserUtility<GvoWorldInfo.InfoType>.ToEnum(GvoWorldInfo.m_infotype_enum_param, str, GvoWorldInfo.InfoType.City);
		}

		public static string GetServerStringForShare(GvoWorldInfo.Server _server) {
			switch (_server) {
				case GvoWorldInfo.Server.Polaris:
					return "polaris";
				case GvoWorldInfo.Server.Eirene:
					return "eirene";
				default:
					return "helene";
			}
		}

		/*-------------------------------------------------------------------------
		 서버명으로 Server 를 얻는다
		---------------------------------------------------------------------------*/
		public static Server GetServerFromString(string str) {
			return EnumParserUtility<GvoWorldInfo.Server>.ToEnum(GvoWorldInfo.m_server_enum_param, str, GvoWorldInfo.Server.Unknown);
		}

		/*-------------------------------------------------------------------------
		 서버 표시명을 얻는다
		---------------------------------------------------------------------------*/
		// 서버의 짧은 이름: 폴섭, 헬섭, 엘섭(에이레네. 사용자 결정 2026-12-25. 자리가 좁은 정보 창에만 쓴다. 알림은 긴 이름 그대로)
		public static string GetServerShortString(Server _server) {
			string s = GetServerString(_server);
			// 첫 글자만 쓴다: 폴, 헬, 에(사용자 결정 2026-12-26)
			return (s.Length > 0) ? s.Substring(0, 1) : "";
		}
		public static string GetServerString(Server _server) {
			return EnumParserUtility<GvoWorldInfo.Server>.ToString(GvoWorldInfo.m_server_enum_param, _server, "");
		}

		/*-------------------------------------------------------------------------
		 국명을 얻는다
		---------------------------------------------------------------------------*/
		public static string GetCountryString(Country _country) {
			return EnumParserUtility<GvoWorldInfo.Country>.ToString(GvoWorldInfo.m_country_enum_param, _country, "무소속");
		}

		/*-------------------------------------------------------------------------
		 국명으로 Country 를 얻는다
		---------------------------------------------------------------------------*/
		public static GvoWorldInfo.Country GetCountryFromString(string str) {
			return EnumParserUtility<GvoWorldInfo.Country>.ToEnum(GvoWorldInfo.m_country_enum_param, str, GvoWorldInfo.Country.Unknown);
		}

		/*-------------------------------------------------------------------------
		 도시의 종류를 얻는다
		---------------------------------------------------------------------------*/
		public static string GetCityTypeString(CityType _city_type) {
			return EnumParserUtility<GvoWorldInfo.CityType>.ToString(GvoWorldInfo.m_citytype_enum_param, _city_type, "불명");
		}

		public static GvoWorldInfo.CityType GetCityTypeFromString(string str) {
			return EnumParserUtility<GvoWorldInfo.CityType>.ToEnum(GvoWorldInfo.m_citytype_enum_param, str, GvoWorldInfo.CityType.City);
		}

		/*-------------------------------------------------------------------------
		 동맹 상태를 얻는다
		---------------------------------------------------------------------------*/
		public static string GetAllianceTypeString(AllianceType _alliance) {
			return EnumParserUtility<GvoWorldInfo.AllianceType>.ToString(GvoWorldInfo.m_alliancetype_enum_param, _alliance, "동맹없음");
		}

		public static GvoWorldInfo.AllianceType GetAllianceTypeFromString(string str) {
			return EnumParserUtility<GvoWorldInfo.AllianceType>.ToEnum(GvoWorldInfo.m_alliancetype_enum_param, str, GvoWorldInfo.AllianceType.Unknown);
		}

		/*-------------------------------------------------------------------------
		 문화권을 얻는다
		---------------------------------------------------------------------------*/
		public static string GetCulturalSphereString(CulturalSphere cs) {
			return EnumParserUtility<GvoWorldInfo.CulturalSphere>.ToString(GvoWorldInfo.m_culturalsphere_enum_param, cs, "불명");
		}

		public static GvoWorldInfo.CulturalSphere GetCulturalSphereFromString(string str) {
			return EnumParserUtility<GvoWorldInfo.CulturalSphere>.ToEnum(GvoWorldInfo.m_culturalsphere_enum_param, str, GvoWorldInfo.CulturalSphere.Unknown);
		}

		/*-------------------------------------------------------------------------
		 도시, 상륙지, 2차필드, 교외 또는 해역 하나에 대한 정보
		---------------------------------------------------------------------------*/
		public class Info : hittest, IDictionaryNode<string> {
			private string[] m_group_name_tbl = new string[]{
												"[교역]", "[도구]", "[공방]", "[인물]",
												"[배]", "[조선공]", "[대포]", "[추가장갑]",
												"[돛]", "[선수상]", "[행상인]", "[주점 종업원]", "[부관]",
												"[할 일]", "[서고 지도]", "[퀘스트]",
												"",
											};

			// 판정용 여백
			const int CHECK_MARGIN = 10;

			private string m_name;        // 이름
			private InfoType m_info_type;    // 종류(도시등)
			private int m_url_index;        // URL번호
			private string m_url;            // URL 그 자체
											 // 직접 링크
			private GvoWorldInfo.Server m_server;         // 플레이 중인 서버
			private GvoWorldInfo.CityInfo m_cityinfo;        // 도시정보
			private GvoWorldInfo.SeaInfo m_seainfo;   // 해역정보

			private string m_memo;        // 메모
			private string[] m_memo_div_lines;  // 행 단위로 분할된 메모

			private Point m_string_offset1; // 도시명표시용 오프셋(아이콘 대)
			private Point m_string_offset2; // 도시명표시용 오프셋(아이콘 소)
			private d3d_sprite_rects.rect m_icon_rect;  // 아이콘 대 사각형
			private d3d_sprite_rects.rect m_small_icon_rect;    // 아이콘 소 사각형
			private d3d_sprite_rects.rect m_string_rect;        // 문자표시용 사각형

			private List<Group> m_groups;    // group_index 만큼의 데이터
			private Group m_via_group;       // 경유 퀘스트(다른 곳에서 받아 이 장소를 거쳐 가는 퀘스트). 파일의 그룹이 아니라 읽은 뒤에 만든다

			/*-------------------------------------------------------------------------

			---------------------------------------------------------------------------*/
			public string Key { get { return m_name; } }
			public string Name { get { return m_name; } }
			public InfoType InfoType { get { return m_info_type; } }
			public string InfoTypeStr { get { return GvoWorldInfo.GetInfoTypeString(m_info_type); } }
			public int UrlIndex { get { return m_url_index; } }
			public int JoyId { get; set; }		// 대항해시대 조이의 페이지 번호. 없으면 0
			public string Url { get { return m_url; } }

			public GvoWorldInfo.Server MyServer { get { return m_server; } }
			// 동맹국
			public GvoWorldInfo.Country MyCountry {
				get {
					if (m_cityinfo == null) return GvoWorldInfo.Country.Unknown;
					return m_cityinfo.GetDomain(m_server);
				}
			}
			public string CountryStr { get { return GvoWorldInfo.GetCountryString(this.MyCountry); } }
			public string Lang1 {
				get {
					if (this.m_cityinfo != null)
						return this.m_cityinfo.Lang1;
					else
						return "";
				}
			}
			public string Lang2 {
				get {
					if (this.m_cityinfo != null)
						return this.m_cityinfo.Lang2;
					else
						return "";
				}
			}
			public int Sakaba {
				get {
					if (this.m_cityinfo != null)
						return this.m_cityinfo.Sakaba;
					else
						return 0;
				}
			}

			public GvoWorldInfo.CityType CityType {
				get {
					if (m_cityinfo == null) return GvoWorldInfo.CityType.City;
					return m_cityinfo.CityType;
				}
			}
			public string CityTypeStr { get { return GvoWorldInfo.GetCityTypeString(CityType); } }
			public GvoWorldInfo.AllianceType AllianceType {
				get {
					if (m_cityinfo == null) return GvoWorldInfo.AllianceType.Unknown;
					return m_cityinfo.AllianceType;
				}
			}
			public string AllianceTypeStr { get { return GvoWorldInfo.GetAllianceTypeString(this.AllianceType); } }
			public GvoWorldInfo.CulturalSphere CulturalSphere {
				get {
					if (m_cityinfo == null) return GvoWorldInfo.CulturalSphere.Unknown;
					return m_cityinfo.CulturalSphere;
				}
			}
			public string CulturalSphereStr { get { return GvoWorldInfo.GetCulturalSphereString(this.CulturalSphere); } }

			public GvoWorldInfo.SeaInfo SeaInfo {
				get { return m_seainfo; }
				internal set { m_seainfo = value; }
			}
			public GvoWorldInfo.CityInfo CityInfo {
				get { return m_cityinfo; }
				internal set { m_cityinfo = value; }
			}

			// 메모전체
			// 행 단위는 전용 함수를 쓸 것
			public string Memo {
				get { return m_memo; }
				set {
					m_memo = value;
					div_memo_lines();
				}
			}
			public bool IsUrl {
				get {
					if (UrlIndex >= 0) return true;
					if (Url != "") return true;
					return false;
				}
			}

			public Point StringOffset1 { get { return m_string_offset1; } }
			public Point StringOffset2 { get { return m_string_offset2; } }
			public d3d_sprite_rects.rect IconRect { get { return m_icon_rect; } }
			public d3d_sprite_rects.rect SmallIconRect { get { return m_small_icon_rect; } }
			public d3d_sprite_rects.rect NameRect { get { return m_string_rect; } set { m_string_rect = value; } }

			// 툴팁
			public string TooltipString { get { return __get_tool_tip_string(); } }

			// 육로 연결(place_links.txt). 이름만 둔다. 툴팁에 쓴다
			private List<string> m_link_from = new List<string>();	// 이곳으로 들어오는 곳
			private List<string> m_link_to = new List<string>();	// 이곳에서 갈 수 있는 곳
			internal void ClearLinks() { m_link_from.Clear(); m_link_to.Clear(); }
			internal void AddLinkFrom(string name) { if (!m_link_from.Contains(name)) m_link_from.Add(name); }
			internal void AddLinkTo(string name) { if (!m_link_to.Contains(name)) m_link_to.Add(name); }

			/*-------------------------------------------------------------------------

			---------------------------------------------------------------------------*/
			private Info() {
				int i = 0;
				m_groups = new List<Group>();
				foreach (string s in m_group_name_tbl) {
					m_groups.Add(new Group(s, this, i++));
				}
				m_via_group = new Group("[경유 퀘스트]", this, (int)GroupIndex._14);

				m_memo = "";
				div_memo_lines();

				// 판정용 사각형을 지정해 둔다
				base.rect = new Rectangle(-CHECK_MARGIN,
													-CHECK_MARGIN,
													CHECK_MARGIN * 2,
													CHECK_MARGIN * 2);

				m_server = GvoWorldInfo.Server.Helene;   // 초기값은 헬레네
				m_cityinfo = null;
				m_seainfo = null;

				m_icon_rect = null;
				m_small_icon_rect = null;
				m_string_rect = null;
			}

			/*-------------------------------------------------------------------------
			 지정된 아이템이 있는지 얻는다
			 완전 일치로만 조사
			---------------------------------------------------------------------------*/
			public Group.Data HasItem(string find_item) {
				foreach (Group g in m_groups) {
					Group.Data d = g.HasItem(find_item);
					if (d != null) return d;
				}
				return null;
			}

			/*-------------------------------------------------------------------------
			 메모 읽기
			---------------------------------------------------------------------------*/
			public void LoadMemo(string path) {
				// 파일명작성
				path += m_name + "_memo.txt";

				if (!File.Exists(path)) return;  // 파일을 찾을 수 없습니다

				try {
					m_memo = safe_file.ReadText(path);
					div_memo_lines();
				} catch {
					// 읽기실패
					m_memo = "";
				}
			}

			/*-------------------------------------------------------------------------
			 메모 기록
			---------------------------------------------------------------------------*/
			public void WriteMemo(string path) {
				// 파일명작성
				path += m_name + "_memo.txt";

				// 메모 정보가 없으면 기록하지 않는다
				if (m_memo == "") {
					if (safe_file.IsUnread(path)) return;		// 비운 것이 아니라 읽지 못한 것이다
					// 파일이 있으면 삭제한다
					file_ctrl.RemoveFile(path);
					return;
				}

				try {
					safe_file.WriteText(path, Memo);
				} catch {
					// 기록 실패
				}
			}

			/*-------------------------------------------------------------------------
			 가르쳐 주는 사람을 조사
			 가르쳐 주는 사람이 없으면 null 을 반환한다
			---------------------------------------------------------------------------*/
			public string LearnPerson(string find_str) {
				Group.Data d = m_groups[(int)GroupIndex._3].HasItem(find_str);
				if (d == null) return null;
				return d.Price;
			}

			/*-------------------------------------------------------------------------
			 경유 퀘스트를 넣는다(같은 퀘스트는 한 번만)
			---------------------------------------------------------------------------*/
			internal void AddViaQuest(Group.Data quest, string from) {
				for (int k = 0; k < m_via_group.GetCount(); k++) {
					Group.Data d = m_via_group.GetData(k);
					if ((d.Name == quest.Name) && (d.ViaFrom == from)) return;
				}
				m_via_group.Add(quest.CloneVia(this, from));
			}

			/*-------------------------------------------------------------------------
			 개수를 얻는다
			---------------------------------------------------------------------------*/
			public int GetCount(GroupIndex index) {
				if (index == GroupIndex.via) return m_via_group.GetCount();
				if (index < 0) return 0;
				if (index >= GroupIndex.max) return 0;
				return m_groups[(int)index].GetCount();
			}

			/*-------------------------------------------------------------------------
			 그룹을 얻는다
			---------------------------------------------------------------------------*/
			public Group GetGroup(GroupIndex index) {
				if (index == GroupIndex.via) return m_via_group;
				if (index < 0) return null;
				if (index >= GroupIndex.max) return null;
				return m_groups[(int)index];
			}

			/*-------------------------------------------------------------------------
			 그룹명으로 데이터를 얻는다
			---------------------------------------------------------------------------*/
			private Info.Group get_group(string name) {
				foreach (GvoWorldInfo.Info.Group group in m_groups) {
					if (group.Name == name) {
						return group;
					}
				}
				return null;
			}

			/*-------------------------------------------------------------------------
			 데이터를 얻는다
			---------------------------------------------------------------------------*/
			public Group.Data GetData(GroupIndex index, int data_index) {
				Group g = GetGroup(index);
				if (g == null) return null;
				return g.GetData(data_index);
			}

			/*-------------------------------------------------------------------------
			 참조용으로 데이터 갱신
			---------------------------------------------------------------------------*/
			private bool m_is_tax;
			public bool IsTax { get { return m_is_tax; } }		// 내 캐릭터에게 관세가 붙는 도시인가
			public void UpdateDomains(GvoItemTypeDatabase type, GvoWorldInfo.Server server, GvoWorldInfo.Country my_country) {
				m_server = server;  // 플레이 중인 서버 갱신
				foreach (Group g in m_groups) {
					// 관세는 다른 나라 깃발의 도시에서 붙는다(제노바 같은 NPC 국가도 다른 나라 동맹항과 같다).
					// 깃발이 없는 곳(무소속)과 사그레스(관세 0% 인 도시)에는 붙지 않는다(사용자 확인 2026-12-25)
					m_is_tax = (this.MyCountry != my_country) && (this.MyCountry != Country.Unknown) && (this.Name != "사그레스");
					g.UpdateDomains(type, m_is_tax);
				}
			}

			// 보급항(교역소 등이 없는 작은 항구). 출처: dhoSQL 의 city."분류"
			private static readonly string[] SUPPLY_PORTS = new string[] {
				"우수아이아", "나르비크", "틱시", "페트로 파블롭스크", "만가제야", "시트카", "처칠", "배로우" };
			public bool IsSupplyPort { get { return (m_info_type == InfoType.City) && (Array.IndexOf(SUPPLY_PORTS, Name) >= 0); } }

			/*-------------------------------------------------------------------------
			 그리기용의 사각형을 갱신
			---------------------------------------------------------------------------*/
			public void UpdateDrawRects(gvt_lib lib, String name) {
				if (m_info_type == InfoType.Sea) return;

				if (m_info_type == InfoType.City) {
					switch (this.CityType) {
						case GvoWorldInfo.CityType.Capital:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_capital);
							break;
						case GvoWorldInfo.CityType.City:
							m_icon_rect = lib.icons.GetIcon(draw_infonames.is_big_city(this) ? icons.icon_index.map_city_territory : icons.icon_index.map_city);
							break;
						case GvoWorldInfo.CityType.CapitalIslam:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_capital_islam);
							break;
						case GvoWorldInfo.CityType.CityIslam:
							m_icon_rect = lib.icons.GetIcon(draw_infonames.is_big_city(this) ? icons.icon_index.map_city_islam_territory : icons.icon_index.map_city_islam);
							break;
					}
					// 보급항은 가상 도시처럼 작은 흰 네모(사용자 결정 2026-12)
					if (IsSupplyPort) m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_white_rect);
					// 지도를 줄였을 때도 같은 기호를 쓴다(등급을 어느 배율에서나 같은 모양으로 알아보게)
					m_small_icon_rect = m_icon_rect;
					//m_string_rect = lib.nameTexture.getRect(name);
				} else {
					switch (InfoType) {
						case InfoType.Shore:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_cyan_circle);
							break;
						// 2차 필드는 내륙 도시와, 농장은 개척도시와 같은 색(사용자 결정 2026-12)
						case InfoType.Shore2:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_magenta_circle);
							break;
						case InfoType.OutsideCity:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_orange_circle);
							break;
						case InfoType.PF:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_green_circle);
							break;
						// 도시는 네모, 걸어 들어가는 곳은 원으로 통일한다. 항구가 없는 도시는 작은 네모에 다른 색
						case InfoType.InlandCity:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_magenta_rect);
							break;
						case InfoType.GuildCity:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_green_rect);
							break;
						case InfoType.VirtualCity:
							m_icon_rect = lib.icons.GetIcon(icons.icon_index.map_white_rect);
							break;
					}
					m_small_icon_rect = m_icon_rect;        // 같은 아이콘을 사용한다
					//m_string_rect = lib.nameTexture.getRect(name);
				}
			}

			/*-------------------------------------------------------------------------
			 아이템의 그룹명을 얻는다
			---------------------------------------------------------------------------*/
			static public string GetGroupName(GroupIndex index) {
				switch (index) {
					case Info.GroupIndex._0: return "교역품";		// 교역소 주인이 파는 것만이 아니라 채집·낚시로 얻는 교역품(멸치 등)도 있다(사용자 결정 2026-12-25)
					case Info.GroupIndex._1: return "도구점";
					case Info.GroupIndex._2: return "공방";
					case Info.GroupIndex._3: return "인물";
					case Info.GroupIndex._4: return "배";
					case Info.GroupIndex._4_1: return "조선공";
					case Info.GroupIndex._5: return "대포";
					case Info.GroupIndex._6: return "장갑";
					case Info.GroupIndex._7: return "돛";
					case Info.GroupIndex._8: return "선수상";
					case Info.GroupIndex._9: return "행상인";
					case Info.GroupIndex._10: return "주점 종업원";
					case Info.GroupIndex._11: return "부관";
					case Info.GroupIndex._12: return "보상·던전 (투자·거래 보상, 낚시, 재조사 보상, 진입 퀘스트, 유적, 던전)";
					case Info.GroupIndex._13: return "서고 지도 (이 도시의 서고에서 얻는 지도)";
					case Info.GroupIndex._14: return "퀘스트 (이 도시에서 받는 퀘스트)";
					case Info.GroupIndex.max: return "메모";
					case Info.GroupIndex.via: return "경유 퀘스트 (다른 곳에서 받아 이 장소를 거쳐 가는 퀘스트)";
				}
				return "기타";
			}

			/*-------------------------------------------------------------------------
			 메모의 행 수를 얻는다
			---------------------------------------------------------------------------*/
			public int GetMemoLines() {
				if (m_memo_div_lines == null) return 0;
				return m_memo_div_lines.Length;
			}

			/*-------------------------------------------------------------------------
			 메모를 얻는다
			 행 지정
			---------------------------------------------------------------------------*/
			public string GetMemo(int line_index) {
				if (line_index < 0) return "";
				if (line_index >= GetMemoLines()) return "";
				return m_memo_div_lines[line_index];
			}

			/*-------------------------------------------------------------------------
			 메모를 행 단위로 분할한다
			---------------------------------------------------------------------------*/
			private void div_memo_lines() {
				if (m_memo == "") {
					m_memo_div_lines = null;
				} else {
					m_memo_div_lines = m_memo.Split(new char[] { '\n' });
				}
			}

			/*-------------------------------------------------------------------------
			 아이템 DB 와 링크시킨다
			---------------------------------------------------------------------------*/
			internal void LinkItemDatabase(ItemDatabaseCustom item_db) {
				foreach (Group g in m_groups) {
					g.LinkItemDatabase(item_db, Name);
				}
			}

			/*-------------------------------------------------------------------------
			 HP 를 여는 tooltip 을 얻는다
			---------------------------------------------------------------------------*/
			public string GetToolTipString_HP() {
				if (!IsUrl) return null;        // URL 이 등록되어 있지 않다

				if (UrlIndex != -1) {
					return "인벤 지리 DB\n클릭으로 브라우저 열기";
				} else {
					return "인벤 지리 DB 목록\n클릭으로 브라우저 열기";
				}
			}

			/*-------------------------------------------------------------------------
			 전체검색
			 장소 이름은 GvoWorldInfo.FindAll() 에서 먼저 찾는다
			---------------------------------------------------------------------------*/
			public void FindAll(string find_string, List<GvoDatabase.Find> list, GvoDatabase.Find.FindHandler handler) {
				// 언어
				if (handler(Lang1, find_string)) {
					list.Add(new GvoDatabase.Find(Name, Lang1));
				}
				if (handler(Lang2, find_string)) {
					list.Add(new GvoDatabase.Find(Name, Lang2));
				}

				// 아이템에서 검색
				foreach (Group g in m_groups) {
					g.FindAll(find_string, list, Name, handler);
				}
			}

			/*-------------------------------------------------------------------------
			 전체검색
			 종류별 검색용
			---------------------------------------------------------------------------*/
			public void FindAll_FromType(string find_string, List<GvoDatabase.Find> list, GvoDatabase.Find.FindHandler handler) {
				// 아이템에서 검색
				foreach (Group g in m_groups) {
					g.FindAll_FromType(find_string, list, Name, handler);
				}
			}

			/*-------------------------------------------------------------------------
			 툴팁용 문자열 취득
			---------------------------------------------------------------------------*/
			private string __get_tool_tip_string() {
				string tip = Name + "\n";
				if (SeaInfo != null) {
					// 해역
					return tip + SeaInfo.TooltipString;
				} else {
					// 그 밖의 것
					switch (InfoType) {
						case GvoWorldInfo.InfoType.City:
							switch (AllianceType) {
								case GvoWorldInfo.AllianceType.Unknown:
								case GvoWorldInfo.AllianceType.Piratical:
									tip += AllianceTypeStr;
									break;
								case GvoWorldInfo.AllianceType.Alliance:
									tip += AllianceTypeStr + " " + CountryStr;
									break;
								case GvoWorldInfo.AllianceType.Capital:
								case GvoWorldInfo.AllianceType.Territory:
									tip += CountryStr + " " + AllianceTypeStr;
									break;
							}
							tip += "\n종류:" + CityTypeStr;
							tip += "\n문화권:" + CulturalSphereStr;

							// 사용언어
							if (Lang1 != "") tip += "\n사용언어:" + Lang1;
							if (Lang2 != "") tip += "\n사용언어:" + Lang2;
							break;
						case GvoWorldInfo.InfoType.Sea:
						case GvoWorldInfo.InfoType.Shore:
						case GvoWorldInfo.InfoType.Shore2:
						case GvoWorldInfo.InfoType.OutsideCity:
						case GvoWorldInfo.InfoType.PF:
							tip += InfoTypeStr;
							break;
					}
					// 육로 연결
					if (m_link_from.Count > 0) tip += (tip.EndsWith("\n") ? "" : "\n") + "들어가는 곳:" + String.Join(", ", m_link_from.ToArray());
					if (m_link_to.Count > 0) tip += (tip.EndsWith("\n") ? "" : "\n") + "이어진 곳:" + String.Join(", ", m_link_to.ToArray());
					return tip;
				}
			}


			internal static GvoWorldInfo.Info FromXml(XmlNode n) {
				if (n == null)
					return (GvoWorldInfo.Info)null;
				if (n.ChildNodes == null)
					return (GvoWorldInfo.Info)null;
				if (n.Name != "info")
					return (GvoWorldInfo.Info)null;
				if (n.Attributes["name"] == null)
					return (GvoWorldInfo.Info)null;
				GvoWorldInfo.Info info = new GvoWorldInfo.Info();
				info.m_name = Useful.XmlGetAttribute(n, "name", info.m_name);
				//info.position = Useful.XmlGetPoint(n, "position", info.position);
				// 측량 데이터는 현재 맵크기의 4배에 해당하므로, 위치를 1/4로 줄여준다.
				Point xmlPosition = Useful.XmlGetPoint(n, "position", info.position);
				xmlPosition.X = (int)(xmlPosition.X / 4);
				xmlPosition.Y = (int)(xmlPosition.Y / 4);
				info.position = xmlPosition;

				String angleStr = Useful.XmlGetAttribute(n, "angle", "0");
				// 360 도 단위 이므로 (반대방향이므로 360 - 각도를 해준 값을) 360으로 나눈 나머지에 PI / 180을 곱해준다. 
				int angle = (360 - Int32.Parse(angleStr)) % 360;
				float rad_angle = (float)(angle * Math.PI / 180.0f);
				info.angle = rad_angle;

				info.m_url_index = Useful.ToInt32(Useful.XmlGetAttribute(n, "url_index", ""), -1);
				info.m_url = "";
				if (info.m_url_index == -1)
					info.m_url = Useful.XmlGetAttribute(n, "url_string", info.m_url);
				info.m_info_type = GvoWorldInfo.GetInfoTypeFromString(Useful.XmlGetAttribute(n, "info_type", ((object)info.m_info_type).ToString()));
				info.m_string_offset1 = Useful.XmlGetPoint(n, "name_offset1", info.m_string_offset1);
				info.m_string_offset2 = Useful.XmlGetPoint(n, "name_offset2", info.m_string_offset2);
				foreach (XmlNode node in n.ChildNodes) {
					GvoWorldInfo.SeaInfo seaInfo = GvoWorldInfo.SeaInfo.FromXml(node, info.m_name);
					if (seaInfo != null)
						info.m_seainfo = seaInfo;
					GvoWorldInfo.CityInfo cityInfo = GvoWorldInfo.CityInfo.FromXml(node, info.m_name);
					if (cityInfo != null)
						info.m_cityinfo = cityInfo;
				}
				return info;
			}

			internal void WriteInfoXml(XmlElement p_node) {
				XmlNode node = Useful.XmlAddNode((XmlNode)p_node, "info", Name);
				write_info_sub(node);
				if (m_cityinfo != null)
					m_cityinfo.WriteXml(node);
				if (m_seainfo == null)
					return;
				m_seainfo.WriteXml(node);
			}

			internal void LoadItemsXml(XmlNode n, bool is_append) {
				if (n.ChildNodes == null || n.ChildNodes.Count <= 0)
					return;
				foreach (XmlNode n1 in n.ChildNodes) {
					if (n1.Attributes["name"] != null) {
						Group group = get_group(n1.Attributes["name"].Value);
						if (group != null)
							group.LoadXml(n1, is_append);
					}
				}
			}

			private void write_info_sub(XmlNode node) {
				Useful.XmlAddPoint(node, "position", position);
				if (m_url_index == -1)
					Useful.XmlAddAttribute(node, "url_string", m_url);
				else
					Useful.XmlAddAttribute(node, "url_index", m_url_index.ToString());
				Useful.XmlAddAttribute(node, "info_type", ((object)m_info_type).ToString());
				Useful.XmlAddPoint(node, "name_offset1", m_string_offset1);
				Useful.XmlAddPoint(node, "name_offset2", m_string_offset2);
			}

			internal void WriteItemsXml(XmlElement xmlElement) {
				XmlNode xmlNode = Useful.XmlAddNode((XmlNode)xmlElement, "cityinfo", Name);
				foreach (Group group in m_groups)
					group.WriteInfoXml(xmlNode);
				if (xmlNode.ChildNodes.Count > 0)
					return;
				xmlElement.RemoveChild(xmlNode);
			}

			public enum GroupIndex {
				_0,  // 교역
				_1,  // 도구
				_2,  // 공방
				_3,  // 인물
				_4,  // 조선소주인
				_4_1,   // 조선공
				_5,  // 대포
				_6,  // 추가장갑
				_7,  // 돛
				_8,  // 선수상
				_9,  // 행상인
				_10,  // 주점 종업원
				_11,  // 부관
				_12,  // 할 일(투자·거래 보상, 낚시, 재조사 보상, 진입 퀘스트, 유적, 던전)
				_13,  // 서고 지도(그 도시의 서고에서 얻는 지도)
				_14,  // 퀘스트(그 도시에서 받는 퀘스트)
				max,
				via,  // 경유 퀘스트. 파일의 그룹이 아니다(m_groups 에 없다). GetGroup·GetCount 로만 얻는다
			};

			/*-------------------------------------------------------------------------
			 데이터그룹
			---------------------------------------------------------------------------*/
			public class Group {
				/*-------------------------------------------------------------------------
				 
				---------------------------------------------------------------------------*/
				private string m_name;        // 이름
				private List<Data> m_datas;   // 데이터
				private GvoWorldInfo.Info m_info;
				private int m_index;

				/*-------------------------------------------------------------------------
				 
				---------------------------------------------------------------------------*/
				public string Name { get { return m_name; } }
				public GvoWorldInfo.Info Info { get { return m_info; } }
				public int Index { get { return m_index; } }

				/*-------------------------------------------------------------------------
				 
				---------------------------------------------------------------------------*/
				public Group(string name, GvoWorldInfo.Info info, int index) {
					m_name = name;
					m_info = info;
					m_index = index;
					m_datas = new List<Data>();
				}

				/*-------------------------------------------------------------------------
				 지정된 아이템이 있는지 얻는다
				 완전 일치로만 조사
				---------------------------------------------------------------------------*/
				public Data HasItem(string find_item) {
					foreach (Data d in m_datas) {
						if (d.Name == find_item) return d;
					}
					return null;
				}

				/*-------------------------------------------------------------------------
				 무역상인과 번역가 플래그를 얻는다
				 덤으로 행상인 플래그를 설정한다
				---------------------------------------------------------------------------*/
				public int GetSakabaFlag() {
					int flag = 0;
					foreach (Data d in m_datas) {
						if (d.Tag == "@") {  // 번역가
							flag |= 4;
						} else if (d.Tag == "#") {   // 무역상인
							flag |= 8;
						} else if (d.Tag == "") {
							// 행상인 취급
							d.Tag = "-";
						}
					}
					return flag;
				}

				/*-------------------------------------------------------------------------
				 개수를 얻는다
				---------------------------------------------------------------------------*/
				public int GetCount() {
					return m_datas.Count;
				}

				/*-------------------------------------------------------------------------
				 데이터를 얻는다
				---------------------------------------------------------------------------*/
				public Data GetData(int index) {
					if (index < 0) return null;
					if (index >= GetCount()) return null;
					return m_datas[index];
				}

				/*-------------------------------------------------------------------------
				 데이터를 갱신한다
				---------------------------------------------------------------------------*/
				internal void UpdateDomains(GvoItemTypeDatabase item_type_db, bool is_tax) {
					foreach (Data d in m_datas) {
						d.UpdateDomains(item_type_db, is_tax);
					}
				}

				/*-------------------------------------------------------------------------
				 아이템 DB 와 링크시킨다
				---------------------------------------------------------------------------*/
				internal void LinkItemDatabase(ItemDatabaseCustom item_db, string name) {
					foreach (Data d in m_datas) {
						d.LinkItemDatabase(item_db, name);
					}
				}

				/*-------------------------------------------------------------------------
				 전체검색
				---------------------------------------------------------------------------*/
				public void FindAll(string find_string, List<GvoDatabase.Find> list, string info_name, GvoDatabase.Find.FindHandler handler) {
					foreach (Data d in m_datas) {
						if (handler(d.Name, find_string)) {
							list.Add(new GvoDatabase.Find(GvoDatabase.Find.FindType.Data, info_name, d));
						}
						// 할 일은 price 에 조건과 목적지가 들어 있다. 이름을 앞에 보이고 한 번만 넣는다
						if (m_index >= (int)GroupIndex._12) {
							if (!handler(d.Name, find_string) && handler(d.Price, find_string)) {
								list.Add(new GvoDatabase.Find(GvoDatabase.Find.FindType.Data, info_name, d));
							}
							continue;
						}
						if (handler(d.Price, find_string)) {
							list.Add(new GvoDatabase.Find(GvoDatabase.Find.FindType.DataPrice, info_name, d));
						}
					}
				}

				/*-------------------------------------------------------------------------
				 전체검색
				 종류별 검색용
				---------------------------------------------------------------------------*/
				public void FindAll_FromType(string find_string, List<GvoDatabase.Find> list, string info_name, GvoDatabase.Find.FindHandler handler) {
					foreach (Data d in m_datas) {
						if (handler(d.Type, find_string)) {
							list.Add(new GvoDatabase.Find(GvoDatabase.Find.FindType.Data, info_name, d));
						}
					}
				}

				internal void Add(Data d) {
					m_datas.Add(d);
				}

				internal void LoadXml(XmlNode n, bool is_append) {
					if (!is_append) m_datas.Clear();
					if (n.ChildNodes == null || n.ChildNodes.Count <= 0)
						return;
					foreach (XmlNode nn in n.ChildNodes) {
						Data data = Data.FromXml(nn, m_info, m_index);
						if (data != null)
							m_datas.Add(data);
					}
				}

				internal void WriteInfoXml(XmlNode node) {
					if (m_datas.Count <= 0)
						return;
					XmlNode node1 = Useful.XmlAddNode(node, "group", Name);
					if (node1 == null)
						return;
					foreach (Data data in m_datas)
						data.WriteInfoXml(node1);
				}

				/*-------------------------------------------------------------------------
				 데이터
				---------------------------------------------------------------------------*/
				public class Data {
					private Info m_info;                    // 속해 있는 도시 등
					private string m_name;            // 이름
					private string m_tag;                // 태그
					private string m_tag2;            // 태그 2
					private int m_group_index;    // 속해 있는 그룹 번호

					// 외부 참조용
					private bool m_is_bonus_item;    // 명산품
					private string m_price;    // 가격, 인물명 등
					private Color m_color;        // 표시색
					private Color m_price_color;            // 가격용색
					private string m_investment;            // 필요한 가격액
					private string m_kind;                  // 출처의 분류(예: 대포 (선측포), 서고 지도)
					private string m_npc;                   // 파는 NPC(행상인 칸 등)
					private string m_note;                  // 입수 방법 메모(예: 금괴교환)
					private string m_progress = "";         // 팔기 시작하는 도시 발전도(숫자가 없으면 "필요")
					private string m_era = "";              // 파는 시대
					private int m_page_id;                  // 조이의 페이지 번호(퀘스트, 서고 지도). 없으면 0
					private string m_via = "";              // 퀘스트의 중간 목적지("알렉산드리아 → 바스라")
					private string m_title = "";            // 퀘스트를 끝내면 받는 호칭
					private string m_via_from = "";         // 경유 퀘스트의 사본이면 받는 도시
					private ItemDatabaseCustom.Data m_item_db;        // 아이템 DB 의 상세

					/*-------------------------------------------------------------------------
					 
					---------------------------------------------------------------------------*/
					public string Name { get { return m_name; } }
					public Info Info { get { return m_info; } }
					public bool IsBonusItem { get { return m_is_bonus_item; } }
					public string Price { get { return m_price; } }
					public string GroupIndexString { get { return GetGroupName(GroupIndex._0 + m_group_index); } }
					public Color Color { get { return m_color; } }
					public Color PriceColor { get { return m_price_color; } }
					public string Investment { get { return m_investment; } }
					public string Kind { get { return m_kind; } }
					public string Npc { get { return m_npc; } }
					public string Note { get { return m_note; } }
					public string Progress { get { return m_progress; } }
					public string Era { get { return m_era; } }
					public int PageId { get { return m_page_id; } }
					public string Via { get { return m_via; } }
					public string Title { get { return m_title; } }
					public string ViaFrom { get { return m_via_from; } }
					// 경유 퀘스트의 줄: 받는 곳과 경로를 내용 앞에 적는다
					internal Data CloneVia(Info to, string from) {
						Data d = (Data)MemberwiseClone();
						d.m_info = to;
						d.m_via_from = from;
						d.m_tag2 = "받는 곳: " + from + " / 경로: " + m_via + " / " + m_tag2;
						d.m_price = d.m_tag2;
						return d;
					}
					// 목록의 "조건" 칸: 투자 금액이 있으면 그것, 없으면 발전도·시대가 걸려 있다는 표시
					public string ConditionString {
						get {
							if (m_investment != "") return m_investment;
							if (m_progress != "") return "발전도";
							if (m_era != "") return "시대";
							return "";
						}
					}
					// 툴팁용. 조건이 없으면 ""
					public string ConditionToolTip {
						get {
							string str = "";
							if (m_investment != "") str += "\n필요 투자:" + investment_string();
							if (m_progress != "") str += "\n필요 발전도:" + m_progress;
							if (m_era != "") str += "\n파는 시대:" + m_era + "\n(월드 클락이 그 시대이거나, 그 시대의 호칭 \"때를 아는 자\"를 달면 팝니다)";
							if (m_title != "") str += "\n보상 호칭:" + m_title;
							return str;
						}
					}
					// "160k" 를 "160,000 두캇"으로
					private string investment_string() {
						string s = m_investment;
						int v;
						if (s.EndsWith("k") && int.TryParse(s.Substring(0, s.Length - 1), out v)) return (v * 1000).ToString("#,0") + " 두캇";
						if (int.TryParse(s, out v)) return v.ToString("#,0") + " 두캇";
						return s;
					}
					public ItemDatabaseCustom.Data ItemDb { get { return m_item_db; } }
					public bool HasTooltip { get { return (ItemDb == null) ? false : true; } }
					public string TooltipString {
						get {
							if ((m_tag == "~") || (m_tag == "^")) {
								// 사람은 아이템 DB 에 없다
								string info = (m_tag == "~") ? m_tag2.Replace(" / ", "\n") : "주점 종업원";
								if (m_kind != "") info = m_kind + "\n" + info;
								if (m_title != "") info += "\n보상 호칭: " + m_title;
								return Name + "\n" + info;
							}
							string str;
							if (ItemDb == null) {
								str = "명칭:" + Name;
								if (m_kind != "") str += "\n종류:" + m_kind;
								str += ConditionToolTip;
								str += "\n아이템DB에서 내용을 찾을 수 없습니다. \n";
								str += "명칭이 미묘하게 잘못되었거나 미지의 데이터입니다. \n";
							} else {
								str = getMixedToolTipString();
							}
							str += TaxToolTip;
							if (m_npc != "") str += "\n판매:" + m_npc;
							if (m_note != "") str += "\n입수:" + m_note;
							return str;
						}
					}
					public string Type {
						get {
							if (ItemDb == null) return (m_kind != "") ? m_kind : "불명";
							return ItemDb.Type;
						}
					}
					public ItemDatabaseCustom.Categoly Categoly {
						get {
							if (ItemDb == null) return ItemDatabaseCustom.Categoly.Unknown;
							return ItemDb.Categoly;
						}
					}
					public Color CategolyColor {
						get {
							if (ItemDb == null) return Color.Black;
							return ItemDb.CategolyColor;
						}
					}

					// [인물] 항목의 종류: "s" 스킬, "h" 우대 보고, "%" 레시피·물건
					public string Option { get { return m_tag; } }
					// 해역의 해상 NPC 줄(place/sea.xml): option "~", kind 가 이 값이다
					public const string SEA_NPC_KIND = "해상 NPC";
					public bool IsSeaNpc { get { return (m_tag == "~") && (m_kind == SEA_NPC_KIND); } }
					static public string GetPersonKind(string option) {
						switch (option) {
							case "s": return "스킬";
							case "h": return "우대 보고";
							case "%": return "레시피";
						}
						return "인물";
					}
					internal string Tag {
						get { return m_tag; }
						set { m_tag = value; }
					}
					internal string Tag2 { get { return m_tag2; } }

					/*-------------------------------------------------------------------------
					 
					---------------------------------------------------------------------------*/
					private Data(Info info, int index) {
						m_name = "unknown";
						m_tag = "";
						m_tag2 = "0";
						m_investment = "";
						m_kind = "";
						m_npc = "";
						m_note = "";

						m_info = info;
						m_group_index = index;

						// 외부 참조용
						m_is_bonus_item = false;
						m_price = "";
						m_color = Color.Black;
						m_price_color = Color.Black;
						m_item_db = null;
					}

					/*-------------------------------------------------------------------------
					 그리기용 색을 얻는다
					---------------------------------------------------------------------------*/
					private Color _get_color() {
						switch (m_tag) {
							//스킬
							case "s": return Color.Black;
							//보고
							case "h": return Color.DarkRed;
							//레시피
							//						case "%":		return Color.DarkGreen;

							// 가격 후보 목록에 포함
							case "*": return Color.Gray;
							// 가격으로 얻을 수 있다
							case "$": return Color.Blue;
							// 가격비교
							//레시피
							case "%": return Color.DarkGreen;
							// 번역가
							case "@": return Color.DarkRed;
							// 판매원
							case "+": return Color.MediumPurple;
							// 무역상인
							case "#": return Color.Green;
							// 행상인
							case "-": return Color.Gray;
							// 특수 행상인
							case "_": return Color.Gray;
							// 주점 종업원
							case "^": return Color.DarkMagenta;
							// 그 밖의 것
							default: return Color.Black;
						}
					}

					/*-------------------------------------------------------------------------
					 그리기용 가격을 얻는다
					 종류에 따라서는 가격이 아닌 것이 반환된다
					---------------------------------------------------------------------------*/
					private string _get_price() {
						switch (m_tag) {
							// 가격으로 얻을 수 있다
							case "$": return "가격";
							// 가격비교
							case "%": return "가격비교";
							// 번역가
							case "@": return "번역가";
							// 판매원
							case "+": return "판매원";
							// 무역상인
							case "#": return "무역상인";
							// 행상인
							case "-": return "행상인";
							// 특수 행상인
							case "_": return "행상인";
							// 주점 종업원
							case "^": return "종업원";
							// 인물, 부관. price 에 위치나 스킬을 적어 둔다
							case "~": return m_tag2;

							// 그 밖의 것
							default:
								return calc_price(false);
						}
					}

					/*-------------------------------------------------------------------------
					 가격을 얻는다
					 세율을 고려한다
					---------------------------------------------------------------------------*/
					private string calc_price(bool is_tax) {
						int p;
						if (!Int32.TryParse(m_tag2, out p)) p = 0;
						if (p <= 0) return "";		// 가격 자료가 없는 품목(-1)은 빈칸으로 둔다(사용자 결정 2026-12-25)
						if (is_tax) p = GetTaxPrice(p);
						return String.Format("{0:#,0}", p);
					}
					// 가격 자료가 없는 품목에 게임 화면에서 본 시세로 구한 100% 가격을 넣는다. 자료가 있으면 건드리지 않는다
					private bool m_is_learned_price;
					public bool IsLearnedPrice { get { return m_is_learned_price; } }
					public bool HasBasePrice { get { int p; return Int32.TryParse(m_tag2, out p) && (p > 0); } }
					public int BasePrice { get { int p; return Int32.TryParse(m_tag2, out p) ? p : 0; } }
					public bool SetLearnedPrice(int base_price) {
						if ((m_group_index != 0) || (base_price <= 0)) return false;
						if (HasBasePrice && !m_is_learned_price) return false;
						if (m_tag2 == base_price.ToString()) return false;
						m_tag2 = base_price.ToString();
						m_is_learned_price = true;
						if (m_info.InfoType == InfoType.City) m_price = calc_price(m_is_tax);
						return true;
					}

					/*-------------------------------------------------------------------------
					 업데이트
					---------------------------------------------------------------------------*/
					private bool m_is_tax;		// 목록의 가격에 관세를 더했는가(내 나라의 동맹항이 아닐 때)

					// 교역소 품목의 가격을 관세 없는 값과 관세를 더한 값으로 나란히 적는다
					// 관세율은 GvoWorldInfo.TaxRate(사용자가 고른 값). 실제 게임에서는 나라의 세력·작위·투자 순위·우호도에 따라 달라진다
					// (인벤 2011-04 글: 큰 나라 약 14%, 작은 나라 약 6~12%. 지금 서버의 값은 확인하지 못했다)
					private string TaxToolTip {
						get {
							int p;
							if ((m_group_index != 0) || (m_info.InfoType != InfoType.City) || !Int32.TryParse(m_tag2, out p) || (p <= 0)) return "";
							// 과세 여부는 따로 적지 않는다(사용자 결정 2026-12-25). 목록의 값이 내 나라와 이 도시의 나라로 정한 값이다
							return String.Format("\n100% 가격: {0:#,0}", p)
								+ (m_is_learned_price ? "\n(가격 자료가 없어 게임 화면에서 본 시세로 구한 값입니다)" : "");
						}
					}

					internal void UpdateDomains(GvoItemTypeDatabase item_type_db, bool is_tax) {
						m_is_tax = is_tax;
						// 색
						m_color = _get_color();
						m_price_color = m_color;

						// 교역품 전용 정보
						if (m_group_index == 0) {
							// 교역품
							// 명산품인지 조사
							m_is_bonus_item = item_type_db.IsBonusItem(Name);

							// 가격
							if (m_info.InfoType == InfoType.City) {
								if (item_type_db.IsNanbanTradeItem(Name)) m_price = "남만";
								else m_price = calc_price(is_tax);
							} else {
								update_rank(item_type_db);
							}
						} else {
							// 그 밖의 것
							m_is_bonus_item = false;

							// 가격
							if (m_group_index != 3) m_price = _get_price();
							else m_price = Tag2;                // 인물
						}
					}

					/*-------------------------------------------------------------------------
					 조달 등의 랭크를 갱신한다
					---------------------------------------------------------------------------*/
					private void update_rank(GvoItemTypeDatabase type) {
						int index = Useful.ToInt32(m_tag2, 0);

						switch (index) {
							case -1:
								m_price = "채집R" + rank_to_str(type.GetSaisyuRank(Name));
								m_price_color = Color.DarkCyan;
								break;
							case -2:
								m_price = "조달R" + rank_to_str(type.GetChotatuRank(Name));
								m_price_color = Color.Olive;
								break;
							case -3:
								// -3 은 예약되어 있지만, 데이터에는 포함되지 않는다
								m_price = "탐색";
								m_price_color = Color.DarkViolet;
								break;
							case 0:
							default:
								m_price = "낚시R" + rank_to_str(type.GetFishingRank(Name));
								m_price_color = Color.Gray;
								break;
						}
					}

					/*-------------------------------------------------------------------------
					 랭크를 문자열로 변환한다
					 R1~R19 이외는 ? 로 변환된다
					---------------------------------------------------------------------------*/
					private string rank_to_str(int rank) {
						if (rank < 1) return "?";
						if (rank >= 20) return "?";
						return rank.ToString();
					}

					/*-------------------------------------------------------------------------
					 아이템 DB 의 분류가 이 그룹에 어울리는지 얻는다
					 보닛(모자/보조돛), 호박(식료품/보석)처럼 이름이 같은 행을 구분하는 데 쓴다
					---------------------------------------------------------------------------*/
					private bool is_group_type(string type) {
						switch ((Info.GroupIndex)m_group_index) {
							case Info.GroupIndex._0: return ItemDatabase.GetCategolyFromType(type) != ItemDatabase.Categoly.Unknown;
							case Info.GroupIndex._3: return type.EndsWith("스킬") || (type == "보고");
							case Info.GroupIndex._4: return type.EndsWith("범선") || type.EndsWith("갤리") || (type == "선박");
							case Info.GroupIndex._5: return type.EndsWith("포");
							case Info.GroupIndex._6: return type == "추가장갑";
							case Info.GroupIndex._7: return type == "보조돛";
							case Info.GroupIndex._8: return type == "선수상";
							default: return (type != "가구") && (type != "문장") && (type != "아이템 효과");
						}
					}

					/*-------------------------------------------------------------------------
					 아이템 DB 와 링크시킨다
					---------------------------------------------------------------------------*/
					internal void LinkItemDatabase(ItemDatabaseCustom db, string info_name) {
						if (String.IsNullOrEmpty(Name)) return;
						// 사람과 할 일은 아이템이 아니다
						if ((m_tag == "~") || (m_tag == "^")) return;

						ItemDatabaseCustom.Data d = db.Find(Name, is_group_type);
#if DEBUG
						//						if(d == null){
						//							Debug.WriteLine(String.Format("{0} {1}", info_name, name));
						//						}
#endif
						m_item_db = d;
					}

					/*-------------------------------------------------------------------------
					 아이템명 변경에 대응한다
					---------------------------------------------------------------------------*/
					static private void update_rename(Data d) {
						// cityinfos.xml 이 한국어판 아이템명으로 정리되어 일본어 옛 이름은 더 이상 나오지 않는다.
						// 예전 데이터에 남아 있을 수 있는 한국어 옛 이름만 새 이름으로 바꾼다.
						switch (d.m_name) {
							case "원단 도구": {
									d.m_name = "재봉도구";
									d.m_tag2 = "10000";
								}
								break;
							case "회피 지도서 제 1권":
								d.m_name = "연격 지침서 제 1권";
								break;
							case "공격 지도서 제 1권":
								d.m_name = "맹공 지침서 제 1권";
								break;
							case "회복 지도서 제 1권":
								d.m_name = "활용 지침서 제 1권";
								break;
							case "방어 지도서 제 1권":
								d.m_name = "기수 지침서 제 1권";
								break;
							case "진찰실 제조법":
								d.m_name = "조선소재，진찰실";
								break;
							case "천자상":
								d.m_name = "천사상";
								break;
							case "해역":
								d.m_name = "지리";
								break;
							case "고급 상납품 포장":
								d.m_name = "고급 상납품 포장(NO.1)";
								break;
						}
					}

					/*-------------------------------------------------------------------------
					 상세와 섞은 툴팁용 문자열을 얻는다
					---------------------------------------------------------------------------*/
					private string getMixedToolTipString() {
						if (ItemDb == null) return "";

						string str = "명칭:" + this.ItemDb.Name + "\n";
						if (Categoly != ItemDatabaseCustom.Categoly.Unknown) {
							str += "종류:" + Type + "(카테고리" + ((int)Categoly + 1).ToString() + ")\n";
						} else {
							str += "종류:" + Type + "\n";
						}
						if (ConditionToolTip != "") str += ConditionToolTip.Substring(1) + "\n";
						if (!ItemDb.IsRegistered) str += "상태:" + ItemDb.StatusString + "\n";
						str += "설명:\n" + ItemDb.Document;
						// 배의 성능, 레시피 책의 내용
						string extra = item_extra.Get(ItemDb.Id, ItemDb.Name);
						if (extra != "") str += "\n\n" + extra;
						return str;
					}
					internal static Group.Data FromXml(XmlNode nn, Info info, int index) {
						Group.Data data = new Group.Data(info, index);
						data.m_name = Useful.XmlGetAttribute(nn, "name", data.m_name);
						data.m_tag = Useful.XmlGetAttribute(nn, "option", data.m_tag);
						data.m_tag2 = Useful.XmlGetAttribute(nn, "price", data.m_tag2);
						data.m_investment = Useful.XmlGetAttribute(nn, "investment", data.m_investment);
						data.m_kind = Useful.XmlGetAttribute(nn, "kind", data.m_kind);
						data.m_npc = Useful.XmlGetAttribute(nn, "npc", data.m_npc);
						data.m_note = Useful.XmlGetAttribute(nn, "note", data.m_note);
						data.m_progress = Useful.XmlGetAttribute(nn, "progress", data.m_progress);
						data.m_era = Useful.XmlGetAttribute(nn, "era", data.m_era);
						data.m_page_id = Useful.ToInt32(Useful.XmlGetAttribute(nn, "id", "0"), 0);
						data.m_via = Useful.XmlGetAttribute(nn, "via", data.m_via);
						data.m_title = Useful.XmlGetAttribute(nn, "title", data.m_title);
						return data;
					}

					internal void WriteInfoXml(XmlNode node) {
						XmlNode node1 = Useful.XmlAddNode(node, "item", Name);
						Useful.XmlAddAttribute(node1, "option", m_tag);
						if (m_tag2 != "0")
							Useful.XmlAddAttribute(node1, "price", m_tag2);
						Useful.XmlAddAttribute(node1, "investment", m_investment);
						if (m_kind != "") Useful.XmlAddAttribute(node1, "kind", m_kind);
						if (m_npc != "") Useful.XmlAddAttribute(node1, "npc", m_npc);
						if (m_note != "") Useful.XmlAddAttribute(node1, "note", m_note);
						if (m_progress != "") Useful.XmlAddAttribute(node1, "progress", m_progress);
						if (m_era != "") Useful.XmlAddAttribute(node1, "era", m_era);
						if (m_page_id > 0) Useful.XmlAddAttribute(node1, "id", m_page_id.ToString());
					}
				}
			}
		}

		/*-------------------------------------------------------------------------
		 해역정보
		 주로 풍향
		---------------------------------------------------------------------------*/
		public class SeaInfo {
			private string m_name;
			private Point m_wind_pos;        // 풍향을 그릴 위치의 중심
			private float m_summer_angle;    // 여름의 풍향
			private float m_winter_angle;    // 겨울의 풍향
			private int m_speedup_rate;  // 최대 속도 상승
			private int m_summer_angle_deg; // 여름의 풍향
			private int m_winter_angle_deg; // 여름의 풍향
			private string m_summer_angle_string;   // 16 단계의 풍향
			private string m_winter_angle_string;   // 16 단계의 풍향

			/*-------------------------------------------------------------------------

			---------------------------------------------------------------------------*/
			public string Key { get { return m_name; } }
			public string Name { get { return m_name; } }
			public Point WindPos { get { return m_wind_pos; } }
			public float SummerAngle { get { return m_summer_angle; } }
			public string SummerAngleString { get { return "여름:" + m_summer_angle_string; } }
			public float WinterAngle { get { return m_winter_angle; } }
			public string WinterAngleString { get { return "겨울:" + m_winter_angle_string; } }
			public int SpeedUpRate { get { return m_speedup_rate; } }
			public string SpeedUpRateString { get { return "속도상승:" + ((SpeedUpRate == 0) ? "미조사" : SpeedUpRate.ToString() + "%"); } }
			public string TooltipString {
				get {
					string tip = "";
					tip += SummerAngleString + "\n";
					tip += WinterAngleString + "\n";
					tip += SpeedUpRateString;
					return tip;
				}
			}

			/*-------------------------------------------------------------------------

			---------------------------------------------------------------------------*/
			private SeaInfo(string name) {
				m_name = name;
				m_wind_pos = Point.Empty;
				m_speedup_rate = 0;
				m_summer_angle_deg = 0;
				m_winter_angle_deg = 0;
				update_angle();
			}

			private void update_angle() {
				m_summer_angle = Useful.ToRadian(m_summer_angle_deg);
				m_winter_angle = Useful.ToRadian(m_winter_angle_deg);
				m_summer_angle_string = angle_to_string(m_summer_angle_deg);
				m_winter_angle_string = angle_to_string(m_winter_angle_deg);
			}

			/*-------------------------------------------------------------------------
			 각도를 문자열로 변환한다
			 주어지는 각도가 반대이므로,
			   0 도 = 남쪽에서 부는 바람
			   90 도 = 서쪽에서 부는 바람
			   180 도 = 북쪽에서 부는 바람
			   270 도 = 동쪽에서 부는 바람
			---------------------------------------------------------------------------*/
			private string angle_to_string(int angle) {
				float tmp = (float)angle + ((360f / 16f) / 2);
				if (tmp < 0) tmp = 0;
				angle = (int)(tmp / (360f / 16f));
				switch (angle) {
					case 0: return "남풍";
					case 1: return "남남서풍";
					case 2: return "남서풍";
					case 3: return "서남서풍";
					case 4: return "서풍";
					case 5: return "서북서풍";
					case 6: return "북서풍";
					case 7: return "북북서풍";
					case 8: return "북풍";
					case 9: return "북북동풍";
					case 10: return "북동풍";
					case 11: return "동북동풍";
					case 12: return "동풍";
					case 13: return "동남동풍";
					case 14: return "남동풍";
					default: return "남남동풍";
				}
			}

			internal static SeaInfo FromXml(XmlNode node, string name) {
				if (node == null)
					return (SeaInfo)null;
				if (node.Name != "sea_detail")
					return (SeaInfo)null;
				if (node.ChildNodes == null)
					return (SeaInfo)null;
				SeaInfo seaInfo = new SeaInfo(name);
				seaInfo.m_speedup_rate = Useful.ToInt32(Useful.XmlGetAttribute(node, "speedup_rate", ""), seaInfo.m_speedup_rate);
				seaInfo.m_summer_angle_deg = Useful.ToInt32(Useful.XmlGetAttribute(node, "summer_angle_deg", ""), seaInfo.m_summer_angle_deg);
				seaInfo.m_winter_angle_deg = Useful.ToInt32(Useful.XmlGetAttribute(node, "winter_angle_deg", ""), seaInfo.m_winter_angle_deg);
				//seaInfo.m_wind_pos = Useful.XmlGetPoint(node, "name_position", seaInfo.m_wind_pos);
				// 측량 데이터는 현재 맵크기의 4배에 해당하므로, 위치를 1/4로 줄여준다.
				Point xmlPosition = Useful.XmlGetPoint(node, "name_position", seaInfo.m_wind_pos);
				xmlPosition.X = (int)(xmlPosition.X / 4);
				xmlPosition.Y = (int)(xmlPosition.Y / 4);
				seaInfo.m_wind_pos = xmlPosition;

				seaInfo.update_angle();
				return seaInfo;
			}

			public void WriteXml(XmlNode node) {
				XmlNode xmlNode = Useful.XmlAddNode(node, "sea_detail");
				Useful.XmlAddAttribute(xmlNode, "speedup_rate", m_speedup_rate.ToString());
				Useful.XmlAddAttribute(xmlNode, "summer_angle_deg", m_summer_angle_deg.ToString());
				Useful.XmlAddAttribute(xmlNode, "winter_angle_deg", m_winter_angle_deg.ToString());
				Useful.XmlAddPoint(xmlNode, "name_position", m_wind_pos);
			}
		}

		/*-------------------------------------------------------------------------
		 도시정보
		---------------------------------------------------------------------------*/
		public class CityInfo {
			private string m_name;        // 이름
			private GvoWorldInfo.Country[] m_domains;        // 동맹현황
			private int m_index;            // 도시번호
			private GvoWorldInfo.CityType m_city_type;  // 도시의 종류
			private GvoWorldInfo.AllianceType m_alliance_type;  // 동맹의 종류
			private GvoWorldInfo.CulturalSphere m_cultural_sphere;  // 문화권
			private bool m_has_name_image;  // 이름 그림 정보를 가질 때 true
			private string m_lang1;
			private string m_lang2;
			private int m_sakaba_flag;

			/*-------------------------------------------------------------------------

			---------------------------------------------------------------------------*/
			public string Key { get { return m_name; } }
			public string Name { get { return m_name; } }
			public int Index { get { return m_index; } }
			public GvoWorldInfo.CityType CityType { get { return m_city_type; } }
			public GvoWorldInfo.AllianceType AllianceType { get { return m_alliance_type; } }
			public GvoWorldInfo.CulturalSphere CulturalSphere { get { return m_cultural_sphere; } }
			public bool HasNameImage { get { return m_has_name_image; } }
			public string Lang1 { get { return m_lang1; } }
			public string Lang2 { get { return m_lang2; } }
			public int Sakaba { get { return m_sakaba_flag; } }

			/*-------------------------------------------------------------------------

			---------------------------------------------------------------------------*/
			private CityInfo(string name) {
				m_name = name;
				m_index = 0;
				m_city_type = GvoWorldInfo.CityType.City;
				m_alliance_type = GvoWorldInfo.AllianceType.Alliance;
				m_cultural_sphere = GvoWorldInfo.CulturalSphere.Unknown;
				m_has_name_image = false;
				m_lang1 = "";
				m_lang2 = "";
				m_sakaba_flag = 0;
				m_domains = new GvoWorldInfo.Country[Enum.GetValues(typeof(GvoWorldInfo.Server)).Length];

				// 전부불명
				for (int i = 0; i < m_domains.Length; i++) {
					m_domains[i] = GvoWorldInfo.Country.Unknown;
				}
			}

			/*-------------------------------------------------------------------------
			 동맹 상태를 설정
			---------------------------------------------------------------------------*/
			public void SetDomain(GvoWorldInfo.Server server_index, GvoWorldInfo.Country country_index) {
				// 동맹국일 때만 설정한다
				if (this.AllianceType != GvoWorldInfo.AllianceType.Alliance) return;

				m_domains[(int)server_index] = country_index;
			}

			/*-------------------------------------------------------------------------
			 동맹 상태를 설정
			 전체 서버에 같은 값을 설정한다
			 동맹국을 지정할 수 없는 도시용
			---------------------------------------------------------------------------*/
			public void SetDomain(GvoWorldInfo.Country country_index) {
				// 동맹국일 때는 일괄 설정 무효
				if (this.AllianceType == GvoWorldInfo.AllianceType.Alliance) return;

				for (int i = 0; i < this.m_domains.Length; i++) {
					m_domains[i] = country_index;
				}
			}

			// 도시의 동맹 종류와 상관없이 모든 서버에 같은 값을 넣는다(특수 국가의 본거지, 해적섬)
			public void ForceDomain(GvoWorldInfo.Country country_index) {
				for (int i = 0; i < this.m_domains.Length; i++) {
					m_domains[i] = country_index;
				}
			}

			public string GetNetUpdateString(GvoWorldInfo.Server server_index) {
				return ((int)server_index).ToString() + "+" + Index.ToString() + "+" + ((int)GetDomain(server_index)).ToString();
			}

			/*-------------------------------------------------------------------------
			 동맹 상태를 얻는다
			---------------------------------------------------------------------------*/
			public GvoWorldInfo.Country GetDomain(GvoWorldInfo.Server server_index) {
				return m_domains[(int)server_index];
			}

			internal static GvoWorldInfo.CityInfo FromXml(XmlNode node, string name) {
				if (node == null)
					return (GvoWorldInfo.CityInfo)null;
				if (node.Name != "city_detail")
					return (GvoWorldInfo.CityInfo)null;
				GvoWorldInfo.CityInfo cityInfo = new GvoWorldInfo.CityInfo(name);
				cityInfo.m_index = Useful.ToInt32(Useful.XmlGetAttribute(node, "index", ""), cityInfo.m_index);
				cityInfo.m_city_type = GvoWorldInfo.GetCityTypeFromString(Useful.XmlGetAttribute(node, "city_type", ((object)cityInfo.m_city_type).ToString()));
				cityInfo.m_alliance_type = GvoWorldInfo.GetAllianceTypeFromString(Useful.XmlGetAttribute(node, "alliance_type", ((object)cityInfo.m_alliance_type).ToString()));
				cityInfo.m_cultural_sphere = GvoWorldInfo.GetCulturalSphereFromString(Useful.XmlGetAttribute(node, "cultural_sphere", ((object)cityInfo.m_cultural_sphere).ToString()));
				cityInfo.m_has_name_image = Useful.ToBool(Useful.XmlGetAttribute(node, "has_name_image", ""), cityInfo.m_has_name_image);
				cityInfo.m_lang1 = Useful.XmlGetAttribute(node, "lang1", cityInfo.m_lang1);
				cityInfo.m_lang2 = Useful.XmlGetAttribute(node, "lang2", cityInfo.m_lang2);
				cityInfo.m_sakaba_flag = Useful.ToInt32(Useful.XmlGetAttribute(node, "bar_flags", ""), cityInfo.m_sakaba_flag);
				cityInfo.SetDomain(GvoWorldInfo.GetCountryFromString(Useful.XmlGetAttribute(node, "default_country", ((object)GvoWorldInfo.Country.Unknown).ToString())));
				return cityInfo;
			}

			public void WriteXml(XmlNode node) {
				XmlNode node1 = Useful.XmlAddNode(node, "city_detail");
				Useful.XmlAddAttribute(node1, "index", m_index.ToString());
				Useful.XmlAddAttribute(node1, "city_type", ((object)m_city_type).ToString());
				Useful.XmlAddAttribute(node1, "alliance_type", ((object)m_alliance_type).ToString());
				Useful.XmlAddAttribute(node1, "cultural_sphere", ((object)m_cultural_sphere).ToString());
				Useful.XmlAddAttribute(node1, "has_name_image", m_has_name_image.ToString());
				if (m_alliance_type == GvoWorldInfo.AllianceType.Capital || m_alliance_type == GvoWorldInfo.AllianceType.Territory)
					Useful.XmlAddAttribute(node1, "default_country", ((object)GetDomain(GvoWorldInfo.Server.Helene)).ToString());
				Useful.XmlAddAttribute(node1, "lang1", m_lang1);
				Useful.XmlAddAttribute(node1, "lang2", m_lang2);
				Useful.XmlAddAttribute(node1, "bar_flags", m_sakaba_flag.ToString());
			}

			public void LoadDomainXml(XmlNode node) {
				if (node == null || node.Name != "domain_info" || (node.Attributes["name"] == null || node.Attributes["name"].Value != m_name) || (node.ChildNodes == null || m_alliance_type != GvoWorldInfo.AllianceType.Alliance))
					return;
				foreach (XmlNode node1 in node) {
					load_domain_sub(node1, GvoWorldInfo.Server.Helene);
					load_domain_sub(node1, GvoWorldInfo.Server.Polaris);
					load_domain_sub(node1, GvoWorldInfo.Server.Eirene);
				}
			}

			private void load_domain_sub(XmlNode node, GvoWorldInfo.Server server) {
				if (node.Name != "server" || node.Attributes["name"] == null || GvoWorldInfo.GetServerFromString(node.Attributes["name"].Value) != server)
					return;
				m_domains[(int)server] = GvoWorldInfo.GetCountryFromString(Useful.XmlGetAttribute(node, "country", ((object)GvoWorldInfo.Country.Unknown).ToString()));
			}

			public void WriteDomainXml(XmlNode node) {
				if (node == null || m_alliance_type != GvoWorldInfo.AllianceType.Alliance)
					return;
				XmlNode p_node = Useful.XmlAddNode(node, "domain_info", m_name);
				foreach (GvoWorldInfo.Server server in new GvoWorldInfo.Server[] { GvoWorldInfo.Server.Helene, GvoWorldInfo.Server.Polaris, GvoWorldInfo.Server.Eirene }) {
					Useful.XmlAddAttribute(Useful.XmlAddNode(p_node, "server", GvoWorldInfo.GetServerString(server)), "country", ((object)m_domains[(int)server]).ToString());
				}
			}
		}
	}

	/*-------------------------------------------------------------------------
	 아이템의 종류
	 명산, 채집, 탐색 랭크
	 카테고리는 아이템 DB 로 이동했다
	---------------------------------------------------------------------------*/
	public class GvoItemTypeDatabase {
		private MultiDictionary<string, ItemRank> m_bonus_items;            // 명산품 취급 아이템
		private MultiDictionary<string, ItemRank> m_nanban_trade_items; // 남만품 취급 아이템
		private MultiDictionary<string, ItemRank> m_fishting_ranks;  // 낚시 랭크
		private MultiDictionary<string, ItemRank> m_collect_ranks;  // 채집 랭크
		private MultiDictionary<string, ItemRank> m_supply_ranks;        // 조달 랭크

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public GvoItemTypeDatabase() {
			m_bonus_items = new MultiDictionary<string, ItemRank>();
			m_nanban_trade_items = new MultiDictionary<string, ItemRank>();

			m_fishting_ranks = new MultiDictionary<string, ItemRank>();
			m_collect_ranks = new MultiDictionary<string, ItemRank>();
			m_supply_ranks = new MultiDictionary<string, ItemRank>();
		}

		public void Load() {
			try {
				XmlDocument xmlDocument = new XmlDocument();
				xmlDocument.Load(def.ITEM_TYPE_DB);
				if (xmlDocument.DocumentElement.ChildNodes == null)
					return;
				foreach (XmlNode node in xmlDocument.DocumentElement.ChildNodes) {
					if (node.Attributes["name"] != null) {
						switch (node.Attributes["name"].Value) {
							case "fish_rank":
								load_sub(node, m_fishting_ranks);
								continue;
							case "collect_ranks":
								load_sub(node, m_collect_ranks);
								continue;
							case "supply_ranks":
								load_sub(node, m_supply_ranks);
								continue;
							case "bonus_items":
								load_sub(node, m_bonus_items);
								continue;
							case "nanban_trade_items":
								load_sub(node, m_nanban_trade_items);
								continue;
							default:
								continue;
						}
					}
				}
			} catch (Exception ex) {
				Console.WriteLine("채취 랭크 등의 읽기에서 문제 발생");
				Console.Write(ex.Message);
			}
		}

		private void load_sub(XmlNode node, MultiDictionary<string, ItemRank> list) {
			list.Clear();
			if (node == null || node.ChildNodes == null)
				return;
			foreach (XmlNode n in node.ChildNodes) {
				ItemRank t = ItemRank.FromXml(n);
				if (t != null)
					list.Add(t);
			}
		}

		private void write_xml(string file_name) {
			XmlDocument xmlDocument = new XmlDocument();
			xmlDocument.AppendChild((XmlNode)xmlDocument.CreateXmlDeclaration("1.0", "UTF-8", (string)null));
			xmlDocument.AppendChild((XmlNode)xmlDocument.CreateElement("itemtype_db_root"));
			write_item_ranks(xmlDocument.DocumentElement, "fish_rank", m_fishting_ranks);
			write_item_ranks(xmlDocument.DocumentElement, "collect_ranks", m_collect_ranks);
			write_item_ranks(xmlDocument.DocumentElement, "supply_ranks", m_supply_ranks);
			write_item_ranks(xmlDocument.DocumentElement, "bonus_items", m_bonus_items);
			write_item_ranks(xmlDocument.DocumentElement, "nanban_trade_items", m_nanban_trade_items);
			xmlDocument.Save(file_name);
		}

		private void write_item_ranks(XmlElement p_node, string name, MultiDictionary<string, ItemRank> list) {
			XmlNode node = Useful.XmlAddNode((XmlNode)p_node, "group", name);
			foreach (ItemRank itemRank in list)
				itemRank.WriteXml(node);
		}


		/*-------------------------------------------------------------------------
		 명산품인지 조사
		---------------------------------------------------------------------------*/
		public bool IsBonusItem(string name) {
			if (m_bonus_items.GetValue(name) != null)
				return true;
			else
				return IsNanbanTradeItem(name);
		}

		/*-------------------------------------------------------------------------
		 남만품인지 조사
		---------------------------------------------------------------------------*/
		public bool IsNanbanTradeItem(string name) {
			return m_nanban_trade_items.GetValue(name) != null;
		}

		private int get_rank(MultiDictionary<string, ItemRank> list, string name) {
			ItemRank itemRank = list.GetValue(name);
			if (itemRank == null)
				return 0;
			else
				return itemRank.Rank;
		}

		/*-------------------------------------------------------------------------
		 낚시 랭크를 얻는다
		---------------------------------------------------------------------------*/
		public int GetFishingRank(string name) {
			return get_rank(m_fishting_ranks, name);
		}

		/*-------------------------------------------------------------------------
		 채집 랭크를 얻는다
		---------------------------------------------------------------------------*/
		public int GetSaisyuRank(string name) {
			return get_rank(m_collect_ranks, name);
		}

		/*-------------------------------------------------------------------------
		 조달 랭크를 얻는다
		---------------------------------------------------------------------------*/
		public int GetChotatuRank(string name) {
			return get_rank(m_supply_ranks, name);
		}

		/*-------------------------------------------------------------------------
		 낚시, 채집, 조달용 랭크 취득
		---------------------------------------------------------------------------*/
		public class ItemRank : IDictionaryNode<string> {
			private string m_name;        // 아이템명
			private int m_rank;    // 필요 랭크

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public string Key { get { return m_name; } }
			public string Name { get { return m_name; } }
			public int Rank { get { return m_rank; } }

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public ItemRank() {
				m_name = "";
				m_rank = 0;
			}

			internal static ItemRank FromXml(XmlNode n) {
				if (n == null)
					return (ItemRank)null;
				ItemRank itemRank = new ItemRank();
				itemRank.m_name = Useful.XmlGetAttribute(n, "name", itemRank.m_name);
				itemRank.m_rank = Useful.ToInt32(Useful.XmlGetAttribute(n, "rank", "0"), 0);
				if (string.IsNullOrEmpty(itemRank.m_name))
					return null;
				else
					return itemRank;
			}

			internal void WriteXml(XmlNode node) {
				Useful.XmlAddAttribute(Useful.XmlAddNode(node, "item", m_name), "rank", m_rank.ToString());
			}
		}
	}
}
