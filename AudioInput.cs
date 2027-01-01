using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

partial class Speech {
    internal AudioPrefs Options=new AudioPrefs();
    void RecordInput(){
        int device=Options.Resolve();
        volume.Boost=Options.Gain;
        if(Options.Echo && device<0){
            bool started=false;
            try{
                EchoCapture.Record(Stop,frame=>{started=true;Accept(frame);},Options.Noise);
                return;
            }catch(Exception ex){
                if(started || !(ex is COMException || ex is InvalidCastException || ex is ArgumentException || ex is IOException))throw;
                EchoFallback=true;
            }
        }
        if(Stop.WaitOne(0))return;
        var filter=new BackgroundFilter();
        using(var mic=new Mic())mic.Record(Stop,frame=>{
            if(Options.Noise)filter.Apply(frame);
            Accept(frame);
        },device);
    }
}

// DC/rumble rejection and gradual attenuation of steady quiet backgrounds.
// Never discard frames or gate the beginning of speech.
sealed class BackgroundFilter {
    double previous,high,noise=52,level=1;
    public void Apply(byte[] frame){
        double power=0;
        for(int i=0;i+1<frame.Length;i+=2){
            int input=BitConverter.ToInt16(frame,i);
            high=input-previous+0.966*high;previous=input;
            int sample=(int)Math.Max(-32768,Math.Min(32767,high));
            power+=(double)sample*sample;
            frame[i]=(byte)sample;frame[i+1]=(byte)(sample>>8);
        }
        double rms=Math.Sqrt(power/Math.Max(1,frame.Length/2));
        noise+=(Math.Min(220,rms)-noise)*(rms<noise?.08:.004);
        double target=Math.Min(1,Math.Max(.32,(rms/Math.Max(15,noise)-1)*.8));
        level+=(target-level)*(target>level?.9:.12);
        for(int i=0;i+1<frame.Length;i+=2){
            int sample=(int)(BitConverter.ToInt16(frame,i)*level);
            frame[i]=(byte)sample;frame[i+1]=(byte)(sample>>8);
        }
    }
}

// Windows Voice Capture DSP, single-channel AEC in source mode.
// Unused COM slots are placeholders. Only the methods below are called.
public static class EchoCapture {
    [StructLayout(LayoutKind.Sequential)] struct Key { public Guid id; public int pid; }
    [StructLayout(LayoutKind.Explicit,Size=24)] struct Value {
        [FieldOffset(0)]public short type;
        [FieldOffset(8)]public int number;
    }
    [ComImport,Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Properties {
        void Count(); void At(); void Get();
        void Set(ref Key key,ref Value value);
    }
    static void Set(Properties props,int offset,int number,bool flag){
        var key=new Key{id=new Guid("6f52c567-0360-4bd2-9617-ccbf1421c939"),pid=2+offset};
        var value=new Value{type=(short)(flag?11:3),number=number};
        props.Set(ref key,ref value);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Media {
        public Guid major,sub;public int fixedSize,compression,size; public Guid format;
        public IntPtr unknown;public int length;public IntPtr data;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Output {public IntPtr buffer;public int status;public long time,duration;}
    [ComImport,Guid("d8ad0f58-5494-4102-97c5-ec798e59bcf4"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Dmo {
        void Count();void InInfo();void OutInfo();void InType();void OutType();void SetIn();
        void SetOutputType(int stream,ref Media type,int flags);
        void InCurrent();void OutCurrent();void InSize();void OutSize();void GetLatency();void Latency();
        void Flush();void Discontinuity();void Allocate();void Free();void Status();void Input();
        [PreserveSig]int ProcessOutput(int flags,int count,ref Output output,out int status);
    }
    [ComVisible(true),Guid("59eff8b9-938c-4a26-82f2-95cb84cdc837"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IBuffer {
        void SetLength(int length);
        void GetMaxLength(out int length);
        void GetBufferAndLength(IntPtr data,IntPtr length);
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class Buffer:IBuffer {
        internal const int Capacity=32000;
        internal IntPtr data;
        internal int used;
        public void SetLength(int length){if(length<0 || length>Capacity)throw new ArgumentException();used=length;}
        public void GetMaxLength(out int n){n=Capacity;}
        public void GetBufferAndLength(IntPtr p,IntPtr n){
            if(p!=IntPtr.Zero)Marshal.WriteIntPtr(p,data);
            if(n!=IntPtr.Zero)Marshal.WriteInt32(n,used);
        }
    }
    internal static void Record(ManualResetEvent stop,Action<byte[]> emit,bool noise){
        var instance=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("745057c7-f353-4f2d-a7ee-58434477730e"),true));
        var buffer=new Buffer();
        IntPtr pointer=IntPtr.Zero,wave=IntPtr.Zero;
        try{
            var props=(Properties)instance;
            Set(props,0,0,false);Set(props,1,-1,true);Set(props,3,-1,true);
            Set(props,6,noise?1:0,false);Set(props,7,0,true);
            var dmo=(Dmo)instance;
            byte[] pcm={1,0,1,0,128,62,0,0,0,125,0,0,2,0,16,0,0,0};
            wave=Marshal.AllocCoTaskMem(pcm.Length);Marshal.Copy(pcm,0,wave,pcm.Length);
            var media=new Media{major=new Guid("73647561-0000-0010-8000-00aa00389b71"),
                sub=new Guid("00000001-0000-0010-8000-00aa00389b71"),fixedSize=1,size=2,
                format=new Guid("05589f81-c356-11ce-bf01-00aa0055595a"),length=pcm.Length,data=wave};
            dmo.SetOutputType(0,ref media,0);
            buffer.data=Marshal.AllocCoTaskMem(Buffer.Capacity);
            pointer=Marshal.GetComInterfaceForObject(buffer,typeof(IBuffer));
            dmo.Allocate();
            try{
                var timer=Stopwatch.StartNew();
                bool more=false;
                while(!stop.WaitOne(more?0:10)){
                    buffer.used=0;
                    var output=new Output{buffer=pointer};int status;
                    int hr=dmo.ProcessOutput(0,1,ref output,out status);
                    if(hr<0)Marshal.ThrowExceptionForHR(hr);
                    more=(output.status&0x01000000)!=0 && buffer.used>0;
                    if(buffer.used==0){
                        if(timer.ElapsedMilliseconds>1300)throw new IOException("Echo cancellation stopped. Check Audio settings.");
                        continue;
                    }
                    timer.Restart();
                    for(int pos=0;pos<buffer.used;pos+=640){
                        var block=new byte[Math.Min(640,buffer.used-pos)];
                        Marshal.Copy(buffer.data+pos,block,0,block.Length);emit(block);
                    }
                }
            }finally{dmo.Free();}
        }finally{
            Marshal.FinalReleaseComObject(instance);
            if(pointer!=IntPtr.Zero)Marshal.Release(pointer);
            Marshal.FreeCoTaskMem(buffer.data);Marshal.FreeCoTaskMem(wave);
        }
    }
}