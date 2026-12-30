/*-------------------------------------------------------------------------

 그리기 장치
 SkiaSharp 로 메모리에 화면을 그리고, Present() 에서 창으로 옮긴다

 깊이(z)는 작을수록 앞이다. 깊이 판정이 켜져 있는 동안의 그리기는 모아 두었다가
 먼 것부터 그린다. 깊이가 같으면 나중에 호출한 것이 앞이다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SkiaSharp;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace directx
{
	public enum font_type{
		normal,
		small,
		ui,			// 단추, 정보 창용. 화면 배율을 따라 커진다
		ui_big,		// 정보 창의 큰 글자(지금 있는 곳의 이름). 굵게
	};

	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class d3d_device : IDisposable
	{
		// 그리는 곳
		private class render_target
		{
			public SKBitmap		bitmap;
			public SKCanvas		canvas;
			public bool			has_depth;		// false 면 깊이를 무시하고 호출한 순서대로 그린다

			public render_target(SKBitmap _bitmap, bool _has_depth)
			{
				bitmap		= _bitmap;
				canvas		= new SKCanvas(_bitmap);
				has_depth	= _has_depth;
			}
		}
		// 깊이 순서를 기다리는 그리기
		private struct command
		{
			public float				z;
			public Action<SKCanvas>		draw;
		}

		private static readonly SKSamplingOptions	LINEAR	= new SKSamplingOptions(SKFilterMode.Linear);
		private static readonly SKSamplingOptions	LINEAR_MIPMAP	= new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);

		private Form								m_form;				// 화면 없이 쓸 때는 null
		private Size								m_offscreen_size;
		private render_target						m_screen;
		private Stack<render_target>				m_targets;			// 맨 위가 지금 그리는 곳
		private List<command>						m_commands;
		private bool								m_is_depth_test;
		private bool								m_is_additive;
		private SKPaint								m_paint;			// 그릴 때마다 설정해서 쓴다

		private gv_font								m_font;
		private gv_font								m_font_small;
		private gv_font								m_font_ui;
		private gv_font								m_font_ui_big;
		private float								m_font_ui_ratio;	// 화면 글꼴을 만든 배율
		private d3d_line							m_line;
		private d3d_sprite							m_sprite;
		private d3d_systemfont						m_systemfont;
		private d3d_textured_font					m_textured_font;

		// 그리기스킵
		// Present() 가 호출되면 초기화된다
		private int									m_skip_count;		// 스킵 프레임 수
		private int									m_skip_max;			// 스킵할 최대 프레임 수
		private bool								m_is_must_draw;		// 무조건 그릴 경우 true

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public Form form							{	get{	return m_form;				}}
		public bool is_created						{	get{	return m_screen != null;	}}
		public d3d_line line						{	get{	return m_line;				}}
		public d3d_systemfont systemfont			{	get{	return m_systemfont;		}}
		public d3d_textured_font textured_font		{	get{	return m_textured_font;		}}
		public d3d_sprite sprites					{	get{	return m_sprite;			}}

		// 지금 그리는 곳의 크기
		public Vector2 client_size					{	get{
																if(!is_created)	return new Vector2(100, 100);
																SKBitmap	b	= m_targets.Peek().bitmap;
																return new Vector2(b.Width, b.Height);
														}
													}

		public string deviec_info_string			{	get{	return deviec_info_string_short + "\nlibSkiaSharp " + SkiaSharpVersion.Native;	}}
		public string deviec_info_string_short		{	get{	return "SkiaSharp " + typeof(SKCanvas).Assembly.GetName().Version.ToString(3) + " (CPU)";	}}

		public int skip_count						{	get{	return m_skip_count;	}}
		public int skip_max							{	get{	return m_skip_max;		}
														set{	m_skip_max	= value;	}}

		/*-------------------------------------------------------------------------
		 초기화
		---------------------------------------------------------------------------*/
		public d3d_device(Form form)
		{
			m_form	= form;
			try{
				initialize();
			}catch(Exception ex){
				// 대부분 libSkiaSharp.dll 을 읽지 못한 경우이다
				Dispose();
				MessageBox.Show("그리기 초기화에 실패하였습니다.\n압축을 푼 파일을 모두 같은 폴더에 두고 실행하십시오.\n\n" + ex.GetBaseException().Message, "초기화오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
			}
		}

		/*-------------------------------------------------------------------------
		 창 없이 메모리에만 그린다. 테스트용
		---------------------------------------------------------------------------*/
		static public d3d_device CreateOffscreen(int width, int height)
		{
			return new d3d_device(new Size(width, height));
		}
		private d3d_device(Size size)
		{
			m_offscreen_size	= size;
			initialize();
		}

		private void initialize()
		{
			m_targets		= new Stack<render_target>();
			m_commands		= new List<command>();
			m_is_depth_test	= true;
			m_paint			= new SKPaint();
			update_screen();

			using(System.Drawing.Font normal = new System.Drawing.Font("MS UI Gothic", 9))
			using(System.Drawing.Font small = new System.Drawing.Font("MS UI Gothic", 8)){
				m_font			= new gv_font(this, normal);
				m_font_small	= new gv_font(this, small);
			}
			m_font_ui_ratio	= Useful.GetDpiRatio();
			m_font_ui		= new gv_font(this, "맑은 고딕", (int)Math.Round(14 * m_font_ui_ratio), false);
			m_font_ui_big	= new gv_font(this, "맑은 고딕", (int)Math.Round(14 * m_font_ui_ratio), false);		// 다른 줄과 같은 크기에 굵게만(사용자 지적 2026-12-26: 20 은 너무 크다)
			m_textured_font	= new d3d_textured_font(m_font);
			m_line			= new d3d_line(this);
			m_sprite		= new d3d_sprite(this);
			m_systemfont	= new d3d_systemfont(this);
		}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public void Dispose()
		{
			if(m_systemfont != null)		m_systemfont.Dispose();
			if(m_font_ui != null)			m_font_ui.Dispose();
			if(m_font_ui_big != null)		m_font_ui_big.Dispose();
			if(m_font_small != null)		m_font_small.Dispose();
			if(m_font != null)				m_font.Dispose();
			if(m_paint != null)				m_paint.Dispose();
			dispose_screen();
			m_systemfont	= null;
			m_font_small	= null;
			m_font_ui		= null;
			m_font_ui_big	= null;
			m_font			= null;
			m_paint			= null;
		}
		private void dispose_screen()
		{
			if(m_screen == null)	return;
			m_commands.Clear();
			m_targets.Clear();
			m_screen.canvas.Dispose();
			m_screen.bitmap.Dispose();
			m_screen	= null;
		}

		/*-------------------------------------------------------------------------
		 화면 비트맵을 창 크기에 맞춘다
		 최소화해서 크기가 0 이면 1x1 로 둔다
		---------------------------------------------------------------------------*/
		private void update_screen()
		{
			if(m_targets.Count > 1)	return;		// 텍스쳐에 그리는 중

			Size	size	= (m_form != null)? m_form.ClientSize: m_offscreen_size;
			int		width	= Math.Max(size.Width, 1);
			int		height	= Math.Max(size.Height, 1);
			if((m_screen != null) && (m_screen.bitmap.Width == width) && (m_screen.bitmap.Height == height))	return;

			dispose_screen();
			SKBitmap	bitmap	= new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque));
			bitmap.Erase(SKColors.Black);
			m_screen	= new render_target(bitmap, true);
			m_targets.Push(m_screen);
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
		 지금 그리는 곳을 한 색으로 채운다. 투명도도 그대로 쓴다
		---------------------------------------------------------------------------*/
		public void Clear(Color color)
		{
			if(!is_created)	return;
			update_screen();
			m_commands.Clear();
			m_targets.Peek().canvas.Clear(new SKColor((uint)color.ToArgb()));
		}

		/*-------------------------------------------------------------------------
		 그리기 시작
		 그릴 수 없으면 false
		---------------------------------------------------------------------------*/
		public bool Begin()
		{
			if(!is_created)	return false;
			update_screen();
			flush();
			if(m_font_ui_ratio != Useful.GetDpiRatio()){
				// 창이 배율이 다른 모니터로 옮겨졌다. 화면 글꼴을 그 배율로 다시 만든다
				m_font_ui_ratio	= Useful.GetDpiRatio();
				gv_font	old1 = m_font_ui, old2 = m_font_ui_big;
				m_font_ui		= new gv_font(this, "맑은 고딕", (int)Math.Round(14 * m_font_ui_ratio), false);
				m_font_ui_big	= new gv_font(this, "맑은 고딕", (int)Math.Round(14 * m_font_ui_ratio), false);
				if(old1 != null)	old1.Dispose();
				if(old2 != null)	old2.Dispose();
			}
			m_font.Trim();
			m_font_small.Trim();
			m_font_ui.Trim();
			m_font_ui_big.Trim();
			return true;
		}

		/*-------------------------------------------------------------------------
		 그리기종료
		---------------------------------------------------------------------------*/
		public void End()
		{
			flush();
		}

		/*-------------------------------------------------------------------------
		 완성된 화면을 창으로 옮긴다
		---------------------------------------------------------------------------*/
		public void Present()
		{
			m_skip_count	= 0;
			m_is_must_draw	= false;
			if(!is_created)	return;

			flush();
			if((m_form == null) || !m_form.IsHandleCreated)	return;

			// 메모 입력창처럼 창 위에 올린 컨트롤은 덮지 않는다
			IntPtr	hdc	= gv_gdi.GetDCEx(m_form.Handle, IntPtr.Zero, gv_gdi.DCX_CACHE | gv_gdi.DCX_CLIPCHILDREN | gv_gdi.DCX_CLIPSIBLINGS);
			if(hdc == IntPtr.Zero)	return;

			SKBitmap			b		= m_screen.bitmap;
			gv_gdi.BITMAPINFO	info	= new gv_gdi.BITMAPINFO(b.Width, b.Height);
			gv_gdi.SetDIBitsToDevice(hdc, 0, 0, (uint)b.Width, (uint)b.Height, 0, 0, 0, (uint)b.Height, b.GetPixels(), ref info, 0);
			gv_gdi.ReleaseDC(m_form.Handle, hdc);
		}

		/*-------------------------------------------------------------------------
		 그린다
		 깊이 판정이 켜져 있으면 모아 둔다
		---------------------------------------------------------------------------*/
		private void add(float z, Action<SKCanvas> draw)
		{
			if(!is_created)	return;

			render_target	target	= m_targets.Peek();
			if(!m_is_depth_test || !target.has_depth){
				draw(target.canvas);
				return;
			}
			command	c	= new command();
			c.z			= z;
			c.draw		= draw;
			m_commands.Add(c);
		}

		/*-------------------------------------------------------------------------
		 모아 둔 것을 먼 것부터 그린다
		---------------------------------------------------------------------------*/
		private void flush()
		{
			if(m_commands.Count == 0)	return;

			SKCanvas	canvas	= m_targets.Peek().canvas;
			foreach(command c in m_commands.OrderByDescending(i => i.z))	c.draw(canvas);
			m_commands.Clear();
		}

		/*-------------------------------------------------------------------------
		 깊이 판정을 켜고 끈다
		 끄면 호출한 순서대로 겹쳐 그려진다. 평소에는 켜져 있다
		---------------------------------------------------------------------------*/
		public void SetDepthTest(bool enable)
		{
			if(m_is_depth_test == enable)	return;
			flush();
			m_is_depth_test	= enable;
		}

		/*-------------------------------------------------------------------------
		 더하기 합성을 켜고 끈다. 스프라이트에만 쓴다
		 켜면 배경을 밝게 하고, 한 번에 그리는 스프라이트끼리 겹친 곳은 한 번만 밝아진다
		---------------------------------------------------------------------------*/
		public void SetAdditiveBlend(bool enable)
		{
			m_is_additive	= enable;
		}

		/*-------------------------------------------------------------------------
		 16비트 픽셀로 텍스쳐를 만든다
		 pixels 는 width * height 개
		 is_render_target 이면 BeginRenderTo() 로 덧그리고 Restore() 로 되돌릴 수 있다
		---------------------------------------------------------------------------*/
		public gv_texture CreateTexture(UInt16[] pixels, int width, int height, gv_pixel_format format, bool is_render_target)
		{
			bool	has_alpha	= (format == gv_pixel_format.a1r5g5b5);
			int[]	buf			= new int[width * height];
			for(int i=0; i<buf.Length; i++){
				int	c	= pixels[i];
				int	b	= c & 0x1f;
				int	r, g;
				if(has_alpha){
					if((c & 0x8000) == 0)	continue;		// 투명
					r	= (c >> 10) & 0x1f;
					g	= (c >> 5) & 0x1f;
					g	= (g << 3) | (g >> 2);
				}else{
					r	= c >> 11;
					g	= (c >> 5) & 0x3f;
					g	= (g << 2) | (g >> 4);
				}
				buf[i]	= (255 << 24) | (((r << 3) | (r >> 2)) << 16) | (g << 8) | ((b << 3) | (b >> 2));
			}
			return new gv_texture(buf, width, height, has_alpha, is_render_target);
		}

		/*-------------------------------------------------------------------------
		 32비트 픽셀(0xAARRGGBB. 투명도는 무시한다)로 텍스쳐를 만든다
		---------------------------------------------------------------------------*/
		public gv_texture CreateTexture(UInt32[] pixels, int width, int height)
		{
			int[]	buf	= new int[width * height];
			for(int i=0; i<buf.Length; i++)	buf[i]	= (int)(pixels[i] | 0xff000000);
			return new gv_texture(buf, width, height, false, false);
		}

		/*-------------------------------------------------------------------------
		 빈 렌더링 타겟을 만든다
		---------------------------------------------------------------------------*/
		public gv_texture CreateRenderTexture(int width, int height, bool has_alpha)
		{
			return new gv_texture(width, height, has_alpha);
		}

		/*-------------------------------------------------------------------------
		 그리는 곳을 텍스쳐로 바꾼다
		 EndRenderTo() 로 되돌린다. 겹쳐서 쓸 수 있다
		 use_depth 가 false 면 깊이를 무시하고 호출한 순서대로 그린다
		---------------------------------------------------------------------------*/
		public void BeginRenderTo(gv_texture tex, bool use_depth)
		{
			flush();
			m_targets.Push(new render_target(tex.bitmap, use_depth));
		}

		/*-------------------------------------------------------------------------
		 그리는 곳을 BeginRenderTo() 이전으로 되돌린다
		---------------------------------------------------------------------------*/
		public void EndRenderTo()
		{
			flush();
			m_targets.Pop().canvas.Dispose();
		}

		/*-------------------------------------------------------------------------
		 텍스쳐의 내용을 R5G6B5 로 읽는다
		---------------------------------------------------------------------------*/
		public UInt16[] ReadPixels(gv_texture tex)
		{
			flush();
			return Array.ConvertAll(read_pixels(tex.bitmap),
						c => (UInt16)(((c >> 8) & 0xf800) | ((c >> 5) & 0x07e0) | ((c >> 3) & 0x001f)));
		}

		/*-------------------------------------------------------------------------
		 화면의 내용을 0xAARRGGBB 로 읽는다. 테스트용
		---------------------------------------------------------------------------*/
		public int[] Snapshot()
		{
			flush();
			return read_pixels(m_screen.bitmap);
		}
		private int[] read_pixels(SKBitmap bitmap)
		{
			int[]	buf	= new int[bitmap.Width * bitmap.Height];
			Marshal.Copy(bitmap.GetPixels(), buf, 0, buf.Length);
			return buf;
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
			return new gv_font(this, face_name, height);
		}
		public gv_font CreateFont(string face_name, int height, bool is_bold)
		{
			return new gv_font(this, face_name, height, is_bold);
		}

		/*-------------------------------------------------------------------------
		 텍스쳐 그리기
		 size 와 텍스쳐 크기가 다르면 스케일링된다
		---------------------------------------------------------------------------*/
		public void DrawTexture(gv_texture tex, Vector3 pos, Vector2 size)
		{
			DrawTexture(tex, pos, size, Color.White.ToArgb());
		}
		public void DrawTexture(gv_texture tex, Vector3 pos, Vector2 size, int color)
		{
			if((tex == null) || (tex.image == null))	return;

			SKImage	image	= tex.image;
			SKRect	dest	= SKRect.Create(pos.X, pos.Y, size.X, size.Y);
			add(pos.Z, canvas => {
				m_paint.Reset();
				if(color == -1){
					canvas.DrawImage(image, dest, LINEAR, m_paint);
					return;
				}
				using(SKColorFilter filter = SKColorFilter.CreateBlendMode(new SKColor((uint)color), SKBlendMode.Modulate)){
					m_paint.ColorFilter	= filter;
					canvas.DrawImage(image, dest, LINEAR, m_paint);
					m_paint.ColorFilter	= null;
				}
			});
		}

		/*-------------------------------------------------------------------------
		 같은 텍스쳐에서 잘라낸 스프라이트들을 그린다
		 colors 가 null 이면 흰색, 불투명
		---------------------------------------------------------------------------*/
		internal void draw_atlas(SKImage image, float z, SKRect[] src, SKRotationScaleMatrix[] mat, SKColor[] colors, bool is_minify = false)
		{
			bool	is_additive	= m_is_additive;
			// 많이 줄여 그릴 때는 밉맵을 써야 거칠어지지 않는다
			SKSamplingOptions	LINEAR	= is_minify? LINEAR_MIPMAP: d3d_device.LINEAR;
			add(z, canvas => {
				m_paint.Reset();
				if(is_additive){
					// 서로 겹친 곳이 두 번 밝아지지 않도록 한 장에 모은 뒤에 더한다
					// 밝기는 첫 스프라이트의 투명도를 쓴다
					m_paint.BlendMode	= SKBlendMode.Plus;
					m_paint.Color		= SKColors.White.WithAlpha((colors == null)? (byte)255: colors[0].Alpha);
					canvas.SaveLayer(m_paint);
					m_paint.Reset();
					m_paint.BlendMode	= SKBlendMode.DstOver;
					canvas.DrawAtlas(image, src, mat, LINEAR, m_paint);
					canvas.Restore();
				}else if(colors == null){
					canvas.DrawAtlas(image, src, mat, LINEAR, m_paint);
				}else{
					canvas.DrawAtlas(image, src, mat, colors, SKBlendMode.Modulate, LINEAR, m_paint);
				}
			});
		}

		/*-------------------------------------------------------------------------
		 농도만 가진 그림에 색을 입혀 그린다. 문자열용
		---------------------------------------------------------------------------*/
		internal void draw_mask(SKImage image, int x, int y, float z, Color color)
		{
			add(z, canvas => {
				m_paint.Reset();
				m_paint.Color	= new SKColor((uint)color.ToArgb());
				canvas.DrawImage(image, x, y, m_paint);
			});
		}

		/*-------------------------------------------------------------------------
		 굵기가 있는 선을 가장 앞에 그린다
		 path 는 이 안에서 해제한다
		---------------------------------------------------------------------------*/
		internal void draw_path(SKPath path, float width, bool is_antialias, int color, float[] dash = null)
		{
			add(0, canvas => {
				m_paint.Reset();
				m_paint.Style		= SKPaintStyle.Stroke;
				m_paint.StrokeWidth	= width;
				m_paint.IsAntialias	= is_antialias;
				m_paint.Color		= new SKColor((uint)color);
				if(dash != null){
					// 점선. 선과 틈의 길이(픽셀)를 번갈아 적은 것
					using(SKPathEffect effect = SKPathEffect.CreateDash(dash, 0)){
						m_paint.PathEffect	= effect;
						canvas.DrawPath(path, m_paint);
						m_paint.PathEffect	= null;
					}
				}else{
					canvas.DrawPath(path, m_paint);
				}
				path.Dispose();
			});
		}

		/*-------------------------------------------------------------------------
		 채워진 사각형 그리기
		---------------------------------------------------------------------------*/
		public void DrawFillRect(Vector3 pos, Vector2 size, int color)
		{
			fill(pos.Z, color, (int)Math.Ceiling(pos.X), (int)Math.Ceiling(pos.Y),
								(int)Math.Ceiling(pos.X + size.X), (int)Math.Ceiling(pos.Y + size.Y));
		}
		private void fill(float z, int color, int left, int top, int right, int bottom)
		{
			if((left >= right) || (top >= bottom))	return;

			add(z, canvas => {
				m_paint.Reset();
				m_paint.Color	= new SKColor((uint)color);
				canvas.DrawRect(new SKRect(left, top, right, bottom), m_paint);
			});
		}

		/*-------------------------------------------------------------------------
		 윤곽선을 채우거나(width 가 0) 테두리를 그린다
		 윤곽선의 좌표에 scale 을 곱하고 offset(화면 픽셀)을 더한 자리에 그린다. width 는 화면 픽셀
		---------------------------------------------------------------------------*/
		public void DrawPath(gv_path path, Vector2 offset, float scale, int color, float width)
		{
			if((path == null) || (path.path == null))	return;

			SKPath	p	= path.path;
			add(0.9f, canvas => {
				m_paint.Reset();
				m_paint.IsAntialias	= true;
				m_paint.Color		= new SKColor((uint)color);
				if(width > 0){
					m_paint.Style		= SKPaintStyle.Stroke;
					m_paint.StrokeWidth	= width / scale;
					m_paint.StrokeJoin	= SKStrokeJoin.Round;
					m_paint.StrokeCap	= SKStrokeCap.Round;		// 토막으로 나눠 그린 선이 이어져 보이게
				}
				canvas.Save();
				canvas.Translate(offset.X, offset.Y);
				canvas.Scale(scale);
				canvas.DrawPath(p, m_paint);
				canvas.Restore();
			});
		}

		/*-------------------------------------------------------------------------
		 사각형 테두리 그리기
		 오른쪽과 아래 테두리는 pos + size 의 픽셀이다
		---------------------------------------------------------------------------*/
		public void DrawLineRect(Vector3 pos, Vector2 size, int color)
		{
			Vector2	p	= new Vector2(pos.X, pos.Y);
			Vector2	q	= p + size;
			draw_line(pos.Z, p, new Vector2(q.X, p.Y), color);
			draw_line(pos.Z, new Vector2(q.X, p.Y), q, color);
			draw_line(pos.Z, q, new Vector2(p.X, q.Y), color);
			draw_line(pos.Z, new Vector2(p.X, q.Y), p, color);
		}

		/*-------------------------------------------------------------------------
		 굵기 1 의 선 그리기
		 끝점의 픽셀은 그리지 않는다
		---------------------------------------------------------------------------*/
		public void DrawLine(Vector3 pos, Vector2 pos2, int color)
		{
			draw_line(pos.Z, new Vector2(pos.X, pos.Y), pos2, color);
		}
		private void draw_line(float z, Vector2 p, Vector2 q, int color)
		{
			int	x0	= (int)Math.Floor(p.X + 0.5f);
			int	y0	= (int)Math.Floor(p.Y + 0.5f);
			int	x1	= (int)Math.Floor(q.X + 0.5f);
			int	y1	= (int)Math.Floor(q.Y + 0.5f);
			if(y0 == y1){
				if(x0 < x1)	fill(z, color, x0, y0, x1, y0 + 1);
				else		fill(z, color, x1 + 1, y0, x0 + 1, y0 + 1);
			}else if(x0 == x1){
				if(y0 < y1)	fill(z, color, x0, y0, x0 + 1, y1);
				else		fill(z, color, x0, y1 + 1, x0 + 1, y0 + 1);
			}else{
				add(z, canvas => {
					m_paint.Reset();
					m_paint.Color	= new SKColor((uint)color);
					canvas.DrawLine(x0 + 0.5f, y0 + 0.5f, x1 + 0.5f, y1 + 0.5f, m_paint);
				});
			}
		}

		/*-------------------------------------------------------------------------
		 문자열 그리기
		 DrawTextR 은 x 에서 끝나고, DrawTextC 는 x 가 한가운데이다
		 가장 앞에 그려진다
		---------------------------------------------------------------------------*/
		public void DrawText(font_type type, string str, int x, int y, Color color)
		{
			get_font(type).DrawText(str, x, y + 1, color);
		}
		public void DrawTextR(font_type type, string str, int x, int y, Color color)
		{
			DrawText(type, str, x - MeasureText(type, str, color).Width, y, color);
		}
		public void DrawTextC(font_type type, string str, int x, int y, Color color)
		{
			DrawText(type, str, x - (MeasureText(type, str, color).Width / 2), y, color);
		}
		private gv_font get_font(font_type type)
		{
			switch(type){
			case font_type.normal:	return m_font;
			case font_type.ui:		return m_font_ui;
			case font_type.ui_big:	return m_font_ui_big;
			}
			return m_font_small;
		}

		/*-------------------------------------------------------------------------
		 문자열을 그릴 때의 크기를 얻는다
		---------------------------------------------------------------------------*/
		public Rectangle MeasureText(font_type type, string str, Color color)
		{
			return get_font(type).MeasureText(str);
		}

		/*-------------------------------------------------------------------------
		 마우스 위치를 얻는다
		 클라이언트 좌표를 반환한다
		---------------------------------------------------------------------------*/
		public Point GetClientMousePosition()
		{
			if(Utility.smoke_option.ignore_mouse)	return new Point(-1000, -1000);
			return m_form.PointToClient(Control.MousePosition);
		}
	}
}
