using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Cache the nebula and its fine contour lines. Only stars and the orb move.
sealed class Rays : IDisposable {
    const int W=432, H=135;
    readonly Bitmap sky=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
    public readonly Bitmap Image=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
    struct Star { public double x,y,speed,phase; }
    readonly Star[] stars=new Star[235];
    public Rays(){
        var random=new Random(19);
        for(int i=0;i<stars.Length;i++)
            stars[i]=new Star{x=random.NextDouble()*W,y=random.NextDouble()*H,
                speed=2+random.NextDouble()*8,phase=random.NextDouble()*6.28};
        using(var g=Graphics.FromImage(sky)){
            g.Clear(Art.C(Art.Space));
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Art.Halo(g,312,8,234,124,0x473276,150);
            Art.Halo(g,59,53,113,84,0x473f9a,110);
            Art.Halo(g,370,68,108,62,0x596dd7,80);
            for(int i=0;i<42;i++){
                using(var p=new Pen(Color.FromArgb(16+(int)(36*Math.Exp(-Math.Pow((i-21)/5.0,2))),193,182,255),.65f))
                    g.DrawBezier(p,145+i*3,134,280,76-i*3,347,145-i,462,5-i*2);
            }
            // Fade by row so GDI+ cannot wrap the gradient at the first pixel.
            using(var shade=new SolidBrush(Art.C(Art.Space))){
                for(int row=77;row<H;row++){
                    shade.Color=Color.FromArgb((int)(255*Motion.Smooth((row-77)/54.0)),Art.C(Art.Space));
                    g.FillRectangle(shade,0,row,W,1);
                }
            }
        }
        Render(0,Point.Empty);
    }
    public void Render(double seconds,Point pointer){
        using(var g=Graphics.FromImage(Image))
        using(var brush=new SolidBrush(Color.White)){
            g.DrawImageUnscaled(sky,0,0);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            foreach(var s in stars){
                double y=(s.y+seconds*s.speed)%H;
                double x=s.x+5*Math.Sin(seconds*.42+s.phase);
                double dx=x-pointer.X,dy=y-pointer.Y;
                double push=pointer.IsEmpty?0:Math.Max(0,1-Math.Sqrt(dx*dx+dy*dy)/68);
                x+=dx*push*.72;y+=dy*push*.72;
                double fade=Motion.Clamp((128-y)/45)*Motion.Clamp(y/9);
                double light=.55+.26*Math.Sin(seconds*1.4+s.phase)+push;
                brush.Color=Color.FromArgb((int)(235*fade*Motion.Clamp(light)),225,224,255);
                float d=(float)(.35+s.speed*.15+push);
                g.FillEllipse(brush,(float)x,(float)y,d,d);
            }
            Orb(g,56,54,25,seconds,0,pointer);
        }
    }
    public static void Orb(Graphics g,int cx,int cy,int r,double t,double energy,Point pointer){
        Art.Halo(g,cx,cy,r*2,r*2,0x8270ff,100+(int)(energy*70));
        Art.Halo(g,cx-r/3,cy-r/3,r,r,0x78dfff,92);
        using(var brush=new SolidBrush(Color.White)){
            int count=r>16?680:154;
            double a=t*.54,ca=Math.Cos(a),sa=Math.Sin(a);
            for(int i=0;i<count;i++){
                double z=2.0*i/count-1,lat=Math.Sqrt(1-z*z),angle=i*2.39996323;
                double u=Math.Cos(angle)*lat,v=Math.Sin(angle)*lat;
                double depth=z*ca-u*sa;
                double scale=r*(.91+.07*Math.Sin(6*v+t*2+depth*3)+energy*.09);
                double x=cx+(u*ca+z*sa)*scale,y=cy+v*scale;
                double dx=x-pointer.X,dy=y-pointer.Y;
                double scatter=pointer.IsEmpty?0:Motion.Clamp(1-(dx*dx+dy*dy)/360);
                x+=scatter*dx;y+=scatter*dy;
                brush.Color=Color.FromArgb((int)(160+90*depth), (int)(200+46*v), (int)(211-36*v),255);
                float d=(float)(1.23+.48*depth+scatter*.6);
                g.FillEllipse(brush,(float)x,(float)y,d,d);
            }
        }
    }
    public void Dispose(){sky.Dispose();Image.Dispose();}
}
