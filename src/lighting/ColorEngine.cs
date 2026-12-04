using System;
using System.Diagnostics;
namespace Mach {
internal sealed class Transition {
    uint[] before;
    long start;
    int last=-1,kind,length;
    public bool Active {get{return before!=null;}}
    public void Begin(uint[] previous,int mode,int shape,int milliseconds){
        if(mode==last)return;
        before=last<0 || milliseconds==0?null:(uint[])previous.Clone();
        last=mode;kind=shape;length=milliseconds;start=Stopwatch.GetTimestamp();
    }
    public void Blend(uint[] pixels,bool on){
        if(before==null)return;
        double t=(Stopwatch.GetTimestamp()-start)*1000.0/(Stopwatch.Frequency*length);
        if(t>=1 || !on){before=null;return;}
        double weight=t;
        if(kind==3)weight=t*t*(3-2*t);
        if(kind==4)weight=(1-Math.Cos(Math.PI*t))/2;
        for(int i=0;i<pixels.Length;i++){
            uint from=before[i],to=pixels[i],value=0;
            for(int shift=0;shift<=16;shift+=8){
                double a=(from>>shift)&255,b=(to>>shift)&255;
                double channel=kind==1?b*t:kind==2?(t<0.5?a*(1-2*t):b*(2*t-1)):kind==5?Math.Sqrt(a*a*(1-t)+b*b*t):a+(b-a)*weight;
                value|=(uint)Math.Round(channel)<<shift;
            }pixels[i]=value;
        }
    }
}
internal sealed class Calibration{
    internal readonly bool IsDefault;
    readonly byte[][] table={new byte[256],new byte[256],new byte[256]};
    static readonly int[][] Orders={new[]{0,1,2},new[]{0,2,1},new[]{1,0,2},new[]{1,2,0},new[]{2,0,1},new[]{2,1,0}};
    readonly int[] order;
    public Calibration(int r,int g,int b,int gamma,int limit,int permutation){
        IsDefault=r==100 && g==100 && b==100 && gamma==100 && limit==100 && permutation==0;
        order=Orders[permutation];int[] gains={r,g,b};
        for(int c=0;c<3;c++)for(int i=0;i<=255;i++)table[c][i]=(byte)Math.Round(255*Math.Min(limit/100.0,Math.Pow(i/255.0,gamma/100.0)*gains[c]/100.0));
    }
    public Windows.UI.Color Apply(uint p){
        var r=table[0][(p>>16)&255];var g=table[1][(p>>8)&255];var b=table[2][p&255];
        return Windows.UI.Color.FromArgb(255,Select(order[0],r,g,b),Select(order[1],r,g,b),Select(order[2],r,g,b));
    }
    static byte Select(int n,byte r,byte g,byte b){return n==0?r:n==1?g:b;}
}
}
