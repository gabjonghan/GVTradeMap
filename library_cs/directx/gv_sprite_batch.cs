/*-------------------------------------------------------------------------

 변하지 않는 스프라이트 묶음
 도시 아이콘과 이름처럼 한 번 만들어 두고, 지도의 오프셋과 스케일만 바꿔 반복해서 그린다
 d3d_device.CreateSpriteBatch() 로 만들고 sprites.DrawBatch() 로 그린다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using Microsoft.DirectX.Direct3D;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class gv_sprite_batch : IDisposable
	{
		/*-------------------------------------------------------------------------
		 스프라이트 하나
		---------------------------------------------------------------------------*/
		internal struct sprite
		{
			public Vector3					pos;		// 지도 이미지 좌표
			public Vector2					offset;		// 화면에서의 추가 오프셋
			public d3d_sprite_rects.rect	rect;		// null 이면 그리지 않는다
			public float					angle;
		}

		private sprite[]						m_sprites;
		private d3d_writable_vb_with_index		m_vb;			// 쉐이더를 쓸 때만 있다
		private bool							m_is_dirty;

		public int count{							get{	return m_sprites.Length;	}}
		internal sprite[] sprites{					get{	return m_sprites;			}}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		internal gv_sprite_batch(int count)
		{
			m_sprites	= new sprite[count];
			m_vb		= null;
			m_is_dirty	= true;
		}

		/*-------------------------------------------------------------------------
		 index 번째 스프라이트를 정한다
		---------------------------------------------------------------------------*/
		public void Set(int index, Vector2 pos, Vector2 offset, d3d_sprite_rects.rect rect, float angle)
		{
			m_sprites[index].pos	= new Vector3(pos.X, pos.Y, 0.3f);
			m_sprites[index].offset	= offset;
			m_sprites[index].rect	= rect;
			m_sprites[index].angle	= angle;
			m_is_dirty				= true;
		}

		/*-------------------------------------------------------------------------
		 정점 버퍼를 얻는다. 내용이 바뀌었으면 다시 만든다
		---------------------------------------------------------------------------*/
		internal d3d_writable_vb_with_index get_vertex_buffer(Device device)
		{
			if(!m_is_dirty)		return m_vb;

			d3d_sprite.sprite_vertex[]	tbl	= new d3d_sprite.sprite_vertex[m_sprites.Length * 4];
			for(int i=0; i<m_sprites.Length; i++){
				sprite	s	= m_sprites[i];
				if(s.rect == null)	continue;		// 크기 0 인 사각형이 되어 그려지지 않는다
				d3d_sprite.set_vertices(tbl, i * 4, s.pos, s.rect, s.angle, new Vector2(1, 1), -1, s.offset);
			}
			if(m_vb == null)	m_vb	= new d3d_writable_vb_with_index(device, typeof(d3d_sprite.sprite_vertex), tbl.Length, 1);
			m_vb.SetData<d3d_sprite.sprite_vertex>(tbl);
			m_is_dirty	= false;
			return m_vb;
		}

		public void Dispose()
		{
			if(m_vb != null)	m_vb.Dispose();
			m_vb		= null;
			m_is_dirty	= true;
		}
	}
}
