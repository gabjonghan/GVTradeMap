/*-------------------------------------------------------------------------

 게임 창 둘(주 캐릭터 1P, 부 캐릭터 2P)을 나누어 다룬다 (사용자 요청 2026-12-31. docs/hud-design.md)

 게임 창마다 읽기(gvo_screen_reader)를 하나씩 두고, 게임을 켠 순서대로 1P·2P 를 정한다(사용자 결정 2026-12-31).
 사용자가 바꾸면(Swap. 사용자 요청 2027-01-01) 그 창이 꺼질 때까지 켠 순서보다 그것이 먼저다
   - 하나를 끄면 그 자리가 비고, 다음에 켠 창이 빈 자리에 들어간다
   - 읽은 이름은 그 자리에 어느 캐릭터(char_list)가 있는지를 정한다. 기록은 자리가 아니라 캐릭터를 따라간다
 항로와 항해 계획, 있는 곳, 자리는 ship_state 에 캐릭터마다 따로 둔다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using gvo_base;

namespace gvtrademap_cs
{
	/*-------------------------------------------------------------------------
	 게임 창 하나
	---------------------------------------------------------------------------*/
	public class gvo_client
	{
		public IntPtr				hwnd;
		public gvo_screen_reader	reader;			// 화면 읽기를 껐으면 null
		public string				name	= "";	// 읽은 캐릭터 이름
		public int					slot	= -1;	// 0 이 1P, 1 이 2P
		public GvoWorldInfo.Server	world	= GvoWorldInfo.Server.Unknown;		// 로그인할 때 고른 월드
		public DateTime				found	= DateTime.Now;
		public gvo_screen_reader.login_info	login_wait;		// 이름을 읽을 때까지 미룬 캐릭터 목록
		public bool				is_follow_read;				// 앱을 다시 켠 뒤 따라가기를 되살렸다
		public string Key{	get{	return hwnd.ToInt64().ToString() + "/" + start.Ticks.ToString();	}}
		public DateTime			added	= DateTime.Now;		// 이 창을 처음 본 때
		public DateTime			start	= DateTime.MinValue;	// 게임을 켠 때. 아직 모르면 MinValue
	}

	/*-------------------------------------------------------------------------
	 캐릭터(1P·2P)마다 따로 두는 것
	---------------------------------------------------------------------------*/
	// 게임에서 본 퀘스트(이름, 조이 번호, 받는 도시, "★3 / 스킬 / 발견물 / 보수", 목적지)
	public class game_quest
	{
		public string	name = "", place = "", price = "", via = "";
		public string	via_text = "", goal_text = "";		// 공략의 들르는 곳("런던 → 리스본")과 마지막 곳
		public List<voyage_plan.stop> way;		// 공략에서 찾은 들를 곳(HUD 의 길과 작업)
		public int		id;
		// 이 퀘스트로 얻는 발견물. 없으면 ""
		public string Discovery{	get{
			foreach(string part in price.Split(new string[]{ " / " }, StringSplitOptions.None))	if(part.StartsWith("발견물: "))	return part.Substring(5).Trim();
			return "";
		}}
		// "비버 (중형생물)". 같은 이름이 여러 분류에 있으면 어느 것인지 몰라 분류를 모두 쓴다. 없으면 "X"
		private string	m_discovery_text;
		public string DiscoveryText{	get{
			if(m_discovery_text == null){
				string			name	= Discovery;
				List<string>	kinds	= new List<string>();
				if(name != "")	foreach(game_details.discovery d in game_details.GetDiscoveries())	if((d.name == name) && !kinds.Contains(d.kind))	kinds.Add(d.kind);
				m_discovery_text	= (name == "")? "X": name + ((kinds.Count > 0)? " (" + String.Join(", ", kinds.ToArray()) + ")": "");
			}
			return m_discovery_text;
		}}
		// 상세 글의 [공략] 줄들
		public string[] Steps()
		{
			string	text	= ((id > 0)? game_details.GetById(game_details.KIND_QUEST, id): null) ?? game_details.Get(game_details.KIND_QUEST, name) ?? "";
			int		at		= text.IndexOf("[공략]", StringComparison.Ordinal);
			if(at < 0)	return new string[0];
			text	= text.Substring(at + 4);
			int		end		= text.IndexOf("\n[", StringComparison.Ordinal);
			if(end >= 0)	text	= text.Substring(0, end);
			return text.Split(new char[]{ '\n' }, StringSplitOptions.RemoveEmptyEntries);
		}
	}
	public class ship_state
	{
		public int				slot;					// 0 이 1P, 1 이 2P. 1P·2P 를 바꿀 때만 바뀐다
		public string			read_name	= "";		// 게임 화면에서 읽은 이름. 창이 바뀌면 다시 읽을 때까지 ""
		public string			last_name	= "";		// 앞 창에서 읽은 이름
		public bool				is_refused;				// 두 창의 이름이 같아 자리를 바꾸지 못했다. 다른 창의 이름이 바뀌면 다시 한다
		public bool				is_full;				// 명단이 찼는데 자리를 비우지 못했다. 누구의 것인지 정해질 때까지 세지 않는다
		public DateTime			retry_time	= DateTime.MinValue;
		public GvoWorldInfo.Country	read_country	= GvoWorldInfo.Country.Unknown;	// 게임 화면에서 읽은 내 나라
		public bool				is_unsure;				// 지금 서버가 확실하지 않아 동맹국을 받지 않았다. 확실해지면 다시 보내게 한다
		public bool				is_held;				// 아직 누구인지 모른다. 알 때까지 이자일수·조선을 세지 않는다
		public gvo_client		client;					// 지금 켜져 있는 게임 창. 없으면 null
		public IntPtr			last_hwnd;				// 마지막으로 붙었던 창
		// 있는 곳
		public Point			pos		= new Point(-1, -1);	// 마지막으로 읽은 자리(측량 좌표)
		public float			angle	= -1;				// 나침반(화면이 보는 방향)
		public course_tracker	track	= new course_tracker();
		public float Course{	get{	return track.Angle;	}}	// 배가 나아가는 방향. 모르면 -1
		public float			view_last = -1;
		public DateTime			view_time;					// 화면의 방향이 마지막으로 바뀐 때
		public int				set_to	= -1;				// 바라보는(나침반으로 돌려놓은) 방향. 모르면 -1
		public bool				captured;				// 이번에 측량 좌표를 읽었다
		public DateTime			captured_time;
		// 목적지 항구 바로 앞에서 좌표가 끊기면 입항한 것이다. 5초를 기다리면 항구 장면 위에 옛 안내가 남는다(사용자 지적 2027-01-01)
		public bool				is_port_near;
		public float			near_sec	= 1.2f;		// 읽는 간격이 길면 이 값도 길다
		private float lost_sec{	get{	return is_port_near? near_sec: 5;	}}
		public DateTime			days_time	= DateTime.MinValue, days_from = DateTime.MinValue;	// 항해 일수를 마지막으로 읽은 때, 이어서 읽히기 시작한 때
		public DateTime			own_time	= DateTime.MinValue;	// 자기 창에서 측량 좌표를 마지막으로 읽은 때(함대의 다른 배에서 빌린 것은 빼고)
		// 전투(gvo_screen_reader.TakeBattle, IsBattleMap). 배는 바다의 그 자리에 있고 측량 좌표는 읽히지 않는다
		public DateTime			battle_time	= DateTime.MinValue, battle_end = DateTime.MinValue;
		public string			battle_name	= "";
		public bool IsInBattle{	get{	return battle_time != DateTime.MinValue;	}}
		public string BattleText{	get{	return "전투 중" + ((battle_name != "")? " · " + battle_name: "");	}}
		// 바다에 있었는데 5초 넘게 좌표를 못 읽었다(전투, 입항하는 중, 큰 창). 옛 자리로 항해를 안내하지 않는다
		public bool IsLost{		get{	return (sea != "") && ((DateTime.Now - captured_time).TotalSeconds >= lost_sec);	}}
		// 자기 창에서 바다에 있는 것을 확인했다: 측량 좌표를 읽었거나 항해 일수가 3초 넘게 이어졌다.
		// 필드 이름은 화면에서 사라져도 마지막 것이 남으므로 이것이 먼저다(출항한 뒤 바다와 필드를 오갔다, 2026-12-31 리뷰)
		public bool IsSailing{	get{	return ((DateTime.Now - own_time).TotalSeconds < 5) || IsDaysOn;	}}
		public bool IsDaysOn{	get{	return (days_from != DateTime.MinValue) && ((DateTime.Now - days_from).TotalSeconds >= 3);	}}
		public string LandPlace{	get{	return (sea != "")? "": (field != "")? field: city;	}}		// 도시나 필드. 바다면 ""
		public bool				is_merged;				// 함대라 항로를 따로 적지 않는 중
		public bool IsInTown{	get{	return (client != null) && (client.reader != null) && client.reader.IsTownLine;	}}	// 지금 도시 이름 줄이 보인다
		public string			city	= "";			// 마지막으로 읽은 도시
		public string			field	= "";			// 있는 상륙지·교외·2차 필드. 도시나 바다로 나가면 ""
		public string			sea		= "";			// 있는 해역. 도시에 들어가면 ""
		public speed_calculator	speed	= new speed_calculator(def.GAME_WIDTH);
		public gvo_capture_base	capture;				// 항로를 기록하지 않는 쪽의 자리를 읽는다
		public DateTime			capture_time;
		// 항로와 계획
		public route_planner	planner;
		public voyage_plan		voyage;
		public string			voyage_from	= "내 배", voyage_key	= "";
		public List<voyage_plan.stop>	ports	= new List<voyage_plan.stop>();
		public string			ride_key	= "", ride_from	= "";
		public string			found_kind	= "";		// 발견물 목록에서 마지막으로 개수를 알린 분류와 목록을 읽은 때
		public DateTime			found_time;
		public voyage_rides.order_job	order_job;		// 들르는 순서를 뒤에서 정하는 중
		public string			order_key	= "";			// 지금 도시에서 할 일을 앞으로 당겨 본 계획(같은 계획을 되풀이해 셈하지 않게)
		public volatile List<voyage_rides.node>	ride_wait, ride_done;	// ride_done 은 뒤에서 계산이 끝나면 넣는다
		public string			guide	= "";
		public string			follow;			// 따라가는 상대의 이름. "" 이면 따라가기를 끝냈다, null 이면 모른다
		public game_quest	quest;			// 게임의 퀘스트 의뢰 창에서 마지막으로 고른 퀘스트
		public List<voyage_plan.stop>	given_up;	// 포기한 것으로 보고 계획에서 뺀 곳들. 내 퀘스트 창에 다시 보이면 되돌린다
		public List<Point>		people;			// 게임이 도시 지도에 찍어 준 퀘스트 인물(지도 그림의 픽셀)
		public string			people_task	= "";	// 그것을 본 때의 할 일
		public int				step_owed;		// 말한 사람으로 끝낸 할 일에서 아직 나오지 않은 "정보를 입수했습니다"의 수
		public voyage_plan.stop	talk_stop;		// 방금 대화한 곳. 이어서 나오는 "정보를 입수했습니다"는 이것의 것이다
		public DateTime			talk_time;					// 대화한 때
		public DateTime			name_wait;		// 이름이 가려진 채 켰다. 이때까지 개인 기록을 미룬다
		public DateTime			step_time;		// 도시의 할 일 하나를 마지막으로 끝낸 때
		public DateTime old_info = DateTime.MinValue;		// 켤 때 떠 있던 "필요한 정보가 갖추어졌습니다"를 본 때. 있는 곳을 알 때까지 둔다
		public quest_advice.work	advice;			// 지금 도시에서 함께 받기 좋은 퀘스트
		public string			advice_city	= "";
		public quest_advice.work	map_work;			// 가진 보물지도를 지금 계획에 더하면 늘어나는 뱃길
		public int				map_tick;
		public Point			map_start = new Point(-1, -1);	// 뱃길을 잰 출발 자리
		public string			seen_map_name = "";	// 소유물품 창에서 마지막으로 고른 보물지도의 이름과 그 자료(못 가리면 null)
		public treasure_maps.map	seen_map;
		public readonly Dictionary<int, List<Point>>	map_ports	= new Dictionary<int, List<Point>>();		// 지도의 번호 → 배 대는 곳(모르면 null)
		public int				advice_at, advice_tick;
		public Dictionary<string, List<Point>>	active_stops	= new Dictionary<string, List<Point>>();		// 계획에 없는 수행 중 퀘스트의 배 대는 곳
		public Dictionary<game_quest, List<Point>>	advice_stops	= new Dictionary<game_quest, List<Point>>();
		public Point			alert_at;		// 곧 변침한다고 알린 변침점
		public float			turn_base = -1, turn_last = -1;	// 돌리기 전의 방향, 마지막으로 읽은 방향(변침 각도 표시용)
		public float			look_view = -1;					// 도시를 찾을 때 보는 화면의 방향과 그것이 바뀐 때(따라가는 배에도 있다)
		public DateTime			look_time;
		public string			place_asked = "";				// 자리를 모르는 건물을 알린 할 일
		public int				leg_no = -1;					// 지금 따라가는 토막(route_planner.Passed)
		public DateTime			leg_time;						// 그 토막이 시작된 때. 얼마 동안은 돌고 있는 것으로 본다
		public DateTime			turn_time, turn_show;			// 방향이 마지막으로 바뀐 때, 표시를 남겨 둘 때
		public int				turn_degree;	// 나아가는 방향에서 가야 할 방향까지. 없으면 game_hud.NO_TURN
		public string			goal_name	= "";	// 목적지의 이름과 남은 거리. 없으면 빈 문자열
		public DateTime			point_eta, goal_eta;		// 다음 체크포인트, 목적지에 닿을 때의 어림(MinValue 면 모름)
		public string			point_name	= "";	// 다음 체크포인트의 이름(변침점 N, 마지막이면 목적지)과 거리. 없으면 빈 문자열
		public string			turn_name	= "";	// 갈 방향 화살표에 붙이는 이름
		public int				city_to	= -1;		// 목적지를 본 방향(다음 체크포인트가 목적지면 -1)
		public string		field_here	= "";		// 마지막으로 도착을 알린 필드("필드/할 일")
		public string		spot_here	= "";		// 마지막으로 "여기"를 알린 자리
		// 게임이 알려 준 목표의 자리(별, "동으로 65m, 북으로 104m"). 그 필드의 그 할 일 동안만 쓴다
		public string		told_key	= "";
		public Point		told_at, told_from, told_move;
		public bool			is_told_sure;			// told_from 이 거리를 잰 그 표식임을 안다(temp\quest_spots.txt 에 적어도 된다)
		public DateTime		told_time;				// 그 거리를 읽은 때
		public Point?		told_wait;				// 측량 지도가 닫혀 있을 때 나온 거리. 지도를 펼치면 쓴다
		public int			city_old	= -1;		// 마지막에 보인 city_to
		public int				goal_to;			// 다음 체크포인트를 본 방향
		public int				head_to	= -1;		// 추천 항로가 가라는 방향. 없으면 -1
		// 화면에 그리는 방향. 위의 값으로 서서히 옮겨 간다(사용자 요청 2027-01-01: 화살표가 확 바뀌지 않게). 없으면 -1
		public float			head_show = -1, goal_show = -1, city_show = -1, dial_show = -1;
		public int				ease_tick;
		public float			knot_show = -1;	// HUD 에 쓴 속도(kt)
		public Point			enter_at;		// "입항 가능"을 알린 항구. 멀어지면 비운다
		public DateTime			sky_time	= DateTime.MinValue;	// 바다에서 방향을 마지막으로 읽은 때
		// HUD: 알릴 것이 바뀌면 띄우고, 다 보이면 서서히 감춘다
		public string			hud_key	= "", hud_old	= "";
		public bool				hud_urgent;
		public string			hud_plan_key	= "", hud_plan_at	= "";		// HUD 에 띄운 계획의 할 일과 그때의 해역
		public int				hud_plan_no;
		public string			hud_town	= "", hud_market	= "";		// HUD 에 띄운 도시와 그 시장
		public bool				hud_show_market, hud_show_plan;
		public string			hud_show_quest	= "";
		public Dictionary<string, string>	hud_quests;		// 퀘스트마다 앞서 본 진행
		public int				hud_char	= -1;				// 그것이 누구의 것인지
		public int				hud_pages	= 1;
		// 떠 있는 교역 창에서 읽은 시세(사용자 요청 2027-01-01). 창이 닫히면 비운다
		public List<trade_seen>	trades	= new List<trade_seen>();
		public bool				trade_is_sell;
		public string			trade_city	= "", trade_near	= "";		// trade_near: "나무 열매  말라가 100%→ · …"
		public int				trade_batch;
		public class trade_seen{	public string name, text;	public int batch, percent;	}
		public DateTime			hud_since	= DateTime.MinValue;
		public string[]			turn_text;
		public DateTime			replan_time	= DateTime.MinValue;
		// 그대로 가면 땅에 닿는다: 이 방향이 된 때, 그때의 방향, 닿을 때까지의 초(-1 이면 닿지 않는다), 새 항로를 낸 때
		public DateTime			land_since	= DateTime.MinValue, land_plan	= DateTime.MinValue;
		public float			land_course	= -1, land_sec	= -1;
		public float			goal_dist	= 9999;			// HUD 의 다음 목표까지의 거리
		public DateTime			land_seen	= DateTime.MinValue;			// land_sec 를 셈한 때. 안내가 멈춘 동안의 옛 값을 쓰지 않는다
		public bool IsLandAhead{	get{	return (land_sec >= 0) && ((DateTime.Now - land_seen).TotalSeconds < 2);	}}
		// 구입 창의 배율(깎은 가격을 되돌리는 데 쓴다)
		public string			buy_city	= "";
		public double			buy_ratio;

		public bool HasPos{		get{	return (pos.X >= 0) && (pos.Y >= 0);	}}
		public bool IsKnown{	get{	return (client != null) || HasPos || (city != "");	}}		// 켠 뒤에 한 번이라도 보았다
		// 측량 좌표가 읽히고 있는가(읽혔다 안 읽혔다 하므로 5초를 본다)
		public bool IsAtSea{	get{	return (sea != "") && !IsInBattle && ((DateTime.Now - captured_time).TotalSeconds < lost_sec);	}}
		private readonly GvoDatabase	m_db;
		public char_profile Profile{	get{	return m_db.Chars[slot];	}}		// 이 자리의 캐릭터
		public string name{			get{	return Profile.name;	}}
		public string Label{	get{	return (slot + 1).ToString() + "P";	}}
		public string FullLabel{	get{	return Label + ((name != "")? " " + name: "");	}}
		public string Where{	get{	return (sea != "")? sea: (field != "")? field: city;	}}

		public ship_state(int slot, gvt_lib lib, GvoDatabase db, int route_color)
		{
			this.slot	= slot;
			m_db		= db;
			planner		= new route_planner(lib);
			planner.FixedColor	= route_color;
			LoadPlan();
		}
		// 이 자리의 캐릭터가 바뀌었다. 그 캐릭터의 항해 계획을 읽는다
		public void LoadPlan()
		{
			voyage	= new voyage_plan(m_db);
			voyage.Load(Profile.PlanFile);
			voyage_key	= ride_key	= ride_from	= "";
			ports.Clear();
			ride_wait	= ride_done	= null;
			order_job	= null;
			found_kind	= "";
			alert_at	= Point.Empty;
			given_up	= null;
			quest		= null;		// 앞 캐릭터가 고른 퀘스트다
		}
		// 다른 캐릭터가 되었거나 창이 바뀌었다. 앞 창에서 읽은 자리를 버린다
		public void ForgetPlace()
		{
			pos			= new Point(-1, -1);
			angle		= -1;
			track.Reset();
			set_to		= -1;
			captured	= false;
			city		= field	= "";
			battle_time	= DateTime.MinValue;
			battle_name	= "";
			own_time	= days_time	= days_from	= DateTime.MinValue;
			sea			= "";
			speed		= new speed_calculator(def.GAME_WIDTH);
		}
	}

	/*-------------------------------------------------------------------------
	 켜져 있는 게임 창들과 주·부
	---------------------------------------------------------------------------*/
	public class gvo_clients : IDisposable
	{
		private const int	MAX			= 2;

		private delegate bool enum_proc(IntPtr h, IntPtr param);
		[DllImport("user32.dll")]
		private static extern bool EnumWindows(enum_proc proc, IntPtr param);
		[DllImport("user32.dll", CharSet = CharSet.Ansi)]
		private static extern int GetClassNameA(IntPtr h, StringBuilder name, int max);

		public delegate gvo_screen_reader reader_factory();
		private readonly reader_factory		m_factory;
		private readonly List<gvo_client>	m_list	= new List<gvo_client>();
		private int							m_tick	= Environment.TickCount - 100000;
		public string						Pinned	= "";	// 사용자가 1P 로 정한 창 "창 번호/게임을 켠 때". 앱을 다시 켜도 이어지게 설정에 둔다

		public List<gvo_client> List{	get{	return m_list;	}}

		public gvo_clients(reader_factory factory)
		{
			m_factory	= factory;
		}
		public void Dispose()
		{
			foreach(gvo_client c in m_list){	if(c.reader != null)	c.reader.Stop();	}
			foreach(gvo_client c in m_list){	if(c.reader != null)	c.reader.Dispose();	}
			m_list.Clear();
		}
		static public List<IntPtr> FindWindows()
		{
			// FindWindowEx 를 이어 부르면 그동안 창의 앞뒤가 바뀔 때 하나를 놓친다
			List<IntPtr>	r	= new List<IntPtr>();
			StringBuilder	cls	= new StringBuilder(128);
			EnumWindows(delegate(IntPtr h, IntPtr param){
				if((GetClassNameA(h, cls, cls.Capacity) > 0) && (cls.ToString() == gvo_def.GVO_CLASS_NAME))	r.Add(h);
				return true;
			}, IntPtr.Zero);
			return r;
		}
		// 1P 와 2P 의 창을 맞바꾼다. 창이 둘이 아니면 false
		public bool Swap()
		{
			gvo_client	first	= m_list.Find(delegate(gvo_client c){	return c.slot == 0;	}), second = m_list.Find(delegate(gvo_client c){	return c.slot == 1;	});
			if((first == null) || (second == null))	return false;
			first.slot	= 1;
			second.slot	= 0;
			Pinned		= second.hwnd.ToInt64().ToString() + "/" + second.start.Ticks.ToString();
			return true;
		}
		// 사용자가 1P 로 정한 창인가. 창 번호는 다시 쓰이므로 켠 때도 본다(어느 쪽이든 모르면 번호만)
		private bool is_pinned(gvo_client c)
		{
			string[]	v	= Pinned.Split('/');
			long		h, t;
			if((v.Length != 2) || !Int64.TryParse(v[0], out h) || !Int64.TryParse(v[1], out t) || (h != c.hwnd.ToInt64()))	return false;
			return (t == 0) || (c.start == DateTime.MinValue) || (t == c.start.Ticks);
		}
		// 켜지고 꺼진 창을 맞춘다. 반초에 한 번만 본다
		public void Update(bool can_read)
		{
			if(unchecked(Environment.TickCount - m_tick) < 500)	return;
			m_tick	= Environment.TickCount;
			List<IntPtr>	now	= FindWindows();
			for(int i=m_list.Count-1; i>=0; i--){
				if(now.Contains(m_list[i].hwnd))	continue;
				if(m_list[i].reader != null)	m_list[i].reader.Stop();
				m_list.RemoveAt(i);
			}
			// 새로 찾은 창이 여럿이면(앱을 나중에 켰을 때) 게임을 켠 순서대로
			List<IntPtr>	added	= now.FindAll(delegate(IntPtr h){	return !m_list.Exists(delegate(gvo_client c){	return c.hwnd == h;	});	});
			DateTime	time	= DateTime.Now;
			foreach(IntPtr h in added){
				if((m_list.Count >= MAX) || m_list.Exists(delegate(gvo_client c){	return c.hwnd == h;	}))	continue;
				gvo_client	n	= new gvo_client();
				n.hwnd	= h;
				n.added	= time;
				n.slot	= m_list.Exists(delegate(gvo_client c){	return c.slot == 0;	})? 1: 0;
				m_list.Add(n);
			}
			// 먼저 켠 게임이 1P. 켠 때를 바로 읽지 못할 때가 있어 읽힐 때까지 다시 본다(2026-12-31 에 1P·2P 가 뒤바뀌었다).
			// 하던 중에 1P 의 게임을 다시 켠 것은(1P 가 나중에 나타났다) 그대로 1P 로 둔다
			foreach(gvo_client c in m_list)	if(c.start == DateTime.MinValue)	c.start	= start_time(c.hwnd);
			gvo_client	first	= m_list.Find(delegate(gvo_client c){	return c.slot == 0;	}), second = m_list.Find(delegate(gvo_client c){	return c.slot == 1;	});
			if((first != null) && (second != null) && !is_pinned(first) && (is_pinned(second)
				|| ((first.start != DateTime.MinValue) && (second.start != DateTime.MinValue) && (first.start > second.start) && (first.added <= second.added)))){
				first.slot	= 1;
				second.slot	= 0;
			}
			foreach(gvo_client c in m_list){
				if(can_read && (c.reader == null)){
					c.reader	= m_factory();
					c.reader.Window	= c.hwnd;
					c.found		= DateTime.Now;
				}
				if(c.reader != null){
					string	name	= c.reader.CharName;
					if(name != "")	c.name	= name;
				}
			}
		}
		// 게임을 켠 때. 알 수 없으면 MinValue
		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
		static private DateTime start_time(IntPtr h)
		{
			try{
				uint	pid;
				GetWindowThreadProcessId(h, out pid);
				using(System.Diagnostics.Process p = System.Diagnostics.Process.GetProcessById((int)pid))	return p.StartTime;
			}catch{
				return DateTime.MinValue;
			}
		}
		/*-------------------------------------------------------------------------
		 게임이 남긴 편지함의 파일 이름에서 이 PC 에서 쓴 캐릭터의 이름을 얻는다
		 (내 문서\KOEI\GV Online\Mail\서버\이름_ReceiveBox.txt. 편지의 내용은 읽지 않는다)
		---------------------------------------------------------------------------*/
		// 그 캐릭터의 편지함이 있는 서버(폴더 이름이 서버 이름이다). 없거나 여럿이면 Unknown.
		// 로그인 화면을 읽지 못했을 때 새 캐릭터의 서버를 어림하는 데만 쓴다
		static public GvoWorldInfo.Server FindServer(string name)
		{
			GvoWorldInfo.Server	found	= GvoWorldInfo.Server.Unknown;
			if(String.IsNullOrEmpty(name))	return found;
			try{
				string	dir	= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KOEI\\GV Online\\Mail");
				if(!Directory.Exists(dir))	return found;
				foreach(string d in Directory.GetDirectories(dir)){
					if(!File.Exists(Path.Combine(d, name + "_ReceiveBox.txt")))	continue;
					GvoWorldInfo.Server	s	= GvoWorldInfo.GetServerFromString(Path.GetFileName(d));
					if((s == GvoWorldInfo.Server.Unknown) || (found != GvoWorldInfo.Server.Unknown))	return GvoWorldInfo.Server.Unknown;
					found	= s;
				}
			}catch{
			}
			return found;
		}
		static public List<string> GetKnownNames()
		{
			List<string>	r	= new List<string>();
			try{
				string	dir	= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "KOEI\\GV Online\\Mail");
				if(!Directory.Exists(dir))	return r;
				foreach(string server in Directory.GetDirectories(dir)){
					foreach(string f in Directory.GetFiles(server, "*_ReceiveBox.txt")){
						string	n	= Path.GetFileName(f);
						n	= n.Substring(0, n.Length - "_ReceiveBox.txt".Length);
						if((n != "") && !r.Contains(n))	r.Add(n);
					}
				}
			}catch{
			}
			r.Sort(StringComparer.CurrentCulture);
			return r;
		}
	}
}
