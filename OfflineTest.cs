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
    public override Task<WebSocketReceiveResult> ReceiveAsync(ArraySegment<byte> buffer,CancellationToken ct){
        byte[] data=Encoding.UTF8.GetBytes(events.Dequeue());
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
