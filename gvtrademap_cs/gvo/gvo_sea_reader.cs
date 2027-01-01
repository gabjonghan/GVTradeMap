/*-------------------------------------------------------------------------

 채팅 창에서 읽은 줄에서 해역 변동을 찾는다(사용자 결정 2026-12-30: 해역 변동도 자동 인식을 기준으로)
   "카리브해가 안전해역이 되었습니다!", "…가 무법해역이 되었습니다!", "…가 위험해역으로 돌아왔습니다!"
   (문구는 로그 분석의 gvo_map_cs_chat_base 와 같다. "인도양이 위험해역으로 돌아왔습니다!"는 실제 게임 화면으로 확인했다 2026-12-31)
 채팅 창을 올려 보면 지난 글이 다시 보인다. 그래서 앞에서 읽은 마지막 줄들의 아래에 새로 나온 글만 받는다.
 처음 읽은 화면(앱을 켰을 때)은 보이는 글을 모두 받는다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace gvtrademap_cs
{
	public class gvo_sea_reader
	{
		public class change
		{
			public string	sea;
			public int		type;		// sea_area_once.sea_type 의 번호(0 위험, 1 안전, 2 무법)
			public bool		is_first;	// 처음 읽은 화면에 이미 떠 있던 글(언제 나온 글인지 모른다)
		}
		static private readonly Regex	RE	= new Regex(@"^\W*([가-힣 ]{2,14}?)\s*[가이]?\s*(위험|안전|무법)\s*해\s*역\s*(으로\s*돌아|[이가]\s*되)");
		private const int	TAIL	= 12;		// 앞에서 본 마지막 몇 줄과 견줘 새 글의 자리를 찾는가
		private List<string>	m_tail;
		public bool		WasFirst{	get;	private set;	}		// 마지막 ReadNew 가 처음 읽은 화면이었다(언제 나온 글인지 모른다)
		// 글이 한꺼번에 지나가 꼬리를 놓쳤을 때 다시 잡는 데 쓴다
		private const int	LOST_STEPS	= 3, LOST_TIME = 30 * 1000;
		private List<string>	m_lost;				// 놓친 뒤에 본 화면의 꼬리
		private int			m_lost_steps, m_lost_tick;

		// lines 는 위에서부터. names 는 해역 이름의 목록. 새로 나온 변동을 나온 순서대로 돌려준다
		public List<change> Read(List<string> lines, IList<string> names)
		{
			List<change>	res	= new List<change>();
			bool			is_first	= (m_tail == null);
			foreach(string l in ReadNew(lines)){
				change	c	= Parse(l, names);
				if(c == null)	continue;
				c.is_first	= is_first;
				res.Add(c);
			}
			return res;
		}
		// 다시 접속하면 채팅 창이 비워진다. 앞의 글을 찾지 않고 보이는 것부터 읽는다
		public void Reset()
		{
			m_tail	= m_lost	= null;
		}
		// 앞에서 읽은 뒤로 새로 나온 줄(빈칸은 뺀다)
		public List<string> ReadNew(List<string> lines){	return ReadNew(lines, Environment.TickCount);	}
		public List<string> ReadNew(List<string> lines, int tick)
		{
			List<string>	res	= new List<string>();
			List<string>	now	= new List<string>();
			WasFirst	= (m_tail == null);
			foreach(string l in lines)	if(l.Trim() != "")	now.Add(l.Replace(" ", ""));
			if(now.Count == 0)	return res;
			int		first	= 0;
			if(m_tail != null){
				// 앞의 마지막 줄이 지금 어디에 있는가. 없으면 올려 보는 중이거나 다른 탭이다
				first	= find_after(now, m_tail);
				if(first < 0)	first	= find_lost(now, tick);
				if(first < 0)	return res;
				if(first > now.Count)	return res;		// 조금 올려 보는 중이다. 내리면 이미 본 글이 나온다
			}
			m_lost	= null;
			for(int i=first; i<now.Count; i++)	res.Add(now[i]);
			// 올려 보는 중(마지막 줄이 화면 밖으로 밀린 때)에는 꼬리를 바꾸지 않아야 하므로 여기까지 온 때만 바꾼다
			m_tail	= get_tail(now);
			return res;
		}
		static private List<string> get_tail(List<string> now){	return now.GetRange(Math.Max(0, now.Count - TAIL), Math.Min(TAIL, now.Count));	}
		/*-------------------------------------------------------------------------
		 tail 의 뒤가 now 의 몇째 줄부터인가. 없으면 -1
		 앞에서 본 줄들을 통째로 밀어 가며 가장 잘 맞는 자리를 고른다. 마지막 줄 하나만 찾으면 같은 글이 되풀이될 때
		 새로 나온 줄을 이미 본 줄로 알았다("퀘스트 정보를 입수했습니다."가 두 번. 사용자의 화면 2027-01-01)
		---------------------------------------------------------------------------*/
		static private int find_after(List<string> now, List<string> tail)
		{
			int		found	= -1;
			double	best	= 0;
			for(int n=0; n<tail.Count+now.Count-1; n++){
				int	k	= (n < tail.Count)? n: tail.Count - 1 - n;		// 올라간 줄 수. 0, 1, 2 … 다음에 -1, -2 …(위로 더 보인다)
				int	from	= Math.Max(0, -k), to = Math.Min(now.Count, tail.Count - k), hit = 0;
				for(int i=from; i<to; i++)	if(is_same(now[i], tail[i + k]))	hit++;
				double	score	= hit - 1.5 * (to - from - hit);		// 글자 인식이 달리 읽은 줄은 조금 봐준다
				if(score > best){	best	= score;	found	= tail.Count - k;	}
			}
			return found;
		}
		/*-------------------------------------------------------------------------
		 꼬리가 보이지 않는다. 올려 보는 중이면 기다려야 하고, 읽는 사이에 글이 화면보다 많이 지나갔으면
		 기다려도 다시 나오지 않는다. 글이 30초 넘게 세 번 이상 아래로만 이어지면 지나간 것으로 보고 거기서부터 받는다
		 (올려 보았다가 천천히 내리는 것과는 이것으로 가린다). 그 사이에 지나간 글은 받지 않는다
		---------------------------------------------------------------------------*/
		private int find_lost(List<string> now, int tick)
		{
			int	next	= (m_lost == null)? -1: find_after(now, m_lost);
			if((next >= 0) && (next >= now.Count))	return -1;		// 새로 나온 줄이 없다
			m_lost	= get_tail(now);
			if(next < 0){
				m_lost_steps	= 0;
				return -1;
			}
			if(m_lost_steps++ == 0)	m_lost_tick	= tick;
			return ((m_lost_steps >= LOST_STEPS) && (unchecked(tick - m_lost_tick) >= LOST_TIME))? next: -1;
		}
		static public change Parse(string line, IList<string> names)
		{
			Match	m	= RE.Match(line);
			if(!m.Success)	return null;
			string	sea	= find_name(m.Groups[1].Value.Replace(" ", ""), names);
			if(sea == null)	return null;
			bool	is_back	= m.Groups[3].Value.StartsWith("으로");
			int		type	= (m.Groups[2].Value == "안전")? 1: (m.Groups[2].Value == "무법")? 2: 0;
			if(is_back != (type == 0))	return null;
			change	c	= new change();
			c.sea		= sea;
			c.type		= type;
			return c;
		}
		// 한 글자까지는 달리 읽혀도 받는다. "서해안/동해안"처럼 어느 쪽인지 알 수 없으면 버린다
		static private string find_name(string text, IList<string> names)
		{
			string	best	= null;
			int		min		= 2;
			bool	is_tie	= false;
			foreach(string n in names){
				string	key	= n.Replace(" ", "");
				int		d	= distance(text, key);
				if((d > 0) && (key.Length < 4))	continue;
				if(d < min){
					min		= d;
					best	= n;
					is_tie	= false;
				}else if((d == min) && (d < 2)){
					is_tie	= true;
				}
			}
			return is_tie? null: best;
		}
		static public bool is_same(string a, string b)
		{
			return (a == b) || ((Math.Abs(a.Length - b.Length) <= 2) && (distance(a, b) * 5 <= Math.Max(a.Length, b.Length)));		// 글자 수도 본다("치이는 퀘스트 정보를…"은 내 것이 아니다)
		}
		static private int distance(string a, string b)
		{
			int[]	p	= new int[b.Length + 1];
			for(int j=0; j<=b.Length; j++)	p[j]	= j;
			for(int i=1; i<=a.Length; i++){
				int	diag	= p[0];
				p[0]	= i;
				for(int j=1; j<=b.Length; j++){
					int	up	= p[j];
					p[j]	= Math.Min(Math.Min(p[j], p[j - 1]) + 1, diag + ((a[i - 1] == b[j - 1])? 0: 1));
					diag	= up;
				}
			}
			return p[b.Length];
		}
	}
}
