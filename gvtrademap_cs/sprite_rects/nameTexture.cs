/*-------------------------------------------------------------------------

 이름 관련 텍스쳐 작업
 도시, 상륙 지점, 해역의 이름을 텍스쳐에 그려 두고 잘라 쓴다
 늘여 그리면 글자가 흐려지므로, 화면에 나올 크기가 바뀌면 그 크기로 다시 만든다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System.Drawing;

using directx;
using System;
using System.IO;
using System.Drawing.Text;
using System.Collections.Generic;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	public class nameTexture : IDisposable {
		public const string FONT_DIR = "font";
		public const string DEFAULT_FONT_FILE = "NanumGothicExtraBold.ttf";
		public const int DEFAULT_SIZE = 12;		// 글자 높이의 기본값(픽셀)
		public const int MIN_SIZE = 7;
		public const int MAX_SIZE = 72;
		public const int BUILD_MAX_SIZE = 48;	// 이보다 큰 글자는 이 크기로 만들어 늘여 그린다(만드는 시간과 메모리 때문)

		private const int TEXTURE_WIDTH = 2048;
		private const int NAME_SPACE = 2;		// 이웃한 이름이 번지지 않게 두는 간격
		private const int DEFER_MS = 150;		// 지도를 확대, 축소하는 동안 다시 만들기를 미루는 시간

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		private d3d_device m_d3d_device;        //

		private PrivateFontCollection m_private_fonts;	// 글꼴 파일. 끝낼 때까지 가지고 있어야 한다
		private Dictionary<string, string> m_face_names;	// 설정값 → 글꼴 이름

		private Dictionary<string, d3d_sprite_rects.rect> m_nameRect;

		private gv_texture m_cityTexture;
		private gv_texture m_elseTexture;

		// 지금 텍스쳐를 만든 조건
		private string m_font;
		private bool m_bold;
		private int m_size;

		// 다시 만들기를 미루는 중
		private bool m_is_defer;
		private int m_defer_tick;

		private class entry {
			public GvoWorldInfo.Info info;
			public string name;
			public Rectangle rect;
			public gv_font font;
			public int outline;
		}

		// 크기별 글꼴. 만드는 동안에만 쓴다
		private Dictionary<int, gv_font> m_fonts = new Dictionary<int, gv_font>();

		/*-------------------------------------------------------------------------
		 이름의 글자 크기 비율
		 중요한 곳일수록 크게 쓴다: 본거지 > 조합 도시 > 도시 > 보급항, 상륙지 등
		---------------------------------------------------------------------------*/
		static public float GetSizeRatio(GvoWorldInfo.Info i) {
			switch (i.InfoType) {
				case GvoWorldInfo.InfoType.Sea:
					return 0.85f;	// 해역은 본거지·조합 도시보다 조금 작게(사용자 요청 2026-12-27: 해역 이름을 더 작게)
				case GvoWorldInfo.InfoType.City:
				case GvoWorldInfo.InfoType.GuildCity:
					if (draw_infonames.is_capital(i)) return 1;
					if (draw_infonames.is_big_city(i)) return 1;
					if (i.AllianceType == GvoWorldInfo.AllianceType.Unknown) return 0.8f;	// 보급항 등
					return 0.88f;
			}
			return 0.8f;
		}

		public gv_texture cityTexture { get { return m_cityTexture; } }
		public gv_texture elseTexture { get { return m_elseTexture; } }
		public int size { get { return m_size; } }		// 지금 텍스쳐의 글자 높이

		/*-------------------------------------------------------------------------
		 초기화
		---------------------------------------------------------------------------*/
		public nameTexture(d3d_device device) {
			if (device == null) {
				return;
			}

			m_private_fonts = new PrivateFontCollection();
			m_face_names = new Dictionary<string, string>();
			m_nameRect = new Dictionary<string, d3d_sprite_rects.rect>(512);
			m_d3d_device = device;
		}

		/*-------------------------------------------------------------------------
		 설정값이 글꼴 파일 이름인지 얻는다
		 아니면 설치된 글꼴의 이름이다
		---------------------------------------------------------------------------*/
		static public bool IsFontFile(string font) {
			if (String.IsNullOrEmpty(font)) return false;
			string ext = Path.GetExtension(font).ToLowerInvariant();
			return (ext == ".ttf") || (ext == ".otf") || (ext == ".ttc");
		}

		/*-------------------------------------------------------------------------
		 설정값에서 글꼴 이름을 얻는다
		 비어 있으면 기본 글꼴, 파일 이름이면 font 폴더의 그 파일, 그 밖에는 설치된 글꼴 이름
		 파일을 읽지 못하면 기본 글꼴을 쓴다
		---------------------------------------------------------------------------*/
		private string get_face_name(string font) {
			if (font == null) font = "";

			string face;
			if (m_face_names.TryGetValue(font, out face)) return face;

			if ((font != "") && !IsFontFile(font)) {
				face = font;
			} else {
				face = load_font_file((font == "") ? DEFAULT_FONT_FILE : font);
				if ((face == null) && (font != "")) face = get_face_name("");
				if (face == null) face = "";		// Windows 가 고르는 글꼴
			}
			m_face_names[font] = face;
			return face;
		}

		private string load_font_file(string file_name) {
			try {
				string path = Path.Combine(FONT_DIR, Path.GetFileName(file_name));
				m_private_fonts.AddFontFile(path);

				// 파일의 글꼴 이름을 얻는다
				// 같은 글꼴의 보통, 굵은 파일을 차례로 고르면 이름이 늘지 않으므로 파일만 따로 읽어 조사한다
				using (PrivateFontCollection one = new PrivateFontCollection()) {
					one.AddFontFile(path);
					if (one.Families.Length <= 0) return null;
					return one.Families[0].Name;
				}
			} catch {
				return null;
			}
		}

		/*-------------------------------------------------------------------------
		 다시 만들기를 잠시 미룬다
		 지도를 이어서 확대, 축소하는 동안 단계마다 다시 만들면 끊기므로, 멈춘 뒤에 한 번만 만든다
		 그동안은 만들어 둔 텍스쳐를 늘여 그린다
		---------------------------------------------------------------------------*/
		public void DeferBuild() {
			m_is_defer = true;
			m_defer_tick = Environment.TickCount;
		}
		private bool is_defer() {
			return m_is_defer && (unchecked(Environment.TickCount - m_defer_tick) < DEFER_MS);
		}
		// 미루던 시간이 끝났으면 한 번만 true 를 반환한다. 이때 다시 그리게 할 것
		public bool IsDeferEnd() {
			if (!m_is_defer || is_defer()) return false;
			m_is_defer = false;
			return true;
		}
		static public int ClampSize(int size) {
			return Math.Max(MIN_SIZE, Math.Min(MAX_SIZE, size));
		}

		/*-------------------------------------------------------------------------
		 이름을 그려 둔다
		 size 는 글자 높이(픽셀). 조건이 같으면 아무것도 하지 않는다
		 다시 만들었으면 true 를 반환한다. 이때 NameRect 가 모두 바뀐다
		 미루는 중이면 만들지 않으므로, 그릴 때는 size 를 보고 배율을 맞출 것
		---------------------------------------------------------------------------*/
		public bool Build(GvoWorldInfo world, string font, bool bold, int size) {
			if (font == null) font = "";
			size = ClampSize(size);
			if ((m_cityTexture != null) && (font == m_font) && (bold == m_bold) && (size == m_size)) return false;
			if ((m_cityTexture != null) && is_defer()) return false;

			m_font = font;
			m_bold = bold;
			m_size = size;

			// 지도에 합성하는 도중에 불릴 수도 있다
			// 모아 둔 그리기를 끝낸 뒤에 이전 텍스쳐를 버린다
			m_d3d_device.SetDepthTest(false);
			dispose_textures();
			m_nameRect.Clear();

			try {
				Dictionary<GvoWorldInfo.Info, bool> done = new Dictionary<GvoWorldInfo.Info, bool>();
				m_cityTexture = draw_names(done, world.Cities);
				m_elseTexture = draw_names(done, world.Shores, world.NoSeas, world.Seas);
			} finally {
				foreach (gv_font i in m_fonts.Values) i.Dispose();
				m_fonts.Clear();
			}
			m_d3d_device.SetDepthTest(true);
			return true;
		}

		/*-------------------------------------------------------------------------
		 목록의 이름을 텍스쳐 하나에 줄지어 그린다
		---------------------------------------------------------------------------*/
		private gv_font get_font(int size) {
			gv_font font;
			if (!m_fonts.TryGetValue(size, out font)) {
				font = m_d3d_device.CreateFont(get_face_name(m_font), size, m_bold);
				m_fonts.Add(size, font);
			}
			return font;
		}

		private gv_texture draw_names(Dictionary<GvoWorldInfo.Info, bool> done, params hittest_list[] lists) {
			List<entry> entries = new List<entry>();
			int x = 0;
			int y = 0;
			int line_height = 0;

			foreach (hittest_list list in lists) {
				foreach (GvoWorldInfo.Info i in list) {
					// 여러 목록에 들어 있어도 한 번만 그린다
					if (done.ContainsKey(i)) continue;
					done.Add(i, true);

					string name = i.Name;
					if (i.InfoType == GvoWorldInfo.InfoType.GuildCity && i.CityInfo != null && i.CityInfo.HasNameImage == false) {
						i.NameRect = null;
						continue;
					} else if (i.InfoType == GvoWorldInfo.InfoType.GuildCity && i.CityInfo != null) {
						name = i.Name.Substring(0, i.Name.Length - 1);
					}

					// 장소의 등급에 따라 글자 크기를 줄인다
					int size = Math.Max(MIN_SIZE, (int)Math.Round(m_size * GetSizeRatio(i)));
					gv_font font = get_font(size);
					int outline = Math.Max(1, (int)(size / 14f + 0.25f));		// 테두리 두께

					Rectangle rect = font.MeasureText(name);
					rect.Width += outline * 2 + 1;
					rect.Height += outline * 2;
					if (rect.Width > TEXTURE_WIDTH) rect.Width = TEXTURE_WIDTH;

					if (x + rect.Width > TEXTURE_WIDTH) {
						x = 0;
						y += line_height + NAME_SPACE;
						line_height = 0;
					}
					rect.X = x;
					rect.Y = y;
					x += rect.Width + NAME_SPACE;
					line_height = Math.Max(line_height, rect.Height);

					entry e = new entry();
					e.info = i;
					e.name = name;
					e.rect = rect;
					e.font = font;
					e.outline = outline;
					entries.Add(e);
				}
			}

			Vector2 texture_size = new Vector2(TEXTURE_WIDTH, Math.Max(1, y + line_height));
			gv_texture tex = m_d3d_device.CreateRenderTexture((int)texture_size.X, (int)texture_size.Y, true);
			m_d3d_device.BeginRenderTo(tex, false);
			m_d3d_device.Clear(Color.FromArgb(0, 0, 0, 0));

			Vector2 offset = new Vector2(0, 0);
			Color edge = Color.FromArgb(230, Color.White);
			foreach (entry e in entries) {
				int xPos = e.rect.X + e.outline;
				int yPos = e.rect.Y + e.outline;

				// 흰 테두리
				e.font.DrawTextOutline(e.name, xPos, yPos, e.outline, edge);
				e.font.DrawText(e.name, xPos, yPos, get_color(e.info));

				e.info.NameRect = new d3d_sprite_rects.rect(texture_size, offset, e.rect);
				// worldinfos.xml 에 같은 이름이 두 번 있어도 멈추지 않는다
				m_nameRect[e.info.Name] = e.info.NameRect;
			}
			m_d3d_device.EndRenderTo();
			return tex;
		}

		static private Color get_color(GvoWorldInfo.Info i) {
			switch (i.InfoType) {
				case GvoWorldInfo.InfoType.Sea: return Color.RoyalBlue;
				case GvoWorldInfo.InfoType.Shore: return Color.SeaGreen;
				case GvoWorldInfo.InfoType.Shore2: return Color.Navy;
				case GvoWorldInfo.InfoType.OutsideCity: return Color.Chocolate;
				case GvoWorldInfo.InfoType.PF: return Color.SaddleBrown;
			}
			return Color.Black;
		}

		public d3d_sprite_rects.rect getRect(string name) {
			d3d_sprite_rects.rect rectValue;

			if (m_nameRect.TryGetValue(name, out rectValue)) {
				return rectValue;
			} else {
				return null;
			}
		}

		private void dispose_textures() {
			if (m_cityTexture != null) m_cityTexture.Dispose();
			if (m_elseTexture != null) m_elseTexture.Dispose();
			m_cityTexture = null;
			m_elseTexture = null;
		}

		public void Dispose() {
			if (m_nameRect != null) {
				m_nameRect.Clear();
			}
			dispose_textures();
			if (m_private_fonts != null) m_private_fonts.Dispose();
			m_private_fonts = null;
		}
	}
}
