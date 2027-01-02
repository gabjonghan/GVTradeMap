/*-------------------------------------------------------------------------

 도시나 해역, 상륙 지점의 이름 그리기
 스프라이트 묶음을 만들어 두고 반복해서 그린다
 이름은 지도 배율이나 설정이 바뀔 때마다 서로 겹치지 않는 자리를 다시 고른다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;

using directx;
using gvo_base;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	class draw_infonames {
		// 지도를 확대할수록 그리는 것을 단계별로 늘린다. 한꺼번에 나타나면 어지럽다
		// 값은 휠 한 칸의 배율(0.3, 0.4, 0.5, 0.6, 0.7, 0.8, …)의 사이에 둔다
		private const float SCALE_CITY = 0.45f;		// 이보다 축소하면 조합 도시만
		private const float SCALE_SEA = 0.55f;		// 여기부터 해역명과 풍향
		private const float SCALE_SHORE = 0.65f;	// 여기부터 1차 상륙지
		private const float SCALE_ALL = 0.75f;		// 여기부터 그 밖의 상륙지, 큰 아이콘

		private gvt_lib m_lib;
		private GvoWorldInfo m_world;

		private bool m_is_create;			// 묶음을 만들면 true

		private gv_sprite_batch m_icons1;		// 대 아이콘용. 도시, 1차 상륙지, 2차 상륙지 순서
		private gv_sprite_batch m_icons2;		// 소 아이콘용. 순서는 위와 같다
		private gv_sprite_batch m_icons3;		// 조합도시 아이콘용

		// 이름. 자리를 정할 때마다 다시 채운다. 그리지 않는 이름은 비어 있다
		private gv_sprite_batch m_city_names;	// 도시명
		private gv_sprite_batch m_shore_names;	// 1차 상륙지, 개인농장
		private gv_sprite_batch m_land_names;	// 2차 상륙지, 내륙도시, 교외명 등 기타
		private gv_sprite_batch m_sea_names;	// 해역명

		private gv_sprite_batch m_sea_icons1;	// 여름용 풍향아이콘
		private gv_sprite_batch m_sea_icons2;	// 겨울용 풍향아이콘

		// 지금의 이름 자리를 정한 조건
		private bool m_is_placed;
		private float m_placed_scale;
		private float m_placed_dpi;
		private MapDrawNames m_placed_names;
		private bool m_placed_sea, m_placed_wind;
		private int m_placed_mask = -1;
		private MapIcon m_placed_icon;
		private int m_city_icon_size = -1;		// 지금 도시 아이콘을 만든 설정. 처음에는 반드시 맞춘다
		private placer m_city_icon_placer;		// 그 가운데 도시 기호가 차지한 자리. 이름으로 덮지 않는다
		private placer m_icon_placer;			// 자리를 정하는 동안 쓰는, 아이콘이 차지한 자리

		// 이름을 그리는 배율
		// 이름 텍스쳐는 화면에 나올 크기로 만들므로 보통 1 이다
		// 지도를 확대, 축소하는 동안에만 만들어 둔 것을 늘여 그린다(늘이면 흐려진다)
		private float m_name_scale = 1;
		private const int SMALL_NAME_SIZE = 16;		// 이보다 작은 이름은 두 배로 만들어 줄여 그린다

		// 누를 수 있는 자리. 화면에 그린 아이콘과 이름의 범위(지도 픽셀 × 배율)
		private struct hit_box {
			public RectangleF box;
			public GvoWorldInfo.Info info;
			public hit_box(RectangleF _box, GvoWorldInfo.Info _info) { box = _box; info = _info; }
		}
		private List<hit_box> m_hit_icons = new List<hit_box>();
		private List<hit_box> m_hit_names = new List<hit_box>();
		private GvoWorldInfo.Info m_place_info;		// 지금 자리를 정하고 있는 것
		private float m_max_name_width;		// 놓은 이름 가운데 가장 넓은 것(화면 픽셀)

		/*-------------------------------------------------------------------------
		 이미 놓인 것과 겹치는지 알아보는 표
		 좌표는 지도 이미지 좌표에 지도 배율을 곱한 것(화면 픽셀 단위)
		 지도는 좌우 끝이 이어지므로(유럽이 그 이음매에 있다) 한 바퀴 떨어진 자리에도 함께 넣는다
		---------------------------------------------------------------------------*/
		private class placer {
			private const int CELL = 64;
			private Dictionary<long, List<RectangleF>> m_cells = new Dictionary<long, List<RectangleF>>();
			private float m_loop_width;

			public placer(float loop_width) {
				m_loop_width = loop_width;
			}

			static private long key(int x, int y) {
				return ((long)x << 32) ^ (uint)y;
			}
			static private int cell(float v) {
				return (int)Math.Floor(v / CELL);
			}

			public bool IsFree(RectangleF r) {
				for (int y = cell(r.Top); y <= cell(r.Bottom); y++) {
					for (int x = cell(r.Left); x <= cell(r.Right); x++) {
						List<RectangleF> list;
						if (!m_cells.TryGetValue(key(x, y), out list)) continue;
						foreach (RectangleF i in list) {
							if (i.IntersectsWith(r)) return false;
						}
					}
				}
				return true;
			}

			// r 과 겹치는 것의 수
			public int Count(RectangleF r) {
				List<RectangleF> hit = new List<RectangleF>();
				for (int y = cell(r.Top); y <= cell(r.Bottom); y++) {
					for (int x = cell(r.Left); x <= cell(r.Right); x++) {
						List<RectangleF> list;
						if (!m_cells.TryGetValue(key(x, y), out list)) continue;
						foreach (RectangleF i in list) {
							if (i.IntersectsWith(r) && !hit.Contains(i)) hit.Add(i);
						}
					}
				}
				return hit.Count;
			}

			public void Add(RectangleF r) {
				add(r);
				add(new RectangleF(r.X - m_loop_width, r.Y, r.Width, r.Height));
				add(new RectangleF(r.X + m_loop_width, r.Y, r.Width, r.Height));
			}
			private void add(RectangleF r) {
				for (int y = cell(r.Top); y <= cell(r.Bottom); y++) {
					for (int x = cell(r.Left); x <= cell(r.Right); x++) {
						List<RectangleF> list;
						if (!m_cells.TryGetValue(key(x, y), out list)) {
							list = new List<RectangleF>();
							m_cells.Add(key(x, y), list);
						}
						list.Add(r);
					}
				}
			}
		}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public draw_infonames(gvt_lib lib, GvoWorldInfo world) {
			m_lib = lib;
			m_world = world;
			m_is_create = false;
			m_is_placed = false;
		}

		/*-------------------------------------------------------------------------
		 축소했거나 조합 도시만 그리는 설정인지 얻는다
		---------------------------------------------------------------------------*/
		private bool is_only_big_city(float scale) {
			return (scale < SCALE_CITY) || (m_lib.setting.map_draw_names == MapDrawNames.OnlyBigCity);
		}
		private bool is_draw_sea_name(float scale) {
			// 해역 이름은 도시 이름과 따로 켜고 끈다(범례의 "해역·풍향" 줄)
			if (!m_lib.setting.map_draw_sea_names) return false;
			if (scale < SCALE_SEA || m_lib.setting.map_draw_names == MapDrawNames.OnlyBigCity) return false;
			return true;
		}
		// 풍향 화살표(해역의 기호)
		private bool is_draw_wind(float scale) {
			return m_lib.setting.map_draw_wind && (scale >= SCALE_SEA);
		}

		/*-------------------------------------------------------------------------
		 지도 배율에서 그릴 수 있는 장소의 종류
		 -1 조합 도시만, 0 도시, 1 1차 상륙지까지, 2 모두
		---------------------------------------------------------------------------*/
		static private int get_max_kind(float scale) {
			if (scale < SCALE_CITY) return -1;
			if (scale < SCALE_SHORE) return 0;
			if (scale < SCALE_ALL) return 1;
			return 2;
		}

		/*-------------------------------------------------------------------------
		 조합(2)이나 주점아가씨(1)가 존재할 경우, 카리브 영지가 아닌 경우
		---------------------------------------------------------------------------*/
		static internal bool is_big_city(GvoWorldInfo.Info i) {
			return ((i.Sakaba & 2) == 2 || (i.Sakaba & 1) == 1) && (i.AllianceType != GvoWorldInfo.AllianceType.Territory
				|| (i.CulturalSphere != GvoWorldInfo.CulturalSphere.Caribbean && i.CulturalSphere != GvoWorldInfo.CulturalSphere.EastLatinAmerica));
		}
		static internal bool is_capital(GvoWorldInfo.Info i) {
			return (i.CityType == GvoWorldInfo.CityType.Capital) || (i.CityType == GvoWorldInfo.CityType.CapitalIslam);
		}

		/*-------------------------------------------------------------------------
		 도시명그리기
		 도시 아이콘 포함
		---------------------------------------------------------------------------*/
		public void DrawCityName() {
			update();

			m_lib.device.SetDepthTest(false);
			// 연결선은 아이콘 밑에 깔리게 먼저 그린다
			if (m_lib.setting.draw_place_links) m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_links_proc), 256);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_cityicon_proc), 64);
			if ((m_lib.setting.map_draw_names != MapDrawNames.Hide) && !IsHideNames) {
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_landname_proc), get_name_margin());
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_cityname_proc), get_name_margin());
				// 도시 기호는 이름보다 위에 한 번 더 그린다. 자리가 없어 이름이 기호를 덮을 때도 기호가 보인다
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_citytop_proc), 64);
			}
			if (m_lib.setting.map_flag_icon) m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_flag_proc), 64);
			m_lib.device.SetDepthTest(true);
		}

		/*-------------------------------------------------------------------------
		 해역명그리기
		 풍향 포함
		---------------------------------------------------------------------------*/
		public void DrawSeaName() {
			update();

			bool is_name = !IsHideNames && is_draw_sea_name(m_lib.loop_image.ImageScale), is_wind = is_draw_wind(m_lib.loop_image.ImageScale);
			if (!is_name && !is_wind) return;

			m_lib.device.SetDepthTest(false);
			if (is_wind) m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_seaicon_proc), 64);
			if (is_name) m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_seaname_proc), get_name_margin());
			m_lib.device.SetDepthTest(true);
		}

		/*-------------------------------------------------------------------------
		 이름을 그릴 때 화면 밖으로 얼마나 더 살필지(지도 픽셀)
		 이름은 지도 배율과 상관없이 화면 픽셀 크기가 정해져 있으므로, 축소할수록 지도 픽셀로는 넓어진다
		 모자라면 지도 이음매 옆의 이름이 화면 가장자리에서 통째로 사라진다
		---------------------------------------------------------------------------*/
		private int get_name_margin() {
			float scale = Math.Max(0.01f, m_lib.loop_image.ImageScale);
			// 해역명은 아이콘에서 이름 너비의 1.5배까지 떨어질 수 있다
			return 64 + (int)Math.Ceiling(m_max_name_width * 2.5f / scale);
		}

		/*-------------------------------------------------------------------------
		 묶음 하나를 그린다
		 count 가 0 보다 작으면 전부 그린다
		---------------------------------------------------------------------------*/
		private void draw_icons(gv_sprite_batch batch, Vector2 offset, LoopXImage image, int count = -1, int start = 0) {
			float scale = get_icon_scale();
			m_lib.device.sprites.DrawBatch(m_lib.icons.texture, batch, offset, image.ImageScale, new Vector2(scale, scale), count, start);
		}
		private void draw_names(gv_texture tex, gv_sprite_batch batch, Vector2 offset, LoopXImage image) {
			m_lib.device.sprites.DrawBatch(tex, batch, offset, image.ImageScale, new Vector2(m_name_scale, m_name_scale));
		}
		private float get_icon_scale() {
			return 1.01f * GetDpiScaleRatio() * get_size_zoom(m_lib.loop_image.ImageScale);
		}
		/*-------------------------------------------------------------------------
		 글자와 기호의 크기 배율(사용자 결정 2026-12-27)
		 지도 배율을 그대로 따라가지 않고 구간마다 정해 둔 값을 쓴다. 글자와 기호가 같은 값을 써서 서로의 비율이 늘 같다.
		 구간의 경계는 배율 칸(ZOOM_SCALES)의 사이에 둔다. 커지는 쪽은 설정의 한도(100~150%)에서 멈춘다
		   30·40% 0.75 / 50~70% 0.85 / 80·90% 0.93 / 100~145% 1 / 170~240% 1.15 / 290~500% 1.3
		---------------------------------------------------------------------------*/
		static private readonly float[] SIZE_ZOOM_STEPS = new float[] { 0.45f, 0.75f, 0.75f, 0.85f, 0.95f, 0.93f, 1.57f, 1f, 2.65f, 1.15f, float.MaxValue, 1.3f };
		static public float IconZoom(float scale) {
			for (int i = 0; i < SIZE_ZOOM_STEPS.Length; i += 2) {
				if (scale < SIZE_ZOOM_STEPS[i]) return SIZE_ZOOM_STEPS[i + 1];
			}
			return 1;
		}
		private float get_size_zoom(float scale) {
			float max = (float)Math.Max(1.0, Math.Min(NAME_ZOOM_MAX, m_lib.setting.map_name_zoom_max / 100.0));
			return Math.Min(max, IconZoom(scale));
		}

		/*-------------------------------------------------------------------------
		 상륙지그리기
		---------------------------------------------------------------------------*/
		private void draw_landname_proc(Vector2 offset, LoopXImage image) {
			draw_names(m_lib.nameTexture.elseTexture, m_shore_names, offset, image);
			draw_names(m_lib.nameTexture.elseTexture, m_land_names, offset, image);
		}

		/*-------------------------------------------------------------------------
		 도시명그리기
		---------------------------------------------------------------------------*/
		private void draw_cityname_proc(Vector2 offset, LoopXImage image) {
			draw_names(m_lib.nameTexture.cityTexture, m_city_names, offset, image);
		}

		/*-------------------------------------------------------------------------
		 아이콘그리기
		 상륙 지점도 포함
		---------------------------------------------------------------------------*/
		private void draw_cityicon_proc(Vector2 offset, LoopXImage image) {
			if (m_lib.setting.map_icon == MapIcon.Hide) return;

			MapIcon icon = m_lib.setting.map_icon;
			int mask = m_lib.setting.map_icon_mask;
			int max_kind = get_max_kind(image.ImageScale);
			if (max_kind < 0 || icon == MapIcon.OnlyBigCity) {
				draw_icons(m_icons3, offset, image);
				return;
			}
			// 묶음에는 도시, 1차 상륙지, 그 밖의 순서로 들어 있고 배율에 따라 앞에서부터 그린다.
			// 범례에서 끈 종류는 묶음에 빈 칸으로 들어 있다(create_batches)
			int c0 = m_world.Cities.Count, c1 = m_world.Shores.Count, c2 = m_world.NoSeas.Count;
			draw_icons(m_icons2, offset, image, c0, 0);
			if (max_kind >= 1) draw_icons(m_icons2, offset, image, c1, c0);
			if (max_kind >= 2) draw_icons(m_icons2, offset, image, c2, c0 + c1);
		}

		/*-------------------------------------------------------------------------
		 장소 사이의 연결선
		 양쪽 아이콘이 모두 그려지는 배율에서만 그린다
		 걸어서 들어가는 곳은 실선, 도시 사이의 육로는 점선. 다른 아이콘처럼 흰 테두리를 두른다
		---------------------------------------------------------------------------*/
		private const int LINK_COLOR = unchecked((int)0xFF9C5A1E);
		private const int LINK_HALO_COLOR = unchecked((int)0xD0FFFFFF);
		private Dictionary<GvoWorldInfo.Info, int> m_kinds;
		private int get_kind(GvoWorldInfo.Info i) {
			if (m_kinds == null) {
				m_kinds = new Dictionary<GvoWorldInfo.Info, int>();
				hittest_list[] lists = new hittest_list[] { m_world.Cities, m_world.Shores, m_world.NoSeas };
				for (int kind = 0; kind < lists.Length; kind++) {
					foreach (GvoWorldInfo.Info info in lists[kind]) m_kinds[info] = kind;
				}
			}
			int result;
			return m_kinds.TryGetValue(i, out result) ? result : 2;
		}
		private void draw_links_proc(Vector2 offset, LoopXImage image) {
			float scale = image.ImageScale;
			float dpi = GetDpiScaleRatio();
			d3d_line line = m_lib.device.line;
			float old_width = line.Width;
			bool old_antialias = line.Antialias;
			line.Antialias = true;

			float width = (float)Math.Max(1.5, 1.5 * dpi);
			float[] dash = new float[] { 4 * dpi, 3 * dpi };
			// 흰 테두리를 모두 그린 뒤 선을 그린다. 선이 만나는 곳에서 테두리가 선을 끊지 않는다
			for (int pass = 0; pass < 2; pass++) {
				foreach (GvoWorldInfo.Link link in m_world.Links) {
					if (get_draw_icon(link.from, get_kind(link.from), scale) == null) continue;
					if (get_draw_icon(link.to, get_kind(link.to), scale) == null) continue;

					Vector2 a = transform.ToVector2(link.from.position);
					Vector2 b = transform.ToVector2(link.to.position);
					// 지도 이음매를 건너는 연결은 가까운 쪽으로 잇는다
					if (b.X - a.X > image.ImageSize.X / 2) b.X -= image.ImageSize.X;
					if (a.X - b.X > image.ImageSize.X / 2) b.X += image.ImageSize.X;
					Vector2[] points = new Vector2[] { image.GlobalPos2LocalPos(a, offset), image.GlobalPos2LocalPos(b, offset) };

					line.Dash = link.is_road ? dash : null;
					if (pass == 0) {
						line.Width = width + 2 * dpi;
						line.Draw(points, LINK_HALO_COLOR);
					} else {
						line.Width = width;
						line.Draw(points, LINK_COLOR);
					}
				}
			}
			line.Dash = null;
			line.Width = old_width;
			line.Antialias = old_antialias;
		}

		// 도시의 것만 그린다. 묶음의 앞쪽이 도시다
		private void draw_citytop_proc(Vector2 offset, LoopXImage image) {
			MapIcon icon = m_lib.setting.map_icon;
			if (icon == MapIcon.Hide) return;
			if (get_max_kind(image.ImageScale) < 0 || icon == MapIcon.OnlyBigCity) {
				draw_icons(m_icons3, offset, image);
				return;
			}
			draw_icons(m_icons2, offset, image, m_world.Cities.Count);
		}

		/*-------------------------------------------------------------------------
		 해역명과 풍향
		---------------------------------------------------------------------------*/
		private void draw_seaname_proc(Vector2 offset, LoopXImage image) {
			draw_names(m_lib.nameTexture.elseTexture, m_sea_names, offset, image);
		}
		private void draw_seaicon_proc(Vector2 offset, LoopXImage image) {
			bool is_summer = (m_world.Season.now_season == gvo_season.season.summer);
			draw_icons(is_summer ? m_sea_icons1 : m_sea_icons2, offset, image);
		}

		/*-------------------------------------------------------------------------
		 이름의 글자 높이(픽셀)를 얻는다
		 지도를 확대하면 설정한 정도만큼 따라 커진다
		---------------------------------------------------------------------------*/
		private const double NAME_ZOOM_MAX = 1.5;
		private int get_name_size(float map_scale) {
			GlobalSettings s = m_lib.setting;
			// 기호와 같은 구간별 배율을 쓴다(get_size_zoom)
			double size = s.map_name_size * GetDpiScaleRatio() * get_size_zoom(map_scale);
			return (int)Math.Round(size);
		}

		/*-------------------------------------------------------------------------
		 그리기 전의 준비
		 이름 텍스쳐와 묶음을 만들고, 조건이 바뀌었으면 이름 자리를 다시 정한다
		---------------------------------------------------------------------------*/
		private void update() {
			GlobalSettings s = m_lib.setting;
			float scale = m_lib.loop_image.ImageScale;
			float dpi = GetDpiScaleRatio();

			// 아주 큰 글자는 만드는 데 오래 걸리므로 정해진 크기까지만 만들고 늘여 그린다
			int size = nameTexture.ClampSize(get_name_size(scale));
			// 작은 글자는 두 배 크기로 만들어 절반으로 줄여 그린다. 100% 배율의 화면에서는 글자가 11 픽셀쯤이라
			// 그 크기로 바로 만들면 굵은 획이 뭉개지고 계단이 진다(사용자 지적 2026-12-27)
			int build_size = (size < SMALL_NAME_SIZE) ? size * 2 : Math.Min(size, nameTexture.BUILD_MAX_SIZE);
			bool is_rebuild = m_lib.nameTexture.Build(m_world, s.map_name_font, s.map_name_bold, build_size);
			float name_scale = (float)size / m_lib.nameTexture.size;

			// 도시 아이콘의 크기가 바뀌면 아이콘의 사각형부터 다시 만든다
			if (m_city_icon_size != s.map_city_icon_size) {
				m_city_icon_size = s.map_city_icon_size;
				m_lib.device.SetDepthTest(false);		// 모아 둔 그리기가 이전 사각형을 쓰고 있을 수 있다
				m_lib.device.SetDepthTest(true);
				m_lib.icons.SetCityIcon(m_city_icon_size);
				m_world.RefreshDrawRects();
				m_is_create = false;
				m_is_placed = false;
			}

			if (m_batch_mask != s.map_icon_mask) m_is_create = false;		// 끈 종류는 묶음에서 빠진다
			// 국기로 그리는 도시는 묶음에서 빠지므로, 동맹국이 바뀌면 다시 만든다
			int flags = get_flag_signature();
			if (m_flag_signature != flags) {
				m_flag_signature = flags;
				m_is_create = false;
				m_is_placed = false;
			}
			if (!m_is_create) {
				m_is_create = true;
				m_batch_mask = s.map_icon_mask;
				create_batches();
			}

			if (is_rebuild || !m_is_placed || (m_name_scale != name_scale)
				|| (m_placed_scale != scale) || (m_placed_dpi != dpi)
				|| (m_placed_names != s.map_draw_names) || (m_placed_icon != s.map_icon) || (m_placed_sea != s.map_draw_sea_names) || (m_placed_wind != s.map_draw_wind)
				|| (m_placed_mask != s.map_icon_mask * 8 + s.map_name_mask)) {
				m_placed_mask = s.map_icon_mask * 8 + s.map_name_mask;
				m_placed_sea = s.map_draw_sea_names;
				m_placed_wind = s.map_draw_wind;
				m_is_placed = true;
				m_place_serial++;
				m_placed_scale = scale;
				m_placed_dpi = dpi;
				m_placed_names = s.map_draw_names;
				m_placed_icon = s.map_icon;
				m_name_scale = name_scale;
				m_max_name_width = 0;
				place_names(scale, dpi);
			}
		}

		/*-------------------------------------------------------------------------
		 묶음을 만든다
		 아이콘은 위치가 변하지 않으므로 여기서 채운다
		---------------------------------------------------------------------------*/
		private void create_batches() {
			int icon_count = m_world.Cities.Count + m_world.Shores.Count + m_world.NoSeas.Count;
			m_icons1 = m_lib.device.CreateSpriteBatch(icon_count);
			m_icons2 = m_lib.device.CreateSpriteBatch(icon_count);
			m_icons3 = m_lib.device.CreateSpriteBatch(m_world.Cities.Count);
			m_city_names = m_lib.device.CreateSpriteBatch(m_world.Cities.Count);
			m_shore_names = m_lib.device.CreateSpriteBatch(m_world.Shores.Count);
			m_land_names = m_lib.device.CreateSpriteBatch(m_world.NoSeas.Count);

			int icon = 0;
			int index = 0;
			foreach (GvoWorldInfo.Info i in m_world.Cities) {
				set_icons(icon++, i);
				if (is_big_city(i)) {
					m_icons3.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), (is_icon_on(i) && !has_flag(i)) ? i.SmallIconRect : null, 0);
				}
				index++;
			}
			foreach (GvoWorldInfo.Info i in m_world.Shores) set_icons(icon++, i);
			foreach (GvoWorldInfo.Info i in m_world.NoSeas) set_icons(icon++, i);

			// 해역명과 풍향
			m_sea_icons1 = m_lib.device.CreateSpriteBatch(m_world.Seas.Count);
			m_sea_icons2 = m_lib.device.CreateSpriteBatch(m_world.Seas.Count);
			m_sea_names = m_lib.device.CreateSpriteBatch(m_world.Seas.Count);

			Vector2 diff = get_wind_offset();
			d3d_sprite_rects.rect wind = m_lib.icons.GetIcon(icons.icon_index.wind_arrow);
			index = 0;
			foreach (GvoWorldInfo.Info i in m_world.Seas) {
				if (i.SeaInfo != null) {
					Vector2 pos = get_wind_pos(i);
					m_sea_icons1.Set(index, pos, diff, wind, i.SeaInfo.SummerAngle);
					m_sea_icons2.Set(index, pos, diff, wind, i.SeaInfo.WinterAngle);
				}
				index++;
			}
		}
		private void set_icons(int index, GvoWorldInfo.Info i) {
			m_icons1.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), has_flag(i) ? null : i.IconRect, 0);
			m_icons2.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), (is_icon_on(i) && !has_flag(i)) ? i.SmallIconRect : null, 0);
		}
		private int m_batch_mask = -1;
		/*-------------------------------------------------------------------------
		 범례의 줄(설정 창의 "도시·장소" 탭)과 장소의 종류
		 목록(Cities / Shores / NoSeas)은 배율 단계를 위한 것이라 범례의 줄과 다르다
		 (Shores 에 농장·개척도시가, NoSeas 에 교외·내륙 도시가 있다). 범례는 장소의 종류로 정한다(리뷰 지적 2026-12-26)
		   1 도시(내륙 도시, 개척도시, 가상 도시 포함)  2 상륙지·교외  4 2차 필드·농장
		---------------------------------------------------------------------------*/
		static public int LegendBit(GvoWorldInfo.Info i) {
			switch (i.InfoType) {
				case GvoWorldInfo.InfoType.Shore:
				case GvoWorldInfo.InfoType.OutsideCity: return 2;
				case GvoWorldInfo.InfoType.Shore2:
				case GvoWorldInfo.InfoType.PF: return 4;
			}
			return 1;
		}
		private bool is_icon_on(GvoWorldInfo.Info i) {
			return (m_lib.setting.map_icon_mask & LegendBit(i)) != 0;
		}
		private bool is_name_on(GvoWorldInfo.Info i) {
			return (m_lib.setting.map_draw_names != MapDrawNames.Hide) && ((m_lib.setting.map_name_mask & LegendBit(i)) != 0);
		}
		// 풍향 아이콘의 위치와 화면 오프셋
		static private Vector2 get_wind_pos(GvoWorldInfo.Info i) {
			return new Vector2(i.position.X - 1, i.position.Y + 1);
		}
		private Vector2 get_wind_offset() {
			int diff = (int)(3 * GetDpiScaleRatio());
			return new Vector2(-diff, diff);
		}

		/*-------------------------------------------------------------------------
		 지금 설정에서 그려지는 아이콘을 얻는다. 그리지 않으면 null
		 kind 는 0 도시, 1 1차 상륙지, 2 그 밖
		---------------------------------------------------------------------------*/
		private d3d_sprite_rects.rect get_draw_icon(GvoWorldInfo.Info i, int kind, float scale) {
			MapIcon icon = m_lib.setting.map_icon;
			if (icon == MapIcon.Hide) return null;
			int max_kind = get_max_kind(scale);
			if (!is_icon_on(i)) return null;		// 범례에서 끈 종류
			if (max_kind < 0 || icon == MapIcon.OnlyBigCity) {
				return ((kind == 0) && is_big_city(i)) ? i.SmallIconRect : null;
			}
			if (kind > max_kind) return null;
			return i.SmallIconRect;
		}

		/*-------------------------------------------------------------------------
		 스프라이트가 차지하는 범위를 얻는다. 기준 위치로부터의 화면 픽셀
		---------------------------------------------------------------------------*/
		static private RectangleF get_box(d3d_sprite_rects.rect rect, float sprite_scale, Vector2 offset) {
			if (rect == null) return new RectangleF(offset.X - 1, offset.Y - 1, 2, 2);
			return new RectangleF(offset.X + rect.lefttop.X * sprite_scale, offset.Y + rect.lefttop.Y * sprite_scale,
									rect.size.X * sprite_scale, rect.size.Y * sprite_scale);
		}

		// 풍향 아이콘은 돌아가므로 가장 긴 변의 정사각형으로 본다
		static private RectangleF get_wind_box(d3d_sprite_rects.rect wind, float icon_scale, Vector2 offset) {
			RectangleF box = get_box(wind, icon_scale, offset);
			float size = Math.Max(box.Width, box.Height);
			return new RectangleF(box.X + (box.Width - size) / 2, box.Y + (box.Height - size) / 2, size, size);
		}

		static private RectangleF move(RectangleF box, Vector2 pos, float scale) {
			box.Offset((float)Math.Floor(pos.X * scale), (float)Math.Floor(pos.Y * scale));
			return box;
		}

		/*-------------------------------------------------------------------------
		 지도 좌표(지도 픽셀)에 그려진 것을 찾는다
		 아이콘과 이름 위에서만 잡힌다. 겹친 곳에서는 아이콘이 먼저이고 가운데가 가까운 것을 고른다
		 자리를 아직 정하지 않았으면(이름을 지도 그림에 합성하는 설정 등) false. 그때는 좌표만으로 찾아야 한다
		---------------------------------------------------------------------------*/
		private int m_place_serial;			// 자리를 다시 정할 때마다 늘어난다

		/*-------------------------------------------------------------------------
		 지금 그려져 있는 아이콘의 범위들(지도 픽셀 × 배율)
		 게임 자료의 점이 아이콘을 덮지 않게 비켜 놓는 데 쓴다
		 자리를 정하지 않았으면 false
		---------------------------------------------------------------------------*/
		// 도시 이름 곁에 쓸 시세 글의 크기(화면 픽셀)를 돌려주는 함수(watch_prices). 달라지면 Invalidate 를 부른다
		public Func<GvoWorldInfo.Info, float, SizeF> LabelSize;
		// 정한 자리. 도시의 화면 위치로부터의 픽셀
		private Dictionary<GvoWorldInfo.Info, Vector2> m_price_pos = new Dictionary<GvoWorldInfo.Info, Vector2>();
		public Dictionary<GvoWorldInfo.Info, Vector2> PricePos { get { return m_price_pos; } }
		public int PlaceSerial { get { return m_place_serial; } }
		public bool IsHideNames;		// 이름을 잠깐 감춘다(키를 누르는 동안 시세를 보일 때)

		/*-------------------------------------------------------------------------
		 글 하나를 도시 기호 둘레의 빈 자리에 놓는다. 이름이 있으면 그 아래·위가 먼저다
		 자리가 없으면 놓지 않는다(이름이 먼저다. 시세 창에서 볼 수 있다)
		---------------------------------------------------------------------------*/
		static private bool place_label(placer p, placer picon, RectangleF icon, RectangleF name, SizeF size, float gap, out RectangleF res) {
			List<PointF> list = new List<PointF>();
			float w = size.Width, h = size.Height;
			if (name.Width > 0) {
				// 이름이 기호의 왼쪽에 있으면 오른쪽 끝을 맞춘다
				bool is_left = name.Left + name.Width / 2 < icon.Left;
				float x1 = is_left ? name.Right - w : name.Left, x2 = is_left ? name.Left : name.Right - w;
				list.Add(new PointF(x1, name.Bottom));
				list.Add(new PointF(x1, name.Top - h));
				list.Add(new PointF(x2, name.Bottom));
				list.Add(new PointF(x2, name.Top - h));
			}
			float cx = icon.Left + icon.Width / 2, cy = icon.Top + icon.Height / 2;
			list.Add(new PointF(icon.Right + gap, cy - h / 2));
			list.Add(new PointF(icon.Left - gap - w, cy - h / 2));
			list.Add(new PointF(cx - w / 2, icon.Bottom + gap));
			list.Add(new PointF(cx - w / 2, icon.Top - gap - h));
			list.Add(new PointF(icon.Right, icon.Bottom + gap));
			list.Add(new PointF(icon.Right, icon.Top - gap - h));
			list.Add(new PointF(icon.Left - w, icon.Bottom + gap));
			list.Add(new PointF(icon.Left - w, icon.Top - gap - h));
			foreach (PointF c in list) {
				RectangleF r = new RectangleF(c.X, c.Y + 1, w, h - 2);
				if (!p.IsFree(r) || !picon.IsFree(r)) continue;
				p.Add(r);
				res = new RectangleF(c.X, c.Y, w, h);
				return true;
			}
			res = RectangleF.Empty;
			return false;
		}
		// 이름을 감춘 동안의 자리. 기호만 피해서 앞의 것부터 놓는다
		public Dictionary<GvoWorldInfo.Info, Vector2> PlaceLabels(List<KeyValuePair<GvoWorldInfo.Info, SizeF>> sizes) {
			Dictionary<GvoWorldInfo.Info, Vector2> res = new Dictionary<GvoWorldInfo.Info, Vector2>();
			float scale = m_placed_scale;
			placer p = new placer(m_lib.loop_image.ImageSize.X * scale), picon = new placer(m_lib.loop_image.ImageSize.X * scale);
			Dictionary<GvoWorldInfo.Info, RectangleF> icons = new Dictionary<GvoWorldInfo.Info, RectangleF>();
			foreach (hit_box h in m_hit_icons) {
				if (h.info.InfoType == GvoWorldInfo.InfoType.Sea) continue;
				icons[h.info] = h.box;
				if (LegendBit(h.info) == 1) picon.Add(h.box);		// 상륙지의 점은 덮어도 된다
			}
			foreach (KeyValuePair<GvoWorldInfo.Info, SizeF> i in sizes) {
				RectangleF icon, r;
				if (!icons.TryGetValue(i.Key, out icon)) continue;
				if (place_label(p, picon, icon, RectangleF.Empty, i.Value, 1, out r)) res[i.Key] = to_offset(r, i.Key, scale);
			}
			return res;
		}
		static private Vector2 to_offset(RectangleF r, GvoWorldInfo.Info i, float scale) {
			return new Vector2(r.X - (float)Math.Floor(i.position.X * scale), r.Y - (float)Math.Floor(i.position.Y * scale));
		}

		/*-------------------------------------------------------------------------
		 동맹국 국기를 도시 기호로 쓰기(설정 map_flag_icon. 사용자 결정 2026-12-30: 기본은 종전 기호)
		 크기로 등급을 나타낸다: 본거지(노란 테두리) > 조합 도시 > 그 밖. 이슬람권은 아래에 파란 줄을 긋는다
		 국기 그림이 없는 나라(무소속, 제노바, 러시아, 스웨덴, 해적)는 종전 기호 그대로다
		---------------------------------------------------------------------------*/
		private Dictionary<GvoWorldInfo.Country, gv_texture> m_flags;
		private int m_flag_signature = 0;
		private gv_texture get_flag(GvoWorldInfo.Country c) {
			if (m_flags == null) {
				m_flags = new Dictionary<GvoWorldInfo.Country, gv_texture>();
				foreach (GvoWorldInfo.Country n in Enum.GetValues(typeof(GvoWorldInfo.Country))) {
					string file = System.IO.Path.Combine(def.FLAGS_PATH, n.ToString() + ".png");
					if (!System.IO.File.Exists(file)) continue;
					try {
						using (Bitmap b = new Bitmap(file)) {
							// 그림의 가장자리 한 픽셀은 게임의 검은 테두리다
							int w = b.Width - 2, h = b.Height - 2;
							UInt32[] px = new UInt32[w * h];
							for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = (UInt32)b.GetPixel(x + 1, y + 1).ToArgb();
							m_flags[n] = m_lib.device.CreateTexture(px, w, h);
						}
					} catch {
					}
				}
			}
			gv_texture t;
			return m_flags.TryGetValue(c, out t) ? t : null;
		}
		private bool has_flag(GvoWorldInfo.Info i) {
			return m_lib.setting.map_flag_icon && (i.InfoType == GvoWorldInfo.InfoType.City) && (get_flag(i.MyCountry) != null);
		}
		private int get_flag_signature() {
			if (!m_lib.setting.map_flag_icon) return 0;
			int res = 17;
			foreach (GvoWorldInfo.Info i in m_world.Cities) res = unchecked(res * 31 + (int)i.MyCountry + 1);
			return res;
		}
		// 국기의 범위(테두리 포함). 기준 위치로부터의 화면 픽셀
		private RectangleF get_flag_box(GvoWorldInfo.Info i) {
			float s = GetDpiScaleRatio() * get_size_zoom(m_lib.loop_image.ImageScale) * m_lib.setting.map_city_icon_size / 80f;
			s *= Math.Min(1, 0.55f + 0.45f * m_lib.loop_image.ImageScale);		// 줄인 지도에서는 서로 덮지 않게 작게
			float w = (float)Math.Round((is_capital(i) ? 22 : is_big_city(i) ? 17 : 13) * s), h = (float)Math.Round(w * 0.68f);
			return new RectangleF(-(float)Math.Floor(w / 2), -(float)Math.Floor(h / 2), w, h);
		}
		private RectangleF get_icon_box(GvoWorldInfo.Info i, int kind, float scale) {
			d3d_sprite_rects.rect icon = get_draw_icon(i, kind, scale);
			if ((icon != null) && has_flag(i)) return get_flag_box(i);
			return get_box(icon, get_icon_scale(), new Vector2(0, 0));
		}
		private void draw_flag_proc(Vector2 offset, LoopXImage image) {
			float line = (float)Math.Max(1, Math.Round(GetDpiScaleRatio()));
			Vector2 screen = m_lib.device.client_size;
			// 작은 것부터. 겹친 곳에서 본거지의 국기가 위에 온다
			for (int rank = 0; rank < 3; rank++)
			foreach (GvoWorldInfo.Info i in m_world.Cities) {
				if ((is_capital(i) ? 2 : is_big_city(i) ? 1 : 0) != rank) continue;
				if (!has_flag(i) || (get_draw_icon(i, 0, image.ImageScale) == null)) continue;
				Vector2 p = image.GlobalPos2LocalPos(transform.ToVector2(i.position), offset);
				if ((p.X < -40) || (p.Y < -40) || (p.X > screen.X + 40) || (p.Y > screen.Y + 40)) continue;
				RectangleF b = get_flag_box(i);
				float x = (float)Math.Floor(p.X) + b.X, y = (float)Math.Floor(p.Y) + b.Y;
				bool islam = (i.CityType == GvoWorldInfo.CityType.CityIslam) || (i.CityType == GvoWorldInfo.CityType.CapitalIslam);
				// 옅은 그림자, 테두리, 국기
				m_lib.device.DrawFillRect(new Vector3(x - 1, y - 1, 0.3f), new Vector2(b.Width + 2, b.Height + 2), Color.FromArgb(110, 0, 0, 0).ToArgb());
				m_lib.device.DrawFillRect(new Vector3(x, y, 0.3f), new Vector2(b.Width, b.Height), is_capital(i) ? Color.FromArgb(255, 255, 205, 30).ToArgb() : -1);
				m_lib.device.DrawTexture(get_flag(i.MyCountry), new Vector3(x + line, y + line, 0.3f), new Vector2(b.Width - line * 2, b.Height - line * 2));
				if (islam) m_lib.device.DrawFillRect(new Vector3(x, y + b.Height, 0.3f), new Vector2(b.Width, line * 2), Color.FromArgb(255, 36, 104, 230).ToArgb());
			}
		}
		public void Invalidate() { m_is_placed = false; }

		public bool GetIconBoxes(List<RectangleF> boxes, out int serial) {
			serial = m_place_serial;
			if (!m_is_placed || (m_placed_scale != m_lib.loop_image.ImageScale)) return false;
			if (m_lib.setting.map_icon == MapIcon.Hide) return false;
			foreach (hit_box h in m_hit_icons) boxes.Add(h.box);
			return true;
		}

		public bool HitTest(Vector2 map_pos, out GvoWorldInfo.Info info) {
			info = null;
			float scale = m_lib.loop_image.ImageScale;
			if (!m_is_placed || (m_placed_scale != scale)) return false;
			// 아이콘을 그리지 않는 설정에서는 이름이 빠진 도시를 누를 곳이 없다. 좌표로 찾게 한다
			if (m_lib.setting.map_icon == MapIcon.Hide) return false;

			float dpi = m_placed_dpi;
			float loop_width = m_lib.loop_image.ImageSize.X * scale;
			// 작은 점도 누를 수 있게 아이콘의 범위는 정해진 크기까지 넓힌다
			float min_size = 14 * dpi;
			info = find_hit(m_hit_icons, map_pos.X * scale, map_pos.Y * scale, loop_width, min_size, 2 * dpi);
			if (info == null) info = find_hit(m_hit_names, map_pos.X * scale, map_pos.Y * scale, loop_width, 0, dpi);
			// 기호를 끈 종류가 있으면 그 장소는 범위가 없다. 못 찾았으면 좌표로 찾게 한다(기호를 꺼도 그 자리를 누를 수 있게)
			if ((info == null) && (m_lib.setting.map_icon_mask != 7)) return false;
			return true;
		}

		static private GvoWorldInfo.Info find_hit(List<hit_box> list, float x, float y, float loop_width, float min_size, float margin) {
			GvoWorldInfo.Info best = null;
			float best_length = float.MaxValue;
			foreach (hit_box h in list) {
				float mx = Math.Max(margin, (min_size - h.box.Width) / 2);
				float my = Math.Max(margin, (min_size - h.box.Height) / 2);
				if ((y < h.box.Top - my) || (y >= h.box.Bottom + my)) continue;
				for (int k = -1; k <= 1; k++) {
					float px = x + k * loop_width;
					if ((px < h.box.Left - mx) || (px >= h.box.Right + mx)) continue;
					float dx = px - (h.box.Left + h.box.Width / 2);
					float dy = y - (h.box.Top + h.box.Height / 2);
					float length = dx * dx + dy * dy;
					if (length >= best_length) continue;
					best = h.info;
					best_length = length;
				}
			}
			return best;
		}

		/*-------------------------------------------------------------------------
		 이름의 자리를 정한다
		 아이콘을 먼저 놓고, 중요한 이름부터 아이콘 둘레의 빈 자리에 놓는다
		 놓을 자리가 없는 이름은 그리지 않는다(확대하면 자리가 생긴다)
		---------------------------------------------------------------------------*/
		private void place_names(float scale, float dpi) {
			MapDrawNames names = m_lib.setting.map_draw_names;
			// "큰 아이콘" 설정은 없앴지만 이름을 둘 쪽의 힌트는 종전 기본값(크게 확대하면 첫째 오프셋)대로 고른다. 바꾸면 이름 자리가 통째로 달라진다
			bool is_big_icon = scale >= SCALE_ALL;
			bool only_big = is_only_big_city(scale);
			int max_kind = get_max_kind(scale);
			int name_mask = (names == MapDrawNames.Hide) ? 0 : m_lib.setting.map_name_mask;
			// 범례에서 끈 종류의 이름은 장소마다 가린다(is_name_on). 여기서는 배율 단계만 본다
			bool draw_city = name_mask != 0;
			bool draw_shore = (name_mask != 0) && !only_big && (max_kind >= 1);
			bool draw_land = (name_mask != 0) && !only_big && (max_kind >= 2);
			bool draw_sea = is_draw_sea_name(scale);
			float icon_scale = get_icon_scale();
			Vector2 no_offset = new Vector2(0, 0);
			Vector2 wind_offset = get_wind_offset();
			d3d_sprite_rects.rect wind = m_lib.icons.GetIcon(icons.icon_index.wind_arrow);

			float loop_width = m_lib.loop_image.ImageSize.X * scale;
			placer p = new placer(loop_width);			// 이름이 차지한 자리
			placer picon = new placer(loop_width);		// 아이콘이 차지한 자리
			m_icon_placer = picon;
			placer pcity = new placer(loop_width);
			m_city_icon_placer = pcity;
			m_hit_icons.Clear();
			m_hit_names.Clear();
			m_price_pos.Clear();

			hittest_list[] lists = new hittest_list[] { m_world.Cities, m_world.Shores, m_world.NoSeas };
			for (int kind = 0; kind < lists.Length; kind++) {
				foreach (GvoWorldInfo.Info i in lists[kind]) {
					d3d_sprite_rects.rect icon = get_draw_icon(i, kind, scale);
					if (icon == null) continue;
					RectangleF icon_box = move(get_icon_box(i, kind, scale), transform.ToVector2(i.position), scale);
					picon.Add(icon_box);
					m_hit_icons.Add(new hit_box(icon_box, i));
					if (kind == 0) pcity.Add(icon_box);
				}
			}
			if (is_draw_wind(scale)) {
				foreach (GvoWorldInfo.Info i in m_world.Seas) {
					if (i.SeaInfo == null) continue;
					RectangleF wind_box = move(get_wind_box(wind, icon_scale, wind_offset), get_wind_pos(i), scale);
					picon.Add(wind_box);
					m_hit_icons.Add(new hit_box(wind_box, i));
				}
			}

			// 도시. 수도, 조합 도시, 그 밖의 순서로 놓는다
			for (int pass = 0; pass < 3; pass++) {
				int index = -1;
				foreach (GvoWorldInfo.Info i in m_world.Cities) {
					index++;
					int rank = is_capital(i) ? 0 : (is_big_city(i) ? 1 : 2);
					if (rank != pass) continue;

					d3d_sprite_rects.rect name = (draw_city && is_name_on(i) && (!only_big || is_big_city(i))) ? i.NameRect : null;
					RectangleF icon = get_icon_box(i, 0, scale);
					Point hint = is_big_icon ? i.StringOffset1 : i.StringOffset2;
					m_place_info = i;
					int names_before = m_hit_names.Count;
					place(p, m_city_names, index, transform.ToVector2(i.position), name, icon, transform.ToVector2(hint), scale, dpi, pass == 0, true, false, pass <= 1);

					// 시세는 이름을 놓자마자 그 곁에 놓는다
					if ((LabelSize == null) || (get_draw_icon(i, 0, scale) == null)) continue;
					SizeF size = LabelSize(i, scale);
					if (size.Width <= 0) continue;
					// 기울인 이름은 범위가 여럿이라 기준으로 쓰지 않는다
					RectangleF name_box = (m_hit_names.Count == names_before + 1) ? m_hit_names[names_before].box : RectangleF.Empty;
					RectangleF found;
					if (place_label(p, picon, move(icon, transform.ToVector2(i.position), scale), name_box, size, 1, out found)) m_price_pos[i] = to_offset(found, i, scale);
				}
			}

			place_list(p, m_shore_names, m_world.Shores, 1, draw_shore, scale, dpi);
			place_list(p, m_land_names, m_world.NoSeas, 2, draw_land, scale, dpi);

			// 해역명은 풍향 아이콘 둘레에서 조금 떨어진 곳까지 빈 자리를 찾는다
			int sea = 0;
			foreach (GvoWorldInfo.Info i in m_world.Seas) {
				d3d_sprite_rects.rect name = draw_sea ? m_lib.nameTexture.getRect(i.Name) : null;
				RectangleF icon = (i.SeaInfo != null) ? move(get_wind_box(wind, icon_scale, wind_offset), new Vector2(-1, 1), scale)
													: get_box(null, 1, no_offset);
				m_place_info = i;
				place(p, m_sea_names, sea++, transform.ToVector2(i.position), name, icon, new Vector2(-wind_offset.X, -wind_offset.Y), scale, dpi, false, false, true);
			}
		}

		private void place_list(placer p, gv_sprite_batch batch, hittest_list list, int kind, bool is_draw, float scale, float dpi) {
			int index = 0;
			foreach (GvoWorldInfo.Info i in list) {
				RectangleF icon = get_box(get_draw_icon(i, kind, scale), get_icon_scale(), new Vector2(0, 0));
				m_place_info = i;
				place(p, batch, index++, transform.ToVector2(i.position), (is_draw && is_name_on(i)) ? i.NameRect : null, icon,
						transform.ToVector2(i.StringOffset2), scale, dpi, false, false, false, false, true);
			}
		}

		/*-------------------------------------------------------------------------
		 이름 하나의 자리를 정해 묶음에 넣는다
		 icon 은 이름이 붙을 아이콘의 범위, hint 는 데이터에 적힌 이름 위치(가까운 자리부터 살핀다)
		 force 면 빈 자리가 없어도 그린다
		 over_icon 이면 다른 이름과 겹치지 않는 자리가 아이콘 위에만 있을 때 아이콘을 덮는다
		 is_wide 면 아이콘에서 떨어진 자리도 살핀다
		 over_city 면 덮을 것이 다른 도시의 기호뿐일 때 그것도 덮는다
		---------------------------------------------------------------------------*/
		private void place(placer p, gv_sprite_batch batch, int index, Vector2 pos, d3d_sprite_rects.rect name,
							RectangleF icon, Vector2 hint, float scale, float dpi, bool force, bool over_icon, bool is_wide, bool over_city = false, bool is_side_first = false) {
			if (name == null) {
				batch.Set(index, pos, new Vector2(0, 0), null, 0);
				return;
			}

			float w = name.size.X * m_name_scale;
			float h = name.size.Y * m_name_scale;
			if (w > m_max_name_width) m_max_name_width = w;
			float gap = (float)Math.Max(1, Math.Round(dpi));
			// 이름은 제 아이콘에 바짝 붙인다. 떨어지면 도시가 몰린 곳에서 어느 아이콘의 이름인지 헷갈린다
			float gap_x = gap;
			// 기울일 때는 겹침 판정 때 더하는 간격(아래의 space)만큼 더 띄운다. 그러지 않으면 제 아이콘과 겹친 것으로 판정된다
			float gap_tilt = (float)Math.Round(2 * dpi) + 1;
			float cx = icon.Left + icon.Width / 2;
			float cy = icon.Top + icon.Height / 2;
			List<PointF> list = new List<PointF>();
			list.Add(new PointF(icon.Right + gap_x, cy - h / 2));		// 오른쪽
			list.Add(new PointF(icon.Left - gap_x - w, cy - h / 2));	// 왼쪽
			list.Add(new PointF(cx - w / 2, icon.Top - gap - h));		// 위
			list.Add(new PointF(cx - w / 2, icon.Bottom + gap));		// 아래
			list.Add(new PointF(icon.Right, icon.Top - gap - h));		// 오른쪽 위
			list.Add(new PointF(icon.Right, icon.Bottom + gap));		// 오른쪽 아래
			list.Add(new PointF(icon.Left - w, icon.Top - gap - h));	// 왼쪽 위
			list.Add(new PointF(icon.Left - w, icon.Bottom + gap));		// 왼쪽 아래
			if (is_wide) {
				for (int ky = -3; ky <= 3; ky++) {
					for (int kx = -2; kx <= 2; kx++) {
						list.Add(new PointF(cx - w / 2 + kx * w / 2, cy - h / 2 + ky * h));
					}
				}
			}
			PointF[] candidates = list.ToArray();

			// 데이터에 적힌 위치와 가까운 순서
			// 그 위치는 배율 1 의 글자 크기 기준이므로 대강의 방향으로만 쓴다
			float[] distance = new float[candidates.Length];
			Vector2 inland = is_wide ? new Vector2(0, 0) : get_inland(pos);
			bool has_inland = (inland.X != 0) || (inland.Y != 0);
			for (int i = 0; i < candidates.Length; i++) {
				float dx = candidates[i].X - hint.X * dpi;
				float dy = candidates[i].Y - hint.Y * dpi;
				distance[i] = dx * dx + dy * dy;
				// 도시 이름은 기호에 가장 가까운 자리부터 살핀다: 옆 → 위아래 → 대각선. 힌트는 같은 단계 안에서만 쓴다
				// (대각선 자리는 글자 모서리만 기호에 닿아 떨어져 보인다. 사용자 지적 2026-12-27)
				if (!is_wide) distance[i] += ((i < 2) ? 0 : (i < 4) ? 1 : 2) * 1e11f;
				// 이름은 내륙 쪽(해안선에 수직인 쪽)으로 둔다(사용자 결정 2026-12-27). 그 방향에서 60° 안의 자리가 먼저, 다음이 옆(100° 안), 바다 쪽이 마지막.
				// 같은 묶음 안에서는 종전 순서(옆 → 위아래 → 대각선)다
				if (!is_wide && (i < 8) && (inland.X != 0 || inland.Y != 0)) {
					float dot = CAND_DIRS[i * 2] * inland.X + CAND_DIRS[i * 2 + 1] * inland.Y;
					distance[i] += ((dot >= 0.5f) ? 0 : (dot >= -0.17f) ? 1 : 2) * 1e12f;
				}
				// 항구의 이름은 땅 쪽에 놓는다(사용자 요청 2026-12-27: 같은 해안의 이름이 같은 쪽에 놓이게)
				// 글자의 양쪽과 가운데 가운데 바다에 걸린 곳의 수만큼 뒤로 미룬다. 단계(옆 → 위아래 → 대각선)가 먼저다:
				// 땅 쪽을 앞세우면 대각선 자리가 옆 자리보다 먼저 잡혀 이름이 옆 도시의 기호 곁에 놓였다(사그레스가 리스본 옆에)
				if (!is_wide && !is_side_first) {
					float bx = (float)Math.Floor(pos.X * scale) + candidates[i].X, by = (float)Math.Floor(pos.Y * scale) + candidates[i].Y + h / 2;
					for (int k = 0; k < 3; k++) {
						if (!is_land((bx + w * (0.1f + 0.4f * k)) / scale, by / scale)) distance[i] += 1e10f;
					}
				}
			}
			// 점으로 그리는 장소(상륙지·교외·2차 필드)는 힌트를 쓰지 않고 옆 → 위아래 → 대각선 순서로 살핀다
			// (점이 줄지어 있는 곳에서 대각선에 놓인 이름은 어느 점의 것인지 알 수 없다. 사용자 지적 2026-12-27)
			if (!is_side_first || has_inland) Array.Sort(distance, candidates);

			float x = (float)Math.Floor(pos.X * scale);
			float y = (float)Math.Floor(pos.Y * scale);
			// 옆 이름과 붙어 한 단어로 읽히지 않게 좌우로 간격을 둔다. 위아래는 테두리끼리 닿아도 된다
			float space = (float)Math.Round(2 * dpi);
			int found = -1;
			int found_over_icon = -1;
			int found_over_city = -1;
			int found_near = -1;		// 빈 자리지만 다른 도시의 기호가 가까운 곳
			// 해역 이름은 제 해역 안에 놓는다(옆 해역이나 경계선 위에 놓이면 어느 해역의 이름인지 알 수 없다. 사용자 지적 2026-12-27)
			// 글자의 양쪽과 가운데가 모두 제 해역 안인 자리 → 가운데만 안인 자리 → 아무 자리 순서로 찾는다
			bool is_sea = is_wide && (m_place_info != null) && (m_place_info.InfoType == GvoWorldInfo.InfoType.Sea) && (m_world.SeaRegionOf != null);
			// 가운데도 제 해역 밖인 자리밖에 없으면 그리지 않는다
			for (int strict = is_sea ? 2 : 0; (strict >= (is_sea ? 1 : 0)) && (found < 0); strict--)
			for (int i = 0; i < candidates.Length; i++) {
				RectangleF r = new RectangleF(x + candidates[i].X - space, y + candidates[i].Y + 1, w + space * 2, h - 2);
				if (strict > 0) {
					bool is_in = true;
					for (int k = (strict == 2) ? 0 : 1; k <= ((strict == 2) ? 2 : 1); k++) {
						// Info.position 은 게임 좌표의 1/4 이다
						float mx = (x + candidates[i].X + w * (0.1f + 0.4f * k)) / scale * 4;
						float my = (y + candidates[i].Y + h / 2) / scale * 4;
						int gx = (((int)mx % def.GAME_WIDTH) + def.GAME_WIDTH) % def.GAME_WIDTH;
						if (m_world.SeaRegionOf(new Point(gx, (int)my)) != m_place_info.Name) { is_in = false; break; }
					}
					if (!is_in) continue;
				}
				if (!p.IsFree(r)) continue;
				// 아이콘과는 위아래로도 간격을 둔다. 닿기만 해도 그 아이콘의 이름처럼 보인다
				RectangleF ri = new RectangleF(x + candidates[i].X - (gap - 1), r.Y - gap, w + (gap - 1) * 2, r.Height + gap * 2);
				if (m_icon_placer.IsFree(ri)) {
					// 도시 이름은 다른 도시의 기호가 가까이에 없는 자리를 먼저 고른다(제 기호 하나는 늘 가까이에 있다)
					// 두 기호 사이에 낀 이름은 어느 쪽 것인지 알 수 없다
					RectangleF near = new RectangleF(ri.X - h * 0.5f, ri.Y - h * 0.5f, ri.Width + h, ri.Height + h);
					if (!over_icon || (m_city_icon_placer.Count(near) <= 1)) {
						// 다른 기호가 가까워도 옆·위아래(가운데 맞춤) 자리가 있으면 대각선 자리보다 그쪽을 쓴다
						// (사용자 요청 2026-12-27: 이름은 기호를 가운데에 두고 바짝 붙인다)
						found = ((found_near >= 0) && (get_tier(list, candidates[found_near], is_wide) < get_tier(list, candidates[i], is_wide))) ? found_near : i;
						break;
					}
					if (found_near < 0) found_near = i;
					continue;
				}
				// 덮는다면 상륙지의 점을 먼저, 그런 자리도 없으면 다른 도시의 기호를 덮는다
				if (m_city_icon_placer.IsFree(r)) {
					if (found_over_icon < 0) found_over_icon = i;
				} else if (found_over_city < 0) found_over_city = i;
			}
			// 바로 놓을 자리가 없으면 기울여 본다. 도시가 몰린 곳에서 이름이 빠지지 않게 한다
			// 본거지는 아이콘을 덮더라도 바로 놓는다
			// 도시만 기울인다. 상륙지까지 기울이면 지도가 어지럽다
			// 기울이는 것은 아이콘 바로 옆에 놓을 수 있을 때만 한다. 떨어뜨려 놓으면 어느 도시의 이름인지 알기 어렵다
			// 바로 옆에 자리가 없으면 멀리 보내기보다 다른 아이콘을 덮는다
			if (found < 0) found = found_near;
			// 다른 도시의 기호까지 덮는 것은 조합 도시 이상만. 작은 도시는 그럴 바에는 이름을 숨긴다
			if ((found_over_icon < 0) && over_city) found_over_icon = found_over_city;
			if ((found < 0) && over_icon && !(force && (found_over_icon >= 0)) && place_tilted(p, batch, index, pos, name, icon, x, y, w, h, gap_tilt, space, 0, get_tilt_angles(inland, TILT_ANGLES), (inland.X < 0) ? 1 : 0)) return;
			// 점으로 그리는 장소도 바로 놓을 자리가 없으면 기울여 본다(사용자 요청 2026-12-27: 가로로만 쓰려 하지 말 것)
			if ((found < 0) && is_side_first && place_tilted(p, batch, index, pos, name, icon, x, y, w, h, gap_tilt, space, 0, get_tilt_angles(inland, DOT_TILT_ANGLES), (inland.X < 0) ? 1 : 0)) return;
			if ((found < 0) && (over_icon || force)) found = found_over_icon;
			if ((found < 0) && force) found = 0;		// 빈 자리가 없어도 첫 자리에 그린다
			if (found < 0) {
				batch.Set(index, pos, new Vector2(0, 0), null, 0);
				return;
			}

			float ox = (float)Math.Round(candidates[found].X);
			float oy = (float)Math.Round(candidates[found].Y);
			p.Add(new RectangleF(x + ox, y + oy + 1, w, h - 2));
			m_hit_names.Add(new hit_box(new RectangleF(x + ox, y + oy, w, h), m_place_info));
			batch.Set(index, pos, new Vector2(ox, oy), name, 0);
		}

		/*-------------------------------------------------------------------------
		 지도 픽셀(Info.position 과 같은 단위. 게임 좌표의 1/4)이 땅인가. 표가 없으면 늘 true
		---------------------------------------------------------------------------*/
		private byte[] m_land;
		private int m_land_w, m_land_h;
		private bool m_is_land_loaded;
		// 자리 후보(오른쪽, 왼쪽, 위, 아래, 대각선 넷)가 기호에서 향하는 방향
		static private readonly float[] CAND_DIRS = new float[] { 1, 0, -1, 0, 0, -1, 0, 1, 0.707f, -0.707f, 0.707f, 0.707f, -0.707f, -0.707f, -0.707f, 0.707f };
		private Dictionary<long, Vector2> m_inland = new Dictionary<long, Vector2>();

		/*-------------------------------------------------------------------------
		 그 자리에서 내륙 쪽을 가리키는 단위 벡터(해안선에 수직인 방향의 어림)
		 둘레의 땅은 +, 바다는 - 로 더한다. 온통 땅이거나 바다여서 방향이 없으면 (0, 0)
		 pos 는 Info.position(게임 좌표의 1/4)
		---------------------------------------------------------------------------*/
		private Vector2 get_inland(Vector2 pos) {
			long key = ((long)pos.X << 20) ^ (long)pos.Y;
			Vector2 res;
			if (m_inland.TryGetValue(key, out res)) return res;
			float sx = 0, sy = 0;
			int count = 0;
			for (int r = 3; r <= 12; r += 3) {
				for (int a = 0; a < 24; a++) {
					float cs = (float)Math.Cos(a * Math.PI / 12), sn = (float)Math.Sin(a * Math.PI / 12);
					float sign = is_land(pos.X + cs * r, pos.Y + sn * r) ? 1 : -1;
					sx += cs * sign;
					sy += sn * sign;
					count++;
				}
			}
			float len = (float)Math.Sqrt(sx * sx + sy * sy);
			res = ((m_land == null) || (len < count * 0.08f)) ? new Vector2(0, 0) : new Vector2(sx / len, sy / len);
			m_inland[key] = res;
			return res;
		}
		// 기울일 각도: 내륙 방향(글자가 왼쪽에서 오른쪽으로 읽히게 ±65° 안으로)을 먼저, 그다음 종전 각도
		static private float[] get_tilt_angles(Vector2 inland, float[] angles) {
			if ((inland.X == 0) && (inland.Y == 0)) return angles;
			float deg = (float)(Math.Atan2(inland.Y, inland.X) * 180 / Math.PI);
			if (deg > 90) deg -= 180;
			if (deg < -90) deg += 180;
			deg = Math.Max(-65, Math.Min(65, deg));
			if (Math.Abs(deg) < 12) return angles;
			List<float> list = new List<float>();
			list.Add((float)Math.Round(deg / 5) * 5);
			list.AddRange(angles);
			return list.ToArray();
		}

		private bool is_land(float mx, float my) {
			if (!m_is_land_loaded) {
				m_is_land_loaded = true;
				try {
					byte[] d = System.IO.File.ReadAllBytes(def.MAP_LAND_FULLFNAME);
					if ((d.Length > 12) && (d[0] == 'G') && (d[1] == 'V') && (d[2] == 'L') && (d[3] == 'M')) {
						int lw = BitConverter.ToInt32(d, 4), lh = BitConverter.ToInt32(d, 8);
						if ((lw > 0) && (lh > 0) && (d.Length >= 12 + (lw * lh + 7) / 8)) {
							m_land = d;
							m_land_w = lw;
							m_land_h = lh;
						}
					}
				} catch {
				}
			}
			if (m_land == null) return true;
			int x = (int)Math.Floor(mx * 4 * m_land_w / def.GAME_WIDTH) % m_land_w;
			int y = (int)Math.Floor(my * 4 * m_land_h / def.GAME_HEIGHT);
			if (x < 0) x += m_land_w;
			if ((y < 0) || (y >= m_land_h)) return true;
			int n = y * m_land_w + x;
			return (m_land[12 + (n >> 3)] & (1 << (n & 7))) != 0;
		}

		// 자리의 단계: 0 옆, 1 위아래, 2 대각선·그 밖
		static private int get_tier(List<PointF> list, PointF c, bool is_wide) {
			if (is_wide) return 0;
			int i = list.IndexOf(c);
			return (i < 2) ? 0 : (i < 4) ? 1 : 2;
		}

		/*-------------------------------------------------------------------------
		 이름을 기울여 놓는다. 놓았으면 true
		 아이콘의 오른쪽이나 왼쪽에서 비스듬히 뻗게 한다
		 겹침은 기운 글자를 따라 늘어놓은 작은 사각형들로 판정한다
		---------------------------------------------------------------------------*/
		// 25° 만 쓴다. 더 가파른 각도(45°, 65°)는 글자의 첫 칸이 제 기호와 겹친 것으로 판정돼 한 번도 쓰인 적이 없고,
		// 지금의 배치는 그 상태에서 눈으로 맞춘 것이라 그대로 둔다(사용자 결정 2026-12). 가파른 이름은 읽기도 어렵다
		static private readonly float[] TILT_ANGLES = new float[] { -25, 25 };
		// 점으로 그리는 장소(상륙지·교외·2차 필드)는 더 가파르게도 놓는다
		static private readonly float[] DOT_TILT_ANGLES = new float[] { -25, 25, -45, 45, -65, 65 };
		private bool place_tilted(placer p, gv_sprite_batch batch, int index, Vector2 pos, d3d_sprite_rects.rect name,
									RectangleF icon, float x, float y, float w, float h, float gap_x, float space, int far, float[] angles = null, int first_side = 0) {
			float cy = icon.Top + icon.Height / 2;
			int count = (int)Math.Max(1, Math.Ceiling(w / h));
			float seg = w / count;

			// 완만한 각도부터 쓴다(가파를수록 읽기 어렵다)
			// far 는 아이콘에서 글자 높이의 몇 배만큼 떨어뜨릴지
			foreach (float degree in (angles ?? TILT_ANGLES)) {
				float rad = Useful.ToRadian(degree);
				float cs = (float)Math.Cos(rad);
				float sn = (float)Math.Sin(rad);
				for (int n = 0; n < 2; n++) {
					int side = (n == 0) ? first_side : 1 - first_side;
					// 글자의 왼쪽 가운데(오른쪽에 놓을 때)나 오른쪽 가운데(왼쪽에 놓을 때)를 아이콘 옆에 맞춘다
					// 떨어뜨릴 때는 글자가 뻗는 방향으로 민다
					float lx = (side == 0) ? 0 : w;
					float dir = (side == 0) ? 1 : -1;
					float ax = ((side == 0) ? icon.Right + gap_x : icon.Left - gap_x) + dir * far * h * cs;
					float ay = cy + dir * far * h * sn;
					float px = ax - (lx * cs - (h / 2) * sn);
					float py = ay - (lx * sn + (h / 2) * cs);

					RectangleF[] boxes = new RectangleF[count];
					bool is_free = true;
					for (int k = 0; k < count; k++) {
						float mx = (k + 0.5f) * seg;
						float bx = x + px + (mx * cs - (h / 2) * sn);
						float by = y + py + (mx * sn + (h / 2) * cs);
						boxes[k] = new RectangleF(bx - seg / 2 - space, by - h / 2 + 1, seg + space * 2, h - 2);
						if (!p.IsFree(boxes[k]) || !m_icon_placer.IsFree(boxes[k])) {
							is_free = false;
							break;
						}
						// 제 기호에서 뻗어 나가 다른 도시의 기호 곁을 지나면 그 도시의 이름처럼 보인다
						if (k > 0) {
							RectangleF near = new RectangleF(boxes[k].X - h * 0.4f, boxes[k].Y - h * 0.4f, boxes[k].Width + h * 0.8f, boxes[k].Height + h * 0.8f);
							if (!m_city_icon_placer.IsFree(near)) {
								is_free = false;
								break;
							}
						}
					}
					if (!is_free) continue;

					foreach (RectangleF b in boxes) {
						p.Add(b);
						m_hit_names.Add(new hit_box(new RectangleF(b.X + space, b.Y - 1, b.Width - space * 2, b.Height + 2), m_place_info));
					}
					// 기울면 가로로 차지하는 폭은 줄지만, 이음매 여유는 넉넉한 쪽으로 둔다
					batch.Set(index, pos, new Vector2((float)Math.Round(px), (float)Math.Round(py)), name, rad);
					return true;
				}
			}
			return false;
		}

		/*-------------------------------------------------------------------------
		 DPI 스케일링 배율 취득
		---------------------------------------------------------------------------*/
		private float GetDpiScaleRatio() {
			if (this.m_lib.setting.enable_dpi_scaling) {
				return Useful.GetDpiRatio();
			} else {
				return 1f;
			}
		}
	}
}
