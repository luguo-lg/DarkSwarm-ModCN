using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

// 只接收传入的位图。把每个标题单独交给 Windows，避免把相邻两格拼成一行。
internal sealed class EnglishReader
{
    readonly OcrEngine engine;
    public EnglishReader()
    {
        Language en = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(
            l => l.LanguageTag.StartsWith("en-", StringComparison.OrdinalIgnoreCase) || l.LanguageTag == "en");
        if (en != null) engine = OcrEngine.TryCreateFromLanguage(en);
        if (engine == null) throw new InvalidOperationException("未找到 Windows 英语文字识别组件。请在语言选项中安装英语的光学字符识别，或先看随包的中文速查表。");
    }

    public string Read(Bitmap src, Rectangle area, int zoom)
    {
        area.Intersect(new Rectangle(Point.Empty, src.Size));
        if (area.Width < 3 || area.Height < 4) return "";
        int w = area.Width * zoom + 24, h = area.Height * zoom + 24;
        byte[] data = new byte[w * h * 4];
        using (var sample = new Bitmap(w,h,PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(sample))
            {
                g.Clear(Color.FromArgb(32,32,32));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(src, new Rectangle(12,12,w-24,h-24),area,GraphicsUnit.Pixel);
            }
            BitmapData pixels=sample.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try { Marshal.Copy(pixels.Scan0,data,0,data.Length); }
            finally { sample.UnlockBits(pixels); }
        }
        // 保留暗色锁定格的灰字，去掉边框和背景的颜色干扰。
        for(int i=0;i<data.Length;i+=4)
        {
            int light=Math.Min(data[i],Math.Min(data[i+1],data[i+2]));
            byte v=(byte)Math.Min(255,Math.Max(0,(light-52)*3));
            data[i]=data[i+1]=data[i+2]=v;
        }
        using (var writer=new DataWriter())
        {
            writer.WriteBytes(data);
            using(var bmp=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore))
            {
                var operation=engine.RecognizeAsync(bmp);
                int waits=0;
                while(operation.Status==Windows.Foundation.AsyncStatus.Started)
                {
                    if (++waits>2500) { operation.Cancel(); throw new TimeoutException("文字识别超时"); }
                    System.Threading.Thread.Sleep(2);
                }
                var result=operation.GetResults();
                return Regex.Replace(result.Text,@"\s+"," ").Trim();
            }
        }
    }
}
