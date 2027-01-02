/*-------------------------------------------------------------------------

 추천 항로 (1단계: 육지를 피하는 가장 짧은 뱃길 + 변침점)
 (사용자 결정 2026-12-27. 설계와 시뮬레이션은 "추천 항로 설계안" 문서)

 바다를 2048x1024 칸(한 칸이 측량 좌표 8)으로 나눠 16방향으로 가장 짧은 길을 찾는다(Dijkstra).
 땅에서 KEEP 칸 안은 불리하게 쳐서 해안을 바짝 감고 돌지 않게 하고(사용자 지적: 육지에 너무 가깝게 붙어서 감는다),
 변침 한 번을 각도에 따른 거리(turn_cost)로 쳐서 변침을 줄인다(사용자 지적: 변침이 적어야 속도가 유지된다).
 찾은 길은 계단 모양이라, 길이가 거의 늘지 않는 범위에서 곧게 펴 변침점만 남긴다.
 무엇을 기준으로 찾을지(최소 변침, 최단, 바람, 유해 회피)는 route_option 이 정한다.

 계산은 뒤에서 돌리고 끝나면 그린다. 지도 전체도 0.4초쯤이다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using directx;
using Utility;

namespace gvtrademap_cs
{
	public class route_planner
	{
		// 칸은 지도 그림의 픽셀과 같다(4096x2048, 한 칸이 측량 좌표 4. 땅 자료의 크기를 따른다).
		// 2048x1024(한 칸 8)은 너무 거칠다는 사용자 지적(2026-12-27)으로 바꿨다. 아래 값은 측량 좌표로 적고 칸으로 바꿔 쓴다
		static private int	W, H, CELL;
		private const int	KEEP_UNITS	= 8;			// 해안선과 지도 1 픽셀(측량 좌표 4)쯤 떨어져 간다(사용자 결정 2026-12-27. 64·24·12 는 너무 띄웠다): 땅에 닿은 칸만 불리하게 친다
		private const int	SNAP_UNITS	= 112;			// 항구에서 바다 칸을 찾는 범위
		static private int	KEEP, SNAP;
		// 이 기준(route_option)으로 찾는다. 계산을 시작할 때마다 바꾼다
		private route_option	m_opt;
		static private readonly int[]	DX	= {1,2,1,1,0,-1,-1,-2,-1,-2,-1,-1,0,1,1,2};
		static private readonly int[]	DY	= {0,1,1,2,1,2,1,1,0,-1,-1,-2,-1,-2,-1,-1};

		private gvt_lib		m_lib;
		// 땅 자료와 계산에 쓰는 배열(56 MB)은 1P·2P 가 함께 쓴다. 그래서 계산은 차례대로 한다
		static private readonly object	m_calc	= new object();
		static private byte[]		m_dland;					// 땅까지의 칸 수(0 = 땅, KEEP 이상은 KEEP)
		static private float[]		m_dist;
		static private bool[]		m_closed;
		static private byte[]		m_dir;						// 그 칸에 들어온 방향(0~15), 출발 칸은 255
		static private bool		m_is_loaded, m_is_load_failed;

		private object		m_lock	= new object();
		private int			m_job;						// 새 계산을 시작할 때마다 는다(앞선 계산의 결과는 버린다)
		private bool		m_is_busy;
		private List<PointF>	m_points;				// 변침점(측량 좌표. 이음매를 넘으면 x 가 0 미만이거나 16384 이상)
		private string		m_from	= "", m_to	= "";
		private Point		m_goal;
		private string		m_message;					// 계산이 끝났을 때 알릴 말(한 번)
		private bool		m_is_on;

		public int LastMs;			// 마지막 계산에 걸린 시간
		public bool IsOn{			get{	return m_is_on;	}}
		public bool IsBusy{			get{	return m_is_busy;	}}
		public string Destination{	get{	return m_to;	}}
		public Point Goal{			get{	return m_goal;	}}
		/// <summary>다음 변침점의 번호(1부터). 지날 때마다 늘고, 목적지가 바뀌면 다시 1. 배 자리에서 다시 계산해도 이어 센다</summary>
		public int NextNo{			get{	return m_passed + 1;	}}
		private int			m_passed;

		public route_planner(gvt_lib lib)
		{
			m_lib	= lib;
		}

		/*-------------------------------------------------------------------------
		 땅 자료(map\worldmap_land.dat. tools/make_map_outline.py 가 만든다)
		---------------------------------------------------------------------------*/
		private bool load()
		{
			if(m_is_loaded)			return true;
			if(m_is_load_failed)	return false;
			try{
				byte[]	d	= File.ReadAllBytes(def.MAP_LAND_FULLFNAME);
				if((d.Length < 12) || (d[0] != 'G') || (d[1] != 'V') || (d[2] != 'L') || (d[3] != 'M')) throw new InvalidDataException();
				W		= BitConverter.ToInt32(d, 4);
				H		= BitConverter.ToInt32(d, 8);
				if((W < 256) || (W > 4096) || (H != W / 2) || (d.Length < 12 + (W * H + 7) / 8) || (def.GAME_WIDTH % W != 0)) throw new InvalidDataException();
				CELL	= def.GAME_WIDTH / W;
				KEEP	= Math.Max(2, KEEP_UNITS / CELL);
				SNAP	= SNAP_UNITS / CELL;
				byte[]		dl	= new byte[W * H];
				Queue<int>	q	= new Queue<int>();
				for(int i=0; i<W*H; i++){
					if(((d[12 + (i >> 3)] >> (i & 7)) & 1) != 0){	dl[i]	= 0;	q.Enqueue(i);	}
					else	dl[i]	= (byte)KEEP;
				}
				while(q.Count > 0){
					int	u	= q.Dequeue();
					if(dl[u] >= KEEP - 1)	continue;
					int	ux	= u % W, uy	= u / W;
					for(int j=-1; j<=1; j++){
						int	vy	= uy + j;
						if((vy < 0) || (vy >= H))	continue;
						for(int k=-1; k<=1; k++){
							int	v	= vy * W + ((ux + k) % W + W) % W;
							if(dl[v] > dl[u] + 1){	dl[v]	= (byte)(dl[u] + 1);	q.Enqueue(v);	}
						}
					}
				}
				m_dland		= dl;
				m_dist		= new float[W * H];
				m_closed	= new bool[W * H];
				m_dir		= new byte[W * H];
				m_is_loaded	= true;
			}catch(OutOfMemoryException){
				m_dland	= null;	m_dist	= null;	m_closed	= null;	m_dir	= null;		// 다음에 다시 해 본다
			}catch{
				m_is_load_failed	= true;
			}
			return m_is_loaded;
		}
		// 한 자리에서 여러 자리까지의 뱃길(측량 좌표). 못 가면 float.MaxValue. 지름길을 고를 때만 쓰는 어림값(8방향)이다
		// 한 번에 32 MB 라 돌려 쓴다(32비트 앱이라 매번 새로 잡으면 이어진 자리가 모자랄 수 있다). 다 쓰면 FreeBuffers
		static private readonly Stack<int[]>	m_bufs	= new Stack<int[]>();
		static public void FreeBuffers(){	lock(m_bufs)	m_bufs.Clear();	}
		public float[] SeaDistances(Point from, List<Point> to)
		{
			float[]	res	= new float[to.Count];
			for(int i=0; i<res.Length; i++)	res[i]	= float.MaxValue;
			int		s;
			int[]	goal	= new int[to.Count];
			Dictionary<int, bool>	left	= new Dictionary<int, bool>();
			// 땅 자료는 한 번 읽으면 바뀌지 않는다. 자리만 잠그고 찾고, 재는 동안에는 잠그지 않는다(여럿이 함께 재고, 항로 계산을 막지 않는다)
			lock(m_calc){
				s	= load()? snap(from): -1;
				if(s < 0)	return res;
				for(int i=0; i<goal.Length; i++){	goal[i]	= snap(to[i]);	if(goal[i] >= 0)	left[goal[i]]	= true;	}
			}
			int[]		d	= null;
			lock(m_bufs)	if(m_bufs.Count > 0)	d	= m_bufs.Pop();
			if(d == null)	d	= new int[W * H];
			try{
				// 곧은 걸음 5, 비스듬한 걸음 7. 값이 작아 통 8 개를 돌려 쓴다
				for(int i=0; i<d.Length; i++)	d[i]	= int.MaxValue;
				List<int>[]	box	= new List<int>[8];
				for(int i=0; i<8; i++)	box[i]	= new List<int>();
				d[s]	= 0;
				box[0].Add(s);
				for(int now=0, empty=0; (empty < 8) && (left.Count > 0); now++){
					List<int>	b	= box[now & 7];
					if(b.Count == 0){	empty++;	continue;	}
					empty	= 0;
					for(int n=0; n<b.Count; n++){
						int	u	= b[n];
						if(d[u] != now)	continue;
						left.Remove(u);
						int	x	= u % W, y	= u / W;
						for(int j=-1; j<=1; j++){
							int	vy	= y + j;
							if((vy < 0) || (vy >= H))	continue;
							for(int k=-1; k<=1; k++){
								if((j == 0) && (k == 0))	continue;
								int	vx	= (x + k + W) % W, v	= vy * W + vx, c	= now + (((j == 0) || (k == 0))? 5: 7);
								if((m_dland[v] == 0) || (d[v] <= c))	continue;
								if((j != 0) && (k != 0) && (m_dland[y * W + vx] == 0) && (m_dland[vy * W + x] == 0))	continue;		// 땅 모서리 사이로 새지 않는다
								d[v]	= c;
								box[c & 7].Add(v);
							}
						}
					}
					b.Clear();
				}
				for(int i=0; i<goal.Length; i++)	if((goal[i] >= 0) && (d[goal[i]] != int.MaxValue))	res[i]	= d[goal[i]] / 5f * CELL;
				return res;
			}finally{
				lock(m_bufs)	if(m_bufs.Count < 3)	m_bufs.Push(d);
			}
		}
		// 갈 수 있는 칸인가. m_strict 이면 땅에 닿은 칸도 못 간다(해안선과 1 픽셀을 띄운다. 사용자 지적 2026-12-27:
		// 불리하게만 쳤더니 제노바 앞에서 해안을 스쳐 충돌할 만했다). 출발·도착 칸의 둘레만은 풀어 준다(항구는 땅에 붙어 있다)
		private float	m_course	= -1;		// 떠날 때 나아가던 방향. 처음에 꺾는 것도 변침으로 친다. 모르면 -1
		private bool	m_strict;
		private int		m_free_s, m_free_t;
		private const int	FREE	= 4;
		private bool sea(int x, int y)
		{
			if((y < 0) || (y >= H))	return false;
			x	= ((x % W) + W) % W;
			int	d	= m_dland[y * W + x];
			if(d == 0)	return false;
			if(!m_strict || (d >= 2))	return true;
			return near_cell(x, y, m_free_s) || near_cell(x, y, m_free_t);
		}
		private bool near_cell(int x, int y, int u)
		{
			int	dy	= Math.Abs(y - u / W);
			if(dy > FREE)	return false;
			int	dx	= Math.Abs(x - u % W);
			if(dx > W / 2)	dx	= W - dx;
			return dx <= FREE;
		}
		// KEEP 안(땅에 닿은 칸)은 4배, 그 밖은 1배. 넓게 완만히 매기면 해안을 따라 둥글게 돌아 변침이 늘어난다
		private float pen(int u)
		{
			int	d	= m_dland[u];
			if(d >= KEEP)	return 1f;
			return 4f;
		}
		private bool edge_ok(int ux, int uy, int d)
		{
			if(!sea(ux + DX[d], uy + DY[d]))	return false;
			int	ax	= Math.Abs(DX[d]), ay	= Math.Abs(DY[d]), sx	= Math.Sign(DX[d]), sy	= Math.Sign(DY[d]);
			if((ax == 1) && (ay == 1))	return sea(ux + sx, uy) && sea(ux, uy + sy);
			if(ax == 2)	return sea(ux + sx, uy) && sea(ux + sx, uy + sy);
			if(ay == 2)	return sea(ux, uy + sy) && sea(ux + sx, uy + sy);
			return true;
		}
		// 그 자리에서 가장 가까운 바다 칸(되도록 땅에서 한 칸 떨어진 곳)
		private int snap(Point game)
		{
			int	cx	= ((game.X / CELL) % W + W) % W, cy	= Math.Max(0, Math.Min(H - 1, game.Y / CELL));
			for(int pass=0; pass<2; pass++){
				int		best	= -1;
				long	best_d	= long.MaxValue;
				for(int y=cy-SNAP; y<=cy+SNAP; y++){
					for(int x=cx-SNAP; x<=cx+SNAP; x++){
						if(!sea(x, y))	continue;
						int	u	= y * W + ((x % W) + W) % W;
						if((pass == 0) && (m_dland[u] < 2))	continue;
						long	dd	= (long)(x - cx) * (x - cx) + (long)(y - cy) * (y - cy);
						if(dd < best_d){	best_d	= dd;	best	= u;	}
					}
				}
				if(best >= 0)	return best;
			}
			return -1;
		}

		/*-------------------------------------------------------------------------
		 남은 값의 어림(사용자 지적 2026-12-31: 유해 회피를 켜면 계산이 몇 초씩 걸렸다)
		 곧은 거리만 어림값으로 쓰면 값이 비싼 바다가 많을 때 바다 전체를 훑는다. 그래서 칸을 HB x HB 로 묶은 거친 지도에서
		 도착지까지의 값을 먼저 구해 어림값으로 쓴다. 바다가 한 칸이라도 있으면 지날 수 있고 값은 묶음에서 가장 싼 것이라
		 대체로 실제보다 작다. 출발지까지 닿으면 멈추고, 못 정한 묶음은 그때의 값으로 친다. 못 구하면 null
		---------------------------------------------------------------------------*/
		private const int	HB	= 4;
		static private bool[]		m_hsea;
		private float[] make_hint(int s, int t, float[] len, int[] head)
		{
			int		hw	= W / HB, hh	= H / HB;
			if(m_hsea == null){
				bool[]	b	= new bool[hw * hh];
				for(int i=0; i<W*H; i++)	if(m_dland[i] != 0)	b[(i / W) / HB * hw + (i % W) / HB]	= true;
				m_hsea	= b;
			}
			float[]	dist	= new float[hw * hh], cost	= new float[hw * hh];
			bool[]	done	= new bool[hw * hh];
			for(int i=0; i<dist.Length; i++)	dist[i]	= float.MaxValue;
			int		hs	= (s / W) / HB * hw + (s % W) / HB, ht	= (t / W) / HB * hw + (t % W) / HB;
			heap	pq	= new heap(1 << 16);
			dist[ht]	= 0;
			pq.Push(0, ht);
			while(pq.Count > 0){
				float	f;
				int		v;
				pq.Pop(out f, out v);
				if(done[v])	continue;
				done[v]	= true;
				if(v == hs){
					for(int i=0; i<dist.Length; i++)	if(!done[i])	dist[i]	= f;
					return dist;
				}
				int		vx	= v % hw, vy	= v / hw;
				for(int d=0; d<16; d++){		// u 에서 v 로 오는 값. 도착지에서 거꾸로 넓힌다
					int	uy	= vy - DY[d];
					if((uy < 0) || (uy >= hh))	continue;
					int	ux	= ((vx - DX[d]) % hw + hw) % hw, u	= uy * hw + ux;
					if(done[u] || !m_hsea[u])	continue;
					float	c;
					if(m_opt.IsWind)	c	= m_opt.Factor(ux * HB + HB / 2, uy * HB + HB / 2, W, head[d]);
					else{
						c	= cost[u];			// 바람이 없으면 방향과 상관없으니 한 번만 구한다
						if(c == 0){
							int	x	= ux * HB, y	= uy * HB, h	= HB / 2;
							c	= Math.Min(Math.Min(m_opt.Factor(x, y, W, 0), m_opt.Factor(x + h, y, W, 0)), Math.Min(m_opt.Factor(x, y + h, W, 0), m_opt.Factor(x + h, y + h, W, 0)));
							cost[u]	= c;
						}
					}
					float	nd	= f + len[d] * HB * c;
					if(nd < dist[u]){	dist[u]	= nd;	pq.Push(nd, u);	}
				}
			}
			return null;
		}
		/*-------------------------------------------------------------------------
		 길 찾기. 못 찾으면 null
		---------------------------------------------------------------------------*/
		private List<Point> search(int s, int t)
		{
			float[]	len		= new float[16];
			int[]	head	= new int[16];
			for(int i=0; i<16; i++){
				len[i]	= (float)Math.Sqrt(DX[i] * DX[i] + DY[i] * DY[i]);
				head[i]	= route_option.Heading(DX[i], DY[i]);
			}
			float	min		= m_opt.Min;
			for(int i=0; i<m_dist.Length; i++)	m_dist[i]	= float.MaxValue;
			heap	pq	= new heap(1 << 20);
			m_dist[s]	= 0;
			m_dir[s]	= 255;
			pq.Push(0, s);
			// A*: 남은 직선 거리를 어림값으로 쓴다(칸의 값이 1 이상이라 넘치지 않는다). 시뮬레이션에서 Dijkstra 와 같은 길을 2~5배 빨리 찾았다
			int		tx	= t % W, ty	= t / W;
			float[]	hint	= make_hint(s, t, len, head);
			Array.Clear(m_closed, 0, m_closed.Length);
			while(pq.Count > 0){
				float	f;
				int		u;
				pq.Pop(out f, out u);
				if(m_closed[u])	continue;
				m_closed[u]	= true;
				f	= m_dist[u];
				if(u == t)	break;
				int		ux	= u % W, uy	= u / W;
				float	p	= pen(u);
				for(int d=0; d<16; d++){
					if(!edge_ok(ux, uy, d))	continue;
					int		v	= (uy + DY[d]) * W + ((ux + DX[d]) % W + W) % W;
					float	nd	= f + len[d] * p * m_opt.Factor(ux, uy, W, head[d]);
					if(u == s)	nd	+= start_cost(DX[d], DY[d]);
					if(!m_closed[v] && (nd < m_dist[v])){
						m_dist[v]	= nd;
						m_dir[v]	= (byte)d;
						int	hx	= Math.Abs((ux + DX[d]) - tx) % W, hy	= (uy + DY[d]) - ty;
						if(hx > W / 2)	hx	= W - hx;
						float	rest	= min * (float)Math.Sqrt((double)hx * hx + (double)hy * hy);
						if(hint != null)	rest	= Math.Max(rest, hint[(v / W) / HB * (W / HB) + (v % W) / HB] - HB * 2);
						pq.Push(nd + rest, v);
					}
				}
			}
			if(m_dist[t] == float.MaxValue)	return null;
			List<int>	cells	= new List<int>();
			for(int u=t; ; ){
				cells.Add(u);
				int	d	= m_dir[u];
				if(d == 255)	break;
				u	= (u / W - DY[d]) * W + ((u % W - DX[d]) % W + W) % W;
			}
			cells.Reverse();
			// 이음매를 넘어도 이어지게 x 를 풀어 둔다
			List<Point>	path	= new List<Point>();
			int	px	= cells[0] % W;
			path.Add(new Point(px, cells[0] / W));
			for(int i=1; i<cells.Count; i++){
				int	dx	= cells[i] % W - ((px % W) + W) % W;
				if(dx > W / 2)	dx	-= W;
				if(dx < -W / 2)	dx	+= W;
				px	+= dx;
				path.Add(new Point(px, cells[i] / W));
			}
			return path;
		}
		// 다듬는 동안 같은 선분을 여러 번 재므로 기억해 둔다. 기준(m_opt)이 바뀌면 비운다
		private struct seg_key : IEquatable<seg_key>
		{
			private readonly long	m_a, m_b;
			public seg_key(Point a, Point b){	m_a	= ((long)a.X << 32) ^ (uint)a.Y;	m_b	= ((long)b.X << 32) ^ (uint)b.Y;	}
			public bool Equals(seg_key k){	return (m_a == k.m_a) && (m_b == k.m_b);	}
			public override bool Equals(object o){	return (o is seg_key) && Equals((seg_key)o);	}
			public override int GetHashCode(){	return (m_a * 1000003 + m_b * 8191 + (m_a >> 32) * 31 + (m_b >> 32)).GetHashCode();	}
		}
		private readonly Dictionary<seg_key, float>	m_seg	= new Dictionary<seg_key, float>();
		private route_option	m_seg_opt;
		private float segment_memo(Point a, Point b)
		{
			if(m_seg_opt != m_opt){	m_seg.Clear();	m_seg_opt	= m_opt;	}
			seg_key	k	= new seg_key(a, b);
			float	v;
			if(!m_seg.TryGetValue(k, out v)){	v	= segment(a, b);	m_seg[k]	= v;	}
			return v;
		}
		// 곧은 선분의 값(땅 가까이는 불리하게). 땅을 지나면 -1
		private float segment(Point a, Point b)
		{
			float	dx	= b.X - a.X, dy	= b.Y - a.Y;
			float	l	= (float)Math.Sqrt(dx * dx + dy * dy);
			if(l == 0)	return 0;
			int		n	= (int)Math.Ceiling(l * 2);
			int		h	= route_option.Heading(dx, dy);
			float	t	= 0;
			for(int i=0; i<n; i++){
				float	f	= (i + 0.5f) / n;
				int		x	= (int)Math.Round(a.X + dx * f), y	= (int)Math.Round(a.Y + dy * f);
				if(!sea(x, y))	return -1;
				t	+= l / n * pen(y * W + ((x % W) + W) % W) * m_opt.Factor(x, y, W, h);
			}
			return t;
		}
		// 변침 한 번의 값(칸). 고정 몫(급가속을 끄고 켜는 시간 등) + 꺾는 각도에 비례하는 몫(도는 동안 느려진다).
		// 사용자 설명 2026-12-27: 변침의 종류·길이에 따라 1~3초, 급가속을 끄고 켜면 1~2초 추가.
		// 20노트(초당 측량 좌표 6)로 고정 3초 = 18, 90도에서 3초 더 = 도당 0.2 로 잡았다. 항해 기록(temp\sail_log.txt)으로 재서 맞출 값이다
		private const float	TURN_FIX_UNITS	= 18f;
		private const float	TURN_DEG_UNITS	= 0.2f;
		private float turn_cost(Point a, Point b, Point c)
		{
			double	x1	= b.X - a.X, y1	= b.Y - a.Y, x2	= c.X - b.X, y2	= c.Y - b.Y;
			double	deg	= Math.Abs(Math.Atan2(x1 * y2 - y1 * x2, x1 * x2 + y1 * y2)) * 180 / Math.PI;
			if((deg < 1) || (m_opt.mode == route_option.SHORT))	return 0;
			// 해역이 바뀌는 자리에서 변침하면 도는 동작이 거의 없다(사용자 설명). 얼마나 줄어드는지는 몰라 고정 몫만 절반으로 친다
			if(m_opt.IsEdge(b.X, b.Y, W))	return (TURN_FIX_UNITS / 2 + TURN_DEG_UNITS * (float)deg) / CELL;
			return (TURN_FIX_UNITS + TURN_DEG_UNITS * (float)deg) / CELL;
		}
		// 나아가던 방향에서 (dx, dy) 쪽으로 꺾는 값. 16방향이라 12도까지는 그대로 가는 것으로 본다
		private float start_cost(float dx, float dy)
		{
			if((m_course < 0) || (m_opt.mode == route_option.SHORT))	return 0;
			float	deg	= Math.Abs(((bearing(dx, dy) - m_course) % 360 + 540) % 360 - 180);
			return (deg <= 12)? 0: (TURN_FIX_UNITS + TURN_DEG_UNITS * deg) / CELL;
		}
		// o[i0..i1] 의 값(토막 + 안쪽 점의 변침). skip 은 빼고 본 점, rep 는 자리를 q 로 바꿔 본 점. 못 가는 토막이 있으면 -1
		private float chain(List<Point> o, int i0, int i1, int skip, Point q, int rep)
		{
			float	t		= 0;
			int		n		= 0;
			Point	p0		= Point.Empty, p1	= Point.Empty;
			for(int i=i0; i<=i1; i++){
				if(i == skip)	continue;
				Point	p	= (i == rep)? q: o[i];
				if((n >= 1) && (p == p1))	continue;		// 같은 자리의 점은 건너뛴다. 두면 그 변침이 공짜가 된다
				if(n >= 1){
					float	s	= segment_memo(p1, p);
					if(s < 0)	return -1;
					t	+= s;
				}
				if(n >= 2)	t	+= turn_cost(p0, p1, p);
				if((n == 1) && (i0 == 0))	t	+= start_cost(p.X - p1.X, p.Y - p1.Y);
				p0	= p1;
				p1	= p;
				n++;
			}
			return t;
		}
		// 값이 1% 넘게 늘지 않는 범위에서 곧게 편다
		private List<Point> simplify(List<Point> p)
		{
			if(m_opt.mode != route_option.SHORT)	return simplify(p, 1.03f);
			// 최단: 거의 펴지 않은 것이 최소 변침의 길보다 오히려 길 때가 있다(16방향의 계단이 남는다). 둘을 견줘 짧은 쪽을 쓴다
			route_option	opt	= m_opt;
			List<Point>		a	= simplify(p, 1.0005f);
			m_opt	= new route_option(opt);
			List<Point>		b	= simplify(p, 1.03f);
			m_opt	= opt;
			// 유해 회피를 켰으면 그 값까지, 아니면 거리만 견준다(칸의 값에는 해안 가까이의 벌점이 들어 있다)
			float			la	= chain(a, 0, a.Count - 1, -1, Point.Empty, -1), lb	= chain(b, 0, b.Count - 1, -1, Point.Empty, -1);
			if(!opt.is_avoid && (la >= 0) && (lb >= 0)){	la	= cells(a);	lb	= cells(b);	}
			return ((la < 0) || ((lb >= 0) && (lb <= la)))? b: a;
		}
		static private float cells(List<Point> p)
		{
			float	t	= 0;
			for(int i=1; i<p.Count; i++){
				float	dx	= p[i].X - p[i - 1].X, dy	= p[i].Y - p[i - 1].Y;
				t	+= (float)Math.Sqrt(dx * dx + dy * dy);
			}
			return t;
		}
		private List<Point> simplify(List<Point> p, float slack)
		{
			float[]	acc	= new float[p.Count];
			for(int k=1; k<p.Count; k++){
				float	s	= segment(p[k - 1], p[k]);
				acc[k]	= acc[k - 1] + ((s < 0)? 100f: s);
			}
			List<Point>	o	= new List<Point>();
			o.Add(p[0]);
			int	i	= 0;
			while(i < p.Count - 1){
				int	best	= i + 1, step	= 1;
				for(int j=p.Count-1; j>i+1; j-=step){
					float	s	= segment(p[i], p[j]);
					if((s >= 0) && (s <= (acc[j] - acc[i]) * slack)){	best	= j;	break;	}
					step	= Math.Max(1, (j - i) / 40);
				}
				o.Add(p[best]);
				i	= best;
			}
			// 변침을 줄인다(사용자 지적: 변침이 적어야 속도가 유지된다).
			// 변침 한 번의 값은 꺾는 각도에 따라 다르다(turn_cost. 사용자 요청 2026-12-27). 값 = 토막의 길이 + 변침 값으로 보고
			// 점을 빼거나, 잇닿은 두 점을 둘레의 자리 하나로 바꿔서 값이 줄면 받아들인다
			for(int guard=0; guard<256; guard++){
				float		best_gain	= 0.01f;
				List<Point>	best		= null;
				for(int k=1; k<o.Count-1; k++){
					// 점 빼기
					int		i0	= Math.Max(0, k - 2), i1	= Math.Min(o.Count - 1, k + 2);
					float	now	= chain(o, i0, i1, -1, Point.Empty, -1);
					if(now < 0){	best	= new List<Point>(o);	best.RemoveAt(k);	best_gain	= float.MaxValue;	break;	}
					float	c	= chain(o, i0, i1, k, Point.Empty, -1);
					if((c >= 0) && (now - c > best_gain)){	best_gain	= now - c;	best	= new List<Point>(o);	best.RemoveAt(k);	}
				}
				if(best_gain != float.MaxValue){
					for(int k=1; k<o.Count-2; k++){
						// 두 점(k, k+1)을 자리 하나로
						int		i0	= Math.Max(0, k - 2), i1	= Math.Min(o.Count - 1, k + 3);
						float	now	= chain(o, i0, i1, -1, Point.Empty, -1);
						if(now < 0)	continue;
						Point	p1	= o[k], p2	= o[k + 1];
						float	dx	= p2.X - p1.X, dy	= p2.Y - p1.Y;
						int		r	= (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy)) + 2;
						int		st	= Math.Max(1, r / 8);
						int		cx	= (p1.X + p2.X) / 2, cy	= (p1.Y + p2.Y) / 2;
						for(int y=cy-r; y<=cy+r; y+=st){
							for(int x=cx-r; x<=cx+r; x+=st){
								if(!sea(x, y))	continue;
								Point	q	= new Point(x, y);
								float	c	= chain(o, i0, i1, k + 1, q, k);
								if((c >= 0) && (now - c > best_gain)){
									best_gain	= now - c;
									best		= new List<Point>(o);
									best[k]		= q;
									best.RemoveAt(k + 1);
								}
							}
						}
					}
				}
				if(best == null)	break;
				o	= best;
			}
			for(int k=o.Count-1; k>0; k--)	if(o[k] == o[k - 1])	o.RemoveAt(k);
			return o;
		}

		/*-------------------------------------------------------------------------
		 from 에서 to 로 가는 길을 뒤에서 계산한다(둘 다 측량 좌표)
		---------------------------------------------------------------------------*/
		public void Plan(Point from, string from_name, Point to, string to_name, bool is_notify, route_option opt, float course = -1)
		{
			int	job;
			lock(m_lock){
				job			= ++m_job;
				m_from		= from_name ?? "";
				m_to		= to_name ?? "";
				if(m_goal != to)	m_passed	= 0;
				m_goal		= to;
				m_is_on		= true;
				m_is_busy	= true;
			}
			ThreadPool.QueueUserWorkItem(delegate{
				List<PointF>	res	= null;
				string			msg	= null;
				try{
					lock(m_calc){		// 계산은 한 번에 하나만(배열을 함께 쓴다)
						if(job != m_job)	return;
						string	how;
						int		start	= Environment.TickCount;
						m_course	= course;
						try{
							res	= compute(from, to, to_name, opt, true, out msg, out how);
						}finally{
							m_course	= -1;		// 뒤의 토막은 배에서 떠나지 않는다
						}
						LastMs	= Environment.TickCount - start;
						// 거리는 측량 좌표 그대로 적는다(사용자 결정 2026-12-27: 적도 길이 같은 것으로 환산하지 않는다)
						if(res != null)	msg	= "추천 항로: " + ((from_name != "")? from_name + " → ": "") + to_name + "  거리 " + length(res).ToString("#,0") + ", 변침 " + Math.Max(0, res.Count - 2).ToString() + "곳" + how;
					}
				}catch(Exception e){
					msg	= "추천 항로를 계산하지 못했습니다: " + e.Message;
				}
				lock(m_lock){
					if(job != m_job)	return;
					m_points	= res;
					m_is_follow	= false;
					m_is_busy	= false;
					if(is_notify || (res == null))	m_message	= msg;
					if(res == null)	m_is_on	= false;
				}
				m_lib.device.SetMustDrawFlag();
			});
		}
		/*-------------------------------------------------------------------------
		 체크포인트(변침점)를 따라간다(사용자 요청 2026-12-31: 목적지가 아니라 다음 체크포인트를 기준으로 맞춘다)
		 항로의 체크포인트는 그대로 두고 배에서 다음 체크포인트까지의 토막만 배의 자리로 고친다.
		 체크포인트에서 들어온 선에 수직인 선을 넘으면 지난 것으로 보고 다음으로 넘어간다.
		 넘기 전이라도 가까이에서 옆으로 비켜 있으면 넘어간다(is_passable. 사용자 지적 2026-12-31: 변침점에 다가갈수록 그 점을 밟으려고 크게 돌게 했다)
		 마지막 토막이면 목적지를 곧게 본 방향과 거리가 된다.
		 다시 계산해야 하면 false: 다음 체크포인트까지 땅이 막고 있거나 LOST_MAX 넘게 멀어졌다
		---------------------------------------------------------------------------*/
		public const float	LOST_MAX	= 40;		// 측량 좌표
		private PointF		m_leg_from;				// 지금 토막이 시작된 자리(직전에 지난 체크포인트)
		private float		m_leg_min, m_lost;		// 다음 체크포인트에 가장 가까웠던 거리, 거기서 도로 멀어진 거리
		private PointF?	m_hold_from;		// 지금 방향에 맞춰 옮긴 변침점의 원래 자리. 옮기지 않았으면 null
		private PointF		m_hold_leg;				// 옮기기 전의 m_leg_from
		private bool		m_is_follow;			// m_points[0] 이 배의 자리다
		private const float	START_NEAR	= 12, ON_LINE = 6;		// 측량 좌표
		// is_turning: 방금 변침점을 지나 도는 중이다. 해안을 한 칸 띄우는 것까지 따지면 안쪽이나 바깥으로 돈 배를 벗어났다고 본다
		public bool Follow(Point ship, bool is_turning = false)
		{
			Point	to;
			lock(m_lock){
				if(!m_is_on || (m_points == null) || (m_points.Count < 2))	return true;
				List<PointF>	pts	= new List<PointF>(m_points);		// 그리는 쪽이 쓰고 있을 수 있어 새로 만든다
				if(!m_is_follow){
					m_is_follow	= true;
					m_hold_from	= null;
					m_leg_from	= pts[0];
					m_leg_min	= float.MaxValue;
					// 계산은 배 옆의 바다 칸에서 시작한다. 그 점을 체크포인트로 두면 지나친 배가 되돌아가려고 맴돈다
					while((pts.Count > 2) && (Math.Abs(pts[1].X - pts[0].X) + Math.Abs(pts[1].Y - pts[0].Y) < START_NEAR))	pts.RemoveAt(1);
				}
				float	x	= near_x(ship.X, pts[1].X);
				while(pts.Count > 2){
					float	dx	= pts[1].X - m_leg_from.X, dy	= pts[1].Y - m_leg_from.Y;
					bool	is_past	= (x - pts[1].X) * dx + (ship.Y - pts[1].Y) * dy >= 0;		// 수직선을 넘었다
					if(!is_past && !is_passable(new PointF(x, ship.Y), m_leg_from, pts[1], pts[2]) && !is_direct(new PointF(x, ship.Y), pts[2], pts.Count == 3) && !is_back(new PointF(x, ship.Y), pts[1], pts[2]))	break;
					m_leg_from	= is_past? pts[1]: new PointF(x, ship.Y);		// 미리 넘기면 여기서부터 새 토막이다
					m_passed++;
					m_hold_from	= null;
					m_leg_min	= float.MaxValue;
					pts.RemoveAt(1);
					x	= near_x(ship.X, pts[1].X);
				}
				pts[0]	= new PointF(x, ship.Y);
				float	len	= (float)Math.Sqrt((x - pts[1].X) * (x - pts[1].X) + (ship.Y - pts[1].Y) * (ship.Y - pts[1].Y));
				m_leg_min	= Math.Min(m_leg_min, len);
				m_lost		= len - m_leg_min;
				m_points	= pts;
				m_next		= 1;
				if(m_lost > LOST_MAX)	return false;
				// 지나온 점에서 멀어지고 있는데 땅이 막아 버릴 수도 없다: 뒤를 가리키지 말고 지금 자리에서 다시 계산한다
				if((pts.Count > 2) && (m_lost > PASS_AT) && is_backward(pts[0], pts[1], pts[2]))	return false;
				// 계획한 선 위에 있으면 계산이 이미 지날 수 있다고 본 길이다(좁은 해협에서는 땅에 붙어 간다)
				float	lx	= pts[1].X - m_leg_from.X, ly	= pts[1].Y - m_leg_from.Y, l	= (float)Math.Sqrt(lx * lx + ly * ly);
				if((l < 1) || (Math.Abs((x - m_leg_from.X) * ly - (ship.Y - m_leg_from.Y) * lx) / l <= ON_LINE))	return true;
			}
			to	= GetTurnPoint(1);
			return !m_is_loaded || (m_dland == null) || is_clear(ship, to, is_turning? 1: 2);
		}
		/*-------------------------------------------------------------------------
		 지금 방향으로 그대로 가도 되면 다음 변침점을 그 방향 위로 옮긴다(사용자 지적 2027-01-01: 변침점 근처에서 어긋나면
		 그 점을 밟으려고 꺾었다가 곧바로 반대로 꺾으라고 했다). 옮긴 자리까지, 거기서 다음 점까지 땅이 막지 않고
		 늘어나는 거리가 변침 한 번의 값(TURN_FIX_UNITS)을 넘지 않을 때만이다. 되면 true
		---------------------------------------------------------------------------*/
		private const float	HOLD_TURN	= 20;		// 이보다 크게 어긋났으면 꺾으라고 한다
		private const float	HOLD_NEAR	= 30;		// 변침점이 이 안이면 밟으려고 꺾었다가 바로 되꺾게 하지 않는다(왼쪽 68도, 3초 뒤 오른쪽 117도라고 했다)
		// 방향이 아직 자리잡지 않았으면(is_fresh: 변침점을 막 지났거나 같은 방향으로 얼마 가지 않았다) 먼 변침점은 옮기지 않는다.
		// 변침하라는 대로 돌리는 동안 읽힌 방향에 맞춰 항로가 바뀌었다(사용자 지적 2027-01-02)
		private const float	HOLD_FAR	= 60;		// 측량 좌표
		private const float	HOLD_MOVE	= 12;		// 먼 변침점은 이보다 멀리 옮기지 않는다(300 앞의 점을 35 옮겼다가 6도를 고치자 되돌렸다)
		private const float	HOLD_SAME	= 2;		// 도. 지금 점을 이만큼 안에서 향하고 있으면 다시 놓지 않는다
		public bool HoldCourse(float course, bool is_fresh = false)
		{
			lock(m_lock){
				if(!m_is_on || !m_is_follow || (course < 0) || (m_points == null) || (m_points.Count < 3) || !m_is_loaded)	return false;
				// 늘 계산한 원래 자리에서 다시 정한다. 옮긴 자리에서 또 옮기면 잠깐 잘못 읽은 방향에 맞춘 것을 되돌리지 못한다
				// (항구를 나서며 270도로 읽힌 때 옮긴 점 때문에 오른쪽으로 꺾었다가 곧바로 왼쪽으로 40도를 꺾게 했다. 2027-01-01)
				PointF	p	= m_points[0], a = m_hold_from ?? m_points[1], b = m_points[2], at = a;
				float	len	= gap(p, a), old = len + gap(a, b), best = float.MaxValue;
				if(is_fresh && (len > HOLD_FAR))	return false;
				PointF	now	= m_points[1];
				if((gap(p, now) > PASS_AT) && (Math.Abs(((bearing(now.X - p.X, now.Y - p.Y) - course) % 360 + 540) % 360 - 180) <= HOLD_SAME)
					&& is_clear(Point.Round(p), Point.Round(now)) && is_clear(Point.Round(now), Point.Round(b)))	return true;
				if(Math.Abs(((bearing(a.X - p.X, a.Y - p.Y) - course) % 360 + 540) % 360 - 180) <= ((len <= HOLD_NEAR)? 90: HOLD_TURN)){
					double	r	= course * Math.PI / 180, vx = Math.Sin(r), vy = -Math.Cos(r);
					for(float l=CELL; l<=len*1.3f+16; l+=CELL/2f){
						PointF	q	= new PointF((float)(p.X + vx * l), (float)(p.Y + vy * l));
						float	d	= gap(q, a);
						if((d >= best) || ((len > HOLD_FAR) && (d > HOLD_MOVE)) || (l + gap(q, b) - old > TURN_FIX_UNITS))	continue;
						int		x	= (int)Math.Floor(q.X / CELL), y = (int)Math.Floor(q.Y / CELL);
						if((y < 0) || (y >= H) || (m_dland[y * W + ((x % W) + W) % W] < 2))	continue;
						if(!is_clear(Point.Round(p), Point.Round(q)) || !is_clear(Point.Round(q), Point.Round(b)))	continue;
						best	= d;	at	= q;
					}
				}
				bool	is_held	= best != float.MaxValue;
				if(!is_held && skip_stray(course))	return true;
				if(!is_held && m_hold_from.HasValue){
					// 옮긴 점을 아직 바로 향하고 있으면 그대로 둔다. 원래 점을 이미 지나쳤는데 되돌려 뒤를 가리켰다(왼쪽 169도. 2027-01-01)
					PointF	h	= m_points[1];
					if((gap(p, h) <= PASS_AT) || ((gap(p, h) <= HOLD_NEAR) && (Math.Abs(((bearing(h.X - p.X, h.Y - p.Y) - course) % 360 + 540) % 360 - 180) <= HOLD_TURN)))	return true;
				}
				if(is_held && (best < 1.5f))	at	= a;		// 원래 자리가 이미 그 방향 위에 있다
				if(!is_held && !m_hold_from.HasValue)	return false;
				if(at == a){
					release();		// 맞출 수 없으면 원래 자리로 돌아간다
					return is_held;
				}
				if(!m_hold_from.HasValue)	m_hold_leg	= m_leg_from;
				if(gap(m_points[1], at) >= 1.5f){		// 조금 다른 것은 그대로 둔다(표시가 흔들린다)
					List<PointF>	pts	= new List<PointF>(m_points);
					pts[1]		= at;
					m_points	= pts;
					m_leg_from	= p;
					m_leg_min	= gap(p, at);
					m_lost		= 0;
				}
				m_hold_from	= a;
				return is_held;
			}
		}
		/*-------------------------------------------------------------------------
		 다음 변침점은 크게 어긋나 있고 그 다음 점이 지금 방향에 더 가까우면, 곧장 갈 수 있는 동안 변침점을 버린다
		 (사용자 지적 2027-01-01: 알렉산드리아를 나서며 왼쪽 63도를 꺾고 6초 뒤 오른쪽으로 되꺾으라고 했다. 나일강 어귀에서는
		 해안을 한 칸 띄우는 것까지 따지면 버리지 못하므로 땅만 피한다)
		---------------------------------------------------------------------------*/
		public bool SkipStray(float course)
		{
			lock(m_lock){	return m_is_on && m_is_follow && (course >= 0) && (m_points != null) && skip_stray(course);	}
		}
		private bool skip_stray(float course)
		{
			if((m_points.Count < 3) || !has_land())	return false;
			PointF	p	= m_points[0], a = m_hold_from ?? m_points[1], b = new PointF(near_x(m_points[2].X, p.X), m_points[2].Y);
			float	to_a	= Math.Abs(((bearing(a.X - p.X, a.Y - p.Y) - course) % 360 + 540) % 360 - 180);
			float	to_b	= Math.Abs(((bearing(b.X - p.X, b.Y - p.Y) - course) % 360 + 540) % 360 - 180);
			if((to_a <= HOLD_TURN) || (to_b >= to_a) || (gap(p, b) > DIRECT) || !is_clear(Point.Round(p), Point.Round(b), 1))	return false;
			List<PointF>	pts	= new List<PointF>(m_points);
			pts.RemoveAt(1);
			m_hold_from	= null;
			m_leg_from	= p;
			m_leg_min	= gap(p, b);
			m_lost		= 0;
			m_passed++;
			m_points	= pts;
			return true;
		}
		static private float gap(PointF a, PointF b){	return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));	}
		/*-------------------------------------------------------------------------
		 그대로 나아가면 땅에 닿는가(사용자 요청 2027-01-01: 진행 방향에 육지나 섬이 있으면 새 경로를 낸다)
		 닿는 거리(측량 좌표). max 안에 없으면 -1. 목적지 항구 앞의 땅은 보지 않는다
		---------------------------------------------------------------------------*/
		private const float	GOAL_LAND	= 32;
		public float LandAhead(Point ship, float course, float max)
		{
			if(!m_is_loaded || (m_dland == null) || (course < 0))	return -1;
			double	a	= course * Math.PI / 180, vx = Math.Sin(a), vy = -Math.Cos(a);
			for(float l=CELL*1.5f; l<=max; l+=CELL/2f){		// 해안에 붙어 있으면 제 칸이 땅으로 적혀 있을 수 있다
				double	gx	= ship.X + vx * l, gy	= ship.Y + vy * l;
				int		x	= (int)Math.Floor(gx / CELL), y	= (int)Math.Floor(gy / CELL);
				if((y < 0) || (y >= H))	return -1;
				if(m_dland[y * W + ((x % W) + W) % W] != 0)	continue;
				if(m_is_on && (transform.SubVector_LoopX(new Point((int)gx, (int)gy), m_goal, def.GAME_WIDTH).Length() <= GOAL_LAND))	return -1;
				return l;
			}
			return -1;
		}
		// 이음매를 넘은 길은 x 가 풀려 있으니 x 를 to 가까이로 맞춘다
		static private float near_x(float x, float to)
		{
			while(x - to > def.GAME_WIDTH / 2)	x	-= def.GAME_WIDTH;
			while(to - x > def.GAME_WIDTH / 2)	x	+= def.GAME_WIDTH;
			return x;
		}
		/*-------------------------------------------------------------------------
		 다음 체크포인트를 밟지 않고 넘어가도 되는가: 바로 앞이거나, 가까운데 들어온 선보다 PASS_TURN 넘게 꺾어야 닿거나,
		 배가 그 다음 점에 이미 더 가깝다(목적지 앞에 와서도 뒤에 남은 점을 가리켰다, 사용자 지적 2026-12-31).
		 그 다음 점까지 땅이 막지 않을 때만이다(곶을 도는 점은 끝까지 겨눈다)
		---------------------------------------------------------------------------*/
		private const float	PASS_NEAR = 30, PASS_AT = 6, PASS_TURN = 10;		// 측량 좌표, 측량 좌표, 도
		// 그 다음 점이 DIRECT 안이고 거기까지 곧장 갈 수 있으면 변침점은 필요 없다(사용자 지적 2027-01-01: 리스본이 눈앞인데 왼쪽으로 돌아가라고 했다)
		// 바람이나 무법해역을 피하려고 일부러 도는 길은 먼 바다의 것이라 이 거리에는 들지 않는다
		private const float	DIRECT	= 120, DIRECT_PORT = 45;		// 측량 좌표
		static private bool is_direct(PointF ship, PointF next, bool is_goal)
		{
			if(!has_land())	return false;
			float	len	= gap(new PointF(near_x(ship.X, next.X), ship.Y), next);
			// 항구 앞에서는 해안을 한 칸 띄우지 않고 땅만 피한다. 어차피 해안으로 들어간다
			return (len <= DIRECT) && is_clear(Point.Round(ship), Point.Round(next), (is_goal && (len <= DIRECT_PORT))? 1: 2);
		}
		// 변침점에 갔다가 거의 되돌아 나와야 하고 그 다음 점까지 곧장 갈 수 있다: 지나온 점이다
		// (사용자 지적 2027-01-01: 목적지를 잘 향하고 있는데 뒤의 변침점으로 오른쪽 146도를 돌라고 했다)
		private const float	BACK_TURN	= 100;		// 도
		static private bool is_back(PointF ship, PointF a, PointF b)
		{
			// 해안을 한 칸 띄우는 것은 따지지 않는다. 해안 곁에서는 그 때문에 지나온 점을 버리지 못했다
			return is_backward(ship, a, b) && is_clear(Point.Round(ship), Point.Round(new PointF(near_x(b.X, ship.X), b.Y)), 1);
		}
		static private bool is_backward(PointF ship, PointF a, PointF b)
		{
			if(!has_land() || (gap(ship, a) < 1) || (gap(ship, a) > DIRECT))	return false;
			b	= new PointF(near_x(b.X, a.X), b.Y);
			float	turn	= Math.Abs(((bearing(b.X - a.X, b.Y - a.Y) - bearing(a.X - ship.X, a.Y - ship.Y)) % 360 + 540) % 360 - 180);
			return turn >= BACK_TURN;
		}
		/// <summary>지나온 변침점의 수. 바뀌면 새 토막이다</summary>
		public int Passed	{	get{	return m_passed;	}}
		static private bool has_land(){	return m_is_loaded && (m_dland != null);	}
		/// <summary>배가 도는 중이다. 전의 방향에 맞춰 옮긴 변침점을 더는 향하지 않으면 계산한 자리로 되돌린다</summary>
		public void Unhold(float course)
		{
			lock(m_lock){
				if(!m_is_on || !m_is_follow || (course < 0) || !m_hold_from.HasValue || (m_points == null) || (m_points.Count < 3))	return;
				PointF	p	= m_points[0], h = m_points[1];
				if((gap(p, h) <= PASS_AT) || (Math.Abs(((bearing(h.X - p.X, h.Y - p.Y) - course) % 360 + 540) % 360 - 180) <= HOLD_TURN))	return;
				release();
			}
		}
		// 옮긴 변침점을 원래 자리로 되돌린다. 원래 토막으로 보아 이미 지났으면 넘긴다
		// (지금 자리를 토막의 시작으로 삼으면 지나친 점이 앞으로 남은 점이 되어 계속 뒤를 가리켰다: 오른쪽 146도, 왼쪽 169도. 2027-01-01)
		private void release()
		{
			if(!m_hold_from.HasValue)	return;
			List<PointF>	pts	= new List<PointF>(m_points);
			PointF			p	= pts[0], a = m_hold_from.Value;
			m_hold_from	= null;
			m_leg_from	= m_hold_leg;
			pts[1]		= a;
			if((p.X - a.X) * (a.X - m_hold_leg.X) + (p.Y - a.Y) * (a.Y - m_hold_leg.Y) >= 0){
				pts.RemoveAt(1);
				m_leg_from	= a;
				m_passed++;
			}
			m_leg_min	= gap(p, pts[1]);
			m_lost		= 0;
			m_points	= pts;
		}
		static private bool is_passable(PointF ship, PointF leg_from, PointF at, PointF next)
		{
			float	dx	= at.X - ship.X, dy	= at.Y - ship.Y;
			float	len	= (float)Math.Sqrt(dx * dx + dy * dy);
			if(!m_is_loaded || (m_dland == null))	return false;
			float	nx	= near_x(ship.X, next.X), ax	= near_x(at.X, next.X);
			bool	is_closer	= (nx - next.X) * (nx - next.X) + (ship.Y - next.Y) * (ship.Y - next.Y) < (ax - next.X) * (ax - next.X) + (at.Y - next.Y) * (at.Y - next.Y);
			if(!is_closer && (len > PASS_AT)){
				if(len > PASS_NEAR)	return false;
				float	turn	= Math.Abs(((bearing(dx, dy) - bearing(at.X - leg_from.X, at.Y - leg_from.Y)) % 360 + 540) % 360 - 180);
				if(turn <= PASS_TURN)	return false;
			}
			return is_clear(Point.Round(ship), Point.Round(next));
		}
		// 그 자리에서 가장 가까운 바다까지(칸). 바다면 0, FREE 안에 없으면 FREE
		static private float shore_depth(Point at)
		{
			int		cx	= (int)Math.Floor((double)at.X / CELL), cy = (int)Math.Floor((double)at.Y / CELL), r = (int)FREE;
			float	best	= FREE;
			for(int y=Math.Max(0, cy - r); y<=Math.Min(H - 1, cy + r); y++)	for(int x=cx-r; x<=cx+r; x++){
				if(m_dland[y * W + ((x % W) + W) % W] > 0)	best	= Math.Min(best, (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)));
			}
			return best;
		}
		static private bool is_clear(Point from, Point to, int keep = 2)
		{
			Vector2	v	= transform.SubVector_LoopX(to, from, def.GAME_WIDTH);
			float	len	= v.Length() / CELL;
			int		n	= Math.Max(1, (int)(len * 2));		// 반 칸씩
			float	shore	= -1;
			for(int i=0; i<=n; i++){
				float	k	= (float)i / n, past = len * k, rest = len - past;
				bool	is_end	= rest <= FREE;			// 항구는 땅에 붙어 있다
				int		x	= (int)Math.Floor((from.X + v.X * k) / CELL), y	= (int)Math.Floor((from.Y + v.Y * k) / CELL);
				if((y < 0) || (y >= H))	return false;
				int		d	= m_dland[y * W + ((x % W) + W) % W];
				if(!is_end && (past > FREE) && (d < keep))	return false;
				if((past > 1) && (d == 0)){		// 배가 해안에 바짝 붙어 있어도 땅은 못 지난다
					// 끝에서도 그 자리가 땅에 든 만큼만 봐준다. 나일강에서 강둑을 가로질러 카이로 건너편으로 꺾으라고 했다(사용자 지적 2027-01-02)
					if(!is_end)		return false;
					if(shore < 0)	shore	= shore_depth(to);
					if(rest > shore + 1.5f)	return false;
				}
			}
			return true;
		}
		// 한 토막을 계산한다. 못 찾으면 null 이고 msg 에 까닭. how 는 알림 끝에 붙이는 말
		private List<PointF> compute(Point from, Point to, string to_name, route_option opt, bool is_main, out string msg, out string how)
		{
			msg	= null;
			how	= "";
			if(!load()){
				msg	= "추천 항로: 지도의 땅 자료(map\\worldmap_land.dat)를 읽지 못했습니다";
				return null;
			}
			opt.Prepare(m_dland, W, H);
			m_opt		= opt;
			m_seg_opt	= null;
			m_strict	= false;
			int			s	= snap(from), t	= snap(to);
			List<Point>	path	= null;
			if((s >= 0) && (t >= 0)){
				if(opt.is_avoid && opt.HasLawless)	opt.SetLane(get_lane(s, t, opt, is_main), W);
				path	= find(s, t);
			}
			if(path == null){
				msg	= "추천 항로: " + to_name + "까지 바닷길을 찾지 못했습니다" + (((s < 0) || (t < 0))? " (근처에 바다가 없습니다)": "");
				return null;
			}
			path	= simplify(path);
			if(opt.IsWind){
				// 다듬기는 점을 하나씩 바꾸므로 더 나은 길을 놓칠 때가 있다. 최소 변침의 길과 견줘 빠른 쪽을 쓴다
				m_opt	= new route_option(opt);
				List<Point>	plain	= find(s, t);
				if(plain != null)	plain	= simplify(plain);
				m_opt	= opt;
				if(plain != null){
					float	a	= chain(path, 0, path.Count - 1, -1, Point.Empty, -1), b	= chain(plain, 0, plain.Count - 1, -1, Point.Empty, -1);
					if((a < 0) || ((b >= 0) && (b <= a))){	path	= plain;	how	= " (바람을 봐도 최소 변침이 가장 빠름)";	}
					else if(b > 0)	how	= " (최소 변침보다 " + ((b - a) / b * 100).ToString("0.0") + "% 빠를 것으로 어림)";
				}
			}
			List<PointF>	res	= new List<PointF>();
			foreach(Point p in path)	res.Add(new PointF(p.X * CELL + CELL / 2f, p.Y * CELL + CELL / 2f));
			// 길은 항구 앞의 바다 칸에서 시작하고 끝난다. 항구(출발지·목적지의 자리)까지 이어 그린다
			// 바다 칸이 항구 바로 옆이면 그 점은 빼서 변침이 늘지 않게 한다
			add_end(res, from, true);
			add_end(res, to, false);
			return res;
		}
		// 정해진 구간을 기준마다 계산해 적는다(검증용. --show-linked 항로시험:<파일>)
		public void WriteTest(GvoDatabase db, string file)
		{
			string[]	legs	= {"말라가>제노바", "리스본>런던", "마르세이유>알렉산드리아", "런던>스톡홀름", "리스본>산토도밍고", "리스본>리우데자네이루",
								"세비야>캘리컷", "케이프타운>자카르타", "캘리컷>나가사키", "아카풀코>마닐라", "암스테르담>나가사키"};
			ThreadPool.QueueUserWorkItem(delegate{
				System.Text.StringBuilder	sb	= new System.Text.StringBuilder("구간\t기준\t유해 회피\t거리\t변침\tms\t비고\r\n");
				lock(m_calc){
					foreach(string leg in legs){
						string[]			n	= leg.Split('>');
						GvoWorldInfo.Info	a	= db.World.FindInfo(n[0]), b	= db.World.FindInfo(n[1]);
						if((a == null) || (b == null)){	sb.Append(leg + "\t장소 없음\r\n");	continue;	}
						for(int i=0; i<8; i++){
							if((leg == legs[legs.Length - 1]) && (i != 0) && (i != 3))	continue;		// 가장 먼 구간은 오래 걸려 둘만 잰다
							int				mode	= i % 4;
							route_option	opt		= new route_option(db, mode, i >= 4, GvoWorldInfo.Server.Helene);
							string			msg, how;
							int				start	= Environment.TickCount;
							List<PointF>	r		= compute(voyage_plan.GamePos(a), voyage_plan.GamePos(b), n[1], opt, false, out msg, out how);
							sb.Append(leg + "\t" + route_option.NAMES[mode] + "\t" + ((i >= 4)? "O": "") + "\t" + ((r == null)? msg: length(r).ToString("0") + "\t" + (r.Count - 2).ToString()) + "\t" + (Environment.TickCount - start).ToString() + "\t" + how + "\r\n");
						}
						File.WriteAllText(file, sb.ToString());
					}
					File.AppendAllText(file, "끝\r\n");
				}
			});
		}
		// 남들이 다니는 최적 항로. 항해 중에 다시 계산할 때마다 배의 자리에서 새로 구하면 비켜 간 배를 자꾸 더 밀어내므로
		// 목적지가 같고 배가 그 근처(LANE_KEEP)에 있는 동안은 처음 것을 쓴다. is_main 이 아니면(뒤의 토막) 기억하지 않는다
		private const int	LANE_KEEP	= 600;			// 측량 좌표
		private List<Point>	m_lane_path;
		private int			m_lane_goal	= -1;
		private List<Point> get_lane(int s, int t, route_option opt, bool is_main)
		{
			if(is_main && (m_lane_path != null) && (m_lane_goal == t)){
				float	best	= float.MaxValue;
				for(int i=1; i<m_lane_path.Count; i++){
					Point	a	= m_lane_path[i - 1], b	= m_lane_path[i];
					double	bx	= b.X - a.X, by	= b.Y - a.Y, l2	= bx * bx + by * by;
					double	x	= s % W - a.X, y	= s / W - a.Y;
					x	-= Math.Round((x - bx / 2) / W) * W;
					double	k	= (l2 <= 0)? 0: Math.Max(0, Math.Min(1, (x * bx + y * by) / l2));
					best	= Math.Min(best, (float)Math.Sqrt((x - bx * k) * (x - bx * k) + (y - by * k) * (y - by * k)));
				}
				if(best * CELL <= LANE_KEEP)	return m_lane_path;
			}
			m_opt	= opt.Plain();
			List<Point>	path	= find(s, t);
			if(path != null)	path	= simplify(path);
			m_opt	= opt;
			m_strict	= false;
			if(is_main){	m_lane_path	= path;	m_lane_goal	= t;	}
			return path;
		}
		private List<Point> find(int s, int t)
		{
			m_free_s	= s;
			m_free_t	= t;
			m_strict	= true;
			List<Point>	path	= search(s, t);
			// 한두 칸 너비의 해협을 지나야 하는 길은 띄우지 않고 다시 찾는다
			if(path == null){	m_strict	= false;	path	= search(s, t);	}
			return path;
		}
		static private float length(List<PointF> p)
		{
			float	total	= 0;
			for(int i=1; i<p.Count; i++){
				float	dx	= p[i].X - p[i - 1].X, dy	= p[i].Y - p[i - 1].Y;
				total	+= (float)Math.Sqrt(dx * dx + dy * dy);
			}
			return total;
		}

		/*-------------------------------------------------------------------------
		 다음 목적지 뒤에 이어지는 토막들(항해 계획. 사용자 요청 2026-12-30)
		 ports	들를 항구의 자리를 차례대로. ports[0] 은 Plan 의 목적지다
		 한 번 계산한 토막은 기억해 두었다가 다시 쓴다(한 곳을 지나면 나머지가 당겨지기만 한다)
		---------------------------------------------------------------------------*/
		private int					m_rest_job;
		private List<List<PointF>>	m_rest	= new List<List<PointF>>();
		private List<List<PointF>>	m_ride_lines	= new List<List<PointF>>();		// 지름길(마차, 철도, 운하, 캐러밴)
		private Dictionary<string, List<PointF>>	m_legs	= new Dictionary<string, List<PointF>>();
		// rides	그 항구까지 지름길로 가면 지나는 자리들(출발하는 항구부터), 배로 가면 null. rides[0] 은 지금 있는 곳에서 타는 것
		public void PlanRest(List<Point> ports, List<List<Point>> rides, route_option opt)
		{
			int	job;
			lock(m_lock){
				job		= ++m_rest_job;
				m_rest	= new List<List<PointF>>();
				m_ride_lines	= new List<List<PointF>>();
				foreach(List<Point> r in rides){
					if(r == null)	continue;
					List<PointF>	line	= new List<PointF>();
					foreach(Point p in r){
						float	x	= p.X;
						if(line.Count > 0){
							while(x - line[line.Count - 1].X > def.GAME_WIDTH / 2)	x	-= def.GAME_WIDTH;
							while(line[line.Count - 1].X - x > def.GAME_WIDTH / 2)	x	+= def.GAME_WIDTH;
						}
						line.Add(new PointF(x, p.Y));
					}
					m_ride_lines.Add(line);
				}
			}
			m_lib.device.SetMustDrawFlag();
			if(ports.Count < 2)	return;
			ThreadPool.QueueUserWorkItem(delegate{
				for(int i=1; i<ports.Count; i++){
					if(rides[i] != null){
						lock(m_lock){
							if(job != m_rest_job)	return;
							m_rest.Add(null);
						}
						continue;
					}
					string			key	= opt.Key + ports[i - 1].ToString() + ports[i].ToString(), msg, how;
					List<PointF>	leg	= null;
					try{
						lock(m_calc){
							if(job != m_rest_job)	return;
							if(!m_legs.TryGetValue(key, out leg)){
								leg	= compute(ports[i - 1], ports[i], "", opt, false, out msg, out how);
								if(m_legs.Count > 200)	m_legs.Clear();
								m_legs[key]	= leg;
							}
						}
					}catch{
					}
					lock(m_lock){
						if(job != m_rest_job)	return;
						m_rest.Add(leg);		// 못 찾은 토막은 null
					}
					m_lib.device.SetMustDrawFlag();
				}
			});
		}
		// 다음 목적지까지의 거리. 모르면 -1
		public float Length{
			get{	lock(m_lock){	return (m_is_on && (m_points != null))? length(m_points): -1;	}}
		}
		// 뒤의 i 번째 토막의 거리. 아직 계산하지 않았거나 길이 없으면 -1
		public float GetRestLength(int i)
		{
			lock(m_lock){	return ((i < m_rest.Count) && (m_rest[i] != null))? length(m_rest[i]): -1;	}
		}
		private void add_end(List<PointF> res, Point game, bool is_head)
		{
			PointF	near	= is_head? res[0]: res[res.Count - 1];
			float	x		= game.X;
			while(x - near.X > def.GAME_WIDTH / 2)	x	-= def.GAME_WIDTH;		// 이음매를 넘은 길은 x 가 풀려 있다
			while(near.X - x > def.GAME_WIDTH / 2)	x	+= def.GAME_WIDTH;
			PointF	p	= new PointF(x, game.Y);
			float	dx	= p.X - near.X, dy	= p.Y - near.Y;
			bool	is_close	= (dx * dx + dy * dy < 24 * 24) && (res.Count > 2);
			if(is_head){
				if(is_close)	res[0]	= p;
				else			res.Insert(0, p);
			}else{
				if(is_close)	res[res.Count - 1]	= p;
				else			res.Add(p);
			}
		}
		/*-------------------------------------------------------------------------
		 항해 안내: 배의 자리로 지금 어느 토막 위에 있는지 찾아 다음 변침점을 알려 준다
		 (사용자 요청 2026-12-27: 현재 위치·방향·속도로 다음 변침점을 저절로 판단한다)
		 next	다음 변침점(마지막이면 도착지)
		 dist	거기까지의 거리(측량 좌표)
		 turn_to	거기서 틀 방향(나침반 각도, 북 0 시계 방향). 도착지면 -1
		 off	항로에서 벗어난 거리(측량 좌표). 따라가는 중(Follow)이면 다음 체크포인트에서 도로 멀어진 거리
		---------------------------------------------------------------------------*/
		public bool GetGuide(Point ship, out int next, out float dist, out float head_to, out float turn_to, out float off, out bool is_goal)
		{
			next	= -1;	dist	= 0;	head_to	= -1;	turn_to	= -1;	off	= 0;	is_goal	= false;
			List<PointF>	pts;
			bool	is_follow;
			float	lost;
			lock(m_lock){	pts	= m_is_on? m_points: null;	is_follow	= m_is_follow;	lost	= m_lost;	}
			if((pts == null) || (pts.Count < 2))	return false;
			float	best	= float.MaxValue;
			int		bi		= -1;
			float	sx		= 0;
			for(int i=0; i<(is_follow? 1: pts.Count-1); i++){		// 따라가는 중이면 첫 토막이 배에서 다음 체크포인트까지다
				// 이음매를 넘은 길은 x 가 풀려 있으니 배의 x 를 토막 가까이로 맞춘다
				float	x	= ship.X, mid	= (pts[i].X + pts[i + 1].X) / 2;
				while(x - mid > def.GAME_WIDTH / 2)	x	-= def.GAME_WIDTH;
				while(mid - x > def.GAME_WIDTH / 2)	x	+= def.GAME_WIDTH;
				float	ax	= pts[i].X, ay	= pts[i].Y, bx	= pts[i + 1].X - ax, by	= pts[i + 1].Y - ay;
				float	l2	= bx * bx + by * by;
				float	t	= (l2 <= 0)? 0: ((x - ax) * bx + (ship.Y - ay) * by) / l2;
				t	= Math.Max(0f, Math.Min(1f, t));
				float	dx	= x - (ax + bx * t), dy	= ship.Y - (ay + by * t);
				float	d	= dx * dx + dy * dy;
				if(d <= best){	best	= d;	bi	= i;	sx	= x;	}		// 같으면 뒤 토막(이미 지난 변침점은 넘긴다)
			}
			if(bi < 0)	return false;
			next	= bi + 1;
			off		= is_follow? lost: (float)Math.Sqrt(best);
			float	nx	= pts[next].X - sx, ny	= pts[next].Y - ship.Y;
			dist	= (float)Math.Sqrt(nx * nx + ny * ny);
			head_to	= bearing(nx, ny);
			is_goal	= next == pts.Count - 1;
			if(!is_goal)	turn_to	= bearing(pts[next + 1].X - pts[next].X, pts[next + 1].Y - pts[next].Y);
			m_next	= next;
			return true;
		}
		// 배에서 목적지를 곧장 본 방향. 없으면 -1
		public float GetGoalBearing(Point ship)
		{
			lock(m_lock){
				if(!m_is_on || (m_points == null) || (m_points.Count < 2))	return -1;
				PointF	p	= m_points[m_points.Count - 1];
				float	x	= p.X - ship.X;
				while(x > def.GAME_WIDTH / 2)	x	-= def.GAME_WIDTH;
				while(x < -def.GAME_WIDTH / 2)	x	+= def.GAME_WIDTH;
				return bearing(x, p.Y - ship.Y);
			}
		}
		// 나침반 각도(북 0, 동 90). 지도는 아래가 남쪽이다
		static private float bearing(float dx, float dy)
		{
			double	a	= Math.Atan2(dx, -dy) * 180 / Math.PI;
			if(a < 0)	a	+= 360;
			return (float)a;
		}
		private int	m_next	= -1;		// 다음 변침점(그릴 때 밝힌다)
		/// <summary>i 째 변침점의 자리(측량 좌표). 없으면 빈 값</summary>
		public Point GetTurnPoint(int i)
		{
			lock(m_lock){
				if((m_points == null) || (i < 0) || (i >= m_points.Count))	return Point.Empty;
				int	x	= (int)Math.Round(m_points[i].X) % def.GAME_WIDTH;
				return new Point((x < 0)? x + def.GAME_WIDTH: x, (int)Math.Round(m_points[i].Y));
			}
		}
		/// <summary>from 에서 to 를 곧게 본 방위각과 거리</summary>
		static public float GetBearing(Point from, Point to, out float dist)
		{
			Vector2	v	= transform.SubVector_LoopX(to, from, def.GAME_WIDTH);
			dist	= v.Length();
			return bearing(v.X, v.Y);
		}

		public void Clear()
		{
			lock(m_lock){
				m_job++;
				m_points	= null;
				m_is_follow	= false;
				m_passed	= 0;
				m_is_on		= false;
				m_is_busy	= false;
				m_next		= -1;
				m_rest_job++;
				m_rest		= new List<List<PointF>>();
				m_ride_lines	= new List<List<PointF>>();
			}
		}
		// 알릴 말이 있으면 한 번 돌려준다
		public string TakeMessage()
		{
			lock(m_lock){
				string	s	= m_message;
				m_message	= null;
				return s;
			}
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		// 색과 투명도는 설정(지도 설정 및 범례 > 항로·그 밖)에서 고른다(사용자 요청 2026-12-30)
		// dark 는 밝기를 줄이는 비율(뒤의 토막·번호표), 투명도는 선과 변침점에만 쓴다(번호표는 읽혀야 한다)
		static public int GetColor(int rgb, int clear, float dark)
		{
			int	a	= 255 * (100 - clear) / 100;
			return unchecked((a << 24) | ((int)(((rgb >> 16) & 255) * dark) << 16) | ((int)(((rgb >> 8) & 255) * dark) << 8) | (int)((rgb & 255) * dark));
		}
		public int	FixedColor	= -1;		// 설정의 색 대신 쓸 색(2P 의 항로). -1 이면 설정을 따른다
		public int BaseColor{	get{	return (FixedColor >= 0)? FixedColor: m_lib.setting.route_color;	}}
		private int color(float dark, bool is_clear){	return GetColor(BaseColor, is_clear? m_lib.setting.route_clear: 0, dark);	}
		private int fade(int argb)
		{
			int	a	= ((argb >> 24) & 255) * (100 - m_lib.setting.route_clear) / 100;
			return unchecked((a << 24) | (argb & 0xFFFFFF));
		}
		private const int	HALO_COLOR	= unchecked((int)0xE0FFFFFF);
		private const int	DOT_COLOR	= unchecked((int)0xFFFFFFFF);
		private const int	RIDE_COLOR	= unchecked((int)0xFF2F7D4F);		// 지름길: 초록 점선
		private bool		m_draw_ride;
		private const int	GOAL_COLOR	= unchecked((int)0xFFE02020);
		private List<PointF>	m_draw_points;
		// 들를 차례의 번호(측량 좌표, 글). 그 자리에 작은 표로 그린다
		public List<KeyValuePair<Point, string>>	Marks	= new List<KeyValuePair<Point, string>>();
		// 배가 둘이면 같은 곳의 번호를 표 하나에 칸을 나눠 쓴다: [1P 3|2P 4]. 칸의 색이 그 배의 항로 색이다
		// (사용자 지적 2027-01-01: 두 계획의 번호가 같은 자리에 포개져 읽을 수 없었다). 차례는 계획마다 따로 센다
		private class mark_cell{	public string text;	public int color;	public Rectangle size;	public float w;	}
		static public void DrawMarks(List<KeyValuePair<string, route_planner>> list, GvoWorldInfo world)
		{
			list	= list.FindAll(delegate(KeyValuePair<string, route_planner> l){	return l.Value.Marks.Count > 0;	});
			if(list.Count == 0)	return;
			gvt_lib	lib	= list[0].Value.m_lib;
			float	dpi	= Useful.GetDpiRatio();
			bool	is_two	= (list.Count > 1) || (list[0].Key.IndexOf('·') >= 0);
			List<KeyValuePair<Point, List<mark_cell>>>	tags	= new List<KeyValuePair<Point, List<mark_cell>>>();
			foreach(KeyValuePair<string, route_planner> l in list)	foreach(KeyValuePair<Point, string> m in l.Value.Marks){
				mark_cell	c	= new mark_cell();
				c.text	= (is_two? l.Key + " ": "") + m.Value;
				c.color	= l.Value.color((m.Value == l.Value.Marks[0].Value)? 0.82f: 0.55f, false);
				c.size	= lib.device.MeasureText(font_type.ui, c.text, Color.White);
				c.w		= (int)Math.Max(c.size.Height, c.size.Width + 6 * dpi);
				int		at	= tags.FindIndex(delegate(KeyValuePair<Point, List<mark_cell>> t){	return t.Key == m.Key;	});
				if(at < 0){	at	= tags.Count;	tags.Add(new KeyValuePair<Point, List<mark_cell>>(m.Key, new List<mark_cell>()));	}
				tags[at].Value.Add(c);
			}
			List<RectangleF>	used	= new List<RectangleF>(), icons	= new List<RectangleF>();
			int		serial;
			if(world != null)	world.GetIconBoxes(icons, out serial);		// 지도 그림의 픽셀 x 지도 배율
			lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(delegate(Vector2 offset, LoopXImage image){
				float	rate	= image.ImageSize.X / (float)def.GAME_WIDTH;
				Vector2	client	= lib.device.client_size;
				foreach(KeyValuePair<Point, List<mark_cell>> t in tags){
					Vector2	p	= image.GlobalPos2LocalPos(new Vector2(t.Key.X * rate, t.Key.Y * rate), offset);
					if((p.X < -50) || (p.Y < -50) || (p.X > client.X + 50) || (p.Y > client.Y + 50))	continue;
					float	line	= (float)Math.Max(1, Math.Round(dpi)), w = line, h = t.Value[0].size.Height;
					foreach(mark_cell c in t.Value)	w	+= c.w + line;
					// 가까운 다른 도시의 기호(이 자리를 기준으로). 이 도시의 기호는 뺀다
					float	scale	= image.ImageScale, loop = image.ImageSize.X * scale, mx = t.Key.X * rate * scale, my = t.Key.Y * rate * scale;
					List<RectangleF>	near	= new List<RectangleF>();
					foreach(RectangleF b in icons){
						float	bx	= b.X - mx, by = b.Y - my;
						bx	-= loop * (float)Math.Round(bx / loop);
						if((Math.Abs(bx) > 200 * dpi) || (Math.Abs(by) > 200 * dpi))	continue;
						near.Add(new RectangleF(bx, by, b.Width, b.Height));
					}
					// 바로 옆 도시의 기호도 이 자리를 덮을 수 있다. 가운데가 가장 가까운 것 하나만 이 도시의 것이다
					int		own	= -1;
					float	own_len	= float.MaxValue;
					for(int i=0; i<near.Count; i++){
						float	ox	= near[i].X + near[i].Width / 2, oy = near[i].Y + near[i].Height / 2, len = ox * ox + oy * oy;
						if(near[i].Contains(0, 0) && (len < own_len)){	own	= i;	own_len	= len;	}
					}
					if(own >= 0)	near.RemoveAt(own);
					// 배가 하나면 도시 기호 자리에 겹친다(옆에 두면 이름을 가린다). 둘이면 표가 넓어 기호의 왼쪽에 붙인다(이름은 대개 오른쪽이다)
					float	x	= is_two? -9 * dpi - w: -w / 2;
					RectangleF	r	= RectangleF.Empty;
					float	best	= float.MaxValue;
					// 가까운 다른 곳의 표나 다른 도시의 기호와 겹치면 아래, 위, 옆으로 비킨다(사그레스의 표가 리스본을 덮었다. 사용자 화면 2027-01-01)
					for(int i=0; i<36; i++){
						int		k	= i % 12, side	= i / 12, step	= ((k & 1) != 0)? (k + 1) / 2: -k / 2;
						float	dx	= (side == 0)? 0: (is_two? ((side == 1)? -h / 2: -h): ((side == 1)? -w / 2: w / 2));
						RectangleF	c	= new RectangleF(x + dx, step * (h / 2) - h / 2 - line, w, h + line * 2);
						RectangleF	at	= new RectangleF((int)(p.X + c.X), (int)(p.Y + c.Y), c.Width, c.Height);
						float	cost	= (step * step * 12 + side * 8) * dpi * dpi;		// 멀리 비킬수록 나쁘다
						foreach(RectangleF n in near){	RectangleF	o	= RectangleF.Intersect(n, c);	cost	+= o.Width * o.Height;	}
						if(used.Exists(delegate(RectangleF o){	return o.IntersectsWith(at);	}))	cost	+= 100000;
						if(cost < best){	best	= cost;	r	= at;	}
					}
					used.Add(r);
					// z 를 0 으로 둔다. 뒤로 두면 항로 선이 표 위로 지나간다
					lib.device.DrawFillRect(new Vector3(r.X, r.Y, 0), new Vector2(r.Width, r.Height), DOT_COLOR);
					float	cx	= r.X + line;
					foreach(mark_cell c in t.Value){
						lib.device.DrawFillRect(new Vector3(cx, r.Y + line, 0), new Vector2(c.w, h), c.color);
						lib.device.DrawText(font_type.ui, c.text, (int)(cx + (c.w - c.size.Width) / 2), (int)(r.Y + line), Color.White);
						cx	+= c.w + line;
					}
				}
			}), 0);
		}
		/// <summary>같은 길을 그리고 있는가(두 배의 계획이 같을 때 한 번만 그리려고)</summary>
		public bool IsSameLine(route_planner o)
		{
			List<PointF>	a, b;
			lock(m_lock){	a	= m_is_on? m_points: null;	}
			lock(o.m_lock){	b	= o.m_is_on? o.m_points: null;	}
			if((a == null) || (b == null))	return (a == null) && (b == null);
			if(a.Count != b.Count)	return false;
			for(int i=0; i<a.Count; i++)	if((Math.Abs(a[i].X - b[i].X) > 12) || (Math.Abs(a[i].Y - b[i].Y) > 12))	return false;
			return true;
		}
		private bool			m_draw_rest;

		public void Draw()
		{
			// 뒤의 토막은 가는 점선으로 먼저, 지금 가는 토막은 그 위에
			List<List<PointF>>	rest, rides;
			lock(m_lock){	rest	= new List<List<PointF>>(m_rest);	rides	= new List<List<PointF>>(m_ride_lines);	}
			m_draw_rest	= true;
			foreach(List<PointF> leg in rest){
				if((leg == null) || (leg.Count < 2))	continue;
				m_draw_points	= leg;
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 0);
			}
			m_draw_ride	= true;
			foreach(List<PointF> leg in rides){
				if(leg.Count < 2)	continue;
				m_draw_points	= leg;
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 0);
			}
			m_draw_ride	= false;
			m_draw_rest	= false;
			lock(m_lock){	m_draw_points	= m_is_on? m_points: null;	}
			if((m_draw_points == null) || (m_draw_points.Count < 2))	return;
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 0);
		}
		private void draw_proc(Vector2 offset, LoopXImage image)
		{
			float		dpi		= Useful.GetDpiRatio();
			float		rate	= image.ImageSize.X / (float)def.GAME_WIDTH;		// 측량 좌표 -> 지도 그림의 픽셀
			List<PointF>	pts	= m_draw_points;
			// 길이 이음매를 넘으면 지도 한 벌 옆에도 그려야 이어진다
			for(int shift=-1; shift<=1; shift++){
				Vector2[]	v		= new Vector2[pts.Count];
				float		min_x	= float.MaxValue, max_x	= float.MinValue;
				for(int i=0; i<pts.Count; i++){
					v[i]	= image.GlobalPos2LocalPos(new Vector2(pts[i].X * rate + shift * image.ImageSize.X, pts[i].Y * rate), offset);
					min_x	= Math.Min(min_x, v[i].X);
					max_x	= Math.Max(max_x, v[i].X);
				}
				if((max_x < 0) || (min_x > m_lib.device.client_size.X))	continue;

				d3d_line	line	= m_lib.device.line;
				float		old_w	= line.Width;
				bool		old_aa	= line.Antialias;
				float[]		old_d	= line.Dash;
				line.Antialias	= true;
				line.Dash		= null;
				line.Width		= (m_draw_rest? 3.5f: 5f) * dpi;
				line.Draw(v, fade(m_draw_rest? unchecked((int)0xA0FFFFFF): HALO_COLOR));
				line.Width		= (m_draw_rest? 1.6f: 2.5f) * dpi;
				if(m_draw_rest)	line.Dash	= new float[]{ 7f * dpi, 4f * dpi };
				if(m_draw_ride){	line.Width	= 2.5f * dpi;	line.Dash	= new float[]{ 2.5f * dpi, 2.5f * dpi };	}
				line.Draw(v, m_draw_ride? fade(RIDE_COLOR): color(m_draw_rest? 0.7f: 1f, true));
				line.Width		= old_w;
				line.Antialias	= old_aa;
				line.Dash		= old_d;

				if(m_draw_rest)	continue;
				// 변침점: 흰 테두리의 주황 네모. 도착지는 빨강
				for(int i=1; i<v.Length; i++){
					bool	is_goal	= i == v.Length - 1;
					float	r		= (is_goal? 5f: ((i == m_next)? 5.5f: 3.5f)) * dpi;
					m_lib.device.DrawFillRect(new Vector3(v[i].X - r - dpi, v[i].Y - r - dpi, 0.1f), new Vector2((r + dpi) * 2, (r + dpi) * 2), fade(DOT_COLOR));
					m_lib.device.DrawFillRect(new Vector3(v[i].X - r, v[i].Y - r, 0.1f), new Vector2(r * 2, r * 2), is_goal? fade(GOAL_COLOR): color(1f, true));
				}
			}
		}

		/*-------------------------------------------------------------------------
		 작은 힙
		---------------------------------------------------------------------------*/
		private class heap
		{
			private float[]	m_k;
			private int[]	m_v;
			public int		Count;
			public heap(int n){	m_k	= new float[n];	m_v	= new int[n];	}
			public void Push(float key, int val)
			{
				if(Count == m_k.Length){	Array.Resize(ref m_k, Count * 2);	Array.Resize(ref m_v, Count * 2);	}
				int	i	= Count++;
				while(i > 0){
					int	p	= (i - 1) >> 1;
					if(m_k[p] <= key)	break;
					m_k[i]	= m_k[p];	m_v[i]	= m_v[p];	i	= p;
				}
				m_k[i]	= key;	m_v[i]	= val;
			}
			public void Pop(out float key, out int val)
			{
				key	= m_k[0];	val	= m_v[0];
				Count--;
				if(Count == 0)	return;
				float	lk	= m_k[Count];
				int		lv	= m_v[Count];
				int		i	= 0;
				while(true){
					int	c	= i * 2 + 1;
					if(c >= Count)	break;
					if((c + 1 < Count) && (m_k[c + 1] < m_k[c]))	c++;
					if(m_k[c] >= lk)	break;
					m_k[i]	= m_k[c];	m_v[i]	= m_v[c];	i	= c;
				}
				m_k[i]	= lk;	m_v[i]	= lv;
			}
		}
	}
}
