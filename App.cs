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

class Target {
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint SendInput(uint n,Input[] p,int size);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
        [FieldOffset(0)] public int type;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public int flags;
    }
    IntPtr window;
    int[] id;
    public static Target Get(IntPtr win){
        try {
            if(win==IntPtr.Zero || win!=GetForegroundWindow())return null;
            var el=AutomationElement.FocusedElement;
            var a=el.Current;
            if(!a.IsEnabled||a.IsPassword||!a.HasKeyboardFocus||a.ProcessId==Process.GetCurrentProcess().Id)return null;
            object pat;
            if(el.TryGetCurrentPattern(ValuePattern.Pattern,out pat)){
                if(((ValuePattern)pat).Current.IsReadOnly)return null;
            }else if(el.TryGetCurrentPattern(TextPattern.Pattern,out pat)){
                var sel=((TextPattern)pat).GetSelection();
                if(sel.Length!=1 || !Object.Equals(sel[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute),false))return null;
            }else return null;
            if(a.ControlType!=ControlType.Edit && a.ControlType!=ControlType.Document && a.ControlType!=ControlType.ComboBox)return null;
            return new Target{window=win,id=el.GetRuntimeId()};
        } catch{return null;}
    }
    public static bool SingleLine(string t){
        return !String.IsNullOrWhiteSpace(t) && !t.Any(Char.IsControl) && t.Length<=8000;
    }
    public bool Insert(string old,string t,System.Threading.CancellationToken ct){
        if(!SingleLine(t))return false;
        var inputs=new Input[2*t.Length];
        for(int i=0;i<t.Length;i++){
            inputs[i*2]=new Input{type=1,scan=t[i],flags=4};
            inputs[i*2+1]=new Input{type=1,scan=t[i],flags=6};
        }
        var now=Get(window);
        if(now==null||!now.id.SequenceEqual(id))return false;
        foreach(int k in new int[]{16,17,18,91,92})if(GetAsyncKeyState(k)<0)return false;
        if(old.Length>0){
            // Never guess the number of backspaces. Select only a verified draft suffix.
            try {
                if(ct.IsCancellationRequested)return false;
                var focus=AutomationElement.FocusedElement;
                if(!focus.GetRuntimeId().SequenceEqual(id) || focus.Current.IsPassword)return false;
                var pattern=(TextPattern)focus.GetCurrentPattern(TextPattern.Pattern);
                var sel=pattern.GetSelection();
                if(sel.Length!=1 || sel[0].GetText(1)!="")return false;
                var range=sel[0].Clone();
                range.MoveEndpointByUnit(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,System.Windows.Automation.Text.TextUnit.Character,-old.Length);
                if(range.GetText(-1)!=old || ct.IsCancellationRequested || window!=GetForegroundWindow())return false;
                range.Select();
                var check=pattern.GetSelection();
                if(check.Length!=1 || check[0].GetText(-1)!=old)return false;
                now=Get(window);
                if(now==null||!now.id.SequenceEqual(id))return false;
            }catch{return false;}
        }
        return !ct.IsCancellationRequested && window==GetForegroundWindow() && SendInput((uint)inputs.Length,inputs,40)==inputs.Length;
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
    TextBox secret=new KeyField(), recovery=new TextBox();
    ComboBox shortcut=new ComboBox();
    ComboBox secondary=new ComboBox();
    Label status;
    NotifyIcon tray=new NotifyIcon();
    Indicator badge=new Indicator();
    Timer timer=new Timer{Interval=40};
    string key="";
    int vk=20;
    bool held,quitting,started;
    Speech current;
    Task recording;Task<Target> destination;
    Stopwatch clock=new Stopwatch();
    Surface sky=new Surface();
    [DllImport("user32")] static extern bool ReleaseCapture();
    [DllImport("user32")] static extern IntPtr SendMessage(IntPtr w,int m,IntPtr a,IntPtr b);
    Soft Btn(string t,int x,int y,int w,int h,int style,Action click){
        var b=new Soft{Text=t,Location=new Point(x,y),Size=new Size(w,h),style=style};
        sky.Controls.Add(b);b.Click+=(s,e)=>click();return b;
    }
    public VoiceControl(bool test){
        Text="Voice Control";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);ClientSize=sky.Size;Controls.Add(sky);
        using(var p=Art.Round(0,0,432,442,21))Region=new Region(p);
        sky.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){EndTransition();ReleaseCapture();SendMessage(Handle,161,(IntPtr)2,IntPtr.Zero);}};
        Btn("×",379,15,38,36,4,HideSoft).AccessibleName="Hide window";
        secret.Location=new Point(41,148);secret.Width=316;secret.AutoSize=false;secret.Height=24;secret.Font=new Font("Segoe UI",11);secret.BorderStyle=BorderStyle.None;
        secret.BackColor=Art.C(0x191922);secret.ForeColor=Color.White;secret.UseSystemPasswordChar=true;secret.AccessibleName="Gemini API key";sky.Controls.Add(secret);
        var reveal=Btn("",363,143,32,32,5,()=>{});
        reveal.AccessibleName="Hold to show API key";
        reveal.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)secret.UseSystemPasswordChar=false;};
        reveal.MouseUp+=(s,e)=>secret.UseSystemPasswordChar=true;
        reveal.MouseCaptureChanged+=(s,e)=>{if(!reveal.Capture)secret.UseSystemPasswordChar=true;};
        reveal.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space)secret.UseSystemPasswordChar=false;};
        reveal.KeyUp+=(s,e)=>secret.UseSystemPasswordChar=true;
        reveal.LostFocus+=(s,e)=>secret.UseSystemPasswordChar=true;
        Deactivate+=(s,e)=>secret.UseSystemPasswordChar=true;
        secret.GotFocus+=(s,e)=>{sky.focused=true;sky.Invalidate();};
        secret.LostFocus+=(s,e)=>{sky.focused=false;sky.Invalidate();};
        var forget=Btn("Forget key",318,97,90,34,0,Forget);forget.Visible=false;
        sky.VisibleChanged+=(s,e)=>forget.Visible=key.Length>0;
        forget.Click+=(s,e)=>forget.Visible=false;
        shortcut.Items.Add("Caps Lock");for(int i=1;i<=24;i++)shortcut.Items.Add("F"+i);
        shortcut.SelectedIndex=0;
        var options=new ContextMenuStrip{ShowImageMargin=false,BackColor=Art.C(0x212137),ForeColor=Color.White,Font=Font,Renderer=new MenuPaint()};
        for(int i=0;i<shortcut.Items.Count;i++){
            int n=i;var item=options.Items.Add(shortcut.Items[i].ToString(),null,(s,e)=>shortcut.SelectedIndex=n);
            item.Padding=new Padding(8,4,8,4);
        }
        var picker=Btn("Caps Lock",249,201,155,39,2,()=>{});
        picker.Click+=(s,e)=>options.Show(picker,0,picker.Height);
        shortcut.SelectedIndexChanged+=(s,e)=>picker.Text=shortcut.SelectedItem.ToString();
        secondary.Items.AddRange(new object[]{"Off","Mouse 4","Mouse 5"});
        secondary.SelectedIndex=0;
        var mouseMenu=new ContextMenuStrip{ShowImageMargin=false,BackColor=options.BackColor,ForeColor=Color.White,Font=Font,Renderer=new MenuPaint()};
        for(int i=0;i<secondary.Items.Count;i++){
            int n=i;
            mouseMenu.Items.Add(secondary.Items[i].ToString(),null,(s,e)=>secondary.SelectedIndex=n).Padding=new Padding(8,4,8,4);
        }
        var second=Btn("Off",249,265,155,39,2,()=>{});
        second.Click+=(s,e)=>mouseMenu.Show(second,0,second.Height);
        secondary.SelectedIndexChanged+=(s,e)=>second.Text=secondary.SelectedItem.ToString();
        second.AccessibleName="Secondary shortcut";
        picker.AccessibleName="Hold shortcut";
        status=new Label{BackColor=Art.C(Art.Space),ForeColor=Art.C(0xb4b4d0),Location=new Point(28,325),Size=new Size(376,38),Font=new Font("Segoe UI",13,GraphicsUnit.Pixel),Text="Audio goes to Google. Esc stops dictation."};sky.Controls.Add(status);
        Btn("Quit",18,369,66,49,0,()=>{quitting=true;Close();});
        AcceptButton=saveButton=Btn("Save & hide",222,370,184,47,1,Save);
        recovery.SetBounds(26,188,380,126);recovery.Multiline=true;recovery.ReadOnly=true;recovery.ScrollBars=ScrollBars.Vertical;
        recovery.BackColor=Art.C(Art.Space);recovery.ForeColor=Color.White;recovery.BorderStyle=BorderStyle.None;recovery.Visible=false;
        sky.Controls.Add(recovery);recovery.BringToFront();
        var dismiss=Btn("Dismiss",311,323,96,36,0,()=>{recovery.Visible=false;status.Text="Ready";});
        dismiss.Visible=false;dismiss.BringToFront();
        recovery.VisibleChanged+=(s,e)=>{dismiss.Visible=recovery.Visible;status.Width=recovery.Visible?276:374;};
        animation.Tick+=(s,e)=>StepMotion();
        Disposed+=(s,e)=>animation.Dispose();
        if(test)return;
        Opacity=0;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.Icon=Icon;tray.Text="Voice Control";tray.Visible=true;
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Open();};
        var menu=new ContextMenuStrip{ShowImageMargin=false,BackColor=Art.C(0x212137),ForeColor=Color.White,Renderer=new MenuPaint()};
        menu.Items.Add("Settings",null,(s,e)=>Open());menu.Items.Add("Quit",null,(s,e)=>{quitting=true;Close();});tray.ContextMenuStrip=menu;
        timer.Tick+=(s,e)=>TickSession();
        callback=Keyboard;mouseCallback=MouseShortcut;
        Shown+=(s,e)=>{
            Transition(Motion.Mode.Enter);
            hook=SetWindowsHookEx(13,callback,GetModuleHandle(null),0);
            if(hook==IntPtr.Zero){status.Text="Could not register the shortcut. Restart Voice Control.";return;}
            try{
                if(File.Exists(file)){
                    var a=Decode(File.ReadAllBytes(file));shortcut.SelectedIndex=int.Parse(a[0]);secondary.SelectedIndex=a.Length>3?int.Parse(a[3]):0;secret.Text=a[2];if(Apply()){Hide();EndTransition();}
                }
            }catch{status.Text="Could not load settings. Enter your key again.";}
        };
    }
    internal static byte[] Encode(string s){return ProtectedData.Protect(Encoding.UTF8.GetBytes(s),null,DataProtectionScope.CurrentUser);}
    internal static string[] Decode(byte[] b){return Encoding.UTF8.GetString(ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser)).Split('\n');}
    bool Apply(bool persist=false){
        if(secondary.SelectedIndex!=0 && mouseHook==IntPtr.Zero){
            mouseHook=SetWindowsHookEx(14,mouseCallback,GetModuleHandle(null),0);
            if(mouseHook==IntPtr.Zero){status.Text="Mouse shortcut unavailable. Choose Off to continue.";return false;}
        }
        if(persist){
            try{
                File.WriteAllBytes(file,Encode(shortcut.SelectedIndex+"\nTrue\n"+secret.Text.Trim()+"\n"+secondary.SelectedIndex));
            }catch{
                if(mouseButton==0 && mouseHook!=IntPtr.Zero){UnhookWindowsHookEx(mouseHook);mouseHook=IntPtr.Zero;}
                throw;
            }
        }
        mouseButton=secondary.SelectedIndex;
        if(mouseButton==0 && mouseHook!=IntPtr.Zero){UnhookWindowsHookEx(mouseHook);mouseHook=IntPtr.Zero;}
        key=secret.Text.Trim();vk=shortcut.SelectedIndex==0?20:111+shortcut.SelectedIndex;
        status.Text="Hold "+shortcut.SelectedItem+" to dictate. Esc stops dictation.";
        return true;
    }
    void Save(){
        if(held || heldMouse!=0 || mode==Motion.Mode.Save || mode==Motion.Mode.Leave || current!=null || hook==IntPtr.Zero)return;
        var k=secret.Text.Trim();
        if(k.Length<15 || k.Any(c=>c<=32||c>126)){status.Text="Enter a valid Gemini API key.";return;}
        try{
            Directory.CreateDirectory(folder);
            if(!Apply(true))return;
            Transition(Motion.Mode.Save);
        }catch{status.Text="Could not save encrypted settings.";}
    }
    void Forget(){
        Abort();key="";secret.Clear();recovery.Clear();recovery.Visible=false;
        try{File.Delete(file);status.Text="Key removed. Dictation disabled.";}catch{status.Text="Unable to delete the saved settings.";}
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(!quitting && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;HideSoft();return;}
        Abort();if(hook!=IntPtr.Zero)UnhookWindowsHookEx(hook);if(mouseHook!=IntPtr.Zero)UnhookWindowsHookEx(mouseHook);tray.Dispose();badge.Dispose();base.OnFormClosing(e);
    }
    IntPtr MouseShortcut(int code,IntPtr msg,IntPtr p){
        // WH_MOUSE_LL, WM_XBUTTONDOWN / WM_XBUTTONUP
        if(code>=0 && (msg==(IntPtr)0x20B || msg==(IntPtr)0x20C) && (Marshal.ReadInt32(p,12)&1)==0){
            int button=Marshal.ReadInt32(p,8)>>16;
            if(msg==(IntPtr)0x20C && button==heldMouse && heldMouse!=0){
                heldMouse=0;long duration=clock.ElapsedMilliseconds;
                BeginInvoke((Action)(()=>Release(duration,false)));
                return (IntPtr)1;
            }
            if(msg==(IntPtr)0x20B && button==mouseButton && mouseButton!=0 && key.Length>0 &&
                    !held && heldMouse==0 && current==null && Target.GetForegroundWindow()!=Handle){
                heldMouse=button;var win=Target.GetForegroundWindow();clock.Restart();
                BeginInvoke((Action)(()=>BeginSession(win)));
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(mouseHook,code,msg,p);
    }
    IntPtr Keyboard(int code,IntPtr msg,IntPtr p){
        if(code>=0 && (Marshal.ReadInt32(p,8)&16)==0){
            int k=Marshal.ReadInt32(p);
            bool up=(Marshal.ReadInt32(p,8)&128)!=0;
            if(k==27 && current!=null && !up){Abort();return (IntPtr)1;}
            if(current!=null && k!=vk && !up && k!=27)current.Touched=true;
            if(k==vk && (held || (key.Length>0 && Target.GetForegroundWindow()!=Handle))){
                if(!up && !held && heldMouse==0 && current==null){
                    held=true;var win=Target.GetForegroundWindow();clock.Restart();
                    BeginInvoke((Action)(()=>BeginSession(win)));
                }else if(up && held){
                    held=false;long elapsed=clock.ElapsedMilliseconds;
                    BeginInvoke((Action)(()=>Release(elapsed)));
                }
                return (IntPtr)1;
            }
        }
        return CallNextHookEx(hook,code,msg,p);
    }
    void BeginSession(IntPtr win){
        if(current!=null || key=="")return;
        current=new Speech();started=false;recording=current.Capture();destination=Task.Run(()=>Target.Get(win));
        timer.Start();
    }
    void TickSession(){
        if(current==null)return;
        if(!started && clock.ElapsedMilliseconds>=175)StartProcessing();
        if(started && current!=null){
            badge.level=current.Stop.WaitOne(0)?0:current.Peak;
            badge.state=current.Stop.WaitOne(0)?"Finishing…":current.Touched?"Paused":"Listening";

        }
    }
    void Release(long elapsed,bool keyboard=true){
        if(current==null)return;
        current.Stop.Set();
        if(elapsed<175 && !started){
            Abort();
            if(keyboard && vk==20){keybd_event(20,0,0,UIntPtr.Zero);keybd_event(20,0,2,UIntPtr.Zero);}
        } else if(!started)StartProcessing();
    }
    void Abort(){
        if(current==null)return;
        current.Cancel.Cancel();current.Stop.Set();
        if(!started)StartProcessing();
    }
    void Report(string t){status.Text=t;tray.ShowBalloonTip(2500,"Voice Control",t,ToolTipIcon.Info);}
    async void StartProcessing(){
        started=true;var session=current;
        try{
            if(session.Cancel.IsCancellationRequested)return;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            
            badge.state="Checking field…";badge.Rise(area);
            if(await Task.WhenAny(destination,Task.Delay(1800))!=destination || destination.Result==null){
                if(!session.Cancel.IsCancellationRequested)Report("Click inside an editable, non-password field first.");
                return;
            }
            session.Cancel.Token.ThrowIfCancellationRequested();
            recovery.Clear();recovery.Visible=false;
            var target=destination.Result;
            session.Writer=new LiveWriter((old,text)=>!session.Touched && !session.Cancel.IsCancellationRequested && target.Insert(old,text,session.Cancel.Token));
            string result=await Task.Run(()=>session.Run(key,recording,true));
            if(session.Cancel.IsCancellationRequested)return;
            if(String.IsNullOrWhiteSpace(result)){Report("No speech recognized.");return;}
            bool ok=await Task.Run(()=>!session.Cancel.IsCancellationRequested && session.Writer.Update(result));
            if(session.Cancel.IsCancellationRequested)return;
            if(!ok){recovery.Text=result;recovery.Visible=true;Report("Insertion paused. Copy your transcript from Voice Control.");}
            else status.Text=session.Fallback?"Inserted with Flash-Lite fallback.":"Inserted successfully.";
        }catch(OperationCanceledException){if(!session.Cancel.IsCancellationRequested)Report("Gemini timed out.");}
        catch(IOException e){Report(e.Message);}
        catch{if(!session.Cancel.IsCancellationRequested)Report("Could not transcribe. Check the connection and Gemini key.");}
        finally{
            timer.Stop();badge.Fade();session.Stop.Set();
            Cleanup(session,recording);
            current=null;
        }
    }
    static async void Cleanup(Speech session,Task task){try{await task;}catch{} session.Stop.Dispose();session.Cancel.Dispose();}
    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();
        if(args.Contains("--test")){
            try{
                string field="";int count=0;
                var sim=new Speech{ending=true,Writer=new LiveWriter((old,t)=>{
                    if(!field.EndsWith(old,StringComparison.Ordinal))return false;
                    field=field.Substring(0,field.Length-old.Length)+t;count++;
                    if(count==1 && field!="Hello")throw new Exception();
                    return true;
                })};
                if(sim.Receive(new FakeStream(),System.Threading.CancellationToken.None).Result!="Hello world!")return 7;
                if(count!=4 || field!="Hello world!" || !sim.Writer.Update("Hello world!") || count!=4)return 8;
                if(!sim.Writer.Update("Hello world! Again.") || field!="Hello world! Again.")return 9;
                sim.Writer.Pause();if(sim.Writer.Update("Test"))return 10;
                var b=Speech.Wave(new byte[32000]);
                if(b.Length!=32044 || BitConverter.ToInt32(b,24)!=16000 || BitConverter.ToInt32(b,40)!=32000)return 2;
                if(Target.SingleLine("a\nb")||!Target.SingleLine("नमस्ते 🌎")||Target.SingleLine("\t"))return 3;
                if(Decode(Encode("0\nTrue\nfake"))[2]!="fake")return 4;
                if(Decode(Encode("0\nTrue\nfake\n2"))[3]!="2")return 16;
                using(var f=new VoiceControl(true)){if(f.shortcut.Items.Count!=25 || f.secondary.Items.Count!=3 || f.badge.Size!=new Size(160,38))return 5;
                    foreach(var m in new[]{Motion.Mode.Enter,Motion.Mode.Leave,Motion.Mode.Save}){
                        double alpha;int y;bool done;
                        for(int i=0;i<=700;i++){
                            Motion.Frame(m,i,out alpha,out y,out done);
                            if(alpha<0||alpha>1||y>21||y< -3)return 11;
                            if(i==700 && (!done||alpha!=(m==Motion.Mode.Enter?1:0)))return 12;
                        }
                    }
                    if(!f.CheckTransitions())return 13;
                    {
                        foreach(Control child in f.sky.Controls){
                            var button=child as Soft;
                            if(button==null || button.Text=="Dismiss")continue;
                            using(var canvas=new Bitmap(button.Width,button.Height)){
                                using(var graphics=Graphics.FromImage(canvas))graphics.Clear(Color.Magenta);
                                button.DrawToBitmap(canvas,button.ClientRectangle);
                                var corner=canvas.GetPixel(0,0);
                                if(corner.R==0 || corner.ToArgb()==Color.Magenta.ToArgb())return 14;
                                if(button.Top>135 && corner.ToArgb()!=Art.C(button.style==5?0x191922:Art.Space).ToArgb())return 15;
                            }
                        }
                    }
                    if(args.Contains("--preview"))using(var bmp=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){f.Controls.Remove(f.sky);f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("settings.png");
                    f.secret.Text="preview-only-dummy";
                    foreach(Control c in f.sky.Controls)if(c.Text=="Forget key")c.Visible=true;
                    f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);bmp.Save("configured.png");
                    if(args.Contains("--light")){
                        Directory.CreateDirectory("light");
                        for(int i=0;i<160;i++){
                            f.sky.DrawAt(i*.05);
                            f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);
                            bmp.Save("light/frame"+i+".png");
                        }
                    }
                    if(args.Contains("--frames")){
                        Directory.CreateDirectory("frames");
                        for(int i=0;i<=24;i++){
                            f.saveButton.savedAt=i*20;
                            f.sky.DrawToBitmap(bmp,f.sky.ClientRectangle);
                            bmp.Save("frames/frame"+i+".png");
                        }
                    }
                    using(var pill=new Bitmap(160,38))using(var g=Graphics.FromImage(pill)){Indicator.Draw(g,"Listening",.75,.93);pill.Save("indicator.png");}}}
                return 0;
            }catch{return 6;}
        }
        bool first;
        using(var mutex=new System.Threading.Mutex(true,@"Local\MurmurDictationV1",out first)){
            if(first)Application.Run(new VoiceControl(false));else MessageBox.Show("Voice Control is running. Click its tray icon to open settings.","Voice Control");
        }
        return 0;
    }
}












