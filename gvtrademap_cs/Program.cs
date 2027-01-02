using System;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using System.Reflection;
using Utility;

namespace gvtrademap_cs
{
	static class Program
	{
		/// <summary>
		/// 실행에 필요한 DLL 을 모두 읽을 수 있는지 확인한다
		/// SkiaSharp 는 directx.dll 만 참조하고, System.Memory 등은 SkiaSharp 만 참조한다
		/// </summary>
		static bool load_assemblies(out AssemblyName error_ass)
		{
			if(!Useful.LoadReferencedAssembly(Assembly.GetExecutingAssembly(), out error_ass))	return false;

			foreach(string name in new string[]{ "directx", "SkiaSharp" }){
				if(!Useful.LoadReferencedAssembly(Assembly.Load(name), out error_ass))	return false;
			}
			return true;
		}

		/// <summary>
		/// 애플리케이션의 메인 진입점입니다.
		/// </summary>
		[STAThread]
		static void Main()
		{
			// 고DPI 화면에서 흐려지지 않도록 DPI 인식을 켠다
			// 게임 화면 캡처가 어긋나면 --no-dpi-aware 를 붙여 실행하면 예전처럼 동작한다
			smoke_option.init(Environment.GetCommandLineArgs());		// 화면 검증용 인자
			if(Array.IndexOf(Environment.GetCommandLineArgs(), "--no-dpi-aware") < 0)	Useful.EnableDpiAware();

			Mutex	m	= new Mutex(false, "mutex_gvtrademap_cs_cookie_Zephyros");
			string	device_info_string	= "";
	
			if(m.WaitOne(0, false)){
				Application.EnableVisualStyles();
				Application.SetCompatibleTextRenderingDefault(false);
				Useful.SetDefaultFont();		// 창을 만들기 전에 부른다

				// 가져오기로 풀어 둔 기록이 있으면 읽기 전에 제자리로 옮긴다
				try{
					user_backup.ApplyPending(Application.StartupPath);
				}catch(Exception ex){
					MessageBox.Show("가져온 기록을 넣지 못했습니다.\n" + ex.Message, def.WINDOW_TITLE, MessageBoxButtons.OK, MessageBoxIcon.Warning);
				}

				AssemblyName	error_ass	= null;
				if(!load_assemblies(out error_ass)){
					MessageBox.Show(error_ass.Name + ".dll 을 읽을 수 없습니다.\n압축을 푼 파일을 모두 같은 폴더에 두고 실행하십시오.", def.WINDOW_TITLE, MessageBoxButtons.OK, MessageBoxIcon.Error);
					return;
				}
#if !DEBUG
				try{
#endif
					using(gvtrademap_cs_form frm = new gvtrademap_cs_form())
					{
						if(frm.Initialize()){		// 초기화
							device_info_string	= frm.device_info_string;
							frm.Show();				// 표시 시작

							int		old_tick_count	= System.Environment.TickCount;
							while(frm.Created){
								// 초당 60 프레임을 한계로 삼는다
								// 그다지 정확도가 높지는 않을 것이다
								if(System.Environment.TickCount - old_tick_count >= 1000/60){
									old_tick_count	= System.Environment.TickCount;
									if(smoke_option.is_perf_log){
										// 프레임 스킵 없이 매번 그려서 잰다
										bool		is_draw	= frm.request_draw_for_perf();
										Stopwatch	sw		= Stopwatch.StartNew();
										frm.update_main_window();
										if(is_draw)	smoke_option.add_frame(sw.Elapsed.TotalMilliseconds);
									}else{
										frm.update_main_window();
									}
								}
								Useful.FixNewFormsDpi();		// 다른 배율의 모니터에 새로 뜬 창을 그 배율로 맞춘다
								Application.DoEvents();
								Thread.Sleep(1);		// 가능한 한 CPU 를 쓰지 않는다
														// 처리가 제때 끝나지 않아도 반드시 쉰다
							}
						}
					}
#if !DEBUG
				}catch(Exception ex){
					// 예기치 못한 오류
					using(
						error_form	dlg = new error_form(def.WINDOW_TITLE,
														ex,
														def.WINDOW_TITLE,
														def.URL4,
														(device_info_string != "")? device_info_string: "미취득") ){
						dlg.ShowDialog();
					}
				}
#endif
			}else{
				// 이미 실행 중이다
				// 활성화시키고 종료한다
				gvtrademap_cs_form.ActiveGVTradeMap();
			}
			if(gvtrademap_cs_form.IsRestartRequested){
				// 새로 켠 것이 "이미 실행 중"으로 끝나지 않게 먼저 놓아 준다
				m.ReleaseMutex();
				Process.Start(Application.ExecutablePath);
			}
			// m 이 GC 에 의해 해제되지 않도록 한다
			GC.KeepAlive(m);
		}
	}
}
