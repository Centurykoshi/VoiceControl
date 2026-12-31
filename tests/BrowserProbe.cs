// Windows CI only. Exercise the product against an isolated, local rich-text editor.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Text;

class BrowserProbe {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int length);
    [MTAThread] static int Main(){
        string token="VoiceControlTest"+Guid.NewGuid().ToString("N");
        string temp=Path.Combine(Path.GetTempPath(),token);
        Directory.CreateDirectory(temp);
        string html=Path.Combine(temp,"editor.html");
        File.WriteAllText(html,"<title>"+token+"</title><div contenteditable='true' role='textbox' aria-multiline='true' aria-label='"+token+"' id='prompt-textarea'><p><br></p></div><script>const editor=document.querySelector('div');editor.focus();editor.oninput=()=>document.title='"+token+" '+editor.innerText.trim();</script>");
        var edge=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Microsoft","Edge","Application","msedge.exe");
        if(!File.Exists(edge)){Console.WriteLine("Browser probe skipped: Edge unavailable");return 0;}
        var app=Process.Start(edge,"--no-first-run --no-default-browser-check --force-renderer-accessibility --user-data-dir=\""+temp+"\\profile\" --app=\""+new Uri(html).AbsoluteUri+"\"");
        try{
            for(int i=0;i<60;i++){
                Thread.Sleep(250);
                var win=Target.GetForegroundWindow();
                var title=new StringBuilder(512);GetWindowText(win,title,512);
                if(!title.ToString().StartsWith(token))continue;
                var el=AutomationElement.FocusedElement;
                if(el==null || el.Current.Name!=token)continue;
                object pattern;
                Console.WriteLine("Browser fixture: type={0} value={1} text={2} framework={3}",el.Current.ControlType.ProgrammaticName,
                    el.TryGetCurrentPattern(ValuePattern.Pattern,out pattern),el.TryGetCurrentPattern(TextPattern.Pattern,out pattern),el.Current.FrameworkId);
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
                if(!w.Update("Hello world!")){
                    Console.WriteLine("Browser probe: immediate draft revision was rejected");return 6;
                }
                for(int j=0;j<20;j++){
                    Thread.Sleep(100);title.Clear();GetWindowText(win,title,512);
                    if(title.ToString().StartsWith(token+" Hello world!")){
                        Console.WriteLine("Browser probe passed: verified text in local contenteditable DOM");
                        var resumed=Target.Get(win);
                        if(resumed==null || !resumed.SameAs(target))return 9;
                        var next=new LiveWriter((old,text)=>resumed.Insert(old,text,CancellationToken.None)){Separate=true};
                        if(!next.Update("Next phrase."))return 10;
                        for(int k=0;k<30;k++){
                            Thread.Sleep(100);title.Clear();GetWindowText(win,title,512);
                            if(title.ToString().StartsWith(token+" Hello world! Next phrase.")){
                                Console.WriteLine("Browser probe passed: consecutive phrases retained in order with spacing");
                                return 0;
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
