using System.Windows.Forms;
using System;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Offline fixture. No hook, microphone, network or saved credentials.
class FakeStream : WebSocket {
    readonly Queue<string> events=new Queue<string>(new[]{
        "{\"serverContent\": {\"interimInputTranscription\": {\"text\": \"Hello\"}, \"turnComplete\": false}}",
        "{\"serverContent\": {\"inputTranscription\": {\"text\": \"Hello\"}, \"turnComplete\": false}}",
        "{\"serverContent\": {\"interimInputTranscription\": {\"text\": \"word\"}, \"turnComplete\": false}}",
        "{\"serverContent\": {\"interimInputTranscription\": {\"text\": \"world\"}, \"turnComplete\": false}}",
        "{\"serverContent\": {\"inputTranscription\": {\"text\": \"Hello world!\"}, \"turnComplete\": true}}"
    });
    public bool pause;
    public void Turns(params string[] parts){
        events.Clear();
        var json=new System.Web.Script.Serialization.JavaScriptSerializer();
        foreach(string part in parts)
            events.Enqueue(json.Serialize(new {serverContent=new {inputTranscription=new {text=part},turnComplete=true}}));
    }
    public int delay;
    public Action afterFirst;
    async Task<WebSocketReceiveResult> Late(WebSocketReceiveResult result,CancellationToken ct){
        await Task.Delay(delay,ct).ConfigureAwait(false);
        return result;
    }
    public Action resume;
    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer,CancellationToken ct){
        if(events.Count==0)return Task.Delay(-1,ct).ContinueWith<WebSocketReceiveResult>(t=>{throw new OperationCanceledException();});
        string msg=events.Dequeue();
        if(pause && events.Count==3){resume();msg=msg.Replace("false","true");}
        if(pause && events.Count==0){resume();msg=msg.Replace("Hello world!","world!");}
        byte[] data=Encoding.UTF8.GetBytes(msg);
        Array.Copy(data,0,buffer.Array,buffer.Offset,data.Length);
        var result=new WebSocketReceiveResult(data.Length,WebSocketMessageType.Text,true);
        if(events.Count==2 && delay>0){
            if(afterFirst!=null)afterFirst();
            return Late(result,ct);
        }
        return Task.FromResult(result);
    }
    public override void Abort(){}
    public override void Dispose(){}
    public override WebSocketState State{get{return WebSocketState.Open;}}
    public override string SubProtocol{get{return null;}}
    public override WebSocketCloseStatus? CloseStatus{get{return null;}}
    public override string CloseStatusDescription{get{return null;}}
    public override Task CloseAsync(WebSocketCloseStatus s,string d,CancellationToken ct){throw new InvalidOperationException();}
    public override Task CloseOutputAsync(WebSocketCloseStatus s,string d,CancellationToken ct){throw new InvalidOperationException();}
    public override Task SendAsync(ArraySegment<byte> a,WebSocketMessageType t,bool end,CancellationToken ct){throw new InvalidOperationException();}
}


static class Checks {
    public static bool CatchUp(){
        if(!Speech.CheckArchive() || !Speech.TestCleanRetry() || !Speech.TestReconnect())return false;
        var speech=new Speech();
        string field="";
        speech.Publish("Next phrase wor",CancellationToken.None);
        speech.Publish("Next phrase works",CancellationToken.None);
        var writer=new LiveWriter((old,text)=>{field+=text;return old=="";}){StabilizeDrafts=true};
        speech.Attach(writer);
        if(!speech.FlushEdits().Wait(2000) || field!="Next phrase")return false;
        if(!writer.Update("Next phrase works") || field!="Next phrase works")return false;
        using(var frames=new System.Collections.Concurrent.BlockingCollection<byte[]>()){
            for(byte i=0;i<13;i++)frames.Add(new byte[]{i});
            frames.CompleteAdding();
            int n=0,packets=0;
            foreach(var chunk in Speech.Packets(frames,CancellationToken.None)){
                packets++;
                if(chunk.Length>5)return false;
                foreach(var sample in chunk)if(sample!=n++)return false;
            }
            if(n!=13 || packets!=3)return false;
        }
        using(var frames=new System.Collections.Concurrent.BlockingCollection<byte[]>()){
            var single=new byte[640];
            frames.Add(single);
            using(var timeout=new CancellationTokenSource(1000))
            using(var stream=Speech.Packets(frames,timeout.Token).GetEnumerator())
                return stream.MoveNext() && stream.Current==single;
        }
    }
    public static bool SlowEditor(){
        var started=new ManualResetEventSlim();
        var go=new ManualResetEventSlim();
        string field="";
        var speech=new Speech{Writer=new LiveWriter((old,text)=>{
            started.Set();
            if(!go.Wait(2000))return false;
            field+=text;return true;
        })};
        speech.Publish("One",CancellationToken.None);
        if(!started.Wait(1500))return false;
        speech.Publish("One too",CancellationToken.None);
        speech.Publish("One two three",CancellationToken.None);
        go.Set();
        return speech.FlushEdits().Wait(2000) && field=="One two three";
    }
    public static bool Drafts(){
        string editor="";
        int writes=0;
        var active=new Speech();
        active.Attach(new LiveWriter((old,tail)=>{
            if(!editor.EndsWith(old,StringComparison.Ordinal))return false;
            editor=editor.Substring(0,editor.Length-old.Length)+tail;
            writes++;return true;
        }){StabilizeDrafts=true});
        active.Publish("hello there.",CancellationToken.None,true);
        if(!active.FlushEdits().Wait(1500) || editor!="hello there.")return false;
        active.Publish("Hello there, more wor",CancellationToken.None);
        active.Publish("Hello there, more words",CancellationToken.None);
        if(!active.FlushEdits().Wait(1500) || editor!="Hello there, more")return false;
        active.Publish("Hello there, more words",CancellationToken.None,true);
        if(!active.FlushEdits().Wait(1500) || editor!="Hello there, more words" || active.Stop.WaitOne(0))return false;
        int count=writes;
        if(!active.Writer.Update(editor) || writes!=count)return false;
        if(LiveWriter.Append("Pokémon and ","I love Pokémon")!="Pokémon and I love Pokémon")return false;
        if(LiveWriter.Join("Hello there.","Hello there, welcome")!="Hello there, welcome")return false;
        if(!Target.Modifier(160) || Target.Modifier(65) || Target.Modifier(8))return false;
        if(Target.SuffixUnits("की",n=>n==1?"की":"xकी")!=1)return false;
        if(Target.SuffixUnits("की",n=>n==1?"क":"xक")!=0)return false;
        if(Target.SuffixUnits("word",n=>"word".Substring(4-n))!=4)return false;
        var session=new Speech();
        string typed="";
        session.Attach(new LiveWriter((old,tail)=>{typed+=tail;return old=="";}){StabilizeDrafts=true});
        var stream=new FakeStream{delay=2700};
        stream.Turns("Please check","Please check","Please check क्या अरे एक ही देखी।","Please check क्या अरे एक ही देखी। and continue.");
        using(var timeout=new CancellationTokenSource(6500)){
            var transcript=session.Receive(stream,timeout.Token);
            if(transcript.Wait(2200) || session.Stop.WaitOne(0) || session.Transcript!="Please check")return false;
            if(typed!="Please check")return false;
            if(!SpinWait.SpinUntil(()=>session.Transcript.EndsWith("and continue."),2200))return false;
            if(!session.FlushEdits().Wait(1500) || typed!=session.Transcript || transcript.IsCompleted)return false;
            session.EndInput();
            if(transcript.Result!="Please check क्या अरे एक ही देखी। and continue.")return false;
        }
        string field="";
        var w=new LiveWriter((old,text)=>{
            if(old!="" || !Target.SingleLine(text))return false;
            field+=text;return true;
        }){StabilizeDrafts=true};
        if(!w.Draft("Hello") || !w.Draft("Hello word") || field!="Hello")return false;
        if(!w.Draft("Hello world") || field!="Hello")return false;
        if(!w.Update("Hello world!\r\nNext line") || field!="Hello world! Next line")return false;
        w.Pause();
        return !w.Update("Wrong window");
    }
    public static bool Audio(){
        var volume=new VoiceLevel();
        byte[] silence=new byte[1280];
        if(volume.Process(silence)!=0 || Speech.Meter(0)!=0)return false;
        for(int i=0;i<20;i++){
            var sample=BitConverter.GetBytes((short)-380);
            if(volume.Process(sample)!=380 || BitConverter.ToInt16(sample,0)>=-380)return false;
        }
        byte[] loud={0,128,255,127};
        if(volume.Process(loud)!=32768 || BitConverter.ToInt16(loud,0)!=short.MinValue || BitConverter.ToInt16(loud,2)!=short.MaxValue)return false;
        return Speech.Meter(380)>.075 && Speech.Meter(32768)==1;
    }
    public static bool Overlays(){
        var left=new System.Drawing.Rectangle(-1920,40,1920,1040);
        if(Indicator.BottomCenter(left)!=new System.Drawing.Point(-1002,1032))return false;
        if(Notice.VisibilityAt(0)!=0 || Notice.VisibilityAt(400)!=1 || Notice.VisibilityAt(3750)!=0)return false;
        using(var image=new System.Drawing.Bitmap(84,26))using(var g=System.Drawing.Graphics.FromImage(image)){
            Indicator.Draw(g,"Listening",.6,.8);
            if(image.GetPixel(0,0).A!=0 || image.GetPixel(50,14).A<225)return false;
            bool blended=false;
            for(int i=0;i<12;i++)for(int j=0;j<12;j++){
                int a=image.GetPixel(i,j).A;
                if(a>0 && a<160)blended=true;
            }
            if(!blended)return false;
        }
        using(var badge=new Indicator())using(var note=new Notice()){
            var offscreen=new System.Drawing.Point(-11000,-11000);
            return badge.Present(offscreen,0) && note.Present(offscreen,0);
        }
    }
}

partial class Speech {
    internal static bool TestCleanRetry(){
        var s=new Speech();
        int tries=0;
        var result=s.StreamWithRecovery(()=>{
            if(++tries==1){
                s.connected=true;
                s.Publish("Before",CancellationToken.None,true);
                s.cleanBoundary=true;s.boundaryActivity=0;
                throw new WebSocketException();
            }
            if(tries==2)throw new WebSocketException();
            return Task.FromResult("after");
        }).GetAwaiter().GetResult();
        var v=new VoiceLevel();
        for(int i=0;i<300;i++)v.Process(BitConverter.GetBytes((short)180));
        if(v.Active || v.Settle!=600)return false;
        v.Process(BitConverter.GetBytes((short)850));
        return v.Active && tries==3 && result=="Before after" && !s.Fallback;
    }
    internal static bool TestReconnect(){
        var speech=new Speech();
        int calls=0;
        string typed="";
        speech.Attach(new LiveWriter((old,text)=>{typed+=text;return old=="";}));
        var job=speech.StreamWithRecovery(()=>{
            calls++;
            if(calls==1){
                speech.connected=true;
                speech.Publish("Before",CancellationToken.None,true);
                speech.pendingPacket=new byte[]{1};
                speech.queue.Add(new byte[]{2});
                throw new WebSocketException();
            }
            speech.queue.CompleteAdding();
            var frames=new List<byte[]>(speech.RemainingPackets(CancellationToken.None));
            if(frames.Count!=2 || frames[0][0]!=1 || frames[1][0]!=2)throw new Exception();
            var stream=new FakeStream();
            stream.Turns("after");
            speech.EndInput();
            return speech.Receive(stream,CancellationToken.None);
        });
        if(!job.Wait(4000) || !speech.FlushEdits().Wait(1000) || calls!=2 || typed!="Before after" ||
            speech.Stop.WaitOne(0) || !speech.Fallback || speech.Reconnecting)return false;
        speech.Stop.Set();
        speech.StreamWithRecovery(()=>{calls++;throw new WebSocketException();}).Wait();
        return calls==3;
    }
}

partial class VoiceControl {
    // Own API key entry is not a cloud dictation destination, even when revealed.
    bool CheckCredentialCaptureGuard(){
        int captures=0;
        fakeCapture=()=>{captures++;return Task.FromResult(true);};
        trialKey="offline-test-only";
        var home=Location;
        try{
            Location=new System.Drawing.Point(20,20);Show();secret.Focus();Application.DoEvents();
            if(!secret.Focused)return false;
              if(!ShortcutPopup.Check(live,shortcut,secondary))return false;
              secret.Focus();Application.DoEvents();
            BeginSession(Handle);
            secret.UseSystemPasswordChar=false;
            BeginSession(Handle);
            live.Focus();Application.DoEvents();
            if(secret.Focused)return false;
            BeginSession(Handle);
            if(captures!=0 || current!=null || pressed!=null)return false;
            secret.UseSystemPasswordChar=true;
            BeginSession(Handle);
            var first=pressed;
            if(captures!=1 || first==null)return false;
            secret.Focus();Application.DoEvents();
            if(pressed!=null || current!=null || !first.done.Task.IsCompleted || first.done.Task.Result)return false;
            live.Focus();Application.DoEvents();
            BeginSession(Handle);
            var second=pressed;
            if(captures!=2 || second==null)return false;
            RevealCredential();
            if(pressed!=null || current!=null || !second.done.Task.IsCompleted || second.done.Task.Result)return false;
            secret.UseSystemPasswordChar=true;
            var result=new TaskCompletionSource<string>();
            fakeResult=t=>result.Task;
            BeginSession(Handle);
            var running=pressed;
            if(captures!=3 || running==null)return false;
            StartProcessing(running);
            RevealCredential();result.SetResult("not inserted");
            for(int i=0;i<50 && current!=null;i++){Application.DoEvents();System.Threading.Thread.Sleep(5);}
            if(current!=null || pressed!=null || !running.done.Task.IsCompleted || running.done.Task.Result || page.Text.Contains("not inserted"))return false;
            var external=new Take{panel=false,capture=Task.FromResult(true)};
            pressed=external;pending.Add(external);
            RevealCredential();
            return pressed==external && !external.audio.Cancel.IsCancellationRequested && !external.audio.Stop.WaitOne(0);
        }finally{Abort();secret.UseSystemPasswordChar=true;ActiveControl=null;Hide();Location=home;fakeCapture=null;fakeResult=null;trialKey="";}
    }
    // Drive actual shortcut lifecycle without opening a microphone or network.
    bool TestOverlap(){
        var earlier=new Take();var newer=new Take();
        pending.Add(earlier);pending.Add(newer);
        Report(earlier,"Check the field.");
        if(deferredNotice.Length==0 || notice.Visible)return false;
        pending.Clear();deferredNotice="";
        int captures=0;
        var first=new TaskCompletionSource<string>();
        var second=new TaskCompletionSource<string>();
        fakeCapture=()=>{captures++;return Task.FromResult(true);};
        fakeResult=t=>captures==1?first.Task:second.Task;
        trialKey="offline-test-only";
        BeginSession(Handle);Release(300);
        if(current==null || !current.audio.Stop.WaitOne(0))return false;
        BeginSession(Handle);
        if(captures!=2 || pending.Count!=2 || pressed==null || pressed.audio.Stop.WaitOne(0))return false;
        Release(350);
        second.SetResult("second phrase");
        Application.DoEvents();
        if(page.Text.Contains("second"))return false;
        first.SetResult("First phrase");
        for(int i=0;i<50 && current!=null;i++){Application.DoEvents();System.Threading.Thread.Sleep(5);}
        if(current!=null || page.Text!="First phrase second phrase")return false;
        fakeResult=t=>Task.FromResult("third phrase");
        BeginSession(Handle);Release(300);
        if(page.Text!="First phrase second phrase third phrase")return false;
        BreakPhrase();
        BeginSession(Handle);Release(300);
        if(page.Text!="third phrase")return false;
        BeginSession(Handle);Abort();
        fakeResult=null;fakeCapture=null;trialKey="";page.Text="";
        return pending.Count==0 && !timer.Enabled;
    }
}

// Deterministic event lifecycle fixture: no installed recognizer, audio device, or cloud.
internal enum LocalFixtureMode { Multiple }
internal sealed class LocalFixtureResult { public string Text {get;set;} }
internal sealed class LocalFixtureWord:EventArgs {
    public LocalFixtureResult Result {get;set;}
}
internal sealed class LocalFixtureEnd:System.ComponentModel.AsyncCompletedEventArgs {
    public bool InputStreamEnded {get;private set;}
    public LocalFixtureEnd(bool ended,Exception error,bool cancelled):base(error,cancelled,null){InputStreamEnded=ended;}
}
internal sealed class LocalFixtureEngine {
    public event EventHandler<LocalFixtureWord> SpeechRecognized;
    public event EventHandler<LocalFixtureEnd> RecognizeCompleted;
    public int Started,Stopped,Behavior;
    bool grammar,input;
    public int Listeners {get{return (SpeechRecognized==null?0:SpeechRecognized.GetInvocationList().Length)+(RecognizeCompleted==null?0:RecognizeCompleted.GetInvocationList().Length);}}
    public void LoadGrammar(object g){grammar=g!=null;}
    public void SetInputToWaveStream(System.IO.Stream s){input=grammar && s.CanRead && s.Position==0;}
    public void RecognizeAsync(LocalFixtureMode mode){
        if(!grammar||!input||mode!=LocalFixtureMode.Multiple||++Started!=1)throw new Exception("not one initialized stream");
        if(Behavior==1)return;
        if(Behavior==2){RecognizeCompleted(this,new LocalFixtureEnd(false,new InvalidOperationException("fixture"),false));return;}
        if(Behavior==3){RecognizeCompleted(this,new LocalFixtureEnd(false,null,false));return;}
        SpeechRecognized(this,new LocalFixtureWord{Result=new LocalFixtureResult{Text="first phrase"}});
        SpeechRecognized(this,new LocalFixtureWord{Result=new LocalFixtureResult{Text="second phrase"}});
        RecognizeCompleted(this,new LocalFixtureEnd(true,null,false));
    }
    public void RecognizeAsyncCancel(){Stopped++;RecognizeCompleted(this,new LocalFixtureEnd(false,null,true));}
}
internal static class LocalRecognitionTests {
    internal static bool Run(){
        using(var wav=new System.IO.MemoryStream(new byte[64])){
            var one=new LocalFixtureEngine();
            if(LocalRecognition.Read(one,wav,new object(),LocalFixtureMode.Multiple,System.Threading.CancellationToken.None,1000).Result!="first phrase second phrase" || one.Started!=1 || one.Stopped!=0 || one.Listeners!=0)return false;
            foreach(int behavior in new[]{2,3}){
                var fail=new LocalFixtureEngine{Behavior=behavior};
                try{LocalRecognition.Read(fail,wav,new object(),LocalFixtureMode.Multiple,System.Threading.CancellationToken.None,1000).Wait();return false;}
                catch(AggregateException){if(fail.Started!=1||fail.Listeners!=0)return false;}
            }
            var timeout=new LocalFixtureEngine{Behavior=1};
            try{LocalRecognition.Read(timeout,wav,new object(),LocalFixtureMode.Multiple,System.Threading.CancellationToken.None,25).Wait();return false;}
            catch(AggregateException){if(timeout.Started!=1||timeout.Stopped!=1||timeout.Listeners!=0)return false;}
            using(var canceled=new System.Threading.CancellationTokenSource()){
                var stopped=new LocalFixtureEngine{Behavior=1};
                var job=LocalRecognition.Read(stopped,wav,new object(),LocalFixtureMode.Multiple,canceled.Token,1000);
                canceled.Cancel();
                try{job.Wait();return false;}
                catch(AggregateException){if(!job.IsCanceled||stopped.Started!=1||stopped.Stopped!=1||stopped.Listeners!=0)return false;}
            }
            return true;
        }
    }
}
partial class Speech {
    internal static bool CheckLocalCaptureCleanup(){
        var sample=new Speech();
        var bytes=new byte[]{1,2,3,4};
        sample.pcm.Write(bytes,0,bytes.Length);sample.queue.Add(bytes);
        var capture=new TaskCompletionSource<bool>();capture.SetException(new System.IO.IOException("synthetic capture fault"));
        try{sample.LocalOnly(capture.Task).Wait();return false;}
        catch(AggregateException){
            return Array.TrueForAll(sample.pcm.GetBuffer(),b=>b==0)&&Array.TrueForAll(bytes,b=>b==0)&&sample.queue.Count==0&&!sample.Fallback&&sample.Transcript.Length==0;
        }
    }
}

partial class Speech {
    internal static bool LongHoldTest(){
        var sample=new Speech();
        sample.keepQueue=false;
        for(int i=0;i<9100;i++)sample.Accept(new byte[640]);
        if(sample.Stop.WaitOne(0) || sample.pcm.Length!=5824000)return false;
        var bytes=sample.pcm.GetBuffer();
        int first=ChunkSize(bytes,0,5824000);
        if(first!=5756800 || first+ChunkSize(bytes,first,5824000-first)!=5824000)return false;
        if(!Target.SingleLine(new string('x',10000)))return false;
        var late=new Speech();
        using(var timeout=new CancellationTokenSource(7000)){
            var stream=new FakeStream{pause=true,resume=late.EndInput,delay=1100};
            late.Natural=true;
            if(late.Receive(stream,timeout.Token).Result!="Hello world!")return false;
        }
        var stale=new Speech();
        using(var timeout=new CancellationTokenSource(6000)){
            var stream=new FakeStream{pause=true,resume=stale.EndInput,delay=5000,
                afterFirst=()=>stale.Accept(new byte[]{0,32})};
            try{stale.Receive(stream,timeout.Token).GetAwaiter().GetResult();return false;}
            catch(System.IO.IOException){}
        }
        return true;
    }
}


partial class Speech {
    internal static bool TestVoiceModes(){
        var natural=new Speech{Natural=true,Terms=VoiceControl.Terms("Luma\r\nluma\n कोशी ")};
        string json=natural.SetupJson();
        if(natural.Terms.Length!=2 || !json.Contains("VERBATIM") || !json.Contains("customVocabulary"))return false;
        using(var timeout=new CancellationTokenSource(9000)){
            var stream=new FakeStream();
            stream.Turns("yes","yes","फिर से।","[SILENCE]","Go.");
            natural.EndInput();
            if(natural.Receive(stream,timeout.Token).Result!="yes yes फिर से। Go.")return false;
            var smart=new Speech();
            if(!smart.SetupJson().Contains("SMART") || smart.SetupJson().Contains("customVocabulary"))return false;
            stream.Turns("meet at five","Meet at six.","Meet at six.");
            smart.EndInput();
            if(smart.Receive(stream,timeout.Token).Result!="Meet at six." || smart.BeforeRewrite!="meet at five")return false;
            var delayed=new Speech{Natural=true};
            delayed.Accept(new byte[]{0,32});
            for(int i=0;i<32;i++)delayed.Accept(new byte[640]);
            delayed.Accept(new byte[]{0,32});
            if(!delayed.Pending(2))return false;
            stream.Turns("first","second");
            delayed.EndInput();
            return delayed.Receive(stream,timeout.Token).Result=="first second" && !delayed.Pending(2);
        }
    }
}
