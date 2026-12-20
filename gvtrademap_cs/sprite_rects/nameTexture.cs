/*-------------------------------------------------------------------------

 이름 관련 텍스쳐 작업

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System.Drawing;

using directx;
using System;
using System.Reflection;
using System.IO;
using System.Drawing.Text;
using System.Collections.Generic;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	public class nameTexture : IDisposable {
		private const int HEIGHT = 12;
		private const int DEF_WIDTH = 8;

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		private d3d_device m_d3d_device;        // 

		private gv_font m_font;

		private Dictionary<string, d3d_sprite_rects.rect> m_nameRect;

		private GvoWorldInfo m_world;

		private gv_texture m_cityTexture;
		private gv_texture m_elseTexture;

		private Vector2 m_textureSize;
		private Vector2 m_offset;

		private bool m_isInitialized;

		private const int MAX_NAME_WIDTH = 170;
		private const int MAX_NAME_HEIGHT = 16;
		private const int MAX_NAME_LINE = 64;
		
		public gv_texture cityTexture { get { return m_cityTexture; } }
		public gv_texture elseTexture { get { return m_elseTexture; } }
		
		/*-------------------------------------------------------------------------
		 초기화
		---------------------------------------------------------------------------*/
		public nameTexture(d3d_device device) {
			if (device == null) {
				return;
			}

			PrivateFontCollection privateFonts = new PrivateFontCollection();
			//privateFonts.AddFontFile("font/NanumBarunpenB.ttf");
			privateFonts.AddFontFile("font/NanumGothicExtraBold.ttf");
						
			m_nameRect = new Dictionary<string, d3d_sprite_rects.rect>(512);
			
			m_d3d_device = device;

			m_d3d_device.DeviceReset += new System.EventHandler(device_reset);
			
			m_font = m_d3d_device.CreateFont(privateFonts.Families[0].Name, 14);

			m_textureSize = new Vector2(1024, 1024);
			m_offset = new Vector2(0, 0);

			m_isInitialized = false;
		}

		public void init(GvoWorldInfo world) {
			if (m_isInitialized) {
				return;
			} else {
				m_isInitialized = true;
			}

			int index = 0;
			int xIndex = 0;
			int yIndex = 0;
			int xPos = 0;
			int yPos = 0;

			m_world = world;
			
			m_cityTexture = m_d3d_device.CreateRenderTexture(1024, 1024, true);
			m_elseTexture = m_d3d_device.CreateRenderTexture(1024, 1024, true);

			// 지도에 합성하는 도중에 불릴 수도 있다
			m_d3d_device.SetDepthTest(false);
			m_d3d_device.BeginRenderTo(m_cityTexture, false);
			m_d3d_device.ClearTarget(Color.FromArgb(0, 0, 0, 0));
			drawWorlds(ref index, ref xIndex, ref yIndex, ref xPos, ref yPos, m_world.Cities);

			m_d3d_device.EndRenderTo();

			m_d3d_device.BeginRenderTo(m_elseTexture, false);
			m_d3d_device.ClearTarget(Color.FromArgb(0, 0, 0, 0));

			xIndex = 0;
			yIndex = 0;
			xPos = 0;
			yPos = 0;

			drawWorlds(ref index, ref xIndex, ref yIndex, ref xPos, ref yPos, m_world.Shores);

			drawWorlds(ref index, ref xIndex, ref yIndex, ref xPos, ref yPos, m_world.NoSeas);

			drawWorlds(ref index, ref xIndex, ref yIndex, ref xPos, ref yPos, m_world.Seas);

			m_d3d_device.EndRenderTo();
			m_d3d_device.SetDepthTest(true);
		}

		private void drawWorlds(ref int index, ref int xIndex, ref int yIndex, ref int xPos, ref int yPos, hittest_list list) {
			foreach (GvoWorldInfo.Info i in list) {
				String name = i.Name;				
				if (i.InfoType == GvoWorldInfo.InfoType.GuildCity && i.CityInfo != null && i.CityInfo.HasNameImage == false) {
					continue;
				} else if (i.InfoType == GvoWorldInfo.InfoType.GuildCity && i.CityInfo != null) {
					name = i.Name.Substring(0, i.Name.Length - 1);
				}

				Rectangle rect = m_font.MeasureText(name);

				xPos = (xIndex) * MAX_NAME_WIDTH + 1;
				yPos = (yIndex) * 16 + 1;

				Color color = Color.Black;
				if (i.InfoType == GvoWorldInfo.InfoType.Sea) {
					color = Color.RoyalBlue;
				} else if (i.InfoType == GvoWorldInfo.InfoType.Shore) {
					color = Color.SeaGreen;
				} else if (i.InfoType == GvoWorldInfo.InfoType.Shore2) {
					color = Color.Navy;
				} else if (i.InfoType == GvoWorldInfo.InfoType.OutsideCity) {
					color = Color.Chocolate;
				} else if (i.InfoType == GvoWorldInfo.InfoType.PF) {
					color = Color.SaddleBrown;
				}

				m_font.DrawText(name, xPos - 1, yPos - 1, Color.FromArgb(190, Color.White));
				m_font.DrawText(name, xPos - 1, yPos + 1, Color.FromArgb(190, Color.White));
				m_font.DrawText(name, xPos + 1, yPos - 1, Color.FromArgb(190, Color.White));
				m_font.DrawText(name, xPos + 1, yPos + 1, Color.FromArgb(190, Color.White));
				m_font.DrawText(name, xPos - 1, yPos, Color.FromArgb(230, Color.White));
				m_font.DrawText(name, xPos + 1, yPos, Color.FromArgb(230, Color.White));
				m_font.DrawText(name, xPos, yPos - 1, Color.FromArgb(230, Color.White));
				m_font.DrawText(name, xPos, yPos + 1, Color.FromArgb(230, Color.White));
				m_font.DrawText(name, xPos + 0, yPos + 0, color);
				
				rect.X = xPos - 1;
				rect.Y = yPos - 1;

				rect.Width += 3;
				rect.Height += 2;

				Vector2 leftTop = new Vector2(rect.X, rect.Y);
				Vector2 size = new Vector2(rect.Width, rect.Height);
				
				if (i.NameRect != null) {
					if (m_nameRect.ContainsKey(i.Name)) {
						//i.NameRect = new d3d_sprite_rects.rect(m_textureSize, m_offset, rect);
						//m_nameRect.Remove(i.Name);
						//m_nameRect.Add(i.Name, i.NameRect);
					} else {
						i.NameRect = new d3d_sprite_rects.rect(m_textureSize, m_offset, rect);
						m_nameRect.Add(i.Name, i.NameRect);
					}
				} else {
					i.NameRect = new d3d_sprite_rects.rect(m_textureSize, m_offset, rect);
					// worldinfos.xml 에 같은 이름이 두 번 있어도 멈추지 않는다
					m_nameRect[i.Name] = i.NameRect;
				}

				yIndex++;
				if (yIndex >= MAX_NAME_LINE) {
					xIndex++;
					yIndex = 0;
				}
				index++;
			}
		}

		public d3d_sprite_rects.rect getRect(string name) {
			d3d_sprite_rects.rect rectValue;

			if (m_nameRect.TryGetValue(name, out rectValue)) {
				return rectValue;
			} else {
				return null;
			}
		}

		public void device_reset(object sender, System.EventArgs e) {
			if (m_nameRect != null) {
				m_nameRect.Clear();
			}
			if (m_cityTexture != null) m_cityTexture.Dispose();
			if (m_elseTexture != null) m_elseTexture.Dispose();
			m_isInitialized = false;
		}

		public void Dispose() {
			if (m_font != null) m_font.Dispose();
			if (m_nameRect != null) {
				m_nameRect.Clear();
			}
			if (m_cityTexture != null) m_cityTexture.Dispose();
			if (m_elseTexture != null) m_elseTexture.Dispose();
			m_font = null;
		}
	}
}
