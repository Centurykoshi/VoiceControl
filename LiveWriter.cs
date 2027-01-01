using System;
using System.Threading;

// Live 1 SMART finals are full-session snapshots. Interim text can follow a confirmed prefix.
class LiveWriter {
    readonly Func<string,string,bool> edit;
    string written="";
    volatile bool paused, stopped;
    // A refused draft freezes live edits. A user interruption is permanent.
    public bool Finish(string text,Func<bool> safe,CancellationToken ct){
        for(int attempt=0;attempt<3;attempt++){
            if(attempt>0 && ct.WaitHandle.WaitOne(attempt*100))return false;
            if(stopped || ct.IsCancellationRequested || !safe())return false;
            paused=false;
            if(Update(text))return true;
        }
        return false;
    }
    public bool Blocked {get{return paused;}}
    string previous="";
    public Func<bool> SpaceAtCaret;
    public bool StabilizeDrafts;
    // Line breaks must never become an Enter/submit key in a chat editor.
    static string Inline(string text){
        return System.Text.RegularExpressions.Regex.Replace(text,@"[\r\n\t\u2028\u2029]+"," ").Trim();
    }
    public bool Draft(string text,string preceding){
        if(StabilizeDrafts)previous=Inline(preceding);
        return Draft(text);
    }
    public bool Draft(string text){
        if(!StabilizeDrafts)return Update(text);
        if(paused)return false;
        string next=Inline(text);
        int end=0;
        while(end<previous.Length && end<next.Length && previous[end]==next[end])end++;
        string previousSnapshot=previous;
        previous=next;
        // Commit only complete, repeated words. Keep the actively changing tail in memory.
        if(next!=previousSnapshot){
            while(end>0){
                if(end<next.Length && Char.IsWhiteSpace(next[end]))break;
                // A repeated complete word may acquire punctuation before a space.
                if(end<next.Length && ",.;:!?।".IndexOf(next[end])>=0 &&
                    (end==previousSnapshot.Length || Char.IsWhiteSpace(previousSnapshot[end])))break;
                end--;
            }
        }
        if(end==0)return true;
        // Revisions to an earlier word must not block all subsequent words.
        // Never shorten a draft to an incomplete observation.
        if(end<=written.Length)return true;
        return Update(next.Substring(0,end));
    }
    public LiveWriter(Func<string,string,bool> apply){edit=apply;}
    public static string Append(string first,string next){
        if(first.Length==0 || next.Length==0 || Char.IsWhiteSpace(first[first.Length-1]))return first+next;
        return first+((Char.IsWhiteSpace(next[0])||",.;:!?।".Contains(next.Substring(0,1)))?"":" ")+next;
    }
    public static string Join(string confirmed,string draft){
        if(confirmed.Length==0 || draft.StartsWith(confirmed,StringComparison.OrdinalIgnoreCase))return draft;
        // A cumulative snapshot may change the punctuation preceding a pause.
        string stem=confirmed.TrimEnd('.',',','!','?',';',':','।','…');
        if(stem.Length>0 && draft.StartsWith(stem,StringComparison.OrdinalIgnoreCase) &&
            (draft.Length==stem.Length || Char.IsWhiteSpace(draft[stem.Length]) || Char.IsPunctuation(draft[stem.Length])))return draft;
        return Append(confirmed,draft);
    }
    public void Pause(){stopped=true;paused=true;}
    public bool Update(string next){
        next=Inline(next);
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
        if(written.Length==0 && SpaceAtCaret!=null && SpaceAtCaret() && ",.;:!?।".IndexOf(tail[0])<0)tail=" "+tail;
        try{if(!edit(old,tail)){paused=true;return false;}}
        catch{Pause();return false;}
        written=next;return true;
    }
}


