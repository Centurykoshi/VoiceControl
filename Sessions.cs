using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

// A shortcut press owns its own microphone, destination snapshot and ordered output slot.
sealed class Take {
    public readonly Speech audio=new Speech();
    public readonly TaskCompletionSource<bool> done=new TaskCompletionSource<bool>();
    public Task capture;
    public Task<Target> destination;
    public Target target;
    public string key,result="",prefix="";
    public Target recent;
    public bool quickResume;
    public volatile bool started;
    public bool panel,mirror,live,inserted,mouse,toggle,idleStop;
    public Rectangle area;
    public IntPtr window;
    public Take previous;
    public bool Continues(Take prior){
        return prior!=null && prior.window==window && prior.inserted &&
            (panel ? prior.panel : target!=null && target.SameAs(prior.target));
    }
    public async Task WaitForTurn(){
        if(previous!=null)await previous.done.Task;
    }
}

partial class VoiceControl {
    Func<Task> fakeCapture;
    Func<Take,Task<string>> fakeResult;
    readonly List<Take> pending=new List<Take>();
    Take current {get{return pending.Count==0?null:pending[pending.Count-1];}}
    void RemoveTake(Take t){
        pending.Remove(t);
        if(current==null && mouseButton==0 && mouseHook!=IntPtr.Zero){
            UnhookWindowsHookEx(mouseHook);mouseHook=IntPtr.Zero;
        }
    }
    Take pressed;
    string recovered="",deferredNotice="";
    Rectangle deferredArea;
    readonly System.Diagnostics.Stopwatch sinceOutput=new System.Diagnostics.Stopwatch();
    Target lastTarget;
    bool lastPanel;
    // Store just the editor identity between holds. Never retain a microphone session.
    void BreakPhrase(){lastTarget=null;lastPanel=false;sinceOutput.Reset();}
    Task micClosed=Task.FromResult(true);
    string beforeRewrite="";
    void BeginSession(IntPtr win){
        if(pressed!=null || quitting || recordingKeys || editingFocus)return;
        bool local=win==Handle;
        // Never open the microphone for dictation into our API credential field.
        if(local && CredentialEntryActive)return;
        if(local && !ValidKey(trialKey)){status.Text="Enter a valid Gemini API key.";return;}
        if(!local && key=="")return;
        var take=new Take{panel=local,window=win,key=local?trialKey:key,live=local?live.enabledLive:liveSaved,
            mirror=local || (Visible && WindowState!=FormWindowState.Minimized),
            area=Screen.FromHandle(win).WorkingArea,previous=current};
        take.audio.Natural=naturalVoice;
        take.audio.Options=audioPrefs;
        if(current==null && !local)take.recent=lastTarget;
        if(current==null && sinceOutput.IsRunning && sinceOutput.ElapsedMilliseconds<1800){
            if(local && lastPanel)take.prefix=page.Text;
            take.quickResume=true;
        }
        // Wait only for waveInClose, never for the previous network response.
        take.capture=fakeCapture!=null?fakeCapture():take.audio.CaptureAfter(micClosed);
        micClosed=take.capture;
        if(!local){
            var cursor=Target.Pointer();
            var settings=profiles;
            var deadline=System.Diagnostics.Stopwatch.StartNew();
            var cancel=take.audio.Cancel.Token;
            take.destination=Task.Run(()=>Target.Resolve(win,cursor,settings,
                ()=>cancel.IsCancellationRequested || take.audio.Touched || deadline.ElapsedMilliseconds>=2350,
                ()=>take.started));
        }
        pressed=take;pending.Add(take);
        if(!local && mouseHook==IntPtr.Zero && mouseCallback!=null)
            mouseHook=SetWindowsHookEx(14,mouseCallback,GetModuleHandle(null),0);
        notice.Dismiss();
        status.Text="Audio goes to Google. Esc cancels dictation.";
        timer.Start();
    }
    void FinishIfSilent(long now){
        var take=pressed;
        if(take==null || !take.started || take.audio.Stop.WaitOne(0) || !take.audio.SilentAt(now))return;
        // Follow a normal release, including closing the microphone and
        // committing the final phrase. Keep physical shortcut state until key-up.
        take.idleStop=true;
        Release(clock.ElapsedMilliseconds,false);
        status.Text="Microphone off after 30 seconds of silence.";
    }
    void TickSession(){
        if(pressed!=null)FinishIfSilent(pressed.audio.CaptureMilliseconds);
        if(pressed!=null && !pressed.started && clock.ElapsedMilliseconds>=175)StartProcessing(pressed);
        var t=current;
        if(t==null || !t.started)return;
        var audio=t.audio;
        audio.ResumeDraft();
        if(t.mirror && !audio.Cancel.IsCancellationRequested && audio.Transcript.Length>0){
            string prefix=t.prefix;
            if(t.panel && t.previous!=null && t.previous.panel)
                prefix=t.previous.result.Length>0?t.previous.result:LiveWriter.Append(t.previous.prefix,t.previous.audio.Transcript);
            page.Text=LiveWriter.Append(prefix,audio.Transcript);
        }
        page.finishing=audio.Stop.WaitOne(0);
        if(!page.finishing)page.elapsedSeconds=(int)clock.Elapsed.TotalSeconds;
        int input=page.finishing?0:audio.Peak;
        badge.level+=(int)Math.Round((input-badge.level)*(input>badge.level?.38:.15));
        if(input==0 && badge.level<8)badge.level=0;
        double power=Speech.Meter(badge.level);
        page.energy+=(power>page.energy?.38:.20)*(power-page.energy);
        bool blocked=audio.Touched || (audio.Writer!=null && audio.Writer.Blocked);
        bool onRelease=!t.live || audio.Fallback || (t.target!=null && (t.target.FinalOnly || t.target.DeferDraft));
        page.mode=blocked?"Recording":audio.Reconnecting?"Reconnecting":onRelease?(t.toggle?"On stop":"On release"):audio.Transcript.Length>0?"Live typing":"Listening";
        badge.state=page.finishing?"Finishing…":page.mode;
    }
    void Release(long elapsed,bool keyboard=true){
        var t=pressed;EndPress();
        if(t==null)return;
        t.audio.Stop.Set();
        if(t.toggle)status.Text="Finishing dictation...";
        if(t.started)return;
        if(elapsed<175){
            t.audio.Cancel.Cancel();
            RemoveTake(t);Cleanup(t.audio,t.capture);
            t.done.TrySetResult(false);
            if(current==null){timer.Stop();page.recording=false;badge.Fade();}
            if(keyboard && heldKey==20){keybd_event(20,0,0,UIntPtr.Zero);keybd_event(20,0,2,UIntPtr.Zero);}
        }else StartProcessing(t);
    }
    // Stop only the still-held own-panel take; previous external results are independent.
    void CancelPanelForCredential(){
        var t=pressed;
        if(t==null || !t.panel)return;
        EndPress();
        t.audio.Cancel.Cancel();t.audio.Stop.Set();
        if(!t.started){RemoveTake(t);Cleanup(t.audio,t.capture);t.done.TrySetResult(false);}
        if(lastPanel)BreakPhrase();
        if(current==null || current==t){page.recording=false;page.finishing=false;}
        if(current==null)timer.Stop();
        status.Text="Dictation stopped while editing your API key.";
    }
    void Abort(){
        BreakPhrase();EndPress();deferredNotice="";
        foreach(var t in pending.ToArray()){
            t.audio.Cancel.Cancel();t.audio.Stop.Set();
            if(!t.started){RemoveTake(t);Cleanup(t.audio,t.capture);t.done.TrySetResult(false);}
        }
        if(current==null)timer.Stop();
        page.recording=false;badge.Fade();
    }
    void RecoverDraft(Take t){
        if(t.audio.Cancel.IsCancellationRequested || (!t.panel && (t.target==null || t.target.Password)))return;
        if(!String.IsNullOrWhiteSpace(t.audio.Transcript))recovered=t.audio.Transcript;
    }
    void Report(Take t,string text){
        if(quitting || IsDisposed || t.audio.Cancel.IsCancellationRequested)return;
        if(t!=current && current!=null){
            if(!t.panel){deferredNotice="Previous dictation: "+text;deferredArea=t.area;}
            return;
        }
        status.Text=text;
        if(!t.panel)notice.Slide(text,t.area);
    }
    async Task<string> Transcribe(Take t){
        if(!t.panel){
            if(await Task.WhenAny(t.destination,Task.Delay(2550))!=t.destination || t.destination.Result==null){
                t.audio.Stop.Set();
                throw new IOException("No clear target. Click a text field and try again.");
            }
            t.target=t.destination.Result;
            if(t.target.ReviewOnly)status.Text="Multiple fields. Transcript only.";
            if(t.target.HighlightMs>0 && !t.target.Highlight.IsEmpty &&
               Target.GetForegroundWindow()==t.window && !t.audio.Cancel.IsCancellationRequested){
                try{new FocusFrame(t.target.Highlight,t.target.HighlightMs).Show();}catch{}
            }
            if(t.target.Password){
                t.mirror=false;t.key=null;
                status.Text="Local Windows dictation. Finish to insert.";
                return await Task.Run(()=>t.audio.LocalOnly(t.capture));
            }
        }
        t.audio.Cancel.Token.ThrowIfCancellationRequested();
        return await Task.Run(()=>t.audio.Run(t.key,t.capture,t.live));
    }
    async void StartProcessing(Take t){
        t.started=true;
        var session=t.audio;
        LiveWriter finalWriter=null;
        if(t.mirror){
            if(t.prefix.Length==0 && (!t.panel || t.previous==null || !t.previous.panel))page.Text="";
            page.recording=true;page.energy=0;page.finishing=false;page.elapsedSeconds=0;page.mode="Listening";
        }
        if(t.toggle && tray.Visible)tray.Text="Recording - press again to finish";
        if(!t.panel){badge.state="Listening";badge.Rise(t.area);}else badge.Fade();
        // Run recognition concurrently. Only the oldest unresolved take may type.
        var resultTask=fakeResult!=null?fakeResult(t):Transcribe(t);
        await t.WaitForTurn();
        try{
            if(!t.panel && !session.Cancel.IsCancellationRequested){
                if(t.target==null)await Task.WhenAny(t.destination,resultTask);
                if(t.destination.Status==TaskStatus.RanToCompletion)t.target=t.destination.Result;
                var target=t.target;
                if(target!=null && !target.ReviewOnly){
                    var writer=new LiveWriter((old,text)=>!session.Touched && !session.Cancel.IsCancellationRequested &&
                        target.Insert(old,text,session.Cancel.Token,()=>session.Touched)){
                        StabilizeDrafts=true,SpaceAtCaret=()=>!target.Password &&
                            (t.Continues(t.previous)?target.NeedsSeparator(true):target.SameAs(t.recent) && target.NeedsSeparator(t.quickResume))};
                    if(target.FinalOnly || target.DeferDraft)finalWriter=writer;
                    else session.Attach(writer);
                }
            }
            string result=await resultTask;
            if(!session.Cancel.IsCancellationRequested && (t.target==null || !t.target.Password)){
                if(session.Unpolished!=null)beforeRewrite=session.Unpolished;
                else if(session.BeforeRewrite.Length>0)beforeRewrite=session.BeforeRewrite;
                if(session.Fallback && result!=null && result.Length<session.Transcript.Length)
                    beforeRewrite=session.Transcript;
            }
            if(session.Cancel.IsCancellationRequested)return;
            if(String.IsNullOrWhiteSpace(result)){
                Report(t,t.idleStop?"Microphone off after 30 seconds of silence.":session.Quiet?"Very low input. Check the default microphone and its level in Windows Sound settings.":"No speech recognized. Check your microphone and try again.");
                return;
            }
            if(t.panel)result=LiveWriter.Append(t.Continues(t.previous)?t.previous.result:t.prefix,result);
            if(t.panel)t.result=result;
            if(t.mirror && (t==current || !current.started || current.audio.Transcript.Length==0))page.Text=result;
            if(session.Partial)Report(t,"Connection lost. Kept the last available words. Check the ending.");
            if(session.EchoFallback)Report(t,"Echo cancellation unavailable. Used the Windows default input.");
            if(t.panel){t.inserted=true;return;}
            if(t.target!=null && t.target.ReviewOnly){
                recovered=result;
                if(current==t)page.Text=result;
                Report(t,"Multiple fields. Review the transcript from the tray.");
                return;
            }
            var output=finalWriter ?? session.Writer;
            t.inserted=await Task.Run(()=>{
                if(session.Cancel.IsCancellationRequested || output==null || session.Touched)return false;
                if(t.target.FinalOnly)return output.Update(result);
                Func<bool> safe=()=>!session.Touched && !t.target.Uncertain && Target.GetForegroundWindow()==t.window;
                if(output.Finish(result,safe,session.Cancel.Token))return true;
                // An editor may reject a punctuation rewrite but still accept the remaining speech.
                return session.Unpolished!=null && output.Finish(session.Unpolished,safe,session.Cancel.Token);
            });
            if(!t.inserted && !session.Cancel.IsCancellationRequested){
                if(t.target!=null && t.target.Password)Report(t,"Password not inserted. Check the focused field.");
                else{
                    recovered=result;
                    if(current==t)page.Text=result;
                    Report(t,session.Touched || t.window!=Target.GetForegroundWindow() ?
                        "Editing or focus changed. Transcript saved in the tray." :
                        "Could not verify the insertion point. Transcript saved in the tray.");
                }
            }
        }catch(OperationCanceledException){RecoverDraft(t);Report(t,t.target!=null && t.target.Password?"Local Windows dictation timed out.":"Gemini timed out.");}
        catch(IOException e){RecoverDraft(t);Report(t,e.Message);}
        catch{RecoverDraft(t);Report(t,"Could not transcribe. Check the connection and Gemini key.");}
        finally{
            if(t.target!=null && t.target.Password){
                session.Transcript="";BreakPhrase();
            }else if(t.inserted && !session.Cancel.IsCancellationRequested){
                lastPanel=t.panel;lastTarget=t.target;sinceOutput.Restart();
            }
            if(pressed==t)EndPress();
            if(t.idleStop && t.inserted && current==t)Report(t,"Microphone off after 30 seconds of silence.");
            else if(t.toggle && t.inserted && current==t && !session.Partial && !session.EchoFallback)status.Text="Dictation complete.";
            RemoveTake(t);
            if(current==null && !quitting && deferredNotice.Length>0){
                notice.Slide(deferredNotice,deferredArea);deferredNotice="";
            }
            if(current==null && !quitting){timer.Stop();page.recording=false;badge.Fade();}
            session.Stop.Set();Cleanup(session,t.capture);
            t.key=null;t.previous=null;
            t.done.TrySetResult(t.inserted);
        }
    }
}

