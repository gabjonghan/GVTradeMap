/*-------------------------------------------------------------------------

 필드의 조사 지점 이름과 공략의 자리(사용자 요청 2027-01-01)

 "남서쪽 기울어진 바위로부터 동으로 8m, 북으로 9m" 를 측량 지도(양피지) 위의 점으로 바꾼다.
 측량 지도의 깃발에는 이름이 없으므로, world/field_objects.xml(필드 지도 그림에서 읽은 것)의
 놓인 모양과 견줘 어느 깃발이 무엇인지 안다.

 1m 가 측량 지도의 몇 픽셀인지는 필드마다 다르다. 베이루트 북쪽은 게임이 찍어 준 별로 재니 0.50 이었다(2027-01-01. SetScale). 모르는 필드의 값은 공략이 짚은 자리가 모두 땅 위에 떨어지는 값이다(METER).
 측량 지도 여섯 장의 12곳은 0.4 이하에서만 모두 땅이고, 먼 거리(튀니스 181m, 인도양 116m, 기자지방 216m = 6시 방향)를
 필드 지도에 맞추면 0.35~0.4 다. 10% 틀려도 100m 에 4 픽셀이다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Xml;

namespace gvtrademap_cs
{
	public class gvo_field_spots
	{
		private const float		METER	= 0.38f;
		public class item
		{
			public string	name	= "";
			public bool		is_exit;
			public Point	at;			// field_objects.xml 의 자리
		}
		public class spot
		{
			public item		item;
			public Point	at;			// 측량 지도의 자리
		}
		static private Dictionary<string, List<item>>	m_fields;
		static private readonly Dictionary<string, List<item>>	m_places	= new Dictionary<string, List<item>>();		// 그림에 그려진 유적·건물. 깃발이 없어 짝짓지 않는다
		static private readonly object	m_sync	= new object();

		static private List<item> get(string field)
		{
			lock(m_sync){
				if(m_fields == null){
					m_fields	= new Dictionary<string, List<item>>();
					try{
						XmlDocument	doc	= new XmlDocument();
						doc.Load(def.FIELD_OBJECTS_FULLNAME);
						foreach(XmlElement f in doc.DocumentElement.GetElementsByTagName("field")){
							List<item>	list	= new List<item>();
							foreach(XmlElement o in f.GetElementsByTagName("object"))
								list.Add(new item(){	name = o.GetAttribute("name"), is_exit = o.GetAttribute("type") == "exit", at = new Point(int.Parse(o.GetAttribute("x")), int.Parse(o.GetAttribute("y")))	});
							m_fields[f.GetAttribute("name")]	= list;
							list	= new List<item>();
							foreach(XmlElement o in f.GetElementsByTagName("place"))
								list.Add(new item(){	name = o.GetAttribute("name"), at = new Point(int.Parse(o.GetAttribute("x")), int.Parse(o.GetAttribute("y")))	});
							m_places[f.GetAttribute("name")]	= list;
						}
					}catch(Exception ex){
						Console.WriteLine(ex.ToString());	// 없으면 이름과 자리를 모르는 채로 간다
					}
				}
				List<item>	r;
				return m_fields.TryGetValue(field, out r)? r: null;
			}
		}

		/*-------------------------------------------------------------------------
		 깃발과 짝짓기. 가로·세로를 따로 늘이고 옮겨 가장 잘 맞는 짝을 고른다(그림마다 크기와 비율이 다르다).
		 셋보다 적거나 어긋남이 크면 비운다
		---------------------------------------------------------------------------*/
		static public List<spot> Match(string field, List<Point> flags)
		{
			List<spot>	res		= new List<spot>();
			List<item>	items	= get(field);
			if((items == null) || (flags.Count < 3) || (flags.Count > 8) || (items.Count > 8))	return res;
			int		n		= Math.Min(flags.Count, items.Count);
			int[]	pick	= new int[flags.Count], best = null;
			float	score	= float.MaxValue;
			search(items, flags, pick, 0, flags.Count - n, new bool[items.Count], ref best, ref score);
			if((best == null) || (score > 24))	return res;
			for(int i=0; i<flags.Count; i++)	if(best[i] >= 0)	res.Add(new spot(){	item = items[best[i]], at = flags[i]	});
			return res;
		}
		static private void search(List<item> items, List<Point> flags, int[] pick, int at, int skip, bool[] used, ref int[] best, ref float score)
		{
			if(at == flags.Count){
				float	e	= error(items, flags, pick);
				if(e < score){	score	= e;	best	= (int[])pick.Clone();	}
				return;
			}
			for(int k=0; k<items.Count; k++){
				if(used[k])	continue;
				used[k]		= true;
				pick[at]	= k;
				search(items, flags, pick, at + 1, skip, used, ref best, ref score);
				used[k]		= false;
			}
			if(skip > 0){	pick[at]	= -1;	search(items, flags, pick, at + 1, skip - 1, used, ref best, ref score);	}
		}
		static private float error(List<item> items, List<Point> flags, int[] pick)
		{
			float	sum	= 0;
			int		n	= 0;
			for(int axis=0; axis<2; axis++){
				double	sx = 0, sy = 0, xx = 0, xy = 0;
				n	= 0;
				for(int i=0; i<pick.Length; i++){
					if(pick[i] < 0)	continue;
					double	x	= (axis == 0)? items[pick[i]].at.X: items[pick[i]].at.Y, y = (axis == 0)? flags[i].X: flags[i].Y;
					sx	+= x;	sy	+= y;	xx	+= x * x;	xy	+= x * y;	n++;
				}
				double	d	= n * xx - sx * sx;
				double	a	= (d > 1)? (n * xy - sx * sy) / d: 1;
				a	= Math.Max(0.45, Math.Min(1.4, a));		// 뒤집거나 찌그러뜨려 맞추지 않게
				double	b	= (sy - a * sx) / n;
				for(int i=0; i<pick.Length; i++){
					if(pick[i] < 0)	continue;
					double	x	= (axis == 0)? items[pick[i]].at.X: items[pick[i]].at.Y, y = (axis == 0)? flags[i].X: flags[i].Y;
					sum	+= (float)((a * x + b - y) * (a * x + b - y));
				}
			}
			return (float)Math.Sqrt(sum / n);
		}

		/*-------------------------------------------------------------------------
		 공략의 글에서 자리 찾기. 같은 이름이 여럿이고 어느 것인지 적혀 있지 않으면 모두 준다
		---------------------------------------------------------------------------*/
		static private readonly Regex	OBJECTS	= new Regex("큰바위|뾰족한?바위|겹바위|기울어진바위|뒤집힌바위|평면바위|거대고[목복]|거대삼나무|거목|고목|삼나무|붉은꽃|빨간꽃|하[얀양]꽃|흰꽃|폐허|오아시스|늪|대형선인장|사람모양의?선인장|포유류의?뼈|사람의?뼈|십자가?의?묘|야영터|오두막|거대한얼음");
		static private readonly Regex	EAST	= new Regex("(동|서)(?:쪽)?으?로?(?:약)?(\\d+)(?:[mM미.,]|$)"), SOUTH = new Regex("(남|북)(?:쪽)?으?로?(?:약)?(\\d+)(?:[mM미.,]|$)");
		static private string norm(string o)
		{
			o	= o.Replace(" ", "").Replace("뾰족한", "뾰족").Replace("거대고복", "거대고목").Replace("빨간", "붉은").Replace("하양", "하얀").Replace("흰", "하얀").Replace("의", "").Replace("십자가", "십자");
			return (o == "고목")? "거대고목": o;
		}
		/// <summary>글에 거리로 짚은 자리가 있으면 기준이 되는 것의 이름과 거리(미터. 동·남이 +)</summary>
		static public bool Parse(string step, out string name, out string where, out Point move)
		{
			name	= "";
			where	= "";
			move	= Point.Empty;
			string	t	= step.Replace(" ", "");
			Match	e = EAST.Match(t), s = SOUTH.Match(t);
			if(!e.Success && !s.Success)	return false;
			int		at	= Math.Min(e.Success? e.Index: int.MaxValue, s.Success? s.Index: int.MaxValue);
			MatchCollection	m	= OBJECTS.Matches(t.Substring(0, at));
			if(m.Count == 0)	return false;
			Match	o	= m[m.Count - 1];
			name	= norm(o.Value);
			where	= t.Substring(0, o.Index).Replace("에서", "에 ");		// "지도에서 북쪽"을 "서북쪽"으로 읽지 않게
			if(!Regex.IsMatch(where, "쪽|중앙|가운데|시"))	where	+= Regex.Match(t.Substring(o.Index + o.Length, at - o.Index - o.Length), "^\\(\\d+시").Value;	// "뒤집힌 바위(3시방향)로부터"
			if(e.Success)	move.X	= int.Parse(e.Groups[2].Value) * ((e.Groups[1].Value == "동")? 1: -1);
			if(s.Success)	move.Y	= int.Parse(s.Groups[2].Value) * ((s.Groups[1].Value == "남")? 1: -1);
			return true;
		}
		/*-------------------------------------------------------------------------
		 표식 앞에서 관찰하면 나오는 글(사용자의 화면으로 확인 2027-01-01):
		 "이것이 찾고 있던 표식인 것 같습니다. 목표는 여기서부터 동으로 65m, 북으로 104m 부근입니다."
		 두 줄로 나뉘므로 새 줄을 모두 이어서 준다. 한쪽만 나오는 글은 아직 보지 못했다
		---------------------------------------------------------------------------*/
		static public bool ParseTold(string text, out Point move)
		{
			move	= Point.Empty;
			text	= text.Replace(" ", "");
			int		at	= text.LastIndexOf("여기서부터", StringComparison.Ordinal);
			if(at < 0)	return false;
			text	= text.Substring(at);
			Match	e	= Regex.Match(text, "(동|서)\\D{0,3}([0-9]{1,3})[mM]"), s = Regex.Match(text, "(남|북)\\D{0,3}([0-9]{1,3})[mM]");
			if(!e.Success && !s.Success)	return false;
			if(e.Success)	move.X	= int.Parse(e.Groups[2].Value) * ((e.Groups[1].Value == "동")? 1: -1);
			if(s.Success)	move.Y	= int.Parse(s.Groups[2].Value) * ((s.Groups[1].Value == "남")? 1: -1);
			return true;
		}
		/*-------------------------------------------------------------------------
		 게임이 알려 준 자리. 별이 보이면 그 자리, 아니면 표식(내 곁의 깃발, 없으면 내 자리)에서 잰 자리.
		 둘 다 있으면 이 필드의 1m 가 몇 픽셀인지도 안다(베이루트 북쪽은 0.50)
		---------------------------------------------------------------------------*/
		static public Point FromTold(view v, Point move, Point from)
		{
			float	scale	= Scale(v.field);
			return new Point((int)Math.Round(from.X + move.X * scale), (int)Math.Round(from.Y + move.Y * scale));
		}
		static public Point GetMarker(view v)
		{
			Point	r	= v.me;
			float	min	= 14 * 14;
			foreach(spot s in v.spots){
				float	d	= (s.at.X - v.me.X) * (s.at.X - v.me.X) + (s.at.Y - v.me.Y) * (s.at.Y - v.me.Y);
				if(d < min){	min	= d;	r	= s.at;	}
			}
			return r;
		}
		static private readonly Dictionary<string, float>	m_scales	= new Dictionary<string, float>(){	{ "베이루트 북쪽", 0.5f }, { "카이로 건너편", 0.5f }	};
		static public float Scale(string field)
		{
			float	r;
			lock(m_sync){	load_told();	return m_scales.TryGetValue(field, out r)? r: METER;	}
		}
		/// <summary>별이 from 에서 move 만큼 간 자리에 있으면 1m 의 픽셀을 고치고 true. 다른 곳이면 false, 가까워서 모르면 null</summary>
		static public bool? SetScale(string field, Point from, Point star, Point move)
		{
			double	m	= Math.Sqrt(move.X * move.X + move.Y * move.Y), p = Math.Sqrt((star.X - from.X) * (star.X - from.X) + (star.Y - from.Y) * (star.Y - from.Y));
			if(m < 30)	return null;		// 가까우면 한 픽셀의 어긋남이 크다
			double	cos	= ((star.X - from.X) * move.X + (star.Y - from.Y) * move.Y) / Math.Max(0.01, m * p), r = p / m;
			if((cos < 0.97) || (r < 0.25) || (r > 0.9))	return false;		// 다른 퀘스트의 별이거나 다른 표식에서 잰 거리다
			lock(m_sync)	m_scales[field]	= (float)r;
			return true;
		}
		/*-------------------------------------------------------------------------
		 게임이 알려 준 거리의 기억(사용자 요청 2027-01-02: 표식의 자리는 아니까 거기서 동·남으로 옮긴 자리를 찍는다).
		 temp\quest_spots.txt 의 한 줄: 필드<탭>할 일<탭>표식<탭>표식의 자리(field_objects.xml 의 x,y)<탭>동 m<탭>남 m<탭>1m 의 픽셀.
		 다른 캐릭터나 다음에 다시 갔을 때 관찰하지 않아도 그 자리를 안다
		---------------------------------------------------------------------------*/
		static public readonly string	TOLD_FULLNAME	= def.SEAROUTE_PATH + "quest_spots.txt";
		static private Dictionary<string, string[]>	m_tolds;
		static private void load_told()
		{
			if(m_tolds != null)	return;
			m_tolds	= new Dictionary<string, string[]>();
			try{
				foreach(string l in safe_file.ReadLines(TOLD_FULLNAME)){
					string[]	a	= l.Split('\t');
					int			x, y;
					float		scale;
					if((a.Length < 7) || !int.TryParse(a[4], out x) || !int.TryParse(a[5], out y))	continue;
					m_tolds[a[0] + "\t" + a[1]]	= a;
					if(float.TryParse(a[6], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out scale) && (scale >= 0.25f) && (scale <= 0.9f))	m_scales[a[0]]	= scale;
				}
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}
		/// <summary>기억한 거리로 셈한 자리. 모르면 Empty</summary>
		static public Point Recall(string field, string step, List<spot> spots)
		{
			string[]	a;
			lock(m_sync){	load_told();	if(!m_tolds.TryGetValue(field + "\t" + step, out a))	return Point.Empty;	}
			float		scale	= Scale(field);
			foreach(spot s in spots)	if((s.item.name == a[2]) && ((s.item.at.X.ToString() + "," + s.item.at.Y.ToString()) == a[3]))
				return new Point((int)Math.Round(s.at.X + int.Parse(a[4]) * scale), (int)Math.Round(s.at.Y + int.Parse(a[5]) * scale));
			return Point.Empty;
		}
		/// <summary>from 에 있는 표식에서 move(미터)만큼 떨어져 있다고 적어 둔다. from 이 표식의 자리가 아니면 적지 않는다</summary>
		static public void Remember(string field, string step, List<spot> spots, Point from, Point move)
		{
			spot	s	= spots.Find(delegate(spot o){	return (o.at == from) && !o.item.is_exit;	});
			if(s == null)	return;
			float	scale	= Scale(field);
			string[]	a	= new string[]{	field, step, s.item.name, s.item.at.X.ToString() + "," + s.item.at.Y.ToString(), move.X.ToString(), move.Y.ToString(), (scale == METER)? "": scale.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)	};
			lock(m_sync){
				load_told();
				string[]	old;
				if(m_tolds.TryGetValue(field + "\t" + step, out old) && (String.Join("\t", old) == String.Join("\t", a)))	return;
				m_tolds[field + "\t" + step]	= a;
				save_told();
			}
		}
		/// <summary>잘못 적은 자리를 지운다</summary>
		static public void Forget(string field, string step)
		{
			lock(m_sync){
				load_told();
				if(m_tolds.Remove(field + "\t" + step))	save_told();
			}
		}
		static private void save_told()
		{
			List<string>	lines	= new List<string>();
			foreach(string[] t in m_tolds.Values)	lines.Add(String.Join("\t", t));
			try{
				safe_file.WriteLines(TOLD_FULLNAME, lines);
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}
		public const string		RUIN	= "유적 입구";
		static public int Meters(Point a, Point b, string field)
		{
			return (int)Math.Round(Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) / Scale(field));
		}
		/// <summary>거리로 짚지 않은 단계: 유적의 안이나 입구면(is_ruin) 그 입구, 아니면 글에 나오는 바위·꽃("큰바위 근처").
		/// is_marker 면 찾을 곳이 아니라 그 바위·꽃 자신의 자리(게임이 거리를 재는 곳)</summary>
		static public List<Point> FindNear(string step, List<spot> spots, bool is_ruin, bool is_marker = false)
		{
			List<Point>	r	= new List<Point>();
			string		t	= step.Replace(" ", "");
			if(is_ruin || t.Contains("유적") || t.Contains("던전"))	foreach(spot s in spots)	if(s.item.name == RUIN)	r.Add(s.at);
			if(r.Count > 0)	return r;
			MatchCollection	m	= OBJECTS.Matches(t);
			if(m.Count == 0)	return r;
			Match	o	= m[m.Count - 1];
			string	name	= norm(o.Value);
			List<spot>	hit	= spots.FindAll(delegate(spot s){	return !s.item.is_exit && (norm(s.item.name) == name);	});
			spot	one	= (hit.Count > 1)? choose(hit, spots, t.Substring(0, o.Index).Replace("에서", "에 ")): null;
			// "큰바위의 북쪽에서": 그쪽 곁
			Match	side	= Regex.Match(t.Substring(o.Index + o.Length), "^(?:에서|의|부근|주변|바로|약간|조금|,)*정?([동서남북]{1,2})쪽");
			int		dx = 0, dy = 0;
			if(!is_marker)	foreach(char c in side.Groups[1].Value){	dx	+= (c == '동')? 1: (c == '서')? -1: 0;	dy	+= (c == '남')? 1: (c == '북')? -1: 0;	}
			foreach(spot s in hit)	if((one == null) || (s == one))	r.Add(new Point(s.at.X + dx * SIDE, s.at.Y + dy * SIDE));
			return r;
		}
		private const int	SIDE	= 12;		// 측량 지도의 픽셀(24~30m). 어림값
		/*-------------------------------------------------------------------------
		 미리 판단해 둔 자리(world/field_steps.xml. 사용자 요청 2027-01-02). "북서쪽 구석에서 탐색", "입구에서 동쪽"처럼
		 바위의 이름과 거리가 없는 공략이다. 필드 지도의 좌표를 깃발의 짝으로 측량 지도에 옮기고 땅 밖이면 가까운 땅으로 옮긴다
		---------------------------------------------------------------------------*/
		private class guess{	public Point at;	public bool is_told;	public Point move;	}
		static private Dictionary<string, guess>	m_guesses;
		static private readonly Dictionary<string, Point>	m_guess_at	= new Dictionary<string, Point>();
		static public Point FindGuess(string field, string step, List<spot> spots, out bool is_exact)
		{
			is_exact	= false;
			guess	g;
			lock(m_sync){
				if(m_guesses == null){
					m_guesses	= new Dictionary<string, guess>();
					try{
						XmlDocument	doc	= new XmlDocument();
						doc.Load(def.FIELD_STEPS_FULLNAME);
						foreach(XmlElement e in doc.DocumentElement.GetElementsByTagName("step")){
							guess	n	= new guess(){	at = new Point(int.Parse(e.GetAttribute("x")), int.Parse(e.GetAttribute("y"))), is_told = e.GetAttribute("kind") == "told"	};
							if(n.is_told)	n.move	= new Point(int.Parse(e.GetAttribute("east")), int.Parse(e.GetAttribute("south")));
							m_guesses[e.GetAttribute("field") + "\t" + e.GetAttribute("text").Replace(" ", "")]	= n;
						}
					}catch(Exception ex){
						Console.WriteLine(ex.ToString());
					}
				}
				if(!m_guesses.TryGetValue(field + "\t" + step.Replace(" ", ""), out g))	return Point.Empty;
			}
			spot	s	= spots.Find(delegate(spot o){	return o.item.at == g.at;	});
			if(g.is_told){
				if(s == null)	return Point.Empty;
				is_exact	= true;
				float	scale	= Scale(field);
				return new Point((int)Math.Round(s.at.X + g.move.X * scale), (int)Math.Round(s.at.Y + g.move.Y * scale));
			}
			if(s != null)	return s.at;
			if(spots.Count < 3)	return Point.Empty;
			Point	p	= new Point(to_survey(spots, g.at.X, 0), to_survey(spots, g.at.Y, 1));
			string	fname	= field_maps.GetSurveyFileName(field);
			string	key		= field + "/" + p.ToString() + "/" + System.IO.File.GetLastWriteTimeUtc(fname).Ticks.ToString();
			lock(m_sync){
				Point	r;
				if(m_guess_at.TryGetValue(key, out r))	return r;
				pixel_map	m	= pixel_map.Load(fname);
				r	= (m == null)? p: survey_map.ToLand(m, p);
				m_guess_at[key]	= r;
				return r;
			}
		}
		/// <summary>필드 지도 그림에 있는 것: 조사 지점과 드나드는 곳, 유적·건물(places)</summary>
		static public List<item> GetItems(string field, out List<item> places)
		{
			List<item>	r	= get(field);
			lock(m_sync)	if(!m_places.TryGetValue(field, out places))	places	= new List<item>();
			return r ?? new List<item>();
		}
		/// <summary>측량 지도에서 유적·건물의 자리. 깃발 셋을 알아야 옮길 수 있다</summary>
		static public List<spot> GetPlaces(string field, List<spot> spots)
		{
			List<spot>	r	= new List<spot>();
			List<item>	places;
			GetItems(field, out places);
			if(spots.Count >= 3)	foreach(item i in places)	r.Add(new spot(){	item = i, at = new Point(to_survey(spots, i.at.X, 0), to_survey(spots, i.at.Y, 1))	});
			return r;
		}
		// 필드 지도의 가로(0)·세로(1) 좌표를 측량 지도로. 짝지은 깃발로 늘이고 옮긴다(error 와 같은 셈)
		static private int to_survey(List<spot> spots, int v, int axis)
		{
			double	sx = 0, sy = 0, xx = 0, xy = 0, n = spots.Count;
			foreach(spot s in spots){
				double	x	= (axis == 0)? s.item.at.X: s.item.at.Y, y = (axis == 0)? s.at.X: s.at.Y;
				sx	+= x;	sy	+= y;	xx	+= x * x;	xy	+= x * y;
			}
			double	d	= n * xx - sx * sx, a = Math.Max(0.45, Math.Min(1.4, (d > 1)? (n * xy - sx * sy) / d: 1));
			return (int)Math.Round(a * v + (sy - a * sx) / n);
		}
		static public List<Point> Find(string step, List<spot> spots, string field)
		{
			List<Point>	r	= new List<Point>();
			string		name, where;
			Point		move;
			if((spots.Count == 0) || !Parse(step, out name, out where, out move))	return r;
			List<spot>	hit	= spots.FindAll(delegate(spot s){	return !s.item.is_exit && (norm(s.item.name) == name);	});
			if(hit.Count > 1){
				spot	one	= choose(hit, spots, where);
				if(one != null){	hit.Clear();	hit.Add(one);	}
			}
			float	scale	= Scale(field);
			foreach(spot s in hit)	r.Add(new Point((int)Math.Round(s.at.X + move.X * scale), (int)Math.Round(s.at.Y + move.Y * scale)));
			return r;
		}
		// "남서쪽", "중앙의", "입구 남쪽에 있는", "12시방향" 으로 하나를 고른다. 모르면 null
		static private spot choose(List<spot> hit, List<spot> all, string where)
		{
			int		x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
			foreach(spot s in all){	x0	= Math.Min(x0, s.at.X);	y0	= Math.Min(y0, s.at.Y);	x1	= Math.Max(x1, s.at.X);	y1	= Math.Max(y1, s.at.Y);	}
			spot	gate	= all.Find(delegate(spot s){	return s.item.is_exit && (s.item.name == "입구");	});
			MatchCollection	m	= Regex.Matches(where, "(정)?([동서남북]{1,2})쪽|(중앙|가운데)|(\\d+)시");
			if(m.Count == 0){
				// "입구에서 가까운", "입구에서 바로 보이는"(카이로 건너편의 큰바위 셋, 사용자 지적 2027-01-02)
				return ((gate != null) && Regex.IsMatch(where, "(?<!유적)(?<!유적 )(입구|상륙지)[^,]*(가까|보이|바로|앞|근처|부근|옆)"))? nearest(hit, gate.at): null;
			}
			Match	d	= m[m.Count - 1];
			if(d.Groups[3].Success)	return nearest(hit, new PointF((x0 + x1) / 2f, (y0 + y1) / 2f));
			float	dx = 0, dy = 0;
			if(d.Groups[4].Success){
				double	a	= int.Parse(d.Groups[4].Value) * Math.PI / 6;
				dx	= (float)Math.Sin(a);	dy	= -(float)Math.Cos(a);
			}else{
				foreach(char c in d.Groups[2].Value){	dx	+= (c == '동')? 1: (c == '서')? -1: 0;	dy	+= (c == '남')? 1: (c == '북')? -1: 0;	}
			}
			if((gate != null) && Regex.IsMatch(where.Substring(0, d.Index), "(입구|상륙지)(에 |의|로부터)?(바로|가까운)?$")){
				// 입구에서 보아 그쪽에 가장 가까운 방향의 것
				spot	r	= null;
				float	top	= -2;
				foreach(spot s in hit){
					float	vx = s.at.X - gate.at.X, vy = s.at.Y - gate.at.Y;
					float	c	= (vx * dx + vy * dy) / (float)Math.Sqrt((vx * vx + vy * vy + 0.01f) * (dx * dx + dy * dy));
					if(c > top){	top	= c;	r	= s;	}
				}
				return r;
			}
			return nearest(hit, new PointF((x0 + x1) / 2f + dx * (x1 - x0) / 2f, (y0 + y1) / 2f + dy * (y1 - y0) / 2f));
		}
		static private spot nearest(List<spot> hit, PointF at)
		{
			spot	r	= null;
			float	min	= float.MaxValue;
			foreach(spot s in hit){
				float	d	= (s.at.X - at.X) * (s.at.X - at.X) + (s.at.Y - at.Y) * (s.at.Y - at.Y);
				if(d < min){	min	= d;	r	= s;	}
			}
			return r;
		}
		// 게임 화면에 떠 있는 측량 지도
		public class view
		{
			public string		field	= "";
			public RectangleF	area;			// 화면에 대한 비율
			public Size			size;			// 지도의 픽셀
			public Point		me;				// 내 자리. 모르면 Empty
			public Point		star;			// 게임이 찍어 준 목표 자리(금빛 별). 없거나 화살표에 덮였으면 Empty
			public List<spot>	spots	= new List<spot>();
			public List<Point>	corners	= new List<Point>();		// 걸을 수 있는 땅에서 가장 큰 삼각형의 세 꼭짓점(면적의 조사용)
		}
	}
}
