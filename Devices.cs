using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;

// Orthographic device renders are cached. Animation only composites the finished image.
sealed class Devices : IDisposable {
    Bitmap image;
    string rendered;
    public int mouse;
    public void Dispose(){if(image!=null)image.Dispose();}
    public void Draw(Graphics g,Rectangle bounds,string shortcut,double seconds){
        string name=mouse==0?shortcut:"Mouse "+(mouse+3);
        if(image==null || rendered!=name){
            Dispose();rendered=name;
            image=new Bitmap(960,580,PixelFormat.Format32bppPArgb);
            using(var d=Graphics.FromImage(image)){
                d.SmoothingMode=SmoothingMode.AntiAlias;
                d.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                d.TranslateTransform(480,290);d.ScaleTransform(2,2);
                if(mouse==0)Keyboard(d,shortcut);
                else Mouse(d,mouse);
            }
        }
        float scale=Math.Min(1f,(bounds.Width-32)/480f);
        int cx=bounds.Left+bounds.Width/2,cy=bounds.Top+bounds.Height/2;
        var old=g.Save();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        float dy=System.Windows.Forms.SystemInformation.IsMenuAnimationEnabled?(float)Math.Sin(seconds*1.45)*2:0;
        g.DrawImage(image,cx-240*scale,cy-145*scale-29+dy,480*scale,290*scale);
        g.Restore(old);
        using(var font=new Font("Segoe UI",18,GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(Art.C(0xe1dfe8)))
        using(var align=new StringFormat{Alignment=StringAlignment.Center})
            g.DrawString("Hold "+name+" to dictate",font,ink,cx,cy+124*scale,align);
    }
    static void Shadow(Graphics g,float w,float h,float y){
        using(var path=new GraphicsPath()){
            path.AddEllipse(-w/2,y-h/2,w,h);
            using(var brush=new PathGradientBrush(path)){
                brush.CenterColor=Color.FromArgb(215,0,0,0);
                brush.SurroundColors=new[]{Color.Transparent};
                g.FillPath(brush,path);
            }
        }
    }
    static void Keyboard(Graphics g,string selected){
        Shadow(g,480,166,46);
        var saved=g.Save();
        g.RotateTransform(-5);
        using(var projection=new Matrix(1,0,-.16f,.84f,0,0))g.MultiplyTransform(projection);
        g.TranslateTransform(-212,-88);
        for(int z=14;z>0;z-=2)
            Art.Box(g,0,z,424,179,13,0x28282e,0x121218,0x44444c);
        Art.Box(g,0,0,424,179,13,0x51515e,0x24242d,0x777781);
        Art.Box(g,5,5,414,169,10,0x111118,0x15151e,0x31313b);
        int bank=selected.StartsWith("F") && int.Parse(selected.Substring(1))>12?12:0;
        Row(g,10,"Esc F"+(bank+1)+" F"+(bank+2)+" F"+(bank+3)+" F"+(bank+4)+" F"+(bank+5)+" F"+(bank+6)+" F"+(bank+7)+" F"+(bank+8)+" F"+(bank+9)+" F"+(bank+10)+" F"+(bank+11)+" F"+(bank+12)+" Del",selected);
        Row(g,39,"~ 1 2 3 4 5 6 7 8 9 0 - = Back:2",selected);
        Row(g,66,"Tab:1.5 Q W E R T Y U I O P [ ] |:1.5",selected);
        Row(g,93,"Caps:2.25 A S D F G H J K L ; ' Enter:1.75",selected);
        Row(g,120,"Shift:2.25 Z X C V B N M , . / Shift:2.75",selected);
        Row(g,147,"Ctrl:1.3 Win:1.3 Alt:1.3 _:5.8 Alt:1.3 Fn:1.3 Ctrl:1.3 ← ↑ →",selected);
        g.Restore(saved);
    }
    static void Row(Graphics g,int y,string layout,string selected){
        var keys=layout.Split(' ');
        double unit=layout.StartsWith("Esc")?404.0/14:404.0/(layout.StartsWith("Ctrl")?16.6:15);
        double x=10;
        using(var f=new Font("Segoe UI Semibold",10,GraphicsUnit.Pixel))
        using(var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            foreach(string key in keys){
                var parts=key.Split(':');
                double w=unit*(parts.Length==2?double.Parse(parts[1],System.Globalization.CultureInfo.InvariantCulture):1);
                int left=(int)Math.Round(x),width=(int)Math.Round(x+w)-left-3;
                string label=parts[0]=="Caps"?"Caps Lock":parts[0]=="_"?"":parts[0];
                bool on=label==selected;
                if(on)Art.Box(g,left-2,y-4,width+4,29,5,0x9f8bea,0x6550aa,0x776bad);
                Art.Box(g,left,y+2,width,21,4,on?0x977fdd:0x272732,on?0x7863b8:0x15151e,on?0xb5a9e9:0x16161a);
                Art.Box(g,left,y-2,width,20,4,on?0xe2dafe:0x4a4a56,on?0xbca9fc:0x292932,on?0xf6f3ff:0x595964);
                using(var ink=new SolidBrush(Art.C(on?0x20182f:0xd7d6df)))
                    g.DrawString(label,f,ink,new RectangleF(left-2,y-3,width+4,21),align);
                x+=w;
            }
        }
    }

    // Sweep an asymmetric domed shell along the mouse, then shade its surface normals.
    struct Vertex {
        public double x,y,z;
        public Vertex(double a,double b,double c){x=a;y=b;z=c;}
        public PointF Screen(){return new PointF((float)(.81*x+.586*y),(float)(.72*(.81*y-.586*x)-.694*z+30));}
    }
    static Vertex Shell(double y,double angle){
        double t=y/118;
        double profile=Math.Pow(Math.Max(.0001,1-Math.Pow(Math.Abs(t),3.2)),.40);
        double width=(65+6*t-5*Math.Exp(-14*t*t))*profile;
        double height=(63+14*t+11*Math.Cos(t*2.8))*profile;
        return new Vertex(width*Math.Sin(angle),y,height*Math.Pow(Math.Max(0,Math.Cos(angle)),.67));
    }
    static void Mouse(Graphics g,int selected){
        Shadow(g,252,165,50);
        var points=new PointF[4];
        using(var brush=new SolidBrush(Color.Black))
        using(var edge=new Pen(Color.Black,.55f)){
            g.SmoothingMode=SmoothingMode.None;
            for(int j=0;j<236;j++){
                double y=j-118;
                for(int i=0;i<164;i++){
                    double a=Math.PI*(.5-i/164.0),b=a-Math.PI/164;
                    var p=Shell(y,a);var q=Shell(y+1,a);var r=Shell(y,b);
                    points[0]=p.Screen();points[1]=q.Screen();points[2]=Shell(y+1,b).Screen();points[3]=r.Screen();
                    double nx=r.z-p.z,ny=(q.z-p.z)*(r.x-p.x)-(q.x-p.x)*(r.z-p.z),nz=p.x-r.x;
                    double len=Math.Sqrt(nx*nx+ny*ny+nz*nz)+.00001;
                    nx/=len;ny/=len;nz/=len;
                    double facing=-.42*nx+.58*ny+.694*nz;
                    if(facing<0)continue;
                    double diffuse=Math.Max(0,-.46*nx-.58*ny+.67*nz);
                    double shine=Math.Pow(Math.Max(0,-.31*nx-.24*ny+.92*nz),10);
                    double rim=Math.Pow(1-facing,4);
                    int light=(int)(22+38*diffuse+33*shine+53*rim);
                    if(a< -1.02)light=(int)(light*.62);
                    light+= (int)(15*Math.Pow(Math.Max(0, y/118.0),3));
                    if((y< -19 && Math.Abs(p.x)<1.5) || (Math.Abs(y+19)<1.1 && Math.Abs(a)<1.02) || Math.Abs(Math.Abs(a)-1.02)<.012)light=12;
                    Color color=Color.FromArgb(light,light,light+Math.Min(12,light/7));
                    if(a< -1.09 && a> -1.37 && y>=-63 && y<=12){
                        int button=y< -26?2:1;
                        bool border=y< -61 || y>10 || Math.Abs(y+26)<2 || a< -1.34 || a> -1.12;
                        color=Art.C(border?0x111117:button==selected?Soft.Mix(0xe5dfff,0x9575ea,(-a-1.12)/.22):0x595961);
                    }
                    brush.Color=edge.Color=color;
                    g.FillPolygon(brush,points);g.DrawPolygon(edge,points);
                }
            }
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var wheel=Shell(-50,0).Screen();
            g.TranslateTransform(wheel.X,wheel.Y+1);g.RotateTransform(-42);
            Art.Box(g,-9,-15,18,30,8,0x121216,0x070709,0x71717a);
            Art.Box(g,-6,-12,12,24,5,0x595962,0x292932,0x81818b);
            for(int k=-9;k<=9;k+=3)g.DrawLine(Pens.Black,-5,k,5,k);
        }
    }
}
