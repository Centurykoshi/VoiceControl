using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

partial class Target {
    static readonly int self=Process.GetCurrentProcess().Id;
    IntPtr nativeFocus;
    public bool Password {get; private set;}
    public bool FinalOnly {get{return Password || nativeFocus!=IntPtr.Zero;}}

    [StructLayout(LayoutKind.Sequential)]
    struct GuiThread {
        public int size,flags;
        public IntPtr active,focus,capture,menu,move,caret;
        public int left,top,right,bottom;
    }
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GuiThread info);
    static IntPtr FocusHandle(IntPtr win){
        var info=new GuiThread{size=Marshal.SizeOf(typeof(GuiThread))};
        if(!GetGUIThreadInfo(0,ref info) || info.active!=win || info.menu!=IntPtr.Zero ||
           info.move!=IntPtr.Zero || info.capture!=IntPtr.Zero)return IntPtr.Zero;
        return info.focus;
    }
    internal static bool ArtName(string name){
        switch(name.Replace(" ","").ToLowerInvariant()){
            case "photoshop":case "photoshopbeta":case "clipstudiopaint":return true;
            default:return false;
        }
    }
    static bool IsArtApp(int pid){
        try{using(var p=Process.GetProcessById(pid))return ArtName(p.ProcessName);}
        catch{return false;}
    }
    // Text layers may be exposed as a drawing surface with no editable UIA pattern.
    internal static Target ArtFocus(IntPtr win,int owner){
        var focus=FocusHandle(win);
        int pid;
        if(focus==IntPtr.Zero || GetWindowThreadProcessId(focus,out pid)==0 ||
           pid!=owner || win!=GetForegroundWindow())return null;
        return new Target{window=win,nativeFocus=focus,id=new int[0]};
    }
}
