using System;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Xml.Linq;
namespace Mach {
public sealed partial class ConsoleWindow {
    int effect,fps=25,shape=3,duration=350,route;
    readonly System.Diagnostics.Stopwatch previewFade=System.Diagnostics.Stopwatch.StartNew();
    int lastPreview=-1;
    bool reverse,previewEnabled=true;
    readonly Slider speed=new Slider{Minimum=1,Maximum=100,Value=50,IsSnapToTickEnabled=true};
    readonly LedStrip preview=new LedStrip();
    readonly DispatcherTimer previewTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(80)};
    readonly DispatcherTimer saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
    FrameworkElement speedGroup,direction,previewLabel;
    int ReadInt(string key,int fallback,int min,int max){
        int n;return int.TryParse((string)state.Attribute(key),out n)?Math.Max(min,Math.Min(max,n)):fallback;
    }
    string EffectName(int id){return (english?Effects.English:Effects.Vietnamese)[id];}
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
    void TitleTheme(){
        var handle=new WindowInteropHelper(this).Handle;if(handle==IntPtr.Zero)return;
        int dark=light?0:1,color=light?0xdbe5e4:0x272b29;
        DwmSetWindowAttribute(handle,20,ref dark,4);DwmSetWindowAttribute(handle,35,ref color,4);
    }
    void BuildEffectControls(Panel panel){
        previewLabel=Label("XEM TRƯỚC HIỆU ỨNG","EFFECT PREVIEW",11,true);
        panel.Children.Add(previewLabel);panel.Children.Add(preview);
        var group=new StackPanel();var caption=Label("Tốc độ","Speed",13);
        Action update=()=>caption.Text=T("Tốc độ","Speed")+"   "+(int)speed.Value+"%";
        Translate(update);group.Children.Add(caption);group.Children.Add(speed);speedGroup=group;panel.Children.Add(group);
        speed.ValueChanged+=(s,e)=>{update();UpdatePreview();};
        direction=ActionButton(()=>reverse?T("Hướng  ·  Phải sang trái","Direction  ·  Right to left"):T("Hướng  ·  Trái sang phải","Direction  ·  Left to right"),()=>{reverse=!reverse;Refresh();UpdatePreview();});
        panel.Children.Add(direction);
        panel.Children.Add(ActionButton(()=>T("Thông số nâng cao…","Advanced parameters…"),Advanced));
        editLayers=ActionButton(()=>T("Biên tập lớp hiệu ứng…","Edit effect layers…"),EditLayers);panel.Children.Add(editLayers);
        previewTimer.Tick+=(s,e)=>{PaintPreview();if(!Effects.Animated(effect) && previewFade.ElapsedMilliseconds>=duration)previewTimer.Stop();};
        IsVisibleChanged+=(s,e)=>UpdatePreview();StateChanged+=(s,e)=>UpdatePreview();
    }
    void PaintPreview(){if(lastPreview!=effect){lastPreview=effect;previewFade.Restart();}preview.Shape=shape;preview.Duration=duration;preview.Sample(effect,color,on?level.Value/100:0,Effects.Position(),reverse);}
    void UpdatePreview(){
        if(previewEnabled && IsVisible && WindowState!=WindowState.Minimized && !closed){
            PaintPreview();if(on && (Effects.Animated(effect) || previewFade.ElapsedMilliseconds<duration))previewTimer.Start();else previewTimer.Stop();
        }else previewTimer.Stop();
    }
    void UpdateEffectControls(){
        editLayers.Visibility=effect==16?Visibility.Visible:Visibility.Collapsed;
        speedGroup.Visibility=((effect<13 || effect==16) && Effects.Animated(effect))?Visibility.Visible:Visibility.Collapsed;
        direction.Visibility=Effects.Spatial(effect)?Visibility.Visible:Visibility.Collapsed;
        preview.Visibility=previewLabel.Visibility=previewEnabled?Visibility.Visible:Visibility.Collapsed;
        UpdatePreview();
    }
    Window Dialog(string title,UIElement content,double width,double height){
        var w=new Window{Title=title,Owner=this,Width=Math.Min(width,SystemParameters.WorkArea.Width),Height=Math.Min(height,SystemParameters.WorkArea.Height),
            MinWidth=240,MinHeight=180,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Background,Foreground=Foreground,FontFamily=FontFamily,FontSize=FontSize,
            Content=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=new Border{Padding=new Thickness(16),Child=content}}};
        w.Resources=Resources;return w;
    }
    Button Command(string text,Action action){
        var button=new Button{Content=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap}};
        button.Click+=(s,e)=>action();return button;
    }
    void ShowModes(){
        Window window=null;
        var gallery=GalleryPanel(chosen=>{effect=chosen;UpdateEffectControls();Refresh();UpdatePreview();window.Close();});
        window=Dialog(T("Thư viện hiệu ứng","Effect library"),gallery,690,550);window.ShowDialog();
    }
    UniformGrid GalleryPanel(Action<int> select){
        var grid=new UniformGrid{Columns=2};
        grid.SizeChanged+=(s,e)=>grid.Columns=e.NewSize.Width<420?1:2;
        string[] vi={"Một màu đồng nhất","Sáng tối theo nhịp thở","Đổi màu trên toàn dải","Sóng màu chạy liên tục","Luân phiên các kênh màu","Chuyển màu theo vị trí","Điểm sáng có đuôi ngắn","Sao chổi có đuôi dài","Sóng lan từ tâm","Các cụm LED chạy đuổi","Dải sáng quét qua lại","Ánh lửa dao động","Điểm sáng xuất hiện rồi mờ dần","Phổ âm thanh đang phát · WASAPI","Màu màn hình chính theo vị trí","Cảm biến CPU/GPU · LibreHardwareMonitor","Các lớp theo dòng thời gian và vùng LED"};
        string[] en={"One uniform colour","A smooth pulse of light","Hue rotates across the strip","A travelling spectrum","Cycle through the colour channels","Blend colours along the strip","A moving point with a short trail","A long fading tail","Waves expand from the centre","Groups of chasing lights","A sweeping beam","Flickering embers","Scattered lights fade away","Playback spectrum · WASAPI","Sample colours across the primary screen","CPU/GPU sensor · LibreHardwareMonitor","Compose layers on a looping timeline"};
        for(int i=0;i<Effects.English.Length;i++){
            int chosen=i;var tile=new StackPanel();var strip=new LedStrip();
            if(i<13){strip.Sample(i,0x69dbbd,1,0.42,false);tile.Children.Add(strip);}
            tile.Children.Add(new TextBlock{Text=EffectName(i),FontWeight=FontWeights.SemiBold});
            tile.Children.Add(new TextBlock{Text=T(vi[i],en[i]),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,0)});
            var b=new Button{Content=tile,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            Automation(b,EffectName(i));b.Click+=(s,e)=>select(chosen);
            grid.Children.Add(b);
        }
        return grid;
    }
    static void Automation(DependencyObject obj,string text){System.Windows.Automation.AutomationProperties.SetName(obj,text);}
    void ColourPanel(){
        var body=new StackPanel();var w=Dialog(T("Màu ánh sáng","Light colour"),body,390,440);
        var sample=new Border{Height=36,Margin=new Thickness(0,0,0,8)};body.Children.Add(sample);
        var sliders=new Slider[3];var labels=new TextBlock[3];
        string[] names={T("Đỏ","Red"),T("Xanh lá","Green"),T("Xanh dương","Blue")};
        var favs=new WrapPanel();bool updating=false;
        Action changed=()=>{
            if(updating)return;
            int result=0;for(int i=0;i<3;i++){int v=(int)sliders[i].Value;result=(result<<8)|v;labels[i].Text=names[i]+"   "+v;}
            hex.Text="#"+result.ToString("X6");sample.Background=BrushOf(hex.Text);
        };
        for(int i=0;i<3;i++){labels[i]=new TextBlock();body.Children.Add(labels[i]);sliders[i]=new Slider{Minimum=0,Maximum=255,IsSnapToTickEnabled=true,Value=(color>>(16-i*8))&255};Automation(sliders[i],names[i]);body.Children.Add(sliders[i]);}
        foreach(var s in sliders)s.ValueChanged+=(sender,e)=>changed();
        changed();
        Action<uint> choose=rgb=>{updating=true;for(int i=0;i<3;i++)sliders[i].Value=(rgb>>(16-i*8))&255;updating=false;changed();};
        var palette=new WrapPanel();body.Children.Add(palette);
        Action<Panel,uint> chip=(panel,rgb)=>{var b=Command(" ",()=>choose(rgb));b.MinWidth=32;b.Background=BrushOf("#"+rgb.ToString("X6"));b.ToolTip="#"+rgb.ToString("X6");Automation(b,(string)b.ToolTip);panel.Children.Add(b);};
        foreach(uint rgb in new uint[]{0xd7d9cf,0xf36960,0xe8a344,0x66df97,0x46a9de,0xa576e7})chip(palette,rgb);
        body.Children.Add(Command(T("Lưu màu yêu thích","Save favourite colour"),()=>{string code=color.ToString("X6");if(!state.Elements("favorite").Any(x=>x.Value==code)){state.Add(new XElement("favorite",code));chip(favs,color);QueueSave();}}));
        body.Children.Add(favs);foreach(var f in state.Elements("favorite")){uint p;if(uint.TryParse(f.Value,NumberStyles.HexNumber,null,out p))chip(favs,p);}
        w.ShowDialog();
    }
    XElement MapEntry(Lamp lamp){
        var key=state.Elements("device").FirstOrDefault(d=>(string)d.Attribute("id")==lamp.Id && (string)d.Attribute("profile")==preset.ToString());
        if(key==null){key=new XElement("device",new XAttribute("id",lamp.Id),new XAttribute("profile",preset));state.Add(key);}return key;
    }
    void RestoreMapping(Lamp l){
        var x=MapEntry(l);ReadDeviceOptions(l,x);int order;
        l.Order=int.TryParse((string)x.Attribute("order"),out order)?order:Array.IndexOf(lamps,l);
        l.Alias=(string)x.Attribute("name");l.Reverse=(string)x.Attribute("reverse")=="true";l.Included=x.Attribute("included")==null?(l.Remote==null || l.Remote.Direct):(string)x.Attribute("included")=="true";
        if(l.Remote!=null){
            var native=(string)x.Attribute("native");
            l.Remote.Native=l.Remote.Modes.Any(m=>m.Name==native)?native:null;
        }
    }
    void StoreMapping(Lamp l){
        var x=MapEntry(l);x.SetAttributeValue("order",l.Order);x.SetAttributeValue("name",l.Alias);x.SetAttributeValue("reverse",l.Reverse);x.SetAttributeValue("included",l.Included);QueueSave();
    }
    string DeviceLabel(Lamp l){return (string.IsNullOrWhiteSpace(l.Alias)?l.Name:l.Alias)+"\n"+(l.Remote!=null && !l.Remote.Direct?T("Chỉ hiệu ứng của bộ điều khiển","Controller effects only"):l.Count==1?T("Một địa chỉ · điều khiển màu chung","One address · global colour"):l.Count+T(" địa chỉ · theo từng LED"," addresses · per-address control"));}
    void ShowMapping(){
        var body=new StackPanel();var w=Dialog(T("Sơ đồ LED","LED mapping"),body,460,430);
        body.Children.Add(new TextBlock{Text=lamps.Length==0?T("Chưa có thiết bị để bố trí.","No devices available to map."):T("Thứ tự dưới đây là đường đi của hiệu ứng qua các thiết bị.","The order below sets the path of the effect across devices.")});
        if(lamps.Any(l=>!Lamp.IsMemoryLamp(l)) || state.Attribute("fanController")!=null){
            var pick=new Button{Content=T("Gán đầu ra cho quạt…","Assign fan output…")};pick.Click+=(s,e)=>PickFanOutput(pick);body.Children.Add(pick);
        }
        MapSurface(body);
        var list=new StackPanel();body.Children.Add(list);var ordered=lamps.OrderBy(l=>l.Order).ToList();
        Action draw=null;draw=()=>{list.Children.Clear();foreach(var device in ordered){
            var l=device;int index=ordered.IndexOf(l);var row=new StackPanel{Margin=new Thickness(0,8,0,6)};
            row.Children.Add(new TextBlock{Text=(index+1)+"  ·  "+l.Name+"  /  "+l.Count+" LED"});
            var alias=new TextBox{Text=l.Alias??l.Name,MaxLength=80};Automation(alias,T("Tên hiển thị","Display name"));row.Children.Add(alias);
            alias.TextChanged+=(s,e)=>{l.Alias=alias.Text;StoreMapping(l);RefreshRows();};
            var buttons=new WrapPanel();row.Children.Add(buttons);
            Action<int> move=delta=>{int next=index+delta;if(next<0||next>=ordered.Count)return;ordered.RemoveAt(index);ordered.Insert(next,l);
                for(int j=0;j<ordered.Count;j++){ordered[j].Order=j;StoreMapping(ordered[j]);}Apply();draw();};
            var up=Command(T("Lên","Up"),()=>move(-1));up.IsEnabled=index>0;buttons.Children.Add(up);
            var down=Command(T("Xuống","Down"),()=>move(1));down.IsEnabled=index+1<ordered.Count;buttons.Children.Add(down);
            var flip=new CheckBox{Content=T("Đảo thứ tự LED","Reverse LED order"),IsChecked=l.Reverse};flip.Click+=(s,e)=>{l.Reverse=flip.IsChecked==true;StoreMapping(l);Apply();};row.Children.Add(flip);
            row.Children.Add(Command(T("Hiệu chỉnh và kiểm tra…","Calibrate and identify…"),()=>DeviceOptions(l)));
            list.Children.Add(Rule(row,new Thickness(0,3,0,3)));
        }};draw();w.ShowDialog();
    }
    void RefreshRows(){DrawComponents();}
}
}

