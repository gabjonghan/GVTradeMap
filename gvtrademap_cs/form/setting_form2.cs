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
			price = 9,			// 세계 화면·시세(OLD_PAGES)
			backup = 10,		// 기록 저장·가져오기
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
			tabControl1.SelectTab((SmokeTab >= 0) ? Math.Min(tabControl1.TabCount - 1, SmokeTab) : 0);		// 범례는 첫 탭(도시·장소)부터 보인다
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
			labelNameZoom.Text = "확대 시 최대 크기(%)";
			numericNameZoom.Minimum = 100;
			numericNameZoom.Maximum = 150;
			numericNameZoom.Value = Math.Max(100, Math.Min(150, m_setting.map_name_zoom_max));
			toolTip1.SetToolTip(numericNameZoom, "지도를 확대했을 때 이름이 어디까지 커지는지(설정한 글자 크기의 100~150%).\n100 이면 확대해도 커지지 않습니다.");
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
		private CheckBox[] m_toast_kinds = new CheckBox[8];		// 알림의 종류(toast_mask 의 비트 순서)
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
			place_update_controls();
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
			// 관세는 계산하지 않는다(사용자 결정 2026-12-26: 복잡하다. 있다는 것만 알린다)
			tax.Text = "시세는 게임 화면에서 인식한 가격 그대로 반영합니다. 관세가 적용됐는지는 판단하지 않습니다.";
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
			// 읽기 상태 줄은 뺐다(사용자 요청 2026-12-26: 읽은 것은 알림으로 뜬다)
			cap_parent.Controls.Add(read);
			flatten_capture_page(read, tax);
			if (read.Bottom + 10 > groupBox5.Height) groupBox5.Height = read.Bottom + 10;

			GroupBox share = new GroupBox();
			share.Text = "디스코드 공유 (동맹국, 시세, 폭락·폭등, 해역 변동)";
			share.SetBounds(groupBox9.Left, group_top, groupBox9.Width, 84);
			// 디스코드 설정은 단추로 따로 띄우지 않고 이 쪽에 바로 둔다(사용자 요청 2026-12-25)
			m_discord_form = new discord_form(m_setting, null, this.Font, groupBox9.Width - SystemInformation.VerticalScrollBarWidth - 40);
			m_discord_form.Embed();
			m_discord_form.Location = new Point(4, checkBox10.Top);
			share.Controls.Add(m_discord_form);
			parent.Controls.Add(share);
			share.Size = new Size(groupBox9.Width - SystemInformation.VerticalScrollBarWidth - 6, m_discord_form.Bottom + 8);
			groupBox9.Width = share.Width;
			ScrollableControl sc = parent as ScrollableControl;
			if (sc != null) sc.AutoScroll = true;		// 내용이 길어 쪽 안에서 스크롤한다
		}
		private discord_form m_discord_form;

		/*-------------------------------------------------------------------------
		 "게임 화면 자동 인식" 쪽(사용자 요청 2026-12-26: 상자를 없애고 한 줄씩 늘어놓는다. "캡처"라는 말은 쓰지 않는다)
		   인식 주기 / 자동 인식 켜기 + 무엇을 읽을지(동맹국, 시세, 폭락·폭등) / 알림 / 확인용 표시
		---------------------------------------------------------------------------*/
		private CheckBox m_show_hud = new CheckBox(), m_read_domain = new CheckBox(), m_read_price = new CheckBox(), m_read_state = new CheckBox(), m_read_build = new CheckBox(), m_read_sea = new CheckBox();
		private void flatten_capture_page(GroupBox read, Label tax) {
			int row = line_height();
			int pad = checkBox10.Left;
			int index = listBox1.Items.IndexOf("게임 화면 캡처");
			if (index >= 0) listBox1.Items[index] = "게임 화면 자동 인식";
			groupBox5.Text = "게임 화면 자동 인식";
			groupBox15.Visible = false;
			read.Visible = false;
			checkBox3.Visible = false;		// Windows Vista Aero(지금 Windows 에서는 쓸 일이 없다. 값은 그대로 둔다)

			int y = checkBox10.Top;
			Label interval = new Label();
			interval.Text = "인식 주기";
			interval.AutoSize = true;
			interval.Location = new Point(pad, y + 4);
			interval.Parent = groupBox5;
			comboBox4.Parent = groupBox5;
			comboBox4.Location = new Point(pad + interval.PreferredWidth + pad, y);
			y += row + row / 3;

			m_read_screen.Text = "게임 화면을 읽어 자동으로 반영";
			m_read_screen.Parent = groupBox5;
			m_read_screen.Location = new Point(pad, y);
			y += row;
			CheckBox[] kinds = new CheckBox[] { m_read_domain, m_read_price, m_read_state, m_read_sea, m_read_build };
			string[] kind_text = new string[] { "동맹국·내 나라", "교역소 시세 (구입·매각 창)", "폭락·폭등 (교역소 주인의 말), 남만무역 도시 상태 (무역 상인)", "해역 변동 (채팅 창의 글)", "조선 (주문하면 조선 카운터 시작, 배를 받으면 끝냄)" };
			bool[] kind_on = new bool[] { m_setting.read_domain, m_setting.read_price, m_setting.read_state, m_setting.read_sea, m_setting.read_build };
			for (int i = 0; i < kinds.Length; i++) {
				kinds[i].Text = kind_text[i];
				kinds[i].AutoSize = true;
				kinds[i].Checked = kind_on[i];
				kinds[i].Location = new Point(pad * 4, y);
				kinds[i].Parent = groupBox5;
				y += row;
			}
			m_show_hud.Text = "게임 창 위에 안내 띄우기 (다음 변침, 남은 거리, 도시의 시세)";
			m_show_hud.AutoSize = true;
			m_show_hud.Checked = m_setting.show_hud;
			m_show_hud.Location = new Point(pad, y + row / 3);
			m_show_hud.Parent = groupBox5;
			toolTip1.SetToolTip(m_show_hud, "게임 창마다 1P·2P 의 안내를 투명하게 띄웁니다. 마우스는 통과합니다\n자리는 메뉴 > 게임 창 위 안내 > 자리 옮기기에서 끌어서 바꿉니다\n게임에서 큰 창을 열면 그동안 감춥니다");
			y += row + row / 3;
			EventHandler gray = delegate { foreach (CheckBox c in kinds) c.Enabled = m_read_screen.Checked; };
			m_read_screen.CheckedChanged += gray;
			gray(null, null);
			y += row / 3;

			m_show_toast.Text = "읽거나 공유받은 것을 지도 아래에 알림으로 띄우기";
			m_show_toast.Parent = groupBox5;
			m_show_toast.Location = new Point(pad, y);
			y += row;
			// 무엇을 알릴지(사용자 요청 2026-12-26). 네 개씩 두 줄
			string[] toast_text = new string[] { "있는 곳", "동맹국", "시세", "폭락·폭등", "조선", "공유받은 것", "해역 변동", "전투" };
			int toast_w = 0;
			for (int i = 0; i < m_toast_kinds.Length; i++) {
				m_toast_kinds[i] = new CheckBox();
				m_toast_kinds[i].Text = toast_text[i];
				m_toast_kinds[i].AutoSize = true;
				m_toast_kinds[i].Checked = (m_setting.toast_mask & (1 << i)) != 0;
				m_toast_kinds[i].Parent = groupBox5;
				toast_w = Math.Max(toast_w, m_toast_kinds[i].PreferredSize.Width + pad * 2);
			}
			for (int i = 0; i < m_toast_kinds.Length; i++) m_toast_kinds[i].Location = new Point(pad * 4 + (i % 4) * toast_w, y + (i / 4) * row);
			y += row * 2;
			EventHandler toast_gray = delegate { foreach (CheckBox c in m_toast_kinds) c.Enabled = m_show_toast.Checked; };
			m_show_toast.CheckedChanged += toast_gray;
			toast_gray(null, null);
			checkBox17.Text = "인식한 화면 조각을 지도에 표시 (확인용)";
			checkBox17.Parent = groupBox5;
			checkBox17.AutoSize = true;
			checkBox17.Location = new Point(pad, y);
			y += row + row / 3;

			tax.Parent = groupBox5;
			tax.ForeColor = SystemColors.GrayText;
			tax.MaximumSize = new Size(groupBox5.Width - pad * 2, 0);
			tax.Location = new Point(pad, y);
			groupBox5.Height = Math.Max(groupBox5.Height, y + row * 2 + pad);
		}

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
			str += "초기값은 10000";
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
			// 옛 콤보(숨김)는 쓰지 않는다. 값은 범례가 다룬다. 새 값(도시만 = 5)은 옛 콤보에 없어 넣으면 예외가 난다
			comboBox6.SelectedIndex = Math.Min((int)m_setting.map_icon, comboBox6.Items.Count - 1);
			comboBox7.SelectedIndex = Math.Min((int)m_setting.map_draw_names, comboBox7.Items.Count - 1);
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

			// 기타 쪽을 정리한다
			tidy_other_page();
			// 기본 설정 쪽에 범례(표시 선택지)를 넣는다. "표시 항목" 쪽은 여기로 들어간다
			init_legend();
			split_basic_page();
			init_price_page();
			init_backup_page();
			// 쪽 이름과 같은 상자 제목은 지운다(사용자 요청 2026-12-26: 왼쪽 목록에 이미 있다)
			// 그 상자는 테두리도 없앤다(안에 상자가 또 있어 이중으로 보인다). 내용을 테두리 없는 패널로 옮긴다
			List<Control> outers = new List<Control>();
			foreach (Control panel in panelManager1.Controls) {
				foreach (Control c in panel.Controls) {
					if ((c is GroupBox) && listBox1.Items.Contains(c.Text)) outers.Add(c);
				}
			}
			foreach (Control box in outers) {
				Panel plain = new Panel();
				plain.Bounds = box.Bounds;
				plain.Anchor = box.Anchor;
				plain.Font = box.Font;
				plain.Parent = box.Parent;
				while (box.Controls.Count > 0) box.Controls[0].Parent = plain;
				box.Visible = false;
				if (box == groupBox1) m_basic_panel = plain;
			}
			merge_routes_and_other();

			// 초기 페이지(번호는 "표시 항목" 쪽이 있던 때의 것을 그대로 받는다)
			int old = Math.Max(0, Math.Min((int)index, OLD_PAGES.Length - 1));
			listBox1.SelectedIndex = OLD_PAGES[old];
			if (old == (int)tab_index.draw_flags) {
				tabControl1.SelectTab(Math.Min(tabControl1.TabCount - 1, Math.Max(0, (int)page - 1) + 2));
			} else {
				tabControl1.SelectTab(0);
			}

			if (SmokeTab >= 0) tabControl1.SelectTab(Math.Min(tabControl1.TabCount - 1, SmokeTab));
			init_apply_button();

			// HP
			init_version_page();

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
			// 쪽은 줄의 이름으로 고른다(줄을 넣고 빼도 어긋나지 않게)
			string name = (listBox1.SelectedIndex >= 0) ? listBox1.Items[listBox1.SelectedIndex].ToString() : "";
			switch (name) {
				case "기본 설정":
				case PAGE_MAP:
				case PAGE_PRICE:
				case PAGE_BACKUP:
					// 네 쪽은 같은 패널 위에 있고 상자만 바꿔 보인다
					panelManager1.SelectedPanel = managedPanel1;
					groupBox1.Visible = false;
					if (m_basic_panel != null) m_basic_panel.Visible = name == "기본 설정";
					groupBox4.Visible = name == PAGE_MAP;
					if (m_price_panel != null) m_price_panel.Visible = name == PAGE_PRICE;
					if (m_backup_panel != null) m_backup_panel.Visible = name == PAGE_BACKUP;
					if (m_legend_box != null) m_legend_box.Visible = name == PAGE_MAP;
					break;
				case "항로도 설정":
				case PAGE_ROUTES_OTHER:		panelManager1.SelectedPanel = managedPanel7;	break;
				case "게임 화면 캡처":
				case "게임 화면 자동 인식":	panelManager1.SelectedPanel = managedPanel2;	break;
				case "정보 공유":			panelManager1.SelectedPanel = managedPanel3;	break;
				case "기타":				panelManager1.SelectedPanel = managedPanel5;	break;
				case "키보드 할당":			panelManager1.SelectedPanel = managedPanel8;	break;
				case "버전 정보":			panelManager1.SelectedPanel = managedPanel6;	break;
			}
		}
		/*-------------------------------------------------------------------------
		 "항로도 설정"과 "기타"를 한 쪽으로 합친다(사용자 요청 2026-12-26). 자리는 기타가 있던 곳
		 항로도 쪽의 내용 아래에 기타 쪽의 내용을 옮겨 놓는다
		---------------------------------------------------------------------------*/
		private const string PAGE_ROUTES_OTHER = "항로도 및 기타 설정";
		private void merge_routes_and_other() {
			// 과거 항로도의 보존 수는 "항로도" 상자의 한 줄로 옮기고 그 상자는 없앤다(사용자 요청 2026-12-26)
			int step = label7.Top - label6.Top;
			label8.Parent = groupBox2;
			textBox9.Parent = groupBox2;
			label6.Text = "항로도 표시 수";		// 지도에 한꺼번에 그리는 항로도의 수(사용자 요청 2026-12-26: "보존 수"는 뜻이 다르다)
			label8.Text = "과거 항로도(숨김) 보존 수";
			label8.Location = new Point(label7.Left, label7.Top + step);
			textBox9.Location = new Point(textBox8.Left, textBox8.Top + step);
			textBox9.Size = textBox8.Size;
			checkBox14.Top += step;
			groupBox2.Height += step;
			groupBox19.Top += step;
			groupBox20.Visible = false;

			int bottom = 0, top = int.MaxValue;
			foreach (Control c in managedPanel7.Controls) {
				if (!is_shown(c)) continue;
				// 내용만큼만 높이를 잡는다(쪽 전체 높이로 잡혀 있다)
				int inner = 0;
				foreach (Control c2 in c.Controls) { if (is_shown(c2)) inner = Math.Max(inner, c2.Bottom); }
				if ((inner > 0) && (inner + 4 < c.Height)) c.Height = inner + 4;
				bottom = Math.Max(bottom, c.Bottom);
			}
			List<Control> others = new List<Control>();
			foreach (Control c in managedPanel5.Controls) {
				if (!is_shown(c)) continue;
				others.Add(c);
				top = Math.Min(top, c.Top);
			}
			// 기타의 것은 "기타" 상자로 감싼다
			GroupBox other_box = new GroupBox();
			other_box.Font = groupBox2.Font;
			other_box.Text = "기타";
			other_box.Parent = managedPanel7;
			other_box.Location = new Point(groupBox2.Left, bottom + 8);
			other_box.Width = groupBox2.Width;
			other_box.Anchor = groupBox2.Anchor;
			// 옮겨 온 패널째로 넣으면 위 여백이 겹쳐 넓어진다. 안의 것을 꺼내 제목 바로 아래부터 놓는다
			int head = line_height() + 2;
			int in_bottom = head;
			foreach (Control c in others) {
				List<Control> inner = new List<Control>();
				int inner_top = int.MaxValue;
				foreach (Control c2 in c.Controls) {
					if (!is_shown(c2)) continue;
					inner.Add(c2);
					inner_top = Math.Min(inner_top, c2.Top);
				}
				if (inner.Count == 0) {
					c.Parent = other_box;
					c.Location = new Point(Math.Max(4, c.Left - groupBox2.Left), in_bottom);
					in_bottom = c.Bottom;
					continue;
				}
				int base_y = in_bottom;
				foreach (Control c2 in inner) {
					int y = base_y + (c2.Top - inner_top);
					c2.Parent = other_box;
					c2.Location = new Point(c2.Left, y);
					in_bottom = Math.Max(in_bottom, c2.Bottom);
				}
				c.Visible = false;
			}
			other_box.Height = in_bottom + 6;
			int need = other_box.Bottom;
			int grow = need + 8 - panelManager1.Height;
			if (grow > 0) {
				this.Height += grow;
				panelManager1.Height += grow;
				listBox1.Height += grow;
			}
			listBox1.Items.Remove("항로도 설정");
			int at = listBox1.Items.IndexOf("기타");
			if (at >= 0) listBox1.Items[at] = PAGE_ROUTES_OTHER;
		}
		// 컨트롤을 보이게 해 두었는가. Visible 은 부모가 안 보이면(창을 띄우기 전, 고르지 않은 쪽) 늘 false 라 쓸 수 없다
		static private bool is_shown(Control c) {
			System.Reflection.MethodInfo m = typeof(Control).GetMethod("GetState", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			if (m == null) return true;
			return (bool)m.Invoke(c, new object[] { 2 });		// STATE_VISIBLE
		}
		private const string PAGE_MAP = "지도 설정 및 범례";
		private GroupBox m_map_box;
		static public int SmokeTab = -1;		// 화면 확인용: 범례의 이 탭을 연다("--show-linked 설정:4,탭 번호")
		private Panel m_basic_panel;		// 기본 설정 쪽의 내용(테두리 없는 패널)
		/*-------------------------------------------------------------------------
		 기본 설정 쪽을 둘로 나눈다(사용자 요청 2026-12-26: 내용이 너무 많다)
		   기본 설정: 서버·국가 + 고급 설정(위도·경도선, 스크린샷, 이름의 글꼴·크기, 도시 기호)
		   지도 설정: 지도 그림 고르기 + 범례(그 지도에 무엇을 그릴지. 함께 고른다)
		---------------------------------------------------------------------------*/
		// 캐릭터: 지금 자리에 있는 둘을 보이고, 고치는 것은 캐릭터 창(char_form)에서 한다(사용자 요청 2026-12-31)
		public readonly int[] PickedChars = new int[2];		// 주·부로 고른 캐릭터의 번호
		public MethodInvoker Chars;		// 캐릭터 창을 연다(메인 창이 넣는다)
		private void init_char_rows() {
			int row = line_height(), pad = checkBox10.Left;
			comboBox2.Visible = comboBox3.Visible = false;
			groupBox3.Text = "캐릭터";
			groupBox3.Width = groupBox1.Width - groupBox3.Left * 2;
			int left = pad + TextRenderer.MeasureText("주 캐릭터 (1P)  ", groupBox3.Font).Width, y = row;
			ComboBox[] box = new ComboBox[2];
			for (int i = 0; i < 2; i++) {
				Label name = new Label();
				name.AutoSize = true;
				name.Text = (i == 0) ? "주 캐릭터 (1P)" : "부 캐릭터 (2P)";
				name.Parent = groupBox3;
				box[i] = new ComboBox();
				box[i].DropDownStyle = ComboBoxStyle.DropDownList;
				box[i].Parent = groupBox3;
				box[i].SetBounds(left, y, groupBox3.Width - left - pad, box[i].Height);
				name.Location = new Point(pad, y + (box[i].Height - name.PreferredSize.Height) / 2);
				toolTip1.SetToolTip(box[i], "게임을 켜면 먼저 켠 창이 1P 이고, 캐릭터는 게임에서 읽은 이름으로 저절로 바뀝니다.\n게임 창에서 이름을 읽고 있는 동안에는 고를 수 없습니다");
				y += box[i].Height + row / 4;
			}
			bool is_filling = false;
			MethodInvoker fill = delegate {
				char_list chars = char_list.Instance;
				is_filling = true;
				for (int i = 0; i < 2; i++) {
					if (chars.Get(PickedChars[i]) == null) PickedChars[i] = chars[i].id;
					box[i].Items.Clear();
					foreach (char_profile p in chars.List) box[i].Items.Add(p.FullName);
					box[i].SelectedIndex = chars.List.IndexOf(chars.Get(PickedChars[i]));
					box[i].Enabled = !chars.IsRead[i];
				}
				is_filling = false;
			};
			for (int i = 0; i < 2; i++) {
				int slot = i;
				PickedChars[i] = char_list.Instance[i].id;
				box[i].SelectedIndexChanged += delegate {
					if (is_filling || (box[slot].SelectedIndex < 0)) return;
					int id = char_list.Instance.List[box[slot].SelectedIndex].id;
					if (PickedChars[1 - slot] == id) PickedChars[1 - slot] = PickedChars[slot];		// 같은 캐릭터를 두 자리에 둘 수 없다
					PickedChars[slot] = id;
					fill();
				};
			}
			fill();
			Button open = new Button();
			open.Text = "캐릭터 전체 설정...";
			open.AutoSize = true;
			open.Location = new Point(left, y);
			open.Parent = groupBox3;
			open.Click += delegate { if (Chars != null) { Chars(); fill(); } };
			// 1P·2P 바꾸기(사용자 요청 2027-01-01). 누르는 즉시 바뀐다
			m_swap_button = new Button();
			m_swap_button.Text = "1P·2P 바꾸기";
			m_swap_button.AutoSize = true;
			m_swap_button.Location = new Point(left + open.PreferredSize.Width + row / 2, y);
			m_swap_button.Parent = groupBox3;
			toolTip1.SetToolTip(m_swap_button, "두 번째로 켠 게임 창을 1P 로 합니다. 누르면 바로 바뀌고, 다시 누르면 되돌아갑니다");
			m_swap_button.Click += delegate {
				if (m_swap == null) return;
				m_swap();
				for (int i = 0; i < 2; i++) PickedChars[i] = char_list.Instance[i].id;
				fill();
			};
			groupBox3.Height = y + open.PreferredSize.Height + row / 2;
		}
		private Button m_swap_button;
		private MethodInvoker m_swap;
		public void SetSwap(bool can_swap, MethodInvoker swap) {
			m_swap = swap;
			m_swap_button.Enabled = can_swap;
			if (!can_swap) m_swap_button.Text += " (게임 창이 둘일 때)";
		}
		private void split_basic_page() {
			Point left = groupBox3.Location, right = groupBox7.Location;
			int gap = groupBox8.Top - groupBox7.Bottom;
			int row = line_height();

			// --- 지도 설정: 지도 고르기 + 범례(그 지도에 무엇을 그릴지)
			groupBox4.Parent = managedPanel1;
			groupBox4.Location = groupBox1.Location;
			groupBox4.Height = comboBox1.Bottom + comboBox1.Top / 2;
			groupBox4.Visible = false;
			m_legend_box.Location = new Point(groupBox1.Left, groupBox4.Bottom + gap);
			m_legend_box.Visible = false;

			// --- 기본 설정: 서버·국가, 그 아래에 잘 쓰지 않는 것을 "고급 설정"으로 모은다
			init_char_rows();
			m_map_box = new GroupBox();		// 고급 설정 상자
			m_map_box.Font = groupBox1.Font;
			m_map_box.Text = "고급 설정";
			m_map_box.Parent = groupBox1;
			m_map_box.Location = new Point(left.X, groupBox3.Bottom + gap);
			m_map_box.Width = groupBox1.Width - left.X * 2;
			foreach (Control c in new Control[] { groupBox7, groupBox8, groupBoxName, groupBoxCityIcon }) c.Parent = m_map_box;
			checkBox8.Visible = false;		// "배율에 따른 글꼴 조정 안 함"은 없앴다(늘 조정 안 함)
			int x2 = right.X - left.X;
			groupBox7.Location = new Point(left.X, left.Y);
			groupBox8.Location = new Point(left.X, groupBox7.Bottom + gap);
			groupBoxName.Location = new Point(x2, left.Y);
			groupBoxCityIcon.Location = new Point(x2, groupBoxName.Bottom + gap);
			int w2 = Math.Min(Math.Max(groupBoxName.Width, groupBoxCityIcon.Width), m_map_box.Width - x2 - left.X);
			groupBoxName.Width = groupBoxCityIcon.Width = w2;
			m_map_box.Height = Math.Max(groupBoxCityIcon.Bottom, groupBox8.Bottom) + left.X;
			groupBox1.Height = Math.Max(groupBox1.Height, m_map_box.Bottom + left.X);

			// 두 쪽 가운데 긴 쪽만큼 창을 키운다
			int need = Math.Max(groupBox1.Bottom, m_legend_box.Top + m_legend_box.Height) + groupBox1.Top;
			int grow = need - panelManager1.Height;
			if (grow > 0) {
				this.Height += grow;
				panelManager1.Height += grow;
				listBox1.Height += grow;
			}
			listBox1.Items.Insert(listBox1.Items.IndexOf("기본 설정") + 1, PAGE_MAP);
		}
		/*-------------------------------------------------------------------------
		 세계 화면·시세(사용자 요청 2026-12-30: 세계 화면에 보일 개수와 시세의 기준을 설정 창 한 쪽에서 고친다)
		---------------------------------------------------------------------------*/
		private const string PAGE_PRICE = "세계 화면·시세";
		private Panel m_price_panel;
		private watch_option_box m_watch_options;
		private void init_price_page() {
			int row = line_height(), pad = checkBox10.Left, gap = groupBox1.Top;
			m_price_panel = new Panel();
			m_price_panel.Font = groupBox1.Font;
			m_price_panel.Bounds = groupBox1.Bounds;
			m_price_panel.Parent = managedPanel1;
			m_price_panel.Visible = false;

			GroupBox world = new GroupBox();
			world.Text = "왼쪽 창의 세계 화면에 보일 개수";
			world.Parent = m_price_panel;
			world.Width = m_price_panel.Width;
			NumericUpDown[] nums = new NumericUpDown[] { m_world_top, m_world_state, m_world_buy };
			string[] texts = new string[] { "곳까지 품목마다 비싼 도시 (비싸게 팔 곳)", "줄까지 폭락·폭등 (넘으면 \"더 보기\")", "줄까지 싸게 살 곳 (넘으면 \"더 보기\")" };
			int[] max = new int[] { 10, 30, 50 };
			int[] now = new int[] { m_setting.world_top, m_setting.world_state_rows, m_setting.world_buy_rows };
			int y = row + row / 4;
			for (int i = 0; i < nums.Length; i++) {
				nums[i].Minimum = 1;
				nums[i].Maximum = max[i];
				nums[i].Value = now[i];
				nums[i].Bounds = new Rectangle(pad, y, row * 5 / 2, row);
				nums[i].Parent = world;
				Label name = new Label();
				name.Text = texts[i];
				name.AutoSize = true;
				name.Location = new Point(nums[i].Right + 4, y + 3);
				name.Parent = world;
				y += row + row / 5;
			}
			world.Height = y + pad / 2;
			y = world.Bottom + gap;

			if (watch_prices.Instance != null) {
				m_watch_options = new watch_option_box(watch_prices.Instance, m_price_panel.Width, Useful.GetSystemDpiRatio() * 0.82f);
				m_watch_options.Location = new Point(0, y);
				m_watch_options.Parent = m_price_panel;
				y = m_watch_options.Bottom + gap;
				Button items = new Button();
				items.Text = "관심 품목 고르기...";
				items.AutoSize = true;
				items.Location = new Point(0, y);
				items.Parent = m_price_panel;
				items.Click += delegate { watch_items_form.Show(this, watch_prices.Instance.Db, watch_prices.Instance, -1); };
				y = items.Bottom;
			}
			m_price_panel.Height = y;
			int grow = m_price_panel.Bottom + gap - panelManager1.Height;
			if (grow > 0) {
				this.Height += grow;
				panelManager1.Height += grow;
				listBox1.Height += grow;
			}
			listBox1.Items.Insert(listBox1.Items.IndexOf(PAGE_MAP) + 1, PAGE_PRICE);
		}
		/*-------------------------------------------------------------------------
		 "기록 저장·가져오기" 쪽(사용자 결정 2026-12-31: 메뉴가 아니라 설정 창 안에 둔다). 일은 메인 창이 한다
		---------------------------------------------------------------------------*/
		private const string PAGE_BACKUP = "기록 저장·가져오기";
		private Panel m_backup_panel;
		public Func<string> Export, Import;
		private void init_backup_page() {
			int row = line_height(), pad = checkBox10.Left, y = row + row / 3;
			m_backup_panel = new Panel();
			m_backup_panel.Font = groupBox1.Font;
			m_backup_panel.Bounds = groupBox1.Bounds;
			m_backup_panel.Parent = managedPanel1;
			m_backup_panel.Visible = false;
			GroupBox box = new GroupBox();
			box.Text = PAGE_BACKUP;
			box.Width = m_backup_panel.Width;
			box.Parent = m_backup_panel;
			Label result = new Label();
			string[] names = new string[] { "내보내기 (한 파일로 저장)...", "가져오기..." };
			string[] abouts = new string[] { "끝낸 발견물·퀘스트, 항로도, 항해 계획, 시세, 메모, 설정을 골라 zip 파일 하나로 저장합니다.\n디스코드 웹훅 주소와 공유용 ID는 넣지 않습니다.",
				"저장해 둔 파일에서 고른 것만 가져옵니다. 끝낸 것은 지금 것에 더하거나 바꿀 수 있습니다.\n그 밖의 것을 가져오면 프로그램을 다시 켭니다. 바꾸기 전의 것은 temp\\backup 폴더에 남습니다." };
			for (int i = 0; i < 2; i++) {
				bool is_export = i == 0;
				Button b = new Button();
				b.Text = names[i];
				b.Bounds = new Rectangle(pad, y, row * 9, row + row / 4);
				b.Parent = box;
				y = b.Bottom + row / 4;
				Label about = new Label();
				about.Text = abouts[i];
				about.AutoSize = true;
				about.ForeColor = SystemColors.GrayText;
				about.MaximumSize = new Size(box.Width - pad * 2, 0);
				about.Location = new Point(pad, y);
				about.Parent = box;
				y += about.PreferredHeight + row * 2 / 3;
				b.Click += delegate {
					Func<string> proc = is_export ? Export : Import;
					string text = (proc != null) ? proc() : null;
					if (text != null) result.Text = text;
					if (gvtrademap_cs_form.IsRestartRequested) DialogResult = DialogResult.Cancel;
				};
			}
			result.AutoSize = true;
			result.MaximumSize = new Size(box.Width - pad * 2, 0);
			result.Location = new Point(pad, y);
			result.Parent = box;
			box.Height = y + row * 3;
			m_backup_panel.Height = Math.Max(m_backup_panel.Height, box.Height);
			listBox1.Items.Insert(listBox1.Items.IndexOf("버전 정보"), PAGE_BACKUP);
		}
		// 옛 쪽 번호(0 기본, 1 항로도, 2 캡처, 3 공유, 4 표시 항목, 5 기타, 6 키보드, 7 버전) → 지금 목록의 줄
		static private readonly int[] OLD_PAGES = new int[] { 0, 5, 3, 4, 1, 5, 6, 8, 1, 2, 7 };		// 8 은 지도 설정(화면 확인용), 9 는 세계 화면·시세, 10 은 기록 저장·가져오기

		/*-------------------------------------------------------------------------
		 범례(사용자 결정 2026-12-26, 정리안의 대안 F)
		 기본 설정 쪽에 지도에 그리는 것을 기호 그림과 함께 늘어놓고, 그 줄의 체크가 곧 표시 여부다
		 도시·장소와 발견물·퀘스트의 체크는 지금 고른 지도 그림의 것으로 기억한다(GlobalSettings.GetMapView)
		 "지도 그림에 이름·기호가 있음"을 켜면 그 둘을 모두 끈 것이 기본값이다
		---------------------------------------------------------------------------*/
		static public game_info GameInfo;		// 발견물·퀘스트의 분류(메인 창이 넣어 둔다)
		private GroupBox m_legend_box;
		private CheckBox m_has_names = new CheckBox();
		private CheckBox m_icon_city = new CheckBox(), m_icon_shore = new CheckBox(), m_icon_land = new CheckBox(), m_icon_big = new CheckBox(), m_big_badge = new CheckBox(), m_flag_icon = new CheckBox();
		private CheckBox m_name_city = new CheckBox(), m_name_shore = new CheckBox(), m_name_land = new CheckBox(), m_name_sea = new CheckBox();
		private CheckBox m_links = new CheckBox(), m_hide_done = new CheckBox();
		private CheckBox m_all_routes = new CheckBox(), m_all_memo = new CheckBox(), m_all_accident = new CheckBox(), m_all_angle = new CheckBox(), m_show_where = new CheckBox(), m_show_interest = new CheckBox();
		private Dictionary<string, CheckBox> m_category_checks = new Dictionary<string, CheckBox>();
		private int m_legend_map = -1;
		private bool m_is_legend_updating;

		private Button m_route_color = new Button();			// 추천 항로의 색(그림으로 미리 보인다)
		private NumericUpDown m_route_clear = new NumericUpDown();	// 투명도 %
		private int m_route_rgb;
		private NumericUpDown m_world_top = new NumericUpDown(), m_world_state = new NumericUpDown(), m_world_buy = new NumericUpDown();	// 세계 화면에 보일 개수
		private void init_legend() {
			int row = line_height();
			int pad = checkBox10.Left;
			int img = Math.Max(12, row * 2 / 3);

			// 옛 콤보(아이콘 크기·명칭)는 범례의 체크로 바뀌었다
			comboBox6.Visible = false;
			comboBox7.Visible = false;
			checkBox8.Top = comboBox6.Top;

			m_legend_box = new GroupBox();
			m_legend_box.Font = groupBox1.Font;
			m_legend_box.Parent = managedPanel1;
			m_legend_box.Location = new Point(groupBox1.Left, groupBox1.Bottom + groupBox1.Top);
			m_legend_box.Width = groupBox1.Width;

			m_has_names.Text = "이 지도 그림에 이름·기호가 이미 있음 (도시·이름·발견물을 모두 끕니다)";
			m_has_names.AutoSize = true;
			m_has_names.Location = new Point(pad, checkBox10.Top);
			m_has_names.Parent = m_legend_box;
			toolTip1.SetToolTip(m_has_names, "이름이나 기호가 그려진 지도 그림(지도2, 직접 넣은 지도)을 쓸 때 켭니다.\n도시·장소·이름·발견물을 모두 끈 상태가 되고, 필요한 것만 다시 켜면 됩니다.\n이 체크와 아래 두 탭(도시·장소, 발견물·퀘스트)은 지도 그림마다 따로 기억합니다.");

			// "표시 항목"의 탭(메모 아이콘, 재해, 항로 예상선)을 가져오고 앞에 두 탭, 뒤에 한 탭을 더한다
			tabControl1.Parent = m_legend_box;
			tabControl1.Location = new Point(pad, m_has_names.Top + row + row / 4);
			// 도시·장소 탭이 가장 길다(8 줄). 그만큼 아래로 늘린다
			tabControl1.Height = Math.Max(tabControl1.Height, row * 11 + pad * 3);
			TabPage place = new TabPage("도시·장소");
			TabPage found = new TabPage("발견물·퀘스트");
			TabPage etc = new TabPage("항로·그 밖");
			foreach (TabPage t in new TabPage[] { place, found, etc }) {
				t.UseVisualStyleBackColor = true;
				t.Font = tabPage2.Font;
			}
			// 끼워 넣기(Insert)는 창이 만들어지기 전에는 듣지 않는다. 비우고 순서대로 다시 넣는다
			List<TabPage> old_pages = new List<TabPage>();
			foreach (TabPage t in tabControl1.TabPages) old_pages.Add(t);
			tabControl1.TabPages.Clear();
			tabControl1.TabPages.Add(place);
			tabControl1.TabPages.Add(found);
			foreach (TabPage t in old_pages) tabControl1.TabPages.Add(t);
			tabControl1.TabPages.Add(etc);
			m_legend_box.Height = tabControl1.Bottom + pad;

			// 탭 이름 앞의 그림(메모 아이콘 탭처럼): 도시·장소는 조합 도시 기호, 발견물·퀘스트는 재조사 보상의 점
			using (Bitmap src = gvtrademap_cs_form.create_legend_image(null, Color.FromArgb(255, 222, 50, 43), 2)) {
				imageList1.Images.Add(new Bitmap(src, imageList1.ImageSize));
				place.ImageIndex = imageList1.Images.Count - 1;
			}
			if (GameInfo != null) {
				game_info.category mark = null;
				foreach (game_info.category c in GameInfo.categories) {
					if (c.map_count <= 0) continue;
					if (mark == null) mark = c;
					if (c.name.Contains("재조사")) { mark = c; break; }
				}
				if (mark != null) {
					using (Bitmap src = gvtrademap_cs_form.create_legend_image(game_info.GetShapePoints(GameInfo.GetShape(mark)), GameInfo.GetColor(mark), 0)) {
						imageList1.Images.Add(new Bitmap(src, imageList1.ImageSize));
						found.ImageIndex = imageList1.Images.Count - 1;
					}
				}
			}

			// --- 도시·장소
			Color red = Color.FromArgb(255, 222, 50, 43);
			Color blue = Color.FromArgb(255, 40, 110, 200);
			Color pink = Color.FromArgb(255, 240, 50, 220);
			Color green = Color.FromArgb(255, 20, 140, 40);
			PointF[] rect = gvtrademap_cs_form.RECT_POINTS, small = gvtrademap_cs_form.SMALL_RECT_POINTS;
			int y = pad;
			// 줄마다 "기호"와 "이름"을 따로 켜고 끈다(사용자 요청 2026-12-26: 한 상자로는 무엇을 끄는지 알 수 없다)
			FlowLayoutPanel line = add_place_line(place, m_icon_city, m_name_city, "도시", pad, y, img);
			add_legend_symbol(line, null, red, 3, "본거지", img);
			add_legend_symbol(line, null, red, 2, "조합 도시", img);
			add_legend_symbol(line, rect, red, 0, "도시", img);
			y += row;
			line = add_place_line(place, null, null, "", pad, y, img);
			add_legend_symbol(line, rect, blue, 0, "이슬람권", img);
			add_legend_symbol(line, small, pink, 0, "내륙", img);
			y += row;
			line = add_place_line(place, null, null, "", pad, y, img);
			add_legend_symbol(line, small, green, 0, "개척도시", img);
			add_legend_symbol(line, small, Color.FromArgb(255, 245, 245, 245), 0, "보급항", img);
			y += row;
			line = add_place_line(place, m_icon_shore, m_name_shore, "상륙지·교외", pad, y, img);
			add_legend_symbol(line, null, Color.FromArgb(255, 0, 230, 240), 1, "상륙지", img);
			add_legend_symbol(line, null, Color.FromArgb(255, 255, 160, 20), 1, "교외", img);
			y += row;
			line = add_place_line(place, m_icon_land, m_name_land, "2차 필드·농장", pad, y, img);
			add_legend_symbol(line, null, pink, 1, "2차 필드", img);
			add_legend_symbol(line, null, green, 1, "개인 농장", img);
			y += row;
			line = add_place_line(place, m_icon_sea, m_name_sea, "해역", pad, y, img);
			// 해역의 기호는 풍향 화살표다. 글로 쓰지 않고 그림으로 보인다(사용자 요청 2026-12-26)
			PictureBox wind_pic = new PictureBox();
			wind_pic.SizeMode = PictureBoxSizeMode.Zoom;		// 배율이 다른 모니터에서 그림이 잘리지 않게
			wind_pic.Image = new Bitmap(imageList1.Images[4], img, img);
			wind_pic.Size = new Size(img, img);
			wind_pic.Margin = new Padding(img / 2, 2, 0, 0);
			Label wind_note = new Label();
			wind_note.Text = "풍향";
			wind_note.AutoSize = true;
			wind_note.Margin = new Padding(1, 2, 0, 0);
			line.Controls.Add(wind_pic);
			line.Controls.Add(wind_note);
			y += row + row / 3;
			// "큰 기호로" 체크 상자는 두지 않는다: 큰 기호와 작은 기호가 같은 그림이 된 뒤로(2026-12) 켜도 달라지는 것이 없었다(사용자 지적 2026-12-26)
			line = add_legend_line(place, m_links, "장소 연결선 (교외, 내륙)", pad, y, img);
			y += row;
			line = add_legend_line(place, m_flag_icon, "도시 기호를 동맹국 국기로", pad, y, img);
			m_flag_icon.Checked = m_setting.map_flag_icon;
			toolTip1.SetToolTip(m_flag_icon, "큰 국기에 노란 테두리는 본거지, 가운데 크기는 조합 도시입니다.\n아래 파란 줄은 이슬람권입니다. 무소속과 플레이어 나라가 아닌 곳은 종전 기호입니다.");
			// 한꺼번에 켜고 끄는 단추(사용자 요청 2026-12-26)
			y += row + row / 3;
			Button all_on = new Button(), all_off = new Button();
			all_on.Text = "모두 켜기";
			all_off.Text = "모두 끄기";
			foreach (Button bt in new Button[] { all_on, all_off }) {
				bt.AutoSize = true;
				bt.Parent = place;
			}
			all_on.Location = new Point(pad, y);
			all_off.Location = new Point(all_on.Right + pad, y);
			EventHandler set_all = delegate(object sender, EventArgs e) {
				bool on = sender == all_on;
				foreach (CheckBox c in new CheckBox[] { m_icon_city, m_icon_shore, m_icon_land, m_icon_sea, m_name_city, m_name_shore, m_name_land, m_name_sea }) c.Checked = on;
			};
			all_on.Click += set_all;
			all_off.Click += set_all;
			toolTip1.SetToolTip(m_icon_city, "도시 기호. 모양은 종류, 색은 문화권입니다.\n기호를 꺼도 그 자리를 누르면 도시 창이 열립니다.");
			toolTip1.SetToolTip(m_icon_big, "75% 이상으로 확대했을 때 도시·장소의 기호를 큰 그림으로 그립니다");

			// --- 발견물·퀘스트
			if (GameInfo != null) {
				int n = 0;
				int col_w = (tabControl1.Width - pad * 3) / 3;
				foreach (game_info.category c in GameInfo.categories) {
					if (c.map_count <= 0) continue;
					CheckBox box = new CheckBox();
					box.Text = c.name + "  " + c.map_count.ToString();
					box.AutoSize = true;
					using (Bitmap src = gvtrademap_cs_form.create_legend_image(game_info.GetShapePoints(GameInfo.GetShape(c)), GameInfo.GetColor(c), 0)) {
						box.Image = new Bitmap(src, img, img);
					}
					box.ImageAlign = ContentAlignment.MiddleLeft;
					box.TextImageRelation = TextImageRelation.ImageBeforeText;
					box.Location = new Point(pad + (n % 3) * col_w, pad + (n / 3) * row);
					box.Checked = c.visible;
					box.Parent = found;
					m_category_checks[c.name] = box;
					n++;
				}
				m_hide_done.Text = "끝낸 것은 숨기기";
				m_hide_done.AutoSize = true;
				m_hide_done.Location = new Point(pad, pad + ((n + 2) / 3) * row + row / 3);
				m_hide_done.Checked = GameInfo.HideDone;
				m_hide_done.Parent = found;
				// 200% 이상에서 점을 글자 배지로 키우는 것은 고를 수 있게 한다(사용자 지적 2026-12-26: 설정과 상관없이 커졌다)
				m_big_badge.Text = "크게 확대하면(200% 이상) 글자가 적힌 큰 점으로";
				m_big_badge.AutoSize = true;
				m_big_badge.Location = new Point(pad, m_hide_done.Top + row);
				m_big_badge.Checked = m_setting.map_big_badge;
				m_big_badge.Parent = found;
				Button found_on = new Button(), found_off = new Button();
				found_on.Text = "모두 켜기";
				found_off.Text = "모두 끄기";
				foreach (Button bt in new Button[] { found_on, found_off }) {
					bt.AutoSize = true;
					bt.Parent = found;
				}
				found_on.Location = new Point(pad, m_big_badge.Top + row + row / 3);
				found_off.Location = new Point(found_on.Right + pad, found_on.Top);
				EventHandler found_all = delegate(object sender, EventArgs e) {
					bool on = sender == found_on;
					foreach (KeyValuePair<string, CheckBox> k in m_category_checks) k.Value.Checked = on;
				};
				found_on.Click += found_all;
				found_off.Click += found_all;
			}

			// --- 항로·그 밖(표시 메뉴에도 있는 것. 지도와 상관없이 하나다)
			CheckBox[] all = new CheckBox[] { m_all_routes, m_all_accident, m_all_memo, m_all_angle };
			string[] all_text = new string[] { "항로선", "재해", "메모 아이콘", "나침반 각도선·진로 예상선" };
			// "항로 예상선" 탭의 것도 여기에 둔다(사용자 요청 2026-12-26: 두 탭을 하나로).
			// 예상선의 종류는 "나침반 각도선·진로 예상선" 바로 아래에 들여 쓴다. 한 줄에 하나씩 세로로 놓는다
			List<Control> predict = new List<Control>();
			foreach (Control c in tabPage4.Controls) predict.Add(c);
			predict.Sort(delegate(Control c1, Control c2) { return (c1.Left != c2.Left) ? c1.Left.CompareTo(c2.Left) : c1.Top.CompareTo(c2.Top); });
			int etc_y = pad;
			for (int i = 0; i < all.Length; i++) {
				all[i].Text = all_text[i];
				all[i].AutoSize = true;
				all[i].Location = new Point(pad, etc_y);
				all[i].Parent = etc;
				etc_y += row;
				if (all[i] != m_all_angle) continue;
				foreach (Control c in predict) {
					c.Parent = etc;
					c.AutoSize = true;
					c.Anchor = AnchorStyles.Top | AnchorStyles.Left;
					c.Location = new Point(pad * 4, etc_y);
					// 다른 줄과 같은 간격으로 놓는다(사용자 요청 2026-12-26). 그림이 붙은 상자는 저절로 높아지므로 높이를 한 줄로 고정한다
					int pw = c.PreferredSize.Width;
					c.AutoSize = false;
					c.MinimumSize = Size.Empty;
					c.Padding = Padding.Empty;
					c.Dock = DockStyle.None;
					c.Bounds = new Rectangle(pad * 4, etc_y, pw + 4, row - 2);
					CheckBox cb = c as CheckBox;
					if (cb != null) { cb.CheckAlign = ContentAlignment.MiddleLeft; cb.TextAlign = ContentAlignment.MiddleLeft; cb.ImageAlign = ContentAlignment.MiddleLeft; }
					etc_y += row;
				}
			}
			// 추천 항로의 색과 투명도(사용자 요청 2026-12-30). 단추가 바다·땅 위에서의 모습을 보여 준다
			Label route_label = new Label();
			route_label.Text = "추천 항로";
			route_label.AutoSize = true;
			route_label.Location = new Point(pad, etc_y + 3);
			route_label.Parent = etc;
			m_route_color.Location = new Point(pad + route_label.PreferredWidth + pad, etc_y - 2);
			m_route_color.Size = new Size(row * 4, row);
			m_route_color.Parent = etc;
			m_route_color.Paint += delegate(object sender, PaintEventArgs e) {
				Rectangle rc = Rectangle.Inflate(m_route_color.ClientRectangle, -4, -4);
				int mid = rc.Top + rc.Height / 2;
				using (SolidBrush sea = new SolidBrush(Color.FromArgb(38, 107, 166))) e.Graphics.FillRectangle(sea, rc);
				using (SolidBrush land = new SolidBrush(Color.FromArgb(168, 220, 165))) e.Graphics.FillRectangle(land, rc.Left + rc.Width / 2, rc.Top, rc.Width - rc.Width / 2, rc.Height);
				int clear = (int)m_route_clear.Value;
				using (Pen halo = new Pen(Color.FromArgb(0xE0 * (100 - clear) / 100, Color.White), rc.Height / 2f)) e.Graphics.DrawLine(halo, rc.Left, mid, rc.Right, mid);
				using (Pen pen = new Pen(Color.FromArgb(route_planner.GetColor(m_route_rgb, clear, 1f)), rc.Height / 4f)) e.Graphics.DrawLine(pen, rc.Left, mid, rc.Right, mid);
			};
			m_route_color.Click += delegate {
				using (ColorDialog dlg = new ColorDialog()) {
					dlg.FullOpen = true;
					dlg.Color = Color.FromArgb(255, Color.FromArgb(m_route_rgb));
					if (dlg.ShowDialog(this) != DialogResult.OK) return;
					m_route_rgb = dlg.Color.ToArgb() & 0xFFFFFF;
				}
				m_route_color.Invalidate();
			};
			toolTip1.SetToolTip(m_route_color, "누르면 추천 항로의 색을 고릅니다.\n뒤에 이어지는 길과 번호표는 같은 색을 어둡게 씁니다");
			Label clear_label = new Label();
			clear_label.Text = "투명도 %";
			clear_label.AutoSize = true;
			clear_label.Location = new Point(m_route_color.Right + pad, etc_y + 3);
			clear_label.Parent = etc;
			m_route_clear.Maximum = 90;
			m_route_clear.Increment = 10;
			m_route_clear.Bounds = new Rectangle(clear_label.Left + clear_label.PreferredWidth + 2, etc_y, row * 2, row);
			m_route_clear.Parent = etc;
			m_route_clear.ValueChanged += delegate { m_route_color.Invalidate(); };
			toolTip1.SetToolTip(m_route_clear, "0 이면 불투명, 클수록 지도가 비칩니다(90까지)");
			Button route_def = new Button();
			route_def.Text = "기본값";
			route_def.AutoSize = true;
			route_def.Location = new Point(m_route_clear.Right + pad, etc_y - 2);
			route_def.Parent = etc;
			route_def.Click += delegate {
				m_route_rgb = GlobalSettings.DEF_ROUTE_COLOR;
				m_route_clear.Value = 0;
				m_route_color.Invalidate();
			};
			m_route_rgb = m_setting.route_color;
			m_route_clear.Value = m_setting.route_clear;
			etc_y += row;
			etc.ImageIndex = tabPage4.ImageIndex;		// 탭 이름 앞의 그림은 항로 예상선의 것을 쓴다
			tabControl1.TabPages.Remove(tabPage4);
			m_all_routes.Checked = m_setting.draw_sea_routes;
			m_all_accident.Checked = m_setting.draw_accident;
			m_all_memo.Checked = m_setting.draw_icons;
			m_all_angle.Checked = m_setting.draw_myship_angle;
			m_show_where.Checked = m_setting.show_where;
			m_show_interest.Checked = m_setting.show_interest;

			// 지금 값
			map_view.state st = new map_view.state();
			st.has_names = map_view.HasNames(m_setting.GetMapView(m_setting.map));
			st.icon_mask = m_setting.map_icon_mask;
			st.name_mask = m_setting.map_name_mask;
			st.sea_names = m_setting.map_draw_sea_names;
			st.wind = m_setting.map_draw_wind;
			st.links = m_setting.draw_place_links;
			foreach (KeyValuePair<string, CheckBox> k in m_category_checks) { if (k.Value.Checked) st.categories.Add(k.Key); }
			m_legend_map = (int)m_setting.map;
			set_legend(st);

			EventHandler nest = delegate(object sender, EventArgs e) {
				if (m_is_legend_updating) return;
				update_legend_enable(sender);
				// 도시·장소의 것을 직접 켜면 "이 지도 그림에 이름·기호가 이미 있음"은 꺼진다(사용자 요청 2026-12-26). 켠 것은 그대로 둔다
				CheckBox box = sender as CheckBox;
				if ((box != null) && box.Checked && m_has_names.Checked) {
					m_is_legend_updating = true;
					m_has_names.Checked = false;
					m_is_legend_updating = false;
				}
			};
			foreach (CheckBox c in new CheckBox[] { m_icon_city, m_icon_shore, m_icon_land, m_name_city, m_name_shore, m_name_land, m_name_sea, m_icon_sea }) c.CheckedChanged += nest;
			m_has_names.CheckedChanged += delegate {
				if (m_is_legend_updating || !m_has_names.Checked) return;
				// 그림에 이미 있으니 모두 끈 것이 기본값. 필요한 것만 다시 켠다
				map_view.state off = new map_view.state();
				off.has_names = true;
				off.icon_mask = 0;
				off.name_mask = 0;
				off.sea_names = false;
				off.wind = false;
				off.links = false;
				set_legend(off);
			};
			comboBox1.SelectedIndexChanged += delegate {
				// 지도를 바꾸면 범례도 그 지도의 것으로 바꾼다
				if ((m_legend_map < 0) || (comboBox1.SelectedIndex < 0) || (comboBox1.SelectedIndex == m_legend_map)) return;
				m_setting.SetMapView((MapIndex)m_legend_map, map_view.Pack(get_legend()));
				m_legend_map = comboBox1.SelectedIndex;
				map_view.state next = map_view.Unpack(m_setting.GetMapView((MapIndex)m_legend_map));
				if (next == null) next = map_view.Unpack(map_view.DefaultView());		// 처음 쓰는 지도는 모두 끈 것이 기본값
				set_legend(next);
			};

			// 범례만큼 창을 키운다(OK·취소는 아래에 붙어 따라간다)
			int grow = groupBox1.Top + m_legend_box.Height + groupBox1.Top - panelManager1.Height;		// 범례는 쪽을 따로 쓴다(split_basic_page)
			if (grow > 0) {
				this.Height += grow;
				panelManager1.Height += grow;
				listBox1.Height += grow;
			}
			listBox1.Items.Remove("표시 항목");
		}
		// 도시·장소의 한 줄: [기호] [이름] 종류 이름, 그 뒤에 기호 그림. 상자가 없는 칸은 자리만 비운다
		private CheckBox m_icon_sea = new CheckBox();
		private FlowLayoutPanel add_place_line(Control parent, CheckBox icon, CheckBox name, string text, int x, int y, int img) {
			FlowLayoutPanel line = add_legend_line(parent, null, "", x, y, img);
			CheckBox[] boxes = new CheckBox[] { icon, name };
			string[] texts = new string[] { "기호", "이름" };
			int box_w = TextRenderer.MeasureText("기호", parent.Font).Width + img * 2;
			for (int i = 0; i < 2; i++) {
				Control c = boxes[i];
				if (c == null) {
					c = new Label();
				} else {
					boxes[i].Text = texts[i];
				}
				c.AutoSize = false;
				c.Size = new Size(box_w, line_height() - 4);
				c.Margin = new Padding(0, 0, 2, 0);
				line.Controls.Add(c);
			}
			Label title = new Label();
			title.Text = text;
			title.AutoSize = false;
			title.Size = new Size(TextRenderer.MeasureText("2차 필드·농장", parent.Font).Width + 4, line_height() - 4);
			title.Margin = new Padding(4, 2, 0, 0);
			line.Controls.Add(title);
			return line;
		}
		// 체크 상자 한 줄의 높이(글자 크기에서 구한다. 디자이너의 자리는 쪽을 정리하면서 바뀐다)
		private int line_height() {
			return TextRenderer.MeasureText("가", this.Font).Height * 3 / 2;
		}
		// 범례의 한 줄: 체크 상자 + 그 뒤에 기호 그림과 이름을 늘어놓을 자리
		private FlowLayoutPanel add_legend_line(Control parent, CheckBox check, string text, int x, int y, int img) {
			FlowLayoutPanel line = new FlowLayoutPanel();
			line.AutoSize = true;
			line.AutoSizeMode = AutoSizeMode.GrowAndShrink;
			line.WrapContents = false;
			line.Margin = new Padding(0);
			line.Location = new Point(x, y);
			if (check != null) {
				check.Text = text;
				check.AutoSize = true;
				check.Margin = new Padding(0, 0, img / 2, 0);
				line.Controls.Add(check);
			}
			parent.Controls.Add(line);
			return line;
		}
		private void add_legend_symbol(FlowLayoutPanel line, PointF[] shape, Color color, int circle_kind, string text, int img) {
			PictureBox pic = new PictureBox();
			pic.SizeMode = PictureBoxSizeMode.Zoom;		// 배율이 다른 모니터에서 그림이 잘리지 않게
			using (Bitmap src = gvtrademap_cs_form.create_legend_image(shape, color, circle_kind)) {
				pic.Image = new Bitmap(src, img, img);
			}
			pic.Size = new Size(img, img);
			pic.Margin = new Padding(img / 2, 2, 0, 0);
			Label label = new Label();
			label.AutoSize = true;
			label.Text = text;
			label.Margin = new Padding(1, 2, 0, 0);
			line.Controls.Add(pic);
			line.Controls.Add(label);
		}
		// 아래 단계는 위 단계가 켜져 있어야 켤 수 있다(그리는 묶음이 도시 → 상륙지 → 그 밖 순서다)
		// 기호와 이름은 도시 → 상륙지·교외 → 2차 필드 순으로 단계가 있다(그리는 쪽이 단계로 되어 있다).
		// 칸을 잠그지 않고, 아래 단계를 켜면 위 단계도 켜지고 위 단계를 끄면 아래 단계도 꺼지게 한다
		private void update_legend_enable() {
			update_legend_enable(null);
		}
		private void update_legend_enable(object changed) {
			m_is_legend_updating = true;
			// 종류마다 따로 켜고 끈다(사용자 요청 2026-12-26: 도시를 끄면 상륙지도 꺼지는 것은 이상하다). 묶어 바꾸지 않는다
			m_is_legend_updating = false;
		}
		private void set_legend(map_view.state st) {
			m_is_legend_updating = true;
			m_has_names.Checked = st.has_names;
			m_icon_city.Checked = (st.icon_mask & 1) != 0;
			m_icon_shore.Checked = (st.icon_mask & 2) != 0;
			m_icon_land.Checked = (st.icon_mask & 4) != 0;
			m_name_city.Checked = (st.name_mask & 1) != 0;
			m_name_shore.Checked = (st.name_mask & 2) != 0;
			m_name_land.Checked = (st.name_mask & 4) != 0;
			m_name_sea.Checked = st.sea_names;
			m_icon_sea.Checked = st.wind;
			m_links.Checked = st.links;
			foreach (KeyValuePair<string, CheckBox> k in m_category_checks) k.Value.Checked = st.categories.Contains(k.Key);
			m_is_legend_updating = false;
			update_legend_enable();
			m_legend_box.Text = "범례와 표시  (도시·장소, 발견물·퀘스트는 지도" + (m_legend_map + 1).ToString() + " 의 것으로 기억합니다)";
		}
		private map_view.state get_legend() {
			map_view.state st = new map_view.state();
			st.has_names = m_has_names.Checked;
			st.icon_mask = (m_icon_city.Checked ? 1 : 0) | (m_icon_shore.Checked ? 2 : 0) | (m_icon_land.Checked ? 4 : 0);
			st.name_mask = (m_name_city.Checked ? 1 : 0) | (m_name_shore.Checked ? 2 : 0) | (m_name_land.Checked ? 4 : 0);
			st.sea_names = m_name_sea.Checked;
			st.wind = m_icon_sea.Checked;
			st.links = m_links.Checked;
			foreach (KeyValuePair<string, CheckBox> k in m_category_checks) { if (k.Value.Checked) st.categories.Add(k.Key); }
			return st;
		}
		// 창을 닫을 때 설정에 넣는다
		private List<string> m_legend_categories;
		private void save_legend() {
			if (m_legend_box == null) return;
			map_view.state st = get_legend();
			m_setting.map_icon_mask = st.icon_mask;
			m_setting.map_name_mask = st.name_mask;
			m_setting.map_draw_sea_names = st.sea_names;
			m_setting.map_draw_wind = st.wind;
			m_setting.draw_place_links = st.links;
			m_setting.SetMapView((MapIndex)Math.Max(0, m_legend_map), map_view.Pack(st));
			m_setting.draw_sea_routes = m_all_routes.Checked;
			if (m_watch_options != null) m_watch_options.Store();
			m_setting.draw_accident = m_all_accident.Checked;
			m_setting.draw_icons = m_all_memo.Checked;
			m_setting.draw_myship_angle = m_all_angle.Checked;
			m_setting.show_where = m_show_where.Checked;
			m_setting.show_interest = m_show_interest.Checked;
			m_legend_categories = st.categories;
		}
		// OK 로 닫은 뒤 메인 창이 부른다: 발견물·퀘스트의 분류 표시
		public void ApplyGameInfo(game_info gi) {
			if ((m_legend_categories == null) || (gi == null) || (m_category_checks.Count <= 0)) return;
			foreach (game_info.category c in gi.categories) {
				if (m_category_checks.ContainsKey(c.name)) c.visible = m_legend_categories.Contains(c.name);
			}
			gi.HideDone = m_hide_done.Checked;
		}

		/*-------------------------------------------------------------------------
		 기타 쪽 정리(사용자 요청 2026-12-26): 빈 줄을 없애고 글을 줄인다
		 디버깅용 항목은 감춘다(값은 그대로 둔다). 쪽은 합치지 않는다(사용자 결정)
		---------------------------------------------------------------------------*/
		private void tidy_other_page() {
			checkBox7.Visible = false;		// 정보 창의 좌표를 지도 이미지 좌표계로(디버깅용)
			// 글을 짧게 줄여 두 줄로 나눠 놓는다(사용자 요청 2026-12-26: 옵션을 더 많이 넣게). 자세한 뜻은 툴팁
			checkBox10.Text = "우클릭으로 메뉴 열기";
			checkBox12.Text = "창을 늘 맨 위에";
			checkBox13.Text = "선을 부드럽게";
			checkBox11.Text = "즐겨찾기 항로도 합성";
			checkBox4.Text = "조선 카운터 늘 표시";
			checkBox15.Text = "화면 배율에 글자 맞춤";
			toolTip1.SetToolTip(checkBox10, "지도에서 우클릭으로 메뉴를 엽니다. 끄면 Ctrl+우클릭으로 엽니다");
			toolTip1.SetToolTip(checkBox11, "즐겨찾기 항로도를 지도에 합성해 그립니다");
			toolTip1.SetToolTip(checkBox4, "건조 중이 아니어도 오른쪽 아래에 조선 카운터를 표시합니다");
			toolTip1.SetToolTip(checkBox15, "화면 배율(DPI)에 맞춰 글자 크기를 조정합니다");
			toolTip1.SetToolTip(m_show_where, "오른쪽 아래에 서버와 지금 있는 곳을 표시합니다. 서버는 게임에서 읽은 것이 아니라 기본 설정에서 고른 것입니다");
			// 오른쪽 아래 정보 창의 막대 둘(조선 카운터, 있는 곳)은 나란히 둔다(사용자 요청 2026-12-26)
			m_show_where.Text = "서버·있는 곳 표시";
			m_show_where.Parent = checkBox4.Parent;
			m_show_where.Left = checkBox4.Left;
			m_show_interest.Text = "이자일수 표시";
			m_show_interest.Parent = checkBox4.Parent;
			toolTip1.SetToolTip(m_show_interest, "예금 이자를 받은 뒤 지난 항해 일수를 오른쪽 아래와 항해 화면에 표시합니다");
			CheckBox[] boxes = new CheckBox[] { checkBox10, checkBox12, checkBox13, checkBox11, checkBox4, m_show_where, m_show_interest, checkBox15 };
			int row = checkBox13.Top - checkBox11.Top;
			int top = checkBox10.Top;
			const int COLS = 3;
			int col_w = 0;
			for (int i = 0; i < boxes.Length; i++) {
				boxes[i].AutoSize = true;
				col_w = Math.Max(col_w, boxes[i].PreferredSize.Width + checkBox10.Left);
			}
			col_w = Math.Max(col_w, (groupBox11.Width - checkBox10.Left * 2) / COLS);
			int left = checkBox10.Left;
			for (int i = 0; i < boxes.Length; i++) boxes[i].Location = new Point(left + (i % COLS) * col_w, top + (i / COLS) * row);
			groupBox11.Height = top + ((boxes.Length + COLS - 1) / COLS) * row + row / 2;
		}

		/*-------------------------------------------------------------------------
		 닫혔다
		---------------------------------------------------------------------------*/
		private void setting_form2_FormClosed(object sender, FormClosedEventArgs e) {
			// 취소로 닫을 때는 읽지 않는다(쓰이지 않는 값이고, 디스코드 주소 경고가 한 번 더 뜬다)
			if (DialogResult != DialogResult.OK) return;
			store_settings();
		}
		// "적용": 창을 닫지 않고 지금 고른 것을 반영한다(사용자 요청 2026-12-26). 단추는 확인 / 적용 / 취소
		public Action<setting_form2> Applied;
		private void init_apply_button() {
			button1.Text = "확인";
			Button apply = new Button();
			apply.Text = "적용";
			apply.Font = button2.Font;
			apply.Size = button2.Size;
			apply.Anchor = button2.Anchor;
			apply.Parent = button2.Parent;
			int step = button2.Left - button1.Left;
			// 순서는 확인 / 적용 / 취소(사용자 결정 2026-12-26: 적용을 맨 끝에 두지 않는다)
			apply.Location = new Point(button2.Left - step, button2.Top);
			button1.Left -= step;
			apply.TabIndex = button2.TabIndex + 1;
			apply.Click += delegate {
				store_settings();
				if (Applied == null) return;
				this.Enabled = false;		// 반영하는 동안(지도를 다시 읽을 수도 있다) 또 누르지 못하게
				try { Applied(this); } finally { this.Enabled = true; }
				this.Activate();
			};
		}
		// 창에서 고른 것을 설정(사본)에 옮긴다
		private void store_settings() {
			m_setting.map = MapIndex.Map1 + comboBox1.SelectedIndex;
			save_legend();
			m_setting.ss_format = SSFormat.Bmp + comboBox8.SelectedIndex;

			m_setting.tude_interval = TudeInterval.None + comboBox5.SelectedIndex;
			m_setting.share_group = textBox1.Text;
			m_setting.share_group_myname = textBox2.Text;
			m_setting.connect_network = checkBox1.Checked;
			m_setting.read_game_screen = m_read_screen.Checked;
			m_setting.read_domain = m_read_domain.Checked;
			m_setting.read_price = m_read_price.Checked;
			m_setting.read_state = m_read_state.Checked;
			m_setting.read_build = m_read_build.Checked;
			m_setting.read_sea = m_read_sea.Checked;
			m_setting.show_hud = m_show_hud.Checked;
			m_setting.show_toast = m_show_toast.Checked;
			if (m_toast_kinds[0] != null) {
				int toast_mask = 0;
				for (int i = 0; i < m_toast_kinds.Length; i++) if (m_toast_kinds[i].Checked) toast_mask |= 1 << i;
				m_setting.toast_mask = toast_mask;
			}
			m_setting.map_big_badge = m_big_badge.Checked;
			m_setting.route_color = m_route_rgb;
			m_setting.world_top = (int)m_world_top.Value;
			m_setting.world_state_rows = (int)m_world_state.Value;
			m_setting.world_buy_rows = (int)m_world_buy.Value;
			m_setting.route_clear = (int)m_route_clear.Value;
			m_setting.map_flag_icon = m_flag_icon.Checked;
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
			m_setting.map_name_font = get_name_font();
			m_setting.map_name_size = (int)numericNameSize.Value;
			m_setting.map_name_zoom_max = (int)numericNameZoom.Value;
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
		 버전 정보 쪽: 현재 버전(한국어판)과 원본을 나눠 적는다(사용자 요청 2026-12-26)
		   현재 버전  이름·버전, 소스코드
		   원본       이름·원작자, 소개(배포처), 소스코드
		---------------------------------------------------------------------------*/
		private void init_version_page() {
			int line = linkLabel1.Top - label2.Top;		// 디자이너의 한 줄 간격(화면 배율이 이미 들어 있다)

			set_link(linkLabel1, "한국어판 소스코드: ", def.URL_HP);
			linkLabel1.Location = label2.Location;

			groupBox18.Text = "원본";
			groupBox18.Top = linkLabel1.Bottom + line / 2;
			label2.Parent = groupBox18;
			label2.Text = "교역MAP C#   원작자: cookie@Zephyros";
			label2.Location = linkLabel2.Location;
			set_link(linkLabel2, "소개: ", def.URL_HP_ORIGINAL);
			linkLabel2.Top = label2.Top + line;
			LinkLabel src = new LinkLabel();
			src.AutoSize = true;
			src.Font = linkLabel2.Font;
			src.UseCompatibleTextRendering = linkLabel2.UseCompatibleTextRendering;
			src.Parent = groupBox18;
			set_link(src, "소스코드: ", def.URL_SRC_ORIGINAL);
			src.Location = new Point(linkLabel2.Left, linkLabel2.Top + line);
			src.LinkClicked += delegate(object s, LinkLabelLinkClickedEventArgs e) {
				Process.Start(def.URL_SRC_ORIGINAL);
				src.LinkVisited = true;
			};
			label1.Visible = false;
			groupBox18.Height = src.Bottom + line / 2;
			// 업데이트 확인을 막아 둔 동안에는 단추와 체크 상자를 보이지 않는다
			button4.Visible = def.ENABLE_UPDATE_CHECK;
			checkBox1.Visible = def.ENABLE_UPDATE_CHECK;
			button4.Anchor = AnchorStyles.Top | AnchorStyles.Left;
			button4.Top = groupBox18.Bottom + line / 2;
			place_update_controls();
		}
		// "시작할 때 업데이트 확인" 체크 상자와 확인 단추를 한 줄에 나란히 둔다(겹치지 않게)
		private void place_update_controls() {
			if (checkBox1.Parent != button4.Parent) return;
			checkBox1.Location = new Point(groupBox18.Left + 2, button4.Top + (button4.Height - checkBox1.Height) / 2);
			button4.Left = Math.Max(checkBox1.Right + 12, groupBox18.Right - button4.Width);
		}
		static private void set_link(LinkLabel label, string head, string url) {
			label.Text = head + url;
			label.LinkArea = new LinkArea(head.Length, url.Length);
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
