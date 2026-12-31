/*-------------------------------------------------------------------------

 교역품 시세
 도시에서 본 매입·매각 시세를 기록한다(게임 화면 읽기, 공유로 받은 것).
 같은 도시·품목·구분은 마지막 값만 두고, 이레가 지나면 버린다.
 temp\market_price.txt 에 "도시<탭>품목<탭>구분(0 매입, 1 매각)<탭>가격<탭>%<탭>추세<탭>ticks<탭>출처" 로 저장한다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	public class market_price
	{
		private const double KEEP_HOURS = 24 * 7;		// 이레 동안 둔다(사용자 요청 2026-12-25: 하루 지난 값도 본다. 3시간 넘은 것은 흐리게 보이고 필터로 감춘다)
		private const double MINE_FIRST_MINUTES = 30;
		public enum trend { unknown, up, flat, down }

		public class entry
		{
			public string	city;
			public string	item;
			public bool		is_sell;		// 매각(내가 파는 값)이면 true
			public int		price;			// 0 이면 모름
			public int		percent;		// 0 이면 모름
			public trend	tr;
			public string	grade	= "";	// 희귀 교역품은 % 대신 가격의 정도를 말로 보인다("보통가", "염가")
			public DateTime	time;
			public string	source	= "";	// "" 내가 읽음, 그 밖에는 공유(올린 사람의 ID)
			public string	country	= "";	// 가격을 본 사람의 나라(관세가 나라마다 달라서 가격은 같은 나라끼리만 맞는다)

			public string KindText{		get{	return is_sell? "매각": "매입";	}}
			public string PriceText{	get{	return (price > 0)? price.ToString("#,0"): "";	}}
			// "108상", "90하"(게임의 오름·내림 화살표), 추세를 모르면 "108%"
			public string PercentText{
				get{
					string	s	= (percent > 0)? percent.ToString() + "%": (grade != "")? grade: (price > 0)? "보통가": "";		// 말을 적기 전의 기록은 모두 보통가다
					switch(tr){
					case trend.up:		return s.TrimEnd('%') + "상";
					case trend.down:	return s.TrimEnd('%') + "하";
					case trend.flat:	return s.TrimEnd('%') + "-";
					}
					return s;
				}
			}
			// 바뀌기 전의 값들(옛것부터, HISTORY_MAX 개까지). "시각틱:가격:%:추이:올린 사람"(올린 사람이 비었으면 내가 읽은 값)
			public List<string>	history	= new List<string>();
			public const int	HISTORY_MAX	= 12;
			public string ToHistory()
			{
				return time.Ticks.ToString() + ":" + price.ToString() + ":" + percent.ToString() + ":" + ((int)tr).ToString() + ":" + source + ":" + grade;
			}
			// 내역의 한 줄을 값으로. 틀린 줄이면 null
			private entry from_history(string h)
			{
				string[]	p	= h.Split(':');
				long	ticks;
				int		pr, pc, t;
				if((p.Length < 4) || !long.TryParse(p[0], out ticks) || !int.TryParse(p[1], out pr) || !int.TryParse(p[2], out pc) || !int.TryParse(p[3], out t))	return null;
				entry	old	= new entry();
				old.city	= city;	old.item	= item;	old.is_sell	= is_sell;	old.country	= country;
				old.price	= pr;	old.percent	= pc;	old.tr	= (trend)Math.Max(0, Math.Min((int)trend.down, t));
				old.time	= new DateTime(ticks);
				old.source	= (p.Length > 4)? p[4]: "";
				old.grade	= (p.Length > 5)? p[5]: "";
				old.history	= history;
				return old;
			}
			// 내가 읽은 값 가운데 가장 새것(지금 값이 공유받은 것이면 내역에서 찾는다). 없으면 null
			public entry LatestMine()
			{
				if(source == "")	return this;
				for(int i=history.Count-1; i>=0; i--){
					entry	old	= from_history(history[i]);
					if((old != null) && (old.source == ""))	return old;
				}
				return null;
			}
			// 변한 내역을 줄마다 적는다(옛것부터, 마지막 줄이 지금 값). 내역이 없으면 ""
			public string HistoryText{
				get{
					if(history.Count <= 0)	return "";
					string	r	= "";
					foreach(string h in history){
						entry	old	= from_history(h);
						if(old != null)	r	+= old.history_line() + "\n";
					}
					entry	now	= new entry();
					now.price	= price;	now.percent	= percent;	now.tr	= tr;	now.time	= time;	now.source	= source;	now.grade	= grade;
					if(history.Count > 0){
						entry	last	= from_history(history[history.Count - 1]);
						if((last != null) && (last.time >= time))	return r.TrimEnd('\n');		// 내역에서 꺼낸 값이다(내역에 이미 있다)
					}
					return r + now.history_line() + "  ← 지금";
				}
			}
			private string history_line()
			{
				return time.ToString("M/d HH:mm") + "  " + PercentText + "  " + PriceText + "  " + ((source == "")? "내가 읽음": "공유: " + source);
			}
			// 게임의 화살표와 같은 쪽의 색(오름 주황, 내림 청록)
			public Color Color{
				get{
					switch(tr){
					case trend.up:		return Color.FromArgb(255, 215, 110, 20);
					case trend.down:	return Color.FromArgb(255, 0, 140, 125);
					}
					return Color.Black;
				}
			}
			public bool IsOld{			get{	return (DateTime.Now - time).TotalHours >= 3;	}}
			public string ElapsedText{
				get{
					TimeSpan	t	= DateTime.Now - time;
					if(t.TotalMinutes < 1)	return "방금";
					if(t.TotalHours < 1)	return ((int)t.TotalMinutes).ToString() + "분 전";
					if(t.TotalHours < 24)	return ((int)t.TotalHours).ToString() + "시간 전";
					return ((int)t.TotalDays).ToString() + "일 전";
				}
			}
		}

		// 공유할 때의 값: "155상 1234 에스파니아"(시세와 추세, 실제 가격, 가격을 본 사람의 나라)
		static public string ToShareValue(int price, int percent, trend tr, string country, string grade)
		{
			entry	e	= new entry();
			e.percent	= percent;	e.tr	= tr;	e.price	= price;	e.grade	= grade;
			return e.PercentText + " " + price.ToString() + " " + country;
		}
		static public bool TryParseShareValue(string value, out int price, out int percent, out trend tr, out string country, out string grade)
		{
			price	= 0;	percent	= 0;	tr	= trend.unknown;	country	= "";	grade	= "";
			string[]	s	= (value ?? "").Split(new char[]{ ' ' }, 3);
			if(s.Length < 2)	return false;
			string	p	= s[0];
			if(p.EndsWith("상"))		{	tr	= trend.up;		p	= p.Substring(0, p.Length - 1);	}
			else if(p.EndsWith("하"))	{	tr	= trend.down;	p	= p.Substring(0, p.Length - 1);	}
			else if(p.EndsWith("-"))	{	tr	= trend.flat;	p	= p.Substring(0, p.Length - 1);	}
			else if(p.EndsWith("%"))	{	p	= p.Substring(0, p.Length - 1);	}
			if(!int.TryParse(s[1], out price) || (price < 0))	return false;
			if(System.Text.RegularExpressions.Regex.IsMatch(p, "^([가-힣]{1,4}가|희귀)$") && (price > 0)){
				grade	= p;		// "염가 20300 에스파니아"
			}else if(!int.TryParse(p, out percent) || (percent <= 0) || (percent > 1000))	return false;
			if(s.Length > 2)	country	= s[2];
			return true;
		}

		private List<entry>	m_list	= new List<entry>();
		private bool		m_is_changed;

		public void Set(string city, string item, bool is_sell, int price, int percent, trend tr, DateTime time, string source)
		{
			Set(city, item, is_sell, price, percent, tr, time, source, "");
		}
		public void Set(string city, string item, bool is_sell, int price, int percent, trend tr, DateTime time, string source, string country, string grade = "")
		{
			if(String.IsNullOrEmpty(city) || String.IsNullOrEmpty(item))	return;
			entry	e	= find(city, item, is_sell);
			if(e == null){
				e	= new entry();
				e.city	= city;	e.item	= item;	e.is_sell	= is_sell;
				m_list.Add(e);
			}else{
				// 내가 본 시세가 공유받은 시세보다 먼저다. 다만 공유받은 것이 30분 넘게 더 새로우면 그것을 쓴다(사용자 요청 2026-12-25)
				bool	new_mine	= String.IsNullOrEmpty(source);
				bool	old_mine	= (e.source == "");
				if(new_mine == old_mine){
					if(e.time > time)	return;		// 같은 쪽끼리는 새 것
				}else if(new_mine){
					if((e.time - time).TotalMinutes >= MINE_FIRST_MINUTES)	return;		// 있던 공유 시세가 훨씬 새롭다
				}else{
					if((time - e.time).TotalMinutes < MINE_FIRST_MINUTES)	return;		// 내 것이 아직 쓸 만하다
				}
			}
			// 값이 바뀌었으면 앞의 값을 내역에 남긴다(사용자 요청 2026-12-25: 시세가 변한 내역)
			if(((e.price > 0) || (e.percent > 0)) && ((e.price != price) || (e.percent != percent) || (e.tr != tr) || (e.grade != grade) || (e.source != (source ?? "")))){
				e.history.Add(e.ToHistory());
				if(e.history.Count > entry.HISTORY_MAX)	e.history.RemoveAt(0);
			}
			e.price	= price;	e.percent	= percent;	e.tr	= tr;	e.time	= time;	e.source	= source ?? "";	e.country	= country ?? "";	e.grade	= grade;
			m_is_changed	= true;
		}
		// 하루 안에 본 시세. 없으면 null
		public entry Find(string city, string item, bool is_sell)
		{
			entry	e	= find(city, item, is_sell);
			if((e != null) && ((DateTime.Now - e.time).TotalHours > KEEP_HOURS))	return null;
			return e;
		}
		private entry find(string city, string item, bool is_sell)
		{
			foreach(entry e in m_list){
				if((e.city == city) && (e.item == item) && (e.is_sell == is_sell))	return e;
			}
			return null;
		}
		// 그 사람에게서 받은 시세를 모두 지운다
		public void RemoveSource(string source)
		{
			if(String.IsNullOrEmpty(source))	return;
			if(m_list.RemoveAll(delegate(entry e){	return e.source == source;	}) > 0)	m_is_changed	= true;
		}
		public void Remove(entry e)
		{
			if(m_list.Remove(e))	m_is_changed	= true;
		}
		public void Clear(string city)
		{
			if(m_list.RemoveAll(delegate(entry e){ return e.city == city; }) > 0)	m_is_changed	= true;
		}
		// 도시의 시세(매입 먼저, 그 안에서는 새 것부터)
		// 품목 하나의 시세(모든 도시)
		public List<entry> GetItem(string item)
		{
			List<entry>	list	= new List<entry>();
			foreach(entry e in m_list){
				if((e.item == item) && ((DateTime.Now - e.time).TotalHours <= KEEP_HOURS))	list.Add(e);
			}
			return list;
		}
		public List<entry> Get(string city)
		{
			List<entry>	list	= new List<entry>();
			foreach(entry e in m_list){
				if((e.city == city) && ((DateTime.Now - e.time).TotalHours <= KEEP_HOURS))	list.Add(e);
			}
			list.Sort(delegate(entry a, entry b){
				if(a.is_sell != b.is_sell)	return a.is_sell? 1: -1;
				return b.time.CompareTo(a.time);
			});
			return list;
		}
		public int Count(string city)
		{
			int	n	= 0;
			foreach(entry e in m_list){
				if((e.city == city) && ((DateTime.Now - e.time).TotalHours <= KEEP_HOURS))	n++;
			}
			return n;
		}

		public void Load(string file)
		{
			m_list.Clear();
			if(!File.Exists(file))	return;
			try{
				foreach(string line in File.ReadAllLines(file, Encoding.UTF8)){
					string[]	s	= line.Split('\t');
					if(s.Length < 7)	continue;
					int		price, percent, tr;
					long	ticks;
					if(!int.TryParse(s[3], out price) || !int.TryParse(s[4], out percent))	continue;
					if(!int.TryParse(s[5], out tr) || (tr < 0) || (tr > (int)trend.down))	continue;
					if(!long.TryParse(s[6], out ticks))	continue;
					entry	e	= new entry();
					e.city	= s[0];	e.item	= s[1];	e.is_sell	= (s[2] == "1");
					e.price	= price;	e.percent	= percent;	e.tr	= (trend)tr;
					e.time	= new DateTime(ticks);
					e.source	= (s.Length > 7)? s[7]: "";
					e.country	= (s.Length > 8)? s[8]: "";
					if((s.Length > 9) && (s[9] != ""))	e.history.AddRange(s[9].Split(';'));
					e.grade	= (s.Length > 10)? s[10]: "";
					if((DateTime.Now - e.time).TotalHours > KEEP_HOURS)	continue;
					m_list.Add(e);
				}
			}catch{
			}
		}
		public void Save(string file)
		{
			if(!m_is_changed)	return;
			try{
				List<string>	lines	= new List<string>();
				foreach(entry e in m_list){
					lines.Add(e.city + "\t" + e.item + "\t" + (e.is_sell? "1": "0") + "\t" + e.price.ToString() + "\t" + e.percent.ToString()
								+ "\t" + ((int)e.tr).ToString() + "\t" + e.time.Ticks.ToString() + "\t" + e.source + "\t" + e.country + "\t" + String.Join(";", e.history.ToArray()) + "\t" + e.grade);
				}
				File.WriteAllLines(file, lines.ToArray(), Encoding.UTF8);
				m_is_changed	= false;
			}catch{
			}
		}
	}
	/*-------------------------------------------------------------------------
	 시세로 구한 100% 가격
	 가격 자료가 없는 품목(city.xml 의 price="-1")을 구입 창에서 본 값(가격 ÷ 시세 ÷ 관세)으로 채운다(사용자 요청 2026-12-25)
	 temp\learned_price.txt 에 도시<탭>품목<탭>가격 으로 둔다
	---------------------------------------------------------------------------*/
	public class learned_price
	{
		private Dictionary<string, int>	m_list	= new Dictionary<string, int>();
		private bool	m_is_changed;

		public void Set(GvoWorldInfo.Info info, string item, int base_price)
		{
			if(!apply(info, item, base_price))	return;
			m_list[info.Name + "\t" + item]	= base_price;
			m_is_changed	= true;
		}
		private bool apply(GvoWorldInfo.Info info, string item, int base_price)
		{
			if((info == null) || (base_price <= 0))	return false;
			int	count	= info.GetCount(GvoWorldInfo.Info.GroupIndex._0);
			for(int i=0; i<count; i++){
				GvoWorldInfo.Info.Group.Data	d	= info.GetData(GvoWorldInfo.Info.GroupIndex._0, i);
				if((d != null) && (d.Name == item))	return d.SetLearnedPrice(base_price);
			}
			return false;
		}
		// 파일을 읽어 둔다. 품목 자료는 나중에 읽히므로 ApplyAll 로 따로 넣는다
		public void Load(string file)
		{
			m_list.Clear();
			if(!File.Exists(file))	return;
			try{
				foreach(string line in File.ReadAllLines(file, Encoding.UTF8)){
					string[]	s	= line.Split('\t');
					int		p;
					if((s.Length < 3) || !int.TryParse(s[2], out p) || (p <= 0))	continue;
					m_list[s[0] + "\t" + s[1]]	= p;
				}
			}catch{
			}
		}
		public void ApplyAll(GvoWorldInfo world)
		{
			foreach(KeyValuePair<string, int> e in new List<KeyValuePair<string, int>>(m_list)){
				string[]	s	= e.Key.Split('\t');
				apply(world.FindInfo(s[0]), s[1], e.Value);
			}
		}
		public void Save(string file)
		{
			if(!m_is_changed)	return;
			try{
				List<string>	lines	= new List<string>();
				foreach(KeyValuePair<string, int> e in m_list)	lines.Add(e.Key + "\t" + e.Value.ToString());
				File.WriteAllLines(file, lines.ToArray(), Encoding.UTF8);
				m_is_changed	= false;
			}catch{
			}
		}
	}
}
