using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.ComponentModel;
namespace Mach {
internal static class Effects {
    internal static readonly string[] English={"Static","Breathing","Rainbow","Rainbow Wave","Color Cycle","Gradient","Meteor","Comet","Ripple","Chase","Scanner","Fire","Sparkle","Audio Reactive","Screen Sync","Temperature Sync","Custom effect"};
    internal static readonly string[] Vietnamese={"Tĩnh","Nhịp thở","Cầu vồng","Sóng cầu vồng","Luân phiên màu","Dải chuyển màu","Sao băng","Sao chổi","Gợn sóng","Chạy đuổi","Quét sáng","Ngọn lửa","Lấp lánh","Theo âm thanh","Theo màn hình","Theo nhiệt độ","Hiệu ứng tùy chỉnh"};
    internal static bool Animated(int id){return id!=0 && id!=5;}
    internal static bool Spatial(int id){return id==3 || id>=5;}
    [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string file,IntPtr reserved,uint flags);
    [DllImport("kernel32",CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate double Clock();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Speed(double rate);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Render([Out]uint[] output,int count,int offset,int total,int effect,uint rgb,double level,double time,int reverse);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate IntPtr Start();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate int Sample(IntPtr ctx);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Stop(IntPtr ctx);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void Input(uint[] colors);
    [StructLayout(LayoutKind.Sequential)] internal struct Layer {
        public int mode;public uint color;public int blend,reverse;
        public double opacity,start,end,from,to,delay,zoneStart,zoneEnd;
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void SetLayers([In]Layer[] layers,int count);
    [StructLayout(LayoutKind.Sequential)] internal struct Options {
        public int wavelength,width,trail,fade,spread,density,intensity,frequency,mirror,seed;
        public uint secondary;public int palette;
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] internal delegate void SetOptions(Options value);
    internal static readonly SetOptions ConfigureOptions;
    internal static readonly SetLayers ConfigureLayers;
    internal static readonly Start AudioStart;
    internal static readonly Sample AudioSample;
    internal static readonly Stop AudioStop;
    internal static readonly Input InputColors;
    internal static readonly Clock Position;
    internal static readonly Speed SetSpeed;
    internal static readonly Render Paint;
    static T Export<T>(IntPtr dll,string name) where T:class {
        return Marshal.GetDelegateForFunctionPointer(GetProcAddress(dll,name),typeof(T)) as T;
    }
    static Effects(){
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("engine.dll"))
        using(var hash=SHA256.Create()){
            var digest=BitConverter.ToString(hash.ComputeHash(input)).Replace("-","");
            var folder=Path.Combine(Path.GetTempPath(),"GlowRelay",digest);
            Directory.CreateDirectory(folder);
            var path=Path.Combine(folder,"effects.dll");
            if(!File.Exists(path)){
                var tmp=Path.Combine(folder,Guid.NewGuid()+".tmp");input.Position=0;
                try {using(var file=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(file);
                    try{File.Move(tmp,path);}catch(IOException){if(!File.Exists(path))throw;}
                } finally {if(File.Exists(tmp))File.Delete(tmp);}
            }
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=digest)throw new InvalidDataException("GlowRelay engine");
                var dll=LoadLibraryEx(path,IntPtr.Zero,0x800);
                if(dll==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastWin32Error());
                ConfigureOptions=Export<SetOptions>(dll,"options");
                ConfigureLayers=Export<SetLayers>(dll,"layers");
                AudioStart=Export<Start>(dll,"audio_start");AudioSample=Export<Sample>(dll,"audio_sample");
                AudioStop=Export<Stop>(dll,"audio_stop");InputColors=Export<Input>(dll,"input_colors");
                Position=Export<Clock>(dll,"position");SetSpeed=Export<Speed>(dll,"speed");Paint=Export<Render>(dll,"render");
            }
        }
    }
}
}



