/*-------------------------------------------------------------------------

 렐릭·레거시의 목록(사용자 요청 2027-01-02. 항해 화면의 "렐릭·레거시" 탭)
   렐릭: 테마의 렐릭 피스를 모아 찾는다. 피스를 주는 퀘스트는 discovery/21_relic.xml 의 상세 글에 있다
         마지막 피스의 퀘스트는 도시가 아니라 트레져 헌트로 받는 것이라 16_treasure_hunt.xml 에 있다(렐릭을 찾는 자리)
   레거시: 테마의 레거시 피스(20_legacy_piece.xml)를 모아 찾는다. 목적지와 발자취는 18_legacy.xml 에 있다
 찾았는지는 백과사전의 체크 상자와 같은 기록이다. 레거시는 발견물 목록에도 나오므로 그쪽 기록도 본다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs
{
	static public class relic_book
	{
		public const string		RELIC	= "렐릭", LEGACY	= "레거시", PIECE	= "레거시 피스";		// 게임 자료의 분류 이름. 항해 계획의 종류로도 쓴다

		public class item
		{
			public string				kind;			// RELIC, LEGACY, PIECE
			public game_info.category	c;
			public game_info.point		p;
			public string				dest	= "";	// 레거시의 목적지("아테네 아테네 서쪽")
			public List<string>			quests	= new List<string>();		// 렐릭 피스나 레거시 피스를 주는 퀘스트
			public string name{	get{	return p.name;	}}
		}
		public class theme
		{
			public string		name;
			public bool			is_legacy;
			public List<item>	items	= new List<item>();
			public List<item>	pieces	= new List<item>();		// 레거시 피스
		}

		static private Dictionary<string, game_info.point>	m_hunts;	// 트레져 헌트의 퀘스트 이름 → 점
		static private game_info.category	m_hunt;
		static private void load_hunts(game_info info)
		{
			if(m_hunts != null)	return;
			m_hunts	= new Dictionary<string, game_info.point>();
			m_hunt	= info.categories.Find(delegate(game_info.category x){	return x.name == "트레져 헌트";	});
			if(m_hunt != null)	foreach(game_info.point p in m_hunt.points)	m_hunts[Regex.Replace(p.name, @" \(★.*$", "")]	= p;
		}
		// 도시에서 받지 않고 트레져 헌트로 하는 퀘스트인가
		static public bool IsHunt(game_info info, string quest){	load_hunts(info);	return m_hunts.ContainsKey(quest);	}
		// 백과사전의 트레져 헌트에서 체크했는가(지금 보는 캐릭터의 기록)
		static public bool IsHuntDone(game_info info, string quest)
		{
			return IsHunt(info, quest) && info.IsDone(m_hunt, m_hunts[quest]);
		}

		static public void SetHuntDone(game_info info, string quest, bool is_done)
		{
			if(IsHunt(info, quest))	info.SetDone(m_hunt, m_hunts[quest], is_done);
		}

		static private List<theme>	m_list;
		// quests 는 퀘스트의 이름(레거시 피스의 글에서 퀘스트를 가려낸다)
		static public List<theme> Get(game_info info, ICollection<string> quests)
		{
			if(m_list != null)	return m_list;
			load_hunts(info);
			List<theme>	r	= new List<theme>();
			foreach(string kind in new string[]{ RELIC, LEGACY, PIECE }){
				game_info.category	c	= info.categories.Find(delegate(game_info.category x){	return x.name == kind;	});
				if(c == null)	continue;
				foreach(game_info.point p in c.points){
					theme	t	= r.Find(delegate(theme x){	return (x.name == p.group) && (x.is_legacy == (kind != RELIC));	});
					if(t == null)	r.Add(t = new theme(){ name = p.group, is_legacy = kind != RELIC });
					item	i	= new item(){ kind = kind, c = c, p = p };
					if(kind == RELIC){
						foreach(Match m in Regex.Matches(p.detail, @" - 퀘스트: (.+?)(?: \(\d+[^()]*\))?\s*$", RegexOptions.Multiline))	add_quest(i, m.Groups[1].Value, quests);
					}else if(kind == LEGACY){
						Match	m	= Regex.Match(p.note, @"목적지 (.*?)(?: / |$)");
						if(m.Success)	i.dest	= m.Groups[1].Value;
					}else if(p.note.StartsWith("퀘스트 : ")){
						foreach(string q in Regex.Split(p.note.Substring(6), @" 또는 | 혹은 |, "))	add_quest(i, q.Trim(), quests);
					}
					((kind == PIECE)? t.pieces: t.items).Add(i);
				}
			}
			m_list	= r;
			return r;
		}
		static private void add_quest(item i, string name, ICollection<string> quests)
		{
			// "우루크의 여신(아덴)"처럼 받는 도시가 붙거나 마침표가 붙은 것
			foreach(string n in new string[]{ name, name.TrimEnd('.'), Regex.Replace(name, @"\([^()]*\)?$", "") })	if(quests.Contains(n) || m_hunts.ContainsKey(n)){	name	= n;	break;	}
			if((quests.Contains(name) || m_hunts.ContainsKey(name)) && !i.quests.Contains(name))	i.quests.Add(name);
		}
		static public bool IsKind(string kind){	return (kind == RELIC) || (kind == LEGACY) || (kind == PIECE);	}
		static public item Find(game_info info, ICollection<string> quests, string kind, string name)
		{
			foreach(theme t in Get(info, quests)){
				item	i	= ((kind == PIECE)? t.pieces: t.items).Find(delegate(item x){	return (x.kind == kind) && (x.name == name);	});
				if(i != null)	return i;
			}
			return null;
		}
	}
}
