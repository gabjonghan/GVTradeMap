/*-------------------------------------------------------------------------

 인벤 게시판에서 얻는 이벤트(사용자 요청 2026-12-31): 철도, 아틀란티스, 전대미문의 호경기
 
 철도      달마다 글에 붙는 표는 그림이라 앱이 읽지 못한다. 24일마다 되풀이되는 차례를 database\world\events.xml 에
           두고 셈한다(2026-07, 2026-12, 2027-01 의 표와 맞춰 확인). 대해전 공시나 긴급 증자로 취소되면 밀리므로
           "오늘 맞추기"로 고칠 수 있고, 그 달의 글을 열 수 있다.
 아틀란티스 글의 제목 "[헬레네] 아틀란티스 (12/28~1/4) 북대서양" 에서 읽는다. 매주 바뀐다. 정확한 자리는 글의 그림에 있다.
 호경기    글의 본문 "11월 12일(목) : 브리튼섬-기호품" 에서 읽는다. 일주일마다 한 바퀴 돈다.

 시작할 때 목록을 세 번(제목 검색) 받는다. 6시간 안에 다시 켰으면 받지 않는다. 글쓴이에게 폐가 되지 않게 사이를 둔다.
 robots.txt 가 막는 /search/ 는 쓰지 않는다. 받은 것은 temp\inven_events.txt 에 둔다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

using Utility;

namespace gvtrademap_cs
{
	public class inven_events
	{
		// 배수 이벤트(경험치·숙련도·명성)의 지난 기록. 앞으로의 일정이 아니다
		public class bonus
		{
			public string	name;
			public int		rate;
			public DateTime	from, until;
			public bool		is_moving, is_once;
			// 지난 기록과 같은 날짜에 열린다고 볼 때의 다음 차례
			public DateTime NextFrom(DateTime now)
			{
				int	years	= 0;
				while(until.AddYears(years).AddDays(1) <= now)	years++;
				return from.AddYears(years);
			}
		}
		public readonly List<bonus>	Bonuses	= new List<bonus>();

		private const string	BOARD	= "https://www.inven.co.kr/board/dho/498";
		private const int		REFRESH_HOURS	= 6;
		private const string	DATE	= "yyyy-MM-dd";

		public class rail_day
		{
			public string	name	= "", tip = "";
			public bool		is_invest	= true;		// 투자할 수 있는 날
			public bool		is_guess;				// 글의 표가 없는 날(차례로 셈한 것)
			public bool		is_big;					// 여러 날 이어지는 축제나 남만도래
		}
		public class atlantis
		{
			public string	server = "", sea = "", note = "";
			public DateTime	from, to;		// to 는 다음 곳으로 바뀌는 날
			public int		id;
		}
		public class boom
		{
			public string	culture = "", type = "";
			public DateTime	date;
		}
		private class anchor
		{
			public string	server;
			public DateTime	date;
			public int		step;
			public bool		is_user;
		}
		private object			m_sync	= new object();
		private List<rail_day>	m_cycle	= new List<rail_day>();
		private List<anchor>	m_anchors	= new List<anchor>();
		private Dictionary<string, rail_day>	m_fixes	= new Dictionary<string, rail_day>();	// "서버\t날짜"
		private Dictionary<string, DateTime>	m_rail_until	= new Dictionary<string, DateTime>();		// 서버 → 표가 있는 마지막 날("" 은 그 밖의 서버)
		private List<atlantis>	m_atlantis	= new List<atlantis>();
		private Dictionary<string, int>	m_rail_posts	= new Dictionary<string, int>();		// "2027-01" → 글 번호
		private DateTime		m_boom_from, m_boom_to;
		private List<boom>		m_boom	= new List<boom>();		// 한 바퀴
		private int				m_boom_id;
		private DateTime		m_time;			// 마지막으로 받은 때
		private string			m_fname	= "";

		public DateTime Time{	get{	lock(m_sync){	return m_time;	}}}
		static public string PostUrl(int id){	return BOARD + "/" + id.ToString();	}

		/*-------------------------------------------------------------------------
		 철도
		---------------------------------------------------------------------------*/
		public List<rail_day> RailCycle{	get{	return m_cycle;	}}
		public bool HasRail(string server){	return find_anchor(server, DateTime.MaxValue) != null;	}
		private anchor find_anchor(string server, DateTime day)
		{
			anchor	best	= null;
			lock(m_sync){
				foreach(anchor a in m_anchors){
					if((a.server != server) || (a.date > day))	continue;
					if((best == null) || (a.date > best.date) || ((a.date == best.date) && a.is_user))	best	= a;
				}
			}
			return best;
		}
		// 그날의 차례(0~23). 모르면 -1
		public int GetRailStep(string server, DateTime day)
		{
			anchor	a	= find_anchor(server, day.Date);
			if((a == null) || (m_cycle.Count == 0))	return -1;
			return (a.step + (int)Math.Round((day.Date - a.date).TotalDays)) % m_cycle.Count;
		}
		public rail_day GetRail(string server, DateTime day)
		{
			day	= day.Date;
			anchor	a	= find_anchor(server, day);
			rail_day	fix;
			if(m_fixes.TryGetValue(server + "\t" + day.ToString(DATE, CultureInfo.InvariantCulture), out fix) && ((a == null) || !a.is_user))	return fix;
			int	step	= GetRailStep(server, day);
			if(step < 0)	return null;
			rail_day	d	= m_cycle[step], r = new rail_day();
			r.name		= d.name;
			r.tip		= d.tip;
			r.is_invest	= d.is_invest;
			r.is_big	= d.is_big;
			DateTime	until;
			if(!m_rail_until.TryGetValue(server, out until))	m_rail_until.TryGetValue("", out until);
			r.is_guess	= day > until;
			return r;
		}
		// 오늘이 몇 번째인지 사용자가 맞춘다. -1 이면 맞춘 것을 지운다
		public void SetRailToday(string server, int step)
		{
			lock(m_sync){
				m_anchors.RemoveAll(delegate(anchor o){	return o.is_user && (o.server == server);	});
				if(step >= 0){
					anchor	a	= new anchor();
					a.server	= server;
					a.date		= DateTime.Now.Date;
					a.step		= step;
					a.is_user	= true;
					m_anchors.Add(a);
				}
			}
			Save();
		}
		public bool IsRailUser(string server)
		{
			anchor	a	= find_anchor(server, DateTime.Now);
			return (a != null) && a.is_user;
		}
		// 그 달의 표가 붙은 글. 모르면 0
		public int GetRailPost(DateTime day)
		{
			int	id;
			lock(m_sync){	return m_rail_posts.TryGetValue(day.ToString("yyyy-MM", CultureInfo.InvariantCulture), out id)? id: 0;	}
		}

		/*-------------------------------------------------------------------------
		 아틀란티스, 호경기
		---------------------------------------------------------------------------*/
		// 지금의 것. 모르면 null
		public atlantis GetAtlantis(string server, DateTime now)
		{
			lock(m_sync){
				foreach(atlantis a in m_atlantis)	if((a.server == server) && (a.from <= now) && (now < a.to.AddDays(1)))	return a;
			}
			return null;
		}
		// now 부터 끝날 때까지 날마다의 것. 열리는 중이 아니면 비어 있다
		public List<boom> GetBooms(DateTime now, out int post)
		{
			List<boom>	res	= new List<boom>();
			lock(m_sync){
				post	= m_boom_id;
				if(m_boom.Count == 0)	return res;
				for(DateTime day = (now.Date > m_boom_from)? now.Date: m_boom_from; day <= m_boom_to; day = day.AddDays(1)){
					boom	b	= m_boom.Find(delegate(boom o){	return (day >= o.date) && ((int)Math.Round((day - o.date).TotalDays) % 7 == 0);	});
					if(b == null)	continue;
					boom	n	= new boom();
					n.culture	= b.culture;
					n.type		= b.type;
					n.date		= day;
					res.Add(n);
				}
			}
			return res;
		}

		/*-------------------------------------------------------------------------
		 받기(백그라운드 스레드에서 부른다)
		---------------------------------------------------------------------------*/
		public bool Download()
		{
			if(Math.Abs((DateTime.Now - Time).TotalHours) < REFRESH_HOURS)	return false;
			bool	is_ok	= false;
			string	html	= HttpDownload.Download(list_url("아틀란티스"), Encoding.UTF8);
			if(html != null)	is_ok	|= ParseAtlantis(html, DateTime.Now);
			Thread.Sleep(2000);
			html	= HttpDownload.Download(list_url("철도"), Encoding.UTF8);
			if(html != null)	is_ok	|= ParseRail(html);
			Thread.Sleep(2000);
			html	= HttpDownload.Download(list_url("호경기"), Encoding.UTF8);
			int	id	= (html != null)? FindBoomPost(html): 0;
			if((id != 0) && (id != m_boom_id)){
				Thread.Sleep(2000);
				html	= HttpDownload.Download(PostUrl(id), Encoding.UTF8);
				if(html != null)	is_ok	|= ParseBoom(html, id);
			}
			if(is_ok){
				lock(m_sync){	m_time	= DateTime.Now;	}
				Save();
			}
			return is_ok;
		}
		static private string list_url(string keyword){	return BOARD + "?name=subject&keyword=" + Uri.EscapeDataString(keyword);	}
		// 목록의 글 번호와 제목
		static private List<KeyValuePair<int, string>> get_titles(string html)
		{
			List<KeyValuePair<int, string>>	res	= new List<KeyValuePair<int, string>>();
			foreach(Match m in Regex.Matches(html, "class=\"subject-link[^\"]*\"[^>]*href=\"[^\"]*/498/(\\d+)[^\"]*\"[^>]*>(.*?)</a>", RegexOptions.Singleline)){
				string	s	= WebUtility.HtmlDecode(Regex.Replace(m.Groups[2].Value, "<[^>]+>", ""));
				res.Add(new KeyValuePair<int, string>(Int32.Parse(m.Groups[1].Value), Regex.Replace(s, "\\s+", " ").Trim()));
			}
			return res;
		}
		// 해가 적혀 있지 않은 날짜: 기준일에 가장 가까운 해
		static private bool near_date(string month, string day, DateTime near, out DateTime date)
		{
			date	= near;
			double	best	= Double.MaxValue;
			for(int y=near.Year-1; y<=near.Year+1; y++){
				DateTime	d;
				if(!DateTime.TryParseExact(y.ToString() + "-" + month + "-" + day, "yyyy-M-d", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))	continue;
				double	diff	= Math.Abs((d - near).TotalDays);
				if(diff < best){	best	= diff;	date	= d;	}
			}
			return best < Double.MaxValue;
		}
		public bool ParseAtlantis(string html, DateTime now)
		{
			List<atlantis>	list	= new List<atlantis>();
			foreach(KeyValuePair<int, string> t in get_titles(html)){
				Match	m	= Regex.Match(t.Value, "\\[(헬레네|폴라리스|에이레네)\\]\\s*아틀란티스\\s*\\((\\d+)/(\\d+)\\s*~\\s*(\\d+)/(\\d+)\\)\\s*([^/]+)(?:/(.*))?$");
				if(!m.Success)	continue;
				atlantis	a	= new atlantis();
				a.id		= t.Key;
				a.server	= m.Groups[1].Value;
				a.sea		= m.Groups[6].Value.Trim();
				a.note		= m.Groups[7].Value.Trim();
				if(!near_date(m.Groups[2].Value, m.Groups[3].Value, now, out a.from) || !near_date(m.Groups[4].Value, m.Groups[5].Value, a.from, out a.to))	continue;
				// 서버마다 새 글 하나만 쓴다(목록은 새 글부터. 지난해의 같은 때 글을 이번 주의 것으로 보지 않게)
				if(list.Exists(delegate(atlantis o){	return o.server == a.server;	}))	continue;
				list.Add(a);
			}
			if(list.Count == 0)	return false;
			lock(m_sync){	m_atlantis	= list;	}
			return true;
		}
		public bool ParseRail(string html)
		{
			Dictionary<string, int>	posts	= new Dictionary<string, int>();
			foreach(KeyValuePair<int, string> t in get_titles(html)){
				Match	m	= Regex.Match(t.Value, "\\[(\\d\\d)년\\s*(\\d+)월\\].*철도 일정");
				if(!m.Success)	continue;
				string	key	= "20" + m.Groups[1].Value + "-" + m.Groups[2].Value.PadLeft(2, '0');
				if(!posts.ContainsKey(key) && (posts.Count < 4))	posts[key]	= t.Key;
			}
			if(posts.Count == 0)	return false;
			lock(m_sync){	m_rail_posts	= posts;	}
			return true;
		}
		public int FindBoomPost(string html)
		{
			foreach(KeyValuePair<int, string> t in get_titles(html))	if(Regex.IsMatch(t.Value, "호경기 일정 정리"))	return t.Key;
			return 0;
		}
		public bool ParseBoom(string html, int id)
		{
			Match	w	= Regex.Match(html, "articleDate[^>]*>\\s*(\\d+-\\d+-\\d+)");
			Match	r	= Regex.Match(html, "<title>[^<]*호경기[^<]*\\[(\\d+)/(\\d+)\\s*~\\s*(\\d+)/(\\d+)\\]");
			int		i	= html.IndexOf("id=\"powerbbsContent\"");
			DateTime	written, from, to;
			if(!w.Success || !r.Success || (i < 0) || !DateTime.TryParse(w.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.None, out written))	return false;
			if(!near_date(r.Groups[1].Value, r.Groups[2].Value, written, out from) || !near_date(r.Groups[3].Value, r.Groups[4].Value, from, out to))	return false;
			string	body	= WebUtility.HtmlDecode(Regex.Replace(html.Substring(i, Math.Min(60000, html.Length - i)), "<[^>]+>", "\n"));
			List<boom>	list	= new List<boom>();
			foreach(Match m in Regex.Matches(body, "(\\d+)월\\s*(\\d+)일\\s*\\(.\\)\\s*:\\s*([^\\n\\-]+)-\\s*([^\\n]+)")){
				boom	b	= new boom();
				if((list.Count >= 7) || !near_date(m.Groups[1].Value, m.Groups[2].Value, from, out b.date))	continue;
				b.culture	= culture_name(m.Groups[3].Value.Trim());
				b.type		= m.Groups[4].Value.Trim();
				list.Add(b);
			}
			if(list.Count == 0)	return false;
			lock(m_sync){
				m_boom		= list;
				m_boom_from	= from;
				m_boom_to	= to;
				m_boom_id	= id;
			}
			return true;
		}
		static private string culture_name(string s)
		{
			if(s == "브리튼섬")	return "브리튼 섬";
			if(s.StartsWith("이탈"))	return "이탈리아/남프랑스";
			return s;
		}

		/*-------------------------------------------------------------------------
		 읽고 쓰기
		---------------------------------------------------------------------------*/
		public void Load(string xml, string fname)
		{
			m_fname	= fname;
			try{
				XmlDocument	doc	= new XmlDocument();
				doc.Load(xml);
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("railday"))	m_cycle.Add(read_day(e));
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("railstart")){
					anchor	a	= new anchor();
					a.server	= e.GetAttribute("server");
					a.date		= DateTime.ParseExact(e.GetAttribute("date"), DATE, CultureInfo.InvariantCulture);
					a.step		= Int32.Parse(e.GetAttribute("step"));
					m_anchors.Add(a);
				}
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("railfix"))	m_fixes[e.GetAttribute("server") + "\t" + e.GetAttribute("date")]	= read_day(e);
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("bonus")){
					bonus	b	= new bonus();
					b.name		= e.GetAttribute("name");
					b.rate		= int.Parse(e.GetAttribute("rate"), CultureInfo.InvariantCulture);
					b.from		= DateTime.ParseExact(e.GetAttribute("from"), DATE, CultureInfo.InvariantCulture);
					b.until		= DateTime.ParseExact(e.GetAttribute("until"), DATE, CultureInfo.InvariantCulture);
					b.is_moving	= e.GetAttribute("moves") == "1";
					b.is_once	= e.GetAttribute("once") == "1";
					Bonuses.Add(b);
				}
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("railtable"))	m_rail_until[e.GetAttribute("server")]	= DateTime.ParseExact(e.GetAttribute("until"), DATE, CultureInfo.InvariantCulture);
			}catch{
			}
			if(!File.Exists(fname))	return;
			try{
				foreach(string line in File.ReadAllLines(fname, Encoding.UTF8)){
					string[]	t	= line.Split('\t');
					if((t[0] == "받음") && (t.Length >= 2)){
						m_time	= DateTime.ParseExact(t[1], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
					}else if((t[0] == "맞춤") && (t.Length >= 4)){
						anchor	a	= new anchor();
						a.server	= t[1];
						a.date		= date(t[2]);
						a.step		= Int32.Parse(t[3]);
						a.is_user	= true;
						if((a.step >= 0) && (a.step < m_cycle.Count))	m_anchors.Add(a);
					}else if((t[0] == "아틀란티스") && (t.Length >= 7)){
						atlantis	a	= new atlantis();
						a.server	= t[1];
						a.from		= date(t[2]);
						a.to		= date(t[3]);
						a.sea		= t[4];
						a.note		= t[5];
						a.id		= Int32.Parse(t[6]);
						m_atlantis.Add(a);
					}else if((t[0] == "철도글") && (t.Length >= 3)){
						m_rail_posts[t[1]]	= Int32.Parse(t[2]);
					}else if((t[0] == "호경기") && (t.Length >= 4)){
						m_boom_from	= date(t[1]);
						m_boom_to	= date(t[2]);
						m_boom_id	= Int32.Parse(t[3]);
					}else if((t[0] == "호경기날") && (t.Length >= 4)){
						boom	b	= new boom();
						b.date		= date(t[1]);
						b.culture	= t[2];
						b.type		= t[3];
						m_boom.Add(b);
					}
				}
			}catch{
			}
		}
		static private DateTime date(string s){	return DateTime.ParseExact(s, DATE, CultureInfo.InvariantCulture);	}
		static private string date(DateTime d){	return d.ToString(DATE, CultureInfo.InvariantCulture);	}
		static private rail_day read_day(XmlElement e)
		{
			rail_day	d	= new rail_day();
			d.name		= e.GetAttribute("name");
			d.tip		= e.GetAttribute("note");
			d.is_invest	= e.GetAttribute("invest") != "0";
			d.is_big	= e.GetAttribute("big") == "1";
			return d;
		}
		public void Save()
		{
			if(m_fname == "")	return;
			try{
				List<string>	lines	= new List<string>();
				lock(m_sync){
					if(m_time != DateTime.MinValue)	lines.Add("받음\t" + m_time.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
					foreach(anchor a in m_anchors)	if(a.is_user)	lines.Add("맞춤\t" + a.server + "\t" + date(a.date) + "\t" + a.step.ToString());
					foreach(atlantis a in m_atlantis)	lines.Add("아틀란티스\t" + a.server + "\t" + date(a.from) + "\t" + date(a.to) + "\t" + a.sea.Replace('\t', ' ') + "\t" + a.note.Replace('\t', ' ') + "\t" + a.id.ToString());
					foreach(KeyValuePair<string, int> p in m_rail_posts)	lines.Add("철도글\t" + p.Key + "\t" + p.Value.ToString());
					if(m_boom.Count > 0)	lines.Add("호경기\t" + date(m_boom_from) + "\t" + date(m_boom_to) + "\t" + m_boom_id.ToString());
					foreach(boom b in m_boom)	lines.Add("호경기날\t" + date(b.date) + "\t" + b.culture.Replace('\t', ' ') + "\t" + b.type.Replace('\t', ' '));
				}
				Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(m_fname)));
				File.WriteAllLines(m_fname, lines.ToArray(), Encoding.UTF8);
			}catch{
			}
		}
	}
}
