using System;
using System.Threading;
using System.Windows;
using System.Reflection;
[assembly: AssemblyTitle("GlowRelay")]
[assembly: AssemblyProduct("GlowRelay")]
[assembly: AssemblyVersion("1.5.0.0")]
[assembly: AssemblyDescription("Light in Perfect Sync")]
namespace Mach {
public static class Program{
    [STAThread]public static void Main(){
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"--check-lighting-identity")>=0){
            Environment.ExitCode=Lighting.HasPackageIdentity()?0:1;
            return;
        }
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"--unregister-startup")>=0){
            using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)){
                if(key!=null){
                    var expected="\""+Assembly.GetExecutingAssembly().Location+"\" --tray";
                    if(string.Equals(key.GetValue("GlowRelay") as string,expected,StringComparison.OrdinalIgnoreCase))key.DeleteValue("GlowRelay",false);
                }
            }
            return;
        }
        AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
        bool first;
        using(var activate=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\GlowRelay.ShowWindow",out first)){
            if(!first){activate.Set();return;}
            var app=new Application();var window=new ConsoleWindow();
            var registration=ThreadPool.RegisterWaitForSingleObject(activate,(s,t)=>{
                if(!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(new Action(window.Reveal));
            },null,Timeout.Infinite,false);
            try{
                app.MainWindow=window;app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"--tray")>=0){
                    new System.Windows.Interop.WindowInteropHelper(window).EnsureHandle();
                    window.StartSession();app.Run();
                }else app.Run(window);
            }finally{registration.Unregister(null);}
        }
    }
}
}


