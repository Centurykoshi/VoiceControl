using System;
using System.Threading;

static class RecoveryChecks {
    internal static bool Run(){
        int writes=0;
        string field="";
        var writer=new LiveWriter((old,tail)=>{
            writes++;
            if(writes==2)return false;
            if(!field.EndsWith(old,StringComparison.Ordinal))return false;
            field=field.Substring(0,field.Length-old.Length)+tail;
            return true;
        });
        if(!writer.Update("I love") || writer.Update("I love art") || !writer.Blocked)return false;
        if(!writer.Finish("I love Pokémon.",()=>true,CancellationToken.None) || field!="I love Pokémon." || writes!=3)return false;
        if(!writer.Finish(field,()=>true,CancellationToken.None) || writes!=3)return false;
        if(writer.Finish("wrong",()=>false,CancellationToken.None) || writes!=3)return false;
        if(writer.Finish("wrong",()=>true,new CancellationToken(true)) || writes!=3)return false;
        writer.Pause();
        if(writer.Finish("wrong",()=>true,CancellationToken.None) || writes!=3)return false;
        var failed=new LiveWriter((old,tail)=>false);
        if(failed.Finish("hello",()=>true,CancellationToken.None))return false;
        if(Speech.Checked("hello दुनिया","Hello, दुनिया।")!="Hello, दुनिया।")return false;
        if(Speech.Checked("pay 1.5","Pay 15.")!="pay 1.5")return false;
        if(Speech.Checked("do not send","Do send.")!="do not send")return false;
        var filter=new BackgroundFilter();
        var signal=new byte[640];
        for(int i=0;i<signal.Length;i+=2)signal[i+1]=1;
        filter.Apply(signal);
        if(Math.Abs((int)BitConverter.ToInt16(signal,638))>4)return false;
        return new AudioPrefs().Resolve()==-1;
    }
}