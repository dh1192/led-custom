using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Linq;
using System.Globalization;
namespace Mach {
public sealed partial class ConsoleWindow{
    void Pick(Panel panel,string title,string[] choices,int current,Action<int> change){
        panel.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,8,0,3)});
        var combo=new ComboBox{ItemsSource=choices,SelectedIndex=current};Automation(combo,title);
        panel.Children.Add(combo);combo.SelectionChanged+=(s,e)=>{if(combo.SelectedIndex>=0)change(combo.SelectedIndex);};
    }
    void Knob(Panel panel,string title,int value,int min,int max,string unit,Action<int> change){
        var t=new TextBlock{Margin=new Thickness(0,8,0,3)};var s=new Slider{Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true};
        panel.Children.Add(t);panel.Children.Add(s);Automation(s,title);
        Action label=()=>t.Text=title+"    "+(int)s.Value+unit;label();s.ValueChanged+=(sender,e)=>{label();change((int)s.Value);};
    }
    void Advanced(){
        var body=new StackPanel();
        Pick(body,T("Đường chuyển động","Motion path"),english?new[]{"Mapped order","Left to right","Top to bottom","Bottom to top","Centre outward","Outside inward","Around centre","Simultaneous"}:
            new[]{"Thứ tự đã bố trí","Trái sang phải","Trên xuống dưới","Dưới lên trên","Từ tâm ra ngoài","Từ ngoài vào tâm","Xoay quanh tâm","Đồng thời"},route,i=>{route=i;Apply();});
        Pick(body,T("Chuyển tiếp","Transition"),english?new[]{"Crossfade","Fade in","Fade through black","Smoothstep","Ease in/out","Colour morph"}:
            new[]{"Hòa dần","Sáng dần","Mờ qua đen","Chuyển mượt","Tăng giảm êm","Biến đổi màu"},shape,i=>{shape=i;Apply();});
        Knob(body,T("Thời gian chuyển tiếp","Transition duration"),duration,0,3000," ms",i=>{duration=i;Apply();});
        AddEffectOptions(body);
        Dialog(T("Thông số nâng cao","Advanced parameters"),body,440,480).ShowDialog();
    }
    void ReadDeviceOptions(Lamp l,XElement x){
        l.X=Number(x,"x",50,0,100);l.Y=Number(x,"y",50,0,100);
        l.Phase=Number(x,"phase",0,0,100);l.Delay=Number(x,"delay",0,0,2000);
        l.Independent=(string)x.Attribute("independent")=="true";
        uint rgb;l.LocalColor=uint.TryParse((string)x.Attribute("local"),NumberStyles.HexNumber,null,out rgb)?rgb&0xffffff:0xd7d9cf;
        l.Correction=new Calibration(Number(x,"red",100,0,200),Number(x,"green",100,0,200),Number(x,"blue",100,0,200),
            Number(x,"gamma",100,10,350),Number(x,"limit",100,0,100),Number(x,"orderRGB",0,0,5));
    }
    void DeviceOptions(Lamp l){
        var body=new StackPanel();var x=MapEntry(l);
        Action apply=()=>{ReadDeviceOptions(l,x);QueueSave();Apply();};
        if(l.Remote==null || l.Remote.Direct)AddDeviceColourTest(body,l,x);
        if(l.Remote!=null){
            var available=l.Remote.Modes.Where(m=>!m.Name.Equals("Direct",StringComparison.OrdinalIgnoreCase) && !m.Name.Equals("Custom",StringComparison.OrdinalIgnoreCase)).Select(m=>m.Name).ToList();
            available.Insert(0,T("Engine phần mềm","Software engine"));
            Pick(body,T("Chế độ theo thiết bị","Per-device mode"),available.ToArray(),Math.Max(0,available.IndexOf(l.Remote.Native)),i=>{
                l.Remote.Native=i==0?null:available[i];x.SetAttributeValue("native",l.Remote.Native);
                if(i>0){l.Included=true;StoreMapping(l);RefreshRows();}Apply();
            });
            for(int z=0;z<l.Remote.Zones.Length;z++){
                int zoneIndex=z;var zone=l.Remote.Zones[z];var aliasKey="zone"+z;
                body.Children.Add(new TextBlock{Text=zone.Name+" · "+zone.Count+" LED"});
                var alias=new TextBox{Text=(string)x.Attribute(aliasKey)??zone.Name,MaxLength=70};
                Automation(alias,T("Tên vùng","Zone name"));body.Children.Add(alias);
                alias.TextChanged+=(s,e)=>{x.SetAttributeValue(aliasKey,alias.Text);QueueSave();};
                if(zone.Max>zone.Min && zone.Min>=0){
                    var size=new TextBox{Text=zone.Count.ToString(),MaxLength=5};body.Children.Add(size);
                    var resize=Command(T("Đặt số LED của vùng","Set zone LED count"),()=>{});
                    resize.Click+=async(s,e)=>{
                        int n;if(!int.TryParse(size.Text,out n) || n<zone.Min || n>zone.Max){
                            MessageBox.Show(T("Số LED cho phép","Allowed LED count")+" · "+zone.Min+" – "+zone.Max);return;
                        }
                        resize.IsEnabled=false;
                        try{await System.Threading.Tasks.Task.Run(()=>l.Remote.Resize(zoneIndex,n));Window.GetWindow(resize).Close();Scan();}
                        catch(Exception ex){LogFailure("zone",ex);MessageBox.Show(T("Bộ điều khiển từ chối đổi số LED.","The controller rejected the LED count."));}
                        finally{resize.IsEnabled=true;}
                    };body.Children.Add(resize);
                }
            }
        }
        var independent=new CheckBox{Content=T("Dùng màu riêng","Use independent colour"),IsChecked=l.Independent};body.Children.Add(independent);
        independent.Click+=(s,e)=>{x.SetAttributeValue("independent",independent.IsChecked==true);apply();};
        body.Children.Add(new TextBlock{Text=T("Màu riêng · HEX","Independent colour · HEX")});
        var input=new TextBox{Text=l.LocalColor.ToString("X6"),MaxLength=6};body.Children.Add(input);
        input.TextChanged+=(s,e)=>{uint n;if(input.Text.Length==6 && uint.TryParse(input.Text,NumberStyles.HexNumber,null,out n)){x.SetAttributeValue("local",input.Text);apply();}};
        Action<string,string,int,int,int,string> setting=(key,title,initial,min,max,unit)=>Knob(body,title,Number(x,key,initial,min,max),min,max,unit,i=>{x.SetAttributeValue(key,i);apply();});
        setting("red",T("Cân bằng đỏ","Red gain"),100,0,200,"%");setting("green",T("Cân bằng xanh lá","Green gain"),100,0,200,"%");
        setting("blue",T("Cân bằng xanh dương","Blue gain"),100,0,200,"%");setting("gamma","Gamma × 100",100,10,350,"");
        setting("limit",T("Giới hạn độ sáng","Brightness limit"),100,0,100,"%");
        Pick(body,T("Thứ tự kênh","Channel order"),new[]{"RGB","RBG","GRB","GBR","BRG","BGR"},Number(x,"orderRGB",0,0,5),i=>{x.SetAttributeValue("orderRGB",i);apply();});
        setting("phase",T("Độ lệch pha","Phase offset"),0,0,100,"%");setting("delay",T("Độ trễ thiết bị","Device delay"),0,0,2000," ms");
        if(l.Remote==null || l.Remote.Direct){
            int index=0;Knob(body,T("Địa chỉ LED kiểm tra","LED address to identify"),1,1,l.Count,"",i=>index=i-1);
            body.Children.Add(Command(T("Sáng thử địa chỉ trong 1,2 giây","Identify address for 1.2 seconds"),()=>TestDeviceColour(l,index,1,0x808080)));
        }
        Dialog(T("Hiệu chỉnh thiết bị","Device calibration"),body,420,530).ShowDialog();
    }
    void AddDeviceColourTest(Panel body,Lamp lamp,XElement entry){
        var zones=lamp.Remote==null?new SdkZone[0]:lamp.Remote.Zones;
        var choices=new System.Collections.Generic.List<string>{T("Toàn bộ thiết bị","Entire device")};
        var ranges=new System.Collections.Generic.List<SdkZone>{new SdkZone{Start=0,Count=lamp.Count}};
        for(int i=0;i<zones.Length;i++){
            var zone=zones[i];
            if(zone.Start<0 || zone.Count==0)continue;
            var alias=(string)entry.Attribute("zone"+i);
            choices.Add((string.IsNullOrWhiteSpace(alias)?zone.Name:alias)+" · "+zone.Count+" LED");
            ranges.Add(zone);
        }
        int selected=0;
        if(ranges.Count>1)Pick(body,T("Vùng sáng thử","Test zone"),choices.ToArray(),selected,i=>selected=i);
        var buttons=new WrapPanel();
        body.Children.Add(new TextBlock{Text=T("Sáng thử trong 1,2 giây","Test for 1.2 seconds")});
        body.Children.Add(buttons);
        Action<string,uint> add=(label,colour)=>buttons.Children.Add(Command(label,()=>{
            var range=ranges[selected];
            TestDeviceColour(lamp,range.Start,range.Count,colour);
        }));
        add(T("Đỏ","Red"),0xff0000);
        add(T("Xanh lá","Green"),0x00ff00);
        add(T("Xanh dương","Blue"),0x0000ff);
    }
    void TestDeviceColour(Lamp lamp,int start,int count,uint colour){
        if(outputArmed && on && (lamp.Included || lamp.Independent) && lamps.Contains(lamp))
            engine.IdentifyRange(lamp,start,count,colour);
        else MessageBox.Show(this,T("Bật LED và chọn lại thiết bị trước khi thử.","Enable LEDs and select the device again before testing."),"GlowRelay");
    }
    void MapSurface(Panel parent){
        if(lamps.Length==0)return;
        var canvas=new Canvas{Height=160,ClipToBounds=true};canvas.SetResourceReference(Panel.BackgroundProperty,"Surface");
        parent.Children.Add(canvas);
        for(int i=0;i<lamps.Length;i++){
            var l=lamps[i];var entry=MapEntry(l);
            if(entry.Attribute("x")==null){l.X=(int)(100.0*(i+1)/(lamps.Length+1));l.Y=50;}
            var node=new Border{Padding=new Thickness(6),CornerRadius=new CornerRadius(3),Cursor=Cursors.SizeAll,
                Child=new TextBlock{Text=(i+1).ToString(),FontWeight=FontWeights.Bold},ToolTip=l.Alias??l.Name};
            node.SetResourceReference(Border.BackgroundProperty,"Page");node.SetResourceReference(Border.BorderBrushProperty,"Ink");node.BorderThickness=new Thickness(1);
            canvas.Children.Add(node);
            Action position=()=>{Canvas.SetLeft(node,Math.Max(0,canvas.ActualWidth-node.ActualWidth)*l.X/100);Canvas.SetTop(node,Math.Max(0,canvas.ActualHeight-node.ActualHeight)*l.Y/100);};
            canvas.SizeChanged+=(s,e)=>position();node.SizeChanged+=(s,e)=>position();
            node.MouseLeftButtonDown+=(s,e)=>{node.CaptureMouse();e.Handled=true;};
            node.MouseMove+=(s,e)=>{if(!node.IsMouseCaptured)return;var p=e.GetPosition(canvas);
                l.X=Percent(p.X-node.ActualWidth/2,canvas.ActualWidth-node.ActualWidth);l.Y=Percent(p.Y-node.ActualHeight/2,canvas.ActualHeight-node.ActualHeight);position();};
            node.MouseLeftButtonUp+=(s,e)=>{if(node.IsMouseCaptured)node.ReleaseMouseCapture();entry.SetAttributeValue("x",l.X);entry.SetAttributeValue("y",l.Y);QueueSave();Apply();};
        }
    }
    static int Percent(double v,double range){return (int)Math.Round(Math.Max(0,Math.Min(100,100*v/Math.Max(1,range))));}
}
}



