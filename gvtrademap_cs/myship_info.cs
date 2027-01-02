/*-------------------------------------------------------------------------

 본인 배 정보
 정보 취득은 LocalPC 또는 내비게이션 클라이언트로부터 수행한다
 날짜만 얻을 수 있을 때의 위치 예측 표시 포함

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Text;

using directx;
using gvo_base;
using Utility;
using win32;

using net_base;
using gvo_net_base;
using System.Drawing;
using System.Windows.Forms;

/*-------------------------------------------------------------------------
 
---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------
	 
	---------------------------------------------------------------------------*/
	public class myship_info {
		// 내비게이션 클라이언트로부터의 수신 타임아웃
		// 타임아웃 시에는 나침반 각도를 초기화한다
		// 항로 공유 시에는 해상이 아닌 것으로 취급한다
		private const int FROM_CLIENT_RECEIVE_TIME_OUT = 1000 * 5;  // 5초
																	// 해상이 아니라고 판단하는 시간
																	// 이 시간 동안 날짜를 캡처하지 못하면 해상이 아니라고 판단한다
																	// 도달 예상 위치 리셋도 얽혀 있으므로 조금 길게 설정한다
		private const int OUT_OF_SEA_TIME_OUT = 1000 * 5;   // 5초
															// 도달예상위치
		private const float STEP_POSITION_SPEED_MIN = 1;		// 아무것도 표시하지 않는 속도
		private const int COURSE_DAYS = 10;		// 진행 방향선은 열흘 거리까지
		private const float COURSE_LENGTH_MIN = 40;	// 느리거나 지도를 줄였을 때의 진행 방향선의 길이(화면 픽셀)
		private const int VIEW_RINGS = 4;
															// 진행 방향선의 길이
		private const float ANGLE_LINE_LENGTH = 3000;

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		private gvt_lib m_lib;				  // 
		private GvoDatabase m_db;				   // 


		private Point m_pos;					// 본인 배 위치
												// 항로 공유 시에 이 값을 넘긴다
		private float m_angle;			  // 본인 배의 방향
		private bool m_is_in_the_sea;	   // 해상일 때 true
											//		도달 예상 표시 애니메이션용 속도

		private gvo_server_service m_server_service;		// 내비게이션 클라이언트로부터의 수신

		private DateTimer m_capture_timer;	  // 캡처간격용
		private int m_capture_interval;	 // 캡처간격
		private DateTimer m_expect_pos_timer;	   // 예상위치계산용
		private DateTimer m_expect_delay_timer; // 예상 위치 소거용 딜레이 타이머

		private Vector2 m_expect_vector;		// 예상위치용각도
		public bool IsFrozen;		// 전투 중이다. 배가 그 자리에 있으므로 어림해 밀고 나가지 않는다
		private bool m_is_draw_expect_pos;  // 예상 위치를 그릴 때 true

		private bool m_capture_sucess;	  // 측량 위치를 얻었을 때 true
											// UpdateDomains() 를 호출할 때마다 false 가 되고, 얻었을 때만 true 가 된다

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		/*-------------------------------------------------------------------------
		 항해 기록(측정용): 읽힌 자리와 방향을 시각과 함께 temp\sail_log.txt 에 적는다
		 변침할 때 실제로 얼마나 늦어지는지 재려는 것이다(사용자 요청 2026-12-27. tools/analyze_sail_log.py 가 읽는다)
		 줄: 시각(ms)<탭>x<탭>y<탭>방향<탭>일수. 5 MB 를 넘으면 .old 로 넘긴다
		---------------------------------------------------------------------------*/
		private System.Text.StringBuilder m_sail_log = new System.Text.StringBuilder();
		private int m_sail_log_lines;
		private int m_sail_log_tick;
		private void write_sail_log(int days) {
			if (unchecked(Environment.TickCount - m_sail_log_tick) < 240) return;		// 더 자주 읽어도 기록은 종전의 간격으로
			m_sail_log_tick = Environment.TickCount;
			m_sail_log.Append(DateTime.UtcNow.Ticks / 10000).Append('\t').Append(m_pos.X).Append('\t').Append(m_pos.Y).Append('\t')
						.Append(m_angle.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)).Append('\t').Append(days).Append("\r\n");
			if (++m_sail_log_lines < 10) return;
			try {
				System.IO.FileInfo fi = new System.IO.FileInfo(def.SAIL_LOG_FULLFNAME);
				if (fi.Exists && (fi.Length > 5 * 1024 * 1024)) {
					string old = def.SAIL_LOG_FULLFNAME + ".old";
					if (System.IO.File.Exists(old)) System.IO.File.Delete(old);
					System.IO.File.Move(def.SAIL_LOG_FULLFNAME, old);
				}
				System.IO.File.AppendAllText(def.SAIL_LOG_FULLFNAME, m_sail_log.ToString());
			} catch {
			}
			m_sail_log.Length = 0;
			m_sail_log_lines = 0;
		}
		public Point pos { get { return m_pos; } }
		public float angle { get { return m_angle; } }
		public gvo_server_service server_service { get { return m_server_service; } }
		public bool is_in_the_sea { get { return m_is_in_the_sea; } }
		public bool is_analized_pos {
			get {
				if (m_pos.X < 0) return false;
				if (m_pos.Y < 0) return false;
				return true;
			}
		}
		private bool is_draw_expect_pos {
			get {
				if (!m_is_draw_expect_pos) return false;
				if (m_expect_vector == Vector2.Empty) return false;
				return true;
			}
		}
		public DateTime DaysTime = DateTime.MinValue;		// 항해 일수를 마지막으로 읽은 때(바다에서만 보인다)
		public bool capture_sucess { get { return m_capture_sucess; } }
		public int Slot;				// 읽고 있는 배가 1P(0)인가 2P(1)인가. 항로를 그 배의 것으로 잇는다
		public bool IsHeld;			// 읽고 있는 창의 캐릭터를 아직 모른다. 그동안 이자일수·조선을 세지 않는다
		public string Who = "";		// 항로에 적을 이름(1P 는 "")
		// 나아가는 방향과 속력(HUD 와 같은 필터). speed_calculator 의 각도는 20초가 넘는 자취로 재서 꺾으면 한참 늦는다(사용자 요청 2026-12-31)
		public course_tracker Track;
		public float Course { get { return (Track != null) ? Track.Angle : m_db.SpeedCalculator.angle; } }
		private float show_speed { get { return ((Track != null) && (Track.ShowSpeed >= 0)) ? Track.ShowSpeed : course_speed; } }
		private float course_speed { get { return ((Track != null) && (Track.Speed >= 0)) ? Track.Speed : m_db.SpeedCalculator.speed_map; } }
		public int NearMs { get { return Math.Max(1200, m_capture_interval * 5 / 2); } }
		public bool IsPortNear;		// 목적지 항구 바로 앞. 좌표가 끊기면 입항한 것이라 어림해 밀지 않는다
		public int CaptureInterval { get { return m_capture_interval; } }
		// 다른 캐릭터의 배를 읽기 시작한다. pos 는 그 배의 마지막 자리(모르면 -1,-1)
		public void Forget(Point pos, float angle) {
			m_pos = pos;
			m_angle = angle;
			m_is_in_the_sea = false;
			m_capture_sucess = false;
			reset_expect();
		}

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public myship_info(gvt_lib lib, GvoDatabase db) {
			m_lib = lib;
			m_db = db;

			m_pos = new Point(-1, -1);
			m_angle = -1;
			m_is_in_the_sea = false;
			// 도달 예상 애니메이션용 속도
			//			m_show_speed			= 0;

			m_server_service = new gvo_server_service();		// 내비게이션 클라이언트로부터의 수신
			m_capture_timer = new DateTimer();			  // 캡처간격용
			m_expect_pos_timer = new DateTimer();			   // 예상위치계산용
			m_expect_delay_timer = new DateTimer();			 // 예상 위치 소거용 딜레이 타이머

			m_capture_sucess = false;

			// 도달 예상 위치를 리셋
			reset_expect();
		}

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		private void reset_expect() {
			m_expect_vector = Vector2.Empty;
			m_is_draw_expect_pos = false;
			m_expect_pos_timer.StartSection();
		}

		/*-------------------------------------------------------------------------
		 업데이트
		---------------------------------------------------------------------------*/
		public void Update() {
			m_capture_sucess = false;

			// 서버업데이트
			update_server();

			// 캡처 간격 갱신
			update_capture_interval();

			// 정보 갱신
			if (m_lib.setting.is_server_mode) {
				// 내비게이션 클라이언트로부터의 수신
				do_receive_client();
			} else {
				// 화면캡처
				do_capture();
				// 로그로부터의 해역 변동 갱신
				m_db.GvoChat.UpdateSeaArea_DoRequest();
			}
		}

		/*-------------------------------------------------------------------------
		 서버업데이트
		---------------------------------------------------------------------------*/
		private void update_server() {
			if (m_lib.setting.is_server_mode) {
				// 서버모드
				// 시작하지 않았으면 시작한다
				if (!m_server_service.is_listening) {
					m_server_service.Listen(m_lib.setting.port_index);
				}
			} else {
				// 통상모드
				// 시작했으면 종료한다
				m_server_service.Close();
			}
		}

		/*-------------------------------------------------------------------------
		 화면 캡처 간격을 갱신한다
		---------------------------------------------------------------------------*/
		private void update_capture_interval() {
			switch (m_lib.setting.capture_interval) {
				case CaptureIntervalIndex.Per250ms:
					m_capture_interval = m_is_in_the_sea ? 100 : 250;		// 항해 중에는 안내가 늦지 않게 더 자주 읽는다(사용자 요청 2026-12-31)
					break;
				case CaptureIntervalIndex.Per500ms:
					m_capture_interval = 500;
					break;
				case CaptureIntervalIndex.Per2000ms:
					m_capture_interval = 2000;
					break;
				case CaptureIntervalIndex.Per1000ms:
				default:
					m_capture_interval = 1000;
					break;
			}
		}

		/*-------------------------------------------------------------------------
		 캡처
		---------------------------------------------------------------------------*/
		private void do_capture() {
			// 지난번 캡처로부터의 경과 시간을 얻는다
			int sectiontime = m_capture_timer.GetSectionTimeMilliseconds();
			if (sectiontime < m_capture_interval) {
				// 캡처 간격이 아니다
				return;
			}
			// 간격 측정 리셋
			m_capture_timer.StartSection();

			// 정보업데이트
			update_myship_data(sectiontime, get_myship_data());
		}

		/*-------------------------------------------------------------------------
		 본인 배의 정보를 얻는다
		 캡처 관련 정보
		 어느 시점의 스냅샷이 된다
		---------------------------------------------------------------------------*/
		private gvo_analized_data get_myship_data() {
			// 항로 기록이 없으면 아무것도 하지 않는다
			if (!m_lib.setting.save_searoutes) return null;

			// 캡처 방법 지정
			if (m_lib.setting.windows_vista_aero) m_db.Capture.capture_mode = gvo_capture.mode.vista;
			else m_db.Capture.capture_mode = gvo_capture.mode.xp;

			// 화면캡처
			// 일수, 측량 좌표, 나침반 각도
			m_db.Capture.CaptureAll();

			// 정보를 구축해서 반환한다
			return gvo_analized_data.FromAnalizedData(m_db.Capture, m_db.GvoChat);
		}

		/*-------------------------------------------------------------------------
		 클라이언트로부터의 수신 확인
		---------------------------------------------------------------------------*/
		private void do_receive_client() {
			// 캡처 정보를 수신했는지 조사
			gvo_analized_data data = get_received_capture_data();

			if (data == null) {
				if (m_capture_timer.GetSectionTimeMilliseconds() >= FROM_CLIENT_RECEIVE_TIME_OUT) {
					// 수신 타임아웃
					// 해상에 있지 않다고 판단한다
					m_is_in_the_sea = false;
					// 도달 예상을 리셋
					reset_expect();
				}
				return;
			}

			// 지난번부터의 경과 시간을 얻는다
			int sectiontime = m_capture_timer.GetSectionTimeMilliseconds();
			// 간격 측정 리셋
			m_capture_timer.StartSection();

			// 정보업데이트
			update_myship_data(sectiontime, data);
		}

		/*-------------------------------------------------------------------------
		 수신 정보를 얻는다
		 캡처 관련 정보
		 해역 변동은 이 메서드 안에서 갱신해 버린다
		---------------------------------------------------------------------------*/
		private gvo_analized_data get_received_capture_data() {
			gvo_tcp_client client = m_server_service.GetClient();
			if (client == null) return null;

			// 해역변동
			gvo_map_cs_chat_base.sea_area_type[] sea_info = client.sea_info;		// 복사본을 얻는다
			if (sea_info != null) {
				foreach (gvo_map_cs_chat_base.sea_area_type i in sea_info) {
					switch (i.type) {
						case gvo_map_cs_chat_base.sea_type.safty:
							m_db.SeaArea.SetType(i.name, sea_area.sea_area_once.sea_type.safty, "로그", m_db.SeaArea.RecordServer);
							break;
						case gvo_map_cs_chat_base.sea_type.lawless:
							m_db.SeaArea.SetType(i.name, sea_area.sea_area_once.sea_type.lawless, "로그", m_db.SeaArea.RecordServer);
							break;
						default:
							m_db.SeaArea.SetType(i.name, sea_area.sea_area_once.sea_type.normal, "로그", m_db.SeaArea.RecordServer);
							break;
					}
				}
			}

			gvo_analized_data data = client.capture_data;   // 복사본을 얻는다
															// 캡처 정보를 수신했으면 정보를 반환한다
			if (data.capture_days_success || data.capture_success) {
				return data;
			}
			// 정보를 수신하지 않았다
			return null;
		}

		/*-------------------------------------------------------------------------
		 본인 배의 정보 갱신
		 클라이언트에서 수신한 정보인지 직접 얻은 정보인지는 고려하지 않는다
		---------------------------------------------------------------------------*/
		private void update_myship_data(int sectiontime, gvo_analized_data data) {
			// 
			if (data == null) return;

			// 항로 기록이 없으면 아무것도 하지 않는다
			if (!m_lib.setting.save_searoutes) {
				// 위치와 각도는 초기화한다
				m_pos = new Point(-1, -1);
				m_is_in_the_sea = false;
				// 도달 예상을 리셋
				reset_expect();
				return;
			}

			// 경과 시간만 추가
			m_db.SpeedCalculator.AddIntervalOnly(sectiontime);

			// 조선 시작과 종료
			// 동시에 플래그가 선 경우에는 종료를 우선한다
			if (data.is_start_build_ship && !IsHeld) {
				m_db.Chars[Slot].Build.StartBuildShip(data.build_ship_name);
			}
			if (data.is_finish_build_ship && !IsHeld) {
				m_db.Chars[Slot].Build.FinishBuildShip();
			}

			// 날짜 캡처에 성공했으면 이자로부터의 일수를 갱신한다
			if (data.capture_days_success) {
				DaysTime = DateTime.Now;
				// 이자로부터의 일수를 갱신한다
				if (!IsHeld) m_db.Chars[Slot].Interest.Update(data.days, data.interest);
				// 조선 일수를 갱신한다
				if (!IsHeld) m_db.Chars[Slot].Build.Update(data.days);
			} else {
				if (m_expect_delay_timer.GetSectionTimeMilliseconds() > OUT_OF_SEA_TIME_OUT) {
					// 해상이 아니다
					m_is_in_the_sea = false;
					// 도달 예상을 리셋
					reset_expect();
				}
				// 날짜 캡처에 실패하면 그 외의 분석은 하지 않는다
				return;
			}

			// 캡처가 성공했는지 확인
			if (!data.capture_success) {
				// 날짜만 캡처 성공
				m_is_draw_expect_pos = true;		// 도달 예상 위치를 그릴 필요 있음
													// 딜레이 타이머 리셋
				m_expect_delay_timer.StartSection();
				return;
			}

			// 본인 배의 위치
			m_pos = new Point(data.pos_x, data.pos_y);
			m_angle = data.angle;
			m_is_in_the_sea = true;	 // 해상
			m_capture_sucess = true;		// 캡처 성공
			write_sail_log(data.days);

			// 측량 위치를 추가한다
			// 위치에 따라서는 추가되지 않는다
			m_db.SeaRoute.AddPoint(m_pos,
									data.days,
									gvo_chat.ToIndex(data.accident), Slot, Who);

			// 속도 산출
			// 갱신 간격은 이미 설정되어 있다
			m_db.SpeedCalculator.Add(m_pos, 0);
			m_db.SeaRoute.NoteSpeed(m_db.SpeedCalculator.speed_knot, Slot);		// 항해 기록의 최고 속도

			// 캡처 시에는 그리기를 스킵하지 않는다
			m_lib.device.SetMustDrawFlag();

			// 도달 위치 예상용 각도 갱신
			m_expect_vector = transform.ToVector2(gvo_capture.AngleToVector(m_angle));
			// 타이머 리셋
			m_expect_pos_timer.StartSection();
			m_expect_delay_timer.StartSection();
			m_is_draw_expect_pos = false;   // 분석이 되고 있으므로 예상 위치를 그릴 필요가 없다
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		public void Draw() {
			if (!is_analized_pos) return;

			// 각도선은 깊이 판정을 끄고 그리므로, 그때까지 모아 둔 것이 먼저 그려진다
			// 배를 먼저 그리면 나중에 그리는 장소 강조의 어두운 막에 덮이므로 각도선을 모두 그린 뒤에 그린다
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_angle_line_proc), ANGLE_LINE_LENGTH);
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_myship_proc), ANGLE_LINE_LENGTH);
		}

		/*-------------------------------------------------------------------------
		 본인 배의 화면 좌표
		---------------------------------------------------------------------------*/
		// 정수 좌표의 계단을 편 자리(course_tracker.PosOffset)
		private Vector2 draw_pos {
			get {
				Vector2 p = transform.ToVector2(m_pos);
				return ((Track != null) && is_in_the_sea) ? p + Track.PosOffset : p;
			}
		}
		private Vector2 get_myship_local_pos(Vector2 offset, LoopXImage image) {
			return image.GlobalPos2LocalPos(transform.game_pos2_map_pos(draw_pos, m_lib.loop_image), offset);
		}

		/*-------------------------------------------------------------------------
		 본인 배의 각도선 그리기
		---------------------------------------------------------------------------*/
		private void draw_angle_line_proc(Vector2 offset, LoopXImage image) {
			draw_angle_line_all(get_myship_local_pos(offset, image), image);
		}

		/*-------------------------------------------------------------------------
		 본인 배 그리기
		---------------------------------------------------------------------------*/
		private void draw_myship_proc(Vector2 offset, LoopXImage image) {
			Vector2 pos = get_myship_local_pos(offset, image);

			// 도달예상위치
			bool is_expect = false;
			if (m_lib.setting.draw_setting_myship_expect_pos) {
				if (draw_expect_pos(pos, course_speed)) {
					is_expect = true;
				}
			}
			// 본인 배의 위치
			if (!is_expect) draw_arrow(pos);
		}

		// 배는 나아가는 쪽을 가리키는 화살표다(사용자 결정 2026-12-31: 배 그림은 작아서 알아보기 어렵다)
		public int ArrowColor = unchecked((int)0xFFFF9416);		// 1P·2P 색
		private float m_arrow_angle;		// 방향을 모르는 동안(항구 등)에는 마지막 방향
		private void draw_arrow(Vector2 pos) {
			float angle = (Course >= 0) ? Course : m_angle;
			if (angle >= 0) m_arrow_angle = angle;
			DrawArrow(m_lib, pos, m_arrow_angle, ArrowColor);
		}
		static private gv_path[] s_arrows = new gv_path[180];		// 2도마다. 그린 것을 모아 두었다가 그리므로 버리지 않는다
		static public void DrawArrow(gvt_lib lib, Vector2 pos, float angle, int color) {
			int no = (((int)Math.Round(angle / 2)) % 180 + 180) % 180;
			if (s_arrows[no] == null) {
				float[] xy = new float[] { 0, -11, 7.5f, 8.5f, 0, 4.5f, -7.5f, 8.5f };
				double a = no * 2 * Math.PI / 180;
				float cos = (float)Math.Cos(a), sin = (float)Math.Sin(a);
				for (int i = 0; i < xy.Length; i += 2) {
					float x = xy[i], y = xy[i + 1];
					xy[i] = x * cos - y * sin;
					xy[i + 1] = x * sin + y * cos;
				}
				s_arrows[no] = new gv_path();
				s_arrows[no].AddPolygon(xy, 0);
			}
			float dpi = Useful.GetDpiRatio();
			lib.device.SetDepthTest(false);
			lib.device.DrawPath(s_arrows[no], pos, dpi, unchecked((int)0x70000000), 5.5f * dpi);
			lib.device.DrawPath(s_arrows[no], pos, dpi, -1, 3.5f * dpi);
			lib.device.DrawPath(s_arrows[no], pos, dpi, color, 0);
			lib.device.SetDepthTest(true);
		}

		/*-------------------------------------------------------------------------
		 각도선을 그리기(사용자 결정 2026-12-31)
		 나아가는 방향은 열흘 거리까지만 긋는다. 지도 끝까지 그으면 1도만 바뀌어도 먼 끝이 크게 흔들린다.
		 바라보는 방향(나침반)은 긴 선 대신 배 앞의 짧은 부채꼴이다
		---------------------------------------------------------------------------*/
		private void draw_angle_line_all(Vector2 pos, LoopXImage image) {
			if (!m_lib.setting.draw_myship_angle || !is_in_the_sea) return;

			DrawSettingMyShipAngle flag = m_lib.setting.draw_setting_myship_angle;
			bool is_course = Course >= 0;		// 나아가는 방향을 아직 모르면 바라보는 방향으로 긋는다
			if (((flag & DrawSettingMyShipAngle.draw_0) != 0) && (m_angle >= 0)) DrawView(m_lib, pos, m_angle);
			if ((flag & (is_course ? DrawSettingMyShipAngle.draw_1 : DrawSettingMyShipAngle.draw_0)) == 0) return;
			float day = (speed_calculator.MapToKnotSpeed(show_speed) >= STEP_POSITION_SPEED_MIN) ? transform_speed(show_speed, image) : 0;
			DrawCourse(m_lib, pos, is_course ? Course : m_angle, day, m_lib.setting.draw_setting_myship_angle_with_speed_pos, m_lib.setting.enable_line_antialias);
		}
		// 나아가는 방향. day 는 하루에 가는 거리(화면 픽셀)
		static public void DrawCourse(gvt_lib lib, Vector2 pos, float angle, float day, bool is_step, bool is_smooth) {
			if (angle < 0) return;
			float dpi = Useful.GetDpiRatio();
			Vector2 vec = transform.ToVector2(gvo_capture.AngleToVector(angle));
			Vector2 side = new Vector2(vec.Y, -vec.X);
			Color color = Color.FromArgb(230, 255, 255, 255);
			lib.device.SetDepthTest(false);
			lib.device.line.Antialias = is_smooth;
			lib.device.line.Width = 1.5f * dpi;
			lib.device.line.Draw(new Vector2[] { pos, pos + vec * Math.Max(COURSE_LENGTH_MIN * dpi, day * COURSE_DAYS) }, color);
			for (int i = 1; is_step && (day > 0) && (i <= COURSE_DAYS); i++) {
				bool is_five = i % 5 == 0;
				if (!is_five && (day < 7 * dpi)) continue;		// 촘촘하면 닷새마다만
				float l = (is_five ? 4.5f : 2.5f) * dpi;
				Vector2 p = pos + vec * (day * i);
				lib.device.line.Draw(new Vector2[] { p - side * l, p + side * l }, color);
			}
			lib.device.SetDepthTest(true);
		}
		// 바라보는 방향. 멀수록 옅은 부채꼴
		static private gv_path[] s_views = new gv_path[180 * VIEW_RINGS];
		static public void DrawView(gvt_lib lib, Vector2 pos, float angle) {
			int no = (((int)Math.Round(angle / 2)) % 180 + 180) % 180;
			float dpi = Useful.GetDpiRatio();
			lib.device.SetDepthTest(false);
			for (int k = 0; k < VIEW_RINGS; k++) {
				int at = no * VIEW_RINGS + k;
				if (s_views[at] == null) {
					const int N = 10;
					float[] xy = new float[(N + 2) * 2];
					for (int i = 0; i <= N; i++) {
						double a = (no * 2 - 25 + 50.0 * i / N) * Math.PI / 180;
						xy[i * 2 + 2] = (float)(Math.Sin(a) * (22 + k * 10));
						xy[i * 2 + 3] = (float)(-Math.Cos(a) * (22 + k * 10));
					}
					s_views[at] = new gv_path();
					s_views[at].AddPolygon(xy, 0);
				}
				lib.device.DrawPath(s_views[at], pos, dpi, unchecked((int)0x28FFFFFF), 0);
			}
			lib.device.SetDepthTest(true);
		}

		/*-------------------------------------------------------------------------
		 속도를 하루에 나아간 거리로 변환한다
		 지도의 확대축소가 고려된다
		---------------------------------------------------------------------------*/
		private float transform_speed(float speed, LoopXImage image) {
			speed = update_step_position_speed(speed);
			// 맵 좌표계로 변환
			// 측량 좌표의 세로가로비와 지도 좌표의 세로가로비가 다르면 이상해지므로 주의
			speed *= transform.get_rate_to_map_x(image);
			// 표시 스케일을 고려
			speed *= image.ImageScale;

			return speed;
		}

		/*-------------------------------------------------------------------------
		 표시용속도
		 속도와 표시용 속도의 차가 클수록 크게 속도에 가까워지고
		 차가 작을 때는 천천히 속도에 가까워진다
		---------------------------------------------------------------------------*/
		private float update_step_position_speed(float speed_map) {
			speed_map *= 60;										// 1 분간 나아가는 거리
																	//
			return speed_map;
			//
			/*
						float	gap	= Math.Abs(speed_map - m_show_speed);

						gap	*= gap;						// 갭이 클수록 빠르게 가까워진다
						if(gap > 300)	gap	= 300;		// 최대 갭
						gap		*= 1f/(30);				// 
						if(gap < 0.4f)	gap	= 0.4f;		// 도달 속도가 너무 느릴 경우에 조정한다

						if(speed_map > m_show_speed){
							m_show_speed	+= gap;
							if(m_show_speed > speed_map)	m_show_speed = speed_map;
						}else{
							m_show_speed	-= gap;
							if(m_show_speed < speed_map)	m_show_speed = speed_map;
						}
						return m_show_speed;
			*/
		}

		/*-------------------------------------------------------------------------
		 도달예상위치
		 도달예상위치를 그리기시작하면 true를 반환
		---------------------------------------------------------------------------*/
		private const int EXPECT_POS_MAX = 10 * 1000;		// 이보다 오래 좌표를 못 읽으면 마지막 자리에 그린다
		private bool draw_expect_pos(Vector2 pos, float speed) {
			// 표시할 필요가 있는지 확인
			if (!is_draw_expect_pos || IsFrozen) return false;
			// 최저속도
			if (speed_calculator.MapToKnotSpeed(speed) < STEP_POSITION_SPEED_MIN) return false;

			// 경과시간
			int sectiontime = m_expect_pos_timer.GetSectionTimeMilliseconds();
			// 전투 중에는 날짜만 읽히고 좌표가 읽히지 않는데 배는 그 자리에 있다. 계속 밀고 나가면 엉뚱한 곳에 그려진다(사용자 지적 2026-12-31)
			if (sectiontime > (IsPortNear ? NearMs : EXPECT_POS_MAX)) return false;

			// 표시용 속도를 구한다
			speed = transform_speed(speed, m_lib.loop_image);
			speed *= 1f / 60;				   // 1초동안의 거리를 변환
			speed *= 1f / 1000;				 // sectiontime에 합침(1sec=1000)
			speed *= sectiontime;			   // 경과시간분 거리를 진행
			// 나침반은 화면이 보는 방향이다. 나아가는 방향을 알면 그쪽으로 민다
			pos += ((Course >= 0) ? transform.ToVector2(gvo_capture.AngleToVector(Course)) : m_expect_vector) * speed;

			// 예상위치그리기
			draw_arrow(pos);
			return true;
		}
	}
}
