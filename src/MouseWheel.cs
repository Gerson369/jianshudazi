using System;
using System.Windows;
using System.Windows.Media;

namespace Gerson.InputPet {
    sealed class MouseWheel {
        const int Duration=300,PlaceMs=85,PushMs=145,LiftMs=100,RestMs=75;
        const int ReleaseAt=PlaceMs+PushMs,CycleMs=ReleaseAt+LiftMs;
        static readonly Vector lowerEdge=new Vector(15,13),hover=new Vector(0,-18);
        long last=-Duration,strokeStart;
        int direction;
        Vector impulse;
        double baseTurns,progressAtInput,remainingTurns;
        FingerPose entry;
        public double Phase {get;private set;}
        internal struct FingerPose {
            public double Grip,Turns,Progress;
            public Vector Offset;
        }
        // Repeated packets share a stroke. A new pass is needed only after the previous push.
        long LastPass {get{return Math.Max(0,(last-strokeStart+CycleMs-ReleaseAt)/CycleMs);}}
        long StrokeEnd {get{return strokeStart+(LastPass+1)*CycleMs;}}
        public bool Active(long now){
            return direction==0?now>=last && now-last<Duration:now<StrokeEnd+RestMs;
        }
        static double Ease(double value){
            double t=Math.Max(0,Math.Min(1,value));return t*t*(3-2*t);
        }
        public Vector Motion(long now){return impulse*(1-Ease((now-last)/(double)Duration));}
        internal FingerPose Finger(long now){
            if(direction==0){
                double approach=entry.Grip+(1-entry.Grip)*Ease((now-last)/65.0);
                return new FingerPose{Grip=approach*(1-Ease((now-last-155)/145.0)),
                    Offset=new Vector(5*Motion(now).X,0),Turns=baseTurns};
            }
            long elapsed=now-strokeStart;
            long pass=Math.Min(elapsed/CycleMs,LastPass);
            long age=elapsed-pass*CycleMs;
            var start=pass==0?entry:new FingerPose{Grip=1,Offset=hover};
            double place=Ease(age/(double)PlaceMs);
            double push=Ease((age-PlaceMs)/(double)PushMs);
            double lift=Ease((age-ReleaseAt)/(double)LiftMs);
            Vector edge=direction*lowerEdge;
            Vector tip=start.Offset+(edge-start.Offset)*place-2*edge*push;
            tip+=(hover-tip)*lift;
            // Lift clear of the rubber when approaching an edge or returning to hover.
            tip.Y-=12*4*place*(1-place)+14*4*lift*(1-lift);
            double progress=pass+push;
            double turns=Math.Min(remainingTurns,Math.Max(0,progress-progressAtInput));
            return new FingerPose{Offset=tip,Progress=progress,Turns=baseTurns+direction*turns,
                Grip=(start.Grip+(1-start.Grip)*place)*(1-Ease((age-CycleMs)/(double)RestMs))};
        }
        public void Input(int delta,bool horizontal,long now){
            if(delta==0)return;
            double steps=delta/120.0;
            var next=Motion(now);
            double previous=horizontal?next.X:next.Y;
            double speed=Math.Max(-1,Math.Min(1,steps+(previous*steps>0?previous:0)));
            int newDirection=horizontal?0:Math.Sign(delta);
            var current=Finger(now);
            bool begin=horizontal || direction!=newDirection || now>=StrokeEnd;
            remainingTurns=begin?0:Math.Max(0,remainingTurns-Math.Abs(current.Turns-baseTurns));
            if(begin){entry=current;strokeStart=now;direction=newDirection;}
            baseTurns=current.Turns;progressAtInput=begin?0:current.Progress;
            if(horizontal)next.X=speed;
            else{
                next.Y=speed;Phase+=steps;
                remainingTurns=Math.Min(2.5,remainingTurns+Math.Abs(steps));
            }
            impulse=next;last=now;
        }
        public void Reset(){
            impulse=new Vector();entry=new FingerPose();last=-Duration;direction=0;Phase=baseTurns=progressAtInput=remainingTurns=0;
        }

        // Wheel footprint in the original 160 by 111 mouse painting.
        static readonly Geometry rubber=Geometry.Parse("M69,19 Q73,14 78,14 C91,10 102,23 109,37 Q114,45 104,46 L97,47 Q93,47 89,41 Q79,28 69,22 Z");
        static readonly Geometry chevron=Geometry.Parse("M-5,3 L0,-2.6 5,3");
        static readonly Pen tread=new Pen(new SolidColorBrush(Color.FromRgb(212,199,177)),2.4);
        static Pen ArrowPen(Color color,double width){
            var pen=new Pen(new SolidColorBrush(color),width){StartLineCap=PenLineCap.Round,
                EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            pen.Freeze();return pen;
        }
        static readonly Pen arrowEdge=ArrowPen(Color.FromRgb(96,65,42),4.2),
            arrowFace=ArrowPen(Color.FromRgb(255,227,167),1.9);

        public void Draw(DrawingContext dc,Rect shell,long now,bool animate,double displayScale){
            if(!Active(now))return;
            long fadeFrom=direction==0?last+160:StrokeEnd-LiftMs/2;
            double opacity=animate?1-Ease((now-fadeFrom)/140.0):1;
            dc.PushOpacity(opacity);
            dc.PushTransform(new MatrixTransform(shell.Width/160,0,0,shell.Height/111,shell.X,shell.Y));
            if(animate && direction!=0){
                dc.PushClip(rubber);
                dc.PushTransform(new RotateTransform(49,89,30));
                double offset=-(Finger(now).Turns*.78%1)*10;
                for(int i=-3;i<=3;i++){
                    double x=89+i*10+offset;
                    dc.DrawLine(tread,new Point(x,15),new Point(x,46));
                }
                dc.Pop();dc.Pop();
            }
            // A short cue on the near side stays visible beside the fingertip at compact sizes.
            bool sideways=direction==0;
            double angle=sideways?(impulse.X>0?90:-90):(direction>0?0:180);
            dc.PushTransform(new TranslateTransform(40,59));
            dc.PushTransform(new RotateTransform(angle));
            double cueScale=Math.Max(2.15,Math.Min(4.5,5.2*160/(14.2*shell.Width*displayScale)));
            dc.PushTransform(new ScaleTransform(cueScale,cueScale));
            dc.DrawGeometry(null,arrowEdge,chevron);dc.DrawGeometry(null,arrowFace,chevron);
            dc.Pop();dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        }
    }
}
