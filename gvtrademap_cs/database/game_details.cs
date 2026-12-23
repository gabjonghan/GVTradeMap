/*-------------------------------------------------------------------------

 관리 창의 상세 정보(퀘스트의 의뢰 내용·공략, 지도의 공략, 발견물의 설명)
 database/details.txt 를 처음 쓸 때 읽는다(12 MB 쯤이라 시작할 때 읽지 않는다)
 형식: "@종류<탭>이름<탭>조이 번호" 줄 뒤에 그 항목의 글. tools/make_details.py 가 만든다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	static public class game_details
	{
		public const string		KIND_QUEST		= "퀘스트";
		public const string		KIND_MAP		= "지도";
		public const string		KIND_DISCOVERY	= "발견물";

		static private string[]					m_lines;
		static private Dictionary<string, int>	m_index;		// "종류\t이름" → @ 줄의 번호

		static private void load()
		{
			if(m_index != null)	return;
			m_index	= new Dictionary<string, int>();
			m_lines	= new string[0];
			try{
				if(!File.Exists(def.DETAILS_FULLNAME))	return;
				m_lines	= File.ReadAllLines(def.DETAILS_FULLNAME, Encoding.UTF8);
				for(int i=0; i<m_lines.Length; i++){
					string	l	= m_lines[i];
					if((l.Length < 2) || (l[0] != '@'))	continue;
					string[]	s	= l.Substring(1).Split('\t');
					if(s.Length < 2)	continue;
					string		key	= s[0] + "\t" + s[1];
					if(!m_index.ContainsKey(key))	m_index.Add(key, i);
				}
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}

		/*-------------------------------------------------------------------------
		 글을 얻는다. 없으면 null
		---------------------------------------------------------------------------*/
		static public string Get(string kind, string name)
		{
			load();
			int	i;
			if(String.IsNullOrEmpty(name) || !m_index.TryGetValue(kind + "\t" + name, out i))	return null;
			StringBuilder	sb	= new StringBuilder();
			for(i++; (i < m_lines.Length) && !m_lines[i].StartsWith("@"); i++)	sb.AppendLine(m_lines[i]);
			return sb.ToString().Trim();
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
