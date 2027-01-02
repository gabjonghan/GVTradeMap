/*-------------------------------------------------------------------------

 필드·던전 지도 그림
 database/fieldmaps/index.txt 가 장소와 그림 파일을 잇는다(tools/make_field_maps.py 가 만든다)
 그림은 대항해시대 조이(ssjoy.org)의 필드·던전 페이지에 실린 것이며 출처를 함께 보여 준다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	public class field_maps
	{
		public class map
		{
			public string place;		// 지도의 장소 이름(worldinfos.xml)
			public string title;		// 필드·던전 이름과 층
			public string file_name;	// 그림 파일 이름
			public string source;		// 지도 출처(만든 사람)
		}

		private readonly string m_path;
		private readonly Dictionary<string, List<map>> m_maps = new Dictionary<string, List<map>>();
		private static readonly List<map> EMPTY = new List<map>();
		// 게임 화면에서 저장한 지도(사용자 요청 2026-12-31)
		private const string MY_PATH = def.SEAROUTE_PATH + "townmaps\\";
		public const string MY_SOURCE = "내 게임 화면";
		static public string GetMyFileName(string place) { return Path.GetFullPath(MY_PATH + place + ".png"); }
		// 필드의 측량 지도(양피지 모양). 같은 장소의 펼친 지도와 크기도 모으는 방법도 달라 파일을 따로 둔다
		private const string SURVEY = " (측량)";
		static public string GetSurveyFileName(string place) { return GetMyFileName(place + SURVEY); }
		// 전에는 두 지도가 한 이름을 썼다. 펼친 지도의 크기가 아니면 측량 지도이므로 앱을 켤 때 이름을 옮긴다.
		// 잠겨서 못 옮긴 것은 다음에 켤 때 다시 한다
		static public void MoveSurveys()
		{
			string[] files;
			try {
				if (!Directory.Exists(MY_PATH)) return;
				files = Directory.GetFiles(MY_PATH, "*.png");
			} catch (Exception ex) {
				Console.WriteLine(ex.ToString());		// 폴더를 읽을 수 없어도 앱은 뜬다
				return;
			}
			foreach (string f in files) {
				try {
					string place = Path.GetFileNameWithoutExtension(f), now = GetSurveyFileName(place);
					if (place.Contains(SURVEY)) continue;
					using (System.Drawing.Image b = System.Drawing.Image.FromFile(f)) { if (b.Size == gvo_map_reader.TOWN_MAP) continue; }
					// 그새 새로 저장한 측량 지도가 있으면 옛것은 번호를 붙여 남긴다(그대로 두면 펼친 지도를 저장할 자리가 막힌다)
					for (int i = 2; File.Exists(now); i++) now = GetMyFileName(place + SURVEY + " " + i.ToString());
					File.Move(f, now);
				} catch (Exception ex) {
					Console.WriteLine(ex.ToString());
				}
			}
		}
		private readonly List<string> m_my_places = new List<string>();
		public void ReloadMine()
		{
			m_my_places.Clear();
			try {
				if (!Directory.Exists(MY_PATH)) return;
				foreach (string f in Directory.GetFiles(MY_PATH, "*.png")) m_my_places.Add(Path.GetFileNameWithoutExtension(f));
			} catch (Exception ex) {
				Console.WriteLine(ex.ToString());
			}
		}

		/// <summary>게임 화면에서 저장한 지도를 지운다(사용자 요청 2027-01-01). 되살릴 수 있게 temp\\backup\\townmaps 로 옮긴다</summary>
		public void Delete(map m)
		{
			if (m.source != MY_SOURCE) return;
			string fname = GetFullName(m), dir = Path.GetFullPath(def.SEAROUTE_PATH + "backup\\townmaps\\");
			Directory.CreateDirectory(dir);
			string head = dir + Path.GetFileNameWithoutExtension(fname) + " " + DateTime.Now.ToString("yyyyMMdd-HHmmss");
			File.Move(fname, head + ".png");
			ReloadMine();
			string table = Path.ChangeExtension(fname, ".txt");		// 건물의 표는 지도에서 다시 만든다
			if (File.Exists(table)) File.Move(table, head + ".txt");
		}
		/// <summary>지도 그림 위의 이름. 그림의 픽셀</summary>
		public class mark
		{
			public string name;
			public System.Drawing.Point at;
			public bool is_label;		// 늘 글로 보인다. 아니면 마우스를 올렸을 때만
		}
		// 던전의 층마다 그림에 있는 것(place/fieldmaps/marks.xml. tools/make_map_legend.py)
		private Dictionary<string, List<mark>> m_dungeon_marks;
		private List<mark> get_dungeon_marks(string file)
		{
			if (m_dungeon_marks == null) {
				m_dungeon_marks = new Dictionary<string, List<mark>>();
				System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
				doc.Load(Path.Combine(m_path, "marks.xml"));
				foreach (System.Xml.XmlElement f in doc.DocumentElement.GetElementsByTagName("map")) {
					List<mark> l = new List<mark>();
					foreach (System.Xml.XmlElement k in f.GetElementsByTagName("mark")) {
						string kind = k.GetAttribute("kind");
						l.Add(new mark() { name = (kind == "chest") ? "보물상자" : (kind == "next") ? "다음으로" : "들어온 곳", at = new System.Drawing.Point(int.Parse(k.GetAttribute("x")), int.Parse(k.GetAttribute("y"))), is_label = kind != "chest" });
					}
					m_dungeon_marks[f.GetAttribute("file")] = l;
				}
			}
			List<mark> r;
			return m_dungeon_marks.TryGetValue(file, out r) ? new List<mark>(r) : new List<mark>();
		}
		/// <summary>지도에 쓰인 기호의 뜻. 없으면 ""</summary>
		static public string GetLegend(map m, List<mark> marks)
		{
			if (m.source == MY_SOURCE) return "";
			return marks.Exists(delegate(mark k) { return k.name == "보물상자"; }) ? "빨강 보물상자 · 검정 다음으로 · 노랑 들어온 곳   " : "";
		}
		private gvo_town_spots m_spots;
		/*-------------------------------------------------------------------------
		 저장한 지도에 있는 것의 이름(사용자 요청 2027-01-01). 도시는 건물의 표, 측량 지도는 깃발이다.
		 깃발의 이름은 필드 지도와 놓인 모양을 견줘 알고(gvo_field_spots), 모르면 "조사 지점"이라고만 한다
		---------------------------------------------------------------------------*/
		public List<mark> GetMarks(map m)
		{
			List<mark> res = new List<mark>();
			if (m.source != MY_SOURCE) {
				try {
					if (m.title != m.place) return get_dungeon_marks(m.file_name);
					// 필드 그림에는 바위와 꽃의 이름이 이미 적혀 있다. 마우스를 올리면 나오고, 그림에 이름이 없는 유적·건물만 늘 쓴다
					List<gvo_field_spots.item> places;
					foreach (gvo_field_spots.item i in gvo_field_spots.GetItems(m.place, out places))
						res.Add(new mark() { name = (i.is_exit && (i.name != "입구") && (i.name != gvo_field_spots.RUIN)) ? "→ " + i.name : i.name, at = i.at });
					foreach (gvo_field_spots.item i in places) res.Add(new mark() { name = i.name, at = i.at, is_label = true });
				} catch (Exception ex) {
					Console.WriteLine(ex.ToString());
				}
				return res;
			}
			string fname = GetFullName(m), name = Path.GetFileNameWithoutExtension(fname);
			try {
				if (name.Contains(SURVEY)) {
					pixel_map b = pixel_map.Load(fname);
					if (b == null) return res;
					string field = name.Replace(SURVEY, "").Trim();
					List<System.Drawing.Point> flags = survey_map.FindFlags(b);
					List<gvo_field_spots.spot> spots = gvo_field_spots.Match(field, flags);
					foreach (System.Drawing.Point p in flags) {
						gvo_field_spots.spot s = spots.Find(delegate(gvo_field_spots.spot o) { return o.at == p; });
						res.Add(new mark() { name = (s == null) ? "조사 지점" : (s.item.is_exit && (s.item.name != "입구") && (s.item.name != gvo_field_spots.RUIN)) ? "→ " + s.item.name : s.item.name, at = p, is_label = s != null });
					}
					// 퀘스트에서 찾는 자리는 여기에 쓰지 않고 게임 화면의 HUD 에만 보인다(사용자 결정 2027-01-02)
					foreach (gvo_field_spots.spot s in gvo_field_spots.GetPlaces(field, spots)) res.Add(new mark() { name = s.item.name, at = s.at, is_label = true });
					return res;
				}
				if (m_spots == null) m_spots = new gvo_town_spots();
				string table = Path.ChangeExtension(fname, ".txt");
				// 건물 찾기는 1초쯤 걸린다. 표가 없거나 지도보다 오래됐을 때만 새로 만든다
				if (!File.Exists(table) || (File.GetLastWriteTimeUtc(table) < File.GetLastWriteTimeUtc(fname))) m_spots.Find(name);
				if (!File.Exists(table)) return res;
				foreach (string l in File.ReadAllLines(table, Encoding.UTF8)) {
					string[] a = l.Split('\t');
					int x, y;
					if ((a.Length < 4) || !int.TryParse(a[2], out x) || !int.TryParse(a[3], out y)) continue;
					if ((a[0] == "항구") || a[1].StartsWith("항구")) continue;		// 여럿이고 그림으로 안다(사용자 요청 2027-01-02)
					res.Add(new mark() { name = (gvo_town_spots.GateTo(a[1]) != "") ? "→ " + gvo_town_spots.GateTo(a[1]) : (a[1] != "") ? a[1] : a[0], at = new System.Drawing.Point(x, y), is_label = true });
				}
			} catch (Exception ex) {
				Console.WriteLine(ex.ToString());		// 이름이 없어도 지도는 보인다
			}
			return res;
		}

		/*-------------------------------------------------------------------------
		 path 는 그림 폴더
		---------------------------------------------------------------------------*/
		public field_maps(string path)
		{
			m_path = path;
			MoveSurveys();
			ReloadMine();
			try {
				string index = Path.Combine(path, "index.xml");
				if (!File.Exists(index)) return;
				// <maps><map place="장소" title="제목" file="파일" source="지도 출처" /></maps>
				System.Xml.XmlDocument doc = new System.Xml.XmlDocument();
				doc.Load(index);
				foreach (System.Xml.XmlNode n in doc.DocumentElement.ChildNodes) {
					if (n.Name != "map") continue;
					map m = new map();
					m.place = Utility.Useful.XmlGetAttribute(n, "place", "");
					m.title = Utility.Useful.XmlGetAttribute(n, "title", "");
					m.file_name = Utility.Useful.XmlGetAttribute(n, "file", "");
					m.source = Utility.Useful.XmlGetAttribute(n, "source", "");
					if (m.file_name == "") continue;
					// 그림이 없는 줄은 버린다
					if (!File.Exists(Path.Combine(path, m.file_name))) continue;
					List<map> list;
					if (!m_maps.TryGetValue(m.place, out list)) {
						list = new List<map>();
						m_maps.Add(m.place, list);
					}
					list.Add(m);
				}
			} catch (Exception ex) {
				// 지도 그림이 없어도 앱은 뜬다
				Console.WriteLine(ex.ToString());
			}
		}

		/*-------------------------------------------------------------------------
		 장소의 지도 목록. 없으면 빈 목록
		---------------------------------------------------------------------------*/
		public List<map> Get(string place)
		{
			if (place == null) return EMPTY;
			List<map> list;
			if (!m_maps.TryGetValue(place, out list)) list = EMPTY;
			foreach (string name in new string[] { place + SURVEY, place }) {
				if (!m_my_places.Contains(name)) continue;
				map m = new map();
				m.place = place;
				m.title = place + ((name == place) ? " 지도" : " 측량 지도");
				m.file_name = GetMyFileName(name);		// 온전한 경로라 Path.Combine 이 그대로 돌려준다
				m.source = MY_SOURCE;
				list = new List<map>(list);
				list.Insert(0, m);
			}
			return list;
		}

		public string GetFullName(map m)
		{
			return Path.Combine(m_path, m.file_name);
		}
	}
}
