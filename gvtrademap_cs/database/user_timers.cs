/*-------------------------------------------------------------------------

 사용자 타이머
 타로 카드, 기간제 아이템처럼 실제 시간으로 끝나는 것을 사용자가 직접 적어 둔다
 (사용자 결정 2026-12-27: 직접 입력 방식부터. 게임 화면에서 읽지 않는다)
 temp\timers.txt 에 "종류<탭>이름<탭>끝나는 시각<탭>길이(초)<탭>알린 것" 으로 저장한다.
 뒤에 캐릭터 명단의 번호가 붙는다(없으면 0).
 앱을 꺼 둔 동안에도 흐르고, 켰을 때 이미 끝난 것은 한 번 알린다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	public class user_timers
	{
		static public readonly string[] KINDS = new string[] { "타로 카드", "기간제 아이템", "그 밖" };
		private const int NOTE_DAY = 1, NOTE_SOON = 2, NOTE_DONE = 4;		// 알린 것(하루 전, 10분 전, 끝)
		private const double SOON_MINUTES = 10;

		public class timer
		{
			public string	kind	= KINDS[2];
			public string	name	= "";
			public DateTime	end;
			public long		seconds;		// 처음 넣은 길이("다시 시작"에 쓴다)
			public int		noted;
			public int		chr;			// 캐릭터 명단의 번호

			public TimeSpan Remain{		get{	return end - DateTime.Now;	}}
			public bool IsDone{			get{	return DateTime.Now >= end;	}}

			// 막대에 쓰는 남은 시간(가장 큰 단위 하나)
			public string RemainShort{
				get{
					TimeSpan	t	= Remain;
					if(t.Ticks <= 0)			return "끝";
					if(t.TotalDays >= 1)		return ((int)t.TotalDays).ToString() + "일";
					if(t.TotalHours >= 1)		return ((int)t.TotalHours).ToString() + "시간";
					if(t.TotalMinutes >= 1)		return ((int)t.TotalMinutes).ToString() + "분";
					return "1분 미만";
				}
			}
			// 목록과 툴팁에 쓰는 남은 시간
			public string RemainLong{
				get{
					TimeSpan	t	= Remain;
					if(t.Ticks <= 0)	return "끝남";
					string	str	= "";
					if(t.Days > 0)					str	+= t.Days.ToString() + "일 ";
					if((t.Days > 0) || (t.Hours > 0))	str	+= t.Hours.ToString() + "시간 ";
					return str + t.Minutes.ToString() + "분";
				}
			}
			public string EndString{	get{	return end.ToString("MM/dd(ddd) HH:mm", CultureInfo.GetCultureInfo("ko-KR"));	}}

			// 지금부터 다시 센다
			public void Start(TimeSpan length)
			{
				seconds	= (long)length.TotalSeconds;
				SetEnd(DateTime.Now + length);
			}
			// 끝나는 시각을 정한다. 이미 지난 알림은 알린 것으로 친다
			public void SetEnd(DateTime time)
			{
				end		= time;
				noted	= 0;
				TimeSpan	t	= Remain;
				if(t.TotalDays < 1)					noted	|= NOTE_DAY;
				if(t.TotalMinutes < SOON_MINUTES)	noted	|= NOTE_SOON;
				if(seconds <= 0)	seconds	= Math.Max(0, (long)t.TotalSeconds);
			}
		}

		private List<timer>	m_list	= new List<timer>();
		private string		m_fname	= "";

		// 캐릭터가 여럿이면 누구의 것인지 이름 앞에 적는다
		public string Who(timer t)
		{
			char_profile	p	= char_list.Instance.Get(t.chr);
			return ((p == null) || (char_list.Instance.Named <= 1))? "": p.DisplayName + " ";
		}
		public List<timer> List{	get{	return m_list;	}}

		// 끝나는 순서
		public List<timer> Sorted{
			get{
				List<timer>	list	= new List<timer>(m_list);
				list.Sort(delegate(timer a, timer b){	return a.end.CompareTo(b.end);	});
				return list;
			}
		}

		/*-------------------------------------------------------------------------
		 알릴 것을 꺼낸다(한 번씩만 나온다)
		---------------------------------------------------------------------------*/
		public List<string> TakeAlerts()
		{
			List<string>	res		= null;
			bool			changed	= false;
			foreach(timer t in m_list){
				TimeSpan	r	= t.Remain;
				string		str	= null;
				if(r.Ticks <= 0){
					if((t.noted & NOTE_DONE) == 0)	str	= "타이머 끝: " + Who(t) + t.name;
					if(t.noted != (NOTE_DAY | NOTE_SOON | NOTE_DONE)){	t.noted	= NOTE_DAY | NOTE_SOON | NOTE_DONE;	changed	= true;	}
				}else if(r.TotalMinutes < SOON_MINUTES){
					if((t.noted & NOTE_SOON) == 0){
						str		= "타이머: " + Who(t) + t.name + " - " + t.RemainShort + " 남았습니다";
						t.noted	|= NOTE_DAY | NOTE_SOON;
						changed	= true;
					}
				}else if(r.TotalDays < 1){
					if((t.noted & NOTE_DAY) == 0){
						str		= "타이머: " + Who(t) + t.name + " - 하루 남았습니다 (" + t.EndString + ")";
						t.noted	|= NOTE_DAY;
						changed	= true;
					}
				}
				if(str != null){
					if(res == null)	res	= new List<string>();
					res.Add(str);
				}
			}
			if(changed)	Save();
			return res;
		}

		/*-------------------------------------------------------------------------
		 읽기 / 쓰기
		---------------------------------------------------------------------------*/
		public void Load(string fname)
		{
			m_fname	= fname;
			m_list.Clear();
			if(!File.Exists(fname))	return;
			try{
				foreach(string line in File.ReadAllLines(fname, Encoding.UTF8)){
					string[]	a	= line.Split('\t');
					if(a.Length < 5)	continue;
					timer	t	= new timer();
					t.kind	= a[0];
					t.name	= a[1];
					if(!DateTime.TryParseExact(a[2], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t.end))	continue;
					long.TryParse(a[3], out t.seconds);
					int.TryParse(a[4], out t.noted);
					if(a.Length > 5)	int.TryParse(a[5], out t.chr);
					m_list.Add(t);
				}
			}catch{
			}
		}

		public void Save()
		{
			if(m_fname == "")	return;
			try{
				StringBuilder	sb	= new StringBuilder();
				foreach(timer t in m_list){
					sb.Append(t.kind.Replace('\t', ' ')).Append('\t').Append(t.name.Replace('\t', ' ')).Append('\t');
					sb.Append(t.end.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append('\t');
					sb.Append(t.seconds).Append('\t').Append(t.noted).Append('\t').Append(t.chr).Append("\r\n");
				}
				Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(m_fname)));
				File.WriteAllText(m_fname, sb.ToString(), Encoding.UTF8);
			}catch{
			}
		}
	}
}
