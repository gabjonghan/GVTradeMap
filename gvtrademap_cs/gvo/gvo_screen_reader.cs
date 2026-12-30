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
		private Thread			m_thread;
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
			m_flag_path		= flag_path;
			load_flags();

			m_thread				= new Thread(new ThreadStart(thread_proc));
			m_thread.IsBackground	= true;
			m_thread.Name			= "screen reader";
			m_thread.Start();
		}

		public void Dispose()
		{
			m_exit.Set();
			if(m_thread != null)	m_thread.Join(3000);
			m_thread	= null;
		}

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
		private List<trade_row>	m_trade_rows;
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
			if(m_lib.setting.read_sea && (SeaNames != null)){
				List<gvo_sea_reader.change>	seas	= m_sea_reader.Read(lines, SeaNames);
				lock(m_sync){	m_sea_changes.AddRange(seas);	}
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
				List<trade_row>	r	= m_trade_rows;
				m_trade_rows	= null;
				return r;
			}
		}
		private void read_trade(Bitmap full)
		{
			List<int>		trends	= new List<int>();
			List<Rectangle>	arrows	= FindArrows(full, trends);
			if((arrows.Count < 1) || (arrows.Count > 12)){
				m_trade_key	= "";
				return;
			}
			// 화살표의 자리와 가격 글자 자리의 밝기 합이 같으면 다시 읽지 않는다
			System.Text.StringBuilder	key	= new System.Text.StringBuilder();
			for(int k=0; k<arrows.Count; k++){
				Rectangle	a	= arrows[k];
				int			sum	= 0;
				for(int x=a.Left-150; x<a.Left-10; x+=2){
					for(int y=a.Top-6; y<a.Top+10; y+=2){
						if((x < 0) || (y < 0) || (x >= full.Width) || (y >= full.Height))	continue;
						sum	+= full.GetPixel(x, y).G >> 4;
					}
				}
				key.Append(a.X).Append(',').Append(a.Y).Append(',').Append(trends[k]).Append(',').Append(sum).Append(';');
			}
			if(key.ToString() == m_trade_key)	return;
			m_trade_key	= key.ToString();
			List<trade_row>	rows	= ReadTradeRows(full, m_ocr);
			if(rows.Count <= 0){
				s_trade_status	= "시세 화살표 " + arrows.Count.ToString() + "개를 찾았지만 가격을 읽지 못함 (" + DateTime.Now.ToString("HH:mm:ss") + ")";
				return;
			}
			lock(m_sync){	m_trade_rows	= rows;	}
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
					image.Save(Path.Combine(m_flag_path, "other_" + m_others.Count.ToString() + ".png"), ImageFormat.Png);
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
			while(!m_exit.WaitOne(INTERVAL)){
				if(!m_lib.setting.read_game_screen)	continue;
				try{
					read_once();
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
				read_tips(full);
				read_trade(full);
				read_chat(full);
				read_build_window(full);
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
						r	= Analyze(line, m_ocr, m_city_names);
						m_line_has		= true;
						m_line_sum		= sum;
						m_line_result	= (r == null)? null: copy_result(r);
						m_line_flag_x	= t_flag_x;
					}
					t_flag_x	= m_line_flag_x;
				}
				// 바다 위에서는 도시 이름 줄이 없지만 캐릭터 국기는 읽는다
				if(r == null)	r	= new result();
				set_status((r.city == "")? "도시 이름 줄 없음": r.city + (r.is_in_town? " (도시 안)": " 항구"));
				if(r.is_in_town && !r.is_plain)	read_flag(strip, r, false);		// 본거지·영지의 국기는 동맹국이 아니다
				read_flag(strip, r, true);

				string	key	= r.city + "/" + r.is_in_town.ToString() + "/" + r.country.ToString() + "/" + r.has_country.ToString()
								+ "/" + r.my_country.ToString() + "/" + r.has_my_country.ToString();
				lock(m_sync){
					if(key == m_last_key)	return;
					m_last_key	= key;
					m_result	= r;
				}
			}
		}

		/*-------------------------------------------------------------------------
		 게임 창 왼쪽 위의 띠를 캡처한다
		 gvo_capture_base 와 같은 방식(창의 DC, Aero 설정이면 데스크톱의 DC)
		---------------------------------------------------------------------------*/
		private Bitmap capture_window()
		{
			Rectangle	rect;
			IntPtr		hwnd	= gvo_capture_base.FindGvoWindow(out rect, !m_lib.setting.windows_vista_aero);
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
			public int		price;
			public int		percent;
			public int		trend;		// 1 오름, 2 보합, 3 내림(market_price.trend 와 같다)
			public bool		is_sell;	// 매각 창의 줄
			public bool		is_matched;	// 이름을 그림으로 맞췄다(목록에 있는 이름 그대로다)
			public Rectangle	arrow;
		}
		static private readonly int[][]	ARROW_COLORS	= new int[][]{
			new int[]{ 245, 147, 51, 1 }, new int[]{ 183, 247, 53, 2 }, new int[]{ 0, 199, 171, 3 },
			// 재고가 0 인 줄은 글자와 화살표가 절반 밝기다. 추이에 DIM 을 더해 구분한다
			new int[]{ 123, 74, 24, 1 + DIM }, new int[]{ 92, 124, 27, 2 + DIM }, new int[]{ 0, 100, 86, 3 + DIM },
		};
		private const int	DIM	= 10;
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
				if((counts[k] >= 10) && (counts[k] <= 40) && (list[k].Width <= 12) && (list[k].Height <= 12))	continue;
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
			for(int k=0; k<arrows.Count; k++){
				Rectangle	a		= arrows[k];
				Rectangle	area	= Rectangle.Intersect(new Rectangle(a.Left - 190, a.Top - 30, 186, 46), new Rectangle(0, 0, full.Width, full.Height));
				if((area.Width < 100) || (area.Height < 30))	continue;
				trade_row	row	= null;
				bool		is_dim	= trends[k] > DIM;
				foreach(int scale in new int[]{ 4, 3 }){
					using(Bitmap crop = full.Clone(area, PixelFormat.Format32bppArgb)){
						if(is_dim)	brighten(crop, 1.75);		// 흐린 글자는 밝게 해서 읽는다
						using(Bitmap big = WinOcr.Enlarge(crop, scale, 40)){
							row	= parse_trade_row(ocr.Read(big));
						}
					}
					if(row != null)	break;
				}
				if(row == null)	continue;
				row.trend	= trends[k] % DIM;
				row.arrow	= a;
				// 이름은 따로 한 번 더 읽는다(두 글자 이름은 가격과 함께 읽으면 빠진다)
				// 이름: 교역품 이름을 게임 글꼴로 그려 화면과 겹쳐 본다. 맞는 것이 없을 때만 글자 인식으로 읽는다
				string	matched	= match_item_name(full, a, is_dim? 120: 150);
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
				bool	is_sell	= false;
				foreach(int scale in new int[]{ 3, 4, 2 }){
					string	t	= "";
					using(Bitmap crop = full.Clone(head, PixelFormat.Format32bppArgb))
					using(Bitmap big = WinOcr.Enlarge(crop, scale, 40)){
						foreach(WinOcr.Line l in ocr.Read(big))	t	+= l.text.Replace(" ", "");
					}
					if((t.IndexOf("매각", StringComparison.Ordinal) >= 0) || (t.IndexOf("각할교역", StringComparison.Ordinal) >= 0)){	is_sell	= true;	break;	}
					if(t.IndexOf("구입", StringComparison.Ordinal) >= 0)	break;
				}
				foreach(trade_row r in rows)	r.is_sell	= is_sell;
			}
			return rows;
		}
		/*-------------------------------------------------------------------------
		 품목 이름을 읽는다
		 밝은 글자만 검게 옮기고 옆으로 두 번 이어 붙여 읽는다(짧은 글은 글자 인식이 빠뜨린다)
		---------------------------------------------------------------------------*/
		// 그림으로 맞출 교역품 이름(앱이 시작할 때 넣는다)
		static private string[]	s_item_names;
		static public void SetItemNames(string[] names){	s_item_names	= names;	}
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
			string[]	names	= s_item_names;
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
