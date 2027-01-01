/*-------------------------------------------------------------------------

 관심 품목의 시세(사용자 결정 2026-12-30)
 팔 품목은 문화권마다 5개까지, 살 품목은 20개까지 고른다.
 지도: 이름 옆이나 아래에 품목과 시세를 쓴다. 다섯 칸을 늘어놓던 방식은 이름을 가려 없앴다.
   팔 곳: 품목마다 그 문화권의 매각 시세 상위 sell_rank 등까지, sell_min % 이상만(빨강)
   살 곳: 매입 시세가 buy_max % 이하인 품목(파랑, "살"). 고른 품목과, buy_auto 면 값진 품목(IsValuable)
   한 도시에 city_max 개까지 쓰고 넘으면 "+n". 3시간이 넘은 값은 흐리게 쓴다
 키(KeyFunction.price_peek, 기본 스페이스)를 누르는 동안은 도시 이름 대신 아는 시세를 모두 보인다.
 왼쪽 창의 "세계" 화면은 window/board_window.cs.
 기본값(110%, 5등, 80%, 도시마다 2개)은 실제 도시 자리로 시뮬레이션해 정했다(docs/data-design.md).
 temp\watch_items.txt: "문화권<탭>품목…", "#buy<탭>품목…", "#opt<탭>이름=값…", "#off"(지도 표시 끔).

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using directx;
using Utility;

namespace gvtrademap_cs
{
	public class watch_prices
	{
		public const int	MAX_ITEMS	= 5;		// 팔 품목(문화권마다)
		public const int	MAX_BUYS	= 20;		// 살 품목
		private const float	SCALE_LABEL	= 0.6f;		// 이 배율부터 지도에 쓴다

		// 표시 방법
		public class options
		{
			public int	sell_min	= 110;		// 팔 곳: 이 % 이상
			public int	sell_rank	= 5;		// 팔 곳: 문화권마다 이 등수까지
			public int	buy_on		= 1;		// 살 곳을 보이는가
			public int	buy_auto	= 1;		// 값진 품목을 저절로 넣는가
			public int	buy_value	= 3400;		// 값진 품목의 기본 가격(금이 3,462)
			public int	buy_max		= 80;		// 살 곳: 이 % 이하
			public int	city_max	= 2;		// 지도에서 한 도시에 쓰는 수
			public int	show_old	= 1;		// 3시간이 넘은 값도 쓰는가
			public options Clone(){	return (options)MemberwiseClone();	}
			internal string Pack()
			{
				StringBuilder	sb	= new StringBuilder("#opt");
				foreach(System.Reflection.FieldInfo f in typeof(options).GetFields())	sb.Append('\t').Append(f.Name).Append('=').Append(f.GetValue(this));
				return sb.ToString();
			}
			internal void Unpack(string line)
			{
				foreach(string s in line.Split('\t')){
					int		at	= s.IndexOf('='), v;
					if((at <= 0) || !int.TryParse(s.Substring(at + 1), out v))	continue;
					System.Reflection.FieldInfo	f	= typeof(options).GetField(s.Substring(0, at));
					if(f != null)	f.SetValue(this, v);
				}
			}
		}
		public options	Opt	= new options();

		// 지도에 쓰는 한 토막
		private struct part
		{
			public string	name;
			public string	value;
			public bool		is_sell;
			public bool		is_old;
			public int		percent;
		}
		private class label
		{
			public GvoWorldInfo.Info	info;
			public List<part>			parts	= new List<part>();
			public int					more;
		}
		// 싸게 살 곳의 줄
		public class row
		{
			public GvoWorldInfo.Info		info;
			public market_price.entry		e;			// 살 곳
		}

		private gvt_lib			m_lib;
		private GvoDatabase		m_db;
		private string			m_file;
		private bool			m_is_show	= true;
		private Dictionary<int, List<string>>	m_items	= new Dictionary<int, List<string>>();
		private List<string>	m_buys		= new List<string>();
		private Dictionary<GvoWorldInfo.Info, label>	m_labels	= new Dictionary<GvoWorldInfo.Info, label>();
		private Dictionary<GvoWorldInfo.Info, label>	m_peeks		= new Dictionary<GvoWorldInfo.Info, label>();
		private List<row>		m_buy_rows	= new List<row>();
		private Dictionary<string, bool>	m_valuable;
		private DateTime		m_built		= DateTime.MinValue;
		private string			m_signature	= "";

		// 지도에 쓸 도시나 글이 달라졌을 때(이름 자리를 다시 정하게)
		public Action			Changed;

		// 설정 창(범례)에서 켜고 끄기 위한 것
		static public watch_prices	Instance;
		public GvoDatabase Db{	get{	return m_db;	}}

		public bool IsShow{		get{	return m_is_show;	}}
		public bool HasItems{	get{	return m_items.Count > 0;	}}
		public int Serial{		get;	private set;	}

		public watch_prices(gvt_lib lib, GvoDatabase db, string file)
		{
			m_lib	= lib;
			m_db	= db;
			m_file	= file;
			Instance	= this;
			load();
		}

		public List<string> GetItems(int culture)
		{
			List<string>	list;
			return m_items.TryGetValue(culture, out list)? new List<string>(list): new List<string>();
		}
		public void SetItems(int culture, List<string> items)
		{
			List<string>	list	= new List<string>();
			foreach(string i in items){
				string	n	= (i ?? "").Trim();
				if((n == "") || list.Contains(n) || (list.Count >= MAX_ITEMS))	continue;
				list.Add(n);
			}
			if(list.Count == 0)	m_items.Remove(culture);
			else				m_items[culture]	= list;
		}
		public void SetShow(bool is_show){	m_is_show	= is_show;	}
		// 설정을 바꾼 뒤에 부른다
		public void Apply()
		{
			save();
			m_valuable	= null;
			rebuild();
			m_lib.device.SetMustDrawFlag();
		}
		// 그 문화권의 관심 품목에 넣거나 뺀다. 넣었으면 true, 가득 차서 못 넣었으면 null
		public bool? Toggle(int culture, string item)
		{
			List<string>	list	= GetItems(culture);
			bool?			res;
			if(list.Remove(item))	res	= false;
			else if(list.Count >= MAX_ITEMS)	return null;
			else{	list.Add(item);	res	= true;	}
			SetItems(culture, list);
			Apply();
			return res;
		}
		public List<string> GetBuys(){	return new List<string>(m_buys);	}
		public void SetBuys(List<string> items)
		{
			m_buys.Clear();
			foreach(string n in items)	if((n != "") && !m_buys.Contains(n) && (m_buys.Count < MAX_BUYS))	m_buys.Add(n);
		}
		// 살 품목에 넣거나 뺀다. 넣었으면 true, 가득 차서 못 넣었으면 null
		public bool? ToggleBuy(string item)
		{
			bool?	res	= false;
			if(!m_buys.Remove(item)){
				if(m_buys.Count >= MAX_BUYS)	return null;
				m_buys.Add(item);
				res	= true;
			}
			Apply();
			return res;
		}
		public bool ContainsBuy(string item){	return m_buys.Contains(item);	}
		public bool Contains(int culture, string item)
		{
			List<string>	list;
			return m_items.TryGetValue(culture, out list) && list.Contains(item);
		}

		private void load()
		{
			try{
				if(!File.Exists(m_file))	return;
				foreach(string line in File.ReadAllLines(m_file, Encoding.UTF8)){
					if(line == "#off"){	m_is_show	= false;	continue;	}
					if(line.StartsWith("#opt\t")){	Opt.Unpack(line);	continue;	}
					string[]		c	= line.Split('\t');
					List<string>	list	= new List<string>(c);
					list.RemoveAt(0);
					int			culture;
					if(c[0] == "#buy")	SetBuys(list);
					else if((c.Length >= 2) && int.TryParse(c[0], out culture))	SetItems(culture, list);
				}
			}catch{
			}
		}
		private void save()
		{
			try{
				List<string>	lines	= new List<string>();
				if(!m_is_show)	lines.Add("#off");
				lines.Add(Opt.Pack());
				if(m_buys.Count > 0)	lines.Add("#buy\t" + String.Join("\t", m_buys.ToArray()));
				foreach(KeyValuePair<int, List<string>> kv in m_items){
					lines.Add(kv.Key.ToString() + "\t" + String.Join("\t", kv.Value.ToArray()));
				}
				Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(m_file)));
				File.WriteAllLines(m_file, lines.ToArray(), Encoding.UTF8);
			}catch{
			}
		}

		/*-------------------------------------------------------------------------
		 값진 품목: 메모리얼 앨범의 "명산품" 앨범에 드는 교역품과, 기본 가격(파는 도시들의 가운데 값)이 buy_value 이상인 교역품
		 (게임의 명산품 표시 자료는 없어서 앨범으로 어림한다. 남만무역에 들고 가는 품목은 자료가 없어 넣지 않았다)
		---------------------------------------------------------------------------*/
		public Dictionary<string, bool> GetValuable(int value)
		{
			Dictionary<string, bool>	res	= new Dictionary<string, bool>(), album	= new Dictionary<string, bool>();
			foreach(game_info.category c in m_db.GameInfo.categories){
				if(c.name != "메모리얼 앨범")	continue;
				foreach(game_info.point p in c.points)	if((p.group ?? "").Contains("명산품"))	album[p.name]	= true;
			}
			Dictionary<string, List<int>>	price	= new Dictionary<string, List<int>>();
			foreach(GvoWorldInfo.Info i in m_db.World.Cities){
				int	count	= i.GetCount(GvoWorldInfo.Info.GroupIndex._0);
				for(int n=0; n<count; n++){
					GvoWorldInfo.Info.Group.Data	d	= i.GetData(GvoWorldInfo.Info.GroupIndex._0, n);
					if(d == null)	continue;
					List<int>	list;
					if(!price.TryGetValue(d.Name, out list))	price[d.Name]	= list	= new List<int>();
					if(d.BasePrice > 0)	list.Add(d.BasePrice);
				}
			}
			foreach(KeyValuePair<string, List<int>> kv in price){
				kv.Value.Sort();
				if(album.ContainsKey(kv.Key) || ((kv.Value.Count > 0) && (kv.Value[kv.Value.Count / 2] >= value)))	res[kv.Key]	= true;
			}
			return res;
		}
		/// <summary>사용자가 살 품목이나 어느 문화권의 팔 품목으로 골랐다</summary>
		public bool IsPicked(string item)
		{
			if(m_buys.Contains(item))	return true;
			foreach(List<string> x in m_items.Values)	if(x.Contains(item))	return true;
			return false;
		}
		/// <summary>그 도시의 교역소에서 파는 품목인가</summary>
		public bool IsSoldAt(string city, string item)
		{
			GvoWorldInfo.Info	info	= m_db.World.FindInfo(city);
			if(info == null)	return false;
			int	count	= info.GetCount(GvoWorldInfo.Info.GroupIndex._0);
			for(int n=0; n<count; n++){
				GvoWorldInfo.Info.Group.Data	d	= info.GetData(GvoWorldInfo.Info.GroupIndex._0, n);
				if((d != null) && (d.Name == item))	return true;
			}
			return false;
		}
		/// <summary>지금 교역 창에서 본 값이 살 만한가(팔 만한가). 기준은 설정 창의 "세계 화면·시세"와 같다(사용자 요청 2027-01-01).
		/// 팔 것은 sell_min 이상이면서 그 도시에서 팔지 않는 것(사용자 지적 2027-01-01: 거기서 사는 물건은 %가 높아도 반값이다). 살 것은 buy_max 이하이면서, 고른 품목·값진 품목이거나 다른 도시에서 sell_min 이상에 팔리는 것</summary>
		public bool IsGood(market_price prices, string city, string item, bool is_sell, int percent, out string where)
		{
			where	= "";
			if(percent <= 0)	return false;
			if(is_sell)			return (percent >= Opt.sell_min) && !IsSoldAt(city, item);
			if(percent > Opt.buy_max)	return false;
			market_price.entry	best	= null;
			foreach(market_price.entry e in prices.GetItem(item)){
				if(!e.is_sell || (e.city == city) || IsSoldAt(e.city, item) || (e.percent < Opt.sell_min) || (e.IsOld && (Opt.show_old == 0)))	continue;
				if((best == null) || (e.percent > best.percent))	best	= e;
			}
			if(best != null)	where	= best.city + " " + best.percent.ToString() + "%";
			return (best != null) || IsPicked(item) || is_buy_item(item);
		}
		private bool is_buy_item(string item)
		{
			if(Opt.buy_on == 0)	return false;
			if(m_buys.Contains(item))	return true;
			if(Opt.buy_auto == 0)	return false;
			if(m_valuable == null)	m_valuable	= GetValuable(Opt.buy_value);
			return m_valuable.ContainsKey(item);
		}

		/*-------------------------------------------------------------------------
		 보일 것을 다시 모은다(시세가 새로 들어오므로 몇 초마다)
		---------------------------------------------------------------------------*/
		private void rebuild()
		{
			m_built	= DateTime.Now;
			m_labels.Clear();
			m_peeks.Clear();
			m_buy_rows.Clear();
			Dictionary<int, List<market_price.entry>[]>	ranks	= new Dictionary<int, List<market_price.entry>[]>();
			Dictionary<string, GvoWorldInfo.Info>	infos	= new Dictionary<string, GvoWorldInfo.Info>();
			foreach(GvoWorldInfo.Info info in m_db.World.Cities){
				infos[info.Name]	= info;
				int				culture	= (int)info.CulturalSphere;
				List<string>	items;
				m_items.TryGetValue(culture, out items);
				foreach(market_price.entry e in m_db.MarketPrice.Get(info.Name)){
					if((e.percent <= 0) || (e.IsOld && (Opt.show_old == 0)))	continue;
					if(!e.is_sell){
						if(!is_buy_item(e.item))	continue;
						// 비싼 매입 시세는 쓸모가 없어 키를 눌러도 내지 않는다
						if(e.percent <= Math.Max(95, Opt.buy_max))	add_part(m_peeks, info, e);
						if(e.percent > Opt.buy_max)	continue;
						add_part(m_labels, info, e);
						row		b	= new row();
						b.info	= info;
						b.e		= e;
						m_buy_rows.Add(b);
						continue;
					}
					int		index	= (items != null)? items.IndexOf(e.item): -1;
					if(index < 0)	continue;
					add_part(m_peeks, info, e);
					List<market_price.entry>[]	rank;
					if(!ranks.TryGetValue(culture, out rank))	ranks[culture]	= rank	= new List<market_price.entry>[MAX_ITEMS];
					if(rank[index] == null)	rank[index]	= new List<market_price.entry>();
					if(e.percent >= Opt.sell_min)	rank[index].Add(e);
				}
			}
			foreach(List<market_price.entry>[] rank in ranks.Values){
				foreach(List<market_price.entry> list in rank){
					if(list == null)	continue;
					// 같은 값이면 새 것이 먼저
					list.Sort(delegate(market_price.entry a, market_price.entry b){	return (a.percent != b.percent)? b.percent.CompareTo(a.percent): b.time.CompareTo(a.time);	});
					for(int i=0; (i<list.Count) && (i<Opt.sell_rank); i++)	add_part(m_labels, infos[list[i].city], list[i]);
				}
			}
			m_buy_rows.Sort(delegate(row a, row b){	return (a.e.percent != b.e.percent)? a.e.percent.CompareTo(b.e.percent): String.Compare(a.e.item, b.e.item);	});
			StringBuilder	sig	= new StringBuilder();
			finish(m_labels, Opt.city_max, sig);
			finish(m_peeks, 3, sig);
			if(!m_is_show)	sig.Append("off");
			Serial++;
			if(sig.ToString() != m_signature){
				m_signature	= sig.ToString();
				m_peek_pos	= null;
				if(Changed != null)	Changed();
				m_lib.device.SetMustDrawFlag();
			}
		}
		static private void add_part(Dictionary<GvoWorldInfo.Info, label> list, GvoWorldInfo.Info info, market_price.entry e)
		{
			label	l;
			if(!list.TryGetValue(info, out l)){
				list[info]	= l	= new label();
				l.info	= info;
			}
			part	p	= new part();
			p.name		= (e.is_sell? "": "살 ") + ((e.item.Length > 6)? e.item.Substring(0, 5) + "…": e.item);
			p.value		= e.percent.ToString();
			p.is_sell	= e.is_sell;
			p.is_old	= e.IsOld;
			p.percent	= e.percent;
			l.parts.Add(p);
		}
		// 100% 에서 많이 벗어난 것부터 max 개만 남긴다
		static private void finish(Dictionary<GvoWorldInfo.Info, label> list, int max, StringBuilder sig)
		{
			foreach(label l in list.Values){
				l.parts.Sort(delegate(part a, part b){
					int	c	= Math.Abs(b.percent - 100).CompareTo(Math.Abs(a.percent - 100));
					return (c != 0)? c: String.Compare(a.name, b.name);
				});
				if(l.parts.Count > max){
					l.more	= l.parts.Count - max;
					l.parts.RemoveRange(max, l.more);
				}
				sig.Append(l.info.Name);
				foreach(part p in l.parts)	sig.Append(p.name).Append(p.value).Append(p.is_old? '-': '+');
				sig.Append(l.more).Append('|');
			}
			sig.Append('/');
		}
		private void check_rebuild()
		{
			if((DateTime.Now - m_built).TotalSeconds > 5)	rebuild();
		}

		/*-------------------------------------------------------------------------
		 세계 화면이 쓰는 표
		---------------------------------------------------------------------------*/
		public List<row> GetBuyRows(){	check_rebuild();	return m_buy_rows;	}
		// 세계 화면의 팔 곳: 문화권마다 고른 품목을 그 문화권 도시에서 파는 시세 전부(고르고 줄 세우는 것은 board_window 가 한다)
		public List<market_price.entry> GetWorldSells()
		{
			List<market_price.entry>	res	= new List<market_price.entry>();
			foreach(KeyValuePair<int, List<string>> kv in m_items){
				foreach(string n in kv.Value){
					foreach(market_price.entry e in m_db.MarketPrice.GetItem(n)){
						if(!e.is_sell || (e.percent <= 0) || (e.IsOld && (Opt.show_old == 0)))	continue;
						GvoWorldInfo.Info	info	= m_db.World.FindInfo(e.city);
						if((info != null) && ((int)info.CulturalSphere == kv.Key))	res.Add(e);
					}
				}
			}
			return res;
		}

		/*-------------------------------------------------------------------------
		 글의 크기(화면 픽셀). 쓰지 않는 도시는 빈 크기
		---------------------------------------------------------------------------*/
		private int text_width(string s){	return m_lib.device.MeasureText(font_type.ui, s, Color.Black).Width;	}
		private int gap{	get{	return (int)Math.Round(5 * Useful.GetDpiRatio());	}}
		private SizeF get_size(label l)
		{
			int	w	= 2;
			foreach(part p in l.parts)	w	+= text_width(p.name) + text_width(p.value) + gap + gap / 2;
			if(l.more > 0)	w	+= text_width("+" + l.more.ToString());
			else			w	-= gap;
			return new SizeF(w, m_lib.device.MeasureText(font_type.ui, "가", Color.Black).Height);
		}
		public SizeF GetLabelSize(GvoWorldInfo.Info info, float scale)
		{
			label	l;
			if(!m_is_show || (scale < SCALE_LABEL) || !m_labels.TryGetValue(info, out l))	return SizeF.Empty;
			return get_size(l);
		}

		/*-------------------------------------------------------------------------
		 키를 누르는 동안 이름 대신 시세를 보인다
		---------------------------------------------------------------------------*/
		[DllImport("user32.dll")]
		static private extern short GetAsyncKeyState(int key);
		private Keys	m_peek_key	= Keys.None;
		private bool	m_is_peek;
		private int		m_peek_serial	= -1;
		private Dictionary<GvoWorldInfo.Info, Vector2>	m_peek_pos;
		public bool IsPeek{	get{	return m_is_peek;	}}
		// key 가 None 이면 떼지 않은 것으로 친다(화면 확인용)
		public void StartPeek(Keys key)
		{
			m_peek_key	= key;
			if(m_is_peek)	return;
			m_is_peek	= true;
			m_lib.device.SetMustDrawFlag();
		}
		// 매 프레임 부른다
		public void Update()
		{
			check_rebuild();
			if(m_is_peek && (m_peek_key != Keys.None) && ((GetAsyncKeyState((int)m_peek_key) & 0x8000) == 0)){
				m_is_peek	= false;
				m_lib.device.SetMustDrawFlag();
			}
			if(m_db.World.DrawNames != null)	m_db.World.DrawNames.IsHideNames	= m_is_peek;
		}
		public bool HasPeek{	get{	return m_peeks.Count > 0;	}}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		private Dictionary<GvoWorldInfo.Info, label>	m_draw_list;
		private Dictionary<GvoWorldInfo.Info, Vector2>	m_draw_pos;
		private bool prepare()
		{
			draw_infonames	names	= m_db.World.DrawNames;
			if(names == null)	return false;
			if(m_is_peek){
				if((m_peek_pos == null) || (m_peek_serial != names.PlaceSerial)){
					m_peek_serial	= names.PlaceSerial;
					// 많이 벗어난 도시부터 자리를 잡는다
					List<label>	order	= new List<label>(m_peeks.Values);
					order.Sort(delegate(label a, label b){	return Math.Abs(b.parts[0].percent - 100).CompareTo(Math.Abs(a.parts[0].percent - 100));	});
					List<KeyValuePair<GvoWorldInfo.Info, SizeF>>	sizes	= new List<KeyValuePair<GvoWorldInfo.Info, SizeF>>();
					foreach(label l in order)	sizes.Add(new KeyValuePair<GvoWorldInfo.Info, SizeF>(l.info, get_size(l)));
					m_peek_pos	= names.PlaceLabels(sizes);
				}
				m_draw_list	= m_peeks;
				m_draw_pos	= m_peek_pos;
				return true;
			}
			if(!m_is_show || (m_lib.loop_image.ImageScale < SCALE_LABEL))	return false;
			m_draw_list	= m_labels;
			m_draw_pos	= names.PricePos;
			return m_draw_pos.Count > 0;
		}
		public void Draw()
		{
			if(!prepare())	return;
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 300f / Math.Max(0.1f, m_lib.loop_image.ImageScale));
		}
		private void draw_proc(Vector2 offset, LoopXImage image)
		{
			Vector2	screen	= m_lib.device.client_size;
			foreach(KeyValuePair<GvoWorldInfo.Info, Vector2> kv in m_draw_pos){
				label	l;
				if(!m_draw_list.TryGetValue(kv.Key, out l))	continue;
				Vector2	p	= image.GlobalPos2LocalPos(new Vector2(l.info.position.X, l.info.position.Y), offset);
				int		x	= (int)Math.Floor(p.X + kv.Value.X) + 1, y	= (int)Math.Floor(p.Y + kv.Value.Y);
				if((x > screen.X) || (x < -400) || (y > screen.Y) || (y < -40))	continue;
				foreach(part t in l.parts){
					Color	c	= t.is_sell? Color.FromArgb(190, 20, 20): Color.FromArgb(10, 70, 175);
					draw_text(t.name, x, y, t.is_old? Color.FromArgb(120, 120, 120): Color.FromArgb(25, 25, 25));
					x	+= text_width(t.name) + gap / 2;
					draw_text(t.value, x, y, t.is_old? Color.FromArgb((c.R + 170) / 2, (c.G + 170) / 2, (c.B + 170) / 2): c);
					x	+= text_width(t.value) + gap;
				}
				if(l.more > 0)	draw_text("+" + l.more.ToString(), x, y, Color.FromArgb(90, 90, 90));
			}
		}
		// 지도의 이름처럼 흰 테두리를 두른다
		private void draw_text(string s, int x, int y, Color c)
		{
			for(int dy=-1; dy<=1; dy++){
				for(int dx=-1; dx<=1; dx++){
					if((dx != 0) || (dy != 0))	m_lib.device.DrawText(font_type.ui, s, x + dx, y + dy, Color.White);
				}
			}
			m_lib.device.DrawText(font_type.ui, s, x, y, c);
		}

		/*-------------------------------------------------------------------------
		 글 위의 툴팁. 그 도시의 아는 시세를 모두 적는다
		---------------------------------------------------------------------------*/
		public string GetToolTipString(Point pos)
		{
			if(!prepare())	return null;
			foreach(KeyValuePair<GvoWorldInfo.Info, Vector2> kv in m_draw_pos){
				label	l;
				if(!m_draw_list.TryGetValue(kv.Key, out l))	continue;
				Vector2	p	= m_lib.loop_image.AjustLocalPos(m_lib.loop_image.GlobalPos2LocalPos(new Vector2(l.info.position.X, l.info.position.Y)));
				if(!new RectangleF(new PointF(p.X + kv.Value.X, p.Y + kv.Value.Y), get_size(l)).Contains(pos))	continue;
				return GetCityTip(l.info);
			}
			return null;
		}
		public string GetCityTip(GvoWorldInfo.Info info)
		{
			List<string>	items	= GetItems((int)info.CulturalSphere);
			StringBuilder	sb	= new StringBuilder(info.Name + "  (" + GvoWorldInfo.GetCulturalSphereString(info.CulturalSphere) + ", " + info.CountryStr + ")");
			foreach(market_price.entry e in m_db.MarketPrice.Get(info.Name)){
				if(e.is_sell? !items.Contains(e.item): !is_buy_item(e.item))	continue;
				sb.Append("\n").Append(TipLine(e));
			}
			return sb.ToString();
		}
		static public string TipLine(market_price.entry e)
		{
			return (e.is_sell? "팔 때  ": "살 때  ") + e.item + "  " + e.PercentText + "  " + e.PriceText + "  (" + e.ElapsedText + (e.IsOld? ", 오래됨": "") + ")";
		}
	}
}
