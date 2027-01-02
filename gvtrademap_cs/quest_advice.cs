/*-------------------------------------------------------------------------

 함께 받기 좋은 퀘스트(사용자 요청 2027-01-01: 2~3개를 함께 받을 때 이동 경로가 비슷한 것을 추천한다)

   대상	지금 있는 도시에서 받는 퀘스트 가운데 발견물이 있고 그 캐릭터가 끝내지 않은 것
   견주는 값	그 퀘스트를 더했을 때 늘어나는 뱃길(voyage_rides.BestOrder 로 가장 짧게 섞은 차례의 길이)
   기준	항해 계획에 남은 곳 + 의뢰 창에서 보고 있는 퀘스트. 둘 다 없으면 서로 잘 맞는 두 개를 짝지어 추천한다
 의뢰 중개인이 지금 그 퀘스트를 내놓았는지, 필요한 스킬이 되는지는 알 수 없다. 운하 같은 지름길은 치지 않는다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;

namespace gvtrademap_cs
{
	public class quest_advice
	{
		public class item
		{
			public game_quest	quest, pair;		// pair 는 짝지어 추천할 때만
			public float		extra, alone;		// 더 가는 거리와, 그것만 할 때의 거리
		}
		public class work
		{
			public string				key	= "";
			public Point				start;
			public List<Point>			plan	= new List<Point>(), seen;		// 항해 계획에 남은 곳, 보고 있는 퀘스트(없으면 null)
			public Point?				goal;
			public List<KeyValuePair<game_quest, List<Point>>>	quests	= new List<KeyValuePair<game_quest, List<Point>>>();
			public volatile List<item>	result;
			public float				seen_extra	= -1;	// 보고 있는 퀘스트를 계획에 더하면 늘어나는 거리. 계획이 없으면 -1
			public volatile bool		is_stop, is_fail;	// 그만둘 것, 셈하다 잘못됨(잠시 뒤 다시 한다)
			public int					fail_at;
			public volatile int			total;		// 잴 자리의 수와 잰 수(화면의 %)
			public int					count;
			public bool					is_all;		// 고르지 않고 모두 셈한다(가진 보물지도)
		}
		public const int		MAX	= 6;
		static private readonly object	m_sync	= new object();		// 거리는 배 둘이 함께 쓴다. 하나씩만 계산한다
		static private readonly Dictionary<long, float>	m_dist	= new Dictionary<long, float>();

		static private long key(Point p){	return (long)p.X * 100000 + p.Y;	}
		static private long key(Point a, Point b){	return key(a) * 10000000000L % 9007199254740881L ^ key(b);	}

		// 뒤에서 부른다. 잘못되면 적어 두어 다시 하게 한다(그대로 두면 "견주는 중"이 영영 남는다)
		static public void Start(route_planner planner, work w)
		{
			System.Threading.ThreadPool.QueueUserWorkItem(delegate{
				try{
					Run(planner, w);
				}catch(Exception ex){
					Console.WriteLine(ex.ToString());
					w.fail_at	= Environment.TickCount;
					w.is_fail	= true;
				}finally{
					route_planner.FreeBuffers();
				}
			});
		}
		// 지금 셈한 것(또는 셈하는 것)을 그대로 쓰면 되는가
		static public bool IsSame(work now, string key)
		{
			return (now != null) && (now.key == key) && !(now.is_fail && (unchecked(Environment.TickCount - now.fail_at) >= RETRY));
		}
		private const int		RETRY	= 10000;
		// 새로 셈하는 동안 보일 앞의 값. 그사이 받거나 끝낸 것은 뺀다. 보일 것이 없으면 null
		static public List<item> Keep(work old, work w)
		{
			if((old == null) || (old.result == null))	return null;
			Predicate<game_quest>	has	= delegate(game_quest q){	return (q == null) || w.quests.Exists(delegate(KeyValuePair<game_quest, List<Point>> x){	return x.Key == q;	});	};
			List<item>	r	= old.result.FindAll(delegate(item t){	return has(t.quest) && has(t.pair);	});
			return (r.Count > 0)? r: null;
		}
		// 한 번에 한 도시의 것을 모두 셈한다
		static public void Run(route_planner planner, work w)
		{
			if(!w.is_all && (w.plan.Count == 0) && !w.goal.HasValue && (w.seen == null)){
				// 기준이 없으면 모든 자리에서 재야 해서 큰 도시는 30초쯤 걸린다. 조금씩 재고 사이사이 다른 배와 보물지도의 셈에 자리를 내준다
				List<Point>	ports	= new List<Point>();
				ports.Add(w.start);
				foreach(KeyValuePair<game_quest, List<Point>> q in w.quests)	foreach(Point p in q.Value)	if(!ports.Contains(p))	ports.Add(p);
				w.total	= ports.Count;
				for(int i=0; (i<ports.Count) && !w.is_stop; i+=6){
					lock(m_sync)	fill(planner, w, ports.GetRange(i, Math.Min(6, ports.Count - i)), ports);
					w.count	= Math.Min(i + 6, ports.Count);
					System.Threading.Thread.Sleep(1);
				}
			}
			lock(m_sync){
				if(w.is_stop)	return;
				List<Point>	all	= new List<Point>();
				Action<Point>	put	= delegate(Point p){	if(!all.Contains(p))	all.Add(p);	};
				put(w.start);
				w.plan.ForEach(put);
				if(w.seen != null)	w.seen.ForEach(put);
				if(w.goal.HasValue)	put(w.goal.Value);
				foreach(KeyValuePair<game_quest, List<Point>> q in w.quests)	q.Value.ForEach(put);
				if(m_dist.Count > 400000)	m_dist.Clear();
				Func<Point, Point, float>	cost	= delegate(Point a, Point b){
					float	d;
					if(a == b)	return 0;
					if(m_dist.TryGetValue(key(a, b), out d))	return d;
					if(w.is_stop)	return float.MaxValue;
					float[]	r	= planner.SeaDistances(a, all);
					for(int i=0; i<all.Count; i++){	m_dist[key(a, all[i])]	= r[i];	m_dist[key(all[i], a)]	= r[i];	}
					return m_dist.TryGetValue(key(a, b), out d)? d: float.MaxValue;
				};
				Func<List<Point>[], bool, float>	length	= delegate(List<Point>[] lists, bool use_goal){
					List<List<List<Point>>>	chains	= new List<List<List<Point>>>();
					foreach(List<Point> l in lists)	if((l != null) && (l.Count > 0))	chains.Add(l.ConvertAll<List<Point>>(delegate(Point p){	return new List<Point>{ p };	}));
					List<Point>	end	= (use_goal && w.goal.HasValue)? new List<Point>{ w.goal.Value }: null;
					if(chains.Count == 0)	return (end == null)? 0: cost(w.start, end[0]);
					float	len;
					return (voyage_rides.BestOrder(chains, new List<Point>{ w.start }, end, cost, out len) == null)? float.MaxValue: len;
				};
				// 기준이 되는 자리에서 먼저 모두 잰다(오갈 때의 거리가 같아 나머지는 거의 이것으로 안다)
				bool		has_base	= w.is_all || (w.plan.Count > 0) || w.goal.HasValue || (w.seen != null);
				List<Point>	from	= has_base? new List<Point>(): new List<Point>(all);
				if(has_base){
					from.Add(w.start);
					from.AddRange(w.plan);
					if(w.seen != null)	from.AddRange(w.seen);
					if(w.goal.HasValue)	from.Add(w.goal.Value);
				}
				fill(planner, w, from, all);
				List<item>	res	= new List<item>();
				if(w.is_all){
					float	before	= length(new List<Point>[]{ w.plan }, true);
					foreach(KeyValuePair<game_quest, List<Point>> q in w.quests){
						if(w.is_stop)	return;
						float	len	= length(new List<Point>[]{ w.plan, q.Value }, true);
						if((len == float.MaxValue) || (before == float.MaxValue))	continue;
						res.Add(new item(){	quest = q.Key, extra = Math.Max(0, len - before), alone = len	});
					}
					res.Sort(delegate(item a, item b){	return a.extra.CompareTo(b.extra);	});
					w.result	= res;
					return;
				}
				List<float>	alone	= new List<float>();
				if(!has_base)	foreach(KeyValuePair<game_quest, List<Point>> q in w.quests)	alone.Add(length(new List<Point>[]{ q.Value }, false));
				bool	has_plan	= (w.plan.Count > 0) || w.goal.HasValue;
				if(has_plan || (w.seen != null)){
					float	now	= length(new List<Point>[]{ w.plan, w.seen }, true);
					if(has_plan && (w.seen != null) && (now < float.MaxValue))	w.seen_extra	= Math.Max(0, now - length(new List<Point>[]{ w.plan }, true));
					// 들를 곳 하나만 끼웠을 때 늘어나는 거리는 모두 끼웠을 때보다 길 수 없다. 이 값이 작은 것부터 셈하고,
					// 이미 찾은 것보다 나을 수 없으면 그친다(퀘스트가 많은 도시에서 1분 넘게 걸렸다)
					List<KeyValuePair<float, int>>	order	= new List<KeyValuePair<float, int>>();
					for(int i=0; (i<w.quests.Count) && (now < float.MaxValue) && !w.is_stop; i++){
						float	low	= 0;
						foreach(Point p in w.quests[i].Value)	low	= Math.Max(low, length(new List<Point>[]{ w.plan, w.seen, new List<Point>{ p } }, true) - now);
						order.Add(new KeyValuePair<float, int>(low, i));
					}
					order.Sort(delegate(KeyValuePair<float, int> a, KeyValuePair<float, int> b){	int	c	= a.Key.CompareTo(b.Key);	return (c != 0)? c: a.Value.CompareTo(b.Value);	});
					foreach(KeyValuePair<float, int> o in order){
						if(w.is_stop)	break;
						if(res.Count >= MAX){
							res.Sort(compare);
							if((int)(o.Key / 50) > (int)(res[MAX - 1].extra / 50))	break;
						}
						int	i	= o.Value;
						// 그것만 할 때의 길이는 아는 자리를 거쳐 가는 것보다 길 수 없다. 그래도 기준에 못 미치면 재 보지 않는다
						List<Point>	stops	= w.quests[i].Value;
						float	most	= cost(w.start, stops[0]);
						for(int k=1; k<stops.Count; k++){
							float	leg	= float.MaxValue;
							foreach(Point b in from)	if((cost(b, stops[k - 1]) < float.MaxValue) && (cost(b, stops[k]) < float.MaxValue))	leg	= Math.Min(leg, cost(b, stops[k - 1]) + cost(b, stops[k]));
							most	= ((leg == float.MaxValue) || (most == float.MaxValue))? float.MaxValue: most + leg;
						}
						if((most < float.MaxValue) && (o.Key > NEAR + 1) && (o.Key > most * SHARE + 1))	continue;
						float	only	= length(new List<Point>[]{ w.quests[i].Value }, false);
						if(only == float.MaxValue)	continue;
						float	len	= length(new List<Point>[]{ w.plan, w.seen, w.quests[i].Value }, true);
						if(len == float.MaxValue)	continue;
						item	t	= new item();
						t.quest	= w.quests[i].Key;
						t.alone	= only;
						t.extra	= Math.Max(0, len - now);
						if((t.extra <= NEAR) || (t.extra <= t.alone * SHARE))	res.Add(t);
					}
					res.Sort(compare);
				}else{
					for(int i=0; (i<w.quests.Count) && !w.is_stop; i++)	for(int j=i+1; j<w.quests.Count; j++){
						if((alone[i] == float.MaxValue) || (alone[j] == float.MaxValue))	continue;
						float	len	= length(new List<Point>[]{ w.quests[i].Value, w.quests[j].Value }, false);
						if(len == float.MaxValue)	continue;
						item	t	= new item();
						bool	is_i	= alone[i] >= alone[j];		// 먼 쪽에 가까운 쪽을 얹는다
						t.quest	= w.quests[is_i? i: j].Key;
						t.pair	= w.quests[is_i? j: i].Key;
						t.alone	= Math.Min(alone[i], alone[j]);
						t.extra	= Math.Max(0, len - Math.Max(alone[i], alone[j]));
						if((t.alone > NEAR) && (t.extra <= t.alone * SHARE))	res.Add(t);
					}
					res.Sort(compare);
					// 한 퀘스트가 여러 짝에 되풀이되지 않게
					List<item>	pick	= new List<item>();
					foreach(item t in res){
						if(pick.Count >= MAX)	break;
						if(!pick.Exists(delegate(item o){	return (o.quest == t.quest) || (o.quest == t.pair) || (o.pair == t.quest) || (o.pair == t.pair);	}))	pick.Add(t);
					}
					res	= pick;
				}
				if(w.is_stop)	return;
				if(res.Count > MAX)	res.RemoveRange(MAX, res.Count - MAX);
				w.result	= res;
			}
		}
		// 여러 자리에서 재는 것을 셋까지 나눠 한다
		static private void fill(route_planner planner, work w, List<Point> from, List<Point> all)
		{
			List<Point>	need	= new List<Point>();
			foreach(Point a in from){
				if(!need.Contains(a) && all.Exists(delegate(Point b){	return (a != b) && !m_dist.ContainsKey(key(a, b));	}))	need.Add(a);
			}
			System.Threading.Tasks.ParallelOptions	opt	= new System.Threading.Tasks.ParallelOptions();
			opt.MaxDegreeOfParallelism	= Math.Max(1, Math.Min(3, Environment.ProcessorCount / 3));
			System.Threading.Tasks.Parallel.ForEach(need, opt, delegate(Point a){
				if(w.is_stop)	return;
				float[]	r	= planner.SeaDistances(a, all);
				lock(m_dist){
					for(int i=0; i<all.Count; i++){	m_dist[key(a, all[i])]	= r[i];	m_dist[key(all[i], a)]	= r[i];	}
				}
			});
		}
		private const float	NEAR	= 100, SHARE = 0.5f;		// 이만큼만 더 가면 넣는다, 따로 갈 때의 절반까지
		// 덜 돌아가는 것이 먼저. 비슷하면 아끼는 거리가 긴 것
		static private int compare(item a, item b)
		{
			int	c	= ((int)(a.extra / 50)).CompareTo((int)(b.extra / 50));
			return (c != 0)? c: (b.alone - b.extra).CompareTo(a.alone - a.extra);
		}
	}
}
