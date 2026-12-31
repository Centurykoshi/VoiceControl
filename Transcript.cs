using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

// Draw directly into the shared starfield. No native edit control or child background.
sealed class Transcript : IDisposable {
    readonly Font words=new Font("Segoe UI",23,GraphicsUnit.Pixel);
    readonly Font prompt=new Font("Segoe UI",20,GraphicsUnit.Pixel);
    readonly StringFormat format=new StringFormat{Alignment=StringAlignment.Center};
    int offset,limit,measuredWidth;
    bool follow=true;
    float height,visualY=float.NaN;
    int secondary;
    public int mouseBinding;
    public bool keyToggle,mouseToggle;
    readonly System.Diagnostics.Stopwatch changeMode=new System.Diagnostics.Stopwatch();
    string lastLabel="";
    readonly System.Diagnostics.Stopwatch reveal=new System.Diagnostics.Stopwatch();
    int changed;
    public bool choosing;public string chord="";
    public Action Actions;
    public int elapsedSeconds;
    public string mode="Listening";
    bool showingPreview,active;
    public bool preview {get{return showingPreview;} set{if(showingPreview==value)return;showingPreview=value;if(Actions!=null)Actions();}}
    public bool recording {get{return active;} set{if(active==value)return;active=value;if(Actions!=null)Actions();}}
    public void Preview(int mouse){
        secondary=mouse;
        if(!recording)preview=true;
    }
    public void FinishAnimation(){reveal.Reset();visualY=float.NaN;}
    string value="";
    public bool finishing;
    public double energy;
    public string Text {
        get{return value;}
        set{
            preview=false;
            if(this.value==value)return;
            changed=0;
            while(changed<value.Length && changed<this.value.Length && this.value[changed]==value[changed])changed++;
            while(changed>0 && changed<value.Length && !Char.IsWhiteSpace(value[changed-1]))changed--;
            if(value.Length==0 || !recording)follow=true;
            this.value=value;measuredWidth=0;
            if(Actions!=null)Actions();
            reveal.Restart();
        }
    }
    public void Scroll(int delta){
        offset=Math.Max(0,Math.Min(limit,offset-Math.Sign(delta)*72));
        follow=offset==limit;
    }
    public void Draw(Graphics g,Rectangle bounds,string shortcut,double time){
        int cx=bounds.Left+bounds.Width/2,cy=bounds.Top+bounds.Height/2;
        int width=bounds.Width-(bounds.Width<420?42:80);
        int mouse=secondary!=0?secondary:shortcut.Length==0?mouseBinding:0;
        string binding=mouse==0?shortcut:"Mouse "+(mouse+3);
        bool toggle=mouse==0?keyToggle:mouseToggle;
        string label=choosing?"Shortcut":recording?(finishing?"Finishing":mode):"Transcript";
        if(lastLabel!=label){lastLabel=label;changeMode.Restart();}
        double pulse=recording && !finishing?.5+.5*Math.Sin(time*4):0;
        if(recording)using(var ring=new SolidBrush(Color.FromArgb((int)(22+24*pulse),204,191,250)))
            g.FillEllipse(ring,bounds.Left+17,bounds.Top+29,13,13);
        using(var dot=new SolidBrush(Art.C(recording?0xd3c6ff:0x82808e)))g.FillEllipse(dot,bounds.Left+20,bounds.Top+32,7,7);
        double ease=System.Windows.Forms.SystemInformation.IsMenuAnimationEnabled?Motion.Smooth(changeMode.Elapsed.TotalMilliseconds/150):1;
        Art.Txt(g,label,bounds.Left+36,bounds.Top+25+(int)(3*(1-ease)),14,Soft.Mix(0xbcbacd,0xe3e1ee,ease),true);
        if(recording)Art.Txt(g,(elapsedSeconds/60).ToString("00")+":"+(elapsedSeconds%60).ToString("00"),bounds.Left+128,bounds.Top+26,13,0xc3bfd7);
        bool empty=value.Length==0;
        if(choosing){
            using(var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            using(var ink=new SolidBrush(Art.C(0xf0edf9)))
            using(var minor=new Font("Segoe UI",13,GraphicsUnit.Pixel)){
                g.DrawString(chord.Length==0?"Press your shortcut":chord+" + ...",prompt,ink,cx,cy-31,align);
                ink.Color=Art.C(0xbdb8cf);
                g.DrawString("Try Win + R or Ctrl + Shift + D",minor,ink,cx,cy+7,align);
                g.DrawString("Backspace to clear  /  Esc to cancel",minor,ink,cx,cy+35,align);
            }
            return;
        }
        if(!recording && (empty || preview)){
            GlassWave.Draw(g,bounds,binding,time,toggle);
            return;
        }
        var font=empty?prompt:words;
        format.Alignment=empty?StringAlignment.Center:StringAlignment.Near;
        string caption=empty?(recording?(finishing?"Finishing…":(mode=="On release" || mode=="On stop")?toggle?"Text will appear when you stop":"Text will appear on release":"Speak when you're ready"):"Hold "+shortcut+" to dictate"):value;
        if(empty || measuredWidth!=width){
            height=g.MeasureString(caption,font,width,format).Height;
            limit=Math.Max(0,(int)Math.Ceiling(height)-bounds.Height+190);
            offset=follow?limit:Math.Min(offset,limit);
            measuredWidth=empty?0:width;
        }
        int visible=(int)Math.Ceiling(height)-limit;
        if(limit>0){
            int track=bounds.Height-190,thumb=Math.Max(22,(int)(track*track/height));
            using(var pen=new Pen(Art.C(0x827d99),3)){
                int top=bounds.Top+95+(track-thumb)*offset/limit;
                g.DrawLine(pen,bounds.Right-16,top,bounds.Right-16,top+thumb);
            }
        }
        float goal=cy-visible/2;
        if(float.IsNaN(visualY) || !System.Windows.Forms.SystemInformation.IsMenuAnimationEnabled)visualY=goal;
        else visualY+=(goal-visualY)*.42f;
        int y=(int)Math.Round(visualY);
        g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using(var path=new GraphicsPath()){
            path.AddEllipse(cx-210,cy-171,420,304);
            using(var haze=new PathGradientBrush(path)){
                haze.CenterColor=Color.FromArgb(recording?29:16,161,151,214);
                haze.SurroundColors=new[]{Color.FromArgb(0,161,151,214)};
                g.FillPath(haze,path);
            }
        }
        if(recording){
            double power=finishing?0:energy;
            var state=g.Save();
            g.TranslateTransform(cx,bounds.Bottom-42);g.ScaleTransform(.68f,.68f);
            Art.Wave(g,0,0,time,power);g.Restore(state);
        }
        if(!empty && !recording){
            using(var align=new StringFormat{Alignment=StringAlignment.Center})
            using(var ink=new SolidBrush(Art.C(0xaaa6be)))
            using(var hint=new Font("Segoe UI",13,GraphicsUnit.Pixel))
                g.DrawString(binding.Length==0?"Choose a shortcut in Settings":(toggle?"Press ":"Hold ")+binding+" to dictate again",hint,ink,cx,bounds.Bottom-52,align);
        }

        var saved=g.Save();
        g.SetClip(new Rectangle(cx-width/2,y,width,visible+2),CombineMode.Intersect);
        var rect=new RectangleF(cx-width/2,y-offset,width,height+6);
        double phase=Motion.Smooth(reveal.Elapsed.TotalMilliseconds/145);
        bool animate=!empty && reveal.IsRunning && phase<1 && changed<caption.Length &&
            caption.Length<3000 && System.Windows.Forms.SystemInformation.IsMenuAnimationEnabled;
        using(var ink=new SolidBrush(Art.C(empty?0xc4c3ce:0xf3f3f6))){
            if(!animate)g.DrawString(caption,font,ink,rect,format);
            else using(var layout=(StringFormat)format.Clone()){
                // Fade just the changed words without replaying the entire sentence.
                layout.SetMeasurableCharacterRanges(new[]{new CharacterRange(changed,caption.Length-changed)});
                using(var tail=g.MeasureCharacterRanges(caption,font,rect,layout)[0]){
                    var before=g.Save();
                    g.ExcludeClip(tail);g.DrawString(caption,font,ink,rect,format);
                    g.Restore(before);
                    g.SetClip(tail,CombineMode.Intersect);
                    ink.Color=Color.FromArgb((int)(80+175*phase),ink.Color);
                    g.DrawString(caption,font,ink,rect,format);
                }
            }
        }
        g.Restore(saved);
    }
    public void Dispose(){words.Dispose();prompt.Dispose();format.Dispose();}
}

