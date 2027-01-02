/*-------------------------------------------------------------------------

 변하지 않는 스프라이트 묶음
 도시 아이콘과 이름처럼 한 번 만들어 두고, 지도의 오프셋과 스케일만 바꿔 반복해서 그린다
 d3d_device.CreateSpriteBatch() 로 만들고 sprites.DrawBatch() 로 그린다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class gv_sprite_batch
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

		private sprite[]			m_sprites;

		public int count{			get{	return m_sprites.Length;	}}
		internal sprite[] sprites{	get{	return m_sprites;			}}

		internal gv_sprite_batch(int count)
		{
			m_sprites	= new sprite[count];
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
		}
	}
}
