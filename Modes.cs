using System;
using System.Windows.Forms;
using System.Threading.Tasks;

partial class VoiceControl {
    bool keyToggle,mouseToggle;
    readonly Soft[] modeLinks=new Soft[4];
    Soft stopLink;
    bool InToggle {get{return pressed!=null && pressed.toggle;}}
    void SetupModes(){
        for(int i=0;i<4;i++){
            int n=i;
            modeLinks[i]=Btn(i%2==0?"Hold":"Toggle",i%2==0?225:280,sky.Row(i/2)-16,61,32,9,()=>{
                if(pressed!=null){status.Text="Finish dictation before changing the shortcut mode.";return;}
                if(n<2)keyToggle=n==1;else mouseToggle=n==3;
                RefreshModes();page.Preview(n<2?0:secondary.SelectedIndex);Changed(false);
                status.Text=(n%2==0?"Hold to record. Release to finish.":"Press once to record. Press again to finish.");
            });
        }
        stopLink=Btn("Stop",sky.Width-76,sky.Height-60,58,32,0,FinishToggle);
        stopLink.AccessibleName="Stop dictation and finish typing";
        stopLink.Visible=false;
        RefreshModes();
    }
    void RefreshModes(){
        page.keyToggle=keyToggle;page.mouseToggle=mouseToggle;
        for(int i=0;i<4;i++){
            bool selected=(i<2?keyToggle:mouseToggle)==(i%2==1);
            modeLinks[i].style=selected?8:9;
            modeLinks[i].AccessibleName=(i<2?"Keyboard ":"Mouse ")+modeLinks[i].Text+(selected?", selected":"");
            modeLinks[i].Invalidate();
        }
    }
    void LoadModes(string[] a){
        keyToggle=a[0]=="v3" && bool.Parse(a[6]);
        mouseToggle=a[0]=="v3" && bool.Parse(a[7]);
        RefreshModes();
    }
    void TriggerDown(IntPtr win,bool mouse){
        if(pressed!=null){
            if(pressed.toggle && pressed.mouse==mouse)FinishToggle();
            return;
        }
        clock.Restart();
        BeginSession(win);
        if(pressed==null)return;
        pressed.mouse=mouse;
        pressed.toggle=mouse?mouseToggle:keyToggle;
        page.Preview(mouse?secondary.SelectedIndex:0);
        if(pressed.toggle){
            status.Text="Press the same shortcut again to finish. Esc cancels.";
            stopLink.Visible=true;
            StartProcessing(pressed);
        }
    }
    void TriggerUp(bool mouse,long duration,bool tapCaps){
        if(pressed==null || pressed.toggle || pressed.mouse!=mouse)return;
        Release(duration,tapCaps);
    }
    void FinishToggle(){
        if(InToggle)Release(clock.ElapsedMilliseconds,false);
    }
    void EndPress(){
        pressed=null;stopLink.Visible=false;
        if(tray.Visible)tray.Text="Voice Control";
    }
    bool CheckModes(){
        if(keyToggle || mouseToggle || previewKey!=20)return false;
        int captures=0;
        var result=new TaskCompletionSource<string>();
        fakeCapture=()=>{captures++;return Task.FromResult(true);};
        fakeResult=t=>result.Task;
        trialKey="offline-test-only";
        try{
            for(int i=0;i<2;i++){
                bool mouse=i==1;
                keyToggle=!mouse;mouseToggle=mouse;RefreshModes();
                result=new TaskCompletionSource<string>();
                TriggerDown(Handle,mouse);TriggerUp(mouse,8,false);
                if(!InToggle || !pressed.started || pressed.audio.Stop.WaitOne(0))return false;
                var take=pressed;
                TriggerDown(Handle,!mouse);TriggerUp(!mouse,300,false);
                if(pressed!=take || take.audio.Stop.WaitOne(0))return false;
                TriggerDown(Handle,mouse);TriggerUp(mouse,8,false);
                if(pressed!=null || !take.audio.Stop.WaitOne(0))return false;
                result.SetResult("Test");
                for(int j=0;j<40 && current!=null;j++){Application.DoEvents();System.Threading.Thread.Sleep(5);}
                if(current!=null)return false;
                result=new TaskCompletionSource<string>();
                TriggerDown(Handle,!mouse);
                take=pressed;
                if(take==null || take.toggle)return false;
                TriggerUp(!mouse,400,false);
                if(pressed!=null || !take.audio.Stop.WaitOne(0))return false;
                result.SetResult("Held");
                for(int j=0;j<40 && current!=null;j++){Application.DoEvents();System.Threading.Thread.Sleep(5);}
            }
            for(int i=0;i<2;i++){
                keyToggle=i==0;RefreshModes();
                result=new TaskCompletionSource<string>();
                TriggerDown(Handle,false);
                var take=pressed;
                if(take==null)return false;
                if(!take.started)StartProcessing(take);
                long last=0;
                if(i==1){
                    take.audio.NoteActivity(true,17980);
                    take.audio.NoteActivity(true,18000);
                    take.audio.NoteActivity(false,18020);
                    last=18000;
                }
                take.audio.NoteActivity(true,last+25000);
                FinishIfSilent(last+29999);
                if(pressed!=take || take.audio.Stop.WaitOne(0))return false;
                FinishIfSilent(last+30000);
                if(pressed!=null || !take.idleStop || !take.audio.Stop.WaitOne(0) || take.audio.Cancel.IsCancellationRequested)return false;
                TriggerUp(false,50000,false);
                result.SetResult("Final words");
                for(int j=0;j<60 && current!=null;j++){Application.DoEvents();System.Threading.Thread.Sleep(5);}
                if(!take.inserted || !take.result.EndsWith("Final words"))return false;
            }
            return captures==6 && current==null;
        }finally{
            Abort();fakeCapture=null;fakeResult=null;trialKey="";
            keyToggle=mouseToggle=false;RefreshModes();page.Text="";BreakPhrase();
            status.Text="Audio goes to Google. Esc cancels dictation.";
        }
    }
}
