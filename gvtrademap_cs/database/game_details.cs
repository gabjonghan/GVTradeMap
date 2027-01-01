/*-------------------------------------------------------------------------

 관리 창의 상세 정보(퀘스트의 의뢰 내용·공략, 지도의 공략, 발견물의 설명)
 quest/quest.xml, discovery/treasuremap.xml, discovery/discovery.xml 을 처음 쓸 때 읽는다(12 MB 쯤이라 시작할 때 읽지 않는다)
 형식: <details kind="종류"><entry name="이름" id="조이 번호">글</entry></details>. tools/make_details.py 가 만든다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;

namespace gvtrademap_cs
{
	static public class game_details
	{
		public const string		KIND_QUEST		= "퀘스트";
		public const string		KIND_MAP		= "지도";
		public const string		KIND_DISCOVERY	= "발견물";

		static private Dictionary<string, string>	m_index;		// "종류\t이름" → 글

		static private Dictionary<string, string>	m_ids	= new Dictionary<string, string>();	// "종류\t번호" → 글

		// 조이 쪽 번호로 찾는다(이름이 같은 것이 여럿일 때). 없으면 null
		static public string GetById(string kind, int id)
		{
			load();
			string	text;
			return m_ids.TryGetValue(kind + "\t" + id.ToString(), out text)? text: null;
		}

		// 발견물 하나(이름, 분류 "사적", 상세 글)
		public class discovery
		{
			public string	name, kind, text;
			// 끝냄을 기록하는 이름. 이름이 같은 발견물이 둘이면(라오콘: 전승, 미술품) 분류를 붙인다
			public string	key;
		}
		// 보물지도의 번호 → 이름, 상세 글(treasure_maps 가 쓴다)
		static private readonly List<KeyValuePair<int, string[]>>	m_maps	= new List<KeyValuePair<int, string[]>>();
		static public List<KeyValuePair<int, string[]>> GetMaps()
		{
			load();
			return m_maps;
		}
		static private List<discovery>	m_discoveries	= new List<discovery>();
		static public List<discovery> GetDiscoveries()
		{
			load();
			return m_discoveries;
		}
		static private void add_discovery(string name, string text)
		{
			int			end	= text.IndexOfAny(new char[]{ '★', '\n' });
			discovery	d	= new discovery();
			d.name	= name;
			d.text	= text;
			d.kind	= ((end < 0)? text: text.Substring(0, end)).Trim();
			d.key	= name;
			m_discoveries.Add(d);
		}
		static private void set_discovery_keys()
		{
			Dictionary<string, discovery>	first	= new Dictionary<string, discovery>();
			foreach(discovery d in m_discoveries){
				discovery	f;
				if(!first.TryGetValue(d.name, out f)){	first.Add(d.name, d);	continue;	}
				f.key	= f.name + " (" + f.kind + ")";
				d.key	= d.name + " (" + d.kind + ")";
			}
		}
		// 화면을 읽는 스레드에서도 부른다
		static private readonly object	m_load_sync	= new object();
		static private bool				m_is_loaded;
		static private void load()
		{
			lock(m_load_sync){
				if(m_is_loaded)	return;
				load_files();
				set_discovery_keys();
				m_is_loaded	= true;
			}
		}
		static private void load_files()
		{
			m_index	= new Dictionary<string, string>();
			foreach(string fname in def.DETAILS_FULLNAMES){
				try{
					if(!File.Exists(fname))	continue;
					// <details kind="종류"><entry name="이름" id="번호">글</entry></details>
					// 파일이 커서 XmlReader 로 차례로 읽는다
					using(XmlReader r = XmlReader.Create(fname)){
						string	kind	= "";
						while(r.Read()){
							if(r.NodeType != XmlNodeType.Element)	continue;
							if(r.Name == "details"){
								kind	= r.GetAttribute("kind") ?? "";
							}else if(r.Name == "entry"){
								string	key		= kind + "\t" + (r.GetAttribute("name") ?? "");
								string	id		= r.GetAttribute("id") ?? "";
								string	text	= r.ReadElementContentAsString();
								if(!m_index.ContainsKey(key))	m_index.Add(key, text.Replace("\r", "").Trim());
								if(kind == KIND_DISCOVERY)	add_discovery(key.Substring(kind.Length + 1), text.Replace("\r", "").Trim());
								int		no;
								if((kind == KIND_MAP) && int.TryParse(id, out no))	m_maps.Add(new KeyValuePair<int, string[]>(no, new string[]{ key.Substring(kind.Length + 1), text.Replace("\r", "").Trim() }));
								if((id != "") && (id != "0"))	m_ids[kind + "\t" + id]	= text.Replace("\r", "").Trim();
							}
						}
					}
				}catch(Exception ex){
					Console.WriteLine(ex.ToString());
				}
			}
		}

		/*-------------------------------------------------------------------------
		 글을 얻는다. 없으면 null
		---------------------------------------------------------------------------*/
		static public string Get(string kind, string name)
		{
			load();
			string	text;
			if(String.IsNullOrEmpty(name) || !m_index.TryGetValue(kind + "\t" + name, out text))	return null;
			return text;
		}

		/*-------------------------------------------------------------------------
		 목록의 이름에는 덧붙인 말이 있다("이름 [서고] …", "이름 (★6, 모험) …")
		 이름 그대로, 그다음 덧붙인 말을 뗀 이름으로 종류를 차례로 찾는다
		 found_kind 는 찾은 종류
		---------------------------------------------------------------------------*/
		static public string Find(string name, string[] kinds, out string found_kind)
		{
			found_kind	= "";
			if(name == null)	return null;
			List<string>	names	= new List<string>();
			names.Add(name.Trim());
			foreach(string mark in new string[]{ " [", " (" }){
				int	pos	= name.IndexOf(mark, StringComparison.Ordinal);
				if(pos > 0)	names.Add(name.Substring(0, pos).Trim());
			}
			foreach(string n in names){
				foreach(string kind in kinds){
					string	text	= Get(kind, n);
					if(text == null)	continue;
					found_kind	= kind;
					return text;
				}
			}
			return null;
		}
	}
}
