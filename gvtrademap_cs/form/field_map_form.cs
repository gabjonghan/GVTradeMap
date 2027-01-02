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
		private CheckBox m_show_names;
		private Button m_delete;
		private ToolTip m_tip;
		private List<field_maps.mark> m_marks = new List<field_maps.mark>();
		private int m_hover = -1;
		private string m_place = "";

		public field_map_form(field_maps maps)
		{
			m_maps = maps;

			float dpi = Useful.GetSystemDpiRatio();
			this.Text = "지도";
			this.StartPosition = FormStartPosition.Manual;
			this.ShowInTaskbar = false;
			this.MinimizeBox = false;
			this.FormBorderStyle = FormBorderStyle.SizableToolWindow;
			this.ClientSize = new Size((int)(770 * dpi), (int)(470 * dpi));
			this.KeyPreview = true;

			m_source = new Label();
			m_source.Dock = DockStyle.Fill;
			m_source.AutoEllipsis = true;
			m_source.TextAlign = ContentAlignment.MiddleLeft;

			m_list_box = new ListBox();
			m_list_box.Dock = DockStyle.Left;
			m_list_box.Width = (int)(220 * dpi);
			m_list_box.IntegralHeight = false;
			m_list_box.SelectedIndexChanged += new EventHandler(list_box_SelectedIndexChanged);

			m_picture = new PictureBox();
			m_picture.Dock = DockStyle.Fill;
			m_picture.SizeMode = PictureBoxSizeMode.Zoom;
			m_picture.BackColor = Color.FromArgb(32, 32, 32);

			// Fill 은 먼저 넣어야 나머지가 가장자리를 차지한다
			this.Controls.Add(m_picture);
			this.Controls.Add(m_list_box);
			Panel bottom = new Panel();
			bottom.Dock = DockStyle.Bottom;
			bottom.Height = (int)(28 * dpi);
			m_show_names = new CheckBox();
			m_show_names.Text = "이름";
			m_show_names.Checked = true;
			m_show_names.Dock = DockStyle.Right;
			m_show_names.Width = (int)(56 * dpi);
			m_show_names.CheckedChanged += delegate { m_picture.Invalidate(); };
			m_delete = new Button();
			m_delete.Text = "지도 지우기";
			m_delete.Dock = DockStyle.Right;
			m_delete.Width = (int)(90 * dpi);
			m_delete.Click += delegate { delete_map(); };
			bottom.Controls.Add(m_source);
			bottom.Controls.Add(m_show_names);
			bottom.Controls.Add(m_delete);
			this.Controls.Add(bottom);
			m_tip = new ToolTip();
			m_picture.Paint += new PaintEventHandler(picture_Paint);
			m_picture.Resize += delegate { m_picture.Invalidate(); };
			m_picture.MouseMove += new MouseEventHandler(picture_MouseMove);
			m_picture.MouseLeave += delegate { set_hover(-1, Point.Empty); };

			Useful.SetFontMeiryo(this, def.MEIRYO_POINT);

			this.KeyDown += new KeyEventHandler(form_KeyDown);
			this.FormClosing += new FormClosingEventHandler(form_FormClosing);
		}

		/*-------------------------------------------------------------------------
		 장소의 지도를 보여 준다
		---------------------------------------------------------------------------*/
		public void SetPlace(string place)
		{
			m_place = place;
			m_list = m_maps.Get(place);
			this.Text = "지도 - " + place;
			m_list_box.BeginUpdate();
			m_list_box.Items.Clear();
			foreach (field_maps.map m in m_list) m_list_box.Items.Add(m.title);
			m_list_box.EndUpdate();
			if (m_list.Count > 0) {
				m_list_box.SelectedIndex = 0;
			} else {
				set_image(null);
				set_marks(new List<field_maps.mark>(), false);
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
			set_marks((image == null) ? new List<field_maps.mark>() : m_maps.GetMarks(m), m.source == field_maps.MY_SOURCE);
			if (m.source == field_maps.MY_SOURCE) {
				m_source.Text = " 게임 화면에서 저장한 지도 (펼친 채 걸으면 배경이 더 걷힙니다)";
				return;
			}
			string source = (m.source != "") ? "지도 출처: " + m.source + "  /  " : "";
			m_source.Text = " " + field_maps.GetLegend(m, m_marks) + source + "대항해시대 조이 (ssjoy.org)";
		}

		private void set_marks(List<field_maps.mark> marks, bool is_mine)
		{
			m_marks = marks;
			m_hover = -1;
			m_tip.Hide(m_picture);
			m_delete.Visible = is_mine;
			m_show_names.Visible = marks.Exists(delegate(field_maps.mark k) { return k.is_label; });
			m_picture.Invalidate();
		}
		// 지우기(사용자 요청 2027-01-01). 게임 화면에서 저장한 것만
		private void delete_map()
		{
			int i = m_list_box.SelectedIndex;
			if ((i < 0) || (i >= m_list.Count)) return;
			if (MessageBox.Show(this, "\"" + m_list[i].title + "\" 그림을 지웁니다.\n게임에서 지도를 펼치면 다시 저장됩니다. 지운 그림은 temp\\backup\\townmaps 에 남습니다.", "지도 지우기", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
			try {
				m_maps.Delete(m_list[i]);
			} catch (Exception ex) {
				MessageBox.Show(this, "지우지 못했습니다. 잠시 뒤에 다시 해 보세요.\n" + ex.Message, "지도 지우기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
			SetPlace(m_place);
			if (m_list.Count == 0) this.Hide();
			if (this.Owner != null) this.Owner.Invalidate();
		}

		/*-------------------------------------------------------------------------
		 지도 위의 이름. 그림은 창에 맞춰 늘어나므로 자리도 함께 늘린다
		---------------------------------------------------------------------------*/
		private RectangleF get_image_rect()
		{
			Image b = m_picture.Image;
			if (b == null) return RectangleF.Empty;
			float s = Math.Min((float)m_picture.ClientSize.Width / b.Width, (float)m_picture.ClientSize.Height / b.Height);
			return new RectangleF((m_picture.ClientSize.Width - b.Width * s) / 2, (m_picture.ClientSize.Height - b.Height * s) / 2, b.Width * s, b.Height * s);
		}
		private PointF to_view(Point p)
		{
			RectangleF r = get_image_rect();
			float s = r.Width / m_picture.Image.Width;
			return new PointF(r.X + (p.X + 0.5f) * s, r.Y + (p.Y + 0.5f) * s);
		}
		private void picture_Paint(object sender, PaintEventArgs e)
		{
			if ((m_picture.Image == null) || !m_show_names.Checked || (m_marks.Count == 0)) return;
			RectangleF area = get_image_rect();
			float s = area.Width / m_picture.Image.Width, half = 8 * s;
			List<RectangleF> used = new List<RectangleF>();		// 아이콘과 먼저 놓은 이름
			foreach (field_maps.mark k in m_marks) {
				PointF p = to_view(k.at);
				used.Add(new RectangleF(p.X - half + 2, p.Y - half + 2, half * 2 - 4, half * 2 - 4));
			}
			e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
			using (System.Drawing.Drawing2D.GraphicsPath path = new System.Drawing.Drawing2D.GraphicsPath())
			using (StringFormat f = new StringFormat(StringFormat.GenericTypographic))
			using (Pen edge = new Pen(Color.FromArgb(230, 20, 20, 20), this.Font.Height / 5f)) {
				edge.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;
				float size = this.Font.SizeInPoints * e.Graphics.DpiY / 72;
				foreach (field_maps.mark k in m_marks) {
					if (!k.is_label) continue;
					SizeF z = e.Graphics.MeasureString(k.name, this.Font, 1000, f);
					PointF p = to_view(k.at);
					// 아래, 위, 오른쪽, 왼쪽 가운데 빈 자리. 없으면 마우스를 올렸을 때만 보인다
					foreach (PointF at in new PointF[] { new PointF(p.X - z.Width / 2, p.Y + half), new PointF(p.X - z.Width / 2, p.Y - half - z.Height), new PointF(p.X + half + 1, p.Y - z.Height / 2), new PointF(p.X - half - 1 - z.Width, p.Y - z.Height / 2) }) {
						RectangleF r = new RectangleF(at, z);
						if (!area.Contains(r) || used.Exists(delegate(RectangleF u) { return u.IntersectsWith(r); })) continue;
						used.Add(r);
						path.AddString(k.name, this.Font.FontFamily, (int)this.Font.Style, size, at, f);
						break;
					}
				}
				e.Graphics.DrawPath(edge, path);
				e.Graphics.FillPath(Brushes.White, path);
			}
		}
		private void picture_MouseMove(object sender, MouseEventArgs e)
		{
			int hit = -1;
			if (m_picture.Image != null) {
				float best = 11 * get_image_rect().Width / m_picture.Image.Width;
				for (int i = 0; i < m_marks.Count; i++) {
					PointF p = to_view(m_marks[i].at);
					float d = Math.Max(Math.Abs(p.X - e.X), Math.Abs(p.Y - e.Y));
					if (d < best) { best = d; hit = i; }
				}
			}
			set_hover(hit, e.Location);
		}
		private void set_hover(int i, Point at)
		{
			if (i == m_hover) return;
			m_hover = i;
			if (i < 0) m_tip.Hide(m_picture);
			else m_tip.Show(m_marks[i].name, m_picture, at.X + 14, at.Y + 18);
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
			if (disposing) {
				set_image(null);
				m_tip.Dispose();
			}
			base.Dispose(disposing);
		}
	}
}
