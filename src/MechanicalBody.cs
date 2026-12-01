using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gerson.InputPet {
    static class MechanicalBody {
        const int DialSteps = 40;
        static readonly BitmapSource atlas = PetScene.Asset("mechanical-body-parts");
        static readonly BitmapSource radioTop = Tile(0,0,640,192), cameraTop = Tile(640,0,640,192);
        static readonly BitmapSource handle = Tile(0,194,308,72), tip = Tile(312,194,62,64);
        static readonly BitmapSource middle = Tile(380,194,62,30), outer = Tile(448,194,62,65);
        static readonly BitmapSource shutter = Tile(520,194,108,65), dialFace = Tile(632,194,11,18);
        static readonly BitmapSource indexMark = Tile(650,194,11,18);
        static readonly BitmapSource[] cameraDial = CreateDialFrames(false), radioDial = CreateDialFrames(true);
        static readonly RectangleGeometry lowerBody = new RectangleGeometry(new Rect(0,191,640,449));
        static BitmapSource Tile(int x,int y,int width,int height) {
            var part = new CroppedBitmap(atlas,new Int32Rect(2*x,2*y,2*width,2*height));
            part.Freeze();
            return part;
        }
        static BitmapSource[] CreateDialFrames(bool radio) {
            var result = new BitmapSource[DialSteps+1];
            for(int i=0;i<result.Length;i++) result[i]=radio
                ? Tile(i%16*79,488+i/16*81,77,80) : Tile(i%11*112,266+i/11*55,110,54);
            return result;
        }
        static void Part(DrawingContext dc,BitmapSource part,double x,double y) {
            dc.DrawImage(part,new Rect(x,y,part.PixelWidth*.5,part.PixelHeight*.5));
        }
        static void RadioTop(DrawingContext dc,MechanicalMotion motion) {
            double rock=motion.Rock, travel=37*motion.Antenna;
            double height=Math.Cos((21+17*rock)*Math.PI/180)/Math.Cos(21*Math.PI/180);
            dc.PushTransform(new TranslateTransform(0,160));
            dc.PushTransform(new MatrixTransform(1,0,.027*rock,height,0,0));
            Part(dc,handle,158,-72);dc.Pop();dc.Pop();
            double mastHeight=Math.Cos((23+22*rock)*Math.PI/180)/Math.Cos(23*Math.PI/180);
            dc.PushTransform(new RotateTransform(2*motion.Antenna+5*rock,492,155));
            dc.PushTransform(new ScaleTransform(1,mastHeight,492,155));
            Part(dc,tip,467-.094*travel,8+travel);
            Part(dc,middle,467-.047*travel,68+.5*travel);
            Part(dc,outer,467,93);dc.Pop();dc.Pop();
            Part(dc,radioTop,0,0);
        }
        static void Dial(DrawingContext dc,double tune,bool radio) {
            var dial=radio ? radioDial : cameraDial;
            double x=radio ? 423 : 444,y=radio ? 280 : 100;
            double pos=Math.Max(0,Math.Min(DialSteps,(tune+1)*DialSteps/2));
            int index=(int)Math.Floor(pos);
            Part(dc,dial[index],x,y);
            if(pos>index) {
                dc.PushOpacity(pos-index);Part(dc,dial[index+1],x,y);dc.Pop();
            }
        }
        public static void Draw(DrawingContext dc,BitmapSource image,bool radio,MechanicalMotion motion) {
            dc.PushClip(lowerBody);dc.DrawImage(image,new Rect(0,0,640,640));dc.Pop();
            if(radio) {
                RadioTop(dc,motion);
                Dial(dc,motion.Tune,true);
                Part(dc,dialFace,456,299);
                dc.PushTransform(new RotateTransform(motion.Tune*64,461.4,319.5));
                Part(dc,indexMark,456,299);dc.Pop();
            } else {
                Part(dc,shutter,85,96+9*motion.Shutter);
                Part(dc,cameraTop,0,0);
                Dial(dc,motion.Tune,false);
            }
        }
    }
}

