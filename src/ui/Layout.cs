using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Drawing;
using Screen = System.Windows.Forms.Screen;
using System.Xml.Linq;

namespace Mach {
// Both sections stay mounted as the available viewport changes.
public sealed class Sections : Panel {
    const double gap = 28, minimumColumn = 302;
    public static bool Wide(double width) { return width >= minimumColumn * 2 + gap; }
    protected override System.Windows.Size MeasureOverride(System.Windows.Size available) {
        bool wide = Wide(available.Width);
        double width = wide ? (available.Width-gap)/2 : available.Width;
        double height = wide ? 0 : gap;
        foreach (UIElement child in Children) {
            child.Measure(new System.Windows.Size(width,double.PositiveInfinity));
            height = wide ? Math.Max(height,child.DesiredSize.Height) : height+child.DesiredSize.Height;
        }
        return new System.Windows.Size(available.Width,height);
    }
    protected override System.Windows.Size ArrangeOverride(System.Windows.Size size) {
        bool wide = Wide(size.Width);
        double width = wide ? (size.Width-gap)/2 : size.Width, offset = 0;
        foreach (UIElement child in Children) {
            child.Arrange(new Rect(wide ? offset : 0, wide ? 0 : offset,width,child.DesiredSize.Height));
            offset += (wide ? width : child.DesiredSize.Height)+gap;
        }
        return size;
    }
}
public sealed class Placement {
    [StructLayout(LayoutKind.Sequential)] struct Bounds { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref Bounds bounds,uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    static int MonitorDpi(Rectangle rect) {
        var bounds=new Bounds { Left=rect.Left, Top=rect.Top, Right=rect.Right, Bottom=rect.Bottom };
        uint x,y;
        var monitor=MonitorFromRect(ref bounds,2); // MONITOR_DEFAULTTONEAREST
        return GetDpiForMonitor(monitor,0,out x,out y)==0 ? (int)x : 0;
    }
    readonly Window window;
    Rectangle normal;
    int normalDpi;
    public Placement(Window window) { this.window=window; }
    public void Capture() {
        Bounds b;
        if(window.WindowState == WindowState.Normal && GetWindowRect(new WindowInteropHelper(window).Handle,out b) && b.Right>b.Left && b.Bottom>b.Top)
        {
            normal=Rectangle.FromLTRB(b.Left,b.Top,b.Right,b.Bottom);
            var source=PresentationSource.FromVisual(window);
            if(source!=null && source.CompositionTarget!=null)
                normalDpi=(int)Math.Round(96*source.CompositionTarget.TransformToDevice.M11);
        }
    }
    public void Save(XElement state) {
        if(normal.IsEmpty) return;
        state.SetAttributeValue("x",normal.X); state.SetAttributeValue("y",normal.Y);
        state.SetAttributeValue("w",normal.Width); state.SetAttributeValue("h",normal.Height);
        state.SetAttributeValue("dpi",normalDpi>0?(int?)normalDpi:null);
        state.SetAttributeValue("max",window.WindowState==WindowState.Maximized);
    }
    public static Rectangle Fit(Rectangle target,Rectangle area) {
        int w=Math.Min(target.Width,area.Width), h=Math.Min(target.Height,area.Height);
        return new Rectangle(Math.Max(area.Left,Math.Min(target.X,area.Right-w)),Math.Max(area.Top,Math.Min(target.Y,area.Bottom-h)),w,h);
    }
    public static Rectangle RestoreBounds(Rectangle target,Rectangle area,int savedDpi,int targetDpi) {
        if(savedDpi>0 && targetDpi>0) {
            double ratio=(double)targetDpi/savedDpi;
            target.Width=(int)Math.Max(1,Math.Min(area.Width,Math.Round(target.Width*ratio)));
            target.Height=(int)Math.Max(1,Math.Min(area.Height,Math.Round(target.Height*ratio)));
        }
        return Fit(target,area);
    }
    public void Restore(XElement state) {
        Capture();
        Rectangle target=normal;
        int x,y,w,h;
        if(int.TryParse((string)state.Attribute("x"),out x) && int.TryParse((string)state.Attribute("y"),out y) &&
           int.TryParse((string)state.Attribute("w"),out w) && int.TryParse((string)state.Attribute("h"),out h) && w>0 && h>0)
            target=new Rectangle(x,y,w,h);
        int savedDpi;
        int.TryParse((string)state.Attribute("dpi"),out savedDpi);
        var r=RestoreBounds(target,Screen.FromRectangle(target).WorkingArea,savedDpi,MonitorDpi(target));
        SetWindowPos(new WindowInteropHelper(window).Handle,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,0x14);
        Capture();
        if((string)state.Attribute("max")=="true") window.WindowState=WindowState.Maximized;
    }
}
}



