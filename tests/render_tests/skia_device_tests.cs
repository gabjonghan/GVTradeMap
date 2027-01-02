/*-------------------------------------------------------------------------

 그리기 장치 테스트
 창 없이 메모리에 그려서 픽셀을 확인한다

---------------------------------------------------------------------------*/
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using directx;
using Utility;

namespace render_tests
{
	static class skia_device_tests
	{
		private const int	W		= 64;
		private const int	RED		= unchecked((int)0xffff0000);
		private const int	GREEN	= unchecked((int)0xff00ff00);
		private const int	BLUE	= unchecked((int)0xff0000ff);
		private const int	BLACK	= unchecked((int)0xff000000);
		private const int	WHITE	= -1;

		/*-------------------------------------------------------------------------
		 W x W 화면에 draw 로 그리고 픽셀을 얻는다
		---------------------------------------------------------------------------*/
		static private int[] shot(Action<d3d_device> draw, int background = BLACK)
		{
			using(d3d_device device = d3d_device.CreateOffscreen(W, W)){
				device.Clear(Color.FromArgb(background));
				device.Begin();
				draw(device);
				device.End();
				return device.Snapshot();
			}
		}
		static private int at(int[] p, int x, int y){	return p[y * W + x];	}
		static private int count(int[] p, int color){	return p.Count(i => i == color);	}
		static private bool near(int c, int r, int g, int b)
		{
			return (Math.Abs(((c >> 16) & 255) - r) <= 2) && (Math.Abs(((c >> 8) & 255) - g) <= 2) && (Math.Abs((c & 255) - b) <= 2);
		}

		/*-------------------------------------------------------------------------
		 16x16 투명 그림의 (4,4)-(7,7) 만 color 로 칠한 아틀라스
		---------------------------------------------------------------------------*/
		static private d3d_sprite_rects atlas(d3d_device device, int color)
		{
			using(Bitmap b = new Bitmap(16, 16, PixelFormat.Format32bppArgb))
			using(MemoryStream s = new MemoryStream()){
				for(int y=4; y<8; y++)	for(int x=4; x<8; x++)	b.SetPixel(x, y, Color.FromArgb(color));
				b.Save(s, ImageFormat.Png);
				s.Position	= 0;
				d3d_sprite_rects	rects	= new d3d_sprite_rects(device, s);
				rects.AddRect(new Vector2(0, 0), new Rectangle(4, 4, 4, 4));		// 0: 왼쪽 위가 기준
				rects.AddRect(new Vector2(-2, -4), new Rectangle(4, 4, 4, 4));		// 1: 아래 가운데가 기준
				return rects;
			}
		}

		static public void run()
		{
			rects();
			depth();
			sprites();
			textures();
			texts();
			zero_size();
		}

		static private void rects()
		{
			int[]	p	= shot(d => d.DrawFillRect(new Vector3(8, 8, 0.5f), new Vector2(16, 16), RED));
			test.check((at(p, 8, 8) == RED) && (at(p, 23, 23) == RED) && (count(p, RED) == 16 * 16), "fill_rect 범위");

			// 테두리는 pos + size 의 픽셀까지이고 모서리가 두 번 칠해지지 않는다
			p	= shot(d => d.DrawLineRect(new Vector3(8, 8, 0.5f), new Vector2(10, 6), unchecked((int)0x80ffffff)));
			test.check((at(p, 8, 8) != BLACK) && (at(p, 18, 14) != BLACK) && (at(p, 19, 14) == BLACK) && (at(p, 9, 9) == BLACK), "line_rect 범위");
			test.check((p.Count(i => i != BLACK) == 32) && (p.Distinct().Count() == 2), "line_rect 모서리");

			p	= shot(d => d.DrawLine(new Vector3(5, 10, 0.5f), new Vector2(9, 10), RED));
			test.check((at(p, 5, 10) == RED) && (at(p, 8, 10) == RED) && (count(p, RED) == 4), "line 은 끝점을 뺀다");

			p	= shot(d => {	d.line.Width = 3;	d.line.Antialias = false;	d.line.Draw(new Vector2[]{ new Vector2(10, 20), new Vector2(30, 20) }, RED);	});
			test.check((at(p, 20, 19) == RED) && (at(p, 20, 20) == RED) && (at(p, 20, 21) == RED) && (at(p, 20, 18) == BLACK) && (at(p, 20, 22) == BLACK), "굵은 선");
		}

		/*-------------------------------------------------------------------------
		 깊이 순서
		---------------------------------------------------------------------------*/
		static private void depth()
		{
			Vector2	size	= new Vector2(10, 10);
			int[]	p	= shot(d => {
				d.DrawFillRect(new Vector3(0, 0, 0.2f), size, RED);
				d.DrawFillRect(new Vector3(0, 0, 0.5f), size, GREEN);
			});
			test.check(at(p, 5, 5) == RED, "먼 것은 나중에 그려도 뒤");

			p	= shot(d => {
				d.DrawFillRect(new Vector3(0, 0, 0.5f), size, RED);
				d.DrawFillRect(new Vector3(0, 0, 0.5f), size, GREEN);
			});
			test.check(at(p, 5, 5) == GREEN, "깊이가 같으면 나중 것이 앞");

			p	= shot(d => {
				d.DrawFillRect(new Vector3(0, 0, 0.2f), size, RED);
				d.SetDepthTest(false);
				d.DrawFillRect(new Vector3(0, 0, 0.5f), size, GREEN);
				d.SetDepthTest(true);
			});
			test.check(at(p, 5, 5) == GREEN, "깊이 판정을 끄면 호출 순서");
		}

		static private void sprites()
		{
			int[]	p	= shot(d => {
				d3d_sprite_rects	a	= atlas(d, GREEN);
				d.sprites.BeginDrawSprites(a.texture);
				d.sprites.AddDrawSpritesNC(new Vector3(20.7f, 20.2f, 0.5f), a.GetRect(0));
				d.sprites.EndDrawSprites();
			});
			test.check((at(p, 20, 20) == GREEN) && (at(p, 23, 23) == GREEN) && (count(p, GREEN) == 16), "sprite 위치는 정수로 내린다");

			// (좌표 + 오프셋) * 배율 + 잘라내기 오프셋 * 크기 배율 = (10 + 5) * 2 + (-2, -4) * 2
			p	= shot(d => {
				d3d_sprite_rects	a	= atlas(d, GREEN);
				gv_sprite_batch		b	= d.CreateSpriteBatch(3);
				b.Set(0, new Vector2(10, 10), new Vector2(0, 0), a.GetRect(1), 0);
				b.Set(2, new Vector2(1000, 10), new Vector2(0, 0), a.GetRect(1), 0);
				d.sprites.DrawBatch(a.texture, b, new Vector2(5, 5), 2, new Vector2(2, 2));
			});
			test.check((at(p, 27, 23) == GREEN) && (at(p, 32, 28) == GREEN) && (at(p, 25, 25) == BLACK) && (at(p, 34, 25) == BLACK) && (at(p, 30, 30) == BLACK), "batch 좌표와 배율");

			// 90도 돌리면 위에 있던 것이 오른쪽으로 간다
			p	= shot(d => {
				d3d_sprite_rects	a	= atlas(d, GREEN);
				d.sprites.BeginDrawSprites(a.texture);
				d.sprites.AddDrawSpritesNC(new Vector3(30, 30, 0.5f), a.GetRect(1), (float)(Math.PI / 2));
				d.sprites.EndDrawSprites();
			});
			test.check((at(p, 32, 30) == GREEN) && (at(p, 32, 29) == GREEN) && (at(p, 30, 27) == BLACK) && (at(p, 28, 30) == BLACK), "sprite 회전");

			p	= shot(d => {
				d3d_sprite_rects	a	= atlas(d, WHITE);
				d.sprites.BeginDrawSprites(a.texture);
				d.sprites.AddDrawSpritesNC(new Vector3(20, 20, 0.5f), a.GetRect(0), unchecked((int)0x80ff0000));
				d.sprites.EndDrawSprites();
			}, BLUE);
			test.check(near(at(p, 21, 21), 128, 0, 127), "sprite 색과 투명도");

			// 회색 위에 흰색을 투명도 100 으로 더한다. 겹친 곳도 같은 밝기
			p	= shot(d => {
				d3d_sprite_rects	a	= atlas(d, WHITE);
				int					c	= Color.FromArgb(100, 255, 255, 255).ToArgb();
				d.SetAdditiveBlend(true);
				d.sprites.BeginDrawSprites(a.texture);
				d.sprites.AddDrawSprites(new Vector3(20, 20, 0.5f), a.GetRect(0), c);
				d.sprites.AddDrawSprites(new Vector3(22, 20, 0.5f), a.GetRect(0), c);
				d.sprites.EndDrawSprites();
				d.SetAdditiveBlend(false);
			}, unchecked((int)0xff202020));
			test.check(near(at(p, 20, 21), 132, 132, 132) && near(at(p, 22, 21), 132, 132, 132) && (at(p, 30, 21) == unchecked((int)0xff202020)), "더하기 합성");
		}

		static private void textures()
		{
			// 텍스쳐에 그리는 도중에 다른 텍스쳐에 그려도 원래 자리로 돌아온다
			int[]	p	= shot(d => {
				gv_texture	outer	= d.CreateRenderTexture(8, 8, false);
				gv_texture	inner	= d.CreateRenderTexture(4, 4, true);
				d.BeginRenderTo(outer, false);
				d.Clear(Color.Blue);
				d.BeginRenderTo(inner, false);
				d.Clear(Color.FromArgb(0, 0, 0, 0));
				d.DrawFillRect(new Vector3(0, 0, 0), new Vector2(2, 4), GREEN);
				d.EndRenderTo();
				test.check(d.client_size == new Vector2(8, 8), "EndRenderTo 뒤의 크기");
				d.DrawTexture(inner, new Vector3(0, 0, 0), inner.size);
				d.EndRenderTo();
				d.DrawTexture(outer, new Vector3(10, 10, 0.5f), outer.size);
			});
			test.check((at(p, 10, 10) == GREEN) && (at(p, 12, 10) == BLUE) && (at(p, 17, 17) == BLUE) && (at(p, 18, 18) == BLACK), "텍스쳐에 그리기");

			shot(d => {
				UInt16[]	src	= { 0xf800, 0x07e0, 0x001f, 0x8410 };
				gv_texture	t	= d.CreateTexture(src, 2, 2, gv_pixel_format.r5g6b5, true);
				test.check(d.ReadPixels(t).SequenceEqual(src), "r5g6b5 왕복");
				d.BeginRenderTo(t, false);
				d.DrawFillRect(new Vector3(0, 0, 0), new Vector2(2, 2), WHITE);
				d.EndRenderTo();
				test.check(d.ReadPixels(t).All(i => i == 0xffff), "텍스쳐에 덧그리기");
				t.Restore();
				test.check(d.ReadPixels(t).SequenceEqual(src), "Restore");
			});

			p	= shot(d => {
				UInt16[]	mask	= { 0xffff, 0x7fff, 0x7fff, 0xffff };
				d.DrawTexture(d.CreateTexture(mask, 2, 2, gv_pixel_format.a1r5g5b5, false), new Vector3(4, 4, 0.5f), new Vector2(2, 2), unchecked((int)0x80ff0000));
			});
			test.check(near(at(p, 4, 4), 128, 0, 0) && (at(p, 5, 4) == BLACK) && near(at(p, 5, 5), 128, 0, 0), "마스크에 색 입히기");

			// 지도 타일처럼 소수 배율로 나란히 그려도 틈과 겹침이 없다
			p	= shot(d => {
				UInt16[]	w	= Enumerable.Repeat((UInt16)0xffff, 16).ToArray();
				gv_texture	t	= d.CreateTexture(w, 4, 4, gv_pixel_format.r5g6b5, false);
				for(int y=0; y<9; y++)	for(int x=0; x<9; x++)	d.DrawTexture(t, new Vector3(-1.3f + x * 4 * 1.83f, -1.3f + y * 4 * 1.83f, 0.9f), new Vector2(4 * 1.83f, 4 * 1.83f));
			});
			test.check(count(p, WHITE) == W * W, "타일 사이 틈");
		}

		static private void texts()
		{
			// 글자마다 보이는 픽셀이 있고 서로 다른 모양이어야 한다(빈 네모로 나오지 않는지)
			string	seen	= "";
			foreach(char c in "리스본★♂♀·漢"){
				int[]	p	= shot(d => d.DrawText(font_type.normal, c.ToString(), 10, 10, Color.White));
				int		n	= p.Count(i => i != BLACK);
				test.check(n >= ((c == '·')? 1: 8), "글자 " + c + " 픽셀 " + n);
				string	key	= String.Join(",", p.Select((v, i) => (v != BLACK)? i: -1).Where(i => i >= 0));
				test.check(!seen.Contains("[" + key + "]"), "글자 모양 " + c);
				seen	+= "[" + key + "]";
			}
			shot(d => {
				Rectangle	a	= d.MeasureText(font_type.normal, "가", Color.White);
				Rectangle	b	= d.MeasureText(font_type.normal, "가\n가가", Color.White);
				test.check((a.Width > 0) && (b.Width == a.Width * 2) && (b.Height == a.Height * 2), "여러 줄 크기");
				test.check(d.MeasureText(font_type.normal, "A&B", Color.White).Width > d.MeasureText(font_type.normal, "AB", Color.White).Width, "& 도 글자로 센다");
				test.check(d.MeasureText(font_type.normal, "", Color.White).Width == 0, "빈 문자열");
			});
			int[]	r	= shot(d => d.DrawTextR(font_type.normal, "가가", 40, 10, Color.White));
			test.check(r.Select((v, i) => (v != BLACK)? i % W: 0).Max() <= 40, "오른쪽 정렬");

			// 흔히 쓰는 문자열이 많아져도 같은 결과가 나온다(캐시 비우기)
			using(d3d_device d = d3d_device.CreateOffscreen(W, W)){
				int[]	first	= null;
				for(int n=0; n<3; n++){
					d.Clear(Color.Black);
					d.Begin();
					d.DrawText(font_type.normal, "리스본", 5, 5, Color.White);
					int[]	now	= d.Snapshot();
					if(first == null)	first	= now;
					test.check(now.SequenceEqual(first), "글자 캐시 " + n);
					for(int i=0; i<1100; i++)	d.DrawText(font_type.normal, n + "/" + i, 0, 40, Color.White);
					d.End();
				}
			}
		}

		static private void zero_size()
		{
			using(d3d_device d = d3d_device.CreateOffscreen(0, 0)){
				d.Clear(Color.Black);
				d.Begin();
				d3d_sprite_rects	a	= atlas(d, GREEN);
				d.DrawFillRect(new Vector3(0, 0, 0), new Vector2(10, 10), RED);
				d.DrawLineRect(new Vector3(0, 0, 0), new Vector2(-1, -1), RED);
				d.DrawText(font_type.normal, "가", 0, 0, Color.White);
				d.systemfont.Begin();
				d.systemfont.DrawText("123", 0, 0, Color.White);
				d.systemfont.End();
				d.sprites.BeginDrawSprites(a.texture);
				d.sprites.AddDrawSpritesNC(new Vector3(0, 0, 0), a.GetRect(0));
				d.sprites.EndDrawSprites();
				d.DrawTexture(a.texture, new Vector3(0, 0, 0), a.texture.size);
				d.End();
				d.Present();
				test.check(true, "크기 0");
			}
		}
	}
}
