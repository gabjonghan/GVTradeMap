/*-------------------------------------------------------------------------

 남만무역에 가져갈 것을 어디서 사서(또는 재료를 사서 만들어) 갈지 고른다 (사용자 요청 2026-12-31)
 지금 자리 → 사는 곳 → 남만무역 도시의 뱃길이 짧은 순으로 보이고, 고른 것을 항해 계획으로 만든다
 만드는 법은 레시피 책의 자료(item/recipebook.xml)다. 재료를 파는 곳이 하나도 없는 레시피는 보이지 않는다
 뱃길은 route_planner.SeaDistances 의 어림값이고, 운하·육로는 항해 계획에 넣은 뒤에 고른다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class nanban_route
	{
		public class shop
		{
			public GvoWorldInfo.Info	info;
			public int		port;			// m_ports 의 번호
			public int		price;			// 기본 가격. 모르면 0
			public string	need	= "";	// 투자·발전도·시대 조건
		}
		public class buy
		{
			public item_extra.material	what;
			public shop		at;
		}
		public class way
		{
			public item_extra.recipe	recipe;		// 사서 가면 null
			public List<buy>	buys	= new List<buy>();		// 들르는 차례
			public float		length;
			public bool			is_hint;			// 글에서 권하는 곳
			// 하나를 마련하는 데 드는 기본 가격. 모르는 값이 있으면 0
			public double Cost
			{
				get{
					double	sum	= 0;
					foreach(buy b in buys){
						if(b.at.price <= 0)	return 0;
						sum	+= (double)b.at.price * b.what.count;
					}
					return (recipe != null)? sum / recipe.count: sum;
				}
			}
			public string Places
			{
				get{
					List<string>	names	= new List<string>();
					foreach(buy b in buys)	if((names.Count == 0) || (names[names.Count - 1] != b.at.info.Name))	names.Add(b.at.info.Name);
					return String.Join(" → ", names.ToArray());
				}
			}
			public string Needs
			{
				get{
					string	s	= "";
					foreach(buy b in buys)	if(b.at.need != "")	s	+= ((s != "")? ", ": "") + b.at.info.Name + "(" + b.at.need + ")";
					return s;
				}
			}
		}
		private const int	PICK	= 3, COMBO_MAX	= 3;		// 재료마다 견주는 도시 수, 재료 가짓수의 한도
		private route_planner	m_planner;
		private List<Point>		m_ports	= new List<Point>();
		private Dictionary<string, int>	m_port_no	= new Dictionary<string, int>();
		private Dictionary<string, List<shop>>	m_shops	= new Dictionary<string, List<shop>>();
		private Dictionary<int, float[]>	m_from	= new Dictionary<int, float[]>();		// 항구에서 모든 항구까지
		private Dictionary<Point, float[]>	m_ends	= new Dictionary<Point, float[]>();		// 출발지·도착지에서 모든 항구까지

		public nanban_route(GvoDatabase db, voyage_plan plan, route_planner planner)
		{
			m_planner	= planner;
			GvoWorldInfo.Info.GroupIndex[]	groups	= new GvoWorldInfo.Info.GroupIndex[]{ GvoWorldInfo.Info.GroupIndex._0, GvoWorldInfo.Info.GroupIndex._1, GvoWorldInfo.Info.GroupIndex._2 };
			foreach(GvoWorldInfo.Info i in db.World.Cities){
				int		port	= -1;
				foreach(GvoWorldInfo.Info.GroupIndex g in groups){
					for(int n=0; n<i.GetCount(g); n++){
						GvoWorldInfo.Info.Group.Data	d	= i.GetData(g, n);
						if(d == null)	continue;
						if(port < 0){
							voyage_plan.stop	s	= plan.Make(i);
							if(!m_port_no.TryGetValue(s.port, out port)){
								m_port_no[s.port]	= port	= m_ports.Count;
								m_ports.Add(s.port_pos);
							}
						}
						shop	x	= new shop();
						x.info		= i;
						x.port		= port;
						x.price		= Math.Max(0, d.BasePrice);
						x.need		= ((d.Investment != "")? "투자 ": "") + d.ConditionString;
						add_shop(d.Name, x);
					}
				}
			}
		}
		private void add_shop(string name, shop x)
		{
			List<shop>	list;
			if(!m_shops.TryGetValue(name, out list))	m_shops[name]	= list	= new List<shop>();
			if(!list.Exists(delegate(shop o){	return o.info == x.info;	}))	list.Add(x);
		}
		// 레시피의 "주석(교역품)" 은 판매 목록에서 괄호 없는 이름이다
		private List<shop> shops_of(string name)
		{
			List<shop>	list;
			if(m_shops.TryGetValue(name, out list))	return list;
			int		at	= name.IndexOf("(교역품)");
			return ((at > 0) && m_shops.TryGetValue(name.Substring(0, at), out list))? list: new List<shop>();
		}
		public bool CanGet(string item)
		{
			if(shops_of(item).Count > 0)	return true;
			return item_extra.GetRecipes(item).Exists(delegate(item_extra.recipe r){
				return r.materials.TrueForAll(delegate(item_extra.material m){	return shops_of(m.name).Count > 0;	});
			});
		}
		private float[] from_end(Point p)
		{
			float[]	r;
			if(!m_ends.TryGetValue(p, out r))	m_ends[p]	= r	= m_planner.SeaDistances(p, m_ports);
			return r;
		}
		private float between(int a, int b)
		{
			float[]	r;
			if(a == b)	return 0;
			if(m_from.TryGetValue(b, out r))	return r[a];
			if(!m_from.TryGetValue(a, out r))	m_from[a]	= r	= m_planner.SeaDistances(m_ports[a], m_ports);
			return r[b];
		}
		// 뒤의 스레드에서 부른다. has_start 가 false 면 사는 곳에서 도착지까지만 잰다. hint 는 글에서 권하는 곳
		public List<way> Find(string item, Point start, bool has_start, Point goal, string hint)
		{
			float[]		b	= from_end(goal), a	= has_start? from_end(start): new float[b.Length];
			List<way>	res	= new List<way>();
			foreach(shop s in shops_of(item)){
				way		w	= new way();
				w.buys.Add(make_buy(item, 1, s));
				w.length	= sum(a[s.port], b[s.port]);
				w.is_hint	= s.info.Name == hint;
				if(w.length != float.MaxValue)	res.Add(w);
			}
			res.Sort(compare);
			int		hint_at	= res.FindIndex(delegate(way w){	return w.is_hint;	});
			if(hint_at >= 5)	res	= new List<way>(new way[]{ res[0], res[1], res[2], res[3], res[hint_at] });
			else if(res.Count > 5)	res.RemoveRange(5, res.Count - 5);
			foreach(item_extra.recipe r in item_extra.GetRecipes(item)){
				List<way>	made	= make(r, a, b);
				if(made.Count > 2)	made.RemoveRange(2, made.Count - 2);
				res.AddRange(made);
			}
			res.Sort(compare);
			return res;
		}
		static private int compare(way x, way y){	return (x.length != y.length)? x.length.CompareTo(y.length): String.CompareOrdinal(x.Places, y.Places);	}
		static private float sum(float a, float b){	return ((a == float.MaxValue) || (b == float.MaxValue))? float.MaxValue: a + b;	}
		static private buy make_buy(string name, int count, shop at)
		{
			buy		b	= new buy();
			b.what	= new item_extra.material(name, count);
			b.at	= at;
			return b;
		}
		// 재료마다 가까운 몇 곳과, 다른 재료도 파는 곳을 골라 모든 짝을 견준다
		private List<way> make(item_extra.recipe r, float[] a, float[] b)
		{
			List<way>	res	= new List<way>();
			if(r.materials.Count > COMBO_MAX)	return res;
			List<List<shop>>	picks	= new List<List<shop>>();
			foreach(item_extra.material m in r.materials){
				List<shop>	all	= new List<shop>(shops_of(m.name)), list	= new List<shop>();
				all.Sort(delegate(shop x, shop y){
					int	c	= sum(a[x.port], b[x.port]).CompareTo(sum(a[y.port], b[y.port]));
					return (c != 0)? c: String.CompareOrdinal(x.info.Name, y.info.Name);
				});
				int		both	= 0;
				foreach(shop s in all){
					if(sum(a[s.port], b[s.port]) == float.MaxValue)	continue;
					bool	is_both	= (both < 2) && (r.materials.Count > 1) && r.materials.TrueForAll(delegate(item_extra.material o){
						return shops_of(o.name).Exists(delegate(shop x){	return x.info == s.info;	});
					});
					if(is_both)	both++;
					if(is_both || (list.Count < PICK))	list.Add(s);
				}
				if(list.Count == 0)	return res;
				picks.Add(list);
			}
			combine(r, picks, new List<buy>(), a, b, res);
			res.Sort(compare);
			// 같은 곳들을 차례만 바꿔 도는 것은 하나만
			for(int i=0; i<res.Count; i++){
				string	key	= key_of(res[i]);
				for(int k=res.Count-1; k>i; k--)	if(key_of(res[k]) == key)	res.RemoveAt(k);
			}
			return res;
		}
		static private string key_of(way w)
		{
			List<string>	n	= new List<string>();
			foreach(buy b in w.buys)	n.Add(b.what.name + "@" + b.at.info.Name);
			n.Sort(StringComparer.Ordinal);
			return String.Join("/", n.ToArray());
		}
		private void combine(item_extra.recipe r, List<List<shop>> picks, List<buy> now, float[] a, float[] b, List<way> res)
		{
			if(now.Count == picks.Count){
				permute(r, now, new List<buy>(), a, b, res);
				return;
			}
			item_extra.material	m	= r.materials[now.Count];
			foreach(shop s in picks[now.Count]){
				now.Add(make_buy(m.name, m.count, s));
				combine(r, picks, now, a, b, res);
				now.RemoveAt(now.Count - 1);
			}
		}
		private void permute(item_extra.recipe r, List<buy> left, List<buy> order, float[] a, float[] b, List<way> res)
		{
			if(left.Count > 0){
				for(int i=0; i<left.Count; i++){
					List<buy>	rest	= new List<buy>(left), next	= new List<buy>(order);
					rest.RemoveAt(i);
					next.Add(left[i]);
					permute(r, rest, next, a, b, res);
				}
				return;
			}
			float	len	= a[order[0].at.port];
			for(int i=1; i<order.Count; i++)	len	= sum(len, between(order[i - 1].at.port, order[i].at.port));
			way		w	= new way();
			w.recipe	= r;
			w.buys		= order;
			w.length	= sum(len, b[order[order.Count - 1].at.port]);
			if(w.length != float.MaxValue)	res.Add(w);
		}
	}

	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class nanban_route_form : Form
	{
		public delegate void MakeHandler(List<voyage_plan.stop> stops, bool is_replace, string text);
		private class item_row
		{
			public string	name, reason;
			public nanban_trade.pick	pick;
			public int		ratio;
		}
		private GvoDatabase		m_db;
		private voyage_plan		m_plan;
		private nanban_route	m_route;
		private Point			m_start;
		private bool			m_has_start;
		private MakeHandler		m_make;
		private ComboBox		m_city;
		private ListView		m_items, m_ways;
		private Label			m_text;
		private Button			m_new, m_add;
		private int				m_job;				// 고를 때마다 는다. 앞선 계산의 결과는 버린다
		private string			m_want;				// 처음에 고를 품목
		private List<nanban_trade.city>	m_cities	= new List<nanban_trade.city>();
		private List<nanban_trade.region>	m_regions	= new List<nanban_trade.region>();

		public nanban_route_form(GvoDatabase db, voyage_plan plan, route_planner planner, Point start, string start_name, bool has_start, string city, string item, MakeHandler make)
		{
			m_db		= db;
			m_plan		= plan;
			m_route		= new nanban_route(db, plan, planner);
			m_start		= start;
			m_has_start	= has_start;
			m_make		= make;
			m_want		= item;
			Text			= "남만무역: 어디서 사서 갈까";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;
			float	dpi	= Useful.GetSystemDpiRatio();
			int		pad	= (int)(12 * dpi), row	= (int)(28 * dpi), gap	= (int)(6 * dpi), left	= (int)(236 * dpi), right	= (int)(560 * dpi), h	= (int)(300 * dpi);
			int		y	= pad, x2	= pad + left + gap;

			label("가져갈 도시", pad, y);
			m_city		= new ComboBox();
			m_city.DropDownStyle	= ComboBoxStyle.DropDownList;
			m_city.SetBounds(pad + (int)(76 * dpi), y, left - (int)(76 * dpi), row);
			foreach(nanban_trade.region r in db.Nanban.Regions){
				if(!r.HasTrade)	continue;
				foreach(nanban_trade.city c in r.cities){
					m_cities.Add(c);
					m_regions.Add(r);
					string	state	= state_of(c.name);
					m_city.Items.Add(c.name + ((state != "")? " · " + state: ""));
				}
			}
			Controls.Add(m_city);
			label(has_start? "출발: " + start_name: "출발지를 몰라 사는 곳에서 도시까지의 거리만 견줍니다", x2, y);
			y	+= row + gap;

			m_items		= list(pad, y, left, h, new string[]{ "가져갈 것", "교환비" }, new int[]{ 156, 56 });
			m_items.SelectedIndexChanged	+= delegate{	if(m_items.SelectedItems.Count > 0)	start_find();	};
			m_ways		= list(x2, y, right, h, new string[]{ "방법", "사는 곳", "사는 것", "뱃길", "원가", "조건" }, new int[]{ 74, 152, 136, 54, 54, 68 });
			m_ways.SelectedIndexChanged	+= delegate{	update_text();	};
			y	+= h + gap;
			m_text		= new Label();
			m_text.SetBounds(pad, y, left + gap + right, (int)(84 * dpi));
			m_text.ForeColor	= Color.FromArgb(70, 70, 70);
			Controls.Add(m_text);
			y	= m_text.Bottom + gap;

			int		bw	= (int)(150 * dpi), end	= pad + left + gap + right;
			m_new	= button("새 항해 계획으로", end - bw * 2 - (int)(90 * dpi) - gap * 2, y, bw, row, DialogResult.None);
			m_new.Click	+= delegate{	make_plan(true);	};
			m_add	= button("지금 항해 계획에 더하기", end - bw - (int)(90 * dpi) - gap, y, bw, row, DialogResult.None);
			m_add.Click	+= delegate{	make_plan(false);	};
			button("닫기", end - (int)(90 * dpi), y, (int)(90 * dpi), row, DialogResult.Cancel);
			ClientSize	= new Size(end + pad, y + row + pad);

			m_city.SelectedIndexChanged	+= delegate{	fill_items();	};
			int		at	= m_cities.FindIndex(delegate(nanban_trade.city c){	return c.name == city;	});
			// 핸들이 있어야 뒤의 스레드가 결과를 넘길 수 있다
			Shown	+= delegate{	if(m_city.Items.Count > 0)	m_city.SelectedIndex	= Math.Max(0, at);	};
			update_text();
		}
		private void label(string text, int x, int y)
		{
			Label	l	= new Label();
			l.AutoSize	= true;
			l.Text		= text;
			l.Location	= new Point(x, y + 4);
			Controls.Add(l);
		}
		private ListView list(int x, int y, int w, int h, string[] heads, int[] widths)
		{
			ListView	l	= new ListView();
			l.View				= View.Details;
			l.FullRowSelect		= true;
			l.MultiSelect		= false;
			l.HideSelection		= false;
			l.HeaderStyle		= ColumnHeaderStyle.Nonclickable;
			l.ShowItemToolTips	= true;
			l.SetBounds(x, y, w, h);
			for(int i=0; i<heads.Length; i++)	l.Columns.Add(heads[i], (int)(widths[i] * Useful.GetSystemDpiRatio()), ((heads[i] == "뱃길") || (heads[i] == "원가") || (heads[i] == "교환비"))? HorizontalAlignment.Right: HorizontalAlignment.Left);
			Useful.SetDoubleBuffered(l);
			Controls.Add(l);
			return l;
		}
		private Button button(string text, int x, int y, int w, int h, DialogResult r)
		{
			Button	b	= new Button();
			b.Text		= text;
			b.SetBounds(x, y, w, h);
			b.DialogResult	= r;
			Controls.Add(b);
			if(r == DialogResult.Cancel)	CancelButton	= b;
			return b;
		}
		// 적어 둔 도시 상태. 모르면 ""
		private string state_of(string city)
		{
			DateTime			time;
			nanban_trade.state	s	= m_db.Nanban.GetState(city, out time);
			return (s != null)? s.name: (time != DateTime.MinValue)? "보통": "";
		}
		private nanban_trade.city now_city{		get{	return m_cities[m_city.SelectedIndex];	}}
		private nanban_trade.region now_region{	get{	return m_regions[m_city.SelectedIndex];	}}
		private item_row now_item{	get{	return (m_items.SelectedItems.Count > 0)? (item_row)m_items.SelectedItems[0].Tag: null;	}}
		private nanban_route.way now_way{	get{	return (m_ways.SelectedItems.Count > 0)? m_ways.SelectedItems[0].Tag as nanban_route.way: null;	}}

		// 지금 상태에 권하는 것(★)이 먼저, 그 뒤는 교환비가 좋은 순
		private void fill_items()
		{
			nanban_trade.city	c	= now_city;
			nanban_trade.region	r	= now_region;
			string			state	= state_of(c.name);
			List<item_row>	picks	= new List<item_row>(), rows	= new List<item_row>();
			Action<List<item_row>, string, nanban_trade.pick>	add	= delegate(List<item_row> to, string name, nanban_trade.pick p){
				Predicate<item_row>	same	= delegate(item_row o){	return o.name == name;	};
				if(picks.Exists(same) || rows.Exists(same) || !m_route.CanGet(name))	return;
				if(r.gains.Exists(delegate(nanban_trade.gain g){	return g.name == name;	}))	return;
				item_row	x	= new item_row();
				x.name		= name;
				x.pick		= p;
				r.ratios.TryGetValue(name, out x.ratio);
				x.reason	= (p != null)? c.name + "이(가) " + state + "일 때 권하는 것. " + p.gain + "(으)로 바꿔 " + p.to + "에 팝니다": "";
				to.Add(x);
			};
			foreach(nanban_trade.pick p in c.picks)	if(p.state == state)	add(picks, p.name, p);
			if(!String.IsNullOrEmpty(m_want))	add(rows, m_want, null);
			foreach(string n in r.ratios.Keys)		add(rows, n, null);
			foreach(string n in r.brings)			add(rows, n, null);
			foreach(string n in m_db.Nanban.Near)	add(rows, n, null);
			rows.Sort(delegate(item_row x, item_row y){	return (x.ratio != y.ratio)? y.ratio.CompareTo(x.ratio): String.Compare(x.name, y.name);	});
			picks.AddRange(rows);

			string		old	= (now_item != null)? now_item.name: m_want;
			m_items.BeginUpdate();
			m_items.Items.Clear();
			ListViewItem	select	= null;
			foreach(item_row x in picks){
				ListViewItem	i	= new ListViewItem(new string[]{ ((x.pick != null)? "★ ": "") + x.name, (x.ratio > 0)? "100:" + x.ratio.ToString(): "-" });
				i.Tag			= x;
				i.ToolTipText	= x.reason;
				m_items.Items.Add(i);
				if(x.name == old)	select	= i;
			}
			if((select == null) && (m_items.Items.Count > 0))	select	= m_items.Items[0];
			m_items.EndUpdate();
			if(select != null){
				select.Selected	= true;
				select.EnsureVisible();
			}
		}
		private void start_find()
		{
			item_row	item	= now_item;
			GvoWorldInfo.Info	info	= m_db.World.FindInfo(now_city.name);
			int			job		= ++m_job;
			m_ways.Items.Clear();
			update_text();
			if((item == null) || (info == null))	return;
			m_text.Text	= "뱃길을 견주는 중입니다…";
			Point		goal	= m_plan.Make(info).port_pos;
			string		hint	= (item.pick != null)? item.pick.place: "";
			ThreadPool.QueueUserWorkItem(delegate{
				List<nanban_route.way>	ways	= null;
				lock(m_route){		// 고르는 동안 앞의 계산이 아직 돌고 있을 수 있다
					if(job == m_job){
						try{	ways	= m_route.Find(item.name, m_start, m_has_start, goal, hint);	}catch(OutOfMemoryException){	ways	= new List<nanban_route.way>();	}
					}
				}
				if(ways == null)	return;
				try{
					BeginInvoke(new MethodInvoker(delegate{	if(job == m_job)	show_ways(item, ways);	}));
				}catch(InvalidOperationException){
					// 창을 닫았다
				}
			});
		}
		private void show_ways(item_row item, List<nanban_route.way> ways)
		{
			m_ways.BeginUpdate();
			m_ways.Items.Clear();
			foreach(nanban_route.way w in ways){
				List<string>	what	= new List<string>();
				foreach(nanban_route.buy b in w.buys)	what.Add(b.what.name + ((w.recipe != null)? " " + b.what.count.ToString(): ""));
				double			cost	= w.Cost;
				ListViewItem	i	= new ListViewItem(new string[]{ (w.recipe != null)? "만들어 감": (w.is_hint? "★ 사서 감": "사서 감"), w.Places, String.Join(" + ", what.ToArray()),
					w.length.ToString("#,0"), (cost > 0)? cost.ToString("#,0"): "-", (w.recipe != null)? w.recipe.skill: "" });
				if(w.Needs != "")	i.SubItems[1].Text	+= " *";
				i.Tag	= w;
				m_ways.Items.Add(i);
			}
			m_ways.EndUpdate();
			if(m_ways.Items.Count > 0)	m_ways.Items[0].Selected	= true;
			else						m_text.Text	= item.name + ": 배로 갈 수 있는 파는 곳을 찾지 못했습니다";
			update_buttons();
		}
		private void update_buttons()
		{
			m_new.Enabled	= now_way != null;
			m_add.Enabled	= (now_way != null) && !m_plan.IsEmpty;
		}
		private void update_text()
		{
			nanban_route.way	w	= now_way;
			update_buttons();
			if(w == null){	m_text.Text	= "";	return;	}
			item_row	item	= now_item;
			string		s		= (w.recipe != null)? "만드는 법: " + w.recipe.Text + "  [" + w.recipe.skill + "]  레시피 책 「" + w.recipe.book + "」": item.name + "을(를) " + w.Places + "에서 사서 갑니다";
			if(item.reason != "")	s	+= "\n" + item.reason;
			if(w.Needs != "")		s	+= "\n* 파는 조건: " + w.Needs;
			s	+= "\n뱃길은 운하·육로를 쓰지 않은 어림값(측량 좌표), 원가는 1개의 기본 가격입니다. 교환비는 옛 표라 크고 작음만 봅니다";
			m_text.Text	= s;
		}
		private void make_plan(bool is_replace)
		{
			nanban_route.way	w	= now_way;
			item_row			item	= now_item;
			if((w == null) || (item == null))	return;
			List<voyage_plan.stop>	stops	= new List<voyage_plan.stop>();
			foreach(nanban_route.buy b in w.buys){
				string	note	= b.what.name + " 구입" + ((w.recipe != null)? " (" + item.name + " 재료)": " (남만무역)");
				if((stops.Count > 0) && (stops[stops.Count - 1].name == b.at.info.Name)){
					stops[stops.Count - 1].note	+= "\n" + note;
					continue;
				}
				voyage_plan.stop	s	= m_plan.Make(b.at.info);
				s.note	= note;
				stops.Add(s);
			}
			if(w.recipe != null)	stops[stops.Count - 1].note	+= "\n" + w.recipe.Text + " [" + w.recipe.skill + "]";
			voyage_plan.stop	goal	= m_plan.Make(m_db.World.FindInfo(now_city.name));
			goal.note		= "남만무역: " + item.name + ((item.pick != null)? " → " + item.pick.gain: "") + " 교환";
			goal.is_goal	= true;
			stops.Add(goal);
			m_make(stops, is_replace, item.name + ": " + w.Places + " → " + goal.name);
			DialogResult	= DialogResult.OK;
		}
	}
}
