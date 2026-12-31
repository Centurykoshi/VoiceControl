using System;
using System.Windows.Forms;
using Microsoft.Win32;

partial class VoiceControl {
    Soft startup;
    const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Entry="VoiceControl.Centurykoshi";
    static string StartupCommand(string path){return "\""+path+"\" --startup";}
    static bool Registered(RegistryKey key,string path){
        return key!=null && String.Equals(key.GetValue(Entry) as string,StartupCommand(path),StringComparison.OrdinalIgnoreCase);
    }
    static void SetRegistration(RegistryKey key,string path,bool on){
        if(on){
            string command=StartupCommand(path);
            if(command.Length>260)throw new ArgumentException();
            key.SetValue(Entry,command,RegistryValueKind.String);
        }else key.DeleteValue(Entry,false);
        if(Registered(key,path)!=on)throw new InvalidOperationException();
    }
    void ShowStartup(bool on){
        startup.enabledLive=on;
        startup.AccessibleName="Launch with Windows "+(on?"on":"off");
        startup.Invalidate();
    }
    void RefreshStartup(){
        try{
            using(var k=Registry.CurrentUser.OpenSubKey(RunKey))
                ShowStartup(Registered(k,Application.ExecutablePath));
            startup.Enabled=true;
        }catch{
            startup.Enabled=false;
            status.Text="Could not read Windows startup settings.";
        }
    }
    void ToggleStartup(bool test){
        bool on=!startup.enabledLive;
        if(test){ShowStartup(on);return;}
        try{
            using(var k=Registry.CurrentUser.CreateSubKey(RunKey))
                SetRegistration(k,Application.ExecutablePath,on);
            ShowStartup(on);
            status.Text=on?"Voice Control will start in the tray when you sign in.":"Launch with Windows is off.";
        }catch{
            RefreshStartup();
            status.Text="Could not update startup. Check permissions or try a shorter app path.";
        }
    }
    bool TestStartup(){
        if(startup.enabledLive || startup.Bounds.IntersectsWith(live.Bounds))return false;
        ToggleStartup(true);
        if(!startup.enabledLive || !live.enabledLive)return false;
        ToggleStartup(true);
        return !startup.enabledLive && StartupCommand(@"C:\Voice Control\VoiceControl.exe")=="\"C:\\Voice Control\\VoiceControl.exe\" --startup";
    }
    // Isolated test key. This never registers the test executable for sign-in.
    static bool TestRegistration(){
        string name=@"Software\VoiceControlTest-"+Guid.NewGuid().ToString("N");
        using(var k=Registry.CurrentUser.CreateSubKey(name)){
            try{
                string path=@"C:\Voice Control\VoiceControl.exe";
                if(Registered(k,path))return false;
                k.SetValue("Other","unchanged");
                SetRegistration(k,path,true);
                if(!Registered(k,path) || Registered(k,path+"2"))return false;
                SetRegistration(k,path,false);
                return k.GetValue(Entry)==null && (string)k.GetValue("Other")=="unchanged";
            }finally{Registry.CurrentUser.DeleteSubKey(name,false);}
        }
    }
}
