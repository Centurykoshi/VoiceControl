using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class GlassWave {
    public static void Draw(Graphics g,Rectangle bounds,string name,double time,bool toggle){
        var saved=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2-14);
        if(!SystemInformation.IsMenuAnimationEnabled)time=0;
        using(var glow=new GraphicsPath()){
            glow.AddEllipse(-84,-67,168,134);
            using(var haze=new PathGradientBrush(glow)){
                haze.CenterColor=Color.FromArgb(68,173,158,247);
                haze.SurroundColors=new[]{Color.FromArgb(0,161,147,242)};
                g.FillPath(haze,glow);
            }
        }
        // A continuous, soft field of sound around the central white waveform.
        int span=Math.Min(91,bounds.Width/2-16);
        var points=new PointF[91];
        for(int line=0;line<12;line++){
            double phase=time*.55+line*.15;
            for(int j=0;j<points.Length;j++){
                double u=(j-45)/45.0;
                double height=Math.Pow(1-u*u,2)*Math.Min(56,span*.23);
                points[j]=new PointF((float)(span*u),(float)(height*Math.Sin(u*8+phase)*Math.Cos(u*3.4+line*.12)));
            }
            using(var pen=new Pen(Color.FromArgb(23+line*2,190+line*2,183+line*2,255),.9f))g.DrawLines(pen,points);
        }
        using(var pen=new Pen(Color.White,2.7f)){
            pen.StartCap=pen.EndCap=LineCap.Round;
            for(int i=-3;i<=3;i++){
                float h=(float)((15-4*Math.Abs(i))*(.87+.13*Math.Cos(time*2+i)));
                g.DrawLine(pen,i*5,-h,i*5,h);
            }
        }
        using(var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
        using(var font=new Font("Segoe UI Semibold",12,GraphicsUnit.Pixel))
        using(var body=new Font("Segoe UI",13,GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(Art.C(0xeeeef7)))
        using(var faint=new SolidBrush(Art.C(0xbab8cd))){
            bool chord=name.Contains(" + ");
            if(chord)name=name.Replace(" + ","+");
            string prompt=name.Length==0?"No shortcut selected":(toggle?"Press ":"Hold ")+name+" to dictate";
            string hint=name.Length==0?"Choose a keyboard or mouse shortcut":toggle?"Press again to finish":chord?"Keep holding the last key to speak":"Release when you're done";
            g.DrawString(prompt,body,ink,new RectangleF(-bounds.Width/2+8,25,bounds.Width-16,39),align);
            g.DrawString(hint,body,faint,0,74,align);
        }
        g.Restore(saved);
    }
}
