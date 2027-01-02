/*-------------------------------------------------------------------------

 캐릭터 창 (사용자 요청 2026-12-31: "기본 캐릭터 설정창")

 게임에서 읽은 캐릭터가 저절로 쌓이는 명단이다. 이름, 원래 서버, 지금 서버, 국가를 고치고, 넣고 지운다.
 고치면 바로 반영한다. 순서는 바꿀 수 없다(번호가 끝낸 기록의 비트 자리다. char_list)

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Utility;

namespace gvtrademap_cs
{
	public class char_form : Form
	{
		private const int		COL_NO = 0, COL_WHERE = 1, COL_NAME = 2, COL_HOME = 3, COL_SERVER = 4, COL_COUNTRY = 5, COL_DONE = 6;
		private const string	UNKNOWN	= "모름";

		private GvoDatabase		m_db;
		private Action			m_changed;
		private DataGridView	m_view;
		private Button			m_delete;
		private bool			m_is_filling;

		private Timer			m_timer;
		private string			m_shown	= "";		// 화면에 나온 명단. 게임에서 새로 읽었는지 견준다

		// poll: 게임 창 읽기를 한 번 돌린다(이 창이 떠 있는 동안에는 메인 루프가 멈춘다)
		public char_form(GvoDatabase db, Action changed, Action poll)
		{
			m_db			= db;
			m_changed		= changed;
			Text			= "캐릭터 전체 설정";
			Font			= Control.DefaultFont;
			MaximizeBox		= false;
			MinimizeBox		= false;
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;
			AutoScaleMode	= AutoScaleMode.None;

			float	dpi	= Useful.GetSystemDpiRatio();
			int		pad	= (int)(10 * dpi), bw = (int)(90 * dpi), bh = (int)(28 * dpi), w = (int)(640 * dpi), h = (int)(300 * dpi);

			Label	help	= new Label();
			help.AutoSize		= true;
			help.MaximumSize	= new Size(w, 0);
			help.Text			= "게임에서 읽은 캐릭터가 저절로 들어옵니다(최대 " + char_list.MAX.ToString() + "명). 이 창이 떠 있어도 읽습니다.\n서버와 국가는 로그인할 때의 캐릭터 목록이나 게임의 \"서버 정보\" 창을 열면 읽습니다.";
			help.Location		= new Point(pad, pad);
			Controls.Add(help);

			m_view	= new DataGridView();
			m_view.SetBounds(pad, pad * 2 + help.PreferredSize.Height, w, h);
			m_view.AllowUserToAddRows		= false;
			m_view.AllowUserToDeleteRows	= false;
			m_view.AllowUserToResizeRows	= false;
			m_view.AllowUserToOrderColumns	= false;
			m_view.RowHeadersVisible		= false;
			m_view.MultiSelect				= false;
			m_view.SelectionMode			= DataGridViewSelectionMode.FullRowSelect;
			m_view.BackgroundColor			= Color.White;
			m_view.GridColor				= Color.FromArgb(225, 225, 225);
			m_view.AutoSizeColumnsMode		= DataGridViewAutoSizeColumnsMode.Fill;
			m_view.ColumnHeadersHeightSizeMode	= DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
			m_view.ColumnHeadersDefaultCellStyle.WrapMode	= DataGridViewTriState.False;
			m_view.EditMode					= DataGridViewEditMode.EditOnEnter;
			m_view.DefaultCellStyle.SelectionBackColor	= Color.FromArgb(215, 232, 250);
			m_view.DefaultCellStyle.SelectionForeColor	= Color.Black;
			add_text("번호", 52, true);
			add_text("지금", 52, true);
			add_text("이름", 150, false);
			List<string>	servers	= new List<string>(), countries	= new List<string>();
			foreach(GvoWorldInfo.Server s in Enum.GetValues(typeof(GvoWorldInfo.Server))){	if(s != GvoWorldInfo.Server.Unknown)	servers.Add(GvoWorldInfo.GetServerString(s));	}
			countries.Add(UNKNOWN);
			for(GvoWorldInfo.Country c = GvoWorldInfo.Country.England; c <= GvoWorldInfo.Country.Turkey; c++)	countries.Add(GvoWorldInfo.GetCountryString(c));
			add_combo("원래 서버", 100, servers);
			add_combo("지금 서버", 100, servers);
			add_combo("국가", 110, countries);
			add_text("끝낸 것", 70, true);
			m_view.CellValueChanged			+= new DataGridViewCellEventHandler(cell_changed);
			m_view.CurrentCellDirtyStateChanged	+= delegate{
				// 목록에서 고르면 칸을 떠나지 않아도 바로 반영한다
				if((m_view.CurrentCell is DataGridViewComboBoxCell) && m_view.IsCurrentCellDirty)	m_view.CommitEdit(DataGridViewDataErrorContexts.Commit);
			};
			m_view.DataError				+= delegate(object sender, DataGridViewDataErrorEventArgs e){	e.ThrowException	= false;	};
			m_view.SelectionChanged			+= delegate{	update_buttons();	};
			Controls.Add(m_view);
			Useful.SetDoubleBuffered(m_view);

			int		y	= m_view.Bottom + pad;
			Button	add	= add_button("추가", pad, y, bw, bh, AnchorStyles.Left);
			add.Click	+= delegate{
				if(m_db.Chars.List.Count >= char_list.MAX){	MessageBox.Show(this, char_list.MAX.ToString() + "명이 모두 찼습니다. 쓰지 않는 캐릭터를 지우고 넣으세요.", "캐릭터");	return;	}
				char_profile	p	= m_db.Chars.Add("");
				store();
				fill(p);
				m_view.CurrentCell	= m_view.Rows[m_db.Chars.List.IndexOf(p)].Cells[COL_NAME];
				m_view.BeginEdit(true);
			};
			m_delete	= add_button("지우기", pad * 2 + bw, y, bw, bh, AnchorStyles.Left);
			m_delete.Click	+= delegate{
				char_profile	p	= selected();
				if(p == null)	return;
				if(MessageBox.Show(this, p.DisplayName + " 을(를) 지울까요?\n이 캐릭터의 끝낸 기록 " + m_db.GameInfo.CountDone(p.id).ToString("#,0") + "건, 이자일수, 조선, 타이머, 항해 계획도 함께 지워지고 되돌릴 수 없습니다.", "캐릭터 지우기",
									MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)	return;
				if(!m_db.Chars.Remove(p)){
					MessageBox.Show(this, "지금 기록을 파일에 저장하거나 백업하지 못해 지우지 않았습니다.\n다른 프로그램이 temp 폴더의 파일을 쓰고 있는지 보고 다시 하세요.", "캐릭터 지우기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
					return;
				}
				store();
				fill(null);
			};
			Button	close	= add_button("닫기", pad + w - bw, y, bw, bh, AnchorStyles.Right);
			close.DialogResult	= DialogResult.Cancel;
			CancelButton		= close;
			ClientSize			= new Size(w + pad * 2, y + bh + pad);
			fill(m_db.Chars[0]);
			m_help	= help;
			Resize	+= delegate{
				do_layout();
				// 배율이 다른 모니터에 뜰 때는 이 뒤에 WinForms 가 컨트롤을 한 번 더 줄인다. 그것이 끝난 뒤에 다시 놓는다
				if(IsHandleCreated)	BeginInvoke(new MethodInvoker(delegate{	if(!IsDisposed)	do_layout();	}));
			};
			Shown	+= delegate{	do_layout();	};
			// 칸에 나오는 편집 상자는 배율이 다른 모니터에서 글꼴이 한 번 더 줄어든다
			m_view.EditingControlShowing	+= delegate(object sender, DataGridViewEditingControlShowingEventArgs e){	e.CellStyle.Font	= m_view.Font;	e.Control.Font	= m_view.Font;	};
			FormClosing	+= delegate{	m_view.EndEdit();	};
			// 게임에서 읽은 것을 바로 보인다. 손으로 고치는 중에는 건드리지 않는다
			m_timer				= new Timer();
			m_timer.Interval	= 500;
			m_timer.Tick		+= delegate{
				poll();
				ComboBox	box	= m_view.EditingControl as ComboBox;
				if((get_key() == m_shown) || m_view.IsCurrentCellDirty || ((box != null) && box.DroppedDown))	return;
				int	col	= (m_view.CurrentCell != null)? m_view.CurrentCell.ColumnIndex: COL_NAME;
				fill(selected());
				if(m_view.CurrentRow != null)	m_view.CurrentCell	= m_view.CurrentRow.Cells[col];
			};
			m_timer.Start();
			Disposed	+= delegate{	m_timer.Dispose();	};
		}
		// 창의 크기에 맞춰 놓는다. 배율이 다른 모니터에 뜨면 WinForms 의 Anchor 로는 표가 창 밖으로 넘친다(2026-12-31 확인)
		private Label	m_help;
		private void do_layout()
		{
			float	dpi	= Useful.GetLayoutDpiRatio(this);
			int		pad	= (int)(10 * dpi), bw = (int)(90 * dpi), bh = (int)(28 * dpi), w = ClientSize.Width - pad * 2;
			if((m_help == null) || (w < bw * 3))	return;
			m_help.MaximumSize	= new Size(w, 0);
			m_help.Location		= new Point(pad, pad);
			int		top	= pad * 2 + m_help.PreferredSize.Height, y = ClientSize.Height - pad - bh, x = pad;
			m_view.SetBounds(pad, top, w, Math.Max(bh, y - pad - top));
			m_view.ColumnHeadersHeight	= (int)(26 * dpi);
			foreach(DataGridViewRow r in m_view.Rows)	r.Height	= (int)(24 * dpi);
			foreach(Control c in Controls){
				if(!(c is Button))	continue;
				if((AnchorStyles)c.Tag == AnchorStyles.Right)	c.SetBounds(ClientSize.Width - pad - bw, y, bw, bh);
				else{
					c.SetBounds(x, y, bw, bh);
					x	+= bw + pad;
				}
			}
		}
		private void add_text(string head, int weight, bool is_read_only)
		{
			DataGridViewTextBoxColumn	c	= new DataGridViewTextBoxColumn();
			c.HeaderText	= head;
			c.FillWeight	= weight;
			c.ReadOnly		= is_read_only;
			c.SortMode		= DataGridViewColumnSortMode.NotSortable;
			if(is_read_only)	c.DefaultCellStyle.ForeColor	= Color.FromArgb(100, 100, 100);
			else				c.MaxInputLength	= 20;
			m_view.Columns.Add(c);
		}
		private void add_combo(string head, int weight, List<string> items)
		{
			DataGridViewComboBoxColumn	c	= new DataGridViewComboBoxColumn();
			c.HeaderText	= head;
			c.FillWeight	= weight;
			c.FlatStyle		= FlatStyle.Flat;
			c.DisplayStyle	= DataGridViewComboBoxDisplayStyle.ComboBox;
			c.Items.AddRange(items.ToArray());
			m_view.Columns.Add(c);
		}
		private Button add_button(string text, int x, int y, int w, int h, AnchorStyles side)
		{
			Button	b	= new Button();
			b.Text		= text;
			b.SetBounds(x, y, w, h);
			b.Tag		= side;
			Controls.Add(b);
			return b;
		}
		private char_profile selected()
		{
			return (m_view.CurrentRow == null)? null: m_view.CurrentRow.Tag as char_profile;
		}
		private string get_key()
		{
			string	r	= m_db.Chars[0].id.ToString() + "/" + m_db.Chars[1].id.ToString();
			foreach(char_profile p in m_db.Chars.List)	r	+= "\n" + p.id.ToString() + p.name + "/" + p.home.ToString() + "/" + p.server.ToString() + "/" + p.country.ToString();
			return r;
		}
		private void update_buttons()
		{
			char_profile	p	= selected();
			m_delete.Enabled	= (p != null) && (m_db.Chars.SlotOf(p) < 0);
		}
		private void fill(char_profile keep)
		{
			m_is_filling	= true;
			m_shown			= get_key();
			m_view.Rows.Clear();
			foreach(char_profile p in m_db.Chars.List){
				int	slot	= m_db.Chars.SlotOf(p);
				int	i		= m_view.Rows.Add(p.id + 1, (slot >= 0)? (slot + 1).ToString() + "P": "", p.name, GvoWorldInfo.GetServerString(p.home), GvoWorldInfo.GetServerString(p.server),
											(p.country == GvoWorldInfo.Country.Unknown)? UNKNOWN: GvoWorldInfo.GetCountryString(p.country), m_db.GameInfo.CountDone(p.id).ToString("#,0"));
				m_view.Rows[i].Tag	= p;
				if(p == keep)	m_view.CurrentCell	= m_view.Rows[i].Cells[COL_NAME];
			}
			m_is_filling	= false;
			do_layout();
			update_buttons();
		}
		private void cell_changed(object sender, DataGridViewCellEventArgs e)
		{
			if(m_is_filling || (e.RowIndex < 0))	return;
			char_profile	p	= m_view.Rows[e.RowIndex].Tag as char_profile;
			if(p == null)	return;
			string	v	= (Convert.ToString(m_view[e.ColumnIndex, e.RowIndex].Value) ?? "").Trim().Replace("\t", "");
			switch(e.ColumnIndex){
				case COL_NAME:
					if((v != "") && (m_db.Chars.Find(v) != null) && (m_db.Chars.Find(v) != p)){
						m_is_filling	= true;
						m_view[e.ColumnIndex, e.RowIndex].Value	= p.name;
						m_is_filling	= false;
						BeginInvoke((MethodInvoker)delegate{	MessageBox.Show(this, v + " 은(는) 이미 명단에 있습니다.", "캐릭터");	});
						return;
					}
					p.name	= v;
					break;
				case COL_HOME:		p.home		= GvoWorldInfo.GetServerFromString(v);	break;
				case COL_SERVER:	p.server	= GvoWorldInfo.GetServerFromString(v);	break;
				case COL_COUNTRY:	p.country	= (v == UNKNOWN)? GvoWorldInfo.Country.Unknown: GvoWorldInfo.GetCountryFromString(v);	break;
				default:			return;
			}
			store();
		}
		private void store()
		{
			m_shown	= get_key();
			m_db.SaveChars();
			if(m_changed != null)	m_changed();
		}
	}
}
