/*-------------------------------------------------------------------------

 국가 순위와 개척도시(중심도시)
 공식 홈페이지 첫 쪽(def.OFFICIAL_URL)에 세 서버의 것이 함께 들어 있다.
 시작할 때 한 번 받아 temp 에 적어 두고, 받지 못하면 적어 둔 것을 쓴다.
 순위는 관세율(다른 나라 동맹항에서 붙는 세금)을 정하는 데 쓴다(사용자 요청 2026-12-25).

 파일: 한 줄에  순위<탭>서버<탭>나라<탭>순위
              도시<탭>서버<탭>도시<탭>나라<탭>중심(0/1)
              날짜<탭>서버<탭>순위 기준일

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

using Utility;

namespace gvtrademap_cs
{
	public class nation_rank
	{
		public class city
		{
			public string	server, name, nation;
			public bool		is_central;
		}
		public static readonly nation_rank	Instance	= new nation_rank();	// 앱에 하나
		// 순위에 따른 관세율(0.1% 단위). 조이 위키의 "관세"(2024-02): 관세율은 순위가 아니라 국력(투자할 수 있는
		// 모든 항구의 점유 합)의 구간으로 정해지고, 3위 13.43%·6위 6.72% 로 추정되며 3위와 4위가 같았던 예가 있다.
		// 그래서 1~4위는 13.4%, 5위부터는 6.7% 로 어림한다(5·7위는 확인된 값이 아니다).
		// 우호도(±1~5%), 투자 순위(1~5위 10~2% 감면), 백작 이상 + 점유 10%(면제)는 사람마다 달라 넣지 않는다.
		// 표시 메뉴의 관세율에서 손으로 고를 수 있다
		public static int GetTaxRate(int rank)
		{
			if(rank <= 0)	return 0;
			return (rank <= 4)? 134: 67;
		}
		private object					m_sync		= new object();
		private Dictionary<string, int>	m_ranks		= new Dictionary<string, int>();	// "서버\t나라" → 순위
		private Dictionary<string, string>	m_dates	= new Dictionary<string, string>();	// 서버 → 기준일
		private List<city>				m_cities	= new List<city>();
		private bool					m_is_new;		// 새로 받았다(메인 스레드가 반영할 것)

		public bool HasData{	get{	lock(m_sync){	return m_ranks.Count > 0;	}}}

		// 그 서버에서 그 나라의 순위. 모르면 0
		public int GetRank(string server, string nation)
		{
			lock(m_sync){
				int	r;
				return m_ranks.TryGetValue(server + "\t" + nation, out r)? r: 0;
			}
		}
		public string GetDate(string server)
		{
			lock(m_sync){
				string	d;
				return m_dates.TryGetValue(server, out d)? d: "";
			}
		}
		// "1 잉글랜드 · 2 에스파니아 …"
		public string GetRankText(string server)
		{
			lock(m_sync){
				string[]	names	= new string[16];
				foreach(KeyValuePair<string, int> p in m_ranks){
					string[]	k	= p.Key.Split('\t');
					if((k[0] == server) && (p.Value > 0) && (p.Value < names.Length))	names[p.Value]	= k[1];
				}
				StringBuilder	sb	= new StringBuilder();
				for(int i=1; i<names.Length; i++){
					if(names[i] == null)	continue;
					if(sb.Length > 0)	sb.Append(" · ");
					sb.Append(i).Append(' ').Append(names[i]);
				}
				return sb.ToString();
			}
		}
		public List<city> GetCities(string server)
		{
			List<city>	list	= new List<city>();
			lock(m_sync){
				foreach(city c in m_cities){
					if(c.server == server)	list.Add(c);
				}
			}
			return list;
		}
		public bool IsCentral(string server, string name)
		{
			lock(m_sync){
				foreach(city c in m_cities){
					if((c.server == server) && (c.name == name))	return c.is_central;
				}
			}
			return false;
		}
		// 새로 받은 것이 있으면 한 번만 true
		public bool TakeNew()
		{
			lock(m_sync){
				bool	r	= m_is_new;
				m_is_new	= false;
				return r;
			}
		}

		/*-------------------------------------------------------------------------
		 홈페이지에서 받는다(백그라운드 스레드에서 부른다). 성공하면 파일에도 적는다
		---------------------------------------------------------------------------*/
		public bool Download(string fname)
		{
			string	html	= HttpDownload.Download(def.OFFICIAL_URL, Encoding.UTF8);
			if(html == null)	return false;
			if(!Parse(html))	return false;
			lock(m_sync){	m_is_new	= true;	}
			Save(fname);
			return true;
		}

		/*-------------------------------------------------------------------------
		 첫 쪽의 글에서 읽는다
		 자료는 쪽 뒤쪽의 스크립트에 JSON 으로 들어 있다(따옴표가 \" 로 적혀 있고 중간에 스크립트가 끊긴다)
		---------------------------------------------------------------------------*/
		public bool Parse(string html)
		{
			html	= Regex.Replace(html, "\"\\]\\)</script><script>self\\.__next_f\\.push\\(\\[1,\"", "");
			html	= html.Replace("\\\"", "\"");
			Dictionary<string, int>		ranks	= new Dictionary<string, int>();
			Dictionary<string, string>	dates	= new Dictionary<string, string>();
			List<city>					cities	= new List<city>();
			foreach(Match m in Regex.Matches(html, "\"serverName\":\"([^\"]+)\",\"updated\":\"(\\d+-\\d+-\\d+)[^\"]*\",\"(nations|cities)\":\\[(.*?)\\]")){
				string	server	= m.Groups[1].Value;
				if(m.Groups[3].Value == "nations"){
					dates[server]	= m.Groups[2].Value;
					foreach(Match n in Regex.Matches(m.Groups[4].Value, "\"nationName\":\"([^\"]+)\"[^{}]*?\"ranking\":(\\d+)")){
						ranks[server + "\t" + n.Groups[1].Value]	= Int32.Parse(n.Groups[2].Value);
					}
				}else{
					foreach(Match n in Regex.Matches(m.Groups[4].Value, "\"cityName\":\"([^\"]+)\"[^{}]*?\"isCentral\":(true|false)[^{}]*?\"nationName\":\"([^\"]*)\"")){
						bool	is_dup	= false;
						foreach(city o in cities){
							if((o.server == server) && (o.name == n.Groups[1].Value))	is_dup	= true;
						}
						if(is_dup)	continue;
						city	c		= new city();
						c.server		= server;
						c.name			= n.Groups[1].Value;
						c.is_central	= n.Groups[2].Value == "true";
						c.nation		= n.Groups[3].Value;
						cities.Add(c);
					}
				}
			}
			if(ranks.Count <= 0)	return false;
			lock(m_sync){
				m_ranks		= ranks;
				m_dates		= dates;
				m_cities	= cities;
			}
			return true;
		}

		public void Load(string fname)
		{
			if(!File.Exists(fname))	return;
			try{
				lock(m_sync){
					foreach(string line in File.ReadAllLines(fname, Encoding.UTF8)){
						string[]	t	= line.Split('\t');
						if((t[0] == "순위") && (t.Length >= 4)){
							int	r;
							if(Int32.TryParse(t[3], out r))	m_ranks[t[1] + "\t" + t[2]]	= r;
						}else if((t[0] == "날짜") && (t.Length >= 3)){
							m_dates[t[1]]	= t[2];
						}else if((t[0] == "도시") && (t.Length >= 5)){
							city	c		= new city();
							c.server		= t[1];
							c.name			= t[2];
							c.nation		= t[3];
							c.is_central	= t[4] == "1";
							m_cities.Add(c);
						}
					}
				}
			}catch{
			}
		}
		public void Save(string fname)
		{
			try{
				List<string>	lines	= new List<string>();
				lock(m_sync){
					foreach(KeyValuePair<string, string> p in m_dates)	lines.Add("날짜\t" + p.Key + "\t" + p.Value);
					foreach(KeyValuePair<string, int> p in m_ranks)		lines.Add("순위\t" + p.Key + "\t" + p.Value.ToString());
					foreach(city c in m_cities)	lines.Add("도시\t" + c.server + "\t" + c.name + "\t" + c.nation + "\t" + (c.is_central? "1": "0"));
				}
				File.WriteAllLines(fname, lines.ToArray(), Encoding.UTF8);
			}catch{
			}
		}
	}
}
