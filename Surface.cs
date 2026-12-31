using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class Surface : Panel {
    public bool focused,ready;
    public readonly Transcript page=new Transcript();
    public Rectangle Canvas {get{return new Rectangle(Rail,46,Width-Rail,Height-46);}}
    public string shortcut="Caps Lock";
    readonly Bitmap paper;
    readonly PointF[] stars=new PointF[345];
    readonly Timer timer=new Timer{Interval=40};
    PointF pointer=new PointF(-200,-200);
    readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();

    public const int Rail=368;
    public int Pitch {get{return (Height-348)/4;}}
    public int Row(int i){return 202+Pitch*i+Pitch/2+(i>=2?12:0);}
    public static Size Fit(Size work){
        return new Size(Math.Max(680,Math.Min(976,work.Width-28)),Math.Max(520,Math.Min(620,work.Height-20)));
    }
    public Surface():this(Screen.PrimaryScreen.WorkingArea.Size){}
    public Surface(Size work){
        Size=Fit(work);
        DoubleBuffered=true;
        BackColor=Art.C(Art.Space);
        paper=new Bitmap(Width,Height);
        using(var g=Graphics.FromImage(paper)){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Art.C(0x101016));
            using(var panel=new LinearGradientBrush(new Rectangle(0,46,Rail,Height-46),Art.C(0x1d1e27),Art.C(0x131419),78f))
                g.FillRectangle(panel,0,46,Rail,Height-46);
            int center=Rail+Canvas.Width/2;
            var area=g.Save();g.SetClip(Canvas);
            using(var glow=new GraphicsPath()){
                glow.AddEllipse(center-405,Canvas.Top+Canvas.Height/2-310,810,620);
                using(var brush=new PathGradientBrush(glow)){
                    brush.CenterColor=Color.FromArgb(107,91,79,151);
                    brush.SurroundColors=new[]{Color.FromArgb(0,85,74,145)};
                    g.FillPath(brush,glow);
                }
            }
            using(var pen=new Pen(Color.FromArgb(15,178,172,235),.8f)){
                for(int i=0;i<19;i++){
                    g.DrawBezier(pen,Rail,Height-138+i*7,center-65,Height+70,center+84,Height-235+i*6,Width+10,Height-149+i*10);
                    g.DrawBezier(pen,Rail,147+i*5,center-95,18+i*4,center+49,7,Width+15,115+i*5);
                }
            }
            g.Restore(area);
            using(var bar=new SolidBrush(Art.C(0x15151c)))g.FillRectangle(bar,0,0,Width,46);
            using(var pen=new Pen(Art.C(0x32333e))){
                g.DrawLine(pen,0,46,Width,46);g.DrawLine(pen,Rail,46,Rail,Height);
                g.DrawLine(pen,20,Height-69,Rail-20,Height-69);
            }
            Art.Mark(g,29,23,21);
            Art.Txt(g,"Voice Control",49,14,13,0xf0eff6,true);
            Art.Txt(g,"Settings",22,66,24,0xf4f4fa,true);
            Art.Txt(g,"Gemini API key",23,115,13,0xe7e6ef,true);
            string[] names={"Keyboard","Mouse","Live typing","Launch with Windows"};
            string[] tips={"Hold to speak, release to finish","Optional second shortcut","Show words as you speak","Start in the tray at sign-in"};
            for(int i=0;i<4;i++){
                int y=Row(i);
                if(i%2==0){
                    int top=y-Pitch/2;
                    Art.Glass(g,18,top,Rail-36,Pitch*2,15,0x3b3b47);
                    using(var line=new Pen(Art.C(0x393945)))g.DrawLine(line,35,top+Pitch,Rail-35,top+Pitch);
                }
                Glyph(g,44,y,i);
                Art.Txt(g,names[i],65,y-18,13,0xf5f4fb,true);
                Art.Txt(g,tips[i],65,y+2,11,0xbabac9);
            }
            using(var ring=new Pen(Art.C(0xa5a5bb)))g.DrawEllipse(ring,23,Height-99,12,12);
            Art.Txt(g,"i",28,Height-101,11,0xc4c4d5,true);
            using(var edge=Art.Round(0,0,Width-1,Height-1,14))
            using(var rim=new LinearGradientBrush(ClientRectangle,Art.C(0x48484d),Art.C(0x29292d),63f))
            using(var pen=new Pen(rim))g.DrawPath(pen,edge);
        }
        var rand=new Random(124);
        for(int i=0;i<stars.Length;i++)
            stars[i]=new PointF(5+rand.Next(Width-10),50+rand.Next(Height-60));
        timer.Tick+=(s,e)=>{
            if(FindForm()!=null && FindForm().WindowState==FormWindowState.Minimized)return;
            Point p=PointToClient(Cursor.Position);
            if(!ClientRectangle.Contains(p))p=new Point(-200,-200);
            if(p.X<0 || pointer.X<0)pointer=p;
            else pointer=new PointF(pointer.X+(p.X-pointer.X)*.38f,pointer.Y+(p.Y-pointer.Y)*.38f);
            timer.Interval=page.recording?32:page.Text.Length>0 && !page.preview?60:45;
            Invalidate(Canvas);
        };
        VisibleChanged+=(s,e)=>RefreshMotion();
        HandleCreated+=(s,e)=>RefreshMotion();
    }
    static void Glyph(Graphics g,int x,int y,int kind){
        var state=g.Save();g.TranslateTransform(x,y);
        using(var pen=new Pen(Art.C(0xd1cbed),1.4f)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            if(kind==0){
                using(var rect=Art.Round(-10,-7,20,14,3))g.DrawPath(pen,rect);
                for(int i=-6;i<=6;i+=4)for(int j=-3;j<=0;j+=3)g.DrawLine(pen,i,j,i+.5f,j);
                g.DrawLine(pen,-4,4,4,4);
            }else if(kind==1){
                using(var mouse=Art.Round(-6,-9,12,18,6))g.DrawPath(pen,mouse);
                g.DrawLine(pen,0,-5,0,-2);
            }else if(kind==2){
                for(int i=-2;i<=2;i++){int h=8-Math.Abs(i)*3;g.DrawLine(pen,i*4,-h,i*4,h);}
            }else{g.DrawArc(pen,-8,-8,16,16,-58,296);g.DrawLine(pen,0,-10,0,-1);}
        }
        g.Restore(state);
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
                if(x<5 || x>Width-5 || y<50 || y>Height-6)continue;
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
        Art.Glass(g,242,70,105,25,12,0x42424d);
        using(var dot=new SolidBrush(Art.C(ready?0xd7ccff:0x9898a3)))g.FillEllipse(dot,252,80,5,5);
        Art.Txt(g,ready?"Key saved":"Key required",264,74,12,0xcacacf);
        Art.Box(g,19,142,330,40,10,0x161619,0x161619,focused?0x8a849e:0x414146);
        page.Draw(g,Canvas,shortcut,clock.Elapsed.TotalSeconds);
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();paper.Dispose();page.Dispose();}
        base.Dispose(disposing);
    }
}

