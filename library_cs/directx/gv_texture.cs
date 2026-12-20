/*-------------------------------------------------------------------------

 텍스쳐
 d3d_device 의 CreateTexture() 계열로 만든다. 앱은 안의 Direct3D 텍스쳐를 직접 만지지 않는다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Drawing;
using Microsoft.DirectX.Direct3D;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	/*-------------------------------------------------------------------------
	 픽셀 포맷
	---------------------------------------------------------------------------*/
	public enum gv_pixel_format
	{
		r5g6b5,			// 16비트, 불투명
		a1r5g5b5,		// 16비트, 최상위 비트가 0 이면 투명
	}

	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class gv_texture : IDisposable
	{
		private Texture		m_texture;
		private Texture		m_source;		// 그린 내용을 지우고 되돌릴 원본. 없으면 null
		private Device		m_device;
		private Vector2		m_size;

		public Vector2 size{			get{	return m_size;		}}
		internal Texture texture{		get{	return m_texture;	}}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		internal gv_texture(Texture texture)
		{
			m_texture	= texture;
			m_size		= d3d_utility.GetTextureSize(texture);
		}

		/*-------------------------------------------------------------------------
		 원본을 가진 렌더링 타겟
		 source 는 이 객체가 해제한다
		---------------------------------------------------------------------------*/
		internal gv_texture(Device device, Texture source)
		{
			m_device	= device;
			m_source	= source;
			m_size		= d3d_utility.GetTextureSize(source);
			Restore();
		}

		/*-------------------------------------------------------------------------
		 덧그린 내용을 지우고 만들 때의 그림으로 되돌린다
		 디바이스 로스트 뒤에도 호출해야 한다. 원본이 없으면 아무것도 하지 않는다
		---------------------------------------------------------------------------*/
		public void Restore()
		{
			if(m_source == null)	return;

			if(m_texture != null)	m_texture.Dispose();
			m_texture	= d3d_utility.CreateRenderTargetTextureSameSize(m_device, m_source);
			d3d_utility.CopyTexture(m_device, m_texture, m_source);
		}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public void Dispose()
		{
			if(m_texture != null)	m_texture.Dispose();
			if(m_source != null)	m_source.Dispose();
			m_texture	= null;
			m_source	= null;
		}

		/*-------------------------------------------------------------------------
		 크기를 2 의 거듭제곱으로 올린다
		---------------------------------------------------------------------------*/
		static public Size SizePow2(Size size)
		{
			return d3d_utility.TextureSizePow2(size);
		}
	}
}
