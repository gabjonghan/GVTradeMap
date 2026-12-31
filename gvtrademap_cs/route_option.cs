/*-------------------------------------------------------------------------

 추천 항로의 기준 (사용자 제안 2026-12-27: 세로돛 추천, 가로돛 추천, 최소 변침, 최단 경로, 유해 회피, 최적 학습)
 기준은 하나만 고르고 "유해 회피"는 따로 켠다. 항해 화면의 "항해 계획"에서 고른다.

 칸 하나를 지나는 값(곧은 칸 길이의 배수)을 정한다. route_planner 가 길을 찾고 다듬을 때 곱한다.
	바람		해역마다의 풍향(계절)과 속도 보너스로 배의 속도를 어림해 그 역수를 쓴다
				돛의 식: 순풍에서 세로돛 2/3·가로돛 4/3, 옆바람에서 1, 역풍에서 둘 다 2/3. 상한 1300 = 20노트로 가정한다
				배는 롱 스쿠너(세로돛 1014, 가로돛 803)와 클리퍼(687, 777)로 어림한다. 게임에서 잰 값이 아니다
	유해 회피	(사용자 설명) 대서양은 해역이 바뀌는 자리 위주로, 무법 해역은 남들이 다니는 최적 항로에서 벗어나서, 희망봉 근처는 크게 돈다
				무법 해역(사용자 설명 2026-12-31): 무조건 돌아가는 것이 아니라 그 안에서 최적 항로(회피를 끈 최소 변침의 길)의
				둘레 LANE_NEAR 만 비켜 간다. 해역 전체를 비싸게 치지 말 것.
				1.6 이상이면 말라카 해협처럼 비킬 자리가 없는 곳에서 멀리 돈다
				값의 크기(1.9, 2.2, 1.3, 3 배)와 거리는 어림으로 정한 것이다
				기준이 되는 길(사용자 설명 2026-12-31): 희망봉 → 남대서양을 가로질러 → 곡물해안과 산로케곶 앞바다 사이의
				경계선으로 북쪽으로 직진 → 마데이라 앞바다. 아프리카 쪽 바다는 그 경계 말고는 비싸게 치고(2.2),
				남대서양과 마데이라 앞바다는 가로질러도 된다. 3 이면 아프리카 서해안의 도시로 갈 때도 멀리 돈다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Text;
using gvo_base;

namespace gvtrademap_cs
{
	public class route_option
	{
		public const int	TURN	= 0, SHORT	= 1, FORE	= 2, SQUARE	= 3;
		static public readonly string[]	NAMES	= {"최소 변침", "최단 거리", "바람 (세로돛)", "바람 (가로돛)"};
		static public readonly string[]	TIPS	= {
			"변침 한 번을 거리로 쳐서 변침이 적은 길을 찾습니다(기본)",
			"변침이 늘어도 거리가 가장 짧은 길을 찾습니다",
			"지금 계절의 풍향과 해역 속도 보너스를 봅니다. 세로돛이 큰 배(롱 스쿠너)로 어림합니다",
			"지금 계절의 풍향과 해역 속도 보너스를 봅니다. 가로돛이 큰 배(클리퍼)로 어림합니다",
		};
		static private readonly string[]	ATLANTIC	= {
			"북동대서양", "북대서양",
			"중앙대서양", "버뮤다제도 앞바다", "코드 곶 앞바다", "테라 노바 앞바다", "산로케곶 앞바다", "남서 대서양", "아르헨티나 해저분지", "조지아 해저분지",
		};
		// 아프리카 쪽 바다. 서로 사이의 경계도 안전한 길로 보지 않는다. 그래서 큰 바다로 갈 때는 곡물해안과 산로케곶 사이의 경계를 탄다
		static private readonly string[]	AFRICA		= { "카나리아 앞바다", "곡물해안 앞바다", "황금해안 앞바다", "기니 만", "나미비아 앞바다" };
		static private readonly string[]	CAPE		= { "희망봉 앞바다", "아굴라스 곶" };
		private const float	OPEN_COST	= 1.9f, AFRICA_COST	= 2.2f, LANE_COST	= 1.3f, CAPE_COST	= 3f;
		private const int	EDGE_NEAR	= 4, EDGE_TURN	= 2;	// 해역 경계에서의 거리(해역 그림의 칸. 한 칸이 측량 좌표 8)
		private const int	CAPE_WIDE	= 25;					// 희망봉 둘레에서 땅을 띄우는 거리(칸. 측량 좌표 200)
		private const int	LANE_NEAR	= 12;					// 무법 해역에서 최적 항로와 띄우는 거리(칸. 측량 좌표 100쯤). 어림값
		private const byte	ZONE_OPEN	= 1, ZONE_CAPE	= 2, ZONE_EDGE	= 4;

		public readonly int		mode;
		public readonly bool	is_avoid;
		public readonly string	Key;					// 이것이 같으면 결과도 같다(뒤의 토막을 기억할 때 쓴다)
		private byte[]			m_region;
		private int				m_w, m_h;
		private bool[]			m_is_atlantic	= new bool[256], m_is_africa	= new bool[256], m_is_cape	= new bool[256], m_is_lawless	= new bool[256];
		private float[,]		m_wind;					// [해역, 64 방위]. null 이면 바람을 보지 않는다
		private float			m_min	= 1f;
		private byte[]			m_lane;					// 무법 해역에서 최적 항로에 가까운 칸. null 이면 없다
		static private byte[]	s_zone;					// 해역 그림의 칸마다의 표시(한 번만 만든다)

		public bool IsWind{		get{	return (mode == FORE) || (mode == SQUARE);	}}
		public float Min{		get{	return m_min;	}}	// 가장 싼 칸의 값(A* 의 어림값에 곱한다)

		public route_option(GvoDatabase db, int _mode, bool _is_avoid, GvoWorldInfo.Server server)
		{
			mode		= ((_mode < 0) || (_mode >= NAMES.Length))? TURN: _mode;
			is_avoid	= _is_avoid;
			StringBuilder	key	= new StringBuilder(mode.ToString() + (is_avoid? "!": ""));
			string[]		names	= null;
			if(!db.GameInfo.GetSeaRegionMap(out m_region, out m_w, out m_h, out names))	m_region	= null;
			if(m_region != null){		// 희망봉 둘레의 표시(s_zone)는 한 번만 만들므로 끄고 켠 것과 상관없이 정해 둔다
				for(int i=1; i<names.Length; i++){
					if(names[i] == null)	continue;
					m_is_cape[i]		= Array.IndexOf(CAPE, names[i]) >= 0;
					m_is_atlantic[i]	= Array.IndexOf(ATLANTIC, names[i]) >= 0;
					m_is_africa[i]		= Array.IndexOf(AFRICA, names[i]) >= 0;
					m_is_lawless[i]		= is_avoid && db.SeaArea.IsLawless(names[i], server);
					if(m_is_lawless[i])	key.Append("," + i.ToString());
				}
			}
			if((m_region != null) && IsWind){
				bool	is_summer	= db.GvoSeason.now_season == gvo_season.season.summer;
				key.Append(is_summer? "S": "W");
				make_wind(db, names, is_summer);
			}
			Key	= key.ToString();
		}
		// 최적 항로를 찾을 때의 기준: 회피도 바람도 없는 최소 변침
		public route_option Plain()
		{
			return new route_option();
		}
		private route_option()
		{
			mode	= TURN;
			Key		= "";
		}
		public bool HasLawless{		get{	return Array.IndexOf(m_is_lawless, true) >= 0;	}}
		// 최적 항로(칸의 꺾은선)를 받아 무법 해역에서 그 둘레를 표시한다. 무법 해역을 지나지 않으면 표시하지 않는다
		public void SetLane(List<System.Drawing.Point> path, int W)
		{
			m_lane	= null;
			if((m_region == null) || (path == null))	return;
			bool[]	on	= new bool[m_w * m_h];
			bool	any	= false;
			for(int i=1; i<path.Count; i++){
				int	dx	= path[i].X - path[i - 1].X, dy	= path[i].Y - path[i - 1].Y, n	= Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
				for(int k=0; k<=n; k++){
					int	c	= index(path[i - 1].X + dx * k / n, path[i - 1].Y + dy * k / n, W);
					if(m_is_lawless[m_region[c]]){	on[c]	= true;	any	= true;	}
				}
			}
			if(!any)	return;
			byte[]	lane	= new byte[m_w * m_h];
			spread(lane, LANE_NEAR, 0, 1, 0, delegate(int x, int y){	return on[y * m_w + x];	});
			m_lane	= lane;
		}
		// 바람을 보는 기준을 최소 변침으로 바꾼 것(견주어 볼 길을 찾을 때)
		public route_option(route_option o)
		{
			mode			= TURN;
			is_avoid		= o.is_avoid;
			Key				= o.Key;
			m_region		= o.m_region;
			m_w				= o.m_w;
			m_h				= o.m_h;
			m_is_atlantic	= o.m_is_atlantic;
			m_is_africa		= o.m_is_africa;
			m_is_cape		= o.m_is_cape;
			m_is_lawless	= o.m_is_lawless;
			m_lane			= o.m_lane;
		}

		static private double sail_speed(double fore, double square, double rel)
		{
			double	t	= rel / (Math.PI / 2);
			double	kv	= (t <= 1)? 2.0 / 3 + t / 3: 1 - (t - 1) / 3;
			double	kh	= (t <= 1)? 4.0 / 3 - t / 3: kv;
			return Math.Min(1300, fore * kv + square * kh);
		}
		// 풍향과 해역의 속도 보너스로 어림한 속도 [해역, 64 방위]
		static private float[,] make_speed(GvoDatabase db, string[] names, bool is_summer, double fore, double square)
		{
			float[,]	speed	= new float[256, 64];
			for(int r=0; r<256; r++){
				GvoWorldInfo.Info		info	= ((r < names.Length) && (names[r] != null))? db.World.FindInfo(names[r]): null;
				GvoWorldInfo.SeaInfo	sea		= (info != null)? info.SeaInfo: null;
				double	a	= (sea == null)? 0: is_summer? sea.SummerAngle: sea.WinterAngle;		// 바람이 불어 가는 쪽(북 0, 시계 방향)
				double	ux	= Math.Sin(a), uy	= -Math.Cos(a);
				for(int k=0; k<64; k++){
					double	h	= k * Math.PI / 32;
					double	c	= Math.Max(-1, Math.Min(1, Math.Cos(h) * ux + Math.Sin(h) * uy));
					// 풍향을 모르는 바다는 옆바람으로 친다
					speed[r, k]	= (float)(sail_speed(fore, square, (sea == null)? Math.PI / 2: Math.Acos(c)) * (1 + ((sea == null)? 0: sea.SpeedUpRate) / 100.0) / 1300);
				}
			}
			return speed;
		}
		private void make_wind(GvoDatabase db, string[] names, bool is_summer)
		{
			// 세로돛은 롱 스쿠너, 가로돛은 클리퍼
			float[,]	speed	= (mode == FORE)? make_speed(db, names, is_summer, 1014, 803): make_speed(db, names, is_summer, 687, 777);
			m_wind	= new float[256, 64];
			for(int r=0; r<256; r++){
				for(int k=0; k<64; k++){
					m_wind[r, k]	= 1 / speed[r, k];
					m_min	= Math.Min(m_min, m_wind[r, k]);
				}
			}
		}

		/*-------------------------------------------------------------------------
		 해역 경계와 희망봉 둘레의 표시. 계산을 시작하기 전에 부른다
		 land	땅까지의 칸 수(0 이 땅), 가로 W 세로 H
		---------------------------------------------------------------------------*/
		public void Prepare(byte[] land, int W, int H)
		{
			if((m_region == null) || (s_zone != null))	return;
			byte[]	zone	= new byte[m_w * m_h];
			// 이웃한 칸의 해역이 다르면 경계다
			spread(zone, EDGE_TURN, 0, ZONE_EDGE, 0, delegate(int x, int y){	return is_edge(x, y, false);	});
			spread(zone, EDGE_NEAR, 0, ZONE_OPEN, 0, delegate(int x, int y){	return is_edge(x, y, true);	});
			// 여기까지 ZONE_OPEN 은 "경계에서 가깝다"의 뜻이다. 뒤집어 "먼바다"로 쓴다
			for(int i=0; i<zone.Length; i++)	zone[i]	^= ZONE_OPEN;
			int		step	= Math.Max(1, W / m_w);
			spread(zone, CAPE_WIDE, 0, ZONE_CAPE, 0, delegate(int x, int y){
				return m_is_cape[m_region[y * m_w + x]] && (land[Math.Min(H - 1, y * step) * W + x * step] == 0);
			});
			s_zone	= zone;
		}
		// 오른쪽이나 아래 칸과 해역이 다른가. is_lane 이면 아프리카 쪽 바다끼리의 경계는 빼고 본다
		private bool is_edge(int x, int y, bool is_lane)
		{
			byte	r	= m_region[y * m_w + x], a	= m_region[y * m_w + (x + 1) % m_w], b	= (y + 1 < m_h)? m_region[(y + 1) * m_w + x]: r;
			if(!is_lane)	return (r != a) || (r != b);
			return ((r != a) && !(m_is_africa[r] && m_is_africa[a])) || ((r != b) && !(m_is_africa[r] && m_is_africa[b]));
		}
		private delegate bool is_source(int x, int y);
		// 시작 칸에서 near 칸 안에 bit 를, inner 칸 안에 inner_bit 를 켠다
		private void spread(byte[] zone, int near, int inner, byte bit, byte inner_bit, is_source source)
		{
			byte[]		dist	= new byte[m_w * m_h];
			Queue<int>	q		= new Queue<int>();
			for(int y=0; y<m_h; y++){
				for(int x=0; x<m_w; x++){
					if(source(x, y))	q.Enqueue(y * m_w + x);
					else				dist[y * m_w + x]	= 255;
				}
			}
			while(q.Count > 0){
				int	u	= q.Dequeue(), d	= dist[u];
				zone[u]	|= bit;
				if((inner > 0) && (d <= inner))	zone[u]	|= inner_bit;
				if(d >= near)	continue;
				int	ux	= u % m_w, uy	= u / m_w;
				for(int j=-1; j<=1; j++){
					if((uy + j < 0) || (uy + j >= m_h))	continue;
					for(int k=-1; k<=1; k++){
						int	v	= (uy + j) * m_w + (ux + k + m_w) % m_w;
						if(dist[v] == 255){	dist[v]	= (byte)(d + 1);	q.Enqueue(v);	}
					}
				}
			}
		}

		// 방위(64 로 나눈 것. 동 0, 남 16)
		static public int Heading(double dx, double dy){	return (int)Math.Round(Math.Atan2(dy, dx) * 32 / Math.PI) & 63;	}
		// 칸(가로 W 칸인 땅 자료의 칸)을 그 방위로 지나는 값
		public float Factor(int x, int y, int W, int heading)
		{
			if((m_region == null) || (!is_avoid && (m_wind == null)))	return 1f;
			int		i	= index(x, y, W);
			byte	r	= m_region[i];
			float	f	= (m_wind != null)? m_wind[r, heading]: 1f;
			if(is_avoid){
				if((m_lane != null) && (m_lane[i] != 0) && m_is_lawless[r])	f	*= LANE_COST;
				if(s_zone != null){
					if((s_zone[i] & ZONE_CAPE) != 0)						f	*= CAPE_COST;
					else if((s_zone[i] & ZONE_OPEN) != 0)					f	*= m_is_africa[r]? AFRICA_COST: m_is_atlantic[r]? OPEN_COST: 1f;
				}
			}
			return f;
		}
		// 해역이 바뀌는 자리인가. 여기서 변침하면 잃는 시간이 적다(사용자 설명 2026-12-27)
		public bool IsEdge(int x, int y, int W)
		{
			return (m_region != null) && (s_zone != null) && ((s_zone[index(x, y, W)] & ZONE_EDGE) != 0);
		}
		private int index(int x, int y, int W)
		{
			x	= ((x % W) + W) % W;
			return Math.Min(m_h - 1, y * m_w / W) * m_w + x * m_w / W;
		}
	}
}
