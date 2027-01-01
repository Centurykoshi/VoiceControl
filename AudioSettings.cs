using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Collections.Generic;

sealed class AudioPrefs {
    public string Device="";
    public bool Polish,Noise,Echo,Gain=true;
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Caps {
        public ushort maker,product;
        public uint version;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
        public uint formats;
        public ushort channels,reserved;
    }
    [DllImport("winmm")] static extern uint waveInGetNumDevs();
    [DllImport("winmm",CharSet=CharSet.Unicode)] static extern int waveInGetDevCapsW(UIntPtr device,out Caps caps,int size);
    internal static Dictionary<string,int> Inputs(){
        var inputs=new Dictionary<string,int>();
        int count=(int)waveInGetNumDevs();
        for(int i=0;i<count;i++){
            Caps caps;
            if(waveInGetDevCapsW((UIntPtr)(uint)i,out caps,Marshal.SizeOf(typeof(Caps)))!=0)continue;
            string label=caps.name;
            for(int j=2;inputs.ContainsKey(label);j++)label=caps.name+" ("+j+")";
            inputs[label]=i;
        }
        return inputs;
    }
    internal int Resolve(){
        if(String.IsNullOrEmpty(Device))return -1;
        int index;
        if(!Inputs().TryGetValue(Device,out index))throw new IOException("Selected microphone disconnected. Choose another in Audio.");
        return index;
    }
}
partial class VoiceControl {
    AudioPrefs audioPrefs=new AudioPrefs();
    static string AudioPath {get{return Path.Combine(folder,"audio.json");}}
    void LoadAudio(){
        try{
            if(File.Exists(AudioPath))audioPrefs=new JavaScriptSerializer().Deserialize<AudioPrefs>(File.ReadAllText(AudioPath))??new AudioPrefs();
        }catch{status.Text="Check microphone settings in Audio.";}
    }
    void EditAudio(){
        if(held || heldMouse!=0 || current!=null || recordingKeys)return;
        editingFocus=true;
        try{
            using(var dialog=new AudioSettings(audioPrefs)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                WritePrefs(AudioPath,Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(dialog.Result)));
                audioPrefs=dialog.Result;
                saveState.Text="Saved";
            }
        }catch{status.Text="Could not save audio settings.";}
        finally{editingFocus=false;}
    }
}

sealed class AudioSettings : Form {
    public AudioPrefs Result;
    readonly Color well=Art.C(0x24242e);
    FocusSettings.SwitchRow Toggle(string name,int y,bool value){
        var row=new FocusSettings.SwitchRow{Text=name,AccessibleName=name,Checked=value,Bounds=new Rectangle(24,y,398,34)};
        Controls.Add(row);return row;
    }
    void LabelAt(string text,int y,bool title){
        Controls.Add(new Label{Text=text,ForeColor=title?ForeColor:Art.C(0xb1b0c1),
            Bounds=new Rectangle(24,y,400,34),Font=new Font("Segoe UI",title?14:12,title?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel)});
    }
    public AudioSettings(AudioPrefs p){
        Text="Voice Control   /   Audio";
        Font=new Font("Segoe UI",13,GraphicsUnit.Pixel);AutoScaleMode=AutoScaleMode.None;
        BackColor=Art.C(0x16161d);ForeColor=Art.C(0xf4f4fa);
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
        int h=Math.Min(462,Screen.PrimaryScreen.WorkingArea.Height-12);
        ClientSize=new Size(446+(h<462?SystemInformation.VerticalScrollBarWidth:0),h);
        AutoScroll=true;AutoScrollMinSize=new Size(446,462);
        var header=new Panel{BackColor=Art.C(0x101016),Bounds=new Rectangle(0,0,446,46)};
        Controls.Add(header);
        header.Paint+=(s,e)=>{
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Art.Mark(e.Graphics,29,23,21);
            Art.Txt(e.Graphics,"Voice Control",49,14,13,0xf0eff6,true);
            Art.Txt(e.Graphics,"/   Audio",147,14,13,0xc9c3e7);
        };
        Point drag=Point.Empty;
        header.MouseDown+=(s,e)=>drag=e.Location;
        header.MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left)Location=new Point(Left+e.X-drag.X,Top+e.Y-drag.Y);};
        var close=new Soft{Text="×",AccessibleName="Close Audio",style=4,Bounds=new Rectangle(403,5,38,36),BackColor=header.BackColor};
        close.Click+=(s,e)=>DialogResult=DialogResult.Cancel;header.Controls.Add(close);
        KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)DialogResult=DialogResult.Cancel;};
        LabelAt("Microphone",63,true);
        var input=new Soft{AccessibleName="Microphone input",Bounds=new Rectangle(24,90,398,36),BackColor=well};
        Controls.Add(input);
        string device=p.Device??"";
        var gain=Toggle("Automatic gain",138,p.Gain);
        var noise=Toggle("Reduce background noise",176,p.Noise);
        var echo=Toggle("Echo cancellation",214,p.Echo);
        Action refresh=()=>{
            input.Text=(device==""?"Windows default":device)+"    ▾";
            input.Invalidate();echo.Enabled=device=="";
        };
        refresh();
        input.Click+=(s,e)=>{
            var list=new ContextMenuStrip{ShowImageMargin=false,BackColor=well,ForeColor=ForeColor,Font=Font};
            list.Items.Add("Windows default",null,(a,b)=>{device="";refresh();});
            foreach(var label in AudioPrefs.Inputs().Keys){
                string name=label;
                list.Items.Add(name,null,(a,b)=>{device=name;refresh();});
            }
            list.Closed+=(a,b)=>BeginInvoke((Action)(()=>list.Dispose()));
            list.Show(input,0,input.Height);
        };
        LabelAt("Echo cancellation uses the Windows default audio devices.",251,false);
        LabelAt("Smart dictation",289,true);
        var polish=Toggle("Polish punctuation after stopping",312,p.Polish);
        LabelAt("Sends the transcript to Gemini for one extra formatting pass.\nNatural mode keeps your original wording.",352,false);
        var save=new Soft{Text="Save changes",Bounds=new Rectangle(294,407,128,34),BackColor=well};
        save.Click+=(s,e)=>{
            Result=new AudioPrefs{Device=device,Gain=gain.Checked,Noise=noise.Checked,Echo=echo.Enabled && echo.Checked,Polish=polish.Checked};
            DialogResult=DialogResult.OK;
        };
        Controls.Add(save);
    }
}