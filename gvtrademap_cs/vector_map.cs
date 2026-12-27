/*-------------------------------------------------------------------------

 윤곽선으로 그리는 지도
 map/worldmap_outline.dat(tools/make_map_outline.py 가 지도 그림에서 딴 땅의 윤곽선)을 읽어
 지금 배율에 맞는 그림 조각을 만들어 두고 그린다. 어느 배율에서도 해안선이 또렷하다
 (사용자 결정 2026-12-26: 그림에 그어진 해역 경계선·길을 없애고 500% 에서도 거칠지 않게)

 조각은 화면 픽셀 512 짜리이고 배율마다 따로 만든다. 한 프레임에 몇 장씩만 만들고
 아직 없는 자리에는 밑에 깔린 지도 그림이 보인다

---------------------------------------------------------------------------*/

/*-------------------------------------------------------------------------
 using
---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using directx;
using Utility;

/*-------------------------------------------------------------------------

---------------------------------------------------------------------------*/
namespace gvtrademap_cs
{
	/*-------------------------------------------------------------------------

	---------------------------------------------------------------------------*/
	public class vector_map : IDisposable
	{
		private const int			TILE			= 512;
		private const int			TILE_MAX		= 96;		// 넘으면 오래 안 쓴 조각부터 버린다
		private const int			BUILD_MS		= 10;		// 한 프레임에 조각을 만드는 데 쓰는 시간
		private const int			KINDS			= 5;

		// 색. 지도 그림(worldmap_r.png)의 색을 따른다
		static private readonly int	SEA_COLOR		= Color.FromArgb(255, 39, 107, 164).ToArgb();
		// 얕은 바다의 띠. 토막으로 나눠 그리므로 겹쳐도 진해지지 않게 불투명한 색을 쓴다(바깥, 안)
		static private readonly int[]	SHALLOW_COLORS	= new int[]{
			Color.FromArgb(255, 50, 118, 173).ToArgb(),
			Color.FromArgb(255, 62, 130, 183).ToArgb(),
		};
		private const int			SPAN			= 48;		// 해안선 한 토막의 점 수
		static private readonly int	LINE_COLOR		= Color.FromArgb(255, 58, 78, 56).ToArgb();
		static private readonly int[]	LAND_COLORS	= new int[]{
			0,
			Color.FromArgb(255, 170, 220, 166).ToArgb(),		// 초록(유럽·아프리카·아시아)
			Color.FromArgb(255, 236, 208, 160).ToArgb(),		// 황토(아메리카)
			Color.FromArgb(255, 138, 206, 236).ToArgb(),		// 하늘(오세아니아)
			Color.FromArgb(255, 240, 240, 240).ToArgb(),		// 흰색(극지방)
		};

		// 해안선의 토막. 조각에 걸친 것만 그린다(긴 선 전체의 테두리를 계산하면 느리다)
		private class span
		{
			public gv_path		path;
			public float		left, top, right, bottom;
		}
		private List<span>			m_spans	= new List<span>();
		private List<span>			m_sea_spans	= new List<span>();		// 해역 구분선
		private const int			KIND_SEA_LINE	= 5;
		// 해역의 범위(이름 → 도형). 좌표는 m_mask_width 너비 기준
		private Dictionary<string, gv_path>	m_sea_masks	= new Dictionary<string, gv_path>();
		private int					m_mask_width;
		static private readonly int	SEA_LINE_COLOR	= Color.FromArgb(255, 86, 146, 196).ToArgb();

		private class tile
		{
			public gv_texture	tex;
			public int			used;
		}
		// 배율이 바뀌기 전의 조각. 새 조각이 다 만들어질 때까지 늘여 그린다
		// (그림을 대신 보이면 배율을 바꿀 때마다 옛 지도 그림이 잠깐 보인다. 사용자 지적 2026-12-27)
		private Dictionary<long, tile>	m_prev_tiles	= new Dictionary<long, tile>();
		private float				m_prev_scale;
		private bool				m_was_complete;
		// 세계 전체를 작게 그려 둔 밑그림(너비 BASE_WIDTH). 조각이 아직 없는 자리에 늘여 그린다
		// (배율을 줄이면 앞 배율의 조각이 화면을 다 덮지 못해 땅이 없는 바다만 보였다)
		private const int			BASE_WIDTH		= 2048;
		private Dictionary<long, tile>	m_base_tiles	= new Dictionary<long, tile>();

		private d3d_device			m_device;
		private int					m_width, m_height;		// 윤곽선의 좌표 범위(지도 그림의 크기)
		private gv_path[]			m_fills;				// 색마다. 좌우로 한 벌씩 더 들어 있다
		private gv_path				m_lines;				// 해안선
		private Dictionary<long, tile>	m_tiles	= new Dictionary<long, tile>();
		private int					m_frame;
		private int					m_built;				// 이번 프레임에 만든 조각 수
		private int					m_scale_key;
		private bool				m_is_building;
		private int					m_build_start;
		// 조각 하나를 만드는 데 걸린 시간의 합과 수(확인용)
		static public long			BuildTicks;
		static public int			BuildCount;

		public bool IsLoaded{		get{	return m_fills != null;		}}
		// 조각을 모두 만들어 그렸는가(화면 확인용)
		public bool IsComplete{		get;	private set;	}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public vector_map(d3d_device device)
		{
			m_device	= device;
		}

		/*-------------------------------------------------------------------------

		---------------------------------------------------------------------------*/
		public void Dispose()
		{
			clear_tiles();
			foreach(gv_path p in m_sea_masks.Values)	p.Dispose();
			m_sea_masks.Clear();
			if(m_fills != null){
				foreach(gv_path p in m_fills)	if(p != null)	p.Dispose();
			}
			if(m_lines != null)	m_lines.Dispose();
			foreach(span s in m_spans)	s.path.Dispose();
			m_spans.Clear();
			foreach(span s in m_sea_spans)	s.path.Dispose();
			m_sea_spans.Clear();
			m_fills	= null;
			m_lines	= null;
		}
		// 조각에 함께 그려 둔 것(해역 변동의 색)이 바뀌었을 때 부른다
		public void ClearTiles()
		{
			clear_tiles();
		}
		private void clear_tiles()
		{
			foreach(tile t in m_tiles.Values)	t.tex.Dispose();
			m_tiles.Clear();
			clear_prev_tiles();
			foreach(tile t in m_base_tiles.Values)	t.tex.Dispose();
			m_base_tiles.Clear();
		}
		private void clear_prev_tiles()
		{
			foreach(tile t in m_prev_tiles.Values)	t.tex.Dispose();
			m_prev_tiles.Clear();
		}

		/*-------------------------------------------------------------------------
		 읽는다. 파일이 없거나 형식이 다르면 false(지도 그림을 그대로 쓴다)
		---------------------------------------------------------------------------*/
		public bool Load(string file_name)
		{
			Dispose();
			if(!File.Exists(file_name))	return false;
			try{
				using(BinaryReader r = new BinaryReader(File.OpenRead(file_name))){
					if(new string(r.ReadChars(4)) != "GVOL")	return false;
					if(r.ReadInt32() != 1)	return false;
					m_width		= r.ReadInt32();
					m_height	= r.ReadInt32();
					int	count	= r.ReadInt32();
					if((m_width <= 0) || (m_height <= 0) || (count <= 0) || (count > 100000))	return false;

					gv_path[]	fills	= new gv_path[KINDS];
					for(int i=1; i<KINDS; i++)	fills[i]	= new gv_path();
					gv_path		lines	= new gv_path();
					for(int i=0; i<count; i++){
						int		kind	= r.ReadByte();
						bool	is_band	= r.ReadByte() != 0;
						int		n		= r.ReadInt32();
						if((n < 2) || (n > 10000000))	throw new InvalidDataException();
						float[]	xy		= new float[n * 2];
						float	sum_y	= 0;
						for(int k=0; k<n*2; k++){
							xy[k]	= r.ReadInt32() / 64f;
							if((k & 1) != 0)	sum_y	+= xy[k];
						}
						if(kind == KIND_SEA_LINE){
							// 해역 구분선: 선만 그린다
							add_spans(m_sea_spans, xy, true);
							continue;
						}
						if((kind < 1) || (kind >= KINDS))	kind	= 1;
						add_spans(m_spans, xy, is_band);
						// 지도는 좌우가 이어진다. 이음매에 걸친 땅이 양쪽에서 다 나오게 좌우로 한 벌씩 더 넣는다
						if(is_band){
							// 한 바퀴 도는 띠(극지방)는 세 벌을 한 줄로 이어 지도 밖까지 닫아 채운다
							// (벌마다 따로 닫으면 이음매에 가는 틈이 보인다). 마지막 점은 다음 벌의 첫 점과 같다
							float[]	all	= new float[((n - 1) * 3 + 1) * 2];
							for(int c=0; c<3; c++){
								for(int k=0; k<n; k++){
									all[(c * (n - 1) + k) * 2]		= xy[k * 2] + (c - 1) * m_width;
									all[(c * (n - 1) + k) * 2 + 1]	= xy[k * 2 + 1];
								}
							}
							fills[kind].AddOpen(all, 0, (sum_y / n < m_height / 2)? -64: m_height + 64);
							continue;
						}
						for(int c=-1; c<=1; c++){
							float	ox	= c * m_width;
							if(false){
								// 한 바퀴 도는 띠(극지방)는 지도 밖까지 이어 닫아 채우고, 해안선은 열린 채로 그린다
								float	close_y	= (sum_y / n < m_height / 2)? -64: m_height + 64;
								fills[kind].AddOpen(xy, ox, close_y);
							}else{
								fills[kind].AddClosed(xy, ox);
							}
						}
					}
					m_fills	= fills;
					m_lines	= lines;
				}
			}catch{
				Dispose();
				return false;
			}
			return true;
		}

		/*-------------------------------------------------------------------------
		 해역의 범위를 읽는다(tools/make_sea_mask.py). 없으면 해역의 색은 종전처럼 사각형·마스크 그림으로 칠한다
		---------------------------------------------------------------------------*/
		public bool LoadSeaMask(string file_name)
		{
			if(!File.Exists(file_name))	return false;
			Dictionary<string, gv_path>	masks	= new Dictionary<string, gv_path>();
			try{
				using(BinaryReader r = new BinaryReader(File.OpenRead(file_name))){
					if(new string(r.ReadChars(4)) != "GVSM")	return false;
					if(r.ReadInt32() != 1)	return false;
					int	width	= r.ReadInt32();
					r.ReadInt32();
					int	count	= r.ReadInt32();
					if((width <= 0) || (count <= 0) || (count > 10000))	return false;
					for(int i=0; i<count; i++){
						string	name	= System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
						int		loops	= r.ReadInt32();
						if((loops < 0) || (loops > 100000))	throw new InvalidDataException();
						gv_path	path	= new gv_path();
						masks[name]		= path;
						for(int k=0; k<loops; k++){
							int		n	= r.ReadInt32();
							if((n < 3) || (n > 1000000))	throw new InvalidDataException();
							float[]	xy	= new float[n * 2];
							for(int j=0; j<n*2; j++)	xy[j]	= r.ReadInt32();
							// 좌우로 이어지는 것은 그리는 쪽(EnumDrawCallBack)이 지도마다 한 번씩 불러 처리한다
							// 여기서 좌우 사본까지 넣으면 이음매 근처가 두 번 칠해져 색이 짙어진다
							path.AddPolygon(xy, 0);
						}
					}
					m_mask_width	= width;
				}
			}catch{
				foreach(gv_path p in masks.Values)	p.Dispose();
				return false;
			}
			foreach(gv_path p in m_sea_masks.Values)	p.Dispose();
			m_sea_masks	= masks;
			return true;
		}

		/*-------------------------------------------------------------------------
		 해역 하나를 칠한다. 그 이름의 도형이 없으면 false
		 origin 은 지도 왼쪽 위가 그려질 자리, map_width 는 지도 전체의 너비(둘 다 지금 그리는 곳의 픽셀)
		---------------------------------------------------------------------------*/
		public bool DrawSea(string name, Vector2 origin, float map_width, int color)
		{
			gv_path	path;
			if((m_mask_width <= 0) || String.IsNullOrEmpty(name) || !m_sea_masks.TryGetValue(name, out path))	return false;
			m_device.DrawPath(path, origin, map_width / m_mask_width, color, 0);
			return true;
		}
		public bool HasSeaMask{	get{	return m_sea_masks.Count > 0;	}	}

		/*-------------------------------------------------------------------------
		 해안선을 토막으로 나눠 둔다
		---------------------------------------------------------------------------*/
		private void add_spans(List<span> list, float[] xy, bool is_band)
		{
			int	n	= xy.Length / 2;
			for(int start=0; start<n; start+=SPAN){
				int		count	= Math.Min(SPAN, n - start);
				span	s		= new span();
				s.path			= new gv_path();
				if(is_band){
					// 열린 선은 점을 하나 겹쳐 잘라 그대로 잇는다
					int		c	= Math.Min(count + 1, n - start);
					if(c < 2)	break;
					float[]	part	= new float[c * 2];
					Array.Copy(xy, start * 2, part, 0, c * 2);
					s.path.AddOpen(part, 0, float.NaN);
					count		= c;
				}else{
					s.path.AddClosedSpan(xy, start, count);
				}
				s.left	= s.top	= float.MaxValue;
				s.right	= s.bottom	= float.MinValue;
				for(int k=-1; k<=count; k++){
					int	i	= is_band? Math.Max(0, Math.Min(n - 1, start + k)): (start + k + n) % n;
					s.left		= Math.Min(s.left, xy[i * 2]);
					s.right		= Math.Max(s.right, xy[i * 2]);
					s.top		= Math.Min(s.top, xy[i * 2 + 1]);
					s.bottom	= Math.Max(s.bottom, xy[i * 2 + 1]);
				}
				list.Add(s);
			}
		}

		/*-------------------------------------------------------------------------
		 조각에 걸친 해안선 토막을 그린다. width 는 화면 픽셀
		---------------------------------------------------------------------------*/
		private void draw_lines(Vector2 pos, float path_scale, int w, int h, int color, float width)
		{
			draw_lines(m_spans, pos, path_scale, w, h, color, width);
		}
		private void draw_lines(List<span> spans, Vector2 pos, float path_scale, int w, int h, int color, float width)
		{
			// 조각의 범위를 윤곽선의 좌표로
			float	margin	= width / path_scale + 1;
			float	left	= -pos.X / path_scale - margin, top	= -pos.Y / path_scale - margin;
			float	right	= (-pos.X + w) / path_scale + margin, bottom	= (-pos.Y + h) / path_scale + margin;
			foreach(span s in spans){
				if((s.bottom < top) || (s.top > bottom))	continue;
				// 지도는 좌우가 이어진다. 한 바퀴 앞뒤의 것도 본다
				for(int c=-1; c<=1; c++){
					float	ox	= c * m_width;
					if((s.right + ox < left) || (s.left + ox > right))	continue;
					m_device.DrawPath(s.path, new Vector2(pos.X + ox * path_scale, pos.Y), path_scale, color, width);
				}
			}
		}

		/*-------------------------------------------------------------------------
		 프레임의 처음에 부른다
		---------------------------------------------------------------------------*/
		public void BeginFrame()
		{
			m_frame++;
			m_built		= 0;
			m_build_start	= Environment.TickCount;
			m_was_complete	= IsComplete && (m_tiles.Count > 0);
			if(m_was_complete)	clear_prev_tiles();		// 새 조각이 다 나왔다
			IsComplete	= true;
		}

		/*-------------------------------------------------------------------------
		 지도 한 벌을 그린다
		 offset 은 지도 왼쪽 위의 자리(지도 픽셀)
		---------------------------------------------------------------------------*/
		public void Draw(Vector2 offset, LoopXImage image)
		{
			if(!IsLoaded || m_is_building)	return;
			float	scale		= image.ImageScale;
			float	image_width	= image.ImageSize.X;

			// 윤곽선의 좌표를 지금 지도 그림의 크기에 맞춘다
			float	path_scale	= scale * image_width / m_width;
			int		scale_key	= (int)Math.Round(path_scale * 10000);
			if(scale_key != m_scale_key){
				// 배율이 바뀌었다. 다 만들어져 있던 조각은 새 조각이 나올 때까지 늘여 그리려고 남긴다
				// (만드는 도중이었으면 그 전에 남겨 둔 것을 계속 쓴다)
				if(m_was_complete){
					clear_prev_tiles();
					Dictionary<long, tile>	tmp	= m_prev_tiles;
					m_prev_tiles	= m_tiles;
					m_tiles			= tmp;
					m_prev_scale	= m_scale_key / 10000f;
					m_was_complete	= false;
				}else{
					foreach(tile t in m_tiles.Values)	t.tex.Dispose();
					m_tiles.Clear();
				}
				m_scale_key	= scale_key;
			}

			float	map_w	= m_width * path_scale;
			float	map_h	= m_height * path_scale;
			int		ox		= (int)Math.Round(offset.X * scale);
			int		oy		= (int)Math.Round(offset.Y * scale);
			Vector2	client	= m_device.client_size;

			// 지도 그림을 가린다(조각이 없는 자리에 옛 그림이 비치지 않게)
			{
				float	l	= Math.Max(0, ox), t	= Math.Max(0, oy);
				float	r	= Math.Min(client.X, ox + map_w), b	= Math.Min(client.Y, oy + map_h);
				if((r > l) && (b > t))	m_device.DrawFillRect(new Vector3(l, t, 0.9f), new Vector2(r - l, b - t), SEA_COLOR);
			}
			// 밑그림. 지금 배율의 조각이 다 있으면 그리지 않는다
			if(!m_was_complete){
				float	base_scale	= (float)BASE_WIDTH / m_width;
				float	ratio		= path_scale / base_scale;
				float	base_w		= m_width * base_scale, base_h	= m_height * base_scale;
				int		bx_count	= (int)Math.Ceiling(base_w / TILE), by_count	= (int)Math.Ceiling(base_h / TILE);
				for(int by=0; by<by_count; by++){
					for(int bx=0; bx<bx_count; bx++){
						float	x0	= (float)Math.Floor(ox + bx * TILE * ratio);
						float	y0	= (float)Math.Floor(oy + by * TILE * ratio);
						float	x1	= (float)Math.Ceiling(ox + Math.Min(base_w, (bx + 1) * TILE) * ratio);
						float	y1	= (float)Math.Ceiling(oy + Math.Min(base_h, (by + 1) * TILE) * ratio);
						if((x1 <= 0) || (y1 <= 0) || (x0 >= client.X) || (y0 >= client.Y))	continue;
						long	key	= ((long)by << 20) | (long)bx;
						tile	t;
						if(!m_base_tiles.TryGetValue(key, out t)){
							// 밑그림은 한 프레임에 하나씩 만든다
							if(m_built > 0)	continue;
							m_built++;
							t	= build_tile(bx, by, base_scale, base_w, base_h, image);
							if(t == null)	continue;
							m_base_tiles.Add(key, t);
						}
						m_device.DrawTexture(t.tex, new Vector3(x0, y0, 0.9f), new Vector2(x1 - x0, y1 - y0));
					}
				}
			}
			// 앞 배율의 조각을 늘여 그린다
			if((m_prev_tiles.Count > 0) && (m_prev_scale > 0)){
				float	ratio	= path_scale / m_prev_scale;
				foreach(KeyValuePair<long, tile> kv in m_prev_tiles){
					int		ptx	= (int)(kv.Key & 0xfffff), pty	= (int)(kv.Key >> 20);
					float	x0	= (float)Math.Floor(ox + ptx * TILE * ratio);
					float	y0	= (float)Math.Floor(oy + pty * TILE * ratio);
					float	x1	= (float)Math.Ceiling(ox + (ptx * TILE + kv.Value.tex.size.X) * ratio);
					float	y1	= (float)Math.Ceiling(oy + (pty * TILE + kv.Value.tex.size.Y) * ratio);
					if((x1 <= 0) || (y1 <= 0) || (x0 >= client.X) || (y0 >= client.Y))	continue;
					m_device.DrawTexture(kv.Value.tex, new Vector3(x0, y0, 0.9f), new Vector2(x1 - x0, y1 - y0));
				}
			}

			int	count_x	= (int)Math.Ceiling(map_w / TILE);
			int	count_y	= (int)Math.Ceiling(map_h / TILE);
			for(int ty=0; ty<count_y; ty++){
				int	y	= oy + ty * TILE;
				if((y + TILE <= 0) || (y >= client.Y))	continue;
				for(int tx=0; tx<count_x; tx++){
					int	x	= ox + tx * TILE;
					if((x + TILE <= 0) || (x >= client.X))	continue;

					tile	t	= get_tile(tx, ty, path_scale, map_w, map_h, image);
					if(t == null){
						IsComplete	= false;
						continue;
					}
					t.used	= m_frame;
					m_device.DrawTexture(t.tex, new Vector3(x, y, 0.9f), t.tex.size);
				}
			}
		}

		/*-------------------------------------------------------------------------
		 조각을 얻는다. 이번 프레임에 더 만들 수 없으면 null
		---------------------------------------------------------------------------*/
		private tile get_tile(int tx, int ty, float path_scale, float map_w, float map_h, LoopXImage image)
		{
			long	key	= ((long)ty << 20) | (long)tx;
			tile	t;
			if(m_tiles.TryGetValue(key, out t))	return t;
			// 한 프레임에 쓸 시간을 넘으면 다음 프레임으로 미룬다(하나는 만든다)
			if((m_built > 0) && (unchecked(Environment.TickCount - m_build_start) >= BUILD_MS))	return null;
			m_built++;

			if(m_tiles.Count >= TILE_MAX)	remove_old();

			t	= build_tile(tx, ty, path_scale, map_w, map_h, image);
			if(t != null)	m_tiles.Add(key, t);
			return t;
		}

		/*-------------------------------------------------------------------------
		 조각 하나를 그려 만든다
		---------------------------------------------------------------------------*/
		private tile build_tile(int tx, int ty, float path_scale, float map_w, float map_h, LoopXImage image)
		{
			tile	t;
			// 지도의 오른쪽·아래 끝에서는 남은 만큼만 만든다
			int	w	= (int)Math.Min(TILE, Math.Ceiling(map_w - tx * TILE));
			int	h	= (int)Math.Min(TILE, Math.Ceiling(map_h - ty * TILE));
			if((w <= 0) || (h <= 0))	return null;

			t		= new tile();
			t.tex	= m_device.CreateRenderTexture(w, h, false);
			Vector2	pos	= new Vector2(-tx * TILE, -ty * TILE);
			m_device.BeginRenderTo(t.tex, false);
			System.Diagnostics.Stopwatch	watch	= System.Diagnostics.Stopwatch.StartNew();
			m_device.DrawFillRect(new Vector3(0, 0, 0.9f), new Vector2(w, h), SEA_COLOR);
			// 얕은 바다: 해안선을 따라 띠를 겹쳐 그린다(넓은 것부터)
			float	band	= Math.Max(1.2f, Math.Min(5f, 3f * path_scale));
			for(int i=2; i>=1; i--)	draw_lines(pos, path_scale, w, h, SHALLOW_COLORS[2 - i], band * i * 2);
			// 해역 변동의 색(지도 그림에 합성하던 것). 땅보다 먼저 그려 해안선이 또렷하게 남는다
			// 이 안에서 지도를 그리는 호출이 다시 와도 조각을 만들지 않게 막는다
			m_is_building	= true;
			try{
				image.DrawMergeTo(new Vector2(tx * TILE, ty * TILE), path_scale * m_width / image.ImageSize.X);
			}finally{
				m_is_building	= false;
			}
			// 해역 구분선. 땅보다 먼저 그려 땅 위의 것은 가려진다
			draw_lines(m_sea_spans, pos, path_scale, w, h, SEA_LINE_COLOR, Math.Max(1f, Math.Min(2f, 0.6f + 0.3f * path_scale)));
			for(int i=1; i<KINDS; i++)	m_device.DrawPath(m_fills[i], pos, path_scale, LAND_COLORS[i], 0);
			draw_lines(pos, path_scale, w, h, LINE_COLOR, Math.Max(1f, Math.Min(2.4f, 0.8f + 0.5f * path_scale)));
			m_device.EndRenderTo();
			BuildTicks	+= watch.ElapsedTicks;
			BuildCount++;
			if(Environment.GetEnvironmentVariable("GV_TILE_LOG") != null){
				try{
					File.AppendAllText("vector_tile_log.txt", String.Format("{0:0.0}ms scale {1:0.00}\r\n", watch.Elapsed.TotalMilliseconds, path_scale));
				}catch{}
			}

			return t;
		}

		private void remove_old()
		{
			List<long>	keys	= new List<long>();
			foreach(KeyValuePair<long, tile> kv in m_tiles){
				if(kv.Value.used < m_frame - 1)	keys.Add(kv.Key);
			}
			foreach(long k in keys){
				m_tiles[k].tex.Dispose();
				m_tiles.Remove(k);
			}
		}
	}
}
