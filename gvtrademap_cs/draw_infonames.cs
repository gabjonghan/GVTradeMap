/*-------------------------------------------------------------------------

 도시나 해역, 상륙 지점의 이름 그리기
 위치가 변하지 않으므로 스프라이트 묶음을 한 번 만들어 두고 반복해서 그린다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Drawing;

using directx;
using gvo_base;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	class draw_infonames : IDisposable {
		// 이보다 축소하면 조합 도시만 그린다
		private const float SCALE_ONLY_BIG_CITY = 0.8f;

		private gvt_lib m_lib;
		private GvoWorldInfo m_world;

		private bool m_is_create;			// 묶음을 만들면 true

		private gv_sprite_batch m_icons1;		// 대 아이콘용. 도시, 1차 상륙지, 2차 상륙지 순서
		private gv_sprite_batch m_icons2;		// 소 아이콘용. 순서는 위와 같다
		private gv_sprite_batch m_icons3;		// 조합도시 아이콘용

		private gv_sprite_batch m_city_names1;	// 도시명(대 아이콘일 때)
		private gv_sprite_batch m_city_names2;	// 도시명(소 아이콘일 때)
		private gv_sprite_batch m_city_names3;	// 조합도시명

		private gv_sprite_batch m_shore_names;	// 1차 상륙지, 개인농장
		private gv_sprite_batch m_land_names;	// 2차 상륙지, 내륙도시, 교외명 등 기타

		private gv_sprite_batch m_sea_icons1;	// 여름용 풍향아이콘
		private gv_sprite_batch m_sea_icons2;	// 겨울용 풍향아이콘
		private gv_sprite_batch m_sea_names;	// 해역명

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public draw_infonames(gvt_lib lib, GvoWorldInfo world) {
			m_lib = lib;
			m_world = world;
			m_is_create = false;
		}

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public void Dispose() {
			gv_sprite_batch[] list = new gv_sprite_batch[] {
				m_icons1, m_icons2, m_icons3, m_city_names1, m_city_names2, m_city_names3,
				m_shore_names, m_land_names, m_sea_icons1, m_sea_icons2, m_sea_names,
			};
			foreach (gv_sprite_batch b in list) {
				if (b != null) b.Dispose();
			}
			m_is_create = false;
		}

		/*-------------------------------------------------------------------------
		 축소했거나 조합 도시만 그리는 설정인지 얻는다
		---------------------------------------------------------------------------*/
		private bool is_only_big_city(float scale) {
			return (scale < SCALE_ONLY_BIG_CITY) || (m_lib.setting.map_draw_names == MapDrawNames.OnlyBigCity);
		}

		/*-------------------------------------------------------------------------
		 도시명그리기
		 도시 아이콘 포함
		---------------------------------------------------------------------------*/
		public void DrawCityName() {
			create_batches();

			m_lib.device.SetDepthTest(false);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_cityicon_proc), 64);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_landname_proc), 64);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_cityname_proc), 64);
			m_lib.device.SetDepthTest(true);
		}

		/*-------------------------------------------------------------------------
		 해역명그리기
		 풍향 포함
		---------------------------------------------------------------------------*/
		public void DrawSeaName() {
			create_batches();

			if (m_lib.setting.map_draw_names == MapDrawNames.Hide) return;
			if (m_lib.loop_image.ImageScale <= SCALE_ONLY_BIG_CITY || m_lib.setting.map_draw_names == MapDrawNames.OnlyBigCity) return;

			m_lib.device.SetDepthTest(false);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_seaicon_proc), 64);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_seaname_proc), 64);
			m_lib.device.SetDepthTest(true);
		}

		/*-------------------------------------------------------------------------
		 묶음 하나를 그린다
		 count 가 0 보다 작으면 전부 그린다
		---------------------------------------------------------------------------*/
		private void draw_batch(gv_texture tex, gv_sprite_batch batch, Vector2 offset, LoopXImage image, int count = -1) {
			float scale = 1.01f * GetDpiScaleRatio();
			m_lib.device.sprites.DrawBatch(tex, batch, offset, image.ImageScale, new Vector2(scale, scale), count);
		}

		/*-------------------------------------------------------------------------
		 상륙지그리기
		---------------------------------------------------------------------------*/
		private void draw_landname_proc(Vector2 offset, LoopXImage image) {
			if (m_lib.setting.map_draw_names == MapDrawNames.Hide || m_lib.setting.map_draw_names == MapDrawNames.OnlyCity) return;
			if (is_only_big_city(image.ImageScale)) return;

			// 1차 상륙지
			draw_batch(m_lib.nameTexture.elseTexture, m_shore_names, offset, image);
			if (m_lib.setting.map_draw_names == MapDrawNames.CityAndShore) return;

			// 2차 상륙지
			draw_batch(m_lib.nameTexture.elseTexture, m_land_names, offset, image);
		}

		/*-------------------------------------------------------------------------
		 도시명그리기
		---------------------------------------------------------------------------*/
		private void draw_cityname_proc(Vector2 offset, LoopXImage image) {
			if (m_lib.setting.map_draw_names == MapDrawNames.Hide) return;

			gv_sprite_batch batch;
			if (is_only_big_city(image.ImageScale)) batch = m_city_names3;
			else if (m_lib.setting.map_icon == MapIcon.Big) batch = m_city_names1;
			else batch = m_city_names2;
			draw_batch(m_lib.nameTexture.cityTexture, batch, offset, image);
		}

		/*-------------------------------------------------------------------------
		 아이콘그리기
		 상륙 지점도 포함
		---------------------------------------------------------------------------*/
		private void draw_cityicon_proc(Vector2 offset, LoopXImage image) {
			if (m_lib.setting.map_icon == MapIcon.Hide) return;

			if (image.ImageScale < SCALE_ONLY_BIG_CITY || m_lib.setting.map_icon == MapIcon.OnlyBigCity) {
				draw_batch(m_lib.icons.texture, m_icons3, offset, image);
			} else if (m_lib.setting.map_icon == MapIcon.Big) {
				draw_batch(m_lib.icons.texture, m_icons1, offset, image);
			} else if (m_lib.setting.map_icon == MapIcon.Small) {
				draw_batch(m_lib.icons.texture, m_icons2, offset, image);
			} else {
				// 도시와 1차 상륙지까지
				draw_batch(m_lib.icons.texture, m_icons2, offset, image, m_world.Cities.Count + m_world.Shores.Count);
			}
		}

		/*-------------------------------------------------------------------------
		 해역명과 풍향
		---------------------------------------------------------------------------*/
		private void draw_seaname_proc(Vector2 offset, LoopXImage image) {
			draw_batch(m_lib.nameTexture.elseTexture, m_sea_names, offset, image);
		}
		private void draw_seaicon_proc(Vector2 offset, LoopXImage image) {
			bool is_summer = (m_world.Season.now_season == gvo_season.season.summer);
			draw_batch(m_lib.icons.texture, is_summer ? m_sea_icons1 : m_sea_icons2, offset, image);
		}

		/*-------------------------------------------------------------------------
		 묶음을 만든다
		 만들어져 있으면 이름 텍스쳐만 확인한다
		---------------------------------------------------------------------------*/
		private void create_batches() {
			m_lib.nameTexture.init(m_world);

			if (m_is_create) return;
			m_is_create = true;

			create_city_batches();
			create_sea_batches();
		}

		/*-------------------------------------------------------------------------
		 도시명과 상륙 지점명
		---------------------------------------------------------------------------*/
		private void create_city_batches() {
			int icon_count = m_world.Cities.Count + m_world.Shores.Count + m_world.NoSeas.Count;
			m_icons1 = m_lib.device.CreateSpriteBatch(icon_count);
			m_icons2 = m_lib.device.CreateSpriteBatch(icon_count);
			m_icons3 = m_lib.device.CreateSpriteBatch(m_world.Cities.Count);
			m_city_names1 = m_lib.device.CreateSpriteBatch(m_world.Cities.Count);
			m_city_names2 = m_lib.device.CreateSpriteBatch(m_world.Cities.Count);
			m_city_names3 = m_lib.device.CreateSpriteBatch(m_world.Cities.Count);
			m_shore_names = m_lib.device.CreateSpriteBatch(m_world.Shores.Count);
			m_land_names = m_lib.device.CreateSpriteBatch(m_world.NoSeas.Count);

			int icon = 0;
			int index = 0;
			foreach (GvoWorldInfo.Info i in m_world.Cities) {
				set_icons(icon++, i);
				set_name(m_city_names1, index, i, i.StringOffset1);
				set_name(m_city_names2, index, i, i.StringOffset2);

				// 조합(2)이나 주점아가씨(1)가 존재할 경우, 카리브 영지가 아닌 경우
				if (((i.Sakaba & 2) == 2 || (i.Sakaba & 1) == 1) && (i.AllianceType != GvoWorldInfo.AllianceType.Territory 
					|| (i.CulturalSphere != GvoWorldInfo.CulturalSphere.Caribbean && i.CulturalSphere != GvoWorldInfo.CulturalSphere.EastLatinAmerica))) {
					m_icons3.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), i.SmallIconRect, 0);
					set_name(m_city_names3, index, i, i.StringOffset2);
				}
				index++;
			}

			index = 0;
			foreach (GvoWorldInfo.Info i in m_world.Shores) {
				set_icons(icon++, i);
				set_name(m_shore_names, index++, i, i.StringOffset2);
			}

			index = 0;
			foreach (GvoWorldInfo.Info i in m_world.NoSeas) {
				set_icons(icon++, i);
				set_name(m_land_names, index++, i, i.StringOffset2);
			}
		}
		private void set_icons(int index, GvoWorldInfo.Info i) {
			m_icons1.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), i.IconRect, 0);
			m_icons2.Set(index, transform.ToVector2(i.position), new Vector2(0, 0), i.SmallIconRect, 0);
		}
		private void set_name(gv_sprite_batch batch, int index, GvoWorldInfo.Info i, Point offset) {
			batch.Set(index, transform.ToVector2(i.position), transform.ToVector2(offset), i.NameRect, i.angle);
		}

		/*-------------------------------------------------------------------------
		 해역명과 풍향
		---------------------------------------------------------------------------*/
		private void create_sea_batches() {
			m_sea_icons1 = m_lib.device.CreateSpriteBatch(m_world.Seas.Count);
			m_sea_icons2 = m_lib.device.CreateSpriteBatch(m_world.Seas.Count);
			m_sea_names = m_lib.device.CreateSpriteBatch(m_world.Seas.Count);

			int diff = (int)(3 * GetDpiScaleRatio());
			d3d_sprite_rects.rect wind = m_lib.icons.GetIcon(icons.icon_index.wind_arrow);
			int index = 0;
			foreach (GvoWorldInfo.Info i in m_world.Seas) {
				// 문자
				m_sea_names.Set(index, transform.ToVector2(i.position), new Vector2(diff, -diff), m_lib.nameTexture.getRect(i.Name), i.angle);
				// 풍향
				if (i.SeaInfo != null) {
					Vector2 pos = new Vector2(i.position.X - 1, i.position.Y + 1);
					m_sea_icons1.Set(index, pos, new Vector2(-diff, diff), wind, i.SeaInfo.SummerAngle);
					m_sea_icons2.Set(index, pos, new Vector2(-diff, diff), wind, i.SeaInfo.WinterAngle);
				}
				index++;
			}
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
