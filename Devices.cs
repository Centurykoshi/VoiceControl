using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// A single translucent, fluted glass waveform drawn directly over the sky.
static class GlassWave {
    public static void Draw(Graphics g,Rectangle bounds,string name,double time){
        var saved=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2-21);
        if(!SystemInformation.IsMenuAnimationEnabled)time=0;
        using(var glow=new GraphicsPath()){
            glow.AddEllipse(-158,-122,316,244);
            using(var haze=new PathGradientBrush(glow)){
                haze.CenterColor=Color.FromArgb(38,184,175,235);
                haze.SurroundColors=new[]{Color.FromArgb(0,184,175,235)};
                g.FillPath(haze,glow);
            }
        }
        for(int i=-3;i<=3;i++){
            float h=(float)(new[]{104,74,52,27}[Math.Abs(i)]*(1+.055*Math.Sin(time*1.7+i*.8)));
            float x=i*21-6,y=-h/2;
            using(var bar=new GraphicsPath()){
                bar.AddArc(x,y,12,12,180,180);
                bar.AddArc(x,y+h-12,12,12,0,180);
                bar.CloseFigure();
                using(var fill=new LinearGradientBrush(new RectangleF(x-1,y,14,h),Color.White,Color.Transparent,0f))
                using(var edge=new LinearGradientBrush(new RectangleF(x,y-1,12,h+2),Color.FromArgb(220,248,247,255),Color.FromArgb(75,185,177,224),90f))
                using(var pen=new Pen(edge,1f)){
                    fill.InterpolationColors=new ColorBlend{
                        Positions=new float[]{0,.2f,.49f,.77f,1},
                        Colors=new[]{Color.FromArgb(52,202,193,246),Color.FromArgb(162,243,241,255),Color.FromArgb(32,205,196,255),Color.FromArgb(62,172,164,216),Color.FromArgb(178,233,231,255)}};
                    g.FillPath(fill,bar);g.DrawPath(pen,bar);
                }
            }
        }
        using(var font=new Font("Segoe UI",17,GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(Color.FromArgb(224,223,232)))
        using(var align=new StringFormat{Alignment=StringAlignment.Center})
            g.DrawString("Hold "+name+" to dictate",font,ink,0,82,align);
        using(var font=new Font("Segoe UI",13,GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(Art.C(0xb8b4cd)))
        using(var align=new StringFormat{Alignment=StringAlignment.Center})
            g.DrawString("Keep holding through pauses. Release to finish.",font,ink,0,111,align);
        g.Restore(saved);
    }
}

