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
			search,			// 전체 검색(모든 마디의 줄 + 장소. 찾는 말이 있을 때만 줄이 나온다)
			points_all,		// 모든 발견물
			points,			// 발견물의 한 분류(category)
			quests,			// 퀘스트(arg: 계열. "" 는 전부, "그 밖" 은 계열이 없는 것)
			library,		// 서고 지도
			discoveries,	// 모든 발견물의 이름(arg: 분류. "" 는 전부). 게임의 발견물 목록에서 저절로 체크된다
			dict,			// 백과사전: 아이템 DB 의 한 묶음(arg: 묶음 이름)
			people,			// 사람에게서 얻는 것(arg: [인물] 항목의 종류. s 스킬, h 우대 보고, % 레시피)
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
			public string				discovery	= "";	// 얻는 발견물
			public string				via	= "";			// 퀘스트의 중간 목적지("알렉산드리아 → 바스라")
			public string				title	= "";		// 퀘스트를 끝내면 받는 호칭
			public bool					is_checkable;
			public game_info.category	c;					// 발견물이면 분류와 점
			public game_info.point		p;
			public game_details.discovery	found;			// 발견물 목록의 줄
			public string				done_kind;			// 이름으로 끝냄을 기록하는 것(퀘스트, 서고 지도)
			public bool					has_pos;
			public Point				gpos;				// 더블클릭하면 가는 자리
			public string				place_name	= "";	// 더블클릭하면 고르는 장소
			public int					page_id;			// 조이의 페이지 번호
			public ItemDatabaseCustom.Data	item;			// 아이템이면 아이템 DB
			public bool					is_dict;			// 백과사전의 줄(더블클릭하면 그것이 있는 곳을 "연결"에 보인다)
		}

		private gvt_lib		m_lib;
		private GvoDatabase	m_db;
		private game_info	m_info;

		private TreeView	m_tree;
		private CheckBox	m_visible;
		private CheckBox	m_hide_done;
		private Button		m_who;			// 누구의 끝낸 기록인가(2P 를 쓸 때만 보인다)
		private TextBox		m_find;
		private CheckBox	m_spot_check;			// 목록에 나온 것의 장소를 지도에 밝힌다
		private List<row>	m_search_rows;			// 전체 검색의 줄(처음 쓸 때 모은다)
		private ComboBox	m_kind;					// 분류로 거르기
		private CheckBox	m_with_discovery;		// 발견물이 있는 것만
		private List<row>	m_base_rows	= new List<row>();	// 고른 마디의 줄 전부
		private List<row>	m_shown		= new List<row>();	// 거른 뒤 목록에 나온 줄(목록은 VirtualMode)
		private Label		m_count;
		private ListView	m_points;
		private RichTextBox	m_text;
		private SplitContainer	m_split;		// 왼쪽 목록, 오른쪽 상세 정보
		private RichTextBox	m_detail;
		private ContextMenuStrip	m_menu;

		private bool		m_is_updating;
		private string		m_linked_name	= "";
		private List<row>	m_linked_rows	= new List<row>();
		private ListView	m_places;				// 상세 칸 위: 고른 것이 있는 곳(사용자 결정 2026-12-25: "연결" 마디를 없애고 한 화면에서 펼친다)
		private Label		m_places_label;
		private List<row>	m_place_rows	= new List<row>();
		// 백과사전의 묶음: 이름, 아이템 DB 의 분류들(items.xml 의 type). 맨 끝 묶음은 나머지 전부
		private static readonly string[][]	DICT_GROUPS	= new string[][]{
			new string[]{ "교역품", "식료품", "조미료", "잡화", "의약품", "가축", "주류", "광석", "염료", "공업품", "기호품", "섬유", "직물", "무기류", "총포류", "공예품", "미술품", "향신료", "귀금속", "향료", "보석", "교역품" },
			new string[]{ "장비품", "무기/도구", "머리 장비품", "몸 장비품", "팔 장비품", "다리 장비품", "장신구", "장비품" },
			new string[]{ "선박", "소형범선", "중소형범선", "중형범선", "중대형범선", "대형범선", "중소형갤리", "중형갤리", "중대형갤리", "대형갤리", "선박", "선박 교환권" },
			new string[]{ "선박 부품", "선측포", "선수포", "선미포", "추가장갑", "보조돛", "선수상", "특수장비", "문장" },
			new string[]{ "조선 재료", "선박 소재" },
			new string[]{ "레시피", "레시피" },
			new string[]{ "스킬·테크닉", "모험스킬", "교역스킬", "전투스킬", "언어스킬", "부관스킬", "테크닉", "전용함스킬(선박)", "옵션스킬(선박)", "켐페인스킬(배틀켐페인)" },
			new string[]{ "소비품·그 밖" },
		};
		private Dictionary<string, List<row>>	m_dict_rows;	// 묶음 이름 → 줄
		private List<row>	m_quest_rows;			// 한 번 모아 둔다
		private List<row>	m_library_rows;

		// 장소를 골라 달라는 요청(메인 창이 처리한다)
		public delegate void SelectPlaceHandler(string place_name);
		public SelectPlaceHandler	OnSelectPlace;
		// 항해 계획에 넣어 달라는 요청. 퀘스트·서고 지도면 kind 에 voyage_plan.KIND_*
		public delegate void VoyageQuestHandler(string name, string kind, int id, string places, string dest, bool is_replace);
		public VoyageQuestHandler	OnVoyageQuest;
		public delegate void VoyagePlaceHandler(voyage_place_form.role role, string place, Point gpos);
		public VoyagePlaceHandler	OnVoyagePlace;
		// 해역조사: 그 해역의 필수 지점을 차례대로 항해 계획에 넣는다
		public delegate void VoyageSurveyHandler(string sea, bool is_replace);
		public VoyageSurveyHandler	OnVoyageSurvey;
		public const string	SURVEY_SEA	= "해역조사", SURVEY_LAND	= "육지조사";		// 게임 자료의 분류 이름(tools/make_survey.py)
		private Button		m_title_link;			// 상세 칸 위: 호칭 → 그 호칭을 주는 퀘스트, 퀘스트 → 그 호칭으로 사는 물품(사용자 요청 2026-12-30)
		private Button		m_voyage;				// 상세 칸 위: 고른 퀘스트의 항로 안내

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public game_info_form(gvt_lib lib, GvoDatabase db)
		{
			m_lib			= lib;
			m_db			= db;
			m_info			= db.GameInfo;

			Text			= "백과사전";
			ShowInTaskbar	= false;
			StartPosition	= FormStartPosition.CenterParent;
			AutoScaleMode	= AutoScaleMode.None;
			float	dpi		= Useful.GetSystemDpiRatio();
			ClientSize		= new Size((int)(1180 * dpi), (int)(600 * dpi));
			MinimumSize		= new Size((int)(520 * dpi), (int)(320 * dpi));

			m_tree				= new TreeView();
			Useful.SetDoubleBuffered(m_tree);		// 깜박이지 않게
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
			m_find.KeyDown		+= new KeyEventHandler(find_KeyDown);
			m_spot_check			= new CheckBox();
			m_spot_check.Text		= "장소 표시";
			m_spot_check.AutoSize	= true;
			m_spot_check.CheckedChanged	+= delegate{	if(!m_is_updating)	update_spot();	};

			m_hide_done			= new CheckBox();
			m_hide_done.Text	= "끝낸 것 제외";
			m_hide_done.AutoSize	= true;
			m_hide_done.Margin	= new Padding(8, 5, 0, 0);
			m_hide_done.CheckedChanged	+= new EventHandler(find_TextChanged);

			m_who				= new Button();
			m_who.AutoSize		= true;
			m_who.Margin		= new Padding(8, 0, 0, 0);
			fill_who();
			m_who.Click			+= delegate{	ShowWhoMenu();	};

			// 분류 하나만 고르기(사용자 요청 2026-12: 모험·상인·해양, 밀칙 등을 하나씩)
			m_kind				= new ComboBox();
			m_kind.DropDownStyle	= ComboBoxStyle.DropDownList;
			m_kind.Width		= (int)(120 * dpi);
			m_kind.Margin		= new Padding(8, 2, 0, 0);
			m_kind.SelectedIndexChanged	+= new EventHandler(find_TextChanged);

			m_with_discovery	= new CheckBox();
			m_with_discovery.Text	= "발견물 있는 것만";
			m_with_discovery.AutoSize	= true;
			m_with_discovery.Margin	= new Padding(8, 5, 0, 0);
			m_with_discovery.CheckedChanged	+= new EventHandler(find_TextChanged);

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

			top.Controls.AddRange(new Control[]{ find_label, m_find, m_kind, m_with_discovery, m_who, m_hide_done, m_spot_check, m_visible, reload, folder, m_count });

			m_text				= new RichTextBox();
			m_text.Dock			= DockStyle.Top;
			m_text.ReadOnly		= true;
			m_text.BackColor	= SystemColors.Window;
			m_text.DetectUrls	= true;
			m_text.LinkClicked	+= new LinkClickedEventHandler(text_LinkClicked);

			m_points				= new ListView();
			Useful.SetDoubleBuffered(m_points);		// 깜박이지 않게
			m_points.Dock			= DockStyle.Fill;
			m_points.View			= View.Details;
			m_points.FullRowSelect	= true;
			m_points.HideSelection	= false;
			m_points.ShowItemToolTips	= true;
			m_points.CheckBoxes		= true;
			// 수천 줄을 넣으면 느려서 VirtualMode 로 쓴다(사용자 요청 2026-12: 필터가 느리다)
			// VirtualMode 에서는 체크 상자를 직접 처리해야 한다(points_MouseDown, points_KeyDown)
			m_points.VirtualMode	= true;
			m_points.RetrieveVirtualItem	+= new RetrieveVirtualItemEventHandler(points_RetrieveVirtualItem);
			m_points.KeyDown		+= new KeyEventHandler(points_KeyDown);
			m_points.MouseDown		+= new MouseEventHandler(points_MouseDown);
			m_points.DoubleClick	+= new EventHandler(points_DoubleClick);
			m_points.MouseClick		+= new MouseEventHandler(points_MouseClick);
			m_points.SelectedIndexChanged	+= new EventHandler(points_SelectedIndexChanged);
			m_points.Columns.Add("이름 (체크: 끝냄)", (int)(210 * dpi));
			m_points.Columns.Add("분류", (int)(80 * dpi));
			m_points.Columns.Add("장소", (int)(100 * dpi));
			m_points.Columns.Add("발견물", (int)(110 * dpi));
			m_points.Columns.Add("중간 목적지", (int)(150 * dpi));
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
			// Dock 은 나중에 넣은 것부터 자리를 잡는다: 제목 - 있는 곳 - 설명
			m_places				= new ListView();
			Useful.SetDoubleBuffered(m_places);		// 깜박이지 않게
			m_places.Dock			= DockStyle.Top;
			m_places.Height			= (int)(150 * dpi);
			m_places.View			= View.Details;
			m_places.FullRowSelect	= true;
			m_places.MultiSelect	= false;
			m_places.ShowItemToolTips	= true;
			m_places.Activation		= ItemActivation.OneClick;		// 누르면 그 장소가 열린다(밑줄이 생겨 누를 수 있는 것으로 보인다)
			m_places.Columns.Add("있는 곳", (int)(110 * dpi));
			m_places.Columns.Add("분류", (int)(70 * dpi));
			m_places.Columns.Add("내용", (int)(220 * dpi));
			m_places.ItemActivate	+= new EventHandler(places_ItemActivate);
			m_places.Visible		= false;
			m_places_label			= new Label();
			m_places_label.Dock		= DockStyle.Top;
			m_places_label.AutoSize	= false;
			m_places_label.Height	= (int)(22 * dpi);
			m_places_label.TextAlign	= ContentAlignment.MiddleLeft;
			m_places_label.Visible	= false;
			m_split.Panel2.Controls.Add(m_places);
			m_split.Panel2.Controls.Add(m_places_label);
			m_voyage				= new Button();
			m_voyage.Dock			= DockStyle.Top;
			m_voyage.Height			= (int)(30 * dpi);
			m_voyage.Text			= "이 퀘스트로 항해 계획 만들기";
			m_voyage.Visible		= false;
			m_voyage.Click			+= delegate{
				row	r	= selected_row;
				if(r == null)	return;
				ContextMenuStrip	menu	= new ContextMenuStrip();
				add_voyage_menu(menu, r);
				menu.Show(m_voyage, new Point(0, m_voyage.Height));
			};
			m_split.Panel2.Controls.Add(m_voyage);
			m_title_link			= new Button();
			m_title_link.Dock		= DockStyle.Top;
			m_title_link.Height		= (int)(30 * dpi);
			m_title_link.Visible	= false;
			m_title_link.Click		+= delegate{
				row		r	= selected_row;
				string	t	= (r != null)? get_era_title(r): "";
				if(t == "")	return;
				if(r.done_kind == DONE_KIND_QUEST)	ShowEraGoods(t);
				else								ShowTitleQuests(t);
			};
			m_split.Panel2.Controls.Add(m_title_link);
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
		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			if(!m_tree.Visible)	m_tree.Visible = true;
			if(m_tree.SelectedNode != null)	m_tree.SelectedNode.EnsureVisible();
		}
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

			// 맨 위는 모두 같은 층이다: 발견물, 퀘스트, 서고 지도, 교역품, 장비품, 선박 … 그 아래에 세부 분류
			// (사용자 요청 2026-12-24: 창 이름은 백과사전, 발견물·퀘스트·교역품이 같은 층)
			// 맨 위는 전체 검색(사용자 요청 2026-12-24: 검색 창을 백과사전에 합친다)
			add_node(m_tree.Nodes, "전체 검색", new node_tag(node_kind.search, null, ""));
			// 묶음(사용자 결정 2026-12-26): 발견물 / 트레져 헌트·레거시 / 퀘스트 / 서고 지도 / 메모리얼 앨범 / 교역품 /
			// 아이템 / 선박 / 캐릭터 / 인물 / 세계 / 아파트 / 이벤트. 게임 자료의 분류는 <gameinfo menu> 의 묶음 아래에 놓인다
			TreeNode	points	= add_node(m_tree.Nodes, "발견물", new node_tag(node_kind.points_all, null, ""));
			// 발견물 전체의 이름을 분류(사적, 미술품 …)별로. 게임의 발견물 목록을 열면 저절로 체크된다(사용자 요청 2026-12-31)
			TreeNode		all		= add_node(points.Nodes, "발견물 목록", new node_tag(node_kind.discoveries, null, ""));
			List<string>	kinds	= new List<string>();
			foreach(game_details.discovery d in game_details.GetDiscoveries())	if(!kinds.Contains(d.kind))	kinds.Add(d.kind);
			foreach(string k in kinds)	add_node(all.Nodes, k, new node_tag(node_kind.discoveries, null, k));
			add_menu_categories(points, MENU_DISCOVERY);
			add_menu_categories(add_node(m_tree.Nodes, MENU_HUNT, new node_tag(node_kind.group, null, MENU_HUNT)), MENU_HUNT);
			// 퀘스트의 계열·종류는 위의 분류 상자로 고른다(사용자 요청 2026-12: 왼쪽 나무는 알기 어렵다)
			add_node(m_tree.Nodes, "퀘스트", new node_tag(node_kind.quests, null, ""));
			add_node(m_tree.Nodes, "서고 지도", new node_tag(node_kind.library, null, ""));
			// 메모리얼 앨범은 발견물이 아니라 모으는 목록이므로 퀘스트와 같은 층에 둔다(사용자 요청 2026-12-26)
			foreach(game_info.category c in m_info.categories){
				if(menu_of(c) == MENU_ALBUM)	add_node(m_tree.Nodes, c.name, new node_tag(node_kind.points, c, ""));
			}
			// 백과사전(사용자 요청 2026-12-24): 아이템 DB 전체를 묶음별로, 사람에게서 얻는 것(스킬·우대 보고·레시피)
			// 도시 창의 목록과 서로 오간다(도시 창 더블클릭 → 연결, 여기 더블클릭 → 그것이 있는 곳)
			if(m_dict_rows == null)	m_dict_rows	= collect_dict_rows();
			add_dict_node(m_tree.Nodes, "교역품");
			add_menu_categories(m_tree.Nodes[m_tree.Nodes.Count - 1], MENU_TRADE);
			foreach(string[] m in MENUS){
				TreeNode	node	= add_node(m_tree.Nodes, m[0], new node_tag(node_kind.group, null, m[0]));
				for(int i=1; i<m.Length; i++)	add_dict_node(node.Nodes, m[i]);
				if(m[0] == "인물"){
					add_node(node.Nodes, "스킬 배우는 곳", new node_tag(node_kind.people, null, "s"));
					add_node(node.Nodes, "우대 보고", new node_tag(node_kind.people, null, "h"));
					add_node(node.Nodes, "레시피·물건", new node_tag(node_kind.people, null, "%"));
					add_node(node.Nodes, "해상 NPC", new node_tag(node_kind.people, null, "npc"));
				}
				add_menu_categories(node, m[0]);
			}
			// 묶음이 정해지지 않은 글·참고 표(사용자가 넣은 파일 등)
			TreeNode	texts	= new TreeNode("자료");
			texts.Tag			= new node_tag(node_kind.group, null, MENU_ETC);
			foreach(game_info.category c in m_info.categories){
				if(!is_known_menu(menu_of(c)))	add_category_node(texts, c);
			}
			if(texts.Nodes.Count > 0)	m_tree.Nodes.Add(texts);

			// 가지가 많아 접어 두고, 발견물과 고른 것만 편다
			points.Expand();
			m_tree.EndUpdate();
			m_is_updating	= false;

			// 고르던 것을 다시 고른다
			TreeNode	found	= null;
			if(current != null)	found	= find_node(m_tree.Nodes, current);
			m_tree.SelectedNode	= found ?? points;
			// 창이 뜨기 전에는 부르지 않는다. EnsureVisible 이 나무의 창 핸들을 미리 만드는데, 그렇게 만든 컨트롤은
			// 배율이 다른 모니터에 뜨는 창으로 옮겨질 때 감춰진다(나무 칸이 통째로 사라졌다)
			if((m_tree.SelectedNode != null) && this.IsHandleCreated && this.Visible)	m_tree.SelectedNode.EnsureVisible();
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
					if((t.kind == node_kind.points) && !t.c.is_check){
						n.Text	= String.Format("{0}  {1}", t.c.name, t.c.points.Count);
					}else if((t.kind == node_kind.points) && is_album(t.c)){
						// 메모리얼 앨범은 다 채운 앨범의 수만 적는다(수집품의 수는 목록 위에 함께 나온다)
						int	done, total;
						count_albums(t.c, out done, out total);
						n.Text	= String.Format("{0}  {1}/{2}", t.c.name, done, total);
					}else if(t.kind == node_kind.points){
						int	done	= 0;
						foreach(game_info.point p in t.c.points){	if(m_info.IsDone(t.c, p))	done++;	}
						n.Text	= String.Format("{0}  {1}/{2}", t.c.name, done, t.c.points.Count);
					}else if(t.kind == node_kind.points_all){
						int	done	= 0, total	= 0;
						foreach(game_info.category c in m_info.categories){
							if(!is_discovery(c))	continue;
							foreach(game_info.point p in c.points){	total++;	if(m_info.IsDone(c, p))	done++;	}
						}
						n.Text	= String.Format("발견물  {0}/{1}", done, total);
					}else if(t.kind == node_kind.discoveries){
						int	done	= 0, total	= 0;
						foreach(game_details.discovery d in game_details.GetDiscoveries()){
							if((t.arg != "") && (d.kind != t.arg))	continue;
							total++;
							if(m_info.IsDoneName(game_details.KIND_DISCOVERY, d.key))	done++;
						}
						n.Text	= String.Format("{0}  {1}/{2}", (t.arg != "")? t.arg: "발견물 목록", done, total);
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
			case node_kind.search:
				if(m_search_rows == null){
					// 장소, 발견물, 퀘스트, 서고 지도, 아이템, 인물에게서 얻는 것
					m_search_rows	= new List<row>();
					foreach(GvoWorldInfo.Info i in m_db.World.World){
						row	r			= new row();
						r.name			= i.Name;
						r.kind			= i.InfoTypeStr;
						r.place			= i.Name;
						r.place_name	= i.Name;
						string	lang	= ((i.Lang1 ?? "") + " " + (i.Lang2 ?? "")).Trim();
						r.text			= (i.CityInfo != null)? (i.CulturalSphereStr + ((lang != "")? " · " + lang: "")): "";
						m_search_rows.Add(r);
					}
					m_search_rows.AddRange(get_rows(new node_tag(node_kind.points_all, null, "")));
					foreach(game_info.category c in m_info.categories){	if((c.points.Count > 0) && !is_discovery(c))	add_point_rows(m_search_rows, c);	}	// 앨범, 트레져 헌트·레거시, 참고 표
					m_search_rows.AddRange(get_rows(new node_tag(node_kind.discoveries, null, "")));
					m_search_rows.AddRange(get_rows(new node_tag(node_kind.quests, null, "")));
					m_search_rows.AddRange(get_rows(new node_tag(node_kind.library, null, "")));
					if(m_dict_rows == null)	m_dict_rows	= collect_dict_rows();
					foreach(string[] g in DICT_GROUPS)	m_search_rows.AddRange(m_dict_rows[g[0]]);
					foreach(string o in new string[]{ "s", "h", "%", "npc" })	m_search_rows.AddRange(collect_people_rows(o));
				}
				rows.AddRange(m_search_rows);
				break;
			case node_kind.points_all:
				foreach(game_info.category c in m_info.categories){	if(is_discovery(c))	add_point_rows(rows, c);	}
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
			case node_kind.discoveries:
				foreach(game_details.discovery d in game_details.GetDiscoveries()){
					if((t.arg != "") && (d.kind != t.arg))	continue;
					row			r		= new row();
					string[]	lines	= d.text.Split('\n');
					r.name			= d.key;
					r.kind			= d.kind;
					r.done_kind		= game_details.KIND_DISCOVERY;
					r.is_checkable	= true;
					r.found			= d;
					int	star	= lines[0].IndexOf('★');
					r.text		= (star < 0)? "": lines[0].Substring(star);
					foreach(string line in lines){
						if(line.StartsWith("[", StringComparison.Ordinal))	break;
						if(line.StartsWith("얻는 곳: ", StringComparison.Ordinal))		r.place	= line.Substring(6);
						if(line.StartsWith("발견 방법: ", StringComparison.Ordinal))	r.text	+= " / " + line.Substring(7);
					}
					rows.Add(r);
				}
				break;
			case node_kind.library:
				if(m_library_rows == null)	m_library_rows	= collect_rows(GvoWorldInfo.Info.GroupIndex._13, DONE_KIND_LIBRARY);
				rows.AddRange(m_library_rows);
				break;
			case node_kind.people:
				rows.AddRange(collect_people_rows(t.arg));
				break;
			case node_kind.dict:
				if(m_dict_rows == null)	m_dict_rows	= collect_dict_rows();
				{
					// arg: "묶음" 또는 "묶음<탭>분류"
					string[]	arg	= t.arg.Split('\t');
					if(!m_dict_rows.ContainsKey(arg[0]))	break;
					foreach(row r in m_dict_rows[arg[0]]){
						if((arg.Length < 2) || (r.kind == arg[1]))	rows.Add(r);
					}
				}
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
				r.place			= (!c.is_check && (p.group == c.name))? "": p.group;		// 구역을 나누지 않은 참고 표는 분류 이름이 되풀이될 뿐이다
				r.text			= p.has_pos? ((p.note != "")? p.note + "   ": "") + String.Format("{0}, {1}", p.gpos.X, p.gpos.Y): ((p.note != "")? p.note: (c.is_check? "자리 모름": ""));
				r.is_checkable	= c.is_check;
				r.c				= c;
				r.p				= p;
				r.has_pos		= p.has_pos;
				r.gpos			= p.gpos;
				r.discovery		= get_discovery(r);
				if((c.name == SURVEY_LAND) && (m_db.World.FindInfo(p.name) != null))	r.place_name	= p.name;		// 필드의 이름이 곧 장소다
				if(p.g.is_album){
					// 메모리얼 앨범: 구역은 장소가 아니라 앨범(콜렉션) 이름이다. 분류 칸에 앨범 이름을,
					// 장소 칸에는 완성 보상을 주는 사람이 있는 곳을 적는다(사용자 요청 2026-12-26)
					r.kind		= p.group;
					r.place		= p.g.place;
					if((p.g.place != "") && (m_db.World.FindInfo(p.g.place) != null))	r.place_name	= p.g.place;
					r.page_id	= p.g.id;
					r.text		= "보상: " + p.g.reward + ((p.g.npc != "")? " (" + p.g.npc + ")": "") + ((p.note != "")? " / 얻는 곳: " + p.note: "");
				}
				rows.Add(r);
			}
		}
		// 백과사전: 아이템 DB 의 모든 항목을 묶음별로. 장소 칸은 그것을 파는 곳
		private Dictionary<string, List<row>> collect_dict_rows()
		{
			// 이름 → 파는 곳
			Dictionary<string, List<string>>	places	= new Dictionary<string, List<string>>();
			foreach(GvoWorldInfo.Info i in m_db.World.World){
				for(GvoWorldInfo.Info.GroupIndex g=GvoWorldInfo.Info.GroupIndex._0; g<=GvoWorldInfo.Info.GroupIndex._10; g++){
					if((g == GvoWorldInfo.Info.GroupIndex._3) || (g == GvoWorldInfo.Info.GroupIndex._5))	continue;	// 인물, 조선공
					int	count	= i.GetCount(g);
					for(int k=0; k<count; k++){
						GvoWorldInfo.Info.Group.Data	d	= i.GetData(g, k);
						if(d == null)	continue;
						// 판매 목록의 이름과 아이템 DB 의 이름은 괄호·성별 기호가 다를 수 있다. 찾은 아이템의 이름으로 모은다
						string			key		= (d.ItemDb != null)? d.ItemDb.Name: d.Name;
						List<string>	list;
						if(!places.TryGetValue(key, out list)){
							list	= new List<string>();
							places.Add(key, list);
						}
						if(!list.Contains(i.Name))	list.Add(i.Name);
					}
				}
			}
			Dictionary<string, string>		group_of	= new Dictionary<string, string>();
			Dictionary<string, List<row>>	result		= new Dictionary<string, List<row>>();
			string	rest	= DICT_GROUPS[DICT_GROUPS.Length - 1][0];
			foreach(string[] g in DICT_GROUPS){
				result.Add(g[0], new List<row>());
				for(int k=1; k<g.Length; k++)	group_of[g[k]]	= g[0];
			}
			foreach(ItemDatabaseCustom.Data d in m_db.ItemDatabase){
				string	group;
				if(!group_of.TryGetValue(d.Type, out group))	group	= rest;
				row	r		= new row();
				r.name		= d.Name;
				r.kind		= d.Type;
				List<string>	list;
				if(places.TryGetValue(d.Name, out list))	r.place	= String.Join(", ", list.ToArray());
				r.text		= d.Document.Replace("\r", "").Replace("\n", " ");
				if(r.text.Length > 80)	r.text	= r.text.Substring(0, 80) + "…";
				r.item		= d;
				r.is_dict	= true;
				result[group].Add(r);
			}
			foreach(List<row> rows in result.Values){
				rows.Sort(delegate(row a, row b){
					int	cmp	= String.CompareOrdinal(a.kind, b.kind);
					return (cmp != 0)? cmp: String.CompareOrdinal(a.name, b.name);
				});
			}
			return result;
		}
		// 사람에게서 얻는 것을 모든 장소에서 모은다. 분류 칸은 사람, 장소 칸은 도시
		private List<row> collect_people_rows(string option)
		{
			List<row>	rows	= new List<row>();
			foreach(GvoWorldInfo.Info i in m_db.World.World){
				int	count	= i.GetCount(GvoWorldInfo.Info.GroupIndex._3);
				for(int k=0; k<count; k++){
					GvoWorldInfo.Info.Group.Data	d	= i.GetData(GvoWorldInfo.Info.GroupIndex._3, k);
					if(d == null)	continue;
					// "npc" 는 해역의 해상 NPC(분류 칸은 "해상 NPC", 내용 칸은 함대 수)
					bool	is_npc	= option == "npc";
					if(is_npc? !d.IsSeaNpc: (d.Option != option))	continue;
					row	r			= new row();
					r.name			= d.Name;
					r.kind			= is_npc? GvoWorldInfo.Info.Group.Data.SEA_NPC_KIND: d.Price;
					r.place			= i.Name;
					r.text			= is_npc? d.Price: GvoWorldInfo.Info.Group.Data.GetPersonKind(option);
					r.place_name	= i.Name;
					r.has_pos		= true;
					r.gpos			= new Point(i.position.X * 4, i.position.Y * 4);
					r.item			= d.ItemDb;
					rows.Add(r);
				}
			}
			rows.Sort(delegate(row a, row b){
				int	cmp	= String.CompareOrdinal(a.name, b.name);
				return (cmp != 0)? cmp: String.CompareOrdinal(a.place, b.place);
			});
			return rows;
		}
		// 앨범(구역)의 수와, 항목을 모두 끝낸 앨범의 수
		private void count_albums(game_info.category c, out int done, out int total)
		{
			Dictionary<game_info.group_info, bool>	full	= new Dictionary<game_info.group_info, bool>();
			foreach(game_info.point p in c.points){
				bool	fin	= m_info.IsDone(c, p);
				bool	old;
				if(!full.TryGetValue(p.g, out old))	full.Add(p.g, fin);
				else if(old && !fin)				full[p.g]	= false;
			}
			total	= full.Count;
			done	= 0;
			foreach(bool f in full.Values){	if(f)	done++;	}
		}
		// 메모리얼 앨범: 발견물 묶음에 넣지 않고 맨 위 층에 따로 둔다
		static private bool is_album(game_info.category c)
		{
			return c.name.Contains("메모리얼");
		}
		// 백과사전의 묶음. 맨 위 마디의 이름이고 게임 자료 파일의 <gameinfo menu> 와 같은 글자다
		private const string	MENU_DISCOVERY	= "발견물";
		private const string	MENU_HUNT		= "트레져 헌트·레거시";
		private const string	MENU_ALBUM		= "앨범";		// 맨 위에 분류 이름 그대로 놓인다
		private const string	MENU_ETC		= "자료";
		private const string	MENU_TRADE		= "교역품";		// 아이템 묶음 "교역품" 아래(희귀 교역품)
		// 묶음 이름, 그 아래에 놓는 아이템 DB 묶음(DICT_GROUPS 의 이름)
		private static readonly string[][]	MENUS	= new string[][]{
			new string[]{ "아이템", "장비품", "소비품·그 밖", "레시피" },
			new string[]{ "선박", "선박", "선박 부품", "조선 재료" },
			new string[]{ "캐릭터", "스킬·테크닉" },
			new string[]{ "인물" },
			new string[]{ "세계" },
			new string[]{ "아파트" },
			new string[]{ "이벤트" },
		};
		static private string menu_of(game_info.category c)
		{
			if(c.menu != "")	return c.menu;
			if(c.is_check && (c.points.Count > 0))	return is_album(c)? MENU_ALBUM: MENU_DISCOVERY;
			return MENU_ETC;
		}
		static private bool is_known_menu(string menu)
		{
			if((menu == MENU_DISCOVERY) || (menu == MENU_HUNT) || (menu == MENU_ALBUM) || (menu == MENU_TRADE))	return true;
			foreach(string[] m in MENUS){	if(m[0] == menu)	return true;	}
			return false;
		}
		// 일반 발견물인가("발견물" 마디의 전체 목록과 개수에 드는 분류)
		static private bool is_discovery(game_info.category c)
		{
			return c.is_check && (c.points.Count > 0) && (menu_of(c) == MENU_DISCOVERY);
		}
		// 분류 하나의 마디: 줄이 있으면 목록, 없으면 글
		static private void add_category_node(TreeNode parent, game_info.category c)
		{
			add_node(parent.Nodes, c.name, new node_tag((c.points.Count > 0)? node_kind.points: node_kind.text, c, ""));
		}
		private void add_menu_categories(TreeNode parent, string menu)
		{
			foreach(game_info.category c in m_info.categories){
				if(menu_of(c) == menu)	add_category_node(parent, c);
			}
		}
		// 아이템 DB 의 묶음 하나. 아래에 분류(항목이 있는 것만. 하나뿐이면 두지 않는다)
		private void add_dict_node(TreeNodeCollection nodes, string group)
		{
			TreeNode	node	= add_node(nodes, group, new node_tag(node_kind.dict, null, group));
			List<string>	types	= new List<string>();
			foreach(row r in m_dict_rows[group]){
				if(!types.Contains(r.kind))	types.Add(r.kind);
			}
			if(types.Count <= 1)	return;
			foreach(string type in types)	add_node(node.Nodes, type, new node_tag(node_kind.dict, null, group + "\t" + type));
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
					r.discovery		= get_discovery(r);
					r.via			= d.Via;
					r.title			= d.Title;
					map.Add(key, r);
					rows.Add(r);
				}
			}
			return rows;
		}

		// 얻는 발견물의 이름. 퀘스트는 "발견물: 이름", 서고 지도는 끝의 "(이름)", 트레져 헌트·추구의 점은 이름 끝의 "발견물: 이름"
		private static string get_discovery(row r)
		{
			const string	key	= "발견물: ";
			foreach(string src in new string[]{ r.text, r.name }){
				int	i	= src.IndexOf(key, StringComparison.Ordinal);
				if(i < 0)	continue;
				string	str	= src.Substring(i + key.Length);
				int		j	= str.IndexOf(" / ", StringComparison.Ordinal);
				return ((j >= 0)? str.Substring(0, j): str).Trim();
			}
			if(r.done_kind == DONE_KIND_LIBRARY){
				string	str	= r.text.TrimEnd();
				int		i	= str.LastIndexOf('(');
				if(str.EndsWith(")") && (i >= 0))	return str.Substring(i + 1, str.Length - i - 2);
			}
			return "";
		}

		private row selected_row{
			get{
				if(m_points.SelectedIndices.Count <= 0)	return null;
				int	index	= m_points.SelectedIndices[0];
				return ((index >= 0) && (index < m_shown.Count))? m_shown[index]: null;
			}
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
			m_last_node	= (m_tree != null)? m_tree.SelectedNode: null;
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

			// 분류 고르기: 이 마디에 있는 분류를 많은 순으로
			m_base_rows	= get_rows(t);
			Dictionary<string, int>	kinds	= new Dictionary<string, int>();
			bool	has_discovery	= false;
			foreach(row r in m_base_rows){
				int	n;
				kinds.TryGetValue(r.kind, out n);
				kinds[r.kind]	= n + 1;
				if(r.discovery != "")	has_discovery	= true;
			}
			List<string>	names	= new List<string>(kinds.Keys);
			names.Sort(delegate(string a, string b){
				int	cmp	= kinds[b].CompareTo(kinds[a]);
				return (cmp != 0)? cmp: String.CompareOrdinal(a, b);
			});
			m_is_updating		= true;
			m_kind.Items.Clear();
			m_kind.Items.Add("분류: 전체");
			foreach(string n in names)	m_kind.Items.Add(n + "  (" + kinds[n].ToString() + ")");
			m_kind.Tag				= names;
			m_kind.SelectedIndex	= 0;
			m_is_updating		= false;
			m_kind.Enabled		= is_list && (names.Count > 1);
			m_with_discovery.Enabled	= is_list && has_discovery;

			string	text	= "";
			if(is_category)	text	= t.c.text;
			switch(t.kind){
			case node_kind.search:
				text	= "찾기 칸에 적은 말을 장소·발견물·퀘스트·서고 지도·아이템·인물에서 모두 찾습니다. 줄을 고르면 오른쪽에 설명과 \"있는 곳\"이 나오고, 있는 곳을 누르면 그 장소가 열립니다(더블클릭은 첫 번째 있는 곳). \"1234,567\" + Enter 는 그 좌표로 갑니다.";
				break;
			case node_kind.points_all:
				text	= "지도에 점으로 나오는 것 전부입니다. 체크하면 끝낸 것으로 표시되고(지도와 도시 창의 \"발견물\" 탭에도 같이 표시), 더블클릭하면 그 자리로 지도를 옮깁니다.";
				break;
			case node_kind.discoveries:
				text	= "게임의 모든 발견물입니다. 게임에서 내 발견물 목록을 열어 분류를 고르고 굴리면 보이는 이름이 그 캐릭터의 것으로 저절로 체크됩니다. 그 발견물을 주는 퀘스트도 함께 완료로 적습니다.\n출처: dhoSQL(오프라인 조이), 대항해시대 조이";
				break;
			case node_kind.quests:
				text	= "도시에서 받는 퀘스트입니다. 장소 칸은 받는 도시, 중간 목적지 칸은 공략에 나오는 장소(차례대로)이고, 더블클릭하면 첫 도시로 지도를 옮깁니다. 우클릭으로 조이의 퀘스트 페이지를 엽니다.\n출처: dhoSQL(오프라인 조이) https://github.com/dhosql/dhoSQL";
				break;
			case node_kind.library:
				text	= "도시의 서고에서 얻는 지도입니다. 내용은 필요 스킬 → 목적지 (발견물).\n출처: dhoSQL(오프라인 조이) https://github.com/dhosql/dhoSQL";
				break;
			case node_kind.dict:
				text	= "아이템 DB 의 \"" + t.arg.Replace("\t", " > ") + "\" 전체입니다. 장소 칸은 파는 곳(없으면 파는 곳이 자료에 없는 것)이고, 줄을 고르면 오른쪽에 설명이 나옵니다. 오른쪽의 \"있는 곳\"을 누르면 그 도시의 창이 열리고, 줄을 더블클릭하면 첫 번째 있는 곳으로 갑니다. 위의 분류 상자로 종류를 고릅니다.";
				break;
			case node_kind.people:
				text	= (t.arg == "npc")? "해역에 나오는 해상 NPC 입니다. 장소 칸은 해역, 내용 칸은 함대 수와 특징(기습, 희귀)입니다. 더블클릭하면 그 해역으로 지도를 옮깁니다."
									: "도시의 사람에게서 얻는 것입니다. 분류 칸은 사람, 장소 칸은 도시이고, 위의 분류 상자로 사람을, 찾기로 이름을 고릅니다. 더블클릭하면 그 도시로 지도를 옮깁니다.";
				break;
			case node_kind.linked:
				text	= (m_linked_name == "")? "도시 창의 목록에서 교역품·아이템·퀘스트를 더블클릭하면, 그것이 있는 곳(파는 도시, 받는 도시)이 여기에 나옵니다."
											: "\"" + m_linked_name + "\" 이(가) 있는 곳입니다. 더블클릭하면 그 장소로 지도를 옮기고 도시 창에 엽니다. 우클릭으로 조이·인벤 페이지를 엽니다.";
				break;
			case node_kind.group:
				text	= "\"" + t.arg + "\" 묶음입니다. 왼쪽에서 항목을 고르세요.";
				break;
			}
			m_text.Text			= text;
			m_text.Visible		= text != "";
			// 목록이 없는 마디는 설명문이 전체를 쓴다
			m_text.Dock			= is_list? DockStyle.Top: DockStyle.Fill;
			m_text.Height		= (int)((is_category? 90: 48) * Useful.GetLayoutDpiRatio(this));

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
			bool	with_d	= m_with_discovery.Checked && m_with_discovery.Enabled;
			string	kind	= null;
			List<string>	names	= m_kind.Tag as List<string>;
			if(m_kind.Enabled && (names != null) && (m_kind.SelectedIndex > 0) && (m_kind.SelectedIndex <= names.Count))	kind	= names[m_kind.SelectedIndex - 1];
			int		total	= 0, done	= 0;
			List<row>	shown	= new List<row>();
			bool	is_search	= (t.kind == node_kind.search);
			foreach(row r in m_base_rows){
				if(is_search && (find == ""))	break;		// 전체 검색은 찾는 말이 있어야 줄이 나온다
				total++;
				bool	fin	= is_done(r);
				if(fin)	done++;
				if(hide && fin)	continue;
				if((kind != null) && (r.kind != kind))	continue;
				if(with_d && (r.discovery == ""))		continue;
				if((find != "")
					&& (r.name.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0)
					&& (r.place.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0)
					&& (r.kind.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0)
					&& (r.title.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0)		// 받는 호칭으로도 찾는다
					&& (r.via.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0)		// 중간 목적지로도 찾는다(도시 이름을 적으면 거쳐 가는 퀘스트가 나온다)
					&& (r.text.IndexOf(find, StringComparison.OrdinalIgnoreCase) < 0))	continue;
				shown.Add(r);
			}
			// 전체 검색은 이름이 찾는 말과 똑같은 줄을 맨 위에 둔다(아이템 DB 의 줄 먼저)
			if(is_search && (find != "")){
				List<row>	first	= new List<row>(), rest	= new List<row>();
				foreach(row r in shown){
					if(!String.Equals(r.name, find, StringComparison.OrdinalIgnoreCase))	rest.Add(r);
					else if(r.is_dict)	first.Insert(0, r);
					else				first.Add(r);
				}
				first.AddRange(rest);
				shown	= first;
			}
			m_is_updating	= true;
			m_points.SelectedIndices.Clear();
			// 머리글의 "(체크: 끝냄)" 은 체크 상자가 있는 줄이 있을 때만 쓴다(교역품 같은 목록에는 체크 상자가 없다)
			// 체크할 것이 없는 목록에는 체크 상자 자리, "끝낸 것 제외", 끝냄 수도 두지 않는다(사용자 요청 2026-12-26)
			// 끝낸 것을 감춰서 줄이 없을 수도 있으므로 걸러 내기 전의 줄로 본다(감춘 채 교역품으로 가도 체크 상자가 나오지 않게)
			bool	has_check	= false;
			foreach(row r0 in m_base_rows){
				if(r0.is_checkable || (r0.done_kind != null)){	has_check	= true;	break;	}
			}
			bool	has_disc	= false, has_via = false;
			foreach(row r0 in shown){
				if(!String.IsNullOrEmpty(r0.discovery))		has_disc	= true;
				if(!String.IsNullOrEmpty(r0.via))				has_via		= true;
				if(has_disc && has_via)	break;
			}
			// CheckBoxes 를 바꾸면 목록의 창이 다시 만들어진다. 줄이 있는 채로 바꾸면 예외가 나므로 비우고 바꾼다
			m_shown					= new List<row>();
			m_points.VirtualListSize	= 0;
			if(m_points.CheckBoxes != has_check){
				// VirtualMode 인 채로 CheckBoxes 를 바꾸면 예외가 난다(선택한 항목 컬렉션을 건드린다). 잠깐 풀고 바꾼다
				m_points.VirtualMode	= false;
				m_points.CheckBoxes		= has_check;
				m_points.VirtualMode	= true;
			}
			m_hide_done.Enabled		= has_check;
			m_points.Columns[0].Text	= has_check? "이름 (체크: 끝냄)": "이름";
			// 이 목록에 값이 하나도 없는 칸(발견물, 중간 목적지)은 감춘다(사용자 요청 2026-12-26)
			set_column(3, has_disc);
			set_column(4, has_via);
			m_shown					= shown;
			m_points.VirtualListSize	= shown.Count;
			m_points.Invalidate();
			m_is_updating	= false;
			int		shown_count	= shown.Count;
			update_detail();

			if((t.kind == node_kind.text) || (t.kind == node_kind.group))	m_count.Text	= "";
			else if(t.kind == node_kind.linked)	m_count.Text	= String.Format("{0} 곳", shown_count);
			else if(is_search)					m_count.Text	= (find == "")? "찾을 말을 적으세요": String.Format("{0} 건", shown_count);
			else if((t.kind == node_kind.points) && is_album(t.c)){
				// 수집품(항목)의 수와 다 채운 앨범의 수를 따로 적는다(사용자 요청 2026-12-26)
				int	a_done, a_total;
				count_albums(t.c, out a_done, out a_total);
				m_count.Text	= String.Format("{0} 줄 표시 · 수집품 {1} / {2} · 완성한 앨범 {3} / {4}", shown_count, done, total, a_done, a_total);
			}
			else if(!has_check)					m_count.Text	= String.Format("{0} 줄", shown_count);
			else								m_count.Text	= String.Format("{0} 줄 표시 · 끝냄 {1} / {2}", shown_count, done, total);
			update_spot();
		}

		/*-------------------------------------------------------------------------
		 장소 표시: 지금 목록에 나온 줄의 장소를 지도에 밝힌다(켜고 끈다)
		---------------------------------------------------------------------------*/
		public delegate void SpotPlacesHandler(List<GvoWorldInfo.Info> places, string title);
		public SpotPlacesHandler	OnSpotPlaces;		// places 가 null 이면 표시를 끈다
		public delegate void CenterHandler(Point gpos);
		public CenterHandler		OnCenter;
		private bool				m_is_spotting;

		private void update_spot()
		{
			if(OnSpotPlaces == null)	return;
			if(!m_spot_check.Checked){
				if(m_is_spotting)	OnSpotPlaces(null, "");
				m_is_spotting	= false;
				return;
			}
			List<GvoWorldInfo.Info>	places	= new List<GvoWorldInfo.Info>();
			node_tag	t	= selected;
			// 전체 검색에서 찾는 말이 없으면 아무것도 밝히지 않는다
			foreach(row r in m_shown){
				add_spot_place(places, r.place_name);
				foreach(string name in r.place.Split(new string[]{ ", " }, StringSplitOptions.RemoveEmptyEntries))	add_spot_place(places, name);
			}
			string	title	= m_find.Text.Trim();
			if((title == "") && (t != null) && (m_tree.SelectedNode != null))	title	= m_tree.SelectedNode.Text;
			OnSpotPlaces(places, title);
			m_is_spotting	= true;
		}
		private void add_spot_place(List<GvoWorldInfo.Info> places, string name)
		{
			if(String.IsNullOrEmpty(name))	return;
			GvoWorldInfo.Info	i	= m_db.World.FindInfo(name);
			if((i != null) && !places.Contains(i))	places.Add(i);
		}

		// 찾기 칸에서 Enter: "x,y" 이면 그 좌표로 지도를 옮긴다
		private void find_KeyDown(object sender, KeyEventArgs e)
		{
			if(e.KeyCode != Keys.Enter)	return;
			e.SuppressKeyPress	= true;
			string[]	split	= m_find.Text.Replace('.', ',').Replace(" ", "").Split(',');
			int			x, y;
			if((split.Length == 2) && Int32.TryParse(split[0], out x) && Int32.TryParse(split[1], out y) && (x >= 0) && (y >= 0)){
				if(OnCenter != null)	OnCenter(new Point(x, y));
			}
		}

		// 검색 단추·단축키로 열 때: 전체 검색 마디를 고르고 찾기 칸에 글자를 넣을 수 있게 한다
		public void ShowSearch(string find, bool with_spot)
		{
			select_node(new node_tag(node_kind.search, null, ""));
			if(find != null)	m_find.Text	= find;
			if(with_spot)		m_spot_check.Checked	= true;
			m_find.Focus();
			m_find.SelectAll();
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
			row	r	= selected_row;
			m_voyage.Visible	= is_voyage_quest(r) || is_survey(r, SURVEY_SEA) || is_survey(r, SURVEY_LAND);
			string	title	= (r != null)? get_era_title(r): "";
			m_title_link.Visible	= title != "";
			if(title != "")	m_title_link.Text	= (r.done_kind == DONE_KIND_QUEST)? "이 호칭으로 사는 물품 보기 (" + title + ")": "이 호칭을 주는 퀘스트 보기 (" + CountTitleQuests(title).ToString() + ")";
			if(r == null){
				m_detail.Text	= "";
				update_places(null);
				return;
			}
			m_voyage.Text	= is_survey(r, SURVEY_SEA)? "이 해역의 조사로 항해 계획 만들기 ▾": is_survey(r, SURVEY_LAND)? "이 필드로 가는 길 ▾":
							((r.done_kind == DONE_KIND_LIBRARY)? "이 지도로": "이 퀘스트로") + " 항해 계획 만들기 ▾";
			if(m_split.Panel2Collapsed){
				m_split.Panel2Collapsed	= false;
				// 처음 열 때 목록과 반씩
				try{	m_split.SplitterDistance	= Math.Max(m_split.Panel1MinSize, m_split.Width * 55 / 100);	}catch{}
			}

			update_places(r);

			System.Text.StringBuilder	sb	= new System.Text.StringBuilder();
			sb.AppendLine(r.name);
			bool	is_album	= (r.p != null) && r.p.g.is_album;
			if(is_album){
				sb.AppendLine("메모리얼 앨범: " + r.p.group + ((r.p.g.kind != "")? "  (" + r.p.g.kind + ")": ""));
				if(r.p.g.note != "")	sb.AppendLine(r.p.g.note);
				if(r.p.note != "")		sb.AppendLine("얻는 곳: " + r.p.note);
				sb.AppendLine();
				sb.AppendLine("── 앨범을 완성하면 ──");
				if(r.p.g.reward != "")	sb.AppendLine("보상: " + r.p.g.reward);
				if(r.p.g.npc != "")		sb.AppendLine("보상을 주는 사람: " + r.p.g.npc);
				if(r.p.g.place != "")	sb.AppendLine("보상을 받는 곳: " + r.p.g.place);
				// 같은 앨범의 다른 항목
				System.Text.StringBuilder	others	= new System.Text.StringBuilder();
				foreach(game_info.point p in r.c.points){
					if(p.g != r.p.g)	continue;
					others.Append((others.Length > 0)? ", ": "").Append(m_info.IsDone(r.c, p)? "✓": "").Append(p.name);
				}
				sb.AppendLine("넣을 것: " + others.ToString());
			}
			if(!is_album && (r.kind != ""))	sb.AppendLine("분류: " + r.kind);
			if(!is_album && (r.place != ""))	sb.AppendLine(((r.done_kind != null)? "받는 곳·얻는 곳: ": "장소: ") + r.place);
			if(r.via != "")		sb.AppendLine("중간 목적지: " + r.via);
			if(r.title != "")	sb.AppendLine("보상 호칭: " + r.title);
			if((r.p != null) && r.has_pos)	sb.AppendLine("좌표: " + r.text);
			else if(is_album)	{}
			else if((r.p != null) && (r.p.note != ""))	sb.AppendLine(r.p.note.Replace(" / ", "\n"));
			else if((r.p != null) && r.c.is_check && (r.p.detail == ""))	sb.AppendLine("자리를 모릅니다(지도에 표시되지 않음)");
			else if((r.p == null) && (r.text != ""))	sb.AppendLine(r.text.Replace(" / ", "\n"));
			if((r.p != null) && (r.p.detail != "")){
				sb.AppendLine();
				sb.AppendLine(r.p.detail);
			}

			// 종류에 맞는 것부터 찾는다
			string[]	kinds;
			if(r.found != null)							kinds	= new string[]{ game_details.KIND_DISCOVERY };
			else if(r.done_kind == DONE_KIND_QUEST)		kinds	= new string[]{ game_details.KIND_QUEST };
			else if(r.done_kind == DONE_KIND_LIBRARY)	kinds	= new string[]{ game_details.KIND_MAP };
			else if((r.c != null) && r.c.name.Contains("보물"))	kinds	= new string[]{ game_details.KIND_MAP, game_details.KIND_DISCOVERY };
			else if((r.c != null) && (r.c.name.Contains("퀘스트") || r.c.name.Contains("트레져") || r.c.name.Contains("추구")))
														kinds	= new string[]{ game_details.KIND_QUEST, game_details.KIND_DISCOVERY };
			else if(r.c != null)						kinds	= new string[]{ game_details.KIND_DISCOVERY, game_details.KIND_MAP, game_details.KIND_QUEST };
			else										kinds	= new string[]{ game_details.KIND_QUEST, game_details.KIND_MAP, game_details.KIND_DISCOVERY };
			string	found_kind;
			string	text	= game_details.Find(r.name, kinds, out found_kind);
			if(r.found != null){	text	= r.found.text;	found_kind	= game_details.KIND_DISCOVERY;	}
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
			if((text == null) && (r.item == null) && !((r.p != null) && (r.p.detail != ""))){
				sb.AppendLine();
				sb.AppendLine("이 항목의 자세한 자료는 없습니다.");
			}
			m_detail.Text	= sb.ToString();
			m_detail.SelectionStart	= 0;
			m_detail.ScrollToCaret();
		}

		/*-------------------------------------------------------------------------
		 고른 줄의 "있는 곳"
		 같은 이름이 있는 모든 장소(파는 도시, 받는 도시, 얻는 사람이 있는 도시, 지도의 점)를 상세 칸 위에 늘어놓는다
		 장소 자체의 줄과 발견물의 점(자리가 하나뿐이다)에는 두지 않는다
		---------------------------------------------------------------------------*/
		private void update_places(row r)
		{
			m_place_rows.Clear();
			if((r != null) && (r.p == null) && !((r.place_name != "") && (r.place_name == r.name)))	m_place_rows	= build_place_rows(r.name);
			m_places.BeginUpdate();
			m_places.Items.Clear();
			foreach(row pr in m_place_rows){
				ListViewItem	item	= new ListViewItem(pr.place);
				item.SubItems.Add(pr.kind);
				item.SubItems.Add(pr.text);
				item.ToolTipText	= pr.place + "\n" + pr.kind + ((pr.text != "")? "\n" + pr.text.Replace(" / ", "\n"): "") + "\n\n누르면 이 장소로 갑니다";
				item.Tag	= pr;
				m_places.Items.Add(item);
			}
			m_places.EndUpdate();
			bool	is_shown	= m_place_rows.Count > 0;
			m_places_label.Text		= is_shown? String.Format("있는 곳 {0}  (누르면 그 장소로 갑니다)", m_place_rows.Count): "";
			m_places_label.Visible	= is_shown;
			m_places.Visible		= is_shown;
			if(is_shown){
				// 줄 수에 맞추되 상세 칸의 절반을 넘지 않는다
				int	row_h	= (int)(m_places.Font.GetHeight() * 1.1f) + 3;
				int	max_h	= Math.Max(row_h * 4, m_split.Panel2.Height / 2);
				m_places.Height	= Math.Min(max_h, row_h * (m_place_rows.Count + 2));
			}
		}
		private void places_ItemActivate(object sender, EventArgs e)
		{
			if(m_places.SelectedItems.Count <= 0)	return;
			go_place(m_places.SelectedItems[0].Tag as row);
		}
		// 그 줄의 장소를 도시 창에 열거나(장소가 있으면) 지도를 그 자리로 옮긴다
		private void go_place(row r)
		{
			if(r == null)	return;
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

		private TreeNode	m_last_node	= null;		// 마지막으로 내용을 보인 마디
		private void tree_AfterSelect(object sender, TreeViewEventArgs e)
		{
			if(m_is_updating)	return;
			// 같은 마디가 다시 골라진 것이면 아무것도 하지 않는다. 창이 배율이 다른 모니터로 옮겨지면 나무가 다시 만들어지며
			// 고르던 마디를 한 번 더 알리는데, 그때 찾는 말과 고른 줄이 지워졌다(사용자 지적 2026-12-27)
			if(Object.ReferenceEquals(e.Node, m_last_node))	return;
			m_last_node	= e.Node;
			// 다른 마디로 옮기면 찾는 말을 비운다(사용자 요청 2026-12-26: 남아 있으면 옮긴 곳의 목록이 걸러져 불편하다)
			if(m_find.Text != ""){
				m_is_updating	= true;
				m_find.Text		= "";
				m_is_updating	= false;
			}
			update_contents();
		}

		private void find_TextChanged(object sender, EventArgs e)
		{
			if(m_is_updating)	return;
			update_points();
		}

		/*-------------------------------------------------------------------------
		 목록의 칸을 보이거나 감춘다(너비 0). 감추기 전의 너비를 기억해 둔다
		---------------------------------------------------------------------------*/
		private Dictionary<int, int>	m_col_width	= new Dictionary<int, int>();
		private void set_column(int index, bool is_show)
		{
			ColumnHeader	c	= m_points.Columns[index];
			if(is_show){
				if(c.Width > 0)	return;
				int	w;
				c.Width	= m_col_width.TryGetValue(index, out w)? w: 100;
			}else{
				if(c.Width <= 0)	return;
				m_col_width[index]	= c.Width;
				c.Width				= 0;
			}
		}

		/*-------------------------------------------------------------------------
		 끝냄 표시
		 체크 상자로만 바꾼다(더블클릭으로는 바뀌지 않게 막는다)
		---------------------------------------------------------------------------*/
		private void points_RetrieveVirtualItem(object sender, RetrieveVirtualItemEventArgs e)
		{
			row	r	= ((e.ItemIndex >= 0) && (e.ItemIndex < m_shown.Count))? m_shown[e.ItemIndex]: new row();
			bool	fin	= is_done(r);
			ListViewItem	item	= new ListViewItem(r.name);
			item.SubItems.Add(r.kind);
			item.SubItems.Add(r.place);
			item.SubItems.Add(r.discovery);
			item.SubItems.Add(r.via);
			item.SubItems.Add(r.text);
			item.Tag				= r;
			// VirtualMode 에서는 한 번 켰다 꺼야 빈 체크 상자가 그려진다
			// 끝냄을 기록하지 않는 줄(교역품, 장비품 같은 아이템과 장소)에는 체크 상자를 두지 않는다(사용자 요청 2026-12-25)
			if(r.is_checkable || (r.done_kind != null)){
				item.Checked			= true;
				if(!fin)	item.Checked	= false;
			}
			if(fin)	item.ForeColor	= Color.Gray;
			item.ToolTipText		= r.name + "\n" + r.kind + ((r.place != "")? "\n" + r.place: "") + ((r.text != "")? "\n" + r.text.Replace(" / ", "\n"): "");
			e.Item					= item;
		}
		// 체크 상자를 눌렀을 때만 바꾼다(줄의 더블클릭은 지도 이동)
		private void points_MouseDown(object sender, MouseEventArgs e)
		{
			if((e.Button != MouseButtons.Left) || (e.Clicks != 1))	return;
			ListViewHitTestInfo	hit	= m_points.HitTest(e.Location);
			if((hit.Item == null) || (hit.Location != ListViewHitTestLocations.StateImage))	return;
			toggle_done(hit.Item.Index);
		}
		private void points_KeyDown(object sender, KeyEventArgs e)
		{
			if(e.KeyCode != Keys.Space)	return;
			foreach(int index in m_points.SelectedIndices)	toggle_done(index);
			e.Handled	= true;
		}
		private void toggle_done(int index)
		{
			if((index < 0) || (index >= m_shown.Count))	return;
			row	r	= m_shown[index];
			if(!r.is_checkable)	return;
			bool	fin	= !is_done(r);
			if(r.p != null)		m_info.SetDone(r.c, r.p, fin);
			else if(fin && (r.found != null))	m_db.MarkDiscovery(r.found);	// 이 발견물의 점과 퀘스트도 함께
			else				m_info.SetDoneName(r.done_kind, r.name, fin);
			m_info.SaveDone();
			m_points.RedrawItems(index, index, false);
			update_node_texts();
			m_lib.device.SetMustDrawFlag();
		}

		// 누구의 끝낸 기록인가. 캐릭터가 여럿일 때만 보인다
		// 단추를 누르면 찾기 칸, 켜져 있는 캐릭터의 네 가지(1P, 2P, 1P or 2P, 1P and 2P), 그 밖의 캐릭터 순으로 나온다(사용자 요청 2027-01-01)
		private ContextMenuStrip	m_who_menu;
		public void ShowWhoMenu()
		{
			if((m_info.ActiveChars == null) || (m_info.SelectDone == null))	return;
			if(m_who_menu != null)	m_who_menu.Dispose();
			m_who_menu	= new ContextMenuStrip();
			ToolStripItemCollection	items	= m_who_menu.Items;
			ToolStripTextBox		box		= new ToolStripTextBox();
			box.AutoSize	= false;
			box.Width		= (int)(180 * Useful.GetLayoutDpiRatio(this));
			box.ToolTipText	= "이름·서버·국가로 찾기 (Enter: 첫째 것 고르기)";
			items.Add(new ToolStripLabel("찾기 (이름·서버·국가)"));
			items.Add(box);
			items.Add(new ToolStripSeparator());

			bool				is_many	= m_info.IsDoneMany;
			List<char_profile>	now		= m_info.ActiveChars();
			foreach(char_profile p in now)	add_who(items, m_info.CharLabel(p.id) + " (" + p.DisplayName + ")", p.FullName, !is_many && (m_info.DoneChar == p.id), who_one(p.id));
			if(now.Count > 1){
				List<int>	ids	= now.ConvertAll<int>(delegate(char_profile p){	return p.id;	});
				add_who(items, "1P or 2P (하나라도 끝낸 것)", "", is_many && !m_info.IsDoneAll, delegate{	m_info.SelectDoneMany(ids, false);	});
				add_who(items, "1P and 2P (둘 다 끝낸 것)", "", is_many && m_info.IsDoneAll, delegate{	m_info.SelectDoneMany(ids, true);	});
			}
			items.Add(new ToolStripSeparator());
			foreach(char_profile p in char_list.Instance.List){
				if((p.name == "") || now.Contains(p))	continue;
				add_who(items, p.DisplayName + "  -  " + p.FullName.Replace(" " + p.DisplayName, ""), p.FullName, !is_many && (m_info.DoneChar == p.id), who_one(p.id));
			}
			box.TextChanged	+= delegate{
				string	key	= box.Text.Replace(" ", "");
				foreach(ToolStripItem i in items){
					string	text	= i.Tag as string;
					if(text != null)	i.Visible	= (key == "") || (text.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0);
				}
			};
			box.KeyDown	+= delegate(object s, KeyEventArgs e){
				if((e.KeyCode != Keys.Enter) || (box.Text.Trim() == ""))	return;
				e.SuppressKeyPress	= true;
				foreach(ToolStripItem i in items){
					if((i.Tag == null) || !i.Available)	continue;
					m_who_menu.Close();
					i.PerformClick();
					return;
				}
			};
			m_who_menu.Show(m_who, new Point(0, m_who.Height));
			box.Focus();
		}
		private EventHandler who_one(int id)
		{
			return delegate{	m_info.SelectDone(id);	};
		}
		private void add_who(ToolStripItemCollection items, string text, string find, bool is_checked, EventHandler proc)
		{
			ToolStripMenuItem	item	= new ToolStripMenuItem(text);
			item.Tag		= (text + find).Replace(" ", "");		// 찾기 칸이 견주는 글
			item.Checked	= is_checked;
			item.Click		+= proc;
			items.Add(item);
		}
		private void fill_who()
		{
			char_profile	p	= char_list.Instance.Get(m_info.DoneChar);
			string			text;
			if(m_info.IsDoneMany || (m_info.CharLabel == null) || (p == null)){
				text	= m_info.IsDoneAll? "1P and 2P": "1P or 2P";
			}else{
				text	= m_info.CharLabel(p.id);
				if((text == "1P") || (text == "2P"))	text	+= " (" + p.DisplayName + ")";
				else									text	= p.DisplayName;
			}
			m_who.Text		= "완료 표시: " + text + " ▾";
			m_who.Visible	= m_info.HasMany;
		}
		// 지도·도시 창에서 끝낸 것으로 표시한 것을 목록에 맞춘다
		public void UpdateDone()
		{
			m_is_updating		= true;
			fill_who();
			m_is_updating		= false;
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
		private voyage_plan	m_spot_finder;		// 발견물의 자리를 찾는 데만 쓴다
		private void points_DoubleClick(object sender, EventArgs e)
		{
			row	r	= selected_row;
			if(r == null)		return;

			// 발견물은 마지막에 찾는 자리로 간다(항구는 그 항구)
			if(r.found != null){
				if(m_spot_finder == null)	m_spot_finder	= new voyage_plan(m_db);
				voyage_plan.stop	s	= m_spot_finder.FindDiscovery(r.found);
				if(s == null){
					m_count.Text	= "「" + r.name + "」을(를) 찾는 자리가 자료에 없습니다";
					return;
				}
				row		to	= new row();
				to.place_name	= (m_db.World.FindInfo(s.name) != null)? s.name: "";
				to.has_pos		= true;
				to.gpos			= s.pos;
				go_place(to);
				m_count.Text	= r.name + " → " + s.name;
				return;
			}
			// 여러 곳에 있는 것(아이템 등)은 첫 번째 있는 곳으로 간다. 나머지는 오른쪽의 "있는 곳"에서 고른다
			if(r.is_dict){
				List<row>	places	= build_place_rows(r.name);
				if(places.Count > 0)	go_place(places[0]);
				return;
			}
			go_place(r);
		}

		/*-------------------------------------------------------------------------
		 우클릭 메뉴: 조이·인벤 페이지
		---------------------------------------------------------------------------*/
		private void points_MouseClick(object sender, MouseEventArgs e)
		{
			if((e.Button & MouseButtons.Right) == 0)	return;
			row	r	= selected_row;
			if(r == null)	return;

			m_menu.Items.Clear();
			add_voyage_menu(m_menu, r);
			if(m_menu.Items.Count > 0)	m_menu.Items.Add(new ToolStripSeparator());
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
		// 항해 계획(사용자 요청 2026-12-30): 퀘스트·서고 지도는 들를 곳을 모두, 자리가 있는 것은 그 자리 하나를 넣는다
		static private bool is_survey(row r, string name)
		{
			return (r != null) && (r.p != null) && r.has_pos && (r.c != null) && (r.c.name == name);
		}
		static private bool is_voyage_quest(row r)
		{
			return (r != null) && ((r.done_kind == DONE_KIND_QUEST) || (r.done_kind == DONE_KIND_LIBRARY));
		}
		private void add_voyage_menu(ContextMenuStrip menu, row r)
		{
			if(is_voyage_quest(r)){
				if(OnVoyageQuest == null)	return;
				string	kind	= (r.done_kind == DONE_KIND_LIBRARY)? voyage_plan.KIND_MAP: voyage_plan.KIND_QUEST;
				menu.Items.Add("새 항해 계획으로 (지금 계획은 지움)", null, delegate{	OnVoyageQuest(r.name, kind, r.page_id, r.place, r.text, true);	});
				menu.Items.Add("지금 항해 계획 뒤에 잇기", null, delegate{	OnVoyageQuest(r.name, kind, r.page_id, r.place, r.text, false);	});
				return;
			}
			if(is_survey(r, SURVEY_SEA) && (OnVoyageSurvey != null)){
				string	sea	= r.p.group;
				menu.Items.Add("새 항해 계획으로: " + sea + "의 필수 지점을 차례대로", null, delegate{	OnVoyageSurvey(sea, true);	});
				menu.Items.Add("지금 항해 계획 뒤에 잇기", null, delegate{	OnVoyageSurvey(sea, false);	});
				menu.Items.Add(new ToolStripSeparator());
			}
			if(!r.has_pos || r.is_dict || (OnVoyagePlace == null))	return;
			menu.Items.Add("출발지로 설정", null, delegate{	OnVoyagePlace(voyage_place_form.role.start, r.place_name, r.gpos);	});
			menu.Items.Add("중계지로 추가", null, delegate{	OnVoyagePlace(voyage_place_form.role.via, r.place_name, r.gpos);	});
			menu.Items.Add("목적지로 설정", null, delegate{	OnVoyagePlace(voyage_place_form.role.goal, r.place_name, r.gpos);	});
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
		private List<row> build_place_rows(string name)
		{
			List<row>	rows	= new List<row>();
			if(String.IsNullOrEmpty(name))	return rows;
			foreach(GvoWorldInfo.Info i in m_db.World.World){
				for(GvoWorldInfo.Info.GroupIndex g=GvoWorldInfo.Info.GroupIndex._0; g<GvoWorldInfo.Info.GroupIndex.max; g++){
					int	count	= i.GetCount(g);
					for(int k=0; k<count; k++){
						GvoWorldInfo.Info.Group.Data	d	= i.GetData(g, k);
						if(d == null)	continue;
						// [인물] 은 사람 이름으로도 찾는다(그 사람에게서 얻는 것)
						bool	is_person	= g == GvoWorldInfo.Info.GroupIndex._3;
						if((d.Name != name) && !(is_person && (d.Price == name)))	continue;
						row	r			= new row();
						r.name			= d.Name;
						r.kind			= is_person? GvoWorldInfo.Info.Group.Data.GetPersonKind(d.Option): GvoWorldInfo.Info.GetGroupName(g).Split(' ')[0];
						r.place			= i.Name;
						r.text			= d.Price + ((d.ConditionToolTip != "")? " / " + d.ConditionToolTip.Trim().Replace("\n", " / "): "");
						r.place_name	= i.Name;
						r.has_pos		= true;
						r.gpos			= new Point(i.position.X * 4, i.position.Y * 4);
						r.page_id		= d.PageId;
						r.item			= d.ItemDb;
						rows.Add(r);
					}
				}
			}
			// 퀘스트가 거쳐 가는 곳(중간 목적지)
			foreach(GvoWorldInfo.Info i in m_db.World.World){
				int	count	= i.GetCount(GvoWorldInfo.Info.GroupIndex.via);
				for(int k=0; k<count; k++){
					GvoWorldInfo.Info.Group.Data	d	= i.GetData(GvoWorldInfo.Info.GroupIndex.via, k);
					if((d == null) || (d.Name != name))	continue;
					if(rows.Exists(x => (x.place == i.Name) && (x.kind == "경유")))	continue;
					row	r			= new row();
					r.name			= d.Name;
					r.kind			= "경유";
					r.place			= i.Name;
					r.text			= d.Price;
					r.place_name	= i.Name;
					r.has_pos		= true;
					r.gpos			= new Point(i.position.X * 4, i.position.Y * 4);
					r.page_id		= d.PageId;
					rows.Add(r);
				}
			}
			// 지도의 점(트레져 헌트, 보물지도 등)에도 같은 이름이 있으면 넣는다
			foreach(game_info.category c in m_info.categories){
				foreach(game_info.point p in c.points){
					if((p.name != name) && !p.name.StartsWith(name + " (") && !p.name.StartsWith(name + " ["))	continue;
					row	r			= new row();
					r.name			= p.name;
					r.kind			= c.name;
					r.place			= (!c.is_check && (p.group == c.name))? "": p.group;		// 구역을 나누지 않은 참고 표는 분류 이름이 되풀이될 뿐이다
					r.text			= p.has_pos? String.Format("{0}, {1}", p.gpos.X, p.gpos.Y): ((p.note != "")? p.note: "자리 모름");
					r.is_checkable	= c.is_check;
					r.c				= c;
					r.p				= p;
					r.has_pos		= p.has_pos;
					r.gpos			= p.gpos;
					rows.Add(r);
				}
			}
			return rows;
		}
		/*-------------------------------------------------------------------------
		 도시 창에서 더블클릭한 것을 전체 검색에서 찾아 고른다(오른쪽에 설명과 있는 곳이 나온다)
		 이름이 같은 줄이 있으면 그 줄을, 없으면 첫 줄을 고른다. 이름이 비었으면 아무것도 하지 않는다
		---------------------------------------------------------------------------*/
		public void ShowLinked(string name)
		{
			if(String.IsNullOrEmpty(name))	return;
			m_linked_name	= name;
			select_node(new node_tag(node_kind.search, null, ""));
			m_kind.SelectedIndex	= (m_kind.Items.Count > 0)? 0: -1;
			m_find.Text		= name;
			update_points();
			int	index	= -1;
			for(int i=0; i<m_shown.Count; i++){
				if(m_shown[i].name != name)	continue;
				if(index < 0)	index	= i;
				if(m_shown[i].is_dict){	index	= i;	break;	}		// 아이템 DB 의 줄이 있으면 그것(설명이 있다)
			}
			if((index < 0) && (m_shown.Count > 0))	index	= 0;
			if(index < 0)	return;
			m_points.SelectedIndices.Clear();
			m_points.SelectedIndices.Add(index);
			m_points.EnsureVisible(index);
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
			for(int i=0; i<m_shown.Count; i++){
				if(m_shown[i].p != p)	continue;
				m_points.SelectedIndices.Clear();
				m_points.SelectedIndices.Add(i);
				m_points.EnsureVisible(i);
				break;
			}
		}
		// 화면 검증용: 백과사전의 묶음을 띄운다
		public void ShowDict(string group)
		{
			select_node(new node_tag(node_kind.dict, null, group));
		}
		// 화면 검증용: 게임 자료의 분류(직업, 레거시 …)를 고른다
		public void ShowCategory(string name)
		{
			foreach(game_info.category c in m_info.categories){
				if(c.name != name)	continue;
				select_node(new node_tag((c.points.Count > 0)? node_kind.points: node_kind.text, c, ""));
				return;
			}
			select_node(new node_tag(node_kind.discoveries, null, (name == "발견물 목록")? "": name));
		}
		/*-------------------------------------------------------------------------
		 시대 호칭 "때를 아는 자(…)" ↔ 퀘스트 ↔ 그 호칭으로 사는 물품(참고 표 "호칭별 시대 물품")
		---------------------------------------------------------------------------*/
		private const string	ERA_TITLE	= "때를 아는 자";
		private const string	ERA_GOODS	= "호칭별 시대 물품";
		// 그 줄과 이어진 시대 호칭. 없으면 ""
		private string get_era_title(row r)
		{
			if(r.done_kind == DONE_KIND_QUEST){
				// 호칭이 둘인 퀘스트가 있다("때를 아는 자(16세기-3), 키푸 카마욕")
				foreach(string s in r.title.Split(',')){	if(s.Trim().StartsWith(ERA_TITLE))	return s.Trim();	}
				return "";
			}
			if(r.c == null)	return "";
			if((r.c.name == "호칭") && r.name.StartsWith(ERA_TITLE))	return r.name;
			// 구역 이름은 "15세기-1 호칭"
			if((r.c.name == ERA_GOODS) && r.place.EndsWith(" 호칭"))	return find_era_title(r.place.Substring(0, r.place.Length - 3));
			return "";
		}
		// "15세기-1" 의 호칭 이름(괄호 앞에 빈칸이 있는 것도 있어 이름을 만들지 않고 찾는다)
		private string find_era_title(string era)
		{
			foreach(game_info.category c in m_info.categories){
				if(c.name != "호칭")	continue;
				foreach(game_info.point p in c.points){	if(p.name.StartsWith(ERA_TITLE) && p.name.EndsWith("(" + era + ")"))	return p.name;	}
			}
			return "";
		}
		public int CountTitleQuests(string title)
		{
			int	n	= 0;
			foreach(row r in get_rows(new node_tag(node_kind.quests, null, ""))){	if(r.title.Contains(title))	n++;	}
			return n;
		}
		public void ShowTitleQuests(string title)
		{
			select_node(new node_tag(node_kind.quests, null, ""));
			m_find.Text	= title;
		}
		public void ShowEraQuests(string era)
		{
			ShowTitleQuests(find_era_title(era));
		}
		public void ShowEraGoods(string title)
		{
			ShowCategory(ERA_GOODS);
			int	i	= title.IndexOf('(');
			if(i >= 0)	m_find.Text	= title.Substring(i + 1).TrimEnd(')') + " 호칭";
		}
		// 화면 검증용: 퀘스트 전체를 띄우고 분류를 고른다
		public void ShowQuests(string kind, bool with_discovery = true)
		{
			select_node(new node_tag(node_kind.quests, null, ""));
			for(int i=1; (kind != "") && (i<m_kind.Items.Count); i++){
				if(m_kind.Items[i].ToString().StartsWith(kind + "  ")){	m_kind.SelectedIndex	= i;	break;	}
			}
			m_with_discovery.Checked	= with_discovery;
		}
		// 화면 검증용: 첫 줄을 고른다(상세 칸이 열린다)
		public void SelectFirstRow()
		{
			if(m_shown.Count > 0)	m_points.SelectedIndices.Add(0);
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
			m_search_rows	= null;
			m_quest_rows	= null;
			m_library_rows	= null;
			m_dict_rows		= null;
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
