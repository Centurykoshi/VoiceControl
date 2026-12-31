using System;
using System.Threading;

// Live 1 SMART finals are full-session snapshots. Interim text can follow a confirmed prefix.
class LiveWriter {
    readonly Func<string,string,bool> edit;
    string written="";
    bool paused;
    public LiveWriter(Func<string,string,bool> apply){edit=apply;}
    public static string Join(string confirmed,string draft){
        if(confirmed.Length==0 || draft.StartsWith(confirmed,StringComparison.OrdinalIgnoreCase))return draft;
        return confirmed+((draft.Length==0||Char.IsWhiteSpace(draft[0])||",.;:!?।".Contains(draft.Substring(0,1)))?"":" ")+draft;
    }
    public void Pause(){paused=true;}
    public bool Update(string next){
        next=next.Trim();
        if(paused || next.Length==0)return false;
        if(written==next)return true;
        if(!Target.SingleLine(next)){paused=true;return false;}
        int i=0;
        while(i<next.Length && i<written.Length && next[i]==written[i])i++;
        if(i<written.Length){
            while(i>0 && (i==next.Length || !Char.IsWhiteSpace(written[i-1])))i--;
            if(i==next.Length)i=0;
        }
        string old=written.Substring(i),tail=next.Substring(i);
        if(!edit(old,tail)){paused=true;return false;}
        written=next;return true;
    }
}
