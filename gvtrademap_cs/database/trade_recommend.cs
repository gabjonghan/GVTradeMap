/*-------------------------------------------------------------------------

 문화권마다 팔기 좋은 교역품(world/recommend.xml. tools/make_recommend.py 가 만든다)
 관심 품목 창(form/watch_items_form.cs)의 추천에 쓴다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Xml;

namespace gvtrademap_cs
{
	public class trade_recommend
	{
		public class entry
		{
			public string	name, kind = "", grade = "", origin = "", note = "", src = "", at = "";
			public string Text
			{
				get{
					if(kind == "금·보석")	return ((origin != "")? origin + " · ": "") + note;		// 분류 칸에 보석이라고 나온다
					string	s	= kind + ((grade != "")? " " + grade: "");
					// "육메 · 동남아 · 매각 24,300" 꼴로 짧게(사용자 요청). 자세한 것은 툴팁에
					if(origin != "")	s	+= " · " + ((origin == "동남아시아")? "동남아": origin);
					if((note != "") && !note.StartsWith("기본가"))	s	+= " · " + (IsPrice? "매각 ": "") + note;
					return s;
				}
			}
			private bool IsPrice{	get{	return (kind == "남만") || (kind == "특선") || (kind == "육메");	}}
			public string SourceText
			{
				get{
					string	s	= (src == "inven")? "인벤 글": (src == "jp")? "일본 서버의 글": (src == "cafe")? "다음 카페의 옛 글": (src == "joy") && (kind == "남만")? "조이의 글": (src == "joy")? "조이의 문화권과 기본 가격으로 고름": "직접 정함";
					if((kind == "육메") && (note != ""))	s	= (src == "inven")? "인벤 글의 표(1,000 미만은 버림)": "앱이 리스본에서 읽은 시세를 100% 로 바꾼 값";
					return ((note != "") && IsPrice? "시세 100% 때의 매각가입니다" + (note.EndsWith("★")? ". ★ 는 우대": "") + "\n": "") + "출처: " + s + " (" + at + ")" + ((grade != "")? "\n등급은 비싼 순서로 SS > S > A > B > C": "");
				}
			}
		}
		private Dictionary<int, List<entry>>	m_items	= new Dictionary<int, List<entry>>();
		private List<entry>	m_buys	= new List<entry>();

		static public bool IsEast(int culture)
		{
			switch((GvoWorldInfo.CulturalSphere)culture){
			case GvoWorldInfo.CulturalSphere.China:
			case GvoWorldInfo.CulturalSphere.Japan:
			case GvoWorldInfo.CulturalSphere.Taiwan:
			case GvoWorldInfo.CulturalSphere.Korea:	return true;
			}
			return false;
		}

		public void Load(string file)
		{
			try{
				XmlDocument	doc	= new XmlDocument();
				doc.Load(file);
				foreach(XmlElement c in doc.DocumentElement.GetElementsByTagName("culture")){
					int		culture	= (int)GvoWorldInfo.GetCulturalSphereFromString(c.GetAttribute("name"));
					List<entry>	list	= new List<entry>();
					foreach(XmlElement i in c.GetElementsByTagName("item")){
						entry	e	= new entry();
						e.name		= i.GetAttribute("name");
						e.kind		= i.GetAttribute("kind");
						e.grade		= i.GetAttribute("grade");
						e.origin	= i.GetAttribute("origin");
						e.note		= i.GetAttribute("note");
						e.src		= i.GetAttribute("src");
						e.at		= i.GetAttribute("at");
						if(e.kind == "교환")	add_buy(e, c.GetAttribute("name"));
						else					list.Add(e);
					}
					if((culture != 0) && (list.Count > 0))	m_items[culture]	= list;
				}
				// 살 품목의 추천: 남만무역에 들고 갈 것(여러 문화권이 받는 것부터), 육메, 먼 곳에 파는 명산
				m_buys.Sort(delegate(entry a, entry b){	return b.note.Split(',').Length.CompareTo(a.note.Split(',').Length);	});
				foreach(string kind in new string[]{ "육메", "명산" }){
					List<entry>	add	= new List<entry>();
					Dictionary<string, int>	counts	= new Dictionary<string, int>();
					foreach(List<entry> list in m_items.Values){
						foreach(entry e in list){
							if((e.kind != kind) || m_buys.Exists(delegate(entry o){	return o.name == e.name;	}))	continue;
							int	n;
							if(!counts.TryGetValue(e.name, out n)){
								entry	b	= new entry();
								b.name		= e.name;
								b.kind		= kind;
								b.origin	= e.origin;
								b.src		= e.src;
								b.at		= e.at;
								add.Add(b);
							}
							counts[e.name]	= n + 1;
						}
					}
					foreach(entry e in add)	e.note	= "문화권 " + counts[e.name].ToString() + "곳에 추천";
					add.Sort(delegate(entry a, entry b){	return counts[b.name].CompareTo(counts[a.name]);	});
					m_buys.AddRange(add);
				}
			}catch{
				// 추천이 없어도 다른 기능은 그대로 쓴다
			}
		}
		private void add_buy(entry e, string culture)
		{
			entry	old	= m_buys.Find(delegate(entry o){	return o.name == e.name;	});
			if(old != null){
				old.note	+= ", " + culture;
				return;
			}
			e.note	= culture;
			m_buys.Add(e);
		}
		// 그 문화권에서 팔기 좋은 것(추천 순서)
		public List<entry> Get(int culture)
		{
			List<entry>	list;
			return m_items.TryGetValue(culture, out list)? list: new List<entry>();
		}
		public List<entry> GetBuys(){	return m_buys;	}
	}
}
