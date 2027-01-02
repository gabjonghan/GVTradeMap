/*-------------------------------------------------------------------------

 그리기 계층 테스트
 python tools/build_run.py <출력 폴더> --tests 로 빌드하고 실행한다
 실패한 수를 종료 코드로 반환한다

---------------------------------------------------------------------------*/
using System;
using System.Text;

namespace render_tests
{
	static class test
	{
		static int	m_passed	= 0;
		static int	m_failed	= 0;

		/*-------------------------------------------------------------------------
		 조건 확인
		---------------------------------------------------------------------------*/
		static public void check(bool cond, string name)
		{
			if(cond){
				m_passed++;
			}else{
				m_failed++;
				Console.WriteLine("실패 " + name);
			}
		}

		static public bool near(float a, float b)
		{
			return Math.Abs(a - b) <= 1e-5f;
		}

		[STAThread]
		static int Main()
		{
			Console.OutputEncoding	= Encoding.UTF8;
			vecmath_tests.run();
			skia_device_tests.run();
			Console.WriteLine("통과 {0}, 실패 {1}", m_passed, m_failed);
			return m_failed;
		}
	}
}
