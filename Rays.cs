using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Each row samples a widening slice of the same light field.
// The falloff and the violet-to-ivory colour ramp are time independent.
sealed class Rays:IDisposable {
    const int W=432,H=135,N=2048;
    readonly int[] rgba=new int[W*H],ramp=new int[1024];
    readonly float[] field=new float[N],mist=new float[W*H],fade=new float[H];
    readonly ushort[] angle=new ushort[W*H];
    public readonly Bitmap Image=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
    static double Bell(double x){return Math.Exp(-x*x);}
    public Rays(){
        int[] colors={0x14111f,0x241a3b,0x3b2463,0x583590,0x7650bd,0x986ddd,0xb490f9,0xd1b6ff,0xeee0ff,0xfff7ff};
        for(int i=0;i<ramp.Length;i++){
            double t=9*i/1023.0;int j=Math.Min(8,(int)t);
            ramp[i]=Soft.Mix(colors[j],colors[j+1],t-j);
        }
        for(int y=0;y<H;y++){
            double v=1-y/(double)(H-1);
            fade[y]=(float)(v*v*(2-v));
            for(int x=0;x<W;x++){
                int i=y*W+x;
                angle[i]=(ushort)Math.Round(1024+240*(x-350.0)/(y+90));
                mist[i]=(float)(.09*Bell((x-94)/220.0)+.33*Bell((x-293+y*.38)/114.0)+.32*Bell((x-306)/62.0)*Math.Exp(-y/21.0));
            }
        }
        Render(0);
    }
    void Ray(double slope,double spread,double weight){
        double mid=1024+240*slope,width=spread*240;
        int end=Math.Min(N,(int)(mid+width*3)+1);
        for(int i=Math.Max(0,(int)(mid-width*3));i<end;i++)
            field[i]+=(float)(weight*Bell((i-mid)/width));
    }
    public void Render(double seconds){
        double t=seconds*Math.PI/4, a=Math.Sin(t),b=Math.Sin(t+.9),c=Math.Cos(t*2+.3);
        Array.Clear(field,0,N);
        Ray(-1.46+.16*a,.19,.17+.06*b);
        Ray(-1.14+.10*b,.075,.23+.04*c);
        Ray(-.98+.11*b,.036,.08);
        Ray(-.78+.12*a,.135,.36+.08*c);
        Ray(-.68+.10*a,.039,.12);
        Ray(-.45+.075*b,.18,.27-.08*a);
        Ray(-.31+.092*b,.062,.35-.06*c);
        Ray(-.22+.08*b,.022,.08);
        Ray(-.06+.10*a,.11,.30+.07*b);
        Ray(.16+.09*c,.054,.15);
        Ray(.32+.09*c,.12,.11);
        for(int y=0,i=0;y<H;y++){
            float scale=fade[y]*890;
            for(int x=0;x<W;x++,i++)
                rgba[i]=ramp[Math.Min(1023,(int)(scale*(mist[i]+field[angle[i]])))];
        }
        var data=Image.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,Image.PixelFormat);
        try{Marshal.Copy(rgba,0,data.Scan0,rgba.Length);}finally{Image.UnlockBits(data);}
    }
    public void Dispose(){Image.Dispose();}
}
