/*-------------------------------------------------------------------------

 Windows 의 글자 인식(Windows.Media.Ocr)
 게임 화면의 한글을 읽는 데 쓴다(도시 이름, 교역소의 품목 이름 등)
 Windows SDK 없이 빌드할 수 있도록 컴파일 참조 없이 리플렉션으로 부른다
 Windows 10 이상 + 한국어 인식기가 있어야 한다(한국어 Windows 에는 들어 있다). 없으면 IsAvailable 이 false

---------------------------------------------------------------------------*/
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace Utility
{
	public class WinOcr
	{
		// 읽은 낱말 하나(공백으로 나뉜 덩어리)와 그림 안의 자리
		public class Word
		{
			public string		text;
			public RectangleF	rect;
		}
		// 읽은 한 줄
		public class Line
		{
			public string		text;
			public List<Word>	words	= new List<Word>();
		}

		private object		m_engine;
		private MethodInfo	m_as_task;
		private MethodInfo	m_as_stream;
		private Type		m_decoder;
		private Type		m_bitmap;
		private Type		m_result;
		private MethodInfo	m_create;
		private MethodInfo	m_get_bitmap;
		private string		m_error	= "";

		public bool IsAvailable{	get{	return m_engine != null;	}}
		public string Error{		get{	return m_error;				}}

		static private Type rt_type(string name, string asm)
		{
			return Type.GetType(name + ", " + asm + ", ContentType=WindowsRuntime", true);
		}

		/*-------------------------------------------------------------------------
		 lang: 인식할 언어("ko")
		---------------------------------------------------------------------------*/
		public WinOcr(string lang)
		{
			try{
				Assembly	rt	= Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
				foreach(MethodInfo m in rt.GetType("System.WindowsRuntimeSystemExtensions").GetMethods()){
					if((m.Name == "AsTask") && m.IsGenericMethod && (m.GetParameters().Length == 1)
						&& (m.GetParameters()[0].ParameterType.Name == "IAsyncOperation`1"))	m_as_task	= m;
				}
				foreach(MethodInfo m in rt.GetType("System.IO.WindowsRuntimeStreamExtensions").GetMethods()){
					if(m.Name == "AsRandomAccessStream")	m_as_stream	= m;
				}
				m_decoder	= rt_type("Windows.Graphics.Imaging.BitmapDecoder", "Windows.Graphics.Imaging");
				m_bitmap	= rt_type("Windows.Graphics.Imaging.SoftwareBitmap", "Windows.Graphics.Imaging");
				m_result	= rt_type("Windows.Media.Ocr.OcrResult", "Windows.Media.Ocr");
				foreach(MethodInfo m in m_decoder.GetMethods()){
					if((m.Name == "CreateAsync") && (m.GetParameters().Length == 1))			m_create		= m;
					if((m.Name == "GetSoftwareBitmapAsync") && (m.GetParameters().Length == 0))	m_get_bitmap	= m;
				}
				Type	language	= rt_type("Windows.Globalization.Language", "Windows.Globalization");
				Type	engine		= rt_type("Windows.Media.Ocr.OcrEngine", "Windows.Media.Ocr");
				object	l			= Activator.CreateInstance(language, new object[]{ lang });
				m_engine	= engine.GetMethod("TryCreateFromLanguage").Invoke(null, new object[]{ l });
				if(m_engine == null)	m_error	= "이 Windows 에 \"" + lang + "\" 글자 인식기가 없습니다.";
			}catch(Exception ex){
				m_engine	= null;
				m_error		= ex.Message;
			}
		}

		private object await(object op, Type result)
		{
			Task	t	= (Task)m_as_task.MakeGenericMethod(result).Invoke(null, new object[]{ op });
			t.Wait();
			return t.GetType().GetProperty("Result").GetValue(t, null);
		}

		/*-------------------------------------------------------------------------
		 그림의 글자를 읽는다
		 실패하면 빈 목록
		 게임의 작은 글자는 3~4배로 키워서 넘겨야 잘 읽힌다(Enlarge)
		---------------------------------------------------------------------------*/
		public List<Line> Read(Bitmap bmp)
		{
			List<Line>	list	= new List<Line>();
			if(m_engine == null)	return list;
			try{
				using(MemoryStream ms = new MemoryStream()){
					bmp.Save(ms, ImageFormat.Bmp);
					ms.Position	= 0;
					object	stream	= m_as_stream.Invoke(null, new object[]{ ms });
					object	dec		= await(m_create.Invoke(null, new object[]{ stream }), m_decoder);
					object	sb		= await(m_get_bitmap.Invoke(dec, null), m_bitmap);
					object	res		= await(m_engine.GetType().GetMethod("RecognizeAsync").Invoke(m_engine, new object[]{ sb }), m_result);
					foreach(object l in (IEnumerable)m_result.GetProperty("Lines").GetValue(res, null)){
						Line	line	= new Line();
						line.text		= (string)l.GetType().GetProperty("Text").GetValue(l, null);
						foreach(object w in (IEnumerable)l.GetType().GetProperty("Words").GetValue(l, null)){
							Word	word	= new Word();
							word.text		= (string)w.GetType().GetProperty("Text").GetValue(w, null);
							object	r		= w.GetType().GetProperty("BoundingRect").GetValue(w, null);
							Type	rt		= r.GetType();
							word.rect		= new RectangleF(	Convert.ToSingle(rt.GetProperty("X").GetValue(r, null)),
																Convert.ToSingle(rt.GetProperty("Y").GetValue(r, null)),
																Convert.ToSingle(rt.GetProperty("Width").GetValue(r, null)),
																Convert.ToSingle(rt.GetProperty("Height").GetValue(r, null)));
							line.words.Add(word);
						}
						list.Add(line);
					}
				}
			}catch(Exception ex){
				m_error	= ex.Message;
			}
			return list;
		}

		/*-------------------------------------------------------------------------
		 그림을 scale 배로 키우고 둘레에 검은 여백(margin)을 둔다
		 낱말의 자리를 원래 그림의 자리로 되돌리려면 (x - margin) / scale
		---------------------------------------------------------------------------*/
		static public Bitmap Enlarge(Bitmap src, int scale, int margin)
		{
			Bitmap	big	= new Bitmap(src.Width * scale + margin * 2, src.Height * scale + margin * 2, PixelFormat.Format32bppArgb);
			using(Graphics g = Graphics.FromImage(big)){
				g.Clear(Color.Black);
				g.InterpolationMode	= System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
				g.PixelOffsetMode	= System.Drawing.Drawing2D.PixelOffsetMode.Half;
				g.DrawImage(src, new Rectangle(margin, margin, src.Width * scale, src.Height * scale),
								new Rectangle(0, 0, src.Width, src.Height), GraphicsUnit.Pixel);
			}
			return big;
		}
	}
}
