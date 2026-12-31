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
    public Action resume;
    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer,CancellationToken ct){
        if(events.Count==0)return Task.Delay(-1,ct).ContinueWith<WebSocketReceiveResult>(t=>{throw new OperationCanceledException();});
        string msg=events.Dequeue();
        if(pause && events.Count==3){resume();msg=msg.Replace("false","true");}
        if(pause && events.Count==0){resume();msg=msg.Replace("Hello world!","world!");}
        byte[] data=Encoding.UTF8.GetBytes(msg);
        Array.Copy(data,0,buffer.Array,buffer.Offset,data.Length);
        return Task.FromResult(new WebSocketReceiveResult(data.Length,WebSocketMessageType.Text,true));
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
        if(Indicator.BottomCenter(left)!=new System.Drawing.Point(-1010,1030))return false;
        if(Notice.VisibilityAt(0)!=0 || Notice.VisibilityAt(400)!=1 || Notice.VisibilityAt(3750)!=0)return false;
        using(var image=new System.Drawing.Bitmap(100,28))using(var g=System.Drawing.Graphics.FromImage(image)){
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

partial class VoiceControl {
    // Drive actual shortcut lifecycle without opening a microphone or network.
    bool TestOverlap(){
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
