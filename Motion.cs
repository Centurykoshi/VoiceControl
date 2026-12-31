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
    public static void Confirm(Graphics g,int width,int height,double ms){
        double press=Smooth(ms/72)*(1-Smooth((ms-72)/120));
        double blend=Smooth(ms/205);
        int padding=(int)Math.Round(2+6*press+42*Spring((ms-50)/305));
        int top=(int)Math.Round(2+3*press);
        int w=width-2*padding-1,h=height-2*top-1;
        int a=Soft.Mix(0xc3b6ff,0xbac6ff,blend),b=Soft.Mix(0xaebdff,0x9de5dc,blend);
        Art.Box(g,padding,top,w,h,(int)(14+6*blend),a,b,a);
        using(var path=Art.Round(padding,top,w,h,(int)(14+6*blend))){
            var state=g.Save();g.SetClip(path);
            int shine=(int)(padding-65+(w+130)*Smooth((ms-20)/385));
            Art.Halo(g,shine,height/2,62,54,0xffffff,90);
            g.Restore(state);
        }
        using(var font=new Font("Segoe UI Semibold",16,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            double t=Smooth(ms/107),rise=Smooth((ms-108)/140);
            using(var ink=new SolidBrush(Color.FromArgb((int)(255*(1-t)),25,22,42)))
                g.DrawString("Save & hide",font,ink,width/2,height/2-(int)(6*t),format);
            using(var ink=new SolidBrush(Color.FromArgb((int)(255*rise),25,22,42)))
                g.DrawString("Saved",font,ink,width/2+12,height/2+(int)(6*(1-rise)),format);
        }
        double stroke=Smooth((ms-115)/170);
        if(stroke>0)using(var p=new Pen(Art.C(0x1b3044),2.6f)){
            p.StartCap=p.EndCap=LineCap.Round;
            float left=width/2-34,mid=height/2;
            float first=(float)Clamp(stroke*3),last=(float)Clamp((stroke-1.0/3)*1.5);
            g.DrawLine(p,left,mid,left+5*first,mid+5*first);
            if(last>0)g.DrawLine(p,left+5,mid+5,left+5+11*last,mid+5-12*last);
        }
    }
    public enum Mode{Idle,Enter,Leave,Save}
    public static void Frame(Mode mode,double ms,out double opacity,out int dy,out bool done){
        if(mode==Mode.Enter){
            opacity=Smooth(ms/166);dy=(int)Math.Round(19*(1-Spring(ms/360)));done=ms>=360;return;
        }
        double t=Clamp((ms-(mode==Mode.Save?445:0))/215);
        opacity=1-Smooth(t);
        dy=(int)Math.Round(21*t*t-2*Math.Sin(Math.PI*t));done=t>=1;
    }
}
partial class VoiceControl {
    readonly Timer animation=new Timer{Interval=15};
    readonly Stopwatch elapsed=new Stopwatch();
    Motion.Mode mode;
    Point resting;
    Soft saveButton;
    void EndTransition(){
        animation.Stop();elapsed.Reset();
        if(mode==Motion.Mode.Idle)return;
        mode=Motion.Mode.Idle;Location=resting;Opacity=1;
        saveButton.savedAt=-1;saveButton.Invalidate();
    }
    void Transition(Motion.Mode next){
        if(mode==Motion.Mode.Save || mode==Motion.Mode.Leave)return;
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
        if(mode==Motion.Mode.Save && saveButton.savedAt<408){
            saveButton.savedAt=ms;saveButton.Invalidate();
        }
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
        foreach(var m in new[]{Motion.Mode.Enter,Motion.Mode.Save,Motion.Mode.Enter,Motion.Mode.Leave}){
            resting=home;mode=m;elapsed.Restart();
            while(mode!=Motion.Mode.Idle){
                if(elapsed.ElapsedMilliseconds>5000)return false;
                StepMotion();System.Threading.Thread.Sleep(14);
            }

            if(Location!=home || Opacity!=1 || animation.Enabled || mode!=Motion.Mode.Idle || saveButton.savedAt!=-1)return false;
        }
        return true;
    }
    void HideSoft(){Transition(Motion.Mode.Leave);}
    void Open(){
        EndTransition();
        if(!Visible){
            Opacity=0;Show();WindowState=FormWindowState.Normal;
            Transition(Motion.Mode.Enter);
        }
        WindowState=FormWindowState.Normal;Activate();
    }
    protected override bool ProcessCmdKey(ref Message m,Keys k){
        if(mode==Motion.Mode.Save||mode==Motion.Mode.Leave)return true;
        if(k==Keys.Escape && current==null){HideSoft();return true;}
        return base.ProcessCmdKey(ref m,k);
    }
    protected override void WndProc(ref Message m){
        if((mode==Motion.Mode.Save||mode==Motion.Mode.Leave)&&m.Msg==0x84){m.Result=(IntPtr)0;return;}
        base.WndProc(ref m);
    }
}




