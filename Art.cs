using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;


class Art {
    public static Color C(int x){return Color.FromArgb(unchecked((int)0xff000000)|x);}
    public static GraphicsPath Round(int x,int y,int w,int h,int r){
        var p=new GraphicsPath();int d=r*2;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static void Box(Graphics g,int x,int y,int w,int h,int r,int a,int b,int edge){
        using(var p=Round(x,y,w,h,r))using(var br=new LinearGradientBrush(new Rectangle(x,y,w,h),C(a),C(b),24f))
        using(var pen=new Pen(C(edge))){g.FillPath(br,p);g.DrawPath(pen,p);}
    }
    public static void Txt(Graphics g,string t,float x,float y,int size,int color,bool bold=false){
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using(var font=new Font(bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(C(color)))g.DrawString(t,font,b,x,y,StringFormat.GenericTypographic);
    }
    public static void Halo(Graphics g,int x,int y,int w,int h,int color,int op){
        using(var path=new GraphicsPath()){
            path.AddEllipse(x-w,y-h,2*w,2*h);
            using(var b=new PathGradientBrush(path)){
                b.CenterColor=Color.FromArgb(op,C(color));b.SurroundColors=new[]{Color.FromArgb(0,C(color))};g.FillPath(b,path);
            }
        }
    }
    public static void Wave(Graphics g,float x,float y,double time,double level,int n){
        for(int i=0;i<n;i++){
            double t=(double)i/(n-1);
            float amp=(float)(1.4+Math.Sin(Math.PI*t)*(4+level*12)*(.18+.82*Math.Abs(Math.Sin(time*5+i*.79)*Math.Cos(time*2+i*.19))));
            using(var pen=new Pen(Color.FromArgb(155+(int)(95*t),209-(int)(45*t),255),3f)){
                pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,x+i*5,y-amp,x+i*5,y+amp);
            }
        }
    }
    public static void Header(Graphics g){
            Wave(g,34,48,.43,1,8);
            Txt(g,"Voice Control",83,29,26,0xf9f8ff,true);
            Txt(g,"Gemini API key",32,101,16,0xf0eff9,true);
    }
    public static Bitmap Sky(){
        var b=new Bitmap(432,442);
        using(var g=Graphics.FromImage(b)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(C(0x14111f));

            Txt(g,"Hold shortcut",32,198,16,0xf0eff9,true);
            Txt(g,"Live typing",32,255,16,0xf0eff9,true);
            Txt(g,"Show words as you speak",32,280,14,0xadaec4);
        }
        return b;
    }
}
class Surface:Panel{
    public bool focused;
    readonly Timer drift=new Timer{Interval=40};
    readonly System.Diagnostics.Stopwatch time=new System.Diagnostics.Stopwatch();
    readonly Rays rays=new Rays();
    public Surface(){
        DoubleBuffered=true;BackgroundImage=Art.Sky();Size=BackgroundImage.Size;
        drift.Tick+=(s,e)=>{if(Visible)DrawAt(time.Elapsed.TotalSeconds);};
        VisibleChanged+=(s,e)=>RefreshMotion();
        HandleCreated+=(s,e)=>RefreshMotion();
    }
    void RefreshMotion(){
        if(Visible && Parent!=null && IsHandleCreated && SystemInformation.IsMenuAnimationEnabled){
            time.Start();drift.Start();
        }else{drift.Stop();time.Stop();}
    }
    public void DrawAt(double seconds){
        rays.Render(seconds);Invalidate(new Rectangle(0,0,432,135),true);
    }
    // Child windows have their own paint buffers. Sample the exact parent area
    // without asking WinForms to replay the parent with a translated GDI origin.
    public void Backdrop(Graphics g, Rectangle area){
        g.Clear(Art.C(0x14111f));
        var src=Rectangle.Intersect(area,new Rectangle(0,0,432,135));
        if(src.Width>0 && src.Height>0)
            g.DrawImage(rays.Image,new Rectangle(src.X-area.X,src.Y-area.Y,src.Width,src.Height),src,GraphicsUnit.Pixel);
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        base.OnPaintBackground(e);
        if(e.ClipRectangle.Top<135){
            e.Graphics.DrawImageUnscaled(rays.Image,0,0);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Art.Header(e.Graphics);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        using(var pen=new Pen(Art.C(focused?0xb5a5ff:0x484854),focused?2:1))e.Graphics.DrawLine(pen,32,166,400,166);
    }
    protected override void Dispose(bool d){if(d){drift.Dispose();rays.Dispose();if(BackgroundImage!=null)BackgroundImage.Dispose();}base.Dispose(d);}
}
class Soft:Button{
    public int style;
    bool on,over,down;
    double x,v,highlight;
    readonly Timer tick=new Timer{Interval=15};
    public bool active{get{return on;}set{on=value;if(!Visible||!IsHandleCreated){x=value?1:0;v=0;}else tick.Start();Invalidate();}}
    public Soft(){
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;BackColor=Art.C(0x14111f);
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
        tick.Tick+=(s,e)=>{
            double target=on?1:0,h=over?1:0;
            v=(v+(target-x)*.22)*.66;x+=v;highlight+=(h-highlight)*.27;
            if(Math.Abs(x-target)+Math.Abs(v)+Math.Abs(h-highlight)<.006 || !Visible){
                tick.Stop();x=target;v=0;highlight=h;
            }
            Invalidate();
        };
    }
    protected override void Dispose(bool d){if(d)tick.Dispose();base.Dispose(d);}
    protected override void OnMouseEnter(EventArgs e){over=true;tick.Start();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=down=false;tick.Start();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    public double savedAt=-1;
    public static int Mix(int a,int b,double t){
        Color l=Art.C(a),r=Art.C(b);t=Math.Max(0,Math.Min(1,t));
        return Color.FromArgb((int)(l.R+(r.R-l.R)*t),(int)(l.G+(r.G-l.G)*t),(int)(l.B+(r.B-l.B)*t)).ToArgb();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        var panel=Parent as Surface;
        if(panel!=null)panel.Backdrop(g,Bounds);else g.Clear(BackColor);
        if(style==4){
            using(var pen=new Pen(Art.C(Mix(0xd2c6ee,0xffffff,highlight)),1.6f)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,14,13,24,23);g.DrawLine(pen,24,13,14,23);
            }
            return;
        }
        if(style==1 && savedAt>=0){Motion.Confirm(g,Width,Height,savedAt);return;}
        if(style==3){
            int fill=Mix(0x474754,0xb6a4ff,x);
            Art.Box(g,2,4,41,23,11,fill,fill,Mix(fill,0xe9e4ff,highlight));
            g.FillEllipse(Brushes.White,5+(float)x*18,7,17,17);
        }else{
            var rect=ClientRectangle;
            if(style==1){
                int inset=down?4:2-(int)Math.Round(highlight);
                int a=Mix(0xd8c6ff,0xd8d0ff,highlight),b=Mix(0xb6a0ff,0xc1d4ff,highlight);
                Art.Box(g,inset,inset,Width-2*inset-1,Height-2*inset-1,14,a,b,a);
            }
            if(style==2){
                rect.Width-=22;
                using(var pen=new Pen(Art.C(0xbeb5ef),1.6f))g.DrawLines(pen,new[]{new Point(Width-16,17),new Point(Width-11,22),new Point(Width-6,17)});
            }
            if(down)rect.Offset(0,1);
            var align=style==2?TextFormatFlags.Right:TextFormatFlags.HorizontalCenter;
            using(var f=new Font("Segoe UI Semibold",style==1?16:style==2?15:14,FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,Text,f,rect,Art.C(style==1?0x19162a:Mix(style==2?0xc8bcff:0xbdbdcf,0xffffff,highlight)),align|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        }
        if(Focused && ShowFocusCues){
            using(var border=Art.Round(1,1,Width-3,Height-3,10))
            using(var pen=new Pen(Art.C(0xc8bafa)))g.DrawPath(pen,border);
        }
    }
}
class Indicator:Form {
    public int level;public string state="Listening";
    double energy,phase,lift,velocity;int baseline;bool leaving;
    readonly Timer drift=new Timer{Interval=20};
    public Indicator(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;
        Size=new Size(212,54);StartPosition=FormStartPosition.Manual;
        using(var p=Art.Round(0,0,212,54,27))Region=new Region(p);
        drift.Tick+=(s,e)=>{
            phase+=.02;energy+=.24*(Math.Min(1,level/5400.0)-energy);
            Opacity=Math.Max(0,Math.Min(1,Opacity+(leaving?-.12:.11)));
            velocity=(velocity+((leaving?10:0)-lift)*.19)*.67;lift+=velocity;
            Top=baseline+(int)Math.Round(lift+Math.Sin(phase*2)*1.5);
            if(leaving && Opacity<=0){drift.Stop();Hide();}Invalidate();
        };
    }
    public void Rise(Rectangle a){baseline=a.Bottom-96;Location=new Point(a.Left+(a.Width-Width)/2,baseline+13);phase=0;lift=13;velocity=0;Opacity=0;leaving=false;Show();drift.Start();}
    public void Fade(){if(Visible)leaving=true;}
    protected override void Dispose(bool d){if(d)drift.Dispose();base.Dispose(d);}
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x080000A0;return cp;}}
    public static void Draw(Graphics g,string label,double time,double power){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Art.Box(g,1,1,209,51,25,0x30204b,0x1a122b,0x7151a2);
        Art.Halo(g,58+(int)(8*Math.Sin(time)),9,60,40,0xab6eff,65+(int)(45*power));
        Art.Wave(g,21,27,time,power,13);Art.Txt(g,label,98,16,15,0xf1eeff,true);
        
    }
    protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,state,phase,energy);}
}

class KeyField:TextBox {
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if((m.Msg==15 || m.Msg==792) && TextLength==0 && !Focused && IsHandleCreated){
            using(var g=m.Msg==792 && m.WParam!=IntPtr.Zero?Graphics.FromHdc(m.WParam):CreateGraphics())
                Art.Txt(g,"Paste your key",0,0,14,0x9999af);
        }
    }
}
class MenuPaint:ToolStripProfessionalRenderer{
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
        using(var bg=new SolidBrush(Art.C(0x212137)))e.Graphics.FillRectangle(bg,0,0,e.Item.Width,e.Item.Height);
        if(e.Item.Selected){
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Art.Box(e.Graphics,3,1,e.Item.Width-7,e.Item.Height-3,6,0x433863,0x372e50,0x50416f);
        }
    }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
        using(var p=new Pen(Art.C(0x48405d)))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
    }
}

