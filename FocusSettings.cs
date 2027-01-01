using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

sealed class FocusSettings : Form {
    public readonly Dictionary<string,FocusRule> Rules;
    static readonly Color ink=Art.C(0xf4f4fa),muted=Art.C(0xb1b0c1),paper=Art.C(0x16161d),well=Art.C(0x24242e);
    const int LeftCol=24,RightCol=342,Col=288;
    string key="*";
    Button apps,remove;
    TextBox process,prefer,ignore;
    Soft[] modes=new Soft[3];
    Label description,error;
    Counter pointer,radius,margin,flash;
    SwitchRow review,respect,main,chat,bar,side,outline;
    int mode;
    internal sealed class SwitchRow:CheckBox {
        public SwitchRow(){
            Appearance=Appearance.Button;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
            Cursor=Cursors.Hand;DoubleBuffered=true;AccessibleRole=AccessibleRole.CheckButton;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(paper);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int x=Width-38,y=Height/2-10;
            int track=!Enabled?0x33333d:Checked?0xe1dcff:0x50505b;
            Art.Box(g,x,y,36,20,10,track,track,track);
            using(var b=new SolidBrush(Art.C(!Enabled?0x797886:Checked?0x191722:0xdddddf)))
                g.FillEllipse(b,x+(Checked?19:3),y+3,14,14);
            TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,Width-46,Height),Enabled?ink:Art.C(0x898895),
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,ink,paper);
        }
    }
    sealed class Counter:Panel {
        readonly TextBox entry;
        int last,lo,hi;
        public int Value {
            get{int v;return int.TryParse(entry.Text,out v)?Math.Max(lo,Math.Min(hi,v)):last;}
            set{last=Math.Max(lo,Math.Min(hi,value));entry.Text=last.ToString();}
        }
        public Counter(string name,int min,int max,int step){
            BackColor=well;lo=min;hi=max;
            entry=new TextBox{AccessibleName=name,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.None,
                ForeColor=ink,BackColor=well,MaxLength=4,Location=new Point(29,7),Width=42};
            Controls.Add(entry);
            entry.Leave+=(s,e)=>Value=Value;
            entry.KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Up || e.KeyCode==Keys.Down){
                    Value=Value+(e.KeyCode==Keys.Up?step:-step);e.SuppressKeyPress=true;
                }
            };
            foreach(int sign in new[]{-1,1}){
                int delta=sign*step;
                var b=new Soft{Text=sign==1?"+":"−",AccessibleName=(sign==1?"Increase ":"Decrease ")+name,
                    BackColor=well,Location=new Point(sign==1?72:0,0),Size=new Size(28,30)};
                b.Click+=(s,e)=>Value=Value+delta;Controls.Add(b);
            }
        }
    }
    T Put<T>(T control,int x,int y,int w,int h) where T:Control {
        control.SetBounds(x,y,w,h);Controls.Add(control);return control;
    }
    Label Caption(string text,int x,int y,int w,bool bold=false){
        return Put(new Label{Text=text,ForeColor=bold?ink:muted,Font=new Font(bold?"Segoe UI Semibold":"Segoe UI",13,GraphicsUnit.Pixel),TextAlign=ContentAlignment.MiddleLeft},x,y,w,24);
    }
    Soft ActionButton(string text,int x,int y,int w,Action action){
        var b=Put(new Soft{Text=text,BackColor=well},x,y,w,32);
        b.Click+=(s,e)=>action();return b;
    }
    SwitchRow Option(string text,int x,int y){
        return Put(new SwitchRow{Text=text,AccessibleName=text,ForeColor=ink},x,y,Col,32);
    }
    Counter Number(string name,int x,int y,int min,int max,int step){
        Caption(name,x-2,y+3,188);
        return Put(new Counter(name,min,max,step),x+Col-100,y,100,30);
    }
    TextBox Input(string name,int x,int y,int width){
        var host=Put(new Panel{BackColor=well},x,y,width,32);
        var field=new TextBox{BorderStyle=BorderStyle.None,AccessibleName=name,MaxLength=180,BackColor=well,ForeColor=ink};
        host.Controls.Add(field);
        field.SetBounds(9,(32-field.PreferredHeight)/2,width-18,field.PreferredHeight);
        host.Click+=(s,e)=>field.Focus();
        host.Paint+=(s,e)=>{using(var line=new Pen(Art.C(field.Focused?0xd8ceff:0x444450)))e.Graphics.DrawLine(line,0,31,width,31);};
        field.GotFocus+=(s,e)=>host.Invalidate();field.LostFocus+=(s,e)=>host.Invalidate();return field;
    }
    void Pick(int value){
        mode=value;
        for(int i=0;i<3;i++){
            modes[i].style=i==mode?8:9;
            modes[i].Invalidate();
            modes[i].AccessibleDescription=i==mode?"Selected":"";
        }
        description.Text=new[]{"Balances the pointer, page content and your field preferences.",
            "Chooses the closest eligible field inside the pointer radius.",
            "Only types where you have already placed the caret."}[mode];
        foreach(Control c in new Control[]{pointer,main,chat,side,prefer})c.Enabled=mode==0;
        foreach(Control c in new Control[]{respect,bar,radius,margin,ignore,review})c.Enabled=mode!=2;
        flash.Enabled=outline.Checked;
    }
    void ReadRule(){
        var r=Rules[key];
        pointer.Value=r.Pointer;radius.Value=r.Radius;margin.Value=r.Margin;flash.Value=r.Flash;
        review.Checked=r.Review;respect.Checked=r.Respect;main.Checked=r.Main;chat.Checked=r.Chat;side.Checked=r.AvoidSide;
        bar.Checked=r.AvoidBar;outline.Checked=r.Outline;prefer.Text=r.Prefer;ignore.Text=r.Ignore;
        remove.Enabled=key!="*";error.ForeColor=muted;error.Text="Separate labels with commas. For app profiles, enter a name like chrome.exe.";Pick(r.Mode);
    }
    void Store(){
        Rules[key]=new FocusRule{Mode=mode,Pointer=(int)pointer.Value,Radius=(int)radius.Value,Margin=(int)margin.Value,
            Flash=(int)flash.Value,Review=review.Checked,Respect=respect.Checked,Main=main.Checked,Chat=chat.Checked,AvoidSide=side.Checked,
            AvoidBar=bar.Checked,Outline=outline.Checked,Prefer=prefer.Text.Trim(),Ignore=ignore.Text.Trim()};
    }
    void ListApps(){
        apps.Text=key=="*"?"All apps":key+".exe";ReadRule();
    }
    void ChooseProfile(){
        var list=new ContextMenuStrip{ShowImageMargin=false,BackColor=well,ForeColor=ink,Renderer=new MenuPaint(),Font=Font};
        foreach(string app in Rules.Keys.OrderBy(x=>x)){
            string selected=app;
            list.Items.Add(app=="*"?"All apps":app+".exe",null,(s,e)=>{Store();key=selected;ListApps();});
        }
        list.Closed+=(s,e)=>BeginInvoke((Action)(()=>list.Dispose()));
        list.Show(apps,0,apps.Height);
    }
    void AddApp(){
        var app=process.Text.Trim().ToLowerInvariant();
        if(app.EndsWith(".exe"))app=app.Substring(0,app.Length-4);
        if(app.Length==0 || app.Length>90 || app=="*" || app.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0){
            error.ForeColor=Art.C(0xffbfa7);error.Text="Enter a process name like chrome.exe";return;
        }
        Store();
        if(!Rules.ContainsKey(app))Rules.Add(app,Rules["*"].Copy());
        key=app;process.Clear();ListApps();
    }
    public FocusSettings(Dictionary<string,FocusRule> source){
        Rules=source.ToDictionary(pair=>pair.Key,pair=>pair.Value.Copy());
        Text="Voice Control   /   Smart Focus";
        Font=new Font("Segoe UI",13,GraphicsUnit.Pixel);AutoScaleMode=AutoScaleMode.None;
        BackColor=paper;ForeColor=ink;FormBorderStyle=FormBorderStyle.None;DoubleBuffered=true;
        StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
        int h=Math.Min(590,Screen.PrimaryScreen.WorkingArea.Height-12);
        ClientSize=new Size(654+(h<590?SystemInformation.VerticalScrollBarWidth:0),h);AutoScroll=true;
        AutoScrollMinSize=new Size(654,590);
        var header=Put(new Panel{BackColor=Art.C(0x101016)},0,0,654,46);
        header.Paint+=(s,e)=>{
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Art.Mark(e.Graphics,29,23,21);
            Art.Txt(e.Graphics,"Voice Control",49,14,13,0xf0eff6,true);
            Art.Txt(e.Graphics,"/   Smart Focus",147,14,13,0xc9c3e7);
        };
        Point drag=Point.Empty;
        header.MouseDown+=(s,e)=>drag=e.Location;
        header.MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left)Location=new Point(Left+e.X-drag.X,Top+e.Y-drag.Y);};
        var close=new Soft{Text="×",AccessibleName="Close Smart Focus",style=4,Location=new Point(611,5),Size=new Size(38,36),BackColor=header.BackColor};
        close.Click+=(s,e)=>DialogResult=DialogResult.Cancel;header.Controls.Add(close);
        Caption("Profile",22,57,Col,true);Caption("New app profile",340,57,Col,true);
        apps=ActionButton("All apps",LeftCol,84,196,ChooseProfile);apps.AccessibleName="Profile";
        remove=ActionButton("Remove",228,84,84,()=>{if(key!="*"){Rules.Remove(key);key="*";ListApps();}});
        process=Input("Executable name",RightCol,84,196);
        ActionButton("Add app",546,84,84,AddApp);
        for(int i=0;i<3;i++){
            int index=i;
            modes[i]=ActionButton(new[]{"Smart","Nearest","Manual"}[i],24+202*i,132,202,()=>Pick(index));
            modes[i].BackColor=paper;
        }
        description=Caption("",24,170,606);description.TextAlign=ContentAlignment.MiddleCenter;
        respect=Option("Keep the focused field",LeftCol,208);
        outline=Option("Highlight the target",RightCol,208);
        main=Option("Prefer main page content",LeftCol,242);
        bar=Option("Avoid browser address bars",RightCol,242);
        chat=Option("Prioritize chat composers",LeftCol,276);
        side=Option("Deprioritize sidebars",RightCol,276);
        pointer=Number("Pointer influence (%)",LeftCol,326,0,100,5);
        radius=Number("Pointer radius (px)",RightCol,326,100,2000,50);
        margin=Number("Minimum lead (points / px)",LeftCol,364,0,60,2);
        flash=Number("Highlight duration (ms)",RightCol,364,100,1500,50);
        Caption("Prefer field labels",22,404,Col,true);
        Caption("Skip field labels",340,404,Col,true);
        prefer=Input("Preferred labels",LeftCol,432,Col);ignore=Input("Excluded labels",RightCol,432,Col);
        error=Caption("",22,468,608);
        review=Option("Keep the transcript for review when two fields score too closely",LeftCol,498);review.Width=606;
        ActionButton("Reset profile",LeftCol,545,116,()=>{Rules[key]=new FocusRule();ReadRule();}).BackColor=paper;
        CancelButton=ActionButton("Cancel",410,545,86,()=>DialogResult=DialogResult.Cancel);
        var save=ActionButton("Save changes",504,545,126,()=>{Store();DialogResult=DialogResult.OK;});
        save.style=1;AcceptButton=save;
        process.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;AddApp();}};
        outline.CheckedChanged+=(s,e)=>flash.Enabled=outline.Checked;
        ListApps();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        e.Graphics.TranslateTransform(AutoScrollPosition.X,AutoScrollPosition.Y);
        using(var line=new Pen(Art.C(0x34343f))){
            foreach(int y in new[]{200,317,536})e.Graphics.DrawLine(line,24,y,630,y);
            e.Graphics.DrawRectangle(line,0,0,653,589);
        }
    }
}
