/*-------------------------------------------------------------------------

 아이템의 덧붙임 정보
 배의 성능, 레시피 책의 내용 (database/item_extra.txt. tools/make_item_extra.py 가 만든다)
 아이템 툴팁의 설명 아래에 덧붙인다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	static public class item_extra
	{
		static private Dictionary<int, string>		m_by_id		= new Dictionary<int, string>();
		static private Dictionary<string, string>	m_by_name	= new Dictionary<string, string>();
		static private Dictionary<string, string[]>	m_short		= new Dictionary<string, string[]>();	// 목록의 칸에 쓰는 짧은 값

		/*-------------------------------------------------------------------------
		 읽기
		 파일이 없으면 덧붙임 정보 없이 쓴다
		---------------------------------------------------------------------------*/
		static public void Load(string[] fnames)
		{
			m_by_id.Clear();
			m_by_name.Clear();
			m_short.Clear();
			foreach(string fname in fnames){
				try{
					if(!File.Exists(fname))	continue;
					// <extras><item id="번호" name="이름" short="a;b">글</item></extras>
					XmlDocument	doc	= new XmlDocument();
					doc.Load(fname);
					foreach(XmlNode n in doc.DocumentElement.ChildNodes){
						if(n.Name != "item")	continue;
						string	name	= Utility.Useful.XmlGetAttribute(n, "name", "");
						string	str		= n.InnerText.Replace("\r", "");
						string	sh		= Utility.Useful.XmlGetAttribute(n, "short", "");
						int		id;
						if(int.TryParse(Utility.Useful.XmlGetAttribute(n, "id", ""), out id) && !m_by_id.ContainsKey(id))	m_by_id.Add(id, str);
						if(!m_by_name.ContainsKey(name))							m_by_name.Add(name, str);
						if((sh != "") && !m_short.ContainsKey(name))				m_short.Add(name, sh.Split(';'));
					}
				}catch(Exception ex){
					Console.WriteLine(ex.ToString());
				}
			}
		}

		/*-------------------------------------------------------------------------
		 얻기. 없으면 ""
		 번호가 같아도 이름이 다른 아이템일 수 있으므로 이름을 먼저 본다
		---------------------------------------------------------------------------*/
		static public string Get(int id, string name)
		{
			string	str;
			if(m_by_name.TryGetValue(name, out str))	return str;
			return "";
		}

		/*-------------------------------------------------------------------------
		 목록의 칸에 쓰는 값(배: 0 필요 레벨 모험/교역/전투, 1 건조 일수). 없으면 ""
		---------------------------------------------------------------------------*/
		static public string GetShort(string name, int index)
		{
			string[]	tmp;
			if(!m_short.TryGetValue(name, out tmp))	return "";
			return (index < tmp.Length)? tmp[index]: "";
		}
	}
}
