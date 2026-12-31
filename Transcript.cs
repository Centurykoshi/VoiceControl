using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

// Draw directly into the shared starfield. No native edit control or child background.
sealed class Transcript : IDisposable {
    readonly Font words=new Font("Segoe UI",26,GraphicsUnit.Pixel);
    readonly Font prompt=new Font("Segoe UI",20,GraphicsUnit.Pixel);
    readonly StringFormat format=new StringFormat{Alignment=StringAlignment.Center};
    int offset,limit,measuredWidth;
    float height;
    string value="";
    public bool recording,finishing;
    public double energy;
    public string Text {
        get{return value;}
        set{if(this.value==value)return;this.value=value;measuredWidth=0;}
    }
    public void Scroll(int delta){
        offset=Math.Max(0,Math.Min(limit,offset-Math.Sign(delta)*72));
    }
    public void Draw(Graphics g,Rectangle bounds,string shortcut,double time){
        int cx=bounds.Left+bounds.Width/2,cy=bounds.Top+bounds.Height/2;
        int width=bounds.Width-96;
        bool empty=value.Length==0;
        var font=empty?prompt:words;
        string caption=empty?(recording?(finishing?"Finishing…":"Listening"):"Hold "+shortcut+" to dictate"):value;
        if(empty || measuredWidth!=width){
            height=g.MeasureString(caption,font,width,format).Height;
            limit=Math.Max(0,(int)Math.Ceiling(height)-bounds.Height+190);
            offset=limit;
            measuredWidth=empty?0:width;
        }
        int visible=(int)Math.Ceiling(height)-limit;
        int y=cy-visible/2+(empty && !recording?36:0);
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using(var path=new GraphicsPath()){
            path.AddEllipse(cx-210,cy-171,420,304);
            using(var haze=new PathGradientBrush(path)){
                haze.CenterColor=Color.FromArgb(recording?29:16,161,151,214);
                haze.SurroundColors=new[]{Color.FromArgb(0,161,151,214)};
                g.FillPath(haze,path);
            }
        }
        if(recording && !finishing)Art.Wave(g,cx,bounds.Bottom-38,time,energy);
        else if(empty && !recording)Art.Mark(g,cx,y-43,38);
        var saved=g.Save();
        g.SetClip(new Rectangle(cx-width/2,y,width,visible+2),CombineMode.Intersect);
        using(var ink=new SolidBrush(Art.C(empty?0xc4c3ce:0xf3f3f6)))
            g.DrawString(caption,font,ink,new RectangleF(cx-width/2,y-offset,width,height+6),format);
        g.Restore(saved);
    }
    public void Dispose(){words.Dispose();prompt.Dispose();format.Dispose();}
}
