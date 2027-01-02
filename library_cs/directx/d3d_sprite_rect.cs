/*-------------------------------------------------------------------------

 사각형 잘라내기형 스프라이트

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using Utility;
using System.Collections.Generic;
using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx {
	public class d3d_sprite_rects : IDisposable {
		/*-------------------------------------------------------------------------
		 사각형 하나
		---------------------------------------------------------------------------*/
		public class rect {
			// 
			// 0-1
			// | |
			// 2-3
			private Vector2[] m_offset;
			private Vector2[] m_uv;

			private Vector2 m_lefttop;      // 좌상단의 오프셋
			private Vector2 m_size;         // 사이즈

			private Rectangle m_rect;
			private float m_source_scale = 1;   // 텍스쳐가 사각형 좌표의 몇 배로 그려져 있는지
			private float m_draw_scale = 1;     // 사각형 크기의 몇 배로 그리는지. lefttop, size 에는 이미 곱해져 있다

			/*-------------------------------------------------------------------------

			---------------------------------------------------------------------------*/
			public Vector2[] offset { get { return m_offset; } }
			public Vector2[] uv { get { return m_uv; } }

			public Vector2 lefttop { get { return m_lefttop; } set { m_lefttop = value; } }
			public Vector2 size { get { return m_size; } set { m_size = value; } }

			public Rectangle rectangle { get { return m_rect; } set { m_rect = value; } }
			public float source_scale { get { return m_source_scale; } }
			public float draw_scale { get { return m_draw_scale; } }

			/*-------------------------------------------------------------------------

			---------------------------------------------------------------------------*/
			public rect(Vector2 tex_size, Vector2 offset, Rectangle _rect)
				: this(tex_size, offset, _rect, 1) {
			}
			// source_scale 배로 크게 그려 둔 텍스쳐에서 잘라낸다
			// tex_size, _rect 는 그리는 크기(배율을 나눈 값)로 넘긴다
			public rect(Vector2 tex_size, Vector2 offset, Rectangle _rect, float source_scale)
				: this(tex_size, offset, _rect, source_scale, 1) {
			}
			// draw_scale 배로 줄이거나 늘여 그린다. offset 은 배율을 곱하기 전의 값으로 넘긴다
			public rect(Vector2 tex_size, Vector2 offset, Rectangle _rect, float source_scale, float draw_scale) {
				m_source_scale = source_scale;
				m_draw_scale = draw_scale;
				offset = new Vector2(offset.X * draw_scale, offset.Y * draw_scale);
				m_lefttop = offset;
				m_size = new Vector2(_rect.Width * draw_scale, _rect.Height * draw_scale);
				m_rect = _rect;

				Vector2 uv0 = new Vector2((float)_rect.X / tex_size.X,
												(float)_rect.Y / tex_size.Y);
				Vector2 uv1 = new Vector2(((float)_rect.X + _rect.Width) / tex_size.X,
												((float)_rect.Y + _rect.Height) / tex_size.Y);

				// 정점 정보 설정용
				// offset
				m_offset = new Vector2[4];
				m_offset[0] = new Vector2(offset.X, offset.Y);
				m_offset[1] = new Vector2(offset.X + m_size.X, offset.Y);
				m_offset[2] = new Vector2(offset.X, offset.Y + m_size.Y);
				m_offset[3] = new Vector2(offset.X + m_size.X, offset.Y + m_size.Y);
				// uv
				m_uv = new Vector2[4];
				m_uv[0] = uv0;
				m_uv[1] = new Vector2(uv1.X, uv0.Y);
				m_uv[2] = new Vector2(uv0.X, uv1.Y);
				m_uv[3] = uv1;
			}

			internal void DumpRects(string bmp_file_name) {
				Debug.WriteLine("OBJDT\ticons_0[] = {");
				Debug.WriteLine("\t{\t\"" + bmp_file_name + "\",");
				Debug.WriteLine("\t\t\t0,\t\t// PaletteName");
				Debug.WriteLine(string.Format("\t\t{0}, {1}, {2}, {3},", (object)this.m_rect.Left, (object)this.m_rect.Top, (object)this.m_rect.Right, (object)this.m_rect.Bottom));
				Debug.WriteLine(string.Format("\t\t{0}, {1},", (object)((int)this.m_lefttop.X).ToString(), (object)((int)this.m_lefttop.Y).ToString()));
				Debug.WriteLine("\t\t   0,\t   0,\t\t// Invers V , Invers H ");
				Debug.WriteLine("\t\t   1,\t\t\t\t// Term");
				Debug.WriteLine("\t\t   0,\t\t\t\t// Depth_Index");
				Debug.WriteLine("\t\t   0,\t\t// name");
				Debug.WriteLine("\t\t0,\t\t// bank");
				Debug.WriteLine("\t\t   0,\t\t\t\t// optimize");
				Debug.WriteLine("\t\t   0,\t\t\t\t// drawmode");
				Debug.WriteLine("\t\t   0,\t\t\t\t// lock");
				Debug.WriteLine("\t\t   0,\t\t\t\t// mode");
				Debug.WriteLine("\t}");
				Debug.WriteLine("};");
			}
		}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		private gv_texture m_texture;              // 스프라이트용텍스쳐
		private Vector2 m_texture_size;         // 텍스쳐사이즈
		private List<rect> m_rects;             // 사각형 정보
		private float m_source_scale = 1;       // 텍스쳐가 사각형 좌표의 몇 배로 그려져 있는지

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public gv_texture texture { get { return m_texture; } }
		public Vector2 texture_size { get { return m_texture_size; } }
		public List<rect> rects { get { return m_rects; } }
		public int rect_count { get { return m_rects.Count; } }

		/*-------------------------------------------------------------------------
		 파일명으로부터 구축
		 png 파일을 사용할 것
		---------------------------------------------------------------------------*/
		public d3d_sprite_rects(d3d_device device, string fname) {
			try {
				using (FileStream stream = File.OpenRead(fname)) m_texture = gv_texture.Load(stream);
				m_texture_size = m_texture.size;
			} catch {
				m_texture = null;
				m_texture_size.X = 0;
				m_texture_size.Y = 0;
			}
			m_rects = new List<rect>();
		}

		/*-------------------------------------------------------------------------
		 Stream을 사용
		 내장 리소스로부터 만들때
		 png 파일을 사용할 것
		---------------------------------------------------------------------------*/
		public d3d_sprite_rects(d3d_device device, Stream stream) {
			try {
				m_texture = gv_texture.Load(stream);
				m_texture_size = m_texture.size;
			} catch {
				m_texture = null;
				m_texture_size.X = 0;
				m_texture_size.Y = 0;
			}
			m_rects = new List<rect>();
		}

		/*-------------------------------------------------------------------------
		 사각형을 추가
		 사각형 번호를 반환
		---------------------------------------------------------------------------*/
		public int AddRect(Vector2 offset, Rectangle _rect) {
			m_rects.Add(CreateRect(offset, _rect));
			return m_rects.Count - 1;
		}

		/*-------------------------------------------------------------------------
		 목록에 넣지 않고 사각형만 만든다
		---------------------------------------------------------------------------*/
		public rect CreateRect(Vector2 offset, Rectangle _rect) {
			return new rect(m_texture_size, offset, _rect, m_source_scale);
		}
		public rect CreateRect(Vector2 offset, Rectangle _rect, float draw_scale) {
			return new rect(m_texture_size, offset, _rect, m_source_scale, draw_scale);
		}

		/*-------------------------------------------------------------------------
		 사각형 좌표가 기준으로 삼는 그림의 너비를 정한다
		 텍스쳐가 그보다 크면(또렷하게 보이도록 크게 그려 둔 그림) 그 비율만큼 줄여 그린다
		 사각형을 추가하기 전에 부를 것
		---------------------------------------------------------------------------*/
		protected void SetLogicalWidth(float width) {
			if ((m_texture == null) || (m_texture_size.X <= 0) || (width <= 0)) return;
			m_source_scale = m_texture_size.X / width;
			m_texture_size = new Vector2(width, m_texture_size.Y / m_source_scale);
		}

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public void Dispose() {
			if (m_texture != null) {
				m_texture.Dispose();
				m_texture = null;
			}
			m_texture_size = new Vector2(0, 0);
		}

		/*-------------------------------------------------------------------------
		 사각형을 얻는다
		---------------------------------------------------------------------------*/
		public virtual d3d_sprite_rects.rect GetRect(int index) {
			return m_rects[index];
		}

		protected void DumpRects(string bmp_file_name) {
			foreach (d3d_sprite_rects.rect rect in this.m_rects)
				rect.DumpRects(bmp_file_name);
		}
	}
}
