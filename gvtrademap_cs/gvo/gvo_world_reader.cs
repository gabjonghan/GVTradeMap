/*-------------------------------------------------------------------------

 게임의 "서버 정보" 창을 읽는다 (2026-12-31. 사용자의 게임 화면으로 치수를 쟀다)

   왼쪽 위  : 월드 목록. 이름 앞에 출신(집)·현재(노란 표) 그림이 붙는다. 다른 월드에서 온 캐릭터가 있으면 "w19/폴라리스"처럼 나온다
   오른쪽 위: 고른(초록 줄) 월드의 월드 클락과 다음에 바뀌는 때
 "출신" 이라는 글자를 찾아 거기서 잰다

---------------------------------------------------------------------------*/
using System;
using System.Drawing;
using System.Globalization;

namespace gvtrademap_cs
{
	static public class gvo_world_reader
	{
		public class info
		{
			public GvoWorldInfo.Server	selected	= GvoWorldInfo.Server.Unknown;		// 월드 클락이 나온 월드
			public GvoWorldInfo.Server	current		= GvoWorldInfo.Server.Unknown;		// 지금 있는 월드
			public GvoWorldInfo.Server	home		= GvoWorldInfo.Server.Unknown;		// 출신
			public int					century, period;
			public DateTime				next	= DateTime.MinValue;
			public string Key{	get{	return selected.ToString() + current.ToString() + home.ToString() + century.ToString() + period.ToString() + next.Ticks.ToString();	}}
		}
		static private readonly GvoWorldInfo.Server[]	SERVERS	= new GvoWorldInfo.Server[]{ GvoWorldInfo.Server.Helene, GvoWorldInfo.Server.Polaris, GvoWorldInfo.Server.Eirene };

		static public info Read(Bitmap full)
		{
			Point	at;
			// 창은 화면 가운데에 뜬다
			if(!gvo_text_match.FindText(full, new Rectangle(full.Width / 2 - 340, full.Height / 2 - 140, 200, 200), "출신", out at))	return null;
			info		r		= new info();
			int			rows	= 0;
			string[]	names	= Array.ConvertAll<GvoWorldInfo.Server, string>(SERVERS, GvoWorldInfo.GetServerString);
			for(int i=0; i<3; i++){
				int		y	= at.Y - 82 + 20 * i;
				string	n	= gvo_text_match.MatchText(full, new Rectangle(at.X - 2, y - 3, 190, 22), names);
				if(n == null)	continue;
				GvoWorldInfo.Server	s	= GvoWorldInfo.GetServerFromString(n);
				rows++;
				if(gvo_login_reader.IsTeal(full.GetPixel(Math.Min(full.Width - 1, at.X + 195), y + 6)))	r.selected	= s;
				// 이름 앞의 그림: 노란 표가 현재, 갈색 지붕의 집이 출신
				int	yellow	= 0, brown = 0;
				for(int yy=y-2; yy<y+17; yy++){
					for(int x=at.X-25; x<at.X-4; x++){
						if((x < 0) || (yy < 0))	continue;
						Color	c	= full.GetPixel(x, yy);
						if((c.R > 190) && (c.G > 160) && (c.B < 90))	yellow++;
						if((c.R > c.G + 30) && (c.R > c.B + 30))	brown++;
					}
				}
				if(brown >= 30)			r.home		= s;
				else if(yellow >= 6)	r.current	= s;
			}
			// 집 그림이 없으면 지금 월드가 출신이다(목록이 세 줄을 채웠으면 아래에 더 있을 수 있어 모르는 것으로 둔다)
			if((r.home == GvoWorldInfo.Server.Unknown) && (rows < 3))	r.home	= r.current;
			string[]	eras	= new string[20];
			for(int i=0; i<eras.Length; i++)	eras[i]	= (15 + i / 5).ToString() + "세기 제 " + (1 + i % 5).ToString() + "기";
			string	era	= gvo_text_match.MatchText(full, new Rectangle(at.X + 256, at.Y - 88, 130, 24), eras);
			if(era != null){
				// 2기와 3기는 점 몇 개만 다르므로 숫자는 칸마다 다시 읽는다
				Point	e;
				if(gvo_text_match.FindText(full, new Rectangle(at.X + 256, at.Y - 88, 130, 24), era, out e)){
					Int32.TryParse(gvo_text_match.ReadCells(full, e, 2, "0123456789"), out r.century);
					Int32.TryParse(gvo_text_match.ReadCells(full, new Point(e.X + 80, e.Y), 1, "12345"), out r.period);
					if((r.century < 15) || (r.century > 18) || (r.period < 1))	r.century	= r.period	= 0;
				}
			}
			Point	date;
			if(gvo_text_match.FindText(full, new Rectangle(at.X + 256, at.Y - 68, 60, 24), "다음", out date)){
				string	t	= gvo_text_match.ReadCells(full, new Point(date.X + 40, date.Y), 16, "0123456789/: ");
				DateTime.TryParseExact(t, "yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out r.next);
			}
			return ((r.current == GvoWorldInfo.Server.Unknown) && (r.century == 0))? null: r;
		}
	}
}
