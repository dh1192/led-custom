using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Xml.Linq;
using System.Reflection;
using Forms=System.Windows.Forms;
using Microsoft.Win32;
namespace Mach {
public sealed partial class ConsoleWindow {
    Forms.NotifyIcon tray;
    bool exiting,started;
    Action startHardware;
    bool Flag(string key){return (string)state.Attribute(key)=="true";}
    void QueueSave(){if(loading || closed)return;saveTimer.Stop();saveTimer.Start();}
    void InitSession(){
        saveTimer.Tick+=(s,e)=>{saveTimer.Stop();Save();};
    }
    internal void StartSession(){
            if(started)return;started=true;SubscribeSystem();
            try{
                using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    key.SetValue("GlowRelay","\""+Assembly.GetExecutingAssembly().Location+"\" --tray");
            }catch(UnauthorizedAccessException ex){LogFailure("startup",ex);}
            catch(System.Security.SecurityException ex){LogFailure("startup",ex);}
            tray=new Forms.NotifyIcon{Text="GlowRelay",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),Visible=true};
            tray.DoubleClick+=(sender,args)=>Reveal();
            tray.ContextMenuStrip=new Forms.ContextMenuStrip();
            tray.ContextMenuStrip.Opening+=(sender,args)=>{TrayMenu();args.Cancel=false;};
            if(startHardware!=null)startHardware();
    }
    internal void Reveal(){Show();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();}
    void DisposeTray(){if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Icon.Dispose();tray.Dispose();}}
    void TrayMenu(){
        var items=tray.ContextMenuStrip.Items;while(items.Count>0)items[0].Dispose();
        items.Add(T("Mở GlowRelay","Open GlowRelay"),null,(s,e)=>Reveal());
        items.Add(T("Hủy chuyển động","Stop animation"),null,(s,e)=>StopAnimation());
        items.Add(T("Chẩn đoán phần cứng","Hardware diagnostics"),null,(s,e)=>{Reveal();Diagnostics();});
        items.Add(on?T("Tắt LED","Turn LEDs off"):T("Bật LED","Turn LEDs on"),null,(s,e)=>{on=!on;Refresh();Apply();});
        var profiles=new Forms.ToolStripMenuItem(T("Hồ sơ","Profiles"));items.Add(profiles);
        foreach(var x in Profiles()){int i=(int)x.Attribute("id");profiles.DropDownItems.Add(ProfileName(i),null,(s,e)=>SwitchProfile(i));}
        var levels=new Forms.ToolStripMenuItem(T("Độ sáng","Brightness"));items.Add(levels);
        foreach(int v in new[]{10,25,50,75,100}){int selected=v;levels.DropDownItems.Add(v+"%",null,(s,e)=>level.Value=selected);}
        items.Add(T("Thoát GlowRelay","Quit GlowRelay"),null,(s,e)=>{exiting=true;Close();});
    }
    void ToggleLanguage(){english=!english;Refresh();RefreshRows();QueueSave();}
    void ToggleTheme(){followSystem=false;state.SetAttributeValue("systemTheme",false);light=!light;Theme();Refresh();QueueSave();}
    void ShowSettings(){
        var menu=new ContextMenu{PlacementTarget=this,Placement=System.Windows.Controls.Primitives.PlacementMode.Top};
        Action<string,Action,bool> add=(name,act,check)=>{var item=new MenuItem{Header=name,IsChecked=check};item.Click+=(s,e)=>act();menu.Items.Add(item);};
        add(T("Ngôn ngữ  ·  English","Language  ·  Tiếng Việt"),ToggleLanguage,false);
        add(light?T("Dùng giao diện tối","Use dark theme"):T("Dùng giao diện sáng","Use light theme"),ToggleTheme,false);
        add(T("Xem trước hiệu ứng","Effect preview"),()=>{previewEnabled=!previewEnabled;state.SetAttributeValue("preview",previewEnabled);UpdateEffectControls();QueueSave();},previewEnabled);
        add(T("Đóng xuống khay hệ thống","Close to system tray"),()=>{state.SetAttributeValue("closeToTray",!Flag("closeToTray"));QueueSave();},Flag("closeToTray"));
        add(T("Giao diện theo Windows","Follow Windows theme"),()=>{followSystem=!followSystem;state.SetAttributeValue("systemTheme",followSystem);if(followSystem)light=SystemLight();Theme();Refresh();QueueSave();},followSystem);
        add(T("Tắt LED khi khóa màn hình","LEDs off while locked"),()=>{state.SetAttributeValue("offWhenLocked",!Flag("offWhenLocked"));Apply();},Flag("offWhenLocked"));
        add(T("Yêu cầu tắt LED trước khi ngủ","Request LEDs off before sleep"),()=>{state.SetAttributeValue("offDuringSleep",!Flag("offDuringSleep"));QueueSave();},Flag("offDuringSleep"));
        add(T("Yêu cầu tắt LED khi kết thúc phiên","Request LEDs off at sign-out or shutdown"),()=>{state.SetAttributeValue("offAtShutdown",!Flag("offAtShutdown"));QueueSave();},Flag("offAtShutdown"));
        add(T("Nhật ký chẩn đoán","Diagnostic logging"),()=>{state.SetAttributeValue("logging",!Flag("logging"));QueueSave();},Flag("logging"));
        add(T("Chẩn đoán phần cứng…","Hardware diagnostics…"),Diagnostics,false);
        add(T("Ưu tiên OpenRGB khi trùng thiết bị","Prefer OpenRGB for overlapping devices"),()=>{
            engine.UseOpenRgb=!engine.UseOpenRgb;
            state.SetAttributeValue("openRgb",engine.UseOpenRgb);
            Save();
            Scan();
        },engine.UseOpenRgb);
        add(T("RAM qua Windows hoặc OpenRGB","Use Windows or OpenRGB for RAM"),()=>{
            engine.UseEneRam=!engine.UseEneRam;
            state.SetAttributeValue("skipEneRam",!engine.UseEneRam);
            Save();
            Scan();
        },!engine.UseEneRam);
        add(T("Áp dụng hồ sơ khi khởi động","Apply profile on startup"),()=>{
            bool active=(string)state.Attribute("applyOnStart")!="false";state.SetAttributeValue("applyOnStart",!active);QueueSave();
        },(string)state.Attribute("applyOnStart")!="false");
        add(T("Khôi phục tùy chọn ứng dụng…","Reset application preferences…"),ResetPreferences,false);
        bool startup=false;using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))startup=key!=null && key.GetValue("GlowRelay")!=null;
        add(T("Khởi động ẩn cùng Windows","Start in tray with Windows"),()=>{
            try{using(var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
                if(startup)key.DeleteValue("GlowRelay",false);else key.SetValue("GlowRelay","\""+Assembly.GetExecutingAssembly().Location+"\" --tray");
            }}catch(UnauthorizedAccessException){MessageBox.Show(this,T("Windows đã từ chối thay đổi mục khởi động.","Windows denied the startup change."));}
        },startup);
        var performance=new MenuItem{Header=T("Tần số cập nhật","Frame rate")};menu.Items.Add(performance);
        foreach(int rate in new[]{12,25,50,60}){int value=rate;var item=new MenuItem{Header=(rate==12?T("Tiết kiệm","Eco"):rate==25?T("Cân bằng","Balanced"):rate==50?T("Mượt","Smooth"):T("Thích ứng","Adaptive"))+" · "+rate+" FPS",IsChecked=fps==rate};
            item.Click+=(s,e)=>{fps=value;state.SetAttributeValue("fps",fps);Apply();};performance.Items.Add(item);}
        menu.IsOpen=true;
    }
    void ResetPreferences(){
        if(MessageBox.Show(this,T("Khôi phục tùy chọn giao diện, khay và hiệu suất? Hồ sơ ánh sáng được giữ lại.","Restore appearance, tray and performance preferences? Your lighting profiles will be kept."),"GlowRelay",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        foreach(string key in new[]{"language","theme","systemTheme","preview","closeToTray","offWhenLocked","offDuringSleep","offAtShutdown","logging","fps","applyOnStart"})state.SetAttributeValue(key,null);
        english=false;light=false;followSystem=false;previewEnabled=true;fps=25;
        Theme();Refresh();RefreshRows();UpdateEffectControls();QueueSave();
    }
    XElement[] Profiles(){
        if(!state.Elements("profile").Any())for(int i=0;i<2;i++)state.Add(new XElement("profile",new XAttribute("id",i)));
        return state.Elements("profile").ToArray();
    }
    string ProfileName(int id){
        var item=Profiles().FirstOrDefault(x=>(int)x.Attribute("id")==id);
        return (item==null?null:(string)item.Attribute("name"))??(id==0?T("Hằng ngày","Everyday"):T("Buổi tối","Evening"));
    }
    void SwitchProfile(int id){StoreProfile();preset=id;LoadProfile();foreach(var lamp in lamps)RestoreMapping(lamp);RefreshRows();Refresh();Apply();}
    string AskName(string title,string initial){
        var body=new StackPanel();var input=new TextBox{Text=initial,MaxLength=70};body.Children.Add(input);
        var w=Dialog(title,body,340,185);string value=null;
        body.Children.Add(Command(T("Lưu","Save"),()=>{if(input.Text.Trim().Length>0){value=input.Text.Trim();w.Close();}}));
        w.Loaded+=(s,e)=>{input.Focus();input.SelectAll();};w.ShowDialog();return value;
    }
    static readonly string[] ProfileKeys={"color","level","effect","speed","reverse","motion","transition","duration","route","fps"};
    XElement ExportData(int id){
        StoreProfile();var data=new XElement("GlowRelayProfile",new XAttribute("name",ProfileName(id)));
        data.Add(new XElement(Composition()),new XElement(Parameters()));
        foreach(var key in ProfileKeys)data.SetAttributeValue(key,(string)state.Attribute(key+id));
        foreach(var x in state.Elements("device").Where(d=>(string)d.Attribute("profile")==id.ToString()))data.Add(new XElement(x));return data;
    }
    void AddProfile(XElement data,string name){
        int id=Profiles().Max(x=>(int)x.Attribute("id"))+1;
        state.Add(new XElement("profile",new XAttribute("id",id),new XAttribute("name",name)));
        if(data.Element("parameters")!=null)Profiles().First(p=>(int)p.Attribute("id")==id).Add(new XElement(data.Element("parameters")));
        if(data.Element("layers")!=null){var stack=new XElement("layers",data.Element("layers").Elements("layer").Take(64));if(stack.HasElements)Profiles().First(p=>(int)p.Attribute("id")==id).Add(stack);}
        foreach(var key in ProfileKeys)state.SetAttributeValue(key+id,(string)data.Attribute(key));
        foreach(var x in data.Elements("device").Where(x=>x.Attribute("id")!=null)){var copy=new XElement(x);copy.SetAttributeValue("profile",id);state.Add(copy);}
        SwitchProfile(id);
    }
    void ProfileMenu(){
        var menu=new ContextMenu{PlacementTarget=this,Placement=System.Windows.Controls.Primitives.PlacementMode.Top};
        Action<string,Action,bool> add=(text,action,check)=>{var m=new MenuItem{Header=text,IsChecked=check};m.Click+=(s,e)=>action();menu.Items.Add(m);};
        foreach(var p in Profiles()){int id=(int)p.Attribute("id");add(ProfileName(id),()=>SwitchProfile(id),id==preset);}
        menu.Items.Add(new Separator());
        add(T("Hồ sơ mới…","New profile…"),()=>{var n=AskName(T("Tên hồ sơ","Profile name"),"");if(n!=null)AddProfile(new XElement("profile"),n);},false);
        add(T("Sao chép…","Duplicate…"),()=>{var n=AskName(T("Sao chép hồ sơ","Duplicate profile"),ProfileName()+" (2)");if(n!=null)AddProfile(ExportData(preset),n);},false);
        add(T("Đổi tên…","Rename…"),()=>{var n=AskName(T("Đổi tên hồ sơ","Rename profile"),ProfileName());if(n!=null){Profiles().First(x=>(int)x.Attribute("id")==preset).SetAttributeValue("name",n);Refresh();QueueSave();}},false);
        add(T("Xuất hồ sơ…","Export profile…"),()=>{var d=new SaveFileDialog{FileName="GlowRelay-profile",DefaultExt=".xml",Filter="XML|*.xml"};if(d.ShowDialog(this)==true)try{ExportData(preset).Save(d.FileName);}catch(IOException){MessageBox.Show(this,T("Không ghi được tệp.","Could not write file."));}},false);
        add(T("Nhập hồ sơ…","Import profile…"),()=>{var d=new OpenFileDialog{Filter="XML|*.xml"};if(d.ShowDialog(this)!=true)return;
            try{if(new FileInfo(d.FileName).Length>1048576)throw new InvalidDataException();var data=XElement.Load(d.FileName);
                if(data.Name!="GlowRelayProfile")throw new InvalidDataException();var n=AskName(T("Nhập hồ sơ","Import profile"),(string)data.Attribute("name")??"");if(n!=null)AddProfile(data,n);
            }catch(Exception){MessageBox.Show(this,T("Không đọc được hồ sơ GlowRelay.","Could not read the GlowRelay profile."));}},false);
        if(Profiles().Length>1)add(T("Xóa hồ sơ…","Delete profile…"),()=>{
            if(MessageBox.Show(this,T("Xóa hồ sơ này?","Delete this profile?"),ProfileName(),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            int old=preset;SwitchProfile((int)Profiles().First(x=>(int)x.Attribute("id")!=old).Attribute("id"));
            Profiles().First(x=>(int)x.Attribute("id")==old).Remove();foreach(var key in ProfileKeys)state.SetAttributeValue(key+old,null);
            state.Elements("device").Where(d=>(string)d.Attribute("profile")==old.ToString()).Remove();QueueSave();},false);
        menu.IsOpen=true;
    }
}
}










