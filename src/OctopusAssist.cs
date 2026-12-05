using System;

namespace Gerson.InputPet {
    sealed class OctopusAssist {
        const int TypingGapMs=1150, ReadyHoldMs=1280, ShowStepMs=96, ShowMs=2630;
        const int ExtendMs=180, RetractMs=245;
        static readonly int[] RevealOrder={0,3,2,5,4,7,6,1};
        readonly EaseFlag[] arms=new EaseFlag[RevealOrder.Length];
        readonly EaseFlag[] tucks=new EaseFlag[RevealOrder.Length];
        long lastTap=long.MinValue/2, showStart=long.MinValue/2;
        int taps;
        bool lastFrameVisible;

        struct EaseFlag {
            public bool Ready;
            public long ChangedAt;
            public double From;

            public double Extent(long now,bool animate){
                double goal=Ready?1:0;
                if(!animate || From==goal)return goal;
                double progress=BoxMotion.Smooth((now-ChangedAt)/(double)(Ready?ExtendMs:RetractMs));
                return From+(goal-From)*progress;
            }

            public void SetReady(bool ready,long now,bool animate){
                if(Ready==ready)return;
                From=Extent(now,animate);
                ChangedAt=now;
                Ready=ready;
            }
        }

        internal void Key(long now){
            taps=now-lastTap<=TypingGapMs?Math.Min(arms.Length,taps+1):1;
            lastTap=now;
        }

        internal void Show(long now){showStart=now;}
        internal bool Showing(long now){return now-showStart<ShowMs;}

        internal double DisplayAmount(long now,bool animate){
            if(!animate)return Showing(now)?1:0;
            double age=now-showStart;
            return BoxMotion.Smooth(age/280)*(1-BoxMotion.Smooth((age-ShowMs)/RetractMs));
        }

        internal bool Update(long now,int occupied,int avoidMask,bool animate){
            int visible=taps>=3 && now-lastTap<ReadyHoldMs?taps:0;
            if(Showing(now)){
                int staged=animate?1+(int)((now-showStart)/ShowStepMs):arms.Length;
                visible=Math.Max(visible,Math.Min(arms.Length,staged));
            }
            int occupiedCount=0;
            for(int arm=0;arm<arms.Length;arm++){
                int slot=1<<arm;
                tucks[arm].SetReady((avoidMask&slot)!=0,now,animate);
                if((occupied&slot)!=0)occupiedCount++;
            }
            int ready=Math.Max(0,visible-occupiedCount);
            bool visibleNow=false;
            for(int rank=0;rank<arms.Length;rank++){
                int arm=RevealOrder[rank];
                if((occupied&(1<<arm))!=0)arms[arm]=new EaseFlag();
                else {
                    bool requested=ready>0;
                    if(requested)ready--;
                    arms[arm].SetReady(requested,now,animate);
                    visibleNow|=arms[arm].Ready || arms[arm].Extent(now,animate)>0;
                }
            }
            bool redraw=visibleNow || lastFrameVisible;
            lastFrameVisible=visibleNow;
            return redraw;
        }

        internal double Extent(int arm,long now,bool animate){
            return arms[arm].Extent(now,animate);
        }

        internal double TuckAmount(int arm,long now,bool animate){
            return tucks[arm].Extent(now,animate);
        }

        internal void Reset(){
            Array.Clear(arms,0,arms.Length);
            Array.Clear(tucks,0,tucks.Length);
            taps=0;
            lastFrameVisible=false;
            lastTap=showStart=long.MinValue/2;
        }
    }
}
