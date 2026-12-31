/*-------------------------------------------------------------------------

 게임 이벤트의 일정(사용자 요청 2026-12-30)
 황제 투표, 대해전, 배틀 캠페인, 아카데미 논전처럼 정해진 때에 열리는 것을 사용자가 직접 적어 둔다.
 왼쪽 창의 세계 > 이벤트 탭(window/board_window.cs)에 가까운 것부터 보이고, 10분 전과 시작할 때 알린다.
 temp\events.txt 에 "종류<탭>이름<탭>반복<탭>요일<탭>첫 시작<탭>길이(분)<탭>알림<탭>알린 것<탭>메모<탭>서버(비었으면 모든 서버)" 로 저장한다.
 종류를 더하려면 KINDS 에 넣는다(이름으로 저장하므로 순서는 바꿔도 된다)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	public class game_events
	{
		static public readonly string[] KINDS = new string[] { "황제 투표", "대해전", "배틀 캠페인", "아카데미 논전", "철도 이벤트", "배수 이벤트", "기간 이벤트", "그 밖" };
		// 종류를 고르면 이름 칸에서 고를 수 있는 말(직접 적어도 된다). 배수 이벤트는 연휴에 자주 열린다
		static public string[] GetNames(string kind)
		{
			if(kind == "배수 이벤트")	return new string[]{ "경험치 2배", "스킬 숙련도 2배", "명성 2배", "모두 2배" };
			return new string[0];
		}
		// 며칠 동안 한 번 이어지는 종류
		static public bool IsPeriod(string kind){	return (kind == "배수 이벤트") || (kind == "기간 이벤트") || (kind == "철도 이벤트");	}
		public enum repeat { once, daily, weekly, biweekly }		// 저장하므로 순서를 바꾸지 말 것
		static public readonly string[] REPEATS = new string[] { "한 번", "매일", "매주", "2주마다" };
		private const double SOON_MINUTES = 10;

		public class entry
		{
			public string	kind	= KINDS[0];
			public string	name	= "";
			public repeat	rep		= repeat.weekly;
			public int		days;				// 요일(비트. 일요일이 1). 매주·2주마다에 쓴다
			public DateTime	start;				// 처음 시작하는 때. 되풀이할 때도 시각은 이것을 따른다
			public int		minutes	= 60;		// 길이
			public bool		is_alert	= true;
			public string	noted	= "";		// 알린 것: "시작 시각틱:1(10분 전) 또는 2(시작)"
			public string	memo	= "";
			public GvoWorldInfo.Server	server	= GvoWorldInfo.Server.Unknown;		// Unknown 이면 모든 서버
			public bool IsFor(GvoWorldInfo.Server s){	return (server == GvoWorldInfo.Server.Unknown) || (server == s);	}

			public string Title{	get{	return (name != "")? name: kind;	}}

			// now 에 진행 중이거나 다음에 열리는 때. 없으면 false(지나간 한 번짜리)
			public bool Next(DateTime now, out DateTime from)
			{
				from	= start;
				if(rep == repeat.once)	return start.AddMinutes(minutes) > now;
				if(start > now)	now	= start;		// 처음 시작하기 전이면 그때부터 찾는다
				DateTime	day	= now.Date.AddDays(-(minutes / 1440 + 1));
				for(int i=0; i<400; i++, day=day.AddDays(1)){
					from	= day + start.TimeOfDay;
					if((from < start) || (from.AddMinutes(minutes) <= now) || !is_on(day))	continue;
					return true;
				}
				return false;
			}
			private bool is_on(DateTime day)
			{
				if(rep == repeat.daily)	return true;
				if((days & (1 << (int)day.DayOfWeek)) == 0)	return false;
				if(rep == repeat.weekly)	return true;
				// 2주마다: 첫 시작이 든 주(일요일부터)에서 짝수 번째 주
				int	week	= (int)(day - start.Date.AddDays(-(int)start.DayOfWeek)).TotalDays / 7;
				return (week & 1) == 0;
			}
			public string RepeatText{
				get{
					string	time	= start.ToString("HH:mm");
					if(rep == repeat.once)	return start.ToString("M'/'d(ddd) HH:mm", KO);
					if(rep == repeat.daily)	return "매일 " + time;
					string	s	= "";
					for(int i=0; i<7; i++)	if((days & (1 << i)) != 0)	s	+= "일월화수목금토"[i];
					return REPEATS[(int)rep] + " " + s + " " + time;
				}
			}
		}
		static private readonly CultureInfo	KO	= CultureInfo.GetCultureInfo("ko-KR");

		// 남은 시간("3일 4시간", "2시간 5분", "8분")
		static public string SpanText(TimeSpan t)
		{
			if(t.TotalDays >= 1)	return ((int)t.TotalDays).ToString() + "일" + ((t.Hours > 0)? " " + t.Hours.ToString() + "시간": "");
			if(t.TotalHours >= 1)	return t.Hours.ToString() + "시간" + ((t.Minutes > 0)? " " + t.Minutes.ToString() + "분": "");
			return Math.Max(1, (int)Math.Ceiling(t.TotalMinutes)).ToString() + "분";
		}
		static public string TimeText(DateTime t)
		{
			return t.ToString((t.Date == DateTime.Now.Date)? "오늘 HH:mm": "M'/'d(ddd) HH:mm", KO);
		}

		private List<entry>	m_list	= new List<entry>();
		private string		m_fname	= "";
		public List<entry> List{	get{	return m_list;	}}

		// 진행 중인 것, 가까운 것 순서. 지나간 것은 맨 뒤
		public List<entry> GetSorted(GvoWorldInfo.Server server)
		{
			DateTime	now	= DateTime.Now;
			Dictionary<entry, DateTime>	key	= new Dictionary<entry, DateTime>();
			List<entry>	res	= m_list.FindAll(delegate(entry e){	return e.IsFor(server);	});
			foreach(entry e in res){
				DateTime	from;
				key[e]	= e.Next(now, out from)? from: DateTime.MaxValue;
			}
			res.Sort(delegate(entry a, entry b){	return (key[a] != key[b])? key[a].CompareTo(key[b]): String.Compare(a.Title, b.Title);	});
			return res;
		}
		// 진행 중이거나 하루 안에 시작하는 것의 수(탭 이름 옆)
		public int CountSoon(GvoWorldInfo.Server server)
		{
			DateTime	now	= DateTime.Now, from;
			int	n	= 0;
			foreach(entry e in m_list)	if(e.IsFor(server) && e.Next(now, out from) && ((from - now).TotalHours < 24))	n++;
			return n;
		}
		// 알릴 것(한 번씩만). 앱을 켰을 때 이미 진행 중인 것도 한 번 알린다
		// is_mine: 알릴 서버인가(1P·2P 가 있는 서버와 보고 있는 서버)
		public List<string> TakeAlerts(Predicate<entry> is_mine)
		{
			List<string>	res	= null;
			DateTime	now	= DateTime.Now, from;
			foreach(entry e in m_list){
				if(!e.is_alert || !is_mine(e) || !e.Next(now, out from) || ((from - now).TotalMinutes > SOON_MINUTES))	continue;
				bool	is_on	= from <= now;
				string	key		= from.Ticks.ToString() + ":";
				if((e.noted == key + "2") || (!is_on && (e.noted == key + "1")))	continue;
				e.noted	= key + (is_on? "2": "1");
				if(res == null)	res	= new List<string>();
				res.Add(is_on? "이벤트 진행 중: " + e.Title + " - " + SpanText(from.AddMinutes(e.minutes) - now) + " 남았습니다"
							: "이벤트: " + e.Title + " - " + SpanText(from - now) + " 뒤에 시작합니다");
			}
			if(res != null)	Save();
			return res;
		}

		public void Load(string fname)
		{
			m_fname	= fname;
			m_list.Clear();
			if(!File.Exists(fname))	return;
			try{
				foreach(string line in File.ReadAllLines(fname, Encoding.UTF8)){
					string[]	a	= line.Split('\t');
					int			rep, minutes, days;
					entry		e	= new entry();
					if((a.Length < 9) || !int.TryParse(a[2], out rep) || !int.TryParse(a[3], out days) || !int.TryParse(a[5], out minutes))	continue;
					if(!DateTime.TryParseExact(a[4], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out e.start))	continue;
					e.kind		= a[0];
					e.name		= a[1];
					e.rep		= (repeat)Math.Max(0, Math.Min(REPEATS.Length - 1, rep));
					e.days		= days & 127;
					e.minutes	= Math.Max(1, minutes);
					e.is_alert	= a[6] != "0";
					e.noted		= a[7];
					e.memo		= a[8];
					if(a.Length > 9)	e.server	= GvoWorldInfo.GetServerFromString(a[9]);
					m_list.Add(e);
				}
			}catch{
			}
		}
		public void Save()
		{
			if(m_fname == "")	return;
			try{
				StringBuilder	sb	= new StringBuilder();
				foreach(entry e in m_list){
					string[]	a	= new string[]{ e.kind, e.name, ((int)e.rep).ToString(), e.days.ToString(), e.start.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
						e.minutes.ToString(), e.is_alert? "1": "0", e.noted, e.memo, (e.server == GvoWorldInfo.Server.Unknown)? "": e.server.ToString() };
					for(int i=0; i<a.Length; i++)	a[i]	= a[i].Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
					sb.Append(String.Join("\t", a)).Append("\r\n");
				}
				Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(m_fname)));
				File.WriteAllText(m_fname, sb.ToString(), Encoding.UTF8);
			}catch{
			}
		}
	}
}
