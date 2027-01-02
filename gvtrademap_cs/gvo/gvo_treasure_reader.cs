/*-------------------------------------------------------------------------

 소유물품·보관함 창에서 고른 보물지도를 읽는다(사용자 요청 2027-01-02)
 창의 오른쪽에 고른 아이템의 이름, "보물지도", 설명 세 줄이 나온다(실제 화면으로 확인. 1280x720 의 자리이고 창은 가운데에 뜬다).
 글자는 게임 글꼴의 점을 그대로 맞춰 읽는다. 이름이 같은 지도가 많아(고대 도구의 지도 13가지) 설명으로 가린다.
 목록의 그림은 모두 같으므로 하나씩 골라야 알 수 있다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;

namespace gvtrademap_cs
{
	static public class gvo_treasure_reader
	{
		public class item
		{
			public string	name = "", text = "";		// 설명은 보이는 줄까지(줄바꿈으로 잇는다)
		}
		private const int	LINES	= 3, PITCH = 20;
		// 고른 것이 보물지도가 아니면 null
		static public item Read(Bitmap full)
		{
			int		cx	= full.Width / 2, cy = full.Height / 2;
			Point	at;
			if(!gvo_text_match.FindText(full, new Rectangle(cx + 92, cy - 212, 84, 26), "보물지도", out at))	return null;
			item	r	= new item();
			r.name	= gvo_text_match.ReadGameLine(full, new Point(at.X - 18, at.Y - PITCH), 230, 2);
			if(r.name == "")	return null;
			for(int i=0; i<LINES; i++){
				string	s	= gvo_text_match.ReadGameLine(full, new Point(at.X - 58, at.Y + 66 + i * PITCH), 244, 3);
				if(s != "")	r.text	+= ((r.text != "")? "\n": "") + s;
			}
			return r;
		}
		// 다시 읽을지 정하는, 오른쪽 칸의 글자 그림
		static public int Sum(Bitmap full)
		{
			int	sum	= 1, cx = full.Width / 2, cy = full.Height / 2;
			for(int y=cy-228; y<cy-82; y+=3){
				if((y > cy - 190) && (y < cy - 142))	continue;		// 단추 그림
				for(int x=cx+44; x<cx+284; x+=3)	sum	= unchecked(sum * 31 + ((full.GetPixel(x, y).GetBrightness() > 0.85f)? 1: 0));
			}
			return sum;
		}
	}
}
