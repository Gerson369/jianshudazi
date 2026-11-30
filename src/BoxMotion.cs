using System;

namespace Gerson.InputPet {
    // Angles are fractions of full travel. Velocities use the same units per millisecond.
    static class BoxMotion {
        const double RiseStart=360, RiseTime=860, DropStart=2360, Gravity=2.0/(490*490);
        struct Fall { public double Height, Speed, Landing; }
        struct Hinge { public double Height, Speed, Latch; }

        internal static double Smooth(double value) {
            double u=Math.Max(0,Math.Min(1,value));
            return u*u*(3-2*u);
        }

        static Fall FallFrom(double height,double speed,double age) {
            double space=Math.Max(.00000001,1-height);
            double gravity=speed>0?Math.Max(Gravity,speed*speed/(2*space)):Gravity;
            double peak=height+speed*speed/(2*gravity);
            double brakingHeight=Math.Min(.36,peak*.45);
            double entrySpeed=Math.Sqrt(2*gravity*(peak-brakingHeight));
            double entryTime=(speed+entrySpeed)/gravity;
            double brakeTime=2*brakingHeight/entrySpeed;
            var fall=new Fall{Landing=entryTime+brakeTime};
            if(age<entryTime){
                fall.Height=Math.Max(0,Math.Min(1,height+speed*age-gravity*age*age/2));
                fall.Speed=speed-gravity*age;
            }else if(age<fall.Landing){
                double u=(age-entryTime)/brakeTime, remaining=1-u;
                fall.Height=brakingHeight*remaining*remaining*remaining*(1+u);
                fall.Speed=-entrySpeed*remaining*remaining*(1+2*u);
            }
            return fall;
        }

        static Hinge Natural(double elapsed) {
            if(elapsed<DropStart){
                double u=Math.Max(0,Math.Min(1,(elapsed-RiseStart)/RiseTime));
                double height=Smooth(u), speed=6*u*(1-u)/RiseTime;
                if(height<.13){
                    double edge=height/.13;
                    height*=edge*(2-edge);
                    speed*=edge*(4-3*edge);
                }
                return new Hinge{Height=height,Speed=speed,Latch=Smooth(elapsed/300)};
            }
            double age=elapsed-DropStart;
            var fall=FallFrom(1,0,age);
            return new Hinge{Height=fall.Height,Speed=fall.Speed,Latch=1-Smooth((age-fall.Landing-64)/250)};
        }

        static Hinge Interrupted(double elapsed,double interruptedAt) {
            var previous=Natural(interruptedAt);
            double age=elapsed-interruptedAt;
            // A lid already descending follows its original braking path all the way to rest.
            if(previous.Speed<0)return Natural(elapsed);
            if(previous.Height<=0)return new Hinge{Latch=previous.Latch*(1-Smooth(age/245))};
            var fall=FallFrom(previous.Height,previous.Speed,age);
            return new Hinge{Height=fall.Height,Speed=fall.Speed,
                Latch=previous.Latch*(1-Smooth((age-fall.Landing-45)/235))};
        }

        internal static Expression Sample(double elapsed,double interruptedAt=double.PositiveInfinity) {
            if(double.IsInfinity(elapsed) || elapsed<0 || elapsed>=5100)return new Expression();
            var pose=elapsed<interruptedAt?Natural(elapsed):Interrupted(elapsed,interruptedAt);
            return new Expression{Lid=pose.Height,Latch=pose.Latch,
                Handle=Math.Max(0,Math.Min(1,.32*pose.Height-50*pose.Speed))};
        }
    }
}