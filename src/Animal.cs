using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gerson.InputPet {
    sealed class Animal {
        public const int Height=464;
        internal const double Center=262;
        static readonly BitmapSource Atlas=PetScene.Asset("characters");
        static readonly Brush Ink=Paint("#593727"),Pupil=Paint("#39251F"),Glint=Paint("#FFF6DA");
        static readonly Pen Outline=Line(Ink,2.5),Fine=Line(Ink,1.7);
        readonly bool fox;
        readonly BitmapSource head,body;
        readonly Rect headRect,bodyRect;
        readonly Brush sleeve,paw,iris,cuff;

        public Animal(bool isFox){
            fox=isFox;
            int column=fox?0:512;
            head=Tile(column,0);body=Tile(column,512);
            headRect=fox?new Rect(-138,8,292,250):new Rect(-114,19,227,222);
            bodyRect=fox?new Rect(-96,196,193,178):new Rect(-106,193,213,184);
            sleeve=fox?Fabric(body,new Rect(447,341,34,58)):Fabric(body,new Rect(402,127,57,53));
            paw=fox?Fabric(head,new Rect(226,315,34,30)):Fabric(head,new Rect(288,287,40,34));
            iris=Paint(fox?"#A45F23":"#825136");cuff=Paint(fox?"#926637":"#B78B61");
        }
        static BitmapSource Tile(int x,int y){
            var tile=new CroppedBitmap(Atlas,new Int32Rect(x,y,512,512));tile.Freeze();return tile;
        }
        static Brush Fabric(BitmapSource art,Rect sample){
            var brush=new ImageBrush(art){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=sample,Stretch=Stretch.Fill};
            brush.Freeze();return brush;
        }
        static Brush Paint(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
        static Pen Line(Brush brush,double width){
            var p=new Pen(brush,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            p.Freeze();return p;
        }
        public static Matrix Posture(Point left,Point right,Point restLeft,Point restRight){
            double reach=Math.Max(-1,Math.Min(1,((left.X-restLeft.X)+(right.X-restRight.X))/150));
            var m=Matrix.Identity;m.RotateAt(5*reach,Center,335);m.Translate(12*reach,0);return m;
        }
        public void Draw(DrawingContext dc,Expression pose,long time,double tap,Matrix posture){
            double breath=Math.Sin(time*(fox?.00165:.00116)),turn=pose.Turn;
            dc.PushTransform(new MatrixTransform(posture));
            dc.PushTransform(new TranslateTransform(Center,1.3*breath));
            dc.DrawImage(body,bodyRect);
            dc.PushTransform(new TranslateTransform((fox?7:4)*turn,-7*pose.Lift+(fox?3:6)*tap));
            dc.PushTransform(new RotateTransform((fox?5.6:3.6)*turn+1.1*breath,0,218));
            dc.DrawImage(head,headRect);
            double gaze=pose.Gaze;
            for(int s=-1;s<=1;s+=2){
                double x=(fox?-4:4)+s*(fox?36:34)+1.8*turn;
                double y=(fox?174:168)+s*(fox?-1:1);
                Eye(dc,x,y,pose.Blink,gaze,pose.GazeDown);
            }
            dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        }
        void Eye(DrawingContext dc,double x,double y,double blink,double gaze,double down){
            double ry=fox?10:11,rx=fox?8.5:9;
            if(blink>.87){
                dc.DrawLine(Outline,new Point(x-rx,y+1.5),new Point(x,y));
                dc.DrawLine(Outline,new Point(x,y),new Point(x+rx,y+1.5));return;
            }
            dc.PushTransform(new ScaleTransform(1,1-.88*blink,x,y));
            dc.DrawEllipse(iris,Outline,new Point(x,y),rx,ry);
            dc.DrawEllipse(Pupil,null,new Point(x+2.7*gaze,y-.8+2.7*down),rx*.70,ry*.83);
            dc.DrawEllipse(Glint,null,new Point(x-2.4+2*gaze,y-4.5+2.2*down),2.6,2.8);
            dc.Pop();
        }
        internal static double ArmAngle(Vector reach){
            return Math.Atan2(reach.Y,reach.X)*180/Math.PI-90;
        }
        public void Foreleg(DrawingContext dc,bool left,Point tip,Matrix posture,Vector velocity){
            var root=posture.Transform(new Point(Center+(left?-1:1)*(fox?69:77),fox?259:254));
            Vector reach=tip-root;
            if(reach.Length<1)return;
            double modelScale=posture.Transform(new Vector(1,0)).Length;
            double length=reach.Length/modelScale;
            var across=new Vector(reach.Y,-reach.X);across.Normalize();
            double lag=Math.Max(-9,Math.Min(9,Vector.Multiply(velocity,across)*.013/modelScale));
            double fold=Math.Max(5,Math.Min(26,(222-length)*.28));
            double bend=(left?-fold:fold)-lag,wrist=length-9;
            double hem=Math.Max(16,Math.Min(86,length*.55));

            // Draw the original sleeve and rounded paw in the same units as the head and body.
            dc.PushTransform(new TranslateTransform(root.X,root.Y));
            dc.PushTransform(new RotateTransform(ArmAngle(reach)));
            dc.PushTransform(new ScaleTransform(modelScale,modelScale));
            var forearm=new StreamGeometry();
            using(var p=forearm.Open()){
                p.BeginFigure(new Point(bend-13,hem-10),true,true);
                p.BezierTo(new Point(bend-15,hem+8),new Point(-14,wrist-18),new Point(-15,wrist-3),true,true);
                p.BezierTo(new Point(-17,length+6),new Point(13,length+7),new Point(15,wrist+3),true,true);
                p.BezierTo(new Point(17,wrist-11),new Point(bend+10,hem+12),new Point(bend+14,hem-10),true,true);
            }
            dc.DrawGeometry(paw,Outline,forearm);
            var jacket=new StreamGeometry();
            using(var p=jacket.Open()){
                p.BeginFigure(new Point(-19,2),true,true);
                p.BezierTo(new Point(-19,-16),new Point(17,-18),new Point(19,1),true,true);
                p.BezierTo(new Point(20,hem*.32),new Point(bend+18,hem*.72),new Point(bend+16,hem),true,true);
                p.QuadraticBezierTo(new Point(bend,hem+6),new Point(bend-16,hem),true,true);
                p.BezierTo(new Point(bend-18,hem*.76),new Point(-19,hem*.36),new Point(-19,2),true,true);
            }
            dc.DrawGeometry(sleeve,Outline,jacket);
            dc.DrawLine(Line(cuff,3),new Point(bend-13,hem-4),new Point(bend+13,hem-4));
            for(int i=-1;i<=1;i+=2)dc.DrawLine(Fine,new Point(i*5,length+1),new Point(i*5.6,length-3));
            dc.Pop();dc.Pop();dc.Pop();
        }
    }
}
