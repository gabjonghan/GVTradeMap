/*-------------------------------------------------------------------------

 캐릭터 명단 (사용자 결정 2026-12-31)

 게임에서 이름을 읽을 때마다 저절로 넣는다. 32 명까지이고 캐릭터마다 비트 번호(id, 0~31)를 하나 갖는다.
 끝낸 것은 항목마다 uint 하나에 "이 비트의 캐릭터가 끝냈다"로 적는다(game_info).
 지우면 그 비트를 모두 끄고, 다음에 넣는 캐릭터가 가장 낮은 빈 번호에 들어간다. 순서는 바꾸지 않는다.
 이자일수, 조선, 원래 서버·지금 서버, 국가, 타이머, 항해 계획도 캐릭터를 따라간다.
 1P·2P 는 게임을 켠 순서일 뿐이고(gvo_clients), Slot(0), Slot(1) 이 그 자리에 있는 캐릭터다.

 temp\characters.txt: 번호<탭>이름<탭>원래 서버<탭>지금 서버<탭>국가<탭>이자일수<탭>조선 중<탭>배 이름<탭>조선일수<탭>마지막으로 본 때
 첫 줄은 "#slot<탭>1P 의 번호<탭>2P 의 번호"(다시 켰을 때 이름을 읽기 전까지 쓴다)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	public class char_profile
	{
		public readonly int			id;					// 비트 번호
		public string				name	= "";		// 아직 읽지 못했으면 ""
		public GvoWorldInfo.Server	home	= GvoWorldInfo.Server.Helene;	// 원래 서버
		public GvoWorldInfo.Server	server	= GvoWorldInfo.Server.Helene;	// 지금 있는 서버(크로스 서버)
		public GvoWorldInfo.Country	country	= GvoWorldInfo.Country.Unknown;	// 아직 모르면 Unknown
		public DateTime				seen	= DateTime.MinValue;
		// 마지막으로 있던 곳. 앱을 다시 켠 뒤 화면을 읽기 전까지 출발지로 쓴다. 바다였으면 last_place 가 ""
		public string				last_place	= "";
		public Point				last_pos	= new Point(-1, -1);
		public DateTime				last_save;
		// 카운터가 적어 두는 값
		public int					interest_days, build_days;
		public bool					is_build;
		public string				build_name	= "";
		public interest_days			Interest;
		public gvo_build_ship_counter	Build;

		public char_profile(int id){	this.id	= id;	}
		public void Start()
		{
			Interest	= new interest_days(this);
			Build		= new gvo_build_ship_counter(this);
		}
		public bool IsCross{		get{	return home != server;	}}
		public string DisplayName{	get{	return (name != "")? name: "이름 모름";	}}
		// 고르는 목록에 쓰는 이름: "헬레네 프랑스 쑝이"(사용자 결정 2026-12-31)
		public string FullName{
			get{	return GvoWorldInfo.GetServerString(server) + " " + ((country == GvoWorldInfo.Country.Unknown)? "": GvoWorldInfo.GetCountryString(country) + " ") + DisplayName + (IsCross? " (원래 " + GvoWorldInfo.GetServerString(home) + ")": "");	}
		}
		public string PlanFile{		get{	return (id == 0)? def.VOYAGE_PLAN_FULLFNAME: (id == 1)? def.VOYAGE_PLAN2_FULLFNAME: def.VOYAGE_PLANS_PATH + "plan_" + id.ToString() + ".txt";	}}
	}

	public class char_list
	{
		public const int	MAX	= 32;
		static public char_list		Instance;

		private readonly List<char_profile>	m_list	= new List<char_profile>();
		private readonly char_profile[]		m_slot	= new char_profile[2];
		private string						m_fname	= "";

		public List<char_profile> List{		get{	return m_list;	}}		// 번호 순서
		public int Named{					get{	return m_list.FindAll(delegate(char_profile p){	return p.name != "";	}).Count;	}}
		// 지금 1P(0)·2P(1) 자리에 있는 캐릭터. 게임이 꺼져 있으면 마지막에 있던 캐릭터
		public char_profile this[int slot]{	get{	return m_slot[slot];	}}
		public readonly bool[]		IsRead	= new bool[2];		// 그 자리의 게임 창에서 이름을 읽었다
		public Func<char_profile, bool>	Removed;		// 지울 캐릭터의 기록을 치운다. 백업하지 못했으면 false(지우지 않는다)

		public char_profile Get(int id){	return m_list.Find(delegate(char_profile p){	return p.id == id;	});	}
		public char_profile Find(string name){	return (name == "")? null: m_list.Find(delegate(char_profile p){	return p.name == name;	});	}
		// 사용자가 자리에 놓을 캐릭터를 골랐다. 바뀌었으면 true
		public bool Put(int slot, char_profile p)
		{
			if((m_slot[slot] == p) || IsRead[slot])	return false;
			if(m_slot[1 - slot] == p){
				if(IsRead[1 - slot])	return false;
				m_slot[1 - slot]	= m_slot[slot];
			}
			m_slot[slot]	= p;
			return true;
		}
		// 1P 와 2P 를 맞바꾼다
		public void Swap()
		{
			Array.Reverse(m_slot);
			Array.Reverse(IsRead);
		}
		public int SlotOf(char_profile p){	return Array.IndexOf(m_slot, p);	}

		// 새 캐릭터. 가득 찼으면 가장 오래 보이지 않은 캐릭터를 지우고 그 자리에 넣는다. 지우지 못했으면 null
		public char_profile Add(string name)
		{
			if(m_list.Count >= MAX){
				char_profile	old	= null;
				foreach(char_profile p in m_list){
					if((SlotOf(p) < 0) && ((old == null) || (p.seen < old.seen)))	old	= p;
				}
				if(!Remove(old))	return null;
			}
			int	id	= 0;
			while(Get(id) != null)	id++;
			char_profile	n	= new char_profile(id);
			n.name	= name;
			n.seen	= DateTime.Now;		// 방금 넣은 캐릭터가 "가장 오래된 것"으로 지워지지 않게
			if(m_slot[0] != null){	n.home	= n.server	= m_slot[0].server;	}
			n.Start();
			m_list.Insert(id, n);		// 빈 번호 가운데 가장 낮은 것이므로 번호가 곧 자리다
			delete_plan(n);		// 그 번호를 쓰던 캐릭터의 계획
			return n;
		}
		static private void delete_plan(char_profile p)
		{
			try{
				if(File.Exists(p.PlanFile))	File.Delete(p.PlanFile);
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}
		// 지금 자리에 있는 캐릭터는 지울 수 없다. 지우기 전의 백업에 실패해도 지우지 않는다
		public bool Remove(char_profile p)
		{
			if((p == null) || (SlotOf(p) >= 0))	return false;
			if((Removed != null) && !Removed(p))	return false;
			m_list.Remove(p);
			delete_plan(p);
			return true;
		}
		/*-------------------------------------------------------------------------
		 slot 의 창에서 name 을 읽었다. 그 자리의 캐릭터가 바뀌었으면 true. added 는 새로 넣은 캐릭터
		---------------------------------------------------------------------------*/
		public bool SetSlot(int slot, string name, bool is_other_same, out char_profile added)
		{
			added	= null;
			char_profile	now	= m_slot[slot], other = m_slot[1 - slot], p = Find(name);
			if((name == "") || (now.name == name))	return false;
			if(p == null){
				// 이름을 모른 채 쌓인 기록이 있으면 그것이 이 캐릭터의 것이 된다
				p	= (now.name == "")? now: m_list.Find(delegate(char_profile x){	return (x.name == "") && (x != other);	});
				if(p == null)	p	= Add(name);
				if(p == null)	return false;		// 가득 찼는데 자리를 비우지 못했다. 부른 쪽이 Find 로 안다
				p.name	= name;
				added	= p;
			}
			if(p == now)	return false;
			if(p == other){
				if(is_other_same)	return false;		// 다른 창도 같은 이름이다(서버가 다른 같은 이름). 가릴 수 없다
				m_slot[1 - slot]	= now;
			}
			m_slot[slot]	= p;
			return true;
		}

		/*-------------------------------------------------------------------------
		 읽기 / 쓰기
		---------------------------------------------------------------------------*/
		public void Load(string fname, GlobalSettings s)
		{
			m_fname		= fname;
			Instance	= this;
			int	s0	= 0, s1	= 1;
			try{
				string[]	all	= safe_file.ReadLines(fname);
				foreach(string line in all){
					string[]	a	= line.Split('\t');
					if((a[0] == "#slot") && (a.Length >= 3)){	int.TryParse(a[1], out s0);	int.TryParse(a[2], out s1);	continue;	}
					int	id;
					if((a.Length < 9) || !int.TryParse(a[0], out id) || (id < 0) || (id >= MAX) || (Get(id) != null))	continue;
					char_profile	p	= new char_profile(id);
					p.name		= a[1];
					p.home		= to_server(a[2], s.server);
					p.server	= to_server(a[3], p.home);
					p.country	= GvoWorldInfo.GetCountryFromString(a[4]);
					int.TryParse(a[5], out p.interest_days);
					p.is_build	= a[6] == "1";
					p.build_name	= a[7];
					int.TryParse(a[8], out p.build_days);
					if(a.Length > 9)	DateTime.TryParseExact(a[9], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out p.seen);
					int	x, y;
					if(a.Length > 10)	p.last_place	= a[10];
					if((a.Length > 12) && int.TryParse(a[11], out x) && int.TryParse(a[12], out y))	p.last_pos	= new Point(x, y);
					m_list.Add(p);
				}
				if((m_list.Count == 0) && (all.Length > 0))	safe_file.MarkUnread(fname);		// 알아볼 수 없는 파일이다. 덮기 전에 남긴다
			}catch(Exception ex){
				safe_file.MarkUnread(fname);
				Console.WriteLine(ex.ToString());
			}
			// 명단이 없던 판의 기록은 1P 의 것이다. 명단이 있으면 0번이 비어 있어도(지운 것이다) 되살리지 않는다
			if(m_list.Count == 0){
				char_profile	p	= new char_profile(0);
				p.name			= s.char_main;
				p.interest_days	= s.interest_days;
				p.is_build		= s.is_now_build_ship;
				p.build_name	= s.build_ship_name;
				p.build_days	= s.build_ship_days;
				p.home	= p.server	= s.old_server[0];
				p.country	= s.old_country[0];
				m_list.Add(p);
			}
			// 2P 의 자리도 비워 두지 않는다
			if(m_list.Count < 2){
				char_profile	p	= new char_profile((Get(1) == null)? 1: 0);
				p.name	= (p.id == 1)? s.char_sub: "";
				p.home	= p.server	= s.old_server[p.id];
				if(p.name != "")	p.country	= s.old_country[p.id];
				m_list.Add(p);
			}
			m_list.Sort(delegate(char_profile x, char_profile y){	return x.id.CompareTo(y.id);	});
			foreach(char_profile p in m_list)	p.Start();
			m_slot[0]	= Get(s0) ?? m_list[0];
			m_slot[1]	= Get(s1);
			if((m_slot[1] == null) || (m_slot[1] == m_slot[0]))	m_slot[1]	= m_list.Find(delegate(char_profile p){	return p != m_slot[0];	});
		}
		static private GvoWorldInfo.Server to_server(string str, GvoWorldInfo.Server def_server)
		{
			GvoWorldInfo.Server	v	= GvoWorldInfo.GetServerFromString(str);
			return (v == GvoWorldInfo.Server.Unknown)? def_server: v;
		}
		public bool Save()
		{
			if(m_fname == "")	return true;
			try{
				StringBuilder	sb	= new StringBuilder();
				sb.Append("#slot\t").Append(m_slot[0].id).Append('\t').Append(m_slot[1].id).Append("\r\n");
				foreach(char_profile p in m_list){
					p.Interest.Store();
					p.Build.Store();
					sb.Append(p.id).Append('\t').Append(p.name.Replace('\t', ' ')).Append('\t').Append(p.home).Append('\t').Append(p.server).Append('\t').Append(p.country).Append('\t');
					sb.Append(p.interest_days).Append('\t').Append(p.is_build? "1": "0").Append('\t').Append(p.build_name.Replace('\t', ' ')).Append('\t').Append(p.build_days).Append('\t');
					sb.Append(p.seen.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append('\t');
					sb.Append(p.last_place.Replace('\t', ' ')).Append('\t').Append(p.last_pos.X).Append('\t').Append(p.last_pos.Y).Append("\r\n");
				}
				safe_file.WriteText(m_fname, sb.ToString());
				return true;
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
				return false;
			}
		}
	}
}
