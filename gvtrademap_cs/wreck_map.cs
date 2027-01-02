/*-------------------------------------------------------------------------

 침몰선 조각지도의 자리
 게임 화면의 조각지도가 나타내는 범위를 지도에 네모로 그린다(사용자 요청 2026-12-31)
 배가 그 안의 어디인지는 조각지도에 나오지 않으므로 범위만 보인다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using directx;
using Utility;

namespace gvtrademap_cs
{
	public class wreck_map
	{
		// 찾은 자리 하나. 지도에서 감춰도 목록에는 남는다(사용자 요청 2026-12-31)
		public class entry
		{
			public RectangleF	area;
			public int			stars;
			public DateTime		time;
			public bool			is_shown	= true;
			public Point Center
			{
				get{
					int	x	= (int)(area.X + area.Width / 2);
					return new Point((x + def.GAME_WIDTH) % def.GAME_WIDTH, (int)(area.Y + area.Height / 2));
				}
			}
		}
		private readonly gvt_lib	m_lib;
		public readonly List<entry>	List	= new List<entry>();		// 새 것부터

		private const string	FILE	= def.SEAROUTE_PATH + "wreck.txt";
		private const int		MAX		= 50;

		public wreck_map(gvt_lib lib)
		{
			m_lib	= lib;
			try{
				if(!File.Exists(FILE))	return;
				CultureInfo	c	= CultureInfo.InvariantCulture;
				foreach(string line in safe_file.ReadLines(FILE)){
					string[]	a	= line.Trim().Split('\t');
					if(a.Length < 6)	continue;
					entry	e	= new entry();
					e.area	= new RectangleF(float.Parse(a[0], c), float.Parse(a[1], c), float.Parse(a[2], c), float.Parse(a[3], c));
					e.stars	= int.Parse(a[4], c);
					e.time	= DateTime.ParseExact(a[5], "yyyy-MM-dd HH:mm", c);
					e.is_shown	= (a.Length < 7) || (a[6] != "0");
					List.Add(e);
				}
			}catch{
				// 읽은 데까지만 쓴다
			}
		}
		// 새로 찾은 자리를 맨 위에 넣는다. 같은 조각지도를 다시 읽은 것이면 때만 고친다
		public entry Add(gvo_map_reader.wreck w)
		{
			entry	n	= new entry();
			n.area	= w.area;
			n.stars	= w.stars;
			foreach(entry e in List){
				if((e.stars != n.stars) || (Math.Abs(e.Center.X - n.Center.X) > 40) || (Math.Abs(e.Center.Y - n.Center.Y) > 40))	continue;
				n	= e;
				break;
			}
			List.Remove(n);
			List.Insert(0, n);
			if(List.Count > MAX)	List.RemoveAt(MAX);
			n.time		= DateTime.Now;
			n.is_shown	= true;
			Save();
			return n;
		}
		public void Remove(entry e)
		{
			List.Remove(e);
			Save();
		}
		public void Show(entry e, bool is_shown)
		{
			e.is_shown	= is_shown;
			Save();
		}
		public bool IsAnyShown{	get{	return List.Exists(delegate(entry e){	return e.is_shown;	});	}}
		public void ShowAll(bool is_shown)
		{
			foreach(entry e in List)	e.is_shown	= is_shown;
			Save();
		}
		public void Save()
		{
			try{
				CultureInfo		c	= CultureInfo.InvariantCulture;
				List<string>	lines	= new List<string>();
				foreach(entry e in List){
					lines.Add(String.Join("\t", new string[]{ e.area.X.ToString("0", c), e.area.Y.ToString("0", c), e.area.Width.ToString("0", c), e.area.Height.ToString("0", c),
						e.stars.ToString(c), e.time.ToString("yyyy-MM-dd HH:mm", c), e.is_shown? "1": "0" }));
				}
				safe_file.WriteLines(FILE, lines.ToArray());
			}catch{
				// 이번 실행에서만 쓴다
			}
			m_lib.device.SetMustDrawFlag();
		}
		private RectangleF	m_draw_area;
		public void Draw()
		{
			foreach(entry e in List){
				if(!e.is_shown)	continue;
				m_draw_area	= e.area;
				m_lib.loop_image.EnumDrawCallBack(new LoopXImage.DrawHandler(draw_proc), 0);
			}
		}
		private void draw_proc(Vector2 offset, LoopXImage image)
		{
			float	rate	= image.ImageSize.X / (float)def.GAME_WIDTH;
			float	t		= Math.Max(2, (float)Math.Round(2 * Useful.GetDpiRatio()));
			int		color	= Color.FromArgb(230, 200, 40, 120).ToArgb();
			for(int shift=-1; shift<=1; shift++){
				Vector2	a	= image.GlobalPos2LocalPos(new Vector2(m_draw_area.Left * rate + shift * image.ImageSize.X, m_draw_area.Top * rate), offset);
				Vector2	b	= image.GlobalPos2LocalPos(new Vector2(m_draw_area.Right * rate + shift * image.ImageSize.X, m_draw_area.Bottom * rate), offset);
				if((b.X < 0) || (a.X > m_lib.device.client_size.X))	continue;
				m_lib.device.DrawFillRect(new Vector3(a.X, a.Y, 0.1f), new Vector2(b.X - a.X, t), color);
				m_lib.device.DrawFillRect(new Vector3(a.X, b.Y - t, 0.1f), new Vector2(b.X - a.X, t), color);
				m_lib.device.DrawFillRect(new Vector3(a.X, a.Y, 0.1f), new Vector2(t, b.Y - a.Y), color);
				m_lib.device.DrawFillRect(new Vector3(b.X - t, a.Y, 0.1f), new Vector2(t, b.Y - a.Y), color);
			}
		}
	}
}
