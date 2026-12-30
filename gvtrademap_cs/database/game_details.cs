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

		static private void load()
		{
			if(m_index != null)	return;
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
