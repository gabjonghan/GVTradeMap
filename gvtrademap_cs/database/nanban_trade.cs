/*-------------------------------------------------------------------------

 남만무역(사용자 요청 2026-12-30. 세계 화면의 "남만무역" 탭)
 자료는 world/nanban.xml(tools/make_nanban.py): 도시 상태가 쳐주는 분류, 가져갈 것, 바꿔 올 것과 매각가
 도시의 상태(가뭄, 호경기 …)는 사용자가 골라 적는다. temp\nanban.txt 에 "도시<탭>상태<탭>시각"

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace gvtrademap_cs
{
	public class nanban_trade
	{
		public class state
		{
			public string	name, stock;
			public string[]	stock_types, good;		// "*" 는 모두
			public bool IsBad{	get{	return good.Length == 0;	}}
			public bool IsAll{	get{	return Array.IndexOf(good, "*") >= 0;	}}
			static public string TypesText(string[] types){	return (types.Length == 0)? "없음": (types[0] == "*")? "모든 분류": String.Join(", ", types);	}
			public string Text{	get{	return name + ": " + TypesText(stock_types) + " 재고 " + stock + "\n쳐주는 분류: " + TypesText(good);	}}
		}
		public class city
		{
			public string	name;
			public int		trust;
			public string[]	full;			// 평소에 재고가 높은 분류
			public List<pick>	picks	= new List<pick>();
		}
		public class pick			// 도시의 상태마다 가져갈 것
		{
			public string	state, name, place, gain, to;		// place 가 비었으면 생산
		}
		public class sell
		{
			public string	culture;
			public int		price;		// 0 은 값을 모름
			public bool		is_good;	// 우대하는 곳(서안의 특선품만 적혀 있다)
		}
		public class gain
		{
			public string	name, city = "";
			public int		trust;
			public List<sell>	sells	= new List<sell>();		// 비싼 것부터
		}
		public class region
		{
			public string	name;
			public List<city>	cities	= new List<city>();
			public List<string>	brings	= new List<string>();
			public Dictionary<string, int>	ratios	= new Dictionary<string, int>();		// 100개를 줄 때 받는 수
			public List<gain>	gains	= new List<gain>();
			public bool HasTrade{	get{	return brings.Count > 0;	}}		// 도시 상태를 보고 교역품을 가져가 바꾸는 곳(서안은 아니다)
		}
		private class mark
		{
			public string	name;
			public DateTime	time;
		}
		// 도시·분류의 재고. 무역 상인의 그래프 높이(%)이고 게임에 숫자는 나오지 않는다
		public class stock
		{
			public string	city, type;
			public int[]	points;			// 옛것부터 11개. 마지막이 지금
			public DateTime	time;
			public List<KeyValuePair<DateTime, int>>	history	= new List<KeyValuePair<DateTime, int>>();	// 앞서 본 값(옛것부터)
			public const int	HISTORY_MAX	= 12;
			public int Percent{	get{	return points[points.Length - 1];	}}
			// 그래프의 끝이 오르는 중이면 +, 내리는 중이면 -
			public int Slope{	get{	return points[points.Length - 1] - points[points.Length - 2];	}}
			// 앞서 본 값과의 차이. 처음 본 것이면 0
			public int Change{	get{	return (history.Count > 0)? Percent - history[history.Count - 1].Value: 0;	}}
			public double ChangeHours{	get{	return (history.Count > 0)? (time - history[history.Count - 1].Key).TotalHours: 0;	}}
			public string Level{	get{	return (Percent < 20)? "바닥": (Percent < 40)? "낮음": (Percent < 60)? "보통": "높음";	}}
		}
		private Dictionary<string, stock>	m_stocks	= new Dictionary<string, stock>();
		private const string	TIME_FORMAT	= "yyyy-MM-dd HH:mm";
		private string stock_file{	get{	return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(m_fname)), def.NANBAN_STOCK_FNAME);	}}
		public stock GetStock(string city, string type)
		{
			stock	s;
			return m_stocks.TryGetValue(city + "\t" + type, out s)? s: null;
		}
		public List<stock> GetStocks(string city)
		{
			List<stock>	list	= new List<stock>();
			foreach(stock s in m_stocks.Values){
				if(s.city == city)	list.Add(s);
			}
			return list;
		}
		public stock SetStock(string city, string type, int[] points)
		{
			stock	s	= GetStock(city, type);
			if(s == null){
				s		= new stock();
				s.city	= city;
				s.type	= type;
				m_stocks[city + "\t" + type]	= s;
			}else if(s.Percent != points[points.Length - 1]){
				s.history.Add(new KeyValuePair<DateTime, int>(s.time, s.Percent));
				if(s.history.Count > stock.HISTORY_MAX)	s.history.RemoveAt(0);
			}
			s.points	= points;
			s.time		= DateTime.Now;
			save_stocks();
			return s;
		}
		private void save_stocks()
		{
			try{
				StringBuilder	sb	= new StringBuilder();
				foreach(stock s in m_stocks.Values){
					List<string>	h	= new List<string>();
					foreach(KeyValuePair<DateTime, int> kv in s.history)	h.Add(kv.Key.ToString(TIME_FORMAT, CultureInfo.InvariantCulture) + "=" + kv.Value.ToString());
					sb.Append(s.city).Append('\t').Append(s.type).Append('\t').Append(s.time.ToString(TIME_FORMAT, CultureInfo.InvariantCulture)).Append('\t')
						.Append(String.Join(",", s.points)).Append('\t').Append(String.Join(";", h.ToArray())).Append("\r\n");
				}
				File.WriteAllText(stock_file, sb.ToString(), Encoding.UTF8);
			}catch{
			}
		}
		private void load_stocks()
		{
			try{
				if(!File.Exists(stock_file))	return;
				foreach(string l in File.ReadAllLines(stock_file, Encoding.UTF8)){
					string[]	a	= l.Split('\t');
					stock		s	= new stock();
					if((a.Length < 5) || !DateTime.TryParseExact(a[2], TIME_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None, out s.time))	continue;
					s.city		= a[0];
					s.type		= a[1];
					s.points	= Array.ConvertAll(a[3].Split(','), delegate(string p){	int n;	return int.TryParse(p, out n)? n: 0;	});
					if(s.points.Length < 2)	continue;
					foreach(string h in a[4].Split(';')){
						string[]	kv	= h.Split('=');
						DateTime	t;
						int			n;
						if((kv.Length == 2) && DateTime.TryParseExact(kv[0], TIME_FORMAT, CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && int.TryParse(kv[1], out n))
							s.history.Add(new KeyValuePair<DateTime, int>(t, n));
					}
					m_stocks[s.city + "\t" + s.type]	= s;
				}
			}catch{
			}
		}
		public List<state>	States	= new List<state>();
		public List<region>	Regions	= new List<region>();
		public List<string>	Near	= new List<string>();
		private Dictionary<string, int>		m_values	= new Dictionary<string, int>();
		private Dictionary<string, mark>	m_marks		= new Dictionary<string, mark>();
		private string	m_fname	= "";

		static private string[] split(string s){	return s.Split(new char[]{ ' ' }, StringSplitOptions.RemoveEmptyEntries);	}
		static private int number(XmlElement e, string name)
		{
			int	n;
			return int.TryParse(e.GetAttribute(name), out n)? n: 0;
		}
		public void Load(string data, string fname)
		{
			m_fname	= fname;
			try{
				XmlDocument	doc	= new XmlDocument();
				doc.Load(data);
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("state")){
					state	s	= new state();
					s.name		= e.GetAttribute("name");
					s.stock		= e.GetAttribute("stock");
					// 분류 이름에는 띄어쓰기가 없다
					s.stock_types	= split(e.GetAttribute("stock_types"));
					s.good		= split(e.GetAttribute("good"));
					States.Add(s);
				}
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("value"))	m_values[e.GetAttribute("name")]	= number(e, "value");
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("near"))	Near.Add(e.GetAttribute("name"));
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("region")){
					region	r	= new region();
					r.name		= e.GetAttribute("name");
					foreach(XmlElement c in e.GetElementsByTagName("city")){
						city	x	= new city();
						x.name		= c.GetAttribute("name");
						x.trust		= number(c, "trust");
						x.full		= split(c.GetAttribute("full"));
						foreach(XmlElement k in c.GetElementsByTagName("pick")){
							pick	y	= new pick();
							y.state		= k.GetAttribute("state");
							y.name		= k.GetAttribute("name");
							y.place		= k.GetAttribute("place");
							y.gain		= k.GetAttribute("gain");
							y.to		= k.GetAttribute("to");
							x.picks.Add(y);
						}
						r.cities.Add(x);
					}
					foreach(XmlElement b in e.GetElementsByTagName("ratio"))	r.ratios[b.GetAttribute("name")]	= number(b, "value");
					foreach(XmlElement b in e.GetElementsByTagName("bring"))	r.brings.Add(b.GetAttribute("name"));
					foreach(XmlElement g in e.GetElementsByTagName("gain")){
						gain	x	= new gain();
						x.name		= g.GetAttribute("name");
						x.city		= g.GetAttribute("city");
						x.trust		= number(g, "trust");
						foreach(XmlElement c in g.GetElementsByTagName("sell")){
							sell	y	= new sell();
							y.culture	= c.GetAttribute("culture");
							y.price		= number(c, "price");
							y.is_good	= c.GetAttribute("good") == "1";
							x.sells.Add(y);
						}
						if(x.sells.Count > 0)	r.gains.Add(x);
					}
					r.gains.Sort(delegate(gain a, gain b){	return b.sells[0].price.CompareTo(a.sells[0].price);	});
					Regions.Add(r);
				}
			}catch{
				// 자료가 없으면 탭이 빈 채로 나온다
			}
			load_stocks();
			try{
				if(!File.Exists(fname))	return;
				foreach(string l in File.ReadAllLines(fname, Encoding.UTF8)){
					string[]	a	= l.Split('\t');
					mark		m	= new mark();
					if((a.Length < 3) || !DateTime.TryParseExact(a[2], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out m.time))	continue;
					m.name		= a[1];
					m_marks[a[0]]	= m;
				}
			}catch{
			}
		}
		private void save()
		{
			try{
				StringBuilder	sb	= new StringBuilder();
				foreach(KeyValuePair<string, mark> kv in m_marks)
					sb.Append(kv.Key).Append('\t').Append(kv.Value.name).Append('\t').Append(kv.Value.time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append("\r\n");
				Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(m_fname)));
				File.WriteAllText(m_fname, sb.ToString(), Encoding.UTF8);
			}catch{
			}
		}
		// 도시의 상태. 적지 않았으면 null
		public state GetState(string city, out DateTime time)
		{
			mark	m;
			time	= DateTime.MinValue;
			if(!m_marks.TryGetValue(city, out m))	return null;
			time	= m.time;
			return States.Find(delegate(state s){	return s.name == m.name;	});
		}
		// name 이 null 이면 지운다
		public void SetState(string city, string name)
		{
			if(name == null)	m_marks.Remove(city);
			else{
				mark	m	= new mark();
				m.name		= name;
				m.time		= DateTime.Now;
				m_marks[city]	= m;
			}
			save();
		}
		// 교환할 때의 가치. 모르면 0
		public int GetValue(string item)
		{
			int	v;
			return m_values.TryGetValue(item, out v)? v: 0;
		}
	}
}
