/*-------------------------------------------------------------------------

 2D, 3D 벡터와 행렬
 Managed DirectX 의 Microsoft.DirectX.Vector2, Vector3, Matrix 와 계산 규칙이 같다
 (행 벡터 기준. p * A * B 는 A 를 먼저 적용한다)

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Runtime.InteropServices;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace Utility
{
	/*-------------------------------------------------------------------------
	 2D 벡터
	 정점 버퍼에 그대로 들어가므로 필드 순서를 바꾸지 말 것
	---------------------------------------------------------------------------*/
	[StructLayout(LayoutKind.Sequential)]
	public struct Vector2
	{
		public float	X;
		public float	Y;

		public Vector2(float x, float y)
		{
			X	= x;
			Y	= y;
		}

		static public Vector2 Empty{	get{	return new Vector2(0, 0);	}}

		public float LengthSq()
		{
			return (float)(X * X + Y * Y);
		}
		public float Length()
		{
			return (float)Math.Sqrt(X * X + Y * Y);
		}

		/*-------------------------------------------------------------------------
		 정규화
		 길이가 0 이면 0 벡터가 된다
		---------------------------------------------------------------------------*/
		public void Normalize()
		{
			float	length	= Length();
			if(length <= 0){
				X	= 0;
				Y	= 0;
			}else{
				X	= (float)(X / length);
				Y	= (float)(Y / length);
			}
		}

		static public float Dot(Vector2 a, Vector2 b)
		{
			return (float)(a.X * b.X + a.Y * b.Y);
		}

		static public Vector2 operator +(Vector2 a, Vector2 b)	{	return new Vector2((float)(a.X + b.X), (float)(a.Y + b.Y));	}
		static public Vector2 operator -(Vector2 a, Vector2 b)	{	return new Vector2((float)(a.X - b.X), (float)(a.Y - b.Y));	}
		static public Vector2 operator -(Vector2 a)				{	return new Vector2(-a.X, -a.Y);	}
		static public Vector2 operator *(Vector2 a, float s)	{	return new Vector2((float)(a.X * s), (float)(a.Y * s));	}
		static public Vector2 operator *(float s, Vector2 a)	{	return a * s;	}
		static public bool operator ==(Vector2 a, Vector2 b)	{	return (a.X == b.X) && (a.Y == b.Y);	}
		static public bool operator !=(Vector2 a, Vector2 b)	{	return !(a == b);	}

		public override bool Equals(object obj)
		{
			return (obj is Vector2) && (this == (Vector2)obj);
		}
		public override int GetHashCode()
		{
			return X.GetHashCode() ^ (Y.GetHashCode() * 397);
		}
		public override string ToString()
		{
			return String.Format("X: {0}, Y: {1}", X, Y);
		}
	}

	/*-------------------------------------------------------------------------
	 3D 벡터
	 정점 버퍼에 그대로 들어가므로 필드 순서를 바꾸지 말 것
	---------------------------------------------------------------------------*/
	[StructLayout(LayoutKind.Sequential)]
	public struct Vector3
	{
		public float	X;
		public float	Y;
		public float	Z;

		public Vector3(float x, float y, float z)
		{
			X	= x;
			Y	= y;
			Z	= z;
		}

		/*-------------------------------------------------------------------------
		 좌표 변환
		 (X, Y, Z, 1) 에 행렬을 곱하고 w 로 나눈다
		---------------------------------------------------------------------------*/
		public void TransformCoordinate(Matrix m)
		{
			this	= TransformCoordinate(this, m);
		}
		static public Vector3 TransformCoordinate(Vector3 v, Matrix m)
		{
			float	x	= (float)(v.X * m.M11 + v.Y * m.M21 + v.Z * m.M31 + m.M41);
			float	y	= (float)(v.X * m.M12 + v.Y * m.M22 + v.Z * m.M32 + m.M42);
			float	z	= (float)(v.X * m.M13 + v.Y * m.M23 + v.Z * m.M33 + m.M43);
			float	w	= (float)(v.X * m.M14 + v.Y * m.M24 + v.Z * m.M34 + m.M44);
			return new Vector3((float)(x / w), (float)(y / w), (float)(z / w));
		}
	}

	/*-------------------------------------------------------------------------
	 4x4 행렬
	---------------------------------------------------------------------------*/
	public struct Matrix
	{
		public float	M11, M12, M13, M14;
		public float	M21, M22, M23, M24;
		public float	M31, M32, M33, M34;
		public float	M41, M42, M43, M44;

		static public Matrix Scaling(float x, float y, float z)
		{
			Matrix	m	= new Matrix();
			m.M11		= x;
			m.M22		= y;
			m.M33		= z;
			m.M44		= 1;
			return m;
		}
		static public Matrix Translation(float x, float y, float z)
		{
			Matrix	m	= Scaling(1, 1, 1);
			m.M41		= x;
			m.M42		= y;
			m.M43		= z;
			return m;
		}
		static public Matrix RotationX(float angle)
		{
			float	cs	= (float)Math.Cos(angle);
			float	sn	= (float)Math.Sin(angle);
			Matrix	m	= Scaling(1, cs, cs);
			m.M23		= sn;
			m.M32		= -sn;
			return m;
		}
		static public Matrix RotationZ(float angle)
		{
			float	cs	= (float)Math.Cos(angle);
			float	sn	= (float)Math.Sin(angle);
			Matrix	m	= Scaling(cs, cs, 1);
			m.M12		= sn;
			m.M21		= -sn;
			return m;
		}

		/*-------------------------------------------------------------------------
		 오른손 좌표계의 원근 투영
		---------------------------------------------------------------------------*/
		static public Matrix PerspectiveFovRH(float fov_y, float aspect, float z_near, float z_far)
		{
			float	h	= (float)(1 / Math.Tan(fov_y / 2));
			Matrix	m	= new Matrix();
			m.M11		= h / aspect;
			m.M22		= h;
			m.M33		= z_far / (z_near - z_far);
			m.M34		= -1;
			m.M43		= z_near * z_far / (z_near - z_far);
			return m;
		}

		static public Matrix operator *(Matrix a, Matrix b)
		{
			Matrix	m	= new Matrix();
			m.M11	= a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31 + a.M14 * b.M41;
			m.M12	= a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32 + a.M14 * b.M42;
			m.M13	= a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33 + a.M14 * b.M43;
			m.M14	= a.M11 * b.M14 + a.M12 * b.M24 + a.M13 * b.M34 + a.M14 * b.M44;
			m.M21	= a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31 + a.M24 * b.M41;
			m.M22	= a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32 + a.M24 * b.M42;
			m.M23	= a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33 + a.M24 * b.M43;
			m.M24	= a.M21 * b.M14 + a.M22 * b.M24 + a.M23 * b.M34 + a.M24 * b.M44;
			m.M31	= a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31 + a.M34 * b.M41;
			m.M32	= a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32 + a.M34 * b.M42;
			m.M33	= a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33 + a.M34 * b.M43;
			m.M34	= a.M31 * b.M14 + a.M32 * b.M24 + a.M33 * b.M34 + a.M34 * b.M44;
			m.M41	= a.M41 * b.M11 + a.M42 * b.M21 + a.M43 * b.M31 + a.M44 * b.M41;
			m.M42	= a.M41 * b.M12 + a.M42 * b.M22 + a.M43 * b.M32 + a.M44 * b.M42;
			m.M43	= a.M41 * b.M13 + a.M42 * b.M23 + a.M43 * b.M33 + a.M44 * b.M43;
			m.M44	= a.M41 * b.M14 + a.M42 * b.M24 + a.M43 * b.M34 + a.M44 * b.M44;
			return m;
		}
	}
}
