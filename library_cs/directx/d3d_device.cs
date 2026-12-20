/*-------------------------------------------------------------------------

 Direct3D

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 define
---------------------------------------------------------------------------*/
// 쉐이더를 강제로 사용하지 않음
//#define	NOUSE_SHADER

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System.Drawing;
using Utility;
using Microsoft.DirectX.Direct3D;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	public enum font_type{
		normal,
		small,
	};

	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class d3d_device : d3d_base_device
	{
		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		private Microsoft.DirectX.Direct3D.Font		m_font;
		private Microsoft.DirectX.Direct3D.Font		m_font_small;
		// 그리는 곳을 바꾸기 전의 상태
		private struct render_target
		{
			public Surface		color;
			public Surface		depth;
			public bool			next_has_depth;		// 바꾼 뒤의 대상에 깊이 버퍼가 있는지
		}
		private Stack<render_target>				m_render_targets;
		private Format								m_alpha_target_format;

		// 디바이스 로스트에서 돌아왔을 때. 렌더링 타겟의 내용을 다시 그려야 한다
		public event EventHandler DeviceReset
		{
			add{	if(base.device != null)	base.device.DeviceReset	+= new System.EventHandler(value);	}
			remove{	if(base.device != null)	base.device.DeviceReset	-= new System.EventHandler(value);	}
		}

		private d3d_line							m_line;
		private Sprite								m_font_sprite;
		private bool								m_is_use_font_sprite;
	
		// 쉐이더버전
		// VS1.1 PS1.1 을 쓸 수 있는지 여부
		private bool								m_is_use_ve1_1_ps1_1;
		private string								m_device_info_string;
		private string								m_device_info_string_short;

		// 그리기 지원
		private	d3d_point							m_points;
		private d3d_sprite							m_sprite;

		private d3d_systemfont						m_systemfont;
		private d3d_textured_font					m_textured_font;

		private Vector2								m_client_size;

		// 그리기스킵
		// Present() 가 호출되면 초기화된다
		private int									m_skip_count;		// 스킵 프레임 수
		private int									m_skip_max;			// 스킵할 최대 프레임 수
		private bool								m_is_must_draw;		// 무조건 그릴 경우 true
		
		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public bool is_created						{	get{	return base.device != null;	}}
		public d3d_line line						{	get{	return m_line;				}}
		public d3d_systemfont systemfont			{	get{	return m_systemfont;		}}
		public d3d_textured_font textured_font		{	get{	return m_textured_font;		}}

		public Vector2 client_size					{	get{	return m_client_size;		}}

		public d3d_point points						{	get{	return m_points;		}}
		public d3d_sprite sprites					{	get{	return m_sprite;		}}
#if NOUSE_SHADER
		public bool is_use_ve1_1_ps1_1				{	get{	return false;					}}
#else
		public bool is_use_ve1_1_ps1_1				{	get{	return m_is_use_ve1_1_ps1_1;	}}
#endif
		public string deviec_info_string			{	get{	return m_device_info_string;		}}
		public string deviec_info_string_short		{	get{	return m_device_info_string_short;	}}
		public bool now_use_shader					{	get{
																if(!is_use_ve1_1_ps1_1)		return false;
																if(!m_sprite.is_use_effect)	return false;
																return true;
														}
													}

		public int skip_count						{	get{	return m_skip_count;	}}
		public int skip_max							{	get{	return m_skip_max;		}
														set{	m_skip_max	= value;	}}

		/*-------------------------------------------------------------------------
		 초기화
		---------------------------------------------------------------------------*/
		public d3d_device(System.Windows.Forms.Form form)
			: base()
		{
			// 작성 파라미터
			PresentParameters	param		= new PresentParameters();
			param.Windowed					= true;
			param.SwapEffect				= SwapEffect.Discard;
			param.PresentationInterval		= PresentInterval.Immediate;
			param.EnableAutoDepthStencil	= true;
			param.AutoDepthStencilFormat	= DepthFormat.D16;
			param.BackBufferCount			= 1;
			param.BackBufferFormat			= Format.Unknown;

			// 디바이스를 작성
			try{
				base.Create(form, param);
			}catch{
				MessageBox.Show("DirectX 초기화에 실패하였습니다. ", "초기화오류");
				return;
			}
	
			try{
				// 리셋 시의 델리게이트 추가
				base.device.DeviceReset	+= new System.EventHandler(device_reset);
				// 쉐이더 버전을 조사한다
				check_shader_support();

				// 폰트를 작성
				m_font			= new Microsoft.DirectX.Direct3D.Font(base.device, new System.Drawing.Font("MS UI Gothic", 9));
				m_font_small	= new Microsoft.DirectX.Direct3D.Font(base.device, new System.Drawing.Font("MS UI Gothic", 8));
// CreaType 으로 그릴 수 없으므로 메이리오는 사용하지 않음
//				m_font			= new Microsoft.DirectX.Direct3D.Font(base.device, new System.Drawing.Font("メイリオ", 9));
//				m_font_small	= new Microsoft.DirectX.Direct3D.Font(base.device, new System.Drawing.Font("メイリオ", 7));

				m_font_sprite			= new Sprite(base.device);
				m_is_use_font_sprite	= false;

				// 라인그리기
				m_line	= new d3d_line(base.device);

				// 스테이트 초기화
				device_reset(this, null);

				// 그리기 지원
				m_points			= new d3d_point(device);
				m_render_targets	= new Stack<render_target>();
				// 투명도가 있는 렌더링 타겟의 포맷. A1R5G5B5 는 드라이버에 따라 쓸 수 없다
				m_alpha_target_format	= base.CheckDeviceFormat(Usage.RenderTarget, ResourceType.Textures, Format.A1R5G5B5)? Format.A1R5G5B5: Format.A8R8G8B8;
				m_sprite			= new d3d_sprite(device, is_use_ve1_1_ps1_1);
	
				// 시스템 폰트
				m_systemfont		= new d3d_systemfont(this);
				// 텍스쳐화된 폰트
				// 그다지 변동하지 않는 문자열 그리기용
				m_textured_font		= new d3d_textured_font(this, m_font);

				// 디바이스 정보를 얻는다
				get_device_information();
				// 클라이언트 크기 갱신
				UpdateClientSize();
			}catch{
				MessageBox.Show("DirectX 초기화후 설정에 실패하였습니다. ", "초기화오류");
				base.Dispose();
			}

			m_skip_count	= 0;
			m_skip_max		= 0;
			m_is_must_draw	= false;
		}

		/*-------------------------------------------------------------------------
		 
		---------------------------------------------------------------------------*/
		public override void Dispose()
		{
			if(m_textured_font != null)		m_textured_font.Dispose();
			if(m_systemfont != null)		m_systemfont.Dispose();
			if(m_sprite != null)			m_sprite.Dispose();
			if(m_font_sprite != null)		m_font_sprite.Dispose();
			if(m_line != null)				m_line.Dispose();
			if(m_font_small != null)		m_font_small.Dispose();
			if(m_font != null)				m_font.Dispose();

			m_textured_font		= null;
			m_systemfont		= null;
			m_sprite			= null;
			m_font_sprite		= null;
			m_line				= null;
			m_font_small		= null;
			m_font				= null;

			// device
			base.Dispose();
		}

		/*-------------------------------------------------------------------------
		 쉐이더를 사용할 수 있는지 조사한다
		---------------------------------------------------------------------------*/
		private void check_shader_support()
		{
			// 버전이 쉐이더 1.1 이상인지 확인한다
			Version	v1_1	= new Version(1,1);

			// 디바이스 성능
			Caps	caps	= base.caps;

			// 지원되는 쉐이더 버전을 확인한다.
			if((caps.VertexShaderVersion >= v1_1) && (caps.PixelShaderVersion >= v1_1)){
				m_is_use_ve1_1_ps1_1	= true;
			}else{
				m_is_use_ve1_1_ps1_1	= false;
			}
		}
	
		/*-------------------------------------------------------------------------
		 디바이스 정보를 얻는다
		 단순히 문자열로 만든다
		---------------------------------------------------------------------------*/
		private void get_device_information()
		{
			Caps			caps		= base.caps;
			AdapterDetails	details		= Manager.Adapters[base.adpter_index].Information;
			
			// 짧은 버전
			m_device_info_string_short	= details.Description;

			// 통상
			m_device_info_string	= details.Description + "\n";
			m_device_info_string	+= "VertexShader: " + caps.VertexShaderVersion.ToString() + "  ";
			m_device_info_string	+= "PixelShader: " + caps.PixelShaderVersion.ToString() + "\n";

			m_device_info_string	+= "정점처리:";
			if((base.create_flags & CreateFlags.HardwareVertexProcessing) != 0){
				// 하드웨어가 정점 변환을 지원한다
				m_device_info_string	+= "HardwareVertexProcessing";
				if((base.create_flags & CreateFlags.PureDevice) != 0){
					// 퓨어 디바이스
					m_device_info_string	+= "(PureDevice)\n";
				}else{
					m_device_info_string	+= "\n";
				}
			}else{
				// 하드웨어가 정점 변환을 지원하지 않는다
				if((base.create_flags & CreateFlags.SoftwareVertexProcessing) != 0){
					m_device_info_string	+= "SoftwareVertexProcessing\n";
				}
			}
			m_device_info_string	+= "Vertex/Pixel Shader:";
			m_device_info_string	+= (now_use_shader)? "유효": "무효";
		}
	
		/*-------------------------------------------------------------------------
		 디바이스 리셋 시의 초기화
		---------------------------------------------------------------------------*/
		private void device_reset(object sender, System.EventArgs e)
		{
			// 적당히 스테이트 설정
			// 통상 반투명 설정
			//	정점 컬러에서의 반투명 유효
			//	텍스쳐에 포함된 반투명 유효
			// 뒷면 폴리곤 컬링 없음
			// Z 버퍼 유효
			// 라이팅 무효
			// 바이리니어 필터
			// UV 클램프
			base.device.RenderState.CullMode				= Cull.None;
			base.device.RenderState.Lighting				= false;
//			base.device.RenderState.ZBufferEnable			= false;
			base.device.RenderState.ZBufferEnable			= true;
			base.device.RenderState.ZBufferFunction			= Compare.LessEqual;
			base.device.RenderState.AlphaBlendEnable		= true;
			base.device.RenderState.AlphaTestEnable			= true;
			base.device.RenderState.AlphaFunction			= Compare.Greater;
			base.device.RenderState.ReferenceAlpha			= 0;
			base.device.RenderState.SourceBlend				= Blend.SourceAlpha;
			base.device.RenderState.DestinationBlend		= Blend.InvSourceAlpha;
			base.device.SamplerState[0].MagFilter			= TextureFilter.Linear;
			base.device.SamplerState[0].MinFilter			= TextureFilter.Linear;
			base.device.SamplerState[0].AddressU			= TextureAddress.Clamp;
			base.device.SamplerState[0].AddressV			= TextureAddress.Clamp;
			base.device.TextureState[0].AlphaOperation		= TextureOperation.Modulate;
			base.device.TextureState[0].AlphaArgument1		= TextureArgument.TextureColor;
			base.device.TextureState[0].AlphaArgument2		= TextureArgument.Current;

//			UpdateFontPreLoadCharactor();
		}

		/*-------------------------------------------------------------------------
		 무조건 그리는 플래그를 설정한다
		---------------------------------------------------------------------------*/
		public void SetMustDrawFlag()
		{
			m_is_must_draw	= true;
		}

		/*-------------------------------------------------------------------------
		 그릴 필요가 있는지 여부를 얻는다
		   무조건 그리는 플래그가 설정되어 있다
		   스킵 수가 skip_max 이상
		 일 때 true 를 반환한다
		---------------------------------------------------------------------------*/
		public bool IsNeedDraw()
		{
			if(m_is_must_draw)				return true;
			if(m_skip_count >= m_skip_max)	return true;
			m_skip_count++;	// 스킵 수를 늘린다
			return false;	// 그릴 필요가 없다
		}

		/*-------------------------------------------------------------------------
		 그리기 시작
		---------------------------------------------------------------------------*/
		public override bool Begin()
		{
			if(!base.Begin())	return false;

			UpdateClientSize();
			m_sprite.BeginFrame();
			m_systemfont.BeginFrame();
			return true;
		}

		/*-------------------------------------------------------------------------
		 present
		---------------------------------------------------------------------------*/
		public override bool Present()
		{
			m_skip_count	= 0;
			m_is_must_draw	= false;

			return base.Present();
		}

		/*-------------------------------------------------------------------------
		 클라이언트 크기 갱신
		---------------------------------------------------------------------------*/
		public void UpdateClientSize()
		{
			if(base.device != null){
				m_client_size	= new Vector2(	base.device.Viewport.Width,
												base.device.Viewport.Height);
			}else{
				m_client_size	= new Vector2(100, 100);
			}
		}

		/*-------------------------------------------------------------------------
		 깊이 판정을 켜고 끈다
		 끄면 호출한 순서대로 겹쳐 그려진다. 평소에는 켜져 있다
		---------------------------------------------------------------------------*/
		public void SetDepthTest(bool enable)
		{
			base.device.RenderState.ZBufferEnable	= enable;
		}

		/*-------------------------------------------------------------------------
		 더하기 합성을 켜고 끈다
		 켜면 배경을 밝게 하고, 같은 깊이에는 한 번만 그려진다
		---------------------------------------------------------------------------*/
		public void SetAdditiveBlend(bool enable)
		{
			base.device.RenderState.ZBufferFunction		= enable? Compare.Less: Compare.LessEqual;
			base.device.RenderState.SourceBlend			= Blend.SourceAlpha;
			base.device.RenderState.DestinationBlend	= enable? Blend.One: Blend.InvSourceAlpha;
		}

		/*-------------------------------------------------------------------------
		 16비트 픽셀로 텍스쳐를 만든다
		 pixels 는 width * height 개
		 is_render_target 이면 BeginRenderTo() 로 덧그리고 Restore() 로 되돌릴 수 있다
		---------------------------------------------------------------------------*/
		public gv_texture CreateTexture(UInt16[] pixels, int width, int height, gv_pixel_format format, bool is_render_target)
		{
			Texture		tex	= new Texture(base.device, width, height, 1, Usage.Dynamic,
										(format == gv_pixel_format.r5g6b5)? Format.R5G6B5: Format.A1R5G5B5, Pool.SystemMemory);
			UInt16[,]	buf	= (UInt16[,])tex.LockRectangle(typeof(UInt16), 0, LockFlags.Discard, height, width);
			Buffer.BlockCopy(pixels, 0, buf, 0, width * height * sizeof(UInt16));
			tex.UnlockRectangle(0);
			return to_texture(tex, is_render_target);
		}

		/*-------------------------------------------------------------------------
		 32비트 픽셀(0xAARRGGBB. 투명도는 무시한다)로 텍스쳐를 만든다
		---------------------------------------------------------------------------*/
		public gv_texture CreateTexture(UInt32[] pixels, int width, int height)
		{
			Texture		tex	= new Texture(base.device, width, height, 1, Usage.Dynamic, Format.X8R8G8B8, Pool.SystemMemory);
			UInt32[,]	buf	= (UInt32[,])tex.LockRectangle(typeof(UInt32), 0, LockFlags.Discard, height, width);
			Buffer.BlockCopy(pixels, 0, buf, 0, width * height * sizeof(UInt32));
			tex.UnlockRectangle(0);
			return to_texture(tex, false);
		}

		private gv_texture to_texture(Texture sysmem, bool is_render_target)
		{
			if(is_render_target)	return new gv_texture(base.device, sysmem);

			// 사용 가능한 메모리로 전송한다
			using(sysmem){
				return new gv_texture(d3d_utility.CreateTextureFromTexture(base.device, sysmem));
			}
		}

		/*-------------------------------------------------------------------------
		 빈 렌더링 타겟을 만든다
		 has_alpha 가 false 면 R5G6B5 이고 ReadPixels() 로 읽을 수 있다
		---------------------------------------------------------------------------*/
		public gv_texture CreateRenderTexture(int width, int height, bool has_alpha)
		{
			return new gv_texture(new Texture(base.device, width, height, 1, Usage.RenderTarget,
											has_alpha? m_alpha_target_format: Format.R5G6B5, Pool.Default));
		}

		/*-------------------------------------------------------------------------
		 그리는 곳을 텍스쳐로 바꾼다
		 EndRenderTo() 로 되돌린다. 겹쳐서 쓸 수 있다
		 use_depth 가 false 면 깊이 버퍼 없이 그린다
		---------------------------------------------------------------------------*/
		public void BeginRenderTo(gv_texture tex, bool use_depth)
		{
			render_target	old	= new render_target();
			// 깊이 버퍼가 없을 때 DepthStencilSurface 를 읽으면 예외가 난다
			bool	has_depth	= (m_render_targets.Count == 0) || m_render_targets.Peek().next_has_depth;
			old.depth			= has_depth? base.device.DepthStencilSurface: null;
			old.next_has_depth	= use_depth;
			old.color			= base.device.GetRenderTarget(0);

			Surface		depth	= null;
			if(use_depth){
				depth			= base.device.CreateDepthStencilSurface((int)tex.size.X, (int)tex.size.Y,
																		DepthFormat.D16, MultiSampleType.None, 0, false);
			}
			m_render_targets.Push(old);

			base.device.DepthStencilSurface	= depth;
			using(Surface surface = tex.texture.GetSurfaceLevel(0)){
				base.device.SetRenderTarget(0, surface);
			}
			// 디바이스가 참조를 갖고 있으므로 여기서 놓아도 된다
			if(depth != null)	depth.Dispose();
			UpdateClientSize();
		}

		/*-------------------------------------------------------------------------
		 그리는 곳을 BeginRenderTo() 이전으로 되돌린다
		---------------------------------------------------------------------------*/
		public void EndRenderTo()
		{
			render_target	old	= m_render_targets.Pop();
			base.device.DepthStencilSurface	= old.depth;
			base.device.SetRenderTarget(0, old.color);
			if(old.depth != null)	old.depth.Dispose();
			old.color.Dispose();
			UpdateClientSize();
		}

		/*-------------------------------------------------------------------------
		 그리는 곳의 색만 지운다. 깊이 버퍼가 없을 때 쓴다
		---------------------------------------------------------------------------*/
		public void ClearTarget(Color color)
		{
			base.Clear(ClearFlags.Target, color);
		}

		/*-------------------------------------------------------------------------
		 CreateRenderTexture(.., false) 로 만든 텍스쳐의 내용을 R5G6B5 로 읽는다
		 그리기가 끝날 때까지 기다린다
		---------------------------------------------------------------------------*/
		public UInt16[] ReadPixels(gv_texture tex)
		{
			int			width	= (int)tex.size.X;
			int			height	= (int)tex.size.Y;
			UInt16[]	pixels	= new UInt16[width * height];
			using(Surface mem = base.device.CreateOffscreenPlainSurface(width, height, Format.R5G6B5, Pool.SystemMemory))
			using(Surface surface = tex.texture.GetSurfaceLevel(0)){
				SurfaceLoader.FromSurface(mem, surface, Filter.None, 0);
				int			pitch;
				UInt16[,]	buf		= (UInt16[,])mem.LockRectangle(typeof(UInt16), LockFlags.ReadOnly, out pitch, height, width);
				Buffer.BlockCopy(buf, 0, pixels, 0, pixels.Length * sizeof(UInt16));
				mem.UnlockRectangle();
			}
			return pixels;
		}

		/*-------------------------------------------------------------------------
		 스프라이트 묶음과 글꼴을 만든다
		---------------------------------------------------------------------------*/
		public gv_sprite_batch CreateSpriteBatch(int count)
		{
			return new gv_sprite_batch(count);
		}
		public gv_font CreateFont(string face_name, int height)
		{
			return new gv_font(base.device, face_name, height);
		}

		/*-------------------------------------------------------------------------
		 텍스쳐 그리기
		 텍스쳐를 size 크기로 그린다
		 UV 는 지정할 수 없다
		 size 와 텍스쳐 크기가 다르면 스케일링된다
		---------------------------------------------------------------------------*/
		public void DrawTexture(gv_texture tex, Vector3 pos, Vector2 size)
		{
			DrawTexture(tex, pos, size, Color.White.ToArgb());
		}
		public void DrawTexture(gv_texture tex, Vector3 pos, Vector2 size, int color)
		{
			if((tex == null) || (tex.texture == null))	return;

			CustomVertex.TransformedColoredTextured[]	vb	= new CustomVertex.TransformedColoredTextured[4];
										
			pos.X	-= 0.5f;
			pos.Y	-= 0.5f;
	
			for(int i=0; i<4; i++){
				vb[i].Color	= color;
				vb[i].Rhw	= 1f;
				vb[i].Z		= pos.Z;
			}
			vb[0].X		= pos.X;
			vb[0].Y		= pos.Y;
			vb[0].Tu	= 0;
			vb[0].Tv	= 0;

			vb[1].X		= pos.X + size.X;
			vb[1].Y		= pos.Y;
			vb[1].Tu	= 1;
			vb[1].Tv	= 0;

			vb[2].X		= pos.X;
			vb[2].Y		= pos.Y + size.Y;
			vb[2].Tu	= 0;
			vb[2].Tv	= 1;
	
			vb[3].X		= pos.X + size.X;
			vb[3].Y		= pos.Y + size.Y;
			vb[3].Tu	= 1;
			vb[3].Tv	= 1;

			base.device.VertexFormat	= CustomVertex.TransformedColoredTextured.Format;
			base.device.SetTexture(0, tex.texture);
			base.device.DrawUserPrimitives(PrimitiveType.TriangleStrip, 2, vb);
		}

		/*-------------------------------------------------------------------------
		 단색 사각형 그리기
		 채워진 사각형
		---------------------------------------------------------------------------*/
		public void DrawFillRect(Vector3 pos, Vector2 size, int color)
		{
			CustomVertex.TransformedColored[]	vb	= new CustomVertex.TransformedColored[4];
									
			for(int i=0; i<4; i++){
				vb[i].Color	= color;
				vb[i].Rhw	= 1f;
				vb[i].Z		= pos.Z;
			}
			vb[0].X		= pos.X;
			vb[0].Y		= pos.Y;

			vb[1].X		= pos.X + size.X;
			vb[1].Y		= pos.Y;

			vb[2].X		= pos.X;
			vb[2].Y		= pos.Y + size.Y;
	
			vb[3].X		= pos.X + size.X;
			vb[3].Y		= pos.Y + size.Y;

			base.device.VertexFormat	= CustomVertex.TransformedColored.Format;
			base.device.SetTexture(0, null);
			base.device.DrawUserPrimitives(PrimitiveType.TriangleStrip, 2, vb);
		}
	
		/*-------------------------------------------------------------------------
		 사각형 그리기
		 채우지 않음
		---------------------------------------------------------------------------*/
		public void DrawLineRect(Vector3 pos, Vector2 size, int color)
		{
			CustomVertex.TransformedColored[]	vb	= new CustomVertex.TransformedColored[5];
									
			for(int i=0; i<5; i++){
				vb[i].Color	= color;
				vb[i].Rhw	= 1f;
				vb[i].Z		= pos.Z;
			}

//			pos.X		-= 0.5f;
//			pos.Y		-= 0.5f;
	
			vb[0].X		= pos.X;
			vb[0].Y		= pos.Y;
/*
			vb[1].X		= pos.X + Size.X - 1;
			vb[1].Y		= pos.Y;

			vb[2].X		= pos.X + Size.X - 1;
			vb[2].Y		= pos.Y + Size.Y - 1;

			vb[3].X		= pos.X;
			vb[3].Y		= pos.Y + Size.Y - 1;
*/
			vb[1].X		= pos.X + size.X;
			vb[1].Y		= pos.Y;

			vb[2].X		= pos.X + size.X;
			vb[2].Y		= pos.Y + size.Y;

			vb[3].X		= pos.X;
			vb[3].Y		= pos.Y + size.Y;

			vb[4].X		= pos.X;
			vb[4].Y		= pos.Y;

			base.device.VertexFormat	= CustomVertex.TransformedColored.Format;
			base.device.SetTexture(0, null);
			base.device.DrawUserPrimitives(PrimitiveType.LineStrip, 4, vb);
		}

		/*-------------------------------------------------------------------------
		 선 그리기
		---------------------------------------------------------------------------*/
		public void DrawLine(Vector3 pos, Vector2 pos2, int color)
		{
			CustomVertex.TransformedColored[]	vb	= new CustomVertex.TransformedColored[2];
									
			vb[0].X		= pos.X;
			vb[0].Y		= pos.Y;
			vb[0].Rhw	= 1f;
			vb[0].Z		= pos.Z;
			vb[0].Color	= color;

			vb[1].X		= pos2.X;
			vb[1].Y		= pos2.Y;
			vb[1].Rhw	= 1f;
			vb[1].Z		= pos.Z;
			vb[1].Color	= color;

			base.device.VertexFormat	= CustomVertex.TransformedColored.Format;
			base.device.SetTexture(0, null);
			base.device.DrawUserPrimitives(PrimitiveType.LineList, 1, vb);
		}

		/*-------------------------------------------------------------------------
		 선 그리기
		---------------------------------------------------------------------------*/
		public void DrawLineStrip(Vector3 pos, Vector2[] vec, int color)
		{
			CustomVertex.TransformedColored[]	vb	= new CustomVertex.TransformedColored[vec.Length];

			for(int i=0; i<vec.Length; i++){
				vb[i].X		= pos.X + vec[i].X;
				vb[i].Y		= pos.Y + vec[i].Y;
				vb[i].Z		= pos.Z;
				vb[i].Rhw	= 1f;
				vb[i].Color	= color;
			}

			base.device.VertexFormat	= CustomVertex.TransformedColored.Format;
			base.device.SetTexture(0, null);
			base.device.DrawUserPrimitives(PrimitiveType.LineStrip, vec.Length -1, vb);
		}

		/*-------------------------------------------------------------------------
		 문자열 그리기 시작
		 여러 문자열을 그릴 때용
		---------------------------------------------------------------------------*/
		public void BeginFont()
		{
			m_font_sprite.Begin(SpriteFlags.AlphaBlend | SpriteFlags.SortTexture);
			m_is_use_font_sprite	= true;
		}
	
		/*-------------------------------------------------------------------------
		 문자열 그리기 종료
		 여러 문자열을 그릴 때용
		---------------------------------------------------------------------------*/
		public void EndFont()
		{
			m_font_sprite.End();
			m_is_use_font_sprite	= false;
		}
		
		/*-------------------------------------------------------------------------
		 문자열 그리기
		---------------------------------------------------------------------------*/
		public void DrawText(font_type type, string str, int x, int y, Color color)
		{
			Microsoft.DirectX.Direct3D.Font	font;
			if(type == font_type.normal)		font	= m_font;
			else								font	= m_font_small;
			Sprite	sprite	= (m_is_use_font_sprite)? m_font_sprite: null;
			font.DrawText(sprite, str, new Point(x, y+1), color);
		}

		/*-------------------------------------------------------------------------
		 문자열을 그릴 때의 크기를 얻는다
		---------------------------------------------------------------------------*/
		public Rectangle MeasureText(font_type type, string str, Color color)
		{
			Microsoft.DirectX.Direct3D.Font	font;
			if(type == font_type.normal)		font	= m_font;
			else								font	= m_font_small;
			Sprite	sprite	= (m_is_use_font_sprite)? m_font_sprite: null;
			return font.MeasureString(sprite, str, DrawTextFormat.None, color);
		}

		/*-------------------------------------------------------------------------
		 문자열 그리기
		 오른쪽 정렬
		 x 에서 끝나도록 그려진다
		---------------------------------------------------------------------------*/
		public void DrawTextR(font_type type, string str, int x, int y, Color color)
		{
			Microsoft.DirectX.Direct3D.Font	font;
			if(type == font_type.normal)		font	= m_font;
			else								font	= m_font_small;

			Sprite	sprite	= (m_is_use_font_sprite)? m_font_sprite: null;
			Rectangle rect	= font.MeasureString(sprite, str, DrawTextFormat.None, color);
			font.DrawText(sprite, str, new Point(x - rect.Width, y+1), color);
		}

		/*-------------------------------------------------------------------------
		 문자열 그리기
		 센터링
		 x 가 한가운데 오도록 그려진다
		---------------------------------------------------------------------------*/
		public void DrawTextC(font_type type, string str, int x, int y, Color color)
		{
			Microsoft.DirectX.Direct3D.Font	font;
			if(type == font_type.normal)		font	= m_font;
			else								font	= m_font_small;

			Sprite	sprite	= (m_is_use_font_sprite)? m_font_sprite: null;
			Rectangle rect	= font.MeasureString(sprite, str, DrawTextFormat.None, color);
			font.DrawText(sprite, str, new Point(x - (rect.Width / 2), y+1), color);
		}

		/*-------------------------------------------------------------------------
		 마우스 위치를 얻는다
		 클라이언트 좌표를 반환한다
		---------------------------------------------------------------------------*/
		public Point GetClientMousePosition()
		{
			if(Utility.smoke_option.ignore_mouse)	return new Point(-1000, -1000);
			return base.form.PointToClient(System.Windows.Forms.Control.MousePosition);
		}
	}
}
