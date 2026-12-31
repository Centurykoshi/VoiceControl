using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

// System.Speech is deliberately optional. Only the local password path loads it;
// use its finite stream events without adding a required runtime dependency.
internal static class LocalRecognition {
    sealed class Events {
        readonly object gate=new object();
        readonly List<string> words=new List<string>();
        readonly TaskCompletionSource<string> completion=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool complete;
        public Task<string> Completion {get{return completion.Task;}}
        public bool Completed {get{lock(gate)return complete;}}
        public void Recognized(object sender,EventArgs args){
            lock(gate){
                if(complete)return;
                try{
                    var result=args.GetType().GetProperty("Result").GetValue(args,null);
                    var text=(string)result.GetType().GetProperty("Text").GetValue(result,null);
                    if(!String.IsNullOrWhiteSpace(text))words.Add(text);
                }catch(Exception e){completion.TrySetException(e);}
            }
        }
        public void Finished(object sender,EventArgs args){
            lock(gate){
                if(complete)return;
                complete=true;
                try{
                    var result=(AsyncCompletedEventArgs)args;
                    if(result.Error!=null)completion.TrySetException(result.Error);
                    else if(result.Cancelled)completion.TrySetCanceled();
                    else if(!(bool)args.GetType().GetProperty("InputStreamEnded").GetValue(args,null))
                        completion.TrySetException(new IOException("Local recognition ended before the audio stream was consumed."));
                    else completion.TrySetResult(String.Join(" ",words));
                }catch(Exception e){completion.TrySetException(e);}
                finally{words.Clear();}
            }
        }
        public void Clear(){lock(gate){complete=true;words.Clear();}}
    }

    // Bind the exact runtime EventHandler<T>, not an EventArgs delegate whose
    // relaxed reflection variance differs across Framework implementations.
    static Delegate TypedHandler<T>(Events sink,bool end) where T:EventArgs {
        return new EventHandler<T>((sender,args)=>{if(end)sink.Finished(sender,args);else sink.Recognized(sender,args);});
    }
    static Delegate Handler(EventInfo info,Events sink,bool end){
        var factory=typeof(LocalRecognition).GetMethod("TypedHandler",BindingFlags.Static|BindingFlags.NonPublic);
        var type=info.EventHandlerType;
        if(!type.IsGenericType||type.GetGenericTypeDefinition()!=typeof(EventHandler<>))throw new NotSupportedException("Local speech event signature.");
        return (Delegate)factory.MakeGenericMethod(type.GetGenericArguments()[0]).Invoke(null,new object[]{sink,end});
    }

    internal static async Task<string> Read(object recognizer,Stream wave,object grammar,object multiple,CancellationToken cancel,int timeoutMs){
        cancel.ThrowIfCancellationRequested();
        var type=recognizer.GetType();
        var recognized=type.GetEvent("SpeechRecognized");
        var finished=type.GetEvent("RecognizeCompleted");
        var events=new Events();
        var onRecognized=Handler(recognized,events,false);
        var onFinished=Handler(finished,events,true);
        bool addedWord=false,addedEnd=false,running=false;
        dynamic engine=recognizer;
        using(var clock=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
            try{
                recognized.AddEventHandler(recognizer,onRecognized);addedWord=true;
                finished.AddEventHandler(recognizer,onFinished);addedEnd=true;
                engine.LoadGrammar((dynamic)grammar);
                engine.SetInputToWaveStream(wave);
                cancel.ThrowIfCancellationRequested();
                running=true;engine.RecognizeAsync((dynamic)multiple);
                var deadline=Task.Delay(timeoutMs,clock.Token);
                if(await Task.WhenAny(events.Completion,deadline).ConfigureAwait(false)!=events.Completion){
                    cancel.ThrowIfCancellationRequested();
                    throw new TimeoutException("Local recognition did not finish.");
                }
                var text=await events.Completion.ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
                return text;
            }finally{
                clock.Cancel();
                if(running && !events.Completed){
                    try{engine.RecognizeAsyncCancel();}catch{}
                    try{events.Completion.Wait(500);}catch(AggregateException){}
                }
                events.Clear();
                if(addedEnd)finished.RemoveEventHandler(recognizer,onFinished);
                if(addedWord)recognized.RemoveEventHandler(recognizer,onRecognized);
            }
        }
    }
}
