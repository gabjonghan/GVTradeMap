/*-------------------------------------------------------------------------

 타이머 창
 타로 카드·기간제 아이템 등의 남은 시간을 직접 적어 둔다(database/user_timers.cs)
 디자이너를 쓰지 않고 코드로 만든다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class timer_form : Form
	{
		private GvoDatabase	m_db;
		private ListView	m_view;
		private Button		m_add, m_edit, m_restart, m_delete, m_close;
		private Timer		m_tick;

		static public void Show(IWin32Window owner, GvoDatabase db)
		{
			using(timer_form dlg = new timer_form(db)){
				dlg.ShowDialog(owner);
			}
		}

		public timer_form(GvoDatabase db)
		{
			m_db			= db;
			Text			= "타이머";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;

			float	dpi	= Useful.GetSystemDpiRatio();
			int		pad	= (int)(10 * dpi);
			int		bw	= (int)(96 * dpi);
			int		bh	= (int)(28 * dpi);
			int		vw	= (int)(470 * dpi);
			int		vh	= (int)(230 * dpi);

			m_view	= new ListView();
			m_view.View				= View.Details;
			m_view.FullRowSelect	= true;
			m_view.HideSelection	= false;
			m_view.MultiSelect		= false;
			m_view.GridLines		= true;
			m_view.SetBounds(pad, pad, vw, vh);
			m_view.Columns.Add("종류", (int)(95 * dpi));
			m_view.Columns.Add("이름", (int)(140 * dpi));
			m_view.Columns.Add("남은 시간", (int)(105 * dpi));
			m_view.Columns.Add("끝나는 시각", (int)(120 * dpi));
			m_view.SelectedIndexChanged	+= delegate{	update_buttons();	};
			m_view.DoubleClick			+= delegate{	edit_selected();	};
			Controls.Add(m_view);
			Useful.SetDoubleBuffered(m_view);		// 깜박이지 않게, 배율이 다른 모니터로 가면 칸 너비를 맞추게

			int	x	= pad * 2 + vw;
			m_add		= add_button("추가...", x, pad, bw, bh);
			m_edit		= add_button("고치기...", x, pad + (bh + pad / 2), bw, bh);
			m_restart	= add_button("다시 시작", x, pad + (bh + pad / 2) * 2, bw, bh);
			m_delete	= add_button("지우기", x, pad + (bh + pad / 2) * 3, bw, bh);
			m_close		= add_button("닫기", x, pad + vh - bh, bw, bh);
			m_add.Click		+= delegate{	edit(null);	};
			m_edit.Click	+= delegate{	edit_selected();	};
			m_restart.Click	+= delegate{
				user_timers.timer	t	= selected();
				if(t == null)	return;
				t.Start(TimeSpan.FromSeconds(Math.Max(60, t.seconds)));
				m_db.Timers.Save();
				fill();
			};
			m_delete.Click	+= delegate{
				user_timers.timer	t	= selected();
				if(t == null)	return;
				m_db.Timers.List.Remove(t);
				m_db.Timers.Save();
				fill();
			};
			m_close.DialogResult	= DialogResult.Cancel;
			CancelButton			= m_close;

			Label	help	= new Label();
			help.AutoSize	= true;
			help.Text		= "실제 시간으로 셉니다. 앱을 꺼 둔 동안에도 흐르고, 하루 전·10분 전·끝났을 때 알립니다.";
			help.Location	= new Point(pad, pad * 2 + vh);
			Controls.Add(help);

			ClientSize	= new Size(x + bw + pad, help.Bottom + pad + help.PreferredHeight);

			m_tick			= new Timer();
			m_tick.Interval	= 30 * 1000;
			m_tick.Tick		+= delegate{	fill();	};
			m_tick.Start();
			fill();
		}

		protected override void Dispose(bool disposing)
		{
			if(disposing && (m_tick != null))	m_tick.Dispose();
			base.Dispose(disposing);
		}

		private Button add_button(string text, int x, int y, int w, int h)
		{
			Button	b	= new Button();
			b.Text		= text;
			b.SetBounds(x, y, w, h);
			Controls.Add(b);
			return b;
		}

		private user_timers.timer selected()
		{
			if(m_view.SelectedItems.Count == 0)	return null;
			return m_view.SelectedItems[0].Tag as user_timers.timer;
		}

		private void update_buttons()
		{
			bool	on	= selected() != null;
			m_edit.Enabled		= on;
			m_restart.Enabled	= on;
			m_delete.Enabled	= on;
		}

		private void fill()
		{
			user_timers.timer	keep	= selected();
			m_view.BeginUpdate();
			m_view.Items.Clear();
			foreach(user_timers.timer t in m_db.Timers.Sorted){
				ListViewItem	item	= new ListViewItem(t.kind);
				item.SubItems.Add(m_db.Timers.Who(t) + t.name);
				item.SubItems.Add(t.RemainLong);
				item.SubItems.Add(t.EndString);
				item.Tag		= t;
				if(t.IsDone)	item.ForeColor	= Color.Gray;
				m_view.Items.Add(item);
				if(t == keep)	item.Selected	= true;
			}
			m_view.EndUpdate();
			update_buttons();
		}

		private void edit_selected()
		{
			user_timers.timer	t	= selected();
			if(t != null)	edit(t);
		}

		private void edit(user_timers.timer t)
		{
			using(timer_edit_form dlg = new timer_edit_form(m_db, t)){
				if(dlg.ShowDialog(this) != DialogResult.OK)	return;
				if(t == null){
					t	= new user_timers.timer();
					m_db.Timers.List.Add(t);
				}
				t.kind		= dlg.Kind;
				t.name		= dlg.TimerName;
				t.chr		= dlg.Char;
				t.seconds	= 0;
				if(dlg.IsLength)	t.Start(dlg.Length);
				else				t.SetEnd(dlg.End);
				m_db.Timers.Save();
				fill();
			}
		}
	}

	/*-------------------------------------------------------------------------
	 타이머 하나를 넣거나 고친다
	---------------------------------------------------------------------------*/
	public class timer_edit_form : Form
	{
		private GvoDatabase		m_db;
		private ComboBox		m_kind, m_name, m_who;
		private RadioButton		m_by_length, m_by_end;
		private NumericUpDown	m_days, m_hours, m_minutes;
		private DateTimePicker	m_end;

		public int Char{			get{	return m_db.Chars.List[Math.Max(0, m_who.SelectedIndex)].id;	}}
		public string Kind{			get{	return m_kind.Text;	}}
		public string TimerName{	get{	return m_name.Text.Trim();	}}
		public bool IsLength{		get{	return m_by_length.Checked;	}}
		public TimeSpan Length{		get{	return new TimeSpan((int)m_days.Value, (int)m_hours.Value, (int)m_minutes.Value, 0);	}}
		public DateTime End{		get{	return m_end.Value;	}}

		public timer_edit_form(GvoDatabase db, user_timers.timer t)
		{
			m_db			= db;
			Text			= (t == null)? "타이머 추가": "타이머 고치기";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;

			float	dpi		= Useful.GetSystemDpiRatio();
			int		pad		= (int)(10 * dpi);
			int		row		= (int)(32 * dpi);
			int		lw		= (int)(100 * dpi);
			int		cw		= (int)(250 * dpi);
			int		y		= pad;

			add_label("캐릭터", pad, y);
			m_who	= new ComboBox();
			m_who.DropDownStyle	= ComboBoxStyle.DropDownList;
			foreach(char_profile p in db.Chars.List)	m_who.Items.Add(p.FullName);
			m_who.SelectedIndex	= Math.Max(0, db.Chars.List.IndexOf(db.Chars.Get((t != null)? t.chr: db.GameInfo.DoneChar)));
			m_who.SetBounds(pad + lw, y, cw, row);
			Controls.Add(m_who);
			y	+= row;

			add_label("종류", pad, y);
			m_kind	= new ComboBox();
			m_kind.DropDownStyle	= ComboBoxStyle.DropDownList;
			m_kind.Items.AddRange(user_timers.KINDS);
			m_kind.SetBounds(pad + lw, y, cw, row);
			Controls.Add(m_kind);
			y	+= row;

			add_label("이름", pad, y);
			m_name	= new ComboBox();
			m_name.DropDownStyle	= ComboBoxStyle.DropDown;
			m_name.SetBounds(pad + lw, y, cw, row);
			Controls.Add(m_name);
			y	+= row + pad / 2;

			m_by_length	= add_radio("남은 시간", pad, y, lw);
			int	nw	= (int)(50 * dpi);
			int	x	= pad + lw;
			m_days		= add_number(ref x, y, nw, 999, "일");
			m_hours		= add_number(ref x, y, nw, 23, "시간");
			m_minutes	= add_number(ref x, y, nw, 59, "분");
			y	+= row;

			m_by_end	= add_radio("끝나는 시각", pad, y, lw);
			m_end		= new DateTimePicker();
			m_end.Format		= DateTimePickerFormat.Custom;
			m_end.CustomFormat	= "yyyy-MM-dd HH:mm";
			m_end.SetBounds(pad + lw, y, (int)(170 * dpi), row);
			Controls.Add(m_end);
			y	+= row + pad;

			int		bw	= (int)(90 * dpi);
			int		bh	= (int)(28 * dpi);
			int		right	= Math.Max(pad + lw + cw, x);
			Button	ok		= new Button();
			ok.Text			= "확인";
			ok.SetBounds(right - bw * 2 - pad / 2, y, bw, bh);
			ok.Click		+= new EventHandler(ok_Click);
			Controls.Add(ok);
			Button	cancel	= new Button();
			cancel.Text		= "취소";
			cancel.SetBounds(right - bw, y, bw, bh);
			cancel.DialogResult	= DialogResult.Cancel;
			Controls.Add(cancel);
			AcceptButton	= ok;
			CancelButton	= cancel;
			ClientSize		= new Size(right + pad, y + bh + pad);

			m_kind.SelectedIndexChanged	+= delegate{	fill_names();	};
			m_by_length.CheckedChanged	+= delegate{	update_enable();	};

			if(t == null){
				m_kind.SelectedIndex	= 0;
				m_by_length.Checked		= true;
				m_days.Value			= 1;
				m_end.Value				= DateTime.Now.AddDays(1);
			}else{
				int	index	= Array.IndexOf(user_timers.KINDS, t.kind);
				m_kind.SelectedIndex	= (index < 0)? user_timers.KINDS.Length - 1: index;
				m_name.Text				= t.name;
				// 고칠 때는 지금 남은 시간을 보인다
				TimeSpan	r	= t.Remain;
				if(r.Ticks < 0)	r	= TimeSpan.Zero;
				m_by_length.Checked		= true;
				m_days.Value			= Math.Min(999, r.Days);
				m_hours.Value			= r.Hours;
				m_minutes.Value			= r.Minutes;
				m_end.Value				= (t.end > m_end.MinDate)? t.end: DateTime.Now;
			}
			update_enable();
		}

		private void add_label(string text, int x, int y)
		{
			Label	l	= new Label();
			l.AutoSize	= true;
			l.Text		= text;
			l.Location	= new Point(x, y + 3);
			Controls.Add(l);
		}
		private RadioButton add_radio(string text, int x, int y, int w)
		{
			RadioButton	r	= new RadioButton();
			r.Text		= text;
			r.AutoSize	= true;
			r.Location	= new Point(x, y + 1);
			Controls.Add(r);
			return r;
		}
		private NumericUpDown add_number(ref int x, int y, int w, int max, string unit)
		{
			NumericUpDown	n	= new NumericUpDown();
			n.Maximum	= max;
			n.SetBounds(x, y, w, 20);
			Controls.Add(n);
			x	+= w + 2;
			Label	l	= new Label();
			l.AutoSize	= true;
			l.Text		= unit;
			l.Location	= new Point(x, y + 3);
			Controls.Add(l);
			x	+= l.PreferredWidth + 6;
			return n;
		}

		// 종류에 맞는 이름을 고를 수 있게 넣는다(직접 적어도 된다)
		private void fill_names()
		{
			string	text	= m_name.Text;
			m_name.Items.Clear();
			if(m_kind.SelectedIndex == 0){
				foreach(game_info.category c in m_db.GameInfo.categories){
					if(c.name != "타로 카드")	continue;
					foreach(game_info.point p in c.points)	m_name.Items.Add(p.name);
				}
			}
			m_name.Text	= text;
		}

		private void update_enable()
		{
			bool	on	= m_by_length.Checked;
			m_days.Enabled		= on;
			m_hours.Enabled		= on;
			m_minutes.Enabled	= on;
			m_end.Enabled		= !on;
		}

		private void ok_Click(object sender, EventArgs e)
		{
			if(TimerName == ""){
				MessageBox.Show(this, "이름을 적어 주세요.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
				m_name.Focus();
				return;
			}
			if(IsLength && (Length.TotalMinutes < 1)){
				MessageBox.Show(this, "남은 시간을 1분 이상으로 넣어 주세요.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}
			if(!IsLength && (End <= DateTime.Now)){
				MessageBox.Show(this, "끝나는 시각이 이미 지났습니다.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
				return;
			}
			DialogResult	= DialogResult.OK;
		}
	}
}
