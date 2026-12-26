/*-------------------------------------------------------------------------

 스프라이트 그리기
 BeginDrawSprites() 로 텍스쳐를 정하고, AddDrawSprites() 로 모은 뒤, EndDrawSprites() 에서 한꺼번에 그린다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class d3d_sprite
	{
		private static readonly Vector2		NO_OFFSET	= new Vector2(0, 0);
		private static readonly Vector2		NO_SCALE	= new Vector2(1, 1);

		// 모아 둔 스프라이트 하나
		private struct sprite
		{
			public float					z;
			public SKRect					src;
			public SKRotationScaleMatrix	mat;
			public SKColor					color;
		}

		private d3d_device		m_device;
		private gv_texture		m_texture;
		private List<sprite>	m_list;
		private bool					m_is_minify;		// 크게 그려 둔 텍스쳐를 줄여 그리는 스프라이트가 있음

		// 화면 좌표 = floor((좌표 + m_map_offset) * m_map_scale)
		private Vector2			m_map_offset;
		private float			m_map_scale;
		private Vector2			m_global_scale;		// 스프라이트 크기에 곱하는 배율

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		internal d3d_sprite(d3d_device device)
		{
			m_device	= device;
			m_list		= new List<sprite>();
		}

		/*-------------------------------------------------------------------------
		 스프라이트 그리기 시작
		 같은 텍스쳐를 사용하는 스프라이트 그리기용
		---------------------------------------------------------------------------*/
		public void BeginDrawSprites(gv_texture tex)
		{
			BeginDrawSprites(tex, NO_OFFSET, 1, NO_SCALE);
		}
		public void BeginDrawSprites(gv_texture tex, Vector2 map_offset, float map_scale, Vector2 global_scale)
		{
			m_texture		= tex;
			m_map_offset	= map_offset;
			m_map_scale		= map_scale;
			m_global_scale	= global_scale;
			m_list.Clear();
		}

		/*-------------------------------------------------------------------------
		 스프라이트 그리기 추가
		 생략하면 등배, 흰색, 불투명, 회전 없음
		 각도는 라디안. offset2 는 배율의 영향을 받지 않는 화면 오프셋
		 화면 밖이면 추가하지 않고 false 를 반환한다
		---------------------------------------------------------------------------*/
		public bool AddDrawSprites(Vector3 pos, d3d_sprite_rects.rect _rect)
		{
			return AddDrawSpritesNC(pos, _rect, 0, NO_SCALE, -1, NO_OFFSET);
		}
		public bool AddDrawSprites(Vector3 pos, d3d_sprite_rects.rect _rect, int color)
		{
			return AddDrawSpritesNC(pos, _rect, 0, NO_SCALE, color, NO_OFFSET);
		}
		public bool AddDrawSprites(Vector3 pos, d3d_sprite_rects.rect _rect, int color, Vector2 offset2)
		{
			return AddDrawSpritesNC(pos, _rect, 0, NO_SCALE, color, offset2);
		}
		public bool AddDrawSprites(Vector3 pos, d3d_sprite_rects.rect _rect, Vector2 scale)
		{
			return AddDrawSpritesNC(pos, _rect, 0, scale, -1, NO_OFFSET);
		}
		public bool AddDrawSprites(Vector3 pos, d3d_sprite_rects.rect _rect, Vector2 scale, int color)
		{
			return AddDrawSpritesNC(pos, _rect, 0, scale, color, NO_OFFSET);
		}
		public bool AddDrawSprites(Vector3 pos, d3d_sprite_rects.rect _rect, Vector2 scale, int color, Vector2 offset2)
		{
			return AddDrawSpritesNC(pos, _rect, 0, scale, color, offset2);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect)
		{
			return AddDrawSpritesNC(pos, _rect, 0, NO_SCALE, -1, NO_OFFSET);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, int color)
		{
			return AddDrawSpritesNC(pos, _rect, 0, NO_SCALE, color, NO_OFFSET);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, int color, Vector2 offset2)
		{
			return AddDrawSpritesNC(pos, _rect, 0, NO_SCALE, color, offset2);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, Vector2 scale)
		{
			return AddDrawSpritesNC(pos, _rect, 0, scale, -1, NO_OFFSET);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, Vector2 scale, int color)
		{
			return AddDrawSpritesNC(pos, _rect, 0, scale, color, NO_OFFSET);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, Vector2 scale, int color, Vector2 offset2)
		{
			return AddDrawSpritesNC(pos, _rect, 0, scale, color, offset2);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, float angle_rad)
		{
			return AddDrawSpritesNC(pos, _rect, angle_rad, NO_SCALE, -1, NO_OFFSET);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, float angle_rad, Vector2 scale)
		{
			return AddDrawSpritesNC(pos, _rect, angle_rad, scale, -1, NO_OFFSET);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, float angle_rad, int color)
		{
			return AddDrawSpritesNC(pos, _rect, angle_rad, NO_SCALE, color, NO_OFFSET);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, float angle_rad, Vector2 scale, int color)
		{
			return AddDrawSpritesNC(pos, _rect, angle_rad, scale, color, NO_OFFSET);
		}
		public bool AddDrawSpritesNC(Vector3 pos, d3d_sprite_rects.rect _rect, float angle_rad, Vector2 scale, int color, Vector2 offset2)
		{
			// 가로와 세로의 배율이 다른 스프라이트는 그릴 수 없다
			if((scale.X != scale.Y) || (m_global_scale.X != m_global_scale.Y))	throw new ArgumentException("scale");

			float	s	= scale.X * m_global_scale.X;
			float	x	= (float)Math.Floor((pos.X + m_map_offset.X) * m_map_scale) + offset2.X;
			float	y	= (float)Math.Floor((pos.Y + m_map_offset.Y) * m_map_scale) + offset2.Y;

			// 회전해도 이 거리 안에 들어간다
			Vector2	client	= m_device.client_size;
			float	r		= s * (Math.Abs(_rect.lefttop.X) + Math.Abs(_rect.lefttop.Y) + _rect.size.X + _rect.size.Y);
			if((x + r < 0) || (y + r < 0))					return false;
			if((x - r > client.X) || (y - r > client.Y))	return false;

			float	cs	= s;
			float	sn	= 0;
			if(angle_rad != 0){
				cs	= s * (float)Math.Cos(angle_rad);
				sn	= s * (float)Math.Sin(angle_rad);
			}
			sprite	sp	= new sprite();
			sp.z		= pos.Z;
			// 크게 그려 둔 텍스쳐는 그 배율만큼 줄여 그린다
			float	ss	= _rect.source_scale / _rect.draw_scale;
			if(ss != 1)	m_is_minify	= true;
			float	sr	= _rect.source_scale;
			sp.src		= SKRect.Create(_rect.rectangle.X * sr, _rect.rectangle.Y * sr, _rect.rectangle.Width * sr, _rect.rectangle.Height * sr);
			sp.mat		= new SKRotationScaleMatrix(cs / ss, sn / ss,
									x + _rect.lefttop.X * cs - _rect.lefttop.Y * sn,
									y + _rect.lefttop.X * sn + _rect.lefttop.Y * cs);
			sp.color	= new SKColor((uint)color);
			m_list.Add(sp);
			return true;
		}

		/*-------------------------------------------------------------------------
		 스프라이트 그리기 종료
		 깊이가 같은 것끼리 묶어서 그린다
		---------------------------------------------------------------------------*/
		public void EndDrawSprites()
		{
			if((m_list.Count > 0) && (m_texture != null) && (m_texture.image != null)){
				foreach(IGrouping<float, sprite> g in m_list.GroupBy(i => i.z)){
					sprite[]	list		= g.ToArray();
					bool		is_white	= list.All(i => i.color == SKColors.White);
					m_device.draw_atlas(m_texture.image, g.Key,
										Array.ConvertAll(list, i => i.src),
										Array.ConvertAll(list, i => i.mat),
										is_white? null: Array.ConvertAll(list, i => i.color), m_is_minify);
				}
			}
			m_list.Clear();
			m_is_minify	= false;
		}

		/*-------------------------------------------------------------------------
		 만들어 둔 스프라이트 묶음을 그린다
		 map_offset, map_scale 은 지도의 위치와 배율, global_scale 은 스프라이트 크기의 배율
		 count 가 0 보다 작으면 전부 그린다
		---------------------------------------------------------------------------*/
		public void DrawBatch(gv_texture tex, gv_sprite_batch batch, Vector2 map_offset, float map_scale, Vector2 global_scale, int count = -1, int start = 0)
		{
			if((tex == null) || (batch == null))	return;
			if(count < 0)	count	= batch.count - start;
			if(count <= 0)	return;

			BeginDrawSprites(tex, map_offset, map_scale, global_scale);
			for(int i=start; i<start+count; i++){
				gv_sprite_batch.sprite	sp	= batch.sprites[i];
				if(sp.rect != null)	AddDrawSpritesNC(sp.pos, sp.rect, sp.angle, NO_SCALE, -1, sp.offset);
			}
			EndDrawSprites();
		}
	}
}
