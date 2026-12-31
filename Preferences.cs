using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class VoiceControl {
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    const int Ctrl=1,Alt=2,Shift=4,Win=8;
    int modifiers,heldMods,recordMods,capturedKey;
    bool recordingKeys,loaded,dirty;
    Soft picker,clearBinding;
    Label saveState;
    readonly Timer persistTimer=new Timer{Interval=500};
    static int Mod(int k){
        if(k==17 || k==162 || k==163)return Ctrl;
        if(k==18 || k==164 || k==165)return Alt;
        if(k==16 || k==160 || k==161)return Shift;
        return k==91 || k==92?Win:0;
    }
    static int DownMods(){
        return (GetAsyncKeyState(17)<0?Ctrl:0)|(GetAsyncKeyState(18)<0?Alt:0)|
            (GetAsyncKeyState(16)<0?Shift:0)|(GetAsyncKeyState(91)<0 || GetAsyncKeyState(92)<0?Win:0);
    }
    static string KeyName(int k,int mods){
        string keyName=k==20?"Caps Lock":k>=48 && k<=57?((char)k).ToString():((Keys)k).ToString();
        return ((mods&Win)!=0?"Win + ":"")+((mods&Ctrl)!=0?"Ctrl + ":"")+
            ((mods&Alt)!=0?"Alt + ":"")+((mods&Shift)!=0?"Shift + ":"")+keyName;
    }
    static bool Allowed(int k,int mods){
        if(k<8 || k>254 || Mod(k)!=0 || k==27 || mods<0 || mods>15 || !Enum.IsDefined(typeof(Keys),k))return false;
        if(mods==0)return k==20 || (k>=112 && k<=135) || k==19 || k==145 || k==45 || k==93;
        if((mods&Win)!=0 && k==76 || (mods&3)==3 && k==46 || (mods&Alt)!=0 && (k==9 || k==115))return false;
        return true;
    }
    void DescribeKey(int k,int mods){
        previewKey=k;modifiers=mods;
        string name=k==0?"Off":KeyName(k,mods);
        sky.shortcut=k==0?"":name;picker.Text=name.Replace(" + ","+");
        picker.AccessibleName="Change shortcut, currently "+name;
        picker.Width=156;
        picker.Left=55;
        page.Preview(k==0?secondary.SelectedIndex:0);sky.Invalidate();
    }
    void RecordKeys(bool on){
        if(on && (held || heldMouse!=0 || current!=null))return;
        recordingKeys=on;recordMods=0;page.choosing=on;page.chord="";
        clearBinding.Visible=on && previewKey!=0;
        if(page.Actions!=null)page.Actions();
        picker.Text=on?"Press keys":previewKey==0?"Off":sky.shortcut.Replace(" + ","+");
        status.Text=on?"This replaces the shortcut's usual action.":"Audio goes to Google. Esc cancels dictation.";
        sky.Invalidate();
    }
    bool CaptureKey(int k,bool up){
        if(capturedKey==k){if(up)capturedKey=0;return true;}
        if(!recordingKeys)return false;
        int mod=Mod(k);
        if(mod!=0){
            if(up)recordMods&=~mod;else recordMods|=mod;
            page.chord=KeyName(0,recordMods).Replace("None","").TrimEnd(' ','+');
            return true;
        }
        if(up)return true;
        capturedKey=k;
        if(k==27){RecordKeys(false);return true;}
        if((k==8 || k==46) && recordMods==0){
            RecordKeys(false);DescribeKey(0,0);Changed(true);
            status.Text="Keyboard shortcut off. Click Off to assign a key.";return true;
        }
        if(!Allowed(k,recordMods)){
            status.Text="Try Ctrl, Alt, Shift or Win with a key, or use Caps Lock or F1 to F24.";
            return true;
        }
        int chosen=recordMods;
        RecordKeys(false);DescribeKey(k,chosen);
        status.Text=keyToggle?"Press "+sky.shortcut+" again to finish.":chosen==0?"Hold "+sky.shortcut+" to dictate.":"Release the modifiers and keep holding "+KeyName(k,0)+" for live typing.";
        Changed(true);
        return true;
    }
    static string Payload(int k,int mods,bool live,string value,int mouse,bool keyboardToggle=false,bool buttonToggle=false){
        return "v3\n"+live+"\n"+value+"\n"+mouse+"\n"+k+"\n"+mods+"\n"+keyboardToggle+"\n"+buttonToggle;
    }
    static void ReadKeys(string[] a,out int k,out int mods){
        if(a[0]=="v2" || a[0]=="v3"){k=int.Parse(a[4]);mods=int.Parse(a[5]);}
        else{int old=int.Parse(a[0]);k=old==0?20:111+old;mods=0;}
        if(!(k==0 && mods==0 && a[0]=="v3") && !Allowed(k,mods))throw new InvalidDataException();
    }
    static void WritePrefs(string path,byte[] data){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(temp,data);
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void Changed(bool delay){
        if(!loaded)return;
        dirty=true;persistTimer.Stop();saveState.Text="Saving...";
        if(delay)persistTimer.Start();else SavePending();
    }
    void SavePending(){
        persistTimer.Stop();
        if(!dirty || !loaded)return;
        if(held || heldMouse!=0 || pressed!=null){persistTimer.Start();return;}
        try{
            if(!Apply(true)){saveState.Text="Not saved";return;}
            dirty=false;saveState.Text=trialKey==key?"Saved":"Check key";
            forget.Visible=key.Length>0;
        }catch{saveState.Text="Not saved";status.Text="Could not save settings. Check folder permissions.";}
    }
    bool CheckPreferences(){
        int k,m;
        ReadKeys(new[]{"5","True","","1"},out k,out m);
        if(k!=116 || m!=0 || Allowed(65,0) || Allowed(76,Win))return false;
        RecordKeys(true);CaptureKey(91,false);CaptureKey(82,false);CaptureKey(82,true);
        if(recordingKeys || previewKey!=82 || modifiers!=Win || sky.shortcut!="Win + R")return false;
        RecordKeys(true);CaptureKey(27,false);CaptureKey(27,true);
        if(previewKey!=82 || recordingKeys)return false;
        string path=Path.Combine(Path.GetTempPath(),"vc-"+Guid.NewGuid().ToString("N")+".bin");
        string original=file;
        try{
            RecordKeys(true);CaptureKey(8,false);CaptureKey(8,true);
            if(previewKey!=0 || sky.shortcut!="")return false;
            var empty=Decode(Encode(Payload(0,0,true,"",2,true,false)));
            ReadKeys(empty,out k,out m);LoadModes(empty);
            if(k!=0 || m!=0 || !keyToggle || mouseToggle)return false;
            LoadModes(new[]{"v2","True","","0","20","0"});
            if(keyToggle || mouseToggle)return false;
            DescribeKey(82,Win);
            WritePrefs(path,Encode(Payload(20,0,true,"",0)));
            file=path;loaded=true;
            secret.Text="offline-synthetic-key";
            if(!persistTimer.Enabled || !dirty)return false;
            SavePending();
            if(dirty || key!="offline-synthetic-key")return false;
            UpdateLive(false);Changed(false);
            var a=Decode(File.ReadAllBytes(path));
            ReadKeys(a,out k,out m);
            if(k!=82 || m!=Win || a[1]!="False" || a[2]!="offline-synthetic-key")return false;
            secret.Text="incomplete";SavePending();
            if(Decode(File.ReadAllBytes(path))[2]!="offline-synthetic-key")return false;
            Forget();
            return Decode(File.ReadAllBytes(path))[2]=="";
        }finally{
            loaded=false;dirty=false;persistTimer.Stop();file=original;
            if(File.Exists(path))File.Delete(path);
            DescribeKey(20,0);UpdateLive(true);liveSaved=true;page.preview=false;
            secret.Clear();key="";forget.Visible=false;saveState.Text="Saves automatically";
            status.Text="Audio goes to Google. Esc cancels dictation.";
        }
    }
}
