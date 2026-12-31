using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;


class Art {
    public const int Space=0x101013;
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
        using(var font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(C(color)))g.DrawString(t,font,b,x,y,StringFormat.GenericTypographic);
    }
    // The executable, tray and canvas all use the supplied multi-resolution icon.
    static readonly Icon logo=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    public static void Mark(Graphics g,int x,int y,int size){
        g.DrawIcon(logo,new Rectangle(x-size/2,y-size/2,size,size));
    }
    public static void Glass(Graphics g,int x,int y,int w,int h,int r,int edge){
        using(var path=Round(x,y,w,h,r))
        using(var glass=new LinearGradientBrush(new Rectangle(x,y,w,h),Color.FromArgb(171,43,43,49),Color.FromArgb(190,29,29,34),78f))
        using(var stroke=new Pen(C(edge)))
        using(var shine=new Pen(Color.FromArgb(18,255,255,255))){
            g.FillPath(glass,path);g.DrawPath(stroke,path);
            g.DrawLine(shine,x+r,y+1,x+w-r,y+1);
        }
    }
    public static void Wave(Graphics g,int cx,int cy,double time,double power){
        using(var pen=new Pen(C(0xeaeaec),1.6f)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            for(int i=0;i<15;i++){
                double envelope=Math.Sin(Math.PI*i/14);
                float h=(float)(1+envelope*(1.2+power*5)*(.42+.58*Math.Abs(Math.Sin(time*5+i*.89))));
                g.DrawLine(pen,cx+(i-7)*4,cy-h,cx+(i-7)*4,cy+h);
            }
        }
    }
}
class Soft:Button{
    public int style;
    public bool enabledLive=true;
    bool over,down;
    double highlight;
    readonly Timer tick=new Timer{Interval=15};
    public Soft(){
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;BackColor=Art.C(Art.Space);
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
        tick.Tick+=(s,e)=>{
            double h=over?1:0;
            highlight+=(h-highlight)*.27;
            if(Math.Abs(h-highlight)<.006 || !Visible){
                tick.Stop();highlight=h;
            }
            Invalidate();
        };
    }
    protected override void Dispose(bool d){if(d)tick.Dispose();base.Dispose(d);}
    protected override void OnMouseEnter(EventArgs e){over=true;tick.Start();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=down=false;tick.Start();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    public static int Mix(int a,int b,double t){
        Color l=Art.C(a),r=Art.C(b);t=Math.Max(0,Math.Min(1,t));
        return Color.FromArgb((int)(l.R+(r.R-l.R)*t),(int)(l.G+(r.G-l.G)*t),(int)(l.B+(r.B-l.B)*t)).ToArgb();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        var surface=Parent as Surface;
        if(surface!=null)surface.Behind(g,Bounds);else g.Clear(BackColor);
        if(style==5){
            g.Clear(Art.C(0x161619));
            using(var eye=new Pen(Art.C(Mix(0xb0b0b0,0xffffff,highlight)),1.45f)){
                g.DrawBezier(eye,6,16,12,7,20,7,26,16);
                g.DrawBezier(eye,6,16,12,25,20,25,26,16);
                g.DrawEllipse(eye,13,13,6,6);
            }
        }else if(style==3){
            int fill=enabledLive?0xbeb6e9:0x48484d;
            Art.Box(g,2,5,42,23,11,fill,fill,Mix(fill,0xffffff,highlight));
            using(var b=new SolidBrush(Art.C(enabledLive?0x15151a:0xdddddf)))
                g.FillEllipse(b,enabledLive?23:5,8,17,17);
        }else if(style==6){
            using(var pen=new Pen(Art.C(Mix(0xaaaaae,0xffffff,highlight)),1.5f))g.DrawLine(pen,14,18,24,18);
        }else if(style==4){
            using(var pen=new Pen(Art.C(Mix(0xaaaaae,0xffffff,highlight)),1.6f)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,14,13,24,23);g.DrawLine(pen,24,13,14,23);
            }
            return;
        }
        else{
            var rect=ClientRectangle;
            if(style==1){
                int inset=down?4:2-(int)Math.Round(highlight);
                int a=Mix(0xf3f2f6,0xffffff,highlight),b=0xe6e5eb;
                Art.Box(g,inset,inset,Width-2*inset-1,Height-2*inset-1,7,a,b,a);
                rect.Width-=22;
                using(var pen=new Pen(Art.C(0x17171b),1.6f))
                    g.DrawLines(pen,new[]{new Point(Width-27,21),new Point(Width-24,24),new Point(Width-19,17)});
            }
            if(style==2){
                Art.Glass(g,1,1,Width-3,Height-3,6,Mix(0x3c3c3c,0xa0a0a0,highlight));
                rect.X+=10;rect.Width-=38;
                using(var pen=new Pen(Art.C(0xcbcbcb),1.6f))g.DrawLines(pen,new[]{new Point(Width-25,17),new Point(Width-20,22),new Point(Width-15,17)});
            }
            if(down)rect.Offset(0,1);
            var align=style==2?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter;
            using(var f=new Font(style==1?"Segoe UI Semibold":"Segoe UI",style==1?14:13,FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,Text,f,rect,Art.C(style==1?0x1d1d1d:Mix(style==2?0xe6e6e6:0xc3c3c3,0xffffff,highlight)),align|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        }
        if(Focused && ShowFocusCues){
            using(var border=Art.Round(1,1,Width-3,Height-3,10))
            using(var pen=new Pen(Art.C(0xd4d4d4)))g.DrawPath(pen,border);
        }
    }
}
class Indicator:Form {
    public int level;public string state="Listening";
    double energy,phase,lift,velocity;int baseline;bool leaving;
    readonly Timer drift=new Timer{Interval=20};
    public Indicator(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;
        Size=new Size(100,28);StartPosition=FormStartPosition.Manual;
        using(var p=Art.Round(0,0,100,28,14))Region=new Region(p);
        drift.Tick+=(s,e)=>{
            phase+=.02;energy+=(level/5400.0>energy?.38:.065)*(Math.Min(1,level/5400.0)-energy);
            Opacity=Math.Max(0,Math.Min(.94,Opacity+(leaving?-.12:.11)));
            velocity=(velocity+((leaving?10:0)-lift)*.19)*.67;lift+=velocity;
            Top=baseline+(int)Math.Round(lift);
            if(leaving && Opacity<=0){drift.Stop();Hide();}Invalidate();
        };
    }
    public void Rise(Rectangle a){baseline=a.Top+(a.Height-Height)/2;Location=new Point(a.Left+(a.Width-Width)/2,baseline+13);phase=energy=0;level=0;lift=13;velocity=0;Opacity=0;leaving=false;Show();drift.Start();}
    public void Fade(){if(Visible)leaving=true;}
    protected override void Dispose(bool d){if(d)drift.Dispose();base.Dispose(d);}
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x080000A0;return cp;}}
    public static void Draw(Graphics g,string label,double time,double power){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Art.C(Art.Space));
        Art.Glass(g,1,1,97,25,12,0x48484d);
        if(label=="Listening" && power>.075)Art.Wave(g,50,14,time,power);
        else using(var font=new Font("Segoe UI",12,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,label=="Checking field…"?"Listening":label,font,new Rectangle(0,0,100,27),
                Art.C(0xe3e3e8),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
    protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,state,phase,energy);}
}

class KeyField:TextBox {
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if((m.Msg==15 || m.Msg==792) && TextLength==0 && !Focused && IsHandleCreated){
            using(var g=m.Msg==792 && m.WParam!=IntPtr.Zero?Graphics.FromHdc(m.WParam):CreateGraphics())
                Art.Txt(g,"Paste your key",0,0,14,0xa0a0a0);
        }
    }
}
class MenuPaint:ToolStripProfessionalRenderer{
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
        using(var bg=new SolidBrush(Art.C(0x282828)))e.Graphics.FillRectangle(bg,0,0,e.Item.Width,e.Item.Height);
        if(e.Item.Selected){
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Art.Box(e.Graphics,3,1,e.Item.Width-7,e.Item.Height-3,6,0x4a4a4a,0x3c3c3c,0x555555);
        }
    }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
        using(var p=new Pen(Art.C(0x4c4c4c)))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
    }
}


