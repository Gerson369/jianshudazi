using System;
using System.IO;
using System.Reflection;


using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Gerson.InputPet {
    sealed class PetWindow : Window {
        readonly PetScene scene=new PetScene();
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly DispatcherTimer updateTimer=new DispatcherTimer();
        bool checkingUpdate,showUpdateResult,closed;
        readonly UpdateInstall completedUpdate;
        IntPtr buffer,handle;
        HwndSource source;
        bool paused,subscribed;
        readonly string preferenceFile;
        readonly LoginStartup startup;
        Preferences prefs;
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayImage;
        PetSettings settings;
        public PetWindow(string file=null,LoginStartup startup=null,UpdateInstall completedUpdate=null) {
            this.completedUpdate=completedUpdate;
            this.startup=startup;
            preferenceFile=file??Path.Combine(Preferences.Folder,"settings.xml");
            prefs=Preferences.Load(preferenceFile);
            Title=AppInfo.Name; Apply(prefs);ShowInTaskbar=false;
            WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize; AllowsTransparency=true;
            Background=Brushes.Transparent; Topmost=true; ShowActivated=false;
            Content=new Viewbox { Child=scene,Stretch=Stretch.Uniform };
            AutomationProperties.SetName(this,"键鼠联动桌宠，左键拖动，右键点击托盘图标可打开菜单");
            var area=SystemParameters.WorkArea;
            Left=Math.Max(area.Left,area.Right-Width-20); Top=Math.Max(area.Top,area.Bottom-Height-20);
            MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==System.Windows.Input.MouseButtonState.Pressed) DragMove();};
            timer.Tick+=(s,e)=>UpdatePointer();
        }
        void Apply(Preferences p) {
            timer.Interval=TimeSpan.FromMilliseconds(p.Character=="工具箱" || !SystemParameters.ClientAreaAnimation?30:17);
            double right=Left+Width,bottom=Top+Height;
            scene.Configure(p);
            double scale=(double)p.Width/PetScene.SceneWidth;
            Width=scene.Width*scale;Height=scene.Height*scale;
            if(!double.IsNaN(right)){
                Left=Math.Max(SystemParameters.VirtualScreenLeft,right-Width);
                Top=Math.Max(SystemParameters.VirtualScreenTop,bottom-Height);
            }
        }
        void OpenSettings(){
            if(settings!=null){settings.Activate();return;}
            settings=new PetSettings(prefs,Apply,p=>{
                if(startup==null)p.Save(preferenceFile);else startup.Save(p,preferenceFile);
                prefs=p.Copy();
            });
            try{if(settings.ShowDialog()!=true)Apply(prefs);}
            finally{settings=null;}
        }
        void TogglePet(){
            if(IsVisible)Hide();else Show();
            SetPaused(paused);
        }
        internal void Reveal(){if(!IsVisible)TogglePet();}
        void CreateTray(){
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("pet.ico"))
                trayImage=new System.Drawing.Icon(stream);
            var menu=new TrayMenu(()=>Dispatcher.BeginInvoke(new Action(OpenSettings)),TogglePet,
                ()=>SetPaused(!paused),()=>CheckUpdate(true),()=>{if(settings!=null)settings.Close();Close();});
            menu.Opening+=(s,e)=>menu.SetState(IsVisible,paused);
            tray=new Forms.NotifyIcon{Icon=trayImage,Text=AppInfo.DisplayName+" · 右键设置",ContextMenuStrip=menu,Visible=true};
            tray.DoubleClick+=(s,e)=>Dispatcher.BeginInvoke(new Action(OpenSettings));
        }
        async void CheckUpdate(bool manual){
            if(settings!=null){
                if(manual)NotifyUpdate("请先保存或关闭桌宠设置，再检查更新。");
                else updateTimer.Interval=TimeSpan.FromMinutes(2);
                return;
            }
            if(!manual && !prefs.AutoUpdate)return;
            showUpdateResult|=manual;
            if(checkingUpdate){if(manual)NotifyUpdate("正在检查更新。");return;}
            checkingUpdate=true;
            UpdateInstall staged=null;
            try{
                if(manual)NotifyUpdate("正在检查更新。");
                var release=await Task.Run(()=>ReleaseUpdate.Latest());
                if(closed)return;
                if(release==null){if(showUpdateResult)NotifyUpdate("当前已是最新正式版 v"+AppInfo.Version+"。");return;}
                if(!showUpdateResult && !prefs.AutoUpdate)return;
                if(showUpdateResult)NotifyUpdate("发现 v"+release.Version+"，正在下载。");
                staged=await Task.Run(()=>release.Prepare(UpdateInstall.RunningFile));
                if(closed || (!showUpdateResult && !prefs.AutoUpdate))return;
                if(settings!=null){
                    updateTimer.Interval=TimeSpan.FromMinutes(2);
                    if(showUpdateResult)NotifyUpdate("请保存或关闭设置后再检查更新。");
                    return;
                }
                staged.Begin();
                staged=null;
                Close();
            }catch(Exception ex){
                if(showUpdateResult && !closed)NotifyUpdate("更新未完成："+ex.Message);
                System.Diagnostics.Trace.WriteLine(ex);
            }finally{
                if(staged!=null){
                    try{staged.Clean();}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                checkingUpdate=showUpdateResult=false;
            }
        }
        void NotifyUpdate(string message){
            if(tray!=null)tray.ShowBalloonTip(6000,AppInfo.Name,message,Forms.ToolTipIcon.Info);
        }
        protected override void OnSourceInitialized(EventArgs e) {
            base.OnSourceInitialized(e);
            handle=new WindowInteropHelper(this).Handle;
            source=HwndSource.FromHwnd(handle);
            buffer=Marshal.AllocHGlobal(64); source.AddHook(Receive);
            DeviceInput.Subscribe(handle,true);subscribed=true;timer.Start();CreateTray();
            if(startup!=null){
                updateTimer.Interval=completedUpdate==null?TimeSpan.FromSeconds(15):TimeSpan.FromHours(6);
                updateTimer.Tick+=(s,args)=>{updateTimer.Interval=TimeSpan.FromHours(6);CheckUpdate(false);};
                updateTimer.Start();
                try{startup.Apply(prefs.StartWithWindows);}
                catch(Exception ex){tray.ShowBalloonTip(6000,AppInfo.Name,"无法同步开机启动，可以在桌宠设置中重新保存。"+ex.Message,Forms.ToolTipIcon.Warning);}
            }
        }
        void SetPaused(bool value) {
            bool listen=!value && IsVisible;
            if(listen!=subscribed)DeviceInput.Subscribe(handle,listen);
            subscribed=listen;paused=value;scene.Reset();
            if(listen)timer.Start();else timer.Stop();
        }
        IntPtr Receive(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) {
            if(msg==0xff && subscribed) DeviceInput.Dispatch(l,buffer,scene);
            if(msg==0x0218 || msg==0x001c && w==IntPtr.Zero) scene.Reset();
            return IntPtr.Zero;
        }
        void UpdatePointer() {
            DeviceInput.PixelPoint p;
            if(DeviceInput.GetCursorPos(out p)) {
                var bounds=Forms.Screen.FromPoint(new System.Drawing.Point(p.X,p.Y)).Bounds;
                scene.MouseAt((double)(p.X-bounds.Left)/Math.Max(1,bounds.Width-1),(double)(p.Y-bounds.Top)/Math.Max(1,bounds.Height-1));
            }
            scene.Tick();
        }
        protected override void OnClosed(EventArgs e) {
            closed=true;updateTimer.Stop();timer.Stop();
            if(source!=null)source.RemoveHook(Receive);
            if(subscribed) DeviceInput.Subscribe(handle,false);
            if(buffer!=IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();trayImage.Dispose();}
            base.OnClosed(e);
        }
    }
    static class Program {
        [STAThread] static int Main(string[] args) {
            try {
                if(args.Length>0 && String.Equals(args[0],"--check",StringComparison.OrdinalIgnoreCase)){
                    if(args.Length!=2)return 2;
                    Check.Run(args[1]);return 0;
                }
                if(args.Length>0 && args[0]=="--apply-update")return UpdateInstall.Apply(args);
                Guid updateId;
                UpdateInstall completed=args.Length==2 && args[0]=="--after-update" &&
                    Guid.TryParseExact(args[1],"N",out updateId)?new UpdateInstall(UpdateInstall.RunningFile,updateId):null;
                bool first;
                using(var reveal=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\Gerson.InputPet.Show"))
                using(var mutex=new Mutex(true,"Local\\Gerson.InputPet.2_8_8",out first)) {
                    if(!first){
                        reveal.Set();
                        try{LoginStartup.ForCurrentProcess().RepairOnRelaunch(Path.Combine(Preferences.Folder,"settings.xml"));}
                        catch(Exception ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
                        return 0;
                    }
                    var app=new Application();var window=new PetWindow(startup:LoginStartup.ForCurrentProcess(),completedUpdate:completed);
                    if(completed!=null)window.ContentRendered+=(s,e)=>completed.Ready();
                    var listener=ThreadPool.RegisterWaitForSingleObject(reveal,(state,timeout)=>
                        window.Dispatcher.BeginInvoke(new Action(window.Reveal)),null,Timeout.Infinite,false);
                    try{return app.Run(window);}finally{listener.Unregister(null);}
                }
            } catch(Exception ex) {
                if(args.Length>0)Console.Error.WriteLine(ex);else MessageBox.Show(ex.Message,"键鼠搭子启动失败");
                return 1;
            }
        }
    }
}

