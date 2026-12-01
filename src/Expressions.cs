using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gerson.InputPet {
    struct Expression {
        public double Blink, Gaze, GazeDown, Turn, Lift, Lid, Latch, Handle;
        public MechanicalMotion Parts;
        static double Pulse(long t,long start,long length) {
            if(t<=start || t>=start+length) return 0;
            return Math.Pow(Math.Sin(Math.PI*(t-start)/length),2);
        }
        static double Ease(double v){
            v=Math.Max(0,Math.Min(1,v)); return v*v*(3-2*v);
        }
        static double Glance(long t,long start){
            return Ease((t-start)/460.0)*(1-Ease((t-start-1000)/790.0));
        }
        public static Expression At(long elapsed,long idle) {
            long beat=elapsed%17100;
            var result=new Expression{Blink=Pulse(beat,4940,240)+Pulse(beat,9230,200)
                +Pulse(beat,9550,170)+Pulse(beat,15130,230)};
            if(idle<4200) return result;
            long t=(idle-4200)%16800;
            result.Gaze=Glance(t,0)-Glance(t,2790);
            result.Turn=Glance(t,180)-Glance(t,3010);
            result.Lift=Pulse(t,6100,2400)-.32*Pulse(t,8640,840);
            long idleCycle=(idle-4200)/16800;
            if(idleCycle%3==0){
                result.Latch=Ease((t-10040)/300.0)*(1-Ease((t-13240)/320.0));
                result.Lid=Ease((t-10400)/740.0)*(1-Ease((t-12400)/780.0));
                result.Handle=.36*result.Lid+.14*Pulse(t,11060,400);
            }
            if(idleCycle%3!=2)
                result.Handle+=.78*Pulse(t,4590,780)+.19*Pulse(t,5370,440);
            return result;
        }
        public void CloseBox(Expression from,long age){
            Lid+=from.Lid*(1-Ease(age/300.0));
            Latch+=from.Latch*(1-Ease((age-300*from.Lid)/200.0));
            Handle+=from.Handle*(1-Ease(age/390.0));
        }
        internal static double TapResponse(long age){
            return Pulse(age,0,150)-.30*Pulse(age,150,190);
        }
        public bool Moving {get{return Blink!=0 || Gaze!=0 || Turn!=0 || Lift!=0 || Lid!=0 || Latch!=0 || Handle!=0;}}
    }

    sealed class Character {
        readonly BitmapSource body;
        BoxAppearance hardware;
        readonly Rect bounds=new Rect(0,0,640,520);
        static readonly Point leftSocket=new Point(14,337),rightSocket=new Point(628,337);
        public Character(BitmapSource image) {
            body=image;
        }
        public static Matrix Placement(Expression pose) {
            double scale=234.0/640;
            var m=new Matrix(scale,0,0,scale,152,5);
            m.RotateAt(-2.2*pose.Turn,269,166);
            m.Translate(-2*pose.Turn,-4*pose.Lift);
            return m;
        }
        public static Point Socket(Matrix matrix,bool left) {return matrix.Transform(left?leftSocket:rightSocket);}
        public void Draw(DrawingContext dc,Matrix placement,Expression pose) {
            dc.PushTransform(new MatrixTransform(placement));
            if(pose.Lid==0 && pose.Latch==0 && pose.Handle==0)dc.DrawImage(body,bounds);
            else {
                if(hardware==null)hardware=new BoxAppearance(body);
                hardware.Draw(dc,pose);
            }
            if(pose.Blink!=0 || pose.Gaze!=0 || pose.GazeDown!=0 || pose.Lift!=0) {
                Eye(dc,208,pose);Eye(dc,452,pose);
            }
            dc.Pop();
        }
        void Patch(DrawingContext dc,Rect sample,Rect destination) {
            var brush=new ImageBrush(body){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=sample,Stretch=Stretch.Fill};
            dc.DrawRectangle(brush,null,destination);
        }
        void Eye(DrawingContext dc,double center,Expression pose) {
            var region=new Rect(center-26,307,52,70);
            dc.PushClip(new EllipseGeometry(region));
            Patch(dc,new Rect(center<320?125:496,307,52,70),region);
            dc.Pop();
            dc.PushTransform(new TranslateTransform(14*pose.Gaze,12*pose.GazeDown-9*pose.Lift));
            dc.PushTransform(new ScaleTransform(1,1-.94*pose.Blink,center,342));
            dc.PushClip(new EllipseGeometry(new Rect(center-22,313,44,58)));
            dc.DrawImage(body,bounds);dc.Pop();dc.Pop();dc.Pop();
        }
        // Redraw the inboard half of the metal lip in front of the shaft.
        public void SocketLip(DrawingContext dc,Matrix matrix,bool left) {
            dc.PushTransform(new MatrixTransform(matrix));
            double x=left?0:612;
            var ring=new CombinedGeometry(GeometryCombineMode.Exclude,
                new EllipseGeometry(new Rect(x,291,28,92)),new EllipseGeometry(new Rect(x+5,302,18,67)));
            dc.PushClip(ring);dc.PushClip(new RectangleGeometry(new Rect(left?13:612,290,16,94)));
            dc.DrawImage(body,bounds);dc.Pop();dc.Pop();dc.Pop();
        }
    }
}