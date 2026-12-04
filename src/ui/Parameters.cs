using System;
using System.Linq;
using System.Windows.Controls;
using System.Xml.Linq;
using System.Globalization;
namespace Mach {
public sealed partial class ConsoleWindow{
    XElement Parameters(){
        var p=Profiles().First(x=>(int)x.Attribute("id")==preset);var options=p.Element("parameters");
        if(options==null){options=new XElement("parameters");p.Add(options);}return options;
    }
    void SyncParameters(){
        var x=Parameters();uint second;
        bool palette=uint.TryParse((string)x.Attribute("second"),NumberStyles.HexNumber,null,out second);
        Effects.ConfigureOptions(new Effects.Options{
            wavelength=Number(x,"wavelength",100,10,400),width=Number(x,"width",32,1,100),trail=Number(x,"trail",100,10,300),
            fade=Number(x,"fade",100,10,300),spread=Number(x,"spread",100,10,400),density=Number(x,"density",22,1,100),
            intensity=Number(x,"intensity",100,0,100),frequency=Number(x,"frequency",100,10,400),mirror=Number(x,"mirror",0,0,1),
            seed=Number(x,"seed",0,0,65535),secondary=second,palette=palette?1:0});
    }
    void AddEffectOptions(Panel panel){
        var x=Parameters();Action changed=()=>{SyncParameters();Apply();};
        Action<string,string,int,int,int> slider=(key,title,start,min,max)=>Knob(panel,title,Number(x,key,start,min,max),min,max,key=="seed"?"":"%",i=>{x.SetAttributeValue(key,i);changed();});
        if(effect==3)slider("wavelength",T("Bước sóng","Wavelength"),100,10,400);
        if(effect==9 || effect==10)slider("width",T("Độ rộng","Width"),32,1,100);
        if(effect==6 || effect==7)slider("trail",T("Chiều dài đuôi","Trail length"),100,10,300);
        if(effect==6 || effect==7 || effect==12)slider("fade",T("Độ suy giảm","Fade"),100,10,300);
        if(effect==8)slider("spread",T("Độ lan","Spread"),100,10,400);
        if(effect==12)slider("density",T("Mật độ","Density"),22,1,100);
        if(effect==11)slider("intensity",T("Cường độ","Intensity"),100,0,100);
        if(effect==11 || effect==12){slider("frequency",T("Tần số","Frequency"),100,10,400);slider("seed",T("Hạt ngẫu nhiên","Random seed"),0,0,65535);}
        if(effect==4 || effect==5){
            panel.Children.Add(new TextBlock{Text=T("Màu thứ hai · HEX","Second palette colour · HEX")});
            var field=new TextBox{Text=(string)x.Attribute("second")??"",MaxLength=6};panel.Children.Add(field);
            field.TextChanged+=(s,e)=>{uint v;if(field.Text.Length==0 || (field.Text.Length==6 && uint.TryParse(field.Text,NumberStyles.HexNumber,null,out v))){
                x.SetAttributeValue("second",field.Text.Length==0?null:field.Text);changed();}};
        }
        if(Effects.Spatial(effect)){var mirror=new CheckBox{Content=T("Đối xứng","Mirror"),IsChecked=Number(x,"mirror",0,0,1)==1};panel.Children.Add(mirror);
            mirror.Click+=(s,e)=>{x.SetAttributeValue("mirror",mirror.IsChecked==true?1:0);changed();};}
    }
}
}
