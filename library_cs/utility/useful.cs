//-------------------------------------------------------------------------
// 범용적인 것들
// static 클래스
//-------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Windows.Forms;
using System.Windows.Forms.Layout;
using System.Xml;

//-------------------------------------------------------------------------
namespace Utility
{
	//-------------------------------------------------------------------------
	/// <summary>
	/// 범용적인 것들, static 클래스
	/// </summary>
	static public class Useful
	{
		//-------------------------------------------------------------------------
		/// <summary>
		/// MyDocument 폴더의 경로를 얻는다
		/// </summary>
		/// <returns>MyDocument 폴더의 경로</returns>
		static public string GetMyDocumentPath()
		{
			return Environment.GetFolderPath(Environment.SpecialFolder.Personal);
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// Control 의 폰트를 메이리오로 변경한다.
		/// 메이리오가 설치되어 있지 않은 경우에는 아무것도 하지 않는다
		/// </summary>
		/// <param name="ctrl">대상 컨트롤</param>
		/// <param name="point">폰트 크기</param>
		/// <returns>성공하면 true 를 반환한다</returns>
		static public bool SetFontMeiryo(Control ctrl, float point)
		{
			try
			{
				Font font = new Font("メイリオ", point, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(128)));
				if (font.Name != "メイリオ")
				{
					// 메이리오 폰트를 작성할 수 없다
					return false;
				}
				ctrl.Font = font;
			}
			catch
			{
				// 실패
				return false;
			}
			return true;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// Form 의 폰트를 메이리오로 변경한다.
		/// Form 이 가진 Control 전부에 설정된다.
		/// 메이리오가 설치되어 있지 않은 경우에는 아무것도 하지 않는다
		/// </summary>
		/// <param name="form">대상 컨트롤</param>
		/// <param name="point">폰트 크기</param>
		static public void SetFontMeiryo(Form form, float point)
		{
			//			SetFontMeiryo((Control)form, point);
			foreach (Control ctrl in form.Controls)
			{
				SetFontMeiryo(ctrl, point);
			}
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// URL 인코드, UTF8
		/// </summary>
		/// <param name="str">변환할 문자열</param>
		/// <returns>변환 후의 문자열</returns>
		static public string UrlEncodeUTF8(string str)
		{
			return HttpUtility.UrlEncode(str, Encoding.UTF8);
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// URL 인코드, EUC-JP
		/// </summary>
		/// <param name="str">변환할 문자열</param>
		/// <returns>변환 후의 문자열</returns>
		static public string UrlEncodeEUCJP(string str)
		{
			return HttpUtility.UrlEncode(str, Encoding.GetEncoding("euc-jp"));
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// URL 인코드, 시프트 JIS
		/// </summary>
		/// <param name="str">변환할 문자열</param>
		/// <returns>변환 후의 문자열</returns>
		static public string UrlEncodeShiftJis(string str)
		{
			return HttpUtility.UrlEncode(str, Encoding.GetEncoding("UTF-8"));
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 라디안을 도(degree)로 변환한다
		/// </summary>
		/// <param name="radian">라디안</param>
		/// <returns>도(degree)</returns>
		static public float ToDegree(float radian)
		{
			return radian * (float)(360d / (Math.PI * 2));
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 도(degree)를 라디안으로 변환한다
		/// </summary>
		/// <param name="degree">도(degree)</param>
		/// <returns>라디안</returns>
		static public float ToRadian(float degree)
		{
			return degree * (float)((Math.PI * 2) / 360d);
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 짧은 일시 문자열을 반환한다.
		/// 초를 포함하지 않는다
		/// </summary>
		/// <param name="dt">변환 대상 일시</param>
		/// <returns>일시 문자열</returns>
		public static string ToShortDateTimeString(DateTime dt)
		{
			return dt.ToString("yyyy/MM/dd") + dt.ToString(" HH:mm");
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 시타라바 스타일의 일시 문자열을 반환한다
		/// </summary>
		/// <param name="dt">변환 대상 일시</param>
		/// <returns>일시 문자열</returns>
		public static string TojbbsDateTimeString(DateTime dt)
		{
			string str = dt.ToString("yyyy/MM/dd", DateTimeFormatInfo.InvariantInfo);
			switch (dt.DayOfWeek)
			{
				case DayOfWeek.Sunday:
					str += "(일)";
					break;
				case DayOfWeek.Monday:
					str += "(월)";
					break;
				case DayOfWeek.Tuesday:
					str += "(화)";
					break;
				case DayOfWeek.Wednesday:
					str += "(수)";
					break;
				case DayOfWeek.Thursday:
					str += "(목)";
					break;
				case DayOfWeek.Friday:
					str += "(금)";
					break;
				case DayOfWeek.Saturday:
					str += "(토)";
					break;
			}
			return str + dt.ToString(" HH:mm:ss");
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 전각 숫자를 반각으로 변환한다.
		/// 숫자 이외의 문자가 포함되어 있어도 된다
		/// </summary>
		/// <param name="str">변환 대상 문자열</param>
		/// <returns>변환 후의 문자열</returns>
		static public string AdjustNumber(string str)
		{
			str = str.Replace('０', '0');
			str = str.Replace('１', '1');
			str = str.Replace('２', '2');
			str = str.Replace('３', '3');
			str = str.Replace('４', '4');
			str = str.Replace('５', '5');
			str = str.Replace('６', '6');
			str = str.Replace('７', '7');
			str = str.Replace('８', '8');
			str = str.Replace('９', '9');
			return str;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// ToShortDateTimeString(), TojbbsDateTimeString()
		/// 로 얻어진 문자열을 DateTime 으로 변환한다.
		/// 변환에 실패한 경우에는 new DateTime() 을 반환한다.
		/// </summary>
		/// <param name="datetime">변환 대상 문자열</param>
		/// <returns>변환 후의 일시</returns>
		public static DateTime ToDateTime(string datetime)
		{
			try
			{
				Match m;
				if ((m = match(@"([0-9]+)/([0-9]+)/([0-9]+).* ([0-9]+):([0-9]+):([0-9]+)", datetime)) != null)
				{
					// 시타라바 BBS
					return new DateTime(Convert.ToInt32(m.Groups[1].Value),
											Convert.ToInt32(m.Groups[2].Value),
											Convert.ToInt32(m.Groups[3].Value),
											Convert.ToInt32(m.Groups[4].Value),
											Convert.ToInt32(m.Groups[5].Value),
											Convert.ToInt32(m.Groups[6].Value), new GregorianCalendar());
				}
				else if ((m = match(@"([0-9]+)/([0-9]+)/([0-9]+) ([0-9]+):([0-9]+)", datetime)) != null)
				{
					// 짧은 버전
					return new DateTime(Convert.ToInt32(m.Groups[1].Value),
											Convert.ToInt32(m.Groups[2].Value),
											Convert.ToInt32(m.Groups[3].Value),
											Convert.ToInt32(m.Groups[4].Value),
											Convert.ToInt32(m.Groups[5].Value), 0, new GregorianCalendar());
				}
				else
				{
					return new DateTime();
				}
			}
			catch
			{
				return new DateTime();
			}
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 정규 표현식으로 조사한다.
		/// 매치했을 때는 Match 를 반환한다.
		/// 매치하지 않는 경우에는 null 을 반환한다.
		/// </summary>
		/// <param name="regex">정규 표현식</param>
		/// <param name="str">대상 문자열</param>
		/// <returns>매치한 것</returns>
		static public Match match(string regex, string str)
		{
			Match m = Regex.Match(str, regex);
			if (!m.Success) return null;
			return m;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 1,000 같은 문자열을 반환한다
		/// </summary>
		/// <param name="num">변환 대상 값</param>
		/// <returns>변환 후의 문자열</returns>
		static public string ToComma3(int num)
		{
			try
			{
				return String.Format("{0:#,0}", num);
			}
			catch
			{
				return "0";
			}
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 1,000 같은 문자열을 반환한다
		/// </summary>
		/// <param name="num">변환 대상 값</param>
		/// <returns>변환 후의 문자열</returns>
		static public string ToComma3(Int64 num)
		{
			try
			{
				return String.Format("{0:#,0}", num);
			}
			catch
			{
				return "0";
			}
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// Assembly 를 로드한다.
		/// 참조하는 DLL 이 모두 있는지 여부를 알 수 있다.
		/// 읽기에 실패한 AssemblyName 을 반환한다.
		/// 읽기에 성공한 경우에는 null 을 반환한다.
		/// </summary>
		/// <param name="ass">어셈블리명</param>
		/// <param name="error_ass">읽기에 실패한 어셈블리</param>
		/// <returns>읽기에 성공하면 true</returns>
		static public bool LoadReferencedAssembly(Assembly ass, out AssemblyName error_ass)
		{
			error_ass = null;
			if (ass == null) return false;

			AssemblyName[] names = ass.GetReferencedAssemblies();
			foreach (AssemblyName i in names)
			{
				try
				{
					Assembly ddd = Assembly.Load(i);
				}
				catch
				{
					// 실패
					error_ass = i;
					return false;
				}
			}
			return true;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// OS 명을 얻는다.
		/// Windows XP 같은 문자열이 얻어진다
		/// </summary>
		/// <param name="os">OS</param>
		/// <returns>OS명</returns>
		static public string GetOsName(OperatingSystem os)
		{
			switch (os.Platform)
			{
				case System.PlatformID.Win32Windows:
					if (os.Version.Major >= 4)
					{
						switch (os.Version.Minor)
						{
							case 0: return "Windows 95";
							case 10: return "Windows 98";
							case 90: return "Windows Me";
						}
					}
					break;
				case System.PlatformID.Win32NT:
					switch (os.Version.Major)
					{
						case 3:
							switch (os.Version.Minor)
							{
								case 0: return "Windows NT 3";
								case 1: return "Windows NT 3.1";
								case 5: return "Windows NT 3.5";
								case 51: return "Windows NT 3.51";
							}
							break;
						case 4:
							if (os.Version.Minor == 0)
							{
								return "Windows NT 4.0";
							}
							break;
						case 5:
							switch (os.Version.Minor)
							{
								case 0: return "Windows 2000";
								case 1: return "Windows XP";
								case 2: return "Windows Server 2003";
							}
							break;
						case 6:
							switch (os.Version.Minor)
							{
								case 0: return "Windows Vista or Windows Server 2008";
								case 1: return "Windows 7 or Windows Server 2008 R2";
							}
							break;
					}
					break;
				case System.PlatformID.Win32S: return "Win32s";
				case System.PlatformID.WinCE: return "Windows CE";
				case System.PlatformID.Unix: return "Unix";
				case System.PlatformID.Xbox: return "Xbox 360";
				case System.PlatformID.MacOSX: return "Macintosh";
			}

			// 불명
			return "Unknown OS";
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// CMD 를 실행한다.
		/// STDOUT 의 내용을 반환한다.
		/// </summary>
		/// <param name="Argments">커맨드와 인수</param>
		/// <returns>STDOUT 의 내용</returns>
		public static string ExecCMD(string Argments)
		{
			ProcessStartInfo startInfo = new ProcessStartInfo();
			startInfo.FileName = Environment.GetEnvironmentVariable("ComSpec");
			startInfo.RedirectStandardInput = false;
			startInfo.RedirectStandardOutput = true;
			startInfo.UseShellExecute = false;
			startInfo.CreateNoWindow = true;
			startInfo.Arguments = Argments;
			Process process = Process.Start(startInfo);
			string str = process.StandardOutput.ReadToEnd();
			process.WaitForExit();
			return str;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// int 를 Enum 으로 변환한다.
		/// 변환에 실패한 경우 null 을 반환한다.
		/// </summary>
		/// <param name="enumType">Enum 의 타입 typeof(enum)</param>
		/// <param name="value">변환대상</param>
		/// <returns>변환 후의 Enum</returns>
		static public object ToEnum(Type enumType, object value)
		{
			if (value == null) return null;
			if (Enum.IsDefined(enumType, value))
			{
				return Enum.Parse(enumType, value.ToString());
			}
			return null;
		}
		public static object ToEnum(Type enumType, object value, object default_value)
		{
			return Useful.ToEnum(enumType, value) ?? default_value;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// ListView 의 tooltip 을 SubItems 별로 설정한다.
		/// </summary>
		/// <remarks>
		/// <para>ListView 의 tooltip 을 SubItems 별로 설정한다.</para>
		/// <para>MouseMove 안에서 호출할 것.</para>
		/// <para>표시할 tooltip 은 SubItem 의 Tag 를 string 으로 캐스트한다.</para>
		/// <para>ListView.ShowItemToolTips 는 false 여야 한다.</para>
		/// </remarks>
		/// <param name="listview">대상 ListView</param>
		/// <param name="tooltip">대상 ToolTip</param>
		/// <param name="mouse_x">마우스 위치 (listview 의 클라이언트 좌표)</param>
		/// <param name="mouse_y">마우스 위치 (listview 의 클라이언트 좌표)</param>
		static public void UpdateListViewSubItemToolTip(ListView listview, ToolTip tooltip, int mouse_x, int mouse_y)
		{
			if (listview == null) return;
			if (tooltip == null) return;

			ListViewItem item = listview.GetItemAt(mouse_x, mouse_y);
			ListViewHitTestInfo info = listview.HitTest(mouse_x, mouse_y);
			string tooltip_str = "";
			if ((item != null) && (info.SubItem != null))
			{
				tooltip_str = info.SubItem.Tag as string;
				if (String.IsNullOrEmpty(tooltip_str)) tooltip_str = "";
			}
			set_tooltip(tooltip, listview, tooltip_str);
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 툴팁을 설정한다.
		/// 지금 설정된 것과 같으면 아무것도 하지 않는다.
		/// </summary>
		/// <param name="tooltip"></param>
		/// <param name="control"></param>
		/// <param name="str"></param>
		static private void set_tooltip(ToolTip tooltip, Control control, string str)
		{
			if (tooltip.GetToolTip(control) != str)
			{
				// 같은 문자열을 지정하면 깜빡거린다
				tooltip.SetToolTip(control, str);
			}
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 문자열을 Int32 로 변환한다.
		/// 실패한 경우에는 defalt_value 를 반환한다
		/// </summary>
		/// <param name="_from">변환 대상 문자열</param>
		/// <param name="defalte_value">실패 시 반환할 값</param>
		/// <returns>변환 후의 값</returns>
		static public int ToInt32(string _from, int defalte_value)
		{
			int ret;
			if (!Int32.TryParse(_from, out ret)) return defalte_value;
			return ret;
		}

		public static bool ToBool(string _from, bool defalte_value)
		{
			_from = _from.ToLower();
			if (_from == "true" || _from == "1")
				return true;
			if (_from == "false" || _from == "0")
				return false;
			else
				return defalte_value;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 문자열을 Point 로 변환한다.
		/// 실패한 경우에는 defalt_value 를 반환한다
		/// </summary>
		/// <param name="x">변환 대상 문자열 x</param>
		/// <param name="y">변환 대상 문자열 y</param>
		/// <param name="defalte_value">실패 시 반환할 값</param>
		/// <returns>변환 후의 값</returns>
		static public Point ToPoint(string x, string y, Point defalte_value)
		{
			int rx, ry;
			if (!Int32.TryParse(x, out rx)) return defalte_value;
			if (!Int32.TryParse(y, out ry)) return defalte_value;
			return new Point(rx, ry);
		}

		public static void XmlAddAttribute(XmlNode node, string attri_name, string value)
		{
			if (string.IsNullOrEmpty(value))
				return;
			value = value.Trim();
			if (string.IsNullOrEmpty(value))
				return;
			XmlAttribute attribute = node.OwnerDocument.CreateAttribute(attri_name);
			attribute.Value = value;
			node.Attributes.Append(attribute);
		}

		public static XmlNode XmlAddNode(XmlNode p_node, string node_name, string name)
		{
			if (string.IsNullOrEmpty(name))
				return (XmlNode)null;
			name = name.Trim();
			if (string.IsNullOrEmpty(name))
				return (XmlNode)null;
			XmlNode node = Useful.XmlAddNode(p_node, node_name);
			Useful.XmlAddAttribute(node, "name", name);
			return node;
		}

		public static XmlNode XmlAddNode(XmlNode p_node, string node_name)
		{
			XmlNode newChild = (XmlNode)p_node.OwnerDocument.CreateElement(node_name);
			p_node.AppendChild(newChild);
			return newChild;
		}

		public static XmlNode XmlAddPoint(XmlNode p_node, string node_name, Point p)
		{
			XmlNode node = Useful.XmlAddNode(p_node, node_name);
			Useful.XmlAddAttribute(node, "x", p.X.ToString());
			Useful.XmlAddAttribute(node, "y", p.Y.ToString());
			return node;
		}

		public static Point XmlGetPoint(XmlNode p_node, string node_name, Point default_p)
		{
			if (p_node == null)
				return default_p;
			XmlNode xmlNode = (XmlNode)p_node[node_name];
			if (xmlNode == null)
				return default_p;
			XmlAttribute xmlAttribute1 = xmlNode.Attributes["x"];
			XmlAttribute xmlAttribute2 = xmlNode.Attributes["y"];
			if (xmlAttribute1 == null || xmlAttribute2 == null)
				return default_p;
			else
				return Useful.ToPoint(xmlAttribute1.Value, xmlAttribute2.Value, default_p);
		}

		public static string XmlGetAttribute(XmlNode node, string attri_name, string default_value)
		{
			if (node == null)
				throw new ArgumentNullException();
			if (node.Attributes[attri_name] == null)
				return default_value;
			else
				return node.Attributes[attri_name].Value;
		}

		public static void XmlRemoveNodeWhenEmpty(XmlNode p_node, XmlNode node)
		{
			if (node.Attributes.Count > 0 || node.ChildNodes.Count < 0)
				return;
			p_node.RemoveChild(node);
		}

		public static string XmlGetFirstText(XmlNode node)
		{
			if (node == null)
				return (string)null;
			if (!node.HasChildNodes)
				return (string)null;
			foreach (XmlNode xmlNode in node.ChildNodes)
			{
				if (xmlNode is XmlText)
					return xmlNode.Value;
			}
			return (string)null;
		}

		public static string XmlGetElementText(XmlNode parent, string name)
		{
			if (parent == null)
				return "";
			XmlNode node = (XmlNode)parent[name];
			if (node == null)
				return "";
			string firstText = Useful.XmlGetFirstText(node);
			if (!string.IsNullOrEmpty(firstText))
				return firstText;
			else
				return "";
		}

		public static XmlNode[] XmlGetElements(XmlNode parent, string name)
		{
			if (parent == null)
				return (XmlNode[])new XmlElement[0];
			List<XmlNode> list = new List<XmlNode>();
			foreach (XmlNode xmlNode in parent.ChildNodes)
			{
				if (xmlNode.Name == name)
					list.Add(xmlNode);
			}
			return list.ToArray();
		}

		public static XmlNode XmlGetElement(XmlNode parent, string name, string name2)
		{
			if (parent == null)
				return (XmlNode)null;
			foreach (XmlNode node in parent.ChildNodes)
			{
				if (node.Name == name && Useful.XmlGetAttribute(node, "name", "") == name2)
					return node;
			}
			return (XmlNode)null;
		}

		public static XmlDocument XmlCreateXml(string root_name, string version)
		{
			if (string.IsNullOrEmpty(root_name))
				return (XmlDocument)null;
			XmlDocument xmlDocument = new XmlDocument();
			xmlDocument.AppendChild((XmlNode)xmlDocument.CreateXmlDeclaration("1.0", "UTF-8", (string)null));
			xmlDocument.AppendChild((XmlNode)xmlDocument.CreateElement(root_name));
			if (!string.IsNullOrEmpty(version))
				Useful.XmlAddAttribute((XmlNode)xmlDocument.DocumentElement, "version", version);
			return xmlDocument;
		}

		public static XmlDocument XmlLoadXml(string file_name)
		{
			if (string.IsNullOrEmpty(file_name))
				return (XmlDocument)null;
			try
			{
				XmlDocument xmlDocument = new XmlDocument();
				xmlDocument.Load(file_name);
				if (xmlDocument.DocumentElement == null || xmlDocument.DocumentElement.ChildNodes.Count <= 0)
					return (XmlDocument)null;
				else
					return xmlDocument;
			}
			catch
			{
				return (XmlDocument)null;
			}
		}

		public static Size CalcClientSizeFromControlSize(Form form, Control ctrl, Size new_ctrl_size)
		{
			if (form == null || new_ctrl_size.Width <= 0 || new_ctrl_size.Height <= 0)
				throw new ArgumentException("인수 오류");
			Size size = form.ClientSize - ctrl.Size;
			return new_ctrl_size + size;
		}

		public static void ChangeClientSize_Center(Form form, Size new_client_size)
		{
			Useful.ChangeClientSize_Center(form, new_client_size, false);
		}

		public static void ChangeClientSize_Center(Form form, Size new_client_size, bool is_hide_window_when_update)
		{
			if (form == null || new_client_size.Width <= 0 || new_client_size.Height <= 0)
				throw new ArgumentException("인수 오류");
			if (form.ClientSize == new_client_size)
				return;
			Point positionCenter = Useful.GetPositionCenter(form);
			Size size = form.Size - form.ClientSize + new_client_size;
			Point positionFromCenter = Useful.GetPositionFromCenter(positionCenter, size);
			if (is_hide_window_when_update)
			{
				bool visible = form.Visible;
				form.Visible = false;
				form.SetBounds(positionFromCenter.X, positionFromCenter.Y, size.Width, size.Height);
				form.Visible = visible;
			}
			else
				form.SetBounds(positionFromCenter.X, positionFromCenter.Y, size.Width, size.Height);
		}

		public static Point GetPositionCenter(Form form)
		{
			if (form == null)
				return Point.Empty;
			Point location = form.Location;
			location.X += form.Size.Width / 2;
			location.Y += form.Size.Height / 2;
			if (location.X < 0)
				location.X = 0;
			if (location.Y < 0)
				location.Y = 0;
			return location;
		}

		public static Point GetPositionFromCenter(Form form, Point center_pos)
		{
			if (form == null)
				return Point.Empty;
			else
				return Useful.GetPositionFromCenter(center_pos, form.Size);
		}

		public static Point GetPositionFromCenter(Point center_pos, Size size)
		{
			center_pos.X -= size.Width / 2;
			center_pos.Y -= size.Height / 2;
			if (center_pos.X < 0)
				center_pos.X = 0;
			if (center_pos.Y < 0)
				center_pos.Y = 0;
			return center_pos;
		}

		public static Size GetPrimaryScreenSize()
		{
			Rectangle bounds = Screen.PrimaryScreen.Bounds;
			return new Size(bounds.Width, bounds.Height);
		}


		//-------------------------------------------------------------------------
		/// <summary>
		/// 대화상자와 목록의 기본 글꼴을 맑은 고딕으로 바꾼다. 창을 만들기 전에 호출할 것.
		/// WinForms 의 기본값인 굴림은 화면 배율 100% 에서 점 글자로 찍힌다(사용자 지적 2027-01-01). 정하는 함수가 없어 필드에 직접 넣는다
		/// </summary>
		static public void SetDefaultFont()
		{
			ToolStripManager.Renderer	= new menu_renderer();
			try{
				System.Reflection.FieldInfo	f	= typeof(Control).GetField("defaultFont", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
				Font	font	= new Font("맑은 고딕", 9);
				if((f != null) && (font.Name == "맑은 고딕"))	f.SetValue(null, font);
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());		// 못 바꾸면 종전 글꼴로 쓴다
			}
		}

		// 메뉴의 체크 표시. WinForms 의 그림은 주 모니터의 배율로 커져서, 배율이 낮은 모니터의 메뉴에서는 잘린다(사용자 지적 2027-01-01)
		private class menu_renderer : ToolStripProfessionalRenderer
		{
			protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
			{
				if(!(e.Item is ToolStripMenuItem) || (e.Item.Image != null)){	base.OnRenderItemCheck(e);	return;	}
				float		dpi	= (e.ToolStrip != null)? e.ToolStrip.DeviceDpi / 96.0f: 1;
				int			s	= Math.Min((int)(18 * dpi), e.Item.Height - 2);
				Rectangle	r	= new Rectangle((int)(4 * dpi), (e.Item.Height - s) / 2, s, s);
				using(Brush back = new SolidBrush(ColorTable.CheckBackground))		e.Graphics.FillRectangle(back, r);
				using(Pen line = new Pen(ColorTable.ButtonSelectedBorder))			e.Graphics.DrawRectangle(line, r);
				System.Drawing.Drawing2D.SmoothingMode	old	= e.Graphics.SmoothingMode;
				e.Graphics.SmoothingMode	= System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
				using(Pen pen = new Pen(Color.FromArgb(30, 30, 30), 1.7f * dpi)){
					e.Graphics.DrawLines(pen, new PointF[]{
						new PointF(r.X + s * 0.26f, r.Y + s * 0.52f),
						new PointF(r.X + s * 0.44f, r.Y + s * 0.70f),
						new PointF(r.X + s * 0.76f, r.Y + s * 0.32f) });
				}
				e.Graphics.SmoothingMode	= old;
			}
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 이 프로세스의 DPI 인식을 켠다. 창을 만들기 전에 호출할 것
		/// </summary>
		static public void EnableDpiAware()
		{
			// 모니터마다 배율이 다를 때 창을 옮겨도 흐려지지 않게 모니터별 배율(v2)을 먼저 청한다
			// (Windows 10 1703 부터. 안 되면 종전처럼 시스템 배율 하나로)
			try{
				if(set_process_dpi_awareness_context(new IntPtr(-4))){
					m_per_monitor	= true;
					Application.Idle	+= delegate{	FixNewFormsDpi();	};		// 대화상자(ShowDialog)가 떠 있는 동안에도 불리게
					return;
				}
			}catch(EntryPointNotFoundException){
			}catch(Exception){
			}
			try{
				win32.user32.SetProcessDPIAware();
			}catch(EntryPointNotFoundException){
				// Vista 미만에는 없다
			}
		}
		[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetProcessDpiAwarenessContext", SetLastError = true)]
		private static extern bool set_process_dpi_awareness_context(IntPtr context);
		[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetDpiForWindow")]
		private static extern uint get_dpi_for_window(IntPtr hwnd);
		static private bool	m_per_monitor	= false;

		/// <summary>모니터별 배율로 동작하는가</summary>
		static public bool IsPerMonitorDpi		{	get{	return m_per_monitor;	}}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 창이 놓인 모니터의 배율. 모니터별 배율이 아니면 시스템 배율
		/// </summary>
		static public float GetWindowDpiRatio(IntPtr hwnd)
		{
			if(m_per_monitor && (hwnd != IntPtr.Zero)){
				try{
					uint	dpi	= get_dpi_for_window(hwnd);
					if(dpi >= 48)	return dpi / 96.0f;
				}catch{
				}
			}
			return GetDpiRatio();
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 메인 창이 놓인 모니터의 배율을 알린다(창이 다른 배율의 모니터로 옮겨졌을 때).
		/// 그리기와 새로 여는 창의 크기가 이 값을 따른다
		/// </summary>
		static public void SetDpiRatio(float ratio)
		{
			if(ratio < 0.5f)	return;
			m_dpi_ratio	= ratio;
		}

		//-------------------------------------------------------------------------
		/// <summary>
		/// 목록(ListView)과 나무(TreeView)를 이중 버퍼로 그리게 한다. root 아래의 것을 모두 찾아 켠다.
		/// 켜지 않으면 줄을 다시 그릴 때마다 지웠다 그려 깜박인다(사용자 요청 2026-12-25).
		/// 컨트롤을 모두 만든 뒤에 부를 것
		/// </summary>
		static public void SetDoubleBuffered(Control root)
		{
			if(root == null)	return;
			try{
				if(root is ListView){
					typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(root, true, null);
				}else if(root is TreeView){
					// TVM_SETEXTENDEDSTYLE, TVS_EX_DOUBLEBUFFER. 창 핸들이 다시 만들어지면 풀리므로 그때마다 다시 켠다
					TreeView	tree	= (TreeView)root;
					EventHandler	set	= delegate{
						send_message(tree.Handle, 0x112C, (IntPtr)0x0004, (IntPtr)0x0004);
					};
					tree.HandleCreated	+= set;
					if(tree.IsHandleCreated)	set(tree, EventArgs.Empty);
				}
			}catch{
			}
			if((root is ListView) || (root is TreeView))	follow_dpi(root);
			foreach(Control c in root.Controls)	SetDoubleBuffered(c);
		}

		// 창이 배율이 다른 모니터로 옮겨지면 목록의 칸 너비와 나무의 줄 높이를 그 배율에 맞춘다
		// (창과 글자는 WinForms 가 맞추지만 이 둘은 그대로 남는다)
		static private System.Collections.Generic.List<Control>	m_no_follow	= new System.Collections.Generic.List<Control>();
		/// <summary>배율이 바뀌면 스스로 칸을 다시 만드는 목록은 건드리지 않게 한다</summary>
		static public void NoFollowDpi(Control c)
		{
			if(!m_no_follow.Contains(c))	m_no_follow.Add(c);
		}
		static private void follow_dpi(Control c)
		{
			if(!m_per_monitor || m_follow.ContainsKey(c))	return;
			// 배치는 시스템 배율로 한다(GetSystemDpiRatio). 다른 배율의 모니터에 뜬 창은 FixNewFormsDpi 가 맞춘다
			m_follow[c]	= (int)Math.Round(GetSystemDpiRatio() * 96);
			c.Disposed	+= delegate{	m_follow.Remove(c);	};
			c.DpiChangedAfterParent	+= delegate{	scale_follow(c, c.DeviceDpi);	};
		}
		static private System.Collections.Generic.Dictionary<Control, int>	m_follow	= new System.Collections.Generic.Dictionary<Control, int>();
		static private void scale_follow(Control c, int now)
		{
			int	last;
			if(!m_follow.TryGetValue(c, out last) || (now <= 0) || (now == last))	return;
			m_follow[c]	= now;
			if(m_no_follow.Contains(c))	return;
			float		rate	= (float)now / last;
			ListView	list	= c as ListView;
			if(list != null){
				foreach(ColumnHeader h in list.Columns){
					if(h.Width > 0)	h.Width = Math.Max(1, (int)Math.Round(h.Width * rate));
				}
			}
			TreeView	tree	= c as TreeView;
			if(tree != null)	tree.ItemHeight = Math.Max(1, (int)Math.Round(tree.ItemHeight * rate));
		}
		static private void scale_follow_all(Control root, int now)
		{
			scale_follow(root, now);
			foreach(Control c in root.Controls)	scale_follow_all(c, now);
		}
		[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessage")]
		private static extern IntPtr send_message(IntPtr hwnd, int msg, IntPtr wparam, IntPtr lparam);

		//-------------------------------------------------------------------------
		/// <summary>
		/// DPI 스케일링 배율을 얻는다
		/// </summary>
		/// <returns>배율</returns>
		static public float GetDpiRatio()
		{
			// 매 프레임 여러 번 불리므로 한 번만 조사한다. 메인 창이 배율이 다른 모니터로 가면 SetDpiRatio 로 바뀐다
			if(m_dpi_ratio <= 0)	m_dpi_ratio = GetSystemDpiRatio();
			return m_dpi_ratio;
		}
		static private float	m_dpi_ratio	= 0;

		//-------------------------------------------------------------------------
		/// <summary>
		/// 시스템(주 모니터)의 배율. WinForms 창은 글꼴이 이 배율로 만들어지므로 배치도 이 값으로 한다.
		/// 다른 배율의 모니터에 뜨면 FixNewFormsDpi 가 창 전체를 그 배율로 맞춘다
		/// </summary>
		static public float GetSystemDpiRatio()
		{
			if(m_system_ratio <= 0){
				using(Graphics g = Graphics.FromHwnd(IntPtr.Zero)){
					m_system_ratio	= g.DpiX / 96.0f;
				}
			}
			return m_system_ratio;
		}
		static private float	m_system_ratio	= 0;

		//-------------------------------------------------------------------------
		/// <summary>
		/// 새로 뜬 창이 시스템 배율과 다른 모니터에 있으면 창 전체(글꼴, 컨트롤의 자리)를 그 모니터의 배율로 맞춘다.
		/// WinForms 는 창이 모니터 사이를 옮겨 갈 때만 맞추고, 처음부터 다른 배율의 모니터에 뜬 창은 그대로 둔다.
		/// 그래서 "시스템 배율에서 옮겨 왔다"는 알림을 한 번 보내 같은 처리를 하게 한다.
		/// 메인 루프와 Application.Idle 에서 부른다
		/// </summary>
		static public void FixNewFormsDpi()
		{
			if(!m_per_monitor)	return;
			try{
				int	sys	= (int)Math.Round(GetSystemDpiRatio() * 96);
				for(int i=0; i<Application.OpenForms.Count; i++){
					Form	f	= Application.OpenForms[i];
					if(!f.IsHandleCreated || !f.Visible || m_fixed_forms.Contains(f))	continue;
					m_fixed_forms.Add(f);
					Form	closed	= f;
					f.Disposed	+= delegate{	m_fixed_forms.Remove(closed);	};
					int		now	= (int)get_dpi_for_window(f.Handle);
					// 글꼴을 따로 정한 컨트롤 가운데 아직 보이지 않은 것(설정 창의 다른 쪽 등)은 WinForms 가 글꼴을 맞추지 않는다
					Dictionary<Control, float>	fonts	= new Dictionary<Control, float>();
					collect_fonts(f, fonts);
					int		last	= sys;
					f.DpiChanged	+= delegate(object s, DpiChangedEventArgs e){
						int	old	= last, next	= e.DeviceDpiNew;
						last	= next;
						closed.BeginInvoke(new MethodInvoker(delegate{	fix_fonts(fonts, old, next, sys);	settle(closed, old, next, sys);	}));
					};
					if(now >= 48)	closed.BeginInvoke(new MethodInvoker(delegate{	settle(closed, sys, last, sys);	}));
					if((now < 48) || (now == sys))	continue;
					// 뜨는 동안에 이미 그 모니터로 옮겨져 WinForms 가 맞춘 창(핸들을 먼저 만든 설정 창 등).
					// 또 맞추면 두 번 줄어든다(사용자 지적 2026-12-31). 창의 글꼴이 배율만큼 바뀌어 있는지로 안다
					if(Math.Abs(f.Font.Size - Control.DefaultFont.Size * now / sys) < 0.3f){
						foreach(Control c in new List<Control>(fonts.Keys)){
							// 보이지 않아 맞추지 못한 글꼴은 그대로 두고, 이미 바뀐 것은 시스템 배율의 크기로 적어 둔다
							bool	is_done	= (now < sys)? fonts[c] <= 8.1f: fonts[c] > 11.5f;
							if(is_done)	fonts[c]	= fonts[c] * sys / now;
						}
						closed.BeginInvoke(new MethodInvoker(delegate{	fix_fonts(fonts, sys, now, sys);	}));
						scale_follow_all(f, now);
						last	= now;
						continue;
					}

					FieldInfo	field	= typeof(Control).GetField("deviceDpi", BindingFlags.Instance | BindingFlags.NonPublic);
					if(field == null)	continue;
					field.SetValue(f, sys);
					// 기억해 둔 크기로 뜨는 창(KeepSizeOnDpiFix)은 크기를 그대로 두고, 나머지는 배율만큼 바꾼다
					Rectangle	b		= f.Bounds;
					bool		keep	= m_keep_size.Contains(f);
					rect		r		= new rect();
					r.left		= b.Left;
					r.top		= b.Top;
					r.right		= b.Left + (keep? b.Width: (int)Math.Round(b.Width * (double)now / sys));
					r.bottom	= b.Top + (keep? b.Height: (int)Math.Round(b.Height * (double)now / sys));
					send_dpi_changed(f.Handle, 0x02E0, (IntPtr)((now << 16) | now), ref r);
					scale_follow_all(f, now);		// 컨트롤은 이미 그 모니터의 배율로 알고 있어 스스로는 맞추지 않는다
				}
			}catch{
			}
		}
		// 글꼴을 따로 정한 컨트롤과 시스템 배율에서의 크기. 창 자신의 글꼴은 WinForms 가 맞춘다
		static private readonly MethodInfo	m_is_font_set	= typeof(Control).GetMethod("IsFontSet", BindingFlags.Instance | BindingFlags.NonPublic);
		static private void collect_fonts(Control root, Dictionary<Control, float> fonts)
		{
			if(m_is_font_set == null)	return;
			foreach(Control c in root.Controls){
				if(!(c is Form) && (bool)m_is_font_set.Invoke(c, null))	fonts[c]	= c.Font.Size;
				collect_fonts(c, fonts);
			}
		}
		/*-------------------------------------------------------------------------
		 배율을 맞춘 뒤의 마무리(사용자 지적 2027-01-01: 100% 모니터에서 어떤 글자는 두 번 줄고 어떤 글자는 그대로 크다)
		 WinForms 는 숨은 쪽의 글꼴을 빠뜨리거나 두 번 바꾼다. 앱이 쓰는 글꼴은 9 와 9.75 뿐이므로,
		 지금 크기가 어느 것이 몇 번 바뀐 값인지 찾아 바른 크기로 되돌린다. 이름표의 크기도 글자에 다시 맞춘다
		---------------------------------------------------------------------------*/
		static private readonly float[]	BASE_FONTS	= new float[]{ 9, 9.75f };
		static private void settle(Form f, int old, int now, int sys)
		{
			if(f.IsDisposed)	return;
			float[]	r	= new float[]{ 1, (float)now / sys, (float)old / sys };
			settle_fonts(f, r, r[1]);
			if((now != sys) || (old != sys)){
				settle_controls(f);
				watch_pages(f);
			}
		}
		static private void settle_fonts(Control root, float[] r, float target)
		{
			foreach(Control c in root.Controls){
				if((m_is_font_set != null) && !(c is Form) && (bool)m_is_font_set.Invoke(c, null)){
					Font	f	= c.Font;
					float	size	= 0, best	= 0.12f;
					foreach(float b in BASE_FONTS)	foreach(float x in r)	foreach(float y in r){
						float	d	= Math.Abs(f.Size - b * x * y);
						if(d < best){	best	= d;	size	= b * target;	}
					}
					if((size > 0) && (Math.Abs(f.Size - size) > 0.12f))	c.Font	= new Font(f.FontFamily, size, f.Style, f.Unit, f.GdiCharSet);
				}
				settle_fonts(c, r, target);
			}
		}
		// 이름표·체크 상자는 크기를, 글 상자·고르는 상자는 글꼴을 다시 넣는다(앞 배율의 글꼴로 그려지는 것이 있다)
		static private void settle_controls(Control root)
		{
			foreach(Control c in root.Controls){
				if((c is Label) || (c is ButtonBase)){
					if(c.AutoSize && (c.Dock == DockStyle.None)){	c.AutoSize	= false;	c.AutoSize	= true;	}
				}else if((c is TextBoxBase) || (c is ComboBox)){
					bool	is_set	= (m_is_font_set != null) && (bool)m_is_font_set.Invoke(c, null);
					Font	f		= c.Font;
					c.Font			= new Font(f.FontFamily, f.Size + 1, f.Style, f.Unit, f.GdiCharSet);
					c.Font			= is_set? f: null;
				}
				settle_controls(c);
			}
		}
		// 숨어 있던 쪽은 처음 보일 때 다시 맞춘다(보이지 않는 동안에는 맞춰지지 않는다)
		static private void watch_pages(Control root)
		{
			foreach(Control c in root.Controls){
				if((c is ScrollableControl) && !c.Visible){
					Control			page	= c;
					EventHandler	proc	= null;
					proc	= delegate{
						if(!page.Visible || !page.IsHandleCreated)	return;
						page.VisibleChanged	-= proc;
						page.BeginInvoke(new MethodInvoker(delegate{	if(!page.IsDisposed)	settle_controls(page);	}));
					};
					page.VisibleChanged	+= proc;
				}
				watch_pages(c);
			}
		}
		// 앞 배율의 크기 그대로 남은 글꼴만 새 배율로 바꾼다
		static private void fix_fonts(Dictionary<Control, float> fonts, int old, int now, int sys)
		{
			if(old == now)	return;
			foreach(KeyValuePair<Control, float> i in fonts){
				if(i.Key.IsDisposed)	continue;
				Font	f	= i.Key.Font;
				if(Math.Abs(f.Size - i.Value * old / sys) > 0.3f)	continue;
				i.Key.Font	= new Font(f.FontFamily, i.Value * now / sys, f.Style, f.Unit, f.GdiCharSet);
			}
		}
		static private System.Collections.Generic.List<Form>	m_fixed_forms	= new System.Collections.Generic.List<Form>();
		static private System.Collections.Generic.List<Form>	m_keep_size		= new System.Collections.Generic.List<Form>();
		/// <summary>
		/// 떠 있는 창 안에서 크기를 다시 정할 때 쓸 배율. 창을 만들 때는 시스템 배율로 배치하지만,
		/// 뜬 뒤에는 창이 놓인 모니터의 배율로 맞춰져 있다
		/// </summary>
		static public float GetLayoutDpiRatio(Form f)
		{
			if(m_per_monitor && (f != null) && f.IsHandleCreated && m_fixed_forms.Contains(f))	return f.DeviceDpi / 96.0f;
			return GetSystemDpiRatio();
		}
		/// <summary>크기를 기억했다가 되돌리는 창. 처음 뜰 때 배율을 맞추면서 크기는 바꾸지 않는다</summary>
		static public void KeepSizeOnDpiFix(Form f)
		{
			if(!m_keep_size.Contains(f))	m_keep_size.Add(f);
		}
		[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
		private struct rect{	public int left, top, right, bottom;	}
		[System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SendMessage")]
		private static extern IntPtr send_dpi_changed(IntPtr hwnd, int msg, IntPtr wparam, ref rect lparam);
	}
}
