/*-------------------------------------------------------------------------

 속도계산
 진행방향각도계산
 진행 방향은 측량 위치에서 얻는다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using Utility;


/*-------------------------------------------------------------------------
 
---------------------------------------------------------------------------*/
namespace gvtrademap_cs
{
	/*-------------------------------------------------------------------------
	 곧게 가는 배와 꺾는 배, 두 모델을 확률로 섞어 방향을 구하는 칼만 필터(IMM)
	 상태는 자리(x, y), 속력, 방향, 회전율. 좌표가 정수라 생기는 반올림 오차(분산 1/12)를 셈에 넣는다
	 값은 모의 항해와 실제 항해 기록으로 골랐다(docs/route-planner.md)
	---------------------------------------------------------------------------*/
	class course_filter
	{
		private const int		N			= 5;
		private const double	NOISE		= 1 / 12.0;
		private const double	TURN_NOISE	= 0.02, SPEED_NOISE = 0.05;		// 회전율과 속력이 1초에 바뀌는 정도(분산)
		// 회전율은 이 시간(초)에 1/e 로 준다. 계속 돈다고 내다보면 116도에서 152도로 꺾는 동안 170도까지 지나쳤다가 돌아왔다
		// (사용자 지적 2027-01-02: 변침하는 동안 각도가 일그러진다. 실제 변침 67번에서 지나침 14도 → 7도, 헛흔들림 41도 → 11도)
		private const double	TURN_KEEP	= 0.25;
		private const double	TO_TURN		= 0.01, TO_STRAIGHT = 0.1;		// 0.25초 사이에 꺾기 시작하는 / 곧게 돌아오는 확률
		private const float		LEN_START	= 4;		// 이만큼 움직여야 시작한다
		private double[][]		m_x;
		private double[][,]		m_p;
		private double[]		m_rate;
		private Point			m_origin;				// 상태의 자리는 여기에서 잰다(지도의 좌우 이음매를 넘어도 이어지게)
		private int				m_origin_tick, m_tick;
		private bool			m_has_origin;
		private float			m_speed	= -1;
		private const double	SPEED_TIME	= 0.75;		// 속력은 이 시간(초)만큼 눅인다(그대로 쓰면 읽을 때마다 4% 쯤 떨린다)
		/// <summary>1초에 가는 거리(측량 좌표). 아직 모르면 -1</summary>
		public float Speed{		get{	return m_speed;	}}
		public void Reset()
		{
			m_speed			= -1;
			m_x				= null;
			m_has_origin	= false;
		}
		/// <summary>방향(북 0, 시계 방향). 아직 모르면 -1</summary>
		public float Add(Point pos, int tick)
		{
			if(!m_has_origin){
				m_origin		= pos;
				m_origin_tick	= tick;
				m_has_origin	= true;
				return -1;
			}
			Vector2	v	= transform.SubVector_LoopX(pos, m_origin, def.GAME_WIDTH);
			if(m_x == null){
				double	past	= unchecked(tick - m_origin_tick) / 1000.0;
				if((v.Length() < LEN_START) || (past <= 0))	return -1;
				double[]	x	= new double[]{ v.X, v.Y, v.Length() / past, Math.Atan2(v.X, -v.Y), 0 };
				double[,]	p	= new double[N, N];
				p[0, 0]	= p[1, 1] = p[3, 3] = 0.3;
				p[2, 2]	= 2;
				p[4, 4]	= 0.01;
				m_x		= new double[][]{ x, (double[])x.Clone() };
				m_p		= new double[][,]{ p, (double[,])p.Clone() };
				m_rate	= new double[]{ 0.7, 0.3 };
				m_tick	= tick;
				return get_degree();
			}
			double	dt	= unchecked(tick - m_tick) / 1000.0;
			if(dt <= 0)	return get_degree();
			m_tick	= tick;
			// 두 모델의 상태를 옮겨 갈 확률만큼 섞는다
			// 자주 읽을수록 한 번의 좌표가 새로 알려 주는 것은 적다(정수로 끊긴 같은 값이 되풀이된다)
			double		span	= Math.Min(4, dt / 0.25), noise = NOISE / Math.Min(1, span);
			double		to_turn	= TO_TURN * span, to_straight = TO_STRAIGHT * span;
			double[,]	move	= { { 1 - to_turn, to_turn }, { to_straight, 1 - to_straight } };
			double[][]	nx		= new double[2][];
			double[][,]	np		= new double[2][,];
			double[]	rate	= new double[2];
			for(int j=0; j<2; j++){
				rate[j]	= m_rate[0] * move[0, j] + m_rate[1] * move[1, j];
				double[]	u	= new double[]{ m_rate[0] * move[0, j] / rate[j], m_rate[1] * move[1, j] / rate[j] };
				nx[j]	= new double[N];
				np[j]	= new double[N, N];
				for(int i=0; i<N; i++)	nx[j][i]	= u[0] * m_x[0][i] + u[1] * m_x[1][i];
				for(int k=0; k<2; k++)	for(int r=0; r<N; r++)	for(int c=0; c<N; c++)
					np[j][r, c]	+= u[k] * (m_p[k][r, c] + (m_x[k][r] - nx[j][r]) * (m_x[k][c] - nx[j][c]));
			}
			rate[0]	*= step(ref nx[0], ref np[0], dt, v.X, v.Y, noise, 1e-7, 0);
			rate[1]	*= step(ref nx[1], ref np[1], dt, v.X, v.Y, noise, TURN_NOISE, 1);
			double	sum	= rate[0] + rate[1];
			m_x		= nx;
			m_p		= np;
			m_rate	= new double[]{ rate[0] / sum, rate[1] / sum };
			float	degree	= get_degree();
			if(float.IsNaN(degree) || (m_rate[0] * m_x[0][2] + m_rate[1] * m_x[1][2] < 0.1)){	// 배가 섰다. 방향을 알 수 없으니 다시 시작한다
				Reset();
				return -1;
			}
			float	speed	= (float)(m_rate[0] * m_x[0][2] + m_rate[1] * m_x[1][2]);
			m_speed	= (m_speed < 0)? speed: m_speed + (speed - m_speed) * (float)(1 - Math.Exp(-dt / SPEED_TIME));
			return degree;
		}
		private float get_degree()
		{
			double	a	= (m_rate[0] * m_x[0][3] + m_rate[1] * m_x[1][3]) * 180 / Math.PI % 360;
			return (float)((a < 0)? a + 360: a);
		}
		// 한 모델을 dt 초 나아가게 하고 읽은 자리로 고친다. 그 자리가 나올 만한 정도(가능도)를 돌려준다. keep 0 은 꺾지 않는 모델
		static private double step(ref double[] x, ref double[,] p, double dt, double zx, double zy, double noise, double turn_noise, double keep)
		{
			double		w = x[4] * keep, h = x[3] + w * dt / 2, s = Math.Sin(h), c = Math.Cos(h), v = x[2];
			double[]	n	= new double[]{ x[0] + v * s * dt, x[1] - v * c * dt, v, x[3] + w * dt, w * Math.Exp(-dt / TURN_KEEP) };
			double[,]	f	= new double[N, N], t = new double[N, N], q = new double[N, N], o = new double[N, N];
			for(int i=0; i<N; i++)	f[i, i]	= 1;
			f[0, 2]	= s * dt;	f[0, 3]	= v * c * dt;	f[0, 4]	= v * c * dt * dt / 2 * keep;
			f[1, 2]	= -c * dt;	f[1, 3]	= v * s * dt;	f[1, 4]	= v * s * dt * dt / 2 * keep;
			f[3, 4]	= dt * keep;
			f[4, 4]	= keep * Math.Exp(-dt / TURN_KEEP);
			for(int i=0; i<N; i++)	for(int j=0; j<N; j++)	for(int k=0; k<N; k++)	t[i, j]	+= f[i, k] * p[k, j];
			for(int i=0; i<N; i++)	for(int j=0; j<N; j++)	for(int k=0; k<N; k++)	q[i, j]	+= t[i, k] * f[j, k];
			q[0, 0]	+= 0.0004;
			q[1, 1]	+= 0.0004;
			q[2, 2]	+= SPEED_NOISE * dt;
			q[3, 3]	+= 1e-7;
			q[4, 4]	+= turn_noise * dt;
			double	a = q[0, 0] + noise, b = q[0, 1], d = q[1, 1] + noise, det = a * d - b * b, ex = zx - n[0], ey = zy - n[1];
			for(int i=0; i<N; i++){
				double	kx = (q[i, 0] * d - q[i, 1] * b) / det, ky = (q[i, 1] * a - q[i, 0] * b) / det;
				n[i]	+= kx * ex + ky * ey;
				for(int j=0; j<N; j++)	o[i, j]	= q[i, j] - kx * q[0, j] - ky * q[1, j];
			}
			x	= n;
			p	= o;
			return Math.Exp(-0.5 * (d * ex * ex - 2 * b * ex * ey + a * ey * ey) / det) / Math.Sqrt(det) + 1e-30;
		}
	}
	/*-------------------------------------------------------------------------
	 배가 실제로 나아가는 방향(사용자 요청 2026-12-31). 게임의 나침반은 화면이 보는 방향이라 시점을 돌리면 달라진다.
	 측량 좌표의 자취에서 구한다. 곧게 가는 동안에는 길게 재서 정확하게, 꺾으면 짧게 재서 빨리 따라간다(20kt 에서 2~3초)
	---------------------------------------------------------------------------*/
	public class course_tracker
	{
		private struct point{	public int tick;	public Point pos;	}
		private const float		LEN_MIN		= 8, LEN_MAX = 60;	// 재는 거리(측량 좌표)
		private const float		GAP_MAX		= 1.3f;				// 자취가 선에서 이보다 벗어나면 꺾은 것이다(좌표는 정수라 1 은 흔들린다)
		private const int		KEEP		= 60 * 1000;
		private List<point>		m_list		= new List<point>();
		private float			m_angle		= -1;
		private float			m_line		= -1;					// 자취에 맞춘 선의 방향(곧게 갈 때 가장 안정되지만 꺾으면 늦다)
		private course_filter	m_filter	= new course_filter();	// 꺾을 때 쓴다
		private const float		TURN_ON		= 2.5f, TURN_OFF = 1.5f;	// 둘이 이만큼 어긋나면 / 다시 맞으면
		private const int		GAP_TIME	= 4000;					// 이만큼 못 읽었거나 서 있었으면 다시 시작한다
		private bool			m_is_turn;
		private int				m_turn_count, m_tick, m_move_tick;
		/// <summary>나아가는 방향(북 0, 시계 방향). 아직 모르면 -1. 배가 서면 마지막 값</summary>
		public float Angle{		get{	return m_angle;	}}
		/// <summary>지금 속력(1초에 가는 측량 좌표). 서 있으면 0, 아직 모르면 -1.
		/// speed_calculator 의 20초 평균보다 빨리 따라온다. 남은 시간을 셈할 때 쓴다</summary>
		public float Speed{		get{	return m_is_stop? 0: m_filter.Speed;	}}
		/// <summary>방향이 얼마나 믿을 만한가(0~1). 곧게 온 거리가 길수록 크다. 꺾는 동안은 작다</summary>
		public float Precision{	get{	return ((m_angle < 0) || (m_line < 0))? 0: m_is_turn? 0.2f: Math.Max(0.2f, Math.Min(1, m_line_length / LEN_MAX));	}}
		private float			m_line_length;
		private bool			m_is_stop;
		public void Reset()
		{
			m_list.Clear();
			m_angle	= m_line = -1;
			m_filter.Reset();
			m_is_stop		= false;
			m_is_turn		= false;
			m_turn_count	= 0;
		}
		private const float		SNAP_ON		= 5, SNAP_OFF = 8;
		private bool			m_is_snap;
		/// <summary>compass 는 나침반이 가리키는 방향(모르면 -1)</summary>
		public void Add(Point pos, int tick, float compass = -1)
		{
			bool	is_jump	= (m_list.Count == 0) || (unchecked(tick - m_tick) > GAP_TIME);
			int		dt		= is_jump? 0: Math.Max(0, unchecked(tick - m_tick));
			add_angle(pos, tick, compass);
			update_pos(pos, dt, is_jump);
			update_show_speed(dt, is_jump);
		}
		/*-------------------------------------------------------------------------
		 지도에 그릴 자리(사용자 지적 2026-12-31: 지도의 배가 흔들린다). 읽은 좌표는 정수라 비스듬히 가면 계단처럼 튄다.
		 방향과 속력으로 민 자리를 읽은 자리 쪽으로 조금씩 당긴다. 정수로 자른 어긋남(±0.5)은 천천히, 그보다 크면 빨리 따라간다.
		 거리·도착 판정과 기록에는 읽은 좌표를 그대로 쓴다
		---------------------------------------------------------------------------*/
		private Vector2			m_pos_off;				// 읽은 자리에서 그릴 자리까지
		private Point			m_pos_raw;
		private const float		POS_NEAR	= 0.8f, POS_FAR = 2.5f;		// 측량 좌표
		/// <summary>읽은 좌표에서 그릴 자리까지의 차이(측량 좌표)</summary>
		public Vector2 PosOffset{	get{	return m_pos_off;	}}
		private void update_pos(Point pos, int dt, bool is_jump)
		{
			Vector2	moved	= transform.SubVector_LoopX(pos, m_pos_raw, def.GAME_WIDTH);
			float	speed	= Speed;
			m_pos_raw	= pos;
			if(is_jump || m_is_stop || (m_angle < 0) || (speed <= 0)){
				m_pos_off	= new Vector2(0, 0);
				return;
			}
			double	a	= m_angle * Math.PI / 180;
			float	x	= m_pos_off.X - moved.X + (float)Math.Sin(a) * speed * dt / 1000, y	= m_pos_off.Y - moved.Y - (float)Math.Cos(a) * speed * dt / 1000;
			float	len	= (float)Math.Sqrt(x * x + y * y);
			if(len > POS_FAR){			// 크게 어긋났다(잘못 읽었거나 급하게 꺾었다)
				m_pos_off	= new Vector2(0, 0);
				return;
			}
			float	keep	= 1 - Math.Min(0.6f, ((len <= POS_NEAR)? 0.3f: 1.2f) * dt / 1000);
			m_pos_off	= new Vector2(x * keep, y * keep);
		}
		// 지도의 진행선 눈금에 쓰는 속력. 속력은 읽을 때마다 2%쯤 바뀌는데 눈금은 그 차이가 칸 수만큼 곱해져 선의 끝이 크게 튄다.
		// 5% 넘게 벗어났을 때만 천천히 따라간다(크게 바뀌면 바로)
		private float			m_show_speed = -1;
		private bool			m_is_show_move;
		public float ShowSpeed{	get{	return (m_show_speed >= 0)? m_show_speed: Speed;	}}
		private void update_show_speed(int dt, bool is_jump)
		{
			float	v	= Speed;
			if(is_jump || (v <= 0) || (m_show_speed <= 0) || (Math.Abs(v - m_show_speed) > m_show_speed * 0.25f)){
				m_show_speed	= v;
				m_is_show_move	= false;
				return;
			}
			float	gap	= Math.Abs(v - m_show_speed) / m_show_speed;
			if(gap > 0.05f)	m_is_show_move	= true;
			if(!m_is_show_move)	return;
			m_show_speed	+= (v - m_show_speed) * Math.Min(1, dt / 6000f);
			if(gap < 0.01f)	m_is_show_move	= false;
		}
		private void add_angle(Point pos, int tick, float compass)
		{
			bool	is_moved	= (m_list.Count == 0) || (m_list[m_list.Count - 1].pos != pos);
			bool	is_gap		= (m_list.Count > 0) && (unchecked(tick - m_tick) > GAP_TIME);
			if(is_moved || (m_list.Count == 0))	m_move_tick	= tick;
			m_is_stop	= unchecked(tick - m_move_tick) > GAP_TIME;
			m_tick	= tick;
			if(is_gap && is_moved){
				// 못 읽은 동안 어떻게 왔는지 모른다. 앞의 자취와 이으면 엉뚱한 방향이 나온다. 새 방향을 알 때까지 마지막 값을 둔다
				m_list.Clear();
				m_line	= -1;
			}
			add_line(pos, tick);
			// 서 있는 동안에는 방향을 알 수 없다. 마지막 값을 둔다
			if(is_gap || (unchecked(tick - m_move_tick) > GAP_TIME)){
				m_filter.Reset();
				m_is_turn		= false;
				m_turn_count	= 0;
				if(!is_moved)	return;
			}
			float	now	= m_filter.Add(pos, tick);
			if((m_line >= 0) && (now >= 0)){
				// 곧게 갈 때는 선, 꺾는 것이 뚜렷하면(두 번 이어) 필터
				float	gap	= Math.Abs(sub(now, m_line));
				if(!m_is_turn){
					m_turn_count	= (gap > TURN_ON)? m_turn_count + 1: 0;
					m_is_turn		= m_turn_count >= 2;
				}else if(gap < TURN_OFF){
					m_is_turn		= false;
					m_turn_count	= 0;
				}
			}
			if(((m_line >= 0) && !m_is_turn) || (now < 0))	now	= m_line;
			// 배가 자리잡으면 나아가는 방향은 나침반과 1도 안에서 같다(실제 기록 2026-12-31). 자취는 좌표가 정수라 1~3도씩 떨리므로
			// 둘이 가까우면 나침반을 쓴다. 시점을 돌려 둔 동안에는 둘이 벌어지므로 자취를 쓴다
			m_is_snap	= (now >= 0) && (compass >= 0) && (Math.Abs(sub(now, compass)) <= (m_is_snap? SNAP_OFF: SNAP_ON));
			if(m_is_snap){
				m_angle	= compass;
				return;
			}
			if((now >= 0) && ((m_angle < 0) || (Math.Abs(sub(now, m_angle)) >= 1)))	m_angle	= now;		// 1도가 안 되는 변화는 버린다
		}
		static private float sub(float a, float b)
		{
			return ((a - b) % 360 + 540) % 360 - 180;
		}
		private void add_line(Point pos, int tick)
		{
			Point	p	= pos;
			if(m_list.Count > 0){
				point	last	= m_list[m_list.Count - 1];
				Vector2	v		= transform.SubVector_LoopX(p, last.pos, def.GAME_WIDTH);
				if(v.Length() > 100)	Reset();		// 다른 곳으로 옮겨졌다(잘못 읽은 값)
				else if(v.Length() < 0.5f)	return;
			}
			m_list.Add(new point(){ tick = tick, pos = p });
			while(unchecked(tick - m_list[0].tick) > KEEP)	m_list.RemoveAt(0);

			// 곧게 온 자취가 어디서 시작하는지 찾는다
			int		from	= -1;
			for(int i=m_list.Count-2; i>=0; i--){
				Vector2	v	= transform.SubVector_LoopX(p, m_list[i].pos, def.GAME_WIDTH);
				float	len	= v.Length();
				if(len < LEN_MIN)	continue;
				if(from >= 0){
					bool	is_straight	= true;
					for(int k=i+1; (k<m_list.Count-1) && is_straight; k++){
						Vector2	u	= transform.SubVector_LoopX(p, m_list[k].pos, def.GAME_WIDTH);
						if(Math.Abs(u.X * v.Y - u.Y * v.X) / len > GAP_MAX)	is_straight	= false;
					}
					if(!is_straight)	break;
				}
				from	= i;
				if(len > LEN_MAX)	break;
			}
			if(from < 0)	return;
			m_line_length	= transform.SubVector_LoopX(p, m_list[from].pos, def.GAME_WIDTH).Length();
			// 양 끝만 이으면 좌표가 정수라 몇 도씩 떨린다. 모든 점에 맞춘 선의 방향을 쓴다
			// (사용자 지적 2026-12-31: 목적지 표시가 흔들린다. 실제 기록에서 떨림이 1/3 이 되고 늦어지지 않는다)
			float	mid	= (m_list.Count - 1 - from) / 2f, sx = 0, sy = 0;
			for(int i=from; i<m_list.Count; i++){
				Vector2	v	= transform.SubVector_LoopX(m_list[i].pos, p, def.GAME_WIDTH);
				sx	+= (i - from - mid) * v.X;
				sy	+= (i - from - mid) * v.Y;
			}
			double	a	= Math.Atan2(sx, -sy) * 180 / Math.PI;
			m_line	= (float)((a < 0)? a + 360: a);
		}
	}
	/*-------------------------------------------------------------------------
	 
	---------------------------------------------------------------------------*/
	public class speed_calculator
	{
		// knot -> km 변환 레이트
		private const float						KM_KNOT_RATE	= 1.852f;
		// map -> knot 변환 레이트
		// 속도계산
		// from
		// 0.99 판의 속도 계산과 맞는지는 확인하지 않았습니다만, 직접 확인한 데까지는…
		// 1. 적도상의 한 바퀴 = 40075.1km
		// 2. 측량 수치로는 한 바퀴 = 16384point (라고 가정)
		// 3. 현실의 1s = 게임의 0.4h
		// 4. 현실 1s 동안 게임 안에서 1kt 로 나아가면 (1.852km/h*0.4h=0.7408km)
		// 5. 0.7408km 는 측량으로 0.3029point
		// 1kt=0.3029point/real_second
		// 예를 들어 현실 1s 동안 6point 움직였다면 (6/0.3029)*(0.3029point/1real_second)=약 20kt
		private const float						MAP_KNOT_RATE	= 0.3029f;
	
		/*-------------------------------------------------------------------------
		 계산용
		---------------------------------------------------------------------------*/
		class data
		{
			private float						m_length;		// 이동 거리
			private Point						m_pos;			// 위치
			private float						m_interval;		// 샘플링 간격

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public float length				{	get{	return m_length;		}}
			public Point position			{	get{	return m_pos;			}}
			public float interval			{	get{	return m_interval;		}}

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public data(float length, float interval)
			{
				m_length		= length;
				m_pos			= new Point(0, 0);
				m_interval		= interval;
			}

			/*-------------------------------------------------------------------------
			 
			---------------------------------------------------------------------------*/
			public data(Point pos, float interval)
			{
				m_length		= 0;
				m_pos			= pos;
				m_interval		= interval;
			}
		}
		
		// 보관할 최대 간격
		// 적어도 계산용 간격보다는 커야 한다
		private const int						LIST_INTERVAL_MAX			= 120*1000;
//		// 속도계산용최저간격
//		private const int						CALC_INTERVAL_MIN			= 6*1000;
		// 속도계산용최대간격
		private const int						CALC_INTERVAL_MAX			= 20*1000;
//		// 최저 간격과 최대 간격에서의 속도 차가 이 값 미만이면 최대 간격의 속도를 채용한다
//		private const float						CALC_INTERVAL_GAP_RATE_MAX	= 0.05f;

		// 각도 계산 시의 최저 계산 간격
		// 간격이 너무 좁으면 오차가 너무 커서 쓸 수 없다
		private const int						CALC_ANGLE_MIN_INTERVAL		= 20*1000;
		private const int						CALC_ANGLE_STEP_INTERVAL	= 5*1000;
		// 각도 계산 시의 최고 계산 간격
		// 간격이 넓을수록 오차가 줄어들지만, 실시간성이 떨어진다
		private const int						CALC_ANGLE_MAX_INTERVAL		= 60*1000;
		// 각도 계산 시의 정확도를 구하기 위한 것
		private const int						CALC_ANGLE_MAX_PRECISION_COUNTS	= 
			((CALC_ANGLE_MAX_INTERVAL-CALC_ANGLE_MIN_INTERVAL)/CALC_ANGLE_STEP_INTERVAL) +1;

		// 최대 각도차(degree)
		// 각도차이므로 +- 로 지정한 값의 두 배 범위가 유효
		private const float						ANGLE_GAP_MAX				= 2;

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		private List<data>						m_length_list;		// 속도계산용위치목록
		private List<data>						m_angle_list;		// 각도계산용목록
		private int								m_map_size_x;		// X 방향의 루프 크기(측량 좌표계)

		private float							m_interval;			// 추가 인터벌
		private Point							m_old_pos;			// 지난번 위치
	
		private float							m_speed;			// 속도(측량좌표계)
		private float							m_angle;			// 각도

		private float							m_angle_gap_cos;	// 각도차용 cos(θ)
		private float							m_angle_precision;	// 각도의 정확도
																	// 0～1

		private bool							m_req_reset_angle;	// 각도 계산 리셋

//		private bool							m_is_speed2;

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		// 측량 좌표계에서의 속도
		public float speed_map			{		get{	return m_speed;					}}
		// 노트
		public float speed_knot			{		get{	return MapToKnotSpeed(m_speed);	}}
		// Km/h
		public float speed_km			{		get{	return MapToKmSpeed(m_speed);	}}
		// 각도(degree)
		public float angle				{		get{	return m_angle;					}}
		// 각도의 정확도(0~1)
		public float angle_precision	{		get{	return m_angle_precision;		}}

//		public bool is_speed2			{		get{	return m_is_speed2;				}}

	
		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public speed_calculator(int map_size_x)
		{
			m_map_size_x		= map_size_x;
			Reset();
		}
		// 처음 상태로 돌린다(다른 배를 재기 시작한다)
		public void Reset()
		{
			m_length_list		= new List<data>();
			m_angle_list		= new List<data>();

			m_interval			= 0;
			m_old_pos			= new Point(0, 0);

			m_angle				= -1;

			m_angle_gap_cos		= (float)Math.Cos(Useful.ToRadian(ANGLE_GAP_MAX));
			m_angle_precision	= 0;

			m_req_reset_angle	= false;

			m_speed				= 0;
		}
	
		/*-------------------------------------------------------------------------
		 위치를 추가
		 interval 은 밀리초 지정
		 1000 = 1초
		---------------------------------------------------------------------------*/
		public void Add(Point pos, int interval)
		{
			// 각도계산리셋
			if(m_req_reset_angle){
				m_angle_list.Clear();
				m_angle				= -1;
				m_angle_precision	= 0;
				m_req_reset_angle	= false;
			}
	
			// 간격
			m_interval		+= interval;

			// 2 초 미만의 갱신 시에는 목록을 갱신하지 않는다
			if(m_interval < 2000){
				return;
			}
			
			// 속도
			SeaRoutes.SeaRoutePoint	p1	= new SeaRoutes.SeaRoutePoint(transform.ToVector2(m_old_pos));
			SeaRoutes.SeaRoutePoint	p2	= new SeaRoutes.SeaRoutePoint(transform.ToVector2(pos));
			float				l	= p1.Length(p2, m_map_size_x);		// 거리
			if(l < 100){
				// 너무 큰 거리는 무시한다
				m_length_list.Add(new data(l, m_interval));
			}

			// 각도	
			m_angle_list.Add(new data(pos, m_interval));

			// 목록 크기를 조정한다
			ajust_list_size(m_length_list);
			ajust_list_size(m_angle_list);
	
			// 
			m_interval	= 0;	// 갱신 간격 초기화
			m_old_pos	= pos;	// 위치업데이트

			// 속도를 계산한다
			clac_speed();
			// 각도를 계산한다
			calc_angle();
		}

		/*-------------------------------------------------------------------------
		 데이터 크기를 조정한다
		---------------------------------------------------------------------------*/
		private void ajust_list_size(List<data> list)
		{
			while(true){
				float	tmp		= 0;
				foreach(data s in list){
					tmp	+= s.interval;
				}
				if(tmp > LIST_INTERVAL_MAX)		list.RemoveAt(0);
				else							break;
			}
		}

		/*-------------------------------------------------------------------------
		 간격만 추가
		 측량 캡처에 실패했을 때용
		---------------------------------------------------------------------------*/
		public void AddIntervalOnly(int interval)
		{
			m_interval	+= interval;
		}

		/*-------------------------------------------------------------------------
		 속도를 계산한다
		---------------------------------------------------------------------------*/
		private void clac_speed()
		{
			m_speed			= calc_speed_sub(CALC_INTERVAL_MAX);

/*
			float	speed1	= calc_speed_sub(CALC_INTERVAL_MIN);
			float	speed2	= calc_speed_sub(CALC_INTERVAL_MAX);

			// 속도 차이에 따라 어느 쪽을 쓸지 정한다
			float	tmp		= Math.Abs(speed1 - speed2);
			float	tmp2	= speed1 * CALC_INTERVAL_GAP_RATE_MAX;
			// 속도 차가 CALC_INTERVAL_GAP_RATE_MAX 미만이면 간격이 더 긴 쪽을 사용한다
			if(tmp < tmp2){
				// 더 안정적인 속도
				m_speed		= speed2;
				m_is_speed2	= true;
			}else{
				// 방향 전환 등에서 실시간성이 높기를 바라는 속도
				m_speed		= speed1;
				m_is_speed2	= false;
			}
*/
/*	
			float	l			= 0;
			float	interval	= 0;

			// 거리와 계측 간격의 합계를 낸다
			// CALC_INTERVAL_MAX 분을 최대로 삼는다
			for(int i=m_length_list.Count-1; i>=0; i--){
				l			+= m_length_list[i].length;
				interval	+= m_length_list[i].interval;
				if(interval >= CALC_INTERVAL_MAX){
					// 안정적인 속도를 얻을 수 있는 시간이 확보되었다
					break;
				}
			}

			// 안정적인 속도를 얻을 수 있는 샘플 수가 아니더라도
			// 속도는 구해 둔다

			// 1 초에 나아간 거리
			// 측량좌표계
			m_speed		= l / (interval / 1000);
*/
		}

		/*-------------------------------------------------------------------------
		 이동 거리를 얻는다
		 지정된 간격만큼의 속도를 얻는다
		---------------------------------------------------------------------------*/
		private float calc_speed_sub(int calc_interval)
		{
			float	length		= 0;
			float	interval	= 0;

			// 거리와 계측 간격의 합계를 낸다
			// calc_interval 분을 최대로 삼는다
			for(int i=m_length_list.Count-1; i>=0; i--){
				length		+= m_length_list[i].length;
				interval	+= m_length_list[i].interval;
				if(interval >= calc_interval){
					break;
				}
			}
			// 1 초에 나아간 거리
			// 측량좌표계
			// 켠 직후의 첫 좌표는 앞의 자리가 없어 목록에 들지 않는다. 그대로 나누면 0/0(NaN)이 되어 남은 시간을 셈하다 앱이 죽었다(2027-01-01)
			if(interval <= 0)	return 0;
			return length / (interval / 1000);
		}
	
		/*-------------------------------------------------------------------------
		 측량 -> knot
		---------------------------------------------------------------------------*/
		public static float MapToKnotSpeed(float speed_map)
		{
			float knot	= speed_map * (1f / MAP_KNOT_RATE);

			// 속도가 너무 큰 경우에는 0 을 반환한다
			if(knot < 100f)	return knot;
			return 0;
		}
	
		/*-------------------------------------------------------------------------
		 knot -> 측량
		---------------------------------------------------------------------------*/
		public static float KnotToMapSpeed(float knot)
		{
			return knot * MAP_KNOT_RATE;
		}
	
		/*-------------------------------------------------------------------------
		 knot -> km
		---------------------------------------------------------------------------*/
		public static float KnotToKmSpeed(float knot)
		{
			return knot * KM_KNOT_RATE;
		}
		
		/*-------------------------------------------------------------------------
		 km -> knot
		---------------------------------------------------------------------------*/
		public static float KmToKnotSpeed(float km)
		{
			return km * (1f / KM_KNOT_RATE);
		}
		
		/*-------------------------------------------------------------------------
		 km -> 측량
		---------------------------------------------------------------------------*/
		public static float KmToMapSpeed(float km)
		{
			return KnotToMapSpeed(KmToKnotSpeed(km));
		}

		/*-------------------------------------------------------------------------
		 측량 -> km
		---------------------------------------------------------------------------*/
		public static float MapToKmSpeed(float speed_map)
		{
			return KnotToKmSpeed(MapToKnotSpeed(speed_map));
		}

		/*-------------------------------------------------------------------------
		 각도를 계산한다
		 흔들림은 최대 간격일 때 +-0.1 도 정도
		---------------------------------------------------------------------------*/
		private void calc_angle()
		{
			if(m_angle_list.Count <= 1)		return;		// 각도를 계산할 수 없다
	
			// 기준점
			int		count			= m_angle_list.Count;
			Point	pos				= m_angle_list[count -1].position;
			float	interval		= m_angle_list[count -1].interval;

			List<Point>	pos_list	= new List<Point>();

			// 조건의 간격을 만족하는 좌표를 찾는다
			float	next_interval	= CALC_ANGLE_MIN_INTERVAL;
			for(int i=count-2; i>=0; i--){
				interval	+= m_angle_list[i].interval;
				if(interval >= next_interval){
					pos_list.Add(m_angle_list[i].position);

					next_interval	+= CALC_ANGLE_STEP_INTERVAL;
					if(next_interval > CALC_ANGLE_MAX_INTERVAL){
						break;
					}
				}
			}

			if(pos_list.Count <= 0)		return;		// 각도를 구할 수 있는 샘플이 모이지 않았다

			// 각 이동 벡터를 얻는다
			List<Vector2>	v_list		= new List<Vector2>();
			foreach(Point p in pos_list){
				Vector2		v_tmp	= transform.SubVector_LoopX(pos, p, m_map_size_x);
				v_tmp.Normalize();				// 정규화
				if(v_tmp.LengthSq() >= 0.7f){
					// 벡터의 길이가 너무 짧은 경우에는 추가하지 않는다
					v_list.Add(v_tmp);
				}
			}
			
			if(v_list.Count <= 0){
				// 각도를 구할 수 없다
				m_angle				= -1;
				m_angle_precision	= 0;
				return;
			}

			// 최소한 하나의 각도는 얻을 수 있음이 확정되어 있다
			Vector2		v		= v_list[0];		// 기준으로 삼을 각도

			// 안정적인 각도를 선택한다
			// 되도록 넓은 간격에서 얻은 각도가 좋다
			int		precision	= 1;
			if(v_list.Count >= 2){
				Vector2	v2	= v;
				for(int i=1; i<v_list.Count; i++){
					// 각도차를 얻는다
					float	cos	= Vector2.Dot(v, v_list[i]);
					// 각도차가 너무 크면 종료
					if(cos <= m_angle_gap_cos)		break;

					// 안정적인 각도
					v2		= v_list[i];

					precision++;
				}
				v	= v2;
			}

			// 진행방향정확도
			m_angle_precision	= (float)precision / CALC_ANGLE_MAX_PRECISION_COUNTS;

			// 표시용 각도를 도(degree)로 얻는다
			// radian -> degree
			m_angle		= Useful.ToDegree((float)Math.Atan2(v.Y, v.X));
			// 동쪽이 0 도로 되어 있으므로, 북쪽을 0 도로 만든다
			m_angle		+= 90;
			// -180 ～ +180
			//	0 ~ 360 으로 조정한다
			while(m_angle < 0)		m_angle		+= 360;
			while(m_angle >= 360)	m_angle		-= 360;
		}

		/*-------------------------------------------------------------------------
		 각도 계산을 리셋한다
		---------------------------------------------------------------------------*/
		public void ResetAngle()
		{
			m_req_reset_angle	= true;
		}
	}
}
