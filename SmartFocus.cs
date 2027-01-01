using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
using System.IO;
using System.Web.Script.Serialization;

public sealed class FocusRule {
    public int Mode=0, Pointer=60, Radius=550, Margin=12, Flash=350;
    public bool Review=true, Respect=true, Main=true, Chat=true, AvoidBar=true, AvoidSide=true, Outline=true;
    public string Prefer="", Ignore="";
    internal static bool Check(){
        if(Target.WebBrowser("chatgpt") || Target.WebBrowser("slack") || !Target.WebBrowser("brave") ||
           Target.Composer("search messages") || !Target.Composer("ask chatgpt"))return false;
        var r=new FocusRule();
        double chat=r.Score(650,true,true,false,false,false,false);
        double side=r.Score(15,false,false,false,true,false,false);
        if(!r.Clear(chat,side) || r.Clear(side,side) || !double.IsNegativeInfinity(r.Score(0,false,false,true,false,false,false)))return false;
        var other=r.Copy();other.Mode=1;
        if(!other.Clear(other.Score(10,false,false,false,false,false,false),other.Score(100,true,true,false,false,false,false)))return false;
        if(!double.IsNegativeInfinity(other.Score(700,true,false,false,false,false,false)))return false;
        var json=new JavaScriptSerializer();
        var data=json.Deserialize<Dictionary<string,FocusRule>>(json.Serialize(new Dictionary<string,FocusRule>{{"*",r},{"chrome",other}}));
        return data["*"].Mode==0 && data["chrome"].Mode==1 && data["chrome"].Valid() && Matches("Ask anything","send,ask");
    }
    public FocusRule Copy(){return (FocusRule)MemberwiseClone();}
    public bool Valid(){
        return Mode>=0 && Mode<=2 && Pointer>=0 && Pointer<=100 && Radius>=100 && Radius<=2000 &&
            Margin>=0 && Margin<=60 && Flash>=100 && Flash<=1500 && Prefer!=null && Ignore!=null;
    }
    public static bool Matches(string label,string list){
        return list.Split(',').Any(x=>x.Trim().Length>0 && label.IndexOf(x.Trim(),StringComparison.OrdinalIgnoreCase)>=0);
    }
    internal double Score(double distance,bool main,bool chat,bool bar,bool side,bool preferred,bool focused){
        if(bar && AvoidBar && !focused)return Double.NegativeInfinity;
        if(Mode==1)return distance<=Radius ? -distance : Double.NegativeInfinity;
        double proximity=Math.Max(0,1-distance/Radius)*Pointer;
        return proximity+(distance==0?45:0)+(Main && main?30:0)+(Chat && chat?80:0)
            -(AvoidSide && side?55:0)+(preferred?95:0)+(focused?5:0);
    }
    internal bool Clear(double best,double next){
        return best>Double.NegativeInfinity && best>next && best-next>=Margin;
    }
}

partial class Target {
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetPhysicalCursorPos(out Point location);
    internal static Point Pointer(){
        Point result;
        return GetPhysicalCursorPos(out result)?result:Cursor.Position;
    }
    public bool ReviewOnly;
    public Rectangle Highlight;
    public int HighlightMs;
    internal static bool WebBrowser(string app){
        switch(app){
            case "chrome":case "msedge":case "firefox":case "brave":case "vivaldi":case "opera":
            case "operagx":case "arc":case "zen":case "waterfox":case "librewolf":return true;
            default:return false;
        }
    }
    internal static bool Composer(string label){
        return !FocusRule.Matches(label,"search,filter,find in") &&
            FocusRule.Matches(label,"prompt-textarea,message,ask anything,ask chatgpt,ask gemini,ask copilot,send a chat,compose,chat input,send a prompt,type a prompt,enter a prompt,write a reply");
    }
    static bool Editor(AutomationElement el){
        var kind=el.Current.ControlType;
        if(kind==ControlType.Edit || kind==ControlType.Document || kind==ControlType.ComboBox)return Writable(el);
        if(kind!=ControlType.Custom && kind!=ControlType.Group && kind!=ControlType.Pane)return false;
        object pattern;
        if(!el.TryGetCurrentPattern(TextPattern.Pattern,out pattern))return false;
        return Writable(el);
    }
    internal bool NeedsSeparator(bool fallback){
        if(Password || ReviewOnly)return false;
        if(nativeFocus!=IntPtr.Zero)return fallback;
        try{
            if(window!=GetForegroundWindow())return false;
            var el=AutomationElement.FocusedElement;
            if(el==null || el.Current.IsPassword || !id.SequenceEqual(el.GetRuntimeId()))return false;
            object pattern;
            if(!el.TryGetCurrentPattern(TextPattern.Pattern,out pattern))return fallback;
            var ranges=((TextPattern)pattern).GetSelection();
            if(ranges.Length!=1)return fallback;
            var start=System.Windows.Automation.Text.TextPatternRangeEndpoint.Start;
            var end=System.Windows.Automation.Text.TextPatternRangeEndpoint.End;
            var range=ranges[0].Clone();
            if(range.CompareEndpoints(start,range,end)!=0)return false;
            if(range.MoveEndpointByUnit(start,System.Windows.Automation.Text.TextUnit.Character,-1)==0)return false;
            var prev=range.GetText(4);
            if(String.IsNullOrEmpty(prev))return fallback;
            char c=prev[prev.Length-1];
            return !Char.IsWhiteSpace(c) && "([{/-".IndexOf(c)<0;
        }catch{return fallback;}
    }
    static bool Writable(AutomationElement el){
        object value;
        if(el.TryGetCurrentPattern(ValuePattern.Pattern,out value))return !((ValuePattern)value).Current.IsReadOnly;
        if(!el.TryGetCurrentPattern(TextPattern.Pattern,out value))return false;
        var range=((TextPattern)value).DocumentRange;
        return Object.Equals(range.GetAttributeValue(TextPattern.IsReadOnlyAttribute),false);
    }
    static Rectangle BoxOf(AutomationElement el){
        var r=el.Current.BoundingRectangle;
        return r.IsEmpty ? Rectangle.Empty : Rectangle.FromLTRB((int)r.Left,(int)r.Top,(int)r.Right,(int)r.Bottom);
    }
    internal bool DeferDraft;
    static Target Mark(Target t,AutomationElement el,FocusRule rule){
        // An editor can accept input without exposing a safe way to revise it.
        if(t!=null && !t.Password && el!=null && t.nativeFocus==IntPtr.Zero){
            try{
                object pattern;
                t.DeferDraft=!el.TryGetCurrentPattern(TextPattern.Pattern,out pattern) ||
                    ((TextPattern)pattern).SupportedTextSelection==SupportedTextSelection.None;
            }catch{t.DeferDraft=true;}
        }
        if(t!=null && !t.Password && rule.Outline && el!=null && t.nativeFocus==IntPtr.Zero){
            try{t.Highlight=BoxOf(el);t.HighlightMs=rule.Flash;}catch{}
        }
        return t;
    }
    internal static Target Resolve(IntPtr win,Point cursor,Dictionary<string,FocusRule> profiles,Func<bool> stop,Func<bool> armed){
        Target initial=Get(win);
        if(initial!=null && (initial.Password || initial.nativeFocus!=IntPtr.Zero))return initial;
        try{
            int pid;
            if(win==IntPtr.Zero || win!=GetForegroundWindow() || GetWindowThreadProcessId(win,out pid)==0 || pid==self || IsArtApp(pid))return initial;
            string app;
            using(var proc=Process.GetProcessById(pid))app=proc.ProcessName.ToLowerInvariant();
            FocusRule rule;
            if(!profiles.TryGetValue(app,out rule))rule=profiles["*"];
            var before=AutomationElement.FocusedElement;
            if(before==null || before.Current.IsPassword || stop())return null;
            if(initial!=null && !initial.id.SequenceEqual(before.GetRuntimeId()))return null;
            if(rule.Mode==2 || (initial!=null && rule.Respect))return Mark(initial,before,rule);
            var startId=before.GetRuntimeId();
            var root=AutomationElement.FromHandle(win);
            var rootId=root.GetRuntimeId();
            var viewport=BoxOf(root);
            bool browser=WebBrowser(app);
            var filter=new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ComboBox),
                new AndCondition(new OrCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Custom),
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Group),
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Pane)),
                    new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty,true)));
            var list=root.FindAll(TreeScope.Descendants,filter);
            AutomationElement winner=null;
            double best=double.NegativeInfinity,second=best;
            var seen=new HashSet<string>();
            foreach(AutomationElement field in list){
                if(stop() || win!=GetForegroundWindow())return null;
                try{
                    var a=field.Current;
                    if(a.IsPassword || !a.IsEnabled || !a.IsKeyboardFocusable || a.IsOffscreen || a.ProcessId==self)continue;
                    var box=Rectangle.Intersect(viewport,BoxOf(field));
                    if(box.Width<8 || box.Height<6 || !Editor(field))continue;
                    var label=(a.Name+" "+a.AutomationId).ToLowerInvariant();
                    if(FocusRule.Matches(label,rule.Ignore))continue;
                    bool doc=false,side=false,toolbar=false;
                    var parent=field;
                    for(int level=0;level<40;level++){
                        parent=TreeWalker.ControlViewWalker.GetParent(parent);
                        if(parent==null || parent.GetRuntimeId().SequenceEqual(rootId))break;
                        var kind=parent.Current.ControlType;
                        if(kind==ControlType.Document){doc=true;break;}
                        if(kind==ControlType.ToolBar)toolbar=true;
                        if(FocusRule.Matches(parent.Current.Name??"","sidebar,side bar,navigation,side panel"))side=true;
                    }
                    bool chat=Composer(label) || FocusRule.Matches(label,rule.Prefer);
                    bool bar=browser && !doc && (toolbar || FocusRule.Matches(label,"address,omnibox,urlbar,location bar,search or enter"));
                    if(browser && !doc && !bar && !chat && !a.HasKeyboardFocus)continue;
                    if(!seen.Add(box.ToString()))continue;
                    bool search=FocusRule.Matches(label,"search,filter");
                    if(FocusRule.Matches(label,"sidebar,side bar,side panel,search messages,search chats,search conversations") ||
                        (search && (box.Right<=viewport.Left+viewport.Width*.34 || box.Left>=viewport.Right-viewport.Width*.34)))side=true;
                    double dx=Math.Max(0,Math.Max(box.Left-cursor.X,cursor.X-box.Right));
                    double dy=Math.Max(0,Math.Max(box.Top-cursor.Y,cursor.Y-box.Bottom));
                    double score=rule.Score(Math.Sqrt(dx*dx+dy*dy),(doc || !browser) && !side,chat,bar,side,
                        FocusRule.Matches(label,rule.Prefer),a.HasKeyboardFocus);
                    if(rule.Mode==0 && rule.Chat && app=="chatgpt" && !side && !search && !bar &&
                        String.Equals(a.AutomationId,"prompt-textarea",StringComparison.OrdinalIgnoreCase))score+=40;
                    if(score>best){second=best;best=score;winner=field;}
                    else if(score>second)second=score;
                }catch(ElementNotAvailableException){}catch(InvalidOperationException){}
                catch(System.Runtime.InteropServices.COMException){}catch(NotSupportedException){}
            }
            if(winner==null || (rule.Mode==0 && best<0))return null;
            if(!rule.Clear(best,second)){
                if(!rule.Review || stop() || win!=GetForegroundWindow() || !AutomationElement.FocusedElement.GetRuntimeId().SequenceEqual(startId))return null;
                return new Target{window=win,id=new int[0],ReviewOnly=true};
            }
            int[] id=winner.GetRuntimeId();
            if(stop() || win!=GetForegroundWindow() || !AutomationElement.FocusedElement.GetRuntimeId().SequenceEqual(startId))return null;
            if(!id.SequenceEqual(startId)){
                // Do not change focus for a tap too short to start a take.
                while(!stop() && !armed())Thread.Sleep(8);
                if(stop() || !AutomationElement.FocusedElement.GetRuntimeId().SequenceEqual(startId))return null;
                if(winner.Current.IsPassword || winner.Current.IsOffscreen || !Writable(winner) || stop() || win!=GetForegroundWindow())return null;
                winner.SetFocus();
            }
            for(int retry=0;retry<26 && !stop() && win==GetForegroundWindow();retry++){
                var actual=Get(win);
                if(actual!=null && !actual.Password && actual.id.SequenceEqual(id))return Mark(actual,winner,rule);
                if(actual!=null && (actual.Password || !actual.id.SequenceEqual(startId)))return null;
                Thread.Sleep(25);
            }
        }catch{}
        return null;
    }
}

sealed class FocusFrame : Form {
    readonly System.Windows.Forms.Timer fade=new System.Windows.Forms.Timer();
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get {var p=base.CreateParams;p.ExStyle|=0x08000000|0x80|0x20|0x80000;return p;}
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PhysicalToLogicalPointForPerMonitorDPI(IntPtr hwnd,ref Point point);
    internal FocusFrame(Rectangle box,int ms){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        StartPosition=FormStartPosition.Manual;BackColor=Art.C(0xb6a5ff);
        Point a=box.Location,b=new Point(box.Right,box.Bottom);
        if(PhysicalToLogicalPointForPerMonitorDPI(Handle,ref a) && PhysicalToLogicalPointForPerMonitorDPI(Handle,ref b))
            box=Rectangle.FromLTRB(a.X,a.Y,b.X,b.Y);
        box.Inflate(3,3);Bounds=box;
        var border=new Region(ClientRectangle);
        border.Exclude(new Rectangle(2,2,Width-4,Height-4));Region=border;
        fade.Interval=ms;fade.Tick+=(s,e)=>Close();Shown+=(s,e)=>fade.Start();
    }
    protected override void Dispose(bool disposing){if(disposing)fade.Dispose();base.Dispose(disposing);}
}

partial class VoiceControl {
    static string FocusFile {get{return Path.Combine(folder,"focus.json");}}
    Dictionary<string,FocusRule> profiles=new Dictionary<string,FocusRule>{{"*",new FocusRule()}};
    bool editingFocus;
    void LoadFocus(){
        if(!File.Exists(FocusFile))return;
        try{
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,FocusRule>>(File.ReadAllText(FocusFile));
            if(!data.ContainsKey("*") || data.Values.Any(x=>x==null || !x.Valid()))throw new InvalidDataException();
            profiles=data;
        }catch{profiles["*"].Mode=2;status.Text="Focus settings unreadable. Using Manual.";}
    }
    void EditFocus(){
        if(held || heldMouse!=0 || current!=null || recordingKeys)return;
        editingFocus=true;
        try{
            using(var dialog=new FocusSettings(profiles)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                var json=new JavaScriptSerializer().Serialize(dialog.Rules);
                WritePrefs(FocusFile,System.Text.Encoding.UTF8.GetBytes(json));
                profiles=dialog.Rules;saveState.Text="Saved";
            }
        }catch{status.Text="Could not save focus settings.";}
        finally{editingFocus=false;}
    }
}
