using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Automation;
using System.Xml.Linq;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
namespace Mach {
public sealed partial class ConsoleWindow : Window {
    readonly Inputs inputs=new Inputs();
    readonly Lighting engine = new Lighting();
    readonly List<Action> translations = new List<Action>();
    readonly string path;
    XElement state;
    readonly StackPanel devices = new StackPanel();
    readonly TextBlock discovery = new TextBlock(), percent = new TextBlock();
    readonly TextBox hex = new TextBox { FontFamily=new FontFamily("Consolas"), MaxLength=7 };
    readonly Slider level = new Slider { Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true };
    readonly Button swatch = new Button { MinWidth=42 };
    Button mode, rescan;
    bool english, light, on=true, loading, scanning, error, closed;
    bool scanAgain,outputArmed,pollingBackends;
    int preset;
    uint color;
    Lamp[] lamps = new Lamp[0];
    string T(string vi,string en) { return english ? en : vi; }
    static Brush BrushOf(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }
    void Translate(Action action) { translations.Add(action); action(); }
    void Refresh() { foreach(var action in translations) action(); Status(); TitleTheme(); }
    void Theme() {
        Resources["Page"]=BrushOf(light?"#F4F4EE":"#191A19"); Resources["Surface"]=BrushOf(light?"#E4E5DB":"#292B27");
        Resources["Ink"]=BrushOf(light?"#21251F":"#D7D9CF"); Resources["Muted"]=BrushOf(light?"#54594F":"#ACB0A3");
        Resources["Line"]=BrushOf(light?"#B2B6A9":"#44473F");
    }
    TextBlock Label(string vi,string en,double size,bool muted=false) {
        var t=new TextBlock {FontSize=size,Margin=new Thickness(0,3,0,5)};
        t.SetResourceReference(TextBlock.ForegroundProperty,muted?"Muted":"Ink");
        Translate(()=>t.Text=T(vi,en)); return t;
    }
    Button ActionButton(Func<string> caption,Action action) {
        var b=new Button(); var text=new TextBlock{TextWrapping=TextWrapping.Wrap};b.Content=text;Translate(()=>{text.Text=caption();Automation(b,text.Text);}); b.Click+=(s,e)=>action(); return b;
    }
    Border Rule(UIElement content,Thickness padding,bool top=false) {
        var b=new Border {Child=content,Padding=padding,BorderThickness=top?new Thickness(0,1,0,0):new Thickness(0,0,0,1)};
        b.SetResourceReference(Border.BorderBrushProperty,"Line"); return b;
    }
    string ProfileName() { return ProfileName(preset); }
    public ConsoleWindow():this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"GlowRelay","state.xml")){}
    public ConsoleWindow(string settingsPath) {
        path=Path.GetFullPath(settingsPath);
        foreach(var file in new[]{path,path+".bak",Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(path)),"Mach.LightControl","state.xml")}){
            if(!File.Exists(file))continue;
            try{state=XElement.Load(file);break;}catch(System.Xml.XmlException){}catch(IOException){}
        }
        if(state==null)state=new XElement("settings");
        english=(string)state.Attribute("language")=="en"; light=(string)state.Attribute("theme")=="light";
        engine.UseOpenRgb=Flag("openRgb");
        engine.UseEneRam=!Flag("skipEneRam");
        followSystem=Flag("systemTheme");if(followSystem)light=SystemLight();
        preset=ReadInt("profile",0,0,int.MaxValue);
        if(!Profiles().Any(x=>(int)x.Attribute("id")==preset))preset=(int)Profiles()[0].Attribute("id");
        on=true;
        Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")));
        Theme(); SetResourceReference(BackgroundProperty,"Page"); SetResourceReference(ForegroundProperty,"Ink");
        Title="GlowRelay — Light in Perfect Sync"; Width=870; Height=640; MinWidth=260; MinHeight=200;
        WindowStartupLocation=WindowStartupLocation.CenterScreen; UseLayoutRounding=true;
        FontFamily=new FontFamily("Segoe UI"); FontSize=14;
        var root=new DockPanel(); Content=root;
        var bar=new WrapPanel();
        var saveLighting=ActionButton(()=>T("Lưu","Save"),SaveLighting);
        bar.Children.Add(saveLighting);
        bar.Children.Add(ActionButton(()=>english?"Tiếng Việt":"English",ToggleLanguage));
        var footer=Rule(bar,new Thickness(16,5,10,5),true); DockPanel.SetDock(footer,Dock.Bottom); root.Children.Add(footer);
        var scroll=new ScrollViewer {VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        root.Children.Add(scroll);
        var body=new StackPanel {Margin=new Thickness(22,12,22,18)}; scroll.Content=body;
        var identity=new DockPanel();
        var image=new System.Windows.Media.Imaging.BitmapImage();
        using(var logo=Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")){
            image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;image.StreamSource=logo;image.EndInit();image.Freeze();
        }
        var wordmark=new Image{Source=image,Width=152,Height=32,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,12,0)};
        AutomationProperties.SetName(wordmark,"GlowRelay");
        var mast=new WrapPanel();mast.Children.Add(wordmark);
        var slogan=Label("Light in Perfect Sync","Light in Perfect Sync",13,true);slogan.VerticalAlignment=VerticalAlignment.Center;
        mast.Children.Add(slogan);identity.Children.Add(mast);body.Children.Add(Rule(identity,new Thickness(0,0,0,8)));
        var intro=new StackPanel {Margin=new Thickness(0,12,0,8)};

        var title=Label("Ánh sáng.","Lighting.",32); title.FontWeight=FontWeights.SemiBold; intro.Children.Add(title);
        body.Children.Add(Rule(intro,new Thickness(0)));
        var sections=new Sections {Margin=new Thickness(0,14,0,0)}; body.Children.Add(sections);
        var left=new StackPanel(); sections.Children.Add(left);
        left.Children.Add(Label("THIẾT BỊ","DEVICES",12,true)); left.Children.Add(devices);Translate(DrawComponents);
        var actions=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,10,0,0)};left.Children.Add(actions);
        rescan=ActionButton(()=>T("Quét thiết bị","Scan devices"),()=>{ReadComponents();Scan();}); actions.Children.Add(rescan);
        actions.Children.Add(ActionButton(()=>T("Sơ đồ LED","LED Mapping"),ShowMapping));
        discovery.Margin=new Thickness(0,8,0,8);discovery.FontSize=12;discovery.SetResourceReference(TextBlock.ForegroundProperty,"Muted");left.Children.Add(discovery);
        var right=new StackPanel(); sections.Children.Add(right);
        var controlsHeading=Label("ĐIỀU KHIỂN","CONTROLS",12,true);
        right.Children.Add(controlsHeading);
        var jump=ActionButton(()=>T("Điều khiển","Controls"),()=>{
            hex.Focus();
            var position=controlsHeading.TranslatePoint(new Point(),body);
            scroll.ScrollToVerticalOffset(position.Y + body.Margin.Top);
        });
        jump.Visibility=Visibility.Collapsed;
        bar.Children.Add(jump);
        sections.SizeChanged+=(s,e)=>{
            jump.Visibility=Sections.Wide(e.NewSize.Width)?Visibility.Collapsed:Visibility.Visible;
        };
        right.Children.Add(Label("Màu ánh sáng","Light colour",14));
        var colours=new DockPanel(); DockPanel.SetDock(swatch,Dock.Left); colours.Children.Add(swatch); colours.Children.Add(hex); right.Children.Add(colours);
        Translate(()=>{AutomationProperties.SetName(hex,T("Mã màu HEX","HEX colour")); AutomationProperties.SetName(swatch,T("Chọn màu","Choose colour"));});
        swatch.Click+=(s,e)=>ChooseColour();
        var invalid=Label("Nhập 6 chữ số HEX (ví dụ #D7D9CF).","Enter six HEX digits (e.g. #D7D9CF).",12);
        right.Children.Add(invalid);
        hex.TextChanged+=(s,e)=>{uint value; string raw=hex.Text.Trim(); if(raw.StartsWith("#")) raw=raw.Substring(1);
            bool ok=raw.Length==6 && uint.TryParse(raw,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value);
            invalid.Visibility=ok?Visibility.Collapsed:Visibility.Visible;
            if(ok){color=Convert.ToUInt32(raw,16); swatch.Background=BrushOf("#"+raw); UpdatePreview();}
        };
        var brightness=new DockPanel {Margin=new Thickness(0,12,0,0)}; DockPanel.SetDock(percent,Dock.Right); brightness.Children.Add(percent);
        brightness.Children.Add(Label("Độ sáng","Brightness",14)); right.Children.Add(brightness); right.Children.Add(level);
        Translate(()=>AutomationProperties.SetName(level,T("Độ sáng","Brightness")));
        level.ValueChanged+=(s,e)=>{percent.Text=((int)level.Value)+"%"; UpdatePreview();};
        right.Children.Add(Label("Chuyển động","Motion",14));
        mode=ActionButton(()=>EffectName(effect)+"  ▾",ShowModes);right.Children.Add(mode);
        right.Children.Add(ActionButton(()=>T("Hủy chuyển động","Stop animation"),StopAnimation));
        BuildEffectControls(right);


        LoadProfile(); Refresh();
        inputs.Changed+=()=>Dispatcher.BeginInvoke(new Action(Status));
        InitSession();
        var placement=new Placement(this);
        SourceInitialized+=(s,e)=>{placement.Restore(state);TitleTheme();};
        LocationChanged+=(s,e)=>placement.Capture(); SizeChanged+=(s,e)=>placement.Capture();
        engine.Changed+=()=>Dispatcher.BeginInvoke(new Action(Status));
        var refreshTimer=new System.Windows.Threading.DispatcherTimer {Interval=TimeSpan.FromMilliseconds(250)};
        refreshTimer.Tick+=(s,e)=>{refreshTimer.Stop(); Scan();};
        engine.InventoryChanged+=()=>Dispatcher.BeginInvoke(new Action(()=>{
            if(!closed){refreshTimer.Stop();refreshTimer.Start();}
        }));
        var backendTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
        backendTimer.Tick+=async (s,e)=>{
            if(closed || scanning || pollingBackends)return;
            pollingBackends=true;
            try{if((engine.EneRuntimeAppeared() || await engine.SdkInventoryChanged()) && !closed && !scanning)Scan();}
            catch(Exception ex){LogFailure("backend inventory",ex);}
            finally{pollingBackends=false;}
        };
        startHardware=()=>{ReadComponents();outputArmed=(string)state.Attribute("applyOnStart")!="false";if(outputArmed)Apply();try {engine.Watch();} catch(Exception ex){LogFailure("watch",ex);}Scan();backendTimer.Start();};
        Activated+=(s,e)=>{engine.SetForeground(true);engine.RetryUnavailable();};
        Deactivated+=(s,e)=>engine.SetForeground(false);
        Loaded+=(s,e)=>StartSession();
        Closing+=(s,e)=>{if(!exiting && tray!=null){e.Cancel=true;Hide();return;}closed=true;if(started)UnsubscribeSystem(); refreshTimer.Stop();backendTimer.Stop();placement.Save(state); Save(); previewTimer.Stop(); saveTimer.Stop(); DisposeTray(); inputs.Dispose(); engine.Dispose();};
    }
    void Status() {
        discovery.Text=scanning?T("Đang tìm thiết bị…","Searching for devices…"):error?T("Không quét được thiết bị LED. Hãy quét lại.","Could not scan LED devices. Try scanning again."):
            lamps.Length==0?T("Chưa tìm thấy thiết bị LED tương thích.","No compatible LED devices found."):
            lamps.Count(x=>x.Included && !x.Failed)+T(" / "+lamps.Length+" thiết bị tham gia"," / "+lamps.Length+" devices included");
        var active=lamps.Where(l=>l.Included || l.Independent).ToArray();
        if(active.Length>0 && active.All(l=>l.Applied && !l.Failed))
            discovery.Text+="\n"+T("Đã gửi dữ liệu LED tới các thiết bị đã chọn.","LED data sent to selected devices.");
        if(inputs.Unavailable)discovery.Text+="\n"+T("Nguồn dữ liệu hiệu ứng chưa khả dụng.","Effect input is unavailable.");
        if(lamps.Any(x=>x.Unavailable))discovery.Text+="\n"+T("Windows chưa cấp quyền LED. Kiểm tra Ánh sáng động trong Cài đặt Windows.","Windows has not granted LED control. Check Dynamic Lighting in Windows Settings.");
        else if(lamps.Any(x=>x.LastError!=0))discovery.Text+="\n"+T("Ghi LED thất bại. Xem Chẩn đoán phần cứng.","LED write failed. See Hardware diagnostics.");
    }
    async void Scan() {
        if(closed) return;
        if(scanning){scanAgain=true;return;}
        scanning=true;rescan.IsEnabled=false; Status();
        try {var found=await engine.Scan(); if(closed)return; lamps=found; error=false; 
            foreach(var lamp in lamps)RestoreMapping(lamp);
            DrawComponents();
            if(lamps.Length>0 && outputArmed){engine.RetryUnavailable();Apply();}
        } catch(Exception ex) {error=true;LogFailure("scan",ex);}
        finally {scanning=false; if(!closed){rescan.IsEnabled=true;Status();if(scanAgain){scanAgain=false;Scan();}}}
    }
    void SaveLighting(){
        uint value;
        string raw=hex.Text.Trim().TrimStart('#');
        if(raw.Length!=6 || !uint.TryParse(raw,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out value)){
            hex.Focus();return;
        }
        color=value;on=true;
        foreach(var lamp in lamps.Where(l=>l.Included)){
            lamp.Independent=false;
            if(lamp.Remote!=null)lamp.Remote.Native=null;
            MapEntry(lamp).SetAttributeValue("independent",false);
            MapEntry(lamp).SetAttributeValue("native",null);
        }
        engine.RetryUnavailable();
        Apply();Save();Status();
    }
    void ChooseColour() {
        ColourPanel();
    }
    void StopAnimation(){
        effect=0;
        foreach(var lamp in lamps.Where(l=>l.Remote!=null && (l.Included || l.Independent))){
            lamp.Remote.Native=null;
            MapEntry(lamp).SetAttributeValue("native",null);
        }
        UpdateEffectControls();Refresh();Apply();Save();
    }
    void ShowProfiles(){ProfileMenu();}
    void LoadProfile() {
        loading=true;
        string suffix=preset.ToString(), raw=(string)state.Attribute("color"+suffix);
        uint saved;
        color=raw!=null && raw.Length==6 && uint.TryParse(raw,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out saved)?saved:(preset==0?0xd7d9cfu:0xf2a56eu);
        hex.Text="#"+color.ToString("X6");
        int v; level.Value=int.TryParse((string)state.Attribute("level"+suffix),out v)?Math.Max(0,Math.Min(100,v)):(preset==0?80:30);
        percent.Text=((int)level.Value)+"%"; effect=ReadInt("effect"+suffix,(string)state.Attribute("motion"+suffix)=="true"?1:0,0,Effects.English.Length-1);
        speed.Value=ReadInt("speed"+suffix,50,1,100);reverse=(string)state.Attribute("reverse"+suffix)=="true";
        previewEnabled=(string)state.Attribute("preview")!="false";fps=ReadInt("fps"+suffix,ReadInt("fps",25,10,60),10,60);
        shape=ReadInt("transition"+suffix,3,0,5);duration=ReadInt("duration"+suffix,350,0,3000);route=ReadInt("route"+suffix,0,0,7);
        SyncLayers();SyncParameters();loading=false;UpdateEffectControls();
    }
    void StoreProfile() {
        state.SetAttributeValue("color"+preset,color.ToString("X6")); state.SetAttributeValue("level"+preset,(int)level.Value); state.SetAttributeValue("fps"+preset,fps);state.SetAttributeValue("transition"+preset,shape);state.SetAttributeValue("duration"+preset,duration);state.SetAttributeValue("route"+preset,route);state.SetAttributeValue("effect"+preset,effect);state.SetAttributeValue("speed"+preset,(int)speed.Value);state.SetAttributeValue("reverse"+preset,reverse);
    }
    void Apply() {if(!loading && !closed) {outputArmed=true;inputs.Select(OutputOn?effect:-1);engine.Options(shape,duration,route);engine.Apply(color,level.Value/100,OutputOn,effect,speed.Value/160.0,reverse,fps);UpdatePreview();QueueSave();}}
    void Save() {
        StoreProfile();state.SetAttributeValue("language",english?"en":"vi");state.SetAttributeValue("theme",light?"light":"dark");state.SetAttributeValue("power",on);state.SetAttributeValue("profile",preset);
        try { Directory.CreateDirectory(Path.GetDirectoryName(path)); string tmp=path+"."+Guid.NewGuid()+".tmp"; state.Save(tmp);
            if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
    }
}
}



















