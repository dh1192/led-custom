using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace Mach {
public sealed partial class ConsoleWindow{
    bool locked,sleeping,followSystem;
    bool OutputOn{get{return on && !(locked && Flag("offWhenLocked")) && !(sleeping && Flag("offDuringSleep"));}}
    bool SystemLight(){
        using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){
            return k!=null && Convert.ToInt32(k.GetValue("AppsUseLightTheme",1))!=0;
        }
    }
    void PreferencesChanged(object sender,UserPreferenceChangedEventArgs e){
        if(!followSystem)return;Dispatcher.BeginInvoke(new Action(()=>{if(closed)return;light=SystemLight();Theme();Refresh();}));
    }
    void PowerChanged(object sender,PowerModeChangedEventArgs e){
        Dispatcher.BeginInvoke(new Action(()=>{
            if(closed)return;
            if(e.Mode==PowerModes.Suspend){sleeping=true;Apply();}
            if(e.Mode==PowerModes.Resume){sleeping=false;engine.ReconnectFusion();Scan();}
        }));
    }
    void LockChanged(object sender,SessionSwitchEventArgs e){
        Dispatcher.BeginInvoke(new Action(()=>{
            if(closed)return;
            if(e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.SessionUnlock){
                locked=e.Reason==SessionSwitchReason.SessionLock;Apply();
            }
        }));
    }
    void SessionEnding(object sender,SessionEndingEventArgs args){
        exiting=true;
        if(!Flag("offAtShutdown"))return;
        engine.TryBlackout(250);
    }
    void SubscribeSystem(){
        SystemEvents.SessionEnding+=SessionEnding;
        SystemEvents.PowerModeChanged+=PowerChanged;SystemEvents.SessionSwitch+=LockChanged;
        SystemEvents.UserPreferenceChanged+=PreferencesChanged;
    }
    void UnsubscribeSystem(){
        SystemEvents.SessionEnding-=SessionEnding;
        SystemEvents.PowerModeChanged-=PowerChanged;SystemEvents.SessionSwitch-=LockChanged;
        SystemEvents.UserPreferenceChanged-=PreferencesChanged;
    }
    void Diagnostics(){
        var body=new StackPanel();body.Children.Add(new TextBlock{Text=T("Trạng thái thiết bị","Device status"),FontWeight=FontWeights.Bold});
        var devicesReport=new System.Collections.Generic.List<string>();
        body.Children.Add(new TextBlock{Text="GlowRelay "+System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3)});
        if(hardware!=null && hardware.Board!=null && hardware.Board.Length>0)
            body.Children.Add(new TextBlock{Text=string.Join(" / ",hardware.Board),TextWrapping=TextWrapping.Wrap});
        if(engine.DiscoveryIssue!=null)body.Children.Add(new TextBlock{Text=engine.DiscoveryIssue});
        if(engine.SdkConnected.HasValue)body.Children.Add(new TextBlock{Text=engine.SdkConnected.Value
            ?T("OpenRGB SDK đã kết nối.","OpenRGB SDK connected.")
            :T("OpenRGB SDK chưa chạy trên 127.0.0.1:6742.","OpenRGB SDK unavailable at 127.0.0.1:6742.")});
        if(engine.SdkConnected==true && engine.SdkIssue!=null)
            body.Children.Add(new TextBlock{Text=engine.SdkIssue,TextWrapping=TextWrapping.Wrap});
        if(!engine.UseEneRam)
            body.Children.Add(new TextBlock{Text=T("RAM dùng Windows hoặc OpenRGB.","RAM uses Windows or OpenRGB.")});
        if(!lamps.Any(Lamp.IsMemoryLamp)){
            body.Children.Add(new TextBlock{Text=T("Chưa tìm thấy kênh LED RAM.","No RAM lighting endpoint detected.")});
            if(engine.EneRegistered==false)
                body.Children.Add(new TextBlock{Text=T("Windows chưa đăng ký bộ điều khiển ENE cho RAM.","The ENE RAM controller is unregistered.")});
        }
        if(engine.RamDiscoveryIssue!=null)body.Children.Add(new TextBlock{Text=engine.RamDiscoveryIssue});
        foreach(var l in lamps){
            var text=DeviceLabel(l)+"\n"+T("Hãng","Manufacturer")+" · "+(string.IsNullOrEmpty(l.Manufacturer)?T("Chưa xác định","Unreported"):l.Manufacturer)
                +"\n"+T("Model","Model")+" · "+(string.IsNullOrEmpty(l.Model)?T("Chưa xác định","Unreported"):l.Model)
                +"\n"+T("Khoảng cập nhật tối thiểu","Minimum update interval")+" · "+l.Interval+" ms";
            if(l.Fusion!=null && l.Fusion.Firmware!=null)text+="\nFirmware IT5711 · "+l.Fusion.Firmware;
            if(l.Fusion!=null && l.Fusion.OutputPath!=null)text+="\n"+T("Đường gửi màu","Colour output")+" · "+l.Fusion.OutputPath;
            else if(l.Array!=null)text+="\n"+T("Đường gửi màu","Colour output")+" · Windows LampArray";
            else if(l.Remote!=null)text+="\n"+T("Đường gửi màu","Colour output")+" · OpenRGB SDK";
            else if(l.Dram!=null)text+="\n"+T("Đường gửi màu","Colour output")+" · ENE HAL";
            if(l.LastError!=0)text+="\n"+T("Lỗi ghi LED","LED write error")+" · 0x"+l.LastError.ToString("X8");
            else if(!l.Included && !l.Independent)text+="\n"+T("Thiết bị đang bỏ qua","Device excluded");
            else if(l.Applied)text+="\n"+T("Đã gửi dữ liệu LED","LED data sent");
            else text+="\n"+T("Chưa gửi dữ liệu LED","Awaiting LED data");
            if(l.Remote!=null && l.Remote.LastStatus!=0)text+="\nOpenRGB SDK · "+T("Mã phản hồi","Status")+" "+l.Remote.LastStatus;
            devicesReport.Add(text);
            body.Children.Add(Rule(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap},new Thickness(0,8,0,8)));
        }
        if(lamps.Length==0)body.Children.Add(new TextBlock{Text=discovery.Text});
        body.Children.Add(new TextBlock{Text=engine.HasAmbientIdentity
            ?T("Đã đăng ký GlowRelay cho Ánh sáng động. Kiểm tra thứ tự ưu tiên trong Cài đặt Windows.","GlowRelay is registered for Dynamic Lighting. Check background app priority in Windows Settings.")
            :T("Điều khiển LED qua Ánh sáng động khi chạy nền cần Windows 11 và bộ cài GlowRelay.","Dynamic Lighting background control requires Windows 11 and the GlowRelay installer."),
            TextWrapping=TextWrapping.Wrap});
        string[] apps={"RGBFusion","ArmouryCrate","iCUE","Mystic_Light","LightKeeperService","SignalRgb","OpenRGB"};
        var found=new System.Collections.Generic.List<string>();
        foreach(string name in apps){var matches=Process.GetProcessesByName(name);if(matches.Length>0)found.Add(name);foreach(var p in matches)p.Dispose();}
        body.Children.Add(new TextBlock{Margin=new Thickness(0,10,0,4),Text=T("Ứng dụng RGB đang chạy","Running RGB applications")+" · "+(found.Count==0?T("Không phát hiện trong danh sách kiểm tra","None detected among checked applications"):string.Join(", ",found))});
        var report=body.Children.OfType<TextBlock>().Select(t=>t.Text).Concat(devicesReport);
        if(hardware!=null && hardware.Memory!=null)report=report.Concat(hardware.Memory);
        string snapshot=string.Join(Environment.NewLine+Environment.NewLine,report);
        var notice=new TextBlock{TextWrapping=TextWrapping.Wrap};
        body.Children.Insert(1,Command(T("Sao chép chẩn đoán","Copy diagnostics"),()=>{
            try{Clipboard.SetText(snapshot);notice.Text=T("Đã sao chép.","Copied.");}
            catch(System.Runtime.InteropServices.ExternalException){notice.Text=T("Không ghi được vào bộ nhớ tạm. Thử lại.","Clipboard unavailable. Try again.");}
        }));
        body.Children.Insert(2,notice);
        body.Children.Add(new TextBlock{Text=T("Windows phân quyền điều khiển LampArray. Với một địa chỉ, toàn bộ dải dùng chung một màu.","Windows arbitrates LampArray access. With one address, the entire strip shares a colour.")});
        body.Children.Add(Command(T("Mở Ánh sáng động của Windows","Open Windows Dynamic Lighting"),()=>Process.Start(new ProcessStartInfo("ms-settings:personalization-lighting"){UseShellExecute=true})));
        Dialog(T("Chẩn đoán phần cứng","Hardware diagnostics"),body,480,420).ShowDialog();
    }
    void LogFailure(string area,Exception ex){
        if(!Flag("logging"))return;
        try{var folder=Path.GetDirectoryName(path);Directory.CreateDirectory(folder);
            var file=Path.Combine(folder,"diagnostics.log");if(File.Exists(file) && new FileInfo(file).Length>131072)File.WriteAllText(file,"");
            File.AppendAllText(file,DateTime.UtcNow.ToString("o")+" "+area+" "+ex.GetType().Name+Environment.NewLine);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
}


