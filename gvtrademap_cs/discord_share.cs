/*-------------------------------------------------------------------------

 디스코드 채널의 웹훅으로 방 사람들과 정보를 나눈다(동맹국, 폭락·폭등 …)

 웹훅 주소 하나로 쓰고 읽는다. 봇 토큰은 쓰지 않는다(디스코드 개발자 약관이 토큰을 남과 나누지 못하게 한다).
 웹훅은 채널의 다른 글은 읽지 못하고 자기가 올린 메시지만 번호로 읽고 고칠 수 있으므로,
 "상태판" 메시지 하나를 두고 거기 붙인 state.txt 를 모두가 읽고 덮어쓴다.
 상태판의 번호는 웹훅의 이름("GVTM#번호")에 적어 두어 주소만 아는 사람도 찾을 수 있게 한다.
 사람이 읽을 글은 따로 한 줄씩 올린다(설정으로 끌 수 있다).

 state.txt 의 한 줄: 종류<탭>서버<탭>도시<탭>항목<탭>값<탭>시각(UTC ticks)
 같은 (종류, 서버, 도시, 항목)은 시각이 늦은 것이 이긴다.
 같은 값이 5분 안에 이미 올라와 있으면 다시 올리지 않는다(사용자 요청 2026-12-25).

 별도 스레드에서 돈다. 받은 것은 TakeReceived 로 주 스레드가 가져간다.
 실제 웹훅으로 보내기·받기·5분 건너뛰기를 확인했다(2026-12-25). 웹훅 정보 읽기의 한도는 1초에 5번으로 나왔다.
 여러 사람이 동시에 고치면 둘 다 같은 rev 를 쓰므로 붙인 파일의 번호까지 함께 본다(board_mark). 먼저 쓴 쪽은 다음에 읽을 때
 제 것이 빠진 것을 알고 다시 올린다(가짜 웹훅으로 확인 2027-01-02).

---------------------------------------------------------------------------*/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace gvtrademap_cs
{
	public class discord_share : IDisposable
	{
		public const string		KIND_ALLY	= "동맹";			// 항목 "", 값 나라 이름
		public const string		KIND_MARKET	= "폭락폭등";		// 항목 품목 종류, 값 상태(대폭락 …)
		public const string		KIND_PRICE		= "시세";			// 항목은 "품목|매입" 또는 "품목|매각", 값은 "155상 1234 에스파니아"(market_price.ToShareValue)
		public const string		KIND_SEA		= "해역";			// 해역 변동(도시 칸에 해역 이름, 값은 위험해역·안전해역·무법해역)
		private const double	SKIP_MINUTES	= 5;			// 같은 값이 이 안에 올라와 있으면 보내지 않는다
		private const int		POLL_SECONDS	= 60;
		private const int		SEND_GAP_SECONDS	= 180;		// 자동으로 보낸 뒤 이만큼은 다시 보내지 않는다(사용자 요청 2026-12-25. 그동안 바뀐 것은 모아서 마지막 값만)
		private const int		SEND_SECONDS	= 20;			// 보낼 것을 이만큼 모아서 한 번에 보낸다
		private const double	MARKET_KEEP_HOURS	= 3;
		private const double	PRICE_KEEP_DAYS		= 7;			// market_price 와 같다. 지우지 않으면 상태판이 끝없이 커진다
		private const string	BOARD_PREFIX	= "교역Map#";		// 웹후크 이름 = 이것 + 상태판 글의 번호(사용자 결정 2026-12-25)
		private static readonly string[]	BOARD_PREFIX_OLD	= new string[]{ "GVTM#", "교역맵공유봇#" };	// 전에 쓰던 이름. 보이면 새 이름으로 바꾼다
		private const string	BOARD_TEXT		= "교역MAP 공유 상태판입니다. 앱이 관리하므로 지우거나 고치지 마세요. rev=";
		private const string	USER_AGENT		= "DiscordBot (gvtrademap_cs, 1.0)";

		public class entry
		{
			public string	kind	= "";
			public string	server	= "";
			public string	city	= "";
			public string	key		= "";
			public string	value	= "";
			public DateTime	time	= DateTime.UtcNow;		// UTC
			public bool		is_mine;						// 이 앱이 올린 것
			public string	who		= "";					// 올린 사람의 ID(무작위 값. 없을 수 있다)

			public string Id{	get{	return kind + "\t" + server + "\t" + city + "\t" + key;	}}
			public string ToLine()
			{
				return Id + "\t" + value + "\t" + time.Ticks.ToString() + "\t" + who;
			}
			static public entry Parse(string line)
			{
				string[]	s	= line.Split('\t');
				long		ticks;
				if((s.Length < 6) || !long.TryParse(s[5], out ticks))	return null;
				if((ticks < DateTime.MinValue.Ticks) || (ticks > DateTime.MaxValue.Ticks))	return null;
				entry	e	= new entry();
				e.kind		= s[0];	e.server	= s[1];	e.city	= s[2];	e.key	= s[3];	e.value	= s[4];
				e.time		= new DateTime(ticks, DateTimeKind.Utc);
				if(s.Length > 6)	e.who	= s[6];
				return e;
			}
			// 채널에 올리는, 사람이 읽을 한 줄
			public string ToText()
			{
				return text() + ((who != "")? "  (" + who + ")": "");
			}
			private string text()
			{
				if(kind == KIND_ALLY)	return "[" + server + "] " + city + " 동맹국: " + value;
				if(kind == KIND_MARKET)	return "[" + server + "] " + city + " " + key + " " + value;
				if(kind == KIND_PRICE)	return "[" + server + "] " + city + " " + key.Replace("|", " ") + " " + price_text();
				if(kind == KIND_SEA)	return "[" + server + "] " + city + ": " + value;
				return "[" + server + "] " + city + " " + kind + " " + key + " " + value;
			}
			// "115상 883 프랑스" → "115%↑ 883 (프랑스)". 가격을 모르면(0. 시세 창의 인근 도시) 적지 않는다
			private string price_text()
			{
				int					price, percent;
				market_price.trend	tr;
				string				country, grade;
				if(!market_price.TryParseShareValue(value, out price, out percent, out tr, out country, out grade))	return value;
				string	r	= (grade != "")? grade: percent.ToString() + "%" + ((tr == market_price.trend.up)? "↑": (tr == market_price.trend.down)? "↓": "");
				return r + ((price > 0)? " " + price.ToString("#,0"): "") + ((country != "")? " (" + country + ")": "");
			}
		}

		private GlobalSettings		m_setting;
		private Thread				m_thread;
		private ManualResetEvent	m_exit	= new ManualResetEvent(false);
		private object				m_sync	= new object();
		private Dictionary<string, entry>	m_state	= new Dictionary<string, entry>();
		private List<entry>			m_pending	= new List<entry>();
		private List<entry>			m_received	= new List<entry>();
		private string				m_status	= "";
		private string				m_rev		= null;		// 마지막으로 읽은 상태판의 rev
		private string				m_last_url	= "";
		private bool				m_need_push;			// 내 것이 상태판에 없다(다른 사람의 갱신에 덮였다)
		private bool				m_send_now;				// 수동 보내기를 눌렀다

		public string Status{	get{	lock(m_sync){	return m_status;	}}}

		public discord_share(GlobalSettings setting)
		{
			m_setting	= setting;
			ServicePointManager.SecurityProtocol	|= (SecurityProtocolType)3072;		// TLS 1.2
			m_thread				= new Thread(new ThreadStart(thread_proc));
			m_thread.IsBackground	= true;
			m_thread.Name			= "discord share";
			m_thread.Start();
		}
		public void Dispose()
		{
			m_exit.Set();
			if(m_thread != null)	m_thread.Join(3000);
			m_thread	= null;
		}

		// 알릴 것을 넣는다(주 스레드)
		private List<entry>			m_held	= new List<entry>();	// 손으로 바꾼 것. "지금 보내기"를 눌러야 나간다
		public void Report(string kind, string server, string city, string key, string value)
		{
			Report(kind, server, city, key, value, false);
		}
		// is_manual: 화면에서 읽은 것이 아니라 손으로 바꾼 값(잘못 눌렀을 수 있으므로 저절로 보내지 않는다. 사용자 요청 2026-12-25)
		public void Report(string kind, string server, string city, string key, string value, bool is_manual)
		{
			entry	e	= new entry();
			e.kind	= kind;	e.server	= server;	e.city	= city;	e.key	= key;	e.value	= value;
			e.is_mine	= true;
			e.who		= m_setting.discord_user_id;
			if(!m_setting.discord_enable || !m_setting.discord_send)	return;		// 꺼 둔 동안 읽은 것을 나중에 켰을 때 보내지 않는다. 받기만 하는 중에도
			lock(m_sync){
				// 같은 항목은 마지막 값만 둔다
				for(int i=m_pending.Count-1; i>=0; i--){
					if(m_pending[i].Id == e.Id)	m_pending.RemoveAt(i);
				}
				for(int i=m_held.Count-1; i>=0; i--){
					if(m_held[i].Id == e.Id)	m_held.RemoveAt(i);
				}
				if(is_manual)	m_held.Add(e);
				else			m_pending.Add(e);
			}
		}
		// 아직 보내지 않은 것의 수
		public int PendingCount{	get{	lock(m_sync){	return m_pending.Count + m_held.Count;	}}}
		public int HeldCount{		get{	lock(m_sync){	return m_held.Count;	}}}
		// 수동 보내기: 모아 둔 것을 지금 보낸다
		public void SendNow()
		{
			lock(m_sync){
				m_pending.AddRange(m_held);
				m_held.Clear();
			}
			m_send_now	= true;
		}
		// 다른 사람이 올린 것을 가져간다(주 스레드). 없으면 빈 목록
		public List<entry> TakeReceived()
		{
			lock(m_sync){
				List<entry>	r	= m_received;
				m_received		= new List<entry>();
				return r;
			}
		}
		// 다른 사람이 올린 것 모두(지금 상태판에 있는 것)
		public List<entry> GetOthers()
		{
			List<entry>	r	= new List<entry>();
			lock(m_sync){
				foreach(entry e in m_state.Values){
					if(!e.is_mine)	r.Add(e);
				}
			}
			return r;
		}
		// 다른 사람이 올린 것을 모두 다시 받은 것으로 돌린다(서버 고치기를 바꾼 뒤)
		public void Requeue()
		{
			lock(m_sync){
				foreach(entry e in m_state.Values){
					if(!e.is_mine && !m_received.Contains(e))	m_received.Add(e);
				}
			}
		}
		// 주소가 웹훅 주소처럼 생겼는가
		static public bool IsWebhookUrl(string url)
		{
			return Regex.IsMatch(url ?? "", @"^https?://[^/]+/api/(v\d+/)?webhooks/\d+/[\w\-.]+$");
		}

		private void set_status(string s)
		{
			lock(m_sync){	m_status	= DateTime.Now.ToString("HH:mm:ss") + " " + s;	}
		}

		/*-------------------------------------------------------------------------
		 스레드
		---------------------------------------------------------------------------*/
		private void thread_proc()
		{
			DateTime	last_poll	= DateTime.MinValue;
			DateTime	first_pending	= DateTime.MinValue;
			DateTime	last_send		= DateTime.MinValue;
			while(!m_exit.WaitOne(2000)){
				string	url	= (m_setting.discord_webhook ?? "").Trim();
				if(!m_setting.discord_enable || !IsWebhookUrl(url)){
					set_status(m_setting.discord_enable? "웹훅 주소가 없거나 형식이 다릅니다": "꺼짐");
					continue;
				}
				if(url != m_last_url){
					// 방이 바뀌었다
					lock(m_sync){	m_state.Clear();	}
					m_rev		= null;
					m_last_url	= url;
					last_poll	= DateTime.MinValue;
				}
				bool	has_pending;
				lock(m_sync){	has_pending	= m_pending.Count > 0;	}
				if(has_pending && (first_pending == DateTime.MinValue))	first_pending	= DateTime.Now;
				bool	can_send	= m_setting.discord_send && (m_setting.discord_auto || m_send_now);
				bool	is_send		= can_send && ((has_pending && (m_send_now || (((DateTime.Now - first_pending).TotalSeconds >= SEND_SECONDS)
										&& ((DateTime.Now - last_send).TotalSeconds >= SEND_GAP_SECONDS)))) || (m_need_push && (m_send_now || ((DateTime.Now - last_send).TotalSeconds >= SEND_GAP_SECONDS))));
				if(!has_pending)	m_send_now	= false;
				if(!is_send && ((DateTime.Now - last_poll).TotalSeconds < POLL_SECONDS))	continue;
				try{
					sync(url, is_send);
				}catch(WebException ex){
					HttpWebResponse	res	= ex.Response as HttpWebResponse;
					set_status("실패: " + ((res != null)? ((int)res.StatusCode).ToString() + " ": "") + ex.Message);
				}catch(Exception ex){
					set_status("실패: " + ex.Message);
				}
				last_poll	= DateTime.Now;
				if(is_send){
					first_pending	= DateTime.MinValue;
					last_send		= DateTime.Now;
					m_send_now		= false;
				}
			}
		}

		/*-------------------------------------------------------------------------
		 상태판을 읽어 합치고, 보낼 것이 있으면 덮어쓴다
		---------------------------------------------------------------------------*/
		private void sync(string url, bool is_send)
		{
			// 상태판 찾기
			string	board_id	= null;
			Hashtable	hook	= json_parse(http("GET", url, null, null)) as Hashtable;
			if(hook == null)	throw new Exception("웹훅 정보를 읽지 못했습니다");
			string	name	= hook["name"] as string;
			if((name != null) && name.StartsWith(BOARD_PREFIX))	board_id	= name.Substring(BOARD_PREFIX.Length);
			else if(name != null){
				foreach(string old in BOARD_PREFIX_OLD){
					if(!name.StartsWith(old))	continue;
					board_id	= name.Substring(old.Length);
					http("PATCH", url, "application/json", Encoding.UTF8.GetBytes("{\"name\":\"" + BOARD_PREFIX + board_id + "\"}"));
					break;
				}
			}

			int		rev	= 0;
			if(board_id != null){
				Hashtable	msg	= null;
				try{
					msg	= json_parse(http("GET", url + "/messages/" + board_id, null, null)) as Hashtable;
				}catch(WebException ex){
					HttpWebResponse	res	= ex.Response as HttpWebResponse;
					if((res == null) || (res.StatusCode != HttpStatusCode.NotFound))	throw;
					board_id	= null;		// 상태판이 지워졌다. 다시 만든다
				}
				if(msg != null){
					Match	m	= Regex.Match((msg["content"] as string) ?? "", @"rev=(\d+)");
					if(m.Success)	int.TryParse(m.Groups[1].Value, out rev);
					string	mark	= board_mark(msg);
					if(m_rev != mark){
						ArrayList	att	= msg["attachments"] as ArrayList;
						if((att != null) && (att.Count > 0)){
							string	file_url	= ((Hashtable)att[0])["url"] as string;
							merge_remote(http("GET", file_url, null, null));
						}
						m_rev	= mark;
					}
				}
			}

			// 보낼 것. 같은 값이 5분 안에 올라와 있으면 뺀다
			List<entry>	changed	= new List<entry>();
			if(is_send){
				lock(m_sync){
					foreach(entry p in m_pending){
						entry	old;
						if(m_state.TryGetValue(p.Id, out old)){
							if(old.time > p.time)	continue;
							if((old.value == p.value) && ((p.time - old.time).TotalMinutes < SKIP_MINUTES))	continue;
						}
						m_state[p.Id]	= p;
						changed.Add(p);
					}
					m_pending.Clear();
				}
				if(changed.Count > 0)	m_need_push	= true;		// 보내다 실패하면 다음에 다시 올린다
			}
			if((changed.Count > 0) || m_need_push || (is_send && (board_id == null) && (m_state.Count > 0))){
				string	text	= build_state();
				string	head	= BOARD_TEXT + (rev + 1).ToString();
				Hashtable	made;
				if(board_id == null){
					made	= json_parse(http_file("POST", url + "?wait=true", head, text)) as Hashtable;
					board_id	= (made != null)? made["id"] as string: null;
					if(board_id == null)	throw new Exception("상태판을 만들지 못했습니다");
					http("PATCH", url, "application/json", Encoding.UTF8.GetBytes("{\"name\":\"" + BOARD_PREFIX + board_id + "\"}"));
				}else{
					made	= json_parse(http_file("PATCH", url + "/messages/" + board_id, head, text)) as Hashtable;
				}
				m_rev		= (made != null)? board_mark(made): null;
				m_need_push	= false;

				// 사람이 읽을 글
				if(m_setting.discord_post_text && (changed.Count > 0)){
					StringBuilder	sb	= new StringBuilder();
					int				n	= 0;
					foreach(entry e in changed){
						if(sb.Length + e.ToText().Length > 1800){	sb.Append("외 " + (changed.Count - n).ToString() + "건");	break;	}
						sb.Append(e.ToText()).Append('\n');
						n++;
					}
					http("POST", url, "application/json", Encoding.UTF8.GetBytes("{\"content\":" + json_string(sb.ToString().TrimEnd()) + "}"));
				}
			}
			int	count;
			lock(m_sync){	count	= m_state.Count;	}
			set_status("연결됨 (공유 중인 항목 " + count.ToString() + " 건" + ((changed.Count > 0)? ", 방금 " + changed.Count.ToString() + " 건 보냄": "") + ")");
		}

		// 상태판이 바뀌었는지 보는 값: rev 와 붙인 파일의 번호(고칠 때마다 새로 붙는다)
		static private string board_mark(Hashtable msg)
		{
			ArrayList	att	= msg["attachments"] as ArrayList;
			Hashtable	a	= ((att != null) && (att.Count > 0))? att[0] as Hashtable: null;
			return Regex.Match((msg["content"] as string) ?? "", @"rev=(\d+)").Groups[1].Value + "/" + ((a != null)? a["id"] as string: "");
		}
		// 상태판의 내용을 합친다. 새로 알게 된 것은 m_received 에 넣는다
		private void merge_remote(string text)
		{
			Dictionary<string, entry>	remote	= new Dictionary<string, entry>();
			foreach(string line in text.Split('\n')){
				entry	e	= entry.Parse(line.TrimEnd('\r'));
				if(e != null)	remote[e.Id]	= e;
			}
			lock(m_sync){
				foreach(entry e in remote.Values){
					entry	old;
					if(m_state.TryGetValue(e.Id, out old) && (old.time >= e.time))	continue;
					m_state[e.Id]	= e;
					m_received.Add(e);
				}
				// 내가 올린 것이 상태판에 없거나 더 옛것이면 다시 올린다(동시에 고쳐서 덮인 경우)
				foreach(entry e in m_state.Values){
					if(!e.is_mine || is_expired(e))	continue;
					entry	r;
					if(!remote.TryGetValue(e.Id, out r) || (r.time < e.time))	m_need_push	= true;
				}
			}
		}
		static private bool is_expired(entry e)
		{
			double	hours	= (DateTime.UtcNow - e.time).TotalHours;
			return (e.kind == KIND_MARKET)? (hours > MARKET_KEEP_HOURS): (e.kind == KIND_PRICE) && (hours > PRICE_KEEP_DAYS * 24);
		}
		private string build_state()
		{
			StringBuilder	sb	= new StringBuilder();
			lock(m_sync){
				foreach(entry e in m_state.Values){
					if(is_expired(e))	continue;
					sb.Append(e.ToLine()).Append('\n');
				}
			}
			return sb.ToString();
		}

		/*-------------------------------------------------------------------------
		 HTTP
		 429 면 서버가 말한 시간만큼 기다렸다가 한 번 더 한다
		---------------------------------------------------------------------------*/
		private string http(string method, string url, string content_type, byte[] body)
		{
			for(int retry=0; ; retry++){
				HttpWebRequest	req	= (HttpWebRequest)WebRequest.Create(url);
				req.Method		= method;
				req.UserAgent	= USER_AGENT;
				req.Timeout		= 15000;
				if(body != null){
					req.ContentType		= content_type;
					req.ContentLength	= body.Length;
					using(Stream s = req.GetRequestStream()){	s.Write(body, 0, body.Length);	}
				}
				try{
					using(HttpWebResponse res = (HttpWebResponse)req.GetResponse())
					using(StreamReader r = new StreamReader(res.GetResponseStream(), Encoding.UTF8)){
						string	text	= r.ReadToEnd();
						// 남은 횟수가 없으면 풀릴 때까지 쉰다
						double	wait;
						if((res.Headers["X-RateLimit-Remaining"] == "0")
							&& double.TryParse(res.Headers["X-RateLimit-Reset-After"], NumberStyles.Float, CultureInfo.InvariantCulture, out wait)){
							m_exit.WaitOne((int)(Math.Min(wait, 30) * 1000));
						}
						return text;
					}
				}catch(WebException ex){
					HttpWebResponse	res	= ex.Response as HttpWebResponse;
					if((res == null) || ((int)res.StatusCode != 429) || (retry >= 1))	throw;
					double	wait	= 5;
					double.TryParse(res.Headers["Retry-After"], NumberStyles.Float, CultureInfo.InvariantCulture, out wait);
					if(m_exit.WaitOne((int)(Math.Min(Math.Max(wait, 1), 60) * 1000)))	throw;
				}
			}
		}
		// 글(content)과 state.txt 를 함께 보낸다
		private string http_file(string method, string url, string content, string file_text)
		{
			string	boundary	= "----gvtm" + DateTime.Now.Ticks.ToString("x");
			using(MemoryStream ms = new MemoryStream()){
				string	json	= "{\"content\":" + json_string(content) + ",\"attachments\":[{\"id\":0,\"filename\":\"state.txt\"}]}";
				write(ms, "--" + boundary + "\r\nContent-Disposition: form-data; name=\"payload_json\"\r\nContent-Type: application/json\r\n\r\n" + json + "\r\n");
				write(ms, "--" + boundary + "\r\nContent-Disposition: form-data; name=\"files[0]\"; filename=\"state.txt\"\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n" + file_text + "\r\n");
				write(ms, "--" + boundary + "--\r\n");
				return http(method, url, "multipart/form-data; boundary=" + boundary, ms.ToArray());
			}
		}
		static private void write(Stream s, string text)
		{
			byte[]	b	= Encoding.UTF8.GetBytes(text);
			s.Write(b, 0, b.Length);
		}

		/*-------------------------------------------------------------------------
		 JSON (이 빌드는 JSON 라이브러리를 참조하지 않는다)
		 객체는 Hashtable, 배열은 ArrayList, 문자열은 string, 그 밖은 글자 그대로의 string
		---------------------------------------------------------------------------*/
		static public string json_string(string s)
		{
			StringBuilder	sb	= new StringBuilder("\"");
			foreach(char c in s){
				if(c == '"')		sb.Append("\\\"");
				else if(c == '\\')	sb.Append("\\\\");
				else if(c == '\n')	sb.Append("\\n");
				else if(c == '\r')	sb.Append("\\r");
				else if(c == '\t')	sb.Append("\\t");
				else if(c < ' ')	sb.Append("\\u" + ((int)c).ToString("x4"));
				else				sb.Append(c);
			}
			return sb.Append('"').ToString();
		}
		static public object json_parse(string text)
		{
			int	pos	= 0;
			try{
				return json_value(text, ref pos);
			}catch{
				return null;
			}
		}
		static private void json_skip(string t, ref int p)
		{
			while((p < t.Length) && char.IsWhiteSpace(t[p]))	p++;
		}
		static private object json_value(string t, ref int p)
		{
			json_skip(t, ref p);
			char	c	= t[p];
			if(c == '{'){
				Hashtable	h	= new Hashtable();
				p++;
				json_skip(t, ref p);
				if(t[p] == '}'){	p++;	return h;	}
				for(;;){
					json_skip(t, ref p);
					string	key	= json_str(t, ref p);
					json_skip(t, ref p);
					p++;		// :
					h[key]	= json_value(t, ref p);
					json_skip(t, ref p);
					if(t[p++] == '}')	return h;
				}
			}
			if(c == '['){
				ArrayList	a	= new ArrayList();
				p++;
				json_skip(t, ref p);
				if(t[p] == ']'){	p++;	return a;	}
				for(;;){
					a.Add(json_value(t, ref p));
					json_skip(t, ref p);
					if(t[p++] == ']')	return a;
				}
			}
			if(c == '"')	return json_str(t, ref p);
			int	start	= p;
			while((p < t.Length) && (",}] \r\n\t".IndexOf(t[p]) < 0))	p++;
			string	word	= t.Substring(start, p - start);
			return (word == "null")? null: word;
		}
		static private string json_str(string t, ref int p)
		{
			StringBuilder	sb	= new StringBuilder();
			p++;		// "
			while(t[p] != '"'){
				char	c	= t[p++];
				if(c != '\\'){	sb.Append(c);	continue;	}
				c	= t[p++];
				switch(c){
				case 'n':	sb.Append('\n');	break;
				case 'r':	sb.Append('\r');	break;
				case 't':	sb.Append('\t');	break;
				case 'b':	sb.Append('\b');	break;
				case 'f':	sb.Append('\f');	break;
				case 'u':	sb.Append((char)int.Parse(t.Substring(p, 4), NumberStyles.HexNumber));	p += 4;	break;
				default:	sb.Append(c);		break;
				}
			}
			p++;
			return sb.ToString();
		}
	}
}
