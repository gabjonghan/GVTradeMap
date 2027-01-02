/*-------------------------------------------------------------------------

 품목 하나의 시세를 지도에 말풍선으로 보인다
 (사용자 요청 2026-12-27: 모든 도시에 다 붙이면 너무 많으니 문화권별로)
 시세를 아는 도시(market_price. 이레 보관)에만 붙는다. 매각 시세가 있으면 그것을,
 없으면 매입 시세를 "구입"을 붙여 쓴다. 3시간이 넘은 값은 흐리게 그린다.
 한 번에 MAX 곳까지만 그리고(새 것부터) 넘치면 단추에 "20/34곳"처럼 적는다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using directx;
using Utility;

namespace gvtrademap_cs
{
	public class price_bubbles
	{
		public const int	MAX			= 20;		// 한 번에 그리는 말풍선의 수
		public const int	ALL			= -1;		// 문화권을 가리지 않는다

		private class bubble
		{
			public GvoWorldInfo.Info	info;
			public market_price.entry	e;
		}

		private gvt_lib			m_lib;
		private GvoDatabase		m_db;
		private string			m_item		= "";
		private int				m_culture	= ALL;
		private List<bubble>	m_all		= new List<bubble>();		// 이 품목의 시세를 아는 도시 전부
		private List<bubble>	m_shown		= new List<bubble>();		// 문화권으로 거르고 MAX 까지 자른 것
		private int				m_match;								// 문화권으로 거른 수(자르기 전)
		private DateTime		m_built		= DateTime.MinValue;

		public bool IsOn{			get{	return m_item != "";	}}
		public string Item{			get{	return m_item;			}}
		public int Culture{			get{	return m_culture;		}}

		public price_bubbles(gvt_lib lib, GvoDatabase db)
		{
			m_lib	= lib;
			m_db	= db;
		}

		/*-------------------------------------------------------------------------
		 켜기 / 끄기
		 from: 메뉴를 연 도시. 그 문화권에 시세가 있으면 그 문화권부터 보인다
		---------------------------------------------------------------------------*/
		public void Show(string item, GvoWorldInfo.Info from)
		{
			m_item		= item ?? "";
			m_culture	= ALL;
			rebuild();
			if((from != null) && (m_all.Count > MAX) && Cultures.ContainsKey((int)from.CulturalSphere)){
				m_culture	= (int)from.CulturalSphere;
				rebuild();
			}
			m_lib.device.SetMustDrawFlag();
		}
		public void SetCulture(int culture)
		{
			m_culture	= culture;
			rebuild();
			m_lib.device.SetMustDrawFlag();
		}
		public void Clear()
		{
			m_item	= "";
			m_all.Clear();
			m_shown.Clear();
			m_lib.device.SetMustDrawFlag();
		}

		// 단추에 쓰는 글
		public string ButtonText{
			get{
				string	str	= "시세: " + m_item + " · " + CultureName(m_culture) + " ";
				str	+= (m_match > m_shown.Count)? m_shown.Count.ToString() + "/" + m_match.ToString() + "곳": m_shown.Count.ToString() + "곳";
				return str + " ▾";
			}
		}
		static public string CultureName(int culture)
		{
			return (culture == ALL)? "전체": GvoWorldInfo.GetCulturalSphereString((GvoWorldInfo.CulturalSphere)culture);
		}
		// 시세가 있는 문화권과 그 도시 수(메뉴용)
		public SortedDictionary<int, int> Cultures{
			get{
				SortedDictionary<int, int>	res	= new SortedDictionary<int, int>();
				foreach(bubble b in m_all){
					int	c	= (int)b.info.CulturalSphere;
					int	n;
					res.TryGetValue(c, out n);
					res[c]	= n + 1;
				}
				return res;
			}
		}
		public int TotalCount{		get{	return m_all.Count;	}}

		/*-------------------------------------------------------------------------
		 보일 도시를 다시 모은다(시세가 새로 들어오므로 몇 초마다)
		---------------------------------------------------------------------------*/
		private void rebuild()
		{
			m_built	= DateTime.Now;
			m_all.Clear();
			m_shown.Clear();
			m_match	= 0;
			if(m_item == "")	return;

			Dictionary<string, bubble>	by_city	= new Dictionary<string, bubble>();
			foreach(market_price.entry e in m_db.MarketPrice.GetItem(m_item)){
				bubble	b;
				if(by_city.TryGetValue(e.city, out b)){
					// 매각이 먼저, 같으면 새 것
					if(b.e.is_sell && !e.is_sell)	continue;
					if((b.e.is_sell == e.is_sell) && (b.e.time >= e.time))	continue;
					b.e	= e;
					continue;
				}
				GvoWorldInfo.Info	info	= m_db.World.FindInfo(e.city);
				if(info == null)	continue;
				b		= new bubble();
				b.info	= info;
				b.e		= e;
				by_city[e.city]	= b;
			}
			m_all.AddRange(by_city.Values);
			m_all.Sort(delegate(bubble a, bubble b){	return b.e.time.CompareTo(a.e.time);	});
			foreach(bubble b in m_all){
				if((m_culture != ALL) && ((int)b.info.CulturalSphere != m_culture))	continue;
				m_match++;
				if(m_shown.Count < MAX)	m_shown.Add(b);
			}
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		public void Draw()
		{
			if(!IsOn)	return;
			if((DateTime.Now - m_built).TotalSeconds > 5)	rebuild();
			if(m_shown.Count == 0)	return;
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 64f);
		}

		static private string text_of(market_price.entry e)
		{
			string	str	= (e.percent > 0)? e.percent.ToString() + "%": e.PriceText;
			switch(e.tr){
			case market_price.trend.up:		str	+= "↑";	break;
			case market_price.trend.down:	str	+= "↓";	break;
			}
			return e.is_sell? str: "구입 " + str;
		}

		private void draw_proc(Vector2 offset, LoopXImage image)
		{
			float	dpi		= Useful.GetDpiRatio();
			int		pad		= (int)Math.Round(3 * dpi);
			int		lift	= (int)Math.Round(10 * dpi);
			foreach(bubble b in m_shown){
				Vector2	p	= image.GlobalPos2LocalPos(new Vector2(b.info.position.X, b.info.position.Y), offset);
				if((p.X < -100) || (p.X > m_lib.device.client_size.X + 100) || (p.Y < -50) || (p.Y > m_lib.device.client_size.Y + 50))	continue;

				string		str		= text_of(b.e);
				Rectangle	size	= m_lib.device.MeasureText(font_type.ui, str, Color.Black);
				int			w		= size.Width + pad * 2;
				int			h		= size.Height + pad;
				int			x		= (int)p.X - w / 2;
				int			y		= (int)p.Y - lift - h;
				bool		is_old	= b.e.IsOld;
				// 오름은 주황, 내림은 청록 테두리(게임의 화살표와 같은 쪽). 오래된 값은 흐리게
				Color		line	= (b.e.tr == market_price.trend.unknown)? Color.FromArgb(255, 90, 90, 90): b.e.Color;
				int			alpha	= is_old? 150: 245;
				m_lib.device.DrawFillRect(new Vector3(x, y, 0.2f), new Vector2(w, h), Color.FromArgb(alpha, 255, 255, 245).ToArgb());
				m_lib.device.DrawLineRect(new Vector3(x, y, 0.2f), new Vector2(w, h), Color.FromArgb(is_old? 140: 255, line).ToArgb());
				// 도시를 가리키는 꼬리
				m_lib.device.DrawFillRect(new Vector3((int)p.X - 1, y + h, 0.2f), new Vector2(2, lift - (int)Math.Round(4 * dpi)), Color.FromArgb(is_old? 140: 255, line).ToArgb());
				m_lib.device.DrawText(font_type.ui, str, x + pad, y + pad / 2 - 1, is_old? Color.FromArgb(255, 120, 120, 120): Color.FromArgb(255, 20, 20, 20));
			}
		}

		/*-------------------------------------------------------------------------
		 말풍선 위의 툴팁
		---------------------------------------------------------------------------*/
		public string GetToolTipString(Point pos)
		{
			if(!IsOn)	return null;
			float	dpi		= Useful.GetDpiRatio();
			foreach(bubble b in m_shown){
				Vector2	p	= m_lib.loop_image.AjustLocalPos(m_lib.loop_image.GlobalPos2LocalPos(new Vector2(b.info.position.X, b.info.position.Y)));
				Rectangle	size	= m_lib.device.MeasureText(font_type.ui, text_of(b.e), Color.Black);
				int			w		= size.Width + (int)(6 * dpi);
				int			h		= size.Height + (int)(3 * dpi);
				Rectangle	r		= new Rectangle((int)p.X - w / 2, (int)p.Y - (int)(10 * dpi) - h, w, h);
				if(!r.Contains(pos))	continue;
				return b.info.Name + "  " + m_item + " " + b.e.KindText + "\n" + b.e.PercentText + "  " + b.e.PriceText
						+ "\n" + b.e.time.ToString("M/d HH:mm") + " (" + b.e.ElapsedText + ")"
						+ "\n" + ((b.e.source == "")? "내가 읽음": "공유: " + b.e.source);
			}
			return null;
		}
	}
}
