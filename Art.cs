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
        using(var pen=new Pen(C(0xeaeaec),2.15f)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            for(int i=0;i<15;i++){
                double envelope=Math.Sin(Math.PI*i/14);
                float h=(float)(1+envelope*(1.1+power*8)*(.42+.58*Math.Abs(Math.Sin(time*7+i*.74))));
                pen.Color=C(Soft.Mix(0xaea5d1,0xffffff,envelope*(.5+.5*power)));
                g.DrawLine(pen,cx+(i-7)*4,cy-h,cx+(i-7)*4,cy+h);
            }
        }
    }
}
class Soft:Button{
    public int style;
    bool enabledState=true;
    double position=1;
    public bool enabledLive{
        get{return enabledState;}
        set{
            enabledState=value;
            if(Visible && IsHandleCreated && SystemInformation.IsMenuAnimationEnabled)tick.Start();
            else position=value?1:0;
            Invalidate();
        }
    }
    bool over,down;
    double highlight;
    readonly Timer tick=new Timer{Interval=15};
    public Soft(){
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;BackColor=Art.C(Art.Space);
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Opaque,true);
        tick.Tick+=(s,e)=>{
            double h=over?1:0;
            highlight+=(h-highlight)*.27;
            double goal=enabledLive?1:0;
            position+=(goal-position)*.26;
            if((Math.Abs(h-highlight)<.006 && Math.Abs(goal-position)<.005) || !Visible){
                position=goal;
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
            int fill=Mix(0x50505b,0xe1dcff,position);
            Art.Box(g,6,6,36,20,10,fill,fill,Mix(fill,0xffffff,highlight));
            using(var b=new SolidBrush(Art.C(Mix(0xdddddf,0x191722,position))))
                g.FillEllipse(b,(float)(9+16*position),9,14,14);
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
            if(style==8 || style==9 || style==10){
                bool selected=style==8;
                int ink=selected?0xf6f4ff:style==9?0xa9a9ba:0xd3cbf2;
                using(var font=new Font(selected?"Segoe UI Semibold":"Segoe UI",12,GraphicsUnit.Pixel)){
                    int w=Math.Min(Width-18,TextRenderer.MeasureText(Text,font,Size.Empty,TextFormatFlags.NoPadding).Width);
                    var box=style==10?new Rectangle(2,0,Width-17,Height):ClientRectangle;
                    var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
                    TextRenderer.DrawText(g,Text,font,box,Art.C(Mix(ink,0xffffff,highlight)),flags|(style==10?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter));
                    using(var pen=new Pen(Art.C(selected?0xd8ceff:0xaaa4c1),1.4f)){
                        if(style==10)g.DrawLines(pen,new[]{new Point(w+9,Height/2-1),new Point(w+12,Height/2+2),new Point(w+15,Height/2-1)});
                        else if(selected)g.DrawLine(pen,(Width-w)/2,Height-4,(Width+w)/2,Height-4);
                    }
                }
                if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
                return;
            }
            if(style==1){
                int inset=down?4:2-(int)Math.Round(highlight);
                int a=Mix(0xf3f2f6,0xffffff,highlight),b=0xe6e5eb;
                Art.Box(g,inset,inset,Width-2*inset-1,Height-2*inset-1,7,a,b,a);
                rect.Width-=22;
                using(var pen=new Pen(Art.C(0x17171b),1.6f))
                    g.DrawLines(pen,new[]{new Point(Width-25,Height/2),new Point(Width-22,Height/2+3),new Point(Width-16,Height/2-4)});
            }
            if(style==2){
                Art.Glass(g,1,1,Width-3,Height-3,6,Mix(0x3c3c3c,0xa0a0a0,highlight));
                rect.X+=7;rect.Width-=27;
                using(var pen=new Pen(Art.C(0xcbcbcb),1.6f))g.DrawLines(pen,new[]{new Point(Width-19,13),new Point(Width-15,17),new Point(Width-11,13)});
            }
            if(down)rect.Offset(0,1);
            var align=style==2?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter;
            using(var f=new Font(style==1?"Segoe UI Semibold":"Segoe UI",style==1?14:style==2?12:13,FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,Text,f,rect,Art.C(style==1?0x1d1d1d:Mix(style==2?0xe6e6e6:0xc3c3c3,0xffffff,highlight)),align|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
        }
        if(Focused && ShowFocusCues){
            using(var border=Art.Round(1,1,Width-3,Height-3,10))
            using(var pen=new Pen(Art.C(0xd4d4d4)))g.DrawPath(pen,border);
        }
    }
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
        using(var bg=new SolidBrush(Art.C(0x202027)))e.Graphics.FillRectangle(bg,0,0,e.Item.Width,e.Item.Height);
        if(e.Item.Selected){
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Art.Box(e.Graphics,3,1,e.Item.Width-7,e.Item.Height-3,6,0x393743,0x302e3a,0x484452);
        }
    }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
        using(var p=new Pen(Art.C(0x4c4c4c)))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
    }
}



