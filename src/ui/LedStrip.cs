using System;
using System.Windows;
using System.Windows.Media;
using System.Collections.Generic;
namespace Mach {
internal sealed class LedStrip : FrameworkElement {
    readonly uint[] pixels=new uint[32];
    readonly Dictionary<uint,SolidColorBrush> brushes=new Dictionary<uint,SolidColorBrush>();
    public LedStrip(){Height=24;Margin=new Thickness(0,3,0,6);}
    readonly Transition fade=new Transition();
    public int Shape,Duration;
    public void Sample(int mode,uint color,double gain,double time,bool reverse){
        fade.Begin(pixels,mode,Shape,Duration);
        Effects.Paint(pixels,pixels.Length,0,pixels.Length,mode,color,gain,time,reverse?1:0);
        fade.Blend(pixels,gain>0);InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc){
        double pitch=ActualWidth/pixels.Length;
        if(pitch<=0)return;
        if(brushes.Count>512)brushes.Clear();
        for(int i=0;i<pixels.Length;i++){
            uint pixel=pixels[i];SolidColorBrush brush;
            if(!brushes.TryGetValue(pixel,out brush)){
                brush=new SolidColorBrush(Color.FromRgb((byte)(pixel>>16),(byte)(pixel>>8),(byte)pixel));
                brush.Freeze();brushes[pixel]=brush;
            }
            dc.DrawRoundedRectangle(brush,null,new Rect(i*pitch,3,Math.Max(1,pitch-2),Math.Max(1,ActualHeight-6)),2,2);
        }
    }
}
}

