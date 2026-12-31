using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class Surface : Panel {
    public bool focused,ready;
    public readonly Transcript page=new Transcript();
    public Rectangle Canvas {get{return new Rectangle(448,46,Width-448,Height-46);}}
    public string shortcut="Caps Lock";
    readonly Bitmap paper;
    readonly PointF[] stars=new PointF[345];
    readonly Timer timer=new Timer{Interval=32};
    PointF pointer=new PointF(-200,-200);
    readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();

    public Surface(){
        Size=new Size(Math.Max(800,Math.Min(1100,Screen.PrimaryScreen.WorkingArea.Width-36)),684);
        DoubleBuffered=true;
        BackColor=Art.C(Art.Space);
        paper=new Bitmap(Width,Height);
        using(var g=Graphics.FromImage(paper)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using(var wash=new LinearGradientBrush(ClientRectangle,Art.C(0x19191d),Art.C(0x0e0e11),78f))
                g.FillRectangle(wash,ClientRectangle);
            using(var left=new SolidBrush(Color.FromArgb(90,26,26,30)))
                g.FillRectangle(left,0,46,448,Height-46);
            // Keep the controls on a quiet background and put the light behind the waveform.
            using(var panel=new LinearGradientBrush(new Rectangle(0,46,448,638),Art.C(0x1c1c23),Art.C(0x141418),80f))
                g.FillRectangle(panel,0,46,448,638);
            int center=448+(Width-448)/2;
            using(var glow=new GraphicsPath()){
                glow.AddEllipse(center-424,0,848,730);
                using(var brush=new PathGradientBrush(glow)){
                    brush.CenterColor=Color.FromArgb(95,97,84,152);
                    brush.SurroundColors=new[]{Color.FromArgb(0,90,80,145)};
                    var area=g.Save();g.SetClip(Canvas);g.FillPath(brush,glow);g.Restore(area);
                }
            }
            using(var reflection=new Pen(Color.FromArgb(12,205,203,229),.8f)){
                for(int i=0;i<17;i++){
                    g.DrawBezier(reflection,449,495+i*10,680,775+i*4,Width-110,535+i*11,Width+35,310+i*15);
                    g.DrawBezier(reflection,449,166+i*9,610,12+i*4,Width-230,97+i*4,Width-150+i*14,45);
                }
            }
            using(var bar=new SolidBrush(Art.C(0x151518)))g.FillRectangle(bar,0,0,Width,46);
            using(var pen=new Pen(Art.C(0x36363f))){
                g.DrawLine(pen,0,46,Width,46);
                g.DrawLine(pen,448,46,448,Height);
                foreach(int y in new[]{254,332,410,488,566})g.DrawLine(pen,25,y,422,y);
            }
            Art.Mark(g,33,23,22);
            Art.Txt(g,"Voice Control",55,14,13,0xe8e8eb,true);
            Art.Txt(g,"Voice settings",25,79,27,0xf4f4f6,true);
            Art.Txt(g,"Choose how you start and use dictation.",25,117,13,0xb1b1b6);
            Art.Txt(g,"Gemini API key",25,162,14,0xf1f1f4,true);
            Art.Txt(g,"Hold shortcut",25,274,14,0xf1f1f4,true);
            Art.Txt(g,"Hold to speak, release to finish",25,295,12,0xb6b6c1);
            Art.Txt(g,"Secondary shortcut",25,352,14,0xf1f1f4,true);
            Art.Txt(g,"Use a mouse button instead",25,373,12,0xb6b6c1);
            Art.Txt(g,"Live typing",25,430,14,0xf1f1f4,true);
            Art.Txt(g,"Type as you speak, including after pauses",25,451,12,0xb6b6c1);
            Art.Txt(g,"Launch with Windows",25,508,14,0xf1f1f4,true);
            Art.Txt(g,"Start in the system tray when you sign in",25,529,12,0xb6b6c1);
            using(var ring=new Pen(Art.C(0xa5a5aa)))g.DrawEllipse(ring,25,581,12,12);
            Art.Txt(g,"i",30,579,11,0xc4c4ca,true);
            using(var edge=Art.Round(0,0,Width-1,Height-1,14))
            using(var rim=new LinearGradientBrush(ClientRectangle,Art.C(0x48484d),Art.C(0x29292d),63f))
            using(var pen=new Pen(rim))g.DrawPath(pen,edge);
        }
        var rand=new Random(124);
        for(int i=0;i<stars.Length;i++)
            stars[i]=new PointF(5+rand.Next(Width-10),50+rand.Next(617));
        timer.Tick+=(s,e)=>{
            if(FindForm()!=null && FindForm().WindowState==FormWindowState.Minimized)return;
            Point p=PointToClient(Cursor.Position);
            if(!ClientRectangle.Contains(p))p=new Point(-200,-200);
            if(p.X<0 || pointer.X<0)pointer=p;
            else pointer=new PointF(pointer.X+(p.X-pointer.X)*.38f,pointer.Y+(p.Y-pointer.Y)*.38f);
            Invalidate(new Rectangle(2,48,Width-4,Height-50));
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
                if(x<5 || x>Width-5 || y<50 || y>675)continue;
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
        var backdrop=g.Save();g.SetClip(Canvas);DrawStars(g,pointer,clock.Elapsed.TotalSeconds);g.Restore(backdrop);
        Art.Glass(g,312,87,110,28,13,0x42424d);
        using(var dot=new SolidBrush(Art.C(ready?0xd7ccff:0x9898a3)))g.FillEllipse(dot,321,98,6,6);
        Art.Txt(g,ready?"Key saved":"Key required",334,92,12,0xcacacf);
        Art.Box(g,25,189,397,43,7,0x161619,0x161619,focused?0x8a849e:0x414146);
        page.Draw(g,Canvas,shortcut,clock.Elapsed.TotalSeconds);
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();paper.Dispose();page.Dispose();}
        base.Dispose(disposing);
    }
}

