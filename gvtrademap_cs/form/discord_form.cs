/*-------------------------------------------------------------------------

 디스코드 공유 설정 창
 디자이너 파일 없이 코드로 만든다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class discord_form : Form
	{
		private CheckBox	m_enable	= new CheckBox();
		private TextBox		m_url		= new TextBox();
		private CheckBox	m_post_text	= new CheckBox();
		private CheckBox	m_send		= new CheckBox();
		private CheckBox	m_receive	= new CheckBox();
		private TextBox		m_user_id	= new TextBox();
		private RadioButton	m_auto		= new RadioButton();
		private RadioButton	m_manual	= new RadioButton();
		private CheckBox	m_agree		= new CheckBox();
		private Label		m_status	= new Label();
		private Button		m_ok		= new Button();
		private Timer		m_timer		= new Timer();
		private discord_share	m_share;

		public bool Enable{			get{	return m_enable.Checked;	}}
		public string Webhook{		get{	return m_url.Text.Trim();	}}
		public bool PostText{		get{	return m_post_text.Checked;	}}
		public bool Send{			get{	return m_send.Checked;		}}
		public bool Receive{		get{	return m_receive.Checked;	}}
		public bool Auto{			get{	return m_auto.Checked;		}}
		// 탭·줄바꿈·괄호 같은 것은 뺀다(상태판의 칸 구분과 글의 모양을 깨지 않게). 비면 종전 값
		public string UserId{
			get{
				System.Text.StringBuilder	sb	= new System.Text.StringBuilder();
				foreach(char c in m_user_id.Text){
					if(Char.IsLetterOrDigit(c) || (c == '_') || (c == '-'))	sb.Append(c);
				}
				return sb.ToString();
			}
		}
		public bool Agree{			get{	return m_agree.Checked;		}}
		private Control		m_buttons;
		// 설정 창 안에 넣어 쓴다(확인·취소 단추 없이. 값은 설정 창의 OK 에서 읽는다)
		public void Embed()
		{
			this.TopLevel			= false;
			this.FormBorderStyle	= FormBorderStyle.None;
			if(m_buttons != null)	m_buttons.Visible	= false;
			this.Visible			= true;
		}

		public discord_form(GlobalSettings setting, discord_share share, Font font) : this(setting, share, font, 0)
		{
		}
		// width: 내용의 너비(픽셀). 0 이면 기본값. 설정 창 안에 넣을 때 그 쪽의 너비에 맞춘다
		public discord_form(GlobalSettings setting, discord_share share, Font font, int width)
		{
			m_share	= share;
			float	dpi	= Useful.GetSystemDpiRatio();
			int		w	= (width > 0)? width: (int)(460 * dpi);

			this.Text				= "디스코드 공유";
			this.Font				= font;
			this.FormBorderStyle	= FormBorderStyle.FixedDialog;
			this.MaximizeBox		= false;
			this.MinimizeBox		= false;
			this.ShowInTaskbar		= false;
			this.StartPosition		= FormStartPosition.CenterParent;
			this.AutoSize			= true;
			this.AutoSizeMode		= AutoSizeMode.GrowAndShrink;

			FlowLayoutPanel	panel	= new FlowLayoutPanel();
			panel.FlowDirection		= FlowDirection.TopDown;
			panel.WrapContents		= false;
			panel.AutoSize			= true;
			panel.AutoSizeMode		= AutoSizeMode.GrowAndShrink;
			panel.Padding			= new Padding((width > 0)? (int)(4 * dpi): (int)(12 * dpi));

			// 글은 짧게 쓰고 자세한 것은 툴팁에 둔다(사용자 요청 2026-12-26: 내용이 너무 길다)
			ToolTip	tip			= new ToolTip();
			tip.AutoPopDelay	= 30 * 1000;
			panel.Controls.Add(make_label("같은 디스코드 채널 내 정보를 공유합니다.", w));
			m_enable.Text		= "디스코드로 공유하기";
			m_enable.AutoSize	= true;
			m_enable.Checked	= setting.discord_enable;
			m_enable.Margin		= new Padding(3, (int)(10 * dpi), 3, 3);
			panel.Controls.Add(m_enable);

			Label	url_label	= make_label("웹후크 주소 (방 밖에 알리지 마세요)", w);
			panel.Controls.Add(url_label);
			string	url_tip		= "디스코드의 채널 설정 > 연동 > 웹후크에서 만든 주소입니다. 방 사람들이 같은 주소를 넣습니다.\n주소를 아는 사람은 누구나 이 채널에 쓰고 지울 수 있습니다.";
			tip.SetToolTip(url_label, url_tip);
			tip.SetToolTip(m_url, url_tip);
			m_url.Width			= w;
			m_url.Text			= setting.discord_webhook;
			m_url.UseSystemPasswordChar	= true;		// 화면을 찍어 올려도 주소가 보이지 않게
			panel.Controls.Add(m_url);

			// 내 공유 ID. 올린 글에 이름 대신 붙는다. 바꿀 수 있다(사용자 요청 2026-12-25)
			Label	id_label	= make_label("내 공유 ID (올린 글에 붙는 이름)", w);
			panel.Controls.Add(id_label);
			string	id_tip		= "올린 글 끝에 붙습니다. 원하는 이름으로 바꿀 수 있습니다.\n캐릭터 이름은 보내지 않습니다.";
			tip.SetToolTip(id_label, id_tip);
			tip.SetToolTip(m_user_id, id_tip);
			FlowLayoutPanel	id_row	= new FlowLayoutPanel();
			id_row.AutoSize		= true;
			id_row.Margin		= new Padding(0);
			m_user_id.Width		= (int)(140 * dpi);
			m_user_id.MaxLength	= 12;
			m_user_id.Text		= setting.discord_user_id;
			Button	new_id		= new Button();
			new_id.Text			= "새로 만들기";
			new_id.AutoSize		= true;
			new_id.Click		+= delegate { m_user_id.Text = GlobalSettings.NewUserId(); };
			id_row.Controls.Add(m_user_id);
			id_row.Controls.Add(new_id);
			panel.Controls.Add(id_row);
			m_receive.Text		= "받기: 다른 사람이 올린 것을 내 지도에 반영";
			m_receive.AutoSize	= true;
			m_receive.Checked	= setting.discord_receive;
			m_receive.Margin	= new Padding(3, (int)(8 * dpi), 3, 3);
			panel.Controls.Add(m_receive);
			m_send.Text			= "보내기: 내 것을 채널에 올리기";
			m_send.AutoSize		= true;
			m_send.Checked		= setting.discord_send;
			panel.Controls.Add(m_send);
			FlowLayoutPanel	mode	= new FlowLayoutPanel();
			mode.FlowDirection		= FlowDirection.TopDown;
			mode.AutoSize			= true;
			mode.Margin				= new Padding((int)(18 * dpi), 0, 0, 0);
			m_auto.Text			= "자동: 게임 화면에서 읽으면 바로";
			tip.SetToolTip(m_auto, "게임 화면에서 읽은 것은 바로 보냅니다(3분에 한 번까지).\n손으로 바꾼 것은 표시 메뉴의 \"디스코드로 지금 보내기\"를 눌러야 나갑니다.");
			m_auto.AutoSize		= true;
			m_auto.Checked		= setting.discord_auto;
			m_manual.Text		= "수동: \"디스코드로 지금 보내기\"를 누를 때";
			tip.SetToolTip(m_manual, "모아 두었다가 표시 메뉴의 \"디스코드로 지금 보내기\"를 누를 때 보냅니다.");
			m_manual.AutoSize	= true;
			m_manual.Checked	= !setting.discord_auto;
			mode.Controls.Add(m_auto);
			mode.Controls.Add(m_manual);
			panel.Controls.Add(mode);
			m_send.CheckedChanged	+= delegate { update_state(); };

			m_post_text.Text	= "바뀐 내용을 채널에 글로도 올리기";
			tip.SetToolTip(m_post_text, "예: [헬레네] 칼비 동맹국: 베네치아");
			m_post_text.AutoSize	= true;
			m_post_text.Checked	= setting.discord_post_text;
			panel.Controls.Add(m_post_text);

			// 안내문과 동의는 쪽에 늘어놓지 않고 "디스코드로 공유하기"를 켤 때 물어본다(사용자 요청 2026-12-26: 한 화면에 들어오게)
			m_agree.Checked		= setting.discord_enable;
			m_enable.CheckedChanged	+= delegate {
				if(!m_enable.Checked){	m_agree.Checked	= false;	return;	}
				if(m_agree.Checked)		return;
				DialogResult	res	= MessageBox.Show(this,
										"디스코드 공유를 켭니다.\n\n"
										+ "· 공유받은 값은 다른 사용자가 올린 것이라 틀리거나 낡았을 수 있습니다. 정확성을 보증하지 않으며, 이를 믿고 한 거래·항해의 손해에 책임지지 않습니다.\n"
										+ "· 시세는 올린 사람의 관세가 들어간 값이라 내 가격과 다를 수 있습니다.\n"
										+ "· 보내는 것은 서버·도시·읽은 값·시각뿐입니다(캐릭터 이름은 보내지 않습니다).\n\n"
										+ "동의하고 켤까요?",
										"디스코드 공유", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
				if(res == DialogResult.Yes)	m_agree.Checked		= true;
				else						m_enable.Checked	= false;
			};

			FlowLayoutPanel	buttons	= new FlowLayoutPanel();
			buttons.AutoSize		= true;
			buttons.FlowDirection	= FlowDirection.RightToLeft;
			buttons.Width			= w;
			Button	cancel			= new Button();
			cancel.Text				= "취소";
			cancel.AutoSize			= true;
			cancel.DialogResult		= DialogResult.Cancel;
			m_ok.Text				= "확인";
			m_ok.AutoSize			= true;
			m_ok.Click				+= delegate { on_ok(); };
			buttons.Controls.Add(cancel);
			buttons.Controls.Add(m_ok);
			panel.Controls.Add(buttons);
			m_buttons	= buttons;

			// 글자가 긴 항목이 너비를 넘지 않게 줄을 바꾼다
			foreach(Control c in panel.Controls){
				if((c is CheckBox) || (c is Label))	c.MaximumSize	= new Size(w, 0);
				foreach(Control c2 in c.Controls){
					if((c2 is RadioButton) || (c2 is CheckBox) || (c2 is Label))	c2.MaximumSize	= new Size(w - (int)(24 * dpi), 0);
				}
			}
			this.Controls.Add(panel);
			this.AcceptButton	= m_ok;
			this.CancelButton	= cancel;

			m_enable.CheckedChanged	+= delegate { update_state(); };
			m_agree.CheckedChanged	+= delegate { update_state(); };
			m_timer.Interval		= 1000;
			m_timer.Tick			+= delegate { update_state(); };
			m_timer.Start();
			update_state();
		}

		private Label make_label(string text, int width)
		{
			Label	l		= new Label();
			l.AutoSize		= true;
			l.MaximumSize	= new Size(width, 0);
			l.Text			= text;
			return l;
		}
		private void update_state()
		{
			m_ok.Enabled	= !m_enable.Checked || m_agree.Checked;
			m_auto.Enabled	= m_send.Checked;
			m_manual.Enabled	= m_send.Checked;
			m_post_text.Enabled	= m_send.Checked;
			m_status.Text	= "상태: " + ((m_share != null)? m_share.Status: "꺼짐");
		}
		private void on_ok()
		{
			if(m_enable.Checked && !discord_share.IsWebhookUrl(Webhook)){
				MessageBox.Show(this, "웹후크 주소가 아닙니다.\nhttps://discord.com/api/webhooks/숫자/글자 모양이어야 합니다.", this.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				return;
			}
			this.DialogResult	= DialogResult.OK;
		}
		protected override void Dispose(bool disposing)
		{
			if(disposing)	m_timer.Dispose();
			base.Dispose(disposing);
		}
	}
	/*-------------------------------------------------------------------------
	 올린 사람의 서버 고치기
	 서버 설정을 잘못한 채 올린 사람의 것을 내 PC 에서만 다른 서버의 것으로 보거나 받지 않는다(사용자 요청 2026-12-25)
	---------------------------------------------------------------------------*/
	public class discord_fix_form : Form
	{
		private ListView	m_list;
		private ComboBox	m_combo;
		private Dictionary<string, string>	m_fix	= new Dictionary<string, string>();
		private string[]	m_servers;

		public Dictionary<string, string> Fixes{	get{	return m_fix;	}}

		public discord_fix_form(GlobalSettings setting, List<discord_share.entry> others, string[] servers)
		{
			m_servers		= servers;
			Text			= "공유한 사람의 서버 고치기";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;
			float	dpi		= Useful.GetSystemDpiRatio();
			ClientSize		= new Size((int)(560 * dpi), (int)(390 * dpi));
			int	pad	= (int)(10 * dpi);

			Label	note	= new Label();
			note.Text		= "서버 설정을 잘못한 채 올린 사람이 있으면, 그 사람이 올린 것을 다른 서버의 것으로 보거나 받지 않게 할 수 있습니다.\n이 PC 에서만 적용됩니다(채널의 내용은 바뀌지 않습니다).";
			note.SetBounds(pad, pad, ClientSize.Width - pad * 2, (int)(56 * dpi));
			Controls.Add(note);

			m_list	= new ListView();
			Useful.SetDoubleBuffered(m_list);
			m_list.View				= View.Details;
			m_list.FullRowSelect	= true;
			m_list.MultiSelect		= false;
			m_list.HideSelection	= false;
			m_list.SetBounds(pad, note.Bottom + pad / 2, ClientSize.Width - pad * 2, (int)(220 * dpi));
			m_list.Columns.Add("올린 사람", (int)(100 * dpi));
			m_list.Columns.Add("올린 서버", (int)(90 * dpi));
			m_list.Columns.Add("건수", (int)(45 * dpi), HorizontalAlignment.Right);
			m_list.Columns.Add("이렇게 봄", (int)(90 * dpi));
			m_list.Columns.Add("최근에 올린 것", (int)(190 * dpi));
			Controls.Add(m_list);

			// 사람별로 모은다
			List<string>	whos	= new List<string>();
			Dictionary<string, List<discord_share.entry>>	by	= new Dictionary<string, List<discord_share.entry>>();
			foreach(discord_share.entry e in others){
				if(e.who == "")	continue;
				if(!by.ContainsKey(e.who)){	by[e.who]	= new List<discord_share.entry>();	whos.Add(e.who);	}
				by[e.who].Add(e);
			}
			// 고쳐 둔 사람은 지금 올린 것이 없어도 보인다
			foreach(string part in setting.discord_server_fix.Split(';')){
				int	eq	= part.IndexOf('=');
				if(eq <= 0)	continue;
				string	who	= part.Substring(0, eq);
				m_fix[who]	= part.Substring(eq + 1);
				if(!by.ContainsKey(who)){	by[who]	= new List<discord_share.entry>();	whos.Add(who);	}
			}
			whos.Sort(StringComparer.Ordinal);
			foreach(string who in whos){
				List<string>	servers_of	= new List<string>();
				discord_share.entry	last	= null;
				foreach(discord_share.entry e in by[who]){
					if(!servers_of.Contains(e.server))	servers_of.Add(e.server);
					if((last == null) || (e.time > last.time))	last	= e;
				}
				ListViewItem	item	= new ListViewItem(who);
				item.SubItems.Add(String.Join(", ", servers_of.ToArray()));
				item.SubItems.Add(by[who].Count.ToString());
				item.SubItems.Add(fix_text(who));
				item.SubItems.Add((last != null)? last.city + " " + last.key.Replace("|", " ") + " " + last.value: "");
				item.Tag	= who;
				m_list.Items.Add(item);
			}

			Label	label	= new Label();
			label.Text		= "고른 사람이 올린 것을";
			label.AutoSize	= true;
			label.Location	= new Point(pad, m_list.Bottom + pad + (int)(3 * dpi));
			Controls.Add(label);
			m_combo	= new ComboBox();
			m_combo.DropDownStyle	= ComboBoxStyle.DropDownList;
			m_combo.Items.Add("올린 그대로 보기");
			foreach(string sv in servers)	m_combo.Items.Add(sv + " 서버의 것으로 보기");
			m_combo.Items.Add("받지 않기");
			m_combo.SetBounds(pad + (int)(170 * dpi), m_list.Bottom + pad, (int)(240 * dpi), m_combo.Height);
			m_combo.Enabled	= false;
			Controls.Add(m_combo);

			m_list.SelectedIndexChanged	+= delegate {
				m_combo.Enabled	= m_list.SelectedItems.Count > 0;
				if(!m_combo.Enabled)	return;
				string	who	= (string)m_list.SelectedItems[0].Tag;
				string	fix;
				m_fix.TryGetValue(who, out fix);
				int	index	= 0;
				if(fix == GlobalSettings.SERVER_FIX_SKIP)	index	= m_servers.Length + 1;
				else if(!String.IsNullOrEmpty(fix))			index	= Math.Max(0, Array.IndexOf(m_servers, fix) + 1);
				m_combo.SelectedIndex	= index;
			};
			m_combo.SelectionChangeCommitted	+= delegate {
				if(m_list.SelectedItems.Count <= 0)	return;
				string	who	= (string)m_list.SelectedItems[0].Tag;
				int	index	= m_combo.SelectedIndex;
				if(index <= 0)							m_fix[who]	= "";
				else if(index == m_servers.Length + 1)	m_fix[who]	= GlobalSettings.SERVER_FIX_SKIP;
				else									m_fix[who]	= m_servers[index - 1];
				m_list.SelectedItems[0].SubItems[3].Text	= fix_text(who);
			};

			Button	ok		= new Button();
			ok.Text			= "OK";
			ok.DialogResult	= DialogResult.OK;
			ok.SetBounds(ClientSize.Width - pad - (int)(180 * dpi), ClientSize.Height - pad - (int)(28 * dpi), (int)(85 * dpi), (int)(28 * dpi));
			Button	cancel	= new Button();
			cancel.Text		= "취소";
			cancel.DialogResult	= DialogResult.Cancel;
			cancel.SetBounds(ClientSize.Width - pad - (int)(85 * dpi), ok.Top, (int)(85 * dpi), (int)(28 * dpi));
			Controls.Add(ok);
			Controls.Add(cancel);
			AcceptButton	= ok;
			CancelButton	= cancel;
			if(m_list.Items.Count <= 0)	note.Text	+= "\n아직 다른 사람이 올린 것이 없습니다.";
		}
		private string fix_text(string who)
		{
			string	fix;
			if(!m_fix.TryGetValue(who, out fix) || String.IsNullOrEmpty(fix))	return "그대로";
			return (fix == GlobalSettings.SERVER_FIX_SKIP)? "받지 않음": fix;
		}
	}
}
