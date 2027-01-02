/*-------------------------------------------------------------------------

 게임에서 읽은 이름·서버·국가가 설정과 다를 때 묻는 창 (사용자 결정 2026-12-31)

 답을 기다리는 동안에도 지도와 화면 읽기가 돌아야 하므로 모달로 띄우지 않고,
 게임을 하는 중에 키 입력을 빼앗지 않게 활성화하지 않는다. 닫으면 "그대로"다.

---------------------------------------------------------------------------*/
using System;
using System.Drawing;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class char_ask_form : Form
	{
		public readonly string		Key;
		private Action<bool>		m_answer;

		protected override bool ShowWithoutActivation{	get{	return true;	}}

		private bool				m_is_choice;		// 둘 가운데 하나를 고른다. 그냥 닫으면 아무 답도 하지 않는다
		public char_ask_form(string key, string text, string yes, Action<bool> answer) : this(key, text, yes, null, answer) {}
		public char_ask_form(string key, string text, string yes, string no_text, Action<bool> answer)
		{
			Key				= key;
			m_answer		= answer;
			m_is_choice		= no_text != null;
			Text			= "캐릭터 확인";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.Manual;

			float	dpi	= Useful.GetSystemDpiRatio();
			int		pad	= (int)(14 * dpi), bw = (int)(100 * dpi), bh = (int)(30 * dpi);
			Label	l	= new Label();
			l.AutoSize		= true;
			l.MaximumSize	= new Size((int)(400 * dpi), 0);
			l.Text			= text;
			l.Location		= new Point(pad, pad);
			Controls.Add(l);
			Size	size	= l.PreferredSize;
			int		right	= pad + Math.Max(size.Width, bw * 2 + pad), y = pad * 2 + size.Height;
			Button	ok		= new Button();
			ok.Text		= yes;
			ok.SetBounds(right - bw * 2 - pad / 2, y, bw, bh);
			ok.Click	+= delegate{	reply(true);	};
			Controls.Add(ok);
			Button	no		= new Button();
			no.Text		= no_text ?? "그대로";
			no.SetBounds(right - bw, y, bw, bh);
			no.Click	+= delegate{	reply(false);	};
			Controls.Add(no);
			ClientSize	= new Size(right + pad, y + bh + pad);
			FormClosing	+= delegate(object sender, FormClosingEventArgs e){	if((e.CloseReason == CloseReason.UserClosing) && !m_is_choice)	reply(false);	};
		}
		// 메인 창의 가운데에 띄운다
		public void ShowOver(Form owner)
		{
			Rectangle	r	= (owner.WindowState == FormWindowState.Minimized)? Screen.PrimaryScreen.WorkingArea: owner.Bounds;
			Location	= new Point(r.X + (r.Width - Width) / 2, r.Y + (r.Height - Height) / 3);
			Show(owner);
		}
		private void reply(bool is_yes)
		{
			if(m_answer == null)	return;
			Action<bool>	a	= m_answer;
			m_answer	= null;
			Hide();
			a(is_yes);
			Close();
		}
	}
}
