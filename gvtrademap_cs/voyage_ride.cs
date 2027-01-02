/*-------------------------------------------------------------------------

 항해 계획의 지름길: 육상 이동(마차), 철도, 운하, 캐러밴 (사용자 요청 2026-12-31)
 자료는 world/shortcuts.xml(손으로 적는다. 칸의 뜻과 출처는 파일 머리)

 배가 함께 옮겨지는 길만 다룬다. 두 항구를 뱃길로만 가는 것과 지름길을 섞어 가는 것을 시간으로 견줘 빠른 쪽을 고른다.
 거리는 땅 자료의 칸(지도 1 의 픽셀)을 8방향으로 훑어 구한다. 지름길을 정할 때만 쓰고, 그리는 항로는 route_planner 가 따로 찾는다.
 지름길 하나는 "갈아타는 시간(설정 route_ride_sec, 기본 60초. 어림이고 잰 값이 아니다) x 배의 속도" 만큼의 뱃길로 친다.
 배가 빠를수록 지름길의 이득이 준다(사용자 요청 2026-12-31: 운하 등은 속도를 고려). 속도는 설정 route_knot,
 0 이면 지난 항해의 평균 속도(GetSpeed)이고 기록이 없으면 DEFAULT_KNOT 이다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Xml;

namespace gvtrademap_cs
{
	public class voyage_rides
	{
		static public readonly string[]	KINDS	= { "육상", "철도", "운하", "캐러밴" };		// 설정 route_rides 의 비트 순서
		static public readonly string[]	CARGOS	= { "교역품 없음", "교역품 200 이하", "교역품 1,300 이하", "교역품 많음" };
		static private readonly int[]	CARGO_MAX	= { 0, 200, 1300, int.MaxValue };
		private const int	DEFAULT_KNOT	= 20;
		private float		m_cost	= 400;		// 지름길 하나의 값(측량 좌표). SetCost 가 정한다
		public float	Speed{		get;	private set;	}	// 고를 때 쓴 속도(kt)
		public float	SavedSec{	get;	private set;	}	// 지름길로 줄인 시간(초)

		public class ride
		{
			public string	name, kind, from, to, need, nation;
			public string[]	via, free;			// 지나는 내륙 도시, 조건 없이 내륙 도시까지 갈 수 있는 끝
			public int		cargo;				// 실을 수 있는 교역품. 0 은 싣고는 못 간다
			public bool		is_oneway, is_timed;	// is_timed: 기한 있는 퀘스트 중에도 된다
			// "파리 마차로", "서안 캐러밴으로"
			public string By{	get{	int	k	= (name[name.Length - 1] - 0xAC00) % 28;	return name + (((k == 0) || (k == 8))? "로": "으로");	}}
			public string CargoText{	get{	return (cargo == 0)? "교역품 없이": "교역품 " + cargo.ToString("#,0") + "개까지";	}}
		}
		public class hop
		{
			public ride		ride;
			public string	from, to;
		}
		public class node			// 차례대로 갈 항구 하나
		{
			public voyage_plan.stop	stop;
			public List<string>		names	= new List<string>();		// 배를 댈 항구의 후보(대개 하나)
			public List<Point>		pos		= new List<Point>();
			public int				pick;
			public List<hop>		hops	= new List<hop>();			// 앞의 곳에서 여기까지 쓸 지름길
			public float			saved;		// 뱃길로만 갈 때보다 줄어든 거리(갈아타는 시간을 뺀 것)
		}

		private GvoDatabase		m_db;
		private List<ride>		m_rides	= new List<ride>();
		public List<ride> Rides{	get{	return m_rides;	}}

		public voyage_rides(GvoDatabase db)
		{
			m_db	= db;
			try{
				XmlDocument	doc	= new XmlDocument();
				doc.Load(def.SHORTCUTS_FULLNAME);
				foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("shortcut")){
					ride	r	= new ride();
					r.name		= e.GetAttribute("name");
					r.kind		= e.GetAttribute("kind");
					r.from		= e.GetAttribute("from");
					r.to		= e.GetAttribute("to");
					r.via		= split(e.GetAttribute("via"));
					r.free		= split(e.GetAttribute("free"));
					r.need		= e.GetAttribute("need");
					r.nation	= e.GetAttribute("nation");
					r.is_oneway	= e.GetAttribute("oneway") == "1";
					r.is_timed	= e.GetAttribute("timed") != "0";
					int.TryParse(e.GetAttribute("cargo"), NumberStyles.Integer, CultureInfo.InvariantCulture, out r.cargo);
					m_rides.Add(r);
				}
			}catch{
				// 자료가 없으면 뱃길만 쓴다
			}
		}
		static private string[] split(string s){	return s.Split(new char[]{ ',' }, StringSplitOptions.RemoveEmptyEntries);	}

		// 지름길이 지나는 내륙 도시인가(자료에는 항구 도시로 되어 있는 곳도 있다: 오마하, 새크라멘토)
		public bool IsInland(string name){	return m_rides.Exists(delegate(ride r){	return Array.IndexOf(r.via, name) >= 0;	});	}

		static public bool IsKindOn(GlobalSettings s, int kind){	return ((s.route_rides >> kind) & 1) != 0;	}
		public GvoWorldInfo.Country	Nation	= GvoWorldInfo.Country.Unknown;		// 계획을 세우는 캐릭터의 나라(메인 창이 넣는다)
		public bool IsUsable(ride r, GlobalSettings s)
		{
			int	k	= Array.IndexOf(KINDS, r.kind);
			if((k < 0) || !IsKindOn(s, k))													return false;
			if((r.nation != "") && (GvoWorldInfo.GetCountryString((Nation != GvoWorldInfo.Country.Unknown)? Nation: s.country) != r.nation))	return false;
			if(s.route_timed && !r.is_timed)												return false;
			if(CARGO_MAX[s.route_cargo] <= r.cargo)											return true;
			return s.route_poseidon && ((r.kind == "운하") || (r.kind == "육상"));
		}
		public List<ride> Usable(GlobalSettings s){	return m_rides.FindAll(delegate(ride r){	return IsUsable(r, s);	});	}

		// 지난 항해(새 것부터 10번)의 평균 속도의 가운데 값. 기록이 없으면 0
		public float GetRecordKnot()
		{
			List<SeaRoutes.Voyage>	list	= new List<SeaRoutes.Voyage>();
			foreach(SeaRoutes.Voyage v in m_db.SeaRoute.searoutes)	if(!v.IsEmpty && (v.AverageKnot >= 3))	list.Add(v);
			if(list.Count == 0)	return 0;
			list.Sort(delegate(SeaRoutes.Voyage x, SeaRoutes.Voyage y){	return y.DateTime.CompareTo(x.DateTime);	});
			if(list.Count > 10)	list.RemoveRange(10, list.Count - 10);
			List<float>	knots	= list.ConvertAll<float>(delegate(SeaRoutes.Voyage v){	return v.AverageKnot;	});
			knots.Sort();
			return knots[knots.Count / 2];
		}
		public void SetCost(GlobalSettings s)
		{
			float	knot	= (s.route_knot > 0)? s.route_knot: GetRecordKnot();
			Speed	= (knot > 0)? knot: DEFAULT_KNOT;
			m_cost	= s.route_ride_sec * speed_calculator.KnotToMapSpeed(Speed);
		}
		public void SetSaved(List<node> nodes)
		{
			float	sum	= 0;
			foreach(node n in nodes)	sum	+= n.saved;
			SavedSec	= sum / speed_calculator.KnotToMapSpeed(Speed);
		}

		public node Make(voyage_plan.stop s, List<ride> usable)
		{
			node	n	= new node();
			n.stop		= s;
			n.names.Add(s.port);
			n.pos.Add(s.port_pos);
			if(!s.IsWalk)	return n;
			// 파리처럼 두 항구에서 들어갈 수 있는 내륙 도시는 가까운 쪽을 고른다. 조건이 맞지 않는 쪽은 뺀다
			List<string>	ok	= new List<string>();
			foreach(ride r in m_rides){
				if(Array.IndexOf(r.via, s.name) < 0)	continue;
				foreach(string end in new string[]{ r.from, r.to })
					if((Array.IndexOf(r.free, end) >= 0) || (usable.Contains(r) && !r.is_oneway))	ok.Add(end);
			}
			if(ok.Count == 0)	return n;
			n.names.Clear();
			n.pos.Clear();
			foreach(string name in ok){
				GvoWorldInfo.Info	i	= m_db.World.FindInfo(name);
				if((i == null) || n.names.Contains(name))	continue;
				n.names.Add(name);
				n.pos.Add(voyage_plan.PortPos(i));
			}
			if(n.names.Count == 0){	n.names.Add(s.port);	n.pos.Add(s.port_pos);	}
			return n;
		}

		/*-------------------------------------------------------------------------
		 고르기(뒤에서 돈다)
		---------------------------------------------------------------------------*/
		private class spot
		{
			public string	name;
			public Point	pos;
			public spot(string name, Point pos){	this.name = name;	this.pos = pos;	}
		}
		private Dictionary<string, float>	m_dist	= new Dictionary<string, float>();		// 두 자리의 뱃길. 못 가면 float.MaxValue

		// 거리를 새로 재지 않아도 되는가(늘 뱃길뿐이고 고를 항구도 없다)
		static public bool IsPlain(List<node> nodes, List<ride> usable)
		{
			return (usable.Count == 0) && !nodes.Exists(delegate(node n){	return n.names.Count > 1;	});
		}
		public void Solve(route_planner planner, Point from, string from_name, bool has_from, List<node> nodes, List<ride> usable)
		{
			lock(this){
				List<spot>	ends	= new List<spot>();
				foreach(ride r in usable){
					foreach(string e in new string[]{ r.from, r.to }){
						GvoWorldInfo.Info	i	= m_db.World.FindInfo(e);
						if((i != null) && !ends.Exists(delegate(spot s){	return s.name == e;	}))	ends.Add(new spot(e, voyage_plan.PortPos(i)));
					}
				}
				List<spot>	all	= new List<spot>(ends), prev	= null;
				if(has_from)	all.Add(new spot(from_name, from));
				foreach(node n in nodes)	for(int i=0; i<n.names.Count; i++)	all.Add(new spot(n.names[i], n.pos[i]));
				if(has_from)	prev	= new List<spot>{ new spot(from_name, from) };
				foreach(node n in nodes){
					if(prev != null)	step(planner, prev[0], n, ends, usable, all);
					prev	= new List<spot>{ new spot(n.names[n.pick], n.pos[n.pick]) };
				}
			}
		}
		/*-------------------------------------------------------------------------
		 들르는 순서 고르기(사용자 요청 2027-01-01: 목적지에 퀘스트 두세 개를 더해도 가장 짧은 차례로)
		 묶음(퀘스트 하나) 안의 차례는 그대로 두고 묶음끼리만 섞는다. 묶음마다 어디까지 갔는가와 마지막으로 들른 곳이
		 같으면 가장 짧은 것 하나만 남기므로(동적 계획법) 어림이 아니라 정확한 답이다. 네 묶음에 여섯 곳씩이면 1만 번쯤의 셈이다.
		 렐릭·레거시 피스처럼 들를 곳의 목록이면 무엇이든 묶음이 될 수 있다.
		---------------------------------------------------------------------------*/
		public class order_job
		{
			public int					shape;			// 맡길 때의 계획(voyage_plan.Shape). 그동안 바뀌었으면 버린다
			public node					head, goal;		// 맨 앞에 둘 곳(이미 와 있다)과 맨 뒤에 둘 곳. 없으면 null
			public List<List<node>>		chains	= new List<List<node>>();
			public List<voyage_plan.stop>	before	= new List<voyage_plan.stop>(), result;		// 지금 차례와 새 차례. 못 정하면 null
			public float				saved;			// 줄어든 거리
			public volatile bool		is_done;
		}
		// 다른 곳으로 옮기는 값(측량 좌표). 뱃길이 같으면 같은 곳의 일을 이어서 하고, 걸어 들어가는 곳(항구가 같아 뱃길이 0)을 오가지 않게 한다
		// (사용자 지적 2027-01-01: 아테네 → 올림피아 → 아테네). 변침 한 번의 고정 값과 같다
		private const float	PLACE_COST	= 18;
		private const int	ORDER_MAX	= 200000;		// 살펴볼 상태의 수. 넘으면 정하지 않는다
		public void Order(route_planner planner, Point from, string from_name, bool has_from, order_job job, List<ride> usable)
		{
			lock(this){
				List<node>	nodes	= new List<node>();
				if(job.head != null)	nodes.Add(job.head);
				foreach(List<node> c in job.chains)	nodes.AddRange(c);
				if(job.goal != null)	nodes.Add(job.goal);
				List<spot>	ends	= new List<spot>(), all;
				foreach(ride r in usable){
					foreach(string e in new string[]{ r.from, r.to }){
						GvoWorldInfo.Info	i	= m_db.World.FindInfo(e);
						if((i != null) && !ends.Exists(delegate(spot s){	return s.name == e;	}))	ends.Add(new spot(e, voyage_plan.PortPos(i)));
					}
				}
				all	= new List<spot>(ends);
				if(has_from)	all.Add(new spot(from_name, from));
				foreach(node n in nodes)	for(int i=0; i<n.names.Count; i++)	all.Add(new spot(n.names[i], n.pos[i]));

				// 지름길의 끝끼리 가는 가장 싼 값
				int			m	= ends.Count;
				float[,]	hop	= new float[m, m];
				for(int i=0; i<m; i++)	for(int j=0; j<m; j++){
					hop[i, j]	= (i == j)? 0: distance(planner, ends[i].pos, ends[j].pos, all);
					foreach(ride r in usable)
						if(((r.from == ends[i].name) && (r.to == ends[j].name)) || (!r.is_oneway && (r.to == ends[i].name) && (r.from == ends[j].name)))	hop[i, j]	= Math.Min(hop[i, j], m_cost);
				}
				for(int k=0; k<m; k++)	for(int i=0; i<m; i++)	for(int j=0; j<m; j++)	hop[i, j]	= Math.Min(hop[i, j], add(hop[i, k], hop[k, j]));
				Dictionary<string, float>	memo	= new Dictionary<string, float>();
				Func<Point, Point, float>	cost	= delegate(Point a, Point b){
					float	c;
					if(memo.TryGetValue(key(a, b), out c))	return c;
					c	= distance(planner, a, b, all);
					for(int i=0; i<m; i++){
						float	d	= distance(planner, a, ends[i].pos, all);
						if(d < c)	for(int j=0; j<m; j++)	c	= Math.Min(c, add(add(d, hop[i, j]), distance(planner, ends[j].pos, b, all)));
					}
					memo[key(a, b)]	= c;
					return c;
				};
				List<List<List<Point>>>	chains	= job.chains.ConvertAll<List<List<Point>>>(delegate(List<node> c){	return c.ConvertAll<List<Point>>(delegate(node n){	return n.pos;	});	});
				List<Point>	start	= (job.head != null)? job.head.pos: has_from? new List<Point>{ from }: null, end = (job.goal != null)? job.goal.pos: null;
				float		len, old = 0;
				Func<string, string, float>	move	= delegate(string a, string b){	return (a == b)? 0: PLACE_COST;	};
				string		first	= (job.head != null)? job.head.stop.name: from_name;
				List<int>	pick	= BestOrder(chains, start, end, cost, out len, delegate(int l, int lk, int c, int k){
					return move((l < 0)? first: job.chains[l][lk].stop.name, job.chains[c][k].stop.name);
				});
				if(pick == null)	return;
				List<voyage_plan.stop>	res	= new List<voyage_plan.stop>();
				if(job.head != null)	res.Add(job.head.stop);
				int[]	at	= new int[job.chains.Count];
				foreach(int c in pick)	res.Add(job.chains[c][at[c]++].stop);
				if(job.goal != null)	res.Add(job.goal.stop);
				// 지금 차례의 길이와 견준다. 줄지 않으면 그대로 둔다(같은 길이의 다른 차례로 바뀌어 어지럽지 않게)
				Func<List<voyage_plan.stop>, bool, float>	length	= delegate(List<voyage_plan.stop> list, bool has_move){
					List<voyage_plan.stop>	l	= list.FindAll(delegate(voyage_plan.stop s){	return (job.head == null) || (s != job.head.stop);	});
					float	v;
					BestOrder(new List<List<List<Point>>>{ l.ConvertAll<List<Point>>(delegate(voyage_plan.stop s){	return nodes.Find(delegate(node n){	return n.stop == s;	}).pos;	}) }, start, null, cost, out v,
						delegate(int a, int ak, int c, int k){	return has_move? move((a < 0)? first: l[ak].name, l[k].name): 0;	});
					return v;
				};
				old			= length(job.before, true) - length(res, true);
				job.saved	= length(job.before, false) - length(res, false);
				bool	is_goal_last	= (job.goal == null) || (job.before[job.before.Count - 1] == job.goal.stop);
				bool	is_head_first	= (job.head == null) || (job.before[0] == job.head.stop);
				job.result	= (is_goal_last && is_head_first && (old < 1))? new List<voyage_plan.stop>(job.before): res;
			}
		}
		static private float add(float a, float b){	return ((a == float.MaxValue) || (b == float.MaxValue))? float.MaxValue: a + b;	}
		// 묶음들을 섞는 가장 짧은 차례. 묶음의 번호를 차례대로 돌려준다. 자리는 후보 가운데 하나를 고른다(내륙 도시의 두 항구).
		// start·end 는 없으면 null. 갈 수 없거나 너무 많으면 null. extra 는 (앞의 묶음, 그 안의 차례, 다음 묶음, 차례)에 더하는 값(출발이면 앞이 -1)
		static public List<int> BestOrder(List<List<List<Point>>> chains, List<Point> start, List<Point> end, Func<Point, Point, float> cost, out float len, Func<int, int, int, int, float> extra = null)
		{
			len	= 0;
			int		n	= chains.Count, size = 1, picks = 1;
			int[]	unit	= new int[n];
			for(int i=0; i<n; i++){
				unit[i]	= size;
				if((long)size * (chains[i].Count + 1) > ORDER_MAX)	return null;
				size	*= chains[i].Count + 1;
				foreach(List<Point> p in chains[i])	picks	= Math.Max(picks, p.Count);
			}
			if((long)size * n * picks > ORDER_MAX * 10)	return null;
			// 상태: 묶음마다 들른 수(state) x 마지막 묶음 x 고른 후보. 처음(state 0)은 따로 다룬다
			float[]	d		= new float[Math.Max(1, size * n * picks)];
			int[]	back	= new int[d.Length];
			for(int i=0; i<d.Length; i++){	d[i]	= float.MaxValue;	back[i]	= -1;	}
			int		w	= n * picks;
			for(int s=0; s<size; s++){
				for(int c=0; c<n; c++){
					int	k	= (s / unit[c]) % (chains[c].Count + 1);
					if(k == chains[c].Count)	continue;
					List<Point>	to	= chains[c][k];
					for(int t=0; t<to.Count; t++){
						float	best	= float.MaxValue;
						int		by		= -1;
						if(s == 0){
							best	= (start == null)? 0: float.MaxValue;
							if(start != null)	foreach(Point a in start)	best	= Math.Min(best, add(cost(a, to[t]), (extra != null)? extra(-1, -1, c, k): 0));
						}else for(int l=0; l<w; l++){
							if(d[s * w + l] == float.MaxValue)	continue;
							int		lk	= (s / unit[l / picks]) % (chains[l / picks].Count + 1);
							float	v	= add(d[s * w + l], cost(chains[l / picks][lk - 1][l % picks], to[t]));
							if(extra != null)	v	= add(v, extra(l / picks, lk - 1, c, k));
							if(v < best){	best	= v;	by	= s * w + l;	}
						}
						int	next	= (s + unit[c]) * w + c * picks + t;
						if(best < d[next]){	d[next]	= best;	back[next]	= by;	}
					}
				}
			}
			List<int>	res	= new List<int>();
			if(size == 1){
				if((start != null) && (end != null)){
					len	= float.MaxValue;
					foreach(Point a in start)	foreach(Point b in end)	len	= Math.Min(len, cost(a, b));
				}
				return (len == float.MaxValue)? null: res;
			}
			int		at	= -1;
			len	= float.MaxValue;
			for(int l=0; l<w; l++){
				int		i	= (size - 1) * w + l;
				if(d[i] == float.MaxValue)	continue;
				float	v	= d[i];
				if(end != null){
					float			tail	= float.MaxValue;
					List<List<Point>>	c	= chains[l / picks];
					foreach(Point b in end)	tail	= Math.Min(tail, cost(c[c.Count - 1][l % picks], b));
					v	= add(v, tail);
				}
				if(v < len){	len	= v;	at	= i;	}
			}
			if(at < 0)	return null;
			for(; at>=0; at=back[at])	res.Insert(0, (at % w) / picks);
			return res;
		}
		private void step(route_planner planner, spot a, node n, List<spot> ends, List<ride> usable, List<spot> all)
		{
			// 마디: 0 출발, 1.. 지름길의 끝, 그 뒤 도착 후보
			List<spot>	v	= new List<spot>{ a };
			v.AddRange(ends);
			int		first	= v.Count;
			for(int i=0; i<n.names.Count; i++)	v.Add(new spot(n.names[i], n.pos[i]));
			float[]	cost	= new float[v.Count];
			int[]	back	= new int[v.Count];
			ride[]	by		= new ride[v.Count];
			bool[]	done	= new bool[v.Count];
			for(int i=0; i<v.Count; i++){	cost[i]	= float.MaxValue;	back[i]	= -1;	}
			cost[0]	= 0;
			int		hit	= -1;
			while(true){
				int	u	= -1;
				for(int i=0; i<v.Count; i++)	if(!done[i] && (cost[i] < float.MaxValue) && ((u < 0) || (cost[i] < cost[u])))	u	= i;
				if(u < 0)	break;
				done[u]	= true;
				if(u >= first){	hit	= u;	break;	}
				for(int i=1; i<v.Count; i++){
					if(done[i])	continue;
					float	d	= distance(planner, v[u].pos, v[i].pos, all);
					if((d < float.MaxValue) && (cost[u] + d + 1 < cost[i])){	cost[i]	= cost[u] + d + 1;	back[i]	= u;	by[i]	= null;	}
					foreach(ride r in usable){
						bool	is_go	= (r.from == v[u].name) && (r.to == v[i].name), is_back	= !r.is_oneway && (r.to == v[u].name) && (r.from == v[i].name);
						if((is_go || is_back) && (cost[u] + m_cost < cost[i])){	cost[i]	= cost[u] + m_cost;	back[i]	= u;	by[i]	= r;	}
					}
				}
			}
			if(hit < 0)	return;		// 바닷길을 찾지 못했다. route_planner 가 까닭을 알린다
			n.pick	= hit - first;
			for(int i=hit; back[i] >= 0; i=back[i]){
				if(by[i] == null)	continue;
				hop	h	= new hop();
				h.ride	= by[i];
				h.from	= v[back[i]].name;
				h.to	= v[i].name;
				n.hops.Insert(0, h);
			}
			float	direct	= (n.hops.Count > 0)? distance(planner, a.pos, v[hit].pos, all): float.MaxValue;
			if(direct < float.MaxValue)	n.saved	= direct - cost[hit];
		}
		static private string key(Point a, Point b){	return a.X.ToString() + "," + a.Y.ToString() + ">" + b.X.ToString() + "," + b.Y.ToString();	}
		private float distance(route_planner planner, Point a, Point b, List<spot> all)
		{
			float	d;
			if(a == b)									return 0;
			if(m_dist.TryGetValue(key(a, b), out d))	return d;
			if(m_dist.Count > 20000)	m_dist.Clear();
			List<Point>	to	= all.ConvertAll<Point>(delegate(spot s){	return s.pos;	});
			float[]		r	= planner.SeaDistances(a, to);
			for(int i=0; i<to.Count; i++){	m_dist[key(a, to[i])]	= r[i];	m_dist[key(to[i], a)]	= r[i];	}
			return m_dist.TryGetValue(key(a, b), out d)? d: float.MaxValue;
		}
	}
}
