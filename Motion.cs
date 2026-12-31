using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Windows.Forms;

static class Motion {
    public static double Clamp(double x){return Math.Max(0,Math.Min(1,x));}
    public static double Smooth(double x){x=Clamp(x);return x*x*(3-2*x);}
    public static double Spring(double x){
        x=Clamp(x);
        return x>=1?1:1-Math.Exp(-6.8*x)*(Math.Cos(9*x)+.75555556*Math.Sin(9*x));
    }
    public enum Mode{Idle,Enter,Leave}
    public static void Frame(Mode mode,double ms,out double opacity,out int dy,out bool done){
        if(mode==Mode.Enter){
            opacity=Smooth(ms/166);dy=(int)Math.Round(19*(1-Spring(ms/360)));done=ms>=360;return;
        }
        double t=Clamp((ms)/215);
        opacity=1-Smooth(t);
        dy=(int)Math.Round(21*t*t-2*Math.Sin(Math.PI*t));done=t>=1;
    }
}
partial class VoiceControl {
    readonly Timer animation=new Timer{Interval=15};
    readonly Stopwatch elapsed=new Stopwatch();
    Motion.Mode mode;
    Point resting;
    void EndTransition(){
        animation.Stop();elapsed.Reset();
        if(mode==Motion.Mode.Idle)return;
        mode=Motion.Mode.Idle;Location=resting;Opacity=1;
    }
    void Transition(Motion.Mode next){
        if(mode==Motion.Mode.Leave)return;
        EndTransition();
        if(!SystemInformation.IsMenuAnimationEnabled){
            if(next!=Motion.Mode.Enter)Hide();
            Opacity=1;
            return;
        }
        resting=Location;mode=next;elapsed.Restart();StepMotion();animation.Start();
    }
    void StepMotion(){
        if(mode==Motion.Mode.Idle)return;
        double ms=elapsed.Elapsed.TotalMilliseconds,alpha;int offset;bool done;
        Motion.Frame(mode,ms,out alpha,out offset,out done);
        if(done){
            if(mode!=Motion.Mode.Enter)Hide();
            EndTransition();return;
        }
        if(Top!=resting.Y+offset)Top=resting.Y+offset;
        if(Math.Abs(Opacity-alpha)>.002)Opacity=alpha;
    }
    bool CheckTransitions(){
        StartPosition=FormStartPosition.Manual;
        Location=new Point(-10000,-10000);
        var testHandle=Handle;
        Point home=Location;
        foreach(var m in new[]{Motion.Mode.Enter,Motion.Mode.Leave}){
            resting=home;mode=m;elapsed.Restart();
            while(mode!=Motion.Mode.Idle){
                if(elapsed.ElapsedMilliseconds>5000)return false;
                StepMotion();System.Threading.Thread.Sleep(14);
            }
            if(Location!=home || Opacity!=1 || animation.Enabled || mode!=Motion.Mode.Idle)return false;
        }
        return true;
    }
    void HideSoft(){if(recordingKeys)RecordKeys(false);SavePending();Transition(Motion.Mode.Leave);}
    void Open(){
        EndTransition();
        if(!Visible){
            Opacity=0;Show();WindowState=FormWindowState.Normal;
            Transition(Motion.Mode.Enter);
        }
        WindowState=FormWindowState.Normal;Activate();
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(mode==Motion.Mode.Leave)return true;
        if(k==Keys.Escape && current==null){HideSoft();return true;}
        return base.ProcessCmdKey(ref m,k);
    }
    protected override void WndProc(ref Message m){
        if((mode==Motion.Mode.Leave)&&m.Msg==0x84){m.Result=(IntPtr)0;return;}
        base.WndProc(ref m);
    }
}






