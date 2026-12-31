using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class Surface : Panel {
    public bool focused,ready;
    public string shortcut="Caps Lock";
    readonly Bitmap paper;
    readonly PointF[] stars=new PointF[150];
    readonly Timer timer=new Timer{Interval=32};
    PointF pointer=new PointF(-200,-200);
    readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();

    public Surface(){
        Size=new Size(448,684);
        DoubleBuffered=true;
        BackColor=Art.C(Art.Space);
        paper=new Bitmap(Width,Height);
        using(var g=Graphics.FromImage(paper)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using(var wash=new LinearGradientBrush(ClientRectangle,Art.C(0x19191d),Art.C(0x0e0e11),78f))
                g.FillRectangle(wash,ClientRectangle);
            // A narrow band of reflected light along the curved silver threads.
            for(int i=0;i<34;i++){
                float x=-180+i*23;
                using(var line=new Pen(Color.FromArgb(8+(int)(11*Math.Exp(-Math.Pow((i-26)/6.0,2))),198,198,215),.85f)){
                    g.DrawBezier(line,x,45,x+185,259,x-165,280,x+35,670);
                }
            }
            using(var fade=new LinearGradientBrush(new Rectangle(0,42,448,648),Color.FromArgb(5,14,14,17),Color.FromArgb(230,14,14,17),90f))
                g.FillRectangle(fade,0,46,448,638);
            using(var bar=new SolidBrush(Art.C(0x151518)))g.FillRectangle(bar,0,0,448,46);
            using(var pen=new Pen(Art.C(0x303034))){
                g.DrawLine(pen,0,46,448,46);
                foreach(int y in new[]{222,338,403})g.DrawLine(pen,25,y,422,y);
            }
            Art.Box(g,20,10,26,26,6,0x0d0d10,0x070709,0x1e1e21);
            Art.Mark(g,33,23);
            Art.Txt(g,"Voice Control",55,14,13,0xe8e8eb,true);
            Art.Txt(g,"Voice Control",25,65,27,0xf4f4f6,true);
            Art.Txt(g,"Hold a key to dictate into any text field.",25,102,13,0xb1b1b6);
            Art.Txt(g,"Gemini API key",25,138,14,0xf1f1f4,true);
            Art.Txt(g,"Hold shortcut",25,234,14,0xf1f1f4,true);
            Art.Txt(g,"Hold to speak · release to finish",25,254,12,0xaaaab0);
            Art.Txt(g,"Secondary shortcut",25,286,14,0xf1f1f4,true);
            Art.Txt(g,"Optional push-to-talk key",25,306,12,0xaaaab0);
            Art.Txt(g,"Live typing",25,350,14,0xf1f1f4,true);
            Art.Txt(g,"Show words as you speak",25,370,12,0xaaaab0);
            Art.Txt(g,"Try dictation",25,416,14,0xf1f1f4,true);
            Art.Box(g,25,444,397,87,7,0x18181b,0x151518,0x676571);
            Art.Txt(g,"Click here, hold your shortcut, then speak.",25,538,12,0xaaaab0);
            using(var ring=new Pen(Art.C(0xa5a5aa)))g.DrawEllipse(ring,25,583,12,12);
            Art.Txt(g,"i",30,581,11,0xc4c4ca,true);
            using(var edge=Art.Round(0,0,447,683,14))
            using(var rim=new LinearGradientBrush(ClientRectangle,Art.C(0x48484d),Art.C(0x29292d),63f))
            using(var pen=new Pen(rim))g.DrawPath(pen,edge);
        }
        var rand=new Random(124);
        for(int i=0;i<stars.Length;i++)
            stars[i]=new PointF(5+rand.Next(438),50+rand.Next(617));
        timer.Tick+=(s,e)=>{
            if(FindForm()!=null && FindForm().WindowState==FormWindowState.Minimized)return;
            Point p=PointToClient(Cursor.Position);
            if(!ClientRectangle.Contains(p))p=new Point(-200,-200);
            if(p.X<0 || pointer.X<0)pointer=p;
            else pointer=new PointF(pointer.X+(p.X-pointer.X)*.38f,pointer.Y+(p.Y-pointer.Y)*.38f);
            Invalidate(new Rectangle(2,48,444,628));
        };
        VisibleChanged+=(s,e)=>RefreshMotion();
        HandleCreated+=(s,e)=>RefreshMotion();
    }
    void RefreshMotion(){
        if(Visible && Parent!=null && IsHandleCreated){
            clock.Start();timer.Start();
        }else{timer.Stop();clock.Stop();}
    }
    internal void DrawStars(Graphics g,PointF mouse,double time){
        using(var b=new SolidBrush(Color.White)){
            for(int i=0;i<stars.Length;i++){
                var s=stars[i];
                double dx=s.X-mouse.X,dy=s.Y-mouse.Y;
                double near=Math.Max(0,1-Math.Sqrt(dx*dx+dy*dy)/96);
                float x=s.X+(float)(dx*near*.55+1.7*Math.Sin(i+time*.41));
                float y=s.Y+(float)(dy*near*.55+2.8*Math.Cos(i*4+time*.32));
                if(x<5 || x>443 || y<50 || y>675)continue;
                float r=(float)(.52+.14*(i%4)+near*.7);
                int light=(int)(52+24*Math.Cos(time*1.2+i*5)+near*113+(i%11==0?53:0));
                if(near>.15 || i%11==0){
                    b.Color=Color.FromArgb(light/7,208,203,255);
                    g.FillEllipse(b,x-3*r,y-3*r,6*r,6*r);
                }
                b.Color=Color.FromArgb(light,229,226,247);
                g.FillEllipse(b,x-r,y-r,2*r,2*r);
            }
        }
    }
    public void Behind(Graphics g,Rectangle bounds){
        g.DrawImage(paper,new Rectangle(Point.Empty,bounds.Size),bounds,GraphicsUnit.Pixel);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.DrawImageUnscaled(paper,0,0);
        if(pointer.X>=0){
            using(var lens=new GraphicsPath()){
                lens.AddEllipse(pointer.X-115,pointer.Y-90,230,180);
                using(var glow=new PathGradientBrush(lens)){
                    glow.CenterColor=Color.FromArgb(14,221,220,246);
                    glow.SurroundColors=new[]{Color.FromArgb(0,221,220,246)};
                    g.FillPath(glow,lens);
                }
            }
        }
        DrawStars(g,pointer,clock.Elapsed.TotalSeconds);
        Art.Glass(g,312,73,110,28,6,0x36363c);
        using(var dot=new SolidBrush(Art.C(0xc1b9ea)))g.FillEllipse(dot,321,84,6,6);
        Art.Txt(g,ready?"Key saved":"Key required",334,78,12,0xcacacf);
        Art.Box(g,25,163,397,43,7,0x161619,0x161619,focused?0x8a849e:0x414146);
        Art.Glass(g,353,414,69,21,4,0x414146);
        using(var font=new Font("Segoe UI",11,GraphicsUnit.Pixel))
            TextRenderer.DrawText(g,shortcut,font,new Rectangle(353,414,69,21),Art.C(0xd2d2d8),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();paper.Dispose();}
        base.Dispose(disposing);
    }
}
