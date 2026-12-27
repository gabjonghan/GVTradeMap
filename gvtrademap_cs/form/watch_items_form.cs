/*-------------------------------------------------------------------------

 관심 품목 설정
 문화권마다 5개까지. 그 문화권의 도시에 다섯 칸으로 시세가 나온다(watch_prices)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class watch_items_form : Form
	{
		private watch_prices	m_watch;
		private ComboBox		m_culture;
		private TextBox			m_find;			// 위: 품목 찾기(적는 대로 아래 목록이 걸러진다)
		private ListBox			m_hits;
		private Button			m_add;
		private ListBox			m_list;			// 아래: 넣어 둔 품목(지우기, 순서 바꾸기)
		private Button			m_up, m_down, m_del;
		private List<string>	m_names	= new List<string>();
		private CheckBox		m_show;
		private Label			m_summary;
		private List<int>		m_cultures	= new List<int>();
		private Dictionary<int, List<string>>	m_work	= new Dictionary<int, List<string>>();
		private int				m_current	= -1;

		// 교역품의 분류(item/items.xml 의 type)
		static private readonly string[]	TRADE_TYPES	= new string[]{
			"식료품", "조미료", "잡화", "의약품", "가축", "주류", "광석", "염료", "공업품", "기호품", "섬유", "직물",
			"무기류", "총포류", "공예품", "미술품", "향신료", "귀금속", "향료", "보석",
		};

		static public void Show(IWin32Window owner, GvoDatabase db, watch_prices watch, int culture)
		{
			using(watch_items_form dlg = new watch_items_form(db, watch, culture)){
				dlg.ShowDialog(owner);
			}
		}

		public watch_items_form(GvoDatabase db, watch_prices watch, int culture)
		{
			m_watch			= watch;
			Text			= "관심 품목";
			Font			= SystemFonts.MessageBoxFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;

			float	dpi	= Useful.GetDpiRatio();
			int		pad	= (int)(12 * dpi);
			int		lw	= (int)(70 * dpi);
			int		cw	= (int)(300 * dpi);
			int		rh	= (int)(30 * dpi);
			int		y	= pad;

			Label	head	= new Label();
			head.Text		= "문화권마다 관심 품목을 5개까지 넣습니다. 위에서 찾아 넣고, 아래에서 지우거나 순서를 바꿉니다.\n그 문화권의 도시 기호 아래에 같은 순서의 칸으로 시세가 나옵니다.\n(게임 화면에서 읽었거나 공유받은 시세만 나옵니다)";
			head.SetBounds(pad, y, lw + cw, (int)(54 * dpi));
			Controls.Add(head);
			y	+= head.Height + pad / 2;

			// 문화권: 도시가 있는 것만
			SortedDictionary<int, int>	counts	= new SortedDictionary<int, int>();
			foreach(GvoWorldInfo.Info i in db.World.Cities){
				int	c	= (int)i.CulturalSphere, n;
				if(c == (int)GvoWorldInfo.CulturalSphere.Unknown)	continue;
				counts.TryGetValue(c, out n);
				counts[c]	= n + 1;
			}
			add_label("문화권", pad, y, lw, rh);
			m_culture	= new ComboBox();
			m_culture.DropDownStyle	= ComboBoxStyle.DropDownList;
			m_culture.SetBounds(pad + lw, y, cw, rh);
			foreach(KeyValuePair<int, int> kv in counts){
				m_cultures.Add(kv.Key);
				m_work[kv.Key]	= watch.GetItems(kv.Key);
			}
			Controls.Add(m_culture);
			y	+= rh + pad / 2;

			// 품목 이름
			List<string>	names	= m_names;
			List<string>	types	= new List<string>(TRADE_TYPES);
			foreach(ItemDatabaseCustom.Data d in db.ItemDatabase){
				if(types.Contains(d.Type) && !names.Contains(d.Name))	names.Add(d.Name);
			}
			names.Sort(StringComparer.CurrentCulture);
			int		bw2	= (int)(80 * dpi);
			// 위: 찾아서 넣기. 적는 대로 이름에 그 글자가 든 교역품이 아래에 나온다
			add_label("품목 찾기", pad, y, lw, rh);
			m_find	= new TextBox();
			m_find.SetBounds(pad + lw, y, cw - bw2 - pad / 2, rh);
			m_find.TextChanged	+= delegate{	fill_hits();	};
			m_find.KeyDown	+= delegate(object s, KeyEventArgs e){
				if(e.KeyCode == Keys.Enter){
					e.Handled	= e.SuppressKeyPress	= true;		// Enter 는 창을 닫지 않고 고른 품목을 넣는다
					add_item();
				}else if((e.KeyCode == Keys.Down) || (e.KeyCode == Keys.Up)){
					e.Handled	= true;
					int	n	= m_hits.SelectedIndex + ((e.KeyCode == Keys.Down)? 1: -1);
					if((n >= 0) && (n < m_hits.Items.Count))	m_hits.SelectedIndex	= n;
				}
			};
			Controls.Add(m_find);
			m_add	= new Button();
			m_add.Text	= "넣기";
			m_add.SetBounds(pad + lw + cw - bw2, y - 1, bw2, (int)(26 * dpi));
			m_add.Click	+= delegate{	add_item();	};
			Controls.Add(m_add);
			y	+= rh;
			m_hits	= new ListBox();
			m_hits.IntegralHeight	= false;
			m_hits.SetBounds(pad + lw, y, cw - bw2 - pad / 2, (int)(22 * dpi) * 6 + 6);
			m_hits.SelectedIndexChanged	+= delegate{	update_buttons();	};
			m_hits.DoubleClick	+= delegate{	add_item();	};
			Controls.Add(m_hits);
			y	+= m_hits.Height + pad;

			// 아래: 넣어 둔 품목. 지우거나 순서만 바꾼다
			add_label("관심 품목", pad, y, lw, rh);
			m_list	= new ListBox();
			m_list.IntegralHeight	= false;
			m_list.SetBounds(pad + lw, y, cw - bw2 - pad / 2, (int)(22 * dpi) * watch_prices.MAX_ITEMS + 6);
			m_list.SelectedIndexChanged	+= delegate{	update_buttons();	};
			m_list.KeyDown	+= delegate(object s, KeyEventArgs e){	if(e.KeyCode == Keys.Delete)	del_item();	};
			Controls.Add(m_list);
			m_up	= side_button("▲ 위로", y, bw2, dpi, 0);
			m_down	= side_button("▼ 아래로", y, bw2, dpi, 1);
			m_del	= side_button("삭제", y, bw2, dpi, 2);
			m_up.Click		+= delegate{	move_item(-1);	};
			m_down.Click	+= delegate{	move_item(1);	};
			m_del.Click		+= delegate{	del_item();	};
			y	+= m_list.Height + pad / 2;

			m_summary	= new Label();
			m_summary.ForeColor	= SystemColors.GrayText;
			m_summary.SetBounds(pad, y, lw + cw, (int)(36 * dpi));
			Controls.Add(m_summary);
			y	+= m_summary.Height + pad / 2;

			m_show	= new CheckBox();
			m_show.Text		= "관심 품목의 시세를 지도에 표시";
			m_show.Checked	= watch.IsShow;
			m_show.SetBounds(pad, y, lw + cw, rh);
			Controls.Add(m_show);
			y	+= rh + pad / 2;

			int		bw	= (int)(90 * dpi);
			Button	ok	= new Button();
			ok.Text		= "확인";
			ok.SetBounds(pad + lw + cw - bw * 2 - pad / 2, y, bw, (int)(28 * dpi));
			ok.Click	+= delegate{	store();	DialogResult	= DialogResult.OK;	};
			Button	cancel	= new Button();
			cancel.Text	= "취소";
			cancel.SetBounds(pad + lw + cw - bw, y, bw, (int)(28 * dpi));
			cancel.DialogResult	= DialogResult.Cancel;
			Controls.Add(ok);
			Controls.Add(cancel);
			CancelButton	= cancel;
			ClientSize	= new Size(pad * 2 + lw + cw, y + (int)(28 * dpi) + pad);

			fill_cultures();
			int	index	= m_cultures.IndexOf(culture);
			m_culture.SelectedIndex	= (index >= 0)? index: 0;
			m_culture.SelectedIndexChanged	+= delegate{	show(m_cultures[m_culture.SelectedIndex]);	};
			show(m_cultures[m_culture.SelectedIndex]);
		}

		private void add_label(string text, int x, int y, int w, int h)
		{
			Label	l	= new Label();
			l.Text		= text;
			l.TextAlign	= ContentAlignment.MiddleLeft;
			l.SetBounds(x, y, w, h - 4);
			Controls.Add(l);
		}
		// 문화권 목록(정해 둔 품목 수를 함께 적는다)
		private void fill_cultures()
		{
			int	sel	= m_culture.SelectedIndex;
			m_culture.BeginUpdate();
			m_culture.Items.Clear();
			foreach(int c in m_cultures){
				int	n	= m_work[c].Count;
				m_culture.Items.Add(GvoWorldInfo.GetCulturalSphereString((GvoWorldInfo.CulturalSphere)c) + ((n > 0)? "  (" + n.ToString() + "개)": ""));
			}
			m_culture.EndUpdate();
			if(sel >= 0)	m_culture.SelectedIndex	= sel;
		}
		private Button side_button(string text, int y, int w, float dpi, int index)
		{
			Button	b	= new Button();
			b.Text		= text;
			b.SetBounds(m_list.Right + (int)(6 * dpi), y + index * (int)(30 * dpi), w, (int)(26 * dpi));
			Controls.Add(b);
			return b;
		}
		private void show(int culture)
		{
			m_current	= culture;
			int	sel	= m_list.SelectedIndex;
			m_list.BeginUpdate();
			m_list.Items.Clear();
			List<string>	list	= m_work[culture];
			for(int i=0; i<list.Count; i++)	m_list.Items.Add((i + 1).ToString() + "번 칸  " + list[i]);
			m_list.EndUpdate();
			if(list.Count > 0)	m_list.SelectedIndex	= Math.Max(0, Math.Min(sel, list.Count - 1));
			int	total	= 0, spheres	= 0;
			foreach(List<string> l in m_work.Values){
				if(l.Count == 0)	continue;
				total	+= l.Count;
				spheres++;
			}
			m_summary.Text	= (spheres == 0)? "아직 정한 문화권이 없습니다.": "정해 둔 것: 문화권 " + spheres.ToString() + "곳, 품목 " + total.ToString() + "개";
			fill_hits();
		}
		private void update_buttons()
		{
			if((m_current < 0) || (m_del == null))	return;
			List<string>	list	= m_work[m_current];
			int	sel	= m_list.SelectedIndex;
			bool	full	= list.Count >= watch_prices.MAX_ITEMS;
			m_add.Enabled	= !full && (m_hits.SelectedIndex >= 0);
			m_add.Text		= full? "가득 참": "넣기";
			m_del.Enabled	= sel >= 0;
			m_up.Enabled	= sel > 0;
			m_down.Enabled	= (sel >= 0) && (sel < list.Count - 1);
		}
		// 찾는 말이 이름에 든 교역품(앞에서 맞는 것 먼저). 이미 넣은 것은 뺀다
		private void fill_hits()
		{
			if(m_current < 0)	return;
			string	key	= m_find.Text.Trim();
			List<string>	list	= m_work[m_current];
			List<string>	head	= new List<string>(), rest	= new List<string>();
			foreach(string n in m_names){
				if(list.Contains(n))	continue;
				int	at	= (key == "")? 0: n.IndexOf(key, StringComparison.CurrentCultureIgnoreCase);
				if(at == 0)	head.Add(n);
				else if(at > 0)	rest.Add(n);
			}
			head.AddRange(rest);
			m_hits.BeginUpdate();
			m_hits.Items.Clear();
			m_hits.Items.AddRange(head.ToArray());
			m_hits.EndUpdate();
			if((key != "") && (head.Count > 0))	m_hits.SelectedIndex	= 0;
			update_buttons();
		}
		// 고른 품목을 지금 문화권에 넣는다
		private void add_item()
		{
			if((m_current < 0) || (m_hits.SelectedIndex < 0))	return;
			List<string>	list	= m_work[m_current];
			if(list.Count >= watch_prices.MAX_ITEMS)	return;
			string	n	= (string)m_hits.SelectedItem;
			if(!list.Contains(n))	list.Add(n);
			m_find.Text	= "";
			show(m_current);
			m_list.SelectedIndex	= list.IndexOf(n);
			fill_cultures();
			m_find.Focus();
		}
		private void del_item()
		{
			int	sel	= m_list.SelectedIndex;
			if((m_current < 0) || (sel < 0))	return;
			m_work[m_current].RemoveAt(sel);
			show(m_current);
			fill_cultures();
		}
		private void move_item(int d)
		{
			int	sel	= m_list.SelectedIndex;
			if(m_current < 0)	return;
			List<string>	list	= m_work[m_current];
			if((sel < 0) || (sel + d < 0) || (sel + d >= list.Count))	return;
			string	t	= list[sel];
			list.RemoveAt(sel);
			list.Insert(sel + d, t);
			show(m_current);
			m_list.SelectedIndex	= sel + d;
		}
		private void store()
		{
			foreach(KeyValuePair<int, List<string>> kv in m_work)	m_watch.SetItems(kv.Key, kv.Value);
			m_watch.SetShow(m_show.Checked);
			m_watch.Apply();
		}
	}
}
