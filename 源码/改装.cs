using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Reflection;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed class Mod
{
    public string En, Zh, EnglishTip, ChineseTip;
    static readonly List<Mod> list = new List<Mod>();
    static readonly Dictionary<string,Mod> shortNames = new Dictionary<string,Mod>();
    public static IEnumerable<Mod> All { get { return list; } }
    static Mod()
    {
        using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("terms.tsv"))
        using (var r=new StreamReader(stream,Encoding.UTF8))
        {
            string line;
            while ((line=r.ReadLine())!=null)
            {
                if (line.Length==0 || line.StartsWith("#")) continue;
                string[] a=line.Split('\t');
                var m=new Mod {En=a[0],Zh=a[1],EnglishTip=a.Length>=4?a[2]:"",ChineseTip=a.Length>=4?a[3]:""};
                list.Add(m);
                shortNames.Add(Clean(m.En),m);
                if (m.En=="Armor Piercing Bullets" || m.En=="High Explosive Bullets")
                    shortNames.Add(Clean(m.En.Replace(" Bullets","")),m);
                if (m.En=="Motor Enhancement") shortNames.Add("motorenhancem",m);
            }
        }
    }
    static string Clean(string s) { return Regex.Replace(s.ToLowerInvariant(),"[^a-z0-9%]",""); }
    static int Distance(string a,string b)
    {
        int[] d=Enumerable.Range(0,b.Length+1).ToArray();
        for(int i=1;i<=a.Length;i++)
        {
            int last=d[0]; d[0]=i;
            for(int j=1;j<=b.Length;j++)
            {
                int old=d[j];
                d[j]=Math.Min(Math.Min(d[j]+1,d[j-1]+1),last+(a[i-1]==b[j-1]?0:1));
                last=old;
            }
        }
        return d[b.Length];
    }
    public static Mod Find(string raw)
    {
        string s=Clean(raw);
        Mod value;
        if (shortNames.TryGetValue(s,out value)) return value;
        if (s.Length<7) return null;
        int best=s.Length>=14?2:1;
        foreach(var p in shortNames)
        {
            if (Math.Abs(p.Key.Length-s.Length)>best) continue;
            int k=Distance(s,p.Key);
            if (k>best) continue;
            if (k==best && value!=null && value!=p.Value) return null;
            value=p.Value; best=k;
        }
        return value;
    }

    public string Translate(string observed)
    {
        if (EnglishTip.Length==0 || observed.Length==0) return null;
        // 只接受词库中核实过的句子与数字。版本或配置改变时让原文继续可见。
        string expected=Clean(EnglishTip), actual=Clean(observed);
        if (Regex.IsMatch(observed,@"\d[.,]\d") || observed.IndexOfAny(new[]{'-','+','−'})>=0) return null;
        if (actual==expected) return ChineseTip;
        // 缩放后 Windows 偶尔把单独的 1 认成大写 I 或小写 l。
        // 仅当换回 1 后整句完全一致时接受，不对含其他数值的句子进行猜测。
        if (Regex.IsMatch(EnglishTip,@"\b1\b") && !Regex.IsMatch(observed,@"[\d%]"))
        {
            string corrected=Regex.Replace(observed,@"\b[Il]\b","1");
            if (corrected!=observed && Clean(corrected)==expected) return ChineseTip;
        }
        if (Math.Abs(expected.Length-actual.Length)>2) return null;
        if (Regex.Replace(actual,@"[^0-9%]","")!=Regex.Replace(expected,@"[^0-9%]","")) return null;
        if (actual.Length<10) return null;
        if (actual.StartsWith("increases")!=expected.StartsWith("increases") ||
            actual.StartsWith("decreases")!=expected.StartsWith("decreases")) return null;
        return Distance(expected,actual)<=(expected.Length>40 ? 2:1) ? ChineseTip : null;
    }
}

internal sealed class PanelText
{
    public readonly Mod[] Cells;
    public readonly bool[] Locked;
    public PanelText(int top)
    {
        Cells=new Mod[SlotCount(top)];
        Locked=new bool[Cells.Length];
    }
    // 两种面板的最后一排和说明框对齐。近战只有 5 级一排。
    public static int SlotCount(int top) { return top>=360 ? 3 : 12; }
    public static int TipY(int top) { return top+Row(SlotCount(top)-1)+125; }
    public int Hover=-1;
    public string Tip;
    public int Count { get { return Cells.Count(m=>m!=null); } }

    public static int Left(int n) {return 103+n%3*118;}
    public static int Row(int n) {return n/3*122;}
    // 将截图换算到 2560 × 1440 的游戏坐标。底部说明换行时，整张面板可能上移。
    public static int GridY(Bitmap b)
    {
        int best=0,top=-1;
        for(int y=42;y<=114;y++)
        {
            int votes=0, strength=0;
            for(int i=0;i<12;i++)
            {
                int x=Left(i)+5, mid=y+Row(i)+48;
                int before=b.GetPixel(x,mid-2).G;
                int after=b.GetPixel(x,mid+2).G;
                if(before<26 || before>88 || after>=before-11) continue;
                votes++;
                strength+=Math.Min(38,before-after)+Math.Max(0,b.GetPixel(x,mid-1).G-b.GetPixel(x,mid).G);
            }
            if(votes>=7 && strength>best) {best=strength;top=y;}
        }
        if(top>=0) return top;
        // 单排必须在三列都找到标题底边，避免把其他菜单的横线当成改装。
        for(int y=390;y<=495;y++)
        {
            int strength=0;
            for(int i=0;i<3;i++)
            {
                int good=0;
                foreach(int dx in new[]{5,47,91})
                {
                    int x=Left(i)+dx, mid=y+48;
                    int before=b.GetPixel(x,mid-2).G, after=b.GetPixel(x,mid+2).G;
                    if(before<26 || before>88 || after>=before-11) continue;
                    strength+=Math.Min(38,before-after)+Math.Max(0,b.GetPixel(x,mid-1).G-b.GetPixel(x,mid).G);
                    good++;
                }
                if(good<2) { strength=0; break; }
            }
            if(strength>best) { best=strength; top=y; }
        }
        return top;
    }
    public static int Selected(Bitmap b,int y)
    {
        for(int i=0;i<SlotCount(y);i++)
        {
            int count=0;
            for(int x=10;x<=91;x+=16)
            {
                for(int dy=-2;dy<=3;dy++)
                {
                    Color c=b.GetPixel(Left(i)+x, y+Row(i)+dy);
                    if(c.R>174 && c.G>99 && c.G<224 && c.B<104 && c.R>c.G+19)
                    {count++;break;}
                }
            }
            if(count>=4) return i;
        }
        return -1;
    }

    // 分格比对。指针遮住标题时，变化只出现在当前格，不能据此清空整张表。
    public static int[] Signature(Bitmap b,int top)
    {
        int[] values=new int[SlotCount(top)];
        for(int i=0;i<values.Length;i++)
        {
            int a=0;
            for(int y=9;y<42;y+=4)
                for(int x=9;x<94;x+=4)
                    if(b.GetPixel(Left(i)+x,top+Row(i)+y).G>103) a++;
            values[i]=a;
        }
        return values;
    }

    public static bool LayoutChanged(int[] old,int[] now,int hover)
    {
        if(old==null || old.Length!=now.Length) return true;
        for(int i=0;i<now.Length;i++)
            if(i!=hover && Math.Abs(now[i]-old[i])>4) return true;
        return false;
    }

    public void ReadGrid(Bitmap b,int top,EnglishReader reader)
    {
        for(int i=0;i<Cells.Length;i++)
        {
            int x=Left(i), y=top+Row(i);
            string raw=reader.Read(b,new Rectangle(x+4,y+2,106,46),2);
            Mod m=Mod.Find(raw);
            if(m==null) m=Mod.Find(reader.Read(b,new Rectangle(x+3,y+3,108,44),3));
            Cells[i]=m;
            int white=0;
            for(int j=7;j<=42;j+=2)
                for(int k=7;k<=98;k+=2)
                    if(b.GetPixel(x+k,y+j).G>=192) white++;
            Locked[i]=white<6;
        }
    }

    public void KeepCoveredName(PanelText previous,int hover)
    {
        if(previous==null || previous.Cells.Length!=Cells.Length || hover<0 || previous.Cells[hover]==null) return;
        int matches=0;
        for(int i=0;i<Cells.Length;i++)
        {
            if(i==hover || Cells[i]==null || previous.Cells[i]==null) continue;
            if(Cells[i]!=previous.Cells[i]) return;
            matches++;
        }
        if(matches<Math.Min(7,Cells.Length-1)) return;
        Cells[hover]=previous.Cells[hover];
        Locked[hover]=previous.Locked[hover];
    }

    readonly Dictionary<int,ulong> verified=new Dictionary<int,ulong>();
    ulong lastTipPixels;
    long retryAt;
    int misses;
    // 缓存只在本页中使用。比较说明区亮字，排除半透明背景变化。
    static ulong TipPixels(Bitmap b,int top)
    {
        int y0=TipY(top);
        ulong hash=14695981039346656037UL;
        for(int y=0;y<70;y+=2)
        {
            uint bits=0;
            for(int x=7;x<460;x+=2)
            {
                bits=(bits<<1) | (b.GetPixel(x,y0+y).G>150 ? 1u:0u);
                if((x-7)%64==62) { hash=unchecked((hash^bits)*1099511628211UL); bits=0; }
            }
            hash=unchecked((hash^bits)*1099511628211UL);
        }
        return hash;
    }

    public bool UpdateTip(Bitmap b,int top,EnglishReader reader,int hovered,long now)
    {
        bool switched=hovered!=Hover;
        if(hovered<0) { Hover=-1; Tip=null; misses=0; return switched; }
        ulong pixels=TipPixels(b,top);
        if(!switched && pixels==lastTipPixels && (Tip!=null || now<retryAt)) return false;
        if(switched || pixels!=lastTipPixels) misses=0;
        lastTipPixels=pixels;
        ulong known;
        if(Cells[hovered]!=null && verified.TryGetValue(hovered,out known) && known==pixels)
        {
            Hover=hovered; Tip=Cells[hovered].ChineseTip;
            return true;
        }
        ReadTip(b,top,reader,hovered);
        if(Tip!=null) { verified[hovered]=pixels; misses=0; }
        else retryAt=now+(++misses<=3 ? 60 : (misses<=5 ? 300 : 1500));
        return true;
    }

    public void ReadTip(Bitmap b,int top,EnglishReader reader,int hovered)
    {
        Hover=hovered; Tip=null;
        if(hovered<0) return;
        for(int zoom=2;zoom<=3;zoom++)
        {
            // 刚进页面时指针也可能已经挡住某格。底部会单独显示该格完整的英文名。
            int tipY=TipY(top);
            Mod title=Mod.Find(reader.Read(b,new Rectangle(6,tipY,453,27),zoom));
            // 短标题可能漏识别。用格子里读到的名称时，仍须核对完整效果和数值。
            // 刚换格时下方可能还显示上一格标题，不能写回当前格。
            if(title!=null && Cells[hovered]!=null && title!=Cells[hovered]) continue;
            if(title==null) title=Cells[hovered];
            if(title==null) continue;
            string observed=reader.Read(b,new Rectangle(7,tipY+25,453,46),zoom);
            string translated=title.Translate(observed);
            if(translated==null) continue;
            Cells[hovered]=title;
            Tip=translated;
            return;
        }
    }
}
