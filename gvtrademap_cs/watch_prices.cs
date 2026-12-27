/*-------------------------------------------------------------------------

 관심 품목의 시세를 도시마다 다섯 칸으로 보인다
 (사용자 결정 2026-12-27: 문화권마다 관심 품목을 5개까지 따로 정해 두고, 그 문화권의 도시는
  같은 순서의 다섯 칸으로 그 품목의 시세를 보인다. 이름표 상자(칩)는 쓰지 않는다)
 칸은 도시 기호 바로 아래에 붙는다. 빨강 오름, 파랑 내림, 진회색 추세 모름, 옅은 회색 시세 모름.
 매각 시세가 있으면 그것을, 없으면 매입 시세를 쓴다. 3시간이 넘은 값은 흐리게 그린다.
 배율에 따라: 60% 미만 점 다섯 개 → 숫자 칸 → 170% 이상 품목 이름과 숫자가 든 칸.
 관심 품목은 temp\watch_items.txt 에 "문화권<탭>품목<탭>품목…" 으로 둔다(첫 줄 "#off" 는 표시 끔).

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using directx;
using Utility;

namespace gvtrademap_cs
{
	public class watch_prices
	{
		public const int	MAX_ITEMS	= 5;
		private const float	SCALE_CELL	= 0.6f;		// 이 배율부터 숫자 칸
		private const float	SCALE_NAME	= 1.7f;		// 이 배율부터 품목 이름도

		private class city
		{
			public GvoWorldInfo.Info		info;
			public string[]					items;
			public market_price.entry[]		e	= new market_price.entry[MAX_ITEMS];
		}

		private gvt_lib			m_lib;
		private GvoDatabase		m_db;
		private string			m_file;
		private bool			m_is_show	= true;
		private Dictionary<int, List<string>>	m_items	= new Dictionary<int, List<string>>();
		private Dictionary<GvoWorldInfo.Info, city>	m_cities	= new Dictionary<GvoWorldInfo.Info, city>();
		private DateTime		m_built		= DateTime.MinValue;
		private string			m_signature	= "";

		// 칸을 그릴 도시가 달라졌을 때(이름 자리를 다시 정하게)
		public Action			Changed;

		// 설정 창(범례)에서 켜고 끄기 위한 것
		static public watch_prices	Instance;
		public GvoDatabase Db{	get{	return m_db;	}}

		public bool IsShow{		get{	return m_is_show;	}}
		public bool HasItems{	get{	return m_items.Count > 0;	}}
		public bool IsOn{		get{	return m_is_show && HasItems;	}}

		public watch_prices(gvt_lib lib, GvoDatabase db, string file)
		{
			m_lib	= lib;
			m_db	= db;
			m_file	= file;
			Instance	= this;
			load();
		}

		public List<string> GetItems(int culture)
		{
			List<string>	list;
			return m_items.TryGetValue(culture, out list)? new List<string>(list): new List<string>();
		}
		public void SetItems(int culture, List<string> items)
		{
			List<string>	list	= new List<string>();
			foreach(string i in items){
				string	n	= (i ?? "").Trim();
				if((n == "") || list.Contains(n) || (list.Count >= MAX_ITEMS))	continue;
				list.Add(n);
			}
			if(list.Count == 0)	m_items.Remove(culture);
			else				m_items[culture]	= list;
		}
		public void SetShow(bool is_show){	m_is_show	= is_show;	}
		// 설정을 바꾼 뒤에 부른다
		public void Apply()
		{
			save();
			m_built	= DateTime.MinValue;
			rebuild();
			m_lib.device.SetMustDrawFlag();
		}
		// 그 문화권의 관심 품목에 넣거나 뺀다. 넣었으면 true, 가득 차서 못 넣었으면 null
		public bool? Toggle(int culture, string item)
		{
			List<string>	list	= GetItems(culture);
			bool?			res;
			if(list.Remove(item))	res	= false;
			else if(list.Count >= MAX_ITEMS)	return null;
			else{	list.Add(item);	res	= true;	}
			SetItems(culture, list);
			Apply();
			return res;
		}
		public bool Contains(int culture, string item)
		{
			List<string>	list;
			return m_items.TryGetValue(culture, out list) && list.Contains(item);
		}

		private void load()
		{
			try{
				if(!File.Exists(m_file))	return;
				foreach(string line in File.ReadAllLines(m_file, Encoding.UTF8)){
					if(line == "#off"){	m_is_show	= false;	continue;	}
					string[]	c	= line.Split('\t');
					int			culture;
					if((c.Length < 2) || !int.TryParse(c[0], out culture))	continue;
					List<string>	list	= new List<string>();
					for(int i=1; i<c.Length; i++)	list.Add(c[i]);
					SetItems(culture, list);
				}
			}catch{
			}
		}
		private void save()
		{
			try{
				List<string>	lines	= new List<string>();
				if(!m_is_show)	lines.Add("#off");
				foreach(KeyValuePair<int, List<string>> kv in m_items){
					lines.Add(kv.Key.ToString() + "\t" + String.Join("\t", kv.Value.ToArray()));
				}
				Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(m_file)));
				File.WriteAllLines(m_file, lines.ToArray(), Encoding.UTF8);
			}catch{
			}
		}

		/*-------------------------------------------------------------------------
		 칸을 그릴 도시를 다시 모은다(시세가 새로 들어오므로 몇 초마다)
		 관심 품목의 시세를 하나라도 아는 도시만 칸을 그린다
		---------------------------------------------------------------------------*/
		private void rebuild()
		{
			m_built	= DateTime.Now;
			m_cities.Clear();
			StringBuilder	sig	= new StringBuilder();
			if(IsOn){
				foreach(GvoWorldInfo.Info info in m_db.World.Cities){
					List<string>	items;
					if(!m_items.TryGetValue((int)info.CulturalSphere, out items))	continue;
					city	c	= null;
					foreach(market_price.entry e in m_db.MarketPrice.Get(info.Name)){
						int	index	= items.IndexOf(e.item);
						if(index < 0)	continue;
						if(c == null){
							c		= new city();
							c.info	= info;
							c.items	= items.ToArray();
						}
						market_price.entry	old	= c.e[index];
						// 매각이 먼저, 같으면 새 것
						if((old != null) && ((old.is_sell && !e.is_sell) || ((old.is_sell == e.is_sell) && (old.time >= e.time))))	continue;
						c.e[index]	= e;
					}
					if(c == null)	continue;
					m_cities[info]	= c;
					sig.Append(info.Name).Append(c.items.Length).Append('|');
				}
			}
			if(sig.ToString() != m_signature){
				m_signature	= sig.ToString();
				if(Changed != null)	Changed();
			}
		}
		private void check_rebuild()
		{
			if((DateTime.Now - m_built).TotalSeconds > 5)	rebuild();
		}

		/*-------------------------------------------------------------------------
		 칸의 크기(화면 픽셀)
		---------------------------------------------------------------------------*/
		private void get_cell(float scale, out int w, out int h, out int gap)
		{
			float	dpi	= Useful.GetDpiRatio();
			int		th	= m_lib.device.MeasureText(font_type.ui, "0", Color.Black).Height;
			gap	= 1;
			if(scale < SCALE_CELL){
				w	= h	= (int)Math.Round(6 * dpi);
			}else if(scale < SCALE_NAME){
				w	= m_lib.device.MeasureText(font_type.ui, "100", Color.Black).Width + (int)Math.Round(3 * dpi);
				h	= th;
			}else{
				w	= m_lib.device.MeasureText(font_type.ui, "가나다", Color.Black).Width + (int)Math.Round(4 * dpi);
				h	= th * 2 - (int)Math.Round(2 * dpi);
			}
		}
		// 기호 아래에 칸이 차지하는 크기. 칸을 그리지 않는 도시는 빈 크기
		public SizeF GetReserve(GvoWorldInfo.Info info, float scale)
		{
			if(!IsOn)	return SizeF.Empty;
			check_rebuild();
			city	c;
			if(!m_cities.TryGetValue(info, out c))	return SizeF.Empty;
			int	w, h, gap;
			get_cell(scale, out w, out h, out gap);
			return new SizeF(c.items.Length * (w + gap) - gap, h);
		}
		private Rectangle get_rect(city c, Vector2 p, float scale, out int w, out int h, out int gap)
		{
			get_cell(scale, out w, out h, out gap);
			int	total	= c.items.Length * (w + gap) - gap;
			int	lift	= (int)Math.Round(7 * Useful.GetDpiRatio());
			return new Rectangle((int)p.X - total / 2, (int)p.Y + lift, total, h);
		}

		static private Color cell_color(market_price.entry e)
		{
			if(e == null)	return Color.FromArgb(150, 205, 205, 205);
			Color	c;
			switch(e.tr){
			case market_price.trend.up:		c	= Color.FromArgb(198, 40, 40);	break;
			case market_price.trend.down:	c	= Color.FromArgb(27, 95, 174);	break;
			default:						c	= Color.FromArgb(85, 85, 85);	break;
			}
			return Color.FromArgb(e.IsOld? 120: 240, c);
		}
		static private string value_of(market_price.entry e)
		{
			if(e == null)	return "–";
			return (e.percent > 0)? e.percent.ToString(): "?";
		}

		/*-------------------------------------------------------------------------
		 그리기
		---------------------------------------------------------------------------*/
		public void Draw()
		{
			if(!IsOn)	return;
			check_rebuild();
			if(m_cities.Count == 0)	return;
			m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 64f);
		}
		private void draw_proc(Vector2 offset, LoopXImage image)
		{
			float	scale	= image.ImageScale;
			int		white	= Color.FromArgb(230, 255, 255, 255).ToArgb();
			foreach(city c in m_cities.Values){
				Vector2	p	= image.GlobalPos2LocalPos(new Vector2(c.info.position.X, c.info.position.Y), offset);
				if((p.X < -200) || (p.X > m_lib.device.client_size.X + 200) || (p.Y < -80) || (p.Y > m_lib.device.client_size.Y + 80))	continue;
				int			w, h, gap;
				Rectangle	r	= get_rect(c, p, scale, out w, out h, out gap);
				// 칸 둘레의 흰 테
				m_lib.device.DrawFillRect(new Vector3(r.X - 1, r.Y - 1, 0.2f), new Vector2(r.Width + 2, r.Height + 2), white);
				for(int i=0; i<c.items.Length; i++){
					int					x	= r.X + i * (w + gap);
					market_price.entry	e	= c.e[i];
					m_lib.device.DrawFillRect(new Vector3(x, r.Y, 0.2f), new Vector2(w, h), cell_color(e).ToArgb());
					if(scale < SCALE_CELL)	continue;
					Color	ink	= (e == null)? Color.FromArgb(255, 110, 110, 110): Color.White;
					if(scale < SCALE_NAME){
						m_lib.device.DrawTextC(font_type.ui, value_of(e), x + w / 2, r.Y - 1, ink);
					}else{
						string	name	= c.items[i];
						if(name.Length > 3)	name	= name.Substring(0, 3);
						m_lib.device.DrawTextC(font_type.ui, name, x + w / 2, r.Y - 1, ink);
						m_lib.device.DrawTextC(font_type.ui, value_of(e), x + w / 2, r.Y + h / 2 - 1, ink);
					}
				}
			}
		}

		/*-------------------------------------------------------------------------
		 칸 위의 툴팁
		---------------------------------------------------------------------------*/
		public string GetToolTipString(Point pos)
		{
			if(!IsOn)	return null;
			float	scale	= m_lib.loop_image.ImageScale;
			foreach(city c in m_cities.Values){
				Vector2	p	= m_lib.loop_image.AjustLocalPos(m_lib.loop_image.GlobalPos2LocalPos(new Vector2(c.info.position.X, c.info.position.Y)));
				int			w, h, gap;
				Rectangle	r	= get_rect(c, p, scale, out w, out h, out gap);
				if(!r.Contains(pos))	continue;
				StringBuilder	sb	= new StringBuilder();
				sb.Append(c.info.Name).Append("  관심 품목 (").Append(GvoWorldInfo.GetCulturalSphereString(c.info.CulturalSphere)).Append(")");
				for(int i=0; i<c.items.Length; i++){
					market_price.entry	e	= c.e[i];
					sb.Append("\n").Append(i + 1).Append(". ").Append(c.items[i]).Append("  ");
					if(e == null)	sb.Append("시세 모름");
					else			sb.Append(e.KindText).Append(' ').Append(e.PercentText).Append("  ").Append(e.PriceText).Append("  (").Append(e.ElapsedText).Append(e.IsOld? ", 오래됨": "").Append(")");
				}
				return sb.ToString();
			}
			return null;
		}
	}
}
