using System;
using System.Windows;
using System.Windows.Media.Media3D;

namespace Gerson.InputPet {
    sealed class MouseGrip {
        // Pixel centres sampled on mouse.png (160 x 111), in left, right, wheel order.
        static readonly Point[] contacts={new Point(92,67),new Point(135,55),new Point(89,30)};
        // Outward normal of the right key face in camera coordinates (right, up, toward viewer).
        static readonly Vector3D RightNormal=Vector3D.Divide(new Vector3D(.22,.80,.56),new Vector3D(.22,.80,.56).Length);
        public static double RightRingAngle {get{return Math.Atan2(RightNormal.X,RightNormal.Y)*180/Math.PI;}}
        public static double RightRingAspect {get{return RightNormal.Z;}}
        const double PawWidth=26,PawHeight=35;
        const double FingerX=52.5/110,FingerY=148.5/149;
        const int DownMs=60,UpMs=100;
        readonly Stroke[] strokes=new Stroke[3];
        int selected;
        long returnAt=long.MaxValue;
        long aimStart=-1000;
        Point aimFrom=contacts[0];

        struct Stroke {
            public bool Used,Held;
            public long Start,Release;
            public double StartDepth;
            public double Sample(long now,bool animate) { return animate ? Depth(now) : Held ? 1 : 0; }
            public double Depth(long now){
                if(!Used)return 0;
                if(!Held && now>=Release)return 1-Ease((now-Release)/(double)UpMs);
                return StartDepth+(1-StartDepth)*Ease((now-Start)/(double)DownMs);
            }
        }
        static double Ease(double t){t=Math.Max(0,Math.Min(1,t));return t*t*(3-2*t);}
        Point Aim(long now){return aimFrom+(contacts[selected]-aimFrom)*Ease((now-aimStart)/40.0);}
        void Select(int button,long now){
            if(button==selected)return;
            aimFrom=Aim(now);aimStart=now;selected=button;
        }
        void ResumeHeldButton(long now){
            if(now<returnAt)return;
            for(int i=0;i<strokes.Length;i++)if(strokes[i].Held){Select(i,returnAt);break;}
            returnAt=long.MaxValue;
        }
        public void Input(int flags,long now){
            ResumeHeldButton(now);
            for(int i=0;i<strokes.Length;i++){
                if((flags & (1<<(2*i)))!=0){
                    double depth=strokes[i].Depth(now);
                    strokes[i]=new Stroke{Used=true,Held=true,Start=now,StartDepth=depth};
                    returnAt=long.MaxValue;Select(i,now);
                }
                if((flags & (2<<(2*i)))!=0 && strokes[i].Held){
                    strokes[i].Held=false;
                    strokes[i].Release=Math.Max(now,strokes[i].Start+DownMs+35);
                    if(selected==i)returnAt=strokes[i].Release;
                }
            }
            ResumeHeldButton(now);
        }
        public void Reset(){Array.Clear(strokes,0,strokes.Length);selected=0;returnAt=long.MaxValue;aimFrom=contacts[0];aimStart=-1000;}
        internal double PrimaryDepth(long now) { return strokes[0].Depth(now); }
        public bool Animating(long now){
            foreach(var s in strokes)
                if(s.Used && (s.Held?now<=s.Start+DownMs+40:now<=s.Release+UpMs+40))return true;
            return now<=aimStart+80;
        }
        internal struct Pose {
            public Rect Shell,Hand;
            public Point Wrist,Tip;
            public int ContactButton;
            public double SecondaryWeight;
            public double Depth,LeftDepth,RightDepth,MiddleDepth;
            public MouseWheel.FingerPose Roll;
            public double Pressure(int button) { return button==0 ? LeftDepth : button==1 ? RightDepth : MiddleDepth; }
            public Point Button(int i,Vector offset=default(Vector)){return OnSurface(contacts[i]+offset);}
            public Point OnSurface(Point pixel){
                return new Point(Shell.X+Shell.Width*pixel.X/160,Shell.Y+Shell.Height*pixel.Y/111);
            }
        }
        public Pose At(Point center,long now,bool animate,double shellScale=1,MouseWheel.FingerPose finger=default(MouseWheel.FingerPose)){
            ResumeHeldButton(now);
            var active=strokes[selected];
            double selectedDepth=active.Sample(now,animate);
            double left=strokes[0].Sample(now,animate), right=strokes[1].Sample(now,animate), middle=strokes[2].Sample(now,animate);
            double depth=Math.Max(left,Math.Max(right,middle));
            Point aim=animate?Aim(now):contacts[selected];
            // Held clicks retain their original surface contact during scrolling.
            double rollGrip=finger.Grip;
            if(strokes[0].Held || strokes[1].Held || strokes[2].Held)rollGrip=0;
            rollGrip*=1-depth;
            Point wheelTip=contacts[2]+finger.Offset;
            aim+=(wheelTip-aim)*rollGrip;
            bool touching=selectedDepth>=.99 && aim==contacts[selected];
            if(touching)depth=1;
            double travel=4*depth;
            double rightWeight=Ease((aim.X-contacts[0].X)/(contacts[1].X-contacts[0].X));
            var p=new Pose{ContactButton=touching?selected:-1,SecondaryWeight=rightWeight,
                Depth=depth,LeftDepth=left,RightDepth=right,MiddleDepth=middle,Roll=finger,
                Shell=new Rect(center.X-22*shellScale,center.Y+(-11+travel)*shellScale,44*shellScale,(31-travel)*shellScale)};
            p.Tip=p.OnSurface(aim);
            double lift=6*(1-depth)*(1-rollGrip)*shellScale;
            p.Tip.Offset(lift*rightWeight*RightNormal.X,-lift*(1+rightWeight*(RightNormal.Y-1)));
            p.Hand=new Rect(p.Tip.X-FingerX*PawWidth,p.Tip.Y-FingerY*PawHeight,PawWidth,PawHeight);
            p.Wrist=new Point(p.Hand.X+PawWidth*.50,p.Hand.Y+PawHeight*.12);
            return p;
        }
    }
}
