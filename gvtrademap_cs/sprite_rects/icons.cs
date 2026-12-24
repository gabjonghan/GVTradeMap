/*-------------------------------------------------------------------------

 아이콘관리

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using Utility;
using System;
using System.Drawing;

using directx;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	public class icons : d3d_sprite_rects {
		public enum icon_index {
			// 날짜가 바뀔 때의 말풍선 아이콘
			days_big_shadow,	// 그림자

			// 날짜 표시용 숫자
			number_0,
			number_1,
			number_2,
			number_3,
			number_4,
			number_5,
			number_6,
			number_7,
			number_8,
			number_9,

			// 본인의 배
			myship,

			// 국아이콘
			country_0,
			country_1,
			country_2,
			country_3,
			country_4,
			country_5,
			country_6,
			country_7,
			country_8,
			country_9,
			country_10,
			country_11,
			country_12,		// 제노바
			country_13,		// 러시아
			country_14,		// 스웨덴
			country_15,		// 해적섬

			// 탭 아이콘
			tab_0,
			tab_1,
			tab_2,
			tab_3,
			tab_4,
			tab_5,
			tab_6,
			tab_7,
			tab_8,
			tab_9,
			tab_10,
			tab_11,

			tab_gray_0,
			tab_gray_1,
			tab_gray_2,
			tab_gray_3,
			tab_gray_4,
			tab_gray_5,
			tab_gray_6,
			tab_gray_7,
			tab_gray_8,
			tab_gray_9,
			tab_gray_10,
			tab_gray_11,

			// 인물 등의 아이콘
			tab2_0,
			tab2_1,
			tab2_2,
			tab2_3,

			tab2_gray_0,
			tab2_gray_1,
			tab2_gray_2,
			tab2_gray_3,

			// 설정아이콘
			setting_0,
			setting_1,
			setting_2,
			setting_3,
			setting_4,
			setting_5,
			setting_6,
			setting_7,
			setting_8,

			setting_gray_0,
			setting_gray_1,
			setting_gray_2,
			setting_gray_3,
			setting_gray_4,
			setting_gray_5,
			setting_gray_6,
			setting_gray_7,
			setting_gray_8,

			// 스크린샷과 항로도 삭제는 회색 표시 없음
			setting_10,
			setting_11,
			setting_11_1,

			// 5일아이콘
			setting_12,

			// 장소
			spot_0,
			spot_1,
			spot_2,

			// 상륙 지점 지도
			map_icon,

			// 선택용 삼각형
			select_0,
			select_1,

			// 선택용 십자 커서
			select_cross,

			// 설정 버튼
			setting_button,

			// 속도 표시용 배경
			speed_background,

			// 장소용국아이콘
			spot_country_0,
			spot_country_1,
			spot_country_2,
			spot_country_3,
			spot_country_4,
			spot_country_5,
			spot_country_6,
			spot_country_7,
			spot_country_8,
			spot_country_9,
			spot_country_10,
			spot_country_11,
			spot_country_12,
			spot_country_13,
			spot_country_14,
			spot_country_15,

			// 인물 등의 아이콘
			spot_tab2_0,
			spot_tab2_1,
			spot_tab2_2,
			spot_tab2_3,

			// 메모용아이콘
			// 풍향
			memo_icon_0,
			memo_icon_1,
			memo_icon_2,
			memo_icon_3,
			memo_icon_4,
			memo_icon_5,
			memo_icon_6,
			memo_icon_7,
			// 재해아이콘
			memo_icon_8,
			memo_icon_9,
			memo_icon_10,
			memo_icon_11,
			memo_icon_12,
			memo_icon_13,
			memo_icon_14,
			memo_icon_15,
			memo_icon_16,
			memo_icon_17,
			memo_icon_18,
			memo_icon_19,

			// 메모용아이콘
			// 풍향
			web_icon_0,
			web_icon_1,
			web_icon_2,
			web_icon_3,
			web_icon_4,
			web_icon_5,
			web_icon_6,
			web_icon_7,
			// web재해아이콘
			web_icon_8,
			web_icon_9,
			web_icon_10,
			web_icon_11,
			web_icon_12,

			// 재해아이콘
			accident_0,
			accident_1,
			accident_2,
			accident_3,
			accident_4,
			accident_5,
			accident_6,
			accident_7,
			accident_8,
			accident_9,
			accident_10,

			accident_popup,
			accident_popup_shadow,

			// 장소용 탭 아이콘
			spot_tab_0,	 // 150번째
			spot_tab_1,
			spot_tab_2,
			spot_tab_3,
			spot_tab_4,
			spot_tab_5,
			spot_tab_6,
			spot_tab_7,
			spot_tab_8,
			spot_tab_9,
			spot_tab_10,
			spot_tab_11,

			// 항로 공유 도시에 있음
			share_city,

			// 도시, 교외
			city_icon_0,	// 수도
			city_icon_1,	// 도시
			city_icon_2,	// 수도(이슬람)
			city_icon_3,	// 도시(이슬람)
			city_icon_4,
			city_icon_5,
			city_icon_6,
			city_icon_7,

			// web
			web,

			// 도
			degree,

			// 스크립트로부터 잘라낸 것
			// 날짜가 바뀔 때의 아이콘
			days_mini_6,
			// 날짜가 바뀔 때의 말풍선 아이콘
			days_big_6,
			days_big_100,	   // 100 일 이후의 좌우가 큰 것

			string00,		   // 일
			string01,		   // 항로공유
			string02,		   // 이자까지
			string03,		   // 계절
			string04,		   // 지도
			string05,		   // 겨울
			string06,		   // 여름
			string07,		   // 조선으로부터

			// 지도용 본거지 항구 상륙지 2차필드 아이콘
			map_capital,	// 185번째 인덱스
			map_capital_islam,	// 186번째 인덱스
			map_city_territory,	// 187번째 인덱스. 조합 도시
			map_city,	// 188번째 인덱스. 그 밖의 도시
			map_city_islam_territory,	// 189번째 인덱스. 조합 도시(이슬람)
			map_city_islam,	// 190번째 인덱스. 그 밖의 도시(이슬람)
			map_red_rect,	// 191번째 인덱스
			map_cyan_rect,	// 192번째 인덱스
			map_yellow_rect,	// 193번째 인덱스
			map_red_circle,	// 194번째 인덱스
			map_cyan_circle,	// 195번째 인덱스
			map_yellow_circle,	// 196번째 인덱스
			map_magenta_rect,	// 197번째 인덱스
			map_blue_rect,	// 198번째 인덱스
			map_orange_rect,	// 199번째 인덱스
			map_magenta_circle,	// 200번째 인덱스
			map_blue_circle,	// 201번째 인덱스
			map_orange_circle,	// 202번째 인덱스
			map_white_rect,	// 203번째 인덱스
			map_green_rect,	// 204번째 인덱스
			map_lime_rect,	// 205번째 인덱스
			map_white_circle,	// 206번째 인덱스
			map_green_circle,	// 207번째 인덱스
			map_lime_circle,	// 208번째 인덱스
			
			wind_arrow,			// 풍향

			// 주점 종업원, 부관 탭
			tab_staff,
			spot_tab_staff,
			tab_adjutant,
			spot_tab_adjutant,

			// 게임 자료의 점 모양(흰색. 색은 그릴 때 입힌다). make_icons.py 의 SHAPES 와 같은 순서
			map_shape_diamond,
			map_shape_tri_down,
			map_shape_tri_up,
			map_shape_star,
			map_shape_plus,
			map_shape_x,
			map_shape_flag,
			map_shape_pin,
			map_shape_arch,
			map_check,			// 끝낸 것 표시(초록 체크. 색을 입히지 않는다)

			max
		};

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public const int LOGICAL_WIDTH = 256;

		/*-------------------------------------------------------------------------
		 지도 위의 도시 아이콘
		 기호로 그린다: 본거지(원 안의 별), 조합 도시(겹원), 도시(네모). 이슬람권은 파란색. 크기는 설정에서 정한다
		 순서는 icon_index.map_capital 부터의 순서: 본거지, 본거지(이슬람), 조합 도시, 도시, 조합 도시(이슬람), 도시(이슬람)
		---------------------------------------------------------------------------*/
		public const int DEFAULT_CITY_ICON_SIZE = 80;	// 그림 크기에 대한 %
		public const int CITY_ICON_SIZE_MIN = 30;
		public const int CITY_ICON_SIZE_MAX = 200;
		static private readonly Rectangle[] CITY_SYMBOLS = new Rectangle[] {
			new Rectangle(232, 160, 20, 20), new Rectangle(232, 184, 20, 20),
			new Rectangle(232, 208, 15, 15), new Rectangle(184, 96, 11, 11),
			new Rectangle(232, 228, 15, 15), new Rectangle(200, 96, 11, 11),
		};
		private const float DOT_SCALE = 1.3f;
		private const int DOT_COUNT = 18;		// map_red_rect 부터 map_lime_circle 까지
		public const int SHAPE_COUNT = 9;		// map_shape_diamond 부터. 바로 뒤가 map_check
		private const float SHAPE_SCALE = 1.25f;	// 모난 모양은 같은 크기의 원보다 작아 보여 조금 더 키운다
		private static Rectangle shape_rect(int k) {
			return new Rectangle(145 + (k % 4) * 8, 232 + (k / 4) * 8, 6, 6);
		}
		// 사각형을 바꿔 넣으므로, 부른 뒤에는 이 사각형을 쓰는 쪽(GvoWorldInfo, 스프라이트 묶음)도 다시 만들 것
		public void SetCityIcon(int size_percent) {
			float scale = Math.Max(CITY_ICON_SIZE_MIN, Math.Min(CITY_ICON_SIZE_MAX, size_percent)) / 100f;
			for (int k = 0; k < CITY_SYMBOLS.Length; k++) {
				Rectangle r = CITY_SYMBOLS[k];
				// 기호의 한가운데가 도시의 위치
				// 본거지는 그림을 크게 그려 두었지만(별이 또렷하게) 화면에서는 조합 도시보다 조금만 크게 한다
				float s = (k < 2) ? scale * 0.82f : scale;
				rects[(int)icon_index.map_capital + k] = CreateRect(new Vector2(-r.Width / 2f, -r.Height / 2f), r, s);
			}
			// 장소의 점(상륙지, 교외, 2차 필드, 게임 자료)도 같은 설정을 따른다. 기본 크기에서 그림의 DOT_SCALE 배
			// 도시의 네모(11 × 기본 80%)보다는 작게 둔다
			float dot = DOT_SCALE * scale / (DEFAULT_CITY_ICON_SIZE / 100f);
			for (int k = 0; k < DOT_COUNT; k++) {
				Rectangle r = new Rectangle(179 + (k / 6) * 8, 208 + (k % 6) * 8, 6, 6);
				rects[(int)icon_index.map_red_rect + k] = CreateRect(new Vector2(-r.Width / 2f, -r.Height / 2f), r, dot);
			}
			if (rects.Count > (int)icon_index.map_check) {
				for (int k = 0; k <= SHAPE_COUNT; k++) {
					Rectangle r = shape_rect(k);
					rects[(int)icon_index.map_shape_diamond + k] = CreateRect(new Vector2(-r.Width / 2f, -r.Height / 2f), r, dot * SHAPE_SCALE);
				}
			}
		}

		public icons(d3d_device device, string fname)
			: base(device, fname) {
			if (!device.is_created) return;

			// 사각형 좌표는 256 너비 기준이고, 그림은 그 4 배(1024)로 그려져 있다
			SetLogicalWidth(LOGICAL_WIDTH);

			// 사각형 등록
			add_rects();
		}

		/*-------------------------------------------------------------------------
		 사각형 등록
		 icon_index 순으로 할당한다
		---------------------------------------------------------------------------*/
		private void add_rects() {
			// 그림자
			AddRect(new Vector2(-5, -6 - 8), new Rectangle(24, 160, 23, 15));

			// 일수 표시용 숫자
			AddRect(new Vector2(-3, -16), new Rectangle(0, 232, 6, 9));	 // 0
			AddRect(new Vector2(-3, -16), new Rectangle(8, 232, 6, 9));
			AddRect(new Vector2(-3, -16), new Rectangle(16, 232, 6, 9));
			AddRect(new Vector2(-3, -16), new Rectangle(24, 232, 6, 9));
			AddRect(new Vector2(-3, -16), new Rectangle(32, 232, 6, 9));
			AddRect(new Vector2(-3, -16), new Rectangle(40, 232, 6, 9));
			AddRect(new Vector2(-3, -16), new Rectangle(48, 232, 6, 9));
			AddRect(new Vector2(-3, -16), new Rectangle(56, 232, 6, 9));
			AddRect(new Vector2(-3, -16), new Rectangle(64, 232, 6, 9));
			AddRect(new Vector2(-3, -16), new Rectangle(72, 232, 6, 9));	// 9

			// 배
			AddRect(new Vector2(-6, -9), new Rectangle(216, 32, 12, 11));

			// 국가아이콘
			AddRect(new Vector2(0, 0), new Rectangle(0, 0, 24, 16));		// 개인농장
			AddRect(new Vector2(0, 0), new Rectangle(0, 16, 24, 16));	   // 2차필드
			AddRect(new Vector2(0, 0), new Rectangle(0, 32, 24, 16));	   // 해역
			AddRect(new Vector2(0, 0), new Rectangle(0, 48, 24, 16));	   // 상륙지
			AddRect(new Vector2(0, 0), new Rectangle(0, 64, 24, 16));	   // 빈 아이콘
			AddRect(new Vector2(0, 0), new Rectangle(0, 80, 24, 16));	   // 영국
			AddRect(new Vector2(0, 0), new Rectangle(0, 96, 24, 16));	   // 스페인
			AddRect(new Vector2(0, 0), new Rectangle(0, 112, 24, 16));	  // 포르투갈
			AddRect(new Vector2(0, 0), new Rectangle(0, 128, 24, 16));	  // 네덜란드
			AddRect(new Vector2(0, 0), new Rectangle(0, 144, 24, 16));	  // 프랑스
			AddRect(new Vector2(0, 0), new Rectangle(0, 160, 24, 16));	  // 베네치아
			AddRect(new Vector2(0, 0), new Rectangle(0, 176, 24, 16));	  // 오스만투르크
			AddRect(new Vector2(0, 0), new Rectangle(144, 144, 24, 16));	// 제노바
			AddRect(new Vector2(0, 0), new Rectangle(168, 144, 24, 16));	// 러시아
			AddRect(new Vector2(0, 0), new Rectangle(192, 144, 24, 16));	// 스웨덴
			AddRect(new Vector2(0, 0), new Rectangle(216, 144, 24, 16));	// 해적섬

			// 탭아이콘
			AddRect(new Vector2(1, 0), new Rectangle(25, 16, 15, 16));	  // 두번째줄 아이콘
			AddRect(new Vector2(0, 0), new Rectangle(40, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(56, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(72, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(88, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(144, 208, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(104, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(120, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(136, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(152, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(168, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(184, 16, 16, 16));

			AddRect(new Vector2(1, 0), new Rectangle(25, 0, 15, 16));	   // 첫번째줄 아이콘
			AddRect(new Vector2(0, 0), new Rectangle(40, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(56, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(72, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(88, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(160, 208, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(104, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(120, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(136, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(152, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(168, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(184, 0, 16, 16));

			// 인물 등의 아이콘
			AddRect(new Vector2(0, 0), new Rectangle(24, 48, 16, 16));  // 100번째 사각형
			AddRect(new Vector2(0, 0), new Rectangle(40, 48, 16, 16));  // 101번쨰 사각형

			AddRect(new Vector2(0, 0), new Rectangle(200, 16, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(216, 16, 16, 16));

			AddRect(new Vector2(0, 0), new Rectangle(24, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(40, 32, 16, 16));

			AddRect(new Vector2(0, 0), new Rectangle(200, 0, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(216, 0, 16, 16));

			// 설정아이콘
			AddRect(new Vector2(0, 0), new Rectangle(56, 48, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(72, 48, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(88, 48, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(104, 48, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(120, 48, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(136, 48, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(152, 48, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(168, 48, 16, 16));

			// @Web icon
			AddRect(new Vector2(0, 0), new Rectangle(216, 80, 16, 16));

			AddRect(new Vector2(0, 0), new Rectangle(56, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(72, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(88, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(104, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(120, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(136, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(152, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(168, 32, 16, 16));

			// @Web icon
			AddRect(new Vector2(0, 0), new Rectangle(216, 64, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(232, 64, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(184, 32, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(184, 48, 16, 16));

			// 5일아이콘
			AddRect(new Vector2(0, 0), new Rectangle(200, 48, 16, 16));

			// 장소
			AddRect(new Vector2(-20, -20), new Rectangle(25, 97, 40, 40));
			AddRect(new Vector2(-20, -20), new Rectangle(66, 97, 40, 40));
			AddRect(new Vector2(-20, -26), new Rectangle(107, 97, 40, 40));

			// web
			AddRect(new Vector2(0, 0), new Rectangle(232, 0, 17, 17));

			// 선택용 삼각형
			AddRect(new Vector2(0, -3), new Rectangle(40, 144, 8, 8));
			AddRect(new Vector2(0, -3), new Rectangle(48, 144, 8, 8));

			// 선택용 십자 커서
			AddRect(new Vector2(-6, -6), new Rectangle(24, 144, 14, 14));

			// 설정 버튼
			AddRect(new Vector2(0, 0), new Rectangle(128, 144, 48, 17));

			// 속도 표시용 배경
			AddRect(new Vector2(0, 0), new Rectangle(80, 144, 47, 16));

			// 장소용 국가아이콘
			AddRect(new Vector2(-12, -8), new Rectangle(0, 0, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 16, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 32, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 48, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 64, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 80, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 96, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 112, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 128, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 144, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 160, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(0, 176, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(144, 144, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(168, 144, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(192, 144, 24, 16));
			AddRect(new Vector2(-12, -8), new Rectangle(216, 144, 24, 16));

			// 장소용 인물 등의 아이콘
			AddRect(new Vector2(-8, -8), new Rectangle(24, 48, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(40, 48, 16, 16));

			AddRect(new Vector2(-8, -8), new Rectangle(200, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(216, 16, 16, 16));

			// 메모용아이콘

			//   풍향
			AddRect(new Vector2(-6, -6), new Rectangle(64, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(80, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(96, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(112, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(128, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(144, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(160, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(176, 192, 12, 12));

			//   재해아이콘
			AddRect(new Vector2(-8, -8), new Rectangle(24, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(40, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(56, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(72, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(88, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(104, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(120, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(136, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(152, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(168, 64, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(184, 64, 16, 16));
			AddRect(new Vector2(-8, -13), new Rectangle(201, 65, 15, 15));// 목적지만 특수

			// web icon
			//   풍향
			AddRect(new Vector2(-6, -6), new Rectangle(64, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(80, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(96, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(112, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(128, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(144, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(160, 192, 12, 12));
			AddRect(new Vector2(-6, -6), new Rectangle(176, 192, 12, 12));

			//   재해아이콘
			AddRect(new Vector2(-7, -7), new Rectangle(88, 168, 14, 14));
			AddRect(new Vector2(-7, -7), new Rectangle(104, 168, 14, 14));
			AddRect(new Vector2(-7, -7), new Rectangle(120, 168, 14, 14));
			AddRect(new Vector2(-7, -7), new Rectangle(136, 168, 14, 14));
			AddRect(new Vector2(-7, -7), new Rectangle(152, 168, 14, 14));

			// 재해아이콘
			AddRect(new Vector2(-8, -32), new Rectangle(24, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(40, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(56, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(72, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(88, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(104, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(120, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(136, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(152, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(168, 80, 16, 15));
			AddRect(new Vector2(-8, -32), new Rectangle(184, 80, 16, 15));

			AddRect(new Vector2(-14, -33), new Rectangle(152, 96, 30, 34));

			AddRect(new Vector2(-3, -17), new Rectangle(48, 168, 30, 18));

			// 장소용 탭 아이콘
			AddRect(new Vector2(-8, -8), new Rectangle(24, 16, 16, 16));		// 150번째 사각형
			AddRect(new Vector2(-8, -8), new Rectangle(40, 16, 16, 16));		// 151번째 사각형
			AddRect(new Vector2(-8, -8), new Rectangle(56, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(72, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(88, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(144, 208, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(104, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(120, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(136, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(152, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(168, 16, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(184, 16, 16, 16));

			// 항로 공유 도시에 있음
			AddRect(new Vector2(-4, -4), new Rectangle(80, 160, 10, 10));

			// 도시, 교외
			// 장소 강조용. 수도, 도시, 수도(이슬람), 도시(이슬람)
			AddRect(new Vector2(-10, -10), new Rectangle(232, 160, 20, 20));
			AddRect(new Vector2(-7.5f, -7.5f), new Rectangle(232, 208, 15, 15));
			AddRect(new Vector2(-10, -10), new Rectangle(232, 184, 20, 20));
			AddRect(new Vector2(-7.5f, -7.5f), new Rectangle(232, 228, 15, 15));

			AddRect(new Vector2(-5, -5), new Rectangle(240, 96, 10, 10));
			AddRect(new Vector2(-5, -5), new Rectangle(240, 112, 10, 10));
			AddRect(new Vector2(-4, -4), new Rectangle(240, 128, 8, 8));
			AddRect(new Vector2(-4, -4), new Rectangle(240, 144, 8, 8));

			// Web
			AddRect(new Vector2(0, 0), new Rectangle(168, 168, 16, 16));
			// 도
			AddRect(new Vector2(0, 0), new Rectangle(208, 144, 12, 12));

			// 스크립트로부터 잘라낸 것
			AddRect(new Vector2(-3, -5), new Rectangle(32, 184, 6, 6));
			AddRect(new Vector2(-8, -19), new Rectangle(0, 192, 18, 20));
			AddRect(new Vector2(-12, -19), new Rectangle(24, 192, 26, 20));
			AddRect(new Vector2(0, 0), new Rectangle(224, 144, 10, 12));
			AddRect(new Vector2(0, 0), new Rectangle(0, 216, 48, 12));
			AddRect(new Vector2(0, 0), new Rectangle(48, 216, 42, 12));
			AddRect(new Vector2(0, 0), new Rectangle(200, 192, 24, 12));
			AddRect(new Vector2(0, 0), new Rectangle(200, 208, 24, 12));
			AddRect(new Vector2(0, 0), new Rectangle(208, 160, 12, 12));
			AddRect(new Vector2(0, 0), new Rectangle(208, 176, 12, 12));
			AddRect(new Vector2(0, 0), new Rectangle(96, 216, 44, 12));

			// 지도용 본거지 항구 상륙지 2차필드 아이콘
			// 설정(SetCityIcon)에 따라 바꿔 넣는 자리. 처음에는 기본값으로 채운다
			for (int k = 0; k < CITY_SYMBOLS.Length; k++) AddRect(new Vector2(0, 0), CITY_SYMBOLS[k]);

			// 도시 / 상륙지 등 아이콘
			AddRect(new Vector2(-2, -2), new Rectangle(179, 208, 6, 6));  // 7,  빨간색 사각형 
			AddRect(new Vector2(-2, -2), new Rectangle(179, 216, 6, 6));  // 8,  하늘색 사각형
			AddRect(new Vector2(-2, -2), new Rectangle(179, 224, 6, 6));  // 9,  노란색 사각형
			AddRect(new Vector2(-2, -2), new Rectangle(179, 232, 6, 6));  // 10, 빨간색 원
			AddRect(new Vector2(-2, -2), new Rectangle(179, 240, 6, 6));  // 11, 하늘색 원
			AddRect(new Vector2(-2, -2), new Rectangle(179, 248, 6, 6));  // 12, 노란색 원, 195번째
			AddRect(new Vector2(-2, -2), new Rectangle(187, 208, 6, 6));  // 13, 마젠타 사각형
			AddRect(new Vector2(-2, -2), new Rectangle(187, 216, 6, 6));  // 14, 파란색 사각형
			AddRect(new Vector2(-2, -2), new Rectangle(187, 224, 6, 6));  // 15, 주황색 사각형
			AddRect(new Vector2(-2, -2), new Rectangle(187, 232, 6, 6));  // 16, 마젠타 원
			AddRect(new Vector2(-2, -2), new Rectangle(187, 240, 6, 6));  // 17, 파란색 원
			AddRect(new Vector2(-2, -2), new Rectangle(187, 248, 6, 6));  // 18, 주황색 원
			AddRect(new Vector2(-2, -2), new Rectangle(195, 208, 6, 6));  // 19, 흰색 사각형
			AddRect(new Vector2(-2, -2), new Rectangle(195, 216, 6, 6));  // 20, 녹색 사각형
			AddRect(new Vector2(-2, -2), new Rectangle(195, 224, 6, 6));  // 21, 연두색 사각형
			AddRect(new Vector2(-2, -2), new Rectangle(195, 232, 6, 6));  // 22, 흰색 원
			AddRect(new Vector2(-2, -2), new Rectangle(195, 240, 6, 6));  // 23, 녹색 원
			AddRect(new Vector2(-2, -2), new Rectangle(195, 248, 6, 6));  // 24, 연두색 원

			// 도시 기호와 점의 크기를 기본값으로 맞춘다(위에서 넣은 사각형을 바꿔 넣는다)
			SetCityIcon(DEFAULT_CITY_ICON_SIZE);

			AddRect(new Vector2(-4, -8), new Rectangle(210, 223, 10, 15)); // WindArrowIcon

			// 주점 종업원 탭
			AddRect(new Vector2(0, 0), new Rectangle(144, 128, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(144, 128, 16, 16));
			AddRect(new Vector2(0, 0), new Rectangle(168, 128, 16, 16));
			AddRect(new Vector2(-8, -8), new Rectangle(168, 128, 16, 16));

			// 게임 자료의 점 모양. 크기는 SetCityIcon 이 맞춘다
			for (int k = 0; k <= SHAPE_COUNT; k++) AddRect(new Vector2(-3, -3), shape_rect(k));
			SetCityIcon(DEFAULT_CITY_ICON_SIZE);
		}

		/*-------------------------------------------------------------------------
		 사각형을 얻는다
		---------------------------------------------------------------------------*/
		public d3d_sprite_rects.rect GetIcon(icon_index index) {
			return GetRect((int)index);
		}
	}
}
