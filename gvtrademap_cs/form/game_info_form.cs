/*-------------------------------------------------------------------------

 게임 자료·발견물 관리 창
 왼쪽 나무에서 고르고 오른쪽 목록에서 본다
   발견물     지도에 점으로 나오는 것(침몰선, 낚시, 천문, 발견물, 보물지도, 트레져 헌트 등). 전체 또는 분류별
   퀘스트     도시에서 받는 퀘스트. 전체 또는 계열별
   서고 지도  도시의 서고에서 얻는 지도
   자료       글로 된 자료(부관, 이벤트 등)
   연결       도시 창의 목록에서 더블클릭한 것이 있는 곳(파는 도시, 받는 도시)
 체크 상자는 끝낸 것 표시(지도·도시 창과 같은 값), 더블클릭은 그 자리로 지도를 옮긴다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

using directx;
using gvo_base;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class game_info_form : Form
	{
		private const string	DONE_KIND_QUEST		= "퀘스트";
		private const string	DONE_KIND_LIBRARY	= "서고 지도";
		private static readonly string[] QUEST_SERIES	= new string[]{ "모험", "상인", "해양" };

		// 나무의 마디가 가리키는 것
		private enum node_kind{
			points_all,		// 모든 발견물
			points,			// 발견물의 한 분류(category)
			quests,			// 퀘스트(arg: 계열. "" 는 전부, "그 밖" 은 계열이 없는 것)
			library,		// 서고 지도
			text,			// 글 자료(category)
			linked,			// 연결된 내용
			group,			// 묶음 제목(내용 없음)
		}
		private class node_tag
		{
			public node_kind			kind;
			public game_info.category	c;
			public string				arg	= "";
			public node_tag(node_kind _kind, game_info.category _c, string _arg)
			{
				kind	= _kind;	c	= _c;	arg	= _arg;
			}
		}
		// 목록의 한 줄
		private class row
		{
			public string				name	= "";
			public string				kind	= "";		// 분류
			public string				place	= "";		// 구역, 도시
			public string				text	= "";		// 내용, 좌표
			public bool					is_checkable;
			public game_info.category	c;					// 발견물이면 분류와 점
			public game_info.point		p;
			public string				done_kind;			// 이름으로 끝냄을 기록하는 것(퀘스트, 서고 지도)
			public bool					has_pos;
			public Point				gpos;				// 더블클릭하면 가는 자리
			public string				place_name	= "";	// 더블클릭하면 고르는 장소
			public int					page_id;			// 조이의 페이지 번호
			public ItemDatabaseCustom.Data	item;			// 아이템이면 아이템 DB
		}

		private gvt_lib		m_lib;
		private GvoDatabase	m_db;
		private game_info	m_info;

		private TreeView	m_tree;
		private CheckBox	m_visible;
		private CheckBox	m_hide_done;
		private TextBox		m_find;
		private Label		m_count;
		private ListView	m_points;
		private RichTextBox	m_text;
		private SplitContainer	m_split;		// 왼쪽 목록, 오른쪽 상세 정보
		private RichTextBox	m_detail;
		private ContextMenuStrip	m_menu;

		private bool		m_is_updating;
		private bool		m_is_dclick;
		private string		m_linked_name	= "";
		private List<row>	m_linked_rows	= new List<row>();
		private TreeNode	m_linked_node;
		private List<row>	m_quest_rows;			// 한 번 모아 둔다
		private List<row>	m_library_rows;

		// 장소를 골라 달라는 요청(메인 창이 처리한다)
		public delegate void SelectPlaceHandler(string place_name);
		public SelectPlaceHandler	OnSelectPlace;

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public game_info_form(gvt_lib lib, GvoDatabase db)
		{
			m_lib			= lib;
			m_db			= db;
			m_info			= db.GameInfo;

			Text			= "게임 자료 · 발견물 관리";
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;
			AutoScaleMode	= AutoScaleMode.None;
			float	dpi		= Useful.GetDpiRatio();
			ClientSize		= new Size((int)(1180 * dpi), (int)(600 * dpi));
			MinimumSize		= new Size((int)(520 * dpi), (int)(320 * dpi));

			m_tree				= new TreeView();
			m_tree.Dock			= DockStyle.Left;
			m_tree.Width		= (int)(215 * dpi);
			m_tree.HideSelection	= false;
			m_tree.FullRowSelect	= true;
			m_tree.ShowLines	= false;
			m_tree.AfterSelect	+= new TreeViewEventHandler(tree_AfterSelect);

			FlowLayoutPanel	top	= new FlowLayoutPanel();
			top.Dock			= DockStyle.Top;
			top.AutoSize		= true;
			top.AutoSizeMode	= AutoSizeMode.GrowAndShrink;
			top.WrapContents	= true;

			Label	find_label	= new Label();
			find_label.Text		= "찾기";
			find_label.AutoSize	= true;
			find_label.Margin	= new Padding(4, 8, 0, 0);

			m_find				= new TextBox();
			m_find.Width		= (int)(150 * dpi);
			m_find.TextChanged	+= new EventHandler(find_TextChanged);

			m_hide_done			= new CheckBox();
			m_hide_done.Text	= "끝낸 것 제외";
			m_hide_done.AutoSize	= true;
			m_hide_done.Margin	= new Padding(8, 5, 0, 0);
			m_hide_done.CheckedChanged	+= new EventHandler(find_TextChanged);

			m_visible			= new CheckBox();
			m_visible.Text		= "지도에 표시";
			m_visible.AutoSize	= true;
			m_visible.Margin	= new Padding(8, 5, 0, 0);
			m_visible.CheckedChanged	+= new EventHandler(visible_CheckedChanged);

			Button	reload		= new Button();
			reload.Text			= "다시 읽기";
			reload.AutoSize		= true;
			reload.Click		+= new EventHandler(reload_Click);

			Button	folder		= new Button();
			folder.Text			= "자료 폴더";
			folder.AutoSize		= true;
			folder.Click		+= new EventHandler(folder_Click);

			m_count				= new Label();
			m_count.AutoSize	= true;
			m_count.Margin		= new Padding(8, 8, 0, 0);

			top.Controls.AddRange(new Control[]{ find_label, m_find, m_hide_done, m_visible, reload, folder, m_count });

			m_text				= new RichTextBox();
			m_text.Dock			= DockStyle.Top;
			m_text.ReadOnly		= true;
			m_text.BackColor	= SystemColors.Window;
			m_text.DetectUrls	= true;
			m_text.LinkClicked	+= new LinkClickedEventHandler(text_LinkClicked);

			m_points				= new ListView();
			m_points.Dock			= DockStyle.Fill;
			m_points.View			= View.Details;
			m_points.FullRowSelect	= true;
			m_points.HideSelection	= false;
			m_points.ShowItemToolTips	= true;
			m_points.CheckBoxes		= true;
			m_points.ItemChecked	+= new ItemCheckedEventHandler(points_ItemChecked);
			m_points.ItemCheck		+= new ItemCheckEventHandler(points_ItemCheck);
			m_points.MouseDown		+= new MouseEventHandler(points_MouseDown);
			m_points.DoubleClick	+= new EventHandler(points_DoubleClick);
			m_points.MouseClick		+= new MouseEventHandler(points_MouseClick);
			m_points.SelectedIndexChanged	+= new EventHandler(points_SelectedIndexChanged);
			m_points.Columns.Add("이름 (체크: 끝냄)", (int)(210 * dpi));
			m_points.Columns.Add("분류", (int)(80 * dpi));
			m_points.Columns.Add("장소", (int)(100 * dpi));
			m_points.Columns.Add("내용", (int)(190 * dpi));

			m_menu	= new ContextMenuStrip();

			Panel	right	= new Panel();
			right.Dock		= DockStyle.Fill;
			// Dock 은 나중에 넣은 것부터 자리를 잡는다
			// 목록에서 고른 줄의 자세한 내용(사용자 요청 2026-12: 오른쪽에 칸이 하나 더 열리게)
			m_detail			= new RichTextBox();
			m_detail.Dock		= DockStyle.Fill;
			m_detail.ReadOnly	= true;
			m_detail.BackColor	= SystemColors.Window;
			m_detail.BorderStyle	= BorderStyle.None;
			m_detail.DetectUrls	= true;
			m_detail.LinkClicked	+= new LinkClickedEventHandler(text_LinkClicked);

			m_split				= new SplitContainer();
			m_split.Dock		= DockStyle.Fill;
			m_split.Orientation	= Orientation.Vertical;
			m_split.SplitterWidth	= (int)(5 * dpi);
			m_split.Panel1.Controls.Add(m_points);
			m_split.Panel2.Controls.Add(m_detail);
			m_split.Panel2.Padding	= new Padding((int)(6 * dpi), 0, 0, 0);
			m_split.Panel2Collapsed	= true;

			right.Controls.Add(m_split);
			right.Controls.Add(m_text);
			right.Controls.Add(top);

			Controls.Add(right);
			Controls.Add(m_tree);

			Useful.SetFontMeiryo(this, def.MEIRYO_POINT);
			m_tree.ItemHeight	= (int)(m_tree.Font.GetHeight() * 1.5f);
			update_tree(null);
		}

		/*-------------------------------------------------------------------------
		 닫아도 표시 상태를 유지하도록 숨기기만 한다
		---------------------------------------------------------------------------*/
		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if(e.CloseReason == CloseReason.UserClosing){
				e.Cancel	= true;
				Hide();
			}
			base.OnFormClosing(e);
		}

		/*-------------------------------------------------------------------------
		 나무를 만든다
		 select 는 고를 마디(null 이면 지금 고른 것과 같은 자리)
		---------------------------------------------------------------------------*/
		private void update_tree(node_tag select)
		{
			node_tag	current	= select ?? selected;
			m_is_updating	= true;
			m_tree.BeginUpdate();
			m_tree.Nodes.Clear();

			TreeNode	points	= add_node(m_tree.Nodes, "발견물 (지도의 점) 전체", new node_tag(node_kind.points_all, null, ""));
			foreach(game_info.category c in m_info.categories){
				if(c.points.Count <= 0)	continue;
				add_node(points.Nodes, c.name, new node_tag(node_kind.points, c, ""));
			}
			TreeNode	quests	= add_node(m_tree.Nodes, "퀘스트 전체", new node_tag(node_kind.quests, null, ""));
			foreach(string s in QUEST_SERIES)	add_node(quests.Nodes, s, new node_tag(node_kind.quests, null, s));
			add_node(quests.Nodes, "그 밖 (공통 등)", new node_tag(node_kind.quests, null, "그 밖"));
			add_node(m_tree.Nodes, "서고 지도", new node_tag(node_kind.library, null, ""));

			TreeNode	texts	= add_node(m_tree.Nodes, "자료", new node_tag(node_kind.group, null, ""));
			foreach(game_info.category c in m_info.categories){
				if(c.points.Count > 0)	continue;
				add_node(texts.Nodes, c.name, new node_tag(node_kind.text, c, ""));
			}
			m_linked_node	= add_node(m_tree.Nodes, linked_title, new node_tag(node_kind.linked, null, ""));

			m_tree.ExpandAll();
			m_tree.EndUpdate();
			m_is_updating	= false;

			// 고르던 것을 다시 고른다
			TreeNode	found	= null;
			if(current != null)	found	= find_node(m_tree.Nodes, current);
			m_tree.SelectedNode	= found ?? points;
			if(m_tree.SelectedNode != null)	m_tree.SelectedNode.EnsureVisible();
			update_node_texts();
			update_contents();
		}
		private string linked_title
		{
			get{	return (m_linked_name == "")? "연결 (도시 창에서 더블클릭)": "연결: " + m_linked_name;	}
		}
		static private TreeNode add_node(TreeNodeCollection nodes, string text, node_tag tag)
		{
			TreeNode	n	= new TreeNode(text);
			n.Tag			= tag;
			n.Name			= text;
			nodes.Add(n);
			return n;
		}
		static private TreeNode find_node(TreeNodeCollection nodes, node_tag tag)
		{
			foreach(TreeNode n in nodes){
				node_tag	t	= n.Tag as node_tag;
				if((t != null) && (t.kind == tag.kind) && (t.arg == tag.arg)
					&& (((t.c == null) && (tag.c == null)) || ((t.c != null) && (tag.c != null) && (t.c.name == tag.c.name))))	return n;
				TreeNode	child	= find_node(n.Nodes, tag);
				if(child != null)	return child;
			}
			return null;
		}
		// 발견물 마디에 끝낸 수를 적는다
		private void update_node_texts()
		{
			update_node_texts(m_tree.Nodes);
		}
		private void update_node_texts(TreeNodeCollection nodes)
		{
			foreach(TreeNode n in nodes){
				node_tag	t	= n.Tag as node_tag;
				if(t != null){
					if(t.kind == node_kind.points){
						int	done	= 0;
						foreach(game_info.point p in t.c.points){	if(m_info.IsDone(t.c, p))	done++;	}
						n.Text	= String.Format("{0}  {1}/{2}", t.c.name, done, t.c.points.Count);
					}else if(t.kind == node_kind.points_all){
						int	done	= 0, total	= 0;
						foreach(game_info.category c in m_info.categories){
							foreach(game_info.point p in c.points){	total++;	if(m_info.IsDone(c, p))	done++;	}
						}
						n.Text	= String.Format("발견물 (지도의 점) 전체  {0}/{1}", done, total);
					}else if(t.kind == node_kind.linked){
						n.Text	= linked_title;
					}
				}
				update_node_texts(n.Nodes);
			}
		}

		private node_tag selected
		{
			get{
				if((m_tree == null) || (m_tree.SelectedNode == null))	return null;
				return m_tree.SelectedNode.Tag as node_tag;
			}
		}

		/*-------------------------------------------------------------------------
		 고른 마디의 줄들
		---------------------------------------------------------------------------*/
		private List<row> get_rows(node_tag t)
		{
			List<row>	rows	= new List<row>();
			switch(t.kind){
			case node_kind.points_all:
				foreach(game_info.category c in m_info.categories)	add_point_rows(rows, c);
				break;
			case node_kind.points:
				add_point_rows(rows, t.c);
				break;
			case node_kind.quests:
				if(m_quest_rows == null)	m_quest_rows	= collect_rows(GvoWorldInfo.Info.GroupIndex._14, DONE_KIND_QUEST);
				foreach(row r in m_quest_rows){
					if(t.arg != ""){
						string	series	= "";
						foreach(string s in QUEST_SERIES){
							if((r.kind == s) || (r.text.IndexOf(s + " · ", StringComparison.Ordinal) >= 0)){	series	= s;	break;	}
						}
						if(t.arg == "그 밖"){	if(series != "")	continue;	}
						else if(series != t.arg)	continue;
					}
					rows.Add(r);
				}
				break;
			case node_kind.library:
				if(m_library_rows == null)	m_library_rows	= collect_rows(GvoWorldInfo.Info.GroupIndex._13, DONE_KIND_LIBRARY);
				rows.AddRange(m_library_rows);
				break;
			case node_kind.linked:
				rows.AddRange(m_linked_rows);
				break;
			}
			return rows;
		}
		private void add_point_rows(List<row> rows, game_info.category c)
		{
			foreach(game_info.point p in c.points){
				row	r			= new row();
				r.name			= p.name;
				r.kind			= c.name;
				r.place			= p.group;
				r.text			= p.has_pos? String.Format("{0}, {1}", p.gpos.X, p.gpos.Y): "자리 모름";
				r.is_checkable	= true;
				r.c				= c;
				r.p				= p;
				r.has_pos		= p.has_pos;
				r.gpos			= p.gpos;
				rows.Add(r);
			}
		}
		// 모든 장소의 한 그룹을 이름으로 모은다. 같은 것(이름·내용)은 장소를 이어 적는다
		private List<row> collect_rows(GvoWorldInfo.Info.GroupIndex group, string done_kind)
		{
			List<row>					rows	= new List<row>();
			Dictionary<string, row>		map		= new Dictionary<string, row>();
			foreach(GvoWorldInfo.Info i in m_db.World.World){
				int	count	= i.GetCount(group);
				for(int k=0; k<count; k++){
					GvoWorldInfo.Info.Group.Data	d	= i.GetData(group, k);
					if(d == null)	continue;
					string	key	= d.Name + "\t" + d.Price;
					row		r;
					if(map.TryGetValue(key, out r)){
						r.place	+= ", " + i.Name;
						continue;
					}
					r				= new row();
					r.name			= d.Name;
					r.kind			= d.Kind;
					r.place			= i.Name;
					r.text			= d.Price;
					r.is_checkable	= true;
					r.done_kind		= done_kind;
					r.place_name	= i.Name;
					r.has_pos		= true;
					r.gpos			= new Point(i.position.X * 4, i.position.Y * 4);
					r.page_id		= d.PageId;
					map.Add(key, r);
					rows.Add(r);
				}
			}
			return rows;
		}

		private bool is_done(row r)
		{
			if(r.p != null)			return m_info.IsDone(r.c, r.p);
			if(r.done_kind != null)	return m_info.IsDoneName(r.done_kind, r.name);
			return false;
		}

		/*-------------------------------------------------------------------------
		 고른 마디의 내용을 보여 준다
		---------------------------------------------------------------------------*/
		private void update_contents()
		{
			node_tag	t	= selected;
			if(t == null)	return;

			bool	is_category	= (t.kind == node_kind.points) || (t.kind == node_kind.text);
			bool	is_list		= (t.kind != node_kind.text) && (t.kind != node_kind.group);

			m_is_updating		= true;
			m_visible.Enabled	= (t.kind == node_kind.points) && (t.c.map_count > 0);
			m_visible.Checked	= (t.kind == node_kind.points) && t.c.visible;
			m_is_updating		= false;
			m_find.Enabled		= is_list;
			m_hide_done.Enabled	= is_list && (t.kind != node_kind.linked);
			m_split.Visible		= is_list;

			string	text	= "";
			if(is_category)	text	= t.c.text;
			switch(t.kind){
			case node_kind.points_all:
				text	= "지도에 점으로 나오는 것 전부입니다. 체크하면 끝낸 것으로 표시되고(지도와 도시 창의 \"발견물\" 탭에도 같이 표시), 더블클릭하면 그 자리로 지도를 옮깁니다.";
				break;
			case node_kind.quests:
				text	= "도시에서 받는 퀘스트입니다. 장소 칸은 받는 도시이고, 더블클릭하면 첫 도시로 지도를 옮깁니다. 우클릭으로 조이의 퀘스트 페이지를 엽니다.\n출처: dhoSQL(오프라인 조이) https://github.com/dhosql/dhoSQL";
				break;
			case node_kind.library:
				text	= "도시의 서고에서 얻는 지도입니다. 내용은 필요 스킬 → 목적지 (발견물).\n출처: dhoSQL(오프라인 조이) https://github.com/dhosql/dhoSQL";
				break;
			case node_kind.linked:
				text	= (m_linked_name == "")? "도시 창의 목록에서 교역품·아이템·퀘스트를 더블클릭하면, 그것이 있는 곳(파는 도시, 받는 도시)이 여기에 나옵니다."
											: "\"" + m_linked_name + "\" 이(가) 있는 곳입니다. 더블클릭하면 그 장소로 지도를 옮기고 도시 창에 엽니다. 우클릭으로 조이·인벤 페이지를 엽니다.";
				break;
			case node_kind.group:
				text	= "글로 된 자료입니다. 왼쪽에서 항목을 고르세요.";
				break;
			}
			m_text.Text			= text;
			m_text.Visible		= text != "";
			// 목록이 없는 마디는 설명문이 전체를 쓴다
			m_text.Dock			= is_list? DockStyle.Top: DockStyle.Fill;
			m_text.Height		= (int)((is_category? 90: 48) * Useful.GetDpiRatio());

			update_points();
		}

		/*-------------------------------------------------------------------------
		 목록을 갱신한다
		---------------------------------------------------------------------------*/
		private void update_points()
		{
			node_tag	t	= selected;
			if(t == null)	return;

			string	find	= m_find.Text.Trim();
			bool	hide	= m_hide_done.Checked && m_hide_done.Enabled;
			int		total	= 0, done	= 0, shown	= 0;
			m_is_updating	= true;
			m_points.BeginUpdate();
			m_points.Items.Clear();
			List<ListViewItem>	items	= new List<ListViewItem>();
			foreach(row r in get_rows(t)){
				total++;
				bool	fin	= is_done(r);
				if(fin)	done++;
				if(hide && fin)	continue;
				if((find != "")
					&& (r.name.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0)
					&& (r.place.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0)
					&& (r.kind.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0)
					&& (r.text.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0))	continue;

				ListViewItem	item	= new ListViewItem(r.name);
				item.SubItems.Add(r.kind);
				item.SubItems.Add(r.place);
				item.SubItems.Add(r.text);
				item.Tag				= r;
				item.Checked			= fin;
				if(fin)	item.ForeColor	= Color.Gray;
				item.ToolTipText		= r.name + "\n" + r.kind + ((r.place != "")? "\n" + r.place: "") + ((r.text != "")? "\n" + r.text.Replace(" / ", "\n"): "");
				items.Add(item);
				shown++;
			}
			m_points.Items.AddRange(items.ToArray());
			m_points.EndUpdate();
			m_is_updating	= false;
			update_detail();

			if((t.kind == node_kind.text) || (t.kind == node_kind.group))	m_count.Text	= "";
			else if(t.kind == node_kind.linked)	m_count.Text	= String.Format("{0} 곳", shown);
			else								m_count.Text	= String.Format("{0} 줄 표시 · 끝냄 {1} / {2}", shown, done, total);
		}

		/*-------------------------------------------------------------------------
		 고른 줄의 상세 정보
		 줄을 고르면 오른쪽 칸이 열린다
		---------------------------------------------------------------------------*/
		private void points_SelectedIndexChanged(object sender, EventArgs e)
		{
			if(m_is_updating)	return;
			update_detail();
		}
		private void update_detail()
		{
			row	r	= (m_points.SelectedItems.Count > 0)? m_points.SelectedItems[0].Tag as row: null;
			if(r == null){
				m_detail.Text	= "";
				return;
			}
			if(m_split.Panel2Collapsed){
				m_split.Panel2Collapsed	= false;
				// 처음 열 때 목록과 반씩
				try{	m_split.SplitterDistance	= Math.Max(m_split.Panel1MinSize, m_split.Width * 55 / 100);	}catch{}
			}

			System.Text.StringBuilder	sb	= new System.Text.StringBuilder();
			sb.AppendLine(r.name);
			if(r.kind != "")	sb.AppendLine("분류: " + r.kind);
			if(r.place != "")	sb.AppendLine(((r.done_kind != null)? "받는 곳·얻는 곳: ": "장소: ") + r.place);
			if(r.p != null)		sb.AppendLine(r.has_pos? "좌표: " + r.text: "자리를 모릅니다(지도에 표시되지 않음)");
			else if(r.text != "")	sb.AppendLine(r.text.Replace(" / ", "\n"));

			// 종류에 맞는 것부터 찾는다
			string[]	kinds;
			if(r.done_kind == DONE_KIND_QUEST)			kinds	= new string[]{ game_details.KIND_QUEST };
			else if(r.done_kind == DONE_KIND_LIBRARY)	kinds	= new string[]{ game_details.KIND_MAP };
			else if((r.c != null) && r.c.name.Contains("보물"))	kinds	= new string[]{ game_details.KIND_MAP, game_details.KIND_DISCOVERY };
			else if((r.c != null) && (r.c.name.Contains("퀘스트") || r.c.name.Contains("트레져") || r.c.name.Contains("추구")))
														kinds	= new string[]{ game_details.KIND_QUEST, game_details.KIND_DISCOVERY };
			else if(r.c != null)						kinds	= new string[]{ game_details.KIND_DISCOVERY, game_details.KIND_MAP, game_details.KIND_QUEST };
			else										kinds	= new string[]{ game_details.KIND_QUEST, game_details.KIND_MAP, game_details.KIND_DISCOVERY };
			string	found_kind;
			string	text	= game_details.Find(r.name, kinds, out found_kind);
			if(text != null){
				sb.AppendLine();
				sb.AppendLine("── " + found_kind + " 정보 ──");
				sb.AppendLine(text);
			}
			// 아이템이면 설명
			if(r.item != null){
				sb.AppendLine();
				sb.AppendLine("── 아이템 정보 ──");
				sb.AppendLine(r.item.Type);
				if(r.item.Document != "")	sb.AppendLine(r.item.Document);
				string	extra	= item_extra.Get(r.item.Id, r.item.Name);
				if(!String.IsNullOrEmpty(extra))	sb.AppendLine(extra);
				if(r.item.HasItemPage)	sb.AppendLine("조이에서 보기: " + gvo_def.URL_ITEM + r.item.Id.ToString());
			}
			if((text == null) && (r.item == null) && (r.page_id > 0))	sb.AppendLine("조이에서 보기: " + gvo_def.URL_ITEM + r.page_id.ToString());
			// 장소의 인벤 페이지
			string	place	= (r.place_name != "")? r.place_name: r.place;
			GvoWorldInfo.Info	info	= (place != "")? m_db.World.FindInfo(place): null;
			if((info != null) && (info.UrlIndex >= 0)){
				sb.AppendLine();
				sb.AppendLine(info.Name + " (인벤 지리 DB): " + def.INVEN_AREACITY_URL + info.UrlIndex.ToString());
			}
			if((text == null) && (r.item == null)){
				sb.AppendLine();
				sb.AppendLine("이 항목의 자세한 자료는 없습니다.");
			}
			m_detail.Text	= sb.ToString();
			m_detail.SelectionStart	= 0;
			m_detail.ScrollToCaret();
		}

		private void tree_AfterSelect(object sender, TreeViewEventArgs e)
		{
			if(m_is_updating)	return;
			update_contents();
		}

		private void find_TextChanged(object sender, EventArgs e)
		{
			if(m_is_updating)	return;
			update_points();
		}

		/*-------------------------------------------------------------------------
		 끝냄 표시
		 체크 상자로만 바꾼다(더블클릭으로는 바뀌지 않게 막는다)
		---------------------------------------------------------------------------*/
		private void points_MouseDown(object sender, MouseEventArgs e)
		{
			m_is_dclick	= e.Clicks >= 2;
		}
		private void points_ItemCheck(object sender, ItemCheckEventArgs e)
		{
			if(m_is_updating)	return;
			row	r	= m_points.Items[e.Index].Tag as row;
			if(m_is_dclick || (r == null) || !r.is_checkable)	e.NewValue	= e.CurrentValue;
		}
		private void points_ItemChecked(object sender, ItemCheckedEventArgs e)
		{
			if(m_is_updating)	return;
			row	r	= e.Item.Tag as row;
			if((r == null) || !r.is_checkable)	return;
			if(is_done(r) == e.Item.Checked)	return;
			if(r.p != null)		m_info.SetDone(r.c, r.p, e.Item.Checked);
			else				m_info.SetDoneName(r.done_kind, r.name, e.Item.Checked);
			m_info.SaveDone();
			e.Item.ForeColor	= e.Item.Checked? Color.Gray: m_points.ForeColor;
			update_node_texts();
			m_lib.device.SetMustDrawFlag();
		}

		// 지도·도시 창에서 끝낸 것으로 표시한 것을 목록에 맞춘다
		public void UpdateDone()
		{
			update_node_texts();
			update_points();
		}

		// 표시 메뉴에서 켜고 끈 것을 체크 상자에 맞춘다
		public void UpdateVisible()
		{
			node_tag	t	= selected;
			if((t == null) || (t.kind != node_kind.points))	return;
			m_is_updating		= true;
			m_visible.Checked	= t.c.visible;
			m_is_updating		= false;
		}

		private void visible_CheckedChanged(object sender, EventArgs e)
		{
			if(m_is_updating)	return;
			node_tag	t	= selected;
			if((t == null) || (t.kind != node_kind.points))	return;
			t.c.visible	= m_visible.Checked;
			m_lib.device.SetMustDrawFlag();
		}

		/*-------------------------------------------------------------------------
		 더블클릭한 줄의 자리를 지도 중심으로
		 장소가 있는 줄은 그 장소를 도시 창에 연다
		---------------------------------------------------------------------------*/
		private void points_DoubleClick(object sender, EventArgs e)
		{
			m_is_dclick	= false;
			if(m_points.SelectedItems.Count <= 0)	return;
			row	r	= m_points.SelectedItems[0].Tag as row;
			if(r == null)		return;

			if((r.place_name != "") && (OnSelectPlace != null)){
				OnSelectPlace(r.place_name);
				return;
			}
			if(!r.has_pos)	return;
			// 어디인지 보이도록 함께 표시한다
			if((r.c != null) && !r.c.visible){
				r.c.visible	= true;
				UpdateVisible();
			}
			m_lib.setting.centering_gpos	= r.gpos;
			m_lib.setting.req_centering_gpos.Request();
		}

		/*-------------------------------------------------------------------------
		 우클릭 메뉴: 조이·인벤 페이지
		---------------------------------------------------------------------------*/
		private void points_MouseClick(object sender, MouseEventArgs e)
		{
			if((e.Button & MouseButtons.Right) == 0)	return;
			if(m_points.SelectedItems.Count <= 0)		return;
			row	r	= m_points.SelectedItems[0].Tag as row;
			if(r == null)	return;

			m_menu.Items.Clear();
			if(r.page_id > 0){
				int	id	= r.page_id;
				m_menu.Items.Add("대항해시대 조이에서 열기", null, delegate{	open_url(gvo_def.URL_ITEM + id.ToString());	});
			}
			if((r.item != null) && r.item.HasItemPage){
				ItemDatabaseCustom.Data	item	= r.item;
				m_menu.Items.Add(ItemDatabaseCustom.Data.ItemPageMenuText, null, delegate{	item.OpenItemPage();	});
			}
			// 장소의 인벤 페이지
			string	place	= (r.place_name != "")? r.place_name: r.place;
			GvoWorldInfo.Info	info	= (place != "")? m_db.World.FindInfo(place): null;
			if((info != null) && (info.UrlIndex >= 0)){
				int	code	= info.UrlIndex;
				m_menu.Items.Add("\"" + info.Name + "\" 을(를) 인벤 지리 DB 에서 열기", null, delegate{	open_url(def.INVEN_AREACITY_URL + code.ToString());	});
			}
			if(r.has_pos){
				m_menu.Items.Add("이 자리로 지도 옮기기", null, delegate{	points_DoubleClick(sender, EventArgs.Empty);	});
			}
			string	name	= r.name;
			m_menu.Items.Add("이름 복사", null, delegate{	try{	Clipboard.SetText(name);	}catch{}	});
			if(m_menu.Items.Count > 0)	m_menu.Show(m_points, e.Location);
		}
		static private void open_url(string url)
		{
			try{
				Process.Start(url);
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());
			}
		}

		/*-------------------------------------------------------------------------
		 도시 창에서 더블클릭한 것이 있는 곳을 "연결"에 보인다
		 이름이 같은 것을 모든 장소의 모든 그룹에서 찾는다
		---------------------------------------------------------------------------*/
		public void ShowLinked(string name)
		{
			m_linked_name	= name;
			m_linked_rows.Clear();
			foreach(GvoWorldInfo.Info i in m_db.World.World){
				for(GvoWorldInfo.Info.GroupIndex g=GvoWorldInfo.Info.GroupIndex._0; g<GvoWorldInfo.Info.GroupIndex.max; g++){
					int	count	= i.GetCount(g);
					for(int k=0; k<count; k++){
						GvoWorldInfo.Info.Group.Data	d	= i.GetData(g, k);
						if((d == null) || (d.Name != name))	continue;
						row	r			= new row();
						r.name			= d.Name;
						r.kind			= GvoWorldInfo.Info.GetGroupName(g).Split(' ')[0];
						r.place			= i.Name;
						r.text			= d.Price + ((d.ConditionToolTip != "")? " / " + d.ConditionToolTip.Trim().Replace("\n", " / "): "");
						r.place_name	= i.Name;
						r.has_pos		= true;
						r.gpos			= new Point(i.position.X * 4, i.position.Y * 4);
						r.page_id		= d.PageId;
						r.item			= d.ItemDb;
						m_linked_rows.Add(r);
					}
				}
			}
			// 지도의 점(트레져 헌트, 보물지도 등)에도 같은 이름이 있으면 넣는다
			foreach(game_info.category c in m_info.categories){
				foreach(game_info.point p in c.points){
					if((p.name != name) && !p.name.StartsWith(name + " (") && !p.name.StartsWith(name + " ["))	continue;
					row	r			= new row();
					r.name			= p.name;
					r.kind			= c.name;
					r.place			= p.group;
					r.text			= p.has_pos? String.Format("{0}, {1}", p.gpos.X, p.gpos.Y): "자리 모름";
					r.c				= c;
					r.p				= p;
					r.has_pos		= p.has_pos;
					r.gpos			= p.gpos;
					m_linked_rows.Add(r);
				}
			}
			// 어디에도 없어도 상세 정보는 볼 수 있게 한 줄을 둔다
			if(m_linked_rows.Count <= 0){
				row	r	= new row();
				r.name	= name;
				m_linked_rows.Add(r);
			}
			select_node(new node_tag(node_kind.linked, null, ""));
		}

		/*-------------------------------------------------------------------------
		 도시 창의 발견물 목록에서 더블클릭한 점을 그 분류의 목록에서 골라 보인다
		---------------------------------------------------------------------------*/
		public void ShowLinkedPoint(game_info.category c, game_info.point p)
		{
			m_is_updating	= true;
			m_find.Text		= "";
			m_is_updating	= false;
			select_node(new node_tag(node_kind.points, c, ""));
			foreach(ListViewItem item in m_points.Items){
				row	r	= item.Tag as row;
				if((r == null) || (r.p != p))	continue;
				item.Selected	= true;
				item.Focused	= true;
				item.EnsureVisible();
				break;
			}
		}
		// 화면 검증용: 첫 줄을 고른다(상세 칸이 열린다)
		public void SelectFirstRow()
		{
			if(m_points.Items.Count > 0)	m_points.Items[0].Selected	= true;
		}
		private void select_node(node_tag tag)
		{
			update_node_texts();
			TreeNode	n	= find_node(m_tree.Nodes, tag);
			if(n == null)	return;
			if(m_tree.SelectedNode == n)	update_contents();
			else							m_tree.SelectedNode	= n;
		}

		private void reload_Click(object sender, EventArgs e)
		{
			m_info.Reload();
			m_quest_rows	= null;
			m_library_rows	= null;
			update_tree(null);
			m_lib.device.SetMustDrawFlag();
		}

		private void folder_Click(object sender, EventArgs e)
		{
			open_url(m_info.path);
		}

		private void text_LinkClicked(object sender, LinkClickedEventArgs e)
		{
			open_url(e.LinkText);
		}
	}
}
