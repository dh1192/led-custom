using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;
using Windows.UI;

namespace Mach {
[ComImport, Guid("F2C8D5B4-3854-4325-8A4F-FD7C5072E3B9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDramHal {
    [PreserveSig] int Enumerate(IntPtr devices,ref uint count);
}
[ComImport, Guid("61711778-AB59-4026-89E8-7A63422C29C2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDramDevice {
    [PreserveSig] int Describe([MarshalAs(UnmanagedType.BStr)] out string descriptor);
    [PreserveSig] int SetEffect(uint effect,[In,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)] uint[] colours,uint count);
}

internal sealed class DramLighting {
    const string ProgId="ENE_DRAM_AIO.Hal";
    // Enumeration and frame writes share the vendor's memory controller.
    static readonly object bus=new object();
    IDramDevice device;
    readonly uint manual;
    readonly uint[] frame;
    DramLighting(IDramDevice device,uint manual,int count){
        this.device=device;this.manual=manual;frame=new uint[count];
    }
    static void Check(int status){
        if(status!=0)throw new COMException("ENE DRAM HAL returned "+status,status<0?status:unchecked((int)0x80004005));
    }
    internal static bool IsRuntimeRegistered(){
        using(var key=Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(ProgId+@"\CLSID")){
            return key!=null && key.GetValue(null) is string;
        }
    }
    internal sealed class Session : IDisposable {
        IDramHal controller;
        Lamp[] cached;
        bool closed;
        internal bool? IsRegistered { get; private set; }
        internal Lamp[] Discover(){
            lock(bus){
                if(closed)return new Lamp[0];
                if(cached!=null)return cached;
                var type=Type.GetTypeFromProgID(ProgId,false);
                IsRegistered=type!=null;
                if(type==null)return new Lamp[0];
                if(controller==null)controller=(IDramHal)Activator.CreateInstance(type);
                var hal=controller;
                uint count=0;
                Check(hal.Enumerate(IntPtr.Zero,ref count));
                if(count==0 || count>32)return new Lamp[0];
                int capacity=(int)count;
                var pointers=Marshal.AllocHGlobal(capacity*IntPtr.Size);
                for(int i=0;i<capacity;i++)Marshal.WriteIntPtr(pointers,i*IntPtr.Size,IntPtr.Zero);
                try{
                    Check(hal.Enumerate(pointers,ref count));
                    var found=new List<Lamp>();
                    for(int i=0;i<Math.Min(count,(uint)capacity);i++){
                        IntPtr p=Marshal.ReadIntPtr(pointers,i*IntPtr.Size);
                        if(p==IntPtr.Zero)continue;
                        var endpoint=(IDramDevice)Marshal.GetObjectForIUnknown(p);
                        string descriptor;
                        Check(endpoint.Describe(out descriptor));
                        var spec=XElement.Parse(descriptor).Element("device");
                        if(spec==null)continue;
                        string name=(string)spec.Element("name");
                        int leds;
                        if(string.IsNullOrWhiteSpace(name) || !int.TryParse((string)spec.Elements("layout").Elements("led_count").FirstOrDefault(),out leds)
                            || leds<1 || leds>1024)continue;
                        var mode=spec.Elements("supported_effect").Elements("effect").FirstOrDefault(e=>
                            (string)e.Element("name")=="Manual" && (string)e.Element("customized_color")=="1");
                        uint manual;
                        if(mode==null || !uint.TryParse((string)mode.Element("id"),out manual))continue;
                        found.Add(new Lamp{Id="ENE/DRAM/"+name,Name="RAM RGB · "+name,Manufacturer="ENE",Model=name,
                            Count=leds,Interval=100,Pixels=new uint[leds],Colors=new Color[leds],Dram=new DramLighting(endpoint,manual,leds)});
                    }
                    if(found.Count>0)cached=found.ToArray();
                    return cached??new Lamp[0];
                }finally{
                    for(int i=0;i<capacity;i++){
                        IntPtr p=Marshal.ReadIntPtr(pointers,i*IntPtr.Size);
                        if(p!=IntPtr.Zero)Marshal.Release(p);
                    }
                    Marshal.FreeHGlobal(pointers);
                }
            }
        }
        public void Dispose(){
            lock(bus){
                closed=true;
                if(cached!=null)foreach(var lamp in cached){
                    Marshal.ReleaseComObject(lamp.Dram.device);
                    lamp.Dram.device=null;
                }
                cached=null;
                if(controller!=null){Marshal.ReleaseComObject(controller);controller=null;}
            }
        }
    }
    internal void Send(Color[] pixels){
        lock(bus){
            if(device==null)throw new ObjectDisposedException("ENE DRAM");
            for(int i=0;i<frame.Length;i++)
                frame[i]=(uint)(pixels[i].R | pixels[i].G<<8 | pixels[i].B<<16);
            Check(device.SetEffect(manual,frame,(uint)frame.Length));
        }
    }
}
}
