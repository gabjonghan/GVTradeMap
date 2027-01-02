//-------------------------------------------------------------------------
//
// GetPrivateProfileString() 을 사용한 ini 파일 접근
//
//-------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Text;
using System.Runtime.InteropServices;

namespace Utility.Ini
{
	//-------------------------------------------------------------------------
	/// <summary>
	/// IniProfile 을 사용한 설정 관리
	/// </summary>
	public class IniProfileSetting : IniSettingBase
	{
		private string				m_file_name;

		//-------------------------------------------------------------------------
		/// <summary>
		/// 구축
		/// </summary>
		/// <param name="file_name">설정 파일명(전체 경로여야 한다)</param>
		public IniProfileSetting(string file_name)
		{
			if(String.IsNullOrEmpty(file_name))	throw new ArgumentException();
			m_file_name		= file_name;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 읽기
		/// </summary>
		public override void  Load()
		{
		 	IniProfile	ini	= new IniProfile(m_file_name);
			Load(ini);
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 기록
		/// </summary>
		public override void Save()
		{
			IniProfile	ini	= new IniProfile(m_file_name);
			Save(ini);
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 앞서 부른 뒤로 바뀐 것만 기록한다. 처음에는 파일에 있는 값과 견준다
		/// (한 항목마다 파일을 다시 쓰므로 모두 쓰면 0.4초쯤 멈춘다)
		/// </summary>
		public void SaveChanged()
		{
			changed_ini	ini	= new changed_ini(m_file_name, m_saved);
			Save(ini);
			m_saved		= ini.now;
		}
		private Dictionary<string, string>	m_saved;
		private class changed_ini : IniProfile
		{
			private readonly Dictionary<string, string>	m_old;
			public readonly Dictionary<string, string>	now	= new Dictionary<string, string>();
			public changed_ini(string file_name, Dictionary<string, string> old) : base(file_name){	m_old	= old;	}
			public override void SetProfile(string group_name, string name, string value)
			{
				string	key	= group_name + "\n" + name, v;
				if(m_old == null)	v	= base.GetProfile(group_name, name, "\x01");		// 아직 없는 칸은 \x01 이 돌아온다
				else if(!m_old.TryGetValue(key, out v))	v	= null;
				if(v != value)	base.SetProfile(group_name, name, value);
				now[key]	= value;
			}
		}
	}

	//-------------------------------------------------------------------------
	/// <summary>
	/// GetPrivateProfileString() 을 사용한 ini 파일 접근
	/// </summary>
	public class IniProfile : IniBase
	{
		/// <summary>
		/// API 선언
		/// ini 파일 읽기
		/// </summary>
		[DllImport("kernel32.dll", EntryPoint="GetPrivateProfileString")]
		private static extern uint GetPrivateProfileString(
			  string lpApplicationName
			, string lpKeyName
			, string lpDefault
			, System.Text.StringBuilder StringBuilder
			, uint nSize
			, string lpFileName ); 

		/// <summary>
		/// API 선언
		/// ini 파일 쓰기
		/// </summary>
		[DllImport("kernel32.dll", EntryPoint="WritePrivateProfileString")] 
		private static extern uint WritePrivateProfileString(
			  string lpApplicationName
			, string lpEntryName
			, string lpEntryString
			, string lpFileName ); 
	

		private const int			BUFF_LEN		= 256;	// 문자수
		private string				m_file_name;

		//-------------------------------------------------------------------------
		/// <summary>
		/// 구축
		/// </summary>
		/// <param name="file_name"></param>
		public IniProfile(string file_name)
		{
			m_file_name		= file_name;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 데이터가 있는지 여부를 얻는다.
		/// 일단 무조건 true 를 반환한다.
		/// </summary>
		/// <param name="group_name"></param>
		/// <param name="name"></param>
		/// <returns></returns>
		protected override bool HasProfile(string group_name, string name)
		{
			return true;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// string 데이터 취득
		/// </summary>
		/// <param name="group_name">그룹명</param>
		/// <param name="name">이름</param>
		/// <param name="default_value">초기값</param>
		/// <returns>취득된 데이터</returns>
		public override string GetProfile(string group_name, string name, string default_value)
		{
			StringBuilder	sb	= new StringBuilder(BUFF_LEN);
			uint			ret	= GetPrivateProfileString(	group_name,
															name,
															default_value,
															sb, Convert.ToUInt32(sb.Capacity),
															m_file_name);
			return sb.ToString();
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// string[] 데이터 취득
		/// </summary>
		/// <param name="group_name">그룹명</param>
		/// <param name="name">이름</param>
		/// <param name="default_value">초기값</param>
		/// <returns>취득된 데이터</returns>
		public override string[] GetProfile(string group_name, string name, string[] default_value)
		{
			throw new NotImplementedException();
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// string데이터설정
		/// </summary>
		/// <param name="group_name">그룹명</param>
		/// <param name="name">이름</param>
		/// <param name="value">데이터</param>
		public override void SetProfile(string group_name, string name, string value)
		{
			uint	ret		= WritePrivateProfileString(group_name,
														name,
														value,
														m_file_name);
			if(ret == 0){
				throw new Exception("데이터 쓰기에 실패");
			}
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// string[]데이터설정
		/// </summary>
		/// <param name="group_name">그룹명</param>
		/// <param name="name">이름</param>
		/// <param name="value">데이터</param>
		public override void SetProfile(string group_name, string name, string[] value)
		{
			throw new NotImplementedException();
		}
	}
}
