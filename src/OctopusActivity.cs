using System;

namespace Gerson.InputPet {
    sealed class OctopusActivity {
        const int MotionHoldMs=480, ClickHoldMs=240, ReachMs=168, RetractMs=350;
        bool deployed;
        long mouseUntil, changedAt;
        double from;

        internal void MoveMouse(long now){mouseUntil=now+MotionHoldMs;}
        internal void ReleaseMouse(long now){mouseUntil=now+ClickHoldMs;}

        internal bool UpdateMouse(long now,bool held,bool animate){
            bool next=held || now<mouseUntil;
            double previous=MouseExtension(now,animate);
            if(next!=deployed){
                from=previous;
                changedAt=now;
                deployed=next;
            }
            return next || previous>0 || MouseExtension(now,animate)>0;
        }

        internal bool ReservesMouse(long now,bool animate){
            return deployed || MouseExtension(now,animate)>.001;
        }

        internal double MouseExtension(long now,bool animate){
            double target=deployed?1:0;
            if(!animate || from==target)return target;
            double progress=BoxMotion.Smooth((now-changedAt)/(double)(deployed?ReachMs:RetractMs));
            return from+(target-from)*progress;
        }

        internal void Reset(){
            deployed=false;
            mouseUntil=changedAt=0;
            from=0;
        }
    }
}
