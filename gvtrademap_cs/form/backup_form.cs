/*-------------------------------------------------------------------------

 기록 내보내기·가져오기 창 (사용자 요청 2026-12-31)
 묶음을 골라 한 파일로 저장하거나, 저장한 파일에서 골라 가져온다(user_backup)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class backup_form : Form
	{
		private CheckBox[]		m_checks;
		private RadioButton		m_merge, m_replace;
		private Button			m_ok;
		private Label			m_note;

		public List<user_backup.part> Selected{
			get{
				List<user_backup.part>	res	= new List<user_backup.part>();
				for(int i=0; i<m_checks.Length; i++){	if(m_checks[i].Checked)	res.Add(user_backup.PARTS[i]);	}
				return res;
			}
		}
		public bool IsMergeDone{	get{	return m_merge.Checked;	}}

		// archive 가 null 이면 내보내기
		public backup_form(string root, user_backup.archive archive)
		{
			bool	is_import	= archive != null;
			Text			= is_import? "기록 가져오기": "기록 내보내기";
			Font			= Control.DefaultFont;
			FormBorderStyle	= FormBorderStyle.FixedDialog;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;
			float	dpi	= Useful.GetSystemDpiRatio();
			int		pad	= (int)(14 * dpi), w	= (int)(470 * dpi), row	= (int)(25 * dpi), y	= pad;

			label(is_import? "가져올 것을 고르세요" + ((archive.date != "")? "  (" + archive.date + "에 내보낸 파일)": ""): "한 파일로 저장할 것을 고르세요", pad, y, w - pad * 2, SystemColors.ControlText);
			y	+= row + (int)(4 * dpi);

			m_merge		= new RadioButton();
			m_replace	= new RadioButton();
			m_checks	= new CheckBox[user_backup.PARTS.Length];
			for(int i=0; i<m_checks.Length; i++){
				user_backup.part	p	= user_backup.PARTS[i];
				int			count	= is_import? archive.Count(p): user_backup.GetFiles(root, p).Count;
				CheckBox	c	= new CheckBox();
				c.Text		= p.name;
				c.SetBounds(pad, y, (int)(165 * dpi), row);
				c.Enabled	= count > 0;
				// 남의 파일이나 다른 PC 의 것을 가져올 때 설정까지 바뀌면 놀란다. 가져오기에서는 끝낸 것만 켜 둔다
				c.Checked	= (count > 0) && (!is_import || (i == 0));
				c.CheckedChanged	+= delegate{	update_state();	};
				Controls.Add(c);
				m_checks[i]	= c;
				label((count > 0)? p.about: is_import? "이 파일에 없음": "아직 없음", pad + (int)(170 * dpi), y, w - pad * 2 - (int)(170 * dpi), SystemColors.GrayText);
				y	+= row;
				if((i > 0) || !is_import)	continue;
				m_merge.Text	= "지금 것에 더하기";
				m_merge.Checked	= true;
				m_merge.SetBounds(pad + (int)(18 * dpi), y, (int)(150 * dpi), row);
				m_replace.Text	= "지금 것을 지우고 바꾸기";
				m_replace.SetBounds(pad + (int)(170 * dpi), y, (int)(200 * dpi), row);
				m_replace.CheckedChanged	+= delegate{	update_state();	};
				Controls.Add(m_merge);
				Controls.Add(m_replace);
				y	+= row;
			}
			y	+= (int)(6 * dpi);
			m_note	= label("", pad, y, w - pad * 2, SystemColors.GrayText);
			m_note.TextAlign	= ContentAlignment.TopLeft;
			m_note.Height	= (int)(36 * dpi);
			y	+= m_note.Height + (int)(6 * dpi);

			int		bw	= (int)(130 * dpi), bh	= (int)(28 * dpi);
			Button	cancel	= new Button();
			cancel.Text			= "취소";
			cancel.DialogResult	= DialogResult.Cancel;
			cancel.SetBounds(w - pad - (int)(80 * dpi), y, (int)(80 * dpi), bh);
			m_ok		= new Button();
			m_ok.Text			= is_import? "가져오기": "파일로 저장…";
			m_ok.DialogResult	= DialogResult.OK;
			m_ok.SetBounds(cancel.Left - bw - (int)(8 * dpi), y, bw, bh);
			Controls.Add(m_ok);
			Controls.Add(cancel);
			AcceptButton	= m_ok;
			CancelButton	= cancel;
			ClientSize		= new Size(w, y + bh + pad);
			m_is_import		= is_import;
			update_state();
		}
		private bool	m_is_import;

		// 끝낸 것을 더하기만 하면 바로 되고, 나머지는 다시 켜야 한다
		public bool NeedRestart{
			get{
				List<user_backup.part>	s	= Selected;
				return (s.Count > 1) || ((s.Count == 1) && (s[0] != user_backup.PARTS[0]));
			}
		}
		private void update_state()
		{
			if(m_ok == null)	return;
			m_merge.Enabled	= m_replace.Enabled	= m_checks[0].Checked;
			m_ok.Enabled	= Selected.Count > 0;
			if(!m_is_import)	m_note.Text	= "디스코드 웹훅 주소와 공유용 ID는 넣지 않습니다. 메모와 지난 항해가 들어 있으니 다른 사람에게 줄 때는 \"끝낸 것\"만 고르세요.";
			else{
				m_note.Text	= NeedRestart? "고른 것은 지금 것을 대신합니다. 프로그램을 다시 켜서 반영하고, 바꾸기 전의 것은 temp\\backup 폴더에 남깁니다.":
								"바꾸기 전의 것은 temp\\backup 폴더에 남깁니다.";
				m_ok.Text	= NeedRestart? "가져오고 다시 켜기": "가져오기";
			}
		}
		private Label label(string text, int x, int y, int w, Color color)
		{
			Label	l	= new Label();
			l.Text		= text;
			l.ForeColor	= color;
			l.TextAlign	= ContentAlignment.MiddleLeft;
			l.SetBounds(x, y, w, (int)(25 * Useful.GetSystemDpiRatio()));
			Controls.Add(l);
			return l;
		}
	}
}
