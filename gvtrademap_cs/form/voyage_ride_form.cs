/*-------------------------------------------------------------------------

 항해 계획의 이동 수단·조건 고르기 (사용자 요청 2026-12-31)
 교역품, 육로·철도·운하·캐러밴, 배의 속도를 한 창에서 고른다. 고른 조건에서 쓸 수 있는 길이 바로 보인다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class voyage_ride_form : Form
	{
		private GlobalSettings	m_setting, m_work;
		private voyage_rides	m_rides;
		private ComboBox		m_cargo;
		private CheckBox		m_timed, m_poseidon, m_auto;
		private CheckBox[]		m_kinds;
		private NumericUpDown	m_knot, m_sec;
		private ListView		m_list;
		private Label			m_need;

		public voyage_ride_form(GlobalSettings setting, voyage_rides rides)
		{
			m_setting		= setting;
			m_work			= setting.Clone();
			m_rides			= rides;
			Text			= "항해 계획의 이동 수단";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;
			float	dpi	= Useful.GetSystemDpiRatio();
			int		pad	= (int)(12 * dpi), w	= (int)(560 * dpi), row	= (int)(28 * dpi), gap	= (int)(6 * dpi);
			int		x	= pad + (int)(80 * dpi), y	= pad;

			label("실은 교역품", pad, y);
			m_cargo		= new ComboBox();
			m_cargo.DropDownStyle	= ComboBoxStyle.DropDownList;
			m_cargo.Items.AddRange(voyage_rides.CARGOS);
			m_cargo.SetBounds(x, y, (int)(150 * dpi), row);
			m_cargo.SelectedIndex	= m_work.route_cargo;
			Controls.Add(m_cargo);
			m_poseidon	= check("포세이돈의 가호 (교역품을 싣고 운하·마차)", x + (int)(162 * dpi), y, m_work.route_poseidon);
			y	+= row;
			m_timed		= check("기한 있는 퀘스트 중 (철도·운하를 못 씀)", x + (int)(162 * dpi), y, m_work.route_timed);
			y	+= row + gap;

			label("쓸 수단", pad, y);
			m_kinds		= new CheckBox[voyage_rides.KINDS.Length];
			for(int i=0; i<m_kinds.Length; i++)
				m_kinds[i]	= check(voyage_rides.KINDS[i], x + (int)(90 * dpi) * i, y, voyage_rides.IsKindOn(m_work, i));
			y	+= row + gap;

			m_list		= new ListView();
			m_list.View				= View.Details;
			m_list.FullRowSelect	= true;
			m_list.MultiSelect		= false;
			m_list.HideSelection	= false;
			m_list.HeaderStyle		= ColumnHeaderStyle.Nonclickable;
			m_list.SetBounds(pad, y, w, (int)(190 * dpi));
			int[]		widths	= { 48, 116, 232, 140 };
			string[]	heads	= { "사용", "이름", "길", "교역품" };
			for(int i=0; i<heads.Length; i++)	m_list.Columns.Add(heads[i], (int)(widths[i] * dpi));
			Useful.SetDoubleBuffered(m_list);
			m_list.SelectedIndexChanged	+= delegate{	update_need();	};
			Controls.Add(m_list);
			y	= m_list.Bottom + gap;
			m_need		= new Label();
			m_need.SetBounds(pad, y, w, (int)(48 * dpi));
			m_need.ForeColor	= Color.FromArgb(90, 90, 90);
			Controls.Add(m_need);
			y	= m_need.Bottom + gap;

			label("배의 속도", pad, y);
			float	record	= rides.GetRecordKnot();
			m_auto		= check("지난 항해의 평균 (" + ((record > 0)? record.ToString("0.0") + "kt)": "기록이 없어 20kt)"), x, y, m_work.route_knot <= 0);
			m_knot		= number(x + (int)(240 * dpi), y, 3, 60, (m_work.route_knot > 0)? m_work.route_knot: (record > 0)? (int)Math.Round(record): 20);
			label("kt", m_knot.Right + 4, y);
			y	+= row + gap;
			label("갈아타기", pad, y);
			m_sec		= number(x, y, 0, 999, m_work.route_ride_sec);
			label("초 (한 번 탈 때마다. 뱃길로 가는 시간과 견줘 빠를 때만 씁니다)", m_sec.Right + 4, y);
			y	+= row + gap;

			int		bw	= (int)(90 * dpi);
			button("확인", pad + w - bw * 2 - gap, y, bw, row, DialogResult.OK).Click	+= delegate{	store(m_setting);	};
			button("취소", pad + w - bw, y, bw, row, DialogResult.Cancel);
			ClientSize	= new Size(w + pad * 2, y + row + pad);

			m_cargo.SelectedIndexChanged	+= delegate{	update_list();	};
			foreach(CheckBox c in new CheckBox[]{ m_timed, m_poseidon, m_auto, m_kinds[0], m_kinds[1], m_kinds[2], m_kinds[3] })
				c.CheckedChanged	+= delegate{	update_list();	};
			update_list();
		}
		private void label(string text, int x, int y)
		{
			Label	l	= new Label();
			l.AutoSize	= true;
			l.Text		= text;
			l.Location	= new Point(x, y + 4);
			Controls.Add(l);
		}
		private CheckBox check(string text, int x, int y, bool on)
		{
			CheckBox	c	= new CheckBox();
			c.AutoSize	= true;
			c.Text		= text;
			c.Location	= new Point(x, y + 2);
			c.Checked	= on;
			Controls.Add(c);
			return c;
		}
		private NumericUpDown number(int x, int y, int min, int max, int value)
		{
			NumericUpDown	n	= new NumericUpDown();
			n.Minimum	= min;
			n.Maximum	= max;
			n.Value		= Math.Max(min, Math.Min(max, value));
			n.SetBounds(x, y, (int)(60 * Useful.GetSystemDpiRatio()), 20);
			Controls.Add(n);
			return n;
		}
		private Button button(string text, int x, int y, int w, int h, DialogResult r)
		{
			Button	b	= new Button();
			b.Text		= text;
			b.SetBounds(x, y, w, h);
			b.DialogResult	= r;
			Controls.Add(b);
			if(r == DialogResult.OK)	AcceptButton	= b;
			else						CancelButton	= b;
			return b;
		}
		private void store(GlobalSettings s)
		{
			s.route_cargo		= m_cargo.SelectedIndex;
			s.route_timed		= m_timed.Checked;
			s.route_poseidon	= m_poseidon.Checked;
			s.route_rides		= 0;
			for(int i=0; i<m_kinds.Length; i++)	if(m_kinds[i].Checked)	s.route_rides	|= 1 << i;
			s.route_knot		= m_auto.Checked? 0: (int)m_knot.Value;
			s.route_ride_sec	= (int)m_sec.Value;
		}
		private void update_list()
		{
			store(m_work);
			m_knot.Enabled		= !m_auto.Checked;
			m_poseidon.Enabled	= m_cargo.SelectedIndex > 0;
			int		at	= (m_list.SelectedIndices.Count > 0)? m_list.SelectedIndices[0]: 0;
			m_list.BeginUpdate();
			m_list.Items.Clear();
			foreach(voyage_rides.ride r in m_rides.Rides){
				bool			on	= m_rides.IsUsable(r, m_work);
				string			way	= r.from + (r.is_oneway? " → ": " ↔ ") + r.to + ((r.via.Length > 0)? " (" + String.Join(", ", r.via) + ")": "");
				ListViewItem	i	= new ListViewItem(new string[]{ on? "○": "×", r.name, way, r.CargoText });
				if(!on)	i.ForeColor	= Color.Gray;
				i.Tag	= r;
				m_list.Items.Add(i);
			}
			if(at < m_list.Items.Count)	m_list.Items[at].Selected	= true;
			m_list.EndUpdate();
			update_need();
		}
		private void update_need()
		{
			if(m_list.SelectedItems.Count == 0)	return;
			voyage_rides.ride	r	= (voyage_rides.ride)m_list.SelectedItems[0].Tag;
			m_need.Text	= r.name + ": " + (r.is_timed? "": "기한 있는 퀘스트 중에는 못 씀. ") + r.need;
		}
	}
}
