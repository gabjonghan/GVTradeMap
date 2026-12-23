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
		static public void Load(string fname)
		{
			m_by_id.Clear();
			m_by_name.Clear();
			m_short.Clear();
			try{
				if(!File.Exists(fname))	return;
				foreach(string line in File.ReadAllLines(fname, Encoding.UTF8)){
					if(line.StartsWith("//"))	continue;
					string[]	tmp	= line.Split('\t');
					if(tmp.Length < 3)			continue;
					string		str	= tmp[2].Replace("|", "\n");
					int			id;
					if(int.TryParse(tmp[0], out id) && !m_by_id.ContainsKey(id))	m_by_id.Add(id, str);
					if(!m_by_name.ContainsKey(tmp[1]))								m_by_name.Add(tmp[1], str);
					if((tmp.Length >= 4) && (tmp[3] != "") && !m_short.ContainsKey(tmp[1]))	m_short.Add(tmp[1], tmp[3].Split(';'));
				}
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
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
