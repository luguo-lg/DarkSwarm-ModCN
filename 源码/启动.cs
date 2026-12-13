using System;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal sealed class Translator : ApplicationContext
{
    readonly NotifyIcon icon;
    readonly ChineseLayer layer=new ChineseLayer();
    readonly EnglishReader reader;
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly ToolStripMenuItem beside=new ToolStripMenuItem("改在左边显示中英对照");
    readonly ToolStripMenuItem pause=new ToolStripMenuItem("暂停翻译");
    PanelText panel;
    Rectangle previous;
    int[] lastSignature;
    int lastTop,retries;
    long lastScan;
    bool forcedSide;
    bool warned;
    readonly ToolStripMenuItem status=new ToolStripMenuItem("等候游戏改装页");
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
    static Icon MakeIcon()
    {
        using (var b=new Bitmap(32,32))
        using (Graphics g=Graphics.FromImage(b))
        using (var f=new Font("Microsoft YaHei UI",23,FontStyle.Bold,GraphicsUnit.Pixel))
        {
            g.Clear(Color.FromArgb(15,29,43));
            g.DrawString("译",f,Brushes.White,0,-1);
            g.FillRectangle(Brushes.Orange,2,29,28,3);
            IntPtr h=b.GetHicon();
            try { using(var original=Icon.FromHandle(h)) return (Icon)original.Clone(); }
            finally {DestroyIcon(h);}
        }
    }
    public Translator()
    {
        reader=new EnglishReader();
        icon=new NotifyIcon { Icon=MakeIcon(), Text="DarkSwarm 改装汉化 1.3.2", Visible=true };
        status.Enabled=false;
        var menu=new ContextMenuStrip();
        menu.Items.Add(status);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(beside);
        beside.CheckOnClick=true;
        beside.CheckedChanged+=delegate {forcedSide=false; Reset();};
        menu.Items.Add(pause);
        pause.Click+=delegate {Toggle();};
        menu.Items.Add("退出汉化",null,delegate {ExitThread();});
        icon.ContextMenuStrip=menu;
        icon.DoubleClick+=delegate {Toggle();};
        timer.Interval=150;
        timer.Tick+=delegate{ UpdatePanel(); };
        timer.Start();
        icon.ShowBalloonTip(3000,"DarkSwarm 改装汉化","已启动。打开改装页即可。右键任务栏的“译”可暂停或退出。",ToolTipIcon.Info);
    }
    void Reset()
    {
        if(layer.Visible) layer.Hide();
        panel=null; lastTop=-1; lastSignature=null; retries=0;
        timer.Interval=150;
        status.Text="等候游戏改装页";
    }
    void Toggle()
    {
        timer.Enabled=!timer.Enabled;
        Reset();
        pause.Text=timer.Enabled?"暂停翻译":"恢复翻译";
        if(!timer.Enabled) status.Text="已暂停";
        icon.ShowBalloonTip(1500,"DarkSwarm 改装汉化",timer.Enabled?"已恢复":"已暂停，双击图标恢复",ToolTipIcon.Info);
    }
    void UpdatePanel()
    {
        try
        {
            Rectangle area;
            if(!GameArea.TryBounds(out area)) { if(layer.Visible || panel!=null) Reset(); return; }
            using(var b=GameArea.Capture(area))
            {
                int top=PanelText.GridY(b);
                if(top<0)
                {
                    if(layer.Visible && !beside.Checked && retries++==0) return;
                    if(layer.Visible || panel!=null) Reset();
                    return;
                }
                retries=0;
                bool side=beside.Checked || forcedSide;
                if(layer.Visible && !side && IsOwnLayer(b,top))
                {
                    forcedSide=true;Reset();return;
                }
                int hover=PanelText.Selected(b,top);
                int[] signature=PanelText.Signature(b,top);
                long now=clock.ElapsedMilliseconds;
                bool moved=top!=lastTop;
                bool changed=PanelText.LayoutChanged(lastSignature,signature,hover);
                // 原文换行时整页会上下移动，同样的标题不需要重新识别。
                bool scan=panel==null || area!=previous || panel.Cells.Length!=signature.Length ||
                    (changed && now-lastScan>320) || (hover<0 && now-lastScan>4500);
                if(scan)
                {
                    PanelText next=new PanelText(top);
                    next.ReadGrid(b,top,reader);
                    if(area==previous) next.KeepCoveredName(panel,hover);
                    panel=next;
                    lastTop=top; lastScan=now; previous=area; lastSignature=signature;
                }
                if(panel.Count<2) { if(layer.Visible) layer.Hide(); timer.Interval=150; return; }
                timer.Interval=65;
                lastTop=top;
                if(!panel.UpdateTip(b,top,reader,hover,now) && !scan && !moved) return;
                Rectangle latest;
                if(!GameArea.TryBounds(out latest) || latest!=area) { Reset();return; }
                if(!layer.Present(area,panel,top,side))
                {
                    forcedSide=true;
                    layer.Present(area,panel,top,true);
                }
                status.Text="1.3.2  ·  已识别 "+panel.Count+"/"+panel.Cells.Length+" 格"+(panel.Tip==null?"":"  ·  "+panel.Cells[hover].Zh);
                warned=false;
            }
        }
        catch(Exception ex)
        {
            Reset();
            if(!warned)
            {
                warned=true;
                icon.ShowBalloonTip(4000,"改装汉化已隐藏",ex.Message,ToolTipIcon.Warning);
            }
        }
    }
    static bool IsOwnLayer(Bitmap b,int top)
    {
        int found=0;
        int slots=PanelText.SlotCount(top);
        for(int i=0;i<slots;i++)
        {
            Color p=b.GetPixel(PanelText.Left(i)+6,top+PanelText.Row(i)+40);
            if(p.R==42 && p.G==45 && p.B==49)found++;
        }
        return found>=(slots+1)/2;
    }
    protected override void ExitThreadCore()
    {
        timer.Stop();timer.Dispose();
        layer.Close();layer.Dispose();
        icon.Visible=false;
        icon.ContextMenuStrip.Dispose();
        icon.Icon.Dispose();icon.Dispose();
        base.ExitThreadCore();
    }
    [STAThread]
    public static void Main()
    {
        GameArea.SetProcessDPIAware();
        Application.EnableVisualStyles();
        bool primary;
        using(var single=new Mutex(true,@"Local\DarkSwarmZh_Offline_1",out primary))
        {
            if(!primary) {MessageBox.Show("汉化工具已经在运行。右键任务栏右下角的“译”图标即可管理。","DarkSwarm 改装汉化");return;}
            try { Application.Run(new Translator()); }
            catch(Exception e) { MessageBox.Show(e.Message,"改装汉化暂时无法启动",MessageBoxButtons.OK,MessageBoxIcon.Information); }
        }
    }
}
