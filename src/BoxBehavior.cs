using System;
using System.Security.Cryptography;

namespace Gerson.InputPet {
    enum BoxGesture { None, Glance, LookUp, RockHandle, Stretch, Open, Typing, Tracking, Clicking, Scrolling }

    // One timeline per pet. Only real input and scheduled deadlines choose new gestures.
    sealed class BoxBehavior {
        struct Gesture {
            public BoxGesture Kind;
            public double Start, Duration, Strength;
            public int Side;
        }

        struct Movement {
            public double Look, Lift, Handle, Bob, Lean;
            public MechanicalMotion Parts;
            public void Add(Movement pose,double weight) {
                Look+=pose.Look*weight; Lift+=pose.Lift*weight; Handle+=pose.Handle*weight;
                Bob+=pose.Bob*weight; Lean+=pose.Lean*weight; Parts.Add(pose.Parts,weight);
            }
        }

        static readonly double[] Durations={0,1900,1650,1220,2050,3650,600,840,460,650};
        const double Never=double.PositiveInfinity;
        uint randomState;
        Gesture gesture;
        Movement fading;
        double fadeAt,blinkAt,nextBlink,idleAt,idleDelay,openAllowed,nextReaction;
        double openStart,interruptedAt;
        BoxGesture lastIdle,previousInput;
        int sinceOpening;
        bool doubleBlink;

        internal BoxBehavior(uint seed,double start) {
            randomState=seed;
            openAllowed=start+6500;
            Reset(start);
        }

        internal static uint NewSessionSeed() {
            byte[] bytes=new byte[4];
            using(var source=RandomNumberGenerator.Create())source.GetBytes(bytes);
            return BitConverter.ToUInt32(bytes,0);
        }

        double RandomUnit() {
            randomState=unchecked(randomState*1664525u+1013904223u);
            return randomState/4294967296.0;
        }
        double Between(double low,double high){return low+(high-low)*RandomUnit();}
        static double Pulse(double time,double start,double length) {
            double t=(time-start)/length;
            if(t<=0 || t>=1)return 0;
            double sine=Math.Sin(Math.PI*t);
            return sine*sine;
        }

        internal void Reset(double now) {
            gesture=new Gesture(); fading=new Movement();
            fadeAt=blinkAt=openStart=double.NegativeInfinity;
            interruptedAt=nextReaction=Never;
            previousInput=BoxGesture.None;
            doubleBlink=false;
            nextBlink=now+Between(2400,5100); idleDelay=Between(2600,4400); idleAt=now+idleDelay;
        }

        Gesture Choose(BoxGesture kind,double now,int side=0) {
            if(side==0)side=RandomUnit()<.5?-1:1;
            double length=Durations[(int)kind]*(kind==BoxGesture.Open?1:Between(.83,1.17));
            return new Gesture{Kind=kind,Start=now,Duration=length,Strength=Between(.78,1),Side=side};
        }

        void StartIdle(double now) {
            bool canOpen=now>=openAllowed && sinceOpening>=2;
            BoxGesture kind=BoxGesture.Open;
            if(!canOpen || sinceOpening<5){
                int count=canOpen?5:4;
                if(lastIdle!=BoxGesture.None && (int)lastIdle<=count)count--;
                int index=(int)(RandomUnit()*count)+1;
                if(lastIdle!=BoxGesture.None && index>=(int)lastIdle)index++;
                kind=(BoxGesture)index;
            }
            gesture=Choose(kind,now);
            lastIdle=kind; previousInput=BoxGesture.None; fading=new Movement();
            if(kind==BoxGesture.Open){
                openStart=now; interruptedAt=Never; openAllowed=now+Between(25500,35000); sinceOpening=0;
            }else sinceOpening++;
            idleAt=now+gesture.Duration+Between(1600,4100);
        }

        internal void Advance(double now) {
            while(Math.Min(nextBlink,idleAt)<=now){
                if(nextBlink<=idleAt){
                    blinkAt=nextBlink; doubleBlink=RandomUnit()<.16; nextBlink+=Between(2850,6550);
                }else StartIdle(idleAt);
            }
        }

        Movement GestureAt(double now) {
            var pose=new Movement();
            if(gesture.Kind==BoxGesture.None)return pose;
            double t=(now-gesture.Start)/gesture.Duration;
            double beat=Pulse(t,0,1)*gesture.Strength;
            pose.Parts=MechanicalMotion.Gesture(gesture.Kind,t,gesture.Side,gesture.Strength);
            switch(gesture.Kind){
                case BoxGesture.Glance:
                    pose.Look=gesture.Side*beat*.85; pose.Lean=gesture.Side*Pulse(t,.08,.89)*.8; break;
                case BoxGesture.LookUp: pose.Lift=beat; break;
                case BoxGesture.RockHandle:
                    pose.Handle=gesture.Strength*(.77*Pulse(t,0,.64)+.2*Pulse(t,.62,.37)); break;
                case BoxGesture.Stretch: pose.Bob=-2.9*beat; pose.Lean=gesture.Side*beat*1.2; break;
                case BoxGesture.Open: pose.Lift=.28*Pulse(t,.04,.36); break;
                case BoxGesture.Typing: pose.Bob=beat*1.4; pose.Lean=gesture.Side*beat*.42; break;
                case BoxGesture.Tracking: pose.Lift=beat*.18; break;
                case BoxGesture.Clicking: pose.Handle=beat*.13; pose.Bob=beat*1.2; break;
                case BoxGesture.Scrolling: pose.Lean=gesture.Side*beat*.85; pose.Bob=gesture.Side*beat*.65; break;
            }
            return pose;
        }

        Movement MovementAt(double now) {
            var pose=GestureAt(now);
            double age=now-fadeAt;
            if(age>=0 && age<190)pose.Add(fading,1-BoxMotion.Smooth(age/190));
            return pose;
        }

        internal void Input(BoxGesture kind,double now,bool held,int direction=1) {
            Advance(now);
            if(now-openStart<Durations[(int)BoxGesture.Open] && double.IsPositiveInfinity(interruptedAt))
                interruptedAt=now-openStart;
            if(gesture.Kind!=BoxGesture.None && gesture.Kind<=BoxGesture.Open){
                fading=MovementAt(now); fadeAt=now; gesture=new Gesture();
                idleDelay=Between(2400,4500);
            }
            idleAt=held?Never:now+idleDelay;
            if(kind==BoxGesture.None)return;
            bool urgent=kind!=previousInput && (kind==BoxGesture.Typing || kind==BoxGesture.Clicking || kind==BoxGesture.Scrolling);
            if(previousInput!=BoxGesture.None && now<nextReaction && !urgent)return;
            fading=MovementAt(now); fadeAt=now;
            gesture=Choose(kind,now,kind==BoxGesture.Scrolling?Math.Sign(direction):0);
            previousInput=kind;
            nextReaction=now+gesture.Duration+Between(450,kind==BoxGesture.Typing?1150:1800);
        }

        internal Expression Sample(double now) {
            var result=BoxMotion.Sample(now-openStart,interruptedAt);
            var move=MovementAt(now);
            result.Parts=move.Parts;
            result.Handle=Math.Max(0,Math.Min(1,result.Handle+move.Handle));
            result.Gaze=move.Look;
            // Translate the web stage's distances to the native pose's four-unit lift and degree scale.
            result.Turn=(1.35*move.Look-move.Lean)/2.2;
            result.Lift=.74*move.Lift-.147*move.Bob;
            double age=now-blinkAt;
            result.Blink=Pulse(age,0,210)+(doubleBlink?Pulse(age,325,165):0);
            return result;
        }

        internal BoxGesture CurrentGesture {get{return gesture.Kind;}}
        internal double GestureStart {get{return gesture.Start;}}
    }
}