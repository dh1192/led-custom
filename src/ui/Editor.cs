using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using System.Globalization;
namespace Mach {
public sealed partial class ConsoleWindow{
    Button editLayers;
    XElement Composition(){
        var x=Profiles().First(p=>(int)p.Attribute("id")==preset);
        var stack=x.Element("layers");
        if(stack==null){stack=new XElement("layers",NewLayer(3,0x69dbbd));x.Add(stack);}
        return stack;
    }
    static XElement NewLayer(int mode,uint color){return new XElement("layer",new XAttribute("mode",mode),new XAttribute("rgb",color.ToString("X6")));}
    static int Number(XElement el,string key,int fallback,int min,int max){
        int v;return int.TryParse((string)el.Attribute(key),out v)?Math.Max(min,Math.Min(max,v)):fallback;
    }
    static uint Rgb(XElement el){uint v;return uint.TryParse((string)el.Attribute("rgb"),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out v)?v&0xffffff:0xd7d9cf;}
    void SyncLayers(){
        var data=Composition().Elements("layer").Take(64).Select(x=>new Effects.Layer{
            mode=Number(x,"mode",0,0,12),color=Rgb(x),blend=Number(x,"blend",0,0,5),reverse=Number(x,"reverse",0,0,1),
            opacity=Number(x,"opacity",100,0,100)/100.0,start=Number(x,"start",0,0,99)/100.0,end=Number(x,"end",100,1,100)/100.0,
            from=Number(x,"from",100,0,100)/100.0,to=Number(x,"to",100,0,100)/100.0,delay=Number(x,"delay",0,0,100)/100.0,
            zoneStart=Number(x,"lo",0,0,99)/100.0,zoneEnd=Number(x,"hi",100,1,100)/100.0}).ToArray();
        Effects.ConfigureLayers(data,data.Length);
    }
    void EditLayers(){
        var stack=Composition();var panel=new StackPanel();var w=Dialog(T("Biên tập hiệu ứng","Effect editor"),panel,480,580);
        var selector=new ComboBox();panel.Children.Add(selector);var actions=new WrapPanel();panel.Children.Add(actions);
        var fields=new StackPanel();panel.Children.Add(fields);
        Action changed=()=>{SyncLayers();Apply();};
        Action show=()=>{
            fields.Children.Clear();var x=selector.SelectedValue as XElement;if(x==null)return;
            Action<string,string[],string,int> select=(label,options,key,defaultValue)=>{
                fields.Children.Add(new TextBlock{Text=label,Margin=new Thickness(0,8,0,2)});
                var box=new ComboBox{ItemsSource=options,SelectedIndex=Number(x,key,defaultValue,0,options.Length-1)};
                fields.Children.Add(box);box.SelectionChanged+=(s,e)=>{x.SetAttributeValue(key,box.SelectedIndex);changed();};
            };
            select(T("Hiệu ứng","Effect"),(english?Effects.English:Effects.Vietnamese).Take(13).ToArray(),"mode",0);
            select(T("Hòa trộn","Blend"),english?new[]{"Normal","Additive","Multiply","Screen","Maximum","Alpha blend"}:new[]{"Thường","Cộng","Nhân","Lọc sáng","Cực đại","Trộn alpha"},"blend",0);
            select(T("Hướng","Direction"),new[]{T("Thuận","Forward"),T("Ngược","Reverse")},"reverse",0);
            fields.Children.Add(new TextBlock{Text=T("Màu HEX","HEX colour")});var hexInput=new TextBox{Text=Rgb(x).ToString("X6"),MaxLength=6};fields.Children.Add(hexInput);
            hexInput.TextChanged+=(s,e)=>{uint v;if(hexInput.Text.Length==6 && uint.TryParse(hexInput.Text,NumberStyles.HexNumber,null,out v)){x.SetAttributeValue("rgb",hexInput.Text);changed();}};
            Action<string,string,int,int,int> slider=(key,label,start,min,max)=>{
                var caption=new TextBlock{Margin=new Thickness(0,6,0,1)};fields.Children.Add(caption);
                var v=new Slider{Minimum=min,Maximum=max,Value=Number(x,key,start,min,max),IsSnapToTickEnabled=true};
                fields.Children.Add(v);Action display=()=>caption.Text=label+"   "+(int)v.Value+"%";display();
                v.ValueChanged+=(s,e)=>{x.SetAttributeValue(key,(int)v.Value);display();changed();};
            };
            slider("opacity",T("Độ trong đục","Opacity"),100,0,100);
            slider("start",T("Bắt đầu trên dòng thời gian","Timeline start"),0,0,99);
            slider("end",T("Kết thúc trên dòng thời gian","Timeline end"),100,1,100);
            slider("from",T("Mức sáng khung đầu","First keyframe level"),100,0,100);
            slider("to",T("Mức sáng khung cuối","Last keyframe level"),100,0,100);
            slider("delay",T("Độ trễ theo chu kỳ","Loop delay"),0,0,100);
            slider("lo",T("Đầu vùng LED","LED region start"),0,0,99);slider("hi",T("Cuối vùng LED","LED region end"),100,1,100);
        };
        Action<int> fill=i=>{
            selector.Items.Clear();int n=0;foreach(var x in stack.Elements("layer")){
                selector.Items.Add(new ComboBoxItem{Content=T("Lớp ","Layer ")+(++n),Tag=x});
            }selector.SelectedValuePath="Tag";selector.SelectedIndex=Math.Max(0,Math.Min(i,n-1));
        };
        selector.SelectionChanged+=(s,e)=>show();
        actions.Children.Add(Command(T("Thêm lớp","Add layer"),()=>{if(selector.Items.Count>=64)return;stack.Add(NewLayer(0,color));fill(selector.Items.Count);changed();}));
        actions.Children.Add(Command(T("Xóa lớp","Remove layer"),()=>{if(selector.Items.Count<2)return;int i=selector.SelectedIndex;((XElement)selector.SelectedValue).Remove();fill(i);changed();}));
        Action<int> move=d=>{int i=selector.SelectedIndex,j=i+d;if(j<0 || j>=selector.Items.Count)return;var x=(XElement)selector.SelectedValue;
            var other=stack.Elements("layer").ElementAt(j);x.Remove();if(d<0)other.AddBeforeSelf(x);else other.AddAfterSelf(x);fill(j);changed();};
        actions.Children.Add(Command(T("Lên","Up"),()=>move(-1)));actions.Children.Add(Command(T("Xuống","Down"),()=>move(1)));
        fill(0);w.ShowDialog();
    }
}
}
