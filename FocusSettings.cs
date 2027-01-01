using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

sealed class FocusSettings : Form {
    public readonly Dictionary<string,FocusRule> Rules;
    readonly Color ink=Art.C(0x153d39),muted=Art.C(0x506961),teal=Art.C(0x116859),paper=Art.C(0xf5f5ef);
    string key="*";
    ComboBox apps;
    TextBox process,prefer,ignore;
    Button remove;
    Button[] modes=new Button[3];
    Label description,error;
    NumericUpDown pointer,radius,margin,flash;
    CheckBox review,respect,main,chat,bar,side,outline;
    int mode;
    T Put<T>(T control,int x,int y,int w,int h) where T:Control {
        control.SetBounds(x,y,w,h);Controls.Add(control);return control;
    }
    Label Caption(string text,int x,int y,int w,bool bold=false){
        return Put(new Label{Text=text,ForeColor=bold?ink:muted,Font=new Font(bold?"Segoe UI Semibold":"Segoe UI",13,GraphicsUnit.Pixel),TextAlign=ContentAlignment.MiddleLeft},x,y,w,24);
    }
    Button ActionButton(string text,int x,int y,int w,Action action){
        var b=Put(new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=ink,Cursor=Cursors.Hand,UseVisualStyleBackColor=false},x,y,w,32);
        b.FlatAppearance.BorderColor=Art.C(0xd3ded8);
        b.Click+=(s,e)=>action();
        return b;
    }
    CheckBox Option(string text,int x,int y){
        return Put(new CheckBox{Text=text,ForeColor=ink,FlatStyle=FlatStyle.Standard,Cursor=Cursors.Hand},x,y,281,26);
    }
    NumericUpDown Number(string name,int x,int y,int min,int max,int step){
        Caption(name,x,y,192);
        return Put(new NumericUpDown{Minimum=min,Maximum=max,Increment=step,AccessibleName=name,TextAlign=HorizontalAlignment.Center,BorderStyle=BorderStyle.FixedSingle},x+193,y,81,27);
    }
    TextBox Input(string name,int x,int y,int width){
        return Put(new TextBox{BorderStyle=BorderStyle.FixedSingle,AccessibleName=name,MaxLength=180},x,y,width,27);
    }
    void Pick(int value){
        mode=value;
        for(int i=0;i<3;i++){
            modes[i].BackColor=i==mode?teal:Color.White;
            modes[i].ForeColor=i==mode?Color.White:ink;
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
        remove.Enabled=key!="*";error.Text="";Pick(r.Mode);
    }
    void Store(){
        Rules[key]=new FocusRule{Mode=mode,Pointer=(int)pointer.Value,Radius=(int)radius.Value,Margin=(int)margin.Value,
            Flash=(int)flash.Value,Review=review.Checked,Respect=respect.Checked,Main=main.Checked,Chat=chat.Checked,AvoidSide=side.Checked,
            AvoidBar=bar.Checked,Outline=outline.Checked,Prefer=prefer.Text.Trim(),Ignore=ignore.Text.Trim()};
    }
    void ListApps(){
        apps.Items.Clear();apps.Items.Add("All apps");
        foreach(var app in Rules.Keys.Where(x=>x!="*").OrderBy(x=>x))apps.Items.Add(app+".exe");
        apps.SelectedItem=key=="*"?"All apps":key+".exe";ReadRule();
    }
    void AddApp(){
        var app=process.Text.Trim().ToLowerInvariant();
        if(app.EndsWith(".exe"))app=app.Substring(0,app.Length-4);
        if(app.Length==0 || app.Length>90 || app=="*" || app.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0){
            error.Text="Enter a process name like chrome.exe";return;
        }
        Store();
        if(!Rules.ContainsKey(app))Rules.Add(app,Rules["*"].Copy());
        key=app;process.Clear();ListApps();
    }
    public FocusSettings(Dictionary<string,FocusRule> source){
        Rules=source.ToDictionary(pair=>pair.Key,pair=>pair.Value.Copy());
        Text="Voice Control   /   Smart Focus";
        Font=new Font("Segoe UI",14,GraphicsUnit.Pixel);AutoScaleMode=AutoScaleMode.None;
        BackColor=paper;ForeColor=ink;FormBorderStyle=FormBorderStyle.FixedDialog;
        StartPosition=FormStartPosition.CenterParent;MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;
        ClientSize=new Size(622,Math.Min(566,Screen.PrimaryScreen.WorkingArea.Height-60));AutoScroll=true;
        Put(new Label{Text="Smart Focus",Font=new Font("Segoe UI Semibold",25,GraphicsUnit.Pixel)},23,12,206,40);
        Caption("Each recording stays in one field.",259,21,339).TextAlign=ContentAlignment.MiddleRight;
        Caption("Profile",24,53,84,true);Caption("New app profile",300,53,240,true);
        apps=Put(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Profile",FlatStyle=FlatStyle.Flat},24,80,165,29);
        remove=ActionButton("Remove",195,77,86,()=>{if(key!="*"){Rules.Remove(key);key="*";ListApps();}});
        process=Input("Executable name",300,80,204);
        ActionButton("Add app",512,77,86,AddApp);
        for(int i=0;i<3;i++){
            int index=i;
            modes[i]=ActionButton(new[]{"Smart","Nearest","Manual"}[i],24+194*i,125,186,()=>Pick(index));
        }
        description=Caption("",24,162,574);
        respect=Option("Keep the focused field",24,197);
        outline=Option("Highlight the target",324,197);
        main=Option("Prefer main page content",24,228);
        bar=Option("Avoid browser address bars",324,228);
        chat=Option("Prioritize chat composers",24,259);
        side=Option("Deprioritize sidebars",324,259);
        pointer=Number("Pointer influence (%)",24,300,0,100,5);
        radius=Number("Pointer radius (px)",324,300,100,2000,50);
        margin=Number("Minimum lead (points / px)",24,336,0,60,2);
        flash=Number("Highlight duration (ms)",324,336,100,1500,50);
        Caption("Prefer field labels",24,377,270,true);
        Caption("Skip field labels",324,377,270,true);
        prefer=Input("Preferred labels",24,404,274);ignore=Input("Excluded labels",324,404,274);
        Caption("Separate keywords with commas. App profiles use names like chrome.exe.",24,434,578);
        review=Option("Keep transcript when two fields score too closely",24,457);review.Width=570;
        error=Caption("",24,483,574);error.ForeColor=Art.C(0xa04525);
        ActionButton("Reset profile",24,513,125,()=>{Rules[key]=new FocusRule();ReadRule();});
        CancelButton=ActionButton("Cancel",374,513,90,()=>DialogResult=DialogResult.Cancel);
        var save=ActionButton("Save changes",472,513,126,()=>{Store();DialogResult=DialogResult.OK;});
        save.BackColor=teal;save.ForeColor=Color.White;
        apps.SelectionChangeCommitted+=(s,e)=>{Store();key=apps.SelectedIndex==0?"*":((string)apps.SelectedItem).Substring(0,((string)apps.SelectedItem).Length-4);ReadRule();};
        outline.CheckedChanged+=(s,e)=>flash.Enabled=outline.Checked;
        ListApps();
    }
}
