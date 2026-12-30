/*-------------------------------------------------------------------------

 항해 계획에 장소 넣기: 이름을 적어 찾고 출발지·중계지·목적지로 넣는다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class voyage_place_form : Form
	{
		public enum role{	start, via, goal	}
		public delegate void AddHandler(role r, GvoWorldInfo.Info place);

		private GvoDatabase		m_db;
		private AddHandler		m_add;
		private TextBox			m_find;
		private ListBox			m_list;
		private Label			m_state;
		private List<GvoWorldInfo.Info>	m_hits	= new List<GvoWorldInfo.Info>();

		public voyage_place_form(GvoDatabase db, AddHandler add)
		{
			m_db			= db;
			m_add			= add;
			Text			= "항해 계획에 장소 넣기";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;
			float	dpi	= Useful.GetSystemDpiRatio();
			int		pad	= (int)(12 * dpi), w	= (int)(360 * dpi), bh	= (int)(28 * dpi), gap	= (int)(6 * dpi);

			Label	l	= new Label();
			l.AutoSize	= true;
			l.Text		= "장소 이름";
			l.Location	= new Point(pad, pad + 3);
			Controls.Add(l);
			int		x	= pad + l.PreferredWidth + gap;
			m_find		= new TextBox();
			m_find.SetBounds(x, pad, pad + w - x, 20);
			m_find.TextChanged	+= delegate{	update_list();	};
			m_find.KeyDown		+= delegate(object s, KeyEventArgs e){
				// 적으면서 위아래 키로 고른다
				int	d	= (e.KeyCode == Keys.Down)? 1: (e.KeyCode == Keys.Up)? -1: 0;
				if((d == 0) || (m_hits.Count == 0))	return;
				m_list.SelectedIndex	= Math.Max(0, Math.Min(m_hits.Count - 1, m_list.SelectedIndex + d));
				e.Handled	= true;
			};
			Controls.Add(m_find);

			int		y	= m_find.Bottom + gap;
			m_list		= new ListBox();
			m_list.IntegralHeight	= false;
			m_list.SetBounds(pad, y, w, (int)(220 * dpi));
			Controls.Add(m_list);
			y	= m_list.Bottom + gap;

			int	bw	= (w - gap * 2) / 3;
			add_button("출발지로", pad, y, bw, bh, role.start);
			add_button("중계지로", pad + bw + gap, y, bw, bh, role.via);
			AcceptButton	= add_button("목적지로", pad + (bw + gap) * 2, y, bw, bh, role.goal);
			y	+= bh + gap;

			Button	close	= new Button();
			close.Text		= "닫기";
			close.SetBounds(pad + (bw + gap) * 2, y, bw, bh);
			close.DialogResult	= DialogResult.Cancel;
			Controls.Add(close);
			CancelButton	= close;
			m_state			= new Label();
			m_state.AutoEllipsis	= true;
			m_state.TextAlign	= ContentAlignment.MiddleLeft;
			m_state.SetBounds(pad, y, (bw + gap) * 2 - gap, bh);
			Controls.Add(m_state);
			ClientSize		= new Size(w + pad * 2, y + bh + pad);
			update_list();
			ActiveControl	= m_find;
		}
		private Button add_button(string text, int x, int y, int w, int h, role r)
		{
			Button	b	= new Button();
			b.Text		= text;
			b.SetBounds(x, y, w, h);
			b.Click		+= delegate{
				if((m_list.SelectedIndex < 0) || (m_list.SelectedIndex >= m_hits.Count)){	m_state.Text	= "목록에서 장소를 골라 주세요";	return;	}
				GvoWorldInfo.Info	i	= m_hits[m_list.SelectedIndex];
				m_add(r, i);
				m_state.Text	= text + " 넣음: " + i.Name;
				m_find.Focus();
				m_find.SelectAll();
			};
			Controls.Add(b);
			return b;
		}
		private void update_list()
		{
			string	find	= m_find.Text.Trim().Replace(" ", "");
			m_hits.Clear();
			foreach(GvoWorldInfo.Info i in m_db.World.World){
				if((find == "") || (i.Name.Replace(" ", "").IndexOf(find, StringComparison.OrdinalIgnoreCase) >= 0))	m_hits.Add(i);
			}
			// 적은 말로 시작하는 것, 도시가 먼저
			m_hits.Sort(delegate(GvoWorldInfo.Info a, GvoWorldInfo.Info b){
				int	c	= rank(a, find).CompareTo(rank(b, find));
				return (c != 0)? c: string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
			});
			m_list.BeginUpdate();
			m_list.Items.Clear();
			foreach(GvoWorldInfo.Info i in m_hits)	m_list.Items.Add(i.Name + "   (" + i.InfoTypeStr + ")");
			if(m_hits.Count > 0)	m_list.SelectedIndex	= 0;
			m_list.EndUpdate();
		}
		static private int rank(GvoWorldInfo.Info i, string find)
		{
			bool	is_head	= (find != "") && i.Name.Replace(" ", "").StartsWith(find, StringComparison.OrdinalIgnoreCase);
			return (is_head? 0: 2) + ((i.InfoType == GvoWorldInfo.InfoType.City)? 0: 1);
		}
	}
}
