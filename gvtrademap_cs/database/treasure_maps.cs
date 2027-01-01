/*-------------------------------------------------------------------------

 보물지도(서고 지도, 재조사로 얻는 지도 등)의 자료. discovery/treasuremap.xml 에서 만든다
 이름이 같은 지도가 많아 key 로 가린다: 이름이 하나뿐이면 이름 그대로, 아니면 "고대 도구의 지도 (토기)"처럼 발견물이나 목적지를 붙인다.
 항해 계획과 가진 지도의 기록(temp\treasure_maps.txt)은 key 를 쓴다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace gvtrademap_cs
{
	static public class treasure_maps
	{
		public class map
		{
			public int		id;
			public string	name = "", key = "", skill = "", dest = "", discovery = "", kind = "", text = "";
			public string	hint = "";			// 게임에 나오는 설명에서 자리를 말한 줄("아테네문의 바깥쪽(북서쪽), 남동쪽 구석")
			public string	letters = "";		// 설명의 글자만. 화면의 글과 견준다
			public string	guide = "";			// 공략의 줄들
			public int		same;				// 이름과 설명이 모두 같은 다른 지도의 수
			public bool		HasDiscovery{	get{	return discovery != "";	}}
			public string	place = "";			// 항해 계획을 만들 때 찾은 마지막 곳(자료에 목적지가 없을 때 쓴다)
			public string	Where{	get{	return (dest != "")? dest: (place != "")? place: (hint != "")? hint: "모름";	}}
		}
		static private readonly object	m_sync	= new object();
		static private List<map>		m_list;

		static public List<map> List
		{
			get{
				lock(m_sync){
					if(m_list == null)	m_list	= load();
					return m_list;
				}
			}
		}
		static public map Find(string key){	return List.Find(delegate(map m){	return m.key == key;	});	}
		static public map FindId(int id){	return List.Find(delegate(map m){	return m.id == id;	});	}

		static private string field(string text, string name)
		{
			Match	m	= Regex.Match(text, "^" + name + ": (.*)$", RegexOptions.Multiline);
			return m.Success? m.Groups[1].Value.Trim(): "";
		}
		static private string part(string text, string name)
		{
			Match	m	= Regex.Match(text, @"\[" + name + @"\]\n(.*?)(?:\n\[|\z)", RegexOptions.Singleline);
			return m.Success? m.Groups[1].Value.Trim(): "";
		}
		static private string letters(string s)
		{
			StringBuilder	r	= new StringBuilder();
			foreach(char c in s)	if(Char.IsLetterOrDigit(c))	r.Append(c);
			return r.ToString();
		}
		static private List<map> load()
		{
			List<map>	list	= new List<map>();
			foreach(KeyValuePair<int, string[]> e in game_details.GetMaps()){
				map		m	= new map();
				string	t	= e.Value[1];
				m.id		= e.Key;
				m.name		= m.key	= e.Value[0];
				m.text		= t;
				m.kind		= field(t, "종류");
				m.skill		= field(t, "필요 스킬");
				m.dest		= field(t, "목적지");
				m.discovery	= field(t, "발견물");
				string	doc	= Regex.Replace(part(t, "설명"), @"\n?조이에서 보기.*", "");
				m.letters	= letters(doc);
				m.hint		= GetHint(doc);
				m.guide		= GetGuide(part(t, "공략"));
				list.Add(m);
			}
			// 이름이 같으면 발견물, 목적지, 번호 순으로 붙인다
			set_keys(list, delegate(map m){	return m.name;	});
			set_keys(list, delegate(map m){	return m.name + " (" + ((m.discovery != "")? m.discovery: m.Where.Split(',')[0]) + ")";	});
			set_keys(list, delegate(map m){	return m.key + " #" + m.id.ToString();	});
			foreach(map m in list)	m.same	= list.FindAll(delegate(map o){	return (o != m) && (o.name == m.name) && (o.letters == m.letters);	}).Count;
			return list;
		}
		// 아직 겹치는 것만 바꾼다
		static private void set_keys(List<map> list, Converter<map, string> make)
		{
			Dictionary<string, int>	count	= new Dictionary<string, int>();
			foreach(map m in list){	int n;	count.TryGetValue(m.key, out n);	count[m.key]	= n + 1;	}
			foreach(map m in list)	if(count[m.key] > 1)	m.key	= make(m);
		}
		/// <summary>공략의 줄들. 번호가 붙은 줄이 있으면 그것만, 없으면 모두 한 줄로(할 일 하나의 설명이다. tools/make_field_steps.py 와 같아야 한다. "남서쪽 붉은 꽃 근처"처럼 번호 없이 적은 것이 388장이다)</summary>
		static public string GetGuide(string text)
		{
			List<string>	all		= new List<string>(), steps	= new List<string>();
			foreach(string line in text.Split('\n')){
				string	s	= line.Trim();
				if((s == "") || s.StartsWith("조이에서 보기"))	continue;
				all.Add(Regex.Replace(s, @"^\d+\.(?=\D)", ""));		// "1.파라과이 강 상류"
				if(Regex.IsMatch(s, @"^\d+\.\s"))	steps.Add(s);
			}
			return (steps.Count > 0)? String.Join("\n", steps.ToArray()): String.Join(" / ", all.ToArray());
		}
		/// <summary>설명에서 필요한 스킬의 줄을 뺀 것. tools/make_field_steps.py 의 hint 와 같아야 한다</summary>
		static public string GetHint(string doc)
		{
			List<string>	r	= new List<string>();
			foreach(string line in doc.Split('\n')){
				string	s	= line.Trim().TrimEnd('.', ',');
				if((s == "") || Regex.IsMatch(s, @"랭크 ?\d|^조이에서 보기"))	continue;
				r.Add(s);
			}
			return String.Join(", ", r.ToArray());
		}
		/*-------------------------------------------------------------------------
		 화면에서 읽은 이름과 설명(보이는 줄까지)이 맞는 지도. 가릴 수 없으면 null
		---------------------------------------------------------------------------*/
		static public map Match(string name, string doc)
		{
			string		n		= letters(name), d = letters(doc);
			List<map>	list	= List.FindAll(delegate(map m){	return letters(m.name) == n;	});
			if(list.Count == 1)	return list[0];
			if((list.Count == 0) || (d.Length < 4))	return null;
			map		best	= null;
			double	min		= 1, second = 1;
			foreach(map m in list){
				double	e	= error(d, m.letters) + Math.Abs(m.letters.Length - d.Length) * 0.0001;		// 앞부분이 똑같으면 길이가 가까운 것
				if(e < min){
					if((best != null) && (best.letters != m.letters))	second	= min;
					min		= e;
					best	= m;
				}else if((e < second) && (best != null) && (m.letters != best.letters))	second	= e;
			}
			return ((best != null) && (min <= 0.35) && (second > min))? best: null;
		}
		// 읽은 글 a 가 b 의 앞부분과 얼마나 다른가(0~1)
		static private double error(string a, string b)
		{
			if(b.Length > a.Length + 2)	b	= b.Substring(0, a.Length);
			int[]	row	= new int[b.Length + 1];
			for(int x=0; x<=b.Length; x++)	row[x]	= x;
			for(int y=1; y<=a.Length; y++){
				int	diag	= row[0];
				row[0]	= y;
				for(int x=1; x<=b.Length; x++){
					int	v	= Math.Min(Math.Min(row[x], row[x - 1]) + 1, diag + ((a[y - 1] == b[x - 1])? 0: 1));
					diag	= row[x];
					row[x]	= v;
				}
			}
			return row[b.Length] / (double)Math.Max(1, a.Length);
		}
	}
}
