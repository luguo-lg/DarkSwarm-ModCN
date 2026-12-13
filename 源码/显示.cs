using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// 只在游戏位于前台时取右下角。程序不接管鼠标、键盘，不访问游戏内存。
internal static class GameArea
{
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int L,T,R,B; }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Rect rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window,ref Point point);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] internal static extern bool SetWindowDisplayAffinity(IntPtr window,uint mode);
    static int cachedId;
    static bool matches;
    public static bool TryBounds(out Rectangle area)
    {
        area=Rectangle.Empty;
        IntPtr window=GetForegroundWindow();
        if(window==IntPtr.Zero || IsIconic(window)) return false;
        int pid;
        GetWindowThreadProcessId(window,out pid);
        if (pid<=0) return false;
        if (pid!=cachedId)
        {
            cachedId=pid; matches=false;
            using (var process=Process.GetProcessById(pid))
            {
                string name=process.ProcessName;
                matches=name.Equals("DarkSwarm",StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith("DarkSwarm-Win64-",StringComparison.OrdinalIgnoreCase);
            }
        }
        if(!matches) return false;
        Rect r; Point origin=Point.Empty;
        if(!GetClientRect(window,out r) || !ClientToScreen(window,ref origin) || r.R<1050 || r.B<645) return false;
        double scale=Math.Min(r.R/2560.0,r.B/1440.0);
        area=new Rectangle(origin.X+r.R-(int)Math.Round(520*scale),origin.Y+r.B-(int)Math.Round(720*scale),
            (int)Math.Round(480*scale),(int)Math.Round(700*scale));
        return Screen.FromHandle(window).Bounds.Contains(area);
    }

    public static Bitmap Capture(Rectangle area)
    {
        using (var raw=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb))
        {
            using(var g=Graphics.FromImage(raw))
                g.CopyFromScreen(area.Location,Point.Empty,area.Size,CopyPixelOperation.SourceCopy);
            return Normalize(raw);
        }
    }
    public static Bitmap Normalize(Bitmap raw)
    {
        if(raw.Size==new Size(480,700)) return (Bitmap)raw.Clone();
        var result=new Bitmap(480,700,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(result))
        {
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(raw,new Rectangle(0,0,480,700));
        }
        return result;
    }
}
internal sealed class ChineseLayer : Form
{
    PanelText current;
    int gridTop;
    bool side;
    readonly Timer pointerTimer=new Timer { Interval=15 };
    Point pointer=new Point(-100,-100);
    static readonly Color KeyColor=Color.FromArgb(1,2,3);
    static readonly Color Gold=Color.FromArgb(255,191,57);
    static readonly Color Light=Color.FromArgb(241,247,252);
    static readonly Color Dim=Color.FromArgb(158,168,179);
    static readonly Color Back=Color.FromArgb(8,16,25);
    static readonly Color Cell=Color.FromArgb(42,45,49);
    static readonly Color Highlight=Color.FromArgb(61,47,24);

    public ChineseLayer()
    {
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.Manual;
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        TopMost=true;
        BackColor=KeyColor; TransparencyKey=KeyColor;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        pointerTimer.Tick+=delegate { FollowPointer(); };
        VisibleChanged+=delegate { pointerTimer.Enabled=Visible; };
        Disposed+=delegate { pointerTimer.Dispose(); };
    }

    // 游戏自己画的白色指针位于外部窗口下层。在指针原位给它留一块透明区域，
    // 不画第二个指针，不移动光标，光标移动也不触发文字识别。
    void FollowPointer()
    {
        if(!Visible) return;
        Point now=PointToClient(Cursor.Position);
        if(now==pointer) return;
        int size=(int)Math.Ceiling(29.0*ClientSize.Width/480.0)+8;
        Rectangle oldBox=new Rectangle(pointer.X-6,pointer.Y-6,size,size);
        Rectangle newBox=new Rectangle(now.X-6,now.Y-6,size,size);
        pointer=now;
        if(oldBox.IntersectsWith(ClientRectangle)) Invalidate(oldBox);
        if(newBox.IntersectsWith(ClientRectangle)) Invalidate(newBox);
    }

    internal static void RevealPointer(Graphics g,Point p,float scale)
    {
        // 使用实际窗口像素，边缘不做抗锯齿，保持透明色完全一致。
        int pad=Math.Max(3,(int)Math.Ceiling(2.5*scale));
        int end=(int)Math.Ceiling(20*scale)+pad;
        int mid=(int)Math.Round(7*scale);
        int inner=(int)Math.Ceiling(10*scale)+pad;
        var cutout=new Point[] {
            new Point(p.X-pad,p.Y-pad),new Point(p.X+pad,p.Y-pad),
            new Point(p.X+end,p.Y+mid-1),new Point(p.X+end,p.Y+mid+2),
            new Point(p.X+inner,p.Y+inner),new Point(p.X+mid+2,p.Y+end),
            new Point(p.X+mid-1,p.Y+end),new Point(p.X-pad,p.Y+pad)
        };
        g.SmoothingMode=SmoothingMode.None;
        using(var clear=new SolidBrush(KeyColor)) g.FillPolygon(clear,cutout);
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var p=base.CreateParams;
            // 分层、鼠标穿透、工具窗口、不获取焦点
            p.ExStyle|=0x80000 | 0x20 | 0x80 | 0x08000000;
            return p;
        }
    }
    public bool Present(Rectangle area,PanelText text,int top,bool nextSide)
    {
        current=text; gridTop=top; side=nextSide;
        if(side) area.Offset(-(int)Math.Round(area.Width*1.055),0);
        if(area!=Bounds) Bounds=area;
        if(!Visible)
        {
            Show();
            // 防止识别器反复读到自己刚画的中文。系统不支持时把中文放在原框左边。
            if(!GameArea.SetWindowDisplayAffinity(Handle,0x11) && !side)
            {
                Hide();
                return false;
            }
        }
        pointer=PointToClient(Cursor.Position);
        Text="DarkSwarm 中文 · "+text.Count+"/"+text.Cells.Length+(text.Tip==null?"":" · "+text.Cells[text.Hover].Zh);
        Invalidate();
        return true;
    }
    static void Fill(Graphics g, Color color,int x,int y,int w,int h)
    {
        using(var brush=new SolidBrush(color))g.FillRectangle(brush,x,y,w,h);
    }
    static void Label(Graphics g,string s,int x,int y,int w,int h,float px,Color color,bool bold,bool centered)
    {
        var style=bold?FontStyle.Bold:FontStyle.Regular;
        using(var font=new Font("Microsoft YaHei UI",px,style,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))
        using(var fmt=new StringFormat(StringFormat.GenericTypographic))
        {
            fmt.LineAlignment=StringAlignment.Center;
            fmt.Alignment=centered?StringAlignment.Center:StringAlignment.Near;
            fmt.FormatFlags=StringFormatFlags.NoWrap;
            var box=new RectangleF(x,y,w,h);
            float width=g.MeasureString(s,font,1000,fmt).Width;
            if(width>w)
            {
                using(var small=new Font(font.FontFamily,Math.Max(12,px*w/width),style,GraphicsUnit.Pixel))
                    g.DrawString(s,small,brush,box,fmt);
            }
            else g.DrawString(s,font,brush,box,fmt);
        }
    }
    internal static void Draw(Graphics g,PanelText text,int top,bool beside)
    {
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        int tipY=PanelText.TipY(top);
        if(beside)
        {
            Fill(g,Back,5,top-34,468,tipY-top+60);
            Fill(g,Gold,5,top-34,4,30);
            Label(g,"改装对照",22,top-34,250,30,20,Light,true,false);
            Label(g,"简体中文",368,top-34,95,30,15,Dim,false,true);
        }
        for(int i=0;i<text.Cells.Length;i++)
        {
            Mod m=text.Cells[i]; int y=top+PanelText.Row(i);
            bool active=i==text.Hover;
            Color foreground=active ? Gold : (text.Locked[i]?Dim:Light);
            if(beside)
            {
                int x=63+i%3*135;
                if(i%3==0) Label(g,((i/3+1)*5).ToString(),10,y+24,48,48,21,Dim,true,true);
                Fill(g,active?Highlight:Cell,x,y+5,130,96);
                if(m==null) Label(g,"—",x,y+5,130,96,18,Dim,false,true);
                else
                {
                    Label(g,m.Zh,x+2,y+14,126,41,21,foreground,true,true);
                    Label(g,m.En,x+3,y+55,124,32,13,Dim,false,true);
                }
            }
            else if(m!=null)
            {
                int x=PanelText.Left(i)+4;
                Fill(g,active?Highlight:Cell,x,y+5,105,40);
                Label(g,m.Zh,x+2,y+4,101,40,20,foreground,true,true);
            }
        }
        if(text.Tip!=null)
        {
            int h=(text.Cells[text.Hover].En=="High Explosive Bullets" || text.Cells[text.Hover].En=="Static Damager")?70:48;
            Fill(g,Back,6,tipY+1,460,h);
            Fill(g,Gold,6,tipY+4,3,41);
            Label(g,text.Cells[text.Hover].Zh,16,tipY+1,449,24,19,Gold,true,false);
            Label(g,text.Tip,16,tipY+25,449,24,18,Light,false,false);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(current==null) return;
        e.Graphics.ScaleTransform(ClientSize.Width/480f,ClientSize.Height/700f);
        Draw(e.Graphics,current,gridTop,side);
        e.Graphics.ResetTransform();
        RevealPointer(e.Graphics,pointer,ClientSize.Width/480f);
    }
}
