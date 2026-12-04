using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Windows.Devices.Lights;
using Windows.Devices.Enumeration;
using Windows.UI;

namespace Mach {
public class Lamp {
    internal static bool IsMemoryLamp(Lamp l){
        if(l.Remote!=null)return l.Remote.Type==1;
        return l.Dram!=null || System.Text.RegularExpressions.Regex.IsMatch((l.Name??"")+" "+(l.Model??""),
            @"\b(DRAM|RAM|DIMM|Memory|DDR[345])\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    public string Id, Name, Manufacturer, Model;
    public LampArray Array;
    internal OpenController Remote;
    internal FusionLighting Fusion;
    internal DramLighting Dram;
    internal bool Headers,WindowsChassis;
    internal bool IsChassisController {
        get { return !Headers && (Fusion!=null || (Remote!=null?Remote.Type==0:
            WindowsChassis && !IsMemoryLamp(this) && !HasArgbName(Name) && !HasArgbName(Model))); }
    }
    static readonly System.Text.RegularExpressions.Regex argbName=new System.Text.RegularExpressions.Regex(
        @"(?<![a-z])(fans?|a-?rgb|d[_ -]?led\d*|digital led|addressable(?: rgb| led)?)(?![a-z])",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    static bool HasArgbName(string name){return argbName.IsMatch(name??"");}
    internal bool HasFanOutput {
        get { return !IsMemoryLamp(this) && (Headers || HasArgbName(Name) || HasArgbName(Model) ||
            (Remote!=null && Remote.Zones.Any(z=>HasArgbName(z.Name)))); }
    }
    public volatile bool Included = true;
    public volatile bool Failed;
    public int Count,Interval,Busy,Order;
    public bool Reverse;
    public string Alias;
    public int X=50,Y=50,Phase,Delay;
    public bool Independent;
    public uint LocalColor=0xd7d9cf;
    public int IdentifyIndex=-1;
    internal int IdentifyCount;
    internal uint IdentifyColour;
    internal long IdentifyUntil;
    internal readonly Transition Fade=new Transition();
    internal Calibration Correction=new Calibration(100,100,100,100,100,0);
    internal volatile bool Applied;
    public volatile bool Unavailable;
    public volatile int LastError;
    internal int Failures;
    internal long Next;
    internal int Version=-1;
    internal uint[] Pixels;
    internal Color[] Colors;
    internal int[] Indices;
}
public class Lighting : IDisposable {
    readonly DramLighting.Session dramSession=new DramLighting.Session();
    readonly object ramOutputGate=new object();
    readonly object gate = new object();
    readonly Timer timer;
    Lamp[] lamps = new Lamp[0];
    uint rgb = 0xd7d9cf;
    double brightness = .8,rate=.25;
    bool power = true,reverse,configured;
    int effect,version,frameInterval=40,shape,duration,route;
    public void Options(int transition,int milliseconds,int path){lock(gate){shape=transition;duration=milliseconds;route=path;}}
    public void Identify(Lamp lamp,int index){IdentifyRange(lamp,index,1,0x808080);}
    internal void IdentifyRange(Lamp lamp,int start,int count,uint colour){
        lock(gate){
            if(disposed || !lamps.Contains(lamp) || start<0 || count<=0 || start>lamp.Count-count ||
                (lamp.Remote!=null && !lamp.Remote.Direct))return;
            lamp.IdentifyIndex=start;
            lamp.IdentifyCount=count;
            lamp.IdentifyColour=colour;
            lamp.IdentifyUntil=phase.ElapsedMilliseconds+1200;
            lamp.Failed=false;lamp.Failures=0;lamp.Next=0;
            version++;
            timer.Change(0,Timeout.Infinite);
        }
    }
    readonly System.Diagnostics.Stopwatch phase = System.Diagnostics.Stopwatch.StartNew();
    public event Action Changed;
    public event Action InventoryChanged;
    DeviceWatcher watcher;
    volatile bool enumerated;
    internal bool UseOpenRgb;
    internal bool UseEneRam=true;
    internal string DiscoveryIssue { get; private set; }
    internal string RamDiscoveryIssue { get; private set; }
    internal string SdkIssue { get; private set; }
    internal bool? SdkConnected { get; private set; }
    uint[] sdkIds;
    internal bool? EneRegistered { get { return UseEneRam?dramSession.IsRegistered:null; } }
    internal bool EneRuntimeAppeared(){return EneRegistered==false && DramLighting.IsRuntimeRegistered();}
    public void Watch() {
        if (watcher != null) return;
        watcher = DeviceInformation.CreateWatcher(LampArray.GetDeviceSelector());
        watcher.Added += (w,d) => InventoryUpdate();
        watcher.Removed += (w,d) => InventoryUpdate();
        watcher.EnumerationCompleted += (w,d) => { enumerated = true; InventoryUpdate(); };
        watcher.Updated += (w,d) => { if(d.Properties.ContainsKey("System.Devices.InterfaceEnabled"))InventoryUpdate(); };
        watcher.Start();
    }
    void InventoryUpdate() {
        var notify = InventoryChanged;
        if (enumerated && notify != null) notify();
    }
    public Lighting() { timer = new Timer(Frame); }
    static Task<T> Result<T>(Windows.Foundation.IAsyncOperation<T> operation) {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        operation.Completed = (op, status) => {
            try { completion.TrySetResult(op.GetResults()); }
            catch (Exception ex) { completion.TrySetException(ex); }
        };
        return completion.Task;
    }
    static async Task<T> Timed<T>(Windows.Foundation.IAsyncOperation<T> operation){
        var work=Result(operation);
        if(await Task.WhenAny(work,Task.Delay(4500))!=work){
            try{operation.Cancel();}catch(System.Runtime.InteropServices.COMException){}
            throw new TimeoutException();
        }
        return await work;
    }
    static string Property(DeviceInformation info,string key){
        object value;
        return info.Properties.TryGetValue(key,out value)?Convert.ToString(value):null;
    }
    public async Task<Lamp[]> Scan() {
        DiscoveryIssue=null;
        RamDiscoveryIssue=null;
        SdkIssue=null;
        SdkConnected=null;
        sdkIds=null;
        var list = new List<Lamp>();
        string[] keys={"System.Devices.Manufacturer","System.Devices.ModelName"};
        IEnumerable<DeviceInformation> devices=new DeviceInformation[0];
        try{devices=await Timed(DeviceInformation.FindAllAsync(LampArray.GetDeviceSelector(),keys));}
        catch(Exception ex){
            if(!IsDiscoveryFailure(ex))throw;
            DiscoveryIssue="LampArray · 0x"+ex.HResult.ToString("X8");
        }
        FusionLighting fusion=null;
        try{
            string selector=Windows.Devices.HumanInterfaceDevice.HidDevice.GetDeviceSelector(0xff89,0xcc,0x048d,0x5711);
            var endpoints=await Timed(DeviceInformation.FindAllAsync(selector));
            if(endpoints.Count==1){
                var path=endpoints[0].Id;
                lock(gate)fusion=lamps.Where(l=>!l.Failed).Select(l=>l.Fusion).FirstOrDefault(f=>f!=null && f.Path==path);
                if(fusion==null){
                    var candidate=new FusionLighting(path);
                    await Task.Run(()=>candidate.Probe());
                    fusion=candidate;
                }
            }
        }catch(Exception ex){
            if(!IsDiscoveryFailure(ex) && !(ex is System.ComponentModel.Win32Exception) && !(ex is NotSupportedException))throw;
            DiscoveryIssue="IT5711 · 0x"+ex.HResult.ToString("X8");
        }
        string attachedInterface=null;
        if(fusion!=null){
            var boardInterface=devices.FirstOrDefault(d=>d.Id.IndexOf("VID_048D&PID_5711&MI_00",StringComparison.OrdinalIgnoreCase)>=0);
            LampArray array=null;
            if(boardInterface!=null){
                try{array=await Timed(LampArray.FromIdAsync(boardInterface.Id));}
                catch(Exception ex){if(!IsDiscoveryFailure(ex))throw;}
            }
            // Keep multi-address Windows devices on their standard backend.
            if(array==null || array.LampCount<=1){
                if(boardInterface!=null)attachedInterface=boardInterface.Id;
                foreach(bool headers in fusion.SupportsSplit?new[]{false,true}:new[]{false}){
                    string id="Fusion/IT5711/"+(headers?"argb":"board");
                    Lamp known;
                    lock(gate){known=Array.Find(lamps,l=>l.Id==id && l.Fusion==fusion && !l.Failed);}
                    var lamp=known??new Lamp{Id=id,Name=headers?"IT5711 ARGB Fan":"GIGABYTE Mainboard",Fusion=fusion,Headers=headers,
                        Count=1,Interval=67,Manufacturer="GIGABYTE",Pixels=new uint[1],Colors=new Color[1]};
                    if(!headers && lamp.Array==null && array!=null && array.LampCount==1){
                        lamp.Array=array;
                        if(known!=null)Observe(lamp,true);
                    }
                    list.Add(lamp);
                }
            }
        }
        foreach (var info in devices) {
            try {
                if(info.Id==attachedInterface)continue;
                Lamp existing;lock(gate){existing=Array.Find(lamps,l=>l.Id==info.Id && l.Fusion==null && !l.Failed);}
                if(existing!=null){list.Add(existing);continue;}
                var array = await Timed(LampArray.FromIdAsync(info.Id));
                if (array != null && array.LampCount>0) {
                    int count=array.LampCount;
                    var lamp=new Lamp {Id=info.Id,Name=info.Name,Array=array,Count=count,Manufacturer=Property(info,keys[0]),Model=Property(info,keys[1]),
                        WindowsChassis=array.LampArrayKind==LampArrayKind.Chassis,
                        Interval=Math.Max(1,(int)Math.Ceiling(array.MinUpdateInterval.TotalMilliseconds)),
                        Pixels=new uint[count],Colors=new Color[count],Indices=Enumerable.Range(0,count).ToArray()};
                    list.Add(lamp);
                }
            } catch(Exception ex){
                if(!IsDiscoveryFailure(ex))throw;
                DiscoveryIssue="LampArray · 0x"+ex.HResult.ToString("X8");
            }
        }
        if(UseEneRam && !list.Any(Lamp.IsMemoryLamp)){
            try{
                var memory=await Task.Run(()=>dramSession.Discover());
                list.AddRange(memory);
            }catch(Exception ex){
                if(!(ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException ||
                    ex is System.Xml.XmlException || ex is UnauthorizedAccessException))throw;
                RamDiscoveryIssue="ENE HAL · 0x"+ex.HResult.ToString("X8");
            }
        }
        var sdk=await ScanSdk();
        if(sdk==null || sdk.Length==0)return await Publish(list.ToArray());
        var selected=SelectSdkDevices(list,sdk,UseOpenRgb);
        foreach(var device in sdk)if(!selected.Contains(device))device.Remote.Dispose();
        return await Publish(selected);
    }
    static bool IsSdkFailure(Exception ex){
        return ex is System.IO.IOException || ex is System.IO.InvalidDataException || ex is System.Net.Sockets.SocketException ||
            ex is TimeoutException || ex is AggregateException || ex is NotSupportedException;
    }
    async Task<Lamp[]> ScanSdk(){
        try{
            var inventory=await Task.Run(()=>OpenController.Discover());
            sdkIds=inventory.Ids;
            SdkIssue=inventory.Issue;
            SdkConnected=true;
            return inventory.Devices;
        }catch(Exception ex){
            if(!IsSdkFailure(ex))throw;
            SdkIssue="OpenRGB · "+ex.GetType().Name;
            SdkConnected=false;
            return null;
        }
    }
    internal async Task<bool> SdkInventoryChanged(){
        if(!SdkConnected.HasValue)return false;
        var previous=sdkIds;
        try{
            var ids=await Task.Run(()=>{using(var connection=new SdkConnection())return connection.ReadDeviceIds();});
            return previous==null || !previous.SequenceEqual(ids);
        }catch(Exception ex){
            if(!IsSdkFailure(ex))throw;
            return previous!=null;
        }
    }
    static bool IsDiscoveryFailure(Exception ex){
        return ex is System.Runtime.InteropServices.COMException || ex is UnauthorizedAccessException || ex is TimeoutException;
    }
    static readonly System.Text.RegularExpressions.Regex usbProduct=new System.Text.RegularExpressions.Regex(
        @"vid_[0-9a-f]{4}&pid_[0-9a-f]{4}",System.Text.RegularExpressions.RegexOptions.IgnoreCase |
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    static bool MatchesSdkController(Lamp local,Lamp remote){
        if(remote.IsChassisController && (local.IsChassisController || local.Fusion!=null))return true;
        var localProduct=usbProduct.Match((local.Fusion==null?local.Id:local.Fusion.Path)??"");
        var remoteProduct=usbProduct.Match(remote.Remote.Location??"");
        if(localProduct.Success && remoteProduct.Success)
            return localProduct.Value.Equals(remoteProduct.Value,StringComparison.OrdinalIgnoreCase);
        return (SameDeviceName(local.Model,remote.Name) || SameDeviceName(local.Name,remote.Name)) &&
            (string.IsNullOrWhiteSpace(local.Manufacturer) || string.IsNullOrWhiteSpace(remote.Manufacturer) ||
             local.Manufacturer.Equals(remote.Manufacturer,StringComparison.OrdinalIgnoreCase));
    }
    static bool SameDeviceName(string local,string remote){
        return !string.IsNullOrWhiteSpace(local) && !string.IsNullOrWhiteSpace(remote) &&
            local.Trim().Equals(remote.Trim(),StringComparison.OrdinalIgnoreCase);
    }
    internal static Lamp[] SelectSdkDevices(IEnumerable<Lamp> native,Lamp[] sdk,bool preferSdk){
        var local=native.ToArray();
        // DIMM identities reported by ENE, LampArray and the SDK do not share a common key.
        // Pick one RAM provider and resolve non-RAM devices independently.
        bool sdkMemory=!local.Any(Lamp.IsMemoryLamp) || (preferSdk && sdk.Any(l=>Lamp.IsMemoryLamp(l) && l.Remote.Direct));
        var selected=local.Where(l=>Lamp.IsMemoryLamp(l)?!sdkMemory:
            !preferSdk || !sdk.Any(candidate=>!Lamp.IsMemoryLamp(candidate) && candidate.Remote.Direct &&
                MatchesSdkController(l,candidate))).ToList();
        var chosenNative=selected.ToArray();
        selected.AddRange(sdk.Where(l=>Lamp.IsMemoryLamp(l)?sdkMemory:
            !chosenNative.Any(candidate=>!Lamp.IsMemoryLamp(candidate) && MatchesSdkController(candidate,l))));
        return selected.ToArray();
    }
    async Task<Lamp[]> Publish(Lamp[] list){
        Lamp[] retired;
        Lamp[] result;
        lock (gate) {
            if(!disposed)for(int i=0;i<list.Length;i++){
                var fresh=list[i];
                if(fresh.Remote==null)continue;
                var previous=Array.Find(lamps,l=>l.Id==fresh.Id && l.Remote!=null && !l.Remote.IsDisposed &&
                    !l.Failed && l.Remote.SameLayout(fresh.Remote));
                if(previous!=null){fresh.Remote.Dispose();list[i]=previous;}
            }
            retired=disposed?list:lamps.Where(old=>!list.Contains(old)).ToArray();
            result=disposed?new Lamp[0]:list;
            if(!disposed){
                foreach(var old in retired)Observe(old,false);
                foreach(var device in list){
                    if(lamps.Contains(device))continue;
                    var previous=Array.Find(lamps,old=>old.Id==device.Id);
                    if(previous!=null)device.Included=previous.Included;
                    Observe(device,true);
                }
                lamps=list;
            }
        }
        if(retired.Length>0)await Task.Run(()=>{
            foreach(var remote in retired.Where(l=>l.Remote!=null))remote.Remote.Dispose();
            foreach(var controller in retired.Select(l=>l.Fusion).Where(f=>f!=null && !result.Any(l=>l.Fusion==f)).Distinct())controller.Dispose();
        });
        return result;
    }
    internal void ReconnectFusion(){
        FusionLighting[] controllers;
        lock(gate)controllers=lamps.Select(l=>l.Fusion).Where(f=>f!=null).Distinct().ToArray();
        foreach(var controller in controllers)controller.Reconnect();
    }
    static readonly bool hasAvailability=Windows.Foundation.Metadata.ApiInformation.IsPropertyPresent("Windows.Devices.Lights.LampArray","IsAvailable");
    static readonly bool hasAvailabilityEvent=Windows.Foundation.Metadata.ApiInformation.IsEventPresent("Windows.Devices.Lights.LampArray","AvailabilityChanged");
    internal static bool IsAvailable(LampArray array){return !hasAvailability || ReadAvailability(array);}
    [MethodImpl(MethodImplOptions.NoInlining)]
    static bool ReadAvailability(LampArray array){return array.IsAvailable;}
    void Observe(Lamp lamp,bool subscribe){
        if(lamp.Array==null || !hasAvailabilityEvent)return;
        try{ObserveAvailability(lamp.Array,subscribe);}
        catch(System.Runtime.InteropServices.COMException){}catch(MissingMethodException){}
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    void ObserveAvailability(LampArray array,bool subscribe){
        if(subscribe)array.AvailabilityChanged+=Availability;
        else array.AvailabilityChanged-=Availability;
    }
    void Availability(LampArray source,object args){
        lock(gate){
            if(disposed)return;
            var owner=Array.Find(lamps,l=>object.ReferenceEquals(l.Array,source));
            if(owner==null)return;
            foreach(var l in lamps)if(l==owner || (owner.Fusion!=null && l.Fusion==owner.Fusion)){
                l.Failed=false;l.Failures=0;l.Version=-1;l.Next=0;l.Applied=false;
            }
            if(configured)timer.Change(0,Timeout.Infinite);
        }
    }
    public void RetryUnavailable(){
        lock(gate){
            if(disposed)return;
            bool retry=false;
            foreach(var l in lamps)if(l.Failed){l.Failed=false;l.Failures=0;l.Version=-1;l.Next=0;retry=true;}
            if(retry)timer.Change(0,Timeout.Infinite);
        }
    }    public void Apply(uint color,double level,bool on,int mode,double speed,bool backwards,int fps) {
        lock(gate) {
            if(disposed)return;
            configured=true;rgb=color;brightness=level;power=on;effect=mode;reverse=backwards;
            frameInterval=(int)Math.Ceiling(1000.0/fps);
            Effects.SetSpeed(speed);rate=speed;version++;
            lamps=lamps.OrderBy(l=>{
                switch(route){case 1:return l.X;case 2:return l.Y;case 3:return -l.Y;
                    case 4:return (l.X-50)*(l.X-50)+(l.Y-50)*(l.Y-50);
                    case 5:return -((l.X-50)*(l.X-50)+(l.Y-50)*(l.Y-50));
                    case 6:return (int)(1000*Math.Atan2(l.Y-50,l.X-50));default:return l.Order;}
            }).ToArray();
            timer.Change(0,Timeout.Infinite);
        }
    }
    bool pairedLastFrame;
    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    static extern int GetCurrentPackageFullName(ref int length,IntPtr name);
    internal static bool HasPackageIdentity(){
        int length=0;
        return GetCurrentPackageFullName(ref length,IntPtr.Zero)==122;
    }
    readonly bool ambientController=HasPackageIdentity();
    internal bool HasAmbientIdentity { get { return ambientController; } }
    bool foreground;
    internal void SetForeground(bool active){
        lock(gate){
            if(disposed || foreground==active)return;
            foreground=active;
            foreach(var lamp in lamps.Where(l=>l.Fusion!=null)){
                lamp.Version=-1;lamp.Next=0;lamp.Failures=0;lamp.Failed=false;
            }
            if(configured)timer.Change(0,Timeout.Infinite);
        }
    }
    static bool CanShareColour(Lamp l){
        return l!=null && l.Included && !l.Independent && !l.Failed && l.IdentifyIndex<0 &&
            !l.Reverse && l.Phase==0 && l.Delay==0 && l.Correction.IsDefault;
    }
    void Frame(object state) {
        lock(gate) {
            if(disposed)return;
            if(!configured)return;
            var board=Array.Find(lamps,l=>l.Fusion!=null && !l.Headers);
            var fan=Array.Find(lamps,l=>l.Fusion!=null && l.Headers);
            bool paired=CanShareColour(board) && CanShareColour(fan) && board.Fusion==fan.Fusion;
            if(paired!=pairedLastFrame){
                if(board!=null)board.Version=-1;
                if(fan!=null)fan.Version=-1;
                pairedLastFrame=paired;
            }
            int total=0,offset=0;
            foreach(var lamp in lamps)if((!paired || lamp!=fan) && (lamp.Included || lamp.Independent || lamp.IdentifyIndex>=0) && !lamp.Failed)total+=lamp.Count;
            if(total==0)return;
            long now=phase.ElapsedMilliseconds;
            double position=Effects.Position();
            bool again=false;
            foreach(var lamp in lamps) {
                if(paired && lamp==fan)continue;
                if((!lamp.Included && !lamp.Independent && lamp.IdentifyIndex<0) || lamp.Failed)continue;
                var peer=paired && lamp==board?fan:null;
                var outputArray=(foreground || ambientController)?lamp.Array:null;
                int start=offset;offset+=lamp.Count;
                bool identifying=lamp.IdentifyIndex>=0 && now<lamp.IdentifyUntil;
                if(!identifying && lamp.IdentifyIndex>=0){lamp.IdentifyIndex=-1;lamp.Version=-1;}
                bool dynamic=identifying || lamp.Fade.Active || (power && !lamp.Independent && Effects.Animated(effect) && (lamp.Remote==null || string.IsNullOrEmpty(lamp.Remote.Native)));
                if(!dynamic && lamp.Version==version)continue;
                again=true;
                if(now<lamp.Next || Interlocked.CompareExchange(ref lamp.Busy,1,0)!=0)continue;
                if(peer!=null && Interlocked.CompareExchange(ref peer.Busy,1,0)!=0){
                    Interlocked.Exchange(ref lamp.Busy,0);continue;
                }
                lamp.Next=now+lamp.Interval;lamp.Version=version;
                if(peer!=null)peer.Version=version;
                bool enabled=power;
                int mode=lamp.Independent?0:effect;uint color=lamp.Independent?lamp.LocalColor:rgb;
                int testIndex=identifying?lamp.IdentifyIndex:-1;
                int testCount=lamp.IdentifyCount;
                uint testColour=lamp.IdentifyColour;
                int transition=shape,ms=duration,canvas=route==7?lamp.Count:total,origin=route==7?0:start;
                var correction=lamp.Correction;
                double sampleTime=position+lamp.Phase/100.0-lamp.Delay/1000.0*rate;
                double gain=power?brightness:0;bool backwards=reverse,flip=lamp.Reverse;
                ThreadPool.QueueUserWorkItem(delegate {
                    try {
                        lamp.Unavailable=false;
                        if(lamp.Fusion==null && lamp.Array!=null)lamp.Unavailable=!IsAvailable(lamp.Array);
                        if(lamp.Unavailable)throw new UnauthorizedAccessException();
                        lamp.Fade.Begin(lamp.Pixels,mode,transition,ms);
                        Effects.Paint(lamp.Pixels,lamp.Count,origin,canvas,mode,color,gain,sampleTime,backwards?1:0);
                        lamp.Fade.Blend(lamp.Pixels,gain>0);
                        for(int i=0;i<lamp.Count;i++){
                            uint p=lamp.Pixels[flip?lamp.Count-1-i:i];
                            lamp.Colors[i]=correction.Apply(testIndex>=0?(i>=testIndex && i-testIndex<testCount?testColour:0u):p);
                        }
                        if(peer!=null){
                            lamp.Fusion.SendTogether(lamp.Colors[0],outputArray,ambientController);
                            peer.Pixels[0]=lamp.Pixels[0];peer.Colors[0]=lamp.Colors[0];
                            peer.Failures=0;peer.LastError=0;peer.Applied=true;
                        }
                        else if(lamp.Dram!=null || (lamp.Remote!=null && lamp.Remote.Type==1)){
                            lock(ramOutputGate){
                                lock(gate){if(disposed || !lamps.Contains(lamp))return;}
                                if(lamp.Dram!=null)lamp.Dram.Send(lamp.Colors);
                                else lamp.Remote.Send(lamp.Colors,enabled,testIndex>=0);
                            }
                        }
                        else if(lamp.Fusion!=null){
                            if(lamp.Fusion.SupportsSplit)lamp.Fusion.Send(lamp.Headers,lamp.Colors[0]);
                            else lamp.Fusion.SendTogether(lamp.Colors[0],outputArray,ambientController);
                        }
                        else if(lamp.Remote!=null)lamp.Remote.Send(lamp.Colors,enabled,testIndex>=0);
                        else if(lamp.Count==1)lamp.Array.SetColor(lamp.Colors[0]);
                        else lamp.Array.SetColorsForIndices(lamp.Colors,lamp.Indices);
                        lamp.Failures=0;lamp.LastError=0;
                        if(!lamp.Applied){lamp.Applied=true;var notify=Changed;if(notify!=null)notify();}
                    } catch(Exception ex){
                        lock(gate){
                            if(ex is UnauthorizedAccessException && lamp.Array!=null)lamp.Unavailable=true;
                            lamp.Applied=false;lamp.LastError=ex.HResult;lamp.Failures++;lamp.Version=-1;
                            lamp.Failed=lamp.Failures>=3;
                            if(peer!=null){
                                peer.Applied=false;peer.LastError=lamp.LastError;
                                peer.Version=-1;peer.Failures=lamp.Failures;peer.Failed=lamp.Failed;
                            }
                            if(!disposed && !lamp.Failed){
                                lamp.Next=phase.ElapsedMilliseconds+500*lamp.Failures;
                                timer.Change(frameInterval,Timeout.Infinite);
                            }
                        }
                        var notify=Changed;if(notify!=null)notify();
                    }
                    finally{if(peer!=null)Interlocked.Exchange(ref peer.Busy,0);Interlocked.Exchange(ref lamp.Busy,0);}
                });
            }
            if(again)timer.Change(frameInterval,Timeout.Infinite);
        }
    }
    public void TryBlackout(int budgetMs){
        Lamp[] targets;
        lock(gate){if(disposed || !configured)return;
            targets=lamps.Where(l=>l.Applied && (l.Included || l.Independent)).ToArray();
            if(targets.Length==0)return;
            power=false;version++;timer.Change(0,Timeout.Infinite);
        }
        // Bound the shutdown request even if Windows is already removing a device.
        var deadline=System.Diagnostics.Stopwatch.StartNew();
        while(deadline.ElapsedMilliseconds<budgetMs){
            lock(gate){if(targets.All(l=>l.Failed || (l.Version==version && Volatile.Read(ref l.Busy)==0)))break;}
            Thread.Sleep(10);
        }
    }
    bool disposed;
    public void Dispose() {
        if (watcher != null && (watcher.Status == DeviceWatcherStatus.Started || watcher.Status == DeviceWatcherStatus.EnumerationCompleted)) watcher.Stop();
        Lamp[] retired;
        lock(gate) { disposed = true; timer.Dispose();retired=lamps;lamps=new Lamp[0]; }
        foreach(var l in retired){Observe(l,false);if(l.Remote!=null)l.Remote.Dispose();}
        foreach(var controller in retired.Select(l=>l.Fusion).Where(f=>f!=null).Distinct())controller.Dispose();
        dramSession.Dispose();
    }
}
}











