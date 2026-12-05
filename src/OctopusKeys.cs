using System;
using System.Collections.Generic;
using System.Windows;

namespace Gerson.InputPet {
    internal sealed class OctopusKeys {
        const int ReachMs=60;
        internal const int ReturnMs=100;
        static readonly int[] SixLeftToRight={0,2,4,5,3,1};
        static readonly int[] EightLeftToRight={0,4,2,6,7,3,5,1};
        static readonly int[] SixSlotPriority={0,7,2,1,4,3};
        static readonly double[] RecentUseCost={104,95,86,75,63,51,39,27,17,8};

        sealed class Stroke {
            internal int Id;
            internal Point Target;
            internal long Order,PressedAt;
            internal bool WasAssigned;
        }

        sealed class ArmMotion {
            Point origin,pathTarget;
            long began;
            double reachDuration,pathExtent,startingExtent;
            bool returning,followsPath,fromReady;
            internal Stroke Key { get; private set; }
            internal Point Tip { get; private set; }
            internal bool Contact { get; private set; }
            internal double KeyAim { get; private set; }
            internal bool Visible { get { return Key!=null || returning; } }

            internal void Clear() {
                Key=null;
                returning=Contact=followsPath=fromReady=false;
                pathExtent=0;
            }

            internal void Retract(long now) {
                origin=Tip;
                began=now;
                startingExtent=pathExtent;
                Key=null;
                Contact=false;
                returning=true;
            }

            void Reach(Stroke next,Point parked,Point prepared,long now) {
                bool wasVisible=Visible;
                bool fromPrepared=!wasVisible && (prepared-parked).LengthSquared>1;
                fromReady=fromPrepared;
                origin=wasVisible?Tip:prepared;
                if(!wasVisible && !fromPrepared)origin=parked;
                began=next.WasAssigned || wasVisible || fromPrepared?now:next.PressedAt;
                if(!wasVisible && !fromPrepared){
                    // A tap shorter than one render interval can still twitch out of its socket.
                    Vector travel=next.Target-parked;
                    startingExtent=Math.Min(.03,4/Math.Max(1,travel.Length));
                    origin+=travel*startingExtent;
                    followsPath=true;
                }else if(followsPath && pathTarget==next.Target){
                    startingExtent=pathExtent;
                }else{
                    startingExtent=0;
                    followsPath=false;
                }
                double travelDistance=(next.Target-origin).Length;
                reachDuration=ReachMs+Math.Min(65,Math.Max(0,travelDistance-150)*.12);
                pathTarget=next.Target;
                pathExtent=startingExtent;
                returning=false;
                Key=next;
            }

            internal void Update(Stroke next,Point parked,Point prepared,long now,bool animate) {
                if(Key!=next){
                    if(next==null)Retract(now);
                    else Reach(next,parked,prepared,now);
                }
                if(!Visible)return;
                double t=animate?Math.Max(0,Math.Min(1,(now-began)/(returning?ReturnMs:reachDuration))):1;
                double remaining=1-t;
                double ease=returning?1-remaining*remaining*remaining:t*t*(3-2*t);
                Point destination=returning?parked:Key.Target;
                Point position=origin+(destination-origin)*ease;
                if(!returning && t<1)position.Y-=5*Math.Sin(Math.PI*t);
                Tip=t>=1?destination:position;
                Contact=!returning && t>=1;
                if(!returning)KeyAim=fromReady?ease:1;
                if(Contact){
                    followsPath=true;
                    pathExtent=1;
                }else if(followsPath){
                    // Reverse along the full curve without skipping several links on the first frame.
                    pathExtent=returning?startingExtent*(1-t-.22*t*remaining):startingExtent+(1-startingExtent)*ease;
                }
                if(returning && t>=1)Clear();
            }

            internal bool TryGetPath(out Point target,out double extension) {
                target=pathTarget;
                extension=pathExtent;
                return Visible && followsPath;
            }
        }

        readonly ArmMotion[] arms;
        readonly Stroke[] mapped;
        readonly Dictionary<int,Stroke> strokes=new Dictionary<int,Stroke>();
        readonly List<Stroke> selected=new List<Stroke>();
        readonly List<int> slots=new List<int>();
        readonly List<int> availableArms=new List<int>();
        readonly long[] armLastUsed;
        readonly double[,] cost;
        readonly bool[,] take;
        long sequence, assignmentSequence;
        bool visible;

        internal OctopusKeys(int armCount) {
            if(armCount!=6 && armCount!=8)throw new ArgumentOutOfRangeException("armCount");
            arms=new ArmMotion[armCount];
            mapped=new Stroke[armCount];
            armLastUsed=new long[armCount];
            cost=new double[armCount+1,armCount+1];
            take=new bool[armCount,armCount];
            for(int arm=0;arm<arms.Length;arm++)arms[arm]=new ArmMotion();
        }

        internal void Press(int id,Point target,long now) {
            if(strokes.ContainsKey(id))return;
            strokes[id]=new Stroke{Id=id,Target=target,PressedAt=now,Order=++sequence};
        }

        internal void Release(int id,long now) {
            Stroke stroke;
            if(!strokes.TryGetValue(id,out stroke))return;
            strokes.Remove(id);
            foreach(var arm in arms)
                if(arm.Key==stroke)arm.Retract(now);
        }

        void OrderSelectedStrokes(int capacity) {
            selected.Sort((a,b)=>b.Order.CompareTo(a.Order));
            if(selected.Count>capacity)selected.RemoveRange(capacity,selected.Count-capacity);
            selected.Sort(CompareTargets);
        }

        static int CompareTargets(Stroke a,Stroke b) {
            int column=a.Target.X.CompareTo(b.Target.X);
            if(column!=0)return column;
            int row=a.Target.Y.CompareTo(b.Target.Y);
            return row!=0?row:a.Order.CompareTo(b.Order);
        }

        double AssignmentCost(int arm,Stroke stroke,Point[] parked,Point[] prepared,double centerX) {
            if(arms.Length==6){
                if(arms[arm].Key==stroke)return 0;
                return 40+SixSlotPriority[arm]*8+Math.Min(170,Math.Abs(stroke.Target.X-parked[arm].X))*.15;
            }

            double targetOffset=stroke.Target.X-centerX;
            bool reachesAcross=(arm%2==0)?targetOffset>0:targetOffset<0;
            double distance=(stroke.Target-parked[arm]).Length;
            double crossingBody=reachesAcross?Math.Min(110,Math.Abs(targetOffset)*.68):0;
            long age=assignmentSequence-armLastUsed[arm];
            double recent=armLastUsed[arm]>0 && age<RecentUseCost.Length?RecentUseCost[(int)age]:0;
            double readyBonus=prepared==null || arm>=prepared.Length?0:
                Math.Min(12,Math.Max(0,distance-(stroke.Target-prepared[arm]).Length)*.28);
            return distance*.70+crossingBody+recent+PinnedCrossingCost(arm,stroke)-readyBonus;
        }

        double PinnedCrossingCost(int arm,Stroke stroke){
            double extra=0;
            bool before=true;
            foreach(int other in EightLeftToRight){
                if(other==arm){before=false;continue;}
                Stroke held=mapped[other];
                if(held!=null && (CompareTargets(held,stroke)<0)!=before)extra+=150;
            }
            return extra;
        }

        bool AlreadyPinned(Stroke stroke){
            foreach(Stroke pinned in mapped)
                if(pinned==stroke)return true;
            return false;
        }

        void MapStrokes(Point[] parked,Point[] prepared) {
            Array.Clear(mapped,0,mapped.Length);
            selected.Clear();
            if(arms.Length==6){
                selected.AddRange(strokes.Values);
                OrderSelectedStrokes(slots.Count);
                if(selected.Count==1 && !visible){mapped[0]=selected[0];return;}
                AssignOrderedStrokes(parked,prepared,slots);
                return;
            }

            // Keep each held contact on its existing arm. Only the open slots compete for new keys.
            availableArms.Clear();
            int heldCount=0;
            foreach(int arm in slots){
                Stroke held=arms[arm].Key;
                if(held==null)availableArms.Add(arm);
                else {mapped[arm]=held;heldCount++;}
            }
            if(heldCount==strokes.Count || availableArms.Count==0)return;

            foreach(Stroke stroke in strokes.Values)
                if(!AlreadyPinned(stroke))selected.Add(stroke);
            OrderSelectedStrokes(availableArms.Count);
            AssignOrderedStrokes(parked,prepared,availableArms);
        }

        void AssignOrderedStrokes(Point[] parked,Point[] prepared,List<int> candidates){
            int count=selected.Count, available=candidates.Count;
            double centerX=(parked[0].X+parked[1].X)/2;
            for(int slot=0;slot<=available;slot++)cost[count,slot]=0;
            // Match left-to-right key order to left-to-right sockets. The table finds the
            // lowest-cost noncrossing assignment while leaving unused sockets available.
            for(int key=count-1;key>=0;key--){
                cost[key,available]=double.PositiveInfinity;
                for(int slot=available-1;slot>=0;slot--){
                    int arm=candidates[slot];
                    double use=AssignmentCost(arm,selected[key],parked,prepared,centerX)+cost[key+1,slot+1];
                    double skip=cost[key,slot+1];
                    take[key,slot]=use<=skip;
                    cost[key,slot]=take[key,slot]?use:skip;
                }
            }
            int cursor=0;
            for(int key=0;key<count;key++){
                while(!take[key,cursor])cursor++;
                mapped[candidates[cursor++]]=selected[key];
            }
        }

        internal bool Update(long now,bool animate,int reservedMouseArm,Point[] parked,Point[] prepared=null) {
            if(strokes.Count==0 && !visible)return false;
            slots.Clear();
            foreach(int arm in arms.Length==8?EightLeftToRight:SixLeftToRight)
                if(arm!=reservedMouseArm)slots.Add(arm);
            MapStrokes(parked,prepared);

            bool previouslyVisible=visible;
            visible=false;
            for(int arm=0;arm<arms.Length;arm++){
                if(arm==reservedMouseArm){arms[arm].Clear();continue;}
                var motion=arms[arm];
                Point preparedTip=prepared!=null && arm<prepared.Length?prepared[arm]:parked[arm];
                Stroke assignment=mapped[arm];
                if(assignment!=null && assignment!=motion.Key)armLastUsed[arm]=++assignmentSequence;
                motion.Update(assignment,parked[arm],preparedTip,now,animate);
                visible|=motion.Visible;
            }
            foreach(Stroke stroke in mapped)if(stroke!=null)stroke.WasAssigned=true;
            return previouslyVisible || visible;
        }

        internal bool Lit(int id) {
            foreach(var arm in arms)
                if(arm.Contact && arm.Key.Id==id)return true;
            return false;
        }

        internal bool TryGetTip(int arm,out Point tip) {
            tip=arms[arm].Tip;
            return arms[arm].Visible;
        }

        internal double KeyAim(int arm){return arms[arm].KeyAim;}

        internal bool IsReaching(int arm){
            return arms[arm].Key!=null && !arms[arm].Contact;
        }

        internal bool TryGetActiveTarget(int arm,out Point target){
            Stroke stroke=arms[arm].Key;
            target=stroke!=null?stroke.Target:new Point();
            return stroke!=null;
        }

        internal bool TryGetArmPath(int arm,out Point target,out double extension) {
            return arms[arm].TryGetPath(out target,out extension);
        }

        internal int LatestHeldKey(){
            Stroke latest=null;
            foreach(var stroke in strokes.Values)
                if(latest==null || stroke.Order>latest.Order)latest=stroke;
            return latest==null?-1:latest.Id;
        }

        internal int ContactCount {
            get {
                int count=0;
                foreach(var arm in arms)if(arm.Contact)count++;
                return count;
            }
        }

        internal void Reset() {
            strokes.Clear();
            foreach(var arm in arms)arm.Clear();
            Array.Clear(armLastUsed,0,armLastUsed.Length);
            sequence=assignmentSequence=0;
            visible=false;
        }
    }
}
