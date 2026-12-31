/*-------------------------------------------------------------------------

 항해 계획: 출발지 → 중계지 → … → 목적지 (사용자 요청 2026-12-30)
 지도 우클릭의 "출발지로 설정 / 중계지로 추가 / 목적지로 설정"이나 "장소 넣기" 창으로 만들고,
 퀘스트·서고 지도에서는 공략 글의 단계를 읽어 들를 곳과 거기서 할 일을 차례로 넣는다.

 배가 갈 수 없는 곳(교외, 2차 필드, 내륙 도시)은 육로 연결(world/links.xml)을 거슬러 올라가 배를 대는 곳(port)을 정한다.
 게임 화면에서 읽은 도시 이름으로 도착을, 다시 바다에 나온 것으로 끝냄을 저절로 표시한다.
 항로를 그리는 것은 route_planner, 화면은 board_window 의 "항해 계획" 묶음이다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace gvtrademap_cs
{
	public class voyage_plan
	{
		public const string		KIND_QUEST	= "퀘스트", KIND_MAP	= "지도", KIND_SURVEY	= "해역조사";

		public class stop
		{
			public string	name	= "";		// 장소 이름이나 좌표
			public Point	pos;				// 그 자리(측량 좌표)
			public string	port	= "";		// 배를 대는 곳. 바로 갈 수 있으면 name 과 같다
			public Point	port_pos;
			public bool		is_sea;				// 바다 위(해역, 좌표)
			public bool		is_done;
			public bool		is_goal;			// "목적지로 설정"으로 넣은 것(다시 설정하면 바뀐다)
			public string	quest	= "";		// 어느 퀘스트의 것인지
			public string	kind	= "";		// KIND_QUEST, KIND_MAP, KIND_SURVEY
			public string	note	= "";		// 거기서 할 일(여러 줄)
			public bool		is_here;			// 도착해 있다(저장하지 않는다)
			public bool		is_auto;			// 지름길을 타고 내리느라 저절로 넣은 곳(다시 고를 때 치운다)
			public voyage_rides.ride	ride;		// 앞의 곳에서 여기까지 타고 온다. 배로 오면 null
			public string	ride_from	= "";		// 타는 항구
			public bool IsWalk{	get{	return port != name;	}}
			public string FirstNote{
				get{
					int	i	= note.IndexOf('\n');
					return (i < 0)? note: note.Substring(0, i) + " 외 " + (note.Split('\n').Length - 1).ToString();
				}
			}
		}

		private GvoDatabase		m_db;
		private List<stop>		m_stops	= new List<stop>();
		private stop			m_start;		// null 이면 내 배(또는 지금 있는 도시)
		private int				m_version	= 1, m_shape	= 1;
		private voyage_rides	m_rides;
		private string			m_fname	= "";
		public bool IsOrderWanted{	get;	private set;	}		// 들르는 순서를 다시 정할 때가 됐다(새로 넣은 것이 있다)

		public List<stop> Stops{	get{	return m_stops;	}}
		public stop Start{			get{	return m_start;	}}
		public int Version{			get{	return m_version;	}}		// 바뀔 때마다 는다(항로를 다시 계산할 때)
		public int Shape{			get{	return m_shape;	}}			// 사용자가 계획을 고칠 때마다 는다(지름길을 다시 고를 때)
		public voyage_rides Rides{	get{	return m_rides;	}}
		public bool IsEmpty{		get{	return (m_stops.Count == 0) && (m_start == null);	}}
		public stop Next{			get{	return m_stops.Find(delegate(stop s){	return !s.is_done;	});	}}
		public stop LastDone{		get{	return m_stops.FindLast(delegate(stop s){	return s.is_done;	});	}}
		public int PendingCount{	get{	return m_stops.FindAll(delegate(stop s){	return !s.is_done;	}).Count;	}}

		public voyage_plan(GvoDatabase db)
		{
			m_db	= db;
			m_rides	= new voyage_rides(db);
		}

		/*-------------------------------------------------------------------------
		 들를 곳 만들기
		---------------------------------------------------------------------------*/
		static public Point GamePos(GvoWorldInfo.Info i){	return new Point(i.position.X * 4, i.position.Y * 4);	}
		static public float Distance(Point a, Point b)
		{
			float	dx	= Math.Abs(a.X - b.X) % def.GAME_WIDTH, dy	= a.Y - b.Y;
			if(dx > def.GAME_WIDTH / 2)	dx	= def.GAME_WIDTH - dx;
			return (float)Math.Sqrt(dx * dx + dy * dy);
		}
		private bool is_port(GvoWorldInfo.Info i)
		{
			if(m_rides.IsInland(i.Name))	return false;
			return (i.InfoType == GvoWorldInfo.InfoType.City) || (i.InfoType == GvoWorldInfo.InfoType.Shore)
				|| (i.InfoType == GvoWorldInfo.InfoType.GuildCity) || (i.InfoType == GvoWorldInfo.InfoType.VirtualCity);
		}
		public stop Make(GvoWorldInfo.Info i)
		{
			stop	s	= new stop();
			s.name		= i.Name;
			s.pos		= GamePos(i);
			s.is_sea	= i.InfoType == GvoWorldInfo.InfoType.Sea;
			set_port(s, i, Point.Empty, false);
			return s;
		}
		static public stop Make(Point pos)
		{
			stop	s	= new stop();
			pos.X		= ((pos.X % def.GAME_WIDTH) + def.GAME_WIDTH) % def.GAME_WIDTH;
			s.name		= s.port	= pos.X.ToString() + ", " + pos.Y.ToString();
			s.pos		= s.port_pos	= pos;
			s.is_sea	= true;
			return s;
		}
		// 배를 대는 곳: 육로를 거슬러 가장 적게 걷는 항구. 여럿이면 near 에 가까운 곳
		private void set_port(stop s, GvoWorldInfo.Info i, Point near, bool has_near)
		{
			s.port		= s.name;
			s.port_pos	= s.pos;
			if(is_port(i) || (i.InfoType == GvoWorldInfo.InfoType.Sea))	return;
			List<GvoWorldInfo.Info>	seen	= new List<GvoWorldInfo.Info>(), front	= new List<GvoWorldInfo.Info>();
			seen.Add(i);
			front.Add(i);
			while(front.Count > 0){
				List<GvoWorldInfo.Info>	next	= new List<GvoWorldInfo.Info>();
				GvoWorldInfo.Info		best	= null;
				foreach(GvoWorldInfo.Link l in m_db.World.Links){
					GvoWorldInfo.Info	o	= front.Contains(l.from)? l.to: front.Contains(l.to)? l.from: null;
					if((o == null) || seen.Contains(o))	continue;
					seen.Add(o);
					next.Add(o);
					if(!is_port(o))	continue;
					Point	from	= has_near? near: s.pos;
					if((best == null) || (Distance(GamePos(o), from) < Distance(GamePos(best), from)))	best	= o;
				}
				if(best != null){
					s.port		= best.Name;
					s.port_pos	= GamePos(best);
					return;
				}
				front	= next;
			}
		}

		/*-------------------------------------------------------------------------
		 고치기
		---------------------------------------------------------------------------*/
		private void changed()
		{
			m_version++;
			Save();
		}
		// 지름길 때문에 넣은 곳을 치운다(끝낸 것은 둔다)
		public void DropAuto()
		{
			m_stops.RemoveAll(delegate(stop s){	return s.is_auto && !s.is_done;	});
			foreach(stop s in m_stops)	if(!s.is_done)	s.ride	= null;
			m_shape++;
		}
		// 고른 지름길을 계획에 넣는다
		public void ApplyRides(List<voyage_rides.node> nodes, string from_name)
		{
			string	prev	= from_name;
			foreach(voyage_rides.node n in nodes){
				stop	s	= n.stop;
				if(!m_stops.Contains(s)){	prev	= s.port;	continue;	}
				if(n.names[n.pick] != s.port){
					// 같은 내륙 도시로 잇달아 가는 곳은 항구도 함께 바꾼다
					string	name	= s.name;
					foreach(stop o in m_stops)	if(!o.is_done && (o.name == name)){	o.port	= n.names[n.pick];	o.port_pos	= n.pos[n.pick];	}
				}
				foreach(voyage_rides.hop h in n.hops){
					string	how	= h.ride.By + " " + h.to + "까지";
					if(h.from != prev)	m_stops.Insert(m_stops.IndexOf(s), make_auto(h.from, how));
					stop	t	= s;
					if(h.to != s.port){
						t	= make_auto(h.to, "");
						m_stops.Insert(m_stops.IndexOf(s), t);
					}
					t.ride		= h.ride;
					t.ride_from	= h.from;
					prev		= h.to;
				}
				prev	= s.port;
			}
			changed();
		}
		private stop make_auto(string name, string note)
		{
			stop	s	= Make(m_db.World.FindInfo(name));
			s.is_auto	= true;
			s.note		= note;
			return s;
		}
		public void SetStart(stop s)
		{
			DropAuto();
			m_start	= s;
			changed();
		}
		// 다 돌았던 계획에 새로 넣으면 앞의 것은 치운다
		private void drop_finished()
		{
			if(Next == null)	m_stops.Clear();
		}
		public void SetGoal(stop s)
		{
			DropAuto();
			drop_finished();
			m_stops.RemoveAll(delegate(stop o){	return o.is_goal;	});
			s.is_goal	= true;
			m_stops.Add(s);
			IsOrderWanted	= true;
			changed();
		}
		// 중계지: 목적지 앞의, 가장 덜 돌아가는 자리에 넣는다. 들를 순서는 화면에서 바꿀 수 있다
		public void AddVia(stop s, Point from, bool has_from)
		{
			DropAuto();
			drop_finished();
			int		first	= m_stops.FindIndex(delegate(stop o){	return !o.is_done;	});
			int		at		= m_stops.Count;
			float	best	= float.MaxValue;
			bool	has_goal	= (m_stops.Count > 0) && m_stops[m_stops.Count - 1].is_goal;
			for(int i=Math.Max(0, first); i<=m_stops.Count - (has_goal? 1: 0); i++){
				bool	has_a	= (i > Math.Max(0, first)) || has_from, has_b	= i < m_stops.Count;
				Point	a	= (i > Math.Max(0, first))? m_stops[i - 1].port_pos: from;
				float	c	= (has_a? Distance(a, s.port_pos): 0) + (has_b? Distance(s.port_pos, m_stops[i].port_pos): 0)
							- ((has_a && has_b)? Distance(a, m_stops[i].port_pos): 0);
				if(c < best){	best	= c;	at	= i;	}
			}
			m_stops.Insert(at, s);
			IsOrderWanted	= true;
			changed();
		}
		public void Remove(stop s)
		{
			DropAuto();
			m_stops.Remove(s);
			changed();
		}
		public void RemoveQuest(string quest)
		{
			DropAuto();
			m_stops.RemoveAll(delegate(stop s){	return s.quest == quest;	});
			changed();
		}
		public void Move(stop s, int step)
		{
			DropAuto();
			int	i	= m_stops.IndexOf(s), j	= i + step;
			if((i < 0) || (j < 0) || (j >= m_stops.Count))	return;
			m_stops[i]	= m_stops[j];
			m_stops[j]	= s;
			changed();
		}
		public void SetDone(stop s, bool is_done)
		{
			s.is_done	= is_done;
			s.is_here	= false;
			changed();
		}
		// 이곳으로 바로 간다(앞의 것은 끝낸 것으로)
		public void JumpTo(stop s)
		{
			int	at	= m_stops.IndexOf(s);
			for(int i=0; i<m_stops.Count; i++){
				if(i < at)	m_stops[i].is_done	= true;
			}
			s.is_done	= false;
			changed();
		}
		public void Clear()
		{
			m_stops.Clear();
			m_start	= null;
			DropAuto();
			changed();
		}
		public bool HasQuest(string quest)
		{
			return m_stops.Exists(delegate(stop s){	return s.quest == quest;	});
		}
		// 들를 곳을 모두 돈 퀘스트
		public List<KeyValuePair<string, string>> FinishedQuests()
		{
			List<KeyValuePair<string, string>>	res	= new List<KeyValuePair<string, string>>();
			foreach(stop s in m_stops){
				if(s.quest == "")	continue;
				string	q	= s.quest;
				if(m_stops.Exists(delegate(stop o){	return (o.quest == q) && !o.is_done;	}))	continue;
				if(!res.Exists(delegate(KeyValuePair<string, string> p){	return p.Value == q;	}))	res.Add(new KeyValuePair<string, string>(s.kind, q));
			}
			return res;
		}
		// 남은 항구를 차례대로. 잇닿은 같은 항구는 한 번만
		public List<stop> PendingPorts()
		{
			List<stop>	res	= new List<stop>();
			foreach(stop s in m_stops){
				if(s.is_done || ((res.Count > 0) && (res[res.Count - 1].port == s.port)))	continue;
				res.Add(s);
			}
			return res;
		}

		/*-------------------------------------------------------------------------
		 퀘스트·서고 지도에서 만들기
		 places	받는 도시들("런던, 세비야"). from 에 가까운 곳을 고른다
		 dest	공략이 없을 때 쓸 글("… → 야파 남동쪽 (에녹서)")
		 만들지 못하면 null
		---------------------------------------------------------------------------*/
		public List<stop> FromQuest(string name, string kind, int id, string places, string dest, Point from, bool has_from)
		{
			List<stop>	res		= new List<stop>();
			GvoWorldInfo.Info	give	= null;
			foreach(string p in (places ?? "").Split(',')){
				GvoWorldInfo.Info	i	= m_db.World.FindInfo(p.Trim());
				if(i == null)	continue;
				if((give == null) || (has_from && (Distance(GamePos(i), from) < Distance(GamePos(give), from))))	give	= i;
			}
			string	take	= (kind == KIND_MAP)? "서고에서 지도 얻기": TAKE_QUEST;
			if(give != null)	add_step(res, give, Point.Empty, false, take);

			string	found;
			// 이름이 같은 퀘스트·지도가 있어 번호로 먼저 찾는다
			string	text	= game_details.GetById(kind, id) ?? game_details.Find(name, new string[]{ kind }, out found) ?? "";
			Match	g		= Regex.Match(text, @"\[공략\]\n(.*?)(?:\n\[|\z)", RegexOptions.Singleline);
			int		steps	= 0;
			foreach(string raw in g.Groups[1].Value.Split('\n')){
				string	line	= raw.Trim();
				Match	head	= Regex.Match(line, @"^\d+\.\s*");
				if(!head.Success)	continue;
				line	= line.Substring(head.Length);
				Point	pos;
				bool	has_pos	= FindPos(line, out pos);
				string	front	= line.Split(',', '，')[0];
				List<string>	hit	= FindPlaces(front, 1);
				// 좌표가 없고 글로만 짚은 자리
				string	spot	= has_pos? null: FindRough(line, (hit.Count > 0)? hit[0]: "", out pos);
				has_pos	|= spot != null;
				if(hit.Count == 0)	hit	= FindPlaces(line, 3);
				if((hit.Count == 0) && !has_pos){
					// 장소를 알 수 없는 단계는 앞의 곳에서 할 일로 적는다
					if(res.Count > 0){	add_note(res[res.Count - 1], line);	steps++;	}
					continue;
				}
				steps++;
				if(hit.Count == 0){	add_step(res, null, pos, true, line, spot);	continue;	}
				// "사사리와 칼비 중간에서"처럼 둘이 나오면 첫째 곳까지 안내한다(글은 그대로 보인다)
				string	note	= line;
				if((hit.Count == 1) && note.StartsWith(hit[0]))	note	= note.Substring(hit[0].Length).TrimStart(' ', ',', '，');
				add_step(res, m_db.World.FindInfo(hit[0]), pos, has_pos, note, spot);
			}
			if(steps == 0){
				Match	m	= Regex.Match(text, @"^목적지: (.*)$", RegexOptions.Multiline);
				string	to	= m.Success? m.Groups[1].Value: ((dest ?? "").IndexOf("→") >= 0)? dest.Substring(dest.IndexOf("→") + 1).Split('/')[0]: "";
				List<string>	hit	= FindPlaces(to, 1);
				if(hit.Count > 0){	add_step(res, m_db.World.FindInfo(hit[0]), Point.Empty, false, to.Trim());	steps++;	}
			}
			if(steps == 0)	return null;
			foreach(stop s in res){	s.quest	= name;	s.kind	= kind;	}
			return res;
		}
		/*-------------------------------------------------------------------------
		 발견물을 마지막에 찾는 자리(사용자 요청 2027-01-01: 더블클릭하면 그리로 간다). 모르면 null
		   항구-마을 → 그 항구 / 지도에 점이 있는 것(도시 발견물, 낚시, 기상, 천문) → 그 점
		   → 그 발견물을 주는 퀘스트의 마지막 단계 → 서고 지도의 마지막 단계 → 보물지도의 점 → "얻는 곳"의 장소
		---------------------------------------------------------------------------*/
		private class source{	public string name, kind, place, text;	public int id;	}
		private Dictionary<string, List<source>>	m_sources;		// 발견물 이름 → 그것을 주는 퀘스트·서고 지도
		public stop FindDiscovery(game_details.discovery d)
		{
			GvoWorldInfo.Info	port	= m_db.World.FindInfo(d.name);
			if((port != null) && d.kind.StartsWith("항구"))	return Make(port);

			game_info.point	map_point	= null;
			bool			is_double	= d.key != d.name;		// 이름이 같은 발견물이 또 있다(라오콘: 전승, 미술품)
			foreach(game_info.category c in m_db.GameInfo.categories){
				bool	is_map	= c.name == "보물지도";
				if(!is_map && !(c.name == "도시 발견물" || c.name.Contains("낚시") || c.name.Contains("기상") || c.name.Contains("천문")))	continue;
				foreach(game_info.point p in c.points){
					if(!p.has_pos)	continue;
					if(is_map){
						int	at	= (p.name + " " + p.note).IndexOf("→ " + d.name, StringComparison.Ordinal);
						if((at >= 0) && (map_point == null))	map_point	= p;
						continue;
					}
					if(!p.name.StartsWith(d.name, StringComparison.Ordinal))	continue;
					string	rest	= p.name.Substring(d.name.Length);
					if((rest != "") && !rest.StartsWith(" [") && !rest.StartsWith("(") && !rest.StartsWith(" ("))	continue;
					if(is_double && (rest.IndexOf("[" + d.kind + "]", StringComparison.Ordinal) < 0))	continue;
					return make_point(p);
				}
			}

			if(m_sources == null)	load_sources();
			List<source>	list;
			if(m_sources.TryGetValue(d.name, out list)){
				foreach(string kind in new string[]{ KIND_QUEST, KIND_MAP }){
					foreach(source s in list){
						if(s.kind != kind)	continue;
						List<stop>	stops	= FromQuest(s.name, s.kind, s.id, s.place, s.text, Point.Empty, false);
						if(stops == null)	continue;
						// 발견물의 이름이 나오는 단계가 있으면 그것, 없으면 마지막 단계
						for(int i=stops.Count-1; i>=0; i--)	if(stops[i].note.Contains(d.name))	return stops[i];
						return stops[stops.Count - 1];
					}
				}
			}
			if(map_point != null)	return make_point(map_point);

			Match	m	= Regex.Match(d.text, @"^얻는 곳: (.*)$", RegexOptions.Multiline);
			if(m.Success){
				List<string>	hit	= FindPlaces(m.Groups[1].Value, 1);
				if(hit.Count > 0)	return Make(m_db.World.FindInfo(hit[0]));
			}
			return (port != null)? Make(port): null;
		}
		// 점이 장소의 자리에 찍힌 것이면 그 장소로 간다
		private stop make_point(game_info.point p)
		{
			GvoWorldInfo.Info	i	= m_db.World.FindInfo(p.group);
			return ((i != null) && (i.InfoType != GvoWorldInfo.InfoType.Sea))? Make(i): Make(p.gpos);
		}
		private void load_sources()
		{
			m_sources	= new Dictionary<string, List<source>>();
			foreach(GvoWorldInfo.Info i in m_db.World.World){
				foreach(GvoWorldInfo.Info.GroupIndex g in new GvoWorldInfo.Info.GroupIndex[]{ GvoWorldInfo.Info.GroupIndex._13, GvoWorldInfo.Info.GroupIndex._14 }){
					int	count	= i.GetCount(g);
					for(int k=0; k<count; k++){
						GvoWorldInfo.Info.Group.Data	q	= i.GetData(g, k);
						string	name;
						if(g == GvoWorldInfo.Info.GroupIndex._14){
							int	at	= q.Price.IndexOf("발견물: ", StringComparison.Ordinal);
							if(at < 0)	continue;
							name	= q.Price.Substring(at + 5);
							int	end	= name.IndexOf(" / ", StringComparison.Ordinal);
							if(end >= 0)	name	= name.Substring(0, end);
						}else{
							// 서고 지도: "… → 장소 (발견물)"
							string	t	= q.Price.TrimEnd();
							int		at	= t.LastIndexOf('(');
							if((at < 0) || !t.EndsWith(")"))	continue;
							name	= t.Substring(at + 1, t.Length - at - 2);
						}
						name	= name.Trim();
						List<source>	list;
						if(!m_sources.TryGetValue(name, out list))	m_sources.Add(name, list = new List<source>());
						if(list.Exists(delegate(source x){	return (x.id == q.PageId) && (x.name == q.Name);	}))	continue;
						source	s	= new source();
						s.name	= q.Name;
						s.kind	= (g == GvoWorldInfo.Info.GroupIndex._14)? KIND_QUEST: KIND_MAP;
						s.place	= i.Name;
						s.text	= q.Price;
						s.id	= q.PageId;
						list.Add(s);
					}
				}
			}
		}
		private void add_step(List<stop> list, GvoWorldInfo.Info i, Point pos, bool has_pos, string note, string spot = null)
		{
			stop	s;
			if(i == null)	s	= Make(pos);
			else{
				s	= Make(i);
				if(list.Count > 0)	set_port(s, i, list[list.Count - 1].port_pos, true);
				// 해역은 적힌 좌표로 간다. 도시 이름과 함께 적힌 좌표(도시 앞바다)도 그 좌표로 간다
				if(has_pos){
					s.name		= s.port	= i.Name + " " + pos.X.ToString() + ", " + pos.Y.ToString();
					s.pos		= s.port_pos	= pos;
					s.is_sea	= true;
				}
			}
			if(spot != null)	s.name	= s.port	= spot;
			if((list.Count > 0) && (list[list.Count - 1].name == s.name)){
				add_note(list[list.Count - 1], note);
				return;
			}
			s.note	= note;
			list.Add(s);
		}
		static private void add_note(stop s, string note)
		{
			if(note != "")	s.note	+= ((s.note != "")? "\n": "") + note;
		}
		/*-------------------------------------------------------------------------
		 좌표 없이 글로만 짚은 자리(사용자 지적 2027-01-01: "동 지중해, 나일강을 따라 올라가다가 첫번째 코너"가 동 지중해 한가운데였다)
		 글과 자리는 world/step_spots.xml 에 손으로 적는다. 자리는 지도 그림의 강 모양에서 쟀다. 없으면 null
		---------------------------------------------------------------------------*/
		static private List<KeyValuePair<string, KeyValuePair<string, Point>>>	m_spots;
		static private string find_spot(string text, out Point pos)
		{
			pos	= Point.Empty;
			if(m_spots == null){
				m_spots	= new List<KeyValuePair<string, KeyValuePair<string, Point>>>();
				try{
					System.Xml.XmlDocument	doc	= new System.Xml.XmlDocument();
					doc.Load(def.STEP_SPOTS_FULLNAME);
					foreach(System.Xml.XmlNode n in doc.SelectNodes("/spots/spot")){
						m_spots.Add(new KeyValuePair<string, KeyValuePair<string, Point>>(n.Attributes["text"].Value,
									new KeyValuePair<string, Point>(n.Attributes["name"].Value, new Point(int.Parse(n.Attributes["x"].Value), int.Parse(n.Attributes["y"].Value)))));
					}
				}catch(Exception ex){	System.Diagnostics.Debug.WriteLine("step_spots.xml: " + ex.Message);	}
			}
			foreach(KeyValuePair<string, KeyValuePair<string, Point>> i in m_spots){
				if(text.IndexOf(i.Key, StringComparison.Ordinal) < 0)	continue;
				pos	= i.Value.Value;
				return i.Value.Key;
			}
			return null;
		}
		/*-------------------------------------------------------------------------
		 해역 이름 뒤의 글("말라가 동쪽 해상", "하바나와 나소 사이", "캘리컷에서 고어 가는 길 2/3")로 자리를 어림한다
		 (사용자 요청 2027-01-01: 대략의 방향만 알리고 완벽하지 않다고 적는다. 그래서 이름 끝에 "(어림)"이 붙는다)
		 글에 거리가 없으므로 거리는 정한 값이고, 바다이면서 그 해역 안인 가장 가까운 자리로 옮긴다. 모르면 null
		---------------------------------------------------------------------------*/
		public const string		ROUGH	= " (어림)";
		public const string		ROUGH_TIP	= "공략의 글로 어림한 자리입니다. 대략의 방향만 참고하고 정확한 자리는 글을 보세요";
		static public bool IsRough(string name){	return name.EndsWith(ROUGH, StringComparison.Ordinal);	}
		private const int		ROUGH_FAR = 60, ROUGH_NEAR = 36, ROUGH_ISLAND = 80, ROUGH_MAX = 600, ROUGH_SNAP = 160;		// 측량 좌표
		static private readonly string[]	DIR_NAMES	= { "북", "북동", "동", "남동", "남", "남서", "서", "북서" };
		static private readonly Regex	m_rough_head	= new Regex(@"^\s*(?:섬|항구|제도|상륙지|만 |의|에서|를|을|가 있는|이 있는|이나|바로|정|약간|부근|근처|주변|인근|앞|옆|연안|근해|출항|출발|위|아래|오른쪽|왼쪽|입구|해안|[동서남북]+(?:쪽|부|으로|해))");
		static private readonly Regex	m_rough_dir		= new Regex(@"(동북|북동|남동|동남|북서|서북|남서|서남|북|남|동|서)(?=쪽|부|으로|해안|해상)|위쪽|위로|위의|아래쪽|아래로|오른쪽|왼쪽");
		public string FindRough(string text, string sea, out Point pos)
		{
			string	name	= find_spot(text, out pos);
			if(name != null)	return name + ROUGH;
			GvoWorldInfo.Info	s	= m_db.World.FindInfo(sea);
			if((s == null) || (s.InfoType != GvoWorldInfo.InfoType.Sea))	return null;
			int		cut		= text.IndexOf(sea, StringComparison.Ordinal);
			string	rest	= (cut < 0)? text: text.Substring(cut + sea.Length);
			List<string>	names	= FindPlaces(rest, 2);
			for(int k=0; k<names.Count; k++){
				GvoWorldInfo.Info	a	= m_db.World.FindInfo(names[k]);
				if((a == null) || (a.InfoType == GvoWorldInfo.InfoType.Sea))	continue;
				string	tail	= rest.Substring(rest.IndexOf(names[k], StringComparison.Ordinal) + names[k].Length);
				Point	from	= GamePos(a);
				if(k + 1 < names.Count){
					// 두 곳의 사이
					GvoWorldInfo.Info	b	= m_db.World.FindInfo(names[k + 1]);
					int		at	= tail.IndexOf(names[k + 1], StringComparison.Ordinal);
					string	mid	= (at < 0)? "": tail.Substring(0, at).Trim(), end = (at < 0)? "": tail.Substring(at + names[k + 1].Length);
					bool	is_way	= (mid == "에서") && Regex.IsMatch(end, @"^\s*(?:으로|로)?\s*가는 길");
					if((b != null) && (b.InfoType != GvoWorldInfo.InfoType.Sea) && (is_way || (Regex.IsMatch(mid, @"^(?:과|와|-|~)$") && Regex.IsMatch(end, @"^[^,.]{0,8}(?:사이|중간)")))){
						Match	f		= Regex.Match(end, @"(\d)/(\d)");
						float	part	= (is_way && f.Success && (f.Groups[2].Value != "0"))? Math.Min(1, float.Parse(f.Groups[1].Value) / float.Parse(f.Groups[2].Value)): 0.5f;
						Point	to		= GamePos(b);
						int		dx		= to.X - from.X;
						if(dx > def.GAME_WIDTH / 2)			dx	-= def.GAME_WIDTH;
						else if(dx < -def.GAME_WIDTH / 2)	dx	+= def.GAME_WIDTH;
						if(snap_sea(new Point(from.X + (int)(dx * part), from.Y + (int)((to.Y - from.Y) * part)), sea, ROUGH_SNAP * 2, out pos))	return names[k] + "·" + names[k + 1] + " 사이" + ROUGH;
						continue;
					}
				}
				if(!m_rough_head.IsMatch(tail) || tail.TrimStart().StartsWith("서고"))	continue;
				string	near	= (tail.Length > 24)? tail.Substring(0, 24): tail;
				Match	m		= m_rough_dir.Match(near);
				if(!m.Success){
					if(snap_sea(from, sea, ROUGH_SNAP, out pos))	return names[k] + " 앞" + ROUGH;
					continue;
				}
				int		dir		= dir_of(m.Value);
				double	rad		= dir * Math.PI / 4;
				int		far		= Regex.IsMatch(near, "조금|약간|바로|곶|나와")? ROUGH_NEAR: near.Contains("섬")? ROUGH_ISLAND: ROUGH_FAR;
				for(int d=0; d<ROUGH_MAX; d+=8){
					foreach(int sign in new int[]{ 1, -1 }){
						int		r	= far + d * sign;
						if(r < 16)	continue;
						Point	p	= new Point(from.X + (int)(Math.Sin(rad) * r), from.Y - (int)(Math.Cos(rad) * r));
						if(!is_in_sea(p, sea))	continue;
						pos	= wrap(p);
						return names[k] + " " + DIR_NAMES[dir] + "쪽" + ROUGH;
					}
				}
				if(snap_sea(new Point(from.X + (int)(Math.Sin(rad) * far), from.Y - (int)(Math.Cos(rad) * far)), sea, ROUGH_SNAP, out pos))	return names[k] + " " + DIR_NAMES[dir] + "쪽" + ROUGH;
			}
			pos	= Point.Empty;
			return null;
		}
		static private int dir_of(string s)
		{
			if(s.StartsWith("위"))		return 0;
			if(s.StartsWith("오른"))	return 2;
			if(s.StartsWith("아래"))	return 4;
			if(s.StartsWith("왼"))		return 6;
			bool	n	= s.Contains("북"), e = s.Contains("동"), w = s.Contains("서");
			if(n)	return e? 1: w? 7: 0;
			if(s.Contains("남"))	return e? 3: w? 5: 4;
			return e? 2: 6;
		}
		static private Point wrap(Point p){	return new Point(((p.X % def.GAME_WIDTH) + def.GAME_WIDTH) % def.GAME_WIDTH, p.Y);	}
		// p 에서 가장 가까운, 그 해역의 바다
		private bool snap_sea(Point p, string sea, int max, out Point pos)
		{
			for(int r=0; r<=max; r+=4){
				int		n	= Math.Max(1, r);
				for(int k=0; k<n; k++){
					double	a	= Math.PI * 2 * k / n;
					Point	q	= new Point(p.X + (int)Math.Round(Math.Cos(a) * r), p.Y + (int)Math.Round(Math.Sin(a) * r));
					if(!is_in_sea(q, sea))	continue;
					pos	= wrap(q);
					return true;
				}
			}
			pos	= Point.Empty;
			return false;
		}
		// 땅 자료는 map/worldmap_land.dat (route_planner 와 같은 파일. 1 이 땅)
		static private byte[]	m_land;
		static private int		m_land_w, m_land_h;
		private bool is_in_sea(Point p, string sea)
		{
			if(m_land == null){
				m_land	= new byte[0];
				try{
					byte[]	d	= System.IO.File.ReadAllBytes(def.MAP_LAND_FULLFNAME);
					int		w	= BitConverter.ToInt32(d, 4), h = BitConverter.ToInt32(d, 8);
					if((w > 0) && (h > 0) && (d.Length >= 12 + ((long)w * h + 7) / 8)){	m_land_w	= w;	m_land_h	= h;	m_land	= d;	}
				}catch(Exception ex){	System.Diagnostics.Debug.WriteLine("worldmap_land.dat: " + ex.Message);	}
			}
			if((m_land.Length == 0) || (p.Y < 0) || (p.Y >= def.GAME_HEIGHT))	return false;
			p	= wrap(p);
			// 해안에 바짝 붙지 않게 둘레 한 칸도 바다여야 한다
			int		cx	= (int)((long)p.X * m_land_w / def.GAME_WIDTH), cy = (int)((long)p.Y * m_land_h / def.GAME_HEIGHT);
			for(int j=-1; j<=1; j++)	for(int i=-1; i<=1; i++){
				int	y	= Math.Min(m_land_h - 1, Math.Max(0, cy + j)), at = y * m_land_w + (cx + i + m_land_w) % m_land_w;
				if(((m_land[12 + (at >> 3)] >> (at & 7)) & 1) != 0)	return false;
			}
			return m_db.GameInfo.GetSeaRegionName(p) == sea;
		}
		// 자리를 어림하기 전에 저장한 계획의 "해역" 을 어림한 자리로 바꾼다
		private void fix_region(stop s)
		{
			Point	pos;
			if(!is_region(s) || (s.kind != KIND_QUEST) || (s.note == ""))	return;
			string	name	= FindRough(s.note.Split('\n')[0], s.name, out pos);
			if(name == null)	return;
			s.name		= s.port		= name;
			s.pos		= s.port_pos	= pos;
		}
		// "8260, 1100", "(2057, 4687근처)", "(409 4903)", "5460.3460" 같은 측량 좌표
		static public bool FindPos(string text, out Point pos)
		{
			pos	= Point.Empty;
			Match	m	= Regex.Match(text, @"X\s*[:：]?\s*(\d{1,5})\s*[,，/]?\s*Y\s*[:：]?\s*(\d{3,4})(?!\d)|(?<!\d)(\d{3,5})\s*[x×]\s*(\d{3,4})(?!\d)", RegexOptions.IgnoreCase);		// "X:4529, Y:4526", "3360x4960"
			if(m.Success){
				int	g	= m.Groups[1].Success? 1: 3;
				pos	= new Point(int.Parse(m.Groups[g].Value), int.Parse(m.Groups[g + 1].Value));
				if((pos.X < def.GAME_WIDTH) && (pos.Y < def.GAME_HEIGHT))	return true;
				pos	= Point.Empty;
			}
			m	= Regex.Match(text, @"(?<![\d,])(\d{2,5})(?:\s*[,，./]\s*|\s+)(?!000)(\d{3,4})(?!\d|\s*(?:명|개|회|척|일|두캇|상자|봉지|통))");
			if(!m.Success)	return false;
			int	x	= int.Parse(m.Groups[1].Value), y	= int.Parse(m.Groups[2].Value);
			if((x >= def.GAME_WIDTH) || (y >= def.GAME_HEIGHT))	return false;
			pos	= new Point(x, y);
			return true;
		}
		// 글에 나오는 장소를 나온 차례대로. 긴 이름이 먼저 자리를 차지한다(tools/make_quest_route.py 와 같은 규칙)
		private List<string>	m_names;
		public List<string> FindPlaces(string text, int min_len)
		{
			if(m_names == null){
				m_names	= new List<string>();
				foreach(GvoWorldInfo.Info i in m_db.World.World)	m_names.Add(i.Name);
				m_names.Sort(delegate(string a, string b){	return b.Length.CompareTo(a.Length);	});
			}
			SortedDictionary<int, string>	found	= new SortedDictionary<int, string>();
			char[]	t	= text.ToCharArray();
			foreach(string n in m_names){
				if(n.Length < min_len)	continue;
				string	now	= new string(t);
				int		i	= now.IndexOf(n, StringComparison.Ordinal);
				// 낱말의 가운데에서 나온 것은 그 장소가 아니다("카리마타 해협" 의 "리마")
				while((i > 0) && (now[i - 1] >= '가') && (now[i - 1] <= '힣'))	i	= now.IndexOf(n, i + 1, StringComparison.Ordinal);
				if(i < 0)	continue;
				found[i]	= n;
				for(int k=0; k<n.Length; k++)	t[i + k]	= '\0';
			}
			return new List<string>(found.Values);
		}
		public void AddQuest(List<stop> stops, bool is_replace)
		{
			DropAuto();
			if(is_replace){	m_stops.Clear();	m_start	= null;	}
			else			drop_finished();
			// 정해 둔 목적지는 맨 뒤에 둔다
			stop	last	= (m_stops.Count > 0)? m_stops[m_stops.Count - 1]: null;
			bool	is_before	= (last != null) && last.is_goal && !last.is_done && !stops.Exists(delegate(stop s){	return s.is_goal;	});
			m_stops.InsertRange(m_stops.Count - (is_before? 1: 0), stops);
			IsOrderWanted	= true;
			changed();
		}
		// 받은 퀘스트: "퀘스트 받기"는 끝난 일이다. 계획에 없으면 false
		public bool TakeQuest(string quest)
		{
			stop	s	= m_stops.Find(delegate(stop o){	return (o.quest == quest) && !o.is_done;	});
			if(s == null)	return false;
			if((s.note != TAKE_QUEST) && !s.note.StartsWith(TAKE_QUEST + "\n"))	return true;
			if(s.note == TAKE_QUEST)	s.is_done	= true;
			else						s.note		= s.note.Substring(TAKE_QUEST.Length + 1);
			changed();
			return true;
		}
		static public void DropTake(List<stop> stops)
		{
			if((stops.Count == 0) || !stops[0].note.StartsWith(TAKE_QUEST))	return;
			if(stops[0].note != TAKE_QUEST)	stops[0].note	= stops[0].note.Substring(TAKE_QUEST.Length + 1);
			else if(stops.Count > 1)		stops.RemoveAt(0);
		}
		public const string	TAKE_QUEST	= "퀘스트 받기";

		/*-------------------------------------------------------------------------
		 들르는 순서 다시 정하기. 계산은 voyage_rides.Order 가 뒤에서 한다
		---------------------------------------------------------------------------*/
		public void WantOrder(){	IsOrderWanted	= true;	}
		// 남은 곳을 묶음으로 나눈다. 정할 것이 없으면 null
		public voyage_rides.order_job MakeOrder(List<voyage_rides.ride> usable)
		{
			IsOrderWanted	= false;
			List<stop>	left	= m_stops.FindAll(delegate(stop s){	return !s.is_done;	});
			voyage_rides.order_job	job	= new voyage_rides.order_job();
			job.shape	= m_shape;
			job.before	= new List<stop>(left);
			if((left.Count > 0) && left[0].is_here){	job.head	= m_rides.Make(left[0], usable);	left.RemoveAt(0);	}
			stop		goal	= left.FindLast(delegate(stop s){	return s.is_goal;	});
			if(goal != null){	job.goal	= m_rides.Make(goal, usable);	left.Remove(goal);	}
			Dictionary<string, List<voyage_rides.node>>	quests	= new Dictionary<string, List<voyage_rides.node>>();
			List<voyage_rides.node>	loose	= new List<voyage_rides.node>();
			foreach(stop s in left){
				voyage_rides.node	n	= m_rides.Make(s, usable);
				if(s.quest != ""){
					List<voyage_rides.node>	c;
					if(!quests.TryGetValue(s.kind + "/" + s.quest, out c)){	quests[s.kind + "/" + s.quest]	= c	= new List<voyage_rides.node>();	job.chains.Add(c);	}
					c.Add(n);
					continue;
				}
				loose.Add(n);
				if(s.is_goal){	job.chains.Add(loose);	loose	= new List<voyage_rides.node>();	}		// 앞서 정한 목적지는 그 앞의 곳(살 것)을 돈 뒤에
			}
			foreach(voyage_rides.node n in loose)	job.chains.Add(new List<voyage_rides.node>{ n });
			return ((job.chains.Count >= 2) || ((job.chains.Count == 1) && (goal != null)))? job: null;
		}
		// 정한 순서로 바꾼다. 바뀐 것이 없으면 false
		public bool ApplyOrder(voyage_rides.order_job job)
		{
			if((job.result == null) || (job.shape != m_shape))	return false;
			bool	is_same	= true;
			for(int i=0; i<job.before.Count; i++)	if(job.before[i] != job.result[i])	is_same	= false;
			if(is_same)	return false;
			DropAuto();
			m_stops.RemoveAll(delegate(stop s){	return !s.is_done;	});
			m_stops.AddRange(job.result);
			changed();
			return true;
		}

		/*-------------------------------------------------------------------------
		 배와 게임 화면에서 읽은 것으로 도착·끝냄을 표시한다. 알릴 말을 돌려준다(없으면 null)
		 town	지금 있는 도시(바다면 ""), region 지금 있는 해역(도시면 "")
		 has_pos	이번에 측량 좌표를 읽었다, can_read 도시 이름을 읽는 설정인가
		---------------------------------------------------------------------------*/
		private const float	ARRIVE_SEA	= 40, LEAVE_SEA	= 120, ARRIVE_ROUGH	= 100, LEAVE_ROUGH	= 220, ARRIVE_PORT	= 24, LEAVE_PORT	= 60;
		public string Update(string town, string region, Point pos, bool has_pos, bool can_read)
		{
			stop	s	= Next;
			if(s == null)	return null;
			// 정해 둔 출발지에 와 있거나 그곳을 지나면 그때부터는 내 배에서 이어진다
			if((m_start != null) && (((town != "") && (town == m_start.port)) || (has_pos && (Distance(pos, m_start.port_pos) <= ARRIVE_SEA)))){
				m_start	= null;
				changed();
			}
			stop	after	= after_ride(s);
			if(s.is_here && (after != null) && (town == after.port)){
				// 지름길로 옮겨 왔다
				s.is_done	= true;
				s.is_here	= false;
				after.is_here	= !after.IsWalk;
				string	msg	= "이동: " + s.port + " → " + after.port + " (" + after.ride.name + ")";
				changed();
				return msg;
			}
			if(!s.is_here){
				bool	is_name	= (town != "") && ((town == s.name) || (town == s.port));
				if(s.is_sea)	s.is_here	= is_region(s)? (region == s.name): (has_pos && (Distance(pos, s.pos) <= (IsRough(s.name)? ARRIVE_ROUGH: ARRIVE_SEA)));
				else			s.is_here	= is_name || (!can_read && has_pos && (Distance(pos, s.port_pos) <= ARRIVE_PORT));
				if(!s.is_here)	return null;
				// 마지막 곳이고 적어 둔 할 일이 없으면 도착이 곧 끝이다(사용자 지적 2026-12-31: 할 일도 없는데 계속 보인다)
				bool	is_last	= true;
				foreach(stop o in m_stops)	if((o != s) && !o.is_done)	is_last	= false;
				if(is_last && (s.FirstNote == "") && (s.is_sea || !s.IsWalk || (town == s.name))){
					SetDone(s, true);
					return "도착: " + s.name;
				}
				return "도착: " + s.name + ((s.note != "")? " - " + s.FirstNote: "");
			}
			bool	is_left;
			if(!s.is_sea)			is_left	= has_pos && (town == "") && (Distance(pos, s.port_pos) > LEAVE_PORT);
			else if(is_region(s))	is_left	= (town != "") || ((region != "") && (region != s.name));
			else					is_left	= (town != "") || (has_pos && (Distance(pos, s.pos) > (IsRough(s.name)? LEAVE_ROUGH: LEAVE_SEA)));
			if(!is_left)	return null;
			// 같은 항구에서 걸어서 들르는 곳은 함께 끝낸 것으로 본다(잘못됐으면 화면에서 되돌린다)
			string	port	= s.port;
			for(int i=m_stops.IndexOf(s); (i < m_stops.Count) && !m_stops[i].is_done && (m_stops[i].port == port); i++){
				m_stops[i].is_done	= true;
				m_stops[i].is_here	= false;
			}
			// 도시 이름을 못 읽은 채 지름길로 건너편 바다에 나왔으면 내린 곳도 지난 것으로 본다
			if((after != null) && has_pos && (Distance(pos, after.port_pos) < Distance(pos, s.port_pos))){
				if(after.is_auto)	after.is_done	= true;
				else				after.is_here	= !after.IsWalk;
			}
			changed();
			stop	n	= Next;
			return "들름: " + port + ((n != null)? "  →  다음 " + n.name: "  (모두 돌았습니다)");
		}
		// s 의 항구에서 지름길을 타고 가는 다음 곳. 없으면 null
		private stop after_ride(stop s)
		{
			for(int i=m_stops.IndexOf(s) + 1; i<m_stops.Count; i++){
				stop	o	= m_stops[i];
				if(o.is_done)	continue;
				if(o.ride != null)	return (o.ride_from == s.port)? o: null;
				if(o.port != s.port)	return null;
			}
			return null;
		}
		static private bool is_region(stop s){	return s.is_sea && (s.name.IndexOf(',') < 0) && !IsRough(s.name);	}

		/*-------------------------------------------------------------------------
		 읽기 / 쓰기
		---------------------------------------------------------------------------*/
		public void Load(string fname)
		{
			m_fname	= fname;
			m_stops.Clear();
			m_start	= null;
			try{
				if(!File.Exists(fname))	return;
				foreach(string line in File.ReadAllLines(fname, Encoding.UTF8)){
					string[]	a	= line.Split('\t');
					if(a.Length < 12)	continue;
					stop	s	= new stop();
					s.name		= a[1];
					s.pos		= new Point(num(a[2]), num(a[3]));
					s.port		= a[4];
					s.port_pos	= new Point(num(a[5]), num(a[6]));
					s.is_sea	= a[7].Contains("s");
					s.is_done	= a[7].Contains("d");
					s.is_goal	= a[7].Contains("g");
					s.kind		= a[8];
					s.quest		= a[9];
					s.note		= a[11].Replace("\\n", "\n");
					s.is_auto	= a[7].Contains("a");
					if(!s.is_done)	try{	fix_region(s);	}catch{	}
					if(s.is_auto && !s.is_done)	continue;		// 시작할 때 다시 고른다
					if(a[0] == "start")	m_start	= s;
					else				m_stops.Add(s);
				}
			}catch{
			}
		}
		static private int num(string s)
		{
			int	v;
			int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
			return v;
		}
		public void Save()
		{
			if(m_fname == "")	return;
			try{
				StringBuilder	sb	= new StringBuilder();
				if(m_start != null)	write(sb, "start", m_start);
				foreach(stop s in m_stops)	write(sb, "stop", s);
				Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(m_fname)));
				File.WriteAllText(m_fname, sb.ToString(), Encoding.UTF8);
			}catch{
			}
		}
		static private void write(StringBuilder sb, string head, stop s)
		{
			sb.Append(head).Append('\t').Append(s.name).Append('\t').Append(s.pos.X).Append('\t').Append(s.pos.Y).Append('\t');
			sb.Append(s.port).Append('\t').Append(s.port_pos.X).Append('\t').Append(s.port_pos.Y).Append('\t');
			sb.Append(s.is_sea? "s": "").Append(s.is_done? "d": "").Append(s.is_goal? "g": "").Append(s.is_auto? "a": "").Append("-\t");
			sb.Append(s.kind).Append('\t').Append(s.quest).Append("\t\t").Append(s.note.Replace("\t", " ").Replace("\n", "\\n")).Append("\r\n");
		}
	}
}
