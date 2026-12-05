using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Gerson.InputPet {
    // A separate layered surface keeps the keyboard HWND fixed until the user drops the head.
    sealed class OctopusDragPreview : IDisposable {
        const int Popup=unchecked((int)0x80000000);
        const int ToolWindow=0x80, TransparentToMouse=0x20, NoActivateStyle=0x08000000;
        const uint NoSize=0x0001, KeepZOrder=0x0004, NoActivate=0x0010, ShowWindowFlag=0x0040, KeepOwnerZOrder=0x0200;
        static readonly IntPtr TopmostWindow=new IntPtr(-1);
        [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr window,
            IntPtr after,int left,int top,int width,int height,uint flags);

        readonly HwndSource source;
        readonly Vector halfSize;
        readonly Point initialOrigin;
        Point origin;
        internal IntPtr Handle {get{return source.Handle;}}
        internal Point Center {get{return origin+halfSize;}}
        internal bool Moved {get{return origin!=initialOrigin;}}

        internal OctopusDragPreview(IntPtr owner,Rect headPixels,Vector dpi,
                                   Action<DrawingContext,Point,double> drawHead){
            int width=(int)Math.Ceiling(headPixels.Width)+6;
            int height=(int)Math.Ceiling(headPixels.Height)+6;
            halfSize=new Vector(width/2.0,height/2.0);
            var center=headPixels.TopLeft+new Vector(headPixels.Width/2,headPixels.Height/2);
            origin=initialOrigin=ScreenOrigin(center);
            var parameters=new HwndSourceParameters("机械八爪鱼拖动",width,height){
                PositionX=(int)origin.X,PositionY=(int)origin.Y,
                WindowStyle=Popup,ExtendedWindowStyle=ToolWindow|TransparentToMouse|NoActivateStyle,
                UsesPerPixelOpacity=true,ParentWindow=owner
            };
            source=new HwndSource(parameters);
            try{
                source.CompositionTarget.BackgroundColor=Colors.Transparent;
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen()){
                    drawHead(dc,new Point(halfSize.X/dpi.X,halfSize.Y/dpi.Y),headPixels.Width/dpi.X);
                }
                source.RootVisual=visual;
                if(!SetWindowPos(Handle,TopmostWindow,(int)origin.X,(int)origin.Y,0,0,
                                 NoSize|NoActivate|ShowWindowFlag|KeepOwnerZOrder))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }catch{
                source.Dispose();
                throw;
            }
        }

        internal void MoveTo(Point center){
            Point next=ScreenOrigin(center);
            if(next==origin)return;
            if(SetWindowPos(Handle,IntPtr.Zero,(int)next.X,(int)next.Y,0,0,NoSize|KeepZOrder|NoActivate))
                origin=next;
        }

        Point ScreenOrigin(Point center){
            return new Point(Math.Round(center.X-halfSize.X),Math.Round(center.Y-halfSize.Y));
        }

        internal static bool PlaceWindow(IntPtr window,int x,int y,int width,int height){
            return SetWindowPos(window,IntPtr.Zero,x,y,width,height,KeepZOrder|NoActivate);
        }

        public void Dispose(){
            source.Dispose();
        }
    }
}
