/*-------------------------------------------------------------------------

 받은 퀘스트의 기록
 캐릭터마다 게임에서 받은 퀘스트와 그 결과(달성, 포기)를 적어 둔다
 (사용자 요청 2027-01-01: 항해 계획에만 있어 계획을 비우면 사라졌다. 앱을 다시 켜도 알아야 한다)
 temp\quests.txt 에 "캐릭터 번호<탭>상태<탭>이름<탭>받은 도시<탭>받은 때<탭>끝난 때" 로 저장한다.
 끝난 것은 캐릭터마다 KEEP 개까지 남긴다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	public class quest_log
	{
		public const string		ACTIVE = "진행", DONE = "달성", GIVEN_UP = "포기";
		private const int		KEEP	= 50;
		private const string	TIME	= "yyyy-MM-dd HH:mm:ss";
		public class entry
		{
			public int		chr;
			public string	state	= ACTIVE, name = "", city = "";
			public DateTime	taken, ended;
		}
		private readonly List<entry>	m_list	= new List<entry>();
		private string		m_fname	= "";

		/// <summary>그 캐릭터가 받아 두고 아직 끝내지 않은 것. 먼저 받은 것부터</summary>
		public List<entry> GetActive(int chr){	return m_list.FindAll(delegate(entry e){	return (e.chr == chr) && (e.state == ACTIVE);	});	}
		/// <summary>끝났거나 포기한 것. 새 것부터</summary>
		public List<entry> GetEnded(int chr)
		{
			List<entry>	r	= m_list.FindAll(delegate(entry e){	return (e.chr == chr) && (e.state != ACTIVE);	});
			r.Sort(delegate(entry a, entry b){	return b.ended.CompareTo(a.ended);	});
			return r;
		}
		public bool IsActive(int chr, string name){	return find(chr, name) != null;	}
		private entry find(int chr, string name){	return m_list.Find(delegate(entry e){	return (e.chr == chr) && (e.state == ACTIVE) && (e.name == name);	});	}
		/// <summary>받았다. 이미 받아 둔 것이면 false. is_new 는 지금 새로 받은 것을 본 때다: 포기한 뒤 바로 다시 받아도 받은 때와 도시를 새로 적는다</summary>
		public bool Take(int chr, string name, string city, bool is_new = false)
		{
			entry	e	= find(chr, name);
			if(e != null){
				if((e.city == "") && (city != "")){	e.city	= city;	Save();	}
				return false;
			}
			// 포기한 줄 알았던 것이 다시 보이면 그 줄을 되살린다
			e	= m_list.Find(delegate(entry o){	return (o.chr == chr) && (o.name == name) && (o.state == GIVEN_UP) && ((DateTime.Now - o.ended).TotalMinutes < 10);	});
			if(e != null){
				e.state	= ACTIVE;
				e.ended	= DateTime.MinValue;
				if(is_new){	e.taken	= DateTime.Now;	if(city != "")	e.city	= city;	}
				Save();
				return true;
			}
			e		= new entry();
			e.chr	= chr;
			e.name	= name;
			e.city	= city;
			e.taken	= DateTime.Now;
			m_list.Add(e);
			Save();
			return true;
		}
		/// <summary>끝났다(DONE, GIVEN_UP). 받은 것으로 적혀 있지 않으면 false</summary>
		public bool End(int chr, string name, string state)
		{
			entry	e	= find(chr, name);
			if(e == null)	return false;
			e.state	= state;
			e.ended	= DateTime.Now;
			List<entry>	old	= GetEnded(chr);
			for(int i=KEEP; i<old.Count; i++)	m_list.Remove(old[i]);
			Save();
			return true;
		}
		/// <summary>끝냄을 도로 풀었다. 방금(10분) 달성으로 바뀐 것이면 다시 수행 중으로</summary>
		public bool Reopen(int chr, string name)
		{
			entry	e	= GetEnded(chr).Find(delegate(entry o){	return (o.name == name) && (o.state == DONE);	});
			if((e == null) || ((DateTime.Now - e.ended).TotalMinutes >= 10) || (find(chr, name) != null))	return false;
			e.state	= ACTIVE;
			e.ended	= DateTime.MinValue;
			Save();
			return true;
		}
		public void Remove(entry e){	if(m_list.Remove(e))	Save();	}
		public void RemoveChar(int chr){	if(m_list.RemoveAll(delegate(entry e){	return e.chr == chr;	}) > 0)	Save();	}

		public void Load(string fname)
		{
			m_fname	= fname;
			m_list.Clear();
			try{
				foreach(string line in safe_file.ReadLines(fname)){
					string[]	a	= line.Split('\t');
					entry		e	= new entry();
					if((a.Length < 6) || !int.TryParse(a[0], out e.chr) || (a[2] == ""))	continue;
					e.state	= a[1];
					e.name	= a[2];
					e.city	= a[3];
					DateTime.TryParseExact(a[4], TIME, CultureInfo.InvariantCulture, DateTimeStyles.None, out e.taken);
					DateTime.TryParseExact(a[5], TIME, CultureInfo.InvariantCulture, DateTimeStyles.None, out e.ended);
					m_list.Add(e);
				}
			}catch(Exception ex){	safe_file.MarkUnread(fname);	Console.WriteLine(ex.ToString());	}
		}
		// 바뀔 때마다 바로 쓴다. 쓰다가 꺼져도 앞의 것이 남게 새 파일에 쓰고 바꾼다
		public void Save()
		{
			if(m_fname == "")	return;
			try{
				StringBuilder	sb	= new StringBuilder();
				foreach(entry e in m_list)
					sb.Append(e.chr).Append('\t').Append(e.state).Append('\t').Append(e.name.Replace('\t', ' ')).Append('\t').Append(e.city).Append('\t')
						.Append(e.taken.ToString(TIME, CultureInfo.InvariantCulture)).Append('\t').Append(e.ended.ToString(TIME, CultureInfo.InvariantCulture)).Append("\r\n");
				safe_file.WriteText(m_fname, sb.ToString());
			}catch(Exception ex){	Console.WriteLine(ex.ToString());	}
		}
	}
}
