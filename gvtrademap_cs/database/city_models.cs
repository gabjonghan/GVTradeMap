/*-------------------------------------------------------------------------

 바다에서 보이는 도시(건물 그림)의 자리(사용자 요청 2027-01-01: 도시의 모델을 알아보고 좌표를 조금씩 맞춘다)

 지도에 그리는 좌표에서 시작해, 배가 움직이며 본 방향들이 만나는 점으로 옮긴다. 배를 도시로 잘못 본 것은 한 점에서
 만나지 않아 걸러진다. 도시마다 temp\city_models.txt 에 저장하고 다음에 볼 때 이어서 고친다.
 배가 대는 자리(world/ports.xml)와는 다르다: 길은 뱃자리까지 계산하고, 화면의 표시만 이 자리를 가리킨다.
 본 것은 모두 temp\city_rays.txt 에 적어 두어 나중에 기준을 고칠 때 쓴다

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace gvtrademap_cs
{
	public class city_models
	{
		private const float	MAX_MOVE	= 12;		// 지도의 좌표에서 이보다 멀리 옮기지 않는다
		private const float	OK_DEGREE	= 2;		// 이 안이면 그 자리를 본 것으로 친다(나침반이 2도 단위다)
		private const int	MIN_RAYS	= 8, MAX_RAYS = 80;
		private const float	MIN_SPREAD	= 6;		// 배가 이만큼은 움직여야 한다
		private const long	MAX_LOG		= 2 * 1024 * 1024;
		private class model
		{
			public PointF	at;
			public int		count;			// 지금까지 본 횟수
		}
		public struct ray
		{
			public Point	pos;
			public float	bearing;
		}
		private readonly Dictionary<string, model>		m_models	= new Dictionary<string, model>();
		private readonly Dictionary<string, List<ray>>	m_rays		= new Dictionary<string, List<ray>>();		// 이번 항해에 본 것
		private readonly string	m_fname, m_log;

		public city_models(string fname, string log)
		{
			m_fname	= fname;
			m_log	= log;
			try{
				foreach(string l in safe_file.ReadLines(fname)){
					string[]	c	= l.Split('\t');
					model		m	= new model();
					float		x, y;
					if((c.Length < 4) || !float.TryParse(c[1], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !float.TryParse(c[2], NumberStyles.Float, CultureInfo.InvariantCulture, out y) || !int.TryParse(c[3], out m.count))	continue;
					m.at	= new PointF(x, y);
					m_models[c[0]]	= m;
				}
			}catch(Exception ex){	safe_file.MarkUnread(fname);	Console.WriteLine(ex.ToString());	}
		}
		/// <summary>화면에서 그 도시가 보이는 자리. 아직 본 적이 없으면 지도의 좌표(at)</summary>
		public PointF Get(string name, Point at)
		{
			model	m;
			if(!m_models.TryGetValue(name, out m) || (gap(m.at, at) > MAX_MOVE + 1))	return at;		// 지도의 좌표를 고쳤으면 새로 배운다
			return m.at;
		}
		/// <summary>본 것을 더한다. 자리가 바뀌었으면 true</summary>
		public bool Add(string name, Point at, Point pos, float bearing, string note)
		{
			List<ray>	list;
			if(!m_rays.TryGetValue(name, out list))	m_rays[name]	= list	= new List<ray>();
			if((list.Count > 0) && (list[list.Count - 1].pos == pos))	return false;		// 서 있으면 같은 것이 쌓인다
			if((list.Count > 0) && (gap(list[list.Count - 1].pos, pos) > 60))	list.Clear();		// 다른 항해
			ray	r	= new ray();
			r.pos		= pos;
			r.bearing	= bearing;
			list.Add(r);
			if(list.Count > MAX_RAYS)	list.RemoveAt(0);
			write_log(name, at, r, note);
			PointF	old	= Get(name, at), now;
			if(!Fit(list, at, old, m_models.ContainsKey(name)? 3: 6, out now) || (gap(now, old) < 0.7f))	return false;
			model	m	= new model();
			m.at	= now;
			m.count	= list.Count;
			m_models[name]	= m;
			save();
			return true;
		}
		/// <summary>본 방향들이 가장 많이 지나는 점. 앞의 자리(old)에서 sigma 쯤 어긋날 수 있다고 본다. 믿을 만하지 않으면 false</summary>
		static public bool Fit(List<ray> rays, Point map, PointF old, float sigma, out PointF best)
		{
			best	= old;
			if(rays.Count < MIN_RAYS)	return false;
			float	spread	= 0;
			foreach(ray r in rays)	spread	= Math.Max(spread, gap(rays[0].pos, r.pos));
			if(spread < MIN_SPREAD)	return false;
			double	low		= double.MaxValue;
			double	scale	= Math.Min(1, 12.0 / rays.Count);		// 잇달아 본 것은 서로 비슷하므로 그만큼 덜 친다
			// 자리 1,800 곳 x 방향 80 개를 메인 창에서 견준다. 각도를 구하지 않고 방향과의 탄젠트로 견준다(19ms 걸려 화면이 끊겼다. 4도 안에서는 각도와 1/500 만 다르다)
			int			num	= rays.Count;
			double[]	rx	= new double[num], ry = new double[num], ux = new double[num], uy = new double[num];
			double		unit	= 180 / Math.PI / OK_DEGREE;
			for(int i=0; i<num; i++){
				rx[i]	= ((map.X - rays[i].pos.X) % def.GAME_WIDTH + def.GAME_WIDTH * 1.5) % def.GAME_WIDTH - def.GAME_WIDTH / 2;
				ry[i]	= map.Y - rays[i].pos.Y;
				ux[i]	= Math.Sin(rays[i].bearing * Math.PI / 180);
				uy[i]	= -Math.Cos(rays[i].bearing * Math.PI / 180);
			}
			for(float y=-MAX_MOVE; y<=MAX_MOVE; y+=0.5f)	for(float x=-MAX_MOVE; x<=MAX_MOVE; x+=0.5f){
				if(x * x + y * y > MAX_MOVE * MAX_MOVE)	continue;
				PointF	p	= new PointF(map.X + x, map.Y + y);
				double	s	= gap(p, old) * gap(p, old) / (sigma * sigma);
				for(int i=0; i<num; i++){
					double	dx	= rx[i] + x, dy = ry[i] + y, along = dx * ux[i] + dy * uy[i];
					double	e	= (along > 0)? (dx * uy[i] - dy * ux[i]) / along * unit: 2;
					s	+= Math.Min(4, e * e) * scale;
				}
				if(s < low){	low	= s;	best	= p;	}
			}
			int	ok	= 0;
			foreach(ray r in rays)	if(error(r, best) <= OK_DEGREE)	ok++;
			return (ok >= MIN_RAYS) && (ok >= rays.Count * 0.7);
		}
		static private double error(ray r, PointF p)
		{
			double	dx	= ((p.X - r.pos.X) % def.GAME_WIDTH + def.GAME_WIDTH * 1.5) % def.GAME_WIDTH - def.GAME_WIDTH / 2;
			double	b	= Math.Atan2(dx, -(p.Y - r.pos.Y)) * 180 / Math.PI;
			return Math.Abs(((b - r.bearing) % 360 + 540) % 360 - 180);
		}
		static private float gap(PointF a, PointF b)
		{
			float	dx	= Math.Abs(a.X - b.X) % def.GAME_WIDTH, dy = a.Y - b.Y;
			if(dx > def.GAME_WIDTH / 2)	dx	= def.GAME_WIDTH - dx;
			return (float)Math.Sqrt(dx * dx + dy * dy);
		}
		private void save()
		{
			try{
				StringBuilder	s	= new StringBuilder();
				foreach(KeyValuePair<string, model> m in m_models)	s.Append(m.Key + "\t" + m.Value.at.X.ToString("0.0", CultureInfo.InvariantCulture) + "\t" + m.Value.at.Y.ToString("0.0", CultureInfo.InvariantCulture) + "\t" + m.Value.count.ToString() + "\r\n");
				safe_file.WriteText(m_fname, s.ToString());
			}catch(Exception ex){	Console.WriteLine(ex.ToString());	}
		}
		private void write_log(string name, Point at, ray r, string note)
		{
			try{
				FileInfo	f	= new FileInfo(m_log);
				if(f.Exists && (f.Length > MAX_LOG))	return;
				File.AppendAllText(m_log, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + name + "\t" + at.X.ToString() + "," + at.Y.ToString() + "\t" + r.pos.X.ToString() + "," + r.pos.Y.ToString() + "\t" + r.bearing.ToString("0.0", CultureInfo.InvariantCulture) + "\t" + note + "\r\n");
			}catch(Exception ex){	Console.WriteLine(ex.ToString());	}
		}
	}
}
