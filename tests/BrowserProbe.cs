// Windows CI only. Exercise the product against an isolated, local rich-text editor.
using System;
using Forms=System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text;

class BrowserProbe {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int length);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    static int DesktopProbe(string token){
        using(var child=Process.Start(new ProcessStartInfo(typeof(BrowserProbe).Assembly.Location,"fixture "+token){UseShellExecute=false,CreateNoWindow=true})){
            try{
                for(int i=0;i<60;i++){
                    Thread.Sleep(150);
                    var win=Target.GetForegroundWindow();
                    var title=new StringBuilder(512);GetWindowText(win,title,512);
                    if(title.ToString()!=token){
                        child.Refresh();
                        if(child.HasExited)return 56;
                        if(i%10==0)Console.WriteLine("Fixture ready={0}, foreground={1}",child.MainWindowTitle==token,child.MainWindowHandle==win);
                        if(child.MainWindowTitle==token)SetForegroundWindow(child.MainWindowHandle);
                        continue;
                    }
                    var settings=new System.Collections.Generic.Dictionary<string,FocusRule>{{"*",new FocusRule()}};
                    var target=Target.Resolve(win,new System.Drawing.Point(-5000,-5000),settings,()=>false,()=>true);
                    if(target==null || target.Password || target.ReviewOnly)return 51;
                    if(!target.Insert("","Desktop test",CancellationToken.None))return 53;
                    for(int n=0;n<30;n++){
                        Thread.Sleep(50);title.Clear();GetWindowText(win,title,512);
                        if(title.ToString()==token+" verified"){
                            Console.WriteLine("Desktop probe passed in separate Windows process");
                            return 0;
                        }
                    }
                    return 54;
                }
                return 55;
            }finally{if(!child.HasExited)child.Kill();}
        }
    }
    [MTAThread] static int Main(string[] args){
        if(args.Length>0 && args[0]=="desktop")return DesktopProbe(Guid.NewGuid().ToString("N"));
        if(args.Length>0 && args[0]=="fixture"){
            var thread=new Thread(()=>{
                var form=new Forms.Form{TopMost=true};
                var start=new Forms.Button{Text="Start",TabIndex=0};
                var editor=new Forms.TextBox{Name="editor",Top=90,Width=220,AccessibleName="Write a message"};
                editor.TextChanged+=(sender,e)=>{if(editor.Text=="Desktop test")form.Text=args[1]+" verified";};
                form.Controls.Add(start);
                form.Controls.Add(new Forms.TextBox{Top=32,AccessibleName="Search messages"});
                form.Controls.Add(new Forms.TextBox{Top=60,AccessibleName="Compose message",ReadOnly=true});
                form.Controls.Add(editor);
                form.Shown+=(sender,e)=>{form.Text=args[1];form.Activate();SetForegroundWindow(form.Handle);start.Focus();};
                Forms.Application.Run(form);
            });
            thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();return 0;
        }
        string token="VoiceControlTest"+Guid.NewGuid().ToString("N");
        string temp=Path.Combine(Path.GetTempPath(),token);
        Directory.CreateDirectory(temp);
        string html=Path.Combine(temp,"editor.html");
        File.WriteAllText(html,"<title>"+token+"</title><button autofocus id='start'>Start here</button><input aria-label='Search messages' placeholder='Search'><div contenteditable='true' role='textbox' aria-multiline='true' aria-label='"+token+"' id='prompt-textarea'><p><br></p></div><input readonly aria-label='Compose message'><input type='password' autocomplete='off' id='masked'><script>const editor=document.querySelector('div');document.getElementById('start').focus();editor.oninput=()=>{document.title='"+token+" '+editor.innerText.trim();if(editor.innerText.trim()==='Hello world! Next phrase.')setTimeout(()=>document.getElementById('masked').focus(),800);};document.onselectionchange=()=>{document.title='"+token+" '+editor.innerText.trim()+' sel='+getSelection().toString().length+' anchor='+getSelection().anchorOffset+' focus='+getSelection().focusOffset;};const mask=document.getElementById('masked');mask.oninput=()=>{document.onselectionchange=null;if(mask.value==='Sample42')document.title='"+token+" verified';};</script>");
        var edge=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Microsoft","Edge","Application","msedge.exe");
        if(args.Length>0 && args[0]=="chrome"){
            edge=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe");
            if(!File.Exists(edge)){Console.WriteLine("Chrome unavailable");return 0;}
        }
        Console.WriteLine("Browser probe starting "+Path.GetFileName(edge));
        if(!File.Exists(edge)){Console.WriteLine("Browser probe skipped: Edge unavailable");return 0;}
        var app=Process.Start(edge,"--no-first-run --no-default-browser-check --force-renderer-accessibility --user-data-dir=\""+temp+"\\profile\" --app=\""+new Uri(html).AbsoluteUri+"\"");
        try{
            for(int i=0;i<60;i++){
                Thread.Sleep(250);
                var win=Target.GetForegroundWindow();
                var title=new StringBuilder(512);GetWindowText(win,title,512);
                if(!title.ToString().StartsWith(token))continue;
                var el=AutomationElement.FocusedElement;
                if(el==null)continue;
                if(el.Current.Name=="Start here"){
                    var settings=new System.Collections.Generic.Dictionary<string,FocusRule>{{"*",new FocusRule()}};
                    settings["*"].Mode=2;
                    if(Target.Resolve(win,new System.Drawing.Point(0,0),settings,()=>false,()=>true)!=null)return 43;
                    settings["*"].Mode=0;
                    var auto=Target.Resolve(win,new System.Drawing.Point(-5000,-5000),settings,()=>false,()=>true);
                    if(auto==null || auto.Password || auto.HighlightMs==0) return 41;
                    el=AutomationElement.FocusedElement;
                    if(el.Current.Name!=token)return 42;
                    Console.WriteLine("Smart Focus selected composer over sidebar in "+Path.GetFileName(edge)+"");
                }
                if(el.Current.Name!=token)continue;
                object pattern;
                Console.WriteLine("Browser fixture: type={0} value={1} text={2} framework={3}",el.Current.ControlType.ProgrammaticName,
                    el.TryGetCurrentPattern(ValuePattern.Pattern,out pattern),el.TryGetCurrentPattern(TextPattern.Pattern,out pattern),el.Current.FrameworkId);
                var lib=Speech.LocalSpeech();
                var engine=lib.GetType("System.Speech.Recognition.SpeechRecognitionEngine",true);
                var installed=(System.Collections.ICollection)engine.GetMethod("InstalledRecognizers").Invoke(null,null);
                Console.WriteLine("Browser probe passed: Windows speech library loaded, installed recognizers = {0}",installed.Count);
                if(installed.Count>0)Speech.CheckOfflineSpeech(lib);
                if(!Target.ArtName("Photoshop") || !Target.ArtName("CLIP STUDIO PAINT") || Target.ArtName("Paint"))return 20;
                int pid;GetWindowThreadProcessId(win,out pid);
                var native=Target.ArtFocus(win,pid);
                if(native==null || !native.FinalOnly || !native.SameAs(Target.ArtFocus(win,pid)))return 21;
                Console.WriteLine("Browser probe passed: native focus snapshot on custom editor");
                var target=Target.Get(win);
                if(target==null){Console.WriteLine("Browser probe: target rejected");return 2;}
                var w=new LiveWriter((old,text)=>target.Insert(old,text,CancellationToken.None)){StabilizeDrafts=target.Browser};
                if(!w.Draft("Hello"))return 3;
                Thread.Sleep(300);
                if(!w.Draft("Hello word"))return 4;
                for(int j=0;j<30;j++){
                    Thread.Sleep(100);title.Clear();GetWindowText(win,title,512);
                    if(title.ToString().StartsWith(token+" Hello"))break;
                }
                if(!title.ToString().StartsWith(token+" Hello") || title.ToString().Contains("word")){
                    Console.WriteLine("Browser probe failed: first word missing or unstable draft committed");return 7;
                }
                Console.WriteLine("Browser probe passed: one stable word appeared while speaking");
                if(!w.Draft("Hello world"))return 8;
                Thread.Sleep(1100);
                if(!w.Draft("Hello, welcome back") || !w.Draft("Hello, welcome back again"))return 31;
                for(int wait=0;wait<30;wait++){
                    Thread.Sleep(100);title.Clear();GetWindowText(win,title,512);
                    if(title.ToString().StartsWith(token+" Hello, welcome back"))break;
                }
                if(!title.ToString().StartsWith(token+" Hello, welcome back"))return 32;
                Console.WriteLine("Browser probe passed: resumed draft visible before release");
                if(!w.Update("Hello world!")){
                    title.Clear();GetWindowText(win,title,512);
                    Console.WriteLine("Browser probe: immediate draft revision was rejected. Test range "+title.ToString());
                    if(win==Target.GetForegroundWindow() && target.SameAs(Target.Get(win))){
                        var probe=(TextPattern)AutomationElement.FocusedElement.GetCurrentPattern(TextPattern.Pattern);
                        var ranges=probe.GetSelection();
                        Console.WriteLine("Fixture ranges {0}, editor length {1}",ranges.Length,probe.DocumentRange.GetText(-1).Length);
                        if(ranges.Length==1){
                            var range=ranges[0].Clone();
                            Console.WriteLine("Fixture selection length "+range.GetText(-1).Length);
                            range.MoveEndpointByUnit(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,System.Windows.Automation.Text.TextUnit.Character,-19);
                            Console.WriteLine("Fixture matching suffix "+(range.GetText(-1)=="Hello, welcome back"));
                        }
                    }else Console.WriteLine("Fixture lost focus");
                    return 6;
                }
                for(int j=0;j<20;j++){
                    Thread.Sleep(100);title.Clear();GetWindowText(win,title,512);
                    if(title.ToString().StartsWith(token+" Hello world!")){
                        Console.WriteLine("Browser probe passed: verified text in local contenteditable DOM");
                        var resumed=Target.Get(win);
                        if(resumed==null || !resumed.SameAs(target))return 9;
                        int attempts=0;
                        var next=new LiveWriter((old,text)=>++attempts>1 && resumed.Insert(old,text,CancellationToken.None)){SpaceAtCaret=()=>resumed.NeedsSeparator(false)};
                        if(next.Update("Next") || !next.Blocked || !next.Finish("Next phrase.",()=>true,CancellationToken.None) || attempts!=2)return 10;
                        for(int k=0;k<30;k++){
                            Thread.Sleep(100);title.Clear();GetWindowText(win,title,512);
                            if(title.ToString().StartsWith(token+" Hello world! Next phrase.")){
                                Console.WriteLine("Browser probe passed: consecutive phrases retained in order with spacing");
                                for(int n=0;n<40;n++){
                                    Thread.Sleep(100);
                                    var masked=Target.Get(win);
                                    if(masked==null || !masked.Password)continue;
                                    if(!masked.FinalOnly || masked.SameAs(target) || target.Insert("","wrong",CancellationToken.None))return 22;
                                    if(masked.Insert("old","new",CancellationToken.None))return 23;
                                    if(!masked.Insert("","Sample42",CancellationToken.None))return 24;
                                    for(int r=0;r<20;r++){
                                        Thread.Sleep(100);title.Clear();GetWindowText(win,title,512);
                                        if(title.ToString().StartsWith(token+" verified")){
                                            Console.WriteLine("Browser probe passed: masked field insertion and focus guards");
                                            return 0;
                                        }
                                    }
                                    return 25;
                                }
                                return 26;
                            }
                        }
                        return 11;
                    }
                }
                Console.WriteLine("Browser probe: typed text not observed");return 5;
            }
            Console.WriteLine("Browser probe skipped: interactive desktop or fixture focus unavailable");
            return 0;
        }finally{if(!app.HasExited)app.CloseMainWindow();}
    }
}

// Compiled into the test process only. Exercise local recognition with
// synthetic, non-sensitive speech and no microphone or Gemini key.
partial class Speech {
    internal static void CheckOfflineSpeech(System.Reflection.Assembly lib){
        var synthType=lib.GetType("System.Speech.Synthesis.SpeechSynthesizer",true);
        var formatType=lib.GetType("System.Speech.AudioFormat.SpeechAudioFormatInfo",true);
        var bits=lib.GetType("System.Speech.AudioFormat.AudioBitsPerSample",true);
        var channels=lib.GetType("System.Speech.AudioFormat.AudioChannel",true);
        dynamic format=Activator.CreateInstance(formatType,16000,Enum.Parse(bits,"Sixteen"),Enum.Parse(channels,"Mono"));
        var sample=new Speech();
        using(var synth=(IDisposable)Activator.CreateInstance(synthType)){
            dynamic voice=synth;
            voice.SetOutputToAudioStream(sample.pcm,format);
            dynamic prompt=Activator.CreateInstance(lib.GetType("System.Speech.Synthesis.PromptBuilder",true));
            prompt.AppendText("Hello world.");
            prompt.AppendBreak(TimeSpan.FromMilliseconds(1200));
            prompt.AppendText("This is a simple test.");
            voice.Speak(prompt);
            voice.SetOutputToNull();
        }
        var frame=sample.pcm.ToArray();
        sample.volume.Process(frame);
        var job=System.Threading.Tasks.Task.Run(()=>sample.LocalOnly(System.Threading.Tasks.Task.FromResult(true)));
        if(!job.Wait(30000) || String.IsNullOrWhiteSpace(job.Result) ||
            job.Result.IndexOf("hello",StringComparison.OrdinalIgnoreCase)<0 ||
            job.Result.IndexOf("test",StringComparison.OrdinalIgnoreCase)<0 || sample.Fallback ||
            sample.Transcript.Length!=0 || Array.Exists(sample.pcm.GetBuffer(),b=>b!=0))
            throw new Exception("Local recognition or cleanup failed");
        Console.WriteLine("Browser probe passed: offline synthetic speech recognized and audio cleared");
    }
}
