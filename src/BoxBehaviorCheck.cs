using System;
using System.Collections.Generic;

namespace Gerson.InputPet {
    static class BoxBehaviorCheck {
        static void Expect(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Toolbox motion: "+detail);
        }
        static bool Near(double a,double b){return Math.Abs(a-b)<.0000001;}
        static bool SamePose(Expression a,Expression b) {
            return Near(a.Blink,b.Blink) && Near(a.Gaze,b.Gaze) && Near(a.Lift,b.Lift)
                && Near(a.Turn,b.Turn) && Near(a.Lid,b.Lid) && Near(a.Handle,b.Handle) && Near(a.Latch,b.Latch);
        }

        static void CheckSchedule() {
            var regular=new BoxBehavior(42,0); var sparse=new BoxBehavior(42,0);
            var used=new HashSet<BoxGesture>();
            double lastOpen=-100000, previousStart=-1;
            var previous=BoxGesture.None;
            for(int time=0;time<=180000;time+=17){
                regular.Advance(time);
                if(time%187==0){
                    sparse.Advance(time);
                    Expect(SamePose(regular.Sample(time),sparse.Sample(time)),"sampling cadence changed the pose");
                }
                if(regular.CurrentGesture==BoxGesture.None || Near(previousStart,regular.GestureStart))continue;
                var kind=regular.CurrentGesture;
                Expect(kind!=previous,"consecutive identical idle actions");
                if(kind==BoxGesture.Open){
                    Expect(regular.GestureStart-lastOpen>=25500,"opening cooldown");
                    if(lastOpen<0)Expect(Near(regular.GestureStart,12448.66729435008),"native/web seed 42 diverged");
                    lastOpen=regular.GestureStart;
                }
                previous=kind; previousStart=regular.GestureStart; used.Add(kind);
            }
            Expect(used.Count==5,"idle repertoire");
        }

        static void CheckHinge() {
            foreach(double interruption in new double[]{150,450,750,1500,2540,2880,3100}){
                var before=BoxMotion.Sample(interruption-.01);
                var original=BoxMotion.Sample(interruption);
                var interrupted=BoxMotion.Sample(interruption,interruption);
                var after=BoxMotion.Sample(interruption+.01,interruption);
                Expect(SamePose(original,interrupted),"interruption snapped angle, clasp, or handle");
                Expect(Math.Abs((interrupted.Lid-before.Lid)-(after.Lid-interrupted.Lid))<.0000001,
                    "interruption lost lid velocity");
                Expect(!BoxMotion.Sample(interruption+1600,interruption).Moving,"interruption did not settle");
                if(before.Lid>original.Lid){
                    for(double tick=0;tick<600;tick+=17)
                        Expect(SamePose(BoxMotion.Sample(interruption+tick),BoxMotion.Sample(interruption+tick,interruption)),
                            "input during descent changed original braking");
                }
            }
            Expect(BoxMotion.Sample(320).Latch==1 && BoxMotion.Sample(320).Lid==0,"clasp releases first");
            Expect(BoxMotion.Sample(1500).Lid==1 && BoxMotion.Sample(1500).Latch==1,"open hold");
            Expect(BoxMotion.Sample(2990).Lid==0 && BoxMotion.Sample(2990).Latch==1,"lid seats before the clasp");
            Expect(!BoxMotion.Sample(3500).Moving,"fully seated resting pose");
        }

        static void CheckInput() {
            var behavior=new BoxBehavior(42,0);
            const int interrupted=13210;
            behavior.Advance(interrupted);
            var original=behavior.Sample(interrupted);
            Expect(original.Lid>.15,"fixture interrupted before lift");
            behavior.Input(BoxGesture.Typing,interrupted,true);
            Expect(SamePose(original,behavior.Sample(interrupted)),"typing during lift jumped");
            behavior.Input(BoxGesture.None,interrupted+60,true);
            var natural=BoxMotion.Sample(interrupted+200-12448.66729435008,interrupted-12448.66729435008);
            Expect(Near(natural.Lid,behavior.Sample(interrupted+200).Lid),"repeated input restarted closing");
            behavior.Advance(90000);
            Expect(behavior.CurrentGesture==BoxGesture.Typing && behavior.Sample(90000).Lid==0,"held key started idle action");
            behavior.Input(BoxGesture.None,90000,false);
            behavior.Advance(97500);
            Expect(behavior.CurrentGesture!=BoxGesture.Typing,"idle after key release");
            var up=new BoxBehavior(7,0); var down=new BoxBehavior(7,0);
            up.Input(BoxGesture.Scrolling,0,false,1);down.Input(BoxGesture.Scrolling,0,false,-1);
            Expect(Near(up.Sample(240).Lift,-down.Sample(240).Lift) && up.Sample(240).Lift<0,"opposite wheel reactions");
        }

        static void CheckPetScene(){
            if(!System.Windows.SystemParameters.ClientAreaAnimation)return;
            long clock=0;var scene=new PetScene(()=>clock,42);
            clock=13210;scene.Tick();
            var open=scene.CurrentExpression;
            Expect(open.Lid>.15,"live PetScene did not choose the web opening");
            scene.Key(0x1e,true);scene.Tick();
            Expect(SamePose(open,scene.CurrentExpression),"live typing interrupted abruptly");
            scene.MouseAt(.2,.3);scene.MouseAt(.78,.64);
            scene.Buttons(1);scene.ScrollWheel(120,false);scene.Tick();
            Expect(scene.CurrentBoxGesture==BoxGesture.Typing && scene.GazeTarget(clock).X<0,"mixed input lost keyboard attention");
            clock+=1600;scene.Tick();
            Expect(scene.CurrentExpression.Lid==0 && scene.CurrentExpression.Latch==0,"live input failed to settle lid");
            scene.Key(0x1e,false);scene.Buttons(2);clock+=500;
            scene.ScrollWheel(-120,false);scene.Tick();
            Expect(scene.CurrentBoxGesture==BoxGesture.Scrolling && scene.GazeTarget(clock).X>0,"wheel gaze and reaction");
            scene.Reset();scene.Tick();
            Expect(!scene.CurrentExpression.Moving && scene.CurrentBoxGesture==BoxGesture.None,"resume inherited old motion");
            scene.Configure(new Preferences{Character="赤狐"});clock+=5060;scene.Tick();
            Expect(Near(scene.CurrentExpression.Blink,Expression.At(clock,5060).Blink),"animal timeline changed");
            scene.Configure(new Preferences());scene.Tick();
            Expect(!scene.CurrentExpression.Moving,"switching back retained animal pose");
        }

        internal static void Run(){
            CheckSchedule();CheckHinge();CheckInput();CheckPetScene();
        }
    }
}