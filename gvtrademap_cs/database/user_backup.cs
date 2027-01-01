/*-------------------------------------------------------------------------

 사용자의 기록을 한 파일로 내보내고 가져온다 (사용자 요청 2026-12-31)

 파일은 zip 이고 안의 자리는 실행 폴더와 같다(temp\..., memo\..., map\mapmark.txt, gvtrademap_cs.ini).
 디스코드 웹훅 주소와 공유용 ID 는 내보내지 않는다. 가져올 때는 지금 ini 의 것을 그대로 둔다.

 끝낸 것은 바로 합칠 수 있다. 나머지는 프로그램이 끝날 때 다시 쓰이므로, 풀어 둔 것(temp\import)을
 다시 켤 때 맨 먼저 제자리로 옮긴다(ApplyPending). 바뀌는 파일은 그 전에 temp\backup 에 남긴다.

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace gvtrademap_cs
{
	public class user_backup
	{
		// 한 번에 고르는 묶음
		public class part
		{
			public readonly string		name, about;
			public readonly string[]	files;		// 실행 폴더 기준. 끝이 \ 이면 그 폴더의 파일 모두
			public part(string name, string about, params string[] files)
			{
				this.name	= name;
				this.about	= about;
				this.files	= files;
			}
			// 서버마다 따로 있는 파일을 더한다
			public part With(string[] more)
			{
				List<string>	list	= new List<string>(files);
				list.AddRange(more);
				return new part(name, about, list.ToArray());
			}
			public bool Has(string path)
			{
				foreach(string f in files){
					if(f.EndsWith("\\")){
						// 폴더 바로 아래의 파일만
						if(path.StartsWith(f, StringComparison.OrdinalIgnoreCase) && (path.Length > f.Length) && (path.IndexOf('\\', f.Length) < 0))	return true;
					}else if(String.Equals(path, f, StringComparison.OrdinalIgnoreCase))	return true;
				}
				return false;
			}
		}
		public const string		DONE_FILE	= "temp\\game_info_done.txt";
		public static readonly part[]	PARTS	= new part[]{
			new part("끝낸 것", "발견물, 퀘스트, 지도, 앨범, 조사의 체크(캐릭터마다)", DONE_FILE),
			new part("항로도와 항해 기록", "지난 항해, 즐겨찾기 항로", def.SEAROUTE_FULLFNAME, def.FAVORITE_SEAROUTE_FULLFNAME, def.TRASH_SEAROUTE_FULLFNAME, def.SAIL_LOG_FULLFNAME),
			new part("캐릭터·항해 계획·타이머·일정", "이자일수와 조선, 남만 도시의 상태, 철도 맞추기 포함", def.VOYAGE_PLAN_FULLFNAME, def.VOYAGE_PLAN2_FULLFNAME, def.VOYAGE_PLANS_PATH, def.CHARACTERS_FULLFNAME, def.TIMERS_FULLFNAME, def.QUESTS_FULLFNAME, def.TREASURE_MAPS_FULLFNAME, def.EVENTS_FULLFNAME, def.SEAROUTE_PATH + "wreck.txt", def.INVEN_EVENTS_FULLFNAME).With(def.ServerFiles(def.NANBAN_FNAME, def.NANBAN_STOCK_FNAME)),
			new part("관심 품목과 시세", "읽거나 공유받은 시세, 폭락·폭등", def.WATCH_ITEMS_FULLFNAME, def.LEARNED_PRICE_FULLFNAME).With(def.ServerFiles(def.MARKET_PRICE_FNAME, def.MARKET_STATE_FNAME)),
			new part("해역 변동·동맹국", "지금의 해역 상태와 도시의 동맹국", def.LOCAL_NEW_DOMAINS_INDEX_FULLFNAME).With(def.ServerFiles(def.SEAAREA_FNAME)),
			new part("메모", "도시 메모와 지도의 메모 아이콘", def.MEMO_PATH, def.MEMO_ICONS_FULLFNAME),
			new part("배운 국기", "게임 화면에서 배운 국기 그림", def.SEAROUTE_PATH + "flags\\"),
			new part("저장한 지도와 아이템 그림", "게임 화면에서 저장한 그림", def.SEAROUTE_PATH + "townmaps\\", def.SEAROUTE_PATH + "town_places.txt", def.SEAROUTE_PATH + "quest_spots.txt", def.CITY_MODELS_FULLFNAME, def.SEAROUTE_PATH + "items\\"),
			new part("프로그램 설정", "창, 표시, 단축키 (디스코드 주소는 빼고)", def.INI_FNAME, def.GAME_INFO_SETTING_FULLFNAME),
		};
		private const string	MARK_FILE		= "navi_backup.txt";		// 이 프로그램이 만든 파일인지
		private const string	MARK_HEAD		= "daehang-navi-backup";
		private const string	PENDING_PATH	= "temp\\import\\";
		private const string	BACKUP_PATH		= "temp\\backup\\";
		private const string	READY_FILE		= PENDING_PATH + "ready.txt";	// 다 풀었을 때 마지막에 쓴다
		private const long		MAX_ENTRY		= 200L * 1024 * 1024;		// 한 파일의 크기
		private const int		KEEP_BACKUPS	= 10;
		// ini 에서 내보내지 않는 줄
		private static readonly string[]	SECRET_KEYS	= new string[]{ "webhook", "user_id" };

		static public part FindPart(string path)
		{
			foreach(part p in PARTS){	if(p.Has(path))	return p;	}
			return null;
		}

		/*-------------------------------------------------------------------------
		 묶음에 지금 있는 파일들
		---------------------------------------------------------------------------*/
		static public List<string> GetFiles(string root, part p)
		{
			List<string>	res	= new List<string>();
			foreach(string f in p.files){
				if(f.EndsWith("\\")){
					string	dir	= Path.Combine(root, f);
					if(!Directory.Exists(dir))	continue;
					foreach(string n in Directory.GetFiles(dir))	res.Add(f + Path.GetFileName(n));
				}else if(File.Exists(Path.Combine(root, f)))	res.Add(f);
			}
			return res;
		}

		/*-------------------------------------------------------------------------
		 내보내기. 넣은 파일 수를 돌려준다
		---------------------------------------------------------------------------*/
		static public int Export(string root, string fname, ICollection<part> parts)
		{
			int		count	= 0;
			string	work	= fname + ".tmp";		// 쓰다가 실패해도 옛 파일이 남게
			try{
				using(FileStream fs = new FileStream(work, FileMode.Create))
				using(ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8)){
					write_entry(zip, MARK_FILE, Encoding.UTF8.GetBytes(MARK_HEAD + "\t1\t" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\n" + def.WINDOW_TITLE + "\r\n"));
					foreach(part p in parts){
						foreach(string f in GetFiles(root, p)){
							byte[]	data	= File.ReadAllBytes(Path.Combine(root, f));
							if(f == def.INI_FNAME)	data	= strip_secret(data);
							write_entry(zip, f, data);
							count++;
						}
					}
				}
				if(File.Exists(fname))	File.Delete(fname);
				File.Move(work, fname);
			}finally{
				if(File.Exists(work))	File.Delete(work);
			}
			return count;
		}
		static private void write_entry(ZipArchive zip, string path, byte[] data)
		{
			using(Stream s = zip.CreateEntry(path.Replace('\\', '/'), CompressionLevel.Optimal).Open())	s.Write(data, 0, data.Length);
		}

		/*-------------------------------------------------------------------------
		 내보낸 파일을 읽는다. 아는 자리의 파일만 받는다
		---------------------------------------------------------------------------*/
		public class archive
		{
			public string	date	= "";		// 내보낸 때
			public Dictionary<string, byte[]>	files	= new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
			public int Count(part p)
			{
				int	n	= 0;
				foreach(string f in files.Keys){	if(p.Has(f))	n++;	}
				return n;
			}
		}
		static public archive Read(string fname)
		{
			archive	a	= new archive();
			bool	is_marked	= false;
			using(ZipArchive zip = ZipFile.OpenRead(fname)){
				foreach(ZipArchiveEntry e in zip.Entries){
					string	path	= e.FullName.Replace('/', '\\');
					bool	is_mark	= path == MARK_FILE;
					if(!is_mark && (path.Contains("..") || path.Contains(":") || (FindPart(path) == null)))	continue;
					if(e.Length > MAX_ENTRY)	throw new InvalidDataException("너무 큰 파일이 들어 있습니다: " + path);
					byte[]	data;
					using(Stream s = e.Open())
					using(MemoryStream m = new MemoryStream()){
						s.CopyTo(m);
						data	= m.ToArray();
					}
					if(!is_mark){	a.files[path]	= data;	continue;	}
					string[]	head	= Encoding.UTF8.GetString(data).Split('\n')[0].Trim().Split('\t');
					is_marked	= head[0] == MARK_HEAD;
					if(head.Length > 2)	a.date	= head[2];
				}
			}
			if(!is_marked)	throw new InvalidDataException("이 프로그램에서 내보낸 파일이 아닙니다");
			return a;
		}
		static public List<string> Lines(byte[] data)
		{
			List<string>	res	= new List<string>();
			foreach(string l in Encoding.UTF8.GetString(data).TrimStart('\ufeff').Split('\n')){
				string	t	= l.TrimEnd('\r');
				if(t != "")	res.Add(t);
			}
			return res;
		}

		/*-------------------------------------------------------------------------
		 다시 켤 때 넣을 것을 풀어 둔다
		---------------------------------------------------------------------------*/
		static public void Stage(string root, archive a, ICollection<part> parts)
		{
			string	dir	= Path.Combine(root, PENDING_PATH);
			if(Directory.Exists(dir))	Directory.Delete(dir, true);
			foreach(KeyValuePair<string, byte[]> f in a.files){
				if(!parts.Contains(FindPart(f.Key)))	continue;
				string	to	= Path.Combine(dir, f.Key);
				Directory.CreateDirectory(Path.GetDirectoryName(to));
				File.WriteAllBytes(to, f.Value);
			}
			Directory.CreateDirectory(dir);
			File.WriteAllText(Path.Combine(root, READY_FILE), DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
		}

		/*-------------------------------------------------------------------------
		 켤 때 맨 먼저 부른다. 풀어 둔 것이 있으면 지금 것을 temp\backup 에 남기고 옮긴다
		---------------------------------------------------------------------------*/
		static public bool ApplyPending(string root)
		{
			string	dir	= Path.Combine(root, PENDING_PATH);
			if(!Directory.Exists(dir))	return false;
			string	ready	= Path.Combine(root, READY_FILE);
			if(File.Exists(ready)){
				// 바꾼 파일과 그 전의 내용(없던 파일은 null). 하나라도 실패하면 모두 되돌린다
				List<KeyValuePair<string, byte[]>>	old	= new List<KeyValuePair<string, byte[]>>();
				try{
					BackupNow(root);
					Dictionary<string, bool>	paths	= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
					foreach(string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)){
						string	path	= f.Substring(dir.Length);
						if(FindPart(path) == null)	continue;
						string	to		= Path.Combine(root, path);
						byte[]	now		= File.Exists(to)? File.ReadAllBytes(to): null;
						byte[]	data	= File.ReadAllBytes(f);
						if(path == def.INI_FNAME)	data	= keep_secret(data, now ?? new byte[0]);
						Directory.CreateDirectory(Path.GetDirectoryName(to));
						old.Add(new KeyValuePair<string, byte[]>(to, now));
						File.WriteAllBytes(to, data);
						paths[path]	= true;
					}
					// 계획과 타이머는 명단의 번호로 찾는다. 명단이 바뀌었으면 가져온 것에 없는 옛 파일은 남의 것이 된다
					if(paths.ContainsKey(def.CHARACTERS_FULLFNAME)) foreach(string path in GetFiles(root, FindPart(def.CHARACTERS_FULLFNAME))){
						if(paths.ContainsKey(path) || !is_by_char(path))	continue;
						string	to	= Path.Combine(root, path);
						old.Add(new KeyValuePair<string, byte[]>(to, File.ReadAllBytes(to)));
						File.Delete(to);
					}
					File.Delete(ready);		// 여기까지 되면 끝난 것이다. 다시 켜도 또 넣지 않는다
				}catch(Exception ex){
					string	bad	= "";
					for(int i=old.Count-1; i>=0; i--){
						try{
							if(old[i].Value != null)			File.WriteAllBytes(old[i].Key, old[i].Value);
							else if(File.Exists(old[i].Key))	File.Delete(old[i].Key);
						}catch{
							// 쓰지 못해 처음부터 바뀌지 않은 파일이면 되돌릴 것도 없다
							if(!is_content(old[i].Key, old[i].Value))	bad	+= "\n" + old[i].Key;
						}
					}
					// 남겨 두면 켤 때마다 다시 넣어 그 사이의 기록을 덮는다
					try{	File.Delete(ready);	}catch{	}
					delete_dir(dir);
					throw new IOException(ex.Message + ((bad == "")? "\n\n기록은 가져오기 전 그대로입니다. 설정 창에서 다시 가져오세요.":
												"\n\n되돌리지 못한 파일이 있습니다. 가져오기 전의 기록은 " + BACKUP_PATH + " 에 있습니다." + bad), ex);
				}
				delete_dir(dir);
				return true;
			}
			Directory.Delete(dir, true);		// 풀다가 끊긴 것
			return false;
		}
		static private bool is_by_char(string path)
		{
			foreach(string f in new string[]{ def.VOYAGE_PLAN_FULLFNAME, def.VOYAGE_PLAN2_FULLFNAME, def.TIMERS_FULLFNAME, def.QUESTS_FULLFNAME, def.TREASURE_MAPS_FULLFNAME }){
				if(String.Equals(path, f, StringComparison.OrdinalIgnoreCase))	return true;
			}
			return path.StartsWith(def.VOYAGE_PLANS_PATH, StringComparison.OrdinalIgnoreCase);
		}
		static private bool is_content(string fname, byte[] data)
		{
			try{
				if(!File.Exists(fname))	return data == null;
				return (data != null) && (Convert.ToBase64String(File.ReadAllBytes(fname)) == Convert.ToBase64String(data));
			}catch{
				return false;
			}
		}
		static private void delete_dir(string dir)
		{
			try{
				Directory.Delete(dir, true);
			}catch(Exception ex){
				Console.WriteLine(ex.ToString());		// ready.txt 가 없으면 다음에 켤 때 지운다
			}
		}
		// 바꾸기 전의 것을 남긴다. 만든 파일의 이름을 돌려준다
		static public string BackupNow(string root)
		{
			string	dir	= Path.Combine(root, BACKUP_PATH);
			Directory.CreateDirectory(dir);
			string	fname	= Path.Combine(dir, "before_import_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".zip");
			Export(root, fname, PARTS);
			string[]	old	= Directory.GetFiles(dir, "before_import_*.zip");
			Array.Sort(old, StringComparer.Ordinal);
			for(int i=0; i<old.Length-KEEP_BACKUPS; i++)	File.Delete(old[i]);
			return fname;
		}

		/*-------------------------------------------------------------------------
		 ini 의 비밀 줄. ini 는 UTF-16 일 때도 ANSI 일 때도 있다. 형식을 바꾸지 않게
		 UTF-16 이 아니면 바이트 그대로(Latin1) 다룬다
		---------------------------------------------------------------------------*/
		static private Encoding encoding_of(byte[] ini)
		{
			if(ini.Length < 2)	return Encoding.GetEncoding(28591);
			if((ini[0] == 0xff) && (ini[1] == 0xfe))	return Encoding.Unicode;
			if((ini[0] == 0xfe) && (ini[1] == 0xff))	return Encoding.BigEndianUnicode;
			return (ini[1] == 0)? Encoding.Unicode: (ini[0] == 0)? Encoding.BigEndianUnicode: Encoding.GetEncoding(28591);
		}
		static private bool is_secret(string line)
		{
			int	eq	= line.IndexOf('=');
			if(eq < 0)	return false;
			string	key	= line.Substring(0, eq).Trim();		// "user_id = 값"처럼 띄어 적어도 읽히는 줄이다
			foreach(string k in SECRET_KEYS){	if(String.Equals(key, k, StringComparison.OrdinalIgnoreCase))	return true;	}
			return false;
		}
		static private byte[] strip_secret(byte[] ini)
		{
			Encoding		raw	= encoding_of(ini);
			List<string>	res	= new List<string>();
			foreach(string l in raw.GetString(ini).Split('\n')){	if(!is_secret(l))	res.Add(l);	}
			return raw.GetBytes(String.Join("\n", res.ToArray()));
		}
		static private byte[] keep_secret(byte[] ini, byte[] now)
		{
			List<string>	keep	= new List<string>(), res	= new List<string>();
			Encoding		raw	= encoding_of(ini);
			foreach(string l in encoding_of(now).GetString(now).Split('\n')){	if(is_secret(l))	keep.Add(l.TrimEnd('\r'));	}
			bool	is_done	= keep.Count == 0;
			foreach(string l in raw.GetString(strip_secret(ini)).Split('\n')){
				res.Add(l);
				if(is_done || !String.Equals(l.Trim(), "[discord]", StringComparison.OrdinalIgnoreCase))	continue;
				foreach(string k in keep)	res.Add(k + "\r");
				is_done	= true;
			}
			if(!is_done){
				res.Add("[discord]\r");
				foreach(string k in keep)	res.Add(k + "\r");
				res.Add("");
			}
			return raw.GetBytes(String.Join("\n", res.ToArray()));
		}
	}
}
