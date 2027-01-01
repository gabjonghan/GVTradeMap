/*-------------------------------------------------------------------------

 자주 쓰는 것들을 모아 놓은 것
 그리기 장치를 가지고 있으므로 Dispose() 를 가장 마지막에 호출할 것
 (적어도 텍스쳐 등을 파기한 뒤 Dispose() 가 호출되어야 한다)

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using Utility;

using directx;
using System.Text;
using System.Reflection;
using Utility.Ini;
using Utility.KeyAssign;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/// <summary>
	/// 키할당기능
	/// </summary>
	public enum KeyFunction {
		map_change,
		map_reset_scale,
		map_zoom_in,
		map_zoom_out,
		blue_line_reset,
		cancel_spot,
		cancel_select_sea_routes,
		item_window_show_min,
		item_window_next_tab,
		item_window_prev_tab,
		setting_window_show_min,
		setting_window_button_00,
		setting_window_button_01,
		setting_window_button_02,
		setting_window_button_03,
		setting_window_button_04,
		setting_window_button_05,
		setting_window_button_06,
		setting_window_button_07,
		setting_window_button_08,
		setting_window_button_09,
		setting_window_button_10,
		setting_window_button_11,
		setting_window_button_12,
		setting_window_button_13,
		setting_window_button_exec_gvoac,	  // (쓰지 않음. 일본판 전용 해역 정보 수집은 2026-12-25 에 뺐다. 번호가 밀리지 않게 자리만 둔다)
		folder_open_00,
		folder_open_01,
		folder_open_02,
		folder_open_03,
		window_top_most,
		window_maximize,
		window_minimize,
		window_change_border_style,
		window_close,
		game_info_dlg,
		site_open_inven,				  // 대항해시대 인벤을 연다
		site_open_joy,					  // 대항해시대 조이를 연다
		read_screen_toggle,				  // 게임 화면 읽기 ON/OFF
		place_links_toggle,				  // 장소 연결선 ON/OFF
		discord_send_now,				  // 디스코드 공유: 지금 보내기
		price_peek,						  // 누르는 동안 이름 대신 시세
		view_city,					  // 왼쪽 창: 도시
		view_sail,					  // 왼쪽 창: 항해
		view_world,					  // 왼쪽 창: 세계
		flag_icon_toggle,				  // 도시 기호를 동맹국 국기로 ON/OFF
		swap_clients,					  // 게임 창의 1P·2P 바꾸기

		unknown_function = 65535,		  // 정의되지 않은 기능
	};

	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class gvt_lib : IDisposable {
		private d3d_device m_d3d_device;			// 그리기
		private LoopXImage m_loop_x_image;		// 지도관리
		private icons m_icons;			// 아이콘관리
		private nameTexture m_nameTexture;
		private GlobalSettings m_setting;			  // 설정항목
		private IniProfileSetting m_ini_manager;			// 설정 읽기 관리
		private KeyAssignManager m_key_assign_manager;  // 키할당관리

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public LoopXImage loop_image { get { return m_loop_x_image; } }
		public d3d_device device { get { return m_d3d_device; } }
		public icons icons { get { return m_icons; } }
		public nameTexture nameTexture { get { return m_nameTexture; } }
		public GlobalSettings setting { get { return m_setting; } }
		public IniProfileSetting IniManager { get { return m_ini_manager; } }
		public KeyAssignManager KeyAssignManager { get { return m_key_assign_manager; } }

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public gvt_lib(System.Windows.Forms.Form form, string ini_file_name) {
			// 설정 항목의 읽기 관리
			m_ini_manager = new IniProfileSetting(ini_file_name);

			// 설정항목
			m_setting = new GlobalSettings();
			// 키할당관리
			m_key_assign_manager = new KeyAssignManager();

			// 등록
			m_ini_manager.AddIniSaveLoad(m_setting);
			m_ini_manager.AddIniSaveLoad(m_key_assign_manager, "key_assign");

			// 메인 윈도우 그리기용
			m_d3d_device = new d3d_device(form);
			m_d3d_device.skip_max = def.SKIP_DRAW_FRAME_MAX;		// 그리기스킵수

			// 지도관리
			m_loop_x_image = new LoopXImage(m_d3d_device);

			// 아이콘관리
			m_icons = new icons(m_d3d_device, def.ICONSIMAGE_FULLNAME);
			
			// 도시 등의 문자 그림 관리
			m_nameTexture = new nameTexture(m_d3d_device);
			
			// 키 할당 초기화
			init_key_assign();
		}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public void Dispose() {
			if (m_loop_x_image != null) m_loop_x_image.Dispose();
			if (m_icons != null) m_icons.Dispose();
			if (m_nameTexture != null) m_nameTexture.Dispose();
			
			// 마지막에 D3Ddevice 를 파기한다
			if (m_d3d_device != null) m_d3d_device.Dispose();

			m_loop_x_image = null;
			m_icons = null;
			
			m_d3d_device = null;
		}

		/// <summary>
		/// 키 할당 초기화
		/// </summary>
		private void init_key_assign() {
			// 묶음은 지금 화면 구성을 따른다(사용자 요청 2026-12-25). 저장은 기능 이름(enum)으로 하므로 이름·묶음을 바꿔도 사용자의 할당은 남는다
			// 일본 서버용 "공유 중인 배", "@Web 아이콘"은 목록에서 뺐다(기능 번호는 남겨 둔다)
			m_key_assign_manager.List.AddAssign("지도 확대", "지도", Keys.Add, KeyFunction.map_zoom_in);
			m_key_assign_manager.List.AddAssign("지도 축소", "지도", Keys.Subtract, KeyFunction.map_zoom_out);
			m_key_assign_manager.List.AddAssign("지도 크기 초기화", "지도", Keys.Home, KeyFunction.map_reset_scale);
			m_key_assign_manager.List.AddAssign("지도 그림 바꾸기", "지도", Keys.M, KeyFunction.map_change);
			m_key_assign_manager.List.AddAssign("내 배를 가운데에 두기 ON/OFF", "지도", Keys.None, KeyFunction.setting_window_button_07);
			m_key_assign_manager.List.AddAssign("장소 표시 해제", "지도", Keys.Escape, KeyFunction.cancel_spot);
			m_key_assign_manager.List.AddAssign("항로도 선택 해제", "지도", Keys.Escape, KeyFunction.cancel_select_sea_routes);
			m_key_assign_manager.List.AddAssign("전체 검색 (백과사전)", "열기", Keys.F | Keys.Control, KeyFunction.setting_window_button_12);
			m_key_assign_manager.List.AddAssign("백과사전", "열기", Keys.G | Keys.Control, KeyFunction.game_info_dlg);
			m_key_assign_manager.List.AddAssign("항로도 목록", "열기", Keys.L | Keys.Control, KeyFunction.setting_window_button_11);
			m_key_assign_manager.List.AddAssign("해역 변동 설정", "열기", Keys.None, KeyFunction.setting_window_button_09);
			m_key_assign_manager.List.AddAssign("설정", "열기", Keys.None, KeyFunction.setting_window_button_13);
			m_key_assign_manager.List.AddAssign("항로선 ON/OFF", "표시", Keys.None, KeyFunction.setting_window_button_04);
			m_key_assign_manager.List.AddAssign("날짜 말풍선 (전환)", "표시", Keys.None, KeyFunction.setting_window_button_05);
			m_key_assign_manager.List.AddAssign("재해 ON/OFF", "표시", Keys.None, KeyFunction.setting_window_button_06);
			m_key_assign_manager.List.AddAssign("메모 아이콘 ON/OFF", "표시", Keys.None, KeyFunction.setting_window_button_03);
			m_key_assign_manager.List.AddAssign("진행 방향선 ON/OFF", "표시", Keys.None, KeyFunction.setting_window_button_08);
			m_key_assign_manager.List.AddAssign("장소 연결선 ON/OFF", "표시", Keys.None, KeyFunction.place_links_toggle);
			m_key_assign_manager.List.AddAssign("누르는 동안 이름 대신 시세", "표시", Keys.Space, KeyFunction.price_peek);
			m_key_assign_manager.List.AddAssign("왼쪽 창에 도시 보기", "창", Keys.None, KeyFunction.view_city);
			m_key_assign_manager.List.AddAssign("왼쪽 창에 항해 보기", "창", Keys.None, KeyFunction.view_sail);
			m_key_assign_manager.List.AddAssign("왼쪽 창에 세계 보기", "창", Keys.None, KeyFunction.view_world);
			m_key_assign_manager.List.AddAssign("도시 기호를 동맹국 국기로 ON/OFF", "표시", Keys.None, KeyFunction.flag_icon_toggle);
			m_key_assign_manager.List.AddAssign("진행 방향선(블루 라인) 초기화", "표시", Keys.B, KeyFunction.blue_line_reset);
			m_key_assign_manager.List.AddAssign("항로 기록 ON/OFF", "게임 연동", Keys.None, KeyFunction.setting_window_button_00);
			m_key_assign_manager.List.AddAssign("1P·2P 바꾸기", "게임 연동", Keys.None, KeyFunction.swap_clients);
			m_key_assign_manager.List.AddAssign("게임 화면 읽기 ON/OFF", "게임 연동", Keys.None, KeyFunction.read_screen_toggle);
			m_key_assign_manager.List.AddAssign("디스코드 공유: 지금 보내기", "게임 연동", Keys.None, KeyFunction.discord_send_now);
			m_key_assign_manager.List.AddAssign("항로도 스크린샷 찍기", "게임 연동", Keys.None, KeyFunction.setting_window_button_10);
			m_key_assign_manager.List.AddAssign("도시 창 보이기/접기", "도시 창", Keys.None, KeyFunction.item_window_show_min);
			m_key_assign_manager.List.AddAssign("다음 쪽", "도시 창", Keys.Tab | Keys.Control, KeyFunction.item_window_next_tab);
			m_key_assign_manager.List.AddAssign("이전 쪽", "도시 창", Keys.Tab | Keys.Control | Keys.Shift, KeyFunction.item_window_prev_tab);
			m_key_assign_manager.List.AddAssign("단추 줄 보이기/접기", "도시 창", Keys.None, KeyFunction.setting_window_show_min);
			m_key_assign_manager.List.AddAssign("항상 맨 위에 표시 ON/OFF", "창", Keys.None, KeyFunction.window_top_most);
			m_key_assign_manager.List.AddAssign("최대화/이전 크기", "창", Keys.None, KeyFunction.window_maximize);
			m_key_assign_manager.List.AddAssign("최소화", "창", Keys.None, KeyFunction.window_minimize);
			m_key_assign_manager.List.AddAssign("창 테두리 보이기/숨기기", "창", Keys.None, KeyFunction.window_change_border_style);
			m_key_assign_manager.List.AddAssign("프로그램 종료", "창", Keys.None, KeyFunction.window_close);
			m_key_assign_manager.List.AddAssign("항로도 스크린샷 폴더", "폴더·사이트", Keys.None, KeyFunction.folder_open_00);
			m_key_assign_manager.List.AddAssign("게임 메일 폴더", "폴더·사이트", Keys.None, KeyFunction.folder_open_02);
			m_key_assign_manager.List.AddAssign("게임 스크린샷 폴더", "폴더·사이트", Keys.None, KeyFunction.folder_open_03);
			m_key_assign_manager.List.AddAssign("대항해시대 인벤", "폴더·사이트", Keys.None, KeyFunction.site_open_inven);
			m_key_assign_manager.List.AddAssign("대항해시대 조이", "폴더·사이트", Keys.None, KeyFunction.site_open_joy);
		}
	}
}
