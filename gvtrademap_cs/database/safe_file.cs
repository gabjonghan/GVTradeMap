/*-------------------------------------------------------------------------

 사용자 기록 파일을 안전하게 읽고 쓴다(2027-01-01)

 쓰기: 옆의 새 파일에 모두 쓰고 디스크까지 내려보낸 뒤에 바꾼다. 쓰다가 꺼져도 앞의 것이 남는다.
 읽기: 다른 프로그램이 잠깐 잡고 있으면 1초까지 다시 해 본다. 끝내 못 읽은 파일은 기억해 두었다가,
 처음 덮어쓰기 전에 temp\backup\broken 에 한 벌 남긴다(빈 목록으로 시작한 뒤의 저장이 지난 기록을 지웠다).

---------------------------------------------------------------------------*/
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;

namespace gvtrademap_cs
{
	static public class safe_file
	{
		static private readonly Dictionary<string, bool>	m_unread	= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

		/// <summary>없으면 빈 것. 끝내 읽지 못하면 기억해 두고 예외를 낸다</summary>
		static public string[] ReadLines(string fname)
		{
			if(!File.Exists(fname))	return new string[0];
			for(int i=0; ; i++){
				try{
					return File.ReadAllLines(fname, Encoding.UTF8);
				}catch(Exception){
					if(i >= 9){	MarkUnread(fname);	throw;	}
					Thread.Sleep(100);
				}
			}
		}
		/// <summary>없으면 "". 끝내 읽지 못하면 기억해 두고 예외를 낸다</summary>
		static public string ReadText(string fname)
		{
			if(!File.Exists(fname))	return "";
			for(int i=0; ; i++){
				try{
					return File.ReadAllText(fname, Encoding.UTF8);
				}catch(Exception){
					if(i >= 9){	MarkUnread(fname);	throw;	}
					Thread.Sleep(100);
				}
			}
		}
		/// <summary>있는데 읽지 못한 파일. 비어 있는 것으로 알고 지우면 안 된다</summary>
		static public bool IsUnread(string fname)
		{
			lock(m_unread)	return m_unread.ContainsKey(Path.GetFullPath(fname));
		}
		/// <summary>내용을 다 알아보지 못했다. 덮어쓰기 전에 한 벌 남긴다</summary>
		static public void MarkUnread(string fname)
		{
			lock(m_unread)	m_unread[Path.GetFullPath(fname)]	= true;
		}
		static public void WriteText(string fname, string text){	WriteText(fname, text, Encoding.UTF8);	}
		static public void WriteText(string fname, string text, Encoding encoding)
		{
			byte[]	head	= encoding.GetPreamble(), body = encoding.GetBytes(text), all = new byte[head.Length + body.Length];
			head.CopyTo(all, 0);
			body.CopyTo(all, head.Length);
			WriteBytes(fname, all);
		}
		static public void WriteLines(string fname, List<string> lines)
		{
			StringBuilder	sb	= new StringBuilder();
			foreach(string l in lines)	sb.Append(l).Append("\r\n");
			WriteText(fname, sb.ToString());
		}
		static public void WriteLines(string fname, string[] lines){	WriteLines(fname, new List<string>(lines));	}
		// 켜 둔 동안 되풀이해 저장하므로 달라진 것이 없으면 쓰지 않는다
		static private bool is_same(string fname, byte[] data)
		{
			try{
				FileInfo	f	= new FileInfo(fname);
				if(!f.Exists || (f.Length != data.Length))	return false;
				byte[]		old	= File.ReadAllBytes(fname);
				if(old.Length != data.Length)	return false;
				for(int i=0; i<old.Length; i++)	if(old[i] != data[i])	return false;
				return true;
			}catch(Exception){
				return false;
			}
		}
		/// <summary>실패하면 예외를 내고 앞의 파일은 그대로 둔다</summary>
		static public void WriteBytes(string fname, byte[] data)
		{
			fname	= Path.GetFullPath(fname);
			Directory.CreateDirectory(Path.GetDirectoryName(fname));
			bool	is_unread;
			lock(m_unread)	is_unread	= m_unread.ContainsKey(fname);
			if(is_unread){
				if(File.Exists(fname))	File.Copy(fname, get_backup(fname));
				lock(m_unread)	m_unread.Remove(fname);
			}else if(is_same(fname, data))	return;
			string	tmp	= fname + "." + Thread.CurrentThread.ManagedThreadId.ToString() + ".tmp";		// 두 창의 읽기가 같은 파일을 함께 쓰기도 한다
			try{
				using(FileStream f = new FileStream(tmp, FileMode.Create, FileAccess.Write)){
					f.Write(data, 0, data.Length);
					f.Flush(true);
				}
				for(int i=0; ; i++){
					try{
						if(File.Exists(fname))	File.Replace(tmp, fname, null);
						else					File.Move(tmp, fname);
						return;
					}catch(Exception){
						if(i >= 3)	throw;
						Thread.Sleep(30);
					}
				}
			}finally{
				try{	if(File.Exists(tmp))	File.Delete(tmp);	}catch{	}
			}
		}
		/// <summary>저장한 그림. 없거나 깨졌으면 null 이고, 깨진 것은 옮겨 두어 새로 모을 수 있게 한다. 잠겨서 못 읽으면 예외</summary>
		static public Bitmap LoadImage(string fname)
		{
			if(!File.Exists(fname))	return null;
			byte[]	data	= File.ReadAllBytes(fname);
			Bitmap	b		= null;
			try{
				// 뒤가 잘린 png 도 GDI+ 는 오류 없이 앞부분만 읽는다. 끝 표시(IEND)가 있는지 따로 본다
				if((data.Length < 20) || (Encoding.ASCII.GetString(data, 1, 3) == "PNG") && (Encoding.ASCII.GetString(data, data.Length - 8, 4) != "IEND"))	throw new ArgumentException(fname);
				b	= new Bitmap(new MemoryStream(data));
				b.UnlockBits(b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb));
				return b;
			}catch(Exception ex){
				if(b != null)	b.Dispose();
				if(!(ex is ArgumentException) && !(ex is System.Runtime.InteropServices.ExternalException))	throw;
				SetAside(fname);
				return null;
			}
		}
		/// <summary>지우지 않고 temp\backup\broken 으로 옮긴다</summary>
		static public void SetAside(string fname)
		{
			if(File.Exists(fname))	File.Move(fname, get_backup(fname));
		}
		static private string get_backup(string fname)
		{
			string	dir	= Path.GetFullPath(def.SEAROUTE_PATH + "backup\\broken\\");
			Directory.CreateDirectory(dir);
			string	to	= dir + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_";
			for(int i=0; File.Exists(to + Path.GetFileName(fname)); i++)	to	+= i.ToString() + "_";
			return to + Path.GetFileName(fname);
		}
	}
}
