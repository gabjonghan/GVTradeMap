/*-------------------------------------------------------------------------

 로그인할 때의 "월드"·"캐릭터" 목록을 읽는다 (사용자 요청 2026-12-31. 사용자가 준 화면으로 치수를 쟀다)

   월드 목록   : 초록 줄이 고른 월드 = 지금 들어가는 서버. 한 줄이 32 픽셀
   캐릭터 목록 : 한 줄이 56 픽셀. 윗줄에 이름, 아랫줄 왼쪽에 서버, 오른쪽에 국가
                 서버는 크로스 서버로 와 있는 캐릭터에만 적혀 있고 그것이 원래 서버다. 없으면 이 월드가 원래 서버다
 어느 쪽이든 고른 줄이 초록이므로 그 줄의 높이로 어느 목록인지 안다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;

namespace gvtrademap_cs
{
	static public class gvo_login_reader
	{
		public class row
		{
			public string				name;
			public GvoWorldInfo.Country	country;
			public GvoWorldInfo.Server	home	= GvoWorldInfo.Server.Unknown;		// 적혀 있지 않으면 Unknown
			public bool					is_selected;
		}
		public delegate string name_reader(Rectangle area);

		private const int	WORLD_ROW	= 32, CHAR_ROW = 56;
		static private readonly GvoWorldInfo.Server[]	SERVERS	= new GvoWorldInfo.Server[]{ GvoWorldInfo.Server.Helene, GvoWorldInfo.Server.Polaris, GvoWorldInfo.Server.Eirene };
		static private readonly GvoWorldInfo.Country[]	COUNTRIES	= new GvoWorldInfo.Country[]{
			GvoWorldInfo.Country.England, GvoWorldInfo.Country.Spain, GvoWorldInfo.Country.Portugal, GvoWorldInfo.Country.Netherlands,
			GvoWorldInfo.Country.France, GvoWorldInfo.Country.Venezia, GvoWorldInfo.Country.Turkey };

		static public bool IsTeal(Color c)
		{
			return (c.G > 120) && (c.G - c.R > 70) && (c.B - c.R > 50) && (c.G - c.B < 30);
		}
		// 고른 줄. 없으면 Empty
		static public Rectangle FindSelected(Bitmap full)
		{
			for(int y=8; y<full.Height; y+=12){
				int	count	= 0, first = -1;
				for(int x=0; x<full.Width; x+=8){
					if(IsTeal(full.GetPixel(x, y))){	if(first < 0)	first	= x;	count++;	}
					else if(count < 20){	count	= 0;	first	= -1;	}		// 이어져 있어야 한다(글자 사이는 봐준다)
				}
				if(count < 24)	continue;
				int	left = first, right = first, top = y, bottom = y;
				// 캐릭터 줄의 왼쪽에는 배 그림이 있다. 그림 위의 맨 윗줄에서 왼쪽 끝을 재고, 글자에 걸리지 않는 거기서 아래를 잰다
				while((top > 0) && IsTeal(full.GetPixel(first, top - 1)))	top--;
				while((left > 0) && IsTeal(full.GetPixel(left - 1, top + 1)))	left--;
				while((bottom < full.Height - 1) && IsTeal(full.GetPixel(left + 1, bottom + 1)))	bottom++;
				for(int x=left; (x<full.Width) && (x<left+420); x++){	if(IsTeal(full.GetPixel(x, top + 1)))	right	= x;	}
				return Rectangle.FromLTRB(left, top, right + 1, bottom + 1);
			}
			return Rectangle.Empty;
		}
		static public bool IsWorld(Rectangle sel){	return (Math.Abs(sel.Height - WORLD_ROW) <= 3) && (sel.Width >= 200);	}
		static public bool IsChars(Rectangle sel){	return (Math.Abs(sel.Height - CHAR_ROW) <= 3) && (sel.Width >= 280);	}

		static private GvoWorldInfo.Server read_server(Bitmap full, Rectangle area)
		{
			string	n	= gvo_text_match.MatchText(full, area, Array.ConvertAll<GvoWorldInfo.Server, string>(SERVERS, GvoWorldInfo.GetServerString));
			return (n == null)? GvoWorldInfo.Server.Unknown: GvoWorldInfo.GetServerFromString(n);
		}
		static public GvoWorldInfo.Server ReadWorld(Bitmap full, Rectangle sel)
		{
			return read_server(full, new Rectangle(sel.X, sel.Y, 160, sel.Height));
		}
		// 보이는 줄 모두. 국가가 읽힌 줄만 캐릭터로 본다
		static public List<row> ReadChars(Bitmap full, Rectangle sel, name_reader read)
		{
			List<row>	r	= new List<row>();
			string[]	names	= Array.ConvertAll<GvoWorldInfo.Country, string>(COUNTRIES, GvoWorldInfo.GetCountryString);
			for(int k=-4; k<=4; k++){
				Rectangle	line	= new Rectangle(sel.X, sel.Y + CHAR_ROW * k, sel.Width, sel.Height);
				if((line.Top < 0) || (line.Bottom > full.Height))	continue;
				string	country	= gvo_text_match.MatchText(full, new Rectangle(line.Right - 150, line.Y + 26, 140, 26), names);
				if(country == null)	continue;
				string	name	= read(new Rectangle(line.X + 52, line.Y + 5, 190, 26));
				if(name == null)	continue;
				row	x	= new row();
				x.name			= name;
				x.country		= GvoWorldInfo.GetCountryFromString(country);
				x.home			= read_server(full, new Rectangle(line.X + 52, line.Y + 26, 100, 26));
				x.is_selected	= k == 0;
				r.Add(x);
			}
			return r;
		}
	}
}
