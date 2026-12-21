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
		// 이보다 축소하면 조합 도시만 그린다
		private const float SCALE_ONLY_BIG_CITY = 0.8f;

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
		private MapIcon m_placed_icon;
		private placer m_icon_placer;			// 자리를 정하는 동안 쓰는, 아이콘이 차지한 자리

		// 이름을 그리는 배율
		// 이름 텍스쳐는 화면에 나올 크기로 만들므로 보통 1 이다
		// 지도를 확대, 축소하는 동안에만 만들어 둔 것을 늘여 그린다(늘이면 흐려진다)
		private float m_name_scale = 1;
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
			return (scale < SCALE_ONLY_BIG_CITY) || (m_lib.setting.map_draw_names == MapDrawNames.OnlyBigCity);
		}
		private bool is_draw_sea_name(float scale) {
			if (m_lib.setting.map_draw_names == MapDrawNames.Hide) return false;
			if (scale <= SCALE_ONLY_BIG_CITY || m_lib.setting.map_draw_names == MapDrawNames.OnlyBigCity) return false;
			return true;
		}

		/*-------------------------------------------------------------------------
		 조합(2)이나 주점아가씨(1)가 존재할 경우, 카리브 영지가 아닌 경우
		---------------------------------------------------------------------------*/
		static private bool is_big_city(GvoWorldInfo.Info i) {
			return ((i.Sakaba & 2) == 2 || (i.Sakaba & 1) == 1) && (i.AllianceType != GvoWorldInfo.AllianceType.Territory
				|| (i.CulturalSphere != GvoWorldInfo.CulturalSphere.Caribbean && i.CulturalSphere != GvoWorldInfo.CulturalSphere.EastLatinAmerica));
		}
		static private bool is_capital(GvoWorldInfo.Info i) {
			return (i.CityType == GvoWorldInfo.CityType.Capital) || (i.CityType == GvoWorldInfo.CityType.CapitalIslam);
		}

		/*-------------------------------------------------------------------------
		 도시명그리기
		 도시 아이콘 포함
		---------------------------------------------------------------------------*/
		public void DrawCityName() {
			update();

			m_lib.device.SetDepthTest(false);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_cityicon_proc), 64);
			if (m_lib.setting.map_draw_names != MapDrawNames.Hide) {
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_landname_proc), get_name_margin());
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_cityname_proc), get_name_margin());
			}
			m_lib.device.SetDepthTest(true);
		}

		/*-------------------------------------------------------------------------
		 해역명그리기
		 풍향 포함
		---------------------------------------------------------------------------*/
		public void DrawSeaName() {
			update();

			if (!is_draw_sea_name(m_lib.loop_image.ImageScale)) return;

			m_lib.device.SetDepthTest(false);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_seaicon_proc), 64);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_seaname_proc), get_name_margin());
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
		private void draw_icons(gv_sprite_batch batch, Vector2 offset, LoopXImage image, int count = -1) {
			float scale = get_icon_scale();
			m_lib.device.sprites.DrawBatch(m_lib.icons.texture, batch, offset, image.ImageScale, new Vector2(scale, scale), count);
		}
		private void draw_names(gv_texture tex, gv_sprite_batch batch, Vector2 offset, LoopXImage image) {
			m_lib.device.sprites.DrawBatch(tex, batch, offset, image.ImageScale, new Vector2(m_name_scale, m_name_scale));
		}
		private float get_icon_scale() {
			return 1.01f * GetDpiScaleRatio();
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

			if (image.ImageScale < SCALE_ONLY_BIG_CITY || m_lib.setting.map_icon == MapIcon.OnlyBigCity) {
				draw_icons(m_icons3, offset, image);
			} else if (m_lib.setting.map_icon == MapIcon.Big) {
				draw_icons(m_icons1, offset, image);
			} else if (m_lib.setting.map_icon == MapIcon.Small) {
				draw_icons(m_icons2, offset, image);
			} else {
				// 도시와 1차 상륙지까지
				draw_icons(m_icons2, offset, image, m_world.Cities.Count + m_world.Shores.Count);
			}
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
		private int get_name_size(float map_scale) {
			GlobalSettings s = m_lib.setting;
			double follow = Math.Max(0, Math.Min(100, s.map_name_zoom)) / 100.0;
			double size = s.map_name_size * GetDpiScaleRatio() * Math.Pow(map_scale, follow);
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
			bool is_rebuild = m_lib.nameTexture.Build(m_world, s.map_name_font, s.map_name_bold, Math.Min(size, nameTexture.BUILD_MAX_SIZE));
			float name_scale = (float)size / m_lib.nameTexture.size;

			if (!m_is_create) {
				m_is_create = true;
				create_batches();
			}

			if (is_rebuild || !m_is_placed || (m_name_scale != name_scale)
				|| (m_placed_scale != scale) || (m_placed_dpi != dpi)
				|| (m_placed_names != s.map_draw_names) || (m_placed_icon != s.map_icon)) {
				m_is_placed = true;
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
					m_icons3.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), i.SmallIconRect, 0);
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
			m_icons1.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), i.IconRect, 0);
			m_icons2.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), i.SmallIconRect, 0);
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
			if (scale < SCALE_ONLY_BIG_CITY || icon == MapIcon.OnlyBigCity) {
				return ((kind == 0) && is_big_city(i)) ? i.SmallIconRect : null;
			}
			if (icon == MapIcon.Big) return i.IconRect;
			if (icon == MapIcon.Small) return i.SmallIconRect;
			return (kind <= 1) ? i.SmallIconRect : null;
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
		 이름의 자리를 정한다
		 아이콘을 먼저 놓고, 중요한 이름부터 아이콘 둘레의 빈 자리에 놓는다
		 놓을 자리가 없는 이름은 그리지 않는다(확대하면 자리가 생긴다)
		---------------------------------------------------------------------------*/
		private void place_names(float scale, float dpi) {
			MapDrawNames names = m_lib.setting.map_draw_names;
			bool is_big_icon = (m_lib.setting.map_icon == MapIcon.Big) && (scale >= SCALE_ONLY_BIG_CITY);
			bool only_big = is_only_big_city(scale);
			bool draw_city = names != MapDrawNames.Hide;
			bool draw_shore = draw_city && !only_big && (names != MapDrawNames.OnlyCity);
			bool draw_land = draw_shore && (names != MapDrawNames.CityAndShore);
			bool draw_sea = is_draw_sea_name(scale);
			float icon_scale = get_icon_scale();
			Vector2 no_offset = new Vector2(0, 0);
			Vector2 wind_offset = get_wind_offset();
			d3d_sprite_rects.rect wind = m_lib.icons.GetIcon(icons.icon_index.wind_arrow);

			float loop_width = m_lib.loop_image.ImageSize.X * scale;
			placer p = new placer(loop_width);			// 이름이 차지한 자리
			placer picon = new placer(loop_width);		// 아이콘이 차지한 자리
			m_icon_placer = picon;

			hittest_list[] lists = new hittest_list[] { m_world.Cities, m_world.Shores, m_world.NoSeas };
			for (int kind = 0; kind < lists.Length; kind++) {
				foreach (GvoWorldInfo.Info i in lists[kind]) {
					d3d_sprite_rects.rect icon = get_draw_icon(i, kind, scale);
					if (icon == null) continue;
					picon.Add(move(get_box(icon, icon_scale, no_offset), transform.ToVector2(i.position), scale));
				}
			}
			if (draw_sea) {
				foreach (GvoWorldInfo.Info i in m_world.Seas) {
					if (i.SeaInfo == null) continue;
					picon.Add(move(get_wind_box(wind, icon_scale, wind_offset), get_wind_pos(i), scale));
				}
			}

			// 도시. 수도, 조합 도시, 그 밖의 순서로 놓는다
			for (int pass = 0; pass < 3; pass++) {
				int index = -1;
				foreach (GvoWorldInfo.Info i in m_world.Cities) {
					index++;
					int rank = is_capital(i) ? 0 : (is_big_city(i) ? 1 : 2);
					if (rank != pass) continue;

					d3d_sprite_rects.rect name = (draw_city && (!only_big || is_big_city(i))) ? i.NameRect : null;
					RectangleF icon = get_box(get_draw_icon(i, 0, scale), icon_scale, no_offset);
					Point hint = is_big_icon ? i.StringOffset1 : i.StringOffset2;
					place(p, m_city_names, index, transform.ToVector2(i.position), name, icon, transform.ToVector2(hint), scale, dpi, pass == 0, true, false);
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
				place(p, m_sea_names, sea++, transform.ToVector2(i.position), name, icon, new Vector2(-wind_offset.X, -wind_offset.Y), scale, dpi, false, false, true);
			}
		}

		private void place_list(placer p, gv_sprite_batch batch, hittest_list list, int kind, bool is_draw, float scale, float dpi) {
			int index = 0;
			foreach (GvoWorldInfo.Info i in list) {
				RectangleF icon = get_box(get_draw_icon(i, kind, scale), get_icon_scale(), new Vector2(0, 0));
				place(p, batch, index++, transform.ToVector2(i.position), is_draw ? i.NameRect : null, icon,
						transform.ToVector2(i.StringOffset2), scale, dpi, false, false, false);
			}
		}

		/*-------------------------------------------------------------------------
		 이름 하나의 자리를 정해 묶음에 넣는다
		 icon 은 이름이 붙을 아이콘의 범위, hint 는 데이터에 적힌 이름 위치(가까운 자리부터 살핀다)
		 force 면 빈 자리가 없어도 그린다
		 over_icon 이면 다른 이름과 겹치지 않는 자리가 아이콘 위에만 있을 때 아이콘을 덮는다
		 is_wide 면 아이콘에서 떨어진 자리도 살핀다
		---------------------------------------------------------------------------*/
		private void place(placer p, gv_sprite_batch batch, int index, Vector2 pos, d3d_sprite_rects.rect name,
							RectangleF icon, Vector2 hint, float scale, float dpi, bool force, bool over_icon, bool is_wide) {
			if (name == null) {
				batch.Set(index, pos, new Vector2(0, 0), null, 0);
				return;
			}

			float w = name.size.X * m_name_scale;
			float h = name.size.Y * m_name_scale;
			if (w > m_max_name_width) m_max_name_width = w;
			float gap = (float)Math.Max(1, Math.Round(dpi));
			// 좌우는 겹침 판정 때 더하는 간격(아래의 space)만큼 더 띄운다. 그러지 않으면 제 아이콘과 겹친 것으로 판정된다
			float gap_x = (float)Math.Round(2 * dpi) + 1;
			float cx = icon.Left + icon.Width / 2;
			float cy = icon.Top + icon.Height / 2;
			List<PointF> list = new List<PointF>();
			list.Add(new PointF(icon.Right + gap_x, cy - h / 2));		// 오른쪽
			list.Add(new PointF(icon.Left - gap_x - w, cy - h / 2));	// 왼쪽
			list.Add(new PointF(cx - w / 2, icon.Top - gap - h));		// 위
			list.Add(new PointF(cx - w / 2, icon.Bottom + gap));		// 아래
			list.Add(new PointF(icon.Right, icon.Top - h));				// 오른쪽 위
			list.Add(new PointF(icon.Right, icon.Bottom));				// 오른쪽 아래
			list.Add(new PointF(icon.Left - w, icon.Top - h));			// 왼쪽 위
			list.Add(new PointF(icon.Left - w, icon.Bottom));			// 왼쪽 아래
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
			for (int i = 0; i < candidates.Length; i++) {
				float dx = candidates[i].X - hint.X * dpi;
				float dy = candidates[i].Y - hint.Y * dpi;
				distance[i] = dx * dx + dy * dy;
			}
			Array.Sort(distance, candidates);

			float x = (float)Math.Floor(pos.X * scale);
			float y = (float)Math.Floor(pos.Y * scale);
			// 옆 이름과 붙어 한 단어로 읽히지 않게 좌우로 간격을 둔다. 위아래는 테두리끼리 닿아도 된다
			float space = (float)Math.Round(2 * dpi);
			int found = -1;
			int found_over_icon = -1;
			for (int i = 0; i < candidates.Length; i++) {
				RectangleF r = new RectangleF(x + candidates[i].X - space, y + candidates[i].Y + 1, w + space * 2, h - 2);
				if (!p.IsFree(r)) continue;
				if (m_icon_placer.IsFree(r)) {
					found = i;
					break;
				}
				if (found_over_icon < 0) found_over_icon = i;
			}
			if ((found < 0) && (over_icon || force)) found = found_over_icon;
			if ((found < 0) && force) found = 0;		// 빈 자리가 없어도 첫 자리에 그린다
			if (found < 0) {
				batch.Set(index, pos, new Vector2(0, 0), null, 0);
				return;
			}

			float ox = (float)Math.Round(candidates[found].X);
			float oy = (float)Math.Round(candidates[found].Y);
			p.Add(new RectangleF(x + ox, y + oy + 1, w, h - 2));
			batch.Set(index, pos, new Vector2(ox, oy), name, 0);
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
