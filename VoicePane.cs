using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// The pane sits over the transcript. It never edits or clears the transcript.
sealed class VoicePane : Panel {
    readonly Surface sky;
    readonly Timer saveTimer=new Timer{Interval=400};
    readonly Timer motion=new Timer{Interval=16};
    readonly Func<bool,string[],bool> persist;
    readonly Action back;
    readonly Choice natural,smart;
    internal readonly TextBox words;
    internal bool Natural {get;private set;}
    internal bool Dirty {get;private set;}
    internal string Message {get;private set;}
    double position;
    int count;
    readonly int pad,tabY,section;
    bool Tight {get{return Height<520 || Width<430;}}
    const int White=0xf6f4ff, Muted=0xbcbad1, Lilac=0xd7cdff;
    sealed class Choice:Button {
        internal bool Selected;
        bool hover;
        public Choice(string text){
            Text=text;AccessibleName=text;Cursor=Cursors.Hand;
            FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
            SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint,true);
            BackColor=Color.Transparent;
        }
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            bool nav=Text=="Dictation";
            int ink=hover||Selected?White:Muted;
            if(nav){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var p=new Pen(Art.C(ink),1.5f)){
                    g.DrawLine(p,2,16,16,16);g.DrawLine(p,2,16,8,10);g.DrawLine(p,2,16,8,22);
                }
            }
            Art.Txt(g,Text,nav?24:0,nav?7:5,nav?13:15,ink,!nav);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,Color.White,Art.C(0x181823));
        }
    }
    public VoicePane(Surface parent,bool useNatural,string[] terms,Func<bool,string[],bool> write,Action close){
        sky=parent;persist=write;back=close;
        Bounds=sky.Canvas;DoubleBuffered=true;AccessibleName="Voice preferences";
        pad=Tight?20:38;tabY=Tight?87:110;section=Tight?203:253;
        var nav=new Choice("Dictation"){AccessibleName="Back to dictation"};
        nav.SetBounds(pad,Tight?7:15,104,32);nav.Click+=(s,e)=>back();
        natural=new Choice("Natural");smart=new Choice("Smart");
        natural.SetBounds(pad,tabY,82,30);smart.SetBounds(pad+98,tabY,76,30);
        natural.Click+=(s,e)=>SelectMode(true);smart.Click+=(s,e)=>SelectMode(false);
        Natural=useNatural;position=Natural?0:1;MarkSelection();
        words=new TextBox{Multiline=true,AcceptsReturn=true,WordWrap=false,BorderStyle=BorderStyle.None,
            BackColor=Art.C(0x191922),ForeColor=Art.C(White),Font=new Font("Segoe UI",15,GraphicsUnit.Pixel),
            Text=String.Join(Environment.NewLine,terms),AccessibleName="Personal vocabulary",
            AccessibleDescription="Enter one spelling per line. Terms are shared with Google for cloud dictation."};
        int y=section+(Tight?60:70);
        words.SetBounds(pad+14,y+11,Width-2*pad-28,Height-y-(Tight?100:112));
        count=terms.Length;Message="Saves automatically";
        words.TextChanged+=(s,e)=>{count=VoiceControl.Terms(words.Text).Length;Changed();};
        words.GotFocus+=(s,e)=>Invalidate();words.LostFocus+=(s,e)=>Invalidate();
        Controls.AddRange(new Control[]{nav,natural,smart,words});
        saveTimer.Tick+=(s,e)=>Save();
        motion.Tick+=(s,e)=>{
            double goal=Natural?0:1;
            position+=(goal-position)*.25;
            if(Math.Abs(goal-position)<.005){position=goal;motion.Stop();}
            Invalidate(new Rectangle(pad,tabY+30,195,6));
        };
    }
    void MarkSelection(){
        natural.Selected=Natural;smart.Selected=!Natural;
        natural.AccessibleName=Natural?"Natural, selected":"Natural";
        smart.AccessibleName=Natural?"Smart":"Smart, selected";
        natural.Invalidate();smart.Invalidate();
    }
    internal void SelectMode(bool next){
        if(Natural==next)return;
        Natural=next;MarkSelection();
        if(Visible && SystemInformation.IsMenuAnimationEnabled)motion.Start();
        else position=Natural?0:1;
        Changed();
    }
    void Changed(){
        Dirty=true;Message="Saving…";saveTimer.Stop();saveTimer.Start();Invalidate();
    }
    internal bool Save(){
        saveTimer.Stop();
        if(!Dirty)return true;
        string[] terms=VoiceControl.Terms(words.Text);
        Message=null;
        if(terms.Length>1000)Message="Limit of 1,000 terms";
        foreach(string term in terms)if(term.Length>100){Message="100 characters max";break;}
        if(Message==null){
            if(persist(Natural,terms)){Dirty=false;Message="Saved";}
            else Message="Could not save";
        }
        Invalidate();return !Dirty;
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        sky.Behind(g,Bounds);
        var saved=g.Save();g.TranslateTransform(-Left,-Top);
        sky.DrawStars(g,new PointF(-300,-300),0);g.Restore(saved);
        using(var dim=new SolidBrush(Color.FromArgb(56,14,14,23)))g.FillRectangle(dim,ClientRectangle);
        int right=Width-pad,title=Tight?42:57;
        bool error=Dirty && Message!="Saving…";
        using(var font=new Font("Segoe UI",12,GraphicsUnit.Pixel)){
            int w=(int)Math.Ceiling(g.MeasureString(Message,font).Width);
            Art.Txt(g,Message,right-w,Tight?15:23,12,error?0xffbba8:Muted);
            if(right-w>pad+118)using(var b=new SolidBrush(Art.C(error?0xffbba8:Lilac)))g.FillEllipse(b,right-w-11,Tight?22:30,5,5);
        }
        Art.Txt(g,"Voice",pad,title,Tight?24:28,White,true);
        Art.Wave(g,right-30,title+(Tight?17:20),.5,.95);
        using(var p=new Pen(Color.FromArgb(45,218,210,255)))g.DrawLine(p,pad,tabY+32,right,tabY+32);
        float x=pad+(float)position*98;
        using(var p=new Pen(Art.C(Lilac),2)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,x,tabY+32,x+54-(float)position*10,tabY+32);}
        Art.Txt(g,Natural?"Keeps filler words and repetitions.":"Cleans up fillers and punctuation.",pad,tabY+(Tight?43:49),Tight?13:14,Muted);
        int quote=tabY+(Tight?70:80);
        using(var p=new Pen(Art.C(0xb1a0e0),2))g.DrawLine(p,pad+1,quote+3,pad+1,quote+25);
        Art.Txt(g,Natural?"“Let’s, um, let’s meet at five.”":"“Let’s meet at five.”",pad+14,quote,Tight?16:20,White);
        Art.Txt(g,"Personal vocabulary",pad,section,Tight?16:18,White,true);
        string n=count.ToString("N0")+" / 1,000";
        using(var font=new Font("Segoe UI",12,GraphicsUnit.Pixel))
            Art.Txt(g,n,right-g.MeasureString(n,font).Width,section+5,12,count>1000?0xffbba8:Lilac);
        Art.Txt(g,Tight?"One name or term per line.":"Add names and technical terms, one per line.",pad,section+(Tight?28:31),13,Muted);
        int top=words.Top-11;
        using(var path=Art.Round(pad,top,right-pad,words.Height+22,10))
        using(var brush=new SolidBrush(words.BackColor))
        using(var edge=new Pen(Art.C(words.Focused?0xbfb4f0:0x444255))){
            g.FillPath(brush,path);g.DrawPath(edge,path);
        }
        int bottom=words.Bottom+24;
        Art.Txt(g,Tight?"Languages switch automatically.":"Hindi, English and other languages switch automatically.",pad,bottom,12,Lilac);
        Art.Txt(g,Tight?"Cloud dictation shares terms with Google.":"Your vocabulary goes to Google with cloud dictation.",pad,bottom+20,12,Muted);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(keyData==Keys.Escape){back();return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    protected override void Dispose(bool disposing){
        if(disposing){saveTimer.Dispose();motion.Dispose();}
        base.Dispose(disposing);
    }
}
