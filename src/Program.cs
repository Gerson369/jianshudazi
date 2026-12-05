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
using System.Windows.Input;
using System.Windows.Media;

using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Gerson.InputPet {
    sealed class PetWindow : Window {
        readonly PetScene scene=new PetScene();
        readonly Viewbox view;
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly DispatcherTimer updateTimer=new DispatcherTimer();
        bool checkingUpdate,manualUpdateRequested,closed;
        readonly UpdateInstall completedUpdate;
        IntPtr buffer,handle;
        HwndSource source;
        bool paused,subscribed,watchingSession;
        readonly string preferenceFile;
        readonly LoginStartup startup;
        Preferences prefs;
        Forms.NotifyIcon tray;
        TrayMenu trayMenu;
        System.Drawing.Icon trayImage;
        PetSettings settings;
        OctopusDrag headDrag;
        OctopusDragPreview dragPreview;
        OctopusEdge lastHeadSnap;
        Point dragKeyboardAnchor;
        Point? lastDragCursor;
        double viewScale;

        public PetWindow(string file=null,LoginStartup startup=null,UpdateInstall completedUpdate=null) {
            this.completedUpdate=completedUpdate;
            this.startup=startup;
            preferenceFile=file??Path.Combine(Preferences.Folder,"settings.xml");
            prefs=Preferences.Load(preferenceFile);
            Title=AppInfo.Name;ShowInTaskbar=false;
            WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize; AllowsTransparency=true;
            Background=Brushes.Transparent; Topmost=true; ShowActivated=false;
            Content=view=new Viewbox { Child=scene,Stretch=Stretch.Uniform };
            Apply(prefs);
            AutomationProperties.SetName(this,"键鼠联动桌宠，左键拖动，右键点击托盘图标可打开菜单");
            var area=SystemParameters.WorkArea;
            Left=Math.Max(area.Left,area.Right-Width-20); Top=Math.Max(area.Top,area.Bottom-Height-20);
            MouseLeftButtonDown+=BeginDesktopDrag;
            MouseMove+=ContinueHeadDrag;
            MouseLeftButtonUp+=(s,e)=>{
                if(headDrag==null)return;
                DragHeadTo(DragCursor(e));
                FinishHeadDrag();
                e.Handled=true;
            };
            LostMouseCapture+=(s,e)=>FinishHeadDrag();
            timer.Tick+=(s,e)=>UpdatePointer();
        }
        void Apply(Preferences p) {
            FinishHeadDrag();
            timer.Interval=TimeSpan.FromMilliseconds(p.Character=="工具箱" || !SystemParameters.ClientAreaAnimation?30:17);
            double right=Left+Width,bottom=Top+Height;
            scene.Configure(p);
            viewScale=(double)p.Width/PetScene.SceneWidth;
            bool fixedScale=scene.HasOctopus;
            scene.LayoutTransform=fixedScale?new ScaleTransform(viewScale,viewScale):Transform.Identity;
            view.Stretch=fixedScale?Stretch.None:Stretch.Uniform;
            view.HorizontalAlignment=fixedScale?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
            view.VerticalAlignment=fixedScale?VerticalAlignment.Top:VerticalAlignment.Stretch;
            view.RenderTransform=Transform.Identity;
            ResizeToScene();
            if(!double.IsNaN(right)){
                Left=Math.Max(SystemParameters.VirtualScreenLeft,right-Width);
                Top=Math.Max(SystemParameters.VirtualScreenTop,bottom-Height);
            }
        }
        void ResizeToScene(){
            Width=scene.Width*viewScale;
            Height=scene.Height*viewScale;
        }

        static Rect WorkAreaAt(Point screenPoint){
            var screen=Forms.Screen.FromPoint(new System.Drawing.Point((int)Math.Round(screenPoint.X),(int)Math.Round(screenPoint.Y)));
            var work=screen.WorkingArea;
            return new Rect(work.Left,work.Top,work.Width,work.Height);
        }

        Rect ScreenHeadBounds(){
            Rect head=scene.OctopusHeadInScene;
            return new Rect(scene.PointToScreen(head.TopLeft),scene.PointToScreen(head.BottomRight));
        }

        internal IntPtr HeadDragPreviewHandle {get{return dragPreview!=null?dragPreview.Handle:IntPtr.Zero;}}

        void BeginDesktopDrag(object sender,MouseButtonEventArgs e){
            if(e.ButtonState!=MouseButtonState.Pressed)return;
            Point scenePoint=e.GetPosition(scene);
            Rect head=scene.OctopusHeadInScene;
            if(!head.IsEmpty)head.Inflate(3,5);
            if(!head.Contains(scenePoint)){
                lastHeadSnap=OctopusEdge.None;
                DragMove();
                return;
            }

            if(!CaptureMouse())return;
            e.Handled=true;
            try{StartHeadDrag(DragCursor(e));}
            catch(System.ComponentModel.Win32Exception ex){System.Diagnostics.Trace.WriteLine(ex.Message);}
            finally{if(headDrag==null && IsMouseCaptured)ReleaseMouseCapture();}
        }

        internal void StartHeadDrag(Point screenPoint){
            if(headDrag!=null || !scene.HasOctopus)return;
            dragKeyboardAnchor=scene.PointToScreen(scene.KeyboardAnchorInScene);
            scene.SetOctopusDragging(true);
            Rect visibleHead=ScreenHeadBounds();
            var dpi=source.CompositionTarget.TransformToDevice;
            var scale=new Vector(dpi.M11,dpi.M22);
            try{dragPreview=new OctopusDragPreview(handle,visibleHead,scale,scene.DrawGrabbedHead);}
            catch{
                scene.SetOctopusDragging(false);
                throw;
            }
            var snapHead=visibleHead;
            // Reserve the few pixels of vertical breathing room used by the idle hover.
            snapHead.Inflate(0,Math.Max(4*dpi.M22,snapHead.Height*.045));
            headDrag=new OctopusDrag(screenPoint,snapHead,WorkAreaAt(screenPoint),scale,lastHeadSnap);
            lastDragCursor=screenPoint;
        }

        void ContinueHeadDrag(object sender,MouseEventArgs e){
            if(headDrag==null)return;
            if(e.LeftButton!=MouseButtonState.Pressed){FinishHeadDrag();return;}
            e.Handled=true;
            DragHeadTo(DragCursor(e));
        }

        internal void DragHeadTo(Point cursor){
            if(headDrag==null || lastDragCursor==cursor)return;
            lastDragCursor=cursor;
            dragPreview.MoveTo(headDrag.Follow(cursor,WorkAreaAt(cursor)).Center);
        }

        Point DragCursor(MouseEventArgs e){
            DeviceInput.PixelPoint cursor;
            if(DeviceInput.GetCursorPos(out cursor))return new Point(cursor.X,cursor.Y);
            return scene.PointToScreen(e.GetPosition(scene));
        }

        void MoveHeadInPlace(Point screenTarget){
            Point localAnchor=scene.KeyboardAnchorInScene;
            Size oldSize=new Size(scene.Width,scene.Height);
            Vector displacement=source.CompositionTarget.TransformFromDevice.Transform(screenTarget-dragKeyboardAnchor);
            scene.MoveOctopusHead(localAnchor+displacement/viewScale);
            if(SceneBoundsChanged(localAnchor,oldSize))PlaceDraggedWindow(dragKeyboardAnchor);
        }

        bool SceneBoundsChanged(Point previousAnchor,Size previousSize){
            return previousAnchor!=scene.KeyboardAnchorInScene ||
                previousSize.Width!=scene.Width || previousSize.Height!=scene.Height;
        }

        void PlaceDraggedWindow(Point keyboardOnScreen){
            var toPixels=source.CompositionTarget.TransformToDevice;
            Point local=scene.KeyboardAnchorInScene;
            Vector anchorOffset=toPixels.Transform(new Vector(local.X,local.Y)*viewScale);
            Point origin=keyboardOnScreen-anchorOffset;
            int left=(int)Math.Floor(origin.X+1e-7),top=(int)Math.Floor(origin.Y+1e-7);
            double offsetX=origin.X-left,offsetY=origin.Y-top;
            // Keep the keyboard on the original pixel grid when the viewport origin changes.
            view.RenderTransform=new TranslateTransform(offsetX/toPixels.M11,offsetY/toPixels.M22);
            int width=(int)Math.Ceiling(scene.Width*viewScale*toPixels.M11+offsetX);
            int height=(int)Math.Ceiling(scene.Height*viewScale*toPixels.M22+offsetY);
            if(!OctopusDragPreview.PlaceWindow(handle,left,top,width,height)){
                Width=width/toPixels.M11;Height=height/toPixels.M22;
                Left=left/toPixels.M11;Top=top/toPixels.M22;
            }
            UpdateLayout();
        }

        internal void FinishHeadDrag(){
            if(headDrag==null)return;
            lastHeadSnap=headDrag.Snapped;
            var preview=dragPreview;
            headDrag=null;
            dragPreview=null;
            lastDragCursor=null;
            bool canCommit=IsVisible && source!=null && !source.IsDisposed && source.CompositionTarget!=null;
            try{
                scene.SetOctopusDragging(false);
                if(canCommit && preview.Moved)MoveHeadInPlace(preview.Center);
            }finally{
                if(IsMouseCaptured)ReleaseMouseCapture();
                if(canCommit)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(preview.Dispose));
                else preview.Dispose();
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
            FinishHeadDrag();
            if(IsVisible)Hide();else Show();
            SetPaused(paused);
        }
        internal void Reveal(){if(!IsVisible)TogglePet();}
        void CreateTray(){
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("pet.ico"))
                trayImage=new System.Drawing.Icon(stream);
            trayMenu=new TrayMenu(()=>Dispatcher.BeginInvoke(new Action(OpenSettings)),TogglePet,
                ()=>SetPaused(!paused),()=>Dispatcher.BeginInvoke(new Action(scene.ShowOctopusArms)),
                ()=>Dispatcher.BeginInvoke(new Action(()=>CheckUpdate(true))),
                ()=>{if(settings!=null)settings.Close();Close();});
            trayMenu.Opening+=(s,e)=>trayMenu.SetState(IsVisible,paused,scene.HasOctopus);
            tray=new Forms.NotifyIcon{Icon=trayImage,Text=AppInfo.DisplayName+" · 右键设置",ContextMenuStrip=trayMenu,Visible=true};
            tray.DoubleClick+=(s,e)=>Dispatcher.BeginInvoke(new Action(OpenSettings));
        }
        bool CanUpdate{get{return manualUpdateRequested || prefs.AutoUpdate;}}

        async void CheckUpdate(bool manual){
            if(closed || (!manual && !prefs.AutoUpdate))return;
            if(settings!=null){
                updateTimer.Interval=TimeSpan.FromMinutes(2);
                if(manual)ShowUpdateSettingsStatus();
                return;
            }
            manualUpdateRequested|=manual;
            if(checkingUpdate)return;
            checkingUpdate=true;
            UpdateInstall staged=null;
            try{
                trayMenu.SetUpdateStatus("正在检查更新…",true);
                var release=await Task.Run(()=>ReleaseUpdate.Latest());
                if(closed)return;
                if(!CanUpdate){trayMenu.SetUpdateStatus("检查更新",false);return;}
                if(release==null){
                    trayMenu.SetUpdateStatus("已是最新版本",false,"当前版本 v"+AppInfo.Version+"，点击重新检查。");
                    return;
                }
                trayMenu.SetUpdateStatus("正在下载 v"+release.Version+"…",true);
                staged=await Task.Run(()=>release.Prepare(UpdateInstall.RunningFile));
                if(closed)return;
                if(!CanUpdate){trayMenu.SetUpdateStatus("检查更新",false);return;}
                if(settings!=null){
                    updateTimer.Interval=TimeSpan.FromMinutes(2);
                    ShowUpdateSettingsStatus();
                    return;
                }
                trayMenu.SetUpdateStatus("正在更新，稍后重启…",true);
                staged.Begin();
                staged=null;
                Close();
            }catch(Exception ex){
                if(!closed)trayMenu.SetUpdateStatus("更新失败 · 重试",false,ex.Message);
                System.Diagnostics.Trace.WriteLine(ex);
            }finally{
                if(staged!=null){
                    try{staged.Clean();}catch(IOException){}catch(UnauthorizedAccessException){}
                }
                checkingUpdate=manualUpdateRequested=false;
            }
        }

        void ShowUpdateSettingsStatus(){
            trayMenu.SetUpdateStatus("请先关闭桌宠设置",false,"保存或关闭桌宠设置后，点击这里检查更新。");
        }

        void ShowCompletedUpdateStatus(){
            if(completedUpdate==null)return;
            if(completedUpdate.RestoredPrevious){
                trayMenu.SetUpdateStatus("已恢复旧版 · 重试",false,"更新未完成，当前运行 v"+AppInfo.Version+"。");
                return;
            }
            trayMenu.SetUpdateStatus("已更新至 v"+AppInfo.Version,false,"新版本已启动，点击重新检查。");
        }

        protected override void OnSourceInitialized(EventArgs e) {
            base.OnSourceInitialized(e);
            handle=new WindowInteropHelper(this).Handle;
            source=HwndSource.FromHwnd(handle);
            buffer=Marshal.AllocHGlobal(64); source.AddHook(Receive);
            watchingSession=DeviceInput.WatchSession(handle);
            DeviceInput.Subscribe(handle,true);subscribed=true;timer.Start();CreateTray();
            ShowCompletedUpdateStatus();
            if(startup!=null){
                updateTimer.Interval=completedUpdate==null?TimeSpan.FromSeconds(15):TimeSpan.FromHours(6);
                updateTimer.Tick+=(s,args)=>{updateTimer.Interval=TimeSpan.FromHours(6);CheckUpdate(false);};
                updateTimer.Start();
                try{startup.Apply(prefs.StartWithWindows);}
                catch(Exception ex){
                    if(completedUpdate==null)tray.ShowBalloonTip(6000,AppInfo.Name,"无法同步开机启动，可以在桌宠设置中重新保存。"+ex.Message,Forms.ToolTipIcon.Warning);
                    else System.Diagnostics.Trace.WriteLine(ex);
                }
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
            // Raw input continues across foreground applications.
            if(msg==0x0218 || msg==0x02b1){
                FinishHeadDrag();
                scene.Reset();
            }
            return IntPtr.Zero;
        }
        void UpdatePointer() {
            if(subscribed)scene.SyncControlAlt(DeviceInput.ReadControlAlt());
            DeviceInput.PixelPoint p;
            if(headDrag==null && DeviceInput.GetCursorPos(out p)) {
                var bounds=Forms.Screen.FromPoint(new System.Drawing.Point(p.X,p.Y)).Bounds;
                scene.MouseAt((double)(p.X-bounds.Left)/Math.Max(1,bounds.Width-1),(double)(p.Y-bounds.Top)/Math.Max(1,bounds.Height-1));
            }
            scene.Tick();
        }
        protected override void OnClosed(EventArgs e) {
            FinishHeadDrag();
            closed=true;updateTimer.Stop();timer.Stop();
            if(source!=null)source.RemoveHook(Receive);
            if(subscribed) DeviceInput.Subscribe(handle,false);
            if(watchingSession)DeviceInput.UnwatchSession(handle);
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

