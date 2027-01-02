//-------------------------------------------------------------------------
// 화면 검증용 실행 인자 (tools/smoke/scenes.ps1 에서 사용)
//	--perf-log <파일>	로딩이 끝나면 "ready", 이후 300프레임마다 "frame_ms <평균>" 을 덧붙인다
//	--fixed-time <시각>	계절(풍향) 계산에 쓰는 현재 시각을 고정한다. 예: 2026-01-01T12:00:00
//	--ignore-mouse		마우스 위치에 따른 강조를 그리지 않는다
// 인자가 없으면 평소 동작과 같다
//-------------------------------------------------------------------------
using System;
using System.Globalization;
using System.IO;

//-------------------------------------------------------------------------
namespace Utility
{
	//-------------------------------------------------------------------------
	/// <summary>
	/// 화면 검증용 실행 인자, static 클래스
	/// </summary>
	static public class smoke_option
	{
		private const int		READY_FRAMES	= 30;	// 로딩 뒤 화면이 자리 잡을 때까지의 프레임 수
		private const int		PERF_FRAMES		= 300;	// 평균을 내는 프레임 수

		static private string	m_perf_log		= null;
		static private DateTime	m_fixed_time	= DateTime.MinValue;
		static private bool		m_ignore_mouse	= false;
		static private string	m_show_linked	= null;		// 시작한 뒤 관리 창에 이 이름의 연결을 띄운다(관리 창 확인용)
		static private bool		m_is_ready		= false;
		static private int		m_frames		= 0;
		static private double	m_total_ms		= 0;

		static public bool is_perf_log{		get{	return m_perf_log != null;	}}
		static public bool ignore_mouse{	get{	return m_ignore_mouse;		}}
		static public string show_linked{
			get{	return m_show_linked;	}
			set{	m_show_linked	= value;	}
		}
		static public DateTime now{			get{	return (m_fixed_time != DateTime.MinValue)? m_fixed_time: DateTime.Now;	}}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 실행 인자를 해석한다
		/// </summary>
		static public void init(string[] args)
		{
			m_ignore_mouse	= Array.IndexOf(args, "--ignore-mouse") >= 0;
			m_perf_log		= get_value(args, "--perf-log");
			m_show_linked	= get_value(args, "--show-linked");
			string	time	= get_value(args, "--fixed-time");
			if(time != null){
				m_fixed_time	= DateTime.Parse(time, CultureInfo.InvariantCulture);
			}
		}

		static private string get_value(string[] args, string name)
		{
			int		index	= Array.IndexOf(args, name);
			if(index < 0)					return null;
			if(index + 1 >= args.Length)	return null;
			return args[index + 1];
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 로딩이 끝난 뒤 그린 프레임 하나의 처리 시간을 더한다
		/// </summary>
		static public void add_frame(double ms)
		{
			if(!is_perf_log)	return;

			m_frames++;
			m_total_ms	+= ms;
			if(!m_is_ready){
				if(m_frames < READY_FRAMES)	return;
				m_is_ready	= true;
				File.AppendAllText(m_perf_log, "ready\r\n");
			}else{
				if(m_frames < PERF_FRAMES)	return;
				File.AppendAllText(m_perf_log, "frame_ms " + (m_total_ms / m_frames).ToString("F3", CultureInfo.InvariantCulture) + "\r\n");
			}
			m_frames	= 0;
			m_total_ms	= 0;
		}
	}
}
