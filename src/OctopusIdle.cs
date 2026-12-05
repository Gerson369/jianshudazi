using System;

namespace Gerson.InputPet {
    internal struct OctopusIdlePose {
        public double Lift, Yaw, Blink, Wave, Spin, SpinDirection, Play, Wrist, Aperture;
        public double Inspect, InspectAperture, InspectWrist, InspectFocus;
        public double Lean, Nap, NapWrist, NapDroop, Sleep, Yawn, Roll;
        public int Expression, WaveArm, PlayArm, PlayPartner, InspectArm, NapArm;
    }

    internal sealed class OctopusIdle {
        internal const int FirstWaveMs=5100, FirstPlayMs=8050, FirstSpinMs=11900, FirstInspectMs=14600, RecoveryMs=150;
        const int CycleMs=18200, WaveMs=2000, PlayMs=1400, SpinMs=1880, InspectMs=2260;
        const double FullTurn=2*Math.PI;
        static readonly int[] WaveOrder={0,3,4,1,2,5,6,7};

        long hoverOrigin, idleSince, recoverySince=-RecoveryMs;
        OctopusIdlePose recoveryPose;

        internal void Reset(long now){
            hoverOrigin=idleSince=now;
            recoverySince=now-RecoveryMs;
            recoveryPose=new OctopusIdlePose();
        }

        internal void Wake(long now,bool animate,bool wasHeld=false){
            // Repeated events during recovery update the idle deadline, not the active easing.
            if(now-recoverySince>=RecoveryMs){
                recoveryPose=Sample(now,wasHeld,animate);
                recoverySince=now;
                recoveryPose.Yaw=Math.IEEERemainder(recoveryPose.Yaw,FullTurn);
            }
            idleSince=now;
        }

        internal OctopusIdlePose Sample(long now,bool held,bool animate){
            long idleAge=Math.Max(0,now-idleSince);
            var pose=new OctopusIdlePose{Expression=held || (idleSince!=hoverOrigin && idleAge<580)?2:0};
            if(!animate){
                if(!held)pose.Expression=0;
                return pose;
            }

            double liftScale=held?.45:.45+.55*BoxMotion.Smooth((idleAge-170)/1150.0);
            pose.Lift=3.7*liftScale*Math.Sin(FullTurn*((now-hoverOrigin)%3300)/3300.0);
            pose.Blink=Blink(idleAge);
            if(!held)ApplyGesture(idleAge,ref pose);

            double recovery=BoxMotion.Smooth((now-recoverySince)/(double)RecoveryMs);
            if(recovery<1){
                double remaining=1-recovery;
                pose.Lift=recoveryPose.Lift+(pose.Lift-recoveryPose.Lift)*recovery;
                pose.Yaw=recoveryPose.Yaw*remaining;
                if(recoveryPose.Nap<=0)pose.Blink=Math.Max(pose.Blink,recoveryPose.Blink*remaining);
                pose.Wave=recoveryPose.Wave*remaining;
                pose.Spin=recoveryPose.Spin*remaining;
                pose.SpinDirection=recoveryPose.SpinDirection;
                pose.Play=recoveryPose.Play*remaining;
                pose.Inspect=recoveryPose.Inspect*remaining;
                pose.InspectFocus=recoveryPose.InspectFocus*remaining;
                pose.InspectArm=recoveryPose.InspectArm;
                pose.InspectAperture=recoveryPose.InspectAperture;
                pose.InspectWrist=recoveryPose.InspectWrist;
                pose.Nap=recoveryPose.Nap*remaining;
                pose.NapArm=recoveryPose.NapArm;
                pose.NapWrist=recoveryPose.NapWrist;
                pose.NapDroop=recoveryPose.NapDroop;
                pose.Roll=recoveryPose.Roll*remaining;
                pose.WaveArm=recoveryPose.WaveArm;
                pose.PlayArm=recoveryPose.PlayArm;
                pose.PlayPartner=recoveryPose.PlayPartner;
                pose.Wrist=recoveryPose.Wrist;
                pose.Aperture=recoveryPose.Aperture;
            }
            return pose;
        }

        static double Blink(long age){
            // A short blink plus an occasional double blink with a different phase from the hover.
            long phase=age%4150;
            double blink=Pulse((phase-2130)/156.0);
            if((age/4150)%3==1)blink=Math.Max(blink,Pulse((phase-2360)/136.0));
            return blink;
        }

        static double Pulse(double fraction){
            if(fraction<=0 || fraction>=1)return 0;
            double pulse=Math.Sin(fraction*Math.PI);
            return pulse*pulse;
        }

        static double Envelope(double fraction,double rise,double fall){
            return BoxMotion.Smooth(fraction/rise)*BoxMotion.Smooth((1-fraction)/fall);
        }

        static void ApplyGesture(long age,ref OctopusIdlePose pose){
            long cycle=age/CycleMs, phase=age%CycleMs;
            double wave=(phase-FirstWaveMs-(cycle%3)*190)/(double)WaveMs;
            double play=(phase-FirstPlayMs-(cycle%3)*125)/(double)PlayMs;
            double spin=(phase-FirstSpinMs+(cycle%3)*140)/(double)SpinMs;
            double lateGesture=(phase-FirstInspectMs)/(double)InspectMs;
            if(wave>0 && wave<1){
                ApplyWave(wave,cycle,ref pose);
            }else if(play>0 && play<1){
                ApplyPlay(play,cycle,ref pose);
            }else if(spin>0 && spin<1){
                ApplySpin(spin,cycle,ref pose);
            }else if(lateGesture>0 && lateGesture<1){
                long completedTrio=cycle/3;
                if(cycle%3==2)ApplyNap(lateGesture,completedTrio,ref pose);
                else ApplyInspection(lateGesture,cycle-completedTrio,ref pose);
            }else if(phase>=2950 && phase<FirstWaveMs){
                pose.Expression=cycle%2==0?4:5;
            }else if(phase>=FirstPlayMs+PlayMs && phase<FirstSpinMs){
                pose.Expression=cycle%2==0?6:4;
            }else if(phase>=FirstSpinMs+SpinMs && phase<16250){
                pose.Expression=cycle%2==0?5:7;
            }
        }

        static void ApplyWave(double fraction,long cycle,ref OctopusIdlePose pose){
            pose.WaveArm=WaveOrder[(int)(cycle%WaveOrder.Length)];
            pose.Wave=Envelope(fraction,.24,.25);
            pose.Aperture=.14+.83*Envelope((fraction-.16)/.69,.27,.24);
            double direction=pose.WaveArm%2==0?1:-1;
            pose.Wrist=direction*FullTurn*BoxMotion.Smooth((fraction-.21)/.54);
            pose.Lift+=1.9*Pulse(fraction);
            pose.Expression=cycle%2==0?5:1;
        }

        static void ApplyPlay(double fraction,long cycle,ref OctopusIdlePose pose){
            int pair=(int)((cycle+1)%4)*2;
            pose.PlayArm=pair+(int)(cycle%2);
            pose.PlayPartner=pair+(1-(int)(cycle%2));
            pose.Play=Envelope(fraction,.24,.28);
            pose.Aperture=.18+.72*Envelope((fraction-.11)/.75,.31,.29);
            pose.Wrist=.44*Math.Sin(FullTurn*fraction)*pose.Play;
            pose.Lift+=2.1*Pulse(fraction);
            pose.Expression=7;
        }

        static void ApplyInspection(double fraction,long cycle,ref OctopusIdlePose pose){
            pose.InspectArm=4+(int)(cycle%2);
            pose.Inspect=Envelope(fraction,.22,.26);
            pose.InspectFocus=Envelope(fraction,.18,.28);
            // Give each closure a brief hold between the opening and closing arcs.
            double firstClick=Envelope((fraction-.245)/.16,.34,.42);
            double secondClick=Envelope((fraction-.48)/.16,.34,.42);
            pose.InspectAperture=.92-.82*Math.Max(firstClick,secondClick);
            double side=pose.InspectArm%2==0?-1:1;
            pose.InspectWrist=side*(.40+.25*Math.Sin(FullTurn*(fraction-.18)))*pose.Inspect;
            pose.Yaw=side*.15*pose.InspectFocus;
            pose.Lift+=1.65*pose.Inspect;
            pose.Expression=fraction<.72?6:5;
        }

        static void ApplyNap(double fraction,long napCount,ref OctopusIdlePose pose){
            pose.NapArm=4+(int)(napCount%2);
            pose.Nap=Envelope(fraction,.21,.28);
            pose.Yawn=Envelope((fraction-.065)/.36,.35,.36);
            pose.Sleep=Envelope((fraction-.27)/.73,.28,.22);
            pose.NapDroop=BoxMotion.Smooth((fraction-.20)/.35);
            double side=pose.NapArm%2==0?-1:1;
            double breath=Math.Sin(FullTurn*(fraction-.46)*1.43);
            pose.NapWrist=side*(.10+.44*pose.NapDroop);
            pose.Blink=Math.Max(pose.Blink,.96*pose.Sleep);
            pose.Lift=pose.Lift*(1-.83*pose.Sleep)+1.3*pose.Yawn-
                (10.6+1.15*breath)*pose.Sleep;
            pose.Yaw=side*.065*pose.Sleep;
            pose.Roll=side*(2*pose.Yawn+(13.5+1.15*breath)*pose.Sleep);
        }

        static void ApplySpin(double fraction,long cycle,ref OctopusIdlePose pose){
            double direction=cycle%2==0?1:-1;
            pose.Spin=Envelope(fraction,.21,.27)*(.76+.24*Pulse(fraction));
            pose.SpinDirection=direction;
            pose.Yaw=direction*FullTurn*BoxMotion.Smooth((fraction-.07)/.84);
            pose.Lift+=2.4*Pulse(fraction);
            pose.Expression=3;
        }
    }
}
