/*-------------------------------------------------------------------------

 관심 품목 고르기(사용자 요청 2026-12-30: 대시보드처럼. 무엇을 넣었는지, 어떻게 찾는지 한눈에 보이게)
 왼쪽: 어디에 무엇을 넣었는지(살 품목 한 줄 + 문화권마다 한 줄)
 오른쪽 위: 고른 곳에 넣은 품목의 표(줄의 단추로 빼고 순서를 바꾼다)
 오른쪽 아래: 넣을 품목(찾기 + 추천·남만·특선·육메·금·보석·명산·전체 칩). 줄의 단추로 넣고 뺀다
 추천은 world/recommend.xml(trade_recommend, tools/make_recommend.py)
 표시 기준(watch_prices.options)은 이 창이 아니라 설정 창의 "세계 화면·시세" 쪽에 둔다(watch_option_box. 사용자 요청 2026-12-30)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class watch_items_form : Form
	{
		// 넣을 품목의 한 줄
		private class good
		{
			public string	name, type, kind = "", why = "", tip = "", shop = "";		// shop: 파는 도시("툼베스 외 2")
			public int		shops, price, order = int.MaxValue;
		}
		private GvoDatabase		m_db;
		private watch_prices	m_watch;
		private ListView		m_places, m_chosen, m_goods;
		private Label			m_title, m_count, m_hint;
		private TextBox			m_find;
		private Button			m_fill, m_fill_all, m_clear, m_clear_all;
		private RadioButton[]	m_chips;
		private Dictionary<int, List<string>>	m_work	= new Dictionary<int, List<string>>();
		private Dictionary<string, good>		m_all	= new Dictionary<string, good>();		// 모든 교역품(이름, 분류, 기본가)
		private Dictionary<string, Color>		m_type_colors	= new Dictionary<string, Color>();
		private List<good>		m_list	= new List<good>();		// 아래 표에 보일 수 있는 줄(지금 고른 곳의 것)
		private int				m_current	= int.MinValue;
		private Font			m_bold;
		private float			m_dpi;
		public const int		BUY	= 1000;		// "살 품목" 줄(문화권 번호와 겹치지 않는 값)
		private int max_items{	get{	return (m_current == BUY)? watch_prices.MAX_BUYS: watch_prices.MAX_ITEMS;	}}

		static private readonly string[]	CHIPS	= new string[]{ "추천", "남만", "특선", "육메", "금·보석", "명산", "전체" };
		// 왼쪽 표의 묶음(문화권 번호의 끝)
		static private readonly string[]	REGIONS	= new string[]{ "유럽·지중해", "아프리카·중동·인도", "동남아시아·오세아니아", "아메리카", "동아시아" };
		static private int region_of(int culture)
		{
			switch((GvoWorldInfo.CulturalSphere)culture){
			case GvoWorldInfo.CulturalSphere.WestAfrica:
			case GvoWorldInfo.CulturalSphere.EastAfrica:
			case GvoWorldInfo.CulturalSphere.Arab:
			case GvoWorldInfo.CulturalSphere.Persia:
			case GvoWorldInfo.CulturalSphere.India:				return 1;
			case GvoWorldInfo.CulturalSphere.Indochina:
			case GvoWorldInfo.CulturalSphere.SoutheastAsia:
			case GvoWorldInfo.CulturalSphere.Oceania:			return 2;
			case GvoWorldInfo.CulturalSphere.Caribbean:
			case GvoWorldInfo.CulturalSphere.EastLatinAmerica:
			case GvoWorldInfo.CulturalSphere.WestLatinAmerica:
			case GvoWorldInfo.CulturalSphere.EastNorthAmerica:
			case GvoWorldInfo.CulturalSphere.WestNorthAmerica:	return 3;
			}
			return trade_recommend.IsEast(culture)? 4: 0;
		}
		// 교역품의 분류(item/items.xml 의 type)
		static private readonly string[]	TRADE_TYPES	= new string[]{
			"식료품", "조미료", "잡화", "의약품", "가축", "주류", "광석", "염료", "공업품", "기호품", "섬유", "직물",
			"무기류", "총포류", "공예품", "미술품", "향신료", "귀금속", "향료", "보석",
		};
		static private readonly Color	DIM	= Color.FromArgb(120, 120, 120), LINK = Color.FromArgb(0, 70, 160);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		static private extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wparam, string lparam);

		static public void Show(IWin32Window owner, GvoDatabase db, watch_prices watch, int culture)
		{
			using(watch_items_form dlg = new watch_items_form(db, watch, culture)){
				dlg.ShowDialog(owner);
			}
		}

		public watch_items_form(GvoDatabase db, watch_prices watch, int culture)
		{
			m_db			= db;
			m_watch			= watch;
			Text			= "관심 품목";
			Font			= Control.DefaultFont;
			m_bold			= new Font(Font, FontStyle.Bold);
			FormBorderStyle	= FormBorderStyle.Sizable;
			MaximizeBox		= true;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			ShowIcon		= false;
			StartPosition	= FormStartPosition.CenterParent;
			m_dpi			= Useful.GetSystemDpiRatio();

			int		pad	= px(12), lw = px(330), rw = px(600), h = px(560), bh = px(26);
			ClientSize	= new Size(pad * 3 + lw + rw, h + pad * 2);
			MinimumSize	= new Size(px(780), px(460));

			// 왼쪽: 어디에 무엇을
			Controls.Add(make_label("어디에 무엇을 넣었나", pad, pad, lw, bh, m_bold, AnchorStyles.Top | AnchorStyles.Left));
			m_places	= make_list(pad, pad + bh, lw, h - bh * 2 - pad, AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left);
			m_places.Columns.Add("문화권", px(116));
			m_places.Columns.Add("개수", px(44), HorizontalAlignment.Center);
			m_places.Columns.Add("넣은 품목", lw - px(116 + 44 + 22));
			m_places.HideSelection	= false;
			m_places.ShowGroups		= true;
			m_places.DrawSubItem	+= places_draw;
			m_places.SelectedIndexChanged	+= delegate{
				if(m_places.SelectedItems.Count > 0)	show((int)m_places.SelectedItems[0].Tag);
			};
			// 묶음의 제목이나 문화권을 우클릭하면 한꺼번에 채우고 비운다(사용자 요청 2027-01-01)
			m_places.ContextMenuStrip	= new ContextMenuStrip();
			m_places.ContextMenuStrip.Opening	+= delegate(object s, System.ComponentModel.CancelEventArgs e){
				e.Cancel	= !make_places_menu(m_places.PointToClient(Control.MousePosition));
			};
			m_fill_all	= make_button("빈 문화권을 모두 추천으로 채우기", pad, pad + h - bh, lw - px(96), bh, AnchorStyles.Bottom | AnchorStyles.Left);
			m_fill_all.Click	+= delegate{	fill_empty();	};
			// 확인을 눌러야 저장되므로 묻지 않는다(취소하면 그대로다)
			m_clear_all	= make_button("전부 비우기", pad + lw - px(90), pad + h - bh, px(90), bh, AnchorStyles.Bottom | AnchorStyles.Left);
			m_clear_all.Click	+= delegate{
				foreach(List<string> list in m_work.Values)	list.Clear();
				refresh();
			};

			// 오른쪽 위: 넣은 품목
			int		x	= pad * 2 + lw, y = pad, bw = px(116), cw2 = px(70);
			AnchorStyles	top	= AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
			m_title	= make_label("", x, y, rw - bw - cw2 - px(80), bh, m_bold, top);
			Controls.Add(m_title);
			m_count	= make_label("", x + rw - bw - cw2 - px(80), y, px(72), bh, Font, AnchorStyles.Top | AnchorStyles.Right);
			m_count.TextAlign	= ContentAlignment.MiddleRight;
			Controls.Add(m_count);
			m_fill	= make_button("추천으로 채우기", x + rw - bw - cw2, y, bw - px(4), bh - px(2), AnchorStyles.Top | AnchorStyles.Right);
			m_fill.Click	+= delegate{	fill_recommend(m_current);	refresh();	};
			m_clear	= make_button("비우기", x + rw - cw2, y, cw2, bh - px(2), AnchorStyles.Top | AnchorStyles.Right);
			m_clear.Click	+= delegate{	m_work[m_current].Clear();	refresh();	};
			y	+= bh;
			m_chosen	= make_list(x, y, rw, px(150), top);
			m_chosen.Columns.Add("품목", px(130));
			m_chosen.Columns.Add("분류", px(64), HorizontalAlignment.Center);
			m_chosen.Columns.Add("추천", px(170));
			m_chosen.Columns.Add("아는 시세", px(120));
			m_chosen.Columns.Add("순서", px(46), HorizontalAlignment.Center);
			m_chosen.Columns.Add("", px(46), HorizontalAlignment.Center);
			m_chosen.DrawSubItem	+= goods_draw;
			m_chosen.MouseDown		+= chosen_click;		// MouseClick 은 누른 자리가 아니라 지금 커서의 자리를 준다
			m_chosen.MouseMove		+= list_move;
			m_chosen.KeyDown		+= delegate(object s, KeyEventArgs e){
				if((e.KeyCode == Keys.Delete) && (m_chosen.SelectedItems.Count > 0))	toggle(((good)m_chosen.SelectedItems[0].Tag).name);
			};
			y	+= m_chosen.Height + pad;

			// 오른쪽 아래: 넣을 품목
			Controls.Add(make_label("품목 넣기", x, y, px(70), bh, m_bold, AnchorStyles.Top | AnchorStyles.Left));
			m_find	= new TextBox();
			m_find.SetBounds(x + px(74), y + px(2), px(130), bh);
			m_find.HandleCreated	+= delegate{	SendMessage(m_find.Handle, 0x1501, (IntPtr)1, "이름·분류로 찾기 (예: 후추)");	};	// EM_SETCUEBANNER
			m_find.TextChanged		+= delegate{	fill_goods();	};
			m_find.KeyDown			+= find_key;
			Controls.Add(m_find);
			m_chips	= new RadioButton[CHIPS.Length];
			int		cw	= (rw - px(74 + 130 + 8)) / CHIPS.Length;
			for(int i=0; i<CHIPS.Length; i++){
				RadioButton	c	= m_chips[i]	= new RadioButton();
				c.Appearance	= Appearance.Button;
				c.FlatStyle		= FlatStyle.Flat;
				c.FlatAppearance.BorderColor	= Color.Silver;
				c.FlatAppearance.CheckedBackColor	= Color.FromArgb(255, 240, 170);
				c.TextAlign		= ContentAlignment.MiddleCenter;
				c.BackColor		= Color.White;
				c.TabStop		= false;
				c.SetBounds(x + px(74 + 130 + 8) + cw * i, y, cw - px(3), bh - px(2));
				c.CheckedChanged	+= delegate(object s, EventArgs e){	if(((RadioButton)s).Checked)	fill_goods();	};
				Controls.Add(c);
			}
			y	+= bh + px(4);
			m_goods	= make_list(x, y, rw, pad + h - bh - pad / 2 - y, top | AnchorStyles.Bottom);
			m_goods.VirtualMode	= false;
			m_goods.Columns.Add("품목", px(130));
			m_goods.Columns.Add("분류", px(64), HorizontalAlignment.Center);
			m_goods.Columns.Add("추천", px(164));
			m_goods.Columns.Add("아는 시세", px(120));
			m_goods.Columns.Add("기본가", px(52), HorizontalAlignment.Right);
			m_goods.Columns.Add("", px(46), HorizontalAlignment.Center);
			m_goods.DrawSubItem	+= goods_draw;
			m_goods.MouseDown	+= delegate(object s, MouseEventArgs e){
				ListViewHitTestInfo	t	= m_goods.HitTest(e.Location);
				if((e.Button == MouseButtons.Left) && (t.Item != null) && (t.Item.SubItems.IndexOf(t.SubItem) == 5))	toggle(((good)t.Item.Tag).name);
			};
			m_goods.MouseDoubleClick	+= delegate(object s, MouseEventArgs e){
				ListViewHitTestInfo	t	= m_goods.HitTest(e.Location);
				if((t.Item != null) && (t.Item.SubItems.IndexOf(t.SubItem) != 5))	toggle(((good)t.Item.Tag).name);
			};
			m_goods.MouseMove	+= list_move;

			// 아래 줄
			bw	= px(84);
			m_hint	= make_label("", x, pad + h - bh, rw - bw * 2 - px(12), bh, Font, AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right);
			m_hint.ForeColor	= DIM;
			m_hint.AutoEllipsis	= true;
			Controls.Add(m_hint);
			Button	ok	= make_button("확인", x + rw - bw * 2 - px(6), pad + h - bh, bw, bh, AnchorStyles.Bottom | AnchorStyles.Right);
			ok.Click	+= delegate{	store();	DialogResult	= DialogResult.OK;	};
			Button	cancel	= make_button("취소", x + rw - bw, pad + h - bh, bw, bh, AnchorStyles.Bottom | AnchorStyles.Right);
			cancel.DialogResult	= DialogResult.Cancel;
			CancelButton	= cancel;

			load_goods();
			load_places();
			Useful.SetDoubleBuffered(this);
			m_chips[0].Checked	= true;
			select_place(m_work.ContainsKey(culture)? culture: BUY);
			Shown	+= delegate{
				m_find.Focus();
				if(TestMenu)	BeginInvoke(new MethodInvoker(test_menu));
			};
			FontChanged	+= delegate{	if(IsHandleCreated)	BeginInvoke(new MethodInvoker(fit_lists));	};
		}
		// 배율이 다른 모니터로 가면 창의 글꼴이 바뀐다. 굵은 글꼴도 따라간다
		private Font bold{	get{
			if(Math.Abs(m_bold.Size - Font.Size) > 0.1f)	m_bold	= new Font(Font, FontStyle.Bold);		// 앞의 것은 이름표가 쓰고 있을 수 있다
			return m_bold;
		}}
		// 배율을 맞추는 동안 목록이 늘어나 아래 단추를 덮는다. 단추 바로 위까지로 되돌린다
		private void fit_lists()
		{
			if(IsDisposed)	return;
			int		gap	= (int)(6 * Useful.GetLayoutDpiRatio(this)), row = (int)(21 * Useful.GetLayoutDpiRatio(this));
			foreach(ListView l in new ListView[]{ m_places, m_chosen, m_goods }){
				// 줄 높이는 그림 목록의 높이다. WinForms 가 맞추지 않는다
				if(l.SmallImageList.ImageSize.Height == row)	continue;
				ImageList	old	= l.SmallImageList;
				l.SmallImageList	= new ImageList();
				l.SmallImageList.ImageSize	= new Size(1, row);
				old.Dispose();
			}
			m_places.Height	= m_fill_all.Top - gap - m_places.Top;
			m_goods.Height	= m_fill_all.Top - gap - m_goods.Top;
		}
		protected override void Dispose(bool disposing)
		{
			if(disposing && (m_bold != null))	m_bold.Dispose();
			base.Dispose(disposing);
		}

		/*-------------------------------------------------------------------------
		 컨트롤 만들기
		---------------------------------------------------------------------------*/
		private int px(int n){	return (int)(n * m_dpi);	}
		private Label make_label(string text, int x, int y, int w, int h, Font font, AnchorStyles anchor)
		{
			Label	l	= new Label();
			l.Text		= text;
			l.Font		= font;
			l.TextAlign	= ContentAlignment.MiddleLeft;
			l.Anchor	= anchor;
			l.SetBounds(x, y, w, h);
			return l;
		}
		private Button make_button(string text, int x, int y, int w, int h, AnchorStyles anchor)
		{
			Button	b	= new Button();
			b.Text		= text;
			b.Anchor	= anchor;
			b.SetBounds(x, y, w, h);
			Controls.Add(b);
			return b;
		}
		private ListView make_list(int x, int y, int w, int h, AnchorStyles anchor)
		{
			ListView	l	= new ListView();
			l.View			= View.Details;
			l.FullRowSelect	= true;
			l.MultiSelect	= false;
			l.GridLines		= false;		// 줄은 직접 그린다
			l.HeaderStyle	= ColumnHeaderStyle.Nonclickable;
			l.ShowItemToolTips	= true;
			l.OwnerDraw		= true;
			l.SmallImageList	= new ImageList();
			l.SmallImageList.ImageSize	= new Size(1, px(21));		// 줄 높이
			l.Anchor		= anchor;
			l.DrawColumnHeader	+= delegate(object s, DrawListViewColumnHeaderEventArgs e){	e.DrawDefault	= true;	};
			l.SetBounds(x, y, w, h);
			Controls.Add(l);
			return l;
		}

		/*-------------------------------------------------------------------------
		 자료
		---------------------------------------------------------------------------*/
		private void load_goods()
		{
			List<string>	types	= new List<string>(TRADE_TYPES);
			foreach(ItemDatabaseCustom.Data d in m_db.ItemDatabase){
				if(!types.Contains(d.Type) || m_all.ContainsKey(d.Name))	continue;
				good	g	= new good();
				g.name		= d.Name;
				g.type		= d.Type;
				m_all[d.Name]	= g;
			}
			Dictionary<string, List<int>>	prices	= new Dictionary<string, List<int>>();
			foreach(GvoWorldInfo.Info i in m_db.World.Cities){
				int	count	= i.GetCount(GvoWorldInfo.Info.GroupIndex._0);
				for(int n=0; n<count; n++){
					GvoWorldInfo.Info.Group.Data	d	= i.GetData(GvoWorldInfo.Info.GroupIndex._0, n);
					if((d == null) || (d.BasePrice <= 0))	continue;
					List<int>	list;
					if(!prices.TryGetValue(d.Name, out list))	prices[d.Name]	= list	= new List<int>();
					list.Add(d.BasePrice);
					good	at;
					if(m_all.TryGetValue(d.Name, out at)){
						if(at.shop == "")	at.shop	= i.Name;
						at.shops++;
					}
					if(!m_type_colors.ContainsKey(d.Type ?? ""))	m_type_colors[d.Type ?? ""]	= d.CategolyColor;
				}
			}
			foreach(KeyValuePair<string, List<int>> kv in prices){
				kv.Value.Sort();
				good	g;
				if(!m_all.TryGetValue(kv.Key, out g))	continue;
				if(g.shops > 1)	g.shop	+= " 외 " + (g.shops - 1).ToString();
				g.price	= kv.Value[0];		// 가장 싼 도시(몇 도시만 자릿수가 다른 자료가 있다)
			}
		}
		private void load_places()
		{
			SortedDictionary<int, bool>	cultures	= new SortedDictionary<int, bool>();
			foreach(GvoWorldInfo.Info i in m_db.World.Cities){
				if(i.CulturalSphere != GvoWorldInfo.CulturalSphere.Unknown)	cultures[(int)i.CulturalSphere]	= true;
			}
			ListViewGroup	buy	= new ListViewGroup("살 품목");
			m_places.Groups.Add(buy);
			ListViewGroup[]	groups	= new ListViewGroup[REGIONS.Length];
			for(int i=0; i<REGIONS.Length; i++)	m_places.Groups.Add(groups[i] = new ListViewGroup((i == REGIONS.Length - 1)? "가져갈 품목 - 동아시아 (남만무역)": "팔 품목 - " + REGIONS[i]));
			m_work[BUY]	= m_watch.GetBuys();
			add_place(BUY, "모든 문화권", buy);
			foreach(int c in cultures.Keys){
				m_work[c]	= m_watch.GetItems(c);
				add_place(c, culture_name(c), groups[region_of(c)]);
			}
		}
		private void add_place(int culture, string name, ListViewGroup g)
		{
			ListViewItem	i	= new ListViewItem(name, g);
			i.Tag	= culture;
			i.SubItems.Add("");
			i.SubItems.Add("");
			m_places.Items.Add(i);
		}
		static private string culture_name(int c){	return GvoWorldInfo.GetCulturalSphereString((GvoWorldInfo.CulturalSphere)c);	}
		private void select_place(int culture)
		{
			foreach(ListViewItem i in m_places.Items){
				if((int)i.Tag != culture)	continue;
				i.Selected	= true;
				i.Focused	= true;
				i.EnsureVisible();
			}
			show(culture);
		}

		/*-------------------------------------------------------------------------
		 고른 곳을 보인다
		---------------------------------------------------------------------------*/
		private void show(int culture)
		{
			if(m_current == culture)	return;
			m_current	= culture;
			bool	is_buy	= culture == BUY;
			// 그 곳의 추천을 붙인 줄들. 추천한 순서가 앞이고 나머지는 가나다순
			Dictionary<string, good>	list	= new Dictionary<string, good>();
			int	order	= 0;
			foreach(trade_recommend.entry e in is_buy? m_db.Recommend.GetBuys(): m_db.Recommend.Get(culture)){
				good	src, g;
				if(!m_all.TryGetValue(e.name, out src) || list.ContainsKey(e.name))	continue;
				g	= copy(src);
				g.kind	= e.kind;
				g.why	= e.Text;
				g.tip	= e.SourceText;
				g.order	= order++;
				list[e.name]	= g;
			}
			foreach(good src in m_all.Values)	if(!list.ContainsKey(src.name))	list[src.name]	= copy(src);
			m_list	= new List<good>(list.Values);
			m_list.Sort(delegate(good a, good b){
				int	d	= a.order.CompareTo(b.order);
				return (d != 0)? d: String.Compare(a.name, b.name, StringComparison.CurrentCulture);
			});
			// 추천이 없는 곳(동아시아)은 전체를 보인다
			for(int i=0; i<CHIPS.Length; i++){
				int	n	= m_list.FindAll(delegate(good g){	return is_chip(g, i);	}).Count;
				m_chips[i].Text		= CHIPS[i] + ((i < CHIPS.Length - 1)? " " + n.ToString(): "");
				m_chips[i].Enabled	= n > 0;
				if(m_chips[i].Checked && (n == 0))	m_chips[CHIPS.Length - 1].Checked	= true;
			}
			if((order > 0) && m_chips[CHIPS.Length - 1].Checked)	m_chips[0].Checked	= true;
			if(m_find.Text != "")	m_find.Text	= "";
			refresh();
			if(m_goods.Items.Count > 0)	m_goods.EnsureVisible(0);
		}
		private good copy(good src)
		{
			good	g	= new good();
			g.name	= src.name;
			g.type	= src.type;
			g.shop	= src.shop;
			g.price	= src.price;
			return g;
		}
		static private bool is_chip(good g, int chip)
		{
			switch(chip){
			case 0:	return g.kind != "";
			case 1:	return (g.kind == "남만") || (g.kind == "교환");
			case 2:
			case 3:
			case 4:
			case 5:	return g.kind == CHIPS[chip];
			}
			return true;
		}
		private void refresh()
		{
			List<string>	work	= m_work[m_current];
			bool	is_buy	= m_current == BUY, is_east = !is_buy && trade_recommend.IsEast(m_current);
			m_title.Text	= is_buy? "싸게 살 품목 (모든 문화권)": culture_name(m_current) + (is_east? "에 가져갈 품목 (남만무역)": "에서 팔 품목");
			m_count.Text	= work.Count.ToString() + " / " + max_items.ToString();
			m_count.ForeColor	= (work.Count >= max_items)? Color.FromArgb(200, 70, 0): DIM;
			m_fill.Enabled	= (work.Count < max_items) && m_list.Exists(delegate(good g){	return (g.kind != "") && !work.Contains(g.name);	});
			m_hint.Text		= is_east? "고른 것은 남만무역 탭의 \"내가 고른 것\"에 나옵니다":
								(work.Count >= max_items)? "가득 찼습니다. 하나를 빼면 넣을 수 있습니다":
								"줄 끝의 단추나 더블클릭으로 넣고 뺍니다. 추천 칸에 마우스를 올리면 출처가 보입니다";

			m_chosen.BeginUpdate();
			m_chosen.Items.Clear();
			for(int i=0; i<work.Count; i++){
				good	g	= m_list.Find(delegate(good o){	return o.name == work[i];	});
				if(g == null){	g	= new good();	g.name	= work[i];	g.type	= "";	}
				add_good(m_chosen, g, "▲  ▼");
			}
			m_chosen.EndUpdate();
			fill_goods();

			foreach(ListViewItem i in m_places.Items){
				List<string>	list	= m_work[(int)i.Tag];
				i.SubItems[1].Text	= (list.Count > 0)? list.Count.ToString(): "";
				i.SubItems[2].Text	= String.Join(", ", list.ToArray());
				i.ToolTipText		= i.SubItems[2].Text;
			}
			m_places.Invalidate();
			m_fill_all.Enabled	= empty_places().Count > 0;
			m_clear.Enabled		= work.Count > 0;
			m_clear_all.Enabled	= new List<List<string>>(m_work.Values).Exists(delegate(List<string> l){	return l.Count > 0;	});
		}
		private void add_good(ListView to, good g, string extra)
		{
			ListViewItem	i	= new ListViewItem(g.name);
			i.Tag	= g;
			i.UseItemStyleForSubItems	= false;
			i.SubItems.Add(g.type);
			i.SubItems.Add(g.why);
			i.SubItems.Add(price_text(g));
			i.SubItems.Add(extra);
			i.SubItems.Add("");
			i.ToolTipText	= g.name + ((g.tip != "")? "\n" + g.tip: "");
			to.Items.Add(i);
		}
		// 아는 시세: 팔 품목은 그 문화권에서 가장 비싼 곳, 살 품목은 가장 싼 곳
		// 동아시아에 가져갈 것은 사는 곳이 중요하다: 아는 매입 시세, 모르면 파는 도시
		private string price_text(good g)
		{
			string	item	= g.name;
			bool	is_east	= trade_recommend.IsEast(m_current), is_buy = is_east || (m_current == BUY);
			market_price.entry	best	= null;
			foreach(market_price.entry e in m_db.MarketPrice.GetItem(item)){
				if((e.percent <= 0) || (e.is_sell == is_buy))	continue;
				if(!is_buy){
					GvoWorldInfo.Info	info	= m_db.World.FindInfo(e.city);
					if((info == null) || ((int)info.CulturalSphere != m_current))	continue;
				}
				if((best == null) || (is_buy? (e.percent < best.percent): (e.percent > best.percent)))	best	= e;
			}
			if((best == null) && is_east)	return (g.shop != "")? g.shop: "생산";
			return (best == null)? "": best.city + " " + best.percent.ToString() + "%";
		}
		// 찾는 말이 있으면 칩과 상관없이 모든 교역품에서 찾는다(추천한 것이 앞에 온다)
		private void fill_goods()
		{
			if(m_current == int.MinValue)	return;
			string	key	= m_find.Text.Trim().Replace(" ", "");
			int		chip	= Math.Max(0, Array.FindIndex(m_chips, delegate(RadioButton c){	return c.Checked;	}));
			int		top	= (m_goods.TopItem != null)? m_goods.TopItem.Index: 0;
			m_goods.BeginUpdate();
			m_goods.Items.Clear();
			foreach(good g in m_list){
				if((key != "")? ((g.name.Replace(" ", "").IndexOf(key, StringComparison.CurrentCultureIgnoreCase) < 0) && (g.type != key)): !is_chip(g, chip))	continue;
				add_good(m_goods, g, (g.price > 0)? g.price.ToString("#,0"): "");
			}
			m_goods.EndUpdate();
			if((key == "") && (top > 0) && (top < m_goods.Items.Count))	m_goods.TopItem	= m_goods.Items[top];
		}

		/*-------------------------------------------------------------------------
		 넣고 빼기
		---------------------------------------------------------------------------*/
		private void toggle(string name)
		{
			List<string>	list	= m_work[m_current];
			if(!list.Remove(name)){
				if(list.Count >= max_items)	return;
				list.Add(name);
			}
			refresh();
		}
		private void find_key(object sender, KeyEventArgs e)
		{
			if((e.KeyCode != Keys.Enter) || (m_find.Text.Trim() == ""))	return;
			// Enter: 찾은 것 가운데 아직 넣지 않은 첫 줄을 넣는다(창을 닫지 않는다)
			e.Handled	= e.SuppressKeyPress	= true;
			foreach(ListViewItem i in m_goods.Items){
				string	n	= ((good)i.Tag).name;
				if(m_work[m_current].Contains(n))	continue;
				toggle(n);
				m_find.SelectAll();
				break;
			}
		}
		private void chosen_click(object sender, MouseEventArgs e)
		{
			ListViewHitTestInfo	t	= m_chosen.HitTest(e.Location);
			if((e.Button != MouseButtons.Left) || (t.Item == null))	return;
			int		col	= t.Item.SubItems.IndexOf(t.SubItem), at = t.Item.Index;
			if(col == 5){
				toggle(((good)t.Item.Tag).name);
			}else if(col == 4){
				List<string>	list	= m_work[m_current];
				int		to	= at + ((e.X < t.SubItem.Bounds.Left + t.SubItem.Bounds.Width / 2)? -1: 1);
				if((to < 0) || (to >= list.Count))	return;
				string	n	= list[at];
				list.RemoveAt(at);
				list.Insert(to, n);
				refresh();
			}
		}
		private void list_move(object sender, MouseEventArgs e)
		{
			ListView	l	= (ListView)sender;
			ListViewHitTestInfo	t	= l.HitTest(e.Location);
			int		col	= (t.Item == null)? -1: t.Item.SubItems.IndexOf(t.SubItem);
			l.Cursor	= ((col == 5) || ((col == 4) && (l == m_chosen)))? Cursors.Hand: Cursors.Default;
		}
		private void fill_recommend(int culture)
		{
			List<string>	list	= m_work[culture];
			int		max	= (culture == BUY)? watch_prices.MAX_BUYS: watch_prices.MAX_ITEMS;
			foreach(trade_recommend.entry e in (culture == BUY)? m_db.Recommend.GetBuys(): m_db.Recommend.Get(culture)){
				if(list.Count >= max)	break;
				if(m_all.ContainsKey(e.name) && !list.Contains(e.name))	list.Add(e.name);
			}
		}
		/*-------------------------------------------------------------------------
		 왼쪽 표의 우클릭 메뉴. 확인을 눌러야 저장되므로 묻지 않는다
		---------------------------------------------------------------------------*/
		private bool make_places_menu(Point pos)
		{
			ContextMenuStrip	menu	= m_places.ContextMenuStrip;
			menu.Items.Clear();
			ListViewItem	row	= m_places.GetItemAt(pos.X, pos.Y), next = row;
			if(next == null){
				// 묶음의 제목: 바로 아래에 있는 줄의 묶음이다
				foreach(ListViewItem i in m_places.Items){
					if((i.Bounds.Top >= pos.Y) && ((next == null) || (i.Bounds.Top < next.Bounds.Top)))	next	= i;
				}
			}
			if(next == null)	return false;
			if(row != null)	add_places_menu(menu, row.Text, new List<int>(new int[]{ (int)row.Tag }));
			ListViewGroup	g	= next.Group;
			if((g != null) && (g.Items.Count > 1)){
				List<int>	list	= new List<int>();
				foreach(ListViewItem i in g.Items)	list.Add((int)i.Tag);
				if(row != null)	menu.Items.Add(new ToolStripSeparator());
				add_places_menu(menu, g.Header.Replace("팔 품목 - ", "").Replace("가져갈 품목 - ", "") + " 모두", list);
			}else if(row == null){
				add_places_menu(menu, next.Text, new List<int>(new int[]{ (int)next.Tag }));
			}
			return true;
		}
		private void add_places_menu(ContextMenuStrip menu, string name, List<int> places)
		{
			bool	is_empty	= !places.Exists(delegate(int c){	return m_work[c].Count > 0;	});
			menu.Items.Add(name + " 추천으로 채우기 (빈 자리만)", null, delegate{
				foreach(int c in places)	fill_recommend(c);
				refresh();
			});
			menu.Items.Add(name + " 추천으로 바꾸기", null, delegate{
				foreach(int c in places){
					m_work[c].Clear();
					fill_recommend(c);
				}
				refresh();
			}).Enabled	= !is_empty;
			menu.Items.Add(name + " 비우기", null, delegate{
				foreach(int c in places)	m_work[c].Clear();
				refresh();
			}).Enabled	= !is_empty;
		}
		// 화면 확인용: 그 문화권이 든 묶음의 제목을 우클릭한 것처럼
		static public bool	TestMenu;
		private void test_menu()
		{
			foreach(ListViewItem i in m_places.Items)	if(trade_recommend.IsEast((int)i.Tag))	fill_recommend((int)i.Tag);
			refresh();
			ListViewItem	first	= m_places.Items[1];
			first.EnsureVisible();
			Rectangle	r	= first.Bounds;
			if(!make_places_menu(new Point(r.X + 20, r.Y - 6)))	return;
			ContextMenuStrip	menu	= new ContextMenuStrip();
			while(m_places.ContextMenuStrip.Items.Count > 0)	menu.Items.Add(m_places.ContextMenuStrip.Items[0]);
			menu.Show(m_places, new Point(r.X + 20, r.Y - 6));
		}
		private List<int> empty_places()
		{
			List<int>	res	= new List<int>();
			foreach(KeyValuePair<int, List<string>> kv in m_work){
				if((kv.Key != BUY) && (kv.Value.Count == 0) && (m_db.Recommend.Get(kv.Key).Count > 0))	res.Add(kv.Key);
			}
			return res;
		}
		private void fill_empty()
		{
			foreach(int c in empty_places())	fill_recommend(c);
			refresh();
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		private void draw_text(DrawListViewSubItemEventArgs e, string text, Color c, HorizontalAlignment align, Font font)
		{
			TextFormatFlags	f	= TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
			if(align == HorizontalAlignment.Center)		f	|= TextFormatFlags.HorizontalCenter;
			else if(align == HorizontalAlignment.Right)	f	|= TextFormatFlags.Right;
			TextRenderer.DrawText(e.Graphics, text, font, Rectangle.Inflate(e.Bounds, -px(2), 0), c, f);
		}
		private void draw_back(DrawListViewSubItemEventArgs e, Color c)
		{
			using(SolidBrush b = new SolidBrush(c))	e.Graphics.FillRectangle(b, e.Bounds);
			using(Pen p = new Pen(Color.FromArgb(240, 240, 240)))	e.Graphics.DrawLine(p, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
		}
		private void draw_box(DrawListViewSubItemEventArgs e, string text, Color back, Color border, Color ink)
		{
			Rectangle	r	= Rectangle.Inflate(e.Bounds, -px(3), -px(2));
			using(SolidBrush b = new SolidBrush(back))	e.Graphics.FillRectangle(b, r);
			using(Pen p = new Pen(border))	e.Graphics.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
			TextRenderer.DrawText(e.Graphics, text, Font, r, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
		}
		private void places_draw(object sender, DrawListViewSubItemEventArgs e)
		{
			int		culture	= (int)e.Item.Tag, count = m_work[culture].Count, max = (culture == BUY)? watch_prices.MAX_BUYS: watch_prices.MAX_ITEMS;
			draw_back(e, (culture == m_current)? Color.FromArgb(205, 226, 248): Color.White);
			switch(e.ColumnIndex){
			case 0:	draw_text(e, e.SubItem.Text, (count > 0)? Color.Black: DIM, HorizontalAlignment.Left, (count > 0)? bold: Font);	break;
			case 1:	draw_text(e, (count > 0)? count.ToString() + "/" + max.ToString(): "-", (count > 0)? Color.Black: Color.Silver, HorizontalAlignment.Center, Font);	break;
			case 2:	draw_text(e, e.SubItem.Text, Color.FromArgb(70, 70, 70), HorizontalAlignment.Left, Font);	break;
			}
		}
		private void goods_draw(object sender, DrawListViewSubItemEventArgs e)
		{
			ListView	l	= (ListView)sender;
			good	g	= (good)e.Item.Tag;
			bool	is_top	= l == m_chosen, is_in = m_work[m_current].Contains(g.name), is_full = m_work[m_current].Count >= max_items;
			draw_back(e, e.Item.Selected? Color.FromArgb(230, 241, 252): (is_in && !is_top)? Color.FromArgb(255, 248, 214): Color.White);
			switch(e.ColumnIndex){
			case 0:	draw_text(e, g.name, Color.Black, HorizontalAlignment.Left, is_top? bold: Font);	break;
			case 1:{
					Color	c;
					draw_text(e, g.type, m_type_colors.TryGetValue(g.type, out c)? c: DIM, HorizontalAlignment.Center, Font);
				}break;
			case 2:	draw_text(e, g.why, (g.kind == "남만")? Color.FromArgb(180, 60, 0): (g.kind == "육메")? Color.FromArgb(150, 40, 120): Color.FromArgb(70, 70, 70), HorizontalAlignment.Left, Font);	break;
			case 3:	draw_text(e, e.SubItem.Text, Color.Black, HorizontalAlignment.Left, Font);	break;
			case 4:	draw_text(e, e.SubItem.Text, is_top? LINK: DIM, is_top? HorizontalAlignment.Center: HorizontalAlignment.Right, Font);	break;
			case 5:
				if(is_in)			draw_box(e, "빼기", Color.White, Color.FromArgb(200, 150, 140), Color.FromArgb(170, 40, 20));
				else if(is_full)	draw_text(e, "가득", Color.Silver, HorizontalAlignment.Center, Font);
				else				draw_box(e, "넣기", Color.FromArgb(225, 238, 252), Color.FromArgb(130, 170, 215), LINK);
				break;
			}
		}
		private void store()
		{
			foreach(KeyValuePair<int, List<string>> kv in m_work){
				if(kv.Key == BUY)	m_watch.SetBuys(kv.Value);
				else				m_watch.SetItems(kv.Key, kv.Value);
			}
			m_watch.Apply();
		}
	}

	// 시세의 표시 기준(watch_prices.options). 설정 창의 "세계 화면·시세" 쪽에 놓는다
	public class watch_option_box : GroupBox
	{
		private watch_prices	m_watch;
		private CheckBox		m_show, m_buy_on, m_buy_auto, m_old;
		private NumericUpDown	m_sell_min, m_sell_rank, m_buy_max, m_buy_value, m_city_max;
		private Label			m_auto_count;

		public watch_option_box(watch_prices watch, int w, float dpi)
		{
			watch_prices.options	o	= watch.Opt;
			GroupBox	box	= this;
			m_watch		= watch;
			box.Text	= "시세 표시 기준 (지도와 세계 화면)";
			box.Width	= w;
			int		pad	= (int)(12 * dpi), rh = (int)(31 * dpi), nw = (int)(66 * dpi), row = (int)(26 * dpi), left = pad + (int)(18 * dpi);

			m_show	= option_check(box, "지도의 도시 이름 곁에 시세", watch.IsShow, pad, row);
			row	+= rh;
			m_sell_min	= option_number(box, left, row, nw, "% 이상이면 팔 곳으로 표시", o.sell_min, 50, 200);
			row	+= rh;
			m_sell_rank	= option_number(box, left, row, nw, "등까지 (문화권에서 품목마다)", o.sell_rank, 1, 50);
			row	+= rh;
			m_city_max	= option_number(box, left, row, nw, "개까지 한 도시에 (넘으면 +n)", o.city_max, 1, 5);
			row	+= rh + pad / 2;

			m_buy_on	= option_check(box, "싸게 살 곳도 표시", o.buy_on != 0, pad, row);
			row	+= rh;
			m_buy_max	= option_number(box, left, row, nw, "% 이하이면 살 곳으로 표시", o.buy_max, 10, 150);
			row	+= rh;
			m_buy_auto	= option_check(box, "값진 품목은 고르지 않아도 넣기", o.buy_auto != 0, left, row);
			row	+= rh;
			m_buy_value	= option_number(box, left, row, nw, "기본가 이상인 품목과 명산품", o.buy_value, 100, 100000);
			m_buy_value.Increment	= 100;
			row	+= rh - (int)(4 * dpi);
			m_auto_count	= new Label();
			m_auto_count.ForeColor	= SystemColors.GrayText;
			m_auto_count.SetBounds(left, row, w - left - 4, rh);
			box.Controls.Add(m_auto_count);
			row	+= rh;

			m_old	= option_check(box, "3시간 넘은 시세도 (흐리게)", o.show_old != 0, pad, row);
			box.Height	= row + rh + pad / 2;

			EventHandler	update	= delegate{
				m_sell_min.Enabled	= m_sell_rank.Enabled	= m_city_max.Enabled	= m_show.Checked;
				m_buy_max.Enabled	= m_buy_auto.Enabled	= m_buy_on.Checked;
				m_buy_value.Enabled	= m_buy_on.Checked && m_buy_auto.Checked;
			};
			EventHandler	count	= delegate{
				m_auto_count.Text	= "(파는 품목 가운데 " + watch.GetValuable((int)m_buy_value.Value).Count.ToString() + "개)";
			};
			foreach(CheckBox c in new CheckBox[]{ m_show, m_buy_on, m_buy_auto })	c.CheckedChanged	+= update;
			m_buy_value.ValueChanged	+= count;
			update(null, null);
			count(null, null);
		}
		private CheckBox option_check(Control parent, string text, bool on, int x, int y)
		{
			CheckBox	c	= new CheckBox();
			c.Text		= text;
			c.AutoSize	= true;
			c.Checked	= on;
			c.Location	= new Point(x, y);
			parent.Controls.Add(c);
			return c;
		}
		private NumericUpDown option_number(Control parent, int x, int y, int w, string text, int value, int min, int max)
		{
			NumericUpDown	n	= new NumericUpDown();
			n.Minimum	= min;
			n.Maximum	= max;
			n.Value		= Math.Max(min, Math.Min(max, value));
			n.SetBounds(x, y, w, 24);
			parent.Controls.Add(n);
			Label	l	= new Label();
			l.Text		= text;
			l.AutoSize	= true;
			l.Location	= new Point(x + w + 4, y + 3);
			parent.Controls.Add(l);
			return n;
		}
		public void Store()
		{
			watch_prices.options	o	= m_watch.Opt;
			o.sell_min	= (int)m_sell_min.Value;
			o.sell_rank	= (int)m_sell_rank.Value;
			o.buy_max	= (int)m_buy_max.Value;
			o.buy_value	= (int)m_buy_value.Value;
			o.city_max	= (int)m_city_max.Value;
			o.buy_on	= m_buy_on.Checked? 1: 0;
			o.buy_auto	= m_buy_auto.Checked? 1: 0;
			o.show_old	= m_old.Checked? 1: 0;
			m_watch.SetShow(m_show.Checked);
			m_watch.Apply();
		}
	}
}
