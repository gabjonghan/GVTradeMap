/*-------------------------------------------------------------------------

 게임 자료
 database\gameinfo\*.txt 를 읽어 분류별로 관리한다
 파일 하나가 분류 하나이며, 파일을 추가하면 분류가 늘어난다

 파일명	정렬 순서 "숫자_" 뒤가 분류명이 된다
 이름=x,y	좌표. 지도에 표시할 수 있다. 이름은 생략 가능
 // 제목	이후 좌표의 구역명
 그 밖의 줄	설명문

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;


using directx;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class game_info
	{
		// 지도의 점은 모양으로 종류를, 색으로 세부 분류를 나눈다(docs/design/legend_recommend.png)
		//   도시: 네모·겹원·별(빨강, 이슬람권 파랑. 내륙 도시는 작은 자홍 네모, 개척도시는 작은 초록 네모)
		//   걸어 들어가는 곳: 원(상륙지 하늘, 교외 주황, 2차 필드 자홍, 농장 초록)
		//   게임 자료: 그 밖의 모양 + 짙은 색. 지도를 BADGE_ZOOM 이상 키우면 같은 색의 글자 배지
		// 흰 모양 위에 색을 입힌 것을 겹쳐 그리므로 색마다 그림을 두지 않는다
		private class style
		{
			public string	keyword;	// 분류 이름에 들어 있는 말
			public int		shape;		// icons.map_shape_diamond 부터의 순서
			public Color	color;
			public string	letter;		// 글자 배지에 쓰는 한 글자
			public style(string _keyword, int _shape, int r, int g, int b, string _letter)
			{
				keyword	= _keyword;	shape	= _shape;	color	= Color.FromArgb(255, r, g, b);	letter	= _letter;
			}
		}
		private const int SHAPE_DIAMOND = 0, SHAPE_TRI_DOWN = 1, SHAPE_TRI_UP = 2, SHAPE_STAR = 3, SHAPE_PLUS = 4,
							SHAPE_X = 5, SHAPE_FLAG = 6, SHAPE_PIN = 7, SHAPE_ARCH = 8;
		// 뜻이 닿는 모양을 고른다(천문=별, 보물지도=가위표, 조사=깃발, 퀘스트=핀, 던전=아치)
		static readonly style[] STYLES = new style[]{
			new style("트레져",	SHAPE_X,		183,  28,  28, "트"),	// 진빨강
			new style("추구",	SHAPE_PIN,		  0, 121, 107, "추"),	// 청록
			new style("레거시",	SHAPE_STAR,		123,  31, 162, "레"),	// 자주(자리가 없어 지도에는 나오지 않는다)
			new style("침몰",	SHAPE_DIAMOND,	139,  69,  19, "침"),	// 갈색
			new style("낚시",	SHAPE_TRI_DOWN,	 30, 100, 230, "낚"),	// 파랑(2차 필드가 쓰던 색)
			new style("기상",	SHAPE_TRI_UP,	126,  87, 194, "기"),	// 보라
			new style("천문",	SHAPE_STAR,		 40,  53, 147, "천"),	// 남색
			new style("별자리",	SHAPE_STAR,		 40,  53, 147, "별"),
			new style("발견물",	SHAPE_PLUS,		216,  27,  96, "발"),	// 진분홍
			new style("보물",	SHAPE_X,		214, 158,   0, "보"),	// 금색(농장이 쓰던 노랑 계열)
			new style("재조사",	SHAPE_FLAG,		255, 112,  16, "육"),	// 주황
			new style("육지",	SHAPE_FLAG,		255, 112,  16, "육"),
			new style("해역",	SHAPE_FLAG,		  0, 145, 200, "해"),	// 하늘(육지조사와 같은 깃발)
			new style("퀘스트",	SHAPE_PIN,		 56,  56,  56, "퀘"),	// 먹색
			new style("던전",	SHAPE_ARCH,		109,  76,  65, "던"),	// 밤색
		};
		// 위에 없는 분류(사용자가 넣은 파일)가 차례로 받는 색
		static readonly Color[] EXTRA_COLORS = new Color[]{
			Color.FromArgb(255,   0, 150, 136),		// 청록
			Color.FromArgb(255, 104, 159,  56),		// 풀색
			Color.FromArgb(255, 240,  98, 146),		// 분홍
			Color.FromArgb(255,   0, 105,  92),		// 짙은 청록
		};
		private const float CHECK_SCALE = 1.5f;		// 끝낸 표시의 크기
		private const float BADGE_ZOOM = 2.0f;		// 이 배율부터 글자 배지로 그린다
		private const float LETTER_SCALE = 2.0f;	// 글자 배지의 크기(점의 몇 배)
		// 모양의 윤곽(가운데 0, 반지름 1). 메뉴의 범례 그림에 쓴다. icons 의 map_shape_* 와 같은 순서
		static public PointF[] GetShapePoints(int shape)
		{
			switch(shape % icons.SHAPE_COUNT){
			case SHAPE_DIAMOND:		return ring(4, -90, 1);
			case SHAPE_TRI_DOWN:	return ring(3, 90, 1);
			case SHAPE_TRI_UP:		return ring(3, -90, 1);
			case SHAPE_STAR:		return ring(10, -90, 0.52f);
			case SHAPE_PLUS:		return plus(false);
			case SHAPE_X:			return plus(true);
			case SHAPE_FLAG:
				return new PointF[]{ new PointF(-.8f, -1), new PointF(-.42f, -1), new PointF(-.42f, -.88f), new PointF(.95f, -.38f),
									new PointF(-.42f, .12f), new PointF(-.42f, 1), new PointF(-.8f, 1) };
			case SHAPE_PIN:{
					List<PointF>	pts	= new List<PointF>();
					pts.Add(new PointF(0, 1));
					for(int i=0; i<13; i++){
						double	a	= (150 + i * 20) * Math.PI / 180;
						pts.Add(new PointF((float)Math.Cos(a) * .82f, -.22f + (float)Math.Sin(a) * .82f));
					}
					return pts.ToArray();
				}
			default:{
					List<PointF>	pts	= new List<PointF>();
					pts.Add(new PointF(-.8f, .92f));
					for(int i=0; i<10; i++){
						double	a	= (180 + i * 20) * Math.PI / 180;
						pts.Add(new PointF((float)Math.Cos(a) * .8f, -.12f + (float)Math.Sin(a) * .8f));
					}
					pts.Add(new PointF(.8f, .92f));
					return pts.ToArray();
				}
			}
		}
		static private PointF[] plus(bool is_rotate)
		{
			float	w	= is_rotate? 0.38f: 0.42f;
			PointF[]	pts	= new PointF[]{
				new PointF(-w, -1), new PointF(w, -1), new PointF(w, -w), new PointF(1, -w), new PointF(1, w), new PointF(w, w),
				new PointF(w, 1), new PointF(-w, 1), new PointF(-w, w), new PointF(-1, w), new PointF(-1, -w), new PointF(-w, -w) };
			if(!is_rotate)	return pts;
			for(int i=0; i<pts.Length; i++){
				pts[i]	= new PointF((pts[i].X - pts[i].Y) * 0.7071f, (pts[i].X + pts[i].Y) * 0.7071f);
			}
			return pts;
		}
		static private PointF[] ring(int n, float start, float inner)
		{
			PointF[]	pts	= new PointF[n];
			for(int i=0; i<n; i++){
				double	a	= (start + i * 360.0 / n) * Math.PI / 180;
				float	r	= ((i % 2) == 0)? 1: inner;
				pts[i]	= new PointF((float)Math.Cos(a) * r, (float)Math.Sin(a) * r);
			}
			return pts;
		}
		private const float COLOR_DOT_SCALE = 0.8f;	// 흰 점 위에 겹치는 색 점의 크기
		private const float HIT_SIZE = 6f;		// 툴팁 판정 크기(화면 픽셀)

		/*-------------------------------------------------------------------------
		 좌표
		---------------------------------------------------------------------------*/
		public class point
		{
			public string	name;
			public string	group;
			public Point	gpos;		// 게임 좌표
			public bool		has_pos	= true;		// false 면 자리를 모르는 항목(이름=- 로 적는다. 목록에만 나온다)
			public string	note	= "";		// 목록의 내용 칸에 쓰는 한 줄(얻는 곳, 수치 등)
			public string	detail	= "";		// 상세 칸에 쓰는 글
			public group_info	g	= new group_info();		// 구역에 딸린 값(메모리얼 앨범의 보상 등)
		}
		// 구역(group)에 딸린 값. 메모리얼 앨범: 구역이 앨범(콜렉션)이고 완성 보상이 여기에 있다
		public class group_info
		{
			public string	reward	= "";		// 완성 보상 아이템
			public string	npc		= "";		// 보상을 주는 사람
			public string	place	= "";		// 그 사람이 있는 곳
			public string	kind	= "";		// 앨범의 분류
			public string	note	= "";		// 앨범 설명
			public int		id;					// 조이 쪽 번호
			public bool is_album{	get{	return (reward != "") || (npc != "") || (place != "");	}}
		}

		/*-------------------------------------------------------------------------
		 분류
		---------------------------------------------------------------------------*/
		public class category
		{
			// 지도에 찍을 수 있는 점의 수
			public int map_count{
				get{
					int	count	= 0;
					foreach(point p in points){	if(p.has_pos)	count++;	}
					return count;
				}
			}
			public string		name;
			public string		text;
			public List<point>	points	= new List<point>();
			public bool			visible;
			// false 면 끝냄을 기록하지 않는 표(보조 돛, 문화권 같은 참고 자료. <gameinfo check="0">). 백과사전의 "자료" 아래에 목록으로 나온다
			public bool			is_check	= true;
			// 백과사전에서 놓이는 묶음(<gameinfo menu>. 캐릭터, 인물, 선박 …). "" 이면 끝냄을 적는 분류는 발견물, 나머지는 자료
			public string		menu		= "";

			/*-------------------------------------------------------------------------
			 읽기
			---------------------------------------------------------------------------*/
			/*-------------------------------------------------------------------------
			 xml 을 읽는다. 뿌리가 <gameinfo> 가 아니면 null(같은 폴더에 다른 자료도 있다)
			 <gameinfo name="분류"><text>설명</text><group name="구역"><point name="이름" x="" y="" /></group></gameinfo>
			 x, y 가 없는 point 는 자리를 모르는 항목
			---------------------------------------------------------------------------*/
			static public category LoadXml(string fname)
			{
				// 뿌리 요소만 먼저 본다(큰 파일을 통째로 읽지 않게)
				using(XmlReader r = XmlReader.Create(fname)){
					r.MoveToContent();
					if(r.Name != "gameinfo")	return null;
				}
				XmlDocument	doc	= new XmlDocument();
				doc.Load(fname);
				XmlNode		root	= doc.DocumentElement;
				category	c	= new category();
				c.name			= Useful.XmlGetAttribute(root, "name", Regex.Replace(Path.GetFileNameWithoutExtension(fname), @"^[0-9]+_", ""));
				c.is_check		= Useful.XmlGetAttribute(root, "check", "1") != "0";
				c.menu			= Useful.XmlGetAttribute(root, "menu", "");
				foreach(XmlNode g in root.ChildNodes){
					if(g.Name == "text"){
						c.text	= g.InnerText.Replace("\r", "").Trim();
					}else if(g.Name == "group"){
						string	group	= Useful.XmlGetAttribute(g, "name", "");
						group_info	gi	= new group_info();
						gi.reward		= Useful.XmlGetAttribute(g, "reward", "");
						gi.npc			= Useful.XmlGetAttribute(g, "npc", "");
						gi.place		= Useful.XmlGetAttribute(g, "place", "");
						gi.kind			= Useful.XmlGetAttribute(g, "kind", "");
						gi.note			= Useful.XmlGetAttribute(g, "note", "");
						gi.id			= Useful.ToInt32(Useful.XmlGetAttribute(g, "id", "0"), 0);
						foreach(XmlNode n in g.ChildNodes){
							if(n.Name != "point")	continue;
							point	p	= new point();
							p.name		= Useful.XmlGetAttribute(n, "name", "");
							p.group		= group;
							p.g			= gi;
							// <point name note="한 줄">상세 글</point>
							p.note		= Useful.XmlGetAttribute(n, "note", "");
							p.detail	= n.InnerText.Replace("\r", "").Trim();
							string	x	= Useful.XmlGetAttribute(n, "x", "");
							string	y	= Useful.XmlGetAttribute(n, "y", "");
							if((x == "") || (y == "")){
								p.gpos		= new Point(-1, -1);
								p.has_pos	= false;
							}else{
								p.gpos		= new Point(Useful.ToInt32(x, 0), Useful.ToInt32(y, 0));
							}
							c.points.Add(p);
						}
					}
				}
				return c;
			}

			// 옛 형식(.txt). 사용자가 database\gameinfo 에 넣은 파일을 읽는다
			static public category Load(string fname)
			{
				category	c	= new category();
				c.name			= Regex.Replace(Path.GetFileNameWithoutExtension(fname), @"^[0-9]+_", "");

				string			group	= "";
				StringBuilder	text	= new StringBuilder();
				foreach(string line in File.ReadAllLines(fname, Encoding.UTF8)){
					// 원본 자료에 x.y 로 적힌 오기가 있어 . 도 구분자로 받는다
					Match	m	= Regex.Match(line, @"^(.*?)=\s*([0-9]+)\s*[,.]\s*([0-9]+)\s*$");
					if(m.Success){
						point	p	= new point();
						p.name		= m.Groups[1].Value.Trim();
						p.group		= group;
						p.gpos		= new Point(Useful.ToInt32(m.Groups[2].Value, 0), Useful.ToInt32(m.Groups[3].Value, 0));
						c.points.Add(p);
					}else if(!line.StartsWith("//") && line.TrimEnd().EndsWith("=-")){
						// 자리를 모르는 항목
						point	p	= new point();
						p.name		= line.Substring(0, line.LastIndexOf("=-")).Trim();
						p.group		= group;
						p.gpos		= new Point(-1, -1);
						p.has_pos	= false;
						c.points.Add(p);
					}else if(line.StartsWith("//")){
						string	title	= line.Substring(2).Trim();
						if(title.StartsWith("출처"))	text.AppendLine(title);
						else						group	= title;
					}else{
						text.AppendLine(line);
					}
				}
				c.text	= text.ToString().Trim();
				return c;
			}
		}

		private gvt_lib			m_lib;
		private string[]		m_paths;
		private string			m_setting_fname;
		private List<category>	m_categories	= new List<category>();
		private GvoWorldInfo	m_world;			// 아이콘이 그려진 자리를 묻는다
		private int				m_reload_count;

		public GvoWorldInfo World{			set{	m_world	= value;		}}

		public List<category> categories{	get{	return m_categories;	}}
		// 사용자가 자료를 넣는 폴더(지도의 점). "자료 폴더" 단추가 연다
		public string path{					get{	return m_paths[0];		}}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public game_info(gvt_lib lib, string[] paths, string setting_fname)
		{
			m_lib			= lib;
			m_paths			= paths;
			m_setting_fname	= setting_fname;
			load_done();
			Reload();
		}

		/*-------------------------------------------------------------------------
		 분류의 점 모양·색·글자
		 이름으로 정하고, 모르는 분류는 차례로 나눠 준다
		---------------------------------------------------------------------------*/
		public Color GetColor(category c)
		{
			style	st	= find_style(c);
			return (st != null)? st.color: EXTRA_COLORS[get_extra_index(c) % EXTRA_COLORS.Length];
		}
		public int GetShape(category c)
		{
			style	st	= find_style(c);
			return (st != null)? st.shape: get_extra_index(c) % icons.SHAPE_COUNT;
		}
		public string GetLetter(category c)
		{
			style	st	= find_style(c);
			if(st != null)	return st.letter;
			return (c.name.Length > 0)? c.name.Substring(0, 1): "?";
		}
		static private style find_style(category c)
		{
			foreach(style st in STYLES){
				if(c.name.IndexOf(st.keyword, StringComparison.Ordinal) >= 0)	return st;
			}
			return null;
		}
		private int get_extra_index(category c)
		{
			int	index	= 0;
			foreach(category i in m_categories){
				if(i == c)	break;
				if((i.map_count > 0) && (find_style(i) == null))	index++;
			}
			return index;
		}

		/*-------------------------------------------------------------------------
		 끝낸 것 표시
		 사용자가 끝냈다고 표시한 점에는 체크를 붙이고, 숨기는 설정이면 그리지 않는다
		---------------------------------------------------------------------------*/
		// 항목마다 uint 하나. 캐릭터 명단(char_list)의 번호가 비트 자리다(사용자 결정 2026-12-31).
		// 보이고 고치는 것은 m_done_char 의 비트다
		private readonly Dictionary<string, uint>	m_done	= new Dictionary<string, uint>();
		private int				m_done_char;
		public int DoneChar{
			get{	return m_done_char;	}
			set{	if((m_done_char != value) || (m_done_also != 0)){	m_done_char	= value;	m_done_also	= 0;	m_done_serial++;	}	}
		}
		// 함께 보는 다른 캐릭터들의 비트(사용자 요청 2027-01-01). 0 이면 m_done_char 하나만 본다.
		// 함께 볼 때 체크 상자를 바꾸면 고른 캐릭터 모두에게 적용한다. WithChar 안에서는 늘 한 캐릭터만 본다
		private uint			m_done_also;
		private bool			m_is_done_all	= true;		// true 둘 다 끝낸 것만(AND), false 하나라도 끝낸 것(OR)
		private uint done_mask{		get{	return (1u << m_done_char) | m_done_also;	}}
		public bool IsDoneMany{		get{	return m_done_also != 0;	}}
		public bool IsDoneAll{		get{	return m_is_done_all;	}}
		public bool IsDoneChar(int id){	return (done_mask & (1u << id)) != 0;	}
		public void SetDoneChars(List<int> ids, bool is_all)
		{
			if(ids.Count == 0)	return;
			m_done_char		= ids[0];
			m_done_also		= 0;
			for(int i=1; i<ids.Count; i++)	if(ids[i] != ids[0])	m_done_also	|= 1u << ids[i];
			m_is_done_all	= is_all;
			m_done_serial++;
		}
		public Action<List<int>, bool>	SelectDoneMany;		// 여럿을 함께 본다
		public Func<int, string>	CharLabel;			// 켜져 있으면 "1P"·"2P", 아니면 이름
		public Func<List<char_profile>>	ActiveChars;		// 게임이 켜져 있는 캐릭터
		public Action<int>		SelectDone;		// 누구의 기록을 볼지 고른다(메인 창이 넣는다)
		public bool HasMany{		get{	return char_list.Instance.Named > 1;	}}		// 누구의 기록인지 화면에 적는다
		public string DoneLabel{	get{	List<string> names = new List<string>();
			foreach(char_profile p in char_list.Instance.List)	if(IsDoneChar(p.id))	names.Add(p.DisplayName);
			return String.Join("+", names.ToArray()) + (IsDoneMany? (m_is_done_all? " 둘 다": " 하나라도"): "");	}}
		private bool has_done(string key)
		{
			uint	v;
			if(!m_done.TryGetValue(key, out v))	return false;
			v	&= done_mask;
			return m_is_done_all? (v == done_mask): (v != 0);
		}
		// 보고 있는 캐릭터(함께 보면 모두)에게 적는다
		private void put_done(string key, bool is_done)
		{
			uint	mask	= done_mask;
			for(int id=0; id<32; id++)	if((mask & (1u << id)) != 0)	put_done(key, id, is_done);
		}
		private void put_done(string key, int id, bool is_done)
		{
			uint	v;
			m_done.TryGetValue(key, out v);
			v	= is_done? v | (1u << id): v & ~(1u << id);
			if(v == 0)	m_done.Remove(key);
			else		m_done[key]	= v;
		}
		public int CountDone(int id)
		{
			int	n	= 0;
			foreach(uint v in m_done.Values){	if((v & (1u << id)) != 0)	n++;	}
			return n;
		}
		// 캐릭터를 지울 때 그 비트를 모두 끈다
		public void ClearDone(int id)
		{
			foreach(string key in new List<string>(m_done.Keys))	put_done(key, id, false);
			m_done_also	&= ~(1u << id);
			if(m_done_char == id){	m_done_char	= char_list.Instance[0].id;	m_done_also	= 0;	}
			m_done_serial++;
			write_done();
		}
		// 고른 캐릭터와 상관없이 id 의 기록으로 처리한다
		public void WithChar(int id, Action proc)
		{
			int		old		= m_done_char;
			uint	also	= m_done_also;
			m_done_char	= id;
			m_done_also	= 0;
			try{	proc();	}finally{	m_done_char	= old;	m_done_also	= also;	}
		}
		private bool			m_is_hide_done;
		private int				m_done_serial;
		private const string	HIDE_DONE_LINE	= "#hide_done";

		private string done_fname{	get{	return Path.Combine(Path.GetDirectoryName(m_setting_fname) ?? "", "game_info_done.txt");	}}
		static private string done_key(category c, point p)
		{
			return c.name + "\t" + p.name + "\t" + p.gpos.X.ToString() + "," + p.gpos.Y.ToString();
		}
		public bool IsDone(category c, point p)
		{
			return has_done(done_key(c, p));
		}
		public void SetDone(category c, point p, bool is_done)
		{
			put_done(done_key(c, p), is_done);
			m_done_serial++;
		}
		public bool HideDone
		{
			get{	return m_is_hide_done;	}
			set{	m_is_hide_done	= value;	m_done_serial++;	}
		}
		public int DoneCount{	get{
			int	n	= 0;
			foreach(string key in m_done.Keys)	if(has_done(key))	n++;
			return n;
		}}
		private void load_done()
		{
			try{
				m_done_char	= char_list.Instance[0].id;
				if(!File.Exists(done_fname))	return;
				List<string>	lines	= new List<string>(File.ReadAllLines(done_fname, Encoding.UTF8));
				m_is_hide_done	= lines.Contains(HIDE_DONE_LINE);
				read_done(lines, 0, null);
				rename_done();
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}

		/*-------------------------------------------------------------------------
		 끝낸 것의 줄
		   #char<탭>비트<탭>이름              : 이 파일의 비트가 누구인가(명단과 번호가 달라도 이름으로 맞춘다)
		   =비트플래그(16 진수)<탭>분류<탭>이름<탭>자리
		   분류<탭>이름<탭>자리                : 캐릭터를 나누기 전의 줄. old_id 의 것으로 읽는다
		 clear 가 있으면 파일에 나온 캐릭터의 기록을 먼저 비운다(가져오기의 "바꾸기"). 새로 켠 비트의 수를 돌려준다
		---------------------------------------------------------------------------*/
		static private uint used_bits(List<string> lines)
		{
			uint	used	= 0, v;
			foreach(string line in lines){
				int	tab	= line.IndexOf('\t');
				if((tab > 1) && (line[0] == '=') && uint.TryParse(line.Substring(1, tab - 1), System.Globalization.NumberStyles.HexNumber, null, out v))	used	|= v;
			}
			return used;
		}
		/// <summary>가져온 뒤의 명단이 몇 명이 되는가. 넘치면 그만큼의 끝낸 기록이 버려지므로 가져오기 전에 본다.
		/// done 은 가져올 끝낸 것, chars 는 가져올 명단의 줄(고르지 않았으면 null)</summary>
		public int CountCharsAfterImport(List<string> done, List<string> chars)
		{
			Dictionary<string, bool>	names	= new Dictionary<string, bool>();
			int				blank	= 0;
			foreach(char_profile p in char_list.Instance.List){
				if(p.name != "")										names[p.name]	= true;
				else if((chars == null) || (CountDone(p.id) > 0))		blank++;
			}
			if(chars != null) foreach(string line in chars){
				string[]	a	= line.Split('\t');
				if((a[0].StartsWith("#")) || (a.Length < 9))	continue;
				if(a[1] != "")	names[a[1]]	= true;
				else			blank++;
			}
			if(done != null){
				uint	used	= used_bits(done);
				foreach(string line in done){
					string[]	a	= line.Split('\t');
					int			bit;
					if((a[0] != "#char") || (a.Length < 3) || !int.TryParse(a[1], out bit) || (bit < 0) || (bit >= char_list.MAX))	continue;
					if(a[2] != "")							names[a[2]]	= true;
					else if((used & (1u << bit)) != 0)		blank++;
				}
			}
			return names.Count + blank;
		}
		private int read_done(List<string> lines, int old_id, Action<int> clear)
		{
			char_list	chars	= char_list.Instance;
			int[]		to		= new int[char_list.MAX];
			for(int i=0; i<to.Length; i++)	to[i]	= -1;
			bool		is_old	= false;
			uint		used	= used_bits(lines);
			foreach(string line in lines){
				if((line == "") || (line == HIDE_DONE_LINE))	continue;
				if(line[0] == '#'){
					string[]	a	= line.Split('\t');
					int			bit;
					if((a[0] != "#char") || (a.Length < 3) || !int.TryParse(a[1], out bit) || (bit < 0) || (bit >= to.Length))	continue;
					char_profile	p	= chars.Find(a[2]) ?? ((a[2] == "")? chars.Get(bit): null);
					if((p != null) && (a[2] == "") && (p.name != ""))	p	= null;
					if((p == null) && (a[2] == "") && ((used & (1u << bit)) == 0))	continue;		// 이름도 기록도 없다
					if(p == null)	p	= (chars.List.Count < char_list.MAX)? chars.Add(a[2]): null;
					if(p == null)	continue;
					to[bit]	= p.id;
					if(clear != null)	clear(p.id);
				}else if(line[0] != '=')	is_old	= true;
			}
			if(is_old && (clear != null))	clear(old_id);
			int	count	= 0;
			foreach(string line in lines){
				int	tab	= line.IndexOf('\t');
				if((tab <= 0) || (line[0] == '#'))	continue;
				string	key		= line;
				uint	flags	= 0;
				if(line[0] == '='){
					uint	v;
					if(!uint.TryParse(line.Substring(1, tab - 1), System.Globalization.NumberStyles.HexNumber, null, out v))	continue;
					key	= line.Substring(tab + 1);
					for(int i=0; i<to.Length; i++){	if(((v & (1u << i)) != 0) && (to[i] >= 0))	flags	|= 1u << to[i];	}
				}else	flags	= 1u << old_id;
				uint	now;
				m_done.TryGetValue(key, out now);
				for(uint add = flags & ~now; add != 0; add &= add - 1)	count++;
				if((now | flags) != 0)	m_done[key]	= now | flags;
			}
			return count;
		}
		/*-------------------------------------------------------------------------
		 자료의 이름이 바뀐 것은 끝냄 기록도 새 이름으로 옮긴다(manual/renames.xml)
		 끝냄은 이름으로 기록하므로 옮기지 않으면 사용자의 체크가 풀린다
		 <renames><rename kind="분류" old="옛 이름" name="새 이름" /></renames>
		---------------------------------------------------------------------------*/
		private void rename_done()
		{
			if(m_done.Count == 0)	return;
			string	fname	= def.DONE_RENAMES_FULLNAME;
			if(!File.Exists(fname))	return;
			System.Xml.XmlDocument	doc	= new System.Xml.XmlDocument();
			doc.Load(fname);
			bool	is_changed	= false;
			foreach(System.Xml.XmlNode n in doc.DocumentElement.ChildNodes){
				if(n.Name != "rename")	continue;
				string	head	= Utility.Useful.XmlGetAttribute(n, "kind", "") + "\t" + Utility.Useful.XmlGetAttribute(n, "old", "") + "\t";
				string	to		= Utility.Useful.XmlGetAttribute(n, "kind", "") + "\t" + Utility.Useful.XmlGetAttribute(n, "name", "") + "\t";
				foreach(string key in new List<string>(m_done.Keys)){
					if(!key.StartsWith(head))	continue;
					string	k2	= to + key.Substring(head.Length);
					uint	v2;
					m_done.TryGetValue(k2, out v2);
					m_done[k2]	= v2 | m_done[key];		// 옛 기록도 둔다(이름 하나가 둘로 나뉜 것이 있다)
					is_changed	= true;
				}
			}
			if(is_changed)	m_done_serial++;
		}
		private bool write_done()
		{
			try{
				List<string>	lines	= new List<string>();
				if(m_is_hide_done)	lines.Add(HIDE_DONE_LINE);
				foreach(char_profile p in char_list.Instance.List)	lines.Add("#char\t" + p.id.ToString() + "\t" + p.name);
				foreach(KeyValuePair<string, uint> kv in m_done)	lines.Add("=" + kv.Value.ToString("X") + "\t" + kv.Key);
				// 쓰다가 실패해도 앞의 기록이 남게 다른 이름으로 다 쓴 뒤에 바꾼다
				string	tmp	= done_fname + ".new";
				File.WriteAllLines(tmp, lines.ToArray(), Encoding.UTF8);
				if(File.Exists(done_fname))	File.Replace(tmp, done_fname, null);
				else						File.Move(tmp, done_fname);
				return true;
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
				return false;
			}
		}

		/*-------------------------------------------------------------------------
		 파일을 다시 읽는다
		---------------------------------------------------------------------------*/
		public void Reload()
		{
			List<string>	visible	= new List<string>();
			if(m_categories.Count > 0){
				foreach(category c in m_categories){
					if(c.visible)	visible.Add(c.name);
				}
			}else if(File.Exists(m_setting_fname)){
				visible.AddRange(File.ReadAllLines(m_setting_fname, Encoding.UTF8));
			}

			m_categories.Clear();
			m_reload_count++;
			// 여러 폴더의 파일을 파일 이름(번호) 순으로 읽는다
			List<string>	files	= new List<string>();
			foreach(string path in m_paths){
				if(!Directory.Exists(path))	continue;
				files.AddRange(Directory.GetFiles(path, "*.xml"));
				files.AddRange(Directory.GetFiles(path, "*.txt"));
			}
			files.Sort(delegate(string a, string b){
				int	cmp	= String.CompareOrdinal(Path.GetFileName(a), Path.GetFileName(b));
				return (cmp != 0)? cmp: String.CompareOrdinal(a, b);
			});
			foreach(string f in files){
				try{
					category	c	= f.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)? category.LoadXml(f): category.Load(f);
					if(c == null)	continue;
					// 같은 이름의 분류는 하나로 합친다(사용자가 넣은 옛 파일 등)
					category	same	= m_categories.Find(delegate(category x){ return x.name == c.name; });
					if(same != null){
						same.points.AddRange(c.points);
						continue;
					}
					c.visible		= visible.Contains(c.name);
					m_categories.Add(c);
				}catch(Exception ex){
					// 사용자가 고친 파일에 문제가 있어도 나머지는 읽는다
					Console.WriteLine(ex.ToString());
				}
			}
		}

		/*-------------------------------------------------------------------------
		 지도 표시 상태를 기록한다
		---------------------------------------------------------------------------*/
		public void WriteSetting()
		{
			List<string>	visible	= new List<string>();
			foreach(category c in m_categories){
				if(c.visible)	visible.Add(c.name);
			}
			try{
				File.WriteAllLines(m_setting_fname, visible.ToArray(), Encoding.UTF8);
			}catch(Exception ex){
				// 표시 상태를 못 남겨도 다른 설정 저장을 막지 않는다
				Console.WriteLine(ex.ToString());
			}
			write_done();
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		public void Draw()
		{
			bool	is_draw	= false;
			foreach(category c in m_categories){
				if(c.visible && (c.map_count > 0))	is_draw	= true;
			}
			if(!is_draw)	return;

			m_letters.Clear();
			m_lib.device.sprites.BeginDrawSprites(m_lib.icons.texture);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 32f);
			m_lib.device.sprites.EndDrawSprites();

			// 글자 배지의 글자. 글자는 스프라이트 묶음 밖에서 그린다
			if(m_letters.Count <= 0)	return;
			int	height	= m_lib.device.MeasureText(font_type.ui, "가", Color.White).Height;
			foreach(letter l in m_letters){
				m_lib.device.DrawTextC(font_type.ui, l.text, (int)Math.Round(l.x), (int)Math.Round(l.y - height / 2f) - 1, Color.White);
			}
		}
		private struct letter
		{
			public float	x, y;
			public string	text;
		}
		private List<letter>	m_letters	= new List<letter>();
		private bool is_letter_mode{	get{	return m_lib.setting.map_big_badge && (m_lib.loop_image.ImageScale >= BADGE_ZOOM);	}}		// 설정에서 켰을 때만(사용자 지적 2026-12-26: 끈 채로도 커졌다)

		/*-------------------------------------------------------------------------
		 점을 놓을 자리
		 도시·상륙지의 아이콘이나 다른 분류의 점과 같은 자리에 오는 점은 그 둘레에 작게 비켜 놓는다
		 (마르세이유·제노바처럼 도시 자리에 발견물과 보물지도가 함께 있는 곳에서 서로 가리지 않게)
		---------------------------------------------------------------------------*/
		private class placed
		{
			public category	c;
			public point	p;
			public Vector2	mpos;		// 지도 픽셀
			public Vector2	offset;		// 비켜 놓은 양(화면 픽셀)
			public bool		is_badge;	// 다른 것 둘레에 붙은 점
			public List<point>	more;	// 같은 자리의 같은 분류(점 하나로 묶는다)
			public bool		is_done;	// 묶인 것까지 모두 끝냈다
			public List<category>	rest;	// "그 밖" 점: 자리가 모자라 따로 그리지 못한 분류들(c 는 null)
		}
		// 한 자리 둘레에 붙이는 점의 수. 지도를 줄였을 때 점이 서로 덮지 않게 줄이고,
		// 넘치는 분류는 회색 "그 밖" 점 하나로 모은다(사용자 요청 2026-12: 너무 겹친다)
		private static int get_badge_max(float scale)
		{
			if(scale < 1.0f)	return 1;
			if(scale < 1.45f)	return 2;
			if(scale < 2.0f)	return 3;
			return 6;
		}
		static readonly Color	REST_COLOR	= Color.FromArgb(255, 120, 120, 120);
		private class anchor
		{
			public placed	rest;		// 넘친 분류를 모은 점
			public placed	last;		// 마지막으로 붙인 점
			public float	x, y, r;
			public int		used;
			public Dictionary<category, placed>	members;	// 이 자리에 놓인 분류별 점
		}
		// 둘레에 붙이는 순서(화면 각도. 위가 -90). 이름이 오기 쉬운 좌우·위아래보다 대각선을 먼저 쓴다
		static readonly float[] BADGE_ANGLES = new float[]{ -45, -135, 45, 135, -90, 90, 0, 180 };
		private const float DOT_RADIUS = 6f;			// 점의 반지름(화면 픽셀, 배율 100%)
		private const float BADGE_SCALE = 1.0f;
		private const int GRID = 48;
		private const int TOOLTIP_NAMES_MAX = 14;

		private List<placed>	m_layout;
		private string			m_layout_key	= "";

		private float get_dpi()
		{
			// 장소의 기호와 같이 지도 배율을 따라 조금 줄고 커진다
			return (m_lib.setting.enable_dpi_scaling? Useful.GetDpiRatio(): 1) * Math.Min(Math.Max(1f, Math.Min(1.5f, m_lib.setting.map_name_zoom_max / 100f)), draw_infonames.IconZoom(m_lib.loop_image.ImageScale));
		}

		private List<placed> get_layout()
		{
			float	scale	= m_lib.loop_image.ImageScale;
			float	dpi		= get_dpi();
			List<RectangleF>	boxes	= new List<RectangleF>();
			int		serial	= 0;
			bool	has_boxes	= (m_world != null) && m_world.GetIconBoxes(boxes, out serial);

			StringBuilder	key	= new StringBuilder();
			key.Append(scale).Append('/').Append(dpi).Append('/').Append(has_boxes? serial: -1).Append('/').Append(m_reload_count).Append('/').Append(m_done_serial);
			foreach(category c in m_categories)	key.Append(c.visible? '1': '0');
			if((m_layout != null) && (m_layout_key == key.ToString()))	return m_layout;

			float	dot_r	= DOT_RADIUS * dpi * (is_letter_mode? LETTER_SCALE * 0.8f: 1);
			List<anchor>	anchors	= new List<anchor>();
			Dictionary<long, List<anchor>>	grid	= new Dictionary<long, List<anchor>>();
			foreach(RectangleF b in boxes){
				add_anchor(anchors, grid, b.X + b.Width / 2, b.Y + b.Height / 2, Math.Max(b.Width, b.Height) / 2);
			}

			List<placed>	layout	= new List<placed>();
			foreach(category c in m_categories){
				if(!c.visible)	continue;
				foreach(point p in c.points){
					if(!p.has_pos)	continue;
					bool	is_done	= IsDone(c, p);
					if(is_done && m_is_hide_done)	continue;
					Point	mp	= transform.game_pos2_map_pos(p.gpos, m_lib.loop_image);
					placed	pl	= new placed();
					pl.is_done	= is_done;
					pl.c		= c;
					pl.p		= p;
					pl.mpos		= new Vector2(mp.X, mp.Y);
					float	sx	= mp.X * scale;
					float	sy	= mp.Y * scale;

					anchor	a	= find_anchor(grid, sx, sy, dot_r * 0.7f);
					placed	same;
					if((a != null) && (a.members != null) && a.members.TryGetValue(c, out same)){
						if(same.rest != null)	continue;		// "그 밖" 점에 들어 있다
						// 같은 자리에 같은 분류가 여럿이면(도시의 발견물 등) 점 하나로 묶고 툴팁에 모두 적는다
						if(same.more == null)	same.more	= new List<point>();
						same.more.Add(p);
						same.is_done	&= is_done;
						continue;
					}
					if(a == null){
						// 빈 자리. 다음 점이 여기에 오면 이 점 둘레에 붙는다
						a	= add_anchor(anchors, grid, sx, sy, dot_r);
					}else{
						int		badge_max	= get_badge_max(scale);
						if(a.used >= badge_max){
							// 자리가 없다. 마지막 자리의 점을 "그 밖" 점으로 바꿔 거기에 모은다
							if(a.rest == null){
								placed	last	= a.last;
								if((last == null) || (badge_max <= 0))	continue;
								placed	r	= new placed();
								r.mpos		= last.mpos;
								r.offset	= last.offset;
								r.is_badge	= true;
								r.p			= last.p;
								r.rest		= new List<category>();
								r.rest.Add(last.c);
								layout.Remove(last);
								layout.Add(r);
								a.rest		= r;
							}
							if(!a.rest.rest.Contains(c))	a.rest.rest.Add(c);
							// 같은 분류가 다시 오면 위의 members 로 걸러지게 해 둔다
							if(a.members == null)	a.members	= new Dictionary<category, placed>();
							a.members[c]	= a.rest;
							continue;
						}
						int		slot	= a.used++;
						double	angle	= BADGE_ANGLES[slot % BADGE_ANGLES.Length] * Math.PI / 180;
						float	radius	= a.r + dot_r * 0.75f + (slot / BADGE_ANGLES.Length) * dot_r * 1.6f;
						pl.offset	= new Vector2(	a.x + (float)Math.Cos(angle) * radius - sx,
													a.y + (float)Math.Sin(angle) * radius - sy);
						pl.is_badge	= true;
						a.last		= pl;
					}
					if(a.members == null)	a.members	= new Dictionary<category, placed>();
					a.members[c]	= pl;
					layout.Add(pl);
				}
			}
			m_layout		= layout;
			m_layout_key	= key.ToString();
			return layout;
		}

		private static long grid_key(int gx, int gy)
		{
			return ((long)gx << 32) ^ (uint)gy;
		}
		private static anchor add_anchor(List<anchor> anchors, Dictionary<long, List<anchor>> grid, float x, float y, float r)
		{
			anchor	a	= new anchor();
			a.x	= x;	a.y	= y;	a.r	= r;
			anchors.Add(a);
			long	k	= grid_key((int)Math.Floor(x / GRID), (int)Math.Floor(y / GRID));
			List<anchor>	list;
			if(!grid.TryGetValue(k, out list)){
				list	= new List<anchor>();
				grid.Add(k, list);
			}
			list.Add(a);
			return a;
		}
		// 점이 겹치는 것 가운데 가장 가까운 것
		private static anchor find_anchor(Dictionary<long, List<anchor>> grid, float x, float y, float margin)
		{
			int		gx		= (int)Math.Floor(x / GRID);
			int		gy		= (int)Math.Floor(y / GRID);
			anchor	found	= null;
			float	best	= float.MaxValue;
			for(int iy=gy-1; iy<=gy+1; iy++){
				for(int ix=gx-1; ix<=gx+1; ix++){
					List<anchor>	list;
					if(!grid.TryGetValue(grid_key(ix, iy), out list))	continue;
					foreach(anchor a in list){
						float	dx	= a.x - x;
						float	dy	= a.y - y;
						float	d	= dx * dx + dy * dy;
						float	r	= a.r + margin;
						if((d > r * r) || (d >= best))	continue;
						best	= d;
						found	= a;
					}
				}
			}
			return found;
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		private void draw_proc(Vector2 offset, LoopXImage image)
		{
			// 지도의 다른 아이콘처럼 화면 배율을 따른다
			float		dpi		= get_dpi();
			bool		is_letter	= is_letter_mode;
			Vector2		client	= m_lib.device.client_size;
			d3d_sprite_rects.rect	circle	= m_lib.icons.GetIcon(icons.icon_index.map_white_circle);
			d3d_sprite_rects.rect	check	= m_lib.icons.GetIcon(icons.icon_index.map_check);
			d3d_sprite_rects.rect	icon	= null;
			category	current	= null;
			int			color	= -1;
			string		text	= "";
			float		margin	= 32 * dpi;
			foreach(placed pl in get_layout()){
				Vector2	v	= image.GlobalPos2LocalPos(pl.mpos, offset);
				float	x	= v.X + pl.offset.X;
				float	y	= v.Y + pl.offset.Y;
				if((x < -margin) || (y < -margin) || (x > client.X + margin) || (y > client.Y + margin))	continue;

				if(pl.rest != null){
					// "그 밖" 점: 작은 회색 원
					float	rs	= dpi * (is_letter? 1.3f: 0.9f);
					Vector3	rp	= new Vector3(x, y, 0.5f);
					m_lib.device.sprites.AddDrawSprites(rp, circle, new Vector2(rs, rs));
					m_lib.device.sprites.AddDrawSprites(rp, circle, new Vector2(rs * 0.8f, rs * 0.8f), REST_COLOR.ToArgb());
					continue;
				}
				if(pl.c != current){
					current	= pl.c;
					color	= GetColor(current).ToArgb();
					icon	= m_lib.icons.GetIcon(icons.icon_index.map_shape_diamond + GetShape(current));
					text	= GetLetter(current);
				}
				Vector3	pos	= new Vector3(x, y, 0.5f);
				float	s;
				if(is_letter){
					// 확대했을 때는 같은 색의 원에 글자를 쓴다
					s	= dpi * LETTER_SCALE * (pl.is_badge? 0.9f: 1);
					m_lib.device.sprites.AddDrawSprites(pos, circle, new Vector2(s, s));
					m_lib.device.sprites.AddDrawSprites(pos, circle, new Vector2(s * 0.86f, s * 0.86f), color);
					letter	l	= new letter();
					l.x		= x;	l.y	= y;	l.text	= text;
					m_letters.Add(l);
				}else{
					// 흰 모양 위에 색을 입힌 모양을 겹친다
					s	= dpi * (pl.is_badge? BADGE_SCALE: 1);
					m_lib.device.sprites.AddDrawSprites(pos, icon, new Vector2(s, s));
					m_lib.device.sprites.AddDrawSprites(pos, icon, new Vector2(s * COLOR_DOT_SCALE, s * COLOR_DOT_SCALE), color);
				}
				if(pl.is_done){
					// 끝낸 것은 오른쪽 위에 체크
					float	d	= DOT_RADIUS * 0.75f * s;
					m_lib.device.sprites.AddDrawSprites(new Vector3(x + d, y - d, 0.5f), check, new Vector2(dpi * CHECK_SCALE, dpi * CHECK_SCALE));
				}
			}
		}

		/*-------------------------------------------------------------------------
		 지도 좌표에 그려져 있는 점을 찾는다
		 비켜 놓은 점은 그려진 자리에서 잡힌다
		---------------------------------------------------------------------------*/
		private placed find_placed(Point pos)
		{
			float	scale	= m_lib.loop_image.ImageScale;
			float	size	= HIT_SIZE * get_dpi() * (is_letter_mode? LETTER_SCALE * 0.8f: 1) / scale;
			foreach(placed pl in get_layout()){
				float	x	= pl.mpos.X + pl.offset.X / scale;
				float	y	= pl.mpos.Y + pl.offset.Y / scale;
				if((Math.Abs(x - pos.X) > size) || (Math.Abs(y - pos.Y) > size))	continue;
				return pl;
			}
			return null;
		}

		/*-------------------------------------------------------------------------
		 툴팁을 얻는다
		 좌표는 지도 좌표여야 한다
		---------------------------------------------------------------------------*/
		public string GetToolTip(Point pos)
		{
			placed	pl	= find_placed(pos);
			if(pl == null)	return null;
			if(pl.rest != null){
				string	rest	= "여기에 더 있는 것 (지도를 키우면 따로 보입니다)";
				foreach(category c in pl.rest)	rest	+= "\n· " + c.name;
				return rest + "\n장소를 눌러 \"발견물\" 탭에서 볼 수 있습니다";
			}

			string	str	= pl.c.name;
			if(pl.more != null)		str	+= " " + (pl.more.Count + 1).ToString() + " 건";
			if(pl.is_done)			str	+= " (끝냄)";
			if(pl.p.group != "")	str	+= "\n" + pl.p.group;
			if(pl.p.name != "")		str	+= "\n" + done_mark(pl.c, pl.p) + pl.p.name;
			if(pl.more != null){
				// 묶인 것의 이름. 너무 길어지지 않게 자른다
				int	count	= 0;
				foreach(point m in pl.more){
					if(m.name == "")	continue;
					if(++count > TOOLTIP_NAMES_MAX){
						str	+= "\n… 외 " + (pl.more.Count - TOOLTIP_NAMES_MAX).ToString() + " 건 (게임 자료 창에서 볼 수 있습니다)";
						break;
					}
					str	+= "\n" + done_mark(pl.c, m) + m.name;
				}
			}
			str	+= String.Format("\n{0}, {1}", pl.p.gpos.X, pl.p.gpos.Y);
			return str + ((pl.more != null)? "\n누르면 \"발견물\" 쪽에서 하나씩 끝낸 것으로 표시할 수 있습니다"
										: "\n우클릭 메뉴에서 끝낸 것으로 표시할 수 있습니다");
		}
		private string done_mark(category c, point p)
		{
			return IsDone(c, p)? "✔ ": "";
		}

		/*-------------------------------------------------------------------------
		 장소(도시·상륙지·해역)에 속한 점들(도시 창의 "발견물" 쪽)
		 지도에 표시하지 않는 분류도 넣는다
		 어디에 속하는지는
		   구역명(파일의 "// 제목")이 장소 이름이면 그 장소(낚시=해역, 보물지도=목적지, 도시 발견물=도시 등)
		   아니면 좌표가 장소의 자리와 같으면 그 장소, 그것도 아니면 가장 가까운 해역(침몰선 등 바다 위의 점)
		---------------------------------------------------------------------------*/
		public class found
		{
			public category	c;
			public point	p;
		}
		private Dictionary<point, string>	m_owners;
		private int							m_owners_reload	= -1;
		private const int	SAME_PLACE	= 12;		// 장소의 자리로 보는 거리(게임 좌표)

		// 지도 좌표에 있는 점이 속한 장소·해역의 이름. 점이 없으면 null
		public string FindOwnerAt(Point pos)
		{
			placed	pl	= find_placed(pos);
			if((pl == null) || (pl.p == null))	return null;
			build_owners();
			string	owner;
			return m_owners.TryGetValue(pl.p, out owner)? owner: null;
		}
		public List<found> GetPointsFor(string place_name)
		{
			build_owners();
			List<found>	list	= new List<found>();
			foreach(category c in m_categories){
				if(!c.is_check)	continue;		// 참고 표(직업, 대포 …)는 장소의 발견물이 아니다
				foreach(point p in c.points){
					string	owner;
					if(!m_owners.TryGetValue(p, out owner) || (owner != place_name))	continue;
					found	f	= new found();
					f.c			= c;
					f.p			= p;
					list.Add(f);
				}
			}
			return list;
		}
		private void build_owners()
		{
			if((m_owners != null) && (m_owners_reload == m_reload_count))	return;
			m_owners		= new Dictionary<point, string>();
			m_owners_reload	= m_reload_count;
			if(m_world == null)	return;

			List<GvoWorldInfo.Info>	infos	= new List<GvoWorldInfo.Info>();
			foreach(GvoWorldInfo.Info i in m_world.World)	infos.Add(i);
			foreach(category c in m_categories){
				foreach(point p in c.points){
					if(!p.has_pos)	continue;
					if((p.group != "") && (m_world.FindInfo(p.group) != null)){
						m_owners[p]	= p.group;
						continue;
					}
					string	same	= null, sea	= null;
					long	same_d	= (long)SAME_PLACE * SAME_PLACE + 1, sea_d	= long.MaxValue;
					foreach(GvoWorldInfo.Info i in infos){
						// Info.position 은 게임 좌표의 1/4 이다
						long	dx	= Math.Abs(p.gpos.X - i.position.X * 4);
						if(dx > def.GAME_WIDTH / 2)	dx	= def.GAME_WIDTH - dx;		// 지도 좌우는 이어진다
						long	dy	= Math.Abs(p.gpos.Y - i.position.Y * 4);
						long	d	= dx * dx + dy * dy;
						if(d < same_d){	same_d	= d;	same	= i.Name;	}
						if((i.InfoType == GvoWorldInfo.InfoType.Sea) && (d < sea_d)){	sea_d	= d;	sea	= i.Name;	}
					}
					// 바다 위의 점은 지도 그림의 경계선으로 만든 해역 범위에서 찾는다. 그 그림이 없으면 가장 가까운 해역
					string	region	= find_sea_region(p.gpos);
					if(same != null)		m_owners[p]	= same;
					else if(region != null)	m_owners[p]	= region;
					else if(sea != null)	m_owners[p]	= sea;
				}
			}
		}

		/*-------------------------------------------------------------------------
		 게임 좌표가 속한 해역의 이름. 자료가 없으면 null
		 map/worldmap_sea_regions.png 의 픽셀 값이 해역 번호이고 database/sea_regions.txt 가 이름표다
		---------------------------------------------------------------------------*/
		private byte[]		m_sea_regions;
		private int			m_sea_regions_w, m_sea_regions_h;
		private string[]	m_sea_region_names;
		private bool		m_is_sea_regions_loaded;

		public string GetSeaRegionName(Point gpos){	return find_sea_region(gpos);	}
		// 해역 범위의 그림(칸마다 해역 번호)과 번호의 이름. 추천 항로가 쓴다
		public bool GetSeaRegionMap(out byte[] map, out int w, out int h, out string[] names)
		{
			load_sea_regions();
			map		= m_sea_regions;
			w		= m_sea_regions_w;
			h		= m_sea_regions_h;
			names	= m_sea_region_names;
			return map != null;
		}
		private string find_sea_region(Point gpos)
		{
			load_sea_regions();
			if(m_sea_regions == null)	return null;
			int	x	= (int)((long)gpos.X * m_sea_regions_w / def.GAME_WIDTH) % m_sea_regions_w;
			int	y	= (int)((long)gpos.Y * m_sea_regions_h / def.GAME_HEIGHT);
			if(x < 0)	x	+= m_sea_regions_w;
			if((y < 0) || (y >= m_sea_regions_h))	return null;
			int	index	= m_sea_regions[y * m_sea_regions_w + x];
			if((index <= 0) || (index >= m_sea_region_names.Length))	return null;
			return m_sea_region_names[index];
		}
		private void load_sea_regions()
		{
			if(m_is_sea_regions_loaded)	return;
			m_is_sea_regions_loaded	= true;
			try{
				if(!File.Exists(def.SEA_REGIONS_FULLNAME) || !File.Exists(def.SEA_REGIONS_MAP_FULLNAME))	return;
				string[]	names	= new string[256];
				// <seas><sea id="번호" name="이름" /></seas>
				XmlDocument	doc	= new XmlDocument();
				doc.Load(def.SEA_REGIONS_FULLNAME);
				foreach(XmlNode n in doc.DocumentElement.ChildNodes){
					int	index;
					if((n.Name == "sea") && int.TryParse(Useful.XmlGetAttribute(n, "id", ""), out index) && (index > 0) && (index < names.Length)){
						names[index]	= Useful.XmlGetAttribute(n, "name", "");
					}
				}
				using(Bitmap bmp = new Bitmap(def.SEA_REGIONS_MAP_FULLNAME)){
					int		w	= bmp.Width;
					int		h	= bmp.Height;
					byte[]	map	= new byte[w * h];
					System.Drawing.Imaging.BitmapData	bd	= bmp.LockBits(new Rectangle(0, 0, w, h),
																System.Drawing.Imaging.ImageLockMode.ReadOnly,
																System.Drawing.Imaging.PixelFormat.Format24bppRgb);
					try{
						byte[]	row	= new byte[bd.Stride];
						for(int y=0; y<h; y++){
							System.Runtime.InteropServices.Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), row, 0, bd.Stride);
							for(int x=0; x<w; x++)	map[y * w + x]	= row[x * 3];
						}
					}finally{
						bmp.UnlockBits(bd);
					}
					m_sea_regions		= map;
					m_sea_regions_w		= w;
					m_sea_regions_h		= h;
					m_sea_region_names	= names;
				}
			}catch(Exception ex){
				// 없거나 읽지 못하면 가장 가까운 해역으로 어림한다
				Console.WriteLine(ex.ToString());
				m_sea_regions	= null;
			}
		}

		/*-------------------------------------------------------------------------
		 이름으로 끝낸 것을 표시한다(퀘스트 목록 등 지도에 점이 없는 것)
		---------------------------------------------------------------------------*/
		public bool IsDoneName(string kind, string name)
		{
			return has_done(kind + "\t" + name + "\t");
		}
		/// <summary>퀘스트의 끝냄을 바꿨다(캐릭터들의 비트, 이름, 끝냄). 수행 중인 퀘스트의 목록이 따라간다</summary>
		public Action<uint, string, bool>	QuestDoneChanged;
		// is_achieved 가 false 면 발견물로 미루어 적는 것이다: 발견은 했어도 보고하기 전일 수 있어 수행 중인 목록은 두고 체크만 한다
		public void SetDoneName(string kind, string name, bool is_done, bool is_achieved = true)
		{
			put_done(kind + "\t" + name + "\t", is_done);
			if(is_achieved && (kind == "퀘스트") && (QuestDoneChanged != null))	QuestDoneChanged(done_mask, name, is_done);
		}
		// 다른 곳에서 가져온 기록(줄 그대로)을 더하거나 바꾼다. 새로 생긴 줄 수를 돌려준다
		public int ImportDone(List<string> lines, bool is_merge)
		{
			Action<int>	clear	= null;
			if(!is_merge)	clear	= delegate(int id){
				foreach(string key in new List<string>(m_done.Keys))	put_done(key, id, false);
			};
			int	count	= read_done(lines, m_done_char, clear);
			char_list.Instance.Save();
			m_done_serial++;
			try{
				rename_done();		// 옛 판에서 내보낸 이름
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
			write_done();
			return count;
		}
		public bool SaveDone()
		{
			return write_done();
		}

		/*-------------------------------------------------------------------------
		 지도 좌표의 점이 무엇인지(우클릭 메뉴용). 없으면 null
		---------------------------------------------------------------------------*/
		public string FindMarker(Point pos, out bool is_done)
		{
			is_done	= false;
			placed	pl	= find_placed(pos);
			if((pl == null) || (pl.rest != null))	return null;
			// 여러 건이 묶인 점은 한꺼번에 끝냄으로 바꾸지 않는다(사용자 결정 2026-12-26). 발견물 쪽에서 하나씩 표시한다
			if(pl.more != null)						return null;
			is_done	= pl.is_done;
			string	str	= pl.c.name;
			if(pl.more != null)				str	+= " " + (pl.more.Count + 1).ToString() + " 건";
			else if(pl.p.name != "")		str	+= ": " + ((pl.p.name.Length > 24)? pl.p.name.Substring(0, 24) + "…": pl.p.name);
			return str;
		}

		/*-------------------------------------------------------------------------
		 지도 좌표의 점(묶인 것 모두)을 끝낸 것으로 표시하거나 되돌린다
		---------------------------------------------------------------------------*/
		public bool ToggleDone(Point pos)
		{
			placed	pl	= find_placed(pos);
			if((pl == null) || (pl.rest != null))	return false;
			bool	is_done	= !pl.is_done;
			SetDone(pl.c, pl.p, is_done);
			if(pl.more != null){
				foreach(point m in pl.more)	SetDone(pl.c, m, is_done);
			}
			write_done();
			m_lib.device.SetMustDrawFlag();
			return true;
		}
	}
}
