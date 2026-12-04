using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.UI;
using Windows.Devices.Lights;

namespace Mach {
// IT5711 RGB Fusion lighting collection. Only volatile colour and apply reports.
internal sealed class FusionLighting : IDisposable {
    readonly string path;
    internal string Path { get { return path; } }
    static readonly object gate=new object();
    internal FusionLighting(string path){this.path=path;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("hid.dll",SetLastError=true)]
    static extern bool HidD_SetFeature(SafeFileHandle handle,byte[] report,int length);
    [DllImport("hid.dll",SetLastError=true)]
    static extern bool HidD_GetFeature(SafeFileHandle handle,byte[] report,int length);
    bool initialized,disposed;
    SafeFileHandle connection;
    internal string Firmware { get; private set; }
    bool? splitLayout;
    internal bool SupportsSplit { get { return splitLayout==true; } }
    static byte[] Read(SafeFileHandle handle,byte command){
        Command(handle,command);
        var data=new byte[64];data[0]=0xcc;
        if(!HidD_GetFeature(handle,data,data.Length))throw new Win32Exception(Marshal.GetLastWin32Error());
        return data;
    }
    static void Command(SafeFileHandle handle,byte command,byte value=0,byte high=0){
        var report=new byte[64];report[0]=0xcc;report[1]=command;report[2]=value;report[3]=high;Report(handle,report);
    }
    bool windowsMode,supportsWindowsMode;
    internal string OutputPath { get; private set; }
    void Initialize(SafeFileHandle handle){
        if(initialized)return;
        var info=Read(handle,0x60);
        if(info[0]!=0xcc || info[1]!=1)throw new NotSupportedException("Unexpected IT5711 identity");
        Firmware=string.Format("{0}.{1}.{2}.{3} (FWID {3:X2})",info[4],info[5],info[6],info[7]);
        supportsWindowsMode=(info[11]&2)!=0;
        bool split=BitConverter.ToUInt32(info,4)==0x02180000 && BitConverter.ToUInt32(info,56)==0x5711c000;
        if(splitLayout.HasValue && splitLayout.Value!=split)throw new NotSupportedException("IT5711 layout changed");
        splitLayout=split;
        initialized=true;
    }
    bool modeKnown;
    void SelectMode(bool windows){
        if(modeKnown && windowsMode==windows)return;
        if(supportsWindowsMode)Command(connection,0x48,windows?(byte)1:(byte)0);
        if(!windows){Command(connection,0x31);Command(connection,0x32);}
        windowsMode=windows;modeKnown=true;
    }
    SafeFileHandle Open(){return CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0,IntPtr.Zero);}
    internal void Probe(){
        lock(gate){
            using(var handle=Open()){
                if(handle.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
                try{Initialize(handle);}
                finally{initialized=false;}
            }
        }
    }
    static void Report(SafeFileHandle handle,byte[] data){
        if(!HidD_SetFeature(handle,data,data.Length))throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    internal void Send(bool headers,Color colour){Write(headers,false,colour,null,false);}
    internal void SendTogether(Color colour,LampArray array,bool ambient){Write(false,true,colour,array,ambient);}
    void Write(bool headers,bool together,Color colour,LampArray array,bool ambient){
        lock(gate){
            if(disposed)throw new ObjectDisposedException("IT5711");
            try{
                if(connection==null || connection.IsInvalid){
                    connection=Open();
                    if(connection.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
                    initialized=false;modeKnown=false;
                }
                Initialize(connection);
                if(!together && !SupportsSplit)throw new NotSupportedException("Unverified IT5711 zone layout");
                if(together && array!=null && supportsWindowsMode){
                    if(ambient){
                        SelectMode(true);
                        if(!Lighting.IsAvailable(array))throw new UnauthorizedAccessException("Windows Dynamic Lighting");
                        array.SetColor(colour);
                        OutputPath="Windows LampArray";
                        return;
                    }
                    try{
                        if(Lighting.IsAvailable(array)){
                            SelectMode(true);
                            array.SetColor(colour);
                            OutputPath="Windows LampArray";
                            return;
                        }
                    }catch(UnauthorizedAccessException){}catch(COMException){}
                }
                bool takingControl=!modeKnown || windowsMode;
                SelectMode(false);
                // Apply one colour to each output in the group. GlowRelay
                // computes the successive colours for animated effects.
                // Apply separate masks only on the verified split layout.
                int mask=together?0x7ff:headers?0xe0:0x71f;
                // Clear the previous owner's effect slots before a whole-board
                // takeover. Leave other slots alone for individual outputs.
                if(together && takingControl){
                    for(int slot=0;slot<11;slot++)
                        Command(connection,(byte)(slot<8?0x20+slot:0x90+slot-8));
                    Command(connection,0x28,0xff,0x07);
                }
                int slots=together?1:11;
                for(int slot=0;slot<slots;slot++){
                    int zone=together?mask:1<<slot;
                    if((mask&zone)==0)continue;
                    var report=new byte[64];
                    report[0]=0xcc;
                    report[1]=(byte)(slot<8?0x20+slot:0x90+slot-8);
                    report[2]=(byte)zone;
                    report[3]=(byte)(zone>>8);
                    report[11]=1;
                    report[12]=255;
                    report[14]=colour.B;
                    report[15]=colour.G;
                    report[16]=colour.R;
                    Report(connection,report);
                }
                Command(connection,0x28,(byte)mask,(byte)(mask>>8));
                OutputPath="IT5711 HID";
            }catch{
                if(connection!=null)connection.Dispose();
                connection=null;initialized=false;throw;
            }
        }
    }
    public void Dispose(){
        lock(gate){disposed=true;if(connection!=null)connection.Dispose();connection=null;}
    }
    internal void Reconnect(){
        lock(gate){
            if(connection!=null)connection.Dispose();
            connection=null;initialized=false;
        }
    }
}
}
