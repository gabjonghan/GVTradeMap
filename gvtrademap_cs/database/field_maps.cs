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
