using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Text;
using System.Net.Http;
using System.Net.WebSockets;
using System.Web.Script.Serialization;
using System.Collections.Generic;

class Mic : IDisposable {
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    struct Format {public ushort code,channels; public int rate,bytes; public ushort align,bits,extra;}
    [DllImport("winmm")] static extern int waveInOpen(out IntPtr h,int id,ref Format f,IntPtr cb,IntPtr ctx,int flags);
    [DllImport("winmm")] static extern int waveInPrepareHeader(IntPtr h,IntPtr p,int n);
    [DllImport("winmm")] static extern int waveInAddBuffer(IntPtr h,IntPtr p,int n);
    [DllImport("winmm")] static extern int waveInUnprepareHeader(IntPtr h,IntPtr p,int n);
    [DllImport("winmm")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm")] static extern int waveInClose(IntPtr h);
    IntPtr handle;
    readonly List<IntPtr> buffers=new List<IntPtr>();
    const int Header=48, Size=640;
    static void Check(int r){if(r!=0)throw new IOException("Microphone unavailable. Check Windows microphone access.");}
    public void Record(ManualResetEvent stop, Action<byte[]> emit,int device){
        Format f=new Format{code=1,channels=1,rate=16000,bytes=32000,align=2,bits=16};
        Check(waveInOpen(out handle,device,ref f,IntPtr.Zero,IntPtr.Zero,0));
        for(int i=0;i<32;i++){
            IntPtr p=Marshal.AllocHGlobal(Header+Size);
            buffers.Add(p);
            Marshal.Copy(new byte[Header],0,p,Header);
            Marshal.WriteIntPtr(p,p+Header);
            Marshal.WriteInt32(p,8,Size);
            Check(waveInPrepareHeader(handle,p,Header));
            Check(waveInAddBuffer(handle,p,Header));
        }
        if(stop.WaitOne(0))return;
        Check(waveInStart(handle));
        int index=0;
        while(true){
            bool done=stop.WaitOne(10);
            if(done)Check(waveInReset(handle));
            for(int i=0;i<buffers.Count;i++){
                IntPtr p=buffers[index];
                if((Marshal.ReadInt32(p,24)&1)==0)break;
                int n=Marshal.ReadInt32(p,12);
                if(n>0 && n<=Size){
                    var b=new byte[n]; Marshal.Copy(p+Header,b,0,n); emit(b);
                }
                if(!done)Check(waveInAddBuffer(handle,p,Header));
                index=(index+1)%buffers.Count;
            }
            if(done)return;
        }
    }
    public void Dispose(){
        if(handle==IntPtr.Zero)return;
        waveInReset(handle);
        foreach(var p in buffers)if(waveInUnprepareHeader(handle,p,Header)==0)Marshal.FreeHGlobal(p);
        waveInClose(handle);handle=IntPtr.Zero;
    }
}

// Smooth, bounded gain for quiet microphones. Never change the system input volume.
sealed class VoiceLevel {
    double gain=1, floor=35;
    public bool Boost=true;
    volatile int quietFrames;
    public bool Resumed;
    int hangover;
    public bool Active;
    public int Settle {get{return quietFrames>24?600:1250;}}
    public int Highest;
    public int Process(byte[] frame){
        int peak=0;
        for(int i=0;i+1<frame.Length;i+=2)peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(frame,i)));
        Highest=Math.Max(Highest,peak);
        // Estimate noise from low-energy frames and follow changes slowly.
        floor+= (Math.Min(peak,550)-floor)*(peak<floor?.14:.009);
        // Hysteresis keeps quiet syllables after a louder word while ignoring steady noise.
        bool strong=peak>=Math.Max(70,Math.Min(700,floor*2.1));
        if(strong)hangover=10;
        else if(hangover>0)hangover--;
        Active=strong || (hangover>0 && peak>=Math.Max(45,floor*1.25));
        Resumed=Active && quietFrames>=25;
        quietFrames=Active?0:Math.Min(1000,quietFrames+1);
        double target=!Active?1:Math.Min(4,6500.0/peak);
        gain=Math.Max(1,gain+(Math.Max(1,target)-gain)*(target<gain?.38:.13));
        double safe=peak==0?1:Math.Max(1,Math.Min(gain,30000.0/peak));
        if(Boost && safe>1){
            for(int i=0;i+1<frame.Length;i+=2){
                int sample=(int)Math.Round(BitConverter.ToInt16(frame,i)*safe);
                frame[i]=(byte)sample;frame[i+1]=(byte)(sample>>8);
            }
        }
        return peak;
    }
}

partial class Speech {
    readonly VoiceLevel volume=new VoiceLevel();
    public static double Meter(int peak){
        return Math.Sqrt(Math.Max(0,Math.Min(1,(peak-85)/4000.0)));
    }
    public bool Quiet {get{return volume.Highest<90;}}
    public readonly ManualResetEvent Stop=new ManualResetEvent(false);
    public readonly CancellationTokenSource Cancel=new CancellationTokenSource();
    readonly BlockingCollection<byte[]> queue=new BlockingCollection<byte[]>(900);
    readonly MemoryStream pcm=new MemoryStream();
    public volatile int Peak;
    public volatile bool Fallback,Writing,Reconnecting;
    bool connected;
    volatile bool overflow,cleanBoundary;
    volatile int boundaryActivity=-1;
    string prefix="";
    byte[] pendingPacket;
    volatile bool waitingForModifiers;
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(90)};
    const string Host="generativelanguage.googleapis.com";
    public async Task CaptureAfter(Task closed){
        try{await closed.ConfigureAwait(false);}catch{ /* previous owner reports its own error */ }
        if(!Stop.WaitOne(0))await Capture().ConfigureAwait(false);
        else queue.CompleteAdding();
    }
    // Use the capture clock, independent of network delays and draft callbacks.
    readonly System.Diagnostics.Stopwatch silenceClock=System.Diagnostics.Stopwatch.StartNew();
    long lastVoice;
    bool previousVoice;
    internal long CaptureMilliseconds { get {return silenceClock.ElapsedMilliseconds;} }
    internal void NoteActivity(bool active,long now){
        // Each buffer is 20 ms. Ignore isolated clicks.
        if(active && previousVoice)Interlocked.Exchange(ref lastVoice,now);
        previousVoice=active;
    }
    internal bool SilentAt(long now){
        return now-Interlocked.Read(ref lastVoice)>=30000;
    }
    volatile int activity;
    volatile int lastConfirmed, resumeWatermark;
    // A late final delivered just after speech restarts may cover only
    // the previous burst. Require another update or reconcile from audio.
    internal string BeforeRewrite="";
    internal bool Pending(int confirmedAt){
        return activity!=confirmedAt || resumeWatermark>0;
    }
    volatile bool keepQueue=true;
    void Accept(byte[] frame){
        Peak=volume.Process(frame);
        NoteActivity(volume.Active,CaptureMilliseconds);
        pcm.Write(frame,0,frame.Length);
        Spill();
        if(volume.Active){
            if(volume.Resumed && activity>lastConfirmed)resumeWatermark=activity;
            activity++;
        }
        if(keepQueue && !queue.TryAdd(frame)){overflow=true;keepQueue=false;}
    }
    Task Capture(){
        return Task.Run(delegate{
            try{
                RecordInput();
            } finally {queue.CompleteAdding();}
        });
    }
    static Task Send(ClientWebSocket ws,string data,CancellationToken ct){
        return ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(data)),WebSocketMessageType.Text,true,ct);
    }
    static async Task<Dictionary<string,object>> Read(WebSocket ws,CancellationToken ct){
        byte[] b=new byte[4096];
        using(var s=new MemoryStream()){
            while(true){
                var r=await ws.ReceiveAsync(new ArraySegment<byte>(b),ct).ConfigureAwait(false);
                if(r.MessageType==WebSocketMessageType.Close || s.Length>262144)throw new WebSocketException();
                s.Write(b,0,r.Count);
                if(r.EndOfMessage)break;
            }
            var msg=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(s.ToArray()));
            if(msg.ContainsKey("error"))throw new WebSocketException();
            return msg;
        }
    }
    readonly TaskCompletionSource<bool> released=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    internal void EndInput(){released.TrySetResult(true);}
    public volatile LiveWriter Writer;
    public volatile string Transcript="";
    public volatile bool Touched;
    readonly object gate=new object();
    Task edits=Task.FromResult(true);
    bool busy;
    string latest,prior;
    bool latestConfirmed;
    bool draftsClosed;
    // While a previous hold owns the editor, retain the two most recent
    // observations so browser stability checks still have real evidence.
    public void Attach(LiveWriter writer){
        lock(gate){
            Writer=writer;
            if(!draftsClosed && latest!=null)ScheduleDraft();
        }
    }
    Task CloseDrafts(){
        lock(gate){draftsClosed=true;return edits;}
    }
    // Windows accessibility calls may block. Keep receiving speech and retain
    // only the newest pending snapshot while the editor applies an older one.
    public void Publish(string text,CancellationToken ct,bool confirmed=false){
        if(ct.IsCancellationRequested || String.IsNullOrWhiteSpace(text))return;
        lock(gate){
            if(draftsClosed || Cancel.IsCancellationRequested)return;
            prior=Transcript;
            Transcript=latest=text;
            latestConfirmed=confirmed;
            if(Writer!=null)ScheduleDraft();
        }
    }
    // Caller owns gate. No UI Automation work happens under this lock.
    void ScheduleDraft(){
        if(busy)return;
        busy=true;
        edits=Task.Run(delegate{
            while(true){
                string next,before;
                bool confirmed;
                lock(gate){
                    next=latest;before=prior;confirmed=latestConfirmed;latest=null;
                    if(next==null || Cancel.IsCancellationRequested){busy=false;return;}
                }
                try{
                    if(Touched)Writer.Pause();
                    if(Target.ModifiersDown()){
                        lock(gate){
                            if(latest==null){latest=next;prior=before;latestConfirmed=confirmed;}
                            waitingForModifiers=true;busy=false;
                        }
                        return;
                    }
                    waitingForModifiers=false;
                    Writing=confirmed?Writer.Update(next):Writer.Draft(next,before);
                }catch{Writer.Pause();}
            }
        });
    }
    internal Task FlushEdits(){lock(gate)return edits;}
    internal void ResumeDraft(){
        if(!waitingForModifiers || Target.ModifiersDown())return;
        lock(gate){
            if(!draftsClosed && latest!=null && Writer!=null)ScheduleDraft();
        }
    }
    internal async Task<string> Receive(WebSocket ws,CancellationToken ct){
        string result="",lastFinal="";
        bool interim=false,completedTurn=false;
        int confirmedAt=0;
        using(var drain=CancellationTokenSource.CreateLinkedTokenSource(ct))
        while(true){
            // A delayed turn boundary may refer to speech BEFORE a pause.
            // Keep one outstanding read until the final transcript settles.
            var read=Read(ws,drain.Token);
            if(result.Length>0 && !interim){
                if(!released.Task.IsCompleted)await Task.WhenAny(read,released.Task).ConfigureAwait(false);
                if(released.Task.IsCompleted && !read.IsCompleted){
                    // A boundary from an earlier pause cannot confirm later audio.
                    bool pendingAudio=Pending(confirmedAt);
                    int settle=pendingAudio?4000:completedTurn?Math.Max(950,volume.Settle):1800;
                    if(await Task.WhenAny(read,Task.Delay(settle,ct)).ConfigureAwait(false)!=read){
                        drain.Cancel();ws.Abort();
                        try{await read.ConfigureAwait(false);}catch{}
                        ct.ThrowIfCancellationRequested();
                        if(pendingAudio)throw new IOException("Unconfirmed audio after the last transcript.");
                        return result.Trim();
                    }
                }
            }
            Dictionary<string,object> msg;
            try{msg=await read.ConfigureAwait(false);}
            catch(WebSocketException){
                if(released.Task.IsCompleted && !interim && result.Length>0 && !Pending(confirmedAt) && ws.State==WebSocketState.CloseReceived)return result.Trim();
                throw;
            }
            if(msg.ContainsKey("goAway") && !msg.ContainsKey("serverContent"))throw new WebSocketException();
            if(!msg.ContainsKey("serverContent"))continue;
            dynamic c=msg["serverContent"];
            if(c.ContainsKey("inputTranscription") && c["inputTranscription"].ContainsKey("text")){
                string t=c["inputTranscription"]["text"];
                if(!String.IsNullOrWhiteSpace(t) && t.Trim()!="[SILENCE]"){
                    t=t.Trim();
                    // A replayed SMART snapshot cannot acknowledge a newer draft.
                    if(!Natural && t==lastFinal && (interim || Pending(confirmedAt)))continue;
                    cleanBoundary=false;
                    interim=false;completedTurn=false;
                    int watermark=resumeWatermark;
                    if(watermark>0 && lastConfirmed<watermark){
                        confirmedAt=watermark;
                        lastConfirmed=watermark;
                    }else{
                        confirmedAt=activity;
                        lastConfirmed=confirmedAt;
                        if(watermark>0 && resumeWatermark==watermark)resumeWatermark=0;
                    }
                    if(!Natural && result.Length>0 && !t.StartsWith(result,StringComparison.OrdinalIgnoreCase))BeforeRewrite=result;
                    lastFinal=t;
                    result=Natural?LiveWriter.Append(result,t):t;
                    Publish(LiveWriter.Append(prefix,result),ct,true);
                }
            }else if(c.ContainsKey("interimInputTranscription") && c["interimInputTranscription"].ContainsKey("text")){
                string t=c["interimInputTranscription"]["text"];
                if(!String.IsNullOrWhiteSpace(t) && t.Trim()!="[SILENCE]"){
                    cleanBoundary=false;interim=true;
                    Publish(LiveWriter.Append(prefix,Natural?LiveWriter.Append(result,t.Trim()):LiveWriter.Join(result,t)),ct);
                }
            }
            if((c.ContainsKey("turnComplete") && c["turnComplete"]) || (c.ContainsKey("generationComplete") && c["generationComplete"])){
                completedTurn=true;
                // A model turn may end at a pause. Only ending the audio stream ends dictation.
                boundaryActivity=confirmedAt;
                cleanBoundary=!interim && result.Length>0 && !Pending(confirmedAt);
            }
        }
    }
    // Batch only frames already captured during connection setup or a slow send.
    // The first available frame never waits for another microphone callback.
    internal static IEnumerable<byte[]> Packets(BlockingCollection<byte[]> frames,CancellationToken ct){
        foreach(var first in frames.GetConsumingEnumerable(ct)){
            byte[] next;
            if(!frames.TryTake(out next)){yield return first;continue;}
            using(var packet=new MemoryStream(3200)){
                packet.Write(first,0,first.Length);
                int count=1;
                do{
                    packet.Write(next,0,next.Length);
                    count++;
                }while(count<5 && frames.TryTake(out next));
                yield return packet.ToArray();
            }
        }
    }
    IEnumerable<byte[]> RemainingPackets(CancellationToken ct){
        if(pendingPacket!=null)yield return pendingPacket;
        foreach(var frame in Packets(queue,ct))yield return frame;
    }
    async Task<string> Live(string key){
        using(var ws=new ClientWebSocket())
        using(var time=CancellationTokenSource.CreateLinkedTokenSource(Cancel.Token)){
            time.CancelAfter(5000);
            ws.Options.SetRequestHeader("x-goog-api-key",key);
            var ct=time.Token;
            await ws.ConnectAsync(new Uri("wss://"+Host+"/ws/google.ai.generativelanguage.v1beta.GenerativeService.BidiGenerateContent"),ct);
            await Send(ws,SetupJson(),ct);
            if(!(await Read(ws,ct)).ContainsKey("setupComplete"))throw new WebSocketException();
            connected=true;Reconnecting=false;
            time.CancelAfter(Timeout.Infinite);
            cleanBoundary=false;
            var read=Receive(ws,ct);
            Exception sendError=null;
            try{
                foreach(byte[] frame in RemainingPackets(ct)){
                    if(overflow)throw new IOException("Live audio backlog exceeded.");
                    pendingPacket=frame;
                    if(read.IsCompleted) return await read;
                    time.CancelAfter(5000);
                    await Send(ws,@"{""realtimeInput"":{""audio"":{""mimeType"":""audio/pcm;rate=16000"",""data"":"""+Convert.ToBase64String(frame)+@"""}}}",ct);
                    pendingPacket=null;
                }
                // Finish short utterances without extending actual microphone capture.
                time.CancelAfter(10000);
                await Send(ws,@"{""realtimeInput"":{""audio"":{""mimeType"":""audio/pcm;rate=16000"",""data"":"""+Convert.ToBase64String(new byte[11520])+@"""}}}",ct);
                await Send(ws,@"{""realtimeInput"":{""audioStreamEnd"":true}}",ct);
                EndInput();
                return await read;
            }catch(Exception e){sendError=e;time.Cancel();ws.Abort();}
            try{await read;}catch{}
            throw sendError;
        }
    }
    internal static byte[] Wave(byte[] raw){
        using(var s=new MemoryStream())using(var w=new BinaryWriter(s)){
            w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(raw.Length+36);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);
            w.Write(16000);w.Write(32000);w.Write((short)2);w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));w.Write(raw.Length);w.Write(raw);return s.ToArray();
        }
    }
    // Keep individual fallback requests bounded. Prefer a quiet 200 ms
    // interval near the end of the chunk, without dropping any samples.
    internal static int ChunkSize(byte[] audio,int offset,int remaining){
        const int limit=180*32000;
        if(remaining<=limit)return remaining;
        int best=limit,min=int.MaxValue;
        for(int end=limit;end>=limit-15*32000;end-=3200){
            int energy=0;
            for(int i=offset+end-6400;i<offset+end;i+=2)
                energy+=Math.Abs((int)BitConverter.ToInt16(audio,i));
            if(energy<min){min=energy;best=end-3200;}
            if(min==0)break;
        }
        return best;
    }
    async Task<string> Flash(string key){
        string combined="";
        const int limit=180*32000;
        byte[] window=new byte[limit+2];
        int used=0;
        try{
            foreach(var block in Blocks()){
                int count=ReferenceEquals(block,pcm.GetBuffer())?(int)pcm.Length:block.Length;
                for(int offset=0;offset<count;){
                    Cancel.Token.ThrowIfCancellationRequested();
                    int n=Math.Min(count-offset,window.Length-used);
                    Buffer.BlockCopy(block,offset,window,used,n);
                    used+=n;offset+=n;
                    if(used<window.Length)continue;
                    int length=ChunkSize(window,0,used);
                    combined=await AddPart(key,combined,window,length).ConfigureAwait(false);
                    used-=length;
                    Buffer.BlockCopy(window,length,window,0,used);
                }
            }
            if(used>0)combined=await AddPart(key,combined,window,used).ConfigureAwait(false);
            return combined;
        }finally{Array.Clear(window,0,window.Length);}
    }
    async Task<string> AddPart(string key,string combined,byte[] window,int length){
        var raw=new byte[length];
        Buffer.BlockCopy(window,0,raw,0,length);
        try{
            string part=await FlashPart(key,raw).ConfigureAwait(false);
            if(part!="[SILENCE]")combined=LiveWriter.Append(combined,part);
            return combined;
        }finally{Array.Clear(raw,0,raw.Length);}
    }
    async Task<string> FlashPart(string key,byte[] raw){
        var json=new JavaScriptSerializer{MaxJsonLength=16000000};
        var payload=new {contents=new[]{new {parts=new object[]{
            new {text=Instructions()},
            new {inlineData=new {mimeType="audio/wav",data=Convert.ToBase64String(Wave(raw))}}}}}};
        using(var request=new HttpRequestMessage(HttpMethod.Post,"https://"+Host+"/v1beta/models/gemini-3.1-flash-lite:generateContent")){
            request.Headers.Add("x-goog-api-key",key);
            request.Content=new StringContent(json.Serialize(payload),Encoding.UTF8,"application/json");
            using(var r=await http.SendAsync(request,Cancel.Token)){
                if(!r.IsSuccessStatusCode)throw new IOException("Gemini returned "+(int)r.StatusCode+". Check key, quota and model access.");
                dynamic data=json.DeserializeObject(await r.Content.ReadAsStringAsync());
                return ((string)data["candidates"][0]["content"]["parts"][0]["text"]).Trim();
            }
        }
    }
    // Separate offline path. Never enter Live or Flash for a masked field.
    // Load the optional Windows component only when a masked control is focused.
    internal static System.Reflection.Assembly LocalSpeech(){
        return System.Reflection.Assembly.Load("System.Speech, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
    }
    internal async Task<string> LocalOnly(Task capture){
        byte[] wav=null;
        try{
            keepQueue=false;
            await capture.ConfigureAwait(false);
            Cancel.Token.ThrowIfCancellationRequested();
            if(pcm.Length<1600 || volume.Highest==0)return "";
            var lib=LocalSpeech();
            var type=lib.GetType("System.Speech.Recognition.SpeechRecognitionEngine",true);
            var grammar=lib.GetType("System.Speech.Recognition.DictationGrammar",true);
            var raw=pcm.ToArray();
            try{wav=Wave(raw);}finally{Array.Clear(raw,0,raw.Length);}
            using(var input=new MemoryStream(wav,false))
            using(var resource=(IDisposable)Activator.CreateInstance(type)){
                // A finite WAV is consumed by one multiple-recognition operation.
                // Calling Recognize again after EOF can throw even after valid speech.
                object multiple=Enum.Parse(lib.GetType("System.Speech.Recognition.RecognizeMode",true),"Multiple");
                return await LocalRecognition.Read(resource,input,Activator.CreateInstance(grammar),multiple,Cancel.Token,(int)(pcm.Length/32)+30000).ConfigureAwait(false);
            }
        }catch(OperationCanceledException){throw;}
        catch(Exception cause){throw new IOException("Local dictation unavailable. Check your Windows speech language pack.",cause);}
        finally{
            if(wav!=null)Array.Clear(wav,0,wav.Length);
            Array.Clear(pcm.GetBuffer(),0,(int)pcm.Length);
            byte[] frame;
            while(queue.TryTake(out frame))Array.Clear(frame,0,frame.Length);
        }
    }
    // Reuse a previous turn only if the connection broke during confirmed
    // silence. A missing acknowledgement requires full audio reconciliation.
    internal async Task<string> StreamWithRecovery(Func<Task<string>> connect){
        try{return await connect().ConfigureAwait(false);}
        catch(Exception){Cancel.Token.ThrowIfCancellationRequested();}
        bool uncertain=false;
        for(int retry=0;connected && retry<3 && !overflow && !Stop.WaitOne(0) && !queue.IsAddingCompleted;retry++){
            uncertain |= !cleanBoundary || boundaryActivity!=activity;
            prefix=Transcript;Reconnecting=true;
            try{
                await Task.Delay(120<<retry,Cancel.Token).ConfigureAwait(false);
                if(Stop.WaitOne(0))break;
                string tail=await connect().ConfigureAwait(false);
                if(!uncertain && !overflow && !String.IsNullOrWhiteSpace(tail))
                    return LiveWriter.Append(prefix,tail);
                break;
            }catch(Exception){Cancel.Token.ThrowIfCancellationRequested();}
            finally{Reconnecting=false;}
        }
        Fallback=true;return null;
    }
    public async Task<string> Run(string key,Task capture,bool live){
        ordinary=true;
        string text=null;
        if(live)text=await StreamWithRecovery(()=>Live(key));
        keepQueue=false;
        byte[] unused;
        while(queue.TryTake(out unused)){}
        await CloseDrafts();
        await capture;
        Cancel.Token.ThrowIfCancellationRequested();
        if(archived+pcm.Length==0)throw new IOException("No audio frames arrived. Check the Windows default microphone.");
        if(archived+pcm.Length<1600 || volume.Highest==0)return "";
        if(overflow){Fallback=true;text=null;}
        if(String.IsNullOrWhiteSpace(text)){
            try{text=await Flash(key);}
            catch(Exception ex){
                Cancel.Token.ThrowIfCancellationRequested();
                if(String.IsNullOrWhiteSpace(Transcript) || !(ex is IOException || ex is HttpRequestException || ex is TaskCanceledException))throw;
                Partial=true;
                text=Transcript;
            }
            if((String.IsNullOrWhiteSpace(text) || text=="[SILENCE]") && Transcript.Length>0)
                throw new IOException("No final transcript. Review the last draft in the tray.");
        }
        if(text=="[SILENCE]")return "";
        if(!Natural && !Partial && Options.Polish && !Touched && text!=null && text.Length>=12 && text.Length<=6000){
            var better=await Polish(key,text).ConfigureAwait(false);
            if(better!=text){Unpolished=text;text=better;}
        }
        return text;
    }
}





