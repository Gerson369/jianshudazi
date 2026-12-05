using System;
using System.Windows;

namespace Gerson.InputPet {
    sealed class OctopusAttention {
        const long Never=long.MinValue/2;
        const int FastInterval=155, FloatingLookMs=460;
        Point focus;
        double leanFrom,leanTo;
        long leanBegan=Never,kickAt=Never,letterAt=Never,finishedAt=Never;
        bool typing;

        internal void Press(Point target,Point rest,double keyboardWidth,bool modifier,long now){
            bool fast=!modifier && now-letterAt<=FastInterval;
            bool sameArea=Math.Abs(target.X-focus.X)<keyboardWidth*.20;
            bool recentLetter=now-letterAt<=500;
            if(!modifier)letterAt=now;

            if(!modifier || !recentLetter){
                focus=fast && sameArea?focus+(target-focus)*.32:target;
                if(!typing || !fast || !sameArea){
                    SetLean(LeanToward(rest,keyboardWidth),now);
                    if(now-kickAt>255)kickAt=now;
                }
            }
            typing=true;
        }

        internal void FocusHeldKey(Point target,Point rest,double keyboardWidth,long now){
            focus=target;
            SetLean(LeanToward(rest,keyboardWidth),now);
        }

        double LeanToward(Point rest,double keyboardWidth){
            return 4.3*Math.Max(-1,Math.Min(1,(focus.X-rest.X)/(keyboardWidth*.29)));
        }

        internal void Release(long now){
            if(!typing)return;
            SetLean(0,now);
            typing=false;
            finishedAt=now;
        }

        void SetLean(double goal,long now){
            leanFrom=LeanAt(now);
            leanTo=goal;
            leanBegan=now;
        }

        internal double LeanAt(long now){
            double elapsed=now-leanBegan;
            double progress=typing?BoxMotion.Smooth((elapsed-23)/155):BoxMotion.Smooth(elapsed/300);
            return leanFrom+(leanTo-leanFrom)*progress;
        }

        internal double LiftAt(long now){
            double age=now-kickAt;
            if(age<40 || age>280)return 0;
            double pulse=Math.Sin(Math.PI*(age-40)/240);
            return -1.65*pulse*pulse;
        }

        internal bool TryTarget(out Point target){
            target=focus;
            return typing;
        }

        internal bool LooksAtFloatingKey(long now){return !typing && now-finishedAt<FloatingLookMs;}

        internal bool Smiles(long now){
            long elapsed=now-finishedAt;
            return !typing && elapsed>=160 && elapsed<=630 && finishedAt-letterAt<=580;
        }

        internal void Reset(){
            typing=false;
            focus=new Point();
            leanFrom=leanTo=0;
            leanBegan=kickAt=letterAt=finishedAt=Never;
        }
    }
}
