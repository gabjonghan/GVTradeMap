/*-------------------------------------------------------------------------

 게임 화면의 글자를 읽는다
 왼쪽 위의 "칼비 (동맹국 [국기])" / "칼비 항구" 줄에서 지금 있는 도시와 그 도시의 동맹국을 얻는다

 글자는 Windows 의 글자 인식(Utility.WinOcr)으로 읽고, 국기는 그림이라 나라별 기준 그림과 비교한다.
 기준 그림은 처음 보는 국기가 나오면 사용자에게 어느 나라인지 물어서 temp\flags\나라.png 로 모은다.
 일곱 나라가 아닌 국기(제노바·러시아·스웨덴 본거지 등 특수 국가)는 other_N.png 로 기억해 두고
 다시 묻지도, 동맹국을 바꾸지도 않는다.

 자리는 실제 게임 화면(2026-12, 한국 서버)을 재서 정했다: 클라이언트 왼쪽 위에서 글자 줄은 y 6~22,
 국기는 검은 테두리를 포함해 24x16 이고 "동맹국" 글자 바로 오른쪽이다.

 그 아래 세 번째 줄의 "[국기] 캐릭터 이름"에서는 내 캐릭터의 나라를 얻는다(국기만 본다. 이름은 읽지 않는다).
 캐릭터 국기는 도시 국기보다 44 픽셀 아래, 화면 왼쪽 끝 가까이에 있다.

 해역 정보 지도의 툴팁("칼리아리 / 동맹국 [국기] 에스파니아")도 읽는다. 툴팁은 마우스를 따라다니므로
 창 전체에서 국기 모양(검은 테두리의 24x16)을 찾고 그 둘레만 글자로 읽는다. 여기서는 국기 옆에 나라 이름이
 함께 나오므로 국기의 기준 그림을 묻지 않고 저절로 배운다.
 본거지·영지의 툴팁("[국기] 리스본 / 포르투갈본거지", "[국기] 말라가 / 에스파니아영지")에서는 동맹국을 바꾸지 않고
 국기만 배운다. 일곱 나라가 아니면(제노바본거지 등) 그 밖의 국기로 기억한다.

 별도 스레드에서 1초마다 읽는다. 결과는 TakeResult / TakeUnknownFlag 로 주 스레드가 가져간다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using Utility;
using win32;
using gvo_base;

namespace gvtrademap_cs
{
	public class gvo_screen_reader : IDisposable
	{
		private const int	STRIP_W		= 400;		// 왼쪽 위에서 읽는 띠의 크기
		private const int	STRIP_H		= 80;		// 캐릭터 국기 줄까지
		private const int	LINE_H		= 26;		// 도시 이름 줄의 높이
		private const int	MY_FLAG_Y	= 40;		// 캐릭터 국기를 찾기 시작하는 높이
		private const int	MY_FLAG_X_MAX	= 80;
		private const int	OCR_SCALE	= 4;		// 글자 인식에 넘길 때 키우는 배율
		private const int	OCR_MARGIN	= 40;
		private const int	FLAG_W		= 24;		// 국기(검은 테두리 포함)
		private const int	FLAG_H		= 16;
		private const int	FLAG_DIFF_MAX	= 32;	// 기준 그림과의 평균 차이가 이보다 작으면 같은 국기
		private const int	INTERVAL	= 300;		// 읽기 사이에 쉬는 시간(ms). 바뀐 것이 없으면 글자 인식을 하지 않으므로 짧게 둔다

		// 읽은 결과
		public class result
		{
			public bool		is_plain;		// 이름만 나온 줄(본거지·영지). 동맹국을 읽지 않는다
			public string				city		= "";		// 도시 이름(worldinfos 의 이름)
			public bool					is_in_town;				// 도시 안(동맹국 표시가 있다). false 면 항구 앞
			public GvoWorldInfo.Country	country		= GvoWorldInfo.Country.Unknown;	// 동맹국. 모르면 Unknown
			public bool					has_country;			// 동맹국을 읽었는가
			public GvoWorldInfo.Country	my_country	= GvoWorldInfo.Country.Unknown;	// 내 캐릭터의 나라
			public bool					has_my_country;
		}
		// 해역 정보 툴팁에서 읽은 것
		public class tip
		{
			public string				city	= "";
			public GvoWorldInfo.Country	country	= GvoWorldInfo.Country.Unknown;
			public Bitmap				flag;		// 국기 그림(24x16)
			public Rectangle			rect;		// 국기의 자리
			public bool					is_home;	// 본거지·영지의 툴팁(국기만 배운다. country 가 Unknown 이면 일곱 나라가 아니다)
		}
		// 어느 나라인지 모르는 국기
		public class unknown_flag
		{
			public string	city	= "";
			public Bitmap	image;
			public bool		is_mine;		// 내 캐릭터의 국기
		}

		private gvt_lib			m_lib;
		private string[]		m_city_names;
		private string			m_flag_path;
		private WinOcr			m_ocr;
		private Thread			m_thread, m_horizon_thread;
		private ManualResetEvent	m_exit	= new ManualResetEvent(false);
		private object			m_sync	= new object();
		private result			m_result;				// 아직 가져가지 않은 새 결과
		private unknown_flag	m_unknown;				// 아직 가져가지 않은 모르는 국기
		private string			m_last_key	= "";		// 같은 결과를 되풀이해 알리지 않는다
		private string			m_status	= "";
		private List<tip>		m_tips	= new List<tip>();		// 아직 가져가지 않은 툴팁
		private string			m_last_tip	= "";
		private Dictionary<GvoWorldInfo.Country, Bitmap>	m_flags	= new Dictionary<GvoWorldInfo.Country, Bitmap>();
		private List<Bitmap>	m_others	= new List<Bitmap>();	// 일곱 나라가 아닌 국기(특수 국가)
		private List<Bitmap>	m_asked	= new List<Bitmap>();	// 이미 물어본 국기(같은 것을 다시 묻지 않는다)

		public string Status{	get{	lock(m_sync){	return m_status;	}}}
		// 설정 창에 보이는 상태(화면 줄 / 구입 창 줄)
		private static string	s_status		= "";
		private static string	s_trade_status	= "";
		public static string StatusText{
			get{	return (s_status == "")? "아직 읽지 않음": s_status + ((s_trade_status == "")? "": "\n" + s_trade_status);	}
		}
		public static void SetTradeStatus(string s){	s_trade_status	= s;	}

		/*-------------------------------------------------------------------------
		 city_names: 도시 이름 목록(읽은 이름을 이 가운데 가장 비슷한 것으로 맞춘다)
		 flag_path: 국기 기준 그림을 두는 폴더
		---------------------------------------------------------------------------*/
		public gvo_screen_reader(gvt_lib lib, string[] city_names, string flag_path)
		{
			m_lib			= lib;
			m_city_names	= city_names;
			SetCityNames(city_names);
			m_flag_path		= flag_path;
			load_flags();

			m_thread				= new Thread(new ThreadStart(thread_proc));
			m_thread.IsBackground	= true;
			m_thread.Name			= "screen reader";
			m_thread.Start();
			m_horizon_thread				= new Thread(new ThreadStart(horizon_proc));
			m_horizon_thread.IsBackground	= true;
			m_horizon_thread.Name			= "horizon";
			m_horizon_thread.Start();
		}

		public IntPtr	Window;			// 읽을 게임 창. 만든 뒤 한 번만 넣는다
		// 기다리지 않고 멈추게 한다(게임 창이 닫혔을 때)
		// 앞에서 알린 도시를 다시 알리게 한다(이 창을 다른 쪽 캐릭터에 붙였을 때)
		public void Resend()
		{
			lock(m_sync){	m_last_key	= "";	}
		}
		public void Stop()
		{
			m_exit.Set();
		}
		public void Dispose()
		{
			m_exit.Set();
			if(m_thread != null)	m_thread.Join(3000);
			m_thread	= null;
			if(m_horizon_thread != null)	m_horizon_thread.Join(1000);
			m_horizon_thread	= null;
			if(m_trade_thread != null)	m_trade_thread.Join(3000);
			m_trade_thread	= null;
		}

		private volatile bool	m_is_town_line;
		public bool IsTownLine{	get{	return m_is_town_line;	}}		// 마지막으로 읽은 화면에 도시 이름 줄이 있었다
		// 이름 줄이 건물 이름뿐이다("서고"). 도시의 건물 안이지만 어느 도시인지는 화면에 없다
		private volatile bool	m_is_building;
		public bool IsBuilding{	get{	return m_is_building;	}}
		static private readonly Point	BUILDING_AT	= new Point(8, 9);		// 국기가 없어 도시 이름(CITY_AT)보다 왼쪽이다
		// 새 결과가 있으면 가져간다(없으면 null)
		public result TakeResult()
		{
			lock(m_sync){
				result	r	= m_result;
				m_result	= null;
				return r;
			}
		}
		// 해역 정보 툴팁에서 읽은 것을 가져간다(없으면 빈 목록)
		// 교역품 목록에서 읽은 줄들(바뀌었을 때만 한 번 나온다). 없으면 null
		private readonly List<List<trade_row>>	m_trade_rows	= new List<List<trade_row>>();		// 읽은 화면마다 하나
		private string			m_trade_key	= "";
		// 채팅 창에서 읽은 교역소 주인의 말("지금 향신료는 남아돌고 있어.")
		public class market_talk
		{
			public string	category	= "";	// 읽힌 품목 종류(목록과 맞추기 전)
			public string	word		= "";	// 대폭락, 폭락, 대폭등, 폭등, 남아돌
		}
		private List<market_talk>	m_talks		= new List<market_talk>();
		private int					m_chat_sum;
		private Dictionary<string, DateTime>	m_talk_last	= new Dictionary<string, DateTime>();
		static private readonly System.Text.RegularExpressions.Regex	TALK_RE	= new System.Text.RegularExpressions.Regex(@"^[\s:.·]*지[금급]\s*(.{1,12}?)\s*(?:은|는|이|가)\s*(대폭락|폭락|대폭등|폭등|남아돌)");
		public List<market_talk> TakeTalks()
		{
			lock(m_sync){
				List<market_talk>	r	= m_talks;
				m_talks	= new List<market_talk>();
				return r;
			}
		}
		static public List<market_talk> ReadChat(Bitmap full, WinOcr ocr)
		{
			List<string>	lines;
			return ReadChat(full, ocr, out lines);
		}
		// lines 에는 채팅 창에서 읽은 줄을 위에서부터 넣는다(조선 주문·진수의 글을 찾는 데 쓴다)
		static public List<market_talk> ReadChat(Bitmap full, WinOcr ocr, out List<string> lines)
		{
			lines	= new List<string>();
			List<market_talk>	list	= new List<market_talk>();
			Rectangle	area	= chat_area(full);
			if(area.Height < 40)	return list;
			foreach(int scale in new int[]{ 3, 2 }){
				using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb))
				using(Bitmap big = WinOcr.Enlarge(crop, scale, 40)){
					bool	is_first	= lines.Count == 0;
					foreach(WinOcr.Line l in ocr.Read(big)){
						if(is_first)	lines.Add(l.text);
						System.Text.RegularExpressions.Match	m	= TALK_RE.Match(l.text);
						if(!m.Success)	continue;
						market_talk	t	= new market_talk();
						t.category		= m.Groups[1].Value.Trim();
						t.word			= m.Groups[2].Value;
						list.Add(t);
					}
				}
				if(list.Count > 0)	break;
			}
			return list;
		}
		// 채팅 창의 글이 나오는 자리(화면 왼쪽 아래)
		static private Rectangle chat_area(Bitmap full)
		{
			return Rectangle.Intersect(new Rectangle(0, full.Height - 140, 620, 112), new Rectangle(0, 0, full.Width, full.Height));
		}
		// 해역 변동(gvo_sea_reader). 해역 이름은 메인 창이 넣는다
		public volatile string[]	SeaNames;
		private gvo_sea_reader		m_sea_reader	= new gvo_sea_reader();
		private List<gvo_sea_reader.change>	m_sea_changes	= new List<gvo_sea_reader.change>();
		public List<gvo_sea_reader.change> TakeSeaChanges()
		{
			lock(m_sync){
				List<gvo_sea_reader.change>	r	= m_sea_changes;
				m_sea_changes	= new List<gvo_sea_reader.change>();
				return r;
			}
		}
		// 남만무역 도시의 상태(gvo_nanban_reader). 도시와 상태의 이름은 메인 창이 넣는다
		public volatile string[]	NanbanCities, NanbanStates, NanbanTypes;
		private gvo_nanban_reader	m_nanban_reader;
		private Dictionary<string, string>	m_nanban;		// 아직 가져가지 않은 것
		private string				m_nanban_key	= "", m_nanban_last	= "";
		private int					m_nanban_same;			// 같은 것이 이어서 읽힌 횟수
		private gvo_nanban_reader.stock	m_nanban_stock, m_nanban_old;		// 아직 가져가지 않은 재고, 마지막으로 넘긴 재고
		public gvo_nanban_reader.stock TakeNanbanStock()
		{
			lock(m_sync){
				gvo_nanban_reader.stock	r	= m_nanban_stock;
				m_nanban_stock	= null;
				return r;
			}
		}
		private DateTime			m_nanban_time;

		// 펼친 도시·육지 지도의 저장. 두 번 이어서 보일 때 한 번만 저장한다
		private string				m_town_last	= "", m_town_saved;
		public volatile string[]	FieldNames;		// 상륙지·교외·2차 필드·농장
		public string TakeTownMap()
		{
			lock(m_sync){
				string	r	= m_town_saved;
				m_town_saved	= null;
				return r;
			}
		}
		// 지도를 펼쳐 둔 동안 장면을 계속 모아 배경을 걷어 내고, 좋아질 때마다 다시 저장한다(gvo_map_reader.town_stack)
		private gvo_map_reader.town_stack	m_town_stack;
		private string						m_town_place = "";
		private int							m_town_tick;
		private bool						m_town_is_new;
		/*-------------------------------------------------------------------------
		 상륙지·교외·2차 필드의 이름(화면 왼쪽 위). 도시로 잘못 알지 않게 따로 둔다
		 처음에는 도시 지도를 펼쳤을 때만 읽어서 필드에서는 앞의 도시로 보였다(사용자 지적 2026-12-31)
		 게임 글꼴로 그린 그림을 먼저 맞추고, 안 맞을 때만 글자 인식으로 읽는다
		---------------------------------------------------------------------------*/
		private volatile string	m_field_name = "";
		public string FieldName{	get{	return m_field_name;	}}		// 도시나 바다로 나가면 ""
		private void read_field_name(Bitmap full, string city)
		{
			string[]	names	= FieldNames;
			m_field_seen	= "";
			if(AtSea || (city != "")){	m_field_name	= "";	return;	}
			if((names == null) || m_is_big_window)	return;
			string	now	= ReadFieldName(full, m_ocr, names);
			if(now != "")	m_field_name	= m_field_seen	= now;
		}
		private string	m_field_seen	= "";		// 이번 화면에서 읽은 필드. 못 읽었으면 ""(m_field_name 은 앞의 것이 남는다)
		// "조사 완료한 육지가 있어"는 필드에 들어설 때 나와 새 이름보다 먼저 읽히기도 한다(앞의 필드가 완료로 적혔다, 2027-01-01).
		// 1초 지난 뒤의 화면에서 읽은 이름과 함께 넘긴다. 10초 안에 이름을 못 읽으면 버린다
		private int		m_survey_wait;
		private void pair_surveyed()
		{
			if(m_survey_wait == 0)	return;
			int		ms	= unchecked(Environment.TickCount - m_survey_wait);
			if(ms > 10000){	m_survey_wait	= 0;	return;	}
			if((ms < 1000) || (m_field_seen == ""))	return;
			m_survey_wait	= 0;
			lock(m_sync){	m_surveyed	= m_field_seen;	}
		}
		static public string ReadFieldName(Bitmap full, WinOcr ocr, string[] names)
		{
			// 글자 칸은 (8,7) 에서 시작한다(실제 화면에서 잰 값)
			string	hit	= gvo_text_match.MatchAt(full, FIELD_AT, names);
			if(hit != null)	return hit;
			Rectangle	area	= new Rectangle(0, 0, Math.Min(260, full.Width), 28);
			using(Bitmap line = full.Clone(area, PixelFormat.Format32bppArgb)){
				result	f	= Analyze(line, ocr, names);
				return (f == null)? "": f.city;
			}
		}
		// 필드의 측량 지도(양피지 모양). 화살표에 덮인 점은 다른 자리에 섰을 때의 그림으로 채운다
		private string		m_survey_place	= "";
		private pixel_map	m_survey_map;
		private Rectangle	m_survey_area;
		private int			m_survey_tick;
		private bool		m_survey_is_done;
		public volatile gvo_field_spots.view	SurveyView;		// 떠 있는 측량 지도. 없으면 null
		private pixel_map	m_survey_from;			// SurveyView 의 깃발을 찾은 그림
		private void set_survey_view(Bitmap full, string place, survey_map m)
		{
			// 깃발이 화살표에 덮이기도 하므로 크기가 같으면 저장해 둔 그림에서 찾는다
			pixel_map	from	= ((m_survey_map != null) && (m_survey_map.w == m.map.w) && (m_survey_map.h == m.map.h))? m_survey_map: m.map;
			gvo_field_spots.view	last = SurveyView, v = new gvo_field_spots.view();
			v.field	= place;
			v.size	= new Size(m.map.w, m.map.h);
			v.me	= m.me;
			v.star	= survey_map.FindStar(full, m.area);
			v.corners	= ((last != null) && (last.field == place) && (from == m_survey_from))? last.corners: survey_map.GetCorners(from);
			v.area	= new RectangleF((float)m.area.X / full.Width, (float)m.area.Y / full.Height, (float)m.area.Width / full.Width, (float)m.area.Height / full.Height);
			v.spots	= ((last != null) && (last.field == place) && (from == m_survey_from))? last.spots: gvo_field_spots.Match(place, survey_map.FindFlags(from));
			m_survey_from	= from;
			SurveyView		= v;
		}
		private void read_survey_map(Bitmap full, string place)
		{
			if(AtSea || m_is_big_window || (place == "")){	m_survey_area	= Rectangle.Empty;	SurveyView	= null;	return;	}
			if((m_survey_place == place) && (unchecked(Environment.TickCount - m_survey_tick) < 1000))	return;
			try{
				survey_map	m	= gvo_map_reader.FindTownMap(full).IsEmpty? survey_map.Find(full): null;
				Rectangle	last	= m_survey_area;
				// 뒤에 비치는 바위·모래가 양피지와 비슷하면 지도를 놓친다. 지도의 선이 그 자리에 그대로 있으면 떠 있는 것이다
				gvo_field_spots.view	shown	= SurveyView;
				Point		me;
				if((m == null) && (shown != null) && (shown.field == place) && (m_survey_place == place) && survey_map.IsStillAt(full, last, m_survey_map, out me)){
					if(!me.IsEmpty)	SurveyView	= new gvo_field_spots.view(){	field = shown.field, size = shown.size, area = shown.area, spots = shown.spots, corners = shown.corners, me = me, star = survey_map.FindStar(full, last) };
					return;
				}
				m_survey_area	= (m == null)? Rectangle.Empty: m.area;
				if(m == null)	SurveyView	= null;
				if((m == null) || (last != m.area))	return;		// 펼치는 도중의 그림을 거르게 두 번 이어 같을 때만
				string		fname	= field_maps.GetSurveyFileName(place);
				if(m_survey_place != place){
					m_survey_place		= place;
					m_survey_map		= pixel_map.Load(fname);
					m_survey_is_done	= false;
				}
				bool		is_new	= m_survey_map == null;
				set_survey_view(full, place, m);
				if(!is_new && (survey_map.CountSolid(m.map) < survey_map.CountSolid(m_survey_map) - 40))	return;		// 무엇에 가려졌다
				bool		is_full	= m_survey_is_done;
				if(!is_full && !is_new && (m_survey_map.w == m.map.w) && (m_survey_map.h == m.map.h)){
					// 앞의 그림은 화살표가 있던 자리를 어림해 채운 것이다. 지금은 그 자리가 보이므로 새 그림을 쓴다
					is_full	= true;
				}
				m.Fill(m_survey_map);
				m_survey_tick		= Environment.TickCount;
				if(m.CountDiff(m_survey_map) == 0)	return;
				m.map.Save(fname);
				m_survey_map		= m.map;
				m_survey_is_done	= is_full;
				if(is_new)	lock(m_sync){	m_town_saved	= place;	}
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}
		/*-------------------------------------------------------------------------
		 아이템의 그림(사용자 요청 2026-12-31). 이름을 아는 칸만 저장한다:
		 시세 창에서 이름을 그림으로 맞춘 줄, 칸에 마우스를 올려 뜬 설명(그 칸의 바로 아래에 "이름 / 분류 …")
		---------------------------------------------------------------------------*/
		public volatile string[]	AllItemNames;
		private Dictionary<string, string>	m_item_keys;		// 띄어쓰기를 뺀 이름 → 이름
		private readonly List<string>		m_new_pictures	= new List<string>();
		private string						m_tip_key	= "";
		public List<string> TakeNewPictures()
		{
			lock(m_sync){
				List<string>	r	= new List<string>(m_new_pictures);
				m_new_pictures.Clear();
				return r;
			}
		}
		public void SavePicture(string name, pixel_map m)
		{
			if((name == "") || (m == null) || !gvo_icon_reader.Save(name, m))	return;
			lock(m_sync){	m_new_pictures.Add(name);	}
		}
		private void read_pictures(Bitmap full)
		{
			if(AllItemNames == null)	return;
			List<Rectangle>	boxes	= gvo_icon_reader.FindBoxes(full);
			if(boxes.Count == 0){	m_tip_key	= "";	return;	}
			if(m_item_keys == null){
				Dictionary<string, string>	keys	= new Dictionary<string, string>();
				foreach(string n in AllItemNames)	keys[n.Replace(" ", "")]	= n;
				m_item_keys	= keys;
			}
			bool	has_tip	= false;
			foreach(Rectangle b in boxes){
				Point	at;
				if(!FindTip(full, b, out at))	continue;
				has_tip	= true;
				string	key	= b.ToString() + gvo_icon_reader.Cut(full, b).px[24 * 48 + 20].ToString();
				if(key == m_tip_key)	break;
				m_tip_key	= key;
				string	name	= ReadTipName(full, at, m_ocr, m_item_keys);
				if(name != "")	SavePicture(name, gvo_icon_reader.Cut(full, b));
				break;
			}
			if(!has_tip)	m_tip_key	= "";
		}
		static public List<KeyValuePair<string, Rectangle>> FindRowBoxes(List<Rectangle> boxes, List<trade_row> rows)
		{
			List<KeyValuePair<string, Rectangle>>	r	= new List<KeyValuePair<string, Rectangle>>();
			foreach(trade_row row in rows){
				if(!row.is_matched || (row.city != ""))	continue;
				foreach(Rectangle b in boxes){
					// 칸은 화살표의 229 왼쪽, 이름과 같은 높이에서 시작한다
					if((Math.Abs(row.arrow.Left - b.Left - 229) <= 8) && (row.arrow.Top - b.Top >= 16) && (row.arrow.Top - b.Top <= 40))	r.Add(new KeyValuePair<string, Rectangle>(row.name, b));
				}
			}
			return r;
		}
		// 칸 바로 아래에 뜬 설명의 "분류" 글자
		static public bool FindTip(Bitmap full, Rectangle box, out Point at)
		{
			return gvo_text_match.FindText(full, new Rectangle(box.Left + 20, box.Bottom + 14, 70, 40), "분류", out at);
		}
		static public string ReadTipName(Bitmap full, Point at, WinOcr ocr, Dictionary<string, string> keys)
		{
			Rectangle	area	= Rectangle.Intersect(new Rectangle(at.X - 12, at.Y - 25, 260, 22), new Rectangle(0, 0, full.Width, full.Height));
			string		name	= read_text(full, area, ocr).Replace(" ", "");
			string		hit;
			if(name.Length < 1)	return "";
			if(keys.TryGetValue(name, out hit))	return hit;
			// 한 글자를 잘못 읽었으면 비슷한 이름들 가운데 화면의 그림과 맞는 것
			List<string>	list	= new List<string>();
			foreach(KeyValuePair<string, string> kv in keys)	if((kv.Key.Length == name.Length) && (distance(kv.Key, name) <= 1))	list.Add(kv.Value);
			return ((list.Count == 0)? null: gvo_text_match.MatchText(full, area, list.ToArray())) ?? "";
		}
		// 도시 지도의 건물(사용자 요청 2027-01-01: 갈 건물을 게임의 지도 위에 찍는다)
		private gvo_town_spots		m_town_spots;
		private Rectangle			m_town_rect;		// 이번 화면에 펼쳐져 있는 지도
		public volatile string		LearnedPlace;	// 마우스를 올려 자리를 기억한 건물(도시<탭>이름). 쓰는 쪽이 비운다
		public volatile gvo_town_spots.view	TownView;		// 도시가 아니거나 지도를 모르면 null
		private void read_town_spots(Bitmap full, string city)
		{
			if(AtSea || m_is_big_window || (city == "")){	TownView	= null;	return;	}
			try{
				if(m_town_spots == null)	m_town_spots	= new gvo_town_spots();
				if(!m_town_rect.IsEmpty)	m_town_spots.Learn(full, city, m_town_rect, m_ocr);
				if(m_town_spots.Learned != null){	LearnedPlace	= city + "\t" + m_town_spots.Learned;	m_town_spots.Learned	= null;	}
				TownView	= m_town_spots.Read(full, city, m_town_rect);
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
				TownView	= null;
			}
		}
		private void read_town_map(Bitmap full, string place)
		{
			m_town_rect	= Rectangle.Empty;
			drop_deleted_map();
			if(AtSea){	close_town_map();	return;	}
			Rectangle	r	= m_is_big_window? Rectangle.Empty: gvo_map_reader.FindTownMap(full);
			m_town_rect	= r;
			if(r.IsEmpty){
				m_town_last	= "";
				close_town_map();
				return;
			}
			if(place == "")	return;
			// 펼치는 도중의 그림을 거르게 두 번 이어 보인 뒤부터 모은다
			bool	is_again	= (m_town_last == place);
			m_town_last	= place;
			if(!is_again)	return;
			if((m_town_stack != null) && (m_town_place != place))	close_town_map();
			try{
				if(m_town_stack == null){
					// 있던 그림을 다 읽은 뒤에 모으기 시작한다. 잠겨서 못 읽으면(예외) 다음에 다시 하고, 덮어쓰지 않는다
					gvo_map_reader.town_stack	stack	= new gvo_map_reader.town_stack();
					bool	is_new	= true;
					string	fname	= field_maps.GetMyFileName(place);
					if(System.IO.File.Exists(fname)){
						using(Bitmap old = safe_file.LoadImage(fname)){
							if((old != null) && (old.Size != r.Size))	return;		// 아직 이름을 옮기지 못한 측량 지도다(field_maps.MoveSurveys)
							// 다른 장면이 섞여 망가진 그림이면 버리고 처음부터 모은다
							is_new	= (old == null) || (gvo_map_reader.MiniScore(full, old, new Rectangle(Point.Empty, old.Size)) < gvo_map_reader.MINI_SAME) || !stack.Load(old);
						}
						if(is_new)	safe_file.SetAside(fname);		// 장소를 잘못 알았을 수도 있으니 덮지 않고 옮겨 둔다
					}
					m_town_stack	= stack;
					m_town_place	= place;
					m_town_tick		= Environment.TickCount;
					m_town_is_new	= is_new;
				}
				using(Bitmap b = full.Clone(r, PixelFormat.Format32bppArgb))	m_town_stack.Add(b);
				if(m_town_is_new || ((m_town_stack.Fresh >= 3) && (unchecked(Environment.TickCount - m_town_tick) > 5000)))	save_town_map();
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}
		// 사용자가 지도를 지웠으면(field_maps.Delete) 모아 둔 장면도 버린다. 그대로 두면 지운 지도가 되살아난다
		private void drop_deleted_map()
		{
			if((m_town_stack != null) && !m_town_is_new && !System.IO.File.Exists(field_maps.GetMyFileName(m_town_place)))	m_town_stack	= null;
			if((m_survey_map != null) && !System.IO.File.Exists(field_maps.GetSurveyFileName(m_survey_place))){
				m_survey_map	= null;
				m_survey_place	= "";
			}
		}
		private void close_town_map()
		{
			if(m_town_stack == null)	return;
			try{
				if(m_town_stack.Fresh > 0)	save_town_map();
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
			m_town_stack	= null;
		}
		private void save_town_map()
		{
			string	fname	= field_maps.GetMyFileName(m_town_place);
			m_town_tick	= Environment.TickCount;
			using(System.IO.MemoryStream ms = new System.IO.MemoryStream()){
				using(Bitmap b = m_town_stack.Make())	b.Save(ms, ImageFormat.Png);
				safe_file.WriteBytes(fname, ms.ToArray());
			}
			if(m_town_is_new)	lock(m_sync){	m_town_saved	= m_town_place;	}
			m_town_is_new	= false;
		}


		// 침몰선의 조각지도. 같은 그림은 다시 찾지 않는다
		private int					m_wreck_key;
		private volatile bool		m_wreck_busy;
		private gvo_map_reader.wreck	m_wreck;
		private bool				m_wreck_done;
		// 찾기가 끝났으면 true. 찾지 못했으면 w 가 null
		public bool TakeWreck(out gvo_map_reader.wreck w)
		{
			lock(m_sync){
				w	= m_wreck;
				bool	r	= m_wreck_done;
				m_wreck	= null;
				m_wreck_done	= false;
				return r;
			}
		}
		private void read_wreck(Bitmap full)
		{
			if(m_wreck_busy || AtSea)	return;
			int		stars;
			bool[]	piece	= gvo_map_reader.ReadWreckPiece(full, out stars);
			if(piece == null)	return;
			// 뒤에서 움직이는 사람이 비쳐 몇 점은 달라지므로 성기게 뽑은 것으로 견준다
			int	key	= stars;
			for(int cy=0; cy<5; cy++){
				for(int cx=0; cx<6; cx++){
					int	n	= 0;
					for(int y=cy*41; y<cy*41+41; y++)	for(int x=cx*40; x<cx*40+40; x++)	if(piece[y * 244 + x])	n++;
					key	= unchecked(key * 31 + (n + 200) / 400);
				}
			}
			if(key == m_wreck_key)	return;
			m_wreck_key		= key;
			m_wreck_busy	= true;
			System.Threading.Thread	th	= new System.Threading.Thread(delegate(){
				gvo_map_reader.wreck	w	= null;
				try{
					w	= gvo_map_reader.FindWreck(piece, stars, def.MAP_LAND_FULLFNAME);
				}catch(Exception ex){
					Console.WriteLine(ex.ToString());
				}
				lock(m_sync){	m_wreck	= w;	m_wreck_done	= true;	}
				m_wreck_busy	= false;
			});
			th.IsBackground	= true;
			th.Priority		= System.Threading.ThreadPriority.BelowNormal;
			th.Start();
		}
		public Dictionary<string, string> TakeNanban()
		{
			lock(m_sync){
				Dictionary<string, string>	r	= m_nanban;
				m_nanban	= null;
				return r;
			}
		}
		private void read_nanban(Bitmap full)
		{
			string[]	cities	= NanbanCities, states	= NanbanStates;
			if(!m_lib.setting.read_state || AtSea || (cities == null) || (states == null) || (NanbanTypes == null))	return;
			if(m_nanban_reader == null)	m_nanban_reader	= new gvo_nanban_reader(def.SEAROUTE_PATH + "nanban");
			gvo_nanban_reader.stock		stock;
			Dictionary<string, string>	r	= m_nanban_reader.Read(full, cities, states, NanbanTypes, out stock);
			if(r.Count == 0){
				m_nanban_last	= "";
				return;
			}
			string	key	= "";
			foreach(KeyValuePair<string, string> kv in r)	key	+= kv.Key + kv.Value + "/";
			if(stock != null)	key	+= stock.city + stock.type + String.Join(",", stock.points);
			// 두 번 이어서 같게 읽힌 것만 쓴다(바뀌는 도중의 화면을 거른다)
			m_nanban_same	= (key == m_nanban_last)? m_nanban_same + 1: 0;
			m_nanban_last	= key;
			// 도시나 분류를 바꿨는데 그래프가 앞의 것과 똑같으면 아직 바뀌지 않은 그래프일 수 있다. 더 기다린다
			bool	is_doubt	= (stock != null) && (m_nanban_old != null) && ((stock.city != m_nanban_old.city) || (stock.type != m_nanban_old.type))
									&& (String.Join(",", stock.points) == String.Join(",", m_nanban_old.points));
			if(m_nanban_same < (is_doubt? 5: 1))	return;
			// 창을 띄워 둔 동안 같은 것을 되풀이해 적지 않는다
			if((key == m_nanban_key) && ((DateTime.Now - m_nanban_time).TotalMinutes < 1))	return;
			m_nanban_key	= key;
			m_nanban_time	= DateTime.Now;
			if(stock != null)	m_nanban_old	= stock;
			lock(m_sync){
				m_nanban	= r;
				if(stock != null)	m_nanban_stock	= stock;
			}
		}
		/*-------------------------------------------------------------------------
		 발견물·해역조사·육지조사의 실제 자리(사용자 요청 2026-12-31)
		 게임이 내는 글을 아직 모르므로 먼저 관련된 글과 그때의 자리를 temp\found_log.txt 에 모은다.
		 글의 꼴이 확인되면 그것으로 자료의 좌표를 고친다
		---------------------------------------------------------------------------*/
		static private readonly System.Text.RegularExpressions.Regex	FOUND_RE	= new System.Text.RegularExpressions.Regex("발견|조사|인양|침몰|인식|따라가|함대|이자");
		private readonly gvo_sea_reader	m_found_reader	= new gvo_sea_reader();
		private List<string>			m_found_lines	= new List<string>();
		public List<string> TakeFoundLines()
		{
			lock(m_sync){
				List<string>	r	= m_found_lines;
				if(r.Count > 0)	m_found_lines	= new List<string>();
				return r;
			}
		}
		/*-------------------------------------------------------------------------
		 따라가기(사용자의 게임 화면으로 확인한 글 2026-12-31): "홍이를 따라가기 시작했습니다.", 육지에서는 "홍이를 뒤쫓아가기 시작했습니다."
		 끝날 때의 글은 아직 보지 못해, "따라가기"가 들어간 다른 글과 함대에서 나온 글을 끝으로 본다.
		 TakeFollow: 새 글이 없으면 null, 끝났으면 "", 시작했으면 따라가는 상대의 이름
		---------------------------------------------------------------------------*/
		static private readonly System.Text.RegularExpressions.Regex	FOLLOW_RE	= new System.Text.RegularExpressions.Regex("^\\W*(.{1,16}?)[을를]?(?:따라가기|뒤.{0,2}아가기)를?시작");
		static private readonly System.Text.RegularExpressions.Regex	FOLLOW_END_RE	= new System.Text.RegularExpressions.Regex("(?:따라가기|뒤.{0,2}아가기)를?해제|함대.*(해산|탈퇴|이탈|해체|떠났)");
		private readonly gvo_sea_reader	m_follow_reader	= new gvo_sea_reader();
		private string					m_follow, m_followed;
		public string TakeFollow()
		{
			lock(m_sync){
				string	r	= m_follow;
				m_follow	= null;
				return r;
			}
		}
		// 이끄는 쪽의 창에 나오는 글(사용자의 게임 화면으로 확인 2027-01-01): "치이가 뒤쫓아오기 시작했습니다."
		// 돌려주는 것은 "+치이"(따라오기 시작), "-치이"(끝). 끝나는 글은 아직 보지 못했다. 새 글이 없으면 null
		static private readonly System.Text.RegularExpressions.Regex	FOLLOWED_RE	= new System.Text.RegularExpressions.Regex("^\\W*(.{1,16}?)[이가은는]?(?:따라오기|뒤.{0,2}아오기)[를을]?(시작|해제)");
		public string TakeFollowed()
		{
			lock(m_sync){
				string	r	= m_followed;
				m_followed	= null;
				return r;
			}
		}
		static public string ParseFollowed(string line)
		{
			line	= line.Replace(" ", "");
			if(line.IndexOf(':') >= 0)	return null;
			System.Text.RegularExpressions.Match	m	= FOLLOWED_RE.Match(line);
			return m.Success? ((m.Groups[2].Value == "시작")? "+": "-") + m.Groups[1].Value: null;
		}
		static public string ParseFollow(string line)
		{
			line	= line.Replace(" ", "");
			if(line.IndexOf(':') >= 0)	return null;		// 다른 사람의 말
			System.Text.RegularExpressions.Match	m	= FOLLOW_RE.Match(line);
			if(m.Success)	return m.Groups[1].Value;
			return FOLLOW_END_RE.IsMatch(line)? "": null;
		}
		/*-------------------------------------------------------------------------
		 전투(사용자 요청 2026-12-31. 실제 게임 화면으로 확인한 글과 그림)
		   시작 "발바리아 해적의 강습입니다!", 끝 "전투에서 퇴각합니다." → "모든 선박이 전장을 떠났습니다."
		 전투 중에는 작은 지도가 지형과 측량 좌표 대신 빈 바다와 전장의 노란 경계선으로 바뀐다. 직접 건 전투의 글은
		 아직 보지 못했으므로 이 선으로도 안다(IsBattleMap)
		---------------------------------------------------------------------------*/
		static private readonly System.Text.RegularExpressions.Regex	RAID_RE	= new System.Text.RegularExpressions.Regex("^\\W*(.{1,20}?)의?강습입니다");
		private readonly gvo_sea_reader	m_battle_reader	= new gvo_sea_reader();
		private string					m_battle;
		private volatile bool			m_is_battle_map;
		private int						m_battle_map_count;
		public bool IsBattleMap{	get{	return m_is_battle_map;	}}
		/// <summary>새 글이 없으면 null, 전투가 끝났으면 "", 시작했으면 상대의 이름</summary>
		public string TakeBattle()
		{
			lock(m_sync){
				string	r	= m_battle;
				m_battle	= null;
				return r;
			}
		}
		static public string ParseBattle(string line)
		{
			line	= line.Replace(" ", "");
			if(line.IndexOf(':') >= 0)	return null;		// 다른 사람의 말
			System.Text.RegularExpressions.Match	m	= RAID_RE.Match(line);
			if(m.Success)	return m.Groups[1].Value;
			return (line.IndexOf("전장을떠났") >= 0)? "": null;
		}
		// 작은 지도(1280x720 에서 1130,436 부터 142x142. 오른쪽 아래에 붙어 있다)의 경계선은 낮이나 밤이나 같은 색이다
		static public bool HasBattleMap(Bitmap full)
		{
			int	left	= full.Width - 150, top = full.Height - 284, count = 0;
			if((left < 0) || (top < 0))	return false;
			for(int y=top; y<top+142; y++){
				for(int x=left; x<left+142; x++){
					Color	c	= full.GetPixel(x, y);
					if(is_near(c, 167, 167, 16))	count++;
				}
			}
			return count >= 20;
		}
		/*-------------------------------------------------------------------------
		 예금 이자가 들어온 글(사용자 지적 2026-12-31). 글은 로그 분석(gvo_chat_base)의 "예금 이자를"과 같다.
		 실제 게임 화면으로는 아직 보지 못했다. "이자"가 든 글은 temp\found_log.txt 에도 모은다
		---------------------------------------------------------------------------*/
		private readonly gvo_sea_reader	m_interest_reader	= new gvo_sea_reader();
		private bool					m_is_interest;
		public bool TakeInterest()
		{
			lock(m_sync){
				bool	r	= m_is_interest;
				m_is_interest	= false;
				return r;
			}
		}
		static public bool IsInterest(string line)
		{
			return (line.IndexOf(':') < 0) && System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "예금.?이자");
		}
		private void read_battle_map(Bitmap full)
		{
			m_battle_map_count	= HasBattleMap(full)? m_battle_map_count + 1: 0;
			m_is_battle_map		= m_battle_map_count >= 2;
		}
		private void read_chat(Bitmap full)
		{
			Rectangle	area	= chat_area(full);
			if(area.Height < 40)	return;
			int	sum	= 0;
			for(int y=area.Top; y<area.Bottom; y+=3){
				for(int x=area.Left; x<area.Right; x+=3)	sum	= unchecked(sum * 31 + (full.GetPixel(x, y).ToArgb() >> 5 & 0x070707));
			}
			if(sum == m_chat_sum)	return;
			m_chat_sum	= sum;
			List<string>	lines;
			List<market_talk>	found	= ReadChat(full, m_ocr, out lines);
			read_build_chat(lines);
			foreach(string l in m_follow_reader.ReadNew(lines)){
				string	f	= ParseFollow(l);
				if(f != null)	lock(m_sync){	m_follow	= f;	}
				string	by	= ParseFollowed(l);
				if(by != null)	lock(m_sync){	m_followed	= by;	}
			}
			List<string>	talkers	= new List<string>(), news = read_new_chat(full);
			// 한 번 읽을 때 하나까지만 센다. 같은 글을 두 번 읽어 다른 퀘스트를 달성한 것으로 적는 것보다 놓치는 편이 낫다
			if(!m_chat_rows.WasFirst && news.Exists(IsQuestDone))	System.Threading.Interlocked.Increment(ref m_quest_done);
			foreach(string l in news){
				if(l.IndexOf("다음목표", StringComparison.Ordinal) >= 0)	talkers.Add(QUEST_TARGET + l);		// 켤 때 떠 있던 글이어도 된다. 거기까지는 이미 끝냈다
				if(m_chat_rows.WasFirst){
					// 켤 때 이미 떠 있던 글. 대화를 마친 뒤에 켰으면 이 글만 남아 있다(사용자 지적 2027-01-01)
					if(IsQuestInfoAll(l) && !talkers.Contains(QUEST_INFO_OLD))	talkers.Add(QUEST_INFO_OLD);
					continue;
				}
				if(IsQuestInfo(l))	talkers.Add(QUEST_INFO);
				if(IsQuestInfoAll(l))	talkers.Add(QUEST_INFO_ALL);
				// "학자 : …". 한 번 말을 걸어 여러 줄이 나와도 한 번으로 센다
				int	at	= l.IndexOf(':');
				if((at >= 2) && (at <= 14) && !talkers.Contains(l.Substring(0, at)))	talkers.Add(l.Substring(0, at));
			}
			if(talkers.Count > 0)	lock(m_sync){	m_talkers.AddRange(talkers);	}
			Point	told;
			if(!m_chat_rows.WasFirst && gvo_field_spots.ParseTold(String.Join("", news.ToArray()), out told))	lock(m_sync){	m_told = told;	m_has_told = true;	}
			if(!m_chat_rows.WasFirst && news.Exists(IsSurveyed))	m_survey_wait	= Environment.TickCount | 1;
			if(!m_chat_rows.WasFirst)	foreach(string l in news){
				if(IsSurveyMark(l))			m_mark_tick	= Environment.TickCount | 1;
				else if(IsSurveyOk(l))		m_mark_tick	= 0;
			}
			foreach(string l in news){
				if(m_chat_rows.WasFirst)	break;
				// 내 퀘스트 창을 본 뒤에 나온 "포기" 글이면 포기한 것이다
				if(IsQuestGivenUp(l) && (m_own_quest != "") && (unchecked(Environment.TickCount - m_own_seen) < QUEST_CHAT_WAIT))	give_up();
				if(!IsQuestTaken(l))	continue;
				if((m_quest_seen == 0) || (unchecked(Environment.TickCount - m_quest_seen) > QUEST_CHAT_WAIT))	continue;
				m_quest_guess		= 0;
				// 받은 뒤에 연 다른 의뢰 창이 같은 화면에 찍혔으면 그 앞에 보던 것을 받은 것이다
				add_taken(m_is_office_new? m_office_before: m_office);
			}
			foreach(string l in m_interest_reader.ReadNew(lines)){
				if(!m_interest_reader.WasFirst && IsInterest(l))	lock(m_sync){	m_is_interest	= true;	}
			}
			foreach(string l in m_battle_reader.ReadNew(lines)){
				string	b	= m_battle_reader.WasFirst? null: ParseBattle(l);
				if(b != null)	lock(m_sync){	m_battle	= b;	}
			}
			if(m_lib.setting.read_sea && (SeaNames != null)){
				List<gvo_sea_reader.change>	seas	= m_sea_reader.Read(lines, SeaNames);
				lock(m_sync){	m_sea_changes.AddRange(seas);	}
			}
			if(m_lib.setting.read_state){
				// 발견·조사 때 나오는 글을 모은다. 말한 사람이 있는 줄(이름 : 말)은 뺀다
				foreach(string l in m_found_reader.ReadNew(lines)){
					if((l.IndexOf(':') >= 0) || !FOUND_RE.IsMatch(l))	continue;
					lock(m_sync){	m_found_lines.Add(l);	}
				}
			}
			foreach(market_talk t in found){
				// 같은 말은 채팅 창에 오래 남는다. 10분 안에는 다시 알리지 않는다
				string		key	= t.category + "/" + t.word;
				DateTime	last;
				if(m_talk_last.TryGetValue(key, out last) && ((DateTime.Now - last).TotalMinutes < 10))	continue;
				m_talk_last[key]	= DateTime.Now;
				lock(m_sync){	m_talks.Add(t);	}
			}
		}
		/*-------------------------------------------------------------------------
		 조선(사용자 요청 2026-12-26. 화면은 사용자가 준 캡처 7장으로 정했다)
		 조선 창(커스텀 조선)의 오른쪽 아래에 "필요한 건조일수  N일"이 단계마다 나오고,
		 첫 단계의 오른쪽 위에 "바사(소형)"처럼 배 종류가 나온다. 이것을 기억해 둔다.
		 마지막에 확인을 누르면 채팅 창에 "<배 이름>의 건조를 주문했습니다."가 나온다(배 이름은 사용자가 지은 것).
		 그때 기억해 둔 종류·일수로 조선 카운터를 시작한다.
		 배를 받으면 "<종류>'<이름>'의 진수가 무사히 끝났습니다"가 나온다. 그때 끝낸다.
		---------------------------------------------------------------------------*/
		public class build_event
		{
			public bool		is_start;		// true 주문, false 진수(받음)
			public string	ship_type	= "";	// 배 종류(읽지 못했으면 "")
			public string	ship_name	= "";	// 사용자가 지은 이름
			public int		days;				// 필요한 건조일수(읽지 못했으면 0)
		}
		private List<build_event>	m_build_events	= new List<build_event>();
		private string				m_build_type	= "";
		private int					m_build_days;
		private DateTime			m_build_seen	= DateTime.MinValue;	// 조선 창에서 일수를 마지막으로 읽은 때
		private string				m_build_done_key	= null;				// 처리한 진수 글
		private bool				m_build_chat_ready;						// 처음 읽은 채팅(이미 떠 있던 글)은 넘긴다
		static private readonly System.Text.RegularExpressions.Regex	BUILD_DAYS_RE	= new System.Text.RegularExpressions.Regex(@"건\s*조\s*일\s*수\D{0,6}(\d{1,3})\s*일");
		static private readonly System.Text.RegularExpressions.Regex	BUILD_TYPE_RE	= new System.Text.RegularExpressions.Regex(@"([가-힣][가-힣A-Za-z0-9· ]{0,18}?)\s*[\(（]\s*(소형|중형|대형)\s*[\)）]");
		static private readonly System.Text.RegularExpressions.Regex	BUILD_ORDER_RE	= new System.Text.RegularExpressions.Regex(@"^(.{1,24}?)\s*의\s*건조를\s*주문");
		static private readonly System.Text.RegularExpressions.Regex	BUILD_DONE_RE	= new System.Text.RegularExpressions.Regex(@"진수가\s*무사히");
		public List<build_event> TakeBuildEvents()
		{
			lock(m_sync){
				List<build_event>	r	= m_build_events;
				m_build_events	= new List<build_event>();
				return r;
			}
		}
		// 조선 창이 나오는 자리(화면 가운데에서 오른쪽). 창 크기에 따라 자리가 달라 넉넉히 잡는다
		static public bool ReadBuildWindow(Bitmap full, WinOcr ocr, out string ship_type, out int days)
		{
			ship_type	= "";
			days		= 0;
			Rectangle	area	= Rectangle.Intersect(new Rectangle(full.Width * 40 / 100, full.Height * 12 / 100, full.Width * 52 / 100, full.Height * 70 / 100),
													  new Rectangle(0, 0, full.Width, full.Height));
			if((area.Width < 100) || (area.Height < 100))	return false;
			using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb))
			using(Bitmap big = WinOcr.Enlarge(crop, 2, 40)){
				foreach(WinOcr.Line l in ocr.Read(big)){
					System.Text.RegularExpressions.Match	m	= BUILD_DAYS_RE.Match(l.text);
					if(m.Success)	int.TryParse(m.Groups[1].Value, out days);
					if(ship_type == ""){
						m	= BUILD_TYPE_RE.Match(l.text);
						if(m.Success)	ship_type	= m.Groups[1].Value.Trim();
					}
				}
			}
			return days > 0;
		}
		private int	m_build_tick;
		public volatile bool	AtSea;		// 측량 좌표가 읽히고 있다(메인 창이 넣는다)
		private void read_build_window(Bitmap full)
		{
			if(!m_lib.setting.read_build)	return;
			if(AtSea)	return;		// 조선소는 도시 안에 있다. 바다에서는 넓은 범위의 글자 인식을 돌리지 않는다
			// 화면의 넓은 범위를 읽으므로 두 번에 한 번만 한다
			if((++m_build_tick & 1) != 0)	return;
			string	type;
			int		days;
			if(!ReadBuildWindow(full, m_ocr, out type, out days))	return;
			// 배 종류는 첫 단계에만 나온다. 뒤 단계에서는 앞에서 읽은 것을 둔다(오래된 것은 버린다)
			if((DateTime.Now - m_build_seen).TotalMinutes > 5)	m_build_type	= "";
			if(type != "")	m_build_type	= type;
			m_build_days	= days;
			// 조선 창을 새로 보기 시작했으면 그때의 채팅을 기준으로 삼는다
			if((DateTime.Now - m_build_seen).TotalMinutes > 3)	m_build_sig_at_seen	= m_build_sig;
			m_build_seen	= DateTime.Now;
		}
		// 채팅 창에는 지난 글이 남고, 사용자가 올려 보거나 탭을 바꾸면 더 옛 글이 다시 보인다.
		// 그래서 "맨 아래 글이 주문인가"만으로 정하지 않는다(리뷰 지적 2026-12-26):
		//  - 주문: 조선 창을 본 뒤에 조선 글이 달라졌을 때만(조선 창을 다시 열어 보기만 한 것으로 옛 주문이 되살아나지 않게)
		//  - 진수: 주문할 때 이미 보이던 진수 글이 아니거나, 그 주문 글 아래에 있을 때만
		private string				m_build_sig			= "";		// 채팅 창에 보이는 조선 글 전체
		private string				m_build_sig_at_seen	= null;		// 조선 창을 보기 시작했을 때의 것
		private List<string>		m_build_old_done	= new List<string>();	// 주문할 때 이미 보이던 진수 글
		private void read_build_chat(List<string> lines)
		{
			if(!m_lib.setting.read_build)	return;
			string	last	= null;
			bool	is_order	= false;
			string	name	= "";
			int		order_index	= -1, done_index	= -1, index	= 0;
			List<string>	dones	= new List<string>();
			System.Text.StringBuilder	sig	= new System.Text.StringBuilder();
			foreach(string l in lines){
				index++;
				System.Text.RegularExpressions.Match	m	= BUILD_ORDER_RE.Match(l.Trim());
				if(m.Success){
					last		= l;
					is_order	= true;
					name		= m.Groups[1].Value.Trim();
					order_index	= index;
					sig.Append(l.Replace(" ", "")).Append('\n');
				}else if(BUILD_DONE_RE.IsMatch(l)){
					last		= l;
					is_order	= false;
					done_index	= index;
					dones.Add(l.Replace(" ", ""));
					sig.Append(l.Replace(" ", "")).Append('\n');
				}
			}
			bool	is_ready	= m_build_chat_ready;
			m_build_chat_ready	= true;
			m_build_sig			= sig.ToString();
			if(!is_ready){
				// 켰을 때 이미 떠 있던 글
				m_build_sig_at_seen	= m_build_sig;
				foreach(string d in dones)	m_build_old_done.Add(d);
				if(dones.Count > 0)	m_build_done_key	= dones[dones.Count - 1];
				return;
			}
			if(last == null)	return;
			if(is_order){
				// 조금 전에 조선 창에서 일수를 읽었고, 그 뒤에 조선 글이 달라졌을 때만 주문으로 본다
				if((DateTime.Now - m_build_seen).TotalMinutes > 3)	return;
				if(m_build_sig == m_build_sig_at_seen)	return;
				build_event	e	= new build_event();
				e.is_start		= true;
				e.ship_type		= m_build_type;
				e.ship_name		= name;
				e.days			= m_build_days;
				m_build_seen	= DateTime.MinValue;
				m_build_type	= "";
				m_build_sig_at_seen	= m_build_sig;
				m_build_done_key	= null;
				m_build_old_done.Clear();
				foreach(string d in dones)	m_build_old_done.Add(d);
				lock(m_sync){	m_build_events.Add(e);	}
			}else{
				string	key	= last.Replace(" ", "");
				if(key == m_build_done_key)	return;
				// 주문 전부터 보이던 진수 글이 (올려 보기 등으로) 다시 맨 아래에 온 것은 끝이 아니다
				if(m_build_old_done.Contains(key) && !((order_index >= 0) && (order_index < done_index)))	return;
				m_build_done_key	= key;
				build_event	e	= new build_event();
				e.is_start		= false;
				lock(m_sync){	m_build_events.Add(e);	}
			}
		}
		public List<trade_row> TakeTradeRows()
		{
			lock(m_sync){
				if(m_trade_rows.Count == 0)	return null;
				List<trade_row>	r	= m_trade_rows[0];
				m_trade_rows.RemoveAt(0);
				return r;
			}
		}
		/*-------------------------------------------------------------------------
		 교역소 주인의 "희귀 교역 물품 정보" 창(사용자 요청 2026-12-31). 이름은 없고 분류와 설명만 있어서,
		 설명을 아이템 자료의 설명과 견줘 이름을 찾는다
		---------------------------------------------------------------------------*/
		public class rare_goods
		{
			public string	type = "", text = "";
			public pixel_map	picture;
		}
		private rare_goods	m_rare;
		private bool		m_is_rare_open;
		public rare_goods TakeRare()
		{
			lock(m_sync){
				rare_goods	r	= m_rare;
				m_rare	= null;
				return r;
			}
		}
		/*-------------------------------------------------------------------------
		 의뢰 중개인의 "퀘스트의뢰" 창에서 고른 퀘스트(사용자 요청 2026-12-31). 이름과 의뢰 내용을 읽는다.
		 어느 퀘스트인지는 앱의 자료와 견줘 정한다(gvtrademap_cs_form.read_quest)
		---------------------------------------------------------------------------*/
		public class quest_text
		{
			public string	name = "", office = "", body = "";		// 빈칸 없이 이어 붙인 글
			public bool		is_own;								// 받은 퀘스트를 보는 창에서 읽었다
		}
		private quest_text	m_quest;
		private readonly List<string>	m_own_seen_list	= new List<string>();		// 내 퀘스트 창에서 본 것들. 쪽을 빨리 넘겨도 빠뜨리지 않게 모은다
		public List<string> TakeOwnQuests()
		{
			lock(m_sync){
				List<string>	r	= new List<string>(m_own_seen_list);
				m_own_seen_list.Clear();
				return r;
			}
		}
		public string[]		QuestNames{	get;	set;	}		// 자료의 퀘스트 이름. 메인 창이 넣는다
		private int			m_quest_sum;
		public quest_text TakeQuest()
		{
			lock(m_sync){
				quest_text	r	= m_quest;
				m_quest	= null;
				return r;
			}
		}
		// 중개인의 의뢰 창에서 마지막으로 본 퀘스트와 그 앞의 것. 수주는 이 이름과 함께 넘긴다: 메인 창이 마지막에 본 퀘스트로 알면
		// 받자마자 다른 퀘스트나 내 퀘스트 창을 열었을 때 그것이 받은 것으로 적힌다(2027-01-01)
		private quest_text	m_office, m_office_before, m_office_guess;
		private bool		m_is_office_new;		// 이번 화면에서 새로 읽었다
		private readonly List<quest_text>	m_taken	= new List<quest_text>();
		private void add_taken(quest_text q)
		{
			if(q == null)	return;
			lock(m_sync){	if(!m_taken.Contains(q))	m_taken.Add(q);	}
		}
		private void read_quest(Bitmap full)
		{
			m_is_office_new	= false;
			if(!m_is_big_window){
				// 창이 닫혔다. 마지막으로 커서가 올라가 있던 단추가 "확인"이면 받은 것이다
				if(m_is_quest_open && !m_is_own_quest && (m_quest_button == 1)){	m_quest_guess	= Environment.TickCount | 1;	m_office_guess	= m_office;	}
				if(m_is_quest_open && (m_quest_button == 3))	m_give_up_guess	= Environment.TickCount | 1;
				if((m_give_up_guess != 0) && (unchecked(Environment.TickCount - m_give_up_guess) > QUEST_GUESS_WAIT)){	m_give_up_guess	= 0;	lock(m_sync){	m_give_up_hint	= m_own_quest;	}	}
				if((m_quest_guess != 0) && (unchecked(Environment.TickCount - m_quest_guess) > QUEST_GUESS_WAIT)){
					m_quest_guess		= 0;
					add_taken(m_office_guess);
				}
				m_is_quest_open	= m_is_own_quest	= false;
				m_quest_button	= 0;
				m_quest_sum		= 0;
				return;
			}
			// 이름 목록이 준비되기 전에 본 화면을 기억하면, 켤 때 떠 있던 창을 다시 읽지 않는다
			if(QuestNames == null)	return;
			m_quest_size	= full.Size;
			if(m_is_own_quest)			m_own_seen		= Environment.TickCount;
			else if(m_is_quest_open)	m_quest_seen	= Environment.TickCount | 1;
			// 이름 줄의 그림이 그대로면 다시 읽지 않는다
			int	sum	= 1, cx = full.Width / 2, cy = full.Height / 2;
			for(int y=cy-224; y<cy-206; y+=2)	for(int x=cx-186-OWN_SHIFT; x<cx+60; x+=2)	sum	= unchecked(sum * 31 + ((full.GetPixel(x, y).GetBrightness() > 0.75f)? 1: 0));
			if(sum == m_quest_sum){
				if(m_is_own_quest)	read_progress(full);
				return;
			}
			m_quest_sum	= sum;
			quest_text	q	= ReadQuest(full, m_ocr, QuestNames);
			string		own	= (q == null)? ReadOwnQuest(full, QuestNames): null;
			if(own != null){
				q			= new quest_text();
				q.name		= own;
				q.is_own	= true;
				m_own_quest	= own;
				m_progress_key	= "";
				read_progress(full);
				if(!IsAchieved(full))	lock(m_sync){	if(!m_own_seen_list.Contains(own))	m_own_seen_list.Add(own);	}
				m_own_seen	= Environment.TickCount;
				m_give_up_guess	= 0;		// 다시 열었다. 포기하지 않았다
			}
			else if(m_is_own_quest && (m_quest_button == 3))	m_give_up_guess	= Environment.TickCount | 1;		// 확인을 묻는 창이 그 위에 떴을 수 있다
			if((q != null) && !q.is_own){	m_office_before	= m_office;	m_office	= q;	m_is_office_new	= true;	}
			m_is_own_quest	= own != null;
			m_is_quest_open	= q != null;
			m_quest_button	= 0;		// 다른 퀘스트로 넘겼다. 커서는 다시 움직일 때 본다
			if(m_is_quest_open)	m_quest_guess	= 0;		// 다시 골랐다
			if(q != null)	lock(m_sync){	m_quest	= q;	}
		}
		/*-------------------------------------------------------------------------
		 퀘스트를 받았는가(사용자 요청 2027-01-01: 확인을 눌러 받은 것만 항해 계획에 넣는다)
		 의뢰 창을 닫은 뒤 채팅에 나오는 글로 안다(실제 화면으로 확인 2027-01-01): "의뢰 중개인 : 그럼 부탁하네", "크로노 퀘스트를 받았습니다."
		 함께 다니는 사람이 받으면 "홍이는 퀘스트를 의뢰 받았습니다."가 나오므로 이것은 뺀다.
		 다른 글이 나오는 퀘스트가 있을 수 있어, 4초 안에 글을 못 보면 창이 닫히기 직전에 커서가 "확인"과 "이전" 가운데 어디에 마지막으로 있었는지로 안다.
		 단추의 자리는 1280x720 의 화면에서 쟀고 창과 함께 가운데에 붙는다. 누른 것을 보는 것은 아니므로
		 "확인" 위에 커서를 둔 채 Esc 로 닫으면 받은 것으로 안다
		---------------------------------------------------------------------------*/
		private volatile bool	m_is_quest_open;
		private volatile int	m_quest_button;		// 0 모름, 1 확인, 2 이전
		private int				m_quest_seen, m_quest_guess;		// 의뢰 창을 마지막으로 본 때, 커서로 받았다고 짐작한 때(0 없음)
		private const int		QUEST_GUESS_WAIT = 4000, QUEST_CHAT_WAIT = 20000;
		// 퀘스트를 달성했다(사용자의 화면으로 확인 2027-01-01): "퀘스트를 달성했습니다."
		static public bool IsQuestDone(string line)
		{
			return (line.IndexOf(':') < 0) && System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "^.{0,4}를.?달성했습니다") && (line.IndexOf("스트", StringComparison.Ordinal) >= 0);
		}
		// 퀘스트의 정보를 얻었다(실제 화면으로 확인 2027-01-01): "퀘스트 정보를 입수했습니다.", "필요한 정보가 갖추어졌습니다. 퀘스트 화면을 확인해 주십시오."
		// 함께 다니는 사람의 것은 "치이는 퀘스트 정보를 …"이므로 뺀다. 말한 사람의 목록(TakeTalkers)에 나온 순서대로 함께 넣는다
		public const string		QUEST_INFO = "!정보", QUEST_INFO_ALL = "!모두", QUEST_INFO_OLD = "!전에모두", QUEST_TARGET = "!목표";
		static public bool IsQuestInfo(string line){	return System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "^.{0,2}스트정보를.{1,8}니다");	}		// "입수했"은 "입수들졌"으로도 읽힌다(2027-01-01)
		static public bool IsQuestInfoAll(string line){	return System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "^.{0,2}한정보가갖");	}
		private readonly gvo_chat_rows	m_chat_rows	= new gvo_chat_rows();
		private const string	INFO_TEXT	= "퀘스트 정보를 입수했습니다.";
		// 채팅에 새로 나온 줄(빈칸은 뺀다). 새 줄인지는 그림으로 가리고, 정보를 입수한 글도 그림으로 센다(글자 인식은 나머지에만 쓴다)
		private List<string> read_new_chat(Bitmap full){	return ReadNewChat(full, m_chat_rows, m_ocr);	}
		static public List<string> ReadNewChat(Bitmap full, gvo_chat_rows rows, WinOcr ocr)
		{
			List<string>	res	= new List<string>();
			int				n	= rows.Read(full);
			if(n == 0)	return res;
			using(Bitmap crop = full.Clone(gvo_chat_rows.Area(full, n), PixelFormat.Format32bppArgb))
			using(Bitmap big = WinOcr.Enlarge(crop, 3, 40)){
				foreach(WinOcr.Line l in ocr.Read(big))	if(l.text.Trim() != "")	res.Add(l.text.Replace(" ", ""));
			}
			int		left	= gvo_chat_rows.Count(full, n, INFO_TEXT);
			foreach(string l in res)	if(IsQuestInfo(l))	left--;
			for(; left>0; left--)	res.Add(INFO_TEXT.Replace(" ", ""));
			return res;
		}
		// 표식에서 목표까지의 거리(미터. 동·남이 +)를 알리는 글을 새로 보았다
		private Point			m_told;
		private bool			m_has_told;
		public bool TakeTold(out Point move)
		{
			lock(m_sync){
				move	= m_told;
				bool	r	= m_has_told;
				m_has_told	= false;
				return r;
			}
		}
		/*-------------------------------------------------------------------------
		 육지조사(사용자 요청 2027-01-01)
		 입항허가 창의 "조사"를 누르면 나오는 "육지 조사" 창에서 필드, 조사 항목, 고른 항목의 필수 여부와 진행도, 지도 완성도를 읽는다.
		 완성도는 "지금/상한"이고 필수 행동을 하면 상한이 오른다(게임의 안내문). 창을 닫을 때 한꺼번에 낸다.
		 마친 필드에 들어가면 채팅에 "조사 완료한 육지가 있어 측량 지도에서 오브젝트를 선택하면 자동으로 이동…"이 나온다
		---------------------------------------------------------------------------*/
		public class land_survey
		{
			public string		field	= "";
			public int			now = -1, cap = -1;		// 지도 완성도와 그 상한(%)
			public List<string>	items	= new List<string>();
			public Dictionary<string, string>	progress	= new Dictionary<string, string>();		// 항목(빈칸 없이) → "필수 0/1"
			public bool IsDone{	get{	return now >= 100;	}}
		}
		public volatile string[]	SurveyNames;		// 육지조사의 필드 이름
		private land_survey		m_land, m_land_done;
		private int				m_land_sum;
		private string			m_surveyed	= "";
		static public bool IsSurveyed(string line){	return System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "^조사완료한.{0,3}지가있어");	}
		// 면적의 조사(사용자의 화면으로 확인 2027-01-01): "육지 조사를 위해 육지에 표시했습니다!", "함대 대원의 조사로 육지에 표시가 생겼습니다!",
		// "약 197ac 정도 면적이 모자라 조사에 실패했습니다!", 조사 항목 하나를 마치면 "지도 작성 조사 행동을 달성했습니다!"
		static public bool IsSurveyOk(string line){	return System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "조사행동을달성");	}
		static public bool IsSurveyMark(string line){	return System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "지에표시[했가]|면적이모자라");	}
		private volatile int	m_mark_tick;
		public bool IsMarking{	get{	return (m_mark_tick != 0) && (unchecked(Environment.TickCount - m_mark_tick) < 300000);	}}
		/// <summary>조사를 마친 필드의 이름. 없으면 ""</summary>
		public string TakeSurveyed(){	lock(m_sync){	string	r	= m_surveyed;	m_surveyed	= "";	return r;	}}
		public land_survey TakeLandSurvey()
		{
			lock(m_sync){
				land_survey	r	= m_land_done;
				m_land_done	= null;
				return r;
			}
		}
		private void read_land_survey(Bitmap full)
		{
			if(!m_is_big_window || (SurveyNames == null)){
				if((m_land != null) && !m_is_big_window){
					lock(m_sync)	m_land_done	= m_land;
					m_land		= null;
					m_land_sum	= 0;
				}
				return;
			}
			int	sum	= 1, cx = full.Width / 2, cy = full.Height / 2;
			for(int y=cy-240; y<cy+96; y+=3)	for(int x=cx-240; x<cx+304; x+=3)	sum	= unchecked(sum * 31 + ((full.GetPixel(x, y).GetBrightness() > 0.8f)? 1: 0));
			if(sum == m_land_sum)	return;
			m_land_sum	= sum;
			land_survey	r	= ReadLandSurvey(full, m_ocr, SurveyNames);
			if(r == null)	return;
			if((m_land != null) && (m_land.field == r.field))	foreach(KeyValuePair<string, string> p in m_land.progress)	if(!r.progress.ContainsKey(p.Key))	r.progress[p.Key]	= p.Value;
			if((m_land != null) && (m_land.field == r.field) && (r.now < 0)){	r.now	= m_land.now;	r.cap	= m_land.cap;	}
			m_land	= r;
		}
		// 그 창이 아니면 null
		static public land_survey ReadLandSurvey(Bitmap full, WinOcr ocr, string[] names)
		{
			int	cx	= full.Width / 2, cy = full.Height / 2;
			if((cx < 320) || (cy < 250) || !gvo_text_match.FindDarkText(full, new Rectangle(cx + 80, cy - 240, 110, 32), "조사 항목"))	return null;
			land_survey	r	= new land_survey();
			int		best	= 0;		// "베이루트"가 아니라 "베이루트 북쪽"을
			foreach(string n in names){
				int	w	= gvo_text_match.RenderGame(n).width;
				if((w > best) && gvo_text_match.FindDarkText(full, new Rectangle(cx - 185 - w / 2 - 8, cy - 240, w + 16, 32), n)){	best	= w;	r.field	= n;	}
			}
			if(r.field == "")	return null;
			foreach(string l in read_lines(full, ocr, new Rectangle(cx - 42, cy - 197, 340, 145)))	if(l.Length >= 5)	r.items.Add(l);
			// 숫자는 그림으로 읽는다(글자 인식은 "0/1"을 놓친다). 고른 항목은 청록 줄이고 줄의 간격은 28 픽셀이다
			int		x, y;
			string	p	= read_ratio(full, new Rectangle(cx - 42, cy - 2, 350, 74), "진행도"), m = read_ratio(full, new Rectangle(cx - 42, cy + 50, 350, 50), "지도 완성도");
			if(m != ""){
				string[]	t	= m.Split('/');
				int.TryParse(t[0], out r.now);
				int.TryParse(t[1], out r.cap);
			}
			for(int k=0; (k < r.items.Count) && (p != ""); k++){
				x	= cx + 220;
				y	= cy - 182 + k * 28;
				Color	c	= full.GetPixel(x, y);
				if((c.G - c.R < 60) || (c.B - c.R < 50))	continue;
				Point	at;
				r.progress[r.items[k]]	= (gvo_text_match.FindText(full, new Rectangle(cx - 42, cy, 110, 60), "필수 행동", out at)? "필수 ": "") + p;
			}
			return r;
		}
		// 이름표와 같은 줄의 오른쪽 끝에 붙은 "0/1", "0/10%". 못 읽으면 ""
		static private string read_ratio(Bitmap full, Rectangle area, string label)
		{
			Point	at;
			if(!gvo_text_match.FindText(full, area, label, out at))	return "";
			for(int dx=0; dx<8; dx++){
				string	t	= "";
				for(int x=at.X+gvo_text_match.RenderGame(label).width+20+dx; x+8<=area.Right; x+=8){
					string	c	= gvo_text_match.ReadCells(full, new Point(x, at.Y), 1, "0123456789/% ");
					t	+= (c == "")? " ": c;
				}
				t	= t.Trim();
				System.Text.RegularExpressions.Match	m	= System.Text.RegularExpressions.Regex.Match(t, "(?<![0-9?/])\\d+/\\d+");		// 뒤에는 "%"나 창의 테두리가 온다
				if(m.Success)	return m.Value;
			}
			return "";
		}
		static private List<string> read_lines(Bitmap full, WinOcr ocr, Rectangle area)
		{
			List<string>	r	= new List<string>();
			using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb))
			using(Bitmap big = WinOcr.Enlarge(crop, 3, 40))
				foreach(WinOcr.Line l in ocr.Read(big))	if(l.text.Trim() != "")	r.Add(l.text.Replace(" ", ""));
			return r;
		}
		private int		m_quest_done;		// 아직 꺼내지 않은 달성의 수. 이름이 가려져 기다리는 동안 둘을 보고하기도 한다
		private readonly List<string>	m_talkers	= new List<string>();		// 채팅에 말을 남긴 사람. 말을 건 횟수를 센다
		public int TakeQuestDone(){	return System.Threading.Interlocked.Exchange(ref m_quest_done, 0);	}
		public List<string> TakeTalkers()
		{
			lock(m_sync){
				List<string>	r	= new List<string>(m_talkers);
				m_talkers.Clear();
				return r;
			}
		}
		static public bool IsQuestTaken(string line)
		{
			line	= line.Replace(" ", "");
			if(System.Text.RegularExpressions.Regex.IsMatch(line, "중개인.{0,2}그럼부탁하네"))	return true;
			return (line.IndexOf(':') < 0) && (line.IndexOf("의뢰", StringComparison.Ordinal) < 0) && System.Text.RegularExpressions.Regex.IsMatch(line, "퀘스트를.?받았습니다");
		}
		/*-------------------------------------------------------------------------
		 내 퀘스트 창(받은 퀘스트를 보는 창. 사용자 요청 2027-01-01: 의뢰 포기도 인식)
		 의뢰 중개인의 창과 거의 같지만 왼쪽에 그림 칸이 있어 글자가 52 픽셀 왼쪽이고, 단추가 "의뢰포기"와 "이전"이다.
		 단추의 글자는 가장자리가 부드러워 그림으로 맞지 않으므로 단추의 너비로 가린다("확인"보다 27 픽셀 왼쪽까지 뻗는다).
		 포기한 것은 채팅의 글로 알고(글 전체는 아직 보지 못해 "퀘스트"나 "의뢰"와 "포기"가 함께 있는 줄로 본다),
		 글을 못 보면 포기로 적지 않는다. 창이 닫히기 직전에 커서가 "의뢰포기" 위에 마지막으로 있었으면 직접 표시하는 법만 알린다
		 (커서가 지나가기만 해도 계획에서 빠졌다, 2027-01-01). 잘못 읽었어도 내 퀘스트 창에서 그 퀘스트가 다시 보이면 메인 창이 계획에 되돌린다
		---------------------------------------------------------------------------*/
		private volatile bool	m_is_own_quest;
		private string			m_own_quest	= "", m_given_up, m_give_up_hint;		// 내 퀘스트 창에서 마지막으로 본 것, 포기한 것
		private int				m_own_seen, m_give_up_guess;
		private const int		OWN_SHIFT	= 52;
		private void give_up()
		{
			m_give_up_guess	= 0;
			lock(m_sync){	m_given_up	= m_own_quest;	}
			m_own_quest		= "";
		}
		public string TakeGivenUp()
		{
			lock(m_sync){
				string	r	= m_given_up;
				m_given_up	= null;
				return r;
			}
		}
		/// <summary>포기했을지도 모르는 퀘스트. 글을 보지 못해 알 수 없다</summary>
		public string TakeGiveUpHint(){	lock(m_sync){	string	r	= m_give_up_hint;	m_give_up_hint	= null;	return r;	}}
		static public bool IsQuestGivenUp(string line)
		{
			if(System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "^[^「」]{1,14}[은는이가](「|퀘스트|의[뢰회])"))	return false;		// 함께 다니는 사람의 것
			return (line.IndexOf(':') < 0) && System.Text.RegularExpressions.Regex.IsMatch(line.Replace(" ", ""), "(스트|의[뢰회]).{0,4}포기(했|하였)");
		}
		// 내 퀘스트 창에 보이는 퀘스트의 이름. 그 창이 아니거나 자료에 없는 이름이면 null
		static public string ReadOwnQuest(Bitmap full, string[] names)
		{
			int	cx	= full.Width / 2, cy = full.Height / 2, count = 0;
			if((names == null) || (cx < 290) || (cy < 224))	return null;
			for(int y=cy+119; y<cy+133; y++)	for(int x=cx+208; x<cx+226; x++)	if(full.GetPixel(x, y).G > 130)	count++;
			if(count < 60)	return null;		// 중개인의 창은 0 이다
			// 실제 게임 창 둘에서 재니(2027-01-01) 이름의 첫 점이 (405, 138)이었다. 견주는 쪽은 준 자리에서 오른쪽·아래로 2 픽셀까지만
			// 찾으므로 한 점씩 왼쪽·위에서 시작한다. 앞서 사용자의 화면 그림으로 잰 자리(4 픽셀 오른쪽)로는 하나도 읽지 못했다
			foreach(int x in new int[]{ cx - 237, cx - 233 }){
				string	n	= gvo_text_match.MatchAt(full, new Point(x, cy - 223), names);
				if(n != null)	return n;
			}
			return null;
		}
		/*-------------------------------------------------------------------------
		 내 퀘스트 창의 진행(사용자 요청 2027-01-01). "진행" 탭의 "입수 정보"에 얻은 정보마다 48x48 의 칸이 하나씩 있고
		 (말풍선은 대화, 책은 열람), 모두 얻으면 화살표 끝에 느낌표 쪽지가 나온다. 달성하면 오른쪽 위에 "퀘스트달성!!"이 뜬다.
		 실제 게임 창 둘(대화 4번)과 사용자의 화면(대화 1번 + 열람 3번, 달성)에서 쟀다. 덜 모은 화면은 아직 보지 못해, 밝은 그림이 든 칸만 센다
		---------------------------------------------------------------------------*/
		public class quest_progress
		{
			public string	name	= "";
			public int		count;					// 얻은 정보의 수
			public bool		is_all, is_done;		// 모두 얻었다, 달성했다
		}
		private readonly List<quest_progress>	m_progress	= new List<quest_progress>();		// 쪽을 빨리 넘겨도 빠뜨리지 않게 퀘스트마다 마지막 것
		private string			m_progress_key	= "";
		/// <summary>is_known 은 화면의 캐릭터가 누구인지 아는가. 달성은 끝낸 것으로 적으므로 알 때까지 남겨 둔다</summary>
		public List<quest_progress> TakeProgress(bool is_known)
		{
			lock(m_sync){
				List<quest_progress>	r	= m_progress.FindAll(delegate(quest_progress p){	return is_known || !p.is_done;	});
				m_progress.RemoveAll(delegate(quest_progress p){	return r.Contains(p);	});
				return r;
			}
		}
		private void read_progress(Bitmap full)
		{
			quest_progress	p	= ReadProgress(full);
			if(p == null)	return;
			p.name	= m_own_quest;
			string	key	= p.name + "/" + p.count.ToString() + p.is_all.ToString() + p.is_done.ToString();
			if((p.name == "") || (key == m_progress_key))	return;
			m_progress_key	= key;
			lock(m_sync){
				m_progress.RemoveAll(delegate(quest_progress o){	return o.name == p.name;	});
				m_progress.Add(p);
			}
		}
		static public bool IsAchieved(Bitmap full)
		{
			int	cx	= full.Width / 2, cy = full.Height / 2, count = 0;
			for(int y=cy-220; y<cy-198; y++)	for(int x=cx+228; x<cx+332; x++){
				Color	c	= full.GetPixel(x, y);
				if((c.B > 220) && (c.B - c.R > 70) && (c.G > 130))	count++;
			}
			return count > 150;
		}
		// 내 퀘스트 창인 것을 알고 부른다. 진행 탭도 달성한 것도 아니면 null
		static public quest_progress ReadProgress(Bitmap full)
		{
			int				cx	= full.Width / 2, cy = full.Height / 2;
			quest_progress	p	= new quest_progress();
			p.is_done	= IsAchieved(full);
			if(!gvo_text_match.FindDarkText(full, new Rectangle(cx - 236, cy - 170, 90, 28), "입수 정보"))	return p.is_done? p: null;
			for(int i=0; i<9; i++){
				int	x0	= cx - 224 + i % 3 * 56, y0 = cy - 135 + i / 3 * 56, edge = 0, light = 0;
				for(int x=x0; x<x0+48; x++)	{
					// 고른 칸은 흰 테두리가 굵은 청록으로 바뀐다. 그것을 빼고 세어 두 번 들은 것을 한 번으로 알았다(2027-01-01)
					Color	c	= full.GetPixel(x, y0);
					if(is_light(c, 140) || ((c.G > 130) && (c.B > 110) && (c.G - c.R > 30)))	edge++;
				}
				for(int y=y0+3; y<y0+45; y++)	for(int x=x0+3; x<x0+45; x++)	if(is_light(full.GetPixel(x, y), 130))	light++;
				if((edge < 36) || (light < 250))	break;
				p.count++;
			}
			int		red	= 0;
			for(int y=cy-135; y<cy+28; y++)	for(int x=cx-6; x<cx+42; x++){
				Color	c	= full.GetPixel(x, y);
				if((c.R > 190) && (c.G < 100) && (c.B < 80))	red++;
			}
			p.is_all	= (p.count > 0) && (red > 40);
			return p;
		}
		static private bool is_light(Color c, int over){	return Math.Min(c.R, Math.Min(c.G, c.B)) > over;	}
		private Size			m_quest_size;
		public List<quest_text> TakeQuestTaken()
		{
			lock(m_sync){
				List<quest_text>	r	= new List<quest_text>(m_taken);
				m_taken.Clear();
				return r;
			}
		}
		// 메인 루프가 매 프레임 부른다. area 는 화면에 보이는 게임 화면의 자리
		public bool IsQuestOpen{	get{	return m_is_quest_open;	}}
		public void WatchQuestButton(Point cursor, Rectangle area)
		{
			Size	size	= m_quest_size;
			if(!m_is_quest_open || !area.Contains(cursor) || (size.Width == 0))	return;
			int		b		= QuestButtonAt(new Point((cursor.X - area.X) * size.Width / area.Width, (cursor.Y - area.Y) * size.Height / area.Height), size, m_is_own_quest);
			if(b != 0)	m_quest_button	= b;
		}
		// 1 확인, 2 이전, 3 의뢰포기(내 퀘스트 창)
		static public int QuestButtonAt(Point p, Size size, bool is_own = false)
		{
			int	x	= p.X - size.Width / 2, y	= p.Y - size.Height / 2;
			if((y < 114) || (y > 142))	return 0;
			if(is_own)	return ((x >= 200) && (x <= 285))? 3: ((x >= 286) && (x <= 342))? 2: 0;
			return ((x >= 228) && (x <= 285))? 1: ((x >= 286) && (x <= 342))? 2: 0;
		}
		// 그 창이 아니면 null. 창은 화면 가운데에 뜬다
		static public quest_text ReadQuest(Bitmap full, WinOcr ocr, string[] names = null)
		{
			int	cx	= full.Width / 2, cy = full.Height / 2;
			// 글자 인식은 뒤에 비치는 그림에 따라 "의회소"로 읽어 2P 의 창을 놓쳤다(2027-01-01). 게임 글꼴의 그림으로 견준다
			if(!gvo_text_match.FindDarkText(full, new Rectangle(cx - 200, cy - 172, 150, 32), "퀘스트 의뢰소"))	return null;
			quest_text	q	= new quest_text();
			q.name		= ((names != null)? gvo_text_match.MatchAt(full, new Point(cx + (-184), cy + (-221)), names): null) ?? read_text(full, new Rectangle(cx - 188, cy - 228, 330, 26), ocr);
			q.office	= read_text(full, new Rectangle(cx - 184, cy - 146, 260, 24), ocr);
			q.body		= read_text(full, new Rectangle(cx - 180, cy - 86, 264, 160), ocr);
			return ((q.name.Length >= 2) || (q.body.Length >= 8))? q: null;
		}
		/*-------------------------------------------------------------------------
		 내 발견물 목록 창(사용자 요청 2026-12-31). 지금 보이는 열 줄의 이름을 읽는다. 목록을 굴리면 이어서 읽는다
		 이름은 게임 글꼴로 그려 견주고, 자료에 없는 이름은 버린다. 창이 떠 있는 동안에는 자주 본다(굴리면 금방 지나간다)
		---------------------------------------------------------------------------*/
		private const int		DISCOVERY_ROWS	= 10;
		private volatile bool	m_is_discovery_open;
		private int				m_discovery_sum;
		private List<game_details.discovery>	m_discovery	= new List<game_details.discovery>();
		public List<game_details.discovery> TakeDiscoveries(string name)
		{
			lock(m_sync){
				// 적을 캐릭터가 지금 화면의 캐릭터인지 꺼내는 순간에 본다(다시 접속한 직후에 앞 캐릭터에게 적히지 않게)
				if(m_is_name_old || (m_char_name != name))	return null;
				if(m_discovery.Count == 0)	return null;
				List<game_details.discovery>	r	= m_discovery;
				m_discovery	= new List<game_details.discovery>();
				return r;
			}
		}
		private void read_discoveries(Bitmap full)
		{
			m_is_discovery_open	= m_is_big_window && IsDiscoveryWindow(full);
			if(!m_is_discovery_open){	m_discovery_sum	= 0;	return;	}
			int	sum	= 1, cx = full.Width / 2, cy = full.Height / 2;
			for(int y=cy-136; y<cy+64; y+=3)	for(int x=cx-318; x<cx-80; x+=2)	sum	= unchecked(sum * 31 + ((full.GetPixel(x, y).GetBrightness() > 0.8f)? 1: 0));
			if(sum == m_discovery_sum)	return;
			m_discovery_sum	= sum;
			List<game_details.discovery>	list	= ReadDiscoveries(full);
			lock(m_sync)	m_discovery.AddRange(list);
		}
		static public bool IsDiscoveryWindow(Bitmap full){	return gvo_text_match.FindDarkText(full, new Rectangle(136, 8, 200, 26), "발견물의 리스트입니다.");	}
		// 어긋나도 되는 점은 글자의 점의 1/40 까지. 게임 글꼴로 그린 그림과 실제 화면이 점까지 같으므로 좁혀도 읽히고,
		// 넓으면 자료에 없는 발견물이 한 글자만 다른 이름(말라가와 말라카)으로 적힌다
		private const int	DISCOVERY_PART	= 40;
		private const int	LIST_INTERVAL	= 100;
		private const int	DISCOVERY_FONT	= 14, DISCOVERY_TOP = 2;		// 글자의 높이, 가지런할 때 줄의 위에서 글자까지
		static public List<game_details.discovery> ReadDiscoveries(Bitmap full)
		{
			int			cx		= full.Width / 2, cy = full.Height / 2;
			List<game_details.discovery>	all	= game_details.GetDiscoveries(), r = new List<game_details.discovery>();
			// 왼쪽 위의 분류("사적"). 자료의 분류 이름과 다르면 모든 이름에서 찾는다
			List<string>	kinds	= new List<string>(), names = new List<string>();
			foreach(game_details.discovery d in all)	if(!kinds.Contains(d.kind))	kinds.Add(d.kind);
			string		kind	= gvo_text_match.MatchLine(full, new Point(cx - 314, cy - 194), 200, kinds);
			foreach(game_details.discovery d in all)	if((kind == null) || (d.kind == kind))	names.Add(d.name);
			// 끌어서 굴리면 줄이 어긋나고 맨 위와 맨 아래가 잘린다. 온전히 보이는 줄만 읽는다
			int		top	= gvo_text_match.FindRowTop(full, new Rectangle(cx - 318, cy - 134, 256, DISCOVERY_ROWS * 20), 20, DISCOVERY_FONT);
			if(top < 0)	return r;
			for(int y=(top > 20 - DISCOVERY_TOP)? top - 20: top; y+DISCOVERY_FONT<=DISCOVERY_ROWS*20+1; y+=20){
				if(y < -1)	continue;
				string	n	= gvo_text_match.MatchLine(full, new Point(cx - 318, cy - 134 + y - DISCOVERY_TOP), 256, names, DISCOVERY_PART);
				if(n == null)	continue;
				List<game_details.discovery>	same	= all.FindAll(delegate(game_details.discovery d){	return (d.name == n) && ((kind == null) || (d.kind == kind));	});
				if(same.Count == 1)	r.Add(same[0]);		// 같은 이름이 둘이면 분류를 알 때만
			}
			return r;
		}
		/*-------------------------------------------------------------------------
		 소유물품·보관함 창에서 고른 보물지도(사용자 요청 2027-01-02). 하나씩 누르면 이어서 읽는다
		---------------------------------------------------------------------------*/
		private volatile bool	m_is_treasure_open;		// 고른 것이 보물지도다
		private int				m_treasure_sum;
		private List<gvo_treasure_reader.item>	m_treasure	= new List<gvo_treasure_reader.item>();
		public bool IsTreasureOpen{	get{	return m_is_treasure_open && m_is_big_window;	}}
		public List<gvo_treasure_reader.item> TakeTreasures(string name)
		{
			lock(m_sync){
				if(m_is_name_old || (m_char_name != name) || (m_treasure.Count == 0))	return null;
				List<gvo_treasure_reader.item>	r	= m_treasure;
				m_treasure	= new List<gvo_treasure_reader.item>();
				return r;
			}
		}
		private void read_treasure(Bitmap full)
		{
			if(!m_is_big_window){	m_is_treasure_open	= false;	m_treasure_sum	= 0;	return;	}
			int	sum	= gvo_treasure_reader.Sum(full);
			if(sum == m_treasure_sum)	return;
			m_treasure_sum	= sum;
			gvo_treasure_reader.item	r	= gvo_treasure_reader.Read(full);
			m_is_treasure_open	= r != null;
			if(r != null)	lock(m_sync)	m_treasure.Add(r);
		}
		private void read_rare(Bitmap full)
		{
			if(!m_is_big_window){	m_is_rare_open	= false;	return;	}
			if(m_is_rare_open)	return;
			rare_goods	r	= ReadRare(full, m_ocr);
			if(r == null)	return;
			m_is_rare_open	= true;
			foreach(Rectangle b in gvo_icon_reader.FindBoxes(full))	if(Math.Abs(b.Left - (full.Width / 2 - 166)) <= 12)	r.picture	= gvo_icon_reader.Cut(full, b);
			lock(m_sync){	m_rare	= r;	}
		}
		// 창은 화면 가운데에 뜬다. "분류" 글자의 자리로 나머지를 잡는다. 그 창이 아니면 null
		static public rare_goods ReadRare(Bitmap full, WinOcr ocr)
		{
			Point	at;
			if(!gvo_text_match.FindText(full, new Rectangle(full.Width / 2 - 100, full.Height / 2 - 130, 80, 70), "분류", out at))	return null;
			if(read_text(full, new Rectangle(at.X - 90, at.Y - 32, 340, 24), ocr).IndexOf("희귀교역", StringComparison.Ordinal) < 0)	return null;
			rare_goods	r	= new rare_goods();
			r.type	= read_text(full, new Rectangle(at.X + 34, at.Y - 4, 120, 24), ocr);
			r.text	= read_text(full, new Rectangle(at.X - 24, at.Y + 28, 246, 64), ocr);
			return (r.text.Length >= 4)? r: null;
		}
		// 빈칸 없이 이어 붙인 글
		static private string read_text(Bitmap full, Rectangle area, WinOcr ocr)
		{
			area	= Rectangle.Intersect(area, new Rectangle(0, 0, full.Width, full.Height));
			if((area.Width < 10) || (area.Height < 10))	return "";
			string	t	= "";
			using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb))
			using(Bitmap big = WinOcr.Enlarge(crop, 3, 40)){
				foreach(WinOcr.Line l in ocr.Read(big))	t	+= l.text.Replace(" ", "");
			}
			return t;
		}
		static private string only_letters(string s)
		{
			System.Text.StringBuilder	r	= new System.Text.StringBuilder();
			foreach(char c in s)	if(Char.IsLetterOrDigit(c))	r.Append(c);
			return r.ToString();
		}
		/// <summary>설명이 가장 비슷한 것의 번호. 화면에는 앞의 세 줄만 보인다. 뚜렷하지 않으면 -1</summary>
		static public int MatchDocument(string text, IList<string> docs)
		{
			text	= only_letters(text);
			int		best	= -1;
			double	min		= 1, second	= 1;
			for(int i=0; i<docs.Count; i++){
				string	d	= only_letters(docs[i]);
				if((d.Length < 4) || (d.Length < text.Length * 0.7))	continue;
				if(d.Length > text.Length)	d	= d.Substring(0, text.Length);
				int[]	row	= new int[d.Length + 1];
				for(int x=0; x<=d.Length; x++)	row[x]	= x;
				for(int y=1; y<=text.Length; y++){
					int	diag	= row[0];
					row[0]	= y;
					for(int x=1; x<=d.Length; x++){
						int	v	= Math.Min(Math.Min(row[x], row[x - 1]) + 1, diag + ((text[y - 1] == d[x - 1])? 0: 1));
						diag	= row[x];
						row[x]	= v;
					}
				}
				double	e	= row[d.Length] / (double)Math.Max(1, text.Length);
				if(e < min){	second	= min;	min	= e;	best	= i;	}
				else if(e < second)	second	= e;
			}
			return ((min <= 0.35) && (second - min >= 0.1))? best: -1;
		}

		private volatile bool	m_is_trade_open;		// 교역 창의 줄을 읽었다(그동안 자주 본다)
		/// <summary>교역소의 창(구입·매각·시세)이 떠 있고 줄을 읽었다</summary>
		public bool IsTradeOpen{	get{	return m_is_trade_open && m_is_big_window;	}}
		// 한 화면을 읽는 데 1초쯤 걸려 굴리는 동안의 화면을 놓친다. 달라진 화면을 모아 두고 뒤에서 차례로 읽는다
		private const int				TRADE_SHOTS		= 5;
		private readonly List<Bitmap>	m_trade_shots	= new List<Bitmap>();
		private readonly AutoResetEvent	m_trade_wake	= new AutoResetEvent(false);
		private Thread					m_trade_thread;
		private void trade_proc()
		{
			WinOcr	ocr	= new WinOcr("ko");
			while(WaitHandle.WaitAny(new WaitHandle[]{ m_exit, m_trade_wake }) != 0){
				while(!m_exit.WaitOne(0)){
					Bitmap	shot;
					lock(m_trade_shots){	shot	= (m_trade_shots.Count > 0)? m_trade_shots[0]: null;	}
					if(shot == null)	break;
					try{
						read_trade_shot(shot, ocr);
					}catch(Exception ex){
						s_trade_status	= "시세 읽기 실패: " + ex.Message;
					}
					lock(m_trade_shots){	m_trade_shots.RemoveAt(0);	}		// 읽는 동안에도 자리를 차지한다
					shot.Dispose();
				}
			}
		}
		private void read_trade_shot(Bitmap full, WinOcr ocr)
		{
			List<trade_row>	rows	= ReadTradeRows(full, ocr);
			if(rows.Count <= 0){
				m_is_trade_open	= false;
				s_trade_status	= "시세 화살표를 찾았지만 가격을 읽지 못함 (" + DateTime.Now.ToString("HH:mm:ss") + ")";
				return;
			}
			m_is_trade_open	= true;
			lock(m_sync){	m_trade_rows.Add(rows);	}
			// 줄과 그림은 같은 화면에서 읽는다
			if(AllItemNames != null) foreach(KeyValuePair<string, Rectangle> kv in FindRowBoxes(gvo_icon_reader.FindBoxes(full), rows))	SavePicture(kv.Key, gvo_icon_reader.Cut(full, kv.Value));
		}
		private void read_trade(Bitmap full)
		{
			List<int>		trends	= new List<int>();
			List<Rectangle>	arrows	= FindArrows(full, trends);
			if((arrows.Count < 1) || (arrows.Count > 12)){
				m_is_trade_open	= false;
				m_trade_key	= "";
				return;
			}
			// 화살표의 자리와 이름·가격 글자의 그림이 같으면 다시 읽지 않는다. 비치는 배경은 움직이므로 밝은 점만 본다
			System.Text.StringBuilder	key	= new System.Text.StringBuilder();
			for(int k=0; k<arrows.Count; k++){
				Rectangle	a	= arrows[k];
				int			sum	= 0;
				for(int x=a.Left-150; x<a.Left-10; x+=2){
					for(int y=a.Top-26; y<a.Top+10; y+=2){
						if((x < 0) || (y < 0) || (x >= full.Width) || (y >= full.Height))	continue;
						Color	c	= full.GetPixel(x, y);
						sum	= unchecked(sum * 31 + ((Math.Min(c.R, Math.Min(c.G, c.B)) >= 95)? 1: 0));
					}
				}
				key.Append(a.X).Append(',').Append(a.Y).Append(',').Append(trends[k]).Append(',').Append(sum).Append(';');
			}
			if(key.ToString() == m_trade_key)	return;
			lock(m_trade_shots){
				if(m_trade_shots.Count >= TRADE_SHOTS)	return;		// 밀렸다. 다음에 다시 본다(멈춘 화면은 빠지지 않는다)
				m_trade_shots.Add(full.Clone(new Rectangle(0, 0, full.Width, full.Height), PixelFormat.Format32bppArgb));
			}
			m_trade_key	= key.ToString();
			if(m_trade_thread == null){
				m_trade_thread	= new Thread(trade_proc);
				m_trade_thread.IsBackground	= true;
				m_trade_thread.Priority		= ThreadPriority.BelowNormal;
				m_trade_thread.Start();
			}
			m_trade_wake.Set();
		}
		public List<tip> TakeTips()
		{
			lock(m_sync){
				List<tip>	r	= m_tips;
				m_tips			= new List<tip>();
				return r;
			}
		}
		// 모르는 국기가 있으면 가져간다(없으면 null)
		public unknown_flag TakeUnknownFlag()
		{
			lock(m_sync){
				unknown_flag	f	= m_unknown;
				m_unknown		= null;
				return f;
			}
		}

		/*-------------------------------------------------------------------------
		 국기 그림이 어느 나라인지 기억한다(사용자가 골랐다)
		---------------------------------------------------------------------------*/
		public void LearnFlag(Bitmap image, GvoWorldInfo.Country country)
		{
			if((image == null) || (country == GvoWorldInfo.Country.Unknown))	return;
			try{
				Directory.CreateDirectory(m_flag_path);
				image.Save(Path.Combine(m_flag_path, country.ToString() + ".png"), ImageFormat.Png);
			}catch{
			}
			lock(m_sync){
				m_flags[country]	= new Bitmap(image);
				m_last_key			= "";		// 다음 읽기에서 결과를 다시 알린다
			}
		}

		/*-------------------------------------------------------------------------
		 일곱 나라가 아닌 국기로 기억한다(다시 묻지 않고 동맹국도 바꾸지 않는다)
		---------------------------------------------------------------------------*/
		public void LearnOtherFlag(Bitmap image)
		{
			if(image == null)	return;
			lock(m_sync){
				m_others.Add(new Bitmap(image));
				try{
					Directory.CreateDirectory(m_flag_path);
					int	no	= 1;		// 게임을 둘 읽을 때 같은 번호를 덮어쓰지 않게 빈 번호를 찾는다
					while(File.Exists(Path.Combine(m_flag_path, "other_" + no.ToString() + ".png")))	no++;
					image.Save(Path.Combine(m_flag_path, "other_" + no.ToString() + ".png"), ImageFormat.Png);
				}catch{
				}
			}
		}

		private void load_flags()
		{
			foreach(GvoWorldInfo.Country c in Enum.GetValues(typeof(GvoWorldInfo.Country))){
				if(c == GvoWorldInfo.Country.Unknown)	continue;
				// 사용자가 배운 것이 먼저, 없으면 함께 배포하는 기본 국기(사용자 결정 2026-12-26: 배워 둔 국기를 기본으로 넣는다)
				foreach(string dir in new string[]{ m_flag_path, def.FLAGS_PATH }){
					string	file	= Path.Combine(dir, c.ToString() + ".png");
					if(!File.Exists(file))	continue;
					try{
						using(Bitmap b = new Bitmap(file)){
							if((b.Width == FLAG_W) && (b.Height == FLAG_H))	m_flags[c]	= new Bitmap(b);
						}
					}catch{
					}
					if(m_flags.ContainsKey(c))	break;		// 읽지 못한 파일(깨짐, 크기 다름)이면 기본 국기로 넘어간다
				}
			}
			if(Directory.Exists(m_flag_path)){
				foreach(string file in Directory.GetFiles(m_flag_path, "other_*.png")){
					try{
						using(Bitmap b = new Bitmap(file)){
							if((b.Width != FLAG_W) || (b.Height != FLAG_H))	continue;
							// 아는 나라의 국기가 잘못 들어와 있으면 쓰지 않는다
							bool	is_known	= false;
							foreach(Bitmap k in m_flags.Values){
								if(Diff(b, k) < FLAG_DIFF_MAX)	is_known	= true;
							}
							if(!is_known)	m_others.Add(new Bitmap(b));
						}
					}catch{
					}
				}
			}
		}

		/*-------------------------------------------------------------------------
		 읽기 스레드
		---------------------------------------------------------------------------*/
		private void thread_proc()
		{
			int		full_at	= Environment.TickCount - INTERVAL, wait = INTERVAL;
			while(!m_exit.WaitOne(wait)){
				wait	= INTERVAL;
				if(!m_lib.setting.read_game_screen)	continue;
				try{
					int		start	= Environment.TickCount;
					// 굴리는 목록(발견물, 교역소의 구입·매각·시세)이 떠 있는 동안에는 그 목록만 0.1초마다 읽고(사용자 요청 2027-01-01: 굴리면 금방 지나간다)
					// 나머지는 종전 주기로 읽는다
					if((m_is_discovery_open || m_is_trade_open || m_is_treasure_open) && (unchecked(start - full_at) < INTERVAL)){
						using(Bitmap full = capture_window()){
							if((full != null) && m_is_discovery_open)	read_discoveries(full);
							if((full != null) && m_is_treasure_open)	read_treasure(full);
							if((full != null) && m_is_trade_open)		read_trade(full);
						}
					}else{
						read_once();
						full_at	= Environment.TickCount;
					}
					if(m_is_discovery_open || m_is_trade_open || m_is_treasure_open)	wait	= Math.Max(20, LIST_INTERVAL - unchecked(Environment.TickCount - start));
					else if(m_is_quest_open)	wait	= 300;
				}catch(Exception ex){
					set_status("읽기 실패: " + ex.Message);
				}
			}
		}
		private void set_status(string s)
		{
			s_status	= s + " (" + DateTime.Now.ToString("HH:mm:ss") + ")";
			lock(m_sync){	m_status	= s;	}
		}

		private bool	m_line_has;
		private int		m_line_sum;
		private result	m_line_result;
		private int		m_line_flag_x	= -1;
		static private result copy_result(result r)
		{
			result	c		= new result();
			c.city			= r.city;
			c.is_in_town	= r.is_in_town;
			c.is_plain		= r.is_plain;
			return c;
		}
		/*-------------------------------------------------------------------------
		 캐릭터 이름(국기 오른쪽의 흰 글자). 큰 창이 열리면 이 줄이 가려지므로 마지막에 읽은 이름을 둔다
		---------------------------------------------------------------------------*/
		static private readonly Rectangle	NAME_AREA	= new Rectangle(41, 48, 170, 21);
		private string		m_char_name	= "", m_char_last	= "";
		private int			m_char_sum, m_char_wait	= Environment.TickCount;
		public volatile string[]	KnownNames	= new string[0];		// 먼저 맞춰 볼 이름
		// 로그인 화면을 지나온 뒤 아직 이름을 다시 읽지 못했다. CharName 은 앞에 접속한 캐릭터의 것일 수 있다
		private volatile bool	m_is_name_old;
		private volatile int	m_char_new;			// 이름 자리의 글자가 바뀐 때(0 이면 그대로)
		// 캐릭터를 바꾸는 동안에는 이름·국기·도시가 따로 바뀐다. 셋을 같은 동안 확인해 모두 확실해지면 한꺼번에 반영한다(사용자 요청 2027-01-01)
		private const int	SURE_WAIT	= 3000;		// 이만큼 이어서 같아야 받는다
		private const int	SURE_MAX	= 8000;		// 국기를 모르거나 가려졌으면 이만큼만 기다리고 이름과 도시만 받는다
		private int			m_char_last_tick, m_char_last_count;		// m_char_last 를 처음 읽은 때와 읽은 횟수
		private GvoWorldInfo.Country	m_country_last	= GvoWorldInfo.Country.Unknown;
		private string		m_city_last	= "";
		private int			m_country_tick, m_city_tick;
		// 누구인지 아직 확정하지 못했다. 이름이 큰 창에 가려진 것일 수도 있어 못 읽는 동안은 5초만 기다린다
		public bool IsNamePending{	get{
			int		t	= m_char_new, l = m_login_tick, now = Environment.TickCount;
			if((t != 0) && (unchecked(now - t) < (m_is_char_found? 15000: 5000)))	return true;
			return m_is_name_old && (l != 0) && (unchecked(now - l) < 60000);		// 로그인 화면을 지나온 뒤 이름을 다시 읽기 전
		}}
		private volatile bool	m_is_char_found;		// 새 이름을 읽어 확인하는 중
		private bool		m_is_char_ready;		// 새 이름이 충분히 이어졌다
		private bool is_same_for(int tick, int ms){	return unchecked(Environment.TickCount - tick) >= ms;	}
		// 이번에 읽은 도시와 국가가 얼마나 이어졌는지 본다. 확실하지 않은 국가는 넘기지 않는다
		private void settle(result r)
		{
			int	now	= Environment.TickCount;
			if(r.city != m_city_last){	m_city_last	= r.city;	m_city_tick	= now;	}
			if(r.has_my_country && (r.my_country != m_country_last)){	m_country_last	= r.my_country;	m_country_tick	= now;	}
			bool	is_country	= r.has_my_country && is_same_for(m_country_tick, SURE_WAIT);
			if(r.has_my_country && !is_country){	r.has_my_country	= false;	r.my_country	= GvoWorldInfo.Country.Unknown;	}
			if(!m_is_char_ready)	return;
			if(!(is_country && is_same_for(m_city_tick, SURE_WAIT)) && !is_same_for(m_char_last_tick, SURE_MAX))	return;
			// 모두 확실하다
			m_char_sum	= m_char_ready_sum;
			lock(m_sync){
				if(m_char_last != m_char_name){
					m_cross	= -1;
					m_cross_last	= -1;
					m_cross_count	= 0;
				}
				m_char_name	= m_char_last;
				m_last_key	= "";		// 이번 도시·국가를 새 캐릭터의 것으로 다시 알린다
				m_result	= null;
			}
			m_is_char_ready	= false;
			m_is_settled	= true;		// 결과를 넣은 뒤에 기다림을 푼다
		}
		private bool		m_is_settled;
		private int			m_char_ready_sum;
		private void end_settle()
		{
			if(!m_is_settled)	return;
			m_is_settled	= false;
			m_is_char_found	= false;
			m_is_name_old	= false;
			m_char_new		= 0;
		}
		public string CharName{		get{	lock(m_sync){	return m_char_name;	}}}
		/*-------------------------------------------------------------------------
		 크로스 서버: 머리 위 국기의 왼쪽 위에 하늘색 별이 있다(사용자 설명·실제 화면으로 확인 2026-12-31)
		 1 별이 있다, 0 없다, -1 이름이 보이지 않는다
		---------------------------------------------------------------------------*/
		static public int ReadCross(Bitmap full, string name)
		{
			Point	at;
			if((name == "") || !gvo_text_match.FindOwnName(full, new Rectangle(full.Width / 2 - 160, 60, 320, full.Height - 220), name, out at))	return -1;
			gvo_text_match.glyphs	g	= gvo_text_match.RenderGame(name);
			int	count	= 0;
			for(int y=at.Y+g.top-5; y<at.Y+g.top+8; y++){
				for(int x=at.X+g.left-31; x<at.X+g.left-15; x++){
					if((x < 0) || (y < 0))	continue;
					Color	c	= full.GetPixel(x, y);
					if((c.B >= 220) && (c.G >= 170) && (c.G - c.R >= 60))	count++;
				}
			}
			return (count >= 8)? 1: 0;
		}
		private int			m_cross	= -1, m_cross_last	= -1, m_cross_count, m_cross_tick;
		public int Cross{	get{	lock(m_sync){	return m_cross;	}}}
		/*-------------------------------------------------------------------------
		 로그인 화면을 지나왔다: 같은 캐릭터라도 서버가 달라졌을 수 있다. 앞 접속의 별을 그대로 두면
		 목록에서 읽은 서버를 원래 서버로 되돌리고, 새 별은 30초 뒤에야 받는다(사용자 지적 2026-12-31).
		 별을 다시 읽을 때까지(1분까지) 메인 창이 서버마다 다른 자료를 받지 않는다
		---------------------------------------------------------------------------*/
		private volatile int	m_login_tick;
		public bool IsCrossPending{	get{	int t = m_login_tick;	return (t != 0) && (Cross < 0) && (unchecked(Environment.TickCount - t) < 60000);	}}
		/// <summary>앞 캐릭터의 것이거나 누구의 것인지 모르는 퀘스트·조사의 일을 버린다. 남기면 다음 캐릭터에게 적힌다(2027-01-01)</summary>
		public void DropPersonal()
		{
			TakeQuestDone();
			lock(m_sync){
				m_given_up	= m_give_up_hint	= null;
				m_surveyed	= "";
				m_land_done	= null;
				m_has_told	= false;
				m_taken.Clear();
				m_talkers.Clear();
				m_own_seen_list.Clear();
				m_progress.Clear();
				m_discovery.Clear();
				m_treasure.Clear();
			}
		}
		private void reset_cross()
		{
			m_login_tick	= Environment.TickCount | 1;
			m_is_name_old	= true;
			m_char_last		= "";
			m_is_char_found	= m_is_char_ready	= false;
			m_char_sum		= 0;		// 같은 글자라도 다시 확인한다
			m_cross_last	= -1;
			m_cross_count	= 0;
			m_cross_tick	= Environment.TickCount - 60000;
			lock(m_sync){	m_cross	= -1;	m_discovery.Clear();	}		// 다른 캐릭터로 들어올 수 있다
			m_sea_reader.Reset();
			m_found_reader.Reset();
			m_follow_reader.Reset();
			m_chat_rows.Reset();
			m_quest_guess		= m_quest_seen	= m_give_up_guess = 0;
			m_own_quest			= "";
			m_office			= m_office_before	= m_office_guess	= null;
			m_survey_wait		= m_mark_tick	= 0;
			m_land				= null;
			DropPersonal();
			m_battle_reader.Reset();
			m_interest_reader.Reset();
		}
		private void read_cross(Bitmap full)
		{
			if(unchecked(Environment.TickCount - m_cross_tick) < ((Cross < 0)? 2000: 10000))	return;
			m_cross_tick	= Environment.TickCount;
			int		r	= ReadCross(full, CharName);
			if(r < 0)	return;
			// 가려진 것일 수도 있어 세 번 이어서 같을 때만 쓴다
			m_cross_count	= (r == m_cross_last)? m_cross_count + 1: 1;
			m_cross_last	= r;
			if(m_cross_count >= 3)	lock(m_sync){	m_cross	= r;	}
		}
		private void read_name(Bitmap full)
		{
			Rectangle	a	= NAME_AREA;
			if((full.Width < a.Right) || (full.Height < a.Bottom))	return;
			int	sum	= 0;
			for(int y=a.Top; y<a.Bottom; y++){
				for(int x=a.Left; x<a.Right; x++){
					Color	c	= full.GetPixel(x, y);
					sum	= unchecked(sum * 31 + ((Math.Min(c.R, Math.Min(c.G, c.B)) >= PURE_WHITE)? 1: 0));
				}
			}
			if(sum == m_char_sum){	m_char_new	= 0;	m_is_char_found	= m_is_char_ready	= false;	return;	}		// 글자가 그대로다
			if(m_char_new == 0)	m_char_new	= Environment.TickCount | 1;
			// 창에 가려졌거나 뒤의 그림이 움직이는 동안에는 글자 인식을 되풀이하지 않는다
			if(unchecked(Environment.TickCount - m_char_wait) < 0)	return;
			string	name	= ReadName(full, m_ocr, KnownNames);
			m_is_char_ready	= false;
			if(name == null){	m_char_last	= "";	m_is_char_found	= false;	m_char_wait	= Environment.TickCount + 1500;	return;	}
			// 아는 이름 그대로면 바로 받는다(걸으면 뒤의 그림이 바뀌어 자주 다시 읽는다)
			if((name == CharName) && !m_is_name_old){	m_char_last	= name;	m_is_char_found	= false;	m_char_sum	= sum;	m_char_new	= 0;	return;	}
			// 다른 이름이 되었거나 막 들어왔다. 국가와 도시도 이때부터 함께 센다(settle)
			if((name != m_char_last) || !m_is_char_found){
				m_char_last			= name;
				m_char_last_tick	= m_country_tick	= m_city_tick	= Environment.TickCount;
				m_char_last_count	= 1;
				m_is_char_found		= true;
				return;
			}
			m_char_last_count++;
			m_is_char_ready		= (m_char_last_count >= 3) && is_same_for(m_char_last_tick, SURE_WAIT);
			m_char_ready_sum	= sum;
		}
		// 읽지 못하면 null. known 에 없는 이름은 글자 인식으로 읽고, 같은 글꼴로 그려 맞는지 확인한다
		static public string ReadName(Bitmap full, WinOcr ocr, string[] known)
		{
			// 밝은 벽 앞에서는 벽도 글자로 보인다(리스본, 2027-01-01). 새하얀 점만 남긴 그림으로 먼저 읽는다
			using(Bitmap b = get_pure(full, new Rectangle(NAME_AREA.X, NAME_AREA.Y, NAME_AREA.Width + 16, NAME_AREA.Height))){
				string	n	= ReadName(b, new Rectangle(0, 0, NAME_AREA.Width, NAME_AREA.Height), ocr, known);
				if(n != null)	return n;
			}
			return ReadName(full, NAME_AREA, ocr, known);
		}
		private const int	PURE_WHITE	= 245;		// 게임의 흰 글자는 255 다
		static private Bitmap get_pure(Bitmap full, Rectangle r)
		{
			Bitmap	b	= new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
			for(int y=0; y<r.Height; y++)	for(int x=0; x<r.Width; x++){
				if((r.X + x >= full.Width) || (r.Y + y >= full.Height)){	b.SetPixel(x, y, Color.Black);	continue;	}
				Color	c	= full.GetPixel(r.X + x, r.Y + y);
				b.SetPixel(x, y, (Math.Min(c.R, Math.Min(c.G, c.B)) >= PURE_WHITE)? Color.White: Color.Black);
			}
			return b;
		}
		/*-------------------------------------------------------------------------
		 글자 인식이 도시 이름 줄을 못 읽었을 때("알렉산드리아 항구") 게임 글꼴의 그림으로 맞춘다. 줄은 늘 같은 자리에 있다.
		 뒤에 글자가 더 있으면("나폴리 근교", "리스본 (동맹국") 받지 않는다
		---------------------------------------------------------------------------*/
		static public result MatchCityLine(Bitmap full, string[] city_names)
		{
			foreach(string tail in new string[]{ " 항구", "" }){
				string[]	names	= Array.ConvertAll<string, string>(city_names, delegate(string s){	return s + tail;	});
				string		n		= gvo_text_match.MatchAt(full, CITY_AT, names);
				if(n == null)	continue;
				int	x0	= CITY_AT.X, count = 0;
				foreach(char c in n)	x0	+= (c < 0x100)? 8: 16;
				for(int x=x0+2; (x<x0+24) && (x<full.Width); x++)	for(int y=CITY_AT.Y; y<CITY_AT.Y+16; y++){
					Color	c	= full.GetPixel(x, y);
					if(Math.Min(c.R, Math.Min(c.G, c.B)) >= PURE_WHITE)	count++;
				}
				if(count >= 6)	continue;
				result	r		= new result();
				r.city			= n.Substring(0, n.Length - tail.Length);
				r.is_in_town	= r.is_plain	= tail == "";
				return r;
			}
			return null;
		}
		static private readonly Point	CITY_AT	= new Point(34, 9), FIELD_AT = new Point(8, 7);
		static public string ReadName(Bitmap full, Rectangle NAME_AREA, WinOcr ocr, string[] known)
		{
			string	n	= gvo_text_match.MatchText(full, NAME_AREA, known);
			// 획 하나가 다른 이름(콩이, 콤이)이 명단에 있어도 화면의 글자로 고쳐진다
			if((n != null) && is_whole_name(full, NAME_AREA, n))	return gvo_text_match.FixHangul(full, NAME_AREA, n);
			using(Bitmap mask = new Bitmap(NAME_AREA.Width, NAME_AREA.Height, PixelFormat.Format32bppArgb)){
				for(int y=0; y<mask.Height; y++){
					for(int x=0; x<mask.Width; x++){
						Color	c	= full.GetPixel(NAME_AREA.X + x, NAME_AREA.Y + y);
						mask.SetPixel(x, y, (Math.Min(c.R, Math.Min(c.G, c.B)) >= 235)? Color.Black: Color.White);
					}
				}
				foreach(int scale in new int[]{ 3, 4, 2 }){
					using(Bitmap big = WinOcr.Enlarge(mask, scale, 12)){
						foreach(WinOcr.Line l in ocr.Read(big)){
							string	t	= l.text.Replace(" ", "");
							if((t.Length >= 1) && (t.Length <= 16) && is_whole_name(full, NAME_AREA, t))	return gvo_text_match.FixHangul(full, NAME_AREA, t);
						}
					}
				}
			}
			return null;
		}
		// 그린 이름이 화면과 맞고 그 오른쪽에 이어지는 글자가 없는가("홍이" 와 "홍이다" 를 가린다)
		static private bool is_whole_name(Bitmap full, Rectangle NAME_AREA, string name)
		{
			Point	at;
			if(!gvo_text_match.FindText(full, NAME_AREA, name, out at))	return false;
			gvo_text_match.glyphs	g	= gvo_text_match.RenderGame(name);
			int	x0	= at.X + g.left + g.width + 1, count	= 0;
			for(int x=x0; (x<x0+14) && (x<full.Width); x++){
				for(int y=at.Y+g.top; y<at.Y+g.top+g.height; y++){
					Color	c	= full.GetPixel(x, y);
					if(Math.Min(c.R, Math.Min(c.G, c.B)) > 200)	count++;
				}
			}
			return count < 6;
		}

		/*-------------------------------------------------------------------------
		 로그인할 때의 월드·캐릭터 목록(gvo_login_reader)
		---------------------------------------------------------------------------*/
		public class login_info
		{
			public GvoWorldInfo.Server			world	= GvoWorldInfo.Server.Unknown;
			public List<gvo_login_reader.row>	rows	= new List<gvo_login_reader.row>();
		}
		// 게임의 "서버 정보" 창(gvo_world_reader)
		private gvo_world_reader.info	m_world;
		private string					m_world_key	= "";
		public gvo_world_reader.info TakeWorld()
		{
			lock(m_sync){
				gvo_world_reader.info	r	= m_world;
				m_world	= null;
				return r;
			}
		}
		private void read_world(Bitmap full)
		{
			if(!m_is_big_window){	m_world_key	= "";	return;	}
			gvo_world_reader.info	i	= gvo_world_reader.Read(full);
			if((i == null) || (i.Key == m_world_key))	return;
			m_world_key	= i.Key;
			lock(m_sync){	m_world	= i;	}
		}
		private login_info				m_login;
		private GvoWorldInfo.Server		m_login_world	= GvoWorldInfo.Server.Unknown;
		private int						m_login_sum;
		public login_info TakeLogin()
		{
			lock(m_sync){
				login_info	r	= m_login;
				m_login	= null;
				return r;
			}
		}
		private bool read_login(Bitmap full)
		{
			Rectangle	sel	= gvo_login_reader.FindSelected(full);
			bool		is_world	= gvo_login_reader.IsWorld(sel);
			if(!is_world && !gvo_login_reader.IsChars(sel))	return false;
			login_info	info	= new login_info();
			if(is_world){
				GvoWorldInfo.Server	w	= gvo_login_reader.ReadWorld(full, sel);
				if(w == GvoWorldInfo.Server.Unknown)	return false;
				reset_cross();			// 게임의 다른 창에도 초록 줄이 있어, 글까지 읽힌 때만 로그인 화면으로 본다
				m_login_world	= w;
				m_login_sum		= 0;
				info.world		= w;
			}else{
				// 목록이 그대로면(굴리거나 다른 줄을 고르지 않으면) 다시 읽지 않는다
				int	sum	= (int)m_login_world;
				for(int y=Math.Max(0, sel.Y - 224); y<Math.Min(full.Height, sel.Bottom + 224); y+=3){
					for(int x=sel.X+56; x<sel.X+150; x+=2)	sum	= unchecked(sum * 31 + ((full.GetPixel(x, y).G > 200)? 1: 0));
				}
				if(sum == m_login_sum){	reset_cross();	return true;	}
				info.world	= m_login_world;
				info.rows	= gvo_login_reader.ReadChars(full, sel, delegate(Rectangle area){	return ReadName(full, area, m_ocr, KnownNames);	});
				if(info.rows.Count == 0)	return false;
				m_login_sum	= sum;
				reset_cross();
			}
			lock(m_sync){	m_login	= info;	}
			return true;
		}
		private volatile bool	m_is_big_window;
		public bool IsBigWindow{	get{	return m_is_big_window;	}}
		/*-------------------------------------------------------------------------
		 바다의 수평선 높이(화면 위에서의 픽셀. 못 찾았으면 0). 시점의 높낮이에 따라 달라 HUD 의 기둥을 세울 자리로 쓴다.
		 세로줄 31개에서 위아래 6줄씩의 밝기를 견줘, 열에 일곱이 같은 쪽으로 바뀌는 높이 가운데 가장 뚜렷한 곳이다.
		 줄마다 가장 크게 바뀌는 곳을 찾던 방법은 노을처럼 하늘과 바다의 밝기가 비슷하면 물결에 밀려 못 찾았고,
		 높이 270 까지만 봐서 시점을 낮추면 옛 자리에 머물렀다(사용자 지적 2027-01-01)
		---------------------------------------------------------------------------*/
		public volatile int	Horizon;
		/*-------------------------------------------------------------------------
		 수평선은 한두 픽셀 사이에서 밝기가 뚝 바뀌는 가로줄이다. 둘레의 완만한 변화(안개의 밝은 띠)를 빼고 줄마다 그 차이를 잰다.
		 밤·비에는 한 장으로는 물결과 가리기 어려워 여러 장을 겹쳐 본다: 수평선은 그 자리에 있고 물결과 비는 움직인다
		 (사용자 지적 2027-01-01: 표시가 위아래로 흔들린다. 전에는 안개의 띠를 잡아 156~213 을 오갔다. 진짜는 180)
		---------------------------------------------------------------------------*/
		public class horizon_finder
		{
			private const int	TOP = 44, BOTTOM = 470, SPAN = 9;		// 720 높이에서 찾는 범위. 시점을 낮추면 화면 가운데보다 아래로 온다
			private const float	KEEP = 0.88f, KEEP_CLEAR = 0.3f;		// 앞의 것을 남기는 비율. 뚜렷한 화면이면 바로 따라간다
			private float[]	m_sum;
			private int		m_value, m_new, m_new_count;
			/// <summary>720 높이가 아니라 그림의 픽셀. 아직 모르면 0</summary>
			public int Add(Bitmap bmp)
			{
				int		w	= bmp.Width, h = bmp.Height, y0 = h * TOP / 720, n = h * BOTTOM / 720 - y0;
				if((w < 600) || (n < SPAN * 4))	return m_value;
				List<int>	xs	= new List<int>();
				for(int x=100; x<1180; x+=4)	if((x <= 560) || (x >= 720))	xs.Add(x * w / 1280);		// 내 배가 있는 가운데는 뺀다
				int			c	= xs.Count;
				int[]		v	= new int[n * c];
				BitmapData	d	= bmp.LockBits(new Rectangle(0, y0, w, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
				try{
					byte[]	row	= new byte[w * 4];
					for(int y=0; y<n; y++){
						System.Runtime.InteropServices.Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)d.Stride * y), row, 0, row.Length);
						for(int i=0; i<c; i++){	int	k	= xs[i] * 4;	v[y * c + i]	= row[k] + row[k + 1] + row[k + 2];	}
					}
				}finally{
					bmp.UnlockBits(d);
				}
				float[]	now	= new float[n];
				bool	is_clear	= false;
				for(int y=SPAN; y<n-SPAN; y++){
					float	sum	= 0;
					int		pos = 0, neg = 0;
					for(int i=0; i<c; i++){
						int		k	= y * c + i;
						float	s	= v[k + c] - v[k - c] - (v[k - c] - v[k - 7 * c] + v[k + 7 * c] - v[k + c]) / 6f;
						if(s > 1.5f)	pos++;
						if(s < -1.5f)	neg++;
						sum	+= Math.Max(-9f, Math.Min(9f, s));
					}
					now[y]	= sum / c;
					if((Math.Abs(now[y]) > 5) && (Math.Max(pos, neg) > c * 8 / 10))	is_clear	= true;
				}
				float	keep	= is_clear? KEEP_CLEAR: KEEP;
				if((m_sum == null) || (m_sum.Length != n)){	m_sum	= new float[n];	m_value	= m_new	= m_new_count	= 0;	}
				int		best	= 0;
				for(int y=0; y<n; y++){
					m_sum[y]	= m_sum[y] * keep + now[y] * (1 - keep);
					if(Math.Abs(m_sum[y]) > Math.Abs(m_sum[best]))	best	= y;
				}
				int		at	= best + y0;
				if(Math.Abs(at - m_value) <= 4){	m_new_count	= 0;	return m_value;	}		// 조금 다른 것은 그대로 둔다
				// 지금 자리보다 뚜렷하게 나은 자리가 잇달아 나올 때만 옮긴다
				float	old	= 0;
				for(int y=Math.Max(0, m_value-y0-4); (m_value > 0) && (y<=Math.Min(n-1, m_value-y0+4)); y++)	old	= Math.Max(old, Math.Abs(m_sum[y]));
				if(Math.Abs(m_sum[best]) < old * 1.3f){	m_new_count	= 0;	return m_value;	}
				m_new_count	= (Math.Abs(at - m_new) <= 2)? m_new_count + 1: 1;
				m_new		= at;
				if(m_new_count >= (is_clear? 2: 6))	m_value	= at;
				return m_value;
			}
		}
		// 시점을 돌리면 수평선이 바로 움직이므로 다른 것을 읽는 것과 상관없이 따로 자주 찾는다(사용자 요청 2027-01-01). 못 찾는 동안에는 마지막 값
		private const int	HORIZON_INTERVAL	= 100;
		public volatile gvo_city_finder.ask	CityAsk;		// 둘레에 있는 도시. 없거나 도는 중이면 null(메인 창이 넣는다)
		private List<gvo_city_finder.seen>	m_cities;
		public List<gvo_city_finder.seen> TakeCities()
		{
			lock(m_sync){
				List<gvo_city_finder.seen>	r	= m_cities;
				m_cities	= null;
				return r;
			}
		}
		private void horizon_proc()
		{
			horizon_finder	finder	= new horizon_finder();
			int				look	= 0;
			while(!m_exit.WaitOne(HORIZON_INTERVAL)){
				if(!m_lib.setting.read_game_screen || !m_lib.setting.show_hud || !AtSea || m_is_big_window)	continue;
				try{
					using(Bitmap full = capture_window()){
						int	y	= (full == null)? 0: finder.Add(full);
						if(y > 0)	Horizon	= 360 - (full.Height / 2 - y) * 1280 / full.Width;		// HUD 는 폭에 맞춰 그린다(16:9 가 아닌 창)
						gvo_city_finder.ask	ask	= CityAsk;
						if((ask != null) && (y > 0) && (++look % 4 == 0)){		// 0.4초마다
							List<gvo_city_finder.seen>	seen	= gvo_city_finder.Look(full, y, ask);
							if(seen.Count > 0)	lock(m_sync){	m_cities	= seen;	}
						}
					}
				}catch{
				}
			}
		}
		static private bool is_near(Color c, int r, int g, int b)
		{
			return (Math.Abs(c.R - r) <= 12) && (Math.Abs(c.G - g) <= 12) && (Math.Abs(c.B - b) <= 12);
		}
		private void read_once()
		{
			if(m_ocr == null)	m_ocr	= new WinOcr("ko");
			if(!m_ocr.IsAvailable){
				set_status("글자 인식을 쓸 수 없습니다: " + m_ocr.Error);
				return;
			}
			using(Bitmap full = capture_window())
			using(Bitmap strip = (full == null)? null: full.Clone(new Rectangle(0, 0, Math.Min(STRIP_W, full.Width), STRIP_H), PixelFormat.Format32bppArgb)){
				if(strip == null){
					set_status("게임 창 없음");
					return;
				}
				// 문제를 찾을 때: temp\\reader_debug 파일이 있으면 읽은 화면을 그림으로 남긴다
				try{
					if(System.IO.File.Exists(def.SEAROUTE_PATH + "reader_debug")){
						full.Save(def.SEAROUTE_PATH + "reader_capture.png");
						System.IO.File.Delete(def.SEAROUTE_PATH + "reader_debug");
					}
				}catch{
				}
				// 게임에서 큰 창을 열면 맨 위에 하늘색 제목 줄이 생긴다(캡처 7장에서 같은 색). 그동안 HUD 를 감춘다
				m_is_big_window	= (full.Width >= 1000) && is_near(full.GetPixel(full.Width / 2, 12), 139, 176, 215) && is_near(full.GetPixel(300, 12), 155, 184, 222) && is_near(full.GetPixel(full.Width - 380, 12), 140, 176, 219);
				if(read_login(full)){	set_status("로그인 화면");	return;	}
				read_world(full);
				read_name(full);
				read_cross(full);
				read_tips(full);
				read_trade(full);
				read_rare(full);
				read_treasure(full);
				read_quest(full);
				read_land_survey(full);
				read_discoveries(full);
				read_chat(full);
				read_battle_map(full);
				read_build_window(full);
				read_nanban(full);
				read_wreck(full);
				result	r;
				using(Bitmap line = strip.Clone(new Rectangle(0, 0, strip.Width, LINE_H), PixelFormat.Format32bppArgb)){
					// 줄의 그림이 같으면 글자 인식을 다시 하지 않는다(가장 오래 걸리는 일이다)
					int	sum	= 0;
					for(int y=2; y<LINE_H; y+=2){
						for(int x=0; x<Math.Min(200, line.Width); x+=2)	sum	= unchecked(sum * 31 + (line.GetPixel(x, y).ToArgb() >> 4 & 0x0f0f0f));
					}
					if(m_line_has && (sum == m_line_sum)){
						r	= (m_line_result == null)? null: copy_result(m_line_result);
					}else{
						// 필드의 이름이면 도시가 아니다. 글자 인식은 "카이로 건너편"의 앞만 읽어 도시 카이로로 알기도 한다
						// (그때마다 필드를 떠난 것이 되어 HUD 와 지도의 고리가 깜빡였다. 사용자 지적 2027-01-01)
						string[]	fields	= FieldNames;
						bool		is_field	= (fields != null) && (gvo_text_match.MatchAt(full, FIELD_AT, fields) != null);
						r	= is_field? null: Analyze(line, m_ocr, m_city_names) ?? MatchCityLine(full, m_city_names);
						m_is_building	= (r == null) && (gvo_text_match.MatchAt(full, BUILDING_AT, BUILDINGS) != null);
						m_line_has		= true;
						m_line_sum		= sum;
						m_line_result	= (r == null)? null: copy_result(r);
						m_line_flag_x	= t_flag_x;
					}
					t_flag_x	= m_line_flag_x;
				}
				// 바다 위에서는 도시 이름 줄이 없지만 캐릭터 국기는 읽는다
				if(r == null)	r	= new result();
				m_is_town_line	= r.city != "";
				read_field_name(full, r.city);
				pair_surveyed();
				string	place	= (r.city != "")? r.city: m_field_name;
				read_town_map(full, place);
				read_town_spots(full, r.city);
				if(r.city == "")	read_survey_map(full, m_field_name);
				read_pictures(full);
				set_status((r.city == "")? "도시 이름 줄 없음": r.city + (r.is_in_town? " (도시 안)": " 항구"));
				if(r.is_in_town && !r.is_plain)	read_flag(strip, r, false);		// 본거지·영지의 국기는 동맹국이 아니다
				read_flag(strip, r, true);
				settle(r);

				string	key	= r.city + "/" + r.is_in_town.ToString() + "/" + r.country.ToString() + "/" + r.has_country.ToString()
								+ "/" + r.my_country.ToString() + "/" + r.has_my_country.ToString();
				lock(m_sync){
					if(key != m_last_key){
						m_last_key	= key;
						m_result	= r;
					}
				}
				end_settle();
			}
		}

		/*-------------------------------------------------------------------------
		 게임 창 왼쪽 위의 띠를 캡처한다
		 gvo_capture_base 와 같은 방식(창의 DC, Aero 설정이면 데스크톱의 DC)
		---------------------------------------------------------------------------*/
		private Bitmap capture_window()
		{
			Rectangle	rect;
			IntPtr		hwnd	= gvo_capture_base.GetWindowArea(Window, out rect, !m_lib.setting.windows_vista_aero);
			if(hwnd == IntPtr.Zero)		return null;
			int		w	= Math.Min(2560, rect.Width);
			int		h	= Math.Min(1600, rect.Height);
			if((w < 100) || (h < STRIP_H))	return null;	// 창이 너무 작다

			int		x	= rect.X, y	= rect.Y;
			if(!m_lib.setting.windows_vista_aero){
				x	= 0;	y	= 0;
			}else{
				hwnd	= IntPtr.Zero;
			}
			IntPtr	src	= user32.GetDC(hwnd);
			if(src == IntPtr.Zero)	return null;
			Bitmap	bmp	= new Bitmap(w, h, PixelFormat.Format32bppArgb);
			using(Graphics g = Graphics.FromImage(bmp)){
				IntPtr	dst	= g.GetHdc();
				gdi32.BitBlt(dst, 0, 0, w, h, src, x, y, gdi32.SRCCOPY);
				g.ReleaseHdc(dst);
			}
			user32.ReleaseDC(hwnd, src);
			return crop_content(bmp);
		}
		/*-------------------------------------------------------------------------
		 게임 창이 화면 배율이 다른 모니터에 있으면 창 크기가 실제보다 크게 나와
		 오른쪽·아래가 검게 남는다(1280x720 인 창이 1920x1080 으로). 실제 화면만 남긴다.
		 배율은 정해진 것(100, 125, 150, 175, 200%)뿐이므로 그 가운데서 고른다
		---------------------------------------------------------------------------*/
		static private readonly double[]	CONTENT_RATIOS	= new double[]{ 1 / 2.0, 4 / 7.0, 5 / 8.0, 2 / 3.0, 5 / 7.0, 3 / 4.0, 4 / 5.0, 5 / 6.0, 6 / 7.0, 7 / 8.0 };	// 작은 것부터 본다
		static private Bitmap crop_content(Bitmap bmp)
		{
			int	w	= bmp.Width, h	= bmp.Height;
			foreach(double ratio in CONTENT_RATIOS){
				int		cw	= (int)Math.Round(w * ratio), ch	= (int)Math.Round(h * ratio);
				bool	is_black	= true;
				// 그 바깥이 모두 검은가(오른쪽 띠와 아래쪽 띠를 띄엄띄엄 본다)
				for(int i=0; (i<24) && is_black; i++){
					int	x	= cw + 8 + (w - cw - 10) * i / 24;		// 창 테두리 몇 픽셀이 붙어 나오기도 한다
					int	y	= ch + 8 + (h - ch - 10) * i / 24;
					for(int k=0; (k<6) && is_black; k++){
						if((bmp.GetPixel(x, h * k / 6).ToArgb() & 0xffffff) != 0)	is_black	= false;
						if((bmp.GetPixel(w * k / 6, y).ToArgb() & 0xffffff) != 0)	is_black	= false;
					}
				}
				if(!is_black)	continue;
				Bitmap	crop	= bmp.Clone(new Rectangle(0, 0, cw, ch), PixelFormat.Format32bppArgb);
				bmp.Dispose();
				return crop;
			}
			return bmp;
		}

		/*-------------------------------------------------------------------------
		 해역 정보 툴팁을 읽는다
		 같은 툴팁이 떠 있는 동안에는 다시 읽지 않는다
		---------------------------------------------------------------------------*/
		private void read_tips(Bitmap full)
		{
			List<Rectangle>	flags	= FindFlags(full);
			// 왼쪽 위의 도시 국기와 캐릭터 국기는 뺀다
			for(int i=flags.Count-1; i>=0; i--){
				if((flags[i].X < STRIP_W) && (flags[i].Y < STRIP_H))	flags.RemoveAt(i);
			}
			if(flags.Count != 1){
				// 툴팁은 하나뿐이다. 여럿이면 다른 것(국기가 붙은 이름표 등)이므로 읽지 않는다
				if(flags.Count == 0)	m_last_tip	= "";
				return;
			}
			using(Bitmap flag = full.Clone(flags[0], PixelFormat.Format32bppArgb)){
				string	key	= flags[0].ToString() + flag.GetPixel(6, 5).ToArgb().ToString() + flag.GetPixel(17, 10).ToArgb().ToString();
				if(key == m_last_tip)	return;
				m_last_tip	= key;

				tip	t	= ReadTip(full, flags[0], m_ocr, m_city_names);
				if(t == null)	return;
				t.flag	= new Bitmap(flag);
				if(t.is_home && (t.country == GvoWorldInfo.Country.Unknown)){
					// 일곱 나라가 아닌 본거지. 다시 묻지 않게 기억만 한다
					// 나라 이름을 잘못 읽은 것일 수도 있다. 아는 나라의 국기면 넣지 않는다
					// (네덜란드·잉글랜드 국기가 "다른 나라"로도 들어간 일이 있다, 2026-12-26)
					bool	has	= false;
					lock(m_sync){
						foreach(Bitmap o in m_others){
							if(Diff(flag, o) < FLAG_DIFF_MAX)	has	= true;
						}
						foreach(Bitmap k in m_flags.Values){
							if(Diff(flag, k) < FLAG_DIFF_MAX)	has	= true;
						}
					}
					if(!has)	LearnOtherFlag(flag);
					return;
				}
				// 국기를 배운다(모르는 국기이거나 다른 나라로 알고 있던 국기)
				bool	is_known	= false;
				lock(m_sync){
					Bitmap	old;
					if(m_flags.TryGetValue(t.country, out old) && (Diff(old, flag) < FLAG_DIFF_MAX))	is_known	= true;
					if(!is_known){
						// 나라 이름을 잘못 읽었을 수 있다. 다른 나라의 국기로 아는 그림이면 배우지 않는다
						foreach(KeyValuePair<GvoWorldInfo.Country, Bitmap> kv in m_flags){
							if((kv.Key != t.country) && (Diff(kv.Value, flag) < FLAG_DIFF_MAX))	is_known	= true;
						}
						// 이미 아는 나라인데 어두워진 그림이면 바꾸지 않는다(밝은 국기를 못 알아보게 된다)
						if(!is_known && (old != null) && (max_level(flag) < 150))	is_known	= true;
					}
				}
				if(!is_known)	LearnFlag(flag, t.country);
				if(t.is_home)	return;
				lock(m_sync){	m_tips.Add(t);	}
			}
		}

		/*-------------------------------------------------------------------------
		 교역품 목록의 줄(매입·매각 창, 인근 도시 시세)
		 시세 옆의 화살표를 색으로 찾고(오름 주황, 내림 청록, 보합 연두), 그 왼쪽의 글자를 읽는다.
		 줄마다 "이름 / 가격 Ð ( 97%)" 이다. 이름은 읽은 그대로 돌려주고, 맞추는 것은 부르는 쪽이 한다.
		---------------------------------------------------------------------------*/
		public class trade_row
		{
			public string	name	= "";
			public string	city	= "";	// 인근 도시 시세의 도시("" 이면 지금 있는 도시). 이때 price 는 0(화면에 나오지 않는다)
			public int		price;
			public int		percent;	// 0 이면 grade 를 본다
			public string	grade	= "";	// 희귀 교역품의 가격의 정도("보통가", "염가")
			public int		trend;		// 1 오름, 2 보합, 3 내림(market_price.trend 와 같다)
			public bool		is_sell;	// 매각 창의 줄
			public bool		is_buy;		// 화면 맨 위의 제목이 교역품 구입이다(품목으로 도시를 짐작해도 된다)
			public bool		is_matched;	// 이름을 그림으로 맞췄다(목록에 있는 이름 그대로다)
			public Rectangle	arrow;
		}
		static private readonly int[][]	ARROW_COLORS	= new int[][]{
			new int[]{ 245, 147, 51, 1 }, new int[]{ 183, 247, 53, 2 }, new int[]{ 0, 199, 171, 3 },
			// 희귀 교역품(게임의 안내문: 파란 이름. 괄호 안은 지금 판매 가격의 정도): % 대신 "보통가"·"염가" 같은 말과 돈 자루, 빨간 화살표
			new int[]{ 238, 98, 98, NORMAL },
			// 재고가 0 인 줄은 글자와 화살표가 절반 밝기다. 추이에 DIM 을 더해 구분한다
			new int[]{ 123, 74, 24, 1 + DIM }, new int[]{ 92, 124, 27, 2 + DIM }, new int[]{ 0, 100, 86, 3 + DIM },
		};
		private const int	DIM	= 10, NORMAL = 4;
		static private readonly string[]	GRADES	= new string[]{ "보통가", "염가" };		// 게임 화면에서 본 것. 다른 말은 글자 인식으로 읽는다
		static private Rectangle grade_area(Rectangle a){	return new Rectangle(a.Left - 80, a.Top - 8, 78, 26);	}
		static private string find_grade(Bitmap bmp, Rectangle a)
		{
			Point	at;
			foreach(string g in GRADES)	if(gvo_text_match.FindText(bmp, grade_area(a), g, out at))	return g;
			return "";
		}
		static private bool has_blue_name(Bitmap bmp, Rectangle a)
		{
			Rectangle	r	= Rectangle.Intersect(new Rectangle(a.Left - 185, a.Top - 28, 130, 20), new Rectangle(0, 0, bmp.Width, bmp.Height));
			int			n	= 0;
			for(int y=r.Top; y<r.Bottom; y++){
				for(int x=r.Left; x<r.Right; x++){
					Color	c	= bmp.GetPixel(x, y);
					if((Math.Abs(c.R - 128) < 12) && (Math.Abs(c.G - 170) < 12) && (c.B > 240))	n++;
				}
			}
			return n >= 20;
		}
		static public List<Rectangle> FindArrows(Bitmap bmp, List<int> trends)
		{
			List<Rectangle>	list	= new List<Rectangle>();
			List<int>		counts	= new List<int>();
			Rectangle	all	= new Rectangle(0, 0, bmp.Width, bmp.Height);
			BitmapData	d	= bmp.LockBits(all, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			try{
				byte[]	px	= new byte[d.Stride * d.Height];
				System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
				for(int y=0; y<d.Height; y++){
					for(int x=0; x<d.Width; x++){
						int	i	= y * d.Stride + x * 4;
						int	t	= 0;
						foreach(int[] c in ARROW_COLORS){
							int	tol	= (c[3] > DIM)? 13: 22;
							if((Math.Abs(px[i + 2] - c[0]) < tol) && (Math.Abs(px[i + 1] - c[1]) < tol) && (Math.Abs(px[i] - c[2]) < tol))	t	= c[3];
						}
						if(t == 0)	continue;
						bool	found	= false;
						for(int k=0; k<list.Count; k++){
							Rectangle	r	= list[k];
							if((trends[k] != t) || (x < r.Left - 3) || (x > r.Right + 3) || (y < r.Top - 3) || (y > r.Bottom + 3))	continue;
							list[k]	= Rectangle.Union(r, new Rectangle(x, y, 1, 1));
							counts[k]++;
							found	= true;
							break;
						}
						if(found)	continue;
						list.Add(new Rectangle(x, y, 1, 1));
						trends.Add(t);
						counts.Add(1);
					}
				}
			}finally{
				bmp.UnlockBits(d);
			}
			// 화살표 크기의 것만
			for(int k=list.Count-1; k>=0; k--){
				if((counts[k] >= 10) && (counts[k] <= 40) && (list[k].Width <= 12) && (list[k].Height <= 12)){
					if(trends[k] != NORMAL)	continue;
					// 빨간 것은 화면에 흔하다. 왼쪽에 파란 이름이나 아는 말이 있어야 한다. 다른 줄의 화살표와 같은 자리로 맞춘다
					Rectangle	a	= new Rectangle(list[k].Left - 3, list[k].Top + 2, 6, 6);
					if(has_blue_name(bmp, a) || (find_grade(bmp, a) != "")){
						list[k]	= a;
						continue;
					}
				}
				list.RemoveAt(k);
				trends.RemoveAt(k);
			}
			return list;
		}
		static public List<trade_row> ReadTradeRows(Bitmap full, WinOcr ocr)
		{
			List<trade_row>	rows	= new List<trade_row>();
			List<int>		trends	= new List<int>();
			List<Rectangle>	arrows	= FindArrows(full, trends);
			if(arrows.Count > 12)	return rows;		// 목록이 아니다(풍경에 같은 색이 많다)
			List<int>		near_trends	= new List<int>();
			List<Rectangle>	near		= split_nearby(full, arrows, trends, near_trends);		// 오른쪽 칸(인근 도시 시세)의 줄은 따로 읽는다
			for(int k=0; k<arrows.Count; k++){
				Rectangle	a		= arrows[k];
				Rectangle	area	= Rectangle.Intersect(new Rectangle(a.Left - 190, a.Top - 30, 186, 46), new Rectangle(0, 0, full.Width, full.Height));
				if((area.Width < 100) || (area.Height < 30))	continue;
				trade_row	row	= null;
				bool		is_dim	= trends[k] > DIM;
				// 시세는 그림으로 맞추고 가격은 Ð 를 빼고 읽는다. 둘을 한 줄로 읽으면 고른 줄(밝은 바탕)을 못 읽고 Ð 가 0 으로 붙는다(662 → 6620)
				bool		is_normal	= trends[k] == NORMAL;
				int			percent	= is_normal? 0: gvo_text_match.MatchPercent(full, new Rectangle(a.Left - 66, a.Top - 6, 64, 22), is_dim? 100: 200);
				int			price	= ((percent > 0) || is_normal)? read_price(full, a, ocr, is_dim? 95: 190): 0;
				if(((percent > 0) || is_normal) && (price > 0)){
					row			= new trade_row();
					row.price	= price;
					row.percent	= percent;
				}
				if((row == null) && !is_normal) foreach(int scale in new int[]{ 4, 3 }){
					using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb)){
						if(is_dim)	brighten(crop, 1.75);		// 흐린 글자는 밝게 해서 읽는다
						using(Bitmap big = WinOcr.Enlarge(crop, scale, 40)){
							row	= parse_trade_row(ocr.Read(big));
						}
					}
					if(row != null)	break;
				}
				if(row == null)	continue;
				row.trend	= is_normal? 0: trends[k] % DIM;
				if(is_normal){
					row.grade	= find_grade(full, a);
					if(row.grade == ""){
						System.Text.RegularExpressions.Match	m	= System.Text.RegularExpressions.Regex.Match(read_text(full, grade_area(a), ocr), "[가-힣]{1,4}가");
						row.grade	= m.Success? m.Value: "희귀";		// 말을 못 읽었다. 가격은 남긴다
					}
				}
				row.arrow	= a;
				// 이름은 따로 한 번 더 읽는다(두 글자 이름은 가격과 함께 읽으면 빠진다)
				// 이름: 교역품 이름을 게임 글꼴로 그려 화면과 겹쳐 본다. 맞는 것이 없을 때만 글자 인식으로 읽는다
				string	matched	= match_item_name(full, a, (is_dim || is_normal)? 115: 150);		// 파란 이름은 128,170,255 다
				if(matched != null){
					row.name		= matched;
					row.is_matched	= true;
				}else if(row.name.Replace(" ", "").Length < 3){
					string	name	= read_item_name(full, a, ocr);
					if(name != "")	row.name	= name;
				}
				rows.Add(row);
			}
			// 매각 창인가: 화면 맨 위 띠의 제목("교역품매각")
			if(rows.Count > 0){
				Rectangle	head	= Rectangle.Intersect(new Rectangle(0, 0, 700, 34), new Rectangle(0, 0, full.Width, full.Height));		// 제목과 그 옆의 안내문("매각할 교역 물품을…")
				bool	is_sell	= false, is_buy = false;
				foreach(int scale in new int[]{ 3, 4, 2 }){
					string	t	= "";
					using(Bitmap crop = full.Clone(head, PixelFormat.Format32bppArgb))
					using(Bitmap big = WinOcr.Enlarge(crop, scale, 40)){
						foreach(WinOcr.Line l in ocr.Read(big))	t	+= l.text.Replace(" ", "");
					}
					if((t.IndexOf("매각", StringComparison.Ordinal) >= 0) || (t.IndexOf("각할교역", StringComparison.Ordinal) >= 0)){	is_sell	= true;	break;	}
					if(t.IndexOf("구입", StringComparison.Ordinal) >= 0){	is_buy	= true;	break;	}
					// "시세" 창의 왼쪽은 가진 물품이다. 오른쪽이 비어 있으면 near 로는 알 수 없다(크로브를 고른 화면, 2026-12-31.
					// 구입 창으로 보고 그 품목을 파는 암보이나에 적었다)
					if((t.IndexOf("시세정보", StringComparison.Ordinal) >= 0) || (t.IndexOf("회계스킬", StringComparison.Ordinal) >= 0)){	is_sell	= true;	break;	}
				}
				if(near.Count > 0)	is_sell	= true;		// 교역소의 "시세" 창. 왼쪽의 소유물품은 이 도시에서 파는 값이다
				foreach(trade_row r in rows){	r.is_sell	= is_sell;	r.is_buy	= is_buy;	}
				read_nearby(full, rows, near, near_trends);
			}
			return rows;
		}
		/*-------------------------------------------------------------------------
		 교역소의 "시세" 창(사용자 요청 2026-12-31)
		 왼쪽은 소유물품, 오른쪽은 고른 품목의 인근 도시 시세("제노바 / ( 86%)". 가격은 없다)
		 오른쪽 칸의 화살표를 arrows 에서 빼서 돌려준다. 이 창이 아니면 빈 목록
		---------------------------------------------------------------------------*/
		private const int	NEARBY_X	= 363;		// 두 칸의 화살표 사이의 거리
		static private List<Rectangle> split_nearby(Bitmap full, List<Rectangle> arrows, List<int> trends, List<int> near_trends)
		{
			List<Rectangle>	near	= new List<Rectangle>();
			int		left	= int.MaxValue;
			foreach(Rectangle a in arrows)	left	= Math.Min(left, a.Left);
			for(int k=arrows.Count-1; k>=0; k--){
				if(Math.Abs(arrows[k].Left - left - NEARBY_X) > 6)	continue;
				// 매입·매각 창에는 가격이 있다. "(" 의 왼쪽(가격 자리)이 비어 있어야 한다
				Rectangle	price	= Rectangle.Intersect(new Rectangle(arrows[k].Left - 120, arrows[k].Top - 4, 50, 16), new Rectangle(0, 0, full.Width, full.Height));
				int			bright	= 0;
				for(int y=price.Top; y<price.Bottom; y++){
					for(int x=price.Left; x<price.Right; x++){
						Color	c	= full.GetPixel(x, y);
						if(Math.Max(c.R, Math.Max(c.G, c.B)) > 180)	bright++;
					}
				}
				if(bright > 4)	continue;
				near.Insert(0, arrows[k]);
				near_trends.Insert(0, trends[k]);
				arrows.RemoveAt(k);
				trends.RemoveAt(k);
			}
			return near;
		}
		static private void read_nearby(Bitmap full, List<trade_row> rows, List<Rectangle> near, List<int> near_trends)
		{
			string[]	cities	= s_city_names;
			if((near.Count == 0) || (cities == null))	return;
			// 고른 품목: 줄의 바탕이 청록색이다
			trade_row	selected	= null;
			foreach(trade_row r in rows){
				int	n	= 0;
				for(int x=r.arrow.Left-150; x<r.arrow.Left-20; x+=5){
					int		y	= r.arrow.Top - 28;
					if((x < 0) || (y < 0))	continue;
					Color	c	= full.GetPixel(x, y);
					if((Math.Abs(c.R - 55) < 20) && (Math.Abs(c.G - 154) < 20) && (Math.Abs(c.B - 145) < 20))	n++;
				}
				if(n < 18)	continue;
				if(selected != null)	return;		// 둘일 수 없다
				selected	= r;
			}
			// 품목 이름을 그림으로 맞춘 것만 쓴다(다른 도시의 시세를 엉뚱한 품목에 적지 않게)
			if((selected == null) || !selected.is_matched)	return;
			List<Rectangle>	flags	= FindFlags(full);
			for(int k=0; k<near.Count; k++){
				Rectangle	a		= near[k];
				// 도시 툴팁이 줄을 가리면 그 줄은 건너뛴다(툴팁의 도시 이름을 줄의 이름으로 읽는다). 비키면 다시 읽는다
				bool		hidden	= false;
				foreach(Rectangle f in flags){
					if(new Rectangle(a.Left - 240, a.Top - 60, 250, 80).IntersectsWith(f))	hidden	= true;
				}
				if(hidden)	continue;
				bool	is_dim	= near_trends[k] > DIM;
				string	city	= match_name(full, a, is_dim? 120: 150, cities);
				int		percent	= gvo_text_match.MatchPercent(full, new Rectangle(a.Left - 66, a.Top - 6, 64, 22), is_dim? 100: 200);
				if((city == null) || (percent <= 0))	continue;
				trade_row	r	= new trade_row();
				r.name			= selected.name;
				r.is_matched	= true;
				r.is_sell		= true;
				r.city			= city;
				r.percent		= percent;
				r.trend			= near_trends[k] % DIM;
				r.arrow			= a;
				rows.Add(r);
			}
		}
		/*-------------------------------------------------------------------------
		 품목 이름을 읽는다
		 밝은 글자만 검게 옮기고 옆으로 두 번 이어 붙여 읽는다(짧은 글은 글자 인식이 빠뜨린다)
		---------------------------------------------------------------------------*/
		// 그림으로 맞출 교역품 이름(앱이 시작할 때 넣는다)
		static private string[]	s_item_names;
		static public void SetItemNames(string[] names){	s_item_names	= names;	}
		static private string[]	s_city_names;		// 인근 도시 시세의 도시 이름을 맞출 때 쓴다
		static public void SetCityNames(string[] names){	s_city_names	= names;	}
		static private void brighten(Bitmap bmp, double factor)
		{
			for(int y=0; y<bmp.Height; y++){
				for(int x=0; x<bmp.Width; x++){
					Color	c	= bmp.GetPixel(x, y);
					bmp.SetPixel(x, y, Color.FromArgb(255, Math.Min(255, (int)(c.R * factor)), Math.Min(255, (int)(c.G * factor)), Math.Min(255, (int)(c.B * factor))));
				}
			}
		}
		static private string match_item_name(Bitmap full, Rectangle arrow, int bright)
		{
			return match_name(full, arrow, bright, s_item_names);
		}
		static private string match_name(Bitmap full, Rectangle arrow, int bright, string[] names)
		{
			if((names == null) || (names.Length <= 0))	return null;
			Rectangle	area	= Rectangle.Intersect(new Rectangle(arrow.Left - 202, arrow.Top - 32, 186, 23), new Rectangle(0, 0, full.Width, full.Height));
			if((area.Width < 60) || (area.Height < 16))	return null;
			bool[,]	on	= new bool[area.Width, area.Height];
			for(int y=0; y<area.Height; y++){
				for(int x=0; x<area.Width; x++){
					Color	c	= full.GetPixel(area.X + x, area.Y + y);
					on[x, y]	= Math.Min(c.R, Math.Min(c.G, c.B)) > bright;
				}
			}
			return gvo_text_match.Match(on, names);
		}
		// 가격만 읽는다(게임의 가격 숫자는 Windows 글꼴이 아니라 그림으로 맞출 수 없다). 두 배율의 값이 같을 때만 쓴다. 못 읽으면 0
		static private int read_price(Bitmap full, Rectangle arrow, WinOcr ocr, int bright)
		{
			Rectangle	area	= Rectangle.Intersect(new Rectangle(arrow.Right - 171, arrow.Top - 5, 80, 20), new Rectangle(0, 0, full.Width, full.Height));
			if((area.Width < 60) || (area.Height < 14))	return 0;
			// 화살표는 종류마다 왼쪽 끝이 다르다(542, 545, 548). 오른쪽 끝에서 재야 Ð 가 끼지 않는다(끼면 0 이 하나 더 붙는다, 2026-12-31)
			Dictionary<int, int>	votes	= new Dictionary<int, int>();
			using(Bitmap tile = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb)){
				for(int y=0; y<area.Height; y++){
					for(int x=0; x<area.Width; x++){
						Color	c	= full.GetPixel(area.X + x, area.Y + y);
						tile.SetPixel(x, y, (Math.Max(c.R, Math.Max(c.G, c.B)) > bright)? Color.Black: Color.White);
					}
				}
				foreach(int scale in new int[]{ 4, 3, 5, 2 }){
					using(Bitmap big = WinOcr.Enlarge(tile, scale, 40)){
						string	text	= "";
						foreach(WinOcr.Line l in ocr.Read(big))	text	+= l.text;
						text	= text.Replace(" ", "").Replace(",", "").Replace(".", "");
						int		price;
						if(!int.TryParse(text, out price) || (price <= 0))	continue;
						int		n;
						votes.TryGetValue(price, out n);
						if(n >= 1)	return price;
						votes[price]	= n + 1;
					}
				}
			}
			return 0;
		}
		static private string read_item_name(Bitmap full, Rectangle arrow, WinOcr ocr)
		{
			Rectangle	area	= Rectangle.Intersect(new Rectangle(arrow.Left - 190, arrow.Top - 32, 150, 22), new Rectangle(0, 0, full.Width, full.Height));
			if((area.Width < 60) || (area.Height < 16))	return "";
			using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb)){
				bool[,]	on		= new bool[crop.Width, crop.Height];
				int		right	= 0;
				for(int y=0; y<crop.Height; y++){
					for(int x=0; x<crop.Width; x++){
						Color	c	= crop.GetPixel(x, y);
						on[x, y]	= Math.Min(c.R, Math.Min(c.G, c.B)) > 150;
						if(on[x, y] && (x > right))	right	= x;
					}
				}
				if(right < 8)	return "";
				int	w	= Math.Min(crop.Width, right + 10);
				using(Bitmap tile = new Bitmap(w * 2 + 10, crop.Height, PixelFormat.Format32bppArgb)){
					using(Graphics g = Graphics.FromImage(tile))	g.Clear(Color.White);
					for(int r=0; r<2; r++){
						for(int y=0; y<crop.Height; y++){
							for(int x=0; x<w; x++){
								if(on[x, y])	tile.SetPixel(5 + r * w + x, y, Color.Black);
							}
						}
					}
					foreach(int scale in new int[]{ 4, 5, 3 }){
						using(Bitmap big = WinOcr.Enlarge(tile, scale, 40)){
							foreach(WinOcr.Line l in ocr.Read(big)){
								// "와인 와인" → 앞 절반
								string	t	= l.text.Trim();
								if(t.Length < 2)	continue;
								string	half	= t.Substring(0, t.Length / 2).Trim();
								string	rest	= t.Substring(t.Length / 2).Trim();
								if((half == rest) && (half != ""))	return half;
								if(t.Replace(" ", "").Length >= 2)	return t;		// 줄이 둘로 나뉘어 읽혔다
							}
						}
					}
				}
			}
			return "";
		}
		static private readonly System.Text.RegularExpressions.Regex	PRICE_RE	= new System.Text.RegularExpressions.Regex(@"([0-9]{1,3}(?:[,\. ]\s?[0-9]{3})+|[0-9]+)[^0-9(]*\(\s*([0-9]+)");
		static private trade_row parse_trade_row(List<WinOcr.Line> lines)
		{
			trade_row	row	= new trade_row();
			bool		has	= false;
			foreach(WinOcr.Line l in lines){
				System.Text.RegularExpressions.Match	m	= PRICE_RE.Match(l.text);
				if(!m.Success){
					if(!has && (l.text.Trim().Length >= 1) && !Char.IsDigit(l.text.Trim()[0]))	row.name	= l.text.Trim();
					continue;
				}
				int	price;
				if(!int.TryParse(m.Groups[1].Value.Replace(",", "").Replace(".", "").Replace(" ", ""), out price) || (price <= 0))	continue;
				// "%" 가 0, 6 으로 읽혀 숫자가 붙는다. 1, 2 로 시작하면 세 자리, 아니면 두 자리
				string	p	= m.Groups[2].Value;
				int		len	= ((p[0] == '1') || (p[0] == '2'))? 3: 2;
				if(p.Length < len)	len	= p.Length;
				int	percent;
				if(!int.TryParse(p.Substring(0, len), out percent) || (percent < 10))	continue;
				row.price	= price;
				row.percent	= percent;
				has	= true;
			}
			return has? row: null;
		}

		/*-------------------------------------------------------------------------
		 그림 전체에서 국기 모양을 모두 찾는다
		---------------------------------------------------------------------------*/
		static public List<Rectangle> FindFlags(Bitmap bmp)
		{
			List<Rectangle>	list	= new List<Rectangle>();
			int		w	= bmp.Width, h	= bmp.Height;
			BitmapData	d	= bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
			byte[]	px	= new byte[d.Stride * h];
			System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length);
			int		stride	= d.Stride;
			bmp.UnlockBits(d);
			for(int y=0; y<=h-FLAG_H; y++){
				for(int x=0; x<=w-FLAG_W; x++){
					// 네 귀퉁이가 검정이 아니면 바로 넘어간다
					if(!dark(px, stride, x, y) || !dark(px, stride, x + FLAG_W - 1, y)
						|| !dark(px, stride, x, y + FLAG_H - 1) || !dark(px, stride, x + FLAG_W - 1, y + FLAG_H - 1))	continue;
					bool	ok	= true;
					for(int i=0; ok && (i<FLAG_W); i++){
						if(!dark(px, stride, x + i, y) || !dark(px, stride, x + i, y + FLAG_H - 1))	ok	= false;
					}
					for(int j=0; ok && (j<FLAG_H); j++){
						if(!dark(px, stride, x, y + j) || !dark(px, stride, x + FLAG_W - 1, y + j))	ok	= false;
					}
					if(!ok)	continue;
					// 안쪽은 테두리보다 뚜렷이 밝아야 한다(어두운 장면의 아무 자리나 국기로 보지 않게)
					int	edge	= 0;
					for(int i=0; i<FLAG_W; i++){
						edge	= Math.Max(edge, Math.Max(level(px, stride, x + i, y), level(px, stride, x + i, y + FLAG_H - 1)));
					}
					for(int j=0; j<FLAG_H; j++){
						edge	= Math.Max(edge, Math.Max(level(px, stride, x, y + j), level(px, stride, x + FLAG_W - 1, y + j)));
					}
					int	need	= Math.Max(FLAG_DIM, edge * 2 + 8);
					int	bright	= 0;
					for(int j=1; j<FLAG_H-1; j++){
						for(int i=1; i<FLAG_W-1; i++){
							if(level(px, stride, x + i, y + j) >= need)	bright++;
						}
					}
					if(bright < (FLAG_W - 2) * (FLAG_H - 2) * 6 / 10)	continue;
					list.Add(new Rectangle(x, y, FLAG_W, FLAG_H));
					x	+= FLAG_W;
				}
			}
			return list;
		}
		// 국기 안쪽이 비었는지 볼 때 쓰는 기준. 어두워진 국기의 짙은 색(파랑 등)도 색으로 본다
		private const int	FLAG_DIM	= 20;
		static private int level(byte[] px, int stride, int x, int y)
		{
			int	i	= y * stride + x * 4;
			return Math.Max(px[i], Math.Max(px[i + 1], px[i + 2]));
		}
		static private int max_level(Bitmap b)
		{
			int	max	= 0;
			for(int y=1; y<b.Height-1; y+=2){
				for(int x=1; x<b.Width-1; x+=2)	max	= Math.Max(max, level(b.GetPixel(x, y)));
			}
			return max;
		}
		static private int level(Color c)
		{
			return Math.Max(c.R, Math.Max(c.G, c.B));
		}
		static private bool dark(byte[] px, int stride, int x, int y)
		{
			int	i	= y * stride + x * 4;
			return (px[i] < 48) && (px[i + 1] < 48) && (px[i + 2] < 48);
		}

		/*-------------------------------------------------------------------------
		 국기 둘레의 글자를 읽어 "도시 / 동맹국 [국기] 나라"인지 본다. 아니면 null
		---------------------------------------------------------------------------*/
		static public tip ReadTip(Bitmap full, Rectangle flag, WinOcr ocr, string[] city_names)
		{
			// 키우는 배율에 따라 잘 읽히는 글자가 달라서 두 배율로 해 본다
			// 동맹항의 툴팁은 국기 아랫줄이 없으므로 아래를 좁게 잡아 먼저 읽고(둘레의 지도 그림이 덜 섞인다),
			// 안 되면 아랫줄까지 넣어 본거지·영지인지 본다
			tip	t	= read_tip(full, flag, ocr, city_names, 3, 6);
			if(t == null)	t	= read_tip(full, flag, ocr, city_names, OCR_SCALE, 6);
			if(t == null)	t	= read_tip(full, flag, ocr, city_names, 2, 6);		// 함부르크처럼 3·4배에서 깨지는 이름이 2배에서는 읽힌다(2026-12-26)
			if(t == null)	t	= read_tip(full, flag, ocr, city_names, 3, 26);
			if(t == null)	t	= read_tip(full, flag, ocr, city_names, OCR_SCALE, 26);
			if(t == null)	t	= read_tip(full, flag, ocr, city_names, 2, 26);
			return t;
		}
		static private tip read_tip(Bitmap full, Rectangle flag, WinOcr ocr, string[] city_names, int scale, int below)
		{
			Rectangle	area	= Rectangle.Intersect(new Rectangle(flag.X - 76, flag.Y - 24, 76 + FLAG_W + 130, 24 + FLAG_H + below),
														new Rectangle(0, 0, full.Width, full.Height));
			if((area.Width < 100) || (area.Height < 30))	return null;
			List<WinOcr.Line>	lines;
			using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb))
			using(Bitmap big = WinOcr.Enlarge(crop, scale, OCR_MARGIN)){
				// 국기는 글자가 아니므로 검게 지우고 읽는다
				using(Graphics g = Graphics.FromImage(big)){
					g.FillRectangle(Brushes.Black, OCR_MARGIN + (flag.X - area.X) * scale - 4, OCR_MARGIN + (flag.Y - area.Y) * scale - 4,
										FLAG_W * scale + 8, FLAG_H * scale + 8);
				}
				lines	= ocr.Read(big);
			}
			float	flag_right	= OCR_MARGIN + (flag.Right - area.X) * scale;
			float	flag_mid	= OCR_MARGIN + (flag.Y + FLAG_H / 2 - area.Y) * scale;
			string	country_text	= "", city_text	= "", below_text	= "";
			bool	has_label	= false;
			foreach(WinOcr.Line l in lines){
				if(l.words.Count == 0)	continue;
				RectangleF	first	= l.words[0].rect;
				if((first.Top <= flag_mid) && (first.Bottom >= flag_mid)){
					// 국기와 같은 줄: 왼쪽은 "동맹국", 오른쪽은 나라 이름
					foreach(WinOcr.Word w in l.words){
						if(w.rect.Left >= flag_right - 4)	country_text	+= w.text;
						else if(w.text.IndexOf("동맹", StringComparison.Ordinal) >= 0)	has_label	= true;
					}
				}else if(first.Bottom < flag_mid){
					city_text	= l.text;		// 바로 윗줄(여러 줄이면 마지막 것)
				}else if(below_text == ""){
					below_text	= l.text.Replace(" ", "");		// 바로 아랫줄
				}
			}
			string[]	countries	= new string[GvoWorldInfo.PLAYER_COUNTRY_COUNT - 1];
			for(int i=0; i<countries.Length; i++)	countries[i]	= GvoWorldInfo.GetCountryString(GvoWorldInfo.Country.England + i);
			tip	t	= new tip();
			t.rect	= flag;
			if(!has_label){
				if(below < 20)	return null;
				// 본거지·영지: 국기가 첫 줄에 있고 아랫줄이 "나라본거지", "나라영지"
				string	nation	= null;
				if(below_text.EndsWith("본거지", StringComparison.Ordinal))	nation	= below_text.Substring(0, below_text.Length - 3);
				else if(below_text.EndsWith("영지", StringComparison.Ordinal))	nation	= below_text.Substring(0, below_text.Length - 2);
				if(String.IsNullOrEmpty(nation))	return null;		// 국기 옆의 도시 이름은 읽히지 않아도 된다
				t.is_home	= true;
				string	n	= MatchName(nation, countries);
				if(n != null)	t.country	= GvoWorldInfo.GetCountryFromString(n);
				else if(nation.Length < 2)	return null;
				return t;
			}
			if((country_text == "") || (city_text == ""))	return null;

			t.city	= MatchName(city_text, city_names);
			if(t.city == null)	return null;
			t.city	= gvo_text_match.Distinguish(full, new Rectangle(area.X, area.Y, area.Width, flag.Y - area.Y), t.city, city_names);
			string	c	= MatchName(country_text, countries);
			if(c == null)	return null;
			t.country	= GvoWorldInfo.GetCountryFromString(c);
			return (t.country == GvoWorldInfo.Country.Unknown)? null: t;
		}

		/*-------------------------------------------------------------------------
		 띠에서 도시 이름을 읽는다
		 "칼비 (동맹국 …)" 이면 도시 안, "칼비 항구" 이면 항구 앞
		 읽지 못하면 null
		 국기 자리를 찾는 데 쓰도록 "동맹국" 글자의 오른쪽 끝(띠의 x)을 flag_x 에 넣는다
		---------------------------------------------------------------------------*/
		[ThreadStatic] static private int	t_flag_x;
		static private readonly string[]	BUILDINGS	= new string[]{ "모험가조합", "상인조합", "해양조합", "교회", "주점", "서고", "은행", "조선소", "왕궁", "저택", "아파트" };		// 실제 화면으로 본 것은 모험가조합
		static public result Analyze(Bitmap strip, WinOcr ocr, string[] city_names)
		{
			// 확대 배율에 따라 읽히는 글자가 달라진다(본거지의 "국기 + 이름" 줄은 기본 배율에서 깨졌다). 몇 가지로 읽어 본다
			int[]	scales	= new int[]{ OCR_SCALE, (OCR_SCALE == 3)? 4: 3, 2 };
			foreach(int scale in scales){
				result	r	= analyze(strip, ocr, city_names, scale);
				if(r != null)	return r;
			}
			return null;
		}
		static private result analyze(Bitmap strip, WinOcr ocr, string[] city_names, int scale)
		{
			List<WinOcr.Line>	lines;
			using(Bitmap big = WinOcr.Enlarge(strip, scale, OCR_MARGIN)){
				lines	= ocr.Read(big);
			}
			foreach(WinOcr.Line l in lines){
				string	text	= l.text.Trim();
				string	name	= null;
				bool	in_town	= false;
				int		pos		= text.IndexOf("동맹국", StringComparison.Ordinal);
				if(pos > 0){
					name	= text.Substring(0, pos).TrimEnd(' ', '(', '（', '[', '{');
					in_town	= true;
				}else if(text.EndsWith("항구", StringComparison.Ordinal)){
					name	= text.Substring(0, text.Length - 2).Trim();
				}
				string	city	= null;
				bool	is_plain	= false;
				if(!String.IsNullOrEmpty(name))	city	= MatchName(name, city_names);
				if((city == null) && (name == null)){
					// 본거지·영지에서는 "동맹국" 없이 도시 이름만 나온다(마르세이유 등). 이름이 글자 그대로 같을 때만 받는다
					string	plain	= text.Replace(" ", "");
					// 건물 안에서는 도시 이름 뒤에 건물이 붙는다("마르세이유 모험가조합")
					foreach(string b in BUILDINGS){
						if((plain.Length > b.Length + 1) && plain.EndsWith(b, StringComparison.Ordinal)){	plain	= plain.Substring(0, plain.Length - b.Length);	break;	}
					}
					// 이름 앞의 국기가 글자 한두 개로 잘못 읽히므로("-는 마르세이유") 줄의 끝이 도시 이름이면 받는다.
					// 가장 긴 이름을 고른다
					foreach(string n in city_names){
						string	k	= n.Replace(" ", "");
						if((k.Length < 2) || !plain.EndsWith(k, StringComparison.Ordinal))	continue;
						if(plain.Length - k.Length > 3)	continue;
						if((city != null) && (city.Replace(" ", "").Length >= k.Length))	continue;
						city		= n;
						in_town		= true;
						is_plain	= true;
					}
				}
				if(city == null)	continue;
				// 두 글자 이름은 한 글자만 잘못 읽혀도 다른 도시가 된다(칼비 ↔ 칼레). 그림으로 다시 가린다
				city	= gvo_text_match.Distinguish(strip, new Rectangle(0, 0, 200, strip.Height), city, city_names);

				result	r		= new result();
				r.city			= city;
				r.is_in_town	= in_town;
				r.is_plain		= is_plain;
				t_flag_x		= -1;
				foreach(WinOcr.Word w in l.words){
					if(w.text.IndexOf("동맹국", StringComparison.Ordinal) < 0)	continue;
					t_flag_x	= (int)((w.rect.Right - OCR_MARGIN) / scale);
				}
				return r;
			}
			return null;
		}

		/*-------------------------------------------------------------------------
		 읽은 이름을 목록의 이름으로 맞춘다
		 띄어쓰기를 빼고 같으면 그것, 아니면 한 글자만 다른 것이 하나뿐일 때 그것(세 글자 이상)
		---------------------------------------------------------------------------*/
		static public string MatchName(string read, string[] names)
		{
			string	key	= read.Replace(" ", "");
			if(key == "")	return null;
			string	best	= null;
			int		count	= 0;
			foreach(string n in names){
				string	k	= n.Replace(" ", "");
				if(k == key)	return n;
				if((key.Length >= 3) && (distance(k, key) <= 1)){
					best	= n;
					count++;
				}
			}
			if(count <= 1)	return best;
			// 한 글자만 다른 이름이 여럿이다("에이스" ← 메이스, 레이스). 글자 인식이 잘 헷갈리는 자모
			// (ㅁ↔ㅇ 처럼 모양이 닮은 것)만 다른 이름이 하나뿐이면 그것으로 본다
			best	= null;
			count	= 0;
			foreach(string n in names){
				string	k	= n.Replace(" ", "");
				if((k.Length != key.Length) || (distance(k, key) != 1))	continue;
				bool	is_similar	= false;
				for(int i=0; i<k.Length; i++){
					if(k[i] != key[i])	is_similar	= is_similar_syllable(k[i], key[i]);
				}
				if(!is_similar)	continue;
				best	= n;
				count++;
			}
			return (count == 1)? best: null;
		}
		// 초성만 다르고 그 둘이 모양이 닮았는가
		static private readonly string[]	SIMILAR_CHO	= new string[]{ "ㅁㅇ", "ㅁㅂ", "ㅈㅊ", "ㄱㅋ", "ㄷㅌ", "ㅅㅈ", "ㅇㅎ", "ㄴㄷ" };
		static private readonly string		CHO			= "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
		static private bool is_similar_syllable(char a, char b)
		{
			if((a < 0xAC00) || (a > 0xD7A3) || (b < 0xAC00) || (b > 0xD7A3))	return false;
			int	ia	= a - 0xAC00, ib	= b - 0xAC00;
			if((ia % 588) != (ib % 588))	return false;		// 중성·종성이 같아야 한다
			char	ca	= CHO[ia / 588], cb	= CHO[ib / 588];
			foreach(string p in SIMILAR_CHO){
				if(((p[0] == ca) && (p[1] == cb)) || ((p[0] == cb) && (p[1] == ca)))	return true;
			}
			return false;
		}
		// 편집 거리
		static private int distance(string a, string b)
		{
			if(Math.Abs(a.Length - b.Length) > 1)	return 99;
			int[,]	d	= new int[a.Length + 1, b.Length + 1];
			for(int i=0; i<=a.Length; i++)	d[i, 0]	= i;
			for(int j=0; j<=b.Length; j++)	d[0, j]	= j;
			for(int i=1; i<=a.Length; i++){
				for(int j=1; j<=b.Length; j++){
					int	cost	= (a[i - 1] == b[j - 1])? 0: 1;
					d[i, j]		= Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
				}
			}
			return d[a.Length, b.Length];
		}

		/*-------------------------------------------------------------------------
		 국기를 찾아 어느 나라인지 판정한다
		---------------------------------------------------------------------------*/
		private void read_flag(Bitmap strip, result r, bool is_mine)
		{
			Rectangle	rect;
			if(is_mine){
				if(!FindFlag(strip, -1, MY_FLAG_Y, strip.Height - FLAG_H, MY_FLAG_X_MAX, out rect))	return;
			}else{
				if(!FindFlag(strip, t_flag_x, 0, LINE_H - FLAG_H, strip.Width, out rect))	return;
			}
			using(Bitmap flag = strip.Clone(rect, PixelFormat.Format32bppArgb)){
				GvoWorldInfo.Country	best		= GvoWorldInfo.Country.Unknown;
				int						best_diff	= FLAG_DIFF_MAX;
				lock(m_sync){
					foreach(KeyValuePair<GvoWorldInfo.Country, Bitmap> kv in m_flags){
						int	diff	= Diff(flag, kv.Value);
						if(diff < best_diff){	best_diff	= diff;	best	= kv.Key;	}
					}
				}
				if(best != GvoWorldInfo.Country.Unknown){
					if(is_mine){
						r.my_country		= best;
						r.has_my_country	= true;
					}else{
						r.country		= best;
						r.has_country	= true;
					}
					return;
				}
				// 모르는 국기. 한 번만 묻는다
				lock(m_sync){
					foreach(Bitmap o in m_others){
						if(Diff(flag, o) < FLAG_DIFF_MAX)	return;
					}
					foreach(Bitmap a in m_asked){
						if(Diff(flag, a) < FLAG_DIFF_MAX)	return;
					}
					// 한 번에 하나만 묻는다(도시 국기가 먼저). 못 물은 것은 다음에 다시 온다
					if(m_unknown != null)	return;
					m_asked.Add(new Bitmap(flag));
					m_unknown		= new unknown_flag();
					m_unknown.city	= r.city;
					m_unknown.is_mine	= is_mine;
					m_unknown.image	= new Bitmap(flag);
				}
			}
		}

		/*-------------------------------------------------------------------------
		 국기의 자리를 찾는다: 검은 테두리로 둘러싸인 24x16 사각형
		 near_x 는 "동맹국" 글자의 오른쪽 끝(-1 이면 띠 전체에서 찾는다)
		---------------------------------------------------------------------------*/
		static public bool FindFlag(Bitmap strip, int near_x, out Rectangle rect)
		{
			return FindFlag(strip, near_x, 0, strip.Height - FLAG_H, strip.Width, out rect);
		}
		// y0~y1 은 국기의 위쪽 끝이 있을 수 있는 범위, x_max 는 왼쪽 끝이 있을 수 있는 한계
		static public bool FindFlag(Bitmap strip, int near_x, int y0, int y1, int x_max, out Rectangle rect)
		{
			rect	= Rectangle.Empty;
			int		x0	= (near_x >= 0)? Math.Max(0, near_x - 6): 0;
			int		x1	= (near_x >= 0)? Math.Min(strip.Width - FLAG_W, near_x + 24): strip.Width - FLAG_W;
			x1			= Math.Min(x1, x_max);
			y1			= Math.Min(y1, strip.Height - FLAG_H);
			for(int x=x0; x<=x1; x++){
				for(int y=y0; y<=y1; y++){
					if(!is_flag_at(strip, x, y))	continue;
					rect	= new Rectangle(x, y, FLAG_W, FLAG_H);
					return true;
				}
			}
			return false;
		}
		static private bool is_dark(Color c)
		{
			return (c.R < 48) && (c.G < 48) && (c.B < 48);
		}
		static private bool is_flag_at(Bitmap b, int x, int y)
		{
			// 테두리는 모두 검정
			int	edge	= 0;
			for(int i=0; i<FLAG_W; i++){
				Color	c1	= b.GetPixel(x + i, y), c2	= b.GetPixel(x + i, y + FLAG_H - 1);
				if(!is_dark(c1) || !is_dark(c2))	return false;
				edge	= Math.Max(edge, Math.Max(level(c1), level(c2)));
			}
			for(int j=0; j<FLAG_H; j++){
				Color	c1	= b.GetPixel(x, y + j), c2	= b.GetPixel(x + FLAG_W - 1, y + j);
				if(!is_dark(c1) || !is_dark(c2))	return false;
				edge	= Math.Max(edge, Math.Max(level(c1), level(c2)));
			}
			// 안쪽은 테두리보다 뚜렷이 밝아야 한다(어두워진 국기는 받고, 어두운 장면의 아무 자리는 버린다)
			int	need	= Math.Max(FLAG_DIM, edge * 2 + 8);
			// 안쪽은 대부분 검정이 아니다
			int	bright	= 0;
			for(int j=1; j<FLAG_H-1; j++){
				for(int i=1; i<FLAG_W-1; i++){
					Color	c	= b.GetPixel(x + i, y + j);
					if(level(c) >= need)	bright++;
				}
			}
			return bright >= (FLAG_W - 2) * (FLAG_H - 2) * 6 / 10;
		}

		// 두 국기 그림의 평균 차이(채널당 0~255)
		/*-------------------------------------------------------------------------
		 두 국기 그림의 차이(색 값의 평균 차이)
		 조금 달라진 것은 같은 국기로 본다(사용자 요청 2026-12-26):
		 한 픽셀 밀린 것, 전체가 밝거나 어두워진 것(겹친 창, 밤)은 맞춰서 비교한다.
		 다른 나라의 국기끼리는 그렇게 맞춰도 차이가 크다(시험: 가장 가까운 쌍이 50 이상)
		---------------------------------------------------------------------------*/
		static public int Diff(Bitmap a, Bitmap b)
		{
			if((a.Width != b.Width) || (a.Height != b.Height))	return 255;
			int		w	= a.Width, h	= a.Height;
			int[]	pa	= new int[w * h * 3], pb	= new int[w * h * 3];
			long	la	= 0, lb	= 0;
			for(int y=0; y<h; y++){
				for(int x=0; x<w; x++){
					Color	p	= a.GetPixel(x, y), q	= b.GetPixel(x, y);
					int		k	= (y * w + x) * 3;
					pa[k]	= p.R;	pa[k + 1]	= p.G;	pa[k + 2]	= p.B;
					pb[k]	= q.R;	pb[k + 1]	= q.G;	pb[k + 2]	= q.B;
					if((x > 0) && (y > 0) && (x < w - 1) && (y < h - 1)){
						la	+= p.R + p.G + p.B;
						lb	+= q.R + q.G + q.B;
					}
				}
			}
			// 밝기의 비(너무 다르면 맞추지 않는다)
			double	gain	= (la > 0)? (double)lb / la: 1;
			// 겹친 창 아래에서는 국기가 절반 밑으로 어두워진다(사용자 지적 2026-12-26). 넉넉히 맞춘다
			if((gain < 0.3) || (gain > 3.4))	gain	= 1;
			int		best	= 255;
			foreach(double g in new double[]{ 1, gain }){
				for(int dy=-1; dy<=1; dy++){
					for(int dx=-1; dx<=1; dx++){
						long	sum	= 0;
						int		n	= 0;
						// 테두리 안쪽에서 한 줄 더 들어간 범위(밀어도 테두리에 닿지 않게)
						for(int y=2; y<h-2; y++){
							for(int x=2; x<w-2; x++){
								int	k1	= (y * w + x) * 3, k2	= ((y + dy) * w + (x + dx)) * 3;
								for(int c=0; c<3; c++){
									int	v	= (int)(pa[k1 + c] * g);
									if(v > 255)	v	= 255;
									sum	+= Math.Abs(v - pb[k2 + c]);
								}
								n	+= 3;
							}
						}
						int	d	= (int)(sum / n);
						if(d < best)	best	= d;
					}
				}
				if(g == gain)	break;
			}
			return best;
		}
	}
}
