using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Collections.Generic;
using Windows.UI;
namespace Mach {
internal sealed class SdkCommandException:IOException {
    internal readonly int Status;
    internal SdkCommandException(int command,int status):base("OpenRGB command "+command+" · status "+status){Status=status;}
}

internal sealed class SdkInventory {
    internal uint[] Ids;
    internal Lamp[] Devices;
    internal string Issue;
}

// Local OpenRGB protocol 6. Device IDs remain valid for this server session.
internal sealed class SdkConnection:IDisposable{
    readonly TcpClient client=new TcpClient();
    BinaryReader reader;
    BinaryWriter writer;
    internal SdkConnection(){
        try{
            var connect=client.ConnectAsync(IPAddress.Loopback,6742);
            if(!connect.Wait(1200))throw new TimeoutException();
            client.NoDelay=true;client.ReceiveTimeout=1500;client.SendTimeout=1500;
            var stream=client.GetStream();reader=new BinaryReader(stream);writer=new BinaryWriter(stream);
            var negotiated=Request(0,40,BitConverter.GetBytes(6),false);
            if(negotiated.Length!=4 || BitConverter.ToUInt32(negotiated,0)<6)throw new NotSupportedException();
        }catch{client.Close();throw;}
    }
    internal byte[] Request(uint id,int command,byte[] data,bool ack){
        writer.Write(0x4247524f);writer.Write(id);writer.Write(command);writer.Write(data.Length);writer.Write(data);writer.Flush();
        for(int i=0;i<96;i++){
            if(reader.ReadUInt32()!=0x4247524f)throw new InvalidDataException();
            uint device=reader.ReadUInt32();int kind=reader.ReadInt32(),length=reader.ReadInt32();
            if(length<0 || length>4*1024*1024)throw new InvalidDataException();
            byte[] payload=reader.ReadBytes(length);if(payload.Length!=length)throw new EndOfStreamException();
            if(device!=id)continue;
            if(kind==10 && length==8 && BitConverter.ToInt32(payload,0)==command){
                int status=BitConverter.ToInt32(payload,4);
                if(status!=0)throw new SdkCommandException(command,status);
                if(ack)return payload;
            }
            if(!ack && kind==command)return payload;
        }throw new InvalidDataException();
    }
    internal uint[] ReadDeviceIds(){
        var data=Request(0,0,new byte[0],false);
        if(data.Length<4)throw new InvalidDataException();
        uint count=BitConverter.ToUInt32(data,0);
        if(count>512 || data.Length!=4+count*4)throw new InvalidDataException();
        var ids=new uint[count];
        for(int i=0;i<ids.Length;i++)ids[i]=BitConverter.ToUInt32(data,4+i*4);
        if(ids.Distinct().Count()!=ids.Length)throw new InvalidDataException("Duplicate OpenRGB controller IDs");
        return ids;
    }
    public void Dispose(){client.Close();}
}
internal sealed class ControllerMode{
    internal string Name;
    internal byte[] Payload;
}
internal sealed class SdkZone{
    internal string Name;
    internal int Min,Max,Count,Start=-1;
}
internal sealed class OpenController:IDisposable{
    internal uint Id;
    internal string Name,Vendor,Serial,Location;
    internal int Count,Type;
    internal SdkZone[] Zones;
    internal ControllerMode[] Modes;
    internal bool Direct;
    internal string Native;
    readonly object gate=new object();
    SdkConnection pipe;
    string current;
    byte[] buffer;
    static string Text(BinaryReader r){
        int size=r.ReadUInt16();byte[] b=r.ReadBytes(size);if(b.Length!=size)throw new EndOfStreamException();
        return Encoding.UTF8.GetString(b).TrimEnd('\0');
    }
    static void Skip(BinaryReader r,int count){var s=r.BaseStream;if(count<0 || count>s.Length-s.Position)throw new InvalidDataException();s.Position+=count;}
    static ControllerMode[] ReadModes(BinaryReader r,byte[] packet){
        int count=r.ReadUInt16();r.ReadInt32();return ModeEntries(r,packet,count);
    }
    static ControllerMode[] ModeEntries(BinaryReader r,byte[] packet,int count){
        var result=new ControllerMode[count];
        for(int i=0;i<count;i++){
            int start=(int)r.BaseStream.Position;string name=Text(r);
            Skip(r,11*4);Skip(r,r.ReadUInt16()*4);
            var payload=new byte[r.BaseStream.Position-start];Array.Copy(packet,start,payload,0,payload.Length);
            result[i]=new ControllerMode{Name=name,Payload=payload};
        }return result;
    }
    internal static OpenController Parse(uint id,byte[] packet){
        var c=new OpenController{Id=id};
        using(var r=new BinaryReader(new MemoryStream(packet))){
            if(r.ReadUInt32()!=packet.Length)throw new InvalidDataException();
            c.Type=r.ReadInt32();c.Name=Text(r);c.Vendor=Text(r);Text(r);Text(r);c.Serial=Text(r);c.Location=Text(r);
            c.Modes=ReadModes(r,packet);int zones=r.ReadUInt16();c.Zones=new SdkZone[zones];
            for(int i=0;i<zones;i++){
                string name=Text(r);r.ReadInt32();
                var zone=new SdkZone{Name=name,Min=r.ReadInt32(),Max=r.ReadInt32(),Count=r.ReadInt32()};
                if(zone.Count<0 || zone.Count>ushort.MaxValue)throw new InvalidDataException("Invalid OpenRGB zone size");
                c.Zones[i]=zone;
                Skip(r,r.ReadUInt16());int segments=r.ReadUInt16();
                for(int k=0;k<segments;k++){Text(r);Skip(r,12);Skip(r,r.ReadUInt16());Skip(r,4);}
                Skip(r,8);ModeEntries(r,packet,r.ReadUInt16());Text(r);
            }
            int ledsCount=r.ReadUInt16();for(int i=0;i<ledsCount;i++)Text(r);
            c.Count=r.ReadUInt16();Skip(r,c.Count*4);
            int displayNames=r.ReadUInt16();
            for(int i=0;i<displayNames;i++)Text(r);
            r.ReadUInt32();
            Text(r);
            Skip(r,r.ReadInt32());
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Unexpected OpenRGB device data");
            if(c.Count!=ledsCount)c.Count=0;
            if(c.Zones.Sum(z=>(long)z.Count)==c.Count){
                int offset=0;
                foreach(var zone in c.Zones){zone.Start=offset;offset+=zone.Count;}
            }
            c.Direct=c.Count>0 && c.Modes.Any(m=>string.Equals(m.Name,"Direct",StringComparison.OrdinalIgnoreCase)
                || string.Equals(m.Name,"Custom",StringComparison.OrdinalIgnoreCase));
            return c;
        }
    }
    internal static SdkInventory Discover(){
        using(var conn=new SdkConnection()){
            var ids=conn.ReadDeviceIds();
            var lamps=new List<Lamp>();
            var failed=new List<string>();
            foreach(uint id in ids){
                byte[] payload;
                try{payload=conn.Request(id,1,BitConverter.GetBytes(6),false);}
                catch(SdkCommandException ex){
                    failed.Add(id+" · status "+ex.Status);
                    continue;
                }
                OpenController c;
                try{c=Parse(id,payload);}
                catch(InvalidDataException){failed.Add(id+" · invalid data");continue;}
                catch(EndOfStreamException){failed.Add(id+" · incomplete data");continue;}
                string key="OpenRGB/"+c.Vendor+"/"+c.Name+"/"+c.Serial+"/"+c.Location;
                if(lamps.Any(x=>x.Id==key))key+="/"+id;
                int length=Math.Max(1,c.Count);
                lamps.Add(new Lamp{Id=key,Name=c.Name,Model=c.Name,Manufacturer=c.Vendor,Remote=c,Count=length,
                    Interval=c.Type==1?100:34,Pixels=new uint[length],Colors=new Color[length],Included=c.Direct});
            }
            return new SdkInventory{Ids=ids,Devices=lamps.ToArray(),
                Issue=failed.Count>0?"OpenRGB · "+string.Join(", ",failed):null};
        }
    }
    internal bool SameLayout(OpenController other){
        return Id==other.Id && Type==other.Type && Name==other.Name && Vendor==other.Vendor &&
            Location==other.Location && Serial==other.Serial && Count==other.Count && Direct==other.Direct &&
            Modes.Select(m=>m.Name).SequenceEqual(other.Modes.Select(m=>m.Name)) &&
            Zones.Length==other.Zones.Length && Zones.Zip(other.Zones,(a,b)=>
                a.Name==b.Name && a.Count==b.Count && a.Min==b.Min && a.Max==b.Max).All(equal=>equal);
    }
    internal void Resize(int index,int number){
        if(index<0 || index>=Zones.Length)throw new ArgumentOutOfRangeException();
        lock(gate){
            if(disposed)throw new ObjectDisposedException("OpenRGB");
            using(var connection=new SdkConnection()){
                var actual=Parse(Id,connection.Request(Id,1,BitConverter.GetBytes(6),false));
                if(!SameLayout(actual))throw new IOException("OpenRGB controller layout changed");
                var z=actual.Zones[index];
                if(z.Name!=Zones[index].Name || number<z.Min || number>z.Max || z.Min==z.Max)throw new ArgumentOutOfRangeException();
                byte[] request=new byte[8];Write32(request,0,index);Write32(request,4,number);
                connection.Request(Id,1000,request,true);
                disposed=true;if(pipe!=null)pipe.Dispose();pipe=null;
            }
        }
    }
    internal void Send(Color[] pixels,bool power,bool identify){
        lock(gate){
            if(disposed)throw new ObjectDisposedException("OpenRGB");
            try{
                LastStatus=0;
                if(pipe==null){
                    pipe=new SdkConnection();
                    var fresh=Parse(Id,pipe.Request(Id,1,BitConverter.GetBytes(6),false));
                    if(!SameLayout(fresh))throw new IOException("OpenRGB controller layout changed");
                    Modes=fresh.Modes;current=null;
                }
                string selected=power && !identify?Native:null;
                if(!power && !Direct)selected=Modes.Select(m=>m.Name).FirstOrDefault(n=>n.Equals("Off",StringComparison.OrdinalIgnoreCase));
                if(!string.IsNullOrEmpty(selected)){
                    if(current==selected)return;
                    int which=Array.FindIndex(Modes,m=>m.Name==selected);if(which<0)throw new InvalidOperationException();
                    var block=Modes[which].Payload;var message=new byte[8+block.Length];
                    Write32(message,0,message.Length);Write32(message,4,which);Buffer.BlockCopy(block,0,message,8,block.Length);
                    pipe.Request(Id,1101,message,true);current=selected;return;
                }
                if(!Direct)throw new NotSupportedException();
                if(current!=":direct"){pipe.Request(Id,1100,new byte[0],true);current=":direct";}
                if(buffer==null){buffer=new byte[6+4*Count];Write32(buffer,0,buffer.Length);buffer[4]=(byte)Count;buffer[5]=(byte)(Count>>8);}
                for(int i=0;i<Count;i++){int p=6+4*i;buffer[p]=pixels[i].R;buffer[p+1]=pixels[i].G;buffer[p+2]=pixels[i].B;}
                pipe.Request(Id,1050,buffer,true);
            }catch(SdkCommandException ex){
                LastStatus=ex.Status;
                Disconnect();
                throw;
            }catch{LastStatus=0;Disconnect();throw;}
        }
    }
    internal volatile int LastStatus;
    void Disconnect(){if(pipe!=null)pipe.Dispose();pipe=null;current=null;}
    static void Write32(byte[] data,int index,int v){for(int i=0;i<4;i++)data[index+i]=(byte)(v>>(8*i));}
    volatile bool disposed;
    internal bool IsDisposed { get { return disposed; } }
    public void Dispose(){lock(gate){disposed=true;Disconnect();}}
}
}

