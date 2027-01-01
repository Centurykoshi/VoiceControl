using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Diagnostics;

partial class Target {
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint SendInput(uint n,Input[] p,int size);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
        [FieldOffset(0)] public int type;
        [FieldOffset(8)] public ushort keyCode;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public int flags;
    }
    IntPtr window;
    int[] id;
    public bool Browser;
    public bool SameAs(Target other){
        return other!=null && window==other.window && Password==other.Password &&
            nativeFocus==other.nativeFocus && id.SequenceEqual(other.id);
    }
    static bool IsBrowser(int pid,string framework){
        if(framework=="Chrome" || framework=="Mozilla")return true;
        try{
            using(var process=Process.GetProcessById(pid))
                switch(process.ProcessName.ToLowerInvariant()){
                    case "chrome":case "msedge":case "brave":case "firefox":case "chatgpt":case "msedgewebview2":return true;
                }
        }catch{}
        return false;
    }
    public static Target Get(IntPtr win){
        try {
            if(win==IntPtr.Zero || win!=GetForegroundWindow())return null;
            int owner;
            GetWindowThreadProcessId(win,out owner);
            if(owner==0 || owner==self)return null;
            bool art=IsArtApp(owner);
            AutomationElement el;
            try{el=AutomationElement.FocusedElement;}
            catch{return art?ArtFocus(win,owner):null;}
            if(el==null)return art?ArtFocus(win,owner):null;
            var a=el.Current;
            if(!a.IsEnabled || a.ProcessId==self)return null;
            if(a.IsPassword){
                if(!a.HasKeyboardFocus)return null;
                object value;
                if(el.TryGetCurrentPattern(ValuePattern.Pattern,out value) && ((ValuePattern)value).Current.IsReadOnly)return null;
                return new Target{window=win,id=el.GetRuntimeId(),Password=true};
            }
            if(art){
                if(a.ProcessId!=owner)return null;
                var kind=a.ControlType;
                if(kind!=ControlType.Edit && kind!=ControlType.Document && kind!=ControlType.ComboBox &&
                    kind!=ControlType.Custom && kind!=ControlType.Pane && kind!=ControlType.Window &&
                    kind!=ControlType.Text && kind!=ControlType.Image && kind!=ControlType.Group)return null;
                object value;
                if((kind==ControlType.Edit || kind==ControlType.ComboBox) &&
                    el.TryGetCurrentPattern(ValuePattern.Pattern,out value) && ((ValuePattern)value).Current.IsReadOnly)return null;
                var destination=ArtFocus(win,owner);
                if(destination!=null)destination.id=el.GetRuntimeId();
                return destination;
            }
            if(!a.HasKeyboardFocus)return null;
            if(a.IsOffscreen || !Editor(el))return null;
            return new Target{window=win,id=el.GetRuntimeId(),Browser=IsBrowser(a.ProcessId,a.FrameworkId)};
        } catch{return null;}
    }
    public static bool SingleLine(string t){
        return !String.IsNullOrWhiteSpace(t) && !t.Any(Char.IsControl);
    }
    internal static bool Modifier(int k){
        return (k>=16 && k<=18) || (k>=160 && k<=165) || k==91 || k==92;
    }
    internal static bool ModifiersDown(){
        foreach(int k in new int[]{16,17,18,91,92})if(GetAsyncKeyState(k)<0)return true;
        return false;
    }
    // UI Automation may count a combined character as one caret step.
    // Probe cloned ranges only. Never select anything short of an exact match.
    internal static int SuffixUnits(string old,Func<int,string> read){
        int low=1,high=old.Length,n=high;
        while(low<=high){
            string found=read(n);
            if(found==old)return n;
            if(found==null || found.Length==old.Length)return 0;
            if(found.Length>old.Length)high=n-1;
            else low=n+1;
            n=low+(high-low)/2;
        }
        return 0;
    }
    // Chromium can expose nonbreaking spaces for spaces inserted into contenteditable.
    bool SelectBrowserDraft(string old,System.Threading.CancellationToken ct,Func<bool> interrupted){
        // Some Chromium builds expose the range but do not honor UIA Select.
        // Only use keyboard selection after rereading the exact caret suffix.
        if(!Browser || old.Length>256 || old.Any(c=>c<32 || c>126))return false;
        var el=AutomationElement.FocusedElement;
        if(!el.GetRuntimeId().SequenceEqual(id) || el.Current.IsPassword)return false;
        var pattern=(TextPattern)el.GetCurrentPattern(TextPattern.Pattern);
        var selection=pattern.GetSelection();
        if(selection.Length!=1)return false;
        var selected=VisibleSuffix(selection[0].GetText(-1));
        if(selected==old)return true;
        if(!String.IsNullOrEmpty(selected))return false;
        var probe=selection[0].Clone();
        probe.MoveEndpointByUnit(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,
            System.Windows.Automation.Text.TextUnit.Character,-old.Length);
        if(VisibleSuffix(probe.GetText(-1))!=old)return false;
        if(VisibleSuffix(pattern.DocumentRange.GetText(-1))!=old)return false;
        // For a whole-editor draft only, use the dedicated selection keys if
        // Chrome ignores Select All. Re-read the caret before the second attempt.
        for(int attempt=0;attempt<2;attempt++){
            var keys=new Input[4];
            keys[0]=new Input{type=1,keyCode=17};
            keys[1]=new Input{type=1,keyCode=65};
            keys[2]=new Input{type=1,keyCode=65,flags=2};
            keys[3]=new Input{type=1,keyCode=17,flags=2};
            if(attempt==1){
                var current=pattern.GetSelection();
                if(current.Length!=1 || !String.IsNullOrEmpty(current[0].GetText(-1)))return false;
                var suffix=current[0].Clone();
                suffix.MoveEndpointByUnit(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,
                    System.Windows.Automation.Text.TextUnit.Character,-old.Length);
                if(VisibleSuffix(suffix.GetText(-1))!=old || VisibleSuffix(pattern.DocumentRange.GetText(-1))!=old)return false;
                keys=new Input[]{
                    new Input{type=1,keyCode=17},new Input{type=1,keyCode=16},
                    new Input{type=1,keyCode=36,flags=1},new Input{type=1,keyCode=36,flags=3},
                    new Input{type=1,keyCode=16,flags=2},new Input{type=1,keyCode=17,flags=2}};
            }
            if(!SameAs(Get(window)) || ModifiersDown() || ct.IsCancellationRequested ||
                (interrupted!=null && interrupted()) || window!=GetForegroundWindow())return false;
            if(SendInput((uint)keys.Length,keys,40)!=keys.Length)return false;
            for(int n=0;n<12;n++){
                if(ct.WaitHandle.WaitOne(18) || window!=GetForegroundWindow())return false;
                selection=pattern.GetSelection();
                if(selection.Length==1 && VisibleSuffix(selection[0].GetText(-1))==old)return true;
            }
        }
        return false;
    }
    string VisibleSuffix(string value){
        return Browser && value!=null?value.Replace('\u00A0',' '):value;
    }
    internal bool Uncertain;
    public bool Insert(string old,string t,System.Threading.CancellationToken ct,Func<bool> interrupted=null){
        if(Uncertain || !SingleLine(t) || (FinalOnly && old.Length!=0))return false;
        // Revalidate focus between bounded sends for long final transcripts.
        int batch=nativeFocus==IntPtr.Zero?4000:128;
        if(t.Length>batch){
            for(int start=0;start<t.Length;){
                int end=Math.Min(t.Length,start+batch);
                if(end<t.Length && Char.IsHighSurrogate(t[end-1]))end--;
                if(!Insert(start==0?old:"",t.Substring(start,end-start),ct,interrupted)){
                    if(start>0)Uncertain=true;
                    return false;
                }
                start=end;
                if(nativeFocus!=IntPtr.Zero && start<t.Length && ct.WaitHandle.WaitOne(12))return false;
            }
            return true;
        }
        var inputs=new Input[2*t.Length];
        for(int i=0;i<t.Length;i++){
            inputs[i*2]=new Input{type=1,scan=t[i],flags=4};
            inputs[i*2+1]=new Input{type=1,scan=t[i],flags=6};
        }
        for(int i=0;i<20 && ModifiersDown();i++)
            if(window!=GetForegroundWindow() || ct.WaitHandle.WaitOne(25))return false;
        var now=Get(window);
        // Retry only an unavailable accessibility read. A different focused
        // element, a user edit or a canceled take must stop insertion.
        for(int retry=0;now==null && retry<3 && !Password;retry++){
            if(window!=GetForegroundWindow() || (interrupted!=null && interrupted()) ||
                ct.WaitHandle.WaitOne(35))return false;
            now=Get(window);
        }
        if(now!=null && !SameAs(now))Uncertain=true;
        if(!SameAs(now) || (interrupted!=null && interrupted()))return false;
        if(ModifiersDown())return false;
        if(old.Length>0){
            // Never guess the number of backspaces. Select only a verified draft suffix.
            try {
                // Chromium may expose the previous caret briefly after SendInput.
                // Only retry reads: never send a second insertion or select an unverified range.
                bool verified=false;
                for(int attempt=0;attempt<10;attempt++){
                    if(attempt>0 && ct.WaitHandle.WaitOne(24))return false;
                    if(ct.IsCancellationRequested || window!=GetForegroundWindow())return false;
                    var focus=AutomationElement.FocusedElement;
                    if(!focus.GetRuntimeId().SequenceEqual(id) || focus.Current.IsPassword)return false;
                    var pattern=(TextPattern)focus.GetCurrentPattern(TextPattern.Pattern);
                    var sel=pattern.GetSelection();
                    if(sel.Length!=1)return false;
                    var selected=VisibleSuffix(sel[0].GetText(-1));
                    if(!String.IsNullOrEmpty(selected)){
                        if(selected!=VisibleSuffix(old))return false;
                        verified=true;break;
                    }
                    var range=sel[0].Clone();
                    if(SuffixUnits(VisibleSuffix(old),n=>{
                        range=sel[0].Clone();
                        range.MoveEndpointByUnit(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,System.Windows.Automation.Text.TextUnit.Character,-n);
                        return VisibleSuffix(range.GetText(-1));
                    })==0)continue;
                    if(ct.IsCancellationRequested || window!=GetForegroundWindow() || (interrupted!=null && interrupted()))return false;
                    try{range.Select();}catch(InvalidOperationException){if(!Browser)throw;}catch(COMException){if(!Browser)throw;}
                    for(int checkIndex=0;checkIndex<10;checkIndex++){
                        var check=pattern.GetSelection();
                        if(check.Length==1 && VisibleSuffix(check[0].GetText(-1))==VisibleSuffix(old)){verified=true;break;}
                        if(ct.WaitHandle.WaitOne(18))return false;
                    }
                    break;
                }
                if(!verified && !SelectBrowserDraft(old,ct,interrupted))return false;
                now=Get(window);
                if(!SameAs(now))return false;
            }catch{return false;}
        }
        if(ct.IsCancellationRequested || (interrupted!=null && interrupted()) || ModifiersDown() ||
            window!=GetForegroundWindow() || (nativeFocus!=IntPtr.Zero && nativeFocus!=FocusHandle(window)))return false;
        uint sent=SendInput((uint)inputs.Length,inputs,40);
        if(sent>0 && sent!=inputs.Length)Uncertain=true;
        return sent==inputs.Length;
    }
}

partial class VoiceControl:Form {
    // Retain the original settings directory and mutex for upgrades from Murmur.
    delegate IntPtr Hook(int code,IntPtr msg,IntPtr data);
    [DllImport("user32",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int id,Hook proc,IntPtr mod,uint thread);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr msg,IntPtr data);
    [DllImport("kernel32")] static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32")] static extern void keybd_event(byte key,byte scan,int flags,UIntPtr extra);
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Murmur");
    static string file=Path.Combine(folder,"settings.bin");
    Hook callback,mouseCallback;IntPtr hook,mouseHook;
    int mouseButton,heldMouse;
    TextBox secret=new KeyField();
    Transcript page { get{return sky.page;} }

    Soft forget,live;
    bool liveSaved=true;
    int previewKey=20,heldKey;
    string trialKey="";
    bool CredentialEntryActive {get{return secret.Focused || !secret.UseSystemPasswordChar;}}
    void RevealCredential(){CancelPanelForCredential();secret.UseSystemPasswordChar=false;}
    static bool ValidKey(string value){return value.Length>=15 && !value.Any(c=>c<=32||c>126);}
    void UpdateLive(bool on){
        live.enabledLive=on;
        live.AccessibleName=on?"Live typing on":"Live typing off";
        live.Invalidate();
    }
    ComboBox shortcut=new ComboBox();
    ComboBox secondary=new ComboBox();
    Label status;
    NotifyIcon tray=new NotifyIcon();
    Indicator badge=new Indicator();
    Notice notice=new Notice();
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int bytes);
    Timer timer=new Timer{Interval=25};
    string key="";
    
    bool held,quitting;


    Stopwatch clock=new Stopwatch();
    Surface sky=new Surface();
    [DllImport("user32")] static extern bool ReleaseCapture();
    [DllImport("user32")] static extern IntPtr SendMessage(IntPtr w,int m,IntPtr a,IntPtr b);
    Soft Btn(string t,int x,int y,int w,int h,int style,Action click){
        var b=new Soft{Text=t,Location=new Point(x,y),Size=new Size(w,h),style=style};
        sky.Controls.Add(b);b.Click+=(s,e)=>click();return b;
    }
    public VoiceControl(bool test,bool atLogon=false,Size? previewSize=null){
        if(test && previewSize.HasValue){sky.Dispose();sky=new Surface(previewSize.Value);}
        Text="Voice Control";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);ClientSize=sky.Size;Controls.Add(sky);
        HandleCreated+=(s,e)=>{
            int round=2;
            if(DwmSetWindowAttribute(Handle,33,ref round,4)!=0){
                using(var p=Art.Round(0,0,sky.Width,sky.Height,14))Region=new Region(p);
            }
        };
        sky.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left && e.Y<46){EndTransition();ReleaseCapture();SendMessage(Handle,161,(IntPtr)2,IntPtr.Zero);}};
        Btn("–",sky.Width-80,5,38,36,6,()=>WindowState=FormWindowState.Minimized).AccessibleName="Minimize";
        Btn("×",sky.Width-42,5,38,36,4,HideSoft).AccessibleName="Hide window";
        secret.Location=new Point(31,151);secret.Width=277;secret.AutoSize=false;secret.Height=24;secret.Font=new Font("Segoe UI",11);secret.BorderStyle=BorderStyle.None;
        secret.BackColor=Art.C(0x161619);secret.ForeColor=Color.White;secret.UseSystemPasswordChar=true;secret.AccessibleName="Gemini API key";sky.Controls.Add(secret);
        var reveal=Btn("",313,146,32,32,5,()=>{});
        reveal.AccessibleName="Hold to show API key";
        reveal.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)RevealCredential();};
        reveal.MouseUp+=(s,e)=>secret.UseSystemPasswordChar=true;
        reveal.MouseCaptureChanged+=(s,e)=>{if(!reveal.Capture)secret.UseSystemPasswordChar=true;};
        reveal.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space)RevealCredential();};
        reveal.KeyUp+=(s,e)=>secret.UseSystemPasswordChar=true;
        reveal.LostFocus+=(s,e)=>secret.UseSystemPasswordChar=true;
        Deactivate+=(s,e)=>secret.UseSystemPasswordChar=true;
        secret.TextChanged+=(s,e)=>{
            trialKey=secret.Text.Trim();Changed(true);
            sky.ready=key!="" && trialKey==key;
            sky.Invalidate();
        };
        secret.GotFocus+=(s,e)=>{CancelPanelForCredential();sky.focused=true;sky.Invalidate();};
        secret.LostFocus+=(s,e)=>{sky.focused=false;sky.Invalidate();};
        forget=Btn("Forget key",261,109,88,29,0,Forget);forget.Visible=false;
        sky.VisibleChanged+=(s,e)=>forget.Visible=key.Length>0;
        forget.Click+=(s,e)=>forget.Visible=false;
        shortcut.Items.Add("Caps Lock");for(int i=1;i<=24;i++)shortcut.Items.Add("F"+i);
        shortcut.SelectedIndex=0;
        picker=Btn("Caps Lock",55,sky.Row(0)-1,156,23,10,()=>RecordKeys(!recordingKeys));
        clearBinding=Btn("Clear key",sky.Width-112,64,92,32,0,()=>{
            RecordKeys(false);DescribeKey(0,0);Changed(false);
            status.Text="Keyboard shortcut off. Click Off to assign a key.";
        });
        clearBinding.AccessibleName="Clear keyboard shortcut";
        clearBinding.Visible=false;
        EventHandler checkFocus=(s,e)=>{
            if(recordingKeys)BeginInvoke((Action)(()=>{
                if(recordingKeys && !picker.Focused && !clearBinding.Focused)RecordKeys(false);
            }));
        };
        picker.LostFocus+=checkFocus;clearBinding.LostFocus+=checkFocus;
        Deactivate+=(s,e)=>{if(recordingKeys)RecordKeys(false);};
        picker.MouseUp+=(s,e)=>{
            if(e.Button!=MouseButtons.Right || pressed!=null)return;
            RecordKeys(false);
            if(modifiers!=0 || (previewKey!=20 && (previewKey<112 || previewKey>135)))shortcut.SelectedIndex=-1;
            ShortcutPopup.ShowFor(picker,shortcut);
        };
        shortcut.SelectedIndexChanged+=(s,e)=>{
            if(shortcut.SelectedIndex>=0){DescribeKey(shortcut.SelectedIndex==0?20:111+shortcut.SelectedIndex,0);Changed(false);}
        };
        secondary.Items.AddRange(new object[]{"Off","Mouse 4","Mouse 5"});
        secondary.SelectedIndex=0;
        var second=Btn("Off",55,sky.Row(1)-1,156,23,10,()=>{});
        second.Click+=(s,e)=>{if(pressed==null)ShortcutPopup.ShowFor(second,secondary);};
        secondary.SelectedIndexChanged+=(s,e)=>{
            second.Text=secondary.SelectedItem.ToString();page.mouseBinding=secondary.SelectedIndex;page.Preview(secondary.SelectedIndex);
            Changed(false);
            sky.Invalidate();
        };
        second.AccessibleName="Secondary shortcut";
        picker.AccessibleName="Change keyboard shortcut";
        SetupModes();
        live=Btn("",292,sky.Row(2)-16,46,33,3,()=>{UpdateLive(!live.enabledLive);Changed(false);});
        UpdateLive(true);
        status=new Label{BackColor=Color.Transparent,ForeColor=Art.C(0xaaaab1),Location=new Point(43,sky.Height-103),Size=new Size(307,34),Font=new Font("Segoe UI",12,GraphicsUnit.Pixel),Text="Audio goes to Google. Esc cancels dictation."};sky.Controls.Add(status);
        startup=Btn("",292,sky.Row(3)-16,46,33,3,()=>ToggleStartup(test));
        ShowStartup(false);
        if(!test){
            RefreshStartup();
            Activated+=(s,e)=>RefreshStartup();
        }
        SetupVoiceModes();
        Btn("Quit",14,sky.Height-55,54,40,0,()=>{quitting=true;Close();});
        Btn("Audio",179,sky.Height-53,64,35,8,EditAudio).AccessibleName="Microphone settings";
        Btn("Smart Focus",72,sky.Height-53,104,35,8,EditFocus).AccessibleName="Smart Focus";
        saveState=new Label{BackColor=Color.Transparent,ForeColor=Art.C(0xbdb9d1),TextAlign=ContentAlignment.MiddleRight,
            Location=new Point(246,sky.Height-54),Size=new Size(103,36),Font=new Font("Segoe UI",12,GraphicsUnit.Pixel),Text="Auto-save on"};
        sky.Controls.Add(saveState);
        persistTimer.Tick+=(s,e)=>SavePending();
        Disposed+=(s,e)=>persistTimer.Dispose();

        sky.MouseClick+=(s,e)=>{
            if(e.Button==MouseButtons.Left && new Rectangle(19,sky.Row(2)-sky.Pitch/2,270,sky.Pitch).Contains(e.Location))
                live.PerformClick();
            if(e.Button==MouseButtons.Left && new Rectangle(19,sky.Row(3)-sky.Pitch/2,270,sky.Pitch).Contains(e.Location))
                startup.PerformClick();
        };
        var copyText=Btn("Copy",sky.Width-164,65,69,32,7,()=>{
            if(page.Text.Length==0)return;
            try{Clipboard.SetText(page.Text);status.Text="Transcript copied.";}
            catch(ExternalException){status.Text="Clipboard unavailable. Try again.";}
        });
        var clearText=Btn("Clear",sky.Width-89,65,65,32,7,()=>{
            if(current==null){page.Text="";recovered="";page.preview=false;}
        });
        copyText.AccessibleName="Copy transcript";clearText.AccessibleName="Clear transcript";
        page.Actions=()=>{
            copyText.Left=sky.Width-(page.recording?94:164);
            copyText.Visible=page.Text.Length>0 && !page.choosing && !page.preview;
            clearText.Visible=page.Text.Length>0 && !page.choosing && !page.preview && !page.recording;
        };
        page.Actions();
        var pageMenu=new ContextMenuStrip{ShowImageMargin=false,BackColor=Art.C(0x202027),ForeColor=Color.White,Font=Font,Renderer=new MenuPaint()};
        pageMenu.Items.Add("Copy",null,(s,e)=>{
            try{if(page.Text.Length>0)Clipboard.SetText(page.Text);}
            catch(ExternalException){status.Text="Clipboard unavailable. Try again.";}
        });
        pageMenu.Items.Add("Clear",null,(s,e)=>{if(current==null){page.Text="";recovered="";}});
        pageMenu.Opening+=(s,e)=>{e.Cancel=page.Text.Length==0;pageMenu.Items[1].Enabled=current==null;};
        sky.MouseWheel+=(s,e)=>{if(sky.Canvas.Contains(e.Location))page.Scroll(e.Delta);};
        sky.MouseClick+=(s,e)=>{
            if(!sky.Canvas.Contains(e.Location))return;
            if(e.Button==MouseButtons.Right){pageMenu.Show(sky,e.Location);return;}
            ActiveControl=null;page.preview=false;
            if(!ValidKey(trialKey)){
                status.Text="Paste your Gemini API key to try dictation.";secret.Focus();
            }else status.Text=previewKey==0 && secondary.SelectedIndex==0?"Choose a keyboard or mouse shortcut first.":"Audio goes to Google. Esc cancels dictation.";
        };
        animation.Tick+=(s,e)=>StepMotion();
        Disposed+=(s,e)=>animation.Dispose();
        if(test)return;
        Opacity=0;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.Icon=Icon;tray.Text="Voice Control";tray.Visible=true;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Open();};
        var menu=new ContextMenuStrip{ShowImageMargin=false,BackColor=Art.C(0x181818),ForeColor=Color.White,Renderer=new MenuPaint()};
        LoadVoice();ShowVoiceMode();LoadFocus();LoadAudio();
        menu.Items.Add("Settings",null,(s,e)=>Open());
        menu.Items.Add("Microphone",null,(s,e)=>{Open();EditAudio();});
        menu.Items.Add("Smart Focus",null,(s,e)=>{Open();EditFocus();});
        var finish=menu.Items.Add("Stop dictation",null,(s,e)=>FinishToggle());
        var priorText=menu.Items.Add("Review before rewrite",null,(s,e)=>{if(current==null){page.Text=beforeRewrite;Open();}});
        var review=menu.Items.Add("Review last missed dictation",null,(s,e)=>{
            if(current==null && recovered.Length>0){page.Text=recovered;Open();}
        });
        foreach(ToolStripItem item in menu.Items)item.Padding=new Padding(10,6,10,6);
        menu.Opening+=(s,e)=>{priorText.Visible=current==null && beforeRewrite.Length>0;review.Visible=current==null && recovered.Length>0;finish.Visible=InToggle;};
        menu.Items.Add("Quit",null,(s,e)=>{quitting=true;Close();});tray.ContextMenuStrip=menu;
        timer.Tick+=(s,e)=>TickSession();
        callback=Keyboard;mouseCallback=MouseShortcut;
        Action initialize=()=>{
            if(!atLogon)Transition(Motion.Mode.Enter);
            hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
            if(hook==IntPtr.Zero){status.Text="Could not register the shortcut. Restart Voice Control.";return;}
            try{
                if(File.Exists(file)){
                    var a=Decode(File.ReadAllBytes(file));
                    int k,m;ReadKeys(a,out k,out m);LoadModes(a);UpdateLive(bool.Parse(a[1]));
                    secondary.SelectedIndex=a.Length>3?int.Parse(a[3]):0;DescribeKey(k,m);
                    secret.Text=a[2];if(Apply() && key.Length>0){Hide();EndTransition();}
                }
            }catch{status.Text="Could not load settings. Enter your key again.";}
            finally{loaded=true;}
        };
        if(atLogon){
            var handle=Handle;
            BeginInvoke(initialize);
        }else Shown+=(s,e)=>initialize();
    }
    internal static byte[] Encode(string s){return ProtectedData.Protect(Encoding.UTF8.GetBytes(s),null,DataProtectionScope.CurrentUser);}
    internal static string[] Decode(byte[] b){return Encoding.UTF8.GetString(ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser)).Split('\n');}
    bool Apply(bool persist=false){
        if(secondary.SelectedIndex!=0 && mouseHook==IntPtr.Zero){
            mouseHook=SetWindowsHookEx(14,mouseCallback,GetModuleHandle(null),0);
            if(mouseHook==IntPtr.Zero){status.Text="Mouse shortcut unavailable. Choose Off to continue.";return false;}
        }
        string nextKey=ValidKey(trialKey)?trialKey:key;
        if(persist){
            try{
                WritePrefs(file,Encode(Payload(previewKey,modifiers,live.enabledLive,nextKey,secondary.SelectedIndex,keyToggle,mouseToggle)));
            }catch{
                if(mouseButton==0 && mouseHook!=IntPtr.Zero){UnhookWindowsHookEx(mouseHook);mouseHook=IntPtr.Zero;}
                throw;
            }
        }
        mouseButton=secondary.SelectedIndex;
        if(mouseButton==0 && mouseHook!=IntPtr.Zero){UnhookWindowsHookEx(mouseHook);mouseHook=IntPtr.Zero;}
        key=nextKey;liveSaved=live.enabledLive;sky.ready=key.Length>0 && key==trialKey;sky.Invalidate();
        if(trialKey!=key)status.Text="Incomplete key. Your saved key is unchanged. Use Forget key to remove it.";
        return true;
    }
    void Forget(){
        Abort();key="";secret.Clear();page.Text="";recovered="";
        try{File.Delete(file);Changed(false);status.Text="Key removed. Dictation disabled.";}catch{status.Text="Unable to delete the saved settings.";}
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(!quitting && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;HideSoft();return;}
        held=false;heldMouse=0;SavePending();Abort();if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);if(mouseHook!=IntPtr.Zero)UnhookWindowsHookEx(mouseHook);tray.Dispose();badge.Dispose();notice.Dispose();base.OnFormClosing(e);
    }
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    IntPtr MouseShortcut(int code,IntPtr msg,IntPtr p){
        if(code>=0 && msg==(IntPtr)0x201 && current!=null && (Marshal.ReadInt32(p,12)&1)==0){
            var active=Target.GetForegroundWindow();
            var hit=WindowFromPoint(new Point(Marshal.ReadInt32(p),Marshal.ReadInt32(p,4)));
            if(GetAncestor(hit,2)==active)
                foreach(var t in pending)if(!t.panel && t.window==active)t.audio.Touched=true;
        }
        // WH_MOUSE_LL, WM_XBUTTONDOWN / WM_XBUTTONUP
        if(!editingFocus && code>=0 && (msg==(IntPtr)0x20B || msg==(IntPtr)0x20C) && (Marshal.ReadInt32(p,12)&1)==0){
            int button=Marshal.ReadInt32(p,8)>>16;
            if(msg==(IntPtr)0x20C && button==heldMouse && heldMouse!=0){
                heldMouse=0;long duration=clock.ElapsedMilliseconds;
                BeginInvoke((Action)(()=>TriggerUp(true,duration,false)));
                return (IntPtr)1;
            }
            bool local=Target.GetForegroundWindow()==Handle;
            int bound=local?secondary.SelectedIndex:mouseButton;
            if(msg==(IntPtr)0x20B && !recordingKeys && button==bound && bound!=0 && (local?ValidKey(trialKey) && !CredentialEntryActive:key.Length>0) &&
                    !held && heldMouse==0){
                heldMouse=button;var win=Target.GetForegroundWindow();
                BeginInvoke((Action)(()=>TriggerDown(win,true)));
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(mouseHook,code,msg,p);
    }
    IntPtr Keyboard(int code,IntPtr msg,IntPtr p){
        if(!editingFocus && code>=0 && (Marshal.ReadInt32(p,8)&16)==0){
            int k=Marshal.ReadInt32(p);
            bool up=(Marshal.ReadInt32(p,8)&128)!=0;
            bool local=Target.GetForegroundWindow()==Handle;
            if((capturedKey==k || (local && recordingKeys)) && CaptureKey(k,up))return (IntPtr)1;
            if(k==27 && current!=null && !up){Abort();return (IntPtr)1;}
            bool chord=k!=0 && k==previewKey && DownMods()==modifiers;
            bool matches=held?k==heldKey:(!up && chord && (local?ValidKey(trialKey) && !CredentialEntryActive:key.Length>0));
            if(!matches && !up && !Target.Modifier(k) && !(k>=173 && k<=175)){
                if(current!=null)foreach(var t in pending)if(!t.panel)t.audio.Touched=true;
                BreakPhrase();
            }
            if(local && chord && !CredentialEntryActive && !held && !ValidKey(trialKey) && !up)
                BeginInvoke((Action)(()=>status.Text="Paste your Gemini API key to try dictation."));
            if(matches){
                if(!up && !held && heldMouse==0){
                    held=true;heldKey=k;heldMods=modifiers;
                    // A consumed chord must not open Start or the Alt menu on modifier release.
                    if((heldMods&(Win|Alt))!=0){
                        keybd_event(0xE8,0,0,UIntPtr.Zero);keybd_event(0xE8,0,2,UIntPtr.Zero);
                    }
                    var win=Target.GetForegroundWindow();
                    BeginInvoke((Action)(()=>TriggerDown(win,false)));
                }else if(up && held){
                    held=false;long elapsed=clock.ElapsedMilliseconds;bool tapCaps=heldMods==0 && heldKey==20;
                    BeginInvoke((Action)(()=>TriggerUp(false,elapsed,tapCaps)));
                }
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(hook,code,msg,p);
    }
    static async void Cleanup(Speech session,Task task){try{await task;}catch{} session.ClearCapture();session.Stop.Dispose();session.Cancel.Dispose();}
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        if(args.Contains("--test-registration")){
            try{return TestRegistration()?0:35;}
            catch(UnauthorizedAccessException){return 36;}
            catch(System.Security.SecurityException){return 36;}
            catch{return 37;}
        }
        if(args.Contains("--test")){
            try{
                if(!FocusRule.Check())return 96;
                if(!Checks.Overlays())return 23;
                if(!Checks.CatchUp())return 29;
                if(!Checks.SlowEditor())return 28;
                if(!Checks.Audio())return 24;
                if(!LocalRecognitionTests.Run() || !Speech.CheckLocalCaptureCleanup())return 31;
                if(!Speech.LongHoldTest())return 33;
                if(!Checks.Drafts())return 25;
                string field="";int count=0;
                var sim=new Speech{Writer=new LiveWriter((old,t)=>{
                    if(!field.EndsWith(old,StringComparison.Ordinal))return false;
                    field=field.Substring(0,field.Length-old.Length)+t;count++;
                    
                    return true;
                })};
                sim.EndInput();
                if(sim.Receive(new FakeStream(), new System.Threading.CancellationTokenSource(4000).Token).Result!="Hello world!")return 7;
                sim.FlushEdits().Wait();
                if(count<1 || count>4 || field!="Hello world!" || !sim.Writer.Update("Hello world!"))return 8;
                if(!sim.Writer.Update("Hello world! Again.") || field!="Hello world! Again.")return 9;
                sim.Writer.Pause();if(sim.Writer.Update("Test"))return 10;
                var paused=new Speech{Natural=true};
                if(paused.Receive(new FakeStream{pause=true,resume=paused.EndInput}, new System.Threading.CancellationTokenSource(4000).Token).Result!="Hello world!")return 27;
                var standalone=new Speech();standalone.EndInput();
                if(standalone.Receive(new FakeStream(), new System.Threading.CancellationTokenSource(4000).Token).Result!="Hello world!" || standalone.Transcript!="Hello world!")return 17;
                if(!Speech.TestVoiceModes())return 91;
                if(!RecoveryChecks.Run())return 101;
                var b=Speech.Wave(new byte[32000]);
                if(b.Length!=32044 || BitConverter.ToInt32(b,24)!=16000 || BitConverter.ToInt32(b,40)!=32000)return 2;
                if(Target.SingleLine("a\nb")||!Target.SingleLine("नमस्ते 🌎")||Target.SingleLine("\t"))return 3;
                if(Decode(Encode("0\nTrue\nfake"))[2]!="fake")return 4;
                if(Decode(Encode("0\nTrue\nfake\n2"))[3]!="2")return 16;
                using(var f=new VoiceControl(true)){if(f.shortcut.Items.Count!=25 || f.secondary.Items.Count!=3 || f.badge.Size!=new Size(84,26))return 5;
                    foreach(var m in new[]{Motion.Mode.Enter,Motion.Mode.Leave}){
                        double alpha;int y;bool done;
                        for(int i=0;i<=700;i++){
                            Motion.Frame(m,i,out alpha,out y,out done);
                            if(alpha<0||alpha>1||y>21||y< -3)return 11;
                            if(i==700 && (!done||alpha!=(m==Motion.Mode.Enter?1:0)))return 12;
                        }
                    }
                    if(!f.CheckTransitions())return 13;
                    f.timer.Tick+=(s,e)=>f.TickSession();
                    if(!f.CheckCredentialCaptureGuard())return 32;
                    if(!f.TestOverlap())return 26;
                    if(!f.TestStartup())return 34;
                    if(!f.CheckPreferences())return 38;
                    if(!f.CheckVoiceModes())return 92;
                    if(!f.CheckModes())return 39;
                    if(f.ClientSize!=Surface.Fit(Screen.PrimaryScreen.WorkingArea.Size) || f.sky.Canvas.Left!=Surface.Rail || !f.live.enabledLive)return 19;
                    f.UpdateLive(false);if(f.live.enabledLive)return 20;
                    f.UpdateLive(true);
                    f.shortcut.SelectedIndex=5;if(f.previewKey!=116 || f.sky.shortcut!="F5")return 21;
                    f.shortcut.SelectedIndex=0;
                    using(var stars=new Bitmap(448,684))using(var g=Graphics.FromImage(stars)){
                        f.sky.DrawStars(g,Point.Empty,0);
                        int before=0;
                        for(int x=150;x<300;x++)for(int y=250;y<400;y++)before+=stars.GetPixel(x,y).A;
                        g.Clear(Color.Transparent);
                        f.sky.DrawStars(g,new Point(225,325),0);
                        int after=0;
                        for(int x=150;x<300;x++)for(int y=250;y<400;y++)after+=stars.GetPixel(x,y).A;
                        if(before==0 || after<=before)return 22;
                    }
                    {
                        foreach(Control child in f.sky.Controls){
                            var button=child as Soft;
                            if(button==null)continue;
                            using(var canvas=new Bitmap(button.Width,button.Height)){
                                using(var graphics=Graphics.FromImage(canvas))graphics.Clear(Color.Magenta);
                                button.DrawToBitmap(canvas,button.ClientRectangle);
                                var corner=canvas.GetPixel(0,0);
                                if(corner.R==0 || corner.ToArgb()==Color.Magenta.ToArgb())return 14;
                                if(button.style==5 && corner.ToArgb()!=Art.C(0x161619).ToArgb())return 15;
                            }
                        }
                    }
                    if(args.Contains("--preview")){
                        using(var audio=new AudioSettings(new AudioPrefs()))
                    using(var snap=new Bitmap(audio.Width,audio.Height)){
                        audio.Show();audio.Refresh();audio.DrawToBitmap(snap,new Rectangle(Point.Empty,audio.Size));
                        audio.Hide();snap.Save("audio.png");
                    }
                    using(var focus=new FocusSettings(f.profiles))
                        using(var shot=new Bitmap(focus.Width,focus.Height)){
                            focus.Show();
                            focus.Refresh();
                            focus.DrawToBitmap(shot,new Rectangle(Point.Empty,focus.Size));
                            focus.Hide();
                            shot.Save("focus.png");
                        }
                        using(var small=new VoiceControl(true,false,new Size(720,550)))
                        using(var image=new Bitmap(small.sky.Width,small.sky.Height)){
                            if(!small.CheckVoiceModes())return 93;
                            small.Controls.Remove(small.sky);small.sky.DrawToBitmap(image,small.sky.ClientRectangle);image.Save("compact.png");
                            small.sky.Dispose();
                        }
                        using(var keys=new ShortcutPopup(f.shortcut))
                        using(var image=new Bitmap(keys.Width,keys.Height)){
                            keys.DrawToBitmap(image,keys.ClientRectangle);image.Save("keys.png");
                        }
                    }
                    if(args.Contains("--preview"))using(var bmp=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){f.Controls.Remove(f.sky);f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("settings.png");
                    f.RecordKeys(true);f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("record.png");
                    f.RecordKeys(false);f.keyToggle=true;f.RefreshModes();f.DescribeKey(82,Win);f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("custom.png");f.DescribeKey(20,0);
                    f.keyToggle=false;f.mouseToggle=true;f.RefreshModes();
                    f.secret.Text="preview-only-dummy";f.sky.ready=true;f.secondary.SelectedIndex=1;
                    f.DescribeKey(0,0);f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("mouse-only.png");
                    f.DescribeKey(20,0);f.page.Preview(1);
                    foreach(Control c in f.sky.Controls)if(c.Text=="Forget key")c.Visible=true;
                    f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("configured.png");
                    f.secondary.SelectedIndex=2;
                    f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("mouse5.png");
                    f.shortcut.SelectedIndex=8;
                    f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("function.png");
                    f.shortcut.SelectedIndex=0;f.secondary.SelectedIndex=1;
                    f.page.Text=standalone.Transcript;
                    if(f.page.Text!= "Hello world!")return 18;
                    f.naturalVoice=false;f.ShowVoiceMode();
                    f.page.recording=true;f.page.finishing=false;f.page.elapsedSeconds=12;f.page.mode="Live typing";f.page.energy=.84;
                    f.page.Text="I can pause for a moment, take a breath, and keep speaking. The next words appear as I go.";f.page.FinishAnimation();
                    f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("dictation.png");
                    using(var note=new Bitmap(340,90))using(var g=Graphics.FromImage(note)){
                        Notice.Draw(g,"Very low input. Check the default microphone and its level in Windows Sound settings.");
                        note.Save("notice.png");
                    }
                    using(var pill=new Bitmap(84,26))using(var g=Graphics.FromImage(pill)){Indicator.Draw(g,"Listening",.75,0);pill.Save("listening.png");Indicator.Draw(g,"Listening",.75,.93);pill.Save("indicator.png");}}}
                return 0;
            }catch{return 6;}
        }
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\MurmurDictationV1",out first)){
            if(first && args.Contains("--startup")){
                using(var app=new VoiceControl(false,true)){
                    app.FormClosed+=(s,e)=>Application.ExitThread();
                    Application.Run();
                }
            }else if(first)Application.Run(new VoiceControl(false));
            else if(args.Contains("--startup"))return 0;
            else using(var hint=new Notice()){
                hint.VisibleChanged+=(s,e)=>{if(!hint.Visible)Application.ExitThread();};
                hint.Slide("Already running. Click the tray icon to open settings.",Screen.FromPoint(Cursor.Position).WorkingArea);
                Application.Run();
            }
        }
        return 0;
    }
}













