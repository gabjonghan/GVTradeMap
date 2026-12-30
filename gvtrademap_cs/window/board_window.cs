/*-------------------------------------------------------------------------

 왼쪽 창의 "항해"와 "세계" 화면(사용자 결정 2026-12-30)
 아래 단추 줄의 도시 / 항해 / 세계가 왼쪽 창에 볼 것을 고른다(item_window.View).
 도시가 아닌 두 화면은 이 창이 item_window 의 자리(BoardRect)에 그린다.
 세계: 고른 도시와 상관없는 서버 전체의 것. 위의 탭(TABS)으로 나눈다(사용자 요청 2026-12-30)
   시세(폭락·폭등, 비싸게 팔 곳, 싸게 살 곳), 정세(해역 변동, 국가 순위), 이벤트(database/game_events.cs), 남만무역(database/nanban_trade.cs)
   새로 더할 것은 맞는 탭에 묶음(group) 하나로 넣는다. 탭을 늘리면 TABS 와 build_world 에 함께 넣는다
 항해: 내 배의 것(항해 계획, 위치, 남은 날, 지난 항해)
 묶음의 제목을 누르면 접고 펼친다(setting.board_fold). 줄이 많으면 몇 줄만 보이고 "더 보기"로 모두 본다(setting.board_open).
 둘 다 묶음 번호의 비트로 기억하므로 group 의 순서를 바꾸지 말 것

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

using directx;
using gvo_base;
using Utility;

namespace gvtrademap_cs {
	class board_window : d3d_windows.window {
		private gvt_lib m_lib;
		private GvoDatabase m_db;
		private gvtrademap_cs_form m_form;
		private item_window m_item_window;
		private info_windows m_info_windows;
		private myship_info m_myship_info;
		private watch_prices m_watch;

		// 필터 줄의 단추
		private class pill {
			public string text;
			public bool is_on, is_link;		// 켜져 있음(노랑), 테두리 없는 글
			public MethodInvoker click;
			public pill(string text, bool is_on, MethodInvoker click) {
				this.text = text;
				this.is_on = is_on;
				this.click = click;
			}
		}
		// 화면의 한 줄. group 이 0 이상이면 묶음의 제목
		private class line {
			public string a = "", b = "", value = "", note = "", tip;
			public Color ink = INK, value_color = INK, badge = Color.Empty;
			public int group = -1;
			public bool is_note_dim;	// 오른쪽 글을 누르는 글처럼 파랗게 쓰지 않는다
			public List<pill> pills;	// 알약 단추가 나란히 있는 줄(필터, 켜 둔 조건)
			public bool is_sub;			// 묶음 안의 작은 제목(문화권)
			public MethodInvoker click, right_click;
			public Action<int> col_click;	// 칸 이름의 줄: 누른 칸(0 품목, 1 도시, 2 시세, 3 때)
		}
		static private readonly Color GRID = Color.FromArgb(255, 240, 240, 240), HOT = Color.FromArgb(255, 213, 232, 250);
		static private readonly Color INK = Color.Black, DIM = Color.FromArgb(120, 120, 120);
		static private readonly Color NOW = Color.FromArgb(190, 75, 0), LINK = Color.FromArgb(0, 70, 160);
		private enum group { state, sell, buy, sea, rank_old, ship, route, days, voyage, rank, events, nanban_state, nanban_bring, nanban_gain, clock }		// 저장하므로 끝에만 더한다

		private List<line> m_lines = new List<line>();
		private List<line> m_rows = new List<line>();		// 지금 만드는 묶음의 줄
		private int m_view, m_scroll, m_shown;
		private int m_row_h, m_text_h, m_value_w, m_note_w;
		private int m_built;
		private int m_top, m_soon;			// 탭 줄의 높이(굴려도 그 자리에 있다), 이벤트 탭에 붙이는 수
		private string m_signature = "";

		public board_window(gvt_lib lib, GvoDatabase db, gvtrademap_cs_form form, item_window item, info_windows info, myship_info myship, watch_prices watch)
			: base(lib.device, new Vector2(0, 0), new Vector2(200, 100), 0.19f) {
			base.title = "항해·세계";
			base.is_draw_header = false;
			base.frame_color = 0;
			base.is_visible = false;
			base.back_color = 0;		// 바탕은 도시 창(item_window)의 것이 비친다. 표의 흰 바탕은 OnDrawClient 가 칠한다
			m_lib = lib;
			m_db = db;
			m_form = form;
			m_item_window = item;
			m_info_windows = info;
			m_myship_info = myship;
			m_watch = watch;
		}

		private int scaled(float v) { return (int)Math.Round(v * Useful.GetDpiRatio()); }
		private int text_width(string s) { return (s == "") ? 0 : base.device.MeasureText(font_type.ui, s, Color.Black).Width; }
		private string fit(string s, int w) {
			if (text_width(s) <= w) return s;
			while ((s.Length > 1) && (text_width(s + "…") > w)) s = s.Substring(0, s.Length - 1);
			return s + "…";
		}

		/*-------------------------------------------------------------------------
		 업데이트
		---------------------------------------------------------------------------*/
		override protected void OnUpdateClient() {
			Rectangle place = m_item_window.BoardRect;
			base.is_visible = place.Height > 0;
			if (!base.is_visible) return;
			// 이 창의 테두리와 여백이 도시 창의 것과 겹치게 놓는다(안쪽에 테두리가 한 겹 더 보이지 않게)
			Vector2 off = base.client_pos - base.pos;
			base.pos = new Vector2(place.X, place.Y) - off;
			base.size = new Vector2(place.Width, place.Height) + (base.size - base.client_size);
			m_text_h = base.device.MeasureText(font_type.ui, "가", Color.Black).Height;
			m_row_h = m_text_h + 1;		// 도시 창의 목록과 같은 줄 간격

			int tick = Environment.TickCount;
			if (m_view != m_item_window.View) {
				m_view = m_item_window.View;
				m_scroll = 0;
				m_built = tick - 2000;
			}
			// 시세와 배 자리는 저절로 바뀌므로 1초마다 다시 만들고, 달라졌을 때만 다시 그린다
			if (unchecked(tick - m_built) >= 1000) {
				m_built = tick;
				rebuild();
			}
			m_top = (m_view == item_window.VIEW_WORLD) ? m_text_h + scaled(5) : 0;		// 도시 창의 칩 줄과 같은 높이
			int soon = m_db.Events.CountSoon();
			if (soon != m_soon) {
				m_soon = soon;
				m_lib.device.SetMustDrawFlag();
			}
			int room = Math.Max(1, ((int)base.client_size.Y - m_top) / Math.Max(1, m_row_h));
			m_shown = (m_lines.Count > room) ? room - 1 : m_lines.Count;
			m_scroll = Math.Max(0, Math.Min(m_scroll, m_lines.Count - m_shown));
		}
		private void rebuild_now() {
			m_built = Environment.TickCount;
			rebuild();
			m_lib.device.SetMustDrawFlag();
		}
		private void rebuild() {
			m_lines.Clear();
			m_rows.Clear();
			if (m_view == item_window.VIEW_WORLD) build_world();
			else build_sail();
			m_value_w = m_note_w = 0;
			StringBuilder sig = new StringBuilder();
			foreach (line l in m_lines) {
				if (l.group < 0) {
					m_value_w = Math.Max(m_value_w, text_width(l.value));
					// 시세 줄의 때를 맞추어 세운다
					if (l.value != "") m_note_w = Math.Max(m_note_w, text_width(l.note));
				}
				sig.Append(l.a).Append('|').Append(l.b).Append('|').Append(l.value).Append('|').Append(l.note).Append('|').Append(l.ink.ToArgb()).Append(l.badge.ToArgb()).Append('\n');
			}
			if (sig.ToString() == m_signature) return;
			m_signature = sig.ToString();
			m_lib.device.SetMustDrawFlag();
		}

		private line add(string a, string b, string value, string note, MethodInvoker click) {
			line l = new line();
			l.a = a;
			l.b = b;
			l.value = value;
			l.note = note;
			l.click = click;
			m_rows.Add(l);
			return l;
		}
		private void add_dim(string text) { add(text, "", "", "", null).ink = DIM; }
		// 모아 둔 줄을 묶음으로 넣는다. 접혀 있으면 제목만, 줄이 limit 보다 많으면 "더 보기"를 붙인다.
		// is_more 은 줄 수와 상관없이 더 볼 것이 있는 묶음, foot 은 맨 아래에 늘 붙는 줄(설정 열기 등)
		private void end_group(group g, string title, string note, int limit, bool is_more = false, params line[] foot) {
			GlobalSettings s = m_lib.setting;
			int bit = 1 << (int)g;
			bool is_fold = (s.board_fold & bit) != 0, can_open = is_more || (m_rows.Count > limit), is_open = can_open && ((s.board_open & bit) != 0);
			line head = new line();
			head.group = (int)g;
			head.a = (is_fold ? "▸ " : "▾ ") + title;
			head.note = note;
			head.tip = is_fold ? "누르면 펼칩니다" : "누르면 접습니다";
			head.click = delegate {
				s.board_fold ^= bit;
				rebuild_now();
			};
			m_lines.Add(head);
			if (!is_fold) {
				for (int i = 0; (i < m_rows.Count) && (is_open || (i < limit)); i++) m_lines.Add(m_rows[i]);
				if (can_open) {
					line more = link(is_open ? "줄여 보기" : "더 보기" + ((m_rows.Count > limit) ? " (+" + (m_rows.Count - limit).ToString() + ")" : ""), delegate {
						s.board_open ^= bit;
						rebuild_now();
					});
					m_lines.Add(more);
				}
				foreach (line l in foot) if (l != null) m_lines.Add(l);
			}
			m_rows.Clear();
		}
		// 누르는 글 한 줄(묶음에 넣지 않고 돌려준다)
		private line link(string text, MethodInvoker click) {
			line l = new line();
			l.a = text;
			l.click = click;
			l.ink = LINK;
			return l;
		}
		private MethodInvoker go(string city) {
			GvoWorldInfo.Info info = m_db.World.FindInfo(city);
			if (info == null) return null;
			return delegate { m_form.ShowPlace(info); };
		}

		/*-------------------------------------------------------------------------
		 세계
		---------------------------------------------------------------------------*/
		static private readonly string[] TABS = new string[] { "시세", "정세", "이벤트", "남만무역" };		// 번호로 저장하므로 끝에만 더한다
		static private readonly int[] TAB_ORDER = new int[] { 0, 3, 1, 2 };		// 보이는 순서(사용자 요청 2026-12-30: 시세 다음이 남만무역)
		private int tab { get { return Math.Min(TABS.Length - 1, m_lib.setting.world_tab); } }
		private void build_world() {
			switch (tab) {
				case 0: build_prices(); break;
				case 1: build_nations(); break;
				case 2: build_events(); break;
				case 3: build_nanban(); break;
			}
		}
		/*-------------------------------------------------------------------------
		 남만무역: 지역을 고르고, 도시 상태를 적으면 쳐주는 분류의 교역품이 앞에 나온다
		---------------------------------------------------------------------------*/
		private class good { public string name, type; public int value; public List<int> prices = new List<int>(); public List<GvoWorldInfo.Info> cities = new List<GvoWorldInfo.Info>(); }
		private Dictionary<string, good> m_goods;		// 파는 교역품(이름, 분류, 기본가, 파는 도시)
		private void load_goods() {
			m_goods = new Dictionary<string, good>();
			foreach (GvoWorldInfo.Info i in m_db.World.Cities) {
				int count = i.GetCount(GvoWorldInfo.Info.GroupIndex._0);
				for (int n = 0; n < count; n++) {
					GvoWorldInfo.Info.Group.Data d = i.GetData(GvoWorldInfo.Info.GroupIndex._0, n);
					if (d == null) continue;
					good g;
					if (!m_goods.TryGetValue(d.Name, out g)) {
						m_goods[d.Name] = g = new good();
						g.name = d.Name;
						g.type = d.Type;		// 이름이 같은 장비품이 있어(다마스커스 소드) 이름으로 찾지 않는다
						g.value = m_db.Nanban.GetValue(d.Name);
					}
					if (d.BasePrice > 0) g.prices.Add(d.BasePrice);
					g.cities.Add(i);
				}
			}
			foreach (good g in m_goods.Values) g.prices.Sort();
		}
		// 기본 가격은 가장 싼 도시의 값(몇 도시만 자릿수가 다른 자료가 있다: 후추 195, 5074, 8154)
		static private int price_of(good g) { return ((g == null) || (g.prices.Count == 0)) ? 0 : g.prices[0]; }
		// 지역의 첫 도시에서 가까운 차례로 파는 도시
		private string shops_text(good g, GvoWorldInfo.Info to, int limit) {
			if ((g == null) || (g.cities.Count == 0)) return "";
			List<GvoWorldInfo.Info> list = new List<GvoWorldInfo.Info>(g.cities);
			if (to != null) list.Sort(delegate(GvoWorldInfo.Info x, GvoWorldInfo.Info y) { return distance(x, to).CompareTo(distance(y, to)); });
			List<string> names = new List<string>();
			for (int i = 0; (i < list.Count) && (i < limit); i++) names.Add(list[i].Name);
			return String.Join(", ", names.ToArray()) + ((list.Count > limit) ? " 외 " + (list.Count - limit).ToString() : "");
		}
		static private double distance(GvoWorldInfo.Info a, GvoWorldInfo.Info b) {
			int dx = Math.Abs(a.position.X - b.position.X), dy = a.position.Y - b.position.Y, w = def.GAME_WIDTH / 4;		// position 은 게임 좌표의 1/4
			dx = Math.Min(dx, w - dx);
			return Math.Sqrt((double)dx * dx + (double)dy * dy);
		}
		private void add_bring(string name, GvoWorldInfo.Info to, string why) {
			good g;
			m_goods.TryGetValue(name, out g);
			int value = m_db.Nanban.GetValue(name), price = price_of(g);
			string type = (g != null) ? g.type : type_of(name);
			string shops = shops_text(g, to, 1);
			line l = add(name, (shops != "") ? shops : "생산", (value > 0) ? value.ToString("#,0") : (price > 0) ? price.ToString("#,0") : "-", type, delegate { m_form.ShowLinked(name); });
			l.value_color = (value > 0) ? NOW : DIM;
			l.tip = name + "  (" + type + ")" + ((why != "") ? "\n" + why : "") + "\n사는 곳: " + ((g != null) ? shops_text(g, to, 6) : "파는 곳이 없음(생산하거나 바꿔 온다)")
				+ ((value > 0) ? "\n교환할 때의 가치 " + value.ToString("#,0") : "") + ((price > 0) ? "\n기본 가격 " + price.ToString("#,0") + ((value > 0) ? "" : " (교환할 때의 가치는 모릅니다)") : "") + "\n\n누르면 백과사전에서 봅니다";
		}
		private void add_sub(string title, string note, string tip) {
			line l = add(title, "", "", note, null);
			l.is_sub = l.is_note_dim = true;
			l.tip = tip;
		}
		private void build_nanban() {
			nanban_trade data = m_db.Nanban;
			if (data.Regions.Count == 0) {
				add_dim("남만무역 자료(world\\nanban.xml)를 읽지 못했습니다");
				m_lines.AddRange(m_rows);
				m_rows.Clear();
				return;
			}
			if (m_goods == null) load_goods();
			int now = Math.Min(data.Regions.Count - 1, m_lib.setting.nanban_region);
			nanban_trade.region region = data.Regions[now];
			line l = new line();
			l.pills = new List<pill>();
			for (int i = 0; i < data.Regions.Count; i++) {
				int k = i;
				l.pills.Add(new pill(data.Regions[i].name, i == now, delegate {
					m_lib.setting.nanban_region = k;
					m_scroll = 0;
					rebuild_now();
				}));
			}
			l.tip = "남만무역을 할 지역을 고릅니다";
			m_lines.Add(l);

			// 도시 상태
			Dictionary<string, List<string>> boosts = new Dictionary<string, List<string>>();		// 쳐주는 분류 → "도시 상태"
			string all_good = "";
			bool is_known = false;
			foreach (nanban_trade.city c in region.cities) {
				DateTime time;
				nanban_trade.state s = data.GetState(c.name, out time);
				string name = c.name;
				l = add(name, (s != null) ? s.name : (time != DateTime.MinValue) ? "보통" : "고르기…", "", (time != DateTime.MinValue) ? ago(time) : (c.trust > 0) ? "공헌도 " + c.trust.ToString("#,0") : "", delegate { show_state_menu(name); });
				l.is_note_dim = true;
				l.tip = name + ((c.trust > 0) ? "  (공헌도 " + c.trust.ToString("#,0") + "부터)" : "  (공헌도 없이 시작)") + ((s != null) ? "\n" + s.Text : "") + "\n\n누르면 지금 상태를 고릅니다";
				if (s == null) {
					if (time == DateTime.MinValue) l.ink = DIM;
					continue;
				}
				is_known = true;
				l.badge = s.IsBad ? Color.FromArgb(255, 60, 130, 215) : s.IsAll ? Color.FromArgb(255, 30, 130, 70) : Color.FromArgb(255, 205, 100, 20);
				if (s.IsAll) all_good += ((all_good != "") ? ", " : "") + name;
				else foreach (string t in s.good) {
					List<string> why;
					if (!boosts.TryGetValue(t, out why)) boosts[t] = why = new List<string>();
					why.Add(name + " " + s.name);
				}
			}
			end_group(group.nanban_state, "도시 상태", "누르면 고름", 9);

			// 가져갈 교역품: 상태가 쳐주는 분류마다 셋, 그 뒤에 늘 무난한 것
			GvoWorldInfo.Info to = m_db.World.FindInfo(region.cities[0].name);
			List<string> types = new List<string>(boosts.Keys);
			types.Sort(delegate(string x, string y) { return (boosts[x].Count != boosts[y].Count) ? boosts[y].Count.CompareTo(boosts[x].Count) : String.Compare(x, y); });
			Predicate<string> own = delegate(string n) { return region.gains.Exists(delegate(nanban_trade.gain g) { return g.name == n; }); };
			foreach (string type in types) {
				string reason = String.Join(", ", boosts[type].ToArray());
				add_sub(type, reason, type + "\n" + reason + "라서 쳐줍니다");
				// 이 지역에 추천된 것, 가치를 아는 것, 기본 가격이 비싼 것 순
				List<good> list = new List<good>();
				foreach (good g in m_goods.Values) if ((g.type == type) && !own(g.name)) list.Add(g);
				list.Sort(delegate(good x, good y) {
					int a = bring_rank(region, x.name), b = bring_rank(region, y.name);
					if (a != b) return a.CompareTo(b);
					if (x.value != y.value) return y.value.CompareTo(x.value);
					return (price_of(x) != price_of(y)) ? price_of(y).CompareTo(price_of(x)) : String.Compare(x.name, y.name);
				});
				for (int i = 0; (i < list.Count) && (i < m_lib.setting.world_top); i++) add_bring(list[i].name, to, reason);
			}
			if (all_good != "") add_sub("모든 분류를 쳐줌", all_good + " 호경기", "호경기에는 분류를 가리지 않고 쳐줍니다");
			if (!is_known) add_dim("도시 상태를 고르면 쳐주는 것이 앞에 나옵니다");
			add_sub("늘 무난한 것", "가까운 곳에서", "도시 상태와 상관없이 많이 가져가는 교역품입니다");
			List<string> plain = new List<string>(region.brings);
			foreach (string n in data.Near) if (!plain.Contains(n)) plain.Add(n);
			foreach (string n in plain) add_bring(n, to, region.brings.Contains(n) ? region.name + "에서 잘 바꿔 준다고 알려진 것" : "가까운 곳에서 살 수 있는 것");
			int first = m_lines.Count;
			end_group(group.nanban_bring, region.name + "에 가져갈 것", "주황: 가치  회색: 기본가", types.Count * (m_lib.setting.world_top + 1) + 8);
			m_lines[first].tip = "주황 수는 교환할 때의 가치, 회색 수는 가치를 몰라 대신 쓴 기본 가격입니다. 서로 견줄 수 없습니다\n\n" + m_lines[first].tip;

			// 바꿔 올 교역품
			foreach (nanban_trade.gain g in region.gains) {
				string name = g.name;
				nanban_trade.sell best = g.sells[0];
				l = add(name + ((g.city != "") ? " *" : ""), best.culture, (best.price > 0) ? best.price.ToString("#,0") : "-", type_of(name), delegate { m_form.ShowLinked(name); });
				l.tip = name + "  (" + type_of(name) + ")";
				if (g.city != "") l.tip += "\n* " + g.city + "에서만, 공헌도 " + g.trust.ToString("#,0") + "부터";
				foreach (nanban_trade.sell s in g.sells) l.tip += "\n" + s.culture + ((s.price > 0) ? "  " + s.price.ToString("#,0") : "  비싸게 산다(값은 모름)");
				l.tip += "\n\n누르면 백과사전에서 봅니다";
			}
			first = m_lines.Count;
			end_group(group.nanban_gain, region.name + "에서 바꿔 올 것", "매각가 높은 순", 10);
			m_lines[first].tip = "비싸게 사는 문화권과 시세 100% 때의 매각가입니다(인벤 글, 2026-02-05). * 는 한 도시에서만 바꾸는 것\n\n" + m_lines[first].tip;
		}
		private int bring_rank(nanban_trade.region r, string name) {
			int i = r.brings.IndexOf(name);
			if (i >= 0) return i;
			i = m_db.Nanban.Near.IndexOf(name);
			return (i >= 0) ? 100 + i : 1000;
		}
		private void show_state_menu(string city) {
			ContextMenuStrip menu = new ContextMenuStrip();
			DateTime time;
			nanban_trade.state now = m_db.Nanban.GetState(city, out time);
			foreach (nanban_trade.state st in m_db.Nanban.States) {
				nanban_trade.state s = st;
				filter_item(menu.Items, s.name + "  (" + (s.IsBad ? "쳐주는 것 없음" : nanban_trade.state.TypesText(s.good)) + ")", s == now, delegate { m_db.Nanban.SetState(city, s.name); });
			}
			menu.Items.Add(new ToolStripSeparator());
			filter_item(menu.Items, "보통", (now == null) && (time != DateTime.MinValue), delegate { m_db.Nanban.SetState(city, "보통"); });
			filter_item(menu.Items, "모름 (지우기)", false, delegate { m_db.Nanban.SetState(city, null); });
			menu.Show(Cursor.Position);
		}
		private void build_events() {
			DateTime now = DateTime.Now, from;
			foreach (game_events.entry item in m_db.Events.GetSorted()) {
				game_events.entry e = item;
				MethodInvoker edit = delegate { if (event_edit_form.Edit(m_form, m_db.Events, e)) rebuild_now(); };
				line l;
				if (!e.Next(now, out from)) {
					l = add(e.Title, "끝남", "", "", edit);
					l.ink = DIM;
				} else if (from <= now) {
					l = add(e.Title, "진행 중 · " + game_events.SpanText(from.AddMinutes(e.minutes) - now) + " 남음", "", "", edit);
					l.badge = Color.FromArgb(255, 30, 130, 70);
				} else {
					l = add(e.Title, game_events.SpanText(from - now) + " 뒤", "", game_events.TimeText(from), edit);
					if ((from - now).TotalHours < 24) l.ink = NOW;
				}
				l.is_note_dim = true;
				l.tip = e.kind + ((e.name != "") ? "  " + e.name : "") + "\n" + e.RepeatText + "  (" + game_events.SpanText(TimeSpan.FromMinutes(e.minutes)) + " 동안)"
					+ ((e.memo != "") ? "\n" + e.memo : "") + "\n\n누르면 고치거나 지웁니다";
			}
			int count = m_rows.Count;
			if (count == 0) add_dim("적어 둔 일정이 없습니다");
			end_group(group.events, "이벤트 일정", (count > 0) ? "가까운 것부터" : "", int.MaxValue, false,
				link("이벤트 적기…", delegate { if (event_edit_form.Edit(m_form, m_db.Events, null)) rebuild_now(); }));
		}
		private void build_prices() {
			m_types_seen.Clear();
			m_cultures_seen.Clear();
			line l;
			// 폭락·폭등
			List<market_state.entry> states = m_db.MarketState.GetAll();
			m_states.Clear();
			foreach (market_state.entry e in states) m_states[e.city + "\t" + e.category] = e;
			foreach (market_state.entry e in states) {
				l = add(e.city, e.Text, "", e.ShortElapsed, go(e.city));
				l.badge = e.FadedColor;
				l.tip = e.city + "  " + e.Text + "  (" + e.ElapsedText + ")";
			}
			if (states.Count == 0) add_dim("최근 3시간 안에 아는 것이 없습니다");
			end_group(group.state, "폭락·폭등", (states.Count > 0) ? states.Count.ToString() + "곳" : "", m_lib.setting.world_state_rows);

			// 시세의 필터와 정렬 단추. 두 시세 목록 바로 위에 둔다(사용자 요청 2026-12-30: 맨 위에 있으니 이상하다)
			// 무엇으로 거르는지가 바로 보이게 나누고(사용자 요청 2026-12-30: 대시보드처럼), 켜 둔 조건은 아랫줄에서 하나씩 지운다
			l = add("", "", "", "", null);
			l.pills = new List<pill>();
			l.pills.Add(new pill("문화권 ▾", m_filter_culture != ALL, show_culture_menu));
			l.pills.Add(new pill("품목 ▾", (m_filter_type != "") || (m_filter_item != ""), show_item_menu));
			l.pills.Add(new pill("조건 ▾", (m_filter_state != 0) || m_filter_recent || m_filter_good, show_condition_menu));
			l.pills.Add(new pill((is_reverse ? "↑ " : "↓ ") + SORT_NAMES[(int)sort_key] + " ▾", false, show_sort_menu));
			l.tip = "아래의 비싸게 팔 곳과 싸게 살 곳을 거르고 정렬합니다";
			List<pill> on = get_filters();
			if (on.Count > 0) {
				if (on.Count > 1) {
					pill clear = new pill("모두 지우기", false, clear_filters);
					clear.is_link = true;
					on.Add(clear);
				}
				l = add("", "", "", "", null);
				l.pills = on;
				l.tip = "누르면 그 조건을 지웁니다";
			}
			m_lines.AddRange(m_rows);
			m_rows.Clear();

			// 비싸게 팔 곳: 문화권·품목마다 비싼 곳 셋(사용자 요청 2026-12-30). 교역품순이면 전 세계에서 품목마다 셋
			List<market_price.entry> sells = m_watch.GetWorldSells();
			int all = sells.Count;
			filter_prices(sells);
			if (m_filter_good) sells.RemoveAll(delegate(market_price.entry e) { return e.percent < m_watch.Opt.sell_min; });
			sells.Sort(delegate(market_price.entry x, market_price.entry y) { return (x.percent != y.percent) ? y.percent.CompareTo(x.percent) : y.time.CompareTo(x.time); });
			Dictionary<string, int> used = new Dictionary<string, int>();
			sells = sells.FindAll(delegate(market_price.entry e) {
				string key = ((sort_key == sort.item) ? "" : culture_of(e.city).ToString()) + "\t" + e.item;
				int n;
				used.TryGetValue(key, out n);
				used[key] = n + 1;
				return n < m_lib.setting.world_top;
			});
			add_prices(sells, true);
			if (sells.Count == 0) add_dim((all > 0) ? "필터에 맞는 것이 없습니다" : m_watch.HasItems ? "관심 품목의 아는 매각 시세가 없습니다" : "관심 품목을 고르면 나옵니다");
			int first = m_lines.Count;
			end_group(group.sell, "비싸게 팔 곳", ((sort_key == sort.item) ? "품목마다 " : "문화권·품목마다 ") + m_lib.setting.world_top.ToString() + "곳", is_grouped ? int.MaxValue : 16, false,
				link("관심 품목 고르기…", delegate { m_form.ShowWatchItems(); rebuild_now(); }), link("개수·기준 설정…", delegate { m_form.ShowPriceSettings(); rebuild_now(); }));
			m_lines[first].tip = "문화권마다 고른 관심 품목을 비싸게 사는 도시입니다\n\n" + m_lines[first].tip;

			List<market_price.entry> buys = m_watch.GetBuyRows().ConvertAll<market_price.entry>(delegate(watch_prices.row r) { return r.e; });
			all = buys.Count;
			filter_prices(buys);
			add_prices(buys, false);
			if (buys.Count == 0) add_dim((all > 0) ? "필터에 맞는 것이 없습니다" : "아는 것이 없습니다");
			end_group(group.buy, "싸게 살 곳", m_watch.Opt.buy_max.ToString() + "% 이하", m_lib.setting.world_buy_rows + 1);		// 칸 이름 한 줄을 더한다

		}
		static private string ago(DateTime t) {
			TimeSpan d = DateTime.Now - t;
			if (d.TotalMinutes < 1) return "방금";
			if (d.TotalHours < 1) return ((int)d.TotalMinutes).ToString() + "분 전";
			if (d.TotalDays < 1) return ((int)d.TotalHours).ToString() + "시간 전";
			return ((int)d.TotalDays).ToString() + "일 전";
		}
		static private string source_text(string s) {
			switch (s) {
				case "인식": return " (게임 화면에서 읽음)";
				case "직접": return " (직접 고침)";
				case "공유": return " (공유받음)";
				case "로그": return " (채팅 로그에서 읽음)";
			}
			return "";
		}
		/*-------------------------------------------------------------------------
		 월드 클락: 서버마다 다른 시대(15~18세기, 1~5기)를 골라 두면 그 시대의 역사적 사건과 시대 물품이 나온다
		 시대 물품은 월드 클락이 다른 시대여도 호칭 "때를 아는 자(그 시대)"를 달면 판다(사용자 설명 2026-12-30)
		 시대가 바뀌는 때는 자료마다 달라 적지 않는다. 역사적 사건은 참고 표(76_historical_event), 품목은 판매 줄의 era 다
		---------------------------------------------------------------------------*/
		private class era_good { public string name, city, era; }
		private List<era_good> m_era_goods;
		private bool get_era(out int century, out int period, out DateTime time) {
			century = period = 0;
			time = DateTime.MinValue;
			string server = GvoWorldInfo.GetServerString(m_lib.setting.server) + "=";
			foreach (string s in m_lib.setting.world_era.Split(';')) {
				if (!s.StartsWith(server)) continue;
				string[] p = s.Substring(server.Length).Split('-', '@');
				long ticks;
				if ((p.Length == 3) && Int32.TryParse(p[0], out century) && Int32.TryParse(p[1], out period) && Int64.TryParse(p[2], out ticks) && (ticks > 0) && (ticks < DateTime.MaxValue.Ticks)) {
					time = new DateTime(ticks);
					return true;
				}
			}
			return false;
		}
		private void set_era(int century, int period) {
			string server = GvoWorldInfo.GetServerString(m_lib.setting.server) + "=";
			List<string> list = new List<string>();
			foreach (string s in m_lib.setting.world_era.Split(';')) if ((s != "") && !s.StartsWith(server)) list.Add(s);
			if (century > 0) list.Add(server + century.ToString() + "-" + period.ToString() + "@" + DateTime.Now.Ticks.ToString());
			m_lib.setting.world_era = String.Join(";", list.ToArray());
			rebuild_now();
		}
		// "15세기 : 4, 5 / 16세기 : 1", "16세기 5기", "19세기"(기가 없으면 그 세기 내내)
		static public bool IsEra(string era, int century, int period) {
			foreach (string part in era.Split('/')) {
				int at = part.IndexOf("세기");
				int c;
				if ((at < 0) || !Int32.TryParse(part.Substring(0, at).Trim(), out c) || (c != century)) continue;
				string rest = part.Substring(at + 2).Trim(' ', ':', '기');
				if ((rest == "") || (Array.IndexOf(rest.Replace(" ", "").Split(','), period.ToString()) >= 0)) return true;
			}
			return false;
		}
		private void load_era_goods() {
			m_era_goods = new List<era_good>();
			foreach (GvoWorldInfo.Info i in m_db.World.Cities) {
				for (int g = 0; g < (int)GvoWorldInfo.Info.GroupIndex.max; g++) {
					int count = i.GetCount((GvoWorldInfo.Info.GroupIndex)g);
					for (int n = 0; n < count; n++) {
						GvoWorldInfo.Info.Group.Data d = i.GetData((GvoWorldInfo.Info.GroupIndex)g, n);
						if ((d == null) || (d.Era == "")) continue;
						era_good e = new era_good();
						e.name = d.Name;
						e.city = i.Name;
						e.era = d.Era;
						m_era_goods.Add(e);
					}
				}
			}
			m_era_goods.Sort(delegate(era_good x, era_good y) { return (x.city != y.city) ? String.Compare(x.city, y.city) : String.Compare(x.name, y.name); });
		}
		private void build_clock() {
			int century, period;
			DateTime time;
			bool is_known = get_era(out century, out period, out time);
			string era = century.ToString() + "세기 " + period.ToString() + "기";
			line l = add("", "", "", "", null);
			l.pills = new List<pill>();
			l.pills.Add(new pill(is_known ? era + " ▾" : "지금 시대 고르기 ▾", is_known, show_era_menu));
			if (!is_known) add_dim("고르면 역사적 사건과 시대 물품이 나옵니다");
			else {
				int events = 0, goods = 0;
				foreach (game_info.category c in m_db.GameInfo.categories) {
					if (c.name != "역사적 사건") continue;
					foreach (game_info.point p in c.points) {
						if (!(p.note + " ").Contains("시대: " + era + " ")) continue;
						if (events++ == 0) add_sub("역사적 사건", "", "");
						string how = "", name = p.name;
						foreach (string s in p.note.Split(new string[] { " / " }, StringSplitOptions.None)) if (s.StartsWith("개입: ")) how = s.Substring(4);
						l = add(name, how, "", "", delegate { m_form.ShowLinked(name); });
						l.tip = name + "\n" + p.note.Replace(" / ", "\n") + "\n\n누르면 백과사전에서 봅니다";
					}
				}
				if (m_era_goods == null) load_era_goods();
				foreach (era_good e in m_era_goods) {
					if (!IsEra(e.era, century, period)) continue;
					if (goods++ == 0) add_sub("시대 물품 (이 시대이거나 호칭을 달면)", "", "");
					l = add(e.name, e.city, "", "", go(e.city));
					l.tip = e.name + "\n" + e.city + "에서 팝니다\n파는 시대: " + e.era + "\n월드 클락이 이 시대가 아니어도 호칭 \"때를 아는 자(" + century.ToString() + "세기-" + period.ToString() + ")\"를 달면 살 수 있습니다";
				}
				if (events + goods == 0) add_dim("이 시대의 자료가 없습니다");
			}
			end_group(group.clock, "월드 클락", is_known ? ago(time) + " 적음" : "직접 적는 것", 14, false, is_known ? link("이 시대의 호칭을 주는 퀘스트 보기…", delegate { m_form.ShowEraQuests(century.ToString() + "세기-" + period.ToString()); }) : null, link("호칭별 시대 물품 보기…", delegate { m_form.ShowInfoCategory("호칭별 시대 물품"); }));
		}
		private void show_era_menu() {
			int century, period;
			DateTime time;
			get_era(out century, out period, out time);
			ContextMenuStrip menu = new ContextMenuStrip();
			for (int c = 15; c <= 18; c++) {
				ToolStripMenuItem m = new ToolStripMenuItem(c.ToString() + "세기");
				m.Checked = c == century;
				for (int k = 1; k <= 5; k++) {
					int cc = c, kk = k;
					ToolStripMenuItem x = new ToolStripMenuItem(c.ToString() + "세기 " + k.ToString() + "기", null, delegate { set_era(cc, kk); });
					x.Checked = (c == century) && (k == period);
					m.DropDownItems.Add(x);
				}
				menu.Items.Add(m);
			}
			menu.Items.Add(new ToolStripSeparator());
			menu.Items.Add("모름", null, delegate { set_era(0, 0); }).Enabled = century > 0;
			menu.Show(Cursor.Position);
		}
		private void build_nations() {
			line l;
			// 해역 변동: 게임 화면에서 읽거나 사람이 고친 것. 새로 바뀐 것부터. 위험해역으로 돌아온 것은 하루 동안 보인다
			List<sea_area.sea_area_once> seas = m_db.SeaArea.groups.FindAll(delegate(sea_area.sea_area_once s) {
				return (s.type != sea_area.sea_area_once.sea_type.normal) || ((DateTime.Now - s.changed).TotalHours < 24);
			});
			seas.Sort(delegate(sea_area.sea_area_once x, sea_area.sea_area_once y) { return (x.changed != y.changed) ? y.changed.CompareTo(x.changed) : String.Compare(x.name, y.name); });
			foreach (sea_area.sea_area_once s in seas) {
				bool is_known = s.changed != DateTime.MinValue;
				l = add(s.name, s.type_str, "", is_known ? ago(s.changed) + ((s.source != "") ? " " + s.source : "") : "", delegate { m_form.ExecFunction(KeyFunction.setting_window_button_09); });
				l.is_note_dim = true;
				l.badge = (s.type == sea_area.sea_area_once.sea_type.safty) ? Color.FromArgb(255, 40, 120, 190) : (s.type == sea_area.sea_area_once.sea_type.lawless) ? Color.FromArgb(255, 190, 50, 40) : Color.FromArgb(255, 130, 130, 130);
				l.tip = s.name + "  " + s.type_str + (is_known ? "\n" + s.changed.ToString("M월 d일 HH:mm") + "에 바뀜" + source_text(s.source) : "\n언제 바뀌었는지 모릅니다") + "\n\n누르면 해역 변동을 직접 고칩니다";
			}
			if (m_rows.Count == 0) add_dim("모두 위험해역입니다");
			end_group(group.sea, "해역 변동", m_lib.setting.read_sea && m_lib.setting.read_game_screen ? "자동 인식" : "직접 적은 것", int.MaxValue, false, link("해역 변동 직접 고치기…", delegate { m_form.ExecFunction(KeyFunction.setting_window_button_09); }));

			build_clock();

			// 국가 순위와 중심도시(공식 홈페이지)
			string server = GvoWorldInfo.GetServerString(m_lib.setting.server);
			foreach (string s in nation_rank.Instance.GetRankText(server).Split(new string[] { " · " }, StringSplitOptions.RemoveEmptyEntries)) {
				int at = s.IndexOf(' ');
				if (at > 0) add(s.Substring(0, at) + "위", s.Substring(at + 1), "", "", null);
			}
			foreach (nation_rank.city c in nation_rank.Instance.GetCities(server)) {
				if (c.is_central) add(c.name, c.nation, "", "중심도시", go(c.name));
			}
			string date = nation_rank.Instance.GetDate(server);
			if (m_rows.Count == 0) add_dim("아직 받지 못했습니다");
			end_group(group.rank, "국가 순위", server + (String.IsNullOrEmpty(date) ? "" : " " + date), 20);
		}
		private void add_price(string name, market_price.entry e) {
			market_state.entry st = state_of(e);
			line l = add(name, e.city + ((st == null) ? "" : (st.st == market_state.state.surplus) ? " 남돌" : st.IsCrash ? " 폭락" : " 폭등"), e.PercentText, e.ElapsedText, go(e.city));
			l.ink = e.IsOld ? DIM : INK;
			l.value_color = e.IsOld ? DIM : e.Color;		// 도시 창의 시세와 같은 색(오름 주황, 내림 청록)
			l.tip = e.city + "\n" + watch_prices.TipLine(e) + ((st != null) ? "\n" + st.Text + "  (" + st.ElapsedText + ")" : "") + ((l.click != null) ? "\n\n누르면 지도를 이 도시로 옮깁니다" : "");
		}

		/*-------------------------------------------------------------------------
		 세계 화면의 정렬과 필터(사용자 요청 2026-12-30: 도시 창의 목록처럼)
		 정렬은 setting.world_sort(sort * 2 + 거꾸로)에 기억하고, 필터는 켜 있는 동안만 유지한다
		---------------------------------------------------------------------------*/
		private enum sort { culture, item, city, price, time, state }		// 저장하므로 순서를 바꾸지 말 것
		static private readonly string[] SORT_NAMES = new string[] { "문화권별", "교역품순", "도시순", "시세순", "최근 것부터", "폭락·폭등 먼저" };
		private const int ALL = -1;
		private int m_filter_culture = ALL;
		private string m_filter_type = "", m_filter_item = "";
		private int m_filter_state;				// 0 전부, 1 폭등만, 2 폭락만
		private bool m_filter_recent, m_filter_good;
		private Dictionary<string, market_state.entry> m_states = new Dictionary<string, market_state.entry>();		// "도시\t품목 종류"
		private Dictionary<string, string> m_item_types = new Dictionary<string, string>();
		private Dictionary<string, int> m_city_cultures = new Dictionary<string, int>();
		private SortedDictionary<string, SortedDictionary<string, bool>> m_types_seen = new SortedDictionary<string, SortedDictionary<string, bool>>();	// 메뉴에 낼 종류와 품목
		private SortedDictionary<int, bool> m_cultures_seen = new SortedDictionary<int, bool>();
		private int m_fold_buy;					// "싸게 살 곳"에서 접은 문화권(비트)

		private sort sort_key { get { return (sort)(m_lib.setting.world_sort / 2); } }
		private bool is_reverse { get { return (m_lib.setting.world_sort & 1) != 0; } }
		private bool is_grouped { get { return (sort_key == sort.culture) || (sort_key == sort.item); } }
		// 같은 것을 다시 고르면 거꾸로
		private void set_sort(sort s) {
			m_lib.setting.world_sort = (int)s * 2 + (((sort_key == s) && !is_reverse) ? 1 : 0);
			m_scroll = 0;
			rebuild_now();
		}
		private void sort_by<T>(List<T> list, Comparison<T> first, Comparison<T> then) {
			int dir = is_reverse ? -1 : 1;
			list.Sort(delegate(T x, T y) {
				int c = first(x, y) * dir;
				return (c != 0) ? c : then(x, y);
			});
		}
		private int culture_of(string city) {
			int c;
			if (m_city_cultures.TryGetValue(city, out c)) return c;
			GvoWorldInfo.Info info = m_db.World.FindInfo(city);
			return m_city_cultures[city] = (info != null) ? (int)info.CulturalSphere : 0;
		}
		// 문화권을 모르는 도시는 맨 뒤
		private int culture_rank(string city) {
			int c = culture_of(city);
			return (c == 0) ? 1000 : c;
		}
		static private string culture_name(int c) { return (c == 0) ? "문화권 모름" : GvoWorldInfo.GetCulturalSphereString((GvoWorldInfo.CulturalSphere)c); }
		private string type_of(string item) {
			string t;
			if (m_item_types.TryGetValue(item, out t)) return t;
			ItemDatabase.Data d = m_db.ItemDatabase.Find(item);
			return m_item_types[item] = (d != null) ? d.Type : "";
		}
		private market_state.entry state_of(market_price.entry e) {
			market_state.entry s;
			return m_states.TryGetValue(e.city + "\t" + type_of(e.item), out s) ? s : null;
		}
		// 대폭등, 폭등, 없음, 남돌, 폭락, 대폭락
		static private int state_rank(market_state.entry s) {
			if (s == null) return 2;
			switch (s.st) {
				case market_state.state.big_boom: return 0;
				case market_state.state.boom: return 1;
				case market_state.state.surplus: return 3;
				case market_state.state.crash: return 4;
			}
			return 5;
		}
		private bool is_culture_ok(string city) { return (m_filter_culture == ALL) || (culture_of(city) == m_filter_culture); }
		private bool is_state_ok(market_state.entry s) { return (m_filter_state == 0) || ((s != null) && (s.IsCrash == (m_filter_state == 2))); }
		private void note_seen(int culture, string type, string item) {
			m_cultures_seen[(culture == 0) ? 1000 : culture] = true;
			if (type == "") return;
			SortedDictionary<string, bool> items;
			if (!m_types_seen.TryGetValue(type, out items)) m_types_seen[type] = items = new SortedDictionary<string, bool>();
			if (item != "") items[item] = true;
		}
		private void filter_prices(List<market_price.entry> list) {
			foreach (market_price.entry e in list) note_seen(culture_of(e.city), type_of(e.item), e.item);
			list.RemoveAll(delegate(market_price.entry e) {
				return !is_culture_ok(e.city) || ((m_filter_type != "") && (type_of(e.item) != m_filter_type)) || ((m_filter_item != "") && (e.item != m_filter_item))
					|| (m_filter_recent && e.IsOld) || !is_state_ok(state_of(e));
			});
		}
		// 시세의 줄: 칸 이름 + 정렬한 줄. 문화권별이면 문화권마다 작은 제목을 붙이고 눌러 접는다
		private void add_prices(List<market_price.entry> list, bool is_sell) {
			if (list.Count == 0) return;
			int dir = is_sell ? 1 : -1;
			Comparison<market_price.entry> good = delegate(market_price.entry x, market_price.entry y) { return (x.percent != y.percent) ? y.percent.CompareTo(x.percent) * dir : y.time.CompareTo(x.time); };
			// 문화권 안에서는 가장 좋은 값이 있는 품목부터
			Dictionary<string, int> best = new Dictionary<string, int>();
			foreach (market_price.entry e in list) {
				string k = culture_of(e.city).ToString() + "\t" + e.item;
				int v;
				if (!best.TryGetValue(k, out v) || (e.percent * dir > v)) best[k] = e.percent * dir;
			}
			Comparison<market_price.entry> by_item = delegate(market_price.entry x, market_price.entry y) {
				if (sort_key == sort.culture) {
					int c = best[culture_of(y.city).ToString() + "\t" + y.item].CompareTo(best[culture_of(x.city).ToString() + "\t" + x.item]);
					if (c == 0) c = String.Compare(x.item, y.item);
					if (c != 0) return c;
				}
				return good(x, y);
			};
			sort_by(list, delegate(market_price.entry x, market_price.entry y) {
				switch (sort_key) {
					case sort.culture: return culture_rank(x.city).CompareTo(culture_rank(y.city));
					case sort.item: return String.Compare(x.item, y.item);
					case sort.city: return String.Compare(x.city, y.city);
					case sort.time: return y.time.CompareTo(x.time);
					case sort.state: return state_rank(state_of(x)).CompareTo(state_rank(state_of(y))) * dir;
				}
				return y.percent.CompareTo(x.percent) * dir;
			}, by_item);

			string mark = is_reverse ? "▲" : "▼";
			line head = add("품목" + ((sort_key == sort.item) ? mark : ""), "도시" + ((sort_key == sort.city) ? mark : ""), "시세" + ((sort_key == sort.price) ? mark : ""), "때" + ((sort_key == sort.time) ? mark : ""), null);
			head.ink = head.value_color = INK;		// 도시 창 목록의 칸 이름과 같은 색
			head.col_click = delegate(int col) { set_sort(new sort[] { sort.item, sort.city, sort.price, sort.time }[col]); };
			head.tip = "칸 이름을 누르면 그 순서로 정렬합니다. 다시 누르면 거꾸로 됩니다";

			int culture = ALL;
			string item = null;
			bool is_fold = false;
			foreach (market_price.entry e in list) {
				if ((sort_key == sort.culture) && (culture_of(e.city) != culture)) {
					culture = culture_of(e.city);
					item = null;
					int bit = 1 << (culture & 31);
					is_fold = ((is_sell ? m_lib.setting.board_fold_culture : m_fold_buy) & bit) != 0;
					line sub = link((is_fold ? "▸ " : "▾ ") + culture_name(culture), delegate {
						if (is_sell) m_lib.setting.board_fold_culture ^= bit;
						else m_fold_buy ^= bit;
						rebuild_now();
					});
					sub.ink = INK;
					sub.is_sub = true;
					int now = culture;
					if (is_fold) sub.note = list.FindAll(delegate(market_price.entry o) { return culture_of(o.city) == now; }).Count.ToString() + "줄";
					sub.tip = is_fold ? "누르면 펼칩니다" : "누르면 접습니다";
					m_rows.Add(sub);
				}
				if (is_fold) continue;
				add_price((is_grouped && (e.item == item)) ? "" : e.item, e);
				item = e.item;
			}
		}
		// 켜 둔 조건들. 누르면 그것만 지운다
		private List<pill> get_filters() {
			List<pill> on = new List<pill>();
			if (m_filter_culture != ALL) on.Add(filter_pill(culture_name(m_filter_culture), delegate { m_filter_culture = ALL; }));
			if ((m_filter_item != "") || (m_filter_type != "")) on.Add(filter_pill((m_filter_item != "") ? m_filter_item : m_filter_type, delegate { m_filter_type = m_filter_item = ""; }));
			if (m_filter_state != 0) on.Add(filter_pill((m_filter_state == 1) ? "폭등만" : "폭락만", delegate { m_filter_state = 0; }));
			if (m_filter_recent) on.Add(filter_pill("3시간 안", delegate { m_filter_recent = false; }));
			if (m_filter_good) on.Add(filter_pill(m_watch.Opt.sell_min.ToString() + "%↑", delegate { m_filter_good = false; }));
			return on;
		}
		private pill filter_pill(string name, MethodInvoker clear) {
			return new pill(name + " ×", true, delegate { clear(); m_scroll = 0; rebuild_now(); });
		}
		private void clear_filters() {
			m_filter_culture = ALL;
			m_filter_type = m_filter_item = "";
			m_filter_state = 0;
			m_filter_recent = m_filter_good = false;
			m_scroll = 0;
			rebuild_now();
		}
		private ToolStripMenuItem filter_item(ToolStripItemCollection to, string text, bool is_on, MethodInvoker set) {
			ToolStripMenuItem m = new ToolStripMenuItem(text, null, delegate { set(); m_scroll = 0; rebuild_now(); });
			m.Checked = is_on;
			to.Add(m);
			return m;
		}
		private void show_culture_menu() {
			ContextMenuStrip menu = new ContextMenuStrip();
			filter_item(menu.Items, "전체", m_filter_culture == ALL, delegate { m_filter_culture = ALL; });
			menu.Items.Add(new ToolStripSeparator());
			foreach (int seen in m_cultures_seen.Keys) {
				int c = (seen == 1000) ? 0 : seen;
				filter_item(menu.Items, culture_name(c), m_filter_culture == c, delegate { m_filter_culture = c; });
			}
			menu.Show(Cursor.Position);
		}
		private void show_item_menu() {
			ContextMenuStrip menu = new ContextMenuStrip();
			filter_item(menu.Items, "전체", (m_filter_type == "") && (m_filter_item == ""), delegate { m_filter_type = m_filter_item = ""; });
			menu.Items.Add(new ToolStripSeparator());
			foreach (KeyValuePair<string, SortedDictionary<string, bool>> t in m_types_seen) {
				string type = t.Key;
				ToolStripMenuItem m = new ToolStripMenuItem(type);
				m.Checked = m_filter_type == type;
				filter_item(m.DropDownItems, type + " 모두", (m_filter_type == type) && (m_filter_item == ""), delegate { m_filter_type = type; m_filter_item = ""; });
				foreach (string n in t.Value.Keys) {
					string name = n;
					filter_item(m.DropDownItems, name, m_filter_item == name, delegate { m_filter_type = type; m_filter_item = name; });
				}
				menu.Items.Add(m);
			}
			menu.Items.Add(new ToolStripSeparator());
			menu.Items.Add("관심 품목 고르기…", null, delegate { m_form.ShowWatchItems(); });
			menu.Show(Cursor.Position);
		}
		private void show_condition_menu() {
			ContextMenuStrip menu = new ContextMenuStrip();
			filter_item(menu.Items, "폭등한 것만", m_filter_state == 1, delegate { m_filter_state = (m_filter_state == 1) ? 0 : 1; });
			filter_item(menu.Items, "폭락한 것만", m_filter_state == 2, delegate { m_filter_state = (m_filter_state == 2) ? 0 : 2; });
			menu.Items.Add(new ToolStripSeparator());
			filter_item(menu.Items, "3시간 넘은 시세는 빼기", m_filter_recent, delegate { m_filter_recent = !m_filter_recent; });
			filter_item(menu.Items, "팔 곳은 " + m_watch.Opt.sell_min.ToString() + "% 이상만", m_filter_good, delegate { m_filter_good = !m_filter_good; });
			menu.Show(Cursor.Position);
		}
		private void show_sort_menu() {
			ContextMenuStrip menu = new ContextMenuStrip();
			for (int i = 0; i < SORT_NAMES.Length; i++) {
				sort s = (sort)i;
				ToolStripMenuItem m = new ToolStripMenuItem(SORT_NAMES[i], null, delegate { if (sort_key != s) set_sort(s); });
				m.Checked = sort_key == s;
				menu.Items.Add(m);
			}
			menu.Items.Add(new ToolStripSeparator());
			ToolStripMenuItem rev = new ToolStripMenuItem("거꾸로", null, delegate { set_sort(sort_key); });
			rev.Checked = is_reverse;
			menu.Items.Add(rev);
			menu.Show(Cursor.Position);
		}

		/*-------------------------------------------------------------------------
		 항해
		---------------------------------------------------------------------------*/
		private void build_sail() {
			GlobalSettings s = m_lib.setting;
			line l;
			build_plan();
			bool has_pos = m_myship_info.is_analized_pos;
			l = add("위치", has_pos ? m_myship_info.pos.X.ToString() + ", " + m_myship_info.pos.Y.ToString() : "아직 읽지 못함", "", has_pos ? "지도로 가기" : "", null);
			if (has_pos) l.click = delegate {
				s.centering_gpos = m_myship_info.pos;
				s.req_centering_gpos.Request();
			};
			if (m_info_windows.WhereText != "") add("있는 곳", m_info_windows.WhereText, "", "", null);
			l = add("배 따라가기", s.center_myship ? "켜짐" : "꺼짐", "", s.center_myship ? "끄기" : "켜기", exec(KeyFunction.setting_window_button_07));
			l.tip = "내 배를 지도 가운데에 둡니다";
			l = add("항로 기록", s.save_searoutes ? "켜짐" : "꺼짐", "", s.save_searoutes ? "끄기" : "켜기", exec(KeyFunction.setting_window_button_00));
			end_group(group.ship, "내 배", "", 9);

			add("이자일수", m_db.InterestDays.GetDays().ToString() + "일", "", "", null);
			add(m_db.BuildShipCounter.GetBarLabel(), m_db.BuildShipCounter.GetBarString(), "", "", null);
			MethodInvoker timers = delegate { timer_form.Show(m_form, m_db); };
			foreach (user_timers.timer t in m_db.Timers.Sorted) add((t.name != "") ? t.name : t.kind, t.RemainShort, "", "", timers).tip = t.kind + "  " + t.name + "\n" + t.EndString;
			end_group(group.days, "남은 날", "", 9, false, link("타이머 열기…", timers));

			List<SeaRoutes.Voyage> list = new List<SeaRoutes.Voyage>();
			foreach (SeaRoutes.Voyage v in m_db.SeaRoute.searoutes) if (!v.IsEmpty) list.Add(v);
			list.Sort(delegate(SeaRoutes.Voyage x, SeaRoutes.Voyage y) { return y.DateTime.CompareTo(x.DateTime); });
			for (int i = 0; (i < list.Count) && (i < 20); i++) {
				SeaRoutes.Voyage v = list[i];
				string name = port_text(v.From, v.MapPoint1st) + " → " + port_text(v.To, v.MapPointLast);
				l = add(name, "", v.MaxDaysString, (v.AverageKnot > 0) ? v.AverageKnot.ToString("0.0") + "kt" : "", delegate {
					s.centering_gpos = v.GamePointLast;
					s.req_centering_gpos.Request();
				});
				l.tip = name + "  " + v.DateTimeString + "\n평균 속도는 항로 길이 / 항해 일수입니다. \"?\" 가 붙은 이름은 읽지 못해 가까운 장소로 어림한 것입니다\n\n누르면 항로가 끝난 자리로 지도를 옮깁니다";
			}
			if (list.Count == 0) add_dim("기록한 항해가 없습니다");
			end_group(group.voyage, "지난 항해", "", 6, false, link("항로도 목록 열기…", exec(KeyFunction.setting_window_button_11)));
		}
		// 항해 계획: 출발지, 들를 곳(지금 갈 곳은 할 일까지), 넣기·지우기
		private void build_plan() {
			voyage_plan plan = m_form.Voyage;
			line l;
			voyage_plan.stop next = plan.Next;
			// 추천 항로의 기준(사용자 제안 2026-12-27). 하나를 고르고 유해 회피는 따로 켠다
			GlobalSettings st = m_lib.setting;
			l = add("", "", "", "", null);
			l.pills = new List<pill>();
			l.pills.Add(new pill("기준: " + route_option.NAMES[st.route_mode] + " ▾", st.route_mode != route_option.TURN, show_route_menu));
			l.pills.Add(new pill("유해 회피", st.route_avoid, delegate { m_form.SetRouteOption(st.route_mode, !st.route_avoid); rebuild_now(); }));
			l.tip = route_option.TIPS[st.route_mode] + "\n\n유해 회피: 대서양은 해역이 바뀌는 자리 위주로, 무법 해역은 최적 항로에서 조금 비켜서, 희망봉 근처는 크게 돕니다";
			if (!plan.IsEmpty) {
				l = add("출발", (plan.Start != null) ? plan.Start.name : m_form.VoyageFrom, "", (plan.Start != null) ? "내 배로" : "", null);
				l.tip = (plan.Start != null) ? "누르면 정해 둔 출발지를 지우고 내 배(또는 지금 있는 도시)에서 출발합니다.\n배가 이 항로에 들어오면 저절로 내 배의 위치로 바뀝니다" : "내 배의 자리, 지금 있는 도시, 마지막에 들른 곳, 왼쪽 창의 도시 순으로 정합니다.\n지도를 우클릭해 \"출발지로 설정\"으로 바꿀 수 있습니다";
				if (plan.Start != null) l.click = delegate { plan.SetStart(null); rebuild_now(); };
				else l.b += " (자동)";
			}
			float total = 0;
			string quest = "";
			for (int i = 0; i < plan.Stops.Count; i++) {
				voyage_plan.stop s = plan.Stops[i];
				if ((s.quest != "") && (s.quest != quest)) {
					string q = s.quest;
					l = add("「" + q + "」", "", "", "", delegate { m_form.ShowLinked(q); });
					l.ink = DIM;
					l.tip = "누르면 백과사전에서 이 " + ((s.kind == voyage_plan.KIND_MAP) ? "지도를" : "퀘스트를") + " 봅니다";
				}
				quest = s.quest;
				float leg = s.is_done ? -1 : m_form.GetVoyageLeg(s);
				if (leg > 0) total += leg;
				bool is_last = i == plan.Stops.Count - 1;
				string head = s.is_done ? "✓ " : (s == next) ? "▶ " : (i + 1).ToString() + ". ";
				l = add(head + (is_last ? "목적지" : "중계지"), s.name, (!s.is_done && (leg > 0)) ? leg.ToString("#,0") : "", (!s.is_done && s.is_here) ? "도착" : "", delegate { m_form.CenterMap(s.pos); });
				l.right_click = delegate { show_stop_menu(plan, s); };
				l.ink = s.is_done ? DIM : (s == next) ? NOW : INK;
				l.tip = s.name + (s.IsWalk ? "  (" + s.port + "에 배를 대고 걸어서)" : "") + ((s.note != "") ? "\n" + s.note : "") + ((leg > 0) ? "\n앞의 곳에서 뱃길 " + leg.ToString("#,0") + " (측량 좌표)" : "")
					+ "\n\n누르면 지도로 갑니다. 우클릭하면 끝냄·순서·빼기 메뉴가 나옵니다";
				if (s != next) continue;
				if (s.IsWalk) add("    " + s.port + "에 배를 대고 걸어서", "", "", "", null).ink = DIM;
				if (s.note != "") foreach (string n in s.note.Split('\n')) {
					l = add("    · " + n, "", "", "", null);
					l.tip = n;
				}
				l = link("    여기 일을 끝냄" + (is_last ? "" : " → 다음으로"), delegate { plan.SetDone(s, true); rebuild_now(); });
				l.tip = "게임 화면 자동 인식을 쓰면 들른 뒤 바다에 나올 때 저절로 끝냄이 됩니다";
				m_rows.Add(l);
			}
			if (plan.Stops.Count == 0) add_dim("지도를 우클릭해 목적지를 정합니다");
			else if (next == null) add_dim("모두 돌았습니다");
			foreach (KeyValuePair<string, string> f in plan.FinishedQuests()) {
				string kind = f.Key, name = f.Value;
				if (m_form.IsVoyageQuestDone(kind, name)) continue;
				m_rows.Add(link("「" + name + "」 끝낸 것으로 표시", delegate { m_form.SetVoyageQuestDone(kind, name); rebuild_now(); }));
			}
			List<line> foot = new List<line>();
			foot.Add(link("장소 넣기…", delegate { m_form.ShowVoyagePlaces(); rebuild_now(); }));
			foot.Add(link("퀘스트에서 고르기…", delegate { m_form.ShowVoyageQuests(); }));
			if (!plan.IsEmpty) foot.Add(link("계획 지우기", delegate { plan.Clear(); rebuild_now(); }));
			string note = (next == null) ? "" : plan.PendingCount.ToString() + "곳" + (m_form.IsRouteBusy ? " · 항로 계산 중…" : (total > 0) ? " · 거리 " + total.ToString("#,0") : "");
			end_group(group.route, "항해 계획", note, 100, false, foot.ToArray());
		}
		private void show_route_menu() {
			ContextMenuStrip menu = new ContextMenuStrip();
			for (int i = 0; i < route_option.NAMES.Length; i++) {
				int mode = i;
				ToolStripMenuItem item = new ToolStripMenuItem(route_option.NAMES[i], null, delegate { m_form.SetRouteOption(mode, m_lib.setting.route_avoid); rebuild_now(); });
				item.Checked = m_lib.setting.route_mode == i;
				item.ToolTipText = route_option.TIPS[i];
				menu.Items.Add(item);
			}
			menu.Show(Cursor.Position);
		}
		private void show_stop_menu(voyage_plan plan, voyage_plan.stop s) {
			ContextMenuStrip menu = new ContextMenuStrip();
			int i = plan.Stops.IndexOf(s);
			menu.Items.Add(s.is_done ? "끝냄 취소" : "끝냄", null, delegate { plan.SetDone(s, !s.is_done); rebuild_now(); });
			if (s != plan.Next) menu.Items.Add("지금 이곳으로 가기 (앞은 끝냄)", null, delegate { plan.JumpTo(s); rebuild_now(); });
			menu.Items.Add(new ToolStripSeparator());
			menu.Items.Add("위로", null, delegate { plan.Move(s, -1); rebuild_now(); }).Enabled = i > 0;
			menu.Items.Add("아래로", null, delegate { plan.Move(s, 1); rebuild_now(); }).Enabled = i < plan.Stops.Count - 1;
			menu.Items.Add("빼기", null, delegate { plan.Remove(s); rebuild_now(); });
			if (s.quest != "") menu.Items.Add("「" + s.quest + "」의 들를 곳 모두 빼기", null, delegate { plan.RemoveQuest(s.quest); rebuild_now(); });
			menu.Show(Cursor.Position);
		}
		// 읽은 도시 이름. 없으면 항로의 끝점에서 가까운 장소에 "?" 를 붙인다
		private string port_text(string name, Vector2 map_pos) {
			if (name != "") return name;
			GvoWorldInfo.Info info = m_db.World.FindInfo_WithoutSea(transform.ToPoint(map_pos));
			return (info != null) ? info.Name + "?" : "?";
		}
		private MethodInvoker exec(KeyFunction f) {
			return delegate { m_form.ExecFunction(f); rebuild_now(); };
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		private void fill(int x, int y, int w, int h, Color c) {
			base.device.DrawFillRect(new Vector3(base.client_pos.X + x, base.client_pos.Y + y, base.z), new Vector2(w, h), c.ToArgb());
		}
		private void text(string s, int x, int y, Color c) {
			if (s != "") base.device.DrawText(font_type.ui, s, (int)base.client_pos.X + x, (int)base.client_pos.Y + y + (m_row_h - m_text_h) / 2, c);
		}
		private void text_r(string s, int right, int y, Color c) { text(s, right - text_width(s), y, c); }

		override protected void OnDrawClient() {
			int pad = scaled(5), width = (int)base.client_size.X;
			int hot = hit(base.device.GetClientMousePosition());
			// 도시 창과 같은 모양으로 그린다(사용자 요청 2026-12-30): 탭은 칩처럼, 필터 줄, 흰 바탕에 옅은 줄이 있는 표
			if (m_top > 0) {
				int[] edges = tab_edges();
				int over_tab = hit_tab(base.device.GetClientMousePosition());
				for (int k = 0; k < TABS.Length; k++) {
					Vector3 pos = new Vector3(base.client_pos.X + edges[k], base.client_pos.Y, base.z);
					Vector2 size = new Vector2(edges[k + 1] - edges[k], m_top - 1);
					if (TAB_ORDER[k] == tab) {
						base.device.DrawFillRect(pos, size, Color.FromArgb(128, 255, 255, 255).ToArgb());
						base.device.DrawLineRect(pos, size, Color.Gray.ToArgb());
					}
					if (TAB_ORDER[k] == over_tab) base.DrawCurrentButtonBack(pos, size);
					text(tab_text(k), edges[k] + scaled(6), (m_top - m_row_h) / 2, Color.Black);
				}
			}
			fill(0, m_top, width, (int)base.client_size.Y - m_top, Color.White);
			for (int n = 0; n < m_shown; n++) {
				line l = m_lines[m_scroll + n];
				int y = m_top + m_row_h * n;
				bool is_hot = (m_scroll + n == hot) && (l.click != null);
				if (l.group >= 0) {
					fill(0, y, width, m_row_h, is_hot ? HOT : Color.FromArgb(255, 212, 212, 212));
					text(l.a, pad, y, INK);
					text_r(fit(l.note, width - text_width(l.a) - pad * 4), width - pad, y, Color.FromArgb(90, 90, 90));
					continue;
				}
				if (l.pills != null) {
					int over = (m_scroll + n != hot) ? -1 : hit_col(base.device.GetClientMousePosition());
					int[] edges = pill_edges(l);
					fill(0, y, width, m_row_h, Color.FromArgb(255, 245, 245, 245));
					for (int k = 0; k < l.pills.Count; k++) {
						pill p = l.pills[k];
						int px = edges[k] + scaled(2), pw = edges[k + 1] - edges[k] - scaled(3);
						if (!p.is_link) {
							fill(px, y + 1, pw, m_row_h - 2, p.is_on ? Color.FromArgb(255, 170, 140, 40) : Color.FromArgb(255, 190, 190, 190));
							fill(px + 1, y + 2, pw - 2, m_row_h - 4, (k == over) ? HOT : p.is_on ? Color.FromArgb(255, 255, 240, 170) : Color.White);
						}
						string s = fit(p.text, pw - scaled(4));
						text(s, px + (pw - text_width(s)) / 2, y, p.is_link ? LINK : INK);
					}
					continue;
				}
				if (is_hot) fill(0, y, width, m_row_h, HOT);
				else if (l.is_sub) fill(0, y, width, m_row_h, Color.FromArgb(255, 238, 238, 238));
				fill(0, y + m_row_h - 1, width, 1, GRID);
				if ((l.value != "") && !l.is_sub) {
					// 시세 표의 세로줄
					fill(pad + (width - pad * 2) * 36 / 100 - scaled(3), y, 1, m_row_h, GRID);
					fill(width - pad - m_note_w - scaled(3), y, 1, m_row_h, GRID);
					fill(width - pad - m_note_w - m_value_w - scaled(9), y, 1, m_row_h, GRID);
				}
				int right = width - pad;
				text_r(l.note, right, y, (l.click != null) && (l.value == "") && (l.badge == Color.Empty) && !l.is_note_dim ? LINK : DIM);
				if (l.value != "") {
					right -= m_note_w + scaled(6);
					text_r(l.value, right, y, l.value_color);
					right -= m_value_w + scaled(4);
				} else if (l.note != "") right -= text_width(l.note) + scaled(4);
				if (l.b == "") {
					text(fit(l.a, right - pad), pad, y, l.ink);
					continue;
				}
				int x = pad + (width - pad * 2) * 36 / 100;
				text(fit(l.a, x - pad - scaled(4)), pad, y, l.ink);
				if (l.badge != Color.Empty) {
					string b = fit(l.b, right - x - scaled(8));
					fill(x, y + 1, text_width(b) + scaled(8), m_row_h - 2, l.badge);
					text(b, x + scaled(4), y, Color.White);
				} else text(fit(l.b, right - x), x, y, l.ink);
			}
			if (m_lines.Count > m_shown) {
				text_r((m_scroll + 1).ToString() + "-" + (m_scroll + m_shown).ToString() + " / " + m_lines.Count.ToString() + "줄  (휠)", width - pad, m_top + m_row_h * m_shown, DIM);
			}
		}

		/*-------------------------------------------------------------------------
		 입력
		---------------------------------------------------------------------------*/
		// 시세 줄의 칸(OnDrawClient 의 배치와 같다)
		private int hit_col(Point pos) {
			int pad = scaled(5), width = (int)base.client_size.X, x = pos.X - (int)base.client_pos.X;
			int i = hit(pos);
			if ((i >= 0) && (m_lines[i].pills != null)) {
				int[] edges = pill_edges(m_lines[i]);
				for (int k = 0; k < edges.Length - 1; k++) if ((x >= edges[k]) && (x < edges[k + 1])) return k;
				return -1;
			}
			int right = width - pad - m_note_w - scaled(3);
			if (x >= right) return 3;
			if (x >= right - m_value_w - scaled(6)) return 2;
			return (x >= pad + (width - pad * 2) * 36 / 100) ? 1 : 0;
		}
		// 단추의 왼쪽 끝들. 너비는 글자에 맞추고 넘치면 고르게 줄인다
		private int[] pill_edges(line l) {
			int[] edges = new int[l.pills.Count + 1];
			for (int k = 0; k < l.pills.Count; k++) edges[k + 1] = edges[k] + text_width(l.pills[k].text) + scaled(13);
			int width = (int)base.client_size.X, total = edges[edges.Length - 1];
			if (total > width) for (int k = 1; k < edges.Length; k++) edges[k] = edges[k] * width / total;
			return edges;
		}
		private string tab_text(int k) { return TABS[TAB_ORDER[k]] + (((TAB_ORDER[k] == 2) && (m_soon > 0)) ? " " + m_soon.ToString() : ""); }
		// 탭의 왼쪽 끝들(너비는 글자에 맞춘다. 도시 창의 칩과 같다)
		private int[] tab_edges() {
			int[] edges = new int[TABS.Length + 1];
			for (int k = 0; k < TABS.Length; k++) edges[k + 1] = edges[k] + text_width(tab_text(k)) + scaled(12);
			return edges;
		}
		private int hit_tab(Point pos) {
			int x = pos.X - (int)base.client_pos.X, y = pos.Y - (int)base.client_pos.Y;
			if ((x < 0) || (x >= base.client_size.X) || (y < 0) || (y >= m_top)) return -1;
			int[] edges = tab_edges();
			for (int k = 0; k < TABS.Length; k++) if (x < edges[k + 1]) return TAB_ORDER[k];
			return -1;
		}
		private int hit(Point pos) {
			int x = pos.X - (int)base.client_pos.X, y = pos.Y - (int)base.client_pos.Y - m_top;
			if ((x < 0) || (x >= base.client_size.X) || (y < 0) || (m_row_h <= 0) || (y / m_row_h >= m_shown)) return -1;
			return m_scroll + y / m_row_h;
		}
		override protected void OnMouseClikClient(Point pos, MouseButtons button) {
			int i = hit(pos);
			if ((button & MouseButtons.Right) != 0) {
				if ((i >= 0) && (m_lines[i].right_click != null)) m_lines[i].right_click();
				return;
			}
			if ((button & MouseButtons.Left) == 0) return;
			int t = hit_tab(pos);
			if (t >= 0) {
				m_lib.setting.world_tab = t;
				m_scroll = 0;
				rebuild_now();
				return;
			}
			if ((i >= 0) && (m_lines[i].pills != null)) {
				int k = hit_col(pos);
				if (k >= 0) m_lines[i].pills[k].click();
			} else if ((i >= 0) && (m_lines[i].col_click != null)) m_lines[i].col_click(hit_col(pos));
			else if ((i >= 0) && (m_lines[i].click != null)) m_lines[i].click();
		}
		override protected void OnMouseWheelClient(Point pos, int delta) {
			m_scroll = Math.Max(0, Math.Min(m_scroll + ((delta < 0) ? 3 : -3), m_lines.Count - m_shown));
			m_lib.device.SetMustDrawFlag();
		}
		override protected string OnToolTipStringClient(Point pos) {
			int i = hit(pos);
			if ((hit_tab(pos) == 2) && (m_soon > 0)) return "진행 중이거나 하루 안에 시작하는 이벤트 " + m_soon.ToString() + "건";
			return (i >= 0) ? m_lines[i].tip : null;
		}
	}
}
