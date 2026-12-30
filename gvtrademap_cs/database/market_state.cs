/*-------------------------------------------------------------------------

 도시의 폭락·폭등 상태
 교역소 주인의 말("지금 공예품이 대폭락이야")에서 얻은, 도시의 품목 종류별 상태를 기억한다.
 temp\market_state.txt 에 "도시<탭>종류<탭>상태<탭>시각" 으로 저장한다.
 얼마나 이어지는지 확인된 자료가 없어, 하루가 지난 것은 보이지 않고 툴팁에 지난 시간을 함께 쓴다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	public class market_state
	{
		// surplus: 폭락이 풀려 가는 마지막 단계(교역소 주인이 "남아돌고 있어"라고 한다. 대폭락 → 폭락 → 남아돎)
		public enum state { crash, big_crash, boom, big_boom, surplus }
		private static readonly string[] NAMES = new string[] { "폭락", "대폭락", "폭등", "대폭등", "남돌" };
		static public string GetName(state st){	return NAMES[(int)st];	}
		private const double KEEP_HOURS = 3;		// 3시간이 넘으면 지운다(사용자 결정 2026-12-25)

		public class entry
		{
			public string	city;
			public string	category;		// 품목 종류(공예품, 식료품 …)
			public state	st;
			public DateTime	time;

			public string Text{			get{	return category + " " + NAMES[(int)st];	}}
			public bool IsCrash{		get{	return (st == state.crash) || (st == state.big_crash) || (st == state.surplus);	}}
			public bool IsBig{			get{	return (st == state.big_crash) || (st == state.big_boom);	}}
			// 폭락은 파랑, 폭등은 주황(게임의 하락·상승 화살표와 같은 쪽). "대"는 진하게
			public Color Color{
				get{
					if(st == state.surplus)	return Color.FromArgb(255, 110, 150, 190);
					if(IsCrash)	return IsBig? Color.FromArgb(255, 20, 80, 190): Color.FromArgb(255, 60, 130, 215);
					return IsBig? Color.FromArgb(255, 205, 60, 20): Color.FromArgb(255, 225, 125, 30);
				}
			}
			// 오래될수록 흐려지는 색(30분까지는 그대로, 3시간에 가장 흐리다. 흰 바탕 쪽으로 65% 까지)
			public Color FadedColor{
				get{
					Color	c	= Color;
					double	t	= ((DateTime.Now - time).TotalMinutes - 30) / (KEEP_HOURS * 60 - 30);
					t	= Math.Max(0, Math.Min(1, t)) * 0.65;
					return Color.FromArgb(255, (int)(c.R + (225 - c.R) * t), (int)(c.G + (225 - c.G) * t), (int)(c.B + (225 - c.B) * t));
				}
			}
			// 띠에 쓰는 짧은 시간("12분 전", "2시간 전")
			public string ShortElapsed{
				get{
					TimeSpan	t	= DateTime.Now - time;
					if(t.TotalMinutes < 1)	return "방금";
					if(t.TotalHours < 1)	return ((int)t.TotalMinutes).ToString() + "분 전";
					return ((int)t.TotalHours).ToString() + "시간 전";
				}
			}
			public string ElapsedText{
				get{
					TimeSpan	t	= DateTime.Now - time;
					if(t.TotalMinutes < 1)	return "방금";
					if(t.TotalHours < 1)	return ((int)t.TotalMinutes).ToString() + "분 전";
					return ((int)t.TotalHours).ToString() + "시간 " + t.Minutes.ToString() + "분 전";
				}
			}
		}

		private List<entry>	m_list	= new List<entry>();
		private bool		m_is_changed;

		// 상태의 이름("대폭락" 등)으로 state 를 얻는다. 긴 이름부터 본다
		static public bool TryParseState(string text, out state st)
		{
			st	= state.crash;
			if((text.IndexOf("남아돌", StringComparison.Ordinal) >= 0) || (text.IndexOf("남아돎", StringComparison.Ordinal) >= 0)){	st	= state.surplus;	return true;	}
			int[]	order	= new int[]{ 1, 3, 0, 2, 4 };
			foreach(int i in order){
				if(text.IndexOf(NAMES[i], StringComparison.Ordinal) < 0)	continue;
				st	= (state)i;
				return true;
			}
			return false;
		}

		public void Set(string city, string category, state st)
		{
			Set(city, category, st, DateTime.Now);
		}
		public void Set(string city, string category, state st, DateTime time)
		{
			Clear(city, category);
			entry	e	= new entry();
			e.city		= city;
			e.category	= category;
			e.st		= st;
			e.time		= time;
			m_list.Add(e);
			m_is_changed	= true;
		}
		public void Clear(string city, string category)
		{
			for(int i=m_list.Count-1; i>=0; i--){
				if((m_list[i].city == city) && (m_list[i].category == category)){
					m_list.RemoveAt(i);
					m_is_changed	= true;
				}
			}
		}

		// 모든 도시의 상태. 새 것부터
		public List<entry> GetAll()
		{
			List<entry>	list	= m_list.FindAll(delegate(entry e){	return (DateTime.Now - e.time).TotalHours <= KEEP_HOURS;	});
			list.Sort(delegate(entry a, entry b){	return b.time.CompareTo(a.time);	});
			return list;
		}
		// 그 도시의 상태. 새 것부터
		public List<entry> Get(string city)
		{
			List<entry>	list	= new List<entry>();
			for(int i=m_list.Count-1; i>=0; i--){
				entry	e	= m_list[i];
				if(e.city != city)	continue;
				if((DateTime.Now - e.time).TotalHours > KEEP_HOURS)	continue;
				list.Add(e);
			}
			list.Sort(delegate(entry a, entry b){	return b.time.CompareTo(a.time);	});
			return list;
		}

		public void Load(string file)
		{
			m_list.Clear();
			if(!File.Exists(file))	return;
			try{
				foreach(string line in File.ReadAllLines(file, Encoding.UTF8)){
					string[]	s	= line.Split('\t');
					if(s.Length < 4)	continue;
					int			st;
					long		ticks;
					if(!int.TryParse(s[2], out st) || (st < 0) || (st >= NAMES.Length))	continue;
					if(!long.TryParse(s[3], out ticks))	continue;
					entry	e	= new entry();
					e.city		= s[0];
					e.category	= s[1];
					e.st		= (state)st;
					e.time		= new DateTime(ticks);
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
					lines.Add(e.city + "\t" + e.category + "\t" + ((int)e.st).ToString() + "\t" + e.time.Ticks.ToString());
				}
				File.WriteAllLines(file, lines.ToArray(), Encoding.UTF8);
				m_is_changed	= false;
			}catch{
			}
		}
	}
}
