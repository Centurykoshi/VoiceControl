using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Per-pixel alpha keeps glass edges smooth over both dark and light desktops.
abstract class Overlay:Form {
    [StructLayout(LayoutKind.Sequential,Pack=1)]
    struct Blend {public byte operation,flags,opacity,format;}
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool UpdateLayeredWindow(IntPtr win,IntPtr screen,ref Point pos,ref Size size,IntPtr dc,ref Point src,int key,ref Blend blend,int flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    readonly Bitmap pixels;
    protected Overlay(int width,int height){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;Size=new Size(width,height);
        pixels=new Bitmap(width,height,PixelFormat.Format32bppPArgb);
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x080800A0;return c;}}
    protected override void Dispose(bool d){if(d)pixels.Dispose();base.Dispose(d);}
    protected abstract void PaintFrame(Graphics g);
    internal bool Present(Point pos,double alpha){
        using(var g=Graphics.FromImage(pixels)){
            g.Clear(Color.Transparent);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            PaintFrame(g);
        }
        var blend=new Blend{opacity=(byte)(255*Motion.Clamp(alpha)),format=1};
        var origin=Point.Empty;var size=pixels.Size;
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero),h=IntPtr.Zero,prior=IntPtr.Zero;
        try{
            h=pixels.GetHbitmap(Color.FromArgb(0));prior=SelectObject(dc,h);
            return UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref size,dc,ref origin,0,ref blend,2);
        }finally{
            if(prior!=IntPtr.Zero)SelectObject(dc,prior);
            if(h!=IntPtr.Zero)DeleteObject(h);
            DeleteDC(dc);
        }
    }
    protected static void Glass(Graphics g,int w,int h,int radius){
        using(var path=Art.Round(1,1,w-3,h-3,radius))
        using(var glass=new LinearGradientBrush(new Rectangle(0,0,w,h),Color.FromArgb(247,35,35,40),Color.FromArgb(246,16,16,20),75f))
        using(var rim=new Pen(Color.FromArgb(175,110,110,120),1f)){
            g.FillPath(glass,path);g.DrawPath(rim,path);
        }
    }
}

sealed class Indicator:Overlay {
    public int level;public string state="Listening";
    double energy,phase,alpha;
    Point anchor;
    bool leaving;
    readonly Timer drift=new Timer{Interval=20};
    public Indicator():base(100,28){
        drift.Tick+=(s,e)=>{
            phase+=.02;
            double power=Speech.Meter(level);
            energy+=(power>energy?.42:.08)*(power-energy);
            alpha=Motion.Clamp(alpha+(leaving?-.15:.16));
            if(leaving && alpha<=0){drift.Stop();Hide();return;}
            Present(anchor,alpha);
        };
    }
    internal static Point BottomCenter(Rectangle area){
        return new Point(area.Left+(area.Width-100)/2,area.Bottom-28-22);
    }
    public void Rise(Rectangle area){
        anchor=BottomCenter(area);phase=energy=0;level=0;alpha=.1;leaving=false;
        Location=anchor;Present(anchor,alpha);Show();drift.Start();
    }
    public void Fade(){if(Visible)leaving=true;}
    protected override void Dispose(bool d){if(d)drift.Dispose();base.Dispose(d);}
    public static void Draw(Graphics g,string label,double time,double power){
        g.Clear(Color.Transparent);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Glass(g,100,28,12);
        if((label=="Listening" || label=="Recording" || label=="Live typing") && power>.075)Art.Wave(g,50,14,time,power);
        else{
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            using(var font=new Font("Segoe UI",12,GraphicsUnit.Pixel))
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(label=="Checking field…"?"Listening":label,font,Brushes.White,new RectangleF(0,0,100,27),format);
        }
    }
    protected override void PaintFrame(Graphics g){Draw(g,state,phase,energy);}
}

sealed class Notice:Overlay {
    readonly Timer frames=new Timer{Interval=16};
    readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
    string message="";
    Rectangle area;
    public Notice():base(340,90){frames.Tick+=(s,e)=>Step();}
    internal static double VisibilityAt(double ms){
        return Motion.Smooth(ms/220)*Motion.Smooth((3750-ms)/260);
    }
    void Step(){
        double ms=clock.Elapsed.TotalMilliseconds;
        if(ms>=3750){frames.Stop();Hide();return;}
        double v=VisibilityAt(ms);
        if(ms<255 || ms>=3460)Present(new Point(area.Right-Width-18+(int)(76*(1-v)),area.Bottom-Height-22),v);
    }
    public void Dismiss(){frames.Stop();if(Visible)Hide();}
    public void Slide(string text,Rectangle work){
        if(message==text && clock.IsRunning && clock.ElapsedMilliseconds<12000)return;
        message=text;area=work;clock.Restart();Step();Show();frames.Start();
    }
    internal static void Draw(Graphics g,string text){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Glass(g,340,90,15);
        Art.Mark(g,26,22,18);
        Art.Txt(g,"Voice Control",44,13,13,0xf3f3f6,true);
        using(var font=new Font("Segoe UI",13,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(Art.C(0xd6d6dd)))
            g.DrawString(text,font,brush,new RectangleF(17,37,306,48));
    }
    protected override void PaintFrame(Graphics g){Draw(g,message);}
    protected override void Dispose(bool d){if(d)frames.Dispose();base.Dispose(d);}
}

