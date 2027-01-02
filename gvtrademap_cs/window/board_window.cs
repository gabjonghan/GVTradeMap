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
		private enum group { state, sell, buy, sea, rank_old, ship, route, days, voyage, rank, events, nanban_state, nanban_bring, nanban_gain, clock, rail, atlantis, boom, nanban_stock, wreck, bonus, quest, advice, taken, treasure, relic }		// 저장하므로 끝에만 더한다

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
			m_top = m_text_h + scaled(5);		// 도시 창의 칩 줄과 같은 높이
			int soon = m_db.Events.CountSoon(m_lib.setting.ViewServer);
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
		static private readonly string[] SAIL_TABS = new string[] { "계획", "퀘스트", "지도", "렐릭·레거시" };		// 번호로 저장하므로 끝에만 더한다
		static private readonly int[] SAIL_ORDER = new int[] { 0, 1, 2, 3 };
		private int m_taken_count, m_map_count;		// 퀘스트·지도 탭에 붙이는 수
		private bool is_world { get { return m_view == item_window.VIEW_WORLD; } }
		private string[] tabs { get { return is_world ? TABS : SAIL_TABS; } }
		private int[] tab_order { get { return is_world ? TAB_ORDER : SAIL_ORDER; } }
		private int tab { get { return Math.Min(tabs.Length - 1, is_world ? m_lib.setting.world_tab : m_lib.setting.sail_tab); } }
		private void choose_tab(int t) {
			if (is_world) m_lib.setting.world_tab = t;
			else m_lib.setting.sail_tab = t;
			m_scroll = 0;
			rebuild_now();
		}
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
		private void add_bring(nanban_trade.region region, string name, GvoWorldInfo.Info to, string why, string place = "", string gain = "", string city = "") {
			good g;
			m_goods.TryGetValue(name, out g);
			int value = m_db.Nanban.GetValue(name), price = price_of(g), ratio;
			region.ratios.TryGetValue(name, out ratio);
			string type = (g != null) ? g.type : type_of(name);
			string shops = shops_text(g, to, 1);
			line l = add(name, (gain != "") ? "→ " + gain : (shops != "") ? shops : "생산", (ratio > 0) ? "100:" + ratio.ToString() : "-", (gain != "") ? ((place != "") ? place : "생산") : type, delegate { m_form.ShowLinked(name); });
			l.value_color = (ratio > 0) ? NOW : DIM;
			// 어디서 사서(재료를 사서 만들어) 갈지(사용자 요청 2026-12-31)
			string to_city = (city != "") ? city : (to != null) ? to.Name : "";
			l.right_click = delegate {
				ContextMenuStrip menu = new ContextMenuStrip();
				filter_item(menu.Items, "어디서 사서 갈까… (사거나 만들어서)", false, delegate { m_form.ShowNanbanRoute(to_city, name); });
				filter_item(menu.Items, "백과사전에서 보기", false, delegate { m_form.ShowLinked(name); });
				menu.Show(Cursor.Position);
			};
			string full = "", stock = "";
			foreach (nanban_trade.city c in region.cities) {
				nanban_trade.stock k = m_db.Nanban.GetStock(c.name, type);
				if (k != null) stock += ((stock != "") ? ", " : "") + c.name + " " + k.Percent.ToString() + "%(" + ago(k.time) + ")";
			}
			foreach (nanban_trade.city c in region.cities) if (Array.IndexOf(c.full, type) >= 0) full += ((full != "") ? ", " : "") + c.name;
			l.tip = name + "  (" + type + ")" + ((why != "") ? "\n" + why : "") + "\n사는 곳: " + ((g != null) ? shops_text(g, to, 6) : "파는 곳이 없음(생산하거나 바꿔 온다)")
				+ ((full != "") ? "\n재고가 높아 피할 도시: " + full : "") + ((stock != "") ? "\n읽은 재고: " + stock : "") + ((ratio > 0) ? "\n교환비 100:" + ratio.ToString() + " (" + region.name + ". 옛 판의 표라 크고 작음만 봅니다)" : "")
				+ ((value > 0) ? "\n교환할 때의 가치 " + value.ToString("#,0") : "") + ((price > 0) ? "\n기본 가격 " + price.ToString("#,0") + "" : "") + "\n\n누르면 백과사전에서 봅니다\n우클릭: 어디서 사서(재료를 사서 만들어) 갈지 골라 항해 계획으로";
		}
		static private string stock_text(nanban_trade.stock k) {
			string s = k.city + " " + k.type + "  재고 " + k.Level + " (그래프 높이의 " + k.Percent.ToString() + "%)\n그래프: " + String.Join(" ", k.points);
			if (k.history.Count > 0) {
				s += "\n\n앞서 본 값";
				foreach (KeyValuePair<DateTime, int> h in k.history) s += "\n" + h.Key.ToString("M/d HH:mm") + "  " + h.Value.ToString() + "%";
				s += "\n" + k.time.ToString("M/d HH:mm") + "  " + k.Percent.ToString() + "%  ← 지금";
			}
			return s + "\n\n가져갈 것은 재고가 낮을수록, 바꿔 올 것은 높을수록 잘 바꿔 줍니다";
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
			if (!region.HasTrade) {
				add_dim("동방 무역 상인에게서 바꾸는 특선 교역품입니다");
				add_dim("서안에는 운대산의 마부를 통해 갑니다");
				end_group(group.nanban_state, region.name, "", 9);
			}
			else foreach (nanban_trade.city c in region.cities) {
				DateTime time;
				nanban_trade.state s = data.GetState(c.name, out time);
				string name = c.name;
				l = add(name, (s != null) ? s.name : (time != DateTime.MinValue) ? "보통" : "고르기…", "", (time != DateTime.MinValue) ? ago(time) : (c.trust > 0) ? "공헌도 " + c.trust.ToString("#,0") : "", delegate { show_state_menu(name); });
				l.is_note_dim = true;
				l.tip = name + ((c.trust > 0) ? "  (공헌도 " + c.trust.ToString("#,0") + "부터)" : "  (공헌도 없이 시작)") + ((c.full.Length > 0) ? "\n평소에 재고가 높은 분류(가져가지 말 것): " + String.Join(", ", c.full) : "") + ((s != null) ? "\n" + s.Text : "") + "\n\n누르면 지금 상태를 고릅니다";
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
			if (region.HasTrade) {
			end_group(group.nanban_state, "도시 상태", (m_lib.setting.read_state && m_lib.setting.read_game_screen) ? "자동 인식" : "누르면 고름", 9);

			// 재고: 낮은 분류부터(가져가면 잘 바꿔 준다). 무역 상인 창에서 분류를 누르면 채워진다(사용자 요청 2026-12-31)
			List<nanban_trade.stock> stocks = new List<nanban_trade.stock>();
			foreach (nanban_trade.city c in region.cities) stocks.AddRange(data.GetStocks(c.name));
			stocks.Sort(delegate(nanban_trade.stock x, nanban_trade.stock y) { return (x.Percent != y.Percent) ? x.Percent.CompareTo(y.Percent) : String.Compare(x.city + x.type, y.city + y.type); });
			foreach (nanban_trade.stock k in stocks) {
				bool is_old = (DateTime.Now - k.time).TotalHours >= 3;
				l = add(k.type, k.city, k.Percent.ToString() + "%" + ((k.Slope > 0) ? "↑" : (k.Slope < 0) ? "↓" : ""), (k.Change != 0) ? ((k.Change < 0) ? "▼" : "▲") + Math.Abs(k.Change).ToString() + " " + ago(k.time) : ago(k.time), null);
				l.is_note_dim = true;
				if (is_old) l.ink = DIM;
				l.value_color = is_old ? DIM : (k.Percent < 40) ? NOW : INK;
				l.tip = stock_text(k);
			}
			if (stocks.Count == 0) add_dim("무역 상인 창에서 교역품 분류를 누르면 적힙니다");
			end_group(group.nanban_stock, "재고", "낮은 순", 8);

			// 가져갈 교역품: 상태가 쳐주는 분류마다 셋, 그 뒤에 늘 무난한 것
			GvoWorldInfo.Info to = m_db.World.FindInfo(region.cities[0].name);
			List<string> types = new List<string>(boosts.Keys);
			types.Sort(delegate(string x, string y) { return (boosts[x].Count != boosts[y].Count) ? boosts[y].Count.CompareTo(boosts[x].Count) : String.Compare(x, y); });
			Predicate<string> own = delegate(string n) { return region.gains.Exists(delegate(nanban_trade.gain g) { return g.name == n; }); };
			// 고른 상태마다 글에서 권하는 것이 먼저(사용자가 준 조이 글, 2026-12-31)
			int picks = 0;
			foreach (nanban_trade.city c in region.cities) {
				DateTime time;
				nanban_trade.state s = data.GetState(c.name, out time);
				if (time == DateTime.MinValue) continue;
				string state_name = (s != null) ? s.name : "보통";
				List<nanban_trade.pick> list = c.picks.FindAll(delegate(nanban_trade.pick p) { return p.state == state_name; });
				if (list.Count == 0) continue;
				add_sub(c.name + " · " + state_name, "권하는 것", "가져갈 것 → 바꿔 올 것, 교환비, 사는 곳입니다.\n가져갈 것의 재고는 바닥이고 받을 것의 재고는 높아야 잘 바꿔 줍니다. 무역 상인에게서 재고를 먼저 보십시오\n\n조이 팁 \"동남아 남만무역의 원리\"(재미)");
				foreach (nanban_trade.pick p in list) add_bring(region, p.name, to, c.name + " " + state_name + ": " + p.gain + " 로 바꿔 " + p.to + "에 팝니다", p.place, p.gain, c.name);
				picks += list.Count + 1;
			}
			foreach (string type in types) {
				string reason = String.Join(", ", boosts[type].ToArray());
				add_sub(type, reason, type + "\n" + reason + "라서 쳐줍니다");
				// 교환비가 좋은 것, 이 지역에 추천된 것, 가치를 아는 것, 기본 가격이 비싼 것 순
				List<good> list = new List<good>();
				foreach (good g in m_goods.Values) if ((g.type == type) && !own(g.name)) list.Add(g);
				list.Sort(delegate(good x, good y) {
					int a, b;
					region.ratios.TryGetValue(x.name, out a);
					region.ratios.TryGetValue(y.name, out b);
					if (a != b) return b.CompareTo(a);
					a = bring_rank(region, x.name);
					b = bring_rank(region, y.name);
					if (a != b) return a.CompareTo(b);
					if (x.value != y.value) return y.value.CompareTo(x.value);
					return (price_of(x) != price_of(y)) ? price_of(y).CompareTo(price_of(x)) : String.Compare(x.name, y.name);
				});
				for (int i = 0; (i < list.Count) && (i < m_lib.setting.world_top); i++) add_bring(region, list[i].name, to, reason);
			}
			if (all_good != "") add_sub("모든 분류를 쳐줌", all_good + " 호경기", "호경기에는 분류를 가리지 않고 쳐줍니다");
			// 관심 품목 창에서 이 지역에 가져갈 것으로 고른 것(사용자 요청 2027-01-01)
			int mine = 0;
			if (watch_prices.Instance != null) {
				List<string> chosen = watch_prices.Instance.GetItems((int)to.CulturalSphere);
				if (chosen.Count > 0) add_sub("내가 고른 것", "관심 품목", "관심 품목 창에서 이 지역에 가져갈 것으로 고른 교역품입니다");
				foreach (string n in chosen) add_bring(region, n, to, "관심 품목");
				if (chosen.Count > 0) mine = chosen.Count + 1;
			}
			if (!is_known) add_dim("도시 상태를 고르면 쳐주는 것이 앞에 나옵니다");
			add_sub("늘 무난한 것", "가까운 곳에서", "도시 상태와 상관없이 많이 가져가는 교역품입니다");
			List<string> plain = new List<string>(region.brings);
			foreach (string n in data.Near) if (!plain.Contains(n)) plain.Add(n);
			plain.Sort(delegate(string x, string y) {
				int a, b;
				region.ratios.TryGetValue(x, out a);
				region.ratios.TryGetValue(y, out b);
				return (a != b) ? b.CompareTo(a) : bring_rank(region, x).CompareTo(bring_rank(region, y));
			});
			foreach (string n in plain) add_bring(region, n, to, region.brings.Contains(n) ? region.name + "에서 잘 바꿔 준다고 알려진 것" : "가까운 곳에서 살 수 있는 것");
			int at = m_lines.Count;
			end_group(group.nanban_bring, region.name + "에 가져갈 것", "100개를 줄 때 받는 수", picks + mine + types.Count * (m_lib.setting.world_top + 1) + 8, false, link("어디서 사서 갈까… (항해 계획 만들기)", delegate { m_form.ShowNanbanRoute(region.cities[0].name, ""); }));
			m_lines[at].tip = "교환비는 옛 판의 표를 복구한 조이 글(이실리스, 2026-09-07)의 값입니다. 지금 게임과 다를 수 있어 크고 작음만 봅니다. 재고, 상태, 거래 랭크에 따라 달라집니다\n\n" + m_lines[at].tip;

			}

			// 바꿔 올 교역품
			foreach (nanban_trade.gain g in region.gains) {
				string name = g.name;
				nanban_trade.sell best = g.sells[0];
				l = add(name + ((g.city != "") ? " *" : ""), best.culture, (best.price > 0) ? best.price.ToString("#,0") : "-", type_of(name), delegate { m_form.ShowLinked(name); });
				l.tip = name + "  (" + type_of(name) + ")";
				if (g.city != "") l.tip += "\n* " + g.city + "에서만, 공헌도 " + g.trust.ToString("#,0") + "부터\n우대하지 않는 문화권에서는 후추 값쯤으로 떨어집니다(조이 팁, 2022-05)";
				if ((type_of(name) == "주류") || (name == "멧돼지")) l.tip += "\n이슬람권에서는 거의 값을 쳐주지 않습니다(조이 팁, 2022-05)";
				for (int i = 0; (i < g.sells.Count) && (i < 12); i++) l.tip += "\n" + g.sells[i].culture + ((g.sells[i].price > 0) ? "  " + g.sells[i].price.ToString("#,0") : "  비싸게 산다(값은 모름)") + (g.sells[i].is_good ? "  우대" : "");
				if (g.sells.Count > 12) l.tip += "\n그 밖의 " + (g.sells.Count - 12).ToString() + "곳은 " + g.sells[12].price.ToString("#,0") + " 이하";
				l.tip += "\n\n누르면 백과사전에서 봅니다";
			}
			int first = m_lines.Count;
			end_group(group.nanban_gain, region.name + "에서 바꿔 올 것", "매각가 높은 순", region.HasTrade ? 10 : 20);
			m_lines[first].tip = "가장 비싸게 사는 문화권과 시세 100% 때의 매각가입니다(인벤 글, 2026-02-05). 줄에 마우스를 올리면 다른 문화권의 값도 나옵니다. * 는 한 도시에서만 바꾸는 것\n\n" + m_lines[first].tip;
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
		// 인벤 글에서 얻는 이벤트(사용자 요청 2026-12-31): 철도, 아틀란티스, 전대미문의 호경기
		private MethodInvoker open_url(string url) {
			return delegate { try { System.Diagnostics.Process.Start(url); } catch { } };
		}
		// 긴 캐릭터 이름은 네 글자까지만. 온전한 이름은 툴팁에 쓴다
		static private string short_name(string s) { return (s.Length > 5) ? s.Substring(0, 4) + "…" : s; }
		static private string day_text(DateTime d) {
			double n = (d.Date - DateTime.Now.Date).TotalDays;
			return (n == 0) ? "오늘" : (n == 1) ? "내일" : d.ToString("M'/'d(ddd)", System.Globalization.CultureInfo.GetCultureInfo("ko-KR"));
		}
		private void build_inven_events() {
			inven_events ev = m_db.InvenEvents;
			string server = GvoWorldInfo.GetServerString(m_lib.setting.ViewServer);
			DateTime now = DateTime.Now, today = now.Date;
			line l;
			// 아틀란티스
			inven_events.atlantis at = ev.GetAtlantis(server, now);
			if (at != null) {
				string sea = m_db.World.FindSea(at.sea);
				l = add((sea != "") ? sea : at.sea, "", "", day_text(at.to) + "까지", go(sea));
				l.is_note_dim = true;
				l.tip = at.sea + ((at.note != "") ? "\n" + at.note : "") + "\n" + at.from.ToString("M'/'d") + " ~ " + at.to.ToString("M'/'d") + "\n\n누르면 지도에서 그 해역으로 갑니다. 정확한 자리는 글의 그림에 있습니다";
			} else add_dim("이번 주의 글을 아직 받지 못했습니다");
			end_group(group.atlantis, "아틀란티스", server, int.MaxValue, false, (at != null) ? link("자리 그림 보기 (인벤 글)…", open_url(inven_events.PostUrl(at.id))) : null);

			// 철도: 같은 것이 이어지는 날은 한 줄로
			bool has = ev.GetRailStep(server, today) >= 0;
			inven_events.rail_day first = has ? ev.GetRail(server, today) : null;
			for (int i = 0; has && (i < 24); ) {
				inven_events.rail_day d = ev.GetRail(server, today.AddDays(i));
				int n = 1;
				while ((n < 4) && (i + n < 24) && (ev.GetRail(server, today.AddDays(i + n)).name == d.name)) n++;
				DateTime last = today.AddDays(i + n - 1);
				l = add(day_text(today.AddDays(i)) + ((n > 1) ? "~" + ((last.Month != today.AddDays(i).Month) ? last.ToString("M'/'d") : last.Day.ToString()) : ""), d.name, "", d.is_invest ? "" : "투자 X", null);
				l.is_note_dim = true;
				if (d.is_big) l.badge = (i == 0) ? Color.FromArgb(255, 30, 130, 70) : Color.Empty;
				if (d.name == "일정 없음") l.ink = DIM;
				else if (d.is_big) l.ink = NOW;
				l.tip = d.name + "\n" + (d.is_invest ? "투자할 수 있는 날" : "투자할 수 없는 날") + ((d.tip != "") ? "\n" + d.tip : "")
					+ (d.is_guess ? "\n\n아직 표가 없는 날이라 24일 차례로 셈한 것입니다" : "") + "\n대해전 공시나 긴급 증자로 바뀔 수 있습니다";
				i += n;
			}
			if (!has) add_dim(server + "의 차례는 글에 없습니다. 오늘 것을 고르면 나옵니다");
			int post = ev.GetRailPost(today);
			end_group(group.rail, "철도", (first == null) ? "" : first.is_invest ? "오늘 투자 O" : "오늘 투자 X", 5, false,
				link("오늘 맞추기…", show_rail_menu), ((post != 0) && (server != "에이레네")) ? link("이달의 표 보기 (인벤 글)…", open_url(inven_events.PostUrl(post))) : null);

			// 호경기는 열리는 동안에만
			List<inven_events.boom> booms = ev.GetBooms(now, out post);
			if (booms.Count > 0) {
				foreach (inven_events.boom b in booms) {
					l = add(day_text(b.date), b.culture + " · " + b.type, "", "", null);
					if (b.date == today) l.ink = NOW;
					l.tip = "전대미문의 호경기\n" + b.culture + "에서 " + b.type + "을(를) 비싸게 삽니다";
				}
				end_group(group.boom, "전대미문의 호경기", day_text(booms[booms.Count - 1].date) + "까지", 7, false, link("추천 품목 보기 (인벤 글)…", open_url(inven_events.PostUrl(post))));
			}
		}
		private void show_rail_menu() {
			inven_events ev = m_db.InvenEvents;
			string server = GvoWorldInfo.GetServerString(m_lib.setting.ViewServer);
			int now = ev.GetRailStep(server, DateTime.Now), same = 0;
			ContextMenuStrip menu = new ContextMenuStrip();
			menu.Items.Add(new ToolStripMenuItem(server + ": 오늘의 철도 이벤트를 고르세요") { Enabled = false });
			menu.Items.Add(new ToolStripSeparator());
			for (int i = 0; i < ev.RailCycle.Count; i++) {
				int step = i;
				string name = ev.RailCycle[i].name;
				bool is_run = ((i > 0) && (ev.RailCycle[i - 1].name == name)) || ((i + 1 < ev.RailCycle.Count) && (ev.RailCycle[i + 1].name == name));
				same = ((i > 0) && (ev.RailCycle[i - 1].name == name)) ? same + 1 : 0;
				if (is_run) name += " " + (same + 1).ToString() + "일째";
				else if (name == "일정 없음") name += "  (" + ev.RailCycle[i - 1].name + " 다음 날)";
				filter_item(menu.Items, name, i == now, delegate { ev.SetRailToday(server, step); });
			}
			if (ev.IsRailUser(server)) {
				menu.Items.Add(new ToolStripSeparator());
				filter_item(menu.Items, "맞춘 것 지우기 (글의 차례로)", false, delegate { ev.SetRailToday(server, -1); });
			}
			menu.Show(Cursor.Position);
		}
		// 배수 이벤트의 지난 기록. 다음 차례부터(사용자 요청 2026-12-31). 올해도 열리는지는 공지를 봐야 한다
		private void build_bonus() {
			DateTime now = DateTime.Now;
			List<inven_events.bonus> list = new List<inven_events.bonus>();
			foreach (inven_events.bonus b in m_db.InvenEvents.Bonuses) if (!b.is_once) list.Add(b);
			if (list.Count == 0) return;
			list.Sort(delegate(inven_events.bonus x, inven_events.bonus y) { return x.NextFrom(now).CompareTo(y.NextFrom(now)); });
			foreach (inven_events.bonus b in list) {
				line l = add(b.name + " " + b.rate.ToString() + "배", b.from.ToString("M'/'d") + "~" + b.until.ToString("M'/'d"), "", b.is_moving ? "날짜 바뀜" : "", null);
				l.is_note_dim = true;
				DateTime next = b.NextFrom(now);
				if ((next - now).TotalDays < 7) l.ink = NOW;
				l.tip = "경험치·스킬 숙련도·명성 " + b.rate.ToString() + "배\n지난번: " + b.from.ToString("yyyy'-'MM'-'dd") + " ~ " + b.until.ToString("yyyy'-'MM'-'dd")
					+ (b.is_moving ? "\n음력 명절이라 올해는 날짜가 다릅니다" : "") + "\n\n지난 기록입니다. 이번에도 열리는지, 며칠인지는 공지를 확인하세요\n(인벤 자유게시판 262025, 2026-12-27)";
			}
			end_group(group.bonus, "배수 이벤트", "지난 1년의 기록", 5);
		}
		private void build_events() {
			build_inven_events();
			build_bonus();
			DateTime now = DateTime.Now, from;
			foreach (game_events.entry item in m_db.Events.GetSorted(m_lib.setting.ViewServer)) {
				game_events.entry e = item;
				MethodInvoker edit = delegate { if (event_edit_form.Edit(m_form, m_db.Events, e, e.server)) rebuild_now(); };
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
				l.tip = e.kind + ((e.name != "") ? "  " + e.name : "") + "\n" + e.RepeatText + "  (" + game_events.SpanText(TimeSpan.FromMinutes(e.minutes)) + " 동안)\n" + ((e.server == GvoWorldInfo.Server.Unknown) ? "모든 서버" : GvoWorldInfo.GetServerString(e.server))
					+ ((e.memo != "") ? "\n" + e.memo : "") + "\n\n누르면 고치거나 지웁니다";
			}
			int count = m_rows.Count;
			if (count == 0) add_dim("적어 둔 일정이 없습니다");
			end_group(group.events, "적어 둔 일정", (count > 0) ? "가까운 것부터" : "", int.MaxValue, false,
				link("이벤트 적기…", delegate { if (event_edit_form.Edit(m_form, m_db.Events, null, m_lib.setting.ViewServer)) rebuild_now(); }));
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
		 게임의 "서버 정보" 창을 열면 시대와 다음에 바뀌는 때를 읽어 적는다(gvo_world_reader). 역사적 사건은 참고 표(76_historical_event), 품목은 판매 줄의 era 다
		---------------------------------------------------------------------------*/
		private class era_good { public string name, city, era; }
		private List<era_good> m_era_goods;
		private bool get_era(out int century, out int period, out DateTime time, out DateTime next) {
			century = period = 0;
			time = next = DateTime.MinValue;
			string server = GvoWorldInfo.GetServerString(m_lib.setting.ViewServer) + "=";
			foreach (string s in m_lib.setting.world_era.Split(';')) {
				if (!s.StartsWith(server)) continue;
				string[] p = s.Substring(server.Length).Split('-', '@');
				long ticks;
				if ((p.Length >= 3) && Int32.TryParse(p[0], out century) && Int32.TryParse(p[1], out period) && Int64.TryParse(p[2], out ticks) && (ticks > 0) && (ticks < DateTime.MaxValue.Ticks)) {
					time = new DateTime(ticks);
					if ((p.Length > 3) && Int64.TryParse(p[3], out ticks) && (ticks > 0) && (ticks < DateTime.MaxValue.Ticks)) next = new DateTime(ticks);
					return true;
				}
			}
			return false;
		}
		private void set_era(int century, int period) { SetEra(m_lib.setting.ViewServer, century, period, DateTime.MinValue); }
		// 달라졌으면 true. next 는 다음에 바뀌는 때(모르면 MinValue)
		public bool SetEra(GvoWorldInfo.Server sv, int century, int period, DateTime next) {
			string server = GvoWorldInfo.GetServerString(sv) + "=";
			List<string> list = new List<string>();
			foreach (string s in m_lib.setting.world_era.Split(';')) if ((s != "") && !s.StartsWith(server)) list.Add(s);
			string old = m_lib.setting.world_era, head = server + century.ToString() + "-" + period.ToString() + "@", tail = (next != DateTime.MinValue) ? "@" + next.Ticks.ToString() : "";
			bool is_same = (century > 0) && Array.Exists(old.Split(';'), delegate(string s) { return s.StartsWith(head) && ((tail == "") || s.EndsWith(tail)); });
			if (century > 0) list.Add(head + DateTime.Now.Ticks.ToString() + tail);
			m_lib.setting.world_era = String.Join(";", list.ToArray());
			rebuild_now();
			return !is_same;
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
			DateTime time, next;
			bool is_known = get_era(out century, out period, out time, out next);
			bool is_past = (next != DateTime.MinValue) && (next < DateTime.Now);
			string era = century.ToString() + "세기 " + period.ToString() + "기";
			line l = add("", "", "", "", null);
			l.pills = new List<pill>();
			l.pills.Add(new pill(is_known ? era + " ▾" : "지금 시대 고르기 ▾", is_known, show_era_menu));
			if (is_past) add_dim(next.ToString("M/d HH:mm") + " 에 시대가 바뀌었습니다. 게임의 \"서버 정보\"를 열면 새로 읽습니다");
			else if (next != DateTime.MinValue) add_dim("다음 시대: " + next.ToString("M/d HH:mm"));
			if (!is_known) add_dim("고르거나 게임의 \"서버 정보\"를 열면 역사적 사건과 시대 물품이 나옵니다");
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
			end_group(group.clock, "월드 클락", is_known ? ago(time) + " 적음" : "아직 모름", 14, false, is_known ? link("이 시대의 호칭을 주는 퀘스트 보기…", delegate { m_form.ShowEraQuests(century.ToString() + "세기-" + period.ToString()); }) : null, link("호칭별 시대 물품 보기…", delegate { m_form.ShowInfoCategory("호칭별 시대 물품"); }));
		}
		private void show_era_menu() {
			int century, period;
			DateTime time, next;
			get_era(out century, out period, out time, out next);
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
				l = add(s.name, s.type_str + (s.IsOld ? " · 확인 필요" : ""), "", is_known ? ago(s.changed) + ((s.source != "") ? " " + s.source : "") : "", delegate { m_form.ExecFunction(KeyFunction.setting_window_button_09); });
				l.is_note_dim = true;
				if (s.IsOld) l.ink = DIM;
				l.badge = (s.type == sea_area.sea_area_once.sea_type.safty) ? Color.FromArgb(255, 40, 120, 190) : (s.type == sea_area.sea_area_once.sea_type.lawless) ? Color.FromArgb(255, 190, 50, 40) : Color.FromArgb(255, 130, 130, 130);
				l.tip = s.name + "  " + s.type_str + (is_known ? "\n" + s.changed.ToString("M월 d일 HH:mm") + "에 바뀜" + source_text(s.source) : "\n언제 바뀌었는지 모릅니다") + (s.IsOld ? "\n하루 넘게 확인하지 못해 그새 바뀌었을 수 있습니다. 지도에도 흐리게 보입니다" : "") + "\n\n누르면 해역 변동을 직접 고칩니다";
			}
			if (m_rows.Count == 0) add_dim("모두 위험해역입니다");
			end_group(group.sea, "해역 변동", m_lib.setting.read_sea && m_lib.setting.read_game_screen ? "자동 인식" : "직접 적은 것", int.MaxValue, false, link("해역 변동 직접 고치기…", delegate { m_form.ExecFunction(KeyFunction.setting_window_button_09); }));

			build_clock();

			// 국가 순위와 중심도시(공식 홈페이지)
			string server = GvoWorldInfo.GetServerString(m_lib.setting.ViewServer);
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
			m_taken_count = m_map_count = 0;
			foreach (ship_state x in m_form.Ships) {
				if (!m_form.IsTwoShips && (x != m_form.SelectedShip)) continue;
				m_taken_count += m_db.QuestLog.GetActive(x.Profile.id).Count;
				m_map_count += m_db.MapLog.GetActive(x.Profile.id).Count;
			}
			// 탭(사용자 요청 2027-01-02: 계획, 퀘스트, 지도, 렐릭·레거시)
			if (s.sail_tab == 1) { build_taken(); build_advice(); build_quest(); return; }
			if (s.sail_tab == 2) { build_treasures(); build_wrecks(); return; }
			if (s.sail_tab == 3) { build_relics(); return; }
			build_plan();
			if (m_form.IsTwoShips) {
				// 두 캐릭터의 자리
				foreach (ship_state x in m_form.Ships) {
					ship_state ship = x;
					Point at;
					bool is_known = m_form.GetShipPos(ship, out at);
					string place = (ship.Where != "") ? ship.Where : m_form.GetPlaceShip(ship).Where;
					l = add(ship.FullLabel, (place != "") ? place : is_known ? "" : "아직 읽지 못함", (ship.sea != "") ? at.X.ToString() + "," + at.Y.ToString() : "", (ship.client == null) ? "게임 꺼짐" : is_known ? "지도로" : "", null);
					if (is_known) l.click = delegate { m_form.CenterMap(at); };
					l.tip = ((ship.slot == 0) ? "주 캐릭터" : "부 캐릭터") + "\n게임을 켠 순서대로 1P, 2P 입니다. 항해 계획의 \"1P·2P 바꾸기\"로 바꿉니다";
				}
			} else {
				bool has_pos = m_myship_info.is_analized_pos;
				l = add("위치", has_pos ? m_myship_info.pos.X.ToString() + ", " + m_myship_info.pos.Y.ToString() : "아직 읽지 못함", "", has_pos ? "지도로 가기" : "", null);
				if (has_pos) l.click = delegate {
					s.centering_gpos = m_myship_info.pos;
					s.req_centering_gpos.Request();
				};
				if (m_info_windows.WhereText != "") add("있는 곳", m_info_windows.WhereText, "", "", null);
			}
			l = add("배 따라가기", s.center_myship ? "켜짐" : "꺼짐", "", s.center_myship ? "끄기" : "켜기", exec(KeyFunction.setting_window_button_07));
			l.tip = "내 배를 지도 가운데에 둡니다";
			l = add("항로 기록", s.save_searoutes ? "켜짐" : "꺼짐", "", s.save_searoutes ? "끄기" : "켜기", exec(KeyFunction.setting_window_button_00));
			end_group(group.ship, "내 배", "", 9);

			foreach (ship_state x in m_form.Ships) {
				if (!m_form.IsTwoShips && (x != m_form.RecordedShip)) continue;
				string who = m_form.IsTwoShips ? x.Label + " " : "";
				if (m_lib.setting.show_interest) add(who + "이자일수", m_db.Chars[x.slot].Interest.GetDays().ToString() + "일", "", "", null);
				add(who + m_db.Chars[x.slot].Build.GetBarLabel(), m_db.Chars[x.slot].Build.GetBarString(), "", "", null);
			}
			MethodInvoker timers = delegate { timer_form.Show(m_form, m_db); };
			foreach (user_timers.timer t in m_db.Timers.Sorted) add(m_db.Timers.Who(t) + ((t.name != "") ? t.name : t.kind), t.RemainShort, "", "", timers).tip = t.kind + "  " + t.name + "\n" + t.EndString;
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
				string who = v.Who + ((v.With != "") ? "·" + v.With : "");		// 함께 간 캐릭터(함대)
				if (who != "") l.a = short_name(v.Who) + ((v.With != "") ? "·" + short_name(v.With) : "") + "  " + name;
				l.tip = ((who != "") ? who + "\n" : "") + name + "  " + v.DateTimeString + "\n평균 속도는 항로 길이 / 항해 일수입니다. \"?\" 가 붙은 이름은 읽지 못해 가까운 장소로 어림한 것입니다\n\n누르면 항로가 끝난 자리로 지도를 옮깁니다";
			}
			if (list.Count == 0) add_dim("기록한 항해가 없습니다");
			end_group(group.voyage, "지난 항해", "", 6, false, link("항로도 목록 열기…", exec(KeyFunction.setting_window_button_11)));
		}
		private void build_wrecks() {
			line l;
			// 침몰선: 게임의 조각지도에서 찾은 자리. 지도에서 감춰도 목록에는 남는다
			wreck_map wrecks = m_form.WreckMap;
			if ((wrecks != null) && (wrecks.List.Count > 0)) {
				foreach (wreck_map.entry item in wrecks.List) {
					wreck_map.entry w = item;
					l = add(m_db.GameInfo.GetSeaRegionName(w.Center) ?? "바다", w.Center.X.ToString() + "," + w.Center.Y.ToString() + " 부근", "★" + w.stars.ToString(), ago(w.time), delegate { m_form.ShowWreck(w); rebuild_now(); });
					l.is_note_dim = true;
					if (!w.is_shown) l.ink = l.value_color = DIM;
					l.right_click = delegate {
						ContextMenuStrip menu = new ContextMenuStrip();
						filter_item(menu.Items, w.is_shown ? "지도에서 감추기 (목록에는 남습니다)" : "지도에 보이기", false, delegate { wrecks.Show(w, !w.is_shown); });
						filter_item(menu.Items, "목록에서 지우기", false, delegate { wrecks.Remove(w); });
						menu.Show(Cursor.Position);
					};
					l.tip = "조각지도가 나타내는 범위의 가운데입니다. 지도에 자홍 네모로 그립니다" + (w.is_shown ? "" : " (지금은 감춤)") + "\n배가 그 안의 어디인지는 조각지도에 나오지 않습니다\n\n누르면 지도를 그곳으로 옮깁니다\n우클릭: 지도에서 감추기, 목록에서 지우기";
				}
				bool is_any = wrecks.IsAnyShown;
				end_group(group.wreck, "침몰선", "조각지도에서 인식", 5, false, link(is_any ? "지도에서 감추기" : "지도에 보이기", delegate { wrecks.ShowAll(!is_any); rebuild_now(); }));
			}
		}
		/*-------------------------------------------------------------------------
		 렐릭·레거시: 테마를 눌러 펼치면 찾을 것과 피스를 주는 퀘스트, 레거시 피스가 나온다(사용자 요청 2027-01-02)
		---------------------------------------------------------------------------*/
		private string m_relic_open = "";		// 펼친 테마
		public void SmokeOpenRelic(string theme) { m_relic_open = theme; }		// 화면 확인용
		private void build_relics() {
			GlobalSettings st = m_lib.setting;
			bool is_legacy = st.relic_kind == 1;
			line l = add("", "", "", "", null);
			l.pills = new List<pill>();
			l.pills.Add(new pill("렐릭", !is_legacy, delegate { st.relic_kind = 0; rebuild_now(); }));
			l.pills.Add(new pill("레거시", is_legacy, delegate { st.relic_kind = 1; rebuild_now(); }));
			l.pills.Add(new pill("찾은 것 빼기", st.relic_new, delegate { st.relic_new = !st.relic_new; rebuild_now(); }));
			l.tip = "테마를 누르면 펼칩니다. 찾은 것과 모은 피스는 우클릭해 적습니다(게임 화면에서 읽지 않습니다). 백과사전의 체크 상자와 같은 기록입니다";
			ship_state ship = m_form.SelectedShip;
			List<ship_state> who = new List<ship_state>();
			foreach (ship_state x in m_form.Ships) if (m_form.IsTwoShips ? (x.client != null) : (x == ship)) who.Add(x);
			int count = 0, found = 0;
			foreach (relic_book.theme x in m_form.GetRelicThemes()) {
				if (x.is_legacy != is_legacy) continue;
				relic_book.theme t = x;
				// "찾은 것 빼기"는 켜져 있는 캐릭터가 모두 찾은 것만 뺀다
				List<relic_book.item> items = t.items.FindAll(delegate(relic_book.item i) { return !st.relic_new || who.Exists(delegate(ship_state s) { return !m_form.IsRelicFound(s, i); }); });
				count += t.items.Count;
				found += t.items.FindAll(delegate(relic_book.item i) { return m_form.IsRelicFound(ship, i); }).Count;
				if (items.Count == 0) continue;
				bool is_open = m_relic_open == t.name;
				string note = "";
				foreach (ship_state s in who) note += ((note != "") ? "  " : "") + (m_form.IsTwoShips ? s.Label + " " : "") + t.items.FindAll(delegate(relic_book.item i) { return m_form.IsRelicFound(s, i); }).Count.ToString() + "/" + t.items.Count.ToString();
				l = add((is_open ? "▾ " : "▸ ") + t.name, "", "", note, delegate { m_relic_open = is_open ? "" : t.name; rebuild_now(); });
				l.is_sub = l.is_note_dim = true;
				l.tip = t.name + "\n찾은 수 / 모두" + ((t.items[0].p.g.note != "") ? "\n\n" + t.items[0].p.g.note : "");
				if (!is_open) continue;
				foreach (relic_book.item i in items) {
					add_relic(ship, who, i);
					foreach (string q in i.quests) add_relic_quest(ship, q);
				}
				if (t.pieces.Count == 0) continue;
				string have = "";
				foreach (ship_state s in who) have += ((have != "") ? "  " : "") + (m_form.IsTwoShips ? s.Label + " " : "") + t.pieces.FindAll(delegate(relic_book.item i) { return m_form.IsRelicFound(s, i); }).Count.ToString() + "/" + t.pieces.Count.ToString();
				l = add("  레거시 피스", "", "", have, null);
				l.is_note_dim = true;
				l.tip = "이 테마의 레거시를 찾으려고 모으는 단서입니다. 모은 수 / 모두";
				foreach (relic_book.item i in t.pieces) {
					if (st.relic_new && who.TrueForAll(delegate(ship_state s) { return m_form.IsRelicFound(s, i); })) continue;
					add_relic(ship, who, i);
					foreach (string q in i.quests) add_relic_quest(ship, q);
				}
			}
			end_group(group.relic, is_legacy ? "레거시" : "렐릭", found.ToString() + "/" + count.ToString(), 1000);
		}
		private void add_relic(ship_state ship, List<ship_state> who, relic_book.item t) {
			bool is_piece = t.kind == relic_book.PIECE, is_in = ship.voyage.HasQuest(t.name), can_plan = !is_in && (t.kind != relic_book.RELIC) && ship.voyage.CanPlanRelic(t);
			line l = add((is_piece ? "    " : "  ") + t.name + ((t.dest != "") ? "  ·  " + t.dest : (is_piece && (t.quests.Count == 0) && (t.p.note != "")) ? "  ·  " + t.p.note : ""), "", m_form.RelicFoundText(t), is_in ? "계획에 있음" : can_plan ? "넣기" : "", null);
			l.value_color = DIM;
			l.is_note_dim = is_in;
			if (is_piece) l.ink = DIM;
			if (can_plan) l.click = delegate { m_form.PlanRelic(ship, t); rebuild_now(); };
			else l.click = delegate { m_form.ShowLinkedPoint(t.c, t.p); };
			l.tip = t.name + "\n" + t.p.note.Replace(" / ", "\n") + ((t.p.detail != "") ? "\n\n" + t.p.detail : "") + "\n\n누르면 " + (can_plan ? "항해 계획에 넣습니다" : "백과사전에서 봅니다") + ". 우클릭: " + (is_piece ? "모음" : "찾음") + " 표시";
			l.right_click = delegate {
				ContextMenuStrip menu = new ContextMenuStrip();
				foreach (ship_state x in who) {
					ship_state s = x;
					bool is_found = m_form.IsRelicFound(s, t);
					filter_item(menu.Items, (m_form.IsTwoShips ? s.FullLabel + " " : "") + (is_piece ? "모음" : "찾음"), is_found, delegate { m_form.SetRelicFound(s, t, !is_found); });
				}
				menu.Items.Add(new ToolStripSeparator());
				if (is_in) filter_item(menu.Items, "항해 계획에서 빼기", false, delegate { ship.voyage.RemoveQuest(t.name); });
				menu.Items.Add("백과사전에서 보기", null, delegate { m_form.ShowLinkedPoint(t.c, t.p); });
				menu.Show(Cursor.Position);
			};
		}
		private void add_relic_quest(ship_state ship, string name) {
			bool is_in = ship.voyage.HasQuest(name), is_hunt = relic_book.IsHunt(m_db.GameInfo, name);
			line l = add((is_hunt ? "      찾기  " : "      퀘스트  ") + name, "", m_form.QuestDoneText(ship, name), is_in ? "계획에 있음" : "넣기", delegate {
				if (is_in) m_form.ShowLinked(name);
				else m_form.PlanQuest(ship, name);
				rebuild_now();
			});
			l.ink = l.value_color = DIM;
			l.is_note_dim = is_in;
			l.tip = "「" + name + "」\n" + (is_hunt ? "피스를 모두 모으면 하는 트레져 헌트입니다" : "피스를 주는 퀘스트입니다") + ". O 는 끝낸 것입니다\n\n누르면 " + (is_in ? "백과사전에서 봅니다" : "항해 계획에 넣습니다") + ". 우클릭: 백과사전에서 보기";
			l.right_click = delegate { m_form.ShowLinked(name); };
		}
		// 항해 계획: 출발지, 들를 곳(지금 갈 곳은 할 일까지), 넣기·지우기
		private void build_plan() {
			voyage_plan plan = m_form.Voyage;
			line l;
			voyage_plan.stop next = plan.Next;
			// 누구의 계획인가. 두 번째 캐릭터를 쓴 적이 있을 때만 나온다
			if (m_form.HasSecondChar) {
				l = add("", "", "", "", null);
				l.pills = new List<pill>();
				foreach (ship_state x in m_form.Ships) {
					int slot = x.slot;
					l.pills.Add(new pill(x.FullLabel, m_form.SelectedShip == x, delegate { m_form.SelectShip(slot); rebuild_now(); }));
				}
				l.pills.Add(new pill("1P·2P 바꾸기", false, delegate { m_form.SwapClients(); rebuild_now(); }) { is_link = true });
				l.tip = "끝낸 기록과 항해 계획, 추천 항로는 캐릭터마다 따로입니다. 고른 쪽의 계획을 아래에서 고치고, 지도 우클릭의 출발지·목적지도 고른 쪽에 넣습니다";
			}
			// 추천 항로의 기준(사용자 제안 2026-12-27). 하나를 고르고 유해 회피는 따로 켠다
			GlobalSettings st = m_lib.setting;
			l = add("", "", "", "", null);
			l.pills = new List<pill>();
			l.pills.Add(new pill("기준: " + route_option.NAMES[st.route_mode] + " ▾", st.route_mode != route_option.TURN, show_route_menu));
			l.pills.Add(new pill("유해 회피", st.route_avoid, delegate { m_form.SetRouteOption(st.route_mode, !st.route_avoid); rebuild_now(); }));
			l.pills.Add(new pill("이동 수단…", false, delegate { m_form.ShowVoyageRides(); rebuild_now(); }));
			l.tip = route_option.TIPS[st.route_mode] + "\n\n유해 회피: 대서양은 해역이 바뀌는 자리 위주로, 무법 해역은 최적 항로에서 조금 비켜서, 희망봉 근처는 크게 돕니다";
			// 퀘스트를 여럿 받았을 때(사용자 요청 2027-01-01)
			l = add("", "", "", "", null);
			l.pills = new List<pill>();
			l.pills.Add(new pill("순서 자동", st.route_order, delegate { st.route_order = !st.route_order; if (st.route_order) plan.WantOrder(); rebuild_now(); }));
			l.pills.Add(new pill("받은 퀘스트 넣기", st.route_quest, delegate { st.route_quest = !st.route_quest; rebuild_now(); }));
			l.tip = "순서 자동: 넣을 때마다 모두 도는 길이 가장 짧은 차례로 바꿉니다. 퀘스트 안의 차례는 그대로 두고 목적지는 맨 뒤에 둡니다. 직접 위·아래로 옮기면 꺼집니다\n\n받은 퀘스트 넣기: 게임의 의뢰 중개인에게서 퀘스트를 받으면 그 캐릭터의 계획에 넣습니다";
			// 배가 함께 옮겨지는 지름길(사용자 요청 2026-12-31). 뱃길보다 빠를 때만 계획에 들어간다
			l = add("", "", "", "", null);
			l.pills = new List<pill>();
			l.pills.Add(new pill(voyage_rides.CARGOS[st.route_cargo] + " ▾", (st.route_cargo > 0) || st.route_timed || st.route_poseidon, show_cargo_menu));
			for (int i = 0; i < voyage_rides.KINDS.Length; i++) {
				int bit = i;
				l.pills.Add(new pill(voyage_rides.KINDS[i], voyage_rides.IsKindOn(st, i), delegate { st.route_rides ^= 1 << bit; rebuild_now(); }));
			}
			l.tip = "배가 함께 옮겨지는 길입니다. 켜 둔 것 가운데 지금 조건에 맞고 뱃길보다 빠른 것만 씁니다. 교역품이 없으면 넷 다 쓸 수 있습니다\n";
			foreach (voyage_rides.ride r in plan.Rides.Rides)
				l.tip += "\n" + (plan.Rides.IsUsable(r, st) ? "○ " : "× ") + r.name + ": " + r.from + (r.is_oneway ? " → " : " ↔ ") + r.to + ((r.via.Length > 0) ? " (" + String.Join(", ", r.via) + ")" : "") + "\n      " + r.CargoText + (r.is_timed ? "" : ", 기한 있는 퀘스트 중에는 못 씀") + "\n      " + r.need;
			// 모든 퀘스트를 통틀어 계획의 차례대로(사용자 요청 2027-01-01). 퀘스트마다의 것은 "수행 중인 퀘스트"에 있다
			add_todo(voyage_plan.GetQuestView(plan.Stops, ""), "", true);
			if (!plan.IsEmpty) {
				l = add("출발", (plan.Start != null) ? plan.Start.name : m_form.VoyageFrom, "", (plan.Start != null) ? "내 배로" : "", null);
				l.tip = (plan.Start != null) ? "누르면 정해 둔 출발지를 지우고 내 배(또는 지금 있는 도시)에서 출발합니다.\n배가 이 항로에 들어오면 저절로 내 배의 위치로 바뀝니다" : "지금 있는 도시, 내 배의 자리, 계획에서 도착해 있는 곳, 마지막으로 읽은 자리, 마지막에 들른 곳 순으로 정합니다. 아무것도 모르면 왼쪽 창의 도시입니다.\n지도를 우클릭해 \"출발지로 설정\"으로 바꿀 수 있습니다";
				if (plan.Start != null) l.click = delegate { plan.SetStart(null); rebuild_now(); };
				else l.b += " (자동)";
			}
			float total = 0;
			string quest = "";
			for (int i = 0; i < plan.Stops.Count; i++) {
				voyage_plan.stop s = plan.Stops[i];
				if (!s.is_auto && (s.quest != "") && (s.quest != quest)) {
					string q = s.quest;
					l = add("「" + q + "」", "", "", "", delegate { m_form.ShowLinked((s.kind == voyage_plan.KIND_SURVEY) ? s.name : (s.kind == voyage_plan.KIND_MAP) ? treasure_name(q) : q); });
					l.ink = DIM;
					l.tip = "누르면 백과사전에서 이 " + ((s.kind == voyage_plan.KIND_MAP) ? "지도를" : (s.kind == voyage_plan.KIND_SURVEY) ? "해역의 조사를" : relic_book.IsKind(s.kind) ? s.kind + " 항목을" : "퀘스트를") + " 봅니다";
					if (s.got != "") {
						string got = s.got;
						l = add("    받은 곳", got, "", "", delegate { m_form.CenterMapTo(got); });
						l.ink = DIM;
						l.tip = "이 퀘스트를 받은 도시입니다. 누르면 지도로 갑니다";
					}
				}
				if (!s.is_auto) quest = s.quest;
				float leg = s.is_done ? -1 : m_form.GetVoyageLeg(s);
				if (leg > 0) total += leg;
				bool is_last = i == plan.Stops.Count - 1;
				string head = s.is_done ? "✓ " : (s == next) ? "▶ " : (i + 1).ToString() + ". ";
				bool is_ride = !s.is_done && (s.ride != null);
				l = add(head + (is_last ? "목적지" : s.is_auto ? (is_ride ? "내림" : "갈아탐") : "중계지"), voyage_plan.IsRough(s.name) ? s.name.Substring(0, s.name.Length - voyage_plan.ROUGH.Length) : s.name, (!s.is_done && (leg > 0)) ? leg.ToString("#,0") : "", (!s.is_done && s.is_here) ? ((s.IsWalk && (m_form.LandPlace != s.name)) ? "걸어서" : "도착") : (is_ride && (leg < 0)) ? s.ride.kind : (!s.is_done && voyage_plan.IsRough(s.name)) ? "어림" : "", delegate { m_form.CenterMap(s.pos); });
				l.right_click = delegate { show_stop_menu(plan, s); };
				l.ink = s.is_done ? DIM : (s == next) ? NOW : INK;
				l.is_note_dim = is_ride && !s.is_here;
				l.tip = (is_ride ? s.ride_from + "에서 " + s.ride.By + " 옴: " + s.ride.CargoText + "\n" + s.ride.need + "\n\n" : "") + s.name + (s.IsWalk ? "  (" + s.port + "에 배를 대고 걸어서)\n" + voyage_plan.WalkText(s, "") : "") + ((s.note != "") ? "\n" + s.note : "") + ((leg > 0) ? "\n앞의 곳에서 뱃길 " + leg.ToString("#,0") + " (측량 좌표)" : "")
					+ "\n\n누르면 지도로 갑니다. 우클릭하면 끝냄·순서·빼기 메뉴가 나옵니다";
				if (voyage_plan.IsRough(s.name)) l.tip = voyage_plan.ROUGH_TIP + "\n\n" + l.tip;
				// 걸어가는 곳은 거치는 길을 한 줄씩(사용자 요청 2027-01-01)
				if (s.IsWalk && !s.is_done) {
					List<KeyValuePair<string, string>> w = voyage_plan.GetWalk(s);
					for (int k = 0; k + 1 < w.Count; k++) {
						bool is_now = (s == next) && (w[k].Key == m_form.LandPlace);
						line step = add((is_now ? "    ▶ " : "    · ") + ((w[k].Value != "") ? w[k].Value : w[k].Key) + " → " + w[k + 1].Key, "", "", "", null);
						step.ink = is_now ? NOW : DIM;
						step.tip = w[k].Key + ((w[k].Value != "") ? "의 " + w[k].Value : "") + "에서 " + w[k + 1].Key + "(으)로 갑니다\n\n" + voyage_plan.WalkText(s, "") + "\n방향은 필드 지도에서 본 것입니다(위가 북쪽)";
					}
					if (w.Count == 0) add("    " + s.port + "에 배를 대고 걸어서", "", "", "", null).ink = DIM;
				}
				if (s != next) continue;
				if (voyage_plan.IsRough(s.name)) add("    글로 어림한 자리 · 방향만 참고", "", "", "", null).ink = DIM;
				string[] steps = s.Steps;
				for (int k = 0; k < steps.Length; k++) {
					int at = k, need = voyage_plan.TalkCount(steps[k]);
					bool is_past = k < s.step;
					l = add((is_past ? "    ✓ " : (k == s.step) ? "    ▶ " : "    · ") + steps[k], "", "", ((k == s.step) && (need > 1) && (s.talked > 0)) ? s.talked.ToString() + "/" + need.ToString() : "", delegate { plan.SetStep(s, is_past ? at : at + 1); rebuild_now(); });
					l.ink = is_past ? DIM : INK;
					l.is_note_dim = true;
					l.tip = steps[k] + (is_past ? "\n\n누르면 아직 하지 않은 것으로 되돌립니다" : "\n\n대화는 게임의 채팅으로 저절로 세어 다음으로 넘어갑니다. 누르면 여기까지 끝낸 것으로 합니다");
				}
				l = link("    여기 일을 끝냄" + (is_last ? "" : " → 다음으로"), delegate { plan.SetDone(s, true); rebuild_now(); });
				l.tip = "게임 화면 자동 인식을 쓰면 들른 뒤 바다에 나올 때 저절로 끝냄이 됩니다";
				m_rows.Add(l);
			}
			if ((plan.Rides.SavedSec >= 30) && plan.Stops.Exists(delegate(voyage_plan.stop s) { return !s.is_done && (s.ride != null); })) {
				add_dim("이동 수단으로 약 " + Math.Max(1, (int)Math.Round(plan.Rides.SavedSec / 60)).ToString() + "분 줄임 (" + plan.Rides.Speed.ToString("0") + "kt)");
				m_rows[m_rows.Count - 1].tip = "계획을 정할 때 견준 어림값입니다. 배의 속도와 갈아타는 시간은 \"이동 수단…\"에서 바꿉니다";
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
			if (m_map_count > 0) foot.Add(link("가진 보물지도에서 고르기…", delegate { choose_tab(2); }));
			foot.Add(link("렐릭·레거시에서 고르기…", delegate { choose_tab(3); }));
			if (!plan.IsEmpty) foot.Add(link("계획 지우기", delegate { plan.Clear(); rebuild_now(); }));
			string note = (next == null) ? "" : plan.PendingCount.ToString() + "곳" + (m_form.IsRouteBusy ? " · 항로 계산 중…" : (total > 0) ? " · 거리 " + total.ToString("#,0") : "");
			if ((next != null) && m_form.IsSamePlan) note = "1P·2P 같음 · " + note;
			end_group(group.route, "항해 계획", note, 100, false, foot.ToArray());
		}
		// 그 캐릭터가 받아 둔 퀘스트와 지난 것(사용자 요청 2027-01-01). 계획을 지우거나 앱을 다시 켜도 남는다
		private void build_taken() {
			// 배가 둘이면 둘의 것을 나눠 모두 보인다(사용자 지적 2027-01-01: 고른 캐릭터의 것만 나와 빠진 것으로 보였다)
			int count = 0;
			// 둘이 같은 퀘스트들을 받았고 남은 계획도 완전히 같으면 하나로 보인다(사용자 결정 2027-01-01)
			if (m_form.IsSamePlan && is_same_quests(m_form.Ships[0], m_form.Ships[1])) count = add_taken(m_form.SelectedShip, true);
			else foreach (ship_state x in m_form.Ships) if (m_form.IsTwoShips || (x == m_form.SelectedShip)) count += add_taken(x, false);
			end_group(group.taken, "수행 중인 퀘스트", count.ToString() + "건", 30);
		}
		private bool is_same_quests(ship_state a, ship_state b) {
			List<quest_log.entry> x = m_db.QuestLog.GetActive(a.Profile.id), y = m_db.QuestLog.GetActive(b.Profile.id);
			return (x.Count == y.Count) && x.TrueForAll(delegate(quest_log.entry e) { return y.Exists(delegate(quest_log.entry o) { return o.name == e.name; }); });
		}
		// is_both 는 두 캐릭터의 것을 하나로. 메뉴에서 고치는 것도 둘 모두에게 한다
		// "현재"와 "다음" 작업 두 줄
		private void add_todo(voyage_plan.quest_view v, string indent, bool is_all) {
			for (int i = 0; (i < 2) && (i < v.todo.Count); i++) {
				line l = add(indent + ((i == 0) ? "현재  " : "다음  ") + v.todo[i], "", "", "", null);
				l.ink = (i > 0) ? DIM : is_all ? NOW : INK;
				l.tip = ((i == 0) ? "현재 작업" : "다음 작업") + (is_all ? " (항해 계획 전체의 차례)" : " (이 퀘스트 안의 차례)") + "\n" + v.todo[i] + ((is_all && (v.quests[i] != "")) ? "\n「" + v.quests[i] + "」" : "") + ((v.todo.Count > i + 1) ? "\n\n그 뒤로 " + (v.todo.Count - i - 1).ToString() + "가지" : "");
			}
		}
		private int add_taken(ship_state ship, bool is_both) {
			bool is_two = m_form.IsTwoShips;
			quest_log log = m_db.QuestLog;
			List<quest_log.entry> now = log.GetActive(ship.Profile.id), old = log.GetEnded(ship.Profile.id);
			if (is_two) {
				line l = add(is_both ? m_form.Ships[0].FullLabel + " · " + m_form.Ships[1].FullLabel : ship.FullLabel, "", "", (now.Count == 0) ? "없음" : now.Count.ToString() + "건", delegate { m_form.SelectShip(ship.slot); rebuild_now(); });
				l.is_sub = true;
				l.is_note_dim = true;
				l.tip = is_both ? "두 캐릭터의 퀘스트와 남은 항해 계획이 같아 하나로 보입니다" : "누르면 이 캐릭터의 항해 계획을 봅니다";
				if (is_both) l.click = null;
			}
			foreach (quest_log.entry x in now) {
				quest_log.entry e = x;
				bool is_in = ship.voyage.HasQuest(e.name);
				line l = add(e.name, "", "", is_in ? "계획에 있음" : "계획에 넣기", delegate { if (is_in) m_form.ShowLinked(e.name); else { m_form.SelectShip(ship.slot); m_form.PlanTakenQuest(e.name); rebuild_now(); } });
				l.is_note_dim = is_in;
				l.tip = "「" + e.name + "」\n" + ((e.city != "") ? e.city + "에서 " : "") + e.taken.ToString("M월 d일 HH:mm") + "에 받음\n\n누르면 " + (is_in ? "백과사전에서 봅니다" : "항해 계획에 넣습니다") + ". 우클릭하면 달성·포기로 고치거나 지울 수 있습니다";
				l.right_click = delegate { show_taken_menu(e, is_both); };
				if (is_in) {
					voyage_plan.quest_view v = voyage_plan.GetQuestView(ship.voyage.Stops.FindAll(delegate(voyage_plan.stop s) { return s.quest == e.name; }), "", ship.LandPlace);
					if (v.all > 0) l.note = v.done.ToString() + "/" + v.all.ToString();
					add_todo(v, "    ", false);
				}
			}
			if (!is_two && (now.Count == 0)) add_dim("수행 중인 퀘스트가 없습니다");
			for (int i = 0; (i < old.Count) && (i < (is_two ? 2 : 5)); i++) {
				quest_log.entry e = old[i];
				line l = add(e.name, "", "", e.state, delegate { m_form.ShowLinked(e.name); });
				l.ink = DIM;
				l.is_note_dim = true;
				l.tip = "「" + e.name + "」\n" + ((e.city != "") ? e.city + "에서 " : "") + e.taken.ToString("M월 d일 HH:mm") + "에 받음\n" + e.ended.ToString("M월 d일 HH:mm") + "에 " + e.state;
				l.right_click = delegate { show_taken_menu(e, false); };
			}
			return now.Count;
		}
		private void show_taken_menu(quest_log.entry e, bool is_both) {
			ContextMenuStrip menu = new ContextMenuStrip();
			List<quest_log.entry> all = new List<quest_log.entry>();
			all.Add(e);
			if (is_both) foreach (ship_state x in m_form.Ships) if (x.Profile.id != e.chr) all.AddRange(m_db.QuestLog.GetActive(x.Profile.id).FindAll(delegate(quest_log.entry o) { return o.name == e.name; }));
			string who = is_both ? "둘 다 " : "";
			menu.Items.Add("백과사전에서 보기", null, delegate { m_form.ShowLinked(e.name); });
			menu.Items.Add(new ToolStripSeparator());
			if (e.state == quest_log.ACTIVE) {
				menu.Items.Add(who + "달성함 (끝낸 것으로 표시)", null, delegate {
					foreach (quest_log.entry o in all) m_db.GameInfo.WithChar(o.chr, delegate { m_form.SetQuestDone(e.name); });		// 이 기록의 캐릭터에게. 목록과 계획은 따라간다
					m_db.GameInfo.SaveDone();
					rebuild_now();
				});
				menu.Items.Add(who + "포기함", null, delegate { foreach (quest_log.entry o in all) m_form.GiveUpQuest(o.chr, o.name); rebuild_now(); });
			}
			menu.Items.Add(who + "이 기록 지우기", null, delegate { all.ForEach(m_db.QuestLog.Remove); rebuild_now(); });
			menu.Show(Cursor.Position);
		}
		// 계획에는 "고대 도구의 지도 (토기)"처럼 적는다. 백과사전에서 찾을 이름
		static private string treasure_name(string key) {
			treasure_maps.map m = treasure_maps.Find(key);
			return (m != null) ? m.name : key;
		}
		// 가진 보물지도(사용자 요청 2027-01-02): 지도마다 갈 곳과 발견물, 지금 계획에 더하면 늘어나는 뱃길
		private void build_treasures() {
			GlobalSettings st = m_lib.setting;
			line l = add("", "", "", "", null);
			l.pills = new List<pill>();
			string[] names = new string[] { "모두", "발견물 있음", "발견물 없음" };
			for (int i = 0; i < names.Length; i++) {
				int n = i;
				l.pills.Add(new pill(names[i], st.treasure_filter == i, delegate { st.treasure_filter = n; rebuild_now(); }));
			}
			l.pills.Add(new pill("찾은 것 빼기", st.treasure_new, delegate { st.treasure_new = !st.treasure_new; rebuild_now(); }));
			l.tip = "게임의 소유물품이나 보관함에서 보물지도를 하나씩 누르면 여기에 쌓입니다(목록의 그림은 모두 같아 눌러야 어느 지도인지 압니다).\n발견물이 있는 지도와 없는 지도를 골라 볼 수 있습니다";
			int count = 0;
			List<line> foot = new List<line>();
			foreach (ship_state x in m_form.Ships) {
				if (!m_form.IsTwoShips && (x != m_form.SelectedShip)) continue;
				ship_state ship = x;
				int all = m_db.MapLog.GetActive(ship.Profile.id).Count;
				count += all;
				List<KeyValuePair<treasure_maps.map, float>> list = m_form.GetTreasures(ship);
				if (m_form.IsTwoShips) {
					l = add(ship.FullLabel, "", "", (all == 0) ? "없음" : (list.Count == all) ? all.ToString() + "장" : list.Count.ToString() + "/" + all.ToString() + "장", delegate { m_form.SelectShip(ship.slot); rebuild_now(); });
					l.is_sub = l.is_note_dim = true;
				} else if (all == 0) add_dim("게임에서 지도를 하나씩 누르면 쌓입니다");
				List<treasure_maps.map> near = new List<treasure_maps.map>();
				foreach (KeyValuePair<treasure_maps.map, float> p in list) {
					treasure_maps.map m = p.Key;
					bool is_in = p.Value < 0, is_found = m_form.IsTreasureFound(ship, m);
					if (!is_in && !is_found && (p.Value < float.MaxValue) && (near.Count < 3)) near.Add(m);		// 이미 찾은 것은 권하지 않는다
					l = add(m.Where.Split(',')[0], "", is_in || (p.Value == float.MaxValue) ? "" : "+" + p.Value.ToString("#,0"), is_in ? "계획에 있음" : "넣기", delegate {
						if (is_in) m_form.ShowLinked(m.name);
						else m_form.PlanTreasure(ship, m);
						rebuild_now();
					});
					l.is_note_dim = is_in;
					l.tip = treasure_tip(m, m_form.TreasureFoundText(ship, m)) + "\n\n누르면 " + (is_in ? "백과사전에서 봅니다" : "항해 계획에 넣습니다") + ". 우클릭: 썼음, 목록에서 지우기";
					l.right_click = delegate { show_treasure_menu(ship, m); };
					string tip = l.tip;
					MethodInvoker right = l.right_click;
					l = add("    " + (m.HasDiscovery ? m.discovery : "발견물 없음") + "  ·  " + m.name, "", "", m_form.TreasureFoundText(ship, m), null);
					l.ink = DIM;
					l.is_note_dim = true;
					l.tip = tip;
					l.right_click = right;
				}
				if (near.Count > 0) foot.Add(link((m_form.IsTwoShips ? ship.Label + " " : "") + "가까운 " + near.Count.ToString() + "장 계획에 넣기", delegate { foreach (treasure_maps.map m in near) m_form.PlanTreasure(ship, m); rebuild_now(); }));
			}
			end_group(group.treasure, "보물지도", count.ToString() + "장", 60, false, foot.ToArray());
		}
		static private string treasure_tip(treasure_maps.map m, string found) {
			return "「" + m.name + "」" + ((m.kind != "") ? "  " + m.kind : "") + "\n목적지: " + m.Where + "\n발견물: " + (m.HasDiscovery ? m.discovery + " (" + found + ")" : "없음") + ((m.skill != "") ? "\n스킬: " + m.skill : "")
				+ ((m.hint != "") ? "\n설명: " + m.hint : "") + ((m.guide != "") ? "\n" + m.guide : "") + ((m.same > 0) ? "\n이름과 설명이 모두 같은 지도가 " + m.same.ToString() + "가지 더 있어 다른 것일 수 있습니다" : "");
		}
		private void show_treasure_menu(ship_state ship, treasure_maps.map m) {
			ContextMenuStrip menu = new ContextMenuStrip();
			if (ship.voyage.HasQuest(m.key)) menu.Items.Add("항해 계획에서 빼기", null, delegate { ship.voyage.RemoveQuest(m.key); rebuild_now(); });
			else menu.Items.Add("항해 계획에 넣기", null, delegate { m_form.PlanTreasure(ship, m); rebuild_now(); });
			menu.Items.Add("백과사전에서 보기", null, delegate { m_form.ShowLinked(m.name); });
			menu.Items.Add(new ToolStripSeparator());
			menu.Items.Add(m.HasDiscovery ? "썼음 (발견물을 찾은 것으로 표시)" : "썼음", null, delegate { m_form.UseTreasure(ship, m); rebuild_now(); });
			menu.Items.Add("목록에서 지우기", null, delegate {
				foreach (quest_log.entry e in m_db.MapLog.GetActive(ship.Profile.id)) if (e.name == m.key) m_db.MapLog.Remove(e);
				rebuild_now();
			});
			menu.Show(Cursor.Position);
		}
		// 게임의 퀘스트 의뢰 창에서 고른 퀘스트: 목적지, 조건, 공략(사용자 요청 2026-12-31)
		private void build_quest() {
			// 배가 둘이면 둘 다 보인다(사용자 요청 2026-12-31). 읽기는 게임 창마다 따로 한다
			foreach (ship_state x in m_form.Ships) if ((x.quest != null) && (m_form.IsTwoShips || (x == m_form.SelectedShip))) add_quest(x);
			if (m_rows.Count > 0) end_group(group.quest, "게임에서 본 퀘스트", "", 100);
		}
		// 지금 도시에서 함께 받기 좋은 퀘스트(사용자 요청 2027-01-01)
		private void build_advice() {
			ship_state ship = m_form.SelectedShip;
			quest_advice.work w = ship.advice;
			line l;
			// 늘 보인다(사용자 요청 2027-01-01). 셈할 것이 없으면 까닭을 적는다
			if ((w == null) || (w.quests.Count == 0)) {
				add_dim((ship.advice_city == "") ? "도시에 있거나 갈 도시를 정하면 나옵니다" : (w == null) ? "찾는 중…" : ship.advice_city + "에서 새로 받을 발견 퀘스트가 없습니다");
				end_group(group.advice, "함께 받기 좋은 퀘스트", ship.advice_city, 12);
				return;
			}
			List<quest_advice.item> list = w.result;
			if (list == null) add_dim(w.is_fail ? "뱃길을 재지 못해 곧 다시 잽니다" : "뱃길을 견주는 중…" + ((w.total > 0) ? " " + (w.count * 100 / w.total).ToString() + "%" : ""));
			else if (list.Count == 0) add_dim("경로가 비슷한 것이 없습니다");
			else foreach (quest_advice.item t in list) {
				game_quest q = t.quest, p = t.pair;
				l = add(q.name, "", "", "+" + t.extra.ToString("#,0"), delegate { m_form.ShowLinked(q.name); });
				l.is_note_dim = true;
				l.tip = quest_tip(q) + ((p != null) ? "\n\n" + quest_tip(p) : "") + "\n\n따로 가면 " + t.alone.ToString("#,0") + ", 함께 가면 " + t.extra.ToString("#,0") + " 더 갑니다(측량 좌표). 누르면 백과사전에서 봅니다";
				if (p == null) continue;
				string tip = l.tip;
				l = add("   + " + p.name, "", "", "", delegate { m_form.ShowLinked(p.name); });
				l.tip = tip;
			}
			end_group(group.advice, "함께 받기 좋은 퀘스트", ship.advice_city + " " + w.quests.Count.ToString() + "건 중", 12);
		}
		static private string quest_tip(game_quest q) {
			return "「" + q.name + "」\n" + q.price.Replace(" / ", "\n");
		}
		private void add_quest(ship_state ship) {
			game_quest q = ship.quest;
			line l = add((m_form.IsTwoShips ? ship.Label + " " : "") + q.name, "", "", "", delegate { m_form.ShowLinked(q.name); });
			l.ink = NOW;
			l.tip = "누르면 백과사전에서 의뢰 내용과 진행을 봅니다";
			// 순서는 게임 창 위의 안내와 같다(사용자 요청 2027-01-01): 완료, 발견물, 경유지, 목적지, 그 밖
			l = add("완료", m_form.QuestDoneText(ship, q.name), "", "", null);
			l.tip = "캐릭터마다 적힌 끝낸 기록입니다. 게임의 발견물 목록을 열어 읽으면 그 발견물을 주는 퀘스트도 완료로 적힙니다.\n발견물이 없는 퀘스트는 백과사전에서 직접 체크한 것만 압니다";
			add("발견물", q.DiscoveryText, "", "", null).tip = "이 퀘스트로 얻는 발견물" + ((q.Discovery != "") ? ": " + q.DiscoveryText : "이 없습니다");
			string[] parts = q.price.Split(new string[] { " / " }, StringSplitOptions.RemoveEmptyEntries);
			string to = (Array.Find(parts, delegate(string x) { return x.StartsWith("→"); }) ?? "").TrimStart('→', ' ');		// "나폴리 서고"처럼 도시 안의 자리까지
			if (q.via_text != "") add("경유지", q.via_text, "", "", null).tip = q.via_text;
			string goal = (q.goal_text == "") ? ((to != "") ? to : q.via) : to.StartsWith(q.goal_text) ? to : q.goal_text;
			if (goal != "") add("목적지", goal, "", "", null).tip = goal + (voyage_plan.IsRough(goal) ? "\n" + voyage_plan.ROUGH_TIP : "") + ((q.via != "") ? "\n" + q.via : "");
			foreach (string part in parts) {
				if (part.StartsWith("발견물: ") || (part.StartsWith("→") && (to == goal))) continue;		// 위에 썼다
				int at = part.IndexOf(": ", StringComparison.Ordinal);
				l = (at > 0) ? add(part.Substring(0, at), part.Substring(at + 2), "", "", null) : add(part.StartsWith("★") ? "난이도" : part.StartsWith("→") ? "가는 곳" : (part.IndexOf(" · ", StringComparison.Ordinal) > 0) ? "종류" : "스킬", part.TrimStart('→', ' '), "", "", null);
				l.tip = part;
			}
			foreach (string step in q.Steps()) {
				l = add("  " + step, "", "", "", null);
				l.tip = step;
			}
			if (!ship.voyage.HasQuest(q.name)) m_rows.Add(link("  항해 계획에 넣기", delegate { m_form.PlanGameQuest(ship); rebuild_now(); }));
			m_rows.Add(link("  지우기", delegate { ship.quest = null; rebuild_now(); }));
		}
		private void show_cargo_menu() {
			GlobalSettings st = m_lib.setting;
			ContextMenuStrip menu = new ContextMenuStrip();
			for (int i = 0; i < voyage_rides.CARGOS.Length; i++) {
				int n = i;
				((ToolStripMenuItem)menu.Items.Add(voyage_rides.CARGOS[i], null, delegate { st.route_cargo = n; rebuild_now(); })).Checked = st.route_cargo == i;
			}
			menu.Items.Add(new ToolStripSeparator());
			((ToolStripMenuItem)menu.Items.Add("기한 있는 퀘스트 중 (철도·운하 못 씀)", null, delegate { st.route_timed = !st.route_timed; rebuild_now(); })).Checked = st.route_timed;
			((ToolStripMenuItem)menu.Items.Add("포세이돈의 가호 사용 (교역품을 싣고 운하·마차)", null, delegate { st.route_poseidon = !st.route_poseidon; rebuild_now(); })).Checked = st.route_poseidon;
			menu.Show(Cursor.Position);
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
			if (s.is_auto) {		// 지름길 때문에 저절로 넣은 곳은 순서를 바꾸거나 뺄 수 없다
				menu.Show(Cursor.Position);
				return;
			}
			menu.Items.Add(new ToolStripSeparator());
			menu.Items.Add("위로", null, delegate { m_lib.setting.route_order = false; plan.Move(s, -1); rebuild_now(); }).Enabled = i > 0;
			menu.Items.Add("아래로", null, delegate { m_lib.setting.route_order = false; plan.Move(s, 1); rebuild_now(); }).Enabled = i < plan.Stops.Count - 1;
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
				for (int k = 0; k < tabs.Length; k++) {
					Vector3 pos = new Vector3(base.client_pos.X + edges[k], base.client_pos.Y, base.z);
					Vector2 size = new Vector2(edges[k + 1] - edges[k], m_top - 1);
					if (tab_order[k] == tab) {
						base.device.DrawFillRect(pos, size, Color.FromArgb(128, 255, 255, 255).ToArgb());
						base.device.DrawLineRect(pos, size, Color.Gray.ToArgb());
					}
					if (tab_order[k] == over_tab) base.DrawCurrentButtonBack(pos, size);
					text(tab_text(k), edges[k] + scaled(6), (m_top - m_row_h) / 2, Color.Black);
				}
			}
			if (is_world) draw_server();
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
		private string tab_text(int k) {
			int t = tab_order[k], count = is_world ? ((t == 2) ? m_soon : 0) : (t == 1) ? m_taken_count : (t == 2) ? m_map_count : 0;
			return tabs[t] + ((count > 0) ? " " + count.ToString() : "");
		}
		// 탭의 왼쪽 끝들(너비는 글자에 맞춘다. 도시 창의 칩과 같다)
		private int[] tab_edges() {
			int[] edges = new int[tabs.Length + 1];
			for (int k = 0; k < tabs.Length; k++) edges[k + 1] = edges[k] + text_width(tab_text(k)) + scaled(12);
			return edges;
		}
		private int hit_tab(Point pos) {
			int x = pos.X - (int)base.client_pos.X, y = pos.Y - (int)base.client_pos.Y;
			if ((x < 0) || (x >= base.client_size.X) || (y < 0) || (y >= m_top)) return -1;
			int[] edges = tab_edges();
			for (int k = 0; k < tabs.Length; k++) if (x < edges[k + 1]) return tab_order[k];
			return -1;
		}
		/*-------------------------------------------------------------------------
		 보는 서버의 단추(탭 줄의 오른쪽. 사용자 결정 2027-01-01). 네 탭과 지도의 시세·해역·동맹국에 함께 쓴다
		 평소에는 1P 의 서버를 따라가고, 고르면 자물쇠가 붙어 고정된다. 1P 의 서버와 다르면 노랗게 보인다
		---------------------------------------------------------------------------*/
		private bool is_locked { get { return m_lib.setting.view_lock != GvoWorldInfo.Server.Unknown; } }
		private Rectangle server_rect(out string name) {
			int room = (int)base.client_size.X - tab_edges()[TABS.Length] - scaled(4), lock_w = is_locked ? scaled(11) : 0;
			string s = GvoWorldInfo.GetServerString(m_lib.setting.ViewServer);
			name = s;
			foreach (string t in new string[] { s + (is_locked ? "" : " 자동") + " ▾", s + " ▾", s, GvoWorldInfo.GetServerShortString(m_lib.setting.ViewServer) }) {
				name = t;
				if (text_width(t) + lock_w + scaled(8) <= room) break;
			}
			int w = text_width(name) + lock_w + scaled(8);
			return new Rectangle((int)base.client_size.X - w, 0, w, m_top - 1);
		}
		private bool hit_server(Point pos) {
			if (!is_world) return false;
			string name;
			return server_rect(out name).Contains(pos.X - (int)base.client_pos.X, pos.Y - (int)base.client_pos.Y);
		}
		private void draw_server() {
			string name;
			Rectangle r = server_rect(out name);
			bool is_other = is_locked && (m_lib.setting.view_lock != m_lib.setting.view_auto);
			Vector3 pos = new Vector3(base.client_pos.X + r.X, base.client_pos.Y, base.z);
			Vector2 size = new Vector2(r.Width, r.Height);
			fill(r.X, 0, r.Width, r.Height, is_other ? Color.FromArgb(255, 255, 225, 110) : Color.FromArgb(200, 255, 255, 255));
			base.device.DrawLineRect(pos, size, Color.Gray.ToArgb());
			if (hit_server(base.device.GetClientMousePosition())) base.DrawCurrentButtonBack(pos, size);
			int x = r.X + scaled(4);
			if (is_locked) {
				// 자물쇠
				Color c = Color.FromArgb(255, 110, 80, 0);
				int w = scaled(7), h = scaled(5), y = r.Height / 2, t = Math.Max(1, scaled(1));
				fill(x, y, w, h, c);
				fill(x + t, y - scaled(4), t, scaled(4), c);
				fill(x + w - t * 2, y - scaled(4), t, scaled(4), c);
				fill(x + t, y - scaled(4), w - t * 2, t, c);
				x += scaled(11);
			}
			text(name, x, (m_top - m_row_h) / 2, Color.Black);
		}
		private void show_server_menu() {
			GlobalSettings s = m_lib.setting;
			ContextMenuStrip menu = new ContextMenuStrip();
			filter_item(menu.Items, "1P 의 서버 따라가기 (" + GvoWorldInfo.GetServerString(s.view_auto) + ")", !is_locked, delegate { s.view_lock = GvoWorldInfo.Server.Unknown; });
			menu.Items.Add(new ToolStripSeparator());
			foreach (GvoWorldInfo.Server v in def.SERVERS) {
				GvoWorldInfo.Server server = v;
				string who = "";
				foreach (ship_state ship in m_form.Ships) if (((ship.slot == 0) || m_form.IsTwoShips) && (ship.Profile.server == v)) who += ((who != "") ? ", " : "") + ship.Label;
				filter_item(menu.Items, GvoWorldInfo.GetServerString(v) + " 로 고정" + ((who != "") ? "  (" + who + ")" : ""), s.view_lock == v, delegate { s.view_lock = server; });
			}
			menu.Show(Cursor.Position);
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
			if (hit_server(pos)) { show_server_menu(); return; }
			int t = hit_tab(pos);
			if (t >= 0) {
				choose_tab(t);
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
			if (hit_server(pos)) return (is_locked ? GvoWorldInfo.GetServerString(m_lib.setting.view_lock) + " 로 고정했습니다" : "1P 의 서버를 따라갑니다") + "\n시세, 남만무역, 정세, 이벤트와 지도의 시세·해역·동맹국에 쓰입니다\n게임에서 읽은 것은 고정과 상관없이 그 캐릭터의 서버에 적습니다\n\n누르면 바꿉니다";
			if (!is_world && (hit_tab(pos) >= 0)) return new string[] { "항해 계획, 내 배, 남은 날, 지난 항해", "수행 중인 퀘스트 " + m_taken_count.ToString() + "건과 함께 받기 좋은 퀘스트", "가진 보물지도 " + m_map_count.ToString() + "장과 침몰선 조각지도", "렐릭·레거시와 피스를 주는 퀘스트" }[hit_tab(pos)];
			if ((hit_tab(pos) == 2) && (m_soon > 0)) return "진행 중이거나 하루 안에 시작하는 이벤트 " + m_soon.ToString() + "건";
			return (i >= 0) ? m_lines[i].tip : null;
		}
	}
}
