using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gerson.InputPet {
    sealed class MechanicalCharacter {
        readonly BitmapSource image;
        readonly bool radio;
        readonly Brush trim;
        const int ShoulderTileWidth = 544, ShoulderTileHeight = 448;
        const double ShoulderPivotOffset = 34;
        readonly BitmapSource[,] hardwareLayers = new BitmapSource[4, 2];
        readonly Point leftSocket, rightSocket;
        static readonly Brush dark=Paint("#28251F"), glint=Paint("#FFF9E8");
        public MechanicalCharacter(bool isRadio) {
            radio=isRadio;image=PetScene.Asset(radio?"radio":"camera");
            trim=Paint(radio?"#A0AC96":"#91A6B4");
            leftSocket = radio ? new Point(75.71, 329.52) : new Point(40.06, 324.71);
            rightSocket = radio ? new Point(560.96, 329.02) : new Point(600.16, 325.01);
            var atlas = PetScene.Asset("shoulder-hardware");
            if (atlas.PixelWidth != 2 * ShoulderTileWidth || atlas.PixelHeight != 8 * ShoulderTileHeight)
                throw new InvalidOperationException("肩部图集尺寸不正确。");
            for (int layer = 0; layer < hardwareLayers.GetLength(0); layer++) {
                int row = 2 * layer + (radio ? 0 : 1);
                for (int side = 0; side < 2; side++) {
                    var tile = new Int32Rect(side * ShoulderTileWidth, row * ShoulderTileHeight,
                                             ShoulderTileWidth, ShoulderTileHeight);
                    var bitmap = new CroppedBitmap(atlas, tile);
                    bitmap.Freeze();
                    hardwareLayers[layer, side] = bitmap;
                }
            }
        }
        static Brush Paint(string hex){var b=(Brush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
        static Brush Metal(Point from,Point to){
            var b=new LinearGradientBrush{StartPoint=from,EndPoint=to,MappingMode=BrushMappingMode.Absolute};
            b.GradientStops.Add(new GradientStop(Color.FromRgb(255,241,216),0));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(219,208,185),.3));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(155,136,112),.72));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(102,91,77),1));b.Freeze();return b;
        }
        static void Plate(DrawingContext dc,Rect r,double radius){
            dc.DrawRoundedRectangle(Metal(r.TopLeft,r.BottomRight),new Pen(Paint("#756650"),.7),r,radius,radius);
        }
        public static Matrix Placement(Expression pose,double center,Point left,Point rest){
            double reach=Math.Max(-1,Math.Min(1,(left.X-rest.X)/300));
            var m=new Matrix(.30,0,0,.30,center-96,200-184.5-2*pose.Lift);
            m.RotateAt(1.2*reach-.8*pose.Gaze,center,200);m.Translate(6*reach,0);return m;
        }
        public void Draw(DrawingContext dc,Matrix placement,Expression pose,MechanicalMotion motion){
            dc.PushTransform(new MatrixTransform(placement));
            MechanicalBody.Draw(dc,image,radio,motion);
            foreach(double eye in radio?new[]{280.0,363}:new[]{242.0,402}){
                double ey=radio?305:239;
                var centre=new Point(eye+pose.Gaze*7,ey+pose.GazeDown*6);
                dc.PushTransform(new ScaleTransform(1,Math.Max(.06,1-.94*pose.Blink),centre.X,centre.Y));
                dc.DrawEllipse(dark,null,centre,15,25);
                dc.DrawEllipse(glint,null,new Point(centre.X-4.5,centre.Y-12),4,5.5);dc.Pop();
            }
            dc.Pop();
        }
        public void Arm(DrawingContext dc,Matrix placement,bool left,Point wrist){
            int side = left ? 0 : 1;
            Point socket = left ? leftSocket : rightSocket;
            int outward = left ? -1 : 1;
            var mount = placement.Transform(new Point(socket.X + outward * ShoulderPivotOffset, socket.Y));
            var delta = wrist - mount;
            double bend = Math.Min(28.8, delta.Length * .24);
            double outwardDistance = outward * delta.X;
            // Keep the upper link outside the socket when the hand reaches across the body.
            double upperReach = outwardDistance >= 0 ? outwardDistance
                : outwardDistance / (1 - outwardDistance / Math.Max(1, bend));
            // Keep the mouse elbow inboard so the loaded forearm meets the wrist at a shallower angle.
            double elbowReach = left ? bend + .48 * upperReach : .55 * bend + .41 * upperReach;
            var elbow = new Point(mount.X + outward * elbowReach,
                                  mount.Y + delta.Y * .48 - bend * .66);

            var shoulderBounds = new Rect(socket.X - 68, socket.Y - 56, 136, 112);
            DrawShoulderLayer(dc, placement, hardwareLayers[0, side], shoulderBounds);
            DrawLink(dc, mount, elbow, left ? 1.0 : 0.0);
            DrawShoulderLayer(dc, placement, hardwareLayers[1, side], shoulderBounds);
            DrawLink(dc, elbow, wrist, null);
            DrawJoint(dc, elbow, 0);
        }
        static void DrawShoulderLayer(DrawingContext dc, Matrix placement, BitmapSource layer, Rect bounds) {
            dc.PushTransform(new MatrixTransform(placement));
            dc.DrawImage(layer, bounds);
            dc.Pop();
        }
        void DrawLink(DrawingContext dc, Point from, Point to, double? leftFacing) {
            Vector delta = to - from;
            double length = delta.Length;
            if (length == 0) return;
            double sleeveLength = radio ? 27.6 : 24;
            dc.PushTransform(new TranslateTransform(from.X, from.Y));
            dc.PushTransform(new RotateTransform(Math.Atan2(delta.Y, delta.X) * 180 / Math.PI));
            if (length > sleeveLength) {
                double start = sleeveLength - (radio ? 2.4 : 4.2);
                if (radio) {
                    RadioTube(dc, start, length, (.47 * delta.Y - .83 * delta.X) / length);
                } else {
                    CameraRails(dc, start, length);
                    CameraCable(dc, start, length);
                }
            }
            // Crop the unscaled sleeve at the elbow so short reaches retain the surface texture.
            dc.PushClip(new RectangleGeometry(new Rect(0, -16.8, length + .6, 33.6)));
            double leftWeight = leftFacing ?? Math.Max(0, Math.Min(1, .5 - delta.X / (length * .32)));
            if (leftWeight < 1) DrawSleeveFace(dc, false);
            if (leftWeight > 0) {
                dc.PushOpacity(leftWeight);
                DrawSleeveFace(dc, true);
                dc.Pop();
            }
            dc.Pop(); dc.Pop(); dc.Pop();
        }
        void DrawSleeveFace(DrawingContext dc, bool left) {
            dc.PushTransform(new RotateTransform(left ? -180 : 0));
            const double bodyScale = .30;
            dc.DrawImage(hardwareLayers[2, left ? 0 : 1], new Rect(-(left ? 132 : 4) * bodyScale,
                         -56 * bodyScale, 136 * bodyScale, 112 * bodyScale));
            dc.Pop();
        }
        static readonly Pen grooveShadow = new Pen(Paint("#80635F50"), .60);
        static readonly Pen grooveLight = new Pen(Paint("#80FFFAE8"), .48);
        static void RadioTube(DrawingContext dc, double start, double end, double light) {
            double highlight = .5 + .23 * light;
            var metal = new LinearGradientBrush {StartPoint=new Point(0,0), EndPoint=new Point(0,1)};
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(107,105,90), 0));
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(178,175,153), highlight-.18));
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(229,223,202), highlight));
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(198,194,172), highlight+.17));
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(99,99,87), 1));
            metal.Freeze();
            // A 7-unit bore at the native .30 body scale clears this sliding rod.
            const double radius = 2.07;
            var rod = new Rect(start, -radius, end-start, 2*radius);
            dc.DrawRectangle(metal, null, rod);

            // Keep the grooves fixed on the sliding rod as they disappear under the sleeve.
            var grooves = new StreamGeometry();
            using (var path = grooves.Open()) {
                for (double x=end-3.3; x>=start-1.2; x-=6.6) {
                    path.BeginFigure(new Point(x,-radius), false, false);
                    path.QuadraticBezierTo(new Point(x+1.02,0), new Point(x,radius), true, false);
                }
            }
            grooves.Freeze();
            dc.PushClip(new RectangleGeometry(rod));
            dc.DrawGeometry(null, grooveShadow, grooves);
            dc.PushTransform(new TranslateTransform(.48,0));
            dc.DrawGeometry(null, grooveLight, grooves);
            dc.Pop(); dc.Pop();
        }
        static void CameraRails(DrawingContext dc, double start, double end) {
            const double offset = 2.91, radius = .84;
            var edge = new Pen(Paint("#756650"), .42);
            for (int side=-1; side<=1; side+=2) {
                var rail=new Rect(start, side*offset-radius, end-start, 2*radius);
                dc.DrawRoundedRectangle(Metal(rail.TopLeft,rail.BottomRight),edge,rail,radius,radius);
            }
        }
        static void CameraCable(DrawingContext dc, double start, double end) {
            dc.DrawLine(new Pen(Paint("#576978"), 1.2), new Point(start, -.6), new Point(end, .6));
        }
        void DrawJoint(DrawingContext dc, Point centre, int column) {
            const double bodyScale = .30;
            dc.DrawImage(hardwareLayers[3,column],new Rect(centre.X-68*bodyScale,centre.Y-56*bodyScale,
                                                          136*bodyScale,112*bodyScale));
        }
        public struct HandPose {
            public double Tilt,Height,Flex;
            public Point Wrist(Point tip) {
                double angle = Tilt * Math.PI / 180, x = 0, y = -Height;
                return new Point(tip.X + .6 * (Math.Cos(angle)*x - Math.Sin(angle)*y),
                                 tip.Y + .6 * (Math.Sin(angle)*x + Math.Cos(angle)*y));
            }
        }
        public static HandPose KeyboardHand(Vector displacement, double contactAge) {
            Vector stage = displacement / .6;
            double extension = Math.Min(1, stage.Length / 85);
            double pulse = contactAge >= 0 && contactAge < 65 ? Math.Pow(Math.Sin(Math.PI * contactAge / 65), 2) : 0;
            return new HandPose {Tilt=6 - 18*Math.Max(-1,Math.Min(1,stage.X/290)) - 4*extension + 4*pulse,
                Height=31+5*extension-3*pulse, Flex=.7-.55*extension+.65*pulse};
        }
        // MouseGrip indexes its buttons in native input order: left, right, middle.
        static int DigitSide(int digit) { return digit==0 ? -1 : digit==1 ? 1 : 0; }
        public struct MouseHandPose {
            public MouseGrip.Pose Mouse;
            public double Tilt;
            public Point Wrist;
            public double Scale { get { return Mouse.Shell.Width/94; } }
            public double Weight(int digit) {
                double roll=digit==2 ? Mouse.Roll.Grip : 0;
                return Math.Min(1,Math.Max(Mouse.Pressure(digit),roll)/.99);
            }
            public Point Target(int digit) {
                if(digit!=2)return Mouse.Button(digit);
                double roll=Mouse.Roll.Grip*(1-Math.Min(1,Mouse.MiddleDepth/.99));
                return Mouse.Button(digit,Mouse.Roll.Offset*roll);
            }
            public Point Pad(int digit) {
                Point folded=Wrist+new Vector(7*DigitSide(digit),digit==2 ? 23.5 : 21)*Scale;
                double weight=Weight(digit);
                return weight>=1 ? Target(digit) : folded+(Target(digit)-folded)*weight;
            }
        }
        public static MouseHandPose MouseHand(double travel, MouseGrip.Pose mouse) {
            var hand=new MouseHandPose{Tilt=-8-3*travel,Mouse=mouse};
            double total=0;
            var sum=new Vector();
            for(int digit=0;digit<3;digit++){
                double weight=hand.Weight(digit);
                Point contact=hand.Target(digit);
                sum+=new Vector(contact.X-6.5*DigitSide(digit)*hand.Scale,contact.Y-30*hand.Scale)*weight;
                total+=weight;
            }
            Point rest=mouse.OnSurface(new Point(85,38))-new Vector(0,31*hand.Scale);
            sum+=(Vector)rest*Math.Max(0,1-total);
            hand.Wrist=(Point)(sum/Math.Max(1,total));
            // With simultaneous presses, clear the highest pad while the outer fingers stay down.
            double centerY=hand.Wrist.Y;
            for(int digit=0;digit<3;digit++){
                double rise=Math.Min(0,hand.Target(digit).Y-24*hand.Scale-centerY)*hand.Weight(digit);
                hand.Wrist.Y=Math.Min(hand.Wrist.Y,centerY+rise);
            }
            return hand;
        }
        static Brush FingerMetal(Color body) {
            var finish=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
            finish.GradientStops.Add(new GradientStop(Color.FromRgb(125,115,100),0));
            finish.GradientStops.Add(new GradientStop(Color.FromRgb(181,170,150),.32));
            finish.GradientStops.Add(new GradientStop(body,.67));
            finish.GradientStops.Add(new GradientStop(Color.FromRgb(236,227,209),.80));
            finish.GradientStops.Add(new GradientStop(Color.FromRgb(168,154,132),1));
            finish.Freeze();return finish;
        }
        static readonly Brush proximalMetal=FingerMetal(Color.FromRgb(211,199,175)),
            distalMetal=FingerMetal(Color.FromRgb(230,220,200)), collarMetal=FingerMetal(Color.FromRgb(165,157,139));
        static readonly Brush knucklePin=Paint("#746E61"),pinLight=Paint("#C6BEAA");
        static void Phalanx(DrawingContext dc,Point a,Point b,double radius,Brush finish=null) {
            Vector segment=b-a;
            dc.PushTransform(new TranslateTransform(a.X,a.Y));
            dc.PushTransform(new RotateTransform(Math.Atan2(segment.Y,segment.X)*180/Math.PI));
            var shell=new Rect(-radius,-radius,segment.Length+2*radius,2*radius);
            if(finish==null) Plate(dc,shell,radius);
            else dc.DrawRoundedRectangle(finish,null,shell,radius,radius);
            dc.Pop();dc.Pop();
        }
        static void Digit(DrawingContext dc,Point root,Point pad,double radius,double jointX,double flex,bool inset=false) {
            var end=new Point(pad.X,pad.Y-radius);
            var knuckle=new Point(jointX,root.Y+(end.Y-root.Y)*(.48-.10*flex));
            Phalanx(dc,root,knuckle,radius+.45,inset?proximalMetal:null);
            if(inset)Phalanx(dc,root,root+(knuckle-root)*.36,radius+.5,collarMetal);
            Phalanx(dc,knuckle,end,radius,inset?distalMetal:null);
            dc.DrawEllipse(knucklePin,null,knuckle,radius*.60,radius*.60);
            if(inset)dc.DrawEllipse(pinLight,null,knuckle-new Vector(.15,.25),radius*.32,radius*.32);
        }
        static Geometry PalmShell(){
            var shell=Geometry.Parse("M-7,2 Q-11,2 -12,7 L-13,13 Q-14,18 -9,19 Q0,21 9,19 Q14,18 13,13 L12,7 Q11,2 7,2 Z");
            shell.Freeze();return shell;
        }
        static readonly Geometry palmShell=PalmShell();
        static readonly Brush palmFinish=Metal(new Point(-8,2),new Point(5,20));
        static readonly Pen palmEdge=new Pen(Paint("#827765"),.65);
        // The wheel is behind the button faces in this view.
        static readonly int[] backToFrontDigits={2,0,1};
        public void DrawMouseHand(DrawingContext dc,MouseHandPose hand) {
            Point wrist=hand.Wrist;
            dc.PushTransform(new TranslateTransform(wrist.X,wrist.Y));
            dc.PushTransform(new ScaleTransform(hand.Scale,hand.Scale));
            var lean=new RotateTransform(hand.Tilt);
            foreach(int digit in backToFrontDigits){
                int side=DigitSide(digit);
                Point root=lean.Transform(new Point(6.5*side,13));
                Point pad=(Point)((hand.Pad(digit)-wrist)/hand.Scale);
                double flex=1-hand.Weight(digit);
                double jointX=(root.X+pad.X)*.5+side*(.9+1.2*flex);
                Digit(dc,root,pad,digit==2?2.5:2.7,jointX,flex,true);
            }
            dc.PushTransform(lean);
            dc.PushTransform(new ScaleTransform(.83,.94));
            dc.DrawGeometry(palmFinish,palmEdge,palmShell);
            dc.DrawRoundedRectangle(trim,null,new Rect(-8,7,16,4.5),2.2,2.2);
            dc.Pop();dc.Pop();dc.Pop();dc.Pop();
            DrawJoint(dc,wrist,1);
        }
        public void Hand(DrawingContext dc, Point tip, HandPose hand) {
            const double side=-1,x=0;
            double top=-hand.Height,y=top+16;
            var index=new Point(0,0);
            var middle=new Point(side*9,-(7+5*hand.Flex));
            dc.PushTransform(new TranslateTransform(tip.X,tip.Y));
            dc.PushTransform(new RotateTransform(hand.Tilt));
            dc.PushTransform(new ScaleTransform(.6,.6));
            Digit(dc,new Point(x+side*6,y),middle,2.8,middle.X+side*(1.2+2*hand.Flex),hand.Flex);
            Digit(dc,new Point(x-side*7,y-4),new Point(x-side*(12-2*hand.Flex),y+9-2*hand.Flex),
                  2.9,x-side*(13+1.8*hand.Flex),hand.Flex);
            Digit(dc,new Point(x-side*3,y),index,3.2,index.X-side*(1.2+3*hand.Flex),hand.Flex);
            Plate(dc,new Rect(x-11,top+2,22,17),5);
            dc.DrawRoundedRectangle(trim,null,new Rect(x-7,top+7,14,5),2.2,2.2);
            dc.Pop(); dc.Pop(); dc.Pop();
            DrawJoint(dc,hand.Wrist(tip),1);
        }
    }
}
