/*-------------------------------------------------------------------------

 해역 변동 시스템의 영역 표시
 마스크에서 영역을 작성하는 기능 포함

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Drawing;
using System.Windows.Forms;

using directx;
using Utility;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;

/*-------------------------------------------------------------------------
 
---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------
	 
	---------------------------------------------------------------------------*/
	public class sea_area : IDisposable {
		/*-------------------------------------------------------------------------
		 해역군 하나
		---------------------------------------------------------------------------*/
		public class sea_area_once : IDisposable {
			/*-------------------------------------------------------------------------
			 해역 하나
			---------------------------------------------------------------------------*/
			class data : TextureUnit {
				private string m_name;
				private Vector2 m_pos;
				private Vector2 m_size;
				private bool m_is_create_from_mask;

				// 사각형 판정용
				private hittest m_hittest;

				/*-------------------------------------------------------------------------
				 
				---------------------------------------------------------------------------*/
				public string name { get { return m_name; } }
				public Vector2 position { get { return m_pos; } }
				public Vector2 size { get { return m_size; } }
				public bool is_create_from_mask { get { return m_is_create_from_mask; } }

				/*-------------------------------------------------------------------------
				 
				---------------------------------------------------------------------------*/
				public data(string name, Vector2 pos, Vector2 size, bool is_create_from_mask) : base() {
					m_name = name;
					m_pos = pos;
					m_size = size;
					m_is_create_from_mask = is_create_from_mask;

					m_hittest = new hittest(new Rectangle(0, 0, (int)size.X, (int)size.Y), transform.ToPoint(pos));
				}

				/*-------------------------------------------------------------------------
				 마스크에서 작성
				---------------------------------------------------------------------------*/
				public void CreateFromMask(d3d_device device, ref byte[] image, Size size, int stride) {
					// 마스크에서 만들 필요가 없는 해역은 사각형으로 충분하다
					if (!m_is_create_from_mask) return;

					Rectangle rect = new Rectangle((int)m_pos.X, (int)m_pos.Y, (int)m_size.X & ~1, (int)m_size.Y & ~1);
					base.CreateFromMask(device, ref image, size, stride, rect);
				}

				/*-------------------------------------------------------------------------
				 그리기
				---------------------------------------------------------------------------*/
				public void Draw(Vector2 offset, LoopXImage image, int color) {
					// 해역의 위치와 마스크는 BASE_MAP_WIDTH 너비의 지도 기준이므로 지금 지도의 크기에 맞춘다
					float ratio = get_map_ratio(image);
					// 윤곽선 지도에서는 해역의 도형으로 칠한다(사각형·마스크 그림은 키우면 경계가 계단으로 보인다)
					if ((image.VectorMap != null) && image.VectorMap.DrawSea(m_name,
							image.GlobalPos2LocalPos(new Vector2(0, 0), offset), image.ImageSize.X * image.ImageScale, color)) return;
					// 해역의 도형이 지도 전체를 덮으므로, 도형이 없는 조각(이름 없는 칸, 한 해역의 둘째 조각)은 그리지 않는다
					// 그리면 이웃 해역의 도형과 겹쳐 그 자리만 색이 짙어진다
					if ((image.VectorMap != null) && image.VectorMap.HasSeaMask) return;
					if (IsCreate) {
						// 마스크에서 만든 텍스쳐 있음
						Draw(new Vector3(offset.X, offset.Y, 0.79f), image.ImageScale, color, ratio);
					} else {
						// 단순한 사각형
						// 마스크를 만들지 않는 만큼 텍스쳐 용량을 줄인다
						Vector2 pos0 = m_pos * ratio;
						Vector2 pos = image.GlobalPos2LocalPos(pos0, offset);
						Vector2 size = m_size;
						size.X -= 1;
						size.Y -= 1;
						size *= image.ImageScale * ratio;

						// 화면외컬링
						if (pos.X + size.X < 0) return;
						if (pos.Y + size.Y < 0) return;
						Vector2 csize = image.Device.client_size;
						if (pos.X >= csize.X) return;
						if (pos.Y >= csize.Y) return;

						image.Device.DrawFillRect(new Vector3(pos.X, pos.Y, 0.79f), size, color);
					}
				}

				/*-------------------------------------------------------------------------
				 히트 테스트
				---------------------------------------------------------------------------*/
				public bool HitTest(Point pos) {
					return m_hittest.HitTest(pos);
				}
			}

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public enum sea_type {
				normal,	 // 통상
				safty,	  // 안전화
				lawless,	// 무법화
			};

			private List<data> m_list;
			private string m_name;
			// 서버마다의 상태. 보통은 지도에 보는 서버(View)의 것을 쓴다
			public class state {
				public sea_type type = sea_type.normal;
				public DateTime changed = DateTime.MinValue;	// 언제 무엇으로 바뀌었는지(왼쪽 창의 세계 > 정세). 모르면 MinValue
				public string source = "";		// 인식(게임 화면), 직접, 공유, 로그
				public string type_str { get { return sea_area_once.ToString(type); } }
			}
			private state[] m_states = new state[def.SERVERS.Length];
			public int View;
			public state Of(GvoWorldInfo.Server server) { return m_states[(int)server]; }
			private sea_type m_type { get { return m_states[View].type; } }

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public string name { get { return m_name; } }
			public sea_type type {
				get { return m_type; }
			}
			public string type_str { get { return ToString(m_type); } }
			public DateTime changed { get { return m_states[View].changed; } }
			public string source { get { return m_states[View].source; } }
			// 하루 넘게 새로 확인하지 못한 안전·무법. 그새 바뀌었을 수 있어 흐리게 보인다(사용자 결정 2026-12-31. 하루는 어림값이다)
			public bool IsOld { get { return (m_type != sea_type.normal) && ((DateTime.Now - changed).TotalHours >= 24); } }

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public sea_area_once(string name) {
				m_name = name;
				for (int i = 0; i < m_states.Length; i++) m_states[i] = new state();
				m_list = new List<data>();
			}

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public void Dispose() {
				if (m_list == null) return;

				foreach (data d in m_list) {
					d.Dispose();
				}
				m_list.Clear();
			}

			/*-------------------------------------------------------------------------
			 추가
			---------------------------------------------------------------------------*/
			public void Add(string name, Vector2 pos, Vector2 size, bool is_create_from_mask) {
				m_list.Add(new data(name, pos, size, is_create_from_mask));
			}

			/*-------------------------------------------------------------------------
			 마스크에서 작성
			---------------------------------------------------------------------------*/
			public void CreateFromMask(d3d_device device, ref byte[] image, Size size, int stride) {
				foreach (data d in m_list) {
					d.CreateFromMask(device, ref image, size, stride);
				}
			}

			/*-------------------------------------------------------------------------
			 툴팁용 문자열을 얻는다
			---------------------------------------------------------------------------*/
			public string GetToolTipString() {
				string str = "";
				foreach (data d in m_list) {
					if (d.name != "") {
						if (str != "") str += "\n";
						str += d.name;
					}
				}
				return str;
			}

			/*-------------------------------------------------------------------------
			 그리기
			---------------------------------------------------------------------------*/
			public void Draw(Vector2 offset, LoopXImage image, int alpha, int alpha2, color_type type) {
				if (m_type == sea_type.normal) return;	  // 통상상태
				if (IsOld) { alpha /= 2; alpha2 /= 2; }

				int color;
				// 지도 종류에 따라 색을 약간 바꾼다
				if (m_type == sea_type.safty) {
					// 안전
					// 바다가 파란색이라 파란 계열은 무법(빨강)과도, 보통 바다와도 구분이 잘 안 된다. 녹색으로 한다
					if (type == color_type.type1) color = Color.FromArgb(alpha, 0, 210, 90).ToArgb();
					else color = Color.FromArgb(alpha, 0, 190, 70).ToArgb();
				} else {
					// 무법
					if (type == color_type.type1) color = Color.FromArgb(alpha2, 200, 0, 0).ToArgb();
					else color = Color.FromArgb(alpha2, 200, 0, 0).ToArgb();
				}
				foreach (data d in m_list) {
					d.Draw(offset, image, color);
				}
			}

			/*-------------------------------------------------------------------------
			 히트 테스트
			 지도 좌표로 넘길 것
			---------------------------------------------------------------------------*/
			// 이 이름의 해역이 들어 있는가
			public bool HasSea(string sea) {
				foreach (data d in m_list) {
					if (d.name == sea) return true;
				}
				return false;
			}
			public bool HitTest(Point pos) {
				foreach (data d in m_list) {
					if (d.HitTest(pos)) return true;
				}
				return false;
			}

			/*-------------------------------------------------------------------------
			 sea_type 을 문자열로 얻는다
			---------------------------------------------------------------------------*/
			public static string ToString(sea_type t) {
				switch (t) {
					case sea_type.normal: return "위험해역";
					case sea_type.safty: return "안전해역";
					case sea_type.lawless: return "무법해역";
				}
				return "unknown";
			}
		}

		public enum name {
			carib,
			west_africa,
			south_atlantic,
			east_africa,
			red_sea,
			indian,
			east_latin_america,
			southeast_asia,
			south_pacific,
			west_latin_america,
			east_asia,
			max
		};
		public enum color_type {
			type1,
			type2,
		};

		// 해역의 위치, 크기와 마스크 그림이 기준으로 삼는 지도의 너비(픽셀)
		// 지도 그림의 너비가 이와 다르면(worldmap_r.png 는 4096) 비율만큼 줄이거나 늘려 맞춘다
		private const float BASE_MAP_WIDTH = 4792;
		static private float get_map_ratio(LoopXImage image) {
			float width = image.ImageSize.X;
			return (width > 0) ? (width / BASE_MAP_WIDTH) : 1;
		}

		private const int ALPHA_MIN = 35;
		private const int ALPHA_MAX = 60;
		private const int ALPHA_CENTER = (ALPHA_MAX - ALPHA_MIN) / 2;
		private const int ANGLE_STEP = 2;
		private const int ANGLE_STEP2 = 2 * 2;

		private gvt_lib m_lib;
		private float m_angle;
		private float m_angle2;
		private int m_alpha;
		private int m_alpha2;
		private List<sea_area_once> m_groups;
		// 늘 안전한 해역(유럽 근해). 변동하지 않으므로 설정 창과 저장 대상인 m_groups 에는 넣지 않고 그리기만 한다
		// 범위는 tools/make_safe_mask.py 가 만든 마스크 그림에서 얻는다
		private sea_area_once m_always_safe;
		static private readonly string[] ALWAYS_SAFE_SEAS = new string[]{
			"노르웨이 해", "유틀란드 반도 앞바다", "북해", "발트해", "브리튼 섬 남부", "브리튼 섬 북부", "비스케이만",
			"리스본 앞바다", "마데이라 앞바다", "지브롤터 해협", "발레아레스제도 앞바다", "리그리아 해", "티레니아 해",
			"이오니아 해", "아드리아 해", "동 지중해",
		};
		private bool m_is_always_safe_created;		// 마스크에서 텍스쳐를 만들었으면 true
		private color_type m_color_type;

		private int m_progress_max;
		private int m_progress_current;
		private string m_progress_info_str;
		private bool m_is_loaded_mask;	  // 마스크를 읽어들였을 때 true

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public List<sea_area_once> groups { get { return m_groups; } }
		public color_type color {
			get { return m_color_type; }
			set { m_color_type = value; }
		}

		public int progress_max { get { return m_progress_max; } }
		public int progress_current { get { return m_progress_current; } }
		public string progress_info_str { get { return m_progress_info_str; } }

		public bool IsLoadedMask { get { return m_is_loaded_mask; } }

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public sea_area(gvt_lib lib) {
			m_lib = lib;

			m_angle = 0;
			m_angle2 = 0;
			m_color_type = color_type.type1;
			m_groups = new List<sea_area_once>();

			m_progress_max = 0;
			m_progress_current = 0;
			m_progress_info_str = "";
			m_is_loaded_mask = false;

			sea_area_once once;

			// 늘 안전한 해역. 유럽이 지도 이음매에 걸쳐 있어 서쪽과 동쪽으로 나눈다(make_safe_mask.py 가 알려 주는 범위)
			m_always_safe = new sea_area_once("유럽 근해");
			foreach (GvoWorldInfo.Server v in def.SERVERS) m_always_safe.Of(v).type = sea_area_once.sea_type.safty;
			m_always_safe.Add("", new Vector2(4418, 446), new Vector2(374, 604), true);
			m_always_safe.Add("", new Vector2(0, 446), new Vector2(480, 604), true);

			// 카리브해
			once = new sea_area_once("카리브해");
			once.Add("산후안 앞바다", new Vector2(3970, 1049), new Vector2(73, 149), true);
			once.Add("안틸 제도 앞바다", new Vector2(3819, 1049), new Vector2(150, 149), true);
			once.Add("중앙대서양", new Vector2(4044, 1199), new Vector2(373, 148), false);
			once.Add("서 카리브 해", new Vector2(3670, 1049), new Vector2(148, 136), true);
			once.Add("", new Vector2(3753, 1185), new Vector2(65, 124), true);

			once.Add("코드 곶 앞바다", new Vector2(3819, 750), new Vector2(224, 148), true);
			once.Add("버뮤다제도 앞바다", new Vector2(3717, 899), new Vector2(326, 149), true);
			once.Add("테라 노바 앞바다", new Vector2(3790 - 1, 600), new Vector2(254, 149), true);
			m_groups.Add(once);

			// 아프리카 서해안
			once = new sea_area_once("아프리카 서해안");
			once.Add("곡물해안 앞바다", new Vector2(4418, 1199), new Vector2(224, 299), true);
			once.Add("황금해안 앞바다", new Vector2(4643, 1325), new Vector2(149, 173), true);
			once.Add("기니 만", new Vector2(1, 1322), new Vector2(164, 176), true);
			m_groups.Add(once);

			// 남대서양
			once = new sea_area_once("남대서양");
			once.Add("나미비아 앞바다", new Vector2(1, 1499), new Vector2(180, 149), true);
			once.Add("희망봉 앞바다", new Vector2(1, 1649), new Vector2(297, 223), true);
			once.Add("케이프 해저분지", new Vector2(1, 1873), new Vector2(297, 224), false);
			once.Add("남대서양", new Vector2(4494, 1499), new Vector2(298, 599), false);
			m_groups.Add(once);

			// 아프리카 동해안
			once = new sea_area_once("아프리카 동해안");
			once.Add("아굴라스 곶", new Vector2(299, 1683), new Vector2(149, 189), true);
			once.Add("아굴라스 해저분지", new Vector2(299, 1873), new Vector2(299, 225), false);
			once.Add("모잠비크해협", new Vector2(449, 1649), new Vector2(149, 223), true);
			once.Add("마다가스카르 앞바다", new Vector2(458, 1500), new Vector2(440, 149), true);
			once.Add("남서인도양", new Vector2(599, 1649), new Vector2(299, 449), true);
			m_groups.Add(once);

			// 홍해
			once = new sea_area_once("홍해");
			once.Add("잔지바르 앞바다", new Vector2(513, 1348), new Vector2(385, 151), true);
			once.Add("아라비아 해", new Vector2(600, 1199), new Vector2(298, 149), true);
			once.Add("홍해", new Vector2(457, 1076), new Vector2(142, 202), true);
			once.Add("페르시아만", new Vector2(638, 1086), new Vector2(260, 112), true);
			m_groups.Add(once);

			// 인도양
			once = new sea_area_once("인도양");
			once.Add("인도 서쪽 해안 앞바다", new Vector2(899, 1125), new Vector2(109, 149), true);
			once.Add("인도 남쪽 해안 앞바다", new Vector2(899, 1274), new Vector2(224, 149), true);
			once.Add("벵갈만", new Vector2(1067, 1134), new Vector2(272, 139), true);
			once.Add("중부 인도양", new Vector2(899, 1424), new Vector2(449, 224), true);
			once.Add("남인도양", new Vector2(899, 1649), new Vector2(301, 449), false);
			once.Add("남동인도양", new Vector2(1201, 1649), new Vector2(296, 449), false);
			m_groups.Add(once);

			// 중남미 동해안
			once = new sea_area_once("중남미 동해안");
			once.Add("남 카리브 해", new Vector2(3819, 1199), new Vector2(224, 148), true);
			once.Add("멕시코만", new Vector2(3497, 1055), new Vector2(173, 132), true);
			once.Add("산로케곶 앞바다", new Vector2(4194, 1348), new Vector2(223, 150), true);
			once.Add("아마존강 유역", new Vector2(3900, 1348), new Vector2(293, 117), true);
			once.Add("남서 대서양", new Vector2(4194, 1499), new Vector2(299, 373), true);
			once.Add("부에노스아이레스 앞바다", new Vector2(3946, 1678), new Vector2(248, 195), true);
			once.Add("아르헨티나 해저분지", new Vector2(3894, 1873), new Vector2(374, 225), true);
			once.Add("조지아 해저분지", new Vector2(4269, 1873), new Vector2(224, 225), false);
			m_groups.Add(once);

			// 동남아시아
			once = new sea_area_once("동남아시아");
			once.Add("안다만 해", new Vector2(1124, 1274), new Vector2(224, 149), true);
			once.Add("자바 해", new Vector2(1349, 1348), new Vector2(224, 150), true);
			once.Add("자바섬 남쪽 앞바다", new Vector2(1349, 1500), new Vector2(224, 73), false);
			once.Add("", new Vector2(1349, 1572), new Vector2(148, 76), false);
			once.Add("시암만", new Vector2(1349, 1199), new Vector2(149, 148), true);
			once.Add("반다 해", new Vector2(1574, 1423), new Vector2(298, 150), true);
			once.Add("셀레베스 해", new Vector2(1499, 1199), new Vector2(223, 148), true);
			once.Add("", new Vector2(1574, 1347), new Vector2(148, 76), true);
			once.Add("서캐롤린 해저분지", new Vector2(1723, 1199), new Vector2(149, 223), true);
			m_groups.Add(once);

			// 남태평양
			once = new sea_area_once("남태평양");
			once.Add("칠레 해저분지", new Vector2(3595, 1797), new Vector2(299, 301), true);
			once.Add("오스트레일리아 서부 해저분지", new Vector2(1498, 1573), new Vector2(224, 224), true);
			once.Add("퍼스 해저분지", new Vector2(1498, 1798), new Vector2(224, 300), true);
			once.Add("오스트레일리아 남부 해저분지", new Vector2(1723, 1893), new Vector2(299, 205), true);
			once.Add("아라푸라 해", new Vector2(1723, 1573), new Vector2(373, 211), true);
			once.Add("", new Vector2(1873, 1497), new Vector2(223, 76), true);
			once.Add("동 캐롤라인 해저분지", new Vector2(1873, 1199), new Vector2(223, 297), true);
			once.Add("멜라네시아 해저분지", new Vector2(2097, 1199), new Vector2(223, 298), false);
			once.Add("산호해", new Vector2(2097, 1498), new Vector2(299, 299), true);
			once.Add("태즈먼 해", new Vector2(2023, 1798), new Vector2(448, 300), true);
			once.Add("중앙 태평양 해저분지 서쪽", new Vector2(2321, 1199), new Vector2(373, 298), false);
			once.Add("사모아 해저분지", new Vector2(2397, 1498), new Vector2(224, 299), true);
			once.Add("남태평양 해저분지 서쪽", new Vector2(2472, 1798), new Vector2(298, 300), false);
			once.Add("중앙 태평양 해저분지", new Vector2(2695, 1199), new Vector2(449, 298), false);
			once.Add("남태평양 해저분지 북쪽", new Vector2(2622, 1498), new Vector2(523, 299), false);
			once.Add("남태평양 해저분지", new Vector2(2771, 1798), new Vector2(374, 300), false);
			once.Add("남태평양 해저분지 동쪽", new Vector2(3146, 1498), new Vector2(448, 600), false);
			once.Add("하와이 앞바다", new Vector2(2321, 751), new Vector2(449, 447), true);
			m_groups.Add(once);

			// 중남미 서해안
			once = new sea_area_once("중남미 서해안");
			once.Add("페루 해저분지", new Vector2(3595, 1498), new Vector2(260, 298), true);
			once.Add("과야킬 만", new Vector2(3595, 1350), new Vector2(126, 147), true);
			once.Add("파나마 만", new Vector2(3595, 1234), new Vector2(136, 114), true);
			once.Add("중앙 태평양 해저분지 동쪽", new Vector2(3145, 1199), new Vector2(299, 298), true);
			once.Add("갈라파고스 제도 앞바다", new Vector2(3445, 1350), new Vector2(149, 147), true);
			once.Add("테우안테펙 만", new Vector2(3445, 1234), new Vector2(149, 114), true);
			m_groups.Add(once);

			// 동아시아
			once = new sea_area_once("동아시아");
			once.Add("동아시아 서부", new Vector2(1393, 912), new Vector2(254, 286), true);
			once.Add("동아시아 동부", new Vector2(1649, 751), new Vector2(373, 447), true);
			once.Add("북서 태평양 해저분지", new Vector2(2024, 751), new Vector2(297, 447), true);
			m_groups.Add(once);

			// 극북대서양
			once = new sea_area_once("극북대서양");
			once.Add("프람 해협", new Vector2(4344, 0), new Vector2(224, 294), true);
			once.Add("덴마크 해저분지", new Vector2(4344, 295), new Vector2(224, 155), false);
			once.Add("로포텐 해저분지", new Vector2(4569, 0), new Vector2(223, 294), true);
			once.Add("노르웨이 해저분지", new Vector2(4569, 295), new Vector2(224, 155), false);
			once.Add("노르웨이 해저분지2", new Vector2(0, 295), new Vector2(74, 155), false);
			m_groups.Add(once);

			// 그린란드
			// 마스크에는 칠해져 있었지만 해역 정의가 빠져 있던 x=4043~4343 구간
			once = new sea_area_once("그린란드");
			once.Add("북그린란드섬 앞바다", new Vector2(4043, 0), new Vector2(301, 294), true);
			once.Add("남그린란드섬 앞바다", new Vector2(4043, 295), new Vector2(301, 155), true);
			m_groups.Add(once);

			// 유럽 극북
			once = new sea_area_once("유럽 극북");
			once.Add("서 바렌츠해", new Vector2(1, 0), new Vector2(447, 294), true);
			once.Add("북 노르웨이해", new Vector2(75, 295), new Vector2(300, 155), true);
			once.Add("동 바렌츠해", new Vector2(449, 0), new Vector2(304, 294), true);
			once.Add("동 바렌츠해2", new Vector2(601, 294), new Vector2(152, 156), true);
			once.Add("백해", new Vector2(376, 295), new Vector2(223, 225), true);
			m_groups.Add(once);

			// 유라시아 북쪽
			once = new sea_area_once("유라시아 북쪽");
			once.Add("서 카라해", new Vector2(754, 0), new Vector2(369, 450), true);
			once.Add("동 카라해", new Vector2(1124, 0), new Vector2(294, 450), true);
			once.Add("라프테프 해", new Vector2(1419, 0), new Vector2(298, 450), true);
			m_groups.Add(once);

			// 유라시아 극동
			once = new sea_area_once("유라시아 극동");
			once.Add("코텔니 섬 앞바다", new Vector2(1718, 0), new Vector2(304, 450), true);
			once.Add("동 시베리아해", new Vector2(2023, 0), new Vector2(373, 450), true);
			once.Add("추크치 해", new Vector2(2397, 0), new Vector2(297, 450), true);
			m_groups.Add(once);

			// 베링 해
			once = new sea_area_once("베링 해");
			once.Add("동 베링해", new Vector2(2472, 451), new Vector2(222, 298), true);
			once.Add("서 베링해", new Vector2(2246, 451), new Vector2(225, 298), true);
			once.Add("캄차카 반도 앞바다", new Vector2(2023, 451), new Vector2(222, 298), true);
			once.Add("오호츠크 해", new Vector2(1648, 451), new Vector2(374, 298), true);
			m_groups.Add(once);

			// 북미 서해안
			once = new sea_area_once("북미 서해안");
			once.Add("알렉산더 제도 앞바다", new Vector2(2994, 451), new Vector2(223, 447), true);
			once.Add("북동태평양", new Vector2(2770, 750), new Vector2(223, 448), false);
			once.Add("알래스카 만", new Vector2(2695, 451), new Vector2(298, 298), true);
			once.Add("캘리포니아 만", new Vector2(3218, 899), new Vector2(254, 299), true);
			once.Add("샌프란시스코 앞바다", new Vector2(2994, 899), new Vector2(223, 299), true);
			m_groups.Add(once);

			// 동 캐나다
			once = new sea_area_once("동 캐나다");
			once.Add("허드슨 해협", new Vector2(3746, 451), new Vector2(148, 148), true);
			once.Add("허드슨 만", new Vector2(3595, 451), new Vector2(150, 298), true);
			once.Add("배핀 만", new Vector2(3895, 295), new Vector2(147, 155), false);
			once.Add("배핀 앞바다", new Vector2(3595, 295), new Vector2(299, 155), true);
			once.Add("엘즈미어 앞바다", new Vector2(3595, 0), new Vector2(447, 294), true);
			m_groups.Add(once);

			// 서 캐나다
			once = new sea_area_once("서 캐나다");
			once.Add("북극제도 앞바다", new Vector2(3218, 0), new Vector2(376, 450), true);
			once.Add("보퍼트 해", new Vector2(2994, 0), new Vector2(223, 450), true);
			once.Add("배로우 곶 앞바다", new Vector2(2695, 0), new Vector2(298, 450), true);
			m_groups.Add(once);

			// 그린란드 앞바다 2개가 빠진 상태

			// 읽기
			foreach (GvoWorldInfo.Server v in def.SERVERS) load(v);
		}

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public void Dispose() {
			if (m_groups == null) return;

			foreach (sea_area_once i in m_groups) {
				i.Dispose();
			}
			if (m_always_safe != null) m_always_safe.Dispose();
			m_groups.Clear();
		}

		/*-------------------------------------------------------------------------
		 읽기
		---------------------------------------------------------------------------*/
		private void load(GvoWorldInfo.Server server) {
			string fname = def.ServerPath(server) + def.SEAAREA_FNAME;
			if (!File.Exists(fname)) return;		// 파일을 찾을 수 없습니다

			string line = "";
			try {
				using (StreamReader sr = new StreamReader(
					fname, Encoding.GetEncoding("UTF-8"))) {

					while ((line = sr.ReadLine()) != null) {
						if (line == "") continue;

						string[] split = line.Split(new char[] { ',' });
						if (split.Length < 2) continue;

						SetType(split[0], sea_area_once.sea_type.normal + Useful.ToInt32(split[1], 0), "", server);
						// 바뀐 때와 출처는 뒤에 더한 칸이라 옛 파일에는 없다
						sea_area_once area = find(split[0]);
						if (area == null) continue;
						sea_area_once.state once = area.Of(server);
						long ticks;
						once.changed = ((split.Length > 2) && long.TryParse(split[2], out ticks) && (ticks > 0) && (ticks < DateTime.MaxValue.Ticks)) ? new DateTime(ticks) : DateTime.MinValue;
						once.source = (split.Length > 3) ? split[3] : "";
					}
				}
			} catch {
				// 읽기실패
			}
		}

		/*-------------------------------------------------------------------------
		 기록
		---------------------------------------------------------------------------*/
		public void WriteSetting() {
			foreach (GvoWorldInfo.Server v in def.SERVERS) write(def.ServerPath(v) + def.SEAAREA_FNAME, v);
		}
		private void write(string fname, GvoWorldInfo.Server server) {
			try {
				using (StreamWriter sw = new StreamWriter(
					fname, false, Encoding.GetEncoding("UTF-8"))) {

					string str;
					foreach (sea_area_once d in m_groups) {
						str = d.name + ",";
						sea_area_once.state st = d.Of(server);
						str += (int)st.type;
						str += "," + st.changed.Ticks.ToString() + "," + st.source;
						sw.WriteLine(str);
					}
				}
			} catch {
				// 기록 실패
			}
		}

		/*-------------------------------------------------------------------------
		 마스크 읽기용 정보 초기화
		---------------------------------------------------------------------------*/
		public void InitializeFromMaskInfo() {
			m_progress_max = 0;
			m_progress_current = 0;
			m_progress_info_str = "로딩중...";
		}

		/*-------------------------------------------------------------------------
		 마스크에서 작성한다
		 마스크가 필요 없는 해역은 아무것도 하지 않는다
		---------------------------------------------------------------------------*/
		public bool CreateFromMask(string fname) {
			try {
				InitializeFromMaskInfo();

				// 이미지 읽기
				Bitmap bitmap = new Bitmap(fname);
				Size size = new Size(bitmap.Width, bitmap.Height);

				// 잠그고 이미지를 꺼낸다
				// R5G6B5 로 변환해 둔다
				BitmapData bmpdata = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
													ImageLockMode.ReadOnly,
													PixelFormat.Format16bppRgb565);

				IntPtr ptr = bmpdata.Scan0;
				int length = bmpdata.Height * bmpdata.Stride;
				int stride = bmpdata.Stride;
				byte[] image = new byte[length];
				Marshal.Copy(ptr, image, 0, length);
				bitmap.UnlockBits(bmpdata);

				// 원본은 해제해 둔다
				bitmap.Dispose();
				bitmap = null;

				m_progress_max = m_groups.Count;
				m_progress_current = 0;
				m_progress_info_str = "";
				foreach (sea_area_once d in m_groups) {
					m_progress_info_str = "텍스쳐전송중... " + d.name;
					d.CreateFromMask(m_lib.device, ref image, size, stride);
					m_progress_current++;
				}
				m_progress_info_str = "완료";

				image = null;
				m_is_loaded_mask = true;		// 마스크 읽기 완료

				create_always_safe(Path.Combine(Path.GetDirectoryName(fname), def.MAP_SAFE_MASK_FNAME));

				System.GC.Collect();
			} catch {
				// 무언가 실패
				return false;
			}
			return true;
		}

		/*-------------------------------------------------------------------------
		 늘 안전한 해역을 그 마스크 그림에서 만든다
		 그림이 없거나 읽지 못하면 그리지 않을 뿐이다
		---------------------------------------------------------------------------*/
		private void create_always_safe(string fname) {
			try {
				if (!File.Exists(fname)) return;
				using (Bitmap bitmap = new Bitmap(fname)) {
					Size size = new Size(bitmap.Width, bitmap.Height);
					BitmapData bmpdata = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
														ImageLockMode.ReadOnly, PixelFormat.Format16bppRgb565);
					int stride = bmpdata.Stride;
					byte[] image = new byte[bmpdata.Height * stride];
					Marshal.Copy(bmpdata.Scan0, image, 0, image.Length);
					bitmap.UnlockBits(bmpdata);
					m_always_safe.CreateFromMask(m_lib.device, ref image, size, stride);
					m_is_always_safe_created = true;
				}
			} catch {
			}
		}

		/*-------------------------------------------------------------------------
		 업데이트
		---------------------------------------------------------------------------*/
		public void Update() {
			m_alpha = ALPHA_MIN + ALPHA_CENTER + (int)((float)Math.Sin(Useful.ToRadian(m_angle)) * ALPHA_CENTER);
			m_angle += ANGLE_STEP;
			if (m_angle >= 360) m_angle -= 360;

			m_alpha2 = ALPHA_MIN + ALPHA_CENTER + (int)((float)Math.Sin(Useful.ToRadian(m_angle2)) * ALPHA_CENTER);
			m_angle2 += ANGLE_STEP2;
			if (m_angle2 >= 360) m_angle2 -= 360;

			// 애니메이션 중단
			// 가변 프레임 레이트가 되었기 때문
			m_angle = 30;
			m_angle2 = 30;
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		public void Draw() {
			m_lib.device.SetDepthTest(false);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 0);
			m_lib.device.SetDepthTest(true);
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		private void draw_proc(Vector2 offset, LoopXImage image) {
			// 마스크를 읽지 못했으면 그리지 않는다. 그리면 범위 사각형 전체(육지와 흑해까지)가 칠해진다
			if ((image.VectorMap != null) && image.VectorMap.HasSeaMask) {
				// 윤곽선 지도: 늘 안전한 해역도 해역의 도형으로 칠한다(목록은 tools/make_safe_mask.py 의 SAFE 와 같다)
				int color = (m_color_type == color_type.type1) ? Color.FromArgb(m_alpha, 0, 210, 90).ToArgb() : Color.FromArgb(m_alpha, 0, 190, 70).ToArgb();
				Vector2 origin = image.GlobalPos2LocalPos(new Vector2(0, 0), offset);
				foreach (string name in ALWAYS_SAFE_SEAS) image.VectorMap.DrawSea(name, origin, image.ImageSize.X * image.ImageScale, color);
			} else
			if (m_is_always_safe_created) m_always_safe.Draw(offset, image, m_alpha, m_alpha2, m_color_type);
			foreach (sea_area_once d in m_groups) {
				// debug
				//				d.Type	= sea_area_once.sea_type.lawless;
				d.Draw(offset, image, m_alpha, m_alpha2, m_color_type);
			}
		}

		/*-------------------------------------------------------------------------
		 상태를 설정한다
		---------------------------------------------------------------------------*/
		// source: 인식, 직접, 공유, 로그
		// server 를 넘기지 않으면 지도에 보는 서버의 것을 바꾼다
		private GvoWorldInfo.Server m_view = GvoWorldInfo.Server.Helene;
		public GvoWorldInfo.Server RecordServer { get { return m_lib.setting.server; } }		// 기록하는 배의 서버(로그 분석이 쓴다)
		public void SetView(GvoWorldInfo.Server server) {
			if (m_view == server) return;
			m_view = server;
			foreach (sea_area_once d in m_groups) d.View = (int)server;
			m_lib.setting.req_update_map.Request();
		}
		public bool SetType(string name, sea_area.sea_area_once.sea_type type, string source = "직접") {
			return SetType(name, type, source, m_view);
		}
		public bool SetType(string name, sea_area.sea_area_once.sea_type type, string source, GvoWorldInfo.Server server) {
			if (server == GvoWorldInfo.Server.Unknown) return false;
			sea_area.sea_area_once d = find(name);
			if (d == null) return false;
			if (d.name == null) return false;

			if ((int)type < 0) type = sea_area_once.sea_type.normal;
			if ((int)type > (int)sea_area_once.sea_type.lawless) type = sea_area_once.sea_type.normal;

			// 이전과 다른 경우 지도 합성을 리퀘스트한다
			sea_area_once.state st = d.Of(server);
			if (st.type != type) {
				st.type = type;
				st.changed = DateTime.Now;
				st.source = source;
				if (server == m_view) m_lib.setting.req_update_map.Request();
			}
			return true;
		}

		/*-------------------------------------------------------------------------
		 리셋
		 전체 해역군을 통상 상태로 만든다
		---------------------------------------------------------------------------*/
		public void ResetSeaType() {
			foreach (sea_area.sea_area_once a in m_groups) {
				sea_area_once.state d = a.Of(m_view);
				if (d.type != sea_area_once.sea_type.normal) {
					d.changed = DateTime.Now;
					d.source = "직접";
				}
				d.type = sea_area_once.sea_type.normal;
			}
		}

		/*-------------------------------------------------------------------------
		 지도 좌표에서 해역군명을 얻는다
		 얻은 이름은 SetType() 에 사용할 수 있다
		 해역군명을 얻지 못한 경우에는 null 을 반환한다
		---------------------------------------------------------------------------*/
		public string Find(Vector2 pos) {
			return Find(transform.ToPoint(pos));
		}
		public string Find(Point pos) {
			// 해역의 위치는 기준 지도의 픽셀이다
			float ratio = get_map_ratio(m_lib.loop_image);
			pos = new Point((int)(pos.X / ratio), (int)(pos.Y / ratio));
			foreach (sea_area.sea_area_once d in m_groups) {
				if (d.HitTest(pos)) return d.name;	  // 발견된 해역군명을 반환한다
			}
			return null;
		}

		/*-------------------------------------------------------------------------
		 검색
		---------------------------------------------------------------------------*/
		// 해역의 지금 상태. 변동하지 않는 해역이면 ""
		public string GetStateString(string sea, GvoWorldInfo.Server server) {
			if (Array.IndexOf(ALWAYS_SAFE_SEAS, sea) >= 0) return "안전해역";
			sea_area.sea_area_once area = m_groups.Find(delegate(sea_area.sea_area_once d) { return d.HasSea(sea); });
			return (area != null) ? area.Of(server).type_str : "";
		}
		public bool IsLawless(string sea, GvoWorldInfo.Server server) {
			foreach (sea_area.sea_area_once d in m_groups) {
				if ((d.Of(server).type == sea_area_once.sea_type.lawless) && d.HasSea(sea)) return true;
			}
			return false;
		}
		private sea_area.sea_area_once find(string name) {
			if (name == null) return null;
			foreach (sea_area.sea_area_once d in m_groups) {
				if (d.name == name) return d;
			}
			// 지정된 이름의 해역군이 존재하지 않는다
			return null;
		}

		/*-------------------------------------------------------------------------
		 드래그 앤 드롭에서의 분석
		---------------------------------------------------------------------------*/
		public static List<sea_area_once_from_dd> AnalizeFromDD(string str) {
			List<sea_area_once_from_dd> list = new List<sea_area_once_from_dd>();
			string[] lines = str.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
			foreach (string l in lines) {
				sea_area_once_from_dd data = new sea_area_once_from_dd();
				if (data.Analize(l)) {
					list.Add(data);
				}
			}
			return list;
		}

		/*-------------------------------------------------------------------------
		 드래그 앤 드롭에서의 분석을 반영
		 목록 전부를 반영시킨다
		---------------------------------------------------------------------------*/
		public void UpdateFromDD(List<sea_area_once_from_dd> list, bool is_clear) {
			if (list == null) return;
			if (is_clear) ResetSeaType();		   // 전부를 위험해역으로 만든다

			// 역순으로 반영시킨다
			for (int i = list.Count - 1; i >= 0; i--) {
				SetType(list[i].name, list[i]._sea_type);
			}
		}
	}

	/*-------------------------------------------------------------------------
	 해역군 하나
	 드래그 앤 드롭에서의 분석 내용
	---------------------------------------------------------------------------*/
	public class sea_area_once_from_dd {
		private string m_name;		  // 해역군명
		private string m_server;		// 서버
		private DateTime m_date;			// 기한
		private sea_area.sea_area_once.sea_type m_sea_type;	 // 현황

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public string name { get { return m_name; } }
		public string server_str { get { return m_server; } }
		public DateTime date { get { return m_date; } }
		public string date_str { get { return Useful.TojbbsDateTimeString(m_date); } }
		public sea_area.sea_area_once.sea_type _sea_type { get { return m_sea_type; } }
		public string _sea_type_str { get { return sea_area.sea_area_once.ToString(m_sea_type); } }

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public sea_area_once_from_dd() {
			m_name = "";						// 해역군명
			m_server = "";					  // 서버
			m_date = new DateTime();			// 기한
			m_sea_type = sea_area.sea_area_once.sea_type.normal;		// 현황
		}

		/*-------------------------------------------------------------------------
		 분석
		 1데이터분
		 포맷
		   서버,해역명,상태,종료일시,보충
		 보충은 있어도 없어도 된다
		---------------------------------------------------------------------------*/
		public bool Analize(string line) {
			try {
				string[] split = line.Split(new char[] { ',' });
				if (split.Length < 4) return false;	 // 항목이 너무 적다

				m_server = split[0];
				m_name = split[1];
				if (split[2].IndexOf("안전") >= 0) {
					m_sea_type = sea_area.sea_area_once.sea_type.safty;
				} else if (split[2].IndexOf("무법") >= 0) {
					m_sea_type = sea_area.sea_area_once.sea_type.lawless;
				} else {
					m_sea_type = sea_area.sea_area_once.sea_type.normal;
				}
				m_date = Useful.ToDateTime(split[3]);
			} catch {
				return false;
			}
			return true;
		}
	}
}
