/*-------------------------------------------------------------------------

 이벤트 일정 하나를 적거나 고친다(database/game_events.cs)
 왼쪽 창의 세계 > 이벤트 탭에서 연다. 디자이너를 쓰지 않고 코드로 만든다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class event_edit_form : Form
	{
		private ComboBox		m_kind, m_repeat, m_name;
		private TextBox			m_memo;
		private CheckBox[]		m_days	= new CheckBox[7];
		private DateTimePicker	m_start;
		private NumericUpDown	m_len_day, m_len_hour, m_len_minute;
		private CheckBox		m_alert;
		private ComboBox		m_server;
		private bool			m_is_days_touched;

		// e 가 null 이면 새로 적는다. 바뀌었으면 true
		static public bool Edit(IWin32Window owner, game_events events, game_events.entry e, GvoWorldInfo.Server server)
		{
			using(event_edit_form dlg = new event_edit_form(e, server)){
				DialogResult	res	= dlg.ShowDialog(owner);
				if(res == DialogResult.Abort){
					events.List.Remove(e);		// 지우기 단추
				}else if(res == DialogResult.OK){
					if(e == null){
						e	= new game_events.entry();
						events.List.Add(e);
					}
					dlg.store(e);
				}else{
					return false;
				}
				events.Save();
				return true;
			}
		}

		// server: 새로 적을 때 골라 둘 서버(보고 있는 서버)
		private event_edit_form(game_events.entry e, GvoWorldInfo.Server server)
		{
			bool	is_new	= e == null;
			if(is_new){
				e	= new game_events.entry();
				e.server	= server;
				DateTime	now	= DateTime.Now;
				e.start	= now.Date.AddHours(now.Hour + 1);
				e.days	= 1 << (int)e.start.DayOfWeek;
			}
			Text			= is_new? "이벤트 적기": "이벤트 고치기";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;

			float	dpi	= Useful.GetSystemDpiRatio();
			int		pad	= (int)(12 * dpi), row = (int)(33 * dpi), left = pad + (int)(72 * dpi), w = (int)(330 * dpi), y = pad;

			label("종류", pad, y);
			m_kind	= combo(left, y, (int)(160 * dpi), game_events.KINDS);
			m_kind.SelectedIndex	= Math.Max(0, Array.IndexOf(game_events.KINDS, e.kind));
			y	+= row;
			label("이름", pad, y);
			m_name	= combo(left, y, w, game_events.GetNames(e.kind));
			m_name.DropDownStyle	= ComboBoxStyle.DropDown;
			m_name.Text				= e.name;
			y	+= row;
			label("서버", pad, y);
			List<string>	servers	= new List<string>();
			foreach(GvoWorldInfo.Server v in def.SERVERS)	servers.Add(GvoWorldInfo.GetServerString(v));
			servers.Add("모든 서버");
			m_server	= combo(left, y, (int)(160 * dpi), servers.ToArray());
			m_server.SelectedIndex	= (e.server == GvoWorldInfo.Server.Unknown)? def.SERVERS.Length: (int)e.server;
			y	+= row;
			label("시작", pad, y);
			m_start	= new DateTimePicker();
			m_start.Format			= DateTimePickerFormat.Custom;
			m_start.CustomFormat	= "yyyy-MM-dd (ddd)  HH:mm";
			m_start.SetBounds(left, y, (int)(210 * dpi), row);
			m_start.Value			= e.start;
			Controls.Add(m_start);
			y	+= row;
			label("반복", pad, y);
			m_repeat	= combo(left, y, (int)(100 * dpi), game_events.REPEATS);
			m_repeat.SelectedIndex	= (int)e.rep;
			y	+= row;
			label("요일", pad, y);
			int	x	= left;
			for(int i=0; i<7; i++){
				CheckBox	c	= new CheckBox();
				c.Text		= "일월화수목금토"[i].ToString();
				c.AutoSize	= true;
				c.Checked	= (e.days & (1 << i)) != 0;
				c.Location	= new Point(x, y + 2);
				c.Click		+= delegate{	m_is_days_touched	= true;	};
				Controls.Add(c);
				x	+= w / 7;
				m_days[i]	= c;
			}
			y	+= row;
			label("길이", pad, y);
			x	= left;
			m_len_day		= number(ref x, y, (int)(52 * dpi), 60, e.minutes / 1440, "일");
			m_len_hour		= number(ref x, y, (int)(52 * dpi), 23, e.minutes / 60 % 24, "시간");
			m_len_minute	= number(ref x, y, (int)(52 * dpi), 59, e.minutes % 60, "분");
			y	+= row;
			label("메모", pad, y);
			m_memo	= text(left, y, w, e.memo);
			y	+= row;
			m_alert	= new CheckBox();
			m_alert.Text		= "10분 전과 시작할 때 알림";
			m_alert.AutoSize	= true;
			m_alert.Checked		= e.is_alert;
			m_alert.Location	= new Point(left, y);
			Controls.Add(m_alert);
			y	+= row + pad / 2;

			int		bw	= (int)(88 * dpi), bh = (int)(28 * dpi), right = left + w;
			if(!is_new)	button("지우기", pad, y, bw, bh).DialogResult	= DialogResult.Abort;
			Button	ok	= button("확인", right - bw * 2 - pad / 2, y, bw, bh);
			ok.Click	+= delegate{	if(check())	DialogResult	= DialogResult.OK;	};
			Button	cancel	= button("취소", right - bw, y, bw, bh);
			cancel.DialogResult	= DialogResult.Cancel;
			AcceptButton	= ok;
			CancelButton	= cancel;
			ClientSize		= new Size(right + pad, y + bh + pad);

			// 새로 적을 때는 고른 날짜의 요일을 따라간다(요일을 직접 고르면 그만둔다)
			m_is_days_touched	= !is_new;
			m_start.ValueChanged	+= delegate{
				if(m_is_days_touched)	return;
				for(int i=0; i<7; i++)	m_days[i].Checked	= i == (int)m_start.Value.DayOfWeek;
			};
			m_repeat.SelectedIndexChanged	+= delegate{	update_enable();	};
			m_kind.SelectedIndexChanged	+= delegate{
				string	name	= m_name.Text;
				m_name.Items.Clear();
				m_name.Items.AddRange(game_events.GetNames(m_kind.Text));
				m_name.Text	= name;
				if(!is_new)	return;
				// 새로 적을 때는 종류에 맞는 반복과 길이를 넣어 준다
				bool	is_period	= game_events.IsPeriod(m_kind.Text);
				m_repeat.SelectedIndex	= (int)(is_period? game_events.repeat.once: game_events.repeat.weekly);
				m_len_day.Value		= is_period? 3: 0;
				m_len_hour.Value	= is_period? 0: 1;
				m_len_minute.Value	= 0;
			};
			update_enable();
		}
		private void update_enable()
		{
			foreach(CheckBox c in m_days)	c.Enabled	= m_repeat.SelectedIndex >= (int)game_events.repeat.weekly;
		}
		private int days()
		{
			int	d	= 0;
			for(int i=0; i<7; i++)	if(m_days[i].Checked)	d	|= 1 << i;
			return d;
		}
		private int minutes(){	return (int)(m_len_day.Value * 1440 + m_len_hour.Value * 60 + m_len_minute.Value);	}
		private bool check()
		{
			string	err	= null;
			if(minutes() < 1)	err	= "길이를 1분 이상으로 넣어 주세요.";
			else if((m_repeat.SelectedIndex >= (int)game_events.repeat.weekly) && (days() == 0))	err	= "요일을 하나 이상 골라 주세요.";
			else if((m_repeat.SelectedIndex == 0) && (m_start.Value.AddMinutes(minutes()) <= DateTime.Now))	err	= "이미 끝난 때입니다. 시작과 길이를 확인해 주세요.";
			if(err == null)	return true;
			MessageBox.Show(this, err, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
			return false;
		}
		private void store(game_events.entry e)
		{
			DateTime	t	= m_start.Value;
			e.kind		= m_kind.Text;
			e.name		= m_name.Text.Trim();
			e.start		= new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0);
			e.rep		= (game_events.repeat)m_repeat.SelectedIndex;
			e.days		= days();
			e.minutes	= minutes();
			e.memo		= m_memo.Text.Trim();
			e.server	= (m_server.SelectedIndex < def.SERVERS.Length)? def.SERVERS[m_server.SelectedIndex]: GvoWorldInfo.Server.Unknown;
			e.is_alert	= m_alert.Checked;
			e.noted		= "";
		}

		private void label(string s, int x, int y)
		{
			Label	l	= new Label();
			l.Text		= s;
			l.AutoSize	= true;
			l.Location	= new Point(x, y + 3);
			Controls.Add(l);
		}
		private ComboBox combo(int x, int y, int w, string[] items)
		{
			ComboBox	c	= new ComboBox();
			c.DropDownStyle	= ComboBoxStyle.DropDownList;
			c.Items.AddRange(items);
			c.SetBounds(x, y, w, 24);
			Controls.Add(c);
			return c;
		}
		private TextBox text(int x, int y, int w, string s)
		{
			TextBox	t	= new TextBox();
			t.Text	= s;
			t.SetBounds(x, y, w, 24);
			Controls.Add(t);
			return t;
		}
		private NumericUpDown number(ref int x, int y, int w, int max, int value, string unit)
		{
			NumericUpDown	n	= new NumericUpDown();
			n.Maximum	= max;
			n.Value		= Math.Min(max, value);
			n.SetBounds(x, y, w, 24);
			Controls.Add(n);
			Label	l	= new Label();
			l.Text		= unit;
			l.AutoSize	= true;
			l.Location	= new Point(x + w + 2, y + 3);
			Controls.Add(l);
			x	+= w + l.PreferredWidth + 10;
			return n;
		}
		private Button button(string s, int x, int y, int w, int h)
		{
			Button	b	= new Button();
			b.Text	= s;
			b.SetBounds(x, y, w, h);
			Controls.Add(b);
			return b;
		}
	}
}
