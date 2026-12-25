/*-------------------------------------------------------------------------

 설정 대화상자 2
 카테고리별로 나눴다
 표시 항목을 합쳤다
 버전 정보를 합쳤다
 해역 변동은 합치지 않았다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using Utility;
using Utility.KeyAssign;
using net_base;
using System.Net;
using System.Diagnostics;
using System.IO;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public partial class setting_form2 : Form {
		public enum tab_index {
			general,
			sea_routes,
			capture_log,
			access_network,
			draw_flags,
			other,
			version,
		};

		private GlobalSettings m_setting;
		private KeyAssignList m_key_assign_list;
		private KeyAssiginSettingHelper m_key_assign_helper;

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public GlobalSettings setting { get { return m_setting; } }
		public KeyAssignList KeyAssignList { get { return m_key_assign_list; } }

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public setting_form2(GlobalSettings _setting, KeyAssignList assign_list, string device_info) {
			init(_setting, assign_list, device_info, tab_index.general, DrawSettingPage.WebIcons);
		}
		// 그리기 항목 설정 시용
		public setting_form2(GlobalSettings _setting, KeyAssignList assign_list, string device_info, DrawSettingPage _draw_setting_page) {
			init(_setting, assign_list, device_info, tab_index.draw_flags, _draw_setting_page);
		}
		// 페이지 지정
		public setting_form2(GlobalSettings _setting, KeyAssignList assign_list, string device_info, tab_index _tab_index) {
			init(_setting, assign_list, device_info, _tab_index, DrawSettingPage.WebIcons);
		}

		/*-------------------------------------------------------------------------
		 도시, 해역 이름의 글꼴 설정
		 목록은 기본 글꼴, font 폴더의 글꼴 파일, 설치된 글꼴 순서
		 설정값은 기본 글꼴이면 빈 문자열, 글꼴 파일이면 파일 이름, 설치된 글꼴이면 글꼴 이름
		---------------------------------------------------------------------------*/
		private const string DEFAULT_NAME_FONT = "기본 글꼴 (나눔고딕 ExtraBold)";
		private void init_name_font() {
			toolTip1.SetToolTip(comboBoxNameFont, "지도에 그리는 도시, 상륙 지점, 해역 이름의 글꼴을 선택\n" + nameTexture.FONT_DIR + " 폴더에 글꼴 파일(ttf, otf, ttc)을 넣으면 목록에 나타납니다");
			toolTip1.SetToolTip(numericNameSize, "지도 배율이 100% 일 때의 글자 높이(픽셀)\n초기값은 " + nameTexture.DEFAULT_SIZE.ToString());
			toolTip1.SetToolTip(numericNameZoom, "지도를 확대, 축소할 때 이름이 따라 커지고 작아지는 정도\n0 이면 항상 같은 크기, 100 이면 지도와 같은 비율\n초기값은 50");
			toolTip1.SetToolTip(checkBoxNameBold, "이름을 굵게 그리기\n기본 글꼴은 원래 굵은 글꼴이라 차이가 작습니다");

			comboBoxNameFont.Items.Clear();
			comboBoxNameFont.Items.Add(DEFAULT_NAME_FONT);
			try {
				foreach (string file in Directory.GetFiles(nameTexture.FONT_DIR)) {
					string name = Path.GetFileName(file);
					if (!nameTexture.IsFontFile(name)) continue;
					if (String.Equals(name, nameTexture.DEFAULT_FONT_FILE, StringComparison.OrdinalIgnoreCase)) continue;
					comboBoxNameFont.Items.Add(name);
				}
			} catch {
				// 폴더가 없으면 설치된 글꼴만 보여 준다
			}
			using (System.Drawing.Text.InstalledFontCollection fonts = new System.Drawing.Text.InstalledFontCollection()) {
				foreach (FontFamily f in fonts.Families) {
					if (f.Name != "") comboBoxNameFont.Items.Add(f.Name);
				}
			}

			string font = m_setting.map_name_font;
			if (font == "") {
				comboBoxNameFont.SelectedIndex = 0;
			} else {
				// 지금은 없는 글꼴이어도 설정을 잃지 않게 목록에 넣는다
				if (!comboBoxNameFont.Items.Contains(font)) comboBoxNameFont.Items.Add(font);
				comboBoxNameFont.SelectedItem = font;
			}

			numericNameSize.Minimum = GlobalSettings.MAP_NAME_SIZE_MIN;
			numericNameSize.Maximum = GlobalSettings.MAP_NAME_SIZE_MAX;
			numericNameSize.Value = m_setting.map_name_size;
			numericNameZoom.Minimum = 0;
			numericNameZoom.Maximum = 100;
			numericNameZoom.Value = m_setting.map_name_zoom;
			checkBoxNameBold.Checked = m_setting.map_name_bold;

			numericCityIconSize.Minimum = icons.CITY_ICON_SIZE_MIN;
			numericCityIconSize.Maximum = icons.CITY_ICON_SIZE_MAX;
			numericCityIconSize.Value = m_setting.map_city_icon_size;
			toolTip1.SetToolTip(numericCityIconSize, "지도 위 도시 기호의 크기(%)\n본거지는 원 안의 별, 조합이 있는 도시는 겹원, 그 밖의 도시는 네모이고 이슬람권은 파란색입니다");
		}
		private string get_name_font() {
			if (comboBoxNameFont.SelectedIndex <= 0) return "";
			return comboBoxNameFont.SelectedItem.ToString();
		}

		/*-------------------------------------------------------------------------
		 한국판에서 쓰지 않는 항목(일본 서버의 @Web 아이콘·항로 공유, 채팅 로그 분석)을 숨기고
		 게임 화면 읽기·관세율·디스코드 공유 설정을 넣는다(사용자 요청 2026-12-25)
		 숨긴 항목의 설정값은 그대로 둔다
		---------------------------------------------------------------------------*/
		private CheckBox m_read_screen = new CheckBox();
		private CheckBox m_show_toast = new CheckBox();
		private ComboBox m_tax_combo = new ComboBox();
		private void init_korean() {
			checkBox9.Visible = false;		// 시작 시 @Web 아이콘 받기
			groupBox6.Visible = false;		// 항로 공유
			checkBox16.Visible = false;		// @Web 아이콘 그리기 최적화
			checkBox5.Visible = false;		// 로그 분석
			// TCP 서버 모드(게임을 돌리는 PC 가 다른 PC 의 교역MAP 으로 위치를 보내는 기능)는 뺀다(사용자 요청 2026-12-25). 늘 일반 모드
			radioButton1.Checked = true;
			radioButton1.Visible = false;
			radioButton2.Visible = false;
			groupBox17.Visible = false;
			textBox7.Visible = false;
			if (tabControl1.TabPages.Contains(tabPage1)) tabControl1.TabPages.Remove(tabPage1);		// @Web 아이콘 표시 항목
			toolTip1.SetToolTip(checkBox1, "시작할 때 새 버전이 있는지 확인합니다");
			checkBox1.Text = "시작할 때 업데이트 확인";
			// 업데이트 확인은 "버전 정보" 쪽의 확인 단추 옆으로 옮긴다(사용자 요청 2026-12-25)
			int group_top = groupBox9.Top;
			checkBox1.Parent = button4.Parent;
			checkBox1.AutoSize = true;
			checkBox1.Location = new Point(button4.Left, button4.Bottom + 6);		// 확인 단추 바로 아래
			checkBox1.BringToFront();
			groupBox9.Visible = false;
			groupBox13.Visible = false;		// 내 디스플레이 장치 정보(그리기 라이브러리 버전뿐이라 뺐다. 사용자 요청 2026-12-25)

			Control parent = groupBox9.Parent;
			int x = 10;
			GroupBox read = new GroupBox();
			read.Text = "게임 화면 읽기";
			// 화면 읽기는 "게임 화면 캡처" 쪽에, 디스코드는 "정보 공유" 쪽에 둔다(사용자 요청 2026-12-25)
			// 빈 상자(TCP 서버 설정이 있던 곳)를 없애고 그 자리에 둔다
			groupBox14.Visible = false;
			groupBox15.Top = radioButton1.Top;
			Control cap_parent = groupBox5;
			read.SetBounds(groupBox15.Left, groupBox15.Bottom + 8, groupBox15.Width, 84);
			m_read_screen.Text = "게임 화면에서 동맹국·내 나라·구입 창 시세를 읽어 자동으로 반영";
			m_read_screen.AutoSize = true;
			m_read_screen.Location = new Point(x, 20);
			m_read_screen.Checked = m_setting.read_game_screen;
			toolTip1.SetToolTip(m_read_screen, "게임 창의 왼쪽 위 글자와 국기, 해역 정보 지도의 도시 툴팁, 교역품 구입 창을 읽어\n동맹국·내 나라·교역소 시세를 맞춥니다.\n게임 창은 다른 모니터에 있어도 되지만 최소화하면 읽지 못합니다");
			// 관세율은 고르지 않고 국가 순위(공식 홈페이지)로 정한다(사용자 요청 2026-12-25). 손으로 고르는 것은 표시 메뉴에 있다
			Label tax = new Label();
			tax.AutoSize = true;
			tax.MaximumSize = new Size(groupBox15.Width - x * 2, 0);
			tax.Location = new Point(x, m_read_screen.Top + m_read_screen.PreferredSize.Height + 10);
			{
				string sv = GvoWorldInfo.GetServerString(m_setting.server);
				string my = GvoWorldInfo.GetCountryString(m_setting.country);
				nation_rank nr = nation_rank.Instance;
				int rank = nr.GetRank(sv, my);
				int rate = (m_setting.tax_rate >= 0) ? m_setting.tax_rate : (m_setting.tax_rate_seen >= 0) ? m_setting.tax_rate_seen : nation_rank.GetTaxRate(rank);
				// 과세 여부를 따로 보이지 않고, 내 나라와 도시의 나라(본거지·영지·동맹항)로 정한 값만 보인다(사용자 결정 2026-12-25)
				tax.Text = "교역소 가격은 내 나라(" + my + ((rank > 0) ? ", " + sv + " " + rank.ToString() + "위" : "") + ")와 도시의 나라(본거지·영지·동맹항)로 정합니다. 다른 나라 도시에는 관세 "
					+ String.Format("{0:0.#}%", rate / 10.0) + " 를 더합니다."
					+ "\n적대도, 백작 이상 면제, 투자 랭커 감면은 반영하지 않습니다.";
			}
			// 관세율 고르기(표시 메뉴에 있던 것)
			Label tax_label = new Label();
			tax_label.Text = "관세율";
			tax_label.AutoSize = true;
			m_tax_combo.DropDownStyle = ComboBoxStyle.DropDownList;
			m_tax_combo.Width = TextRenderer.MeasureText("자동 (구입 창에서 본 값, 없으면 국가 순위) 000", this.Font).Width + 30;
			m_tax_combo.Items.Add("자동 (구입 창에서 본 값, 없으면 국가 순위)");
			m_tax_combo.SelectedIndex = 0;
			for (int i = 0; i < GvoWorldInfo.TAX_RATES.Length; i++) {
				int r = GvoWorldInfo.TAX_RATES[i];
				m_tax_combo.Items.Add(String.Format("{0:0.#}%", r / 10.0) + ((r == 134) ? "  순위 3위 안팎" : (r == 67) ? "  순위 6위 안팎" : (r == 0) ? "  면제(백작 이상 + 자국 점유율 10% 이상)" : ""));
				if (m_setting.tax_rate == r) m_tax_combo.SelectedIndex = i + 1;
			}
			Control m_tax_rate = tax;
			m_show_toast.Text = "읽거나 공유받은 것(도시, 동맹국, 시세, 해역)을 지도 아래에 알림으로 띄우기";
			m_show_toast.AutoSize = true;
			m_show_toast.Checked = m_setting.show_toast;
			m_show_toast.Location = new Point(x, m_read_screen.Top + m_read_screen.PreferredSize.Height + 6);
			tax.Top = m_show_toast.Top + m_show_toast.PreferredSize.Height + 10;
			read.Controls.Add(m_show_toast);
			read.Controls.Add(m_read_screen);
			read.Controls.Add(tax);
			// 지금 읽히고 있는지 보여 준다
			Label state = new Label();
			state.AutoSize = true;
			state.MaximumSize = new Size(groupBox15.Width - x * 2, 0);
			state.Location = new Point(x, m_tax_rate.Bottom + 8);
			state.ForeColor = SystemColors.GrayText;
			state.Text = "상태: " + gvo_screen_reader.StatusText + "\n ";
			Timer state_timer = new Timer();
			state_timer.Interval = 1000;
			state_timer.Tick += delegate { state.Text = "상태: " + (m_setting.read_game_screen ? gvo_screen_reader.StatusText : "꺼짐"); };
			state_timer.Start();
			this.Disposed += delegate { state_timer.Dispose(); };
			tax_label.Location = new Point(x, m_tax_rate.Bottom + 12);
			m_tax_combo.Location = new Point(x + tax_label.PreferredWidth + 10, tax_label.Top - 4);
			state.Top = m_tax_combo.Bottom + 8;
			read.Controls.Add(tax_label);
			read.Controls.Add(m_tax_combo);
			read.Controls.Add(state);
			cap_parent.Controls.Add(read);
			read.Height = state.Bottom + 12;
			if (read.Bottom + 10 > groupBox5.Height) groupBox5.Height = read.Bottom + 10;

			GroupBox share = new GroupBox();
			share.Text = "디스코드 공유 (동맹국, 폭락·폭등, 해역 변동)";
			share.SetBounds(groupBox9.Left, group_top, groupBox9.Width, 84);
			// 디스코드 설정은 단추로 따로 띄우지 않고 이 쪽에 바로 둔다(사용자 요청 2026-12-25)
			m_discord_form = new discord_form(m_setting, null, this.Font, groupBox9.Width - SystemInformation.VerticalScrollBarWidth - 40);
			m_discord_form.Embed();
			m_discord_form.Location = new Point(4, m_read_screen.Top);
			share.Controls.Add(m_discord_form);
			parent.Controls.Add(share);
			share.Size = new Size(groupBox9.Width - SystemInformation.VerticalScrollBarWidth - 6, m_discord_form.Bottom + 8);
			groupBox9.Width = share.Width;
			ScrollableControl sc = parent as ScrollableControl;
			if (sc != null) sc.AutoScroll = true;		// 내용이 길어 쪽 안에서 스크롤한다
		}
		private discord_form m_discord_form;

		/*-------------------------------------------------------------------------
		 초기화
		---------------------------------------------------------------------------*/
		private void init(GlobalSettings _setting, KeyAssignList assign_list, string device_info, tab_index index, DrawSettingPage page) {
			// 설정 내용을 복사해서 가진다
			m_setting = _setting.Clone();
			m_key_assign_list = assign_list.DeepClone();

			InitializeComponent();

			Useful.SetDoubleBuffered(this);		// 목록이 깜박이지 않게
			Useful.SetFontMeiryo(this, 8f);
			Useful.SetFontMeiryo(listBox1, 9f);

			// 툴팁을 등록한다
			toolTip1.AutoPopDelay = 30 * 1000;	  // 30초표시
			toolTip1.BackColor = Color.LightYellow;
			toolTip1.SetToolTip(comboBox2, "플레이하는 서버를 선택");
			toolTip1.SetToolTip(comboBox3, "소속되어 있는 국가를 선택");
			toolTip1.SetToolTip(comboBox1, "지도를 선택\n지도3 이후는 map 폴더에 worldmap_3.png ~ worldmap_10.png 를 넣으면 사용할 수 있습니다\n파일이 없는 지도를 선택하면 지도1이 표시됩니다");

			// 지도 목록
			// 콤보의 순서 = MapIndex 의 순서
			comboBox1.Items.Clear();
			for (MapIndex i = MapIndex.Map1; i < MapIndex.Max; i++) {
				string name = "지도" + ((int)i + 1).ToString();
				if (!def.IsMapExists(i)) name += " (" + Path.GetFileName(def.GetMapFileName(i)) + " 없음)";
				comboBox1.Items.Add(name);
			}
			toolTip1.SetToolTip(comboBox5, "위도, 경도선의 그리기 방법을 선택\n단위는 측량에서 얻어지는 값과 같습니다 (0~16384)\n초기값은 좌표만 그리기");
			toolTip1.SetToolTip(textBox1, "항로 공유용 그룹명을 지정\n비워두면 항로가 공유되지 않습니다");
			toolTip1.SetToolTip(textBox2, "항로 공유 그리기 시 표시되는 이름을 지정\n지정된 이름을 항로 공유하는 다른 멤버에게 전합니다.\n비워두면 항로가 공유되지 않습니다");
			toolTip1.SetToolTip(checkBox8, "체크하면 도시명, 도시아이콘 등 최대한 같은 크기로 표시함\n체크하지 않으면 지도의 축척에 맞춰서 크기를 표시함\n체크하지 않으면 그리기가 빨라집니다");
			toolTip1.SetToolTip(checkBox1, "인터넷 연결 여부를 지정\n체크하면 시작할 때 데이터업데이트, 항로공유가 가능하게 됩니다\n한국어판에서는 동작여부를 보장하지 않습니다");
			toolTip1.SetToolTip(checkBox2, "마우스의 앞/뒤 버튼으로 스킬/도구 창 열기");
			toolTip1.SetToolTip(checkBox6, "항로 공유를 사용하는 경우 체크하세요.\n인터넷으로 업데이트 정보 등을 받으려면 체크해야 합니다.");
			toolTip1.SetToolTip(checkBox9, "시작 시 인터넷에서 @Web 아이콘을 받아옵니다.\n받은 @Web 아이콘은 내 컴퓨터에 보존됩니다.\n시작시 매번 받을 필요가 없는 경우 체크를 해제하십시오.");
			toolTip1.SetToolTip(comboBox6, "도시 아이콘의 크기를 선택\n해안선이 아이콘에 가려지는 것이 싫은 경우 작은 아이콘 또는 아이콘 표시 안함을 선택");
			toolTip1.SetToolTip(comboBox7, "도시명 그리기 여부를 선택\n그리지 않더라도 도시 주변에 마우스를 가져가면 도시명 팝업이 뜨게 됩니다.");
			toolTip1.SetToolTip(comboBox8, "스크린샷 포맷을 선택\n초기값은 bmp");
			toolTip1.SetToolTip(checkBox4, "선박 건조 중이 아니어도 조선 카운터를 표시할지 설정");

			string str = "우클릭시의 동작을 선택\n";
			str += "체크함\n";
			str += "  우클릭으로 컨텍스트 메뉴를 열기\n";
			str += "  우클릭으로 도시 선택 가능\n";
			str += "  장소 표시 해제는 ESC 키로만\n";
			str += "체크안함\n";
			str += "  Ctrl+우클릭으로 컨텍스트 메뉴를 열기\n";
			str += "  우클릭으로 도시 선택 불가능\n";
			str += "  장소 표시 해제는 ESC 키 또는 다른 도시 선택\n";
			str += "초기값은 체크함";
			toolTip1.SetToolTip(checkBox10, str);
			toolTip1.SetToolTip(checkBox11, "즐겨찾기 항로도를 합성한 지도를 사용\n즐겨찾기 항로도 표시를 켜고 끌 때 사용합니다");
			toolTip1.SetToolTip(checkBox12, "창을 항상 맨 위에 표시");
			toolTip1.SetToolTip(checkBox13, "항로도, 나침반 각도선, 항로 예상선의 그리기 방법을 지정\n체크 시 안티앨리어싱 사용");
			toolTip1.SetToolTip(checkBox14, "가장 최근 항로도를 제외하고 반투명으로 그리기\n날짜, 재해 팝업도 반투명이 됩니다");
			toolTip1.SetToolTip(checkBox16, "@Web 아이콘을 그릴 때 같은 종류이고 거리가 가까우면 하나로 합침\n@Web 아이콘 표시가 좀 더 깔끔해집니다");

			toolTip1.SetToolTip(checkBox3, "화면캡처 방법을 지정\nWindows Vista 사용시 측량인식이 잘 되지 않을 경우 체크하십시오\nWindows7은 체크가 필요없습니다.");
			toolTip1.SetToolTip(checkBox5, "재해 팝업, 이자 경과 일수, 해역 변동 시스템용 로그 분석을 사용\n한국판 게임은 채팅 로그가 없어 기본으로 꺼져 있습니다\n이자·조선 카운터와 해역 변동은 지도 우클릭 메뉴로 직접 설정할 수 있습니다");
			toolTip1.SetToolTip(checkBox17, "캡처한 화면을 선수상의 오른쪽에 표시\n나침반 각도 분석 및 확인용\n일반적으로 체크할 필요가 없습니다.");
			toolTip1.SetToolTip(comboBox4, "화면캡처 간격을 선택\n짧은간격으로 캡처할수록 나침반의 각도변경에 대한 반응이 빨라지지만 CPU를 많이 사용합니다\nCPU가 감당할 수 있는 경우 0.5초에 1회 또는 그 이하를 선택해 주세요\n초기값은 1초에 1회");
			toolTip1.SetToolTip(textBox6, "TCP 서버가 사용하는 포트 번호를 지정\n특별히 변경할 필요는 없습니다");
			toolTip1.SetToolTip(checkBox7, "정보 창의 좌표계를 측량 좌표가 아닌 지도 좌표로 표시합니다\n개발 시 위치 취득용입니다");

			str = "표시할 최저 항해 일수를 지정\n";
			str += "이 설정은 최신 항로도에는 영향을 주지 않습니다\n";
			str += "좁은 범위의 항해시 항로도가 뒤죽박죽이 되는 현상을 줄여줍니다\n";
			str += "예를 들어 3으로 설정하면 항해 일수 2일 이하의 항로도는 그리지 않습니다\n";
			str += "0으로 설정하면 모든 항로도를 그립니다\n";
			str += "초기값은 0";
			toolTip1.SetToolTip(textBox8, str);

			toolTip1.SetToolTip(checkBox18, "즐겨찾기 항로도를 반투명으로 그리기");
			toolTip1.SetToolTip(checkBox19, "즐겨찾기 항로도의 재해 팝업도 그리기");
			str = "과거 항로도를 몇 개까지 목록에 저장할지 설정\n";
			str += "그리지 않으므로 CPU 부하가 낮아 많은 항로도를 보존해도 문제가 없습니다.\n";
			str += "초기값은 200";
			toolTip1.SetToolTip(textBox9, str);

			str = "항로도를 보관할 개수를 지정합니다\n";
			str += "보관 개수를 늘리면 그리기 부하가 커집니다\n";
			str += "바다에 나갈 때마다 항로도를 전체 삭제하는 분은 1 을 지정해 주십시오\n";
			str += "초기값은 20 입니다";
			toolTip1.SetToolTip(textBox3, str);

			// 설정 항목을 반영시킨다
			comboBox2.SelectedIndex = (int)m_setting.server;
			comboBox3.SelectedItem = GvoWorldInfo.GetCountryString(this.m_setting.country);
			comboBox1.SelectedIndex = (int)m_setting.map;
			comboBox5.SelectedIndex = (int)m_setting.tude_interval;
			comboBox6.SelectedIndex = (int)m_setting.map_icon;
			comboBox7.SelectedIndex = (int)m_setting.map_draw_names;
			comboBox8.SelectedIndex = (int)m_setting.ss_format;
			textBox1.Text = m_setting.share_group;
			textBox2.Text = m_setting.share_group_myname;
			textBox3.Text = m_setting.searoutes_group_max.ToString();
			textBox9.Text = m_setting.trash_searoutes_group_max.ToString();
			textBox8.Text = m_setting.minimum_draw_days.ToString();
			checkBox1.Checked = m_setting.connect_network;
			checkBox2.Checked = m_setting.hook_mouse;
			checkBox6.Checked = m_setting.is_share_routes;
			checkBox9.Checked = m_setting.connect_web_icon;
			checkBox10.Checked = m_setting.compatible_windows_rclick;
			checkBox11.Checked = m_setting.use_mixed_map;
			checkBox12.Checked = m_setting.window_top_most;
			checkBox13.Checked = m_setting.enable_line_antialias;
			checkBox14.Checked = m_setting.enable_sea_routes_aplha;
			checkBox16.Checked = m_setting.remove_near_web_icons;
			checkBox8.Checked = !m_setting.is_mixed_info_names;
			checkBox18.Checked = m_setting.enable_favorite_sea_routes_alpha;
			checkBox19.Checked = m_setting.draw_favorite_sea_routes_alpha_popup;
			checkBox4.Checked = m_setting.force_show_build_ship;
			checkBox7.Checked = m_setting.debug_flag_show_potision;
			checkBox15.Checked = m_setting.enable_dpi_scaling;
			init_name_font();

			if (m_setting.capture_interval == CaptureIntervalIndex.Per250ms) {
				comboBox4.SelectedIndex = 0;
			} else {
				comboBox4.SelectedIndex = (int)m_setting.capture_interval + 1;
			}
			checkBox3.Checked = m_setting.windows_vista_aero;
			checkBox5.Checked = m_setting.enable_analize_log_chat;
			checkBox17.Checked = m_setting.draw_capture_info;

			textBox6.Text = m_setting.port_index.ToString();
			try {
				string host_name = net_useful.GetHostName();
				textBox5.AppendText(host_name + "\n");
				IPAddress[] list = net_useful.GetLocalIpAddress_Ipv4();
				if ((list != null)
					&& (list.Length > 0)) {
					textBox5.AppendText(list[0].ToString());
				}
			} catch {
				textBox5.AppendText("PC명\n");
				textBox5.AppendText("IP 주소 취득에 실패");
			}

			// 모드설정
			if (m_setting.is_server_mode) {
				radioButton2.Checked = true;
			} else {
				radioButton1.Checked = true;
			}

			// 디바이스 정보
			textBox4.Lines = device_info.Split(new string[] { "\n", "\r\n" }, StringSplitOptions.None);

			// 버전정보
			label5.Text = def.WINDOW_TITLE;

			// 한국판에서 쓰지 않는 항목을 빼고, 화면 읽기·공유 설정을 넣는다
			init_korean();

			// 표시 항목 초기화
			init_draw_setting(page);

			// 유효, 무효 갱신
			update_gray_ctrl();

			// 초기 페이지
			listBox1.SelectedIndex = (int)index;

			// HP
			linkLabel1.Text = def.URL_HP;

			// 키할당
			m_key_assign_helper = new KeyAssiginSettingHelper(m_key_assign_list,
																		this, comboBox9, listView1, button3, button5, button6);
		}

		/*-------------------------------------------------------------------------
		 표시 항목 초기화
		---------------------------------------------------------------------------*/
		private void init_draw_setting(DrawSettingPage page) {
			// @Web icons
			{
				DrawSettingWebIcons flag = m_setting.draw_setting_web_icons;
				checkBox100.Checked = (flag & DrawSettingWebIcons.wind) != 0;
				checkBox101.Checked = (flag & DrawSettingWebIcons.accident_0) != 0;
				checkBox102.Checked = (flag & DrawSettingWebIcons.accident_1) != 0;
				checkBox103.Checked = (flag & DrawSettingWebIcons.accident_2) != 0;
				checkBox104.Checked = (flag & DrawSettingWebIcons.accident_3) != 0;
				checkBox105.Checked = (flag & DrawSettingWebIcons.accident_4) != 0;
			}
			// Memo icons
			{
				DrawSettingMemoIcons flag = m_setting.draw_setting_memo_icons;
				checkBox200.Checked = (flag & DrawSettingMemoIcons.wind) != 0;
				checkBox201.Checked = (flag & DrawSettingMemoIcons.memo_0) != 0;
				checkBox202.Checked = (flag & DrawSettingMemoIcons.memo_1) != 0;
				checkBox203.Checked = (flag & DrawSettingMemoIcons.memo_2) != 0;
				checkBox204.Checked = (flag & DrawSettingMemoIcons.memo_3) != 0;
				checkBox205.Checked = (flag & DrawSettingMemoIcons.memo_4) != 0;
				checkBox206.Checked = (flag & DrawSettingMemoIcons.memo_5) != 0;
				checkBox207.Checked = (flag & DrawSettingMemoIcons.memo_6) != 0;
				checkBox208.Checked = (flag & DrawSettingMemoIcons.memo_7) != 0;
				checkBox209.Checked = (flag & DrawSettingMemoIcons.memo_8) != 0;
				checkBox210.Checked = (flag & DrawSettingMemoIcons.memo_9) != 0;
				checkBox211.Checked = (flag & DrawSettingMemoIcons.memo_10) != 0;
				checkBox212.Checked = (flag & DrawSettingMemoIcons.memo_11) != 0;
			}
			// 재해
			{
				DrawSettingAccidents flag = m_setting.draw_setting_accidents;
				checkBox300.Checked = (flag & DrawSettingAccidents.accident_0) != 0;
				checkBox301.Checked = (flag & DrawSettingAccidents.accident_1) != 0;
				checkBox302.Checked = (flag & DrawSettingAccidents.accident_2) != 0;
				checkBox303.Checked = (flag & DrawSettingAccidents.accident_3) != 0;
				checkBox304.Checked = (flag & DrawSettingAccidents.accident_4) != 0;
				checkBox305.Checked = (flag & DrawSettingAccidents.accident_5) != 0;
				checkBox306.Checked = (flag & DrawSettingAccidents.accident_6) != 0;
				checkBox307.Checked = (flag & DrawSettingAccidents.accident_7) != 0;
				checkBox308.Checked = (flag & DrawSettingAccidents.accident_8) != 0;
				checkBox309.Checked = (flag & DrawSettingAccidents.accident_9) != 0;
				checkBox310.Checked = (flag & DrawSettingAccidents.accident_10) != 0;
			}
			// 예상선
			{
				DrawSettingMyShipAngle flag = m_setting.draw_setting_myship_angle;
				checkBox400.Checked = (flag & DrawSettingMyShipAngle.draw_0) != 0;
				checkBox401.Checked = m_setting.draw_setting_myship_angle_with_speed_pos;
				checkBox402.Checked = (flag & DrawSettingMyShipAngle.draw_1) != 0;
				checkBox403.Checked = m_setting.draw_setting_myship_expect_pos;
			}

			// 표시할 페이지 설정
			if ((int)page < 0) page = DrawSettingPage.WebIcons;
			if (page > DrawSettingPage.MyShipAngle) page = DrawSettingPage.MyShipAngle;
			tabControl1.SelectTab(Math.Max(0, (int)page - 1));		// @Web 아이콘 탭을 뺐으므로 한 칸씩 당긴다
		}

		/*-------------------------------------------------------------------------
		 목록 박스의 선택 내용이 변경되었다
		---------------------------------------------------------------------------*/
		private void listBox1_SelectedIndexChanged(object sender, EventArgs e) {
			// 아무래도 패널 순서가 일정하지 않은 것 같으므로
			// 직접 지정한다
			switch (listBox1.SelectedIndex) {
				case 0:	 // 기본설정
					panelManager1.SelectedPanel = managedPanel1;
					break;
				case 1:	 // 항로도설정
					panelManager1.SelectedPanel = managedPanel7;
					break;
				case 2:	 // 캡처, 로그분석
					panelManager1.SelectedPanel = managedPanel2;
					break;
				case 3:	 // 인터넷연결, 항로공유
					panelManager1.SelectedPanel = managedPanel3;
					break;
				case 4:	 // 표시항목
					panelManager1.SelectedPanel = managedPanel4;
					break;
				case 5:	 // 그 밖의 것
					panelManager1.SelectedPanel = managedPanel5;
					break;
				case 6:	 // 키보드할당
					panelManager1.SelectedPanel = managedPanel8;
					break;
				case 7:	 // 버전정보
					panelManager1.SelectedPanel = managedPanel6;
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 닫혔다
		---------------------------------------------------------------------------*/
		private void setting_form2_FormClosed(object sender, FormClosedEventArgs e) {
			m_setting.server = GvoWorldInfo.GetServerFromString(comboBox2.Text);
			m_setting.country = GvoWorldInfo.GetCountryFromString(comboBox3.Text);
			m_setting.map = MapIndex.Map1 + comboBox1.SelectedIndex;
			m_setting.map_icon = MapIcon.Big + comboBox6.SelectedIndex;
			m_setting.map_draw_names = MapDrawNames.Draw + comboBox7.SelectedIndex;
			m_setting.ss_format = SSFormat.Bmp + comboBox8.SelectedIndex;

			m_setting.tude_interval = TudeInterval.None + comboBox5.SelectedIndex;
			m_setting.share_group = textBox1.Text;
			m_setting.share_group_myname = textBox2.Text;
			m_setting.connect_network = checkBox1.Checked;
			m_setting.read_game_screen = m_read_screen.Checked;
			m_setting.show_toast = m_show_toast.Checked;
			m_setting.tax_rate = (m_tax_combo.SelectedIndex <= 0) ? -1 : GvoWorldInfo.TAX_RATES[m_tax_combo.SelectedIndex - 1];
			if (m_discord_form != null) {
				m_setting.discord_webhook = m_discord_form.Webhook;
				if (m_discord_form.UserId != "") m_setting.discord_user_id = m_discord_form.UserId;
				m_setting.discord_post_text = m_discord_form.PostText;
				m_setting.discord_send = m_discord_form.Send;
				m_setting.discord_receive = m_discord_form.Receive;
				m_setting.discord_auto = m_discord_form.Auto;
				// 주소가 맞고 면책 문구에 동의했을 때만 켠다
				bool is_ok = discord_share.IsWebhookUrl(m_discord_form.Webhook) && m_discord_form.Agree;
				if (m_discord_form.Enable && !is_ok) {
					MessageBox.Show(this, "디스코드 공유를 켜지 못했습니다.\n웹후크 주소(https://discord.com/api/webhooks/숫자/글자)를 넣고 안내문에 동의해야 합니다.", "디스코드 공유", MessageBoxButtons.OK, MessageBoxIcon.Warning);
				}
				m_setting.discord_enable = m_discord_form.Enable && is_ok;
			}
			m_setting.hook_mouse = checkBox2.Checked;
			m_setting.is_share_routes = checkBox6.Checked;
			m_setting.connect_web_icon = checkBox9.Checked;
			m_setting.compatible_windows_rclick = checkBox10.Checked;
			m_setting.use_mixed_map = checkBox11.Checked;
			m_setting.window_top_most = checkBox12.Checked;
			m_setting.enable_line_antialias = checkBox13.Checked;
			m_setting.enable_sea_routes_aplha = checkBox14.Checked;
			m_setting.remove_near_web_icons = checkBox16.Checked;
			m_setting.is_mixed_info_names = !checkBox8.Checked;
			m_setting.map_name_font = get_name_font();
			m_setting.map_name_size = (int)numericNameSize.Value;
			m_setting.map_name_zoom = (int)numericNameZoom.Value;
			m_setting.map_name_bold = checkBoxNameBold.Checked;
			m_setting.map_city_icon_size = (int)numericCityIconSize.Value;
			m_setting.enable_favorite_sea_routes_alpha = checkBox18.Checked;
			m_setting.draw_favorite_sea_routes_alpha_popup = checkBox19.Checked;
			m_setting.force_show_build_ship = checkBox4.Checked;
			m_setting.debug_flag_show_potision = checkBox7.Checked;
			m_setting.enable_dpi_scaling = checkBox15.Checked;

			m_setting.searoutes_group_max = Useful.ToInt32(textBox3.Text, -1);
			m_setting.trash_searoutes_group_max = Useful.ToInt32(textBox9.Text, -1);
			m_setting.minimum_draw_days = Useful.ToInt32(textBox8.Text, -1);

			m_setting.is_server_mode = radioButton2.Checked;
			m_setting.port_index = Useful.ToInt32(textBox6.Text, def.DEFALUT_PORT_INDEX);

			if (comboBox4.SelectedIndex == 0) {
				m_setting.capture_interval = CaptureIntervalIndex.Per250ms;
			} else {
				m_setting.capture_interval = CaptureIntervalIndex.Per500ms + (comboBox4.SelectedIndex - 1);
			}
			m_setting.windows_vista_aero = checkBox3.Checked;
			m_setting.enable_analize_log_chat = checkBox5.Checked;
			m_setting.draw_capture_info = checkBox17.Checked;

			// 표시 항목 저장
			save_draw_setting();

			// 키할당
			m_key_assign_list = m_key_assign_helper.List;
		}

		/*-------------------------------------------------------------------------
		 표시 항목 저장
		---------------------------------------------------------------------------*/
		private void save_draw_setting() {
			{
				DrawSettingWebIcons flag = 0;
				flag |= (checkBox100.Checked) ? DrawSettingWebIcons.wind : 0;
				flag |= (checkBox101.Checked) ? DrawSettingWebIcons.accident_0 : 0;
				flag |= (checkBox102.Checked) ? DrawSettingWebIcons.accident_1 : 0;
				flag |= (checkBox103.Checked) ? DrawSettingWebIcons.accident_2 : 0;
				flag |= (checkBox104.Checked) ? DrawSettingWebIcons.accident_3 : 0;
				flag |= (checkBox105.Checked) ? DrawSettingWebIcons.accident_4 : 0;
				m_setting.draw_setting_web_icons = flag;
			}
			{
				DrawSettingMemoIcons flag = 0;
				flag |= (checkBox200.Checked) ? DrawSettingMemoIcons.wind : 0;
				flag |= (checkBox201.Checked) ? DrawSettingMemoIcons.memo_0 : 0;
				flag |= (checkBox202.Checked) ? DrawSettingMemoIcons.memo_1 : 0;
				flag |= (checkBox203.Checked) ? DrawSettingMemoIcons.memo_2 : 0;
				flag |= (checkBox204.Checked) ? DrawSettingMemoIcons.memo_3 : 0;
				flag |= (checkBox205.Checked) ? DrawSettingMemoIcons.memo_4 : 0;
				flag |= (checkBox206.Checked) ? DrawSettingMemoIcons.memo_5 : 0;
				flag |= (checkBox207.Checked) ? DrawSettingMemoIcons.memo_6 : 0;
				flag |= (checkBox208.Checked) ? DrawSettingMemoIcons.memo_7 : 0;
				flag |= (checkBox209.Checked) ? DrawSettingMemoIcons.memo_8 : 0;
				flag |= (checkBox210.Checked) ? DrawSettingMemoIcons.memo_9 : 0;
				flag |= (checkBox211.Checked) ? DrawSettingMemoIcons.memo_10 : 0;
				flag |= (checkBox212.Checked) ? DrawSettingMemoIcons.memo_11 : 0;
				m_setting.draw_setting_memo_icons = flag;
			}
			{
				DrawSettingAccidents flag = 0;
				flag |= (checkBox300.Checked) ? DrawSettingAccidents.accident_0 : 0;
				flag |= (checkBox301.Checked) ? DrawSettingAccidents.accident_1 : 0;
				flag |= (checkBox302.Checked) ? DrawSettingAccidents.accident_2 : 0;
				flag |= (checkBox303.Checked) ? DrawSettingAccidents.accident_3 : 0;
				flag |= (checkBox304.Checked) ? DrawSettingAccidents.accident_4 : 0;
				flag |= (checkBox305.Checked) ? DrawSettingAccidents.accident_5 : 0;
				flag |= (checkBox306.Checked) ? DrawSettingAccidents.accident_6 : 0;
				flag |= (checkBox307.Checked) ? DrawSettingAccidents.accident_7 : 0;
				flag |= (checkBox308.Checked) ? DrawSettingAccidents.accident_8 : 0;
				flag |= (checkBox309.Checked) ? DrawSettingAccidents.accident_9 : 0;
				flag |= (checkBox310.Checked) ? DrawSettingAccidents.accident_10 : 0;
				m_setting.draw_setting_accidents = flag;
			}
			{
				DrawSettingMyShipAngle flag = 0;
				flag |= (checkBox400.Checked) ? DrawSettingMyShipAngle.draw_0 : 0;
				flag |= (checkBox402.Checked) ? DrawSettingMyShipAngle.draw_1 : 0;
				m_setting.draw_setting_myship_angle = flag;
				m_setting.draw_setting_myship_angle_with_speed_pos = checkBox401.Checked;
				m_setting.draw_setting_myship_expect_pos = checkBox403.Checked;
			}
		}

		/*-------------------------------------------------------------------------
		 유효, 무효 갱신
		---------------------------------------------------------------------------*/
		private void radioButton1_CheckedChanged(object sender, EventArgs e) {
			update_gray_ctrl();
		}
		private void radioButton2_CheckedChanged(object sender, EventArgs e) {
			update_gray_ctrl();
		}
		private void checkBox1_CheckedChanged(object sender, EventArgs e) {
			update_gray_ctrl();
		}
		private void checkBox6_CheckedChanged(object sender, EventArgs e) {
			update_gray_ctrl();
		}
		private void checkBox4_CheckedChanged(object sender, EventArgs e) {
			update_gray_ctrl();
		}
		private void checkBox15_CheckedChanged(object sender, EventArgs e) {
			update_gray_ctrl();
		}
		private void checkBox400_CheckedChanged(object sender, EventArgs e) {
			update_gray_ctrl();
		}

		/*-------------------------------------------------------------------------
		 회색 표시를 갱신한다
		---------------------------------------------------------------------------*/
		private void update_gray_ctrl() {
			// 항로공유
			if (checkBox1.Checked) {
				checkBox6.Enabled = true;
				checkBox9.Enabled = true;
			} else {
				checkBox6.Enabled = false;
				checkBox9.Enabled = false;
			}

			if (checkBox1.Checked && checkBox6.Checked) {
				textBox1.Enabled = true;
				textBox2.Enabled = true;
			} else {
				textBox1.Enabled = false;
				textBox2.Enabled = false;
			}

			// 모드
			if (radioButton1.Checked) {
				// 통상모드
				comboBox4.Enabled = true;
				checkBox3.Enabled = true;
				checkBox5.Enabled = true;
				checkBox17.Enabled = true;
				textBox6.Enabled = false;
			} else {
				// TCP서버모드
				comboBox4.Enabled = false;
				checkBox3.Enabled = false;
				checkBox5.Enabled = false;
				checkBox17.Enabled = false;
				textBox6.Enabled = true;
			}

			// 표시항목
			if (checkBox400.Checked) {
				checkBox401.Enabled = true;
				checkBox403.Enabled = true;
			} else {
				checkBox401.Enabled = false;
				checkBox403.Enabled = false;
			}
		}

		/*-------------------------------------------------------------------------
		 HP 를 연다
		---------------------------------------------------------------------------*/
		private void linkLabel1_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) {
			Process.Start(def.URL_HP);
			linkLabel1.LinkVisited = true;
		}

		/*-------------------------------------------------------------------------
		 HP 를 연다
		 대항해시대Online 툴 배포처
		---------------------------------------------------------------------------*/
		private void linkLabel2_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e) {
			Process.Start(def.URL_HP_ORIGINAL);
			linkLabel2.LinkVisited = true;
		}

		/*-------------------------------------------------------------------------
		 최신 버전 확인
		---------------------------------------------------------------------------*/
		private void button4_Click(object sender, EventArgs e) {
			Cursor = Cursors.WaitCursor;
			// 버전을 확인한다
			string[] data;
			update_checker.result result = update_checker.Check(out data);
			Cursor = Cursors.Default;

			switch (result) {
				case update_checker.result.updated: {
						// 업데이트되어 있다
						check_update_result dlg = new check_update_result(data);
						dlg.ShowDialog(this);
						dlg.Dispose();
					}
					break;
				case update_checker.result.latest:
					// 업데이트되어 있지 않다
					MessageBox.Show(this, "업데이트된 소프트웨어를 찾지 못했습니다. \n사용 중인 버전이 최신입니다. ", "업데이트 확인 결과", MessageBoxButtons.OK, MessageBoxIcon.Information);
					break;
				default:
					MessageBox.Show(this, "업데이트 정보를 가져오지 못했습니다. \n인터넷 연결을 확인해 주십시오. ", "업데이트 확인 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
					break;
			}
		}

		private void setting_form2_Load(object sender, EventArgs e) {

		}

		private void checkBox16_CheckedChanged(object sender, EventArgs e) {

		}

		private void toolTip1_Popup(object sender, PopupEventArgs e) {

		}

		private void groupBox11_Enter(object sender, EventArgs e) {

		}

		private void checkBox207_CheckedChanged(object sender, EventArgs e) {

		}
	}
}
