using System;
using System.Drawing;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
namespace Mach {
internal sealed class Inputs : IDisposable {
    readonly object gate=new object();
    readonly AutoResetEvent wake=new AutoResetEvent(false);
    int requested=-1;
    bool running,disposed;
    public volatile bool Unavailable;
    public event Action Changed;
    public void Select(int mode){
        lock(gate){
            if(disposed)return;
            int next=mode>=13 && mode<=15?mode:-1;
            if(next==requested)return;
            requested=next;Unavailable=false;wake.Set();
            if(!running && next>=0){running=true;new Thread(Run){IsBackground=true,Name="GlowRelay input"}.Start();}
        }
    }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr hdc,int mode);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,int sw,int sh,uint op);
    static void Desktop(Bitmap small,uint[] colors){
        var bounds=Screen.PrimaryScreen.Bounds;
        var source=GetDC(IntPtr.Zero);if(source==IntPtr.Zero)throw new InvalidOperationException();
        try{using(var g=Graphics.FromImage(small)){
            var dest=g.GetHdc();try{SetStretchBltMode(dest,4);
                if(!StretchBlt(dest,0,0,32,4,source,bounds.Left,bounds.Top,bounds.Width,bounds.Height,0xCC0020))throw new InvalidOperationException();
            }finally{g.ReleaseHdc(dest);}
        }}finally{ReleaseDC(IntPtr.Zero,source);}
        for(int x=0;x<32;x++){int r=0,g=0,b=0;for(int y=0;y<4;y++){var c=small.GetPixel(x,y);r+=c.R;g+=c.G;b+=c.B;}
            colors[x]=(uint)((r/4<<16)|(g/4<<8)|b/4);}
    }
    static uint Temperature(){
        double peak=double.NaN;
        using(var q=new ManagementObjectSearcher(@"root\LibreHardwareMonitor","SELECT Identifier,Value FROM Sensor WHERE SensorType='Temperature'")){
            q.Options.Timeout=TimeSpan.FromSeconds(2);
            using(var result=q.Get())foreach(ManagementObject sensor in result)using(sensor){
                var id=Convert.ToString(sensor["Identifier"]);
                if(id.IndexOf("cpu",StringComparison.OrdinalIgnoreCase)<0 && id.IndexOf("gpu",StringComparison.OrdinalIgnoreCase)<0)continue;
                if(sensor["Value"]==null)continue;double v=Convert.ToDouble(sensor["Value"]);
                if(v>=0 && v<=130 && (double.IsNaN(peak)||v>peak))peak=v;
            }
        }
        if(double.IsNaN(peak))throw new InvalidOperationException();
        double h=Math.Max(0,Math.Min(1,(peak-35)/50));return (uint)(((int)(255*h)<<16)|((int)(180*(1-h))<<8)|((int)(200*(1-h))));
    }
    void Report(bool failed){if(Unavailable==failed)return;Unavailable=failed;var notify=Changed;if(notify!=null)notify();}
    void Run(){
        var colors=new uint[32];
        for(;;){
            int mode;
            lock(gate){mode=requested;if(disposed || mode<0){running=false;if(disposed)wake.Dispose();return;}}
            IntPtr audio=IntPtr.Zero;Bitmap bitmap=null;
            try{
                Effects.InputColors(new uint[32]);
                if(mode==13){audio=Effects.AudioStart();if(audio==IntPtr.Zero)throw new InvalidOperationException();}
                if(mode==14)bitmap=new Bitmap(32,4);
                for(;;){
                    lock(gate){if(requested!=mode || disposed)break;}
                    if(mode==13){if(Effects.AudioSample(audio)<0)throw new InvalidOperationException();}
                    else if(mode==14){Desktop(bitmap,colors);Effects.InputColors(colors);}
                    else{uint value=Temperature();for(int i=0;i<32;i++)colors[i]=value;Effects.InputColors(colors);}
                    Report(false);wake.WaitOne(mode==15?3000:mode==14?100:40);
                }
            }catch(Exception){Effects.InputColors(new uint[32]);Report(true);wake.WaitOne(3000);}
            finally{if(bitmap!=null)bitmap.Dispose();if(audio!=IntPtr.Zero)Effects.AudioStop(audio);}
        }
    }
    public void Dispose(){lock(gate){disposed=true;if(running)wake.Set();else wake.Dispose();}}
}
}
