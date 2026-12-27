/*-------------------------------------------------------------------------

 지도 확대, 축소 단추
 오른쪽 아래, 위치 정보 창의 왼쪽에 둔다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System.Drawing;
using System;
using System.Windows.Forms;

using directx;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs {
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	class zoom_window : d3d_windows.window {
		private const float WINDOW_POS_Z = 0.2f;
		private const int BUTTON_SIZE = 24;			// 화면 배율이 100% 일 때의 단추 크기

		private gvtrademap_cs_form m_form;
		private gvt_lib m_lib;
		private info_windows m_info_windows;		// 위치 정보 창의 너비를 얻는다

		private hittest m_zoom_out;
		private hittest m_zoom_in;
		// 장소 표시 중에만 나오는 해제 단추(Esc 나 우클릭 메뉴를 몰라도 끌 수 있게. 사용자 요청 2026-12)
		private spot m_spot;
		private hittest m_cancel_spot;
		private const string CANCEL_SPOT_TEXT = "× 장소 표시 해제";
		// 품목 시세를 지도에 보이는 동안 나오는 단추(누르면 문화권 고르기·끄기 메뉴)
		private hittest m_price = new hittest();

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public zoom_window(gvt_lib lib, gvtrademap_cs_form form, info_windows info, spot _spot)
			: base(lib.device, new Vector2(0, 0), new Vector2(BUTTON_SIZE * 2, BUTTON_SIZE), WINDOW_POS_Z) {
			base.title = "확대 축소 창";
			base.is_draw_header = false;

			m_form = form;
			m_lib = lib;
			m_info_windows = info;
			m_zoom_out = new hittest();
			m_zoom_in = new hittest();
			m_spot = _spot;
			m_cancel_spot = new hittest();
		}

		/*-------------------------------------------------------------------------
		 업데이트
		---------------------------------------------------------------------------*/
		override protected void OnUpdateClient() {
			int size = (int)Math.Round(BUTTON_SIZE * Useful.GetDpiRatio());
			// 해제 단추는 확대·축소 단추의 왼쪽에 붙는다
			int cancel = 0;
			if (m_spot.is_spot) {
				cancel = base.device.MeasureText(font_type.ui, cancel_spot_text, Color.Black).Width + size;
			}
			int price = 0;
			if (m_form.PriceBubbles.IsOn) {
				price = base.device.MeasureText(font_type.ui, m_form.PriceBubbles.ButtonText, Color.Black).Width + size;
			}
			base.client_size = new Vector2(size * 2 + 2 + ((cancel > 0) ? cancel + 6 : 0) + ((price > 0) ? price + 6 : 0), size);

			// 우하단 고정. 위치 정보 창의 왼쪽
			float x = screen_size.X - m_info_windows.position_width - 4 - base.size.X;
			float y = screen_size.Y - base.size.Y - 4;
			if (x < (float)Math.Round(setting_window.BASE_WIDTH * Useful.GetDpiRatio()) + 8) {
				// 창이 좁아 왼쪽 단추 줄과 겹치면 정보 창들의 위에 둔다
				x = screen_size.X - base.size.X - 1;
				y = m_info_windows.stack_top - base.size.Y - 3;
			}
			base.pos = new Vector2(x, y);

			Point offset = transform.ToPoint(base.client_pos);
			int left = ((cancel > 0) ? cancel + 6 : 0) + ((price > 0) ? price + 6 : 0);
			m_price.position = offset;
			m_price.rect = new Rectangle(0, 0, price, (price > 0) ? size : 0);
			m_cancel_spot.position = offset;
			m_cancel_spot.rect = new Rectangle((price > 0) ? price + 6 : 0, 0, cancel, (cancel > 0) ? size : 0);
			m_zoom_out.position = offset;
			m_zoom_out.rect = new Rectangle(left, 0, size, size);
			m_zoom_in.position = offset;
			m_zoom_in.rect = new Rectangle(left + size + 2, 0, size, size);
		}
		private string cancel_spot_text {
			get { return CANCEL_SPOT_TEXT + " (" + m_spot.list.Count.ToString() + " 곳)"; }
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		override protected void OnDrawClient() {
			draw_button(m_zoom_out, false);
			draw_button(m_zoom_in, true);
			if (m_form.PriceBubbles.IsOn && (m_price.rect.Width > 0)) {
				Rectangle rect = m_price.CalcRect();
				Vector3 pos = new Vector3(rect.X, rect.Y, base.z);
				Vector2 size = new Vector2(rect.Width, rect.Height);
				base.device.DrawFillRect(pos, size, Color.FromArgb(255, 255, 255, 245).ToArgb());
				base.device.DrawLineRect(pos, size, Color.FromArgb(255, 215, 110, 20).ToArgb());
				if (m_price.HitTest(base.device.GetClientMousePosition())) base.DrawCurrentButtonBack(pos, size);
				int height = base.device.MeasureText(font_type.ui, "가", Color.Black).Height;
				base.device.DrawTextC(font_type.ui, m_form.PriceBubbles.ButtonText, rect.X + rect.Width / 2, rect.Y + (rect.Height - height) / 2, Color.Black);
			}
			if (m_spot.is_spot && (m_cancel_spot.rect.Width > 0)) {
				// 눈에 띄게 노란 바탕
				Rectangle rect = m_cancel_spot.CalcRect();
				Vector3 pos = new Vector3(rect.X, rect.Y, base.z);
				Vector2 size = new Vector2(rect.Width, rect.Height);
				base.device.DrawFillRect(pos, size, Color.FromArgb(255, 255, 224, 110).ToArgb());
				base.device.DrawLineRect(pos, size, Color.FromArgb(255, 150, 110, 0).ToArgb());
				if (m_cancel_spot.HitTest(base.device.GetClientMousePosition())) base.DrawCurrentButtonBack(pos, size);
				int height = base.device.MeasureText(font_type.ui, "가", Color.Black).Height;
				base.device.DrawTextC(font_type.ui, cancel_spot_text, rect.X + rect.Width / 2, rect.Y + (rect.Height - height) / 2, Color.Black);
			}
		}

		// 기호는 글꼴에 따라 가늘어 잘 보이지 않으므로 사각형으로 그린다
		private void draw_button(hittest ht, bool is_plus) {
			Rectangle rect = ht.CalcRect();
			Vector3 pos = new Vector3(rect.X, rect.Y, base.z);
			Vector2 size = new Vector2(rect.Width, rect.Height);

			base.device.DrawFillRect(pos, size, Color.FromArgb(255, 236, 236, 236).ToArgb());
			base.device.DrawLineRect(pos, size, Color.FromArgb(255, 110, 110, 110).ToArgb());
			if (ht.HitTest(base.device.GetClientMousePosition())) base.DrawCurrentButtonBack(pos, size);

			int length = rect.Width / 2;
			int thick = Math.Max(2, rect.Width / 10);
			int cx = rect.X + rect.Width / 2;
			int cy = rect.Y + rect.Height / 2;
			int color = Color.FromArgb(255, 40, 40, 40).ToArgb();
			base.device.DrawFillRect(new Vector3(cx - length / 2, cy - thick / 2, base.z), new Vector2(length, thick), color);
			if (is_plus) {
				base.device.DrawFillRect(new Vector3(cx - thick / 2, cy - length / 2, base.z), new Vector2(thick, length), color);
			}
		}

		/*-------------------------------------------------------------------------
		 마우스클릭
		 이어서 누르기 쉽게 더블 클릭도 한 번 더 누른 것으로 친다
		---------------------------------------------------------------------------*/
		override protected void OnMouseClikClient(Point pos, MouseButtons button) {
			if ((button & MouseButtons.Left) == 0) return;

			if (m_form.PriceBubbles.IsOn && m_price.HitTest(pos)) m_form.ShowPriceBubbleMenu();
			else if (m_spot.is_spot && m_cancel_spot.HitTest(pos)) m_form.ExecFunction(KeyFunction.cancel_spot);
			else if (m_zoom_in.HitTest(pos)) m_form.ExecFunction(KeyFunction.map_zoom_in);
			else if (m_zoom_out.HitTest(pos)) m_form.ExecFunction(KeyFunction.map_zoom_out);
		}
		override protected void OnMouseDClikClient(Point pos, MouseButtons button) {
			OnMouseClikClient(pos, button);
		}

		/*-------------------------------------------------------------------------
		 툴팁 표시용 문자열을 얻는다
		---------------------------------------------------------------------------*/
		override protected string OnToolTipStringClient(Point pos) {
			if (m_zoom_in.HitTest(pos)) return "지도 확대" + get_assign_shortcut_text(KeyFunction.map_zoom_in) + "\n마우스 휠로도 확대할 수 있습니다";
			if (m_form.PriceBubbles.IsOn && m_price.HitTest(pos)) return "이 품목의 시세를 아는 도시에 말풍선을 붙였습니다.\n누르면 문화권을 고르거나 표시를 끕니다.\n한 번에 " + price_bubbles.MAX.ToString() + "곳까지(새 것부터) 보입니다.";
			if (m_spot.is_spot && m_cancel_spot.HitTest(pos)) return "지도의 장소 표시를 끕니다" + get_assign_shortcut_text(KeyFunction.cancel_spot);
			if (m_zoom_out.HitTest(pos)) return "지도 축소" + get_assign_shortcut_text(KeyFunction.map_zoom_out) + "\n마우스 휠로도 축소할 수 있습니다";
			return null;
		}
		private string get_assign_shortcut_text(KeyFunction function) {
			string shortcut = m_lib.KeyAssignManager.List.GetAssignShortcutText(function);
			if (String.IsNullOrEmpty(shortcut)) return "";

			return "(" + shortcut + ")";
		}
	}
}
