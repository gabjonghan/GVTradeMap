/*-------------------------------------------------------------------------

 필드·던전 지도 보기
 디자이너 파일 없이 코드로만 만든다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class field_map_form : Form
	{
		private readonly field_maps m_maps;
		private List<field_maps.map> m_list = new List<field_maps.map>();

		private ListBox m_list_box;
		private PictureBox m_picture;
		private Label m_source;

		public field_map_form(field_maps maps)
		{
			m_maps = maps;

			float dpi = Useful.GetSystemDpiRatio();
			this.Text = "필드·던전 지도";
			this.StartPosition = FormStartPosition.Manual;
			this.ShowInTaskbar = false;
			this.MinimizeBox = false;
			this.FormBorderStyle = FormBorderStyle.SizableToolWindow;
			this.ClientSize = new Size((int)(720 * dpi), (int)(470 * dpi));
			this.KeyPreview = true;

			m_source = new Label();
			m_source.Dock = DockStyle.Bottom;
			m_source.Height = (int)(22 * dpi);
			m_source.TextAlign = ContentAlignment.MiddleLeft;

			m_list_box = new ListBox();
			m_list_box.Dock = DockStyle.Left;
			m_list_box.Width = (int)(170 * dpi);
			m_list_box.IntegralHeight = false;
			m_list_box.SelectedIndexChanged += new EventHandler(list_box_SelectedIndexChanged);

			m_picture = new PictureBox();
			m_picture.Dock = DockStyle.Fill;
			m_picture.SizeMode = PictureBoxSizeMode.Zoom;
			m_picture.BackColor = Color.FromArgb(32, 32, 32);

			// Fill 은 먼저 넣어야 나머지가 가장자리를 차지한다
			this.Controls.Add(m_picture);
			this.Controls.Add(m_list_box);
			this.Controls.Add(m_source);

			Useful.SetFontMeiryo(this, def.MEIRYO_POINT);

			this.KeyDown += new KeyEventHandler(form_KeyDown);
			this.FormClosing += new FormClosingEventHandler(form_FormClosing);
		}

		/*-------------------------------------------------------------------------
		 장소의 지도를 보여 준다
		---------------------------------------------------------------------------*/
		public void SetPlace(string place)
		{
			m_list = m_maps.Get(place);
			this.Text = "필드·던전 지도 - " + place;
			m_list_box.BeginUpdate();
			m_list_box.Items.Clear();
			foreach (field_maps.map m in m_list) m_list_box.Items.Add(m.title);
			m_list_box.EndUpdate();
			if (m_list.Count > 0) {
				m_list_box.SelectedIndex = 0;
			} else {
				set_image(null);
				m_source.Text = "";
			}
		}

		private void list_box_SelectedIndexChanged(object sender, EventArgs e)
		{
			int i = m_list_box.SelectedIndex;
			if ((i < 0) || (i >= m_list.Count)) return;
			field_maps.map m = m_list[i];
			Image image = null;
			try {
				// 파일을 잡아 두지 않게 메모리로 읽는다
				using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(m_maps.GetFullName(m)))) {
					using (Image tmp = Image.FromStream(ms)) {
						image = new Bitmap(tmp);
					}
				}
			} catch (Exception ex) {
				Console.WriteLine(ex.ToString());
			}
			set_image(image);
			if (m.source == field_maps.MY_SOURCE) {
				m_source.Text = " 게임 화면에서 저장한 지도 (지도를 펼친 채 걸으면 비치는 배경이 더 걷힙니다. 처음부터 다시 모으려면 temp\\townmaps 의 그림을 지우세요)";
				return;
			}
			string source = (m.source != "") ? "지도 출처: " + m.source + "  /  " : "";
			m_source.Text = " " + source + "대항해시대 조이 (ssjoy.org)";
		}

		private void set_image(Image image)
		{
			Image old = m_picture.Image;
			m_picture.Image = image;
			if (old != null) old.Dispose();
		}

		private void form_KeyDown(object sender, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Escape) this.Hide();
		}

		// 닫지 않고 숨긴다(다시 띄울 때 위치를 유지한다)
		private void form_FormClosing(object sender, FormClosingEventArgs e)
		{
			if (e.CloseReason == CloseReason.UserClosing) {
				e.Cancel = true;
				this.Hide();
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing) set_image(null);
			base.Dispose(disposing);
		}
	}
}
