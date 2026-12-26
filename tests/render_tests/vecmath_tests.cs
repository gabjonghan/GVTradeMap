/*-------------------------------------------------------------------------

 Vector2, Vector3, Matrix

---------------------------------------------------------------------------*/
using System;
using Utility;

namespace render_tests
{
	static class vecmath_tests
	{
		static public void run()
		{
			// Vector2
			test.check(new Vector2(3, 4).Length() == 5f, "v2_length");
			test.check(new Vector2(3, 4).LengthSq() == 25f, "v2_length_sq");
			test.check(new Vector2(1, 2) + new Vector2(3, 5) == new Vector2(4, 7), "v2_add");
			test.check(new Vector2(1, 2) - new Vector2(3, 5) == new Vector2(-2, -3), "v2_sub");
			test.check(new Vector2(1, 2) * 3f == new Vector2(3, 6), "v2_mul");
			test.check(3f * new Vector2(1, 2) == new Vector2(3, 6), "v2_mul_left");
			test.check(-new Vector2(1, -2) == new Vector2(-1, 2), "v2_neg");
			test.check(new Vector2(1, 2) != new Vector2(1, 3), "v2_not_equal");
			test.check(Vector2.Empty == new Vector2(0, 0), "v2_empty");
			test.check(Vector2.Dot(new Vector2(1, 0), new Vector2(0, 1)) == 0, "v2_dot_right_angle");
			test.check(Vector2.Dot(new Vector2(2, 3), new Vector2(4, 5)) == 23, "v2_dot");
			Vector2	v	= new Vector2(0, 2);
			v.Normalize();
			test.check(v == new Vector2(0, 1), "v2_normalize");
			// 길이가 0 이어도 NaN 이 되지 않는다. 호출하는 쪽이 LengthSq() 로 걸러 낸다
			v			= new Vector2(0, 0);
			v.Normalize();
			test.check(v == new Vector2(0, 0), "v2_normalize_zero");
			test.check(new Vector2(1, 2).Equals(new Vector2(1, 2)) && new Vector2(1, 2).GetHashCode() == new Vector2(1, 2).GetHashCode(), "v2_equals");

			// Vector3 과 Matrix. 행 벡터 기준(v * M)
			Vector3	p	= Vector3.TransformCoordinate(new Vector3(1, 0, 0), Matrix.RotationZ((float)(Math.PI / 2)));
			test.check(test.near(p.X, 0) && test.near(p.Y, 1) && p.Z == 0, "m_rotation_z");
			p			= Vector3.TransformCoordinate(new Vector3(0, 1, 0), Matrix.RotationX((float)(Math.PI / 2)));
			test.check(test.near(p.Y, 0) && test.near(p.Z, 1), "m_rotation_x");
			p			= new Vector3(1, 2, 3);
			p.TransformCoordinate(Matrix.Translation(10, 20, 30));
			test.check(p.X == 11 && p.Y == 22 && p.Z == 33, "m_translation_in_place");
			// 왼쪽 행렬이 먼저 적용된다: 2배로 늘린 뒤 이동
			p			= Vector3.TransformCoordinate(new Vector3(1, 1, 1), Matrix.Scaling(2, 3, 4) * Matrix.Translation(1, 1, 1));
			test.check(p.X == 3 && p.Y == 4 && p.Z == 5, "m_multiply_order");
			// 원근 투영은 w 로 나눈다: 시야각 90도, 거리 2 이면 x 는 절반
			p			= Vector3.TransformCoordinate(new Vector3(1, 0, -2), Matrix.PerspectiveFovRH((float)(Math.PI / 2), 1, 0.1f, 1000));
			test.check(test.near(p.X, 0.5f), "m_perspective_divides_by_w");
		}
	}
}
