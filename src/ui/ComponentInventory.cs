using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Mach {
internal sealed class ComponentInventory {
    internal string[] Memory, Fans, Board;
    static string Value(ManagementBaseObject item,string field){
        return Convert.ToString(item[field],CultureInfo.InvariantCulture).Trim();
    }
    static string[] Query(string query,Func<ManagementBaseObject,string> describe){
        try{
            using(var search=new ManagementObjectSearcher(@"root\CIMV2",query)){
                search.Options.Timeout=TimeSpan.FromSeconds(4);
                using(var records=search.Get()){
                    var rows=new List<string>();
                    foreach(ManagementBaseObject record in records)using(record){rows.Add(describe(record));}
                    return rows.OrderBy(s=>s,StringComparer.OrdinalIgnoreCase).ToArray();
                }
            }
        }catch(ManagementException){}catch(COMException){}catch(UnauthorizedAccessException){}catch(TimeoutException){}
        return null;
    }
    internal static ComponentInventory Read(){
        return new ComponentInventory{
            Board=Query("SELECT Manufacturer, Product FROM Win32_BaseBoard",b=>
                string.Join(" ",new[]{Value(b,"Manufacturer"),Value(b,"Product")}.Where(s=>s.Length>0))),
            Memory=Query("SELECT DeviceLocator, Manufacturer, PartNumber, Capacity FROM Win32_PhysicalMemory",m=>{
                ulong bytes;
                string size=ulong.TryParse(Value(m,"Capacity"),out bytes) && bytes>0
                    ?(bytes/1073741824.0).ToString("0.##",CultureInfo.InvariantCulture)+" GiB":null;
                return string.Join(" · ",new[]{Value(m,"DeviceLocator"),size,Value(m,"Manufacturer"),Value(m,"PartNumber")}.Where(s=>!string.IsNullOrWhiteSpace(s)));
            }),
            Fans=Query("SELECT Name, DeviceID FROM Win32_Fan",f=>string.Join(" · ",new[]{Value(f,"Name"),Value(f,"DeviceID")}.Where(s=>s.Length>0).Distinct()))
        };
    }
}
public sealed partial class ConsoleWindow {

    ComponentInventory hardware;
    bool readingComponents;
    async void ReadComponents(){
        if(readingComponents || closed)return;
        readingComponents=true;
        try{var result=await Task.Run(()=>ComponentInventory.Read());if(!closed){hardware=result;DrawComponents();}}
        finally{readingComponents=false;}
    }
    string DisplayName(Lamp lamp){return string.IsNullOrWhiteSpace(lamp.Alias)?lamp.Name:lamp.Alias;}
    void DrawComponents(){
        devices.Children.Clear();
        var memory=lamps.Where(Lamp.IsMemoryLamp).ToArray();
        // A mainboard can advertise fan zones while remaining the primary controller.
        var controllers=lamps.Where(l=>!Lamp.IsMemoryLamp(l) && (l.IsChassisController || !l.HasFanOutput)).ToArray();
        foreach(var l in controllers){
            string title=DisplayName(l);
            bool board=(l.Fusion!=null && !l.Headers) || (l.Remote!=null && l.Remote.Type==0);
            string detail=board?T("Mainboard · Bộ điều khiển","Mainboard · Controller"):
                l.WindowsChassis?T("LED trong thùng máy","Chassis lighting"):T("Bộ điều khiển LED","Lighting controller");
            AddDeviceLine(title,detail,board || l.WindowsChassis?"board":"controller",new[]{l},DeviceLabel(l));
        }
        var boards=hardware==null?null:hardware.Board;
        if(!lamps.Any(l=>l.IsChassisController) && boards!=null && boards.Length>0){
            string detail=T("Mainboard · Chưa tìm thấy kênh LED","Mainboard · No lighting endpoint detected");
            AddDeviceLine(string.Join(" / ",boards),detail,"board",new Lamp[0],detail);
        }
        var dimms=hardware==null?null:hardware.Memory;
        string memoryInfo=dimms!=null && dimms.Length>0?string.Join("\n",dimms):T("Windows chưa cung cấp thông tin DIMM.","DIMM inventory unavailable.");
        if(memory.Length==0)memoryInfo+="\n"+T("Chưa có kênh LED RAM.","No RAM lighting endpoint.");
        string ramDetail=dimms!=null && dimms.Length>0?dimms.Length+T(" thanh RAM"," memory modules"):T("Mô-đun bộ nhớ","Memory modules");
        if(memory.Length==0)ramDetail+=T(" · Chưa có kênh LED"," · No lighting endpoint");
        AddDeviceLine("RAM RGB",ramDetail,"ram",memory,memoryInfo);
        var assigned=(string)state.Attribute("fanController");
        var fans=lamps.Where(l=>!Lamp.IsMemoryLamp(l) && ((l.Id==assigned && l.Fusion==null) || l.HasFanOutput)).ToArray();
        string fanInfo=string.Join("\n",fans.Select(DisplayName));
        if(hardware!=null && hardware.Fans!=null && hardware.Fans.Length>0)
            fanInfo=string.Join("\n",hardware.Fans)+"\n"+fanInfo;
        var sharedFans=fans.Where(l=>controllers.Contains(l)).ToArray();
        foreach(var fan in fans.Except(sharedFans)){
            string detail=fan.Headers?T("Đầu ra ARGB · IT5711","ARGB output · IT5711"):
                T("Quạt hoặc hub ARGB","Fan or ARGB hub");
            AddDeviceLine(DisplayName(fan),detail,"fan",new[]{fan},DeviceLabel(fan));
        }
        if(sharedFans.Length>0 || fans.Length==0)
            AddDeviceLine(T("Quạt và ARGB","Fans and ARGB"),sharedFans.Length>0?
                T("Dùng chung bộ điều khiển","Shared controller"):T("Vùng LED · Chưa gán","Lighting zones · Unassigned"),
                "fan",sharedFans,fanInfo.Length>0?fanInfo:T("Gán đầu ra quạt trong Sơ đồ LED.","Assign a fan output in LED mapping."));
        for(int i=0;i<devices.Children.Count;i++){
            var row=(Grid)devices.Children[i];
            var branch=(Grid)row.Children[0];
            branch.Children[0].Visibility=i==0?Visibility.Hidden:Visibility.Visible;
            branch.Children[1].Visibility=i==devices.Children.Count-1?Visibility.Hidden:Visibility.Visible;
        }
    }
    static Border Wire(double width,double height){
        var b=new Border();
        if(width>0)b.Width=width;if(height>0)b.Height=height;
        b.SetResourceReference(Border.BackgroundProperty,"Muted");return b;
    }
    void AddDeviceLine(string name,string detail,string kind,Lamp[] targets,string info){
        var row=new Grid{MinHeight=54,ToolTip=info};
        row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        row.ColumnDefinitions.Add(new ColumnDefinition());
        var circuit=new Grid{Width=29};row.Children.Add(circuit);
        circuit.RowDefinitions.Add(new RowDefinition());circuit.RowDefinitions.Add(new RowDefinition());
        var upper=Wire(1,0);upper.HorizontalAlignment=HorizontalAlignment.Left;upper.Margin=new Thickness(8,0,0,0);circuit.Children.Add(upper);
        var lower=Wire(1,0);lower.HorizontalAlignment=HorizontalAlignment.Left;lower.Margin=upper.Margin;Grid.SetRow(lower,1);circuit.Children.Add(lower);
        var arm=Wire(0,1);arm.Margin=upper.Margin;Grid.SetRowSpan(arm,2);circuit.Children.Add(arm);
        var dot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(5,0,0,0)};
        dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Muted");Grid.SetRowSpan(dot,2);circuit.Children.Add(dot);
        var content=new DockPanel{LastChildFill=true};
        var toggle=new CheckBox{IsEnabled=targets.Length>0,IsChecked=targets.Length==0?false:targets.All(l=>l.Included)?(bool?)true:targets.Any(l=>l.Included)?(bool?)null:false,
            Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center,ToolTip=info};
        toggle.SetResourceReference(FrameworkElement.StyleProperty,"DeviceSwitch");Automation(toggle,name);
        toggle.Click+=(s,e)=>{bool include=toggle.IsChecked==true;foreach(var l in targets){l.Included=include;StoreMapping(l);}DrawComponents();Status();Apply();};
        DockPanel.SetDock(toggle,Dock.Right);content.Children.Add(toggle);
        string shape=kind=="ram"?"M1,6 H23 V16 H1 Z M5,8 V13 M10,8 V13 M15,8 V13 M20,8 V13 M3,19 H21":
            kind=="fan"?"M1,1 H23 V23 H1 Z M12,3 A9,9 0 1 1 11.99,3 M12,12 Q6,2 5,9 Q6,13 12,12 Q21,9 17,5 Q12,5 12,12 Q11,22 17,18 Q18,14 12,12":
            kind=="board"?"M2,1 H22 V23 H2 Z M5,4 H15 V15 H5 Z M18,4 V19 M5,19 H15":"M2,4 H22 V20 H2 Z M5,7 H19 V17 H5 Z";
        var icon=new System.Windows.Shapes.Path{Data=System.Windows.Media.Geometry.Parse(shape),Width=24,Height=24,StrokeThickness=1.1,
            Stretch=System.Windows.Media.Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,10,0)};
        icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Muted");content.Children.Add(icon);
        var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        labels.Children.Add(new TextBlock{Text=name,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        var sub=new TextBlock{Text=detail,FontSize=12,TextWrapping=TextWrapping.Wrap};sub.SetResourceReference(TextBlock.ForegroundProperty,"Muted");labels.Children.Add(sub);
        content.Children.Add(labels);var border=Rule(content,new Thickness(0,6,2,6));Grid.SetColumn(border,1);row.Children.Add(border);devices.Children.Add(row);
    }    void PickFanOutput(Button owner){
        var menu=new ContextMenu{PlacementTarget=owner,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        var hint=new MenuItem{Header=T("Chọn bộ điều khiển mà quạt đang nối vào","Select the controller wired to the fans"),IsEnabled=false};
        menu.Items.Add(hint);
        foreach(var l in lamps.Where(l=>!Lamp.IsMemoryLamp(l))){
            var option=new MenuItem{Header=DisplayName(l),IsChecked=(string)state.Attribute("fanController")==l.Id};
            option.Click+=(s,e)=>{state.SetAttributeValue("fanController",l.Id);QueueSave();DrawComponents();};
            menu.Items.Add(option);
        }
        if(state.Attribute("fanController")!=null){
            var clear=new MenuItem{Header=T("Bỏ gán","Clear assignment")};clear.Click+=(s,e)=>{state.SetAttributeValue("fanController",null);QueueSave();DrawComponents();};menu.Items.Add(clear);
        }
        menu.IsOpen=true;
    }
}
}



