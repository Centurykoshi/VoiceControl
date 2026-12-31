using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;

// Transparent orthographic renders of tevy's CC0 keyboard and mouse.
// The two key layers separate neighbors so a selected cap can be composited alone.
sealed class Devices : IDisposable {
    static readonly Point[] keys={
        new Point(109,298),new Point(151,168),new Point(189,163),new Point(227,158),
        new Point(265,153),new Point(323,145),new Point(361,140),new Point(399,135),
        new Point(437,130),new Point(495,122),new Point(533,117),new Point(571,112),new Point(609,107)
    };
    public int mouse;
    internal static bool CheckAssets(){
        for(int i=0;i<=24;i++){
            using(var surface=Keyboard(i)){
                Point p=keys[i==0?0:1+(i-1)%12];
                var cap=surface.GetPixel(p.X,p.Y+5);
                if(surface.GetPixel(0,0).A!=0 || cap.A<160 || cap.B<=cap.G)return false;
            }
        }
        using(var back=Read("mouse4"))
        using(var front=Read("mouse5")){
            int changed=0;
            for(int y=0;y<front.Height;y+=3)
                for(int x=0;x<front.Width;x+=3)
                    if(Math.Abs(front.GetPixel(x,y).B-back.GetPixel(x,y).B)>60)changed++;
            return front.GetPixel(0,0).A==0 && back.GetPixel(0,0).A==0 && changed>40;
        }
    }
    string rendered;
    Bitmap image;
    public void Dispose(){if(image!=null){image.Dispose();image=null;}}
    static Bitmap Read(string name){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".png"))
        using(var source=new Bitmap(stream))
            return source.Clone(new Rectangle(Point.Empty,source.Size),PixelFormat.Format32bppPArgb);
    }
    static void Label(Graphics g,string label,int x,int y,float size,bool active){
        var state=g.Save();
        g.TranslateTransform(x,y);
        g.RotateTransform(-7.6f);
        using(var f=new Font("Segoe UI Semibold",size,GraphicsUnit.Pixel))
        using(var a=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
        using(var ink=new SolidBrush(Art.C(active?0x221b39:0xf6f5ff)))
            g.DrawString(label,f,ink,0,0,a);
        g.Restore(state);
    }
    static Bitmap Keyboard(int function){
        var result=Read("keyboard");
        int slot=function==0?0:1+(function-1)%12;
        Point center=keys[slot];
        using(var g=Graphics.FromImage(result))
        using(var caps=Read(slot==0 || slot%2==1?"odd":"even")){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            int radius=slot==0?42:29;
            g.SetClip(new Rectangle(center.X-radius,center.Y-28,2*radius,58));
            g.DrawImageUnscaled(caps,0,0);
            g.ResetClip();
            // F13-F24 share the physical function row on compact keyboards.
            for(int i=1;i<keys.Length;i++)
                Label(g,"F"+(i+(function>12?12:0)),keys[i].X,keys[i].Y-4,14,slot==i);
            Label(g,"Esc",73,174,13,false);
            if(slot==0)Label(g,"Caps",center.X,center.Y-3,16,true);
        }
        return result;
    }
    public void Draw(Graphics g,Rectangle bounds,string shortcut,double seconds){
        string name=mouse==0?shortcut:"Mouse "+(mouse+3);
        if(image==null || rendered!=name){
            Dispose();
            image=mouse==0?Keyboard(shortcut=="Caps Lock"?0:int.Parse(shortcut.Substring(1))):Read(mouse==1?"mouse4":"mouse5");
            rendered=name;
        }
        float scale=Math.Min(1f,(bounds.Width-24)/500f);
        int cx=bounds.Left+bounds.Width/2,cy=bounds.Top+bounds.Height/2;
        var old=g.Save();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        float dy=SystemInformation.IsMenuAnimationEnabled?(float)Math.Sin(seconds*1.45)*2:0;
        float w=(mouse==0?500:316)*scale,h=w*image.Height/image.Width;
        using(var path=new GraphicsPath()){
            path.AddEllipse(cx-w*.5f,cy-32*scale,w,134*scale);
            using(var shade=new PathGradientBrush(path)){
                shade.CenterColor=Color.FromArgb(166,0,0,0);
                shade.SurroundColors=new[]{Color.Transparent};
                g.FillPath(shade,path);
            }
        }
        g.DrawImage(image,cx-w/2,cy-h/2-28*scale+dy,w,h);
        g.Restore(old);
        using(var font=new Font("Segoe UI",18,GraphicsUnit.Pixel))
        using(var ink=new SolidBrush(Art.C(0xe1dfe8)))
        using(var align=new StringFormat{Alignment=StringAlignment.Center})
            g.DrawString("Hold "+name+" to dictate",font,ink,cx,cy+124*scale,align);
    }
}
