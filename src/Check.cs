using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gerson.InputPet {
    static class Check {
        const double LargeGripper=1.5, WorkGripper=1;

        static void Expect(bool ok,string name) { if(!ok)throw new InvalidOperationException(name); }
        public static void Run(string imagePath) {
            BoxBehaviorCheck.Run();
            LoginStartupCheck.Run(imagePath);
            var optionsPath=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(imagePath)),"test-options.xml");
            var prefs=new Preferences{Width=353,KeyboardPercent=77,Layout="TKL ANSI",Character="赤狐"};
            prefs.Save(optionsPath);var loaded=Preferences.Load(optionsPath);
            Expect(loaded.Width==353 && loaded.KeyboardPercent==77 && loaded.Character=="赤狐" && loaded.Layout=="TKL ANSI","saved appearance survives restart");
            CheckWidthControls(loaded);
            CheckPlatformKeyboards(loaded,optionsPath);
            File.WriteAllText(optionsPath,"<pet width='353' keyboard='77' character='赤狐' layout='TKL ANSI'/>");
            var legacy=Preferences.Load(optionsPath);
            Expect(legacy.Independent && legacy.KeyboardWidth>0,"legacy manual width retained");
            legacy.Save(optionsPath);var restored=Preferences.Load(optionsPath);
            Expect(restored.Independent && restored.KeyboardWidth==legacy.KeyboardWidth,"size mode survives restart");
            var unlocking=Expression.At(14500,14500);var openBox=Expression.At(15950,15950);
            Expect(unlocking.Latch>.8 && unlocking.Lid==0,"release clasp first");
            Expect(openBox.Lid==1 && openBox.Latch==1 && openBox.Handle>0,"hold lid with handle attached");
            var closing=new Expression();closing.CloseBox(openBox,300);
            Expect(closing.Lid==0 && closing.Latch==1,"lid closes before clasp after input");
            var closed=new Expression();closed.CloseBox(openBox,510);
            Expect(!closed.Moving,"all hardware returns to rest");
            var handleOnly=Expression.At(25980,25980);
            Expect(handleOnly.Handle>.7 && handleOnly.Lid==0 && handleOnly.Latch==0,"handle swings on closed box");
            var quiet=Expression.At(42780,42780);
            Expect(quiet.Handle==0 && quiet.Lid==0 && quiet.Latch==0,"quiet hardware cycle");
            CheckGaze();
            CheckClaspShadow();
            CheckWheelStroke();
            CheckMouseGrip();
            CheckMechanicalFingers();
            Expect(Expression.At(5060,0).Blink>.99 && Expression.At(9330,0).Blink>.99 &&
                Expression.At(9635,0).Blink>.99 && Expression.At(9500,0).Blink==0,"intermittent double blink");
            Expect(Expression.TapResponse(75)>.99 && Expression.TapResponse(245)<0 &&
                Expression.TapResponse(340)==0,"tap settles after contact");
            CheckTemplateProportions();
            CheckPresetReach();
            CheckNumpadArm();
            CheckUpperRowReach();
            var hand=new Point(0,0);var velocity=new Vector();var to=new Point(100,0);
            PetScene.FollowHand(ref hand,ref velocity,to,.017,false);
            Expect(hand.X>0 && hand.X<40 && velocity.X>0,"soft start");
            for(int i=0;i<24;i++)PetScene.FollowHand(ref hand,ref velocity,to,.017,true);
            Expect(hand.X>99 && hand.X<=100,"gentle landing stays on target");
            foreach(var skin in Preferences.Characters.Where(name=>Preferences.OctopusArms(name)==0)){
                CheckHands(skin);CheckKeyboardContact(skin);
            }
            var keyboard=Keyboard.Build();
            Expect(keyboard.Count==108,"108 distinct physical positions");
            foreach(var cap in keyboard.Values) {
                Expect(cap.Rect.X>=0 && cap.Rect.Right<PetScene.SceneWidth && cap.Rect.Bottom<=PetScene.SceneHeight,"key bounds");
                foreach(var other in keyboard.Values) Expect(cap==other || !cap.Rect.IntersectsWith(other.Rect),"overlapping caps");
            }
            Expect(Keyboard.PhysicalId(0,0,0xae)==0x12e && keyboard.ContainsKey(0x12e),"volume down cap");
            Expect(Expression.At(8000,0).Turn==0 && Expression.At(8000,0).Lid==0,"input cancels idle motion");
            Expect(Expression.At(5060,0).Blink>.99 && Expression.At(15950,15950).Lid>.99,"blink and lid reach peak");
            long time=0;
            var scene=new PetScene(()=>time);
            foreach(var template in Layouts.All){scene.Configure(new Preferences{Layout=template.Name});var edge=scene.BoardBounds.Right;
                scene.MouseAt(0,.5);Expect(Math.Abs(scene.MouseCenter.X-edge-30)<.01,"mouse starts beside this keyboard");
                scene.MouseAt(1,.5);Expect(scene.MouseCenter.X-edge<=52.01,"mouse travel stays close to this keyboard");}
            scene.Configure(new Preferences());Expect(!scene.LettersVisible,"compact blanks");
            scene.Configure(new Preferences{Width=480});Expect(scene.LettersVisible,"original labels");
            scene.Buttons(1);Expect(scene.ButtonLit(0) && !scene.ButtonLit(1),"left click");
            scene.Buttons(4);Expect(scene.ButtonLit(0) && scene.ButtonLit(1),"simultaneous left and right");
            scene.Buttons(2);System.Threading.Thread.Sleep(175);scene.Tick();
            Expect(!scene.ButtonLit(0) && scene.ButtonLit(1),"independent release");
            scene.Buttons(8);scene.Reset();scene.Buttons(4);Expect(!scene.ButtonLit(0) && scene.ButtonLit(1),"right click");
            scene.Reset();
            var rigid=Character.Placement(Expression.At(5610,5610));
            var u=rigid.Transform(new Vector(1,0));var v=rigid.Transform(new Vector(0,1));
            Expect(Math.Abs(u.Length-v.Length)<.00001 && Math.Abs(u*v)<.00001,"rigid head pose");
            IntPtr packet=Marshal.AllocHGlobal(64);
            try {
                int header=8+2*IntPtr.Size;
                CheckWheelPackets(packet,header);
                Marshal.WriteInt32(packet,1);
                foreach(int id in new[]{0x1d,0x11d,0x1c,0x11c,0x52,0x152,0x245,0x137}) {
                    int scan=id&255,flags=id==0x245 ? 4 : (id&256)!=0 ? 2 : 0;
                    Marshal.WriteInt16(packet,header,(short)scan);
                    Marshal.WriteInt16(packet,header+2,(short)flags);
                    Marshal.WriteInt16(packet,header+6,(short)(id==0x245?0x13:id==0x137?0x2c:0));
                    DeviceInput.Decode(packet,header,scene);
                    if(id!=0x245)Expect(scene.IsPressed(id),"scan and prefix select correct physical key");
                }
                scene.Reset();
                Marshal.WriteInt16(packet,header,0x1e);Marshal.WriteInt16(packet,header+2,0);
                Marshal.WriteInt16(packet,header+6,0x41);DeviceInput.Decode(packet,header,scene);
                scene.Key(0x1d,true);Expect(scene.IsPressed(0x1e) && scene.IsPressed(0x1d),"raw keyboard chord");
                Marshal.WriteInt16(packet,header+2,1);DeviceInput.Decode(packet,header,scene);
                Expect(!scene.IsPressed(0x1e) && scene.IsPressed(0x1d),"independent key release");
            } finally { Marshal.FreeHGlobal(packet); }
            scene.MouseAt(-1,3); var lowerLeft=scene.MouseCenter;
            scene.MouseAt(1,0);Expect(scene.MouseCenter.X>lowerLeft.X && scene.MouseCenter.Y<lowerLeft.Y,"two-axis mouse travel");
            scene.Reset();scene.MouseAt(.64,.6);scene.Key(0x25,true);time=240;scene.Tick();
            var size=new Size(PetScene.SceneWidth,PetScene.SceneHeight);
            scene.Measure(size);scene.Arrange(new Rect(size));scene.UpdateLayout();
            var bitmap=new RenderTargetBitmap(PetScene.SceneWidth*2,PetScene.SceneHeight*2,192,192,PixelFormats.Pbgra32);
            bitmap.Render(scene);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create(imagePath))png.Save(file);
            scene.Reset();
            foreach(long stamp in new long[]{5060,5350,11500,15950}) {
                time=stamp;scene.Tick();
                var preview=new RenderTargetBitmap(PetScene.SceneWidth*2,PetScene.SceneHeight*2,192,192,PixelFormats.Pbgra32);
                scene.UpdateLayout();preview.Render(scene);
                var codec=new PngBitmapEncoder();codec.Frames.Add(BitmapFrame.Create(preview));
                using(var file=File.Create(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(imagePath)),"idle-"+stamp+".png"))) codec.Save(file);
            }
            foreach(var skin in Preferences.Characters) {
                scene.Configure(new Preferences{Width=268,Character=skin,Layout=skin=="赤狐"?"Keychron V5 ANSI 旋钮":"Gerson 108"});
                scene.Reset();scene.Buttons(skin=="赤狐"?4:1);scene.Key(0x25,true);
                time+=220;scene.Tick();scene.UpdateLayout();
                var fullSize=new Size(PetScene.SceneWidth,PetScene.HeightFor(skin));
                scene.Measure(fullSize);scene.Arrange(new Rect(fullSize));scene.UpdateLayout();
                var sample=new RenderTargetBitmap(268,(int)Math.Ceiling(268*fullSize.Height/fullSize.Width),96.0*268/PetScene.SceneWidth,96.0*268/PetScene.SceneWidth,PixelFormats.Pbgra32);
                if(skin=="收音机" || skin=="小相机"){
                    var zoom=new RenderTargetBitmap(PetScene.SceneWidth*4,PetScene.HeightFor(skin)*4,384,384,PixelFormats.Pbgra32);
                    zoom.Render(scene);var capture=new PngBitmapEncoder();capture.Frames.Add(BitmapFrame.Create(zoom));
                    using(var file=File.Create(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(imagePath)),skin+"-4x.png")))capture.Save(file);
                    var selected=new Preferences{Character=skin};selected.Save(optionsPath);
                    Expect(Preferences.Load(optionsPath).Character==skin,"new mechanical skin persists after restart");
                }
                sample.Render(scene);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(sample));
                using(var file=File.Create(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(imagePath)),skin+".png")))encoder.Save(file);
            }
            string captures=Path.GetDirectoryName(Path.GetFullPath(imagePath));
            CheckToolboxKeyFeedback(captures);
            CheckHeldModifiers(captures,Preferences.Octopus);
            CheckHeldModifiers(captures,"工具箱");
            CheckControlAltRecovery(captures,Preferences.Octopus);
            CheckControlAltRecovery(captures,"工具箱");
            CheckOrdinaryChord(captures,Preferences.Octopus);
            CheckOrdinaryChord(captures,"工具箱");
            OctopusDrag.Check();
            CheckOctopus(captures,Preferences.Octopus);
            CheckOctopusRotation();
            CheckOctopusCoordination(captures);
            CheckOctopusInspection(captures);
            CheckOctopusNap(captures);
            CheckMouseRoutes();
            CheckOctopusDirectMouse(captures);
            string legacySkin=Path.Combine(captures,"test-six-migration.xml");
            File.WriteAllText(legacySkin,"<pet character='机械六爪' layout='Gerson 108'/>");
            Expect(Preferences.Load(legacySkin).Character==Preferences.Octopus &&
                !Preferences.Characters.Contains("机械六爪"),"retired six-claw preferences open the unified eight-claw skin");
            var window=new PetWindow(optionsPath);
            window.Show(); Expect(new WindowInteropHelper(window).Handle!=IntPtr.Zero,"native window initialization");window.Close();
        }
        static void CheckToolboxKeyFeedback(string folder){
            long time=1000;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Character="工具箱",Width=480});
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));
            scene.Key(0x1e,true);scene.Tick();
            time+=100;scene.Tick();
            Expect(scene.Lit(0x1e) && scene.FloatingKeyCount==1,"toolbox uses the same floating keycap feedback");
            SaveOctopusFrame(scene,folder,"toolbox-keycap",size);
            scene.Key(0x1e,false);
            time+=600;scene.Tick();
            Expect(scene.FloatingKeyCount==0,"toolbox floating keycap expires");
        }

        static void CheckOctopus(string folder,string skin){
            long time=0;
            var scene=new PetScene(()=>time);
            var prefs=new Preferences{Character=skin,Width=480};
            scene.Configure(prefs);
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));

            bool animate=SystemParameters.ClientAreaAnimation;
            int armCount=Preferences.OctopusArms(skin);
            string stamp=armCount==6?"six":"eight";
            var keys=new[]{0x1e,0x1f,0x20,0x21,0x22,0x23,0x24,0x25}.Take(armCount).ToArray();
            scene.MouseAt(.5,.4);scene.Tick();
            Expect(scene.VisibleOctopusArms(time)==0 && scene.FloatingKeyCount==0,skin+" starts fully enclosed");
            Expect(Enumerable.Range(0,armCount).All(arm=>scene.OctopusGripperSizeAt(arm,time,animate)==0),
                skin+" reports no exposed grippers at rest");
            double centre=(scene.OctopusSocketAt(0,time,false).X+scene.OctopusSocketAt(1,time,false).X)/2;
            Expect(Math.Abs(centre-(scene.BoardBounds.Left+scene.BoardBounds.Width/2))<.001,skin+" is centered on the entire keyboard");
            SaveOctopusFrame(scene,folder,stamp+"-idle",size);
            CheckOctopusMounts(armCount);
            Expect(scene.OctopusIdleAt(850,true).Lift>1 && scene.OctopusIdleAt(2450,true).Lift<-1,skin+" hovers");
            Expect(scene.OctopusIdleAt(2200,true).Blink>.5,skin+" blinks while hovering");
            Expect(scene.OctopusIdleAt(6000,true).WaveArm!=scene.OctopusIdleAt(24500,true).WaveArm,
                skin+" selects a different arm for the next idle wave");

            time=6000;scene.Tick();
            var wave=scene.OctopusIdleAt(time,true);
            var turnWrist=scene.OctopusIdleAt(6520,true);
            Expect(wave.Wave>.7 && wave.Aperture>.5 && Math.Abs(wave.Wrist-turnWrist.Wrist)>.8,
                skin+" raises one open rotating claw");
            if(animate){
                Expect(scene.VisibleOctopusArms(time)==1,skin+" exposes exactly one idle claw");
                Expect(scene.OctopusGripperSizeAt(wave.WaveArm,time,true)>LargeGripper,
                    skin+" waves with an oversized gripper");
                SaveOctopusFrame(scene,folder,stamp+"-wave",size);
            }
            time=8750;scene.Tick();
            var play=scene.OctopusIdleAt(time,true);
            Expect(play.Play>.5 && play.PlayArm!=play.PlayPartner && play.Expression>=4,
                skin+" stretches with two distinct claws and changes expression");
            if(animate){
                Expect(scene.VisibleOctopusArms(time)==2,skin+" shows the two-claw stretch");
                SaveOctopusFrame(scene,folder,stamp+"-play",size);
            }
            time=12570;scene.Tick();
            var spinning=scene.OctopusIdleAt(time,true);
            Expect(spinning.Spin>.5 && Math.Abs(spinning.Yaw)>1,skin+" horizontally spins with swinging claws");
            Expect(scene.OctopusIdleAt(time,false).Spin==0 && scene.OctopusIdleAt(time,false).Lift==0,
                skin+" respects reduced motion");
            if(animate){
                Expect(scene.VisibleOctopusArms(time)==armCount && scene.OctopusContacts==0,
                    skin+" opens all claws during the first half of the spin");
                SaveOctopusFrame(scene,folder,stamp+"-spin",size);
                time=12821;scene.Tick();
                Expect(scene.VisibleOctopusArms(time)==armCount && scene.OctopusContacts==0,
                    skin+" keeps all claws extended at the rear angle");
                SaveOctopusFrame(scene,folder,stamp+"-rear",size);
                time=13100;scene.Tick();
                Expect(scene.VisibleOctopusArms(time)==armCount && scene.OctopusContacts==0,
                    skin+" keeps all claws extended on the opposite side of the spin");
                SaveOctopusFrame(scene,folder,stamp+"-spin-return",size);
                var socket=scene.OctopusSocketAt(0,time,true);
                scene.Key(keys[0],true);scene.Tick();
                Expect((scene.OctopusSocketAt(0,time,true)-socket).Length<.01,
                    skin+" typing during spin keeps the socket in place");
                time+=260;scene.Tick();
                Expect(scene.VisibleOctopusArms(time)==1 && scene.OctopusContacts==1 &&
                    Math.Abs(scene.OctopusIdleAt(time,true).Yaw)<.001,
                    skin+" stows the idle claws when taking one key contact");
                OctopusContactArm(scene,armCount,keys[0],skin+" key press during the spin");
                scene.Key(keys[0],false);time+=140;scene.Tick();
                Expect(scene.VisibleOctopusArms(time)==0 && scene.OctopusContacts==0,
                    skin+" stows the final claw when releasing the key after the spin");
            }

            scene.Reset();
            scene.Key(keys[0],true);time+=100;scene.Tick();
            int firstArm=OctopusContactArm(scene,armCount,keys[0],skin+" first keystroke");
            Expect(scene.VisibleOctopusArms(time)==1 && scene.FloatingKeyCount==1 && scene.OctopusContacts==1,
                skin+" first keystroke has one claw, one contact and a floating keycap");
            Expect(Math.Abs(scene.OctopusGripperSizeAt(firstArm,time,animate)-WorkGripper)<.001,
                skin+" reaches a key with a compact gripper");
            double fullReach=(scene.KeyContactPoint(keys[0])-scene.OctopusSocketAt(firstArm,time,animate)).Length;
            Point path;
            double extent;
            Expect(scene.OctopusArmPath(firstArm,out path,out extent) && path==scene.KeyContactPoint(keys[0]) && extent>.99,
                skin+" extended path ends at the real key");
            scene.Key(keys[0],false);
            if(animate)Expect(scene.OctopusArmPath(firstArm,out path,out extent) && path==scene.KeyContactPoint(keys[0]) && extent>.99,
                skin+" begins retracting on the same path without jumping");
            Expect(scene.OctopusContacts==0 && !scene.Lit(keys[0]),skin+" key release clears contact immediately");
            time+=25;scene.Tick();
            if(animate){
                Point retiring;
                Expect(scene.OctopusTip(firstArm,out retiring) &&
                    (retiring-scene.OctopusSocketAt(firstArm,time,true)).Length<fullReach-3,
                    skin+" claw starts retracting in the first frames without pausing above the same key");
                Expect(scene.OctopusArmPath(firstArm,out path,out extent) &&
                    path==scene.KeyContactPoint(keys[0]) && extent<.97 && extent>0,
                    skin+" retracts successive links along the original extension curve");
            }
            time+=110;scene.Tick();
            Expect(scene.VisibleOctopusArms(time)==0,skin+" claw fully returns to its socket");

            scene.Reset();
            scene.Key(0x39,true);
            time+=4;scene.Key(0x39,false);
            Expect(!scene.Lit(0x39),skin+" a sub-frame tap does not keep a released key lit");
            time+=130;scene.Tick();
            Expect(!scene.Lit(0x39) && scene.VisibleOctopusArms(time)==0,skin+" a short tap retracts without landing late");

            scene.Reset();
            var beforeMouse=BoardPixels(scene,size);
            scene.MouseAt(.52,.4);scene.MouseAt(.67,.72);scene.Buttons(1);
            time+=200;scene.Tick();
            scene.MouseAt(.88,.22);time+=25;scene.Tick();
            Expect(scene.ButtonLit(0) && scene.VisibleOctopusArms(time)==1,skin+" mouse arm is visible while dragging");
            Expect(beforeMouse.SequenceEqual(BoardPixels(scene,size)),skin+" mouse drag leaves every keyboard pixel clear");
            Expect(Math.Abs(scene.OctopusGripperSizeAt(1,time,animate)-WorkGripper)<.001,
                skin+" reaches the mouse with a compact gripper");
            SaveOctopusFrame(scene,folder,stamp+"-mouse",size);
            scene.Buttons(2);
            time+=150;scene.Tick();
            Expect(scene.OctopusMouseReachAt(time,animate)>.97,skin+" releasing the mouse leaves a short natural hold");
            time+=120;scene.Tick();time+=120;scene.Tick();
            if(animate)Expect(scene.OctopusMouseReachAt(time,true)<.95 && scene.OctopusMouseReachAt(time,true)>0,
                skin+" mouse claw retracts gradually rather than flashing away");
            time+=350;scene.Tick();
            Expect(scene.VisibleOctopusArms(time)==0,skin+" mouse claw fully returns");

            scene.Reset();
            foreach(int key in keys)scene.Key(key,true);
            time+=140;scene.Tick();
            Expect(scene.OctopusContacts==armCount && scene.VisibleOctopusArms(time)==armCount,
                skin+" all claws contact distinct adjacent keys at once");
            ExpectOctopusTips(scene,armCount,keys,skin+" adjacent keys");
            SaveOctopusFrame(scene,folder,stamp+"-chord",size);
            scene.Key(keys[0],false);
            Expect(scene.OctopusContacts==armCount-1 && !scene.Lit(keys[0]) && keys.Skip(1).All(scene.Lit),
                skin+" one released claw does not disturb the other held keys");

            scene.Reset();
            var mixedRows=new[]{0x10,0x11,0x12,0x13,0x1e,0x1f,0x20,0x21}.Take(armCount);
            foreach(int key in mixedRows)scene.Key(key,true);
            time+=140;scene.Tick();
            Expect(scene.OctopusContacts==armCount && mixedRows.All(scene.Lit),
                skin+" handles simultaneous contacts across different keyboard rows");
            scene.Reset();
            Expect(scene.VisibleOctopusArms(time)==0,skin+" reset immediately stows every claw");

            foreach(int key in keys){
                scene.Key(key,true);
                time+=100;scene.Tick();
                Expect(scene.Lit(key),skin+" regular-paced typing still reaches the pressed key");
                scene.Key(key,false);
                Expect(!scene.Lit(key),skin+" regular-paced typing still releases a key immediately");
                time+=380;scene.Tick();
            }
            time+=210;scene.Tick();
            Expect(scene.OctopusContacts==0 && scene.VisibleOctopusArms(time)==armCount,
                skin+" opens all 8 claws at about two real presses per second");
            Expect(Enumerable.Range(0,armCount).All(arm=>scene.OctopusGripperSizeAt(arm,time,animate)>LargeGripper),
                skin+" keeps the waiting grippers large after each key has been released");
            SaveOctopusFrame(scene,folder,stamp+"-ready",size);
            time+=1280;scene.Tick();time+=300;scene.Tick();
            Expect(scene.VisibleOctopusArms(time)==0,skin+" all ready claws retract after typing stops");

            scene.Reset();
            scene.ShowOctopusArms();
            time+=980;scene.Tick();time+=215;scene.Tick();
            Expect(scene.VisibleOctopusArms(time)==armCount && scene.OctopusContacts==0,
                skin+" tray showcase opens all claws without fake keyboard contacts");
            Expect(Enumerable.Range(0,armCount).All(arm=>scene.OctopusGripperSizeAt(arm,time,animate)>LargeGripper),
                skin+" presents eight large grippers during the showcase");
            SaveOctopusFrame(scene,folder,stamp+"-showcase",size);
            time+=500;scene.Tick();
            Expect(scene.VisibleOctopusArms(time)==armCount && scene.OctopusContacts==0,
                skin+" showcase keeps all eight claws and leaves the keyboard idle through the motion");
            SaveOctopusFrame(scene,folder,stamp+"-showcase-late",size);
            time+=1100;scene.Tick();time+=300;scene.Tick();
            Expect(scene.VisibleOctopusArms(time)==0,skin+" tray showcase stows every arm at the end");
            scene.Reset();

            string file=Path.Combine(folder,"test-"+stamp+".xml");
            prefs.Save(file);
            Expect(Preferences.Load(file).Character==skin,skin+" choice survives save and reopen");
            var window=new PetWindow(file);
            window.Show();
            Expect(new WindowInteropHelper(window).Handle!=IntPtr.Zero,skin+" loads in the standard desktop window");
            CheckHeadDrag(window);
            window.Close();
            CheckOctopusMixedReach(scene,folder,size,armCount,ref time);
            foreach(int side in new[]{-1,1}){
                scene.Reset();
                var head=scene.OctopusHeadInScene;
                var keyCentre=scene.KeyContactPoint(keys[0]);
                var rootBefore=scene.OctopusSocketAt(0,time,false);
                scene.SetOctopusDragging(true);
                scene.MoveOctopusHead(new Point(head.Left+head.Width/2+side*155,head.Top+head.Height/2));
                scene.SetOctopusDragging(false);
                var rootAfter=scene.OctopusSocketAt(0,time,false);
                scene.Key(keys[0],true);time+=150;scene.Tick();
                Expect((rootAfter.X-rootBefore.X)*side>115 &&
                    scene.KeyContactPoint(keys[0])==keyCentre,skin+" keeps the key fixed when dragging");
                OctopusContactArm(scene,armCount,keys[0],skin+" reaches from either dragged position");
                scene.Key(keys[0],false);
            }
            CheckOctopusLongReach(scene,folder,armCount,ref time);
        }

        static void CheckOctopusInspection(string folder){
            long time=0;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Character=Preferences.Octopus,Width=480});
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));

            const long openAt=15120;
            var open=scene.OctopusIdleAt(openAt,true);
            Expect(open.Inspect>.9 && open.InspectAperture>.8 && open.InspectFocus>.8,
                "idle inspection raises an open gripper and gives it attention");
            Expect(scene.OctopusIdleAt(15360,true).InspectAperture<.25 &&
                scene.OctopusIdleAt(15600,true).InspectAperture>.8 &&
                scene.OctopusIdleAt(15865,true).InspectAperture<.25 &&
                scene.OctopusIdleAt(16200,true).InspectAperture>.8,
                "the raised gripper clicks twice with an opening between each click");
            Expect(scene.OctopusIdleAt(16900,true).Inspect==0 && scene.OctopusIdleAt(openAt,false).Inspect==0,
                "inspection stows the gripper and respects reduced motion");
            var next=scene.OctopusIdleAt(openAt+18200,true);
            Expect(next.Inspect>.9 && next.InspectArm%2!=open.InspectArm%2,
                "the next inspection takes place on the other side");

            time=openAt;scene.Tick();
            if(SystemParameters.ClientAreaAnimation){
                Expect(scene.VisibleOctopusArms(time)==1 &&
                    scene.OctopusGripperSizeAt(open.InspectArm,time,true)>LargeGripper,
                    "inspection visibly raises just one large gripper");
                SaveOctopusFrame(scene,folder,"eight-inspect",size);
            }
            scene.Key(0x1e,true);time+=180;scene.Tick();
            Expect(scene.OctopusIdleAt(time,true).Inspect==0,"typing interrupts the inspection");
            ExpectOctopusTips(scene,8,new[]{0x1e},"typing after inspection");
            scene.Key(0x1e,false);
        }

        static void ExpectOctopusTips(PetScene scene,int armCount,int[] keys,string pose){
            foreach(int key in keys)OctopusContactArm(scene,armCount,key,pose);
        }

        static int OctopusContactArm(PetScene scene,int armCount,int key,string pose){
            Point target=scene.KeyContactPoint(key);
            int matchedArm=-1;
            for(int arm=0;arm<armCount;arm++){
                Point tip;
                if(!scene.OctopusTip(arm,out tip) || (tip-target).Length>=.001)continue;
                Expect(matchedArm<0,pose+" assigns only one gripper to the lit key "+key);
                matchedArm=arm;
            }
            Expect(matchedArm>=0 && scene.Lit(key),pose+" contacts the center of lit key "+key);
            return matchedArm;
        }

        static void CheckOctopusRotation(){
            const int armCount=8, a=0x1e, s=0x1f, d=0x20, f=0x21;
            const int leftAlt=0x38, rightNumber=0x4d, rightEnter=0x11c, defaultMouseArm=1;
            long time=0;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Character=Preferences.Octopus,Layout="Gerson 108",Width=480});

            var sameSide=new HashSet<int>();
            foreach(int key in new[]{a,s,d,f,a,s,d,f}){
                scene.Key(key,true);time+=140;scene.Tick();
                sameSide.Add(OctopusContactArm(scene,armCount,key,"typing on the left"));
                scene.Key(key,false);time+=135;scene.Tick();
            }
            Expect(sameSide.Count>=3,"regular same-side typing rotates among at least three nearby claws");

            scene.Reset();
            var used=new HashSet<int>();
            for(int round=0;round<4;round++){
                foreach(int key in new[]{a,rightNumber,s,rightEnter,d,rightNumber,f,rightEnter}){
                    scene.Key(key,true);time+=140;scene.Tick();
                    used.Add(OctopusContactArm(scene,armCount,key,"typing on both sides"));
                    scene.Key(key,false);time+=135;scene.Tick();
                }
            }
            Expect(used.Count==armCount,"typing across both sides gives every claw a real key contact: "+used.Count);

            scene.Reset();
            scene.Key(leftAlt,true);time+=140;scene.Tick();
            int altArm=OctopusContactArm(scene,armCount,leftAlt,"holding Alt");
            foreach(int key in new[]{a,rightNumber}){
                scene.Key(key,true);time+=140;scene.Tick();
                OctopusContactArm(scene,armCount,key,"adding a key alongside Alt");
                Expect(OctopusContactArm(scene,armCount,leftAlt,"while another key is pressed")==altArm,
                    "holding Alt retains the same claw across left and right key presses");
                scene.Key(key,false);time+=135;scene.Tick();
                Expect(OctopusContactArm(scene,armCount,leftAlt,"after releasing another key")==altArm,
                    "holding Alt retains the same claw when another key is released");
            }
            scene.Key(leftAlt,false);

            scene.Reset();
            int rightArm=-1;
            for(int attempt=0;attempt<armCount;attempt++){
                scene.Key(rightEnter,true);time+=140;scene.Tick();
                rightArm=OctopusContactArm(scene,armCount,rightEnter,"holding the far right key");
                if(rightArm==defaultMouseArm)break;
                scene.Key(rightEnter,false);time+=135;scene.Tick();
            }
            Expect(rightArm==defaultMouseArm,"the far right key takes a turn with the usual mouse claw");
            scene.MouseAt(.28,.44);scene.MouseAt(.68,.44);scene.Buttons(1);time+=270;scene.Tick();
            int reservedMouseArm=scene.OctopusMouseArm;
            Expect(reservedMouseArm>=0 && reservedMouseArm!=rightArm,
                "the mouse chooses a free claw when the usual claw is holding a key");
            foreach(int key in new[]{a,rightNumber,s}){
                scene.Key(key,true);time+=140;scene.Tick();
                Expect(scene.ButtonLit(0) && scene.OctopusMouseArm==reservedMouseArm &&
                    OctopusContactArm(scene,armCount,key,"typing with the mouse held")!=reservedMouseArm &&
                    OctopusContactArm(scene,armCount,rightEnter,"still holding the far right key")==rightArm,
                    "the mouse and existing key each retain their claws while a new claw contacts its key");
                scene.Key(key,false);time+=135;scene.Tick();
            }
            scene.Buttons(2);scene.Key(rightEnter,false);
        }

        static void CheckOctopusCoordination(string folder){
            const int leftAlt=0x38,leftLetter=0x1e,rightNumber=0x4d,armCount=8;
            long time=0;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Character=Preferences.Octopus,Layout="Gerson 108",Width=480});
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));

            scene.Key(leftAlt,true);time+=140;scene.Tick();
            int altArm=OctopusContactArm(scene,armCount,leftAlt,"holding Alt during the handoff");
            scene.Key(leftLetter,true);time+=170;scene.Tick();
            OctopusContactArm(scene,armCount,leftLetter,"starting on the left");
            Expect(scene.GazeTarget(time).X<0 && scene.OctopusIdleAt(time,true).Lean<-.5,
                "the eyes and the ball follow the left key");
            SaveOctopusFrame(scene,folder,"eight-handoff-left",size);
            scene.Key(leftLetter,false);time+=120;scene.Tick();

            scene.Key(rightNumber,true);scene.Tick();
            Expect(scene.GazeTarget(time).X>0 && scene.OctopusIdleAt(time,true).Lean<0,
                "eyes lead while the ball eases into the handoff");
            time+=185;scene.Tick();
            OctopusContactArm(scene,armCount,rightNumber,"carrying typing to the right");
            Expect(OctopusContactArm(scene,armCount,leftAlt,"held through the handoff")==altArm &&
                scene.OctopusIdleAt(time,true).Lean>.5,
                "the ball follows to the right without moving the held Alt claw");
            SaveOctopusFrame(scene,folder,"eight-handoff-right",size);

            scene.Key(leftAlt,false);scene.Key(rightNumber,false);
            Expect(scene.OctopusContacts==0,"releasing work keys clears both claw contacts immediately");
            time+=260;scene.Tick();
            Expect(scene.GazeTarget(time).X>0 && scene.OctopusIdleAt(time,true).Expression==5,
                "the ball glances at the last floating key and smiles after a pause");
            SaveOctopusFrame(scene,folder,"eight-handoff-settle",size);
            time+=420;scene.Tick();
            Expect(scene.GazeTarget(time).Length<.01 && Math.Abs(scene.OctopusIdleAt(time,true).Lean)<.01 &&
                scene.OctopusIdleAt(time,true).Expression!=5,
                "the short glancing and smiling finish settles into neutral");
        }

        static void CheckOctopusNap(string folder){
            const long yawnPeak=51500, napPeak=52130, napHold=52400;
            long time=0;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Character=Preferences.Octopus,Width=480});
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));
            var yawning=scene.OctopusIdleAt(yawnPeak,true);
            var sleeping=scene.OctopusIdleAt(napPeak,true);
            var stillSleeping=scene.OctopusIdleAt(napHold,true);
            var later=scene.OctopusIdleAt(napPeak+3*18200,true);
            var reduced=scene.OctopusIdleAt(napPeak,false);
            Expect(yawning.Yawn>.8 && yawning.Sleep<.1,"a visible yawn precedes the closed eyes");
            Expect(sleeping.Nap>.8 && sleeping.Sleep>.92 && sleeping.Blink>.92 && sleeping.Yawn<.05 &&
                Math.Abs(sleeping.Roll)>10 && sleeping.Lift<-7,
                "sleep has closed eyes, a relaxed mouth and a visibly drooped shell");
            Expect(stillSleeping.Sleep>.9 && sleeping.NapArm!=later.NapArm && later.Sleep>.9 &&
                Math.Sign(sleeping.Roll)!=Math.Sign(later.Roll),
                "sleep holds its pose and the next nap droops toward the other claw");
            Expect(reduced.Nap==0 && reduced.Sleep==0 && reduced.Yawn==0 && reduced.Roll==0,
                "reduced motion skips the nap animation");
            if(SystemParameters.ClientAreaAnimation){
                time=yawnPeak;scene.Tick();
                SaveOctopusFrame(scene,folder,"eight-nap-yawn",size);
                time=napPeak;scene.Tick();
                Expect(scene.VisibleOctopusArms(time)==1 &&
                    scene.OctopusGripperSizeAt(sleeping.NapArm,time,true)>LargeGripper,
                    "dozing draws exactly one loose, large gripper");
                SaveOctopusFrame(scene,folder,"eight-nap",size);
            }
            time=napPeak;scene.Tick();
            scene.Key(0x1e,true);scene.Tick();
            var awake=scene.OctopusIdleAt(time,true);
            Expect(awake.Sleep==0 && awake.Yawn==0 && awake.Blink<.2,
                "a new key wakes the drowsy eyes immediately");
            time+=175;scene.Tick();
            var settled=scene.OctopusIdleAt(time,true);
            Expect(settled.Nap==0 && Math.Abs(settled.Roll)<.01,"the drooped pose settles into typing");
            OctopusContactArm(scene,8,0x1e,"typing after the nap");
            scene.Key(0x1e,false);
        }

        static void CheckOctopusMixedReach(PetScene scene,string folder,Size size,int armCount,ref long time){
            scene.Reset();
            for(int i=0;i<armCount-2;i++){
                scene.Key(0x1e,true);
                time+=150;scene.Tick();
                scene.Key(0x1e,false);
                time+=140;scene.Tick();
            }

            var chord=new[]{0x1d,0x38,0x1f,0x21};
            foreach(int key in chord)scene.Key(key,true);
            scene.MouseAt(.23,.29);scene.MouseAt(.84,.75);scene.Buttons(1);scene.Tick();
            for(int frame=0;frame<24;frame++){time+=16;scene.Tick();}
            ExpectOctopusTips(scene,armCount,chord,"Ctrl, Alt, S and F with the mouse in use");
            Expect(scene.OctopusContacts==chord.Length && scene.ButtonLit(0),
                "only the four pressed keys contact while the mouse is held");
            int visible=scene.VisibleOctopusArms(time);
            Expect(visible==armCount,"keyboard and mouse claws keep the rest ready after settling: "+visible);
            bool animate=SystemParameters.ClientAreaAnimation;
            for(int arm=0;arm<armCount;arm++){
                Point tip;
                bool atKey=scene.OctopusTip(arm,out tip) && chord.Any(key=>tip==scene.KeyContactPoint(key));
                double gripper=scene.OctopusGripperSizeAt(arm,time,animate);
                if(arm==scene.OctopusMouseArm || atKey)
                    Expect(Math.Abs(gripper-WorkGripper)<.001,"only claws working at the mouse and keys stay compact");
                else
                    Expect(gripper>LargeGripper,"free claws stay visibly larger while others work");
            }
            if(animate){
                int yielding=0;
                for(int arm=0;arm<armCount;arm++)
                    if(scene.OctopusTuckAmountAt(arm,time,true)>.25)yielding++;
                Expect(yielding>=1 && yielding<=2,"only the nearest idle claws raise out of the active lanes");
            }
            SaveOctopusFrame(scene,folder,"eight-typing-and-mouse",size);
            scene.Reset();
        }

        static void CheckOctopusLongReach(PetScene scene,string folder,int armCount,ref long time){
            scene.Reset();
            var head=scene.OctopusHeadInScene;
            Point rootBefore=scene.OctopusSocketAt(0,time,false);
            Point leftKey=scene.KeyContactPoint(0x1d);
            scene.SetOctopusDragging(true);
            scene.MoveOctopusHead(new Point(head.Left+head.Width/2+110,head.Top+head.Height/2-470));
            scene.SetOctopusDragging(false);
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));
            Point rootAfter=scene.OctopusSocketAt(0,time,false);
            Expect(rootAfter.X-rootBefore.X>95 && rootBefore.Y-rootAfter.Y>450 &&
                scene.KeyContactPoint(0x1d)==leftKey,"diagonal drag moves the shoulders and preserves the actual key targets");

            var keys=new[]{0x1d,0x1f,0x25,0x138};
            foreach(int key in keys)scene.Key(key,true);
            time+=150;scene.Tick();
            Expect(scene.OctopusContacts==keys.Length,"four claws contact distinct keys after a long diagonal drag");
            ExpectOctopusTips(scene,armCount,keys,"the long diagonal reach");
            SaveOctopusFrame(scene,folder,"eight-long-chord",size);
            scene.Reset();

            byte[] beforeMouse=BoardPixels(scene,size);
            scene.MouseAt(.31,.68);scene.MouseAt(.71,.32);scene.Buttons(1);scene.Tick();
            time+=220;scene.Tick();
            Expect(scene.ButtonLit(0) && scene.VisibleOctopusArms(time)==1 &&
                beforeMouse.SequenceEqual(BoardPixels(scene,size)),
                "a long mouse reach from the dragged head leaves the complete board clear");
            SaveOctopusFrame(scene,folder,"eight-long-mouse",size);
            scene.Reset();
        }

        static void CheckMouseRoutes(){
            var keyboard=new Rect(8,338,498,113);
            var contact=new Point(577,411);
            var rightShoulder=new Point(510,145);
            var direct=OctopusArt.MouseArmPath(rightShoulder,contact,Rect.Empty,1);
            var withKeyboard=OctopusArt.MouseArmPath(rightShoulder,contact,keyboard,1);
            Expect(withKeyboard.SequenceEqual(direct) &&
                withKeyboard.First()==rightShoulder && withKeyboard.Last()==contact,
                "shoulder to the upper right follows its free curve with no keyboard waypoint");

            foreach(Point shoulder in new[]{new Point(220,290),new Point(-25,410)}){
                var unblocked=OctopusArt.MouseArmPath(shoulder,contact,Rect.Empty,1);
                Expect(unblocked.Any(point=>keyboard.Contains(point)),
                    "the unobstructed curve would cross the keyboard at "+shoulder);
                var routed=OctopusArt.MouseArmPath(shoulder,contact,keyboard,1);
                var guard=keyboard;
                guard.Inflate(4,4);
                Expect(routed.First()==shoulder && routed.Last()==contact &&
                    routed.All(point=>!guard.Contains(point)),
                    "shoulder at "+shoulder+" avoids the keys with room for the sleeve");
            }
        }

        static void CheckOctopusDirectMouse(string folder){
            long time=0;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Width=480,Character=Preferences.Octopus});
            var head=scene.OctopusHeadInScene;
            scene.SetOctopusDragging(true);
            scene.MoveOctopusHead(new Point(head.Left+head.Width/2+115,head.Top+head.Height/2-100));
            scene.SetOctopusDragging(false);
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));
            var board=BoardPixels(scene,size);

            scene.MouseAt(.31,.68);scene.MouseAt(.71,.32);scene.Buttons(1);scene.Tick();
            time+=220;scene.Tick();
            var socket=scene.OctopusSocketAt(1,time,SystemParameters.ClientAreaAnimation);
            Point left,contact;
            scene.VisibleFingertips(out left,out contact);
            var route=OctopusArt.MouseArmPath(socket,contact,scene.BoardBounds,1);
            Expect(route.SequenceEqual(OctopusArt.MouseArmPath(socket,contact,Rect.Empty,1)) &&
                scene.ButtonLit(0) && board.SequenceEqual(BoardPixels(scene,size)),
                "the dragged desktop skin reaches the mouse directly and leaves the keyboard pixels clear");
            scene.Key(0x38,true);
            time+=140;scene.Tick();
            Expect(scene.Lit(0x38) && scene.ButtonLit(0),"keyboard and mouse contacts remain independent");
            SaveOctopusFrame(scene,folder,"eight-mouse-direct-right",size);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WindowRectangle {
            internal int Left,Top,Right,Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WindowPlacement {
            internal IntPtr Window,After;
            internal int X,Y,Width,Height;
            internal uint Flags;
        }

        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window,out WindowRectangle rectangle);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowStyle(IntPtr window,int index);

        static Rect ReadNativeWindowBounds(IntPtr handle){
            WindowRectangle rectangle;
            Expect(GetWindowRect(handle,out rectangle),"read the native drag window rectangle");
            return new Rect(new Point(rectangle.Left,rectangle.Top),new Point(rectangle.Right,rectangle.Bottom));
        }

        static void ProcessDragFrame(PetWindow window){
            window.UpdateLayout();
            window.Dispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>{}));
        }

        static void CheckHeadDrag(PetWindow window){
            var scene=(PetScene)((Viewbox)window.Content).Child;
            ProcessDragFrame(window);
            IntPtr keyboardHandle=new WindowInteropHelper(window).Handle;
            var source=HwndSource.FromHwnd(keyboardHandle);
            Rect startupWindow=ReadNativeWindowBounds(keyboardHandle);
            Point startupCentre=HeadScreenCenter(scene);
            var work=System.Windows.Forms.Screen.FromHandle(keyboardHandle).WorkingArea;
            // Run free movement from the monitor interior so the taskbar and snap zones cannot affect it.
            int testLeft=(int)Math.Round(startupWindow.Left+work.Left+work.Width*.57-startupCentre.X);
            int testTop=(int)Math.Round(startupWindow.Top+work.Top+work.Height*.55-startupCentre.Y);
            Expect(OctopusDragPreview.PlaceWindow(keyboardHandle,testLeft,testTop,
                (int)startupWindow.Width,(int)startupWindow.Height),"position the drag fixture inside one work area");
            ProcessDragFrame(window);

            Rect keyboardWindow=ReadNativeWindowBounds(keyboardHandle);
            Point keyboardAnchor=scene.PointToScreen(scene.KeyboardAnchorInScene);
            Rect board=scene.RenderedBoardBounds;
            Point centre=HeadScreenCenter(scene);
            var dpi=source.CompositionTarget.TransformToDevice;
            Rect head=scene.OctopusHeadInScene;
            Vector radius=(scene.PointToScreen(head.BottomRight)-scene.PointToScreen(head.TopLeft))*.5;
            double leftTravel=Math.Min(340,centre.X-work.Left-radius.X-26*dpi.M11);
            double upTravel=Math.Min(260,centre.Y-work.Top-radius.Y-34*dpi.M22);
            Expect(leftTravel>35 && upTravel>35,"the drag fixture has room to move up and left without snapping");

            int geometryMessages=0;
            HwndSourceHook monitor=delegate(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
                const int move=0x0003,size=0x0005,positionChanging=0x0046,positionChanged=0x0047;
                const uint sameSizeAndPosition=0x0001|0x0002;
                if(message==move || message==size)geometryMessages++;
                if((message==positionChanging || message==positionChanged) && lParam!=IntPtr.Zero){
                    var placement=(WindowPlacement)Marshal.PtrToStructure(lParam,typeof(WindowPlacement));
                    if((placement.Flags&sameSizeAndPosition)!=sameSizeAndPosition)geometryMessages++;
                }
                return IntPtr.Zero;
            };

            IntPtr preview=IntPtr.Zero;
            Point drop=centre;
            Point grab=centre+new Vector(-11,8);
            source.AddHook(monitor);
            try{
                window.StartHeadDrag(grab);
                preview=window.HeadDragPreviewHandle;
                Expect(preview!=IntPtr.Zero && preview!=keyboardHandle && IsWindow(preview),
                    "holding the head creates a separate native preview window");
                Rect previewBounds=ReadNativeWindowBounds(preview);
                const int extendedStyle=-20, passInputWithoutActivating=0x08000020;
                var artwork=HwndSource.FromHwnd(preview).RootVisual;
                Expect((GetWindowStyle(preview,extendedStyle)&passInputWithoutActivating)==passInputWithoutActivating &&
                    !VisualTreeHelper.GetContentBounds(artwork).IsEmpty,
                    "the preview draws the head and leaves mouse input and focus with its owner");
                Point frozenCentre=HeadScreenCenter(scene);
                Expect((WindowCentre(previewBounds)-frozenCentre).Length<1.1,
                    "the native preview appears exactly on the head when grabbed");
                Expect(previewBounds.Width<keyboardWindow.Width && previewBounds.Height<keyboardWindow.Height,
                    "the preview is head-sized and never covers the keyboard viewport");

                Rect frozenHead=scene.OctopusHeadInScene;
                Point headStart=scene.PointToScreen(frozenHead.TopLeft);
                Point headEnd=scene.PointToScreen(frozenHead.BottomRight);
                Point dragCentre=headStart+(headEnd-headStart)*.5;
                var directions=new[]{new Vector(-leftTravel,0),new Vector(0,-upTravel),new Vector(-leftTravel,-upTravel)};
                var waypoints=new List<Vector>{new Vector()};
                foreach(Vector direction in directions){
                    for(int step=1;step<=8;step++)waypoints.Add(direction*(step/8.0));
                    waypoints.Add(direction);
                    for(int step=7;step>=0;step--)waypoints.Add(direction*(step/8.0));
                }
                waypoints.Add(directions[2]*.82);
                foreach(Vector direction in waypoints){
                    window.DragHeadTo(grab+direction);
                    ProcessDragFrame(window);
                    Rect moved=ReadNativeWindowBounds(preview);
                    drop=WindowCentre(moved);
                    Point expected=dragCentre+direction;
                    Expect((drop-expected).Length<.72 && moved.Size==previewBounds.Size,
                        "the held head follows each left, up and diagonal pointer step at constant native size"+
                        ": expected centre "+expected+", native centre "+drop+
                        ", expected size "+previewBounds.Size+", native size "+moved.Size+", work area "+work);
                    Expect(ReadNativeWindowBounds(keyboardHandle)==keyboardWindow && scene.RenderedBoardBounds==board &&
                        scene.PointToScreen(scene.KeyboardAnchorInScene)==keyboardAnchor && geometryMessages==0,
                        "the keyboard window never moves or resizes during a held drag, even between layout frames");
                }
            }finally{
                source.RemoveHook(monitor);
                window.FinishHeadDrag();
                ProcessDragFrame(window);
            }

            Expect(window.HeadDragPreviewHandle==IntPtr.Zero && !IsWindow(preview),
                "releasing the drag disposes the temporary head window");
            Expect((HeadScreenCenter(scene)-drop).Length<1.6 &&
                (scene.PointToScreen(scene.KeyboardAnchorInScene)-keyboardAnchor).Length<.5,
                "release places the real head at the preview and preserves the keyboard pixel anchor");
        }

        static Point WindowCentre(Rect rectangle){
            return new Point(rectangle.Left+rectangle.Width/2,rectangle.Top+rectangle.Height/2);
        }

        static Point HeadScreenCenter(PetScene scene){
            Rect head=scene.OctopusHeadInScene;
            return scene.PointToScreen(new Point(head.Left+head.Width/2,head.Top+head.Height/2));
        }

        static void CheckHeldModifiers(string folder,string skin){
            long time=100;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Width=480,Character=skin});
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));
            IntPtr packet=Marshal.AllocHGlobal(64);
            try{
                Action<int,bool> raw=(id,held)=>SendKeyboardPacket(packet,id&0xff,
                    ((id&0x100)!=0?2:0)|(held?0:1),(id&0xff)==0x1d?0x11:0x12,scene);
                foreach(var pair in new[]{new[]{0x1d,0x38},new[]{0x11d,0x138}}){
                    scene.Reset();
                    raw(pair[0],true);time+=80;raw(pair[1],true);
                    time+=850;scene.Tick();
                    Expect(pair.All(scene.KeycapLit) && pair.All(key=>scene.FloatingKeyVisible(key,time)),
                        skin+" keeps both physical Ctrl and Alt keycaps lit and floating while held");
                    if(pair[0]==0x1d)SaveOctopusFrame(scene,folder,skin==Preferences.Octopus?"octopus-ctrl-alt":"toolbox-ctrl-alt",size);
                    raw(pair[0],false);time+=210;scene.Tick();
                    Expect(!scene.KeycapLit(pair[0]) && !scene.FloatingKeyVisible(pair[0],time) &&
                        scene.KeycapLit(pair[1]) && scene.FloatingKeyVisible(pair[1],time),skin+" releases just one modifier");
                    raw(pair[1],false);
                }
            }finally{Marshal.FreeHGlobal(packet);}
        }

        static void SendKeyboardPacket(IntPtr packet,int scan,int flags,int virtualKey,PetScene scene){
            int header=8+2*IntPtr.Size;
            Marshal.WriteInt32(packet,1);
            Marshal.WriteInt16(packet,header,(short)scan);
            Marshal.WriteInt16(packet,header+2,(short)flags);
            Marshal.WriteInt16(packet,header+6,(short)virtualKey);
            DeviceInput.Decode(packet,header,scene);
        }

        static void CheckControlAltRecovery(string folder,string skin){
            long time=100;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Width=480,Character=skin});
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));
            var scans=ControlAltRecovery.ScanIds;
            IntPtr packet=Marshal.AllocHGlobal(64);
            try{
                for(int control=0;control<2;control++){
                    for(int alt=2;alt<4;alt++){
                        var chord=(ControlAltKeys)((1<<control)|(1<<alt));
                        CheckMissingModifier(scene,packet,control,alt,chord,ref time);
                        CheckMissingModifier(scene,packet,alt,control,chord,ref time);
                    }
                }
                scene.Reset();
                SendKeyboardPacket(packet,0,0,0x11,scene);
                var leftPair=ControlAltKeys.LeftControl|ControlAltKeys.LeftAlt;
                scene.SyncControlAlt(leftPair);
                scene.SyncControlAlt(leftPair);
                time+=150;scene.Tick();
                SaveOctopusFrame(scene,folder,scene.HasOctopus?"octopus-recovered-ctrl-alt":"toolbox-recovered-ctrl-alt",size);
                int count=scene.FloatingKeyCount;
                SendKeyboardPacket(packet,0,0,0x12,scene);
                scene.SyncControlAlt(ControlAltKeys.None);
                scene.SyncControlAlt(ControlAltKeys.None);
                Expect(scene.KeycapLit(scans[0]) && scene.KeycapLit(scans[2]) && scene.FloatingKeyCount==count,
                    skin+" accepts a late real down without duplicating its floating cap or dropping physical keys");
                SendKeyboardPacket(packet,0,1,0x12,scene);
                scene.SyncControlAlt(leftPair);
                Expect(!scene.KeycapLit(scans[2]),skin+" does not restore Alt from a single stale sample after its release");

                scene.Reset();
                SendKeyboardPacket(packet,ControlAltRecovery.AltGrControlScan,0,0x11,scene);
                SendKeyboardPacket(packet,0x38,2,0x12,scene);
                var altGr=ControlAltKeys.LeftControl|ControlAltKeys.RightAlt;
                scene.SyncControlAlt(altGr);
                scene.SyncControlAlt(altGr);
                Expect(!scene.KeycapLit(scans[0]) && scene.KeycapLit(scans[3]),
                    skin+" suppresses a reported AltGr shadow Control");
                SendKeyboardPacket(packet,0x1d,0,0x11,scene);
                Expect(scene.KeycapLit(scans[0]) && scene.KeycapLit(scans[3]),
                    skin+" still lights physical Left Control held with Right Alt");

                foreach(var pair in new[]{new[]{0,0x2c},new[]{2,0x2c},new[]{2,0x39}}){
                    scene.Reset();
                    SendKeyboardPacket(packet,scans[pair[0]],0,0xa2+pair[0],scene);
                    SendKeyboardPacket(packet,pair[1],0,pair[1]==0x2c?0x5a:0x20,scene);
                    scene.SyncControlAlt((ControlAltKeys)(1<<pair[0]));
                    scene.SyncControlAlt((ControlAltKeys)(1<<pair[0]));
                    for(int frame=0;frame<10;frame++){time+=16;scene.Tick();}
                    Expect(scene.KeycapLit(scans[pair[0]]) && scene.KeycapLit(pair[1]) &&
                        scene.FloatingKeyVisible(scans[pair[0]],time) && scene.FloatingKeyVisible(pair[1],time),
                        skin+" keeps Ctrl+Z, Alt+Z and Alt+Space lit with two floating caps");
                }
            }finally{Marshal.FreeHGlobal(packet);}
        }

        static void CheckMissingModifier(PetScene scene,IntPtr packet,int reported,int missing,ControlAltKeys chord,ref long time){
            var scans=ControlAltRecovery.ScanIds;
            scene.Reset();
            SendKeyboardPacket(packet,0,0,0xa2+reported,scene);
            scene.SyncControlAlt(chord);
            Expect(scene.KeycapLit(scans[reported]) && !scene.KeycapLit(scans[missing]),
                "a side-specific key with no scan lights immediately and a single snapshot does not restore its partner");
            scene.SyncControlAlt(chord);
            time+=850;scene.Tick();
            Expect(scene.KeycapLit(scans[reported]) && scene.KeycapLit(scans[missing]) &&
                scene.FloatingKeyVisible(scans[reported],time) && scene.FloatingKeyVisible(scans[missing],time),
                "both Ctrl and Alt stay lit and floating after recovering a missing down");
            var stillHeld=(ControlAltKeys)(1<<reported);
            scene.SyncControlAlt(stillHeld);
            scene.SyncControlAlt(stillHeld);
            time+=210;scene.Tick();
            Expect(scene.KeycapLit(scans[reported]) && scene.FloatingKeyVisible(scans[reported],time) &&
                !scene.KeycapLit(scans[missing]) && !scene.FloatingKeyVisible(scans[missing],time),
                "only the released recovered key goes dark and its floating cap fades");
        }

        static void CheckOrdinaryChord(string folder,string skin){
            long time=100;
            var scene=new PetScene(()=>time);
            scene.Configure(new Preferences{Width=480,Character=skin});
            var size=new Size(scene.Width,scene.Height);
            scene.Measure(size);scene.Arrange(new Rect(size));
            const int first=0x1e,second=0x1f;
            int header=8+2*IntPtr.Size;
            IntPtr packet=Marshal.AllocHGlobal(64);
            try{
                Marshal.WriteInt32(packet,1);
                Action<int,bool> key=(id,held)=>{
                    Marshal.WriteInt16(packet,header,(short)id);
                    Marshal.WriteInt16(packet,header+2,(short)(held?0:1));
                    Marshal.WriteInt16(packet,header+6,(short)(id==first?0x41:0x53));
                    DeviceInput.Decode(packet,header,scene);
                };
                key(first,true);
                key(second,true);
                Expect(scene.KeycapLit(first) && scene.KeycapLit(second),
                    skin+" both physical keys light on the first chord without re-pressing");
                time+=790;scene.Tick();
                Expect(scene.KeycapLit(first) && scene.KeycapLit(second),skin+" keeps both keys lit while held");
                if(scene.HasOctopus)Expect(scene.VisibleOctopusArms(time)==2,"two-key chord uses just its two claws");
                SaveOctopusFrame(scene,folder,skin==Preferences.Octopus?"eight-two-ordinary-keys":"toolbox-two-ordinary-keys",size);
                key(first,false);
                Expect(!scene.KeycapLit(first) && scene.KeycapLit(second),skin+" clears only the released key");
                key(second,false);
                Expect(!scene.KeycapLit(second),skin+" clears the other key on its own release");
                scene.Reset();
                key(first,true);time+=95;scene.Tick();
                key(second,true);
                Expect(scene.KeycapLit(first) && scene.KeycapLit(second),
                    skin+" adding another key to an existing hold lights it immediately");
                key(first,false);key(second,false);
            }finally{Marshal.FreeHGlobal(packet);}
        }

        static void CheckOctopusMounts(int arms){
            if(arms!=8)return;
            var art=new OctopusArt(arms);
            var center=new Point();
            var rolledCenter=new Point(65,98);
            const double width=141, roll=-13.5;
            var tilt=new RotateTransform(roll,rolledCenter.X,rolledCenter.Y);
            for(int arm=0;arm<arms;arm++){
                Point socket=art.Socket(rolledCenter,width,0,arm);
                Point rolledSocket=art.Socket(rolledCenter,width,0,arm,roll);
                Expect((rolledSocket-tilt.Transform(socket)).Length<.001,
                    "each shoulder rotates around the same center as the drooped shell");
                Expect(art.Front(0,arm)==(arm>=4) && art.Front(Math.PI,arm)==(arm<4),
                    "four separate shoulders belong to each hemisphere and turn with the shell");
                Point front=art.Socket(center,width,0,arm);
                Point back=art.Socket(center,width,Math.PI,arm);
                Expect(Math.Abs(front.X+back.X)<.001 && Math.Abs(front.Y-back.Y)<.001,
                    "the same socket follows the shell across a half turn");
                Expect((front-center).Length<width*.492 && (back-center).Length<width*.492,
                    "the projected socket stays inset in the shell");
            }
            Expect(art.Socket(center,width,0,0).Y+10<art.Socket(center,width,0,4).Y &&
                art.Socket(center,width,0,2).Y+5<art.Socket(center,width,0,6).Y,
                "the rear shoulders sit higher than their front counterparts");
        }

        static byte[] BoardPixels(PetScene scene,Size size){
            scene.UpdateLayout();
            var image=new RenderTargetBitmap((int)Math.Ceiling(2*size.Width),(int)Math.Ceiling(2*size.Height),192,192,PixelFormats.Pbgra32);
            image.Render(scene);
            var board=scene.RenderedBoardBounds;
            int x=(int)Math.Ceiling(board.Left*2),y=(int)Math.Ceiling(board.Top*2);
            int right=Math.Min(image.PixelWidth,(int)Math.Floor(board.Right*2));
            int bottom=Math.Min(image.PixelHeight,(int)Math.Floor(board.Bottom*2));
            var area=new Int32Rect(x,y,right-x,bottom-y);
            int stride=area.Width*4;
            var pixels=new byte[stride*area.Height];
            image.CopyPixels(area,pixels,stride,0);
            return pixels;
        }

        static void SaveOctopusFrame(PetScene scene,string folder,string file,Size size){
            scene.UpdateLayout();
            var image=new RenderTargetBitmap((int)Math.Ceiling(2*size.Width),(int)Math.Ceiling(2*size.Height),192,192,PixelFormats.Pbgra32);
            image.Render(scene);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            using(var output=File.Create(Path.Combine(folder,file+".png")))png.Save(output);
        }
        static void CheckWheelPackets(IntPtr packet,int header){
            long time=1000;
            var scene=new PetScene(()=>time);
            Marshal.WriteInt32(packet,0);
            Action<short,short> send=(flags,delta)=>{
                Marshal.WriteInt16(packet,header+4,flags);
                Marshal.WriteInt16(packet,header+6,delta);
                DeviceInput.Decode(packet,header,scene);
            };
            send(0x400,30);send(0x400,30);
            Expect(scene.WheelPhase==.5 && scene.WheelMotion(time).Y>0,"high-resolution wheel accumulates");
            time+=500;
            Expect(scene.WheelMotion(time)==new Vector(),"wheel settles after scrolling");
            send(0x401,-120);
            Expect(scene.WheelPhase==-.5 && scene.WheelMotion(time).Y<0 && scene.ButtonLit(0),
                "reverse notch and simultaneous left press");
            send(0x400,120);
            Expect(scene.WheelMotion(time).Y>0,"rapid wheel reversal uses new direction");
            scene.Reset();send(0x800,-120);
            Expect(scene.WheelMotion(time).X<0 && scene.WheelMotion(time).Y==0 && scene.WheelPhase==0,
                "horizontal wheel tilts left without vertical spin");
            time+=500;send(0x800,120);
            Expect(scene.WheelMotion(time).X>0,"horizontal wheel tilts right");
            scene.Reset();send(1,120);send(0x400,0);
            Expect(scene.WheelMotion(time)==new Vector() && scene.WheelPhase==0,
                "reset, ordinary buttons and zero delta leave wheel at rest");
        }
        static double ClaspLuminance(Character box,Expression pose,Int32Rect region){
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen()){
                var placement=Matrix.Identity;placement.Translate(-region.X,-region.Y);
                box.Draw(dc,placement,pose);
            }
            var bitmap=new RenderTargetBitmap(region.Width,region.Height,96,96,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var pixels=new byte[region.Width*region.Height*4];
            bitmap.CopyPixels(pixels,region.Width*4,0);
            double total=0;
            for(int i=0;i<pixels.Length;i+=4)
                total+=.299*pixels[i+2]+.587*pixels[i+1]+.114*pixels[i];
            return total/(region.Width*region.Height);
        }
        static void CheckClaspShadow(){
            var box=new Character(PetScene.Asset("body"));
            var fixedShoulder=new Int32Rect(272,288,6,18);
            var recess=new Int32Rect(296,300,65,9);
            var panel=new Int32Rect(275,331,18,12);
            var rest=new Expression();
            double seated=ClaspLuminance(box,rest,fixedShoulder);
            double open=ClaspLuminance(box,new Expression{Lid=1,Latch=1,Handle=.32},fixedShoulder);
            Expect(open-seated>15,"the wide clasp shadow moves down with its lid");
            double first=ClaspLuminance(box,new Expression{Latch=1},recess),previous=first;
            for(int step=0;step<=20;step++){
                var pose=new Expression{Latch=1-step/20.0};
                Expect(Math.Abs(ClaspLuminance(box,pose,fixedShoulder)-seated)<2,
                    "the seated wide plate keeps its own contact shadow");
                double shade=ClaspLuminance(box,pose,recess);
                Expect(shade<=previous+1 && Math.Abs(shade-previous)<3.8,
                    "the narrow hinge recess closes continuously");
                previous=shade;
            }
            Expect(first-previous>9,"the tongue tightens its own orange recess");
            foreach(var area in new[]{fixedShoulder,recess,panel,new Int32Rect(280,377,94,29)}){
                double close=ClaspLuminance(box,new Expression{Latch=.001},area);
                Expect(Math.Abs(close-ClaspLuminance(box,rest,area))<.7,"near-contact matches the static artwork");
            }
        }
        static void CheckGaze(){
            foreach(var skin in Preferences.Characters){
                long time=1000;
                var scene=new PetScene(()=>time);
                scene.Configure(new Preferences{Character=skin});
                scene.MouseAt(.5,.3);scene.MouseAt(.7,.4);
                Expect(scene.GazeTarget(time).X>0,"mouse alone");
                scene.Key(0x1e,true);
                var key=scene.GazeTarget(time);
                Expect(key.X<0 && key.Y>0,"new key takes priority over moving mouse");
                time+=1000;scene.MouseAt(.1,.8);scene.Buttons(1);scene.ScrollWheel(120,false);
                Expect(scene.GazeTarget(time)==key,"held key wins over motion, click and wheel");
                scene.Key(0x1f,true);
                var second=scene.GazeTarget(time);
                Expect(second!=key,"follow newest chord key");
                scene.Key(0x1f,false);
                Expect(scene.GazeTarget(time)==key,"follow remaining held key");
                scene.Key(0x1e,false);time+=200;scene.MouseAt(.8,.2);
                var paused=scene.GazeTarget(time);
                Expect(scene.HasOctopus?paused.X<0 && paused.Y>0:paused==key,
                    "typing pauses keep keyboard priority");
                time+=300;
                Expect(scene.GazeTarget(time).X>0,"ongoing drag takes over after typing stops");
                scene.Buttons(2);scene.Key(0x1e,true);scene.MouseAt(.9,.2);scene.Key(0x1e,false);
                time+=500;
                Expect(scene.GazeTarget(time)==(scene.HasOctopus?new Vector():key),
                    "do not replay old mouse motion after typing");
                scene.MouseAt(.6,.2);
                Expect(scene.GazeTarget(time).X>0,"fresh mouse movement takes over");
                scene.Reset();scene.MouseAt(.1,.2);scene.MouseAt(.2,.3);
                Expect(scene.GazeTarget(time).X>0,"movement alone draws eyes to mouse");
            }
        }
        static void CheckTemplateProportions(){
            var scene=new PetScene();
            foreach(string skin in Preferences.Characters){
                var prefs=new Preferences{Character=skin,Width=480};
                scene.Configure(prefs);
                double fullHeight=scene.Height;
                double fullWidth=prefs.OriginalBoardWidth;
                foreach(string name in new[]{"Keychron V5 ANSI 旋钮","96 ANSI","60 ANSI"}){
                    prefs.Layout=name;scene.Configure(prefs);
                    double ratio=prefs.OriginalBoardWidth/fullWidth;
                    Expect(ratio<1 && scene.Height<fullHeight,"compact template shrinks pet");
                    double screenWidth=scene.BoardBounds.Width*ratio*prefs.Width/PetScene.SceneWidth;
                    Expect(Math.Abs(screenWidth-prefs.DisplayedBoardWidth)<1,"linked scaling preserves keyboard width");
                }
                prefs.Independent=true;prefs.KeyboardWidth=225;
                scene.Configure(prefs);double compactHeight=scene.Height;
                prefs.Layout="Gerson 108";scene.Configure(prefs);
                Expect(Math.Abs(compactHeight-scene.Height)<4,"manual sizes stay independent of template");
            }
        }
        static void CheckPresetReach(){
            long time=1000;
            var scene=new PetScene(()=>time);
            foreach(string skin in Preferences.Characters){
                foreach(string layout in new[]{"Gerson 108","Keychron V5 ANSI 旋钮","60 ANSI"}){
                    var prefs=new Preferences{Character=skin,Layout=layout};
                    var original=Rect.Empty;Point expectedMouse=new Point(),expectedKey=new Point(),right;
                    foreach(int width in new[]{180,268,480}){
                        prefs.Width=width;scene.Configure(prefs);scene.Reset();
                        scene.MouseAt(1,1);scene.Buttons(1);scene.Key(0x1e,true);
                        Point key;
                        if(Preferences.OctopusArms(skin)>0){
                            scene.Tick();time+=100;scene.Tick();
                            int workingArm=OctopusContactArm(scene,Preferences.OctopusArms(skin),0x1e,
                                skin+" at each preset size");
                            scene.OctopusTip(workingArm,out key);
                        }else scene.HandTargets(time+100,out key,out right);
                        if(original.IsEmpty){original=scene.BoardBounds;expectedMouse=scene.MouseCenter;expectedKey=key;}
                        Expect(scene.BoardBounds==original && scene.MouseCenter==expectedMouse && key==expectedKey,"consistent work areas at all preset sizes");
                        Expect(original.Contains(key) && scene.MouseCenter.X-22>original.Right,"separate keyboard and mouse targets");
                    }
                }
            }
        }
        static void CheckNumpadArm(){
            var scene=new PetScene(()=>1000);
            foreach(string layout in new[]{"Gerson 108","Keychron V5 ANSI 旋钮"}){
                scene.Configure(new Preferences{Layout=layout,Width=480});
                scene.Reset();scene.MouseAt(1,.6);scene.Buttons(4);
                Point rest,mouse;
                scene.HandTargets(1000,out rest,out mouse);
                foreach(int key in new[]{0x47,0x4c,0x4f,0x53,0x11c}){
                    scene.Key(key,true);Point tip,right;
                    scene.HandTargets(1000,out tip,out right);
                    Expect(tip!=rest && scene.BoardBounds.Contains(tip) && right==mouse,"numpad targets while holding mouse");
                    var socket=new Point(rest.X+25,127);var wrist=new Point(tip.X,tip.Y-28);
                    Point c1,c2;PetScene.ArmControls(socket,wrist,-1,out c1,out c2);
                    Vector previous=c1-socket;
                    for(int i=1;i<=40;i++){
                        double t=i/40.0,u=1-t;
                        Vector tangent=(c1-socket)*(u*u)+(c2-c1)*(2*u*t)+(wrist-c2)*(t*t);
                        Expect(tangent.Length>1 && Math.Abs(Vector.AngleBetween(previous,tangent))<18,"smooth bend throughout numpad reach");
                        previous=tangent;
                    }
                    scene.Key(key,false);
                }
            }
        }
        static void CheckUpperRowReach(){
            var scene=new PetScene(()=>1000);
            foreach(string layout in new[]{"Gerson 108","Keychron V5 ANSI 旋钮"}){
                var prefs=new Preferences{Width=480,Layout=layout};
                scene.Configure(prefs);scene.Reset();scene.MouseAt(1,.3);scene.Buttons(4);
                Point rest,mouse;scene.HandTargets(1000,out rest,out mouse);
                foreach(var cap in prefs.Template.Caps.Where(k=>k.Id>0 && k.Rect.Top<232 && k.Rect.Left>240)){
                    scene.Key(cap.Id,true);Point tip,right;scene.HandTargets(1000,out tip,out right);
                    double weight=scene.UpperReach(tip);
                    Expect(weight>0 && right==mouse && scene.BoardBounds.Contains(tip),"upper-right workspace");
                    var socket=new Point(rest.X+25,127);
                    var palm=PetScene.KeyboardPalm(tip,socket,weight);
                    Expect((palm.Transform(tip)-tip).Length<.001,"rotated finger stays on key");
                    var axis=palm.Transform(new Vector(0,1));
                    var wrist=palm.Transform(new Point(tip.X,tip.Y-28));
                    Point shoulder,forearm;PetScene.ArmControls(socket,wrist,-1,out shoulder,out forearm,weight,axis);
                    if(weight>.999)Expect(Math.Abs(Vector.AngleBetween(wrist-forearm,axis))<.01,"wrist follows forearm");
                    scene.Key(cap.Id,false);
                }
            }
        }
        static void CheckWheelStroke(){
            foreach(int direction in new[]{1,-1}){
                var wheel=new MouseWheel();var grip=new MouseGrip();var center=new Point(220,200);
                wheel.Input(direction*120,false,1000);
                var start=grip.At(center,1085,true,1,wheel.Finger(1085));
                Expect(direction*(start.Tip.Y-start.Button(2).Y)>3,"finger lands on correct wheel edge");
                var previous=start;
                for(long t=1105;t<1230;t+=20){
                    wheel.Input(direction*15,false,t);
                    var finger=grip.At(center,t,true,1,wheel.Finger(t));
                    Expect(direction*(previous.Tip.Y-finger.Tip.Y)>0,"finger sweeps monotonically despite repeated events");
                    previous=finger;
                }
                var finish=grip.At(center,1230,true,1,wheel.Finger(1230));
                Expect(direction*(start.Tip.Y-finish.Tip.Y)>7,"tip travels across wheel surface");
                var returned=wheel.Finger(1280);
                Expect(returned.Offset.Y<0 && returned.Turns==wheel.Finger(1230).Turns,"lift clear without spinning backwards");
                wheel.Input(-direction*120,false,1280);
                Expect(wheel.Finger(1280).Offset==returned.Offset,"direction changes smoothly in midair");
                var next=grip.At(center,1365,true,1,wheel.Finger(1365));
                Expect(direction*(next.Tip.Y-next.Button(2).Y)<-3,"reverse stroke starts from the other edge");
                grip.Input(1,1280);
                Expect(grip.At(center,1365,true,1,wheel.Finger(1365)).ContactButton==0,"scroll while holding left click");
            }
            var small=new MouseWheel();small.Input(30,false,0);
            Expect(small.Finger(230).Turns==.25,"preserve fractional wheel travel");
        }
        static void CheckMechanicalFingers(){
            var grip=new MouseGrip();
            var wheel=new MouseWheel();
            var center=new Point(300,180);
            foreach(double scale in new[]{.7,1.0,1.65})foreach(int button in new[]{0,1,2}){
                grip.Reset();grip.Input(1<<(2*button),100);
                var mouse=grip.At(center,165,true,scale);
                var hand=MechanicalCharacter.MouseHand(.8,mouse);
                for(int digit=0;digit<3;digit++){
                    Expect((hand.Pad(digit)==mouse.Button(digit))==(digit==button),"selected fingertip matches toolbox button at each size");
                    double reach=(hand.Pad(digit).Y-hand.Wrist.Y)/hand.Scale;
                    Expect(digit==button ? Math.Abs(reach-30)<.001 : reach<24,"resting digits fold under the palm");
                }
                Expect(hand.Pad(0).X<hand.Pad(2).X && hand.Pad(2).X<hand.Pad(1).X,"left wheel right finger order");
            }
            foreach(bool sideways in new[]{false,true})foreach(int direction in new[]{1,-1}){
                grip.Reset();wheel.Reset();grip.Input(5,0);wheel.Input(direction*120,sideways,200);
                var motion=wheel.Finger(285);
                var hand=MechanicalCharacter.MouseHand(-1,grip.At(center,285,true,1,motion));
                Expect(hand.Pad(0)==hand.Mouse.Button(0) && hand.Pad(1)==hand.Mouse.Button(1),"side pads stay on toolbox targets during wheel stroke");
                Expect(hand.Pad(2)==hand.Mouse.Button(2,motion.Offset),"centre pad follows the toolbox wheel track");
                grip.Input(2,300);
                hand=MechanicalCharacter.MouseHand(1,grip.At(center,450,true,1,wheel.Finger(450)));
                Expect(hand.Weight(0)==0 && hand.Pad(0)!=hand.Mouse.Button(0) && hand.Pad(1)==hand.Mouse.Button(1),"one side can lift while the other stays down");
                grip.Input(16,500);wheel.Input(direction*120,sideways,520);
                var held=grip.At(center,605,true,1,wheel.Finger(605));
                Expect(MechanicalCharacter.MouseHand(0,held).Pad(2)==held.Button(2),"held middle button stays centred during scrolling");
            }
        }
        static void CheckMouseGrip(){
            var grip=new MouseGrip();var center=new Point(486,235);
            for(int button=0;button<3;button++){
                grip.Reset();int down=1<<(button*2);
                grip.Input(down,100);var peak=grip.At(center,160,true);
                Expect(peak.Tip==peak.Button(button),"finger lands on its own button");
                var enlarged=grip.At(center,160,true,1.65);
                Expect(Math.Abs(enlarged.Shell.Width-peak.Shell.Width*1.65)<.001 &&
                    (enlarged.Tip-center-(peak.Tip-center)*1.65).Length<.001 &&
                    enlarged.Tip==enlarged.Button(button),"enlarged mouse preserves surface contact");
                if(button<2){
                    // Calibrated contact centres in the 94 x 57 pressed-shell reference.
                    var marked=button==0?new Point(54.5,35.1):new Point(79.3,28.2);
                    var onImage=new Point((peak.Tip.X-peak.Shell.Left)*94/peak.Shell.Width,
                        (peak.Tip.Y-peak.Shell.Top)*57/peak.Shell.Height);
                    Expect((onImage-marked).Length<2,"press aligns with the marked button surface");
                }
                Expect(peak.Hand.Contains(peak.Tip) && peak.Shell.Contains(peak.Tip),"contact inside both sprites");
                if(button==1){
                    var arriving=grip.At(center,145,true);
                    Expect(arriving.Tip.X>arriving.Button(1).X && arriving.Tip.Y<arriving.Button(1).Y,"approach follows the tilted right surface");
                }
                var moving=grip.At(new Point(505,247),230,true);
                Expect(moving.Tip-peak.Tip==new Vector(19,12),"no drift while dragging");
                grip.Input(down<<1,250);
                var release=grip.At(center,280,true);var rest=grip.At(center,350,true);
                Expect(peak.Tip.Y>release.Tip.Y && release.Tip.Y>rest.Tip.Y,"lift smoothly after release");
                Expect(peak.Shell.Bottom==rest.Shell.Bottom && peak.Shell.Top>rest.Shell.Top,"mouse base stays planted");
                grip.Input(down,400);grip.Input(down<<1,401);
                var tap=grip.At(center,460,true);Expect(tap.Tip==tap.Button(button),"quick tap lands between frames");
            }
            grip.Reset();grip.Input(1,0);grip.Input(4,100);grip.Input(8,200);
            var left=grip.At(center,250,true);
            Expect(left.ContactButton==0 && left.Tip==left.Button(0),"releasing right retains held left");
            grip.Reset();grip.Input(1,0);
            var heldLeft=grip.At(center,90,true);
            grip.Input(4,90);
            var transfer=grip.At(center,90,true);
            Expect(heldLeft.Tip==transfer.Tip && heldLeft.Shell==transfer.Shell
                && heldLeft.SecondaryWeight==transfer.SecondaryWeight,"changing fingers has no one-frame jump");
            grip.Input(8,95);
            Expect(grip.At(center,105,true).ContactButton==-1,"no contact ring in transit");
            var quick=grip.At(center,162,true);
            Expect(quick.ContactButton==1 && quick.Tip==quick.Button(1),"short right click lands with left held");
            Expect(grip.At(center,235,true).ContactButton==0,"left resumes after right contact");
            grip.Input(2,240);Expect(grip.At(center,290,true).ContactButton==-1,"no linger on lift");
        }
        // Drive the same clock used by input and drawing. A cap may stay lit while
        // held, but the first orange frame must coincide with a visible fingertip.
        sealed class KeyboardProbe {
            public readonly PetScene Scene;
            public long Now=1000;
            readonly string skin;
            readonly int[] watched;
            readonly bool[] lastLit;
            public readonly HashSet<int> Contacts=new HashSet<int>();

            public KeyboardProbe(string character,params int[] keys){
                skin=character;watched=keys;lastLit=new bool[keys.Length];
                Scene=new PetScene(()=>Now,7);
                Scene.Configure(new Preferences{Character=skin});Scene.Reset();Scene.Tick();
            }
            public void Advance(int milliseconds,int frame=17){
                long end=Now+milliseconds;
                while(Now<end){
                    Now=Math.Min(end,Now+frame);Scene.Tick();Observe();
                }
            }
            public void Key(int code,bool pressed){
                Scene.Key(code,pressed);Observe();
            }
            void Observe(){
                Point left,right;Scene.VisibleFingertips(out left,out right);
                for(int i=0;i<watched.Length;i++){
                    int id=watched[i];bool lit=Scene.Lit(id);
                    if(lit && !lastLit[i]){
                        Point key=Scene.KeyContactPoint(id);
                        Expect(Math.Min((left-key).Length,(right-key).Length)<=2,
                            skin+" key "+id+" lit before fingertip contact");
                        Contacts.Add(id);
                    }
                    lastLit[i]=lit;
                }
            }
        }
        static void CheckKeyboardContact(string skin){
            const int space=0x39,escape=0x01,backspace=0x0e,pause=0x245,control=0x1d;
            var probe=new KeyboardProbe(skin,space,escape,backspace,pause,control);
            var scene=probe.Scene;
            probe.Key(space,true);
            Expect(scene.IsPressed(space) && (!SystemParameters.ClientAreaAnimation || !scene.Lit(space)),
                skin+" space waits for the animated hand");
            probe.Advance(4);probe.Key(space,false);
            Expect(!scene.IsPressed(space),skin+" short tap releases physical state");
            probe.Advance(500);
            Expect(probe.Contacts.Contains(space) && !scene.Lit(space),skin+" short space tap completes then releases");

            probe.Contacts.Clear();probe.Key(space,true);probe.Key(space,false);
            // Reduced motion lands during the input event; the animated reach lands at the next frame.
            Expect(scene.Lit(space)!=SystemParameters.ClientAreaAnimation,skin+" tap starts in the correct motion state");
            probe.Advance(190,190);
            Expect(scene.Lit(space)==SystemParameters.ClientAreaAnimation,skin+" delayed frame reflects the actual contact time");
            probe.Advance(350);
            Expect(probe.Contacts.Contains(space) && !scene.Lit(space),
                skin+" delayed frame still presents a single completed tap");

            probe.Key(backspace,true);probe.Advance(400,30);
            Expect(probe.Contacts.Contains(backspace) && scene.Lit(backspace),skin+" held key completes contact");
            for(int i=0;i<4;i++){
                probe.Key(backspace,true);probe.Advance(60,30);
                Expect(scene.IsPressed(backspace) && scene.Lit(backspace),skin+" auto-repeat keeps a held key down");
            }
            probe.Key(backspace,false);probe.Advance(500);
            Expect(!scene.Lit(backspace),skin+" held key clears after release");

            scene.MouseAt(.2,.4);scene.MouseAt(.8,.5);scene.Buttons(4);scene.ScrollWheel(120,false);
            probe.Contacts.Clear();
            foreach(int id in new[]{escape,backspace,escape,space}){
                probe.Key(id,true);probe.Advance(12);probe.Key(id,false);probe.Advance(5);
            }
            probe.Advance(650,30);
            Point left,right;scene.VisibleFingertips(out left,out right);
            Expect(probe.Contacts.Contains(space) && scene.ButtonLit(1) && right.X>scene.BoardBounds.Right,
                skin+" latest key lands while right hand uses mouse");
            probe.Contacts.Clear();probe.Key(control,true);probe.Key(space,true);
            Expect(scene.IsPressed(control) && scene.IsPressed(space),skin+" physical modifier and space coexist");
            probe.Advance(12);probe.Key(space,false);probe.Advance(350);
            Expect(probe.Contacts.Contains(space) && scene.IsPressed(control) && !scene.Lit(space),
                skin+" chord action lands while modifier and mouse remain held");
            probe.Key(control,false);scene.Buttons(8);scene.Reset();probe.Advance(50);
            probe.Key(pause,true);probe.Advance(600);
            Expect(probe.Contacts.Contains(pause) && !scene.IsPressed(pause) && !scene.Lit(pause),
                skin+" pause without break completes once");

            probe.Key(space,true);probe.Advance(3);scene.Reset();probe.Contacts.Clear();probe.Advance(450);
            Expect(!scene.IsPressed(space) && !scene.Lit(space) && probe.Contacts.Count==0,
                skin+" reset discards in-flight keystrokes");

            probe.Key(space,true);probe.Key(space,false);
            probe.Key(0x47,true); // Numpad 7 is absent from the compact template.
            probe.Contacts.Clear();
            scene.Configure(new Preferences{Character=skin,Layout="60 ANSI"});
            probe.Key(0x47,false);probe.Advance(400);
            Expect(!scene.IsPressed(0x47) && !scene.Lit(0x47) && probe.Contacts.Count==0,
                skin+" reconfiguration discards released taps and accepts missing-key breaks");
        }
        static void CheckHands(string skin){
            var probe=new KeyboardProbe(skin);
            var scene=probe.Scene;
            Point homeL,homeR,l,r;
            scene.HandTargets(probe.Now,out homeL,out homeR);
            scene.MouseAt(.3,.4);scene.HandTargets(probe.Now,out l,out r);
            if(!Preferences.IsAnimal(skin)){
                var parked=homeL;
                Expect(l==parked && r==scene.MouseCenter,"archived toolbox rest pose");
                scene.Key(0x1e,true);probe.Advance(80);scene.HandTargets(probe.Now,out l,out r);
                Expect(l!=parked && r==scene.MouseCenter,"only left tool arm types");
                scene.Key(0x26,true);scene.MouseAt(.7,.5);probe.Advance(100);scene.HandTargets(probe.Now,out l,out r);
                Expect(l.X>parked.X && r==scene.MouseCenter,"right arm follows mouse while typing");
                scene.Key(0x26,false);scene.Key(0x1e,false);probe.Advance(500);scene.HandTargets(probe.Now,out l,out r);
                Expect(l==parked && r==scene.MouseCenter,"toolbox returns to archived keyboard position");
                return;
            }
            Expect(l==homeL && r==homeR,"first cursor sample keeps both hands on keyboard");
            scene.Key(0x1e,true);probe.Advance(80);scene.Key(0x26,true);probe.Advance(80);
            scene.HandTargets(probe.Now,out l,out r);
            Expect(l!=homeL && r!=homeR && l.X<r.X,"A and L have independent hand targets");
            scene.MouseAt(.7,.4);scene.HandTargets(probe.Now,out l,out r);
            Expect(r.X>scene.BoardBounds.Right && l.X>homeR.X && l.X<r.X,"right paw on mouse, left on latest key");
            scene.Key(0x26,false);probe.Advance(160);scene.HandTargets(probe.Now,out l,out r);
            Expect(l.X<homeL.X && r.X>scene.BoardBounds.Right,"held A receives left hand while mouse is active");
            probe.Advance(300);scene.HandTargets(probe.Now,out l,out r);
            Expect(l.X<homeL.X && r==homeR,"stationary mouse frees its hand");
            scene.Key(0x1e,false);scene.Reset();
            scene.Key(0x1e,true);scene.Key(0x1e,false);probe.Advance(40);scene.Key(0x1f,true);probe.Advance(20);
            scene.HandTargets(probe.Now,out l,out r);
            Expect(l==scene.KeyContactPoint(0x1e) && r==scene.KeyContactPoint(0x1f),"each hand has its own target during overlapping A and S taps");
            scene.Reset();scene.HandTargets(probe.Now,out l,out r);
            Expect(l==homeL && r==homeR,"reset returns both hands");
            var reach=new Vector(-112,108);
            var direction=new RotateTransform(Animal.ArmAngle(reach)).Value.Transform(new Vector(0,1));reach.Normalize();
            Expect(Vector.Multiply(reach,direction)>.999,"upper arm points toward the mouse from its root");
        }
        static void CheckPlatformKeyboards(Preferences saved,string optionsPath){
            Preferences shown=null;
            var settings=new PetSettings(saved,p=>shown=p.Copy(),p=>{});
            var page=(Grid)settings.Content;
            var families=(ListBox)page.FindName("KeyboardFamily");
            var skins=(ListBox)page.FindName("Skins");
            Expect((string)skins.SelectedValue==saved.Character,"open the saved skin in the icon picker");
            foreach(string character in Preferences.Characters){
                skins.SelectedValue=character;
                Expect(shown!=null && shown.Character==character,"selecting a skin icon previews its character");
            }
            Expect(saved.Character=="赤狐","preview leaves the saved skin unchanged");
            skins.SelectedValue="工具箱";
            var templates=(ComboBox)page.FindName("LayoutsList");
            Expect((string)families.SelectedItem=="Windows" && templates.SelectedItem==saved.Template,"legacy template opens in Windows list");
            foreach(var family in new[]{"macOS","Linux"}){
                families.SelectedItem=family;
                Expect(templates.Items.Count>=2 && templates.Items.Cast<LayoutChoice>().All(x=>x.Family==family),"menu filters templates by family");
                templates.SelectedIndex=1;
                var selected=(LayoutChoice)templates.SelectedItem;
                Expect(shown.Template==selected && saved.Layout=="TKL ANSI","selection previews without changing saved options");
                shown.Save(optionsPath);
                Expect(Preferences.Load(optionsPath).Template==selected,"cross-platform template survives restart");
                var scene=new PetScene(()=>1000);scene.Configure(shown);
                var meta=scene.KeyContactPoint(0x15b);var alt=scene.KeyContactPoint(0x38);
                Expect(family=="macOS"?meta.X>alt.X:meta.X<alt.X,"modifier targets match the displayed family");
                scene.Key(0x15b,true);
                Point left,right;scene.HandTargets(1100,out left,out right);
                Expect(scene.IsPressed(0x15b) && left==meta,"system key and fingertip share a template position");
            }
            families.SelectedItem="Windows";
            templates.SelectedItem=saved.Template;
            Expect(shown.Layout==saved.Layout,"can return to original Windows template");
            settings.Close();
        }
        static void CheckWidthControls(Preferences saved){
            Preferences shown=null;
            var settings=new PetSettings(saved,p=>shown=p.Copy(),p=>{});
            var page=(Grid)settings.Content;
            var pet=(Slider)page.FindName("PetWidth");var board=(Slider)page.FindName("BoardWidth");
            var independent=(RadioButton)page.FindName("Independent");var standard=(RadioButton)page.FindName("Standard");
            standard.IsChecked=true;pet.Value=480;Expect(!board.IsEnabled && shown.Width==480,"linked desk width");
            independent.IsChecked=true;board.Value=225;pet.Value=180;
            Expect(shown.DisplayedBoardWidth==225 && board.IsEnabled && saved.Width==353,"independent draft");
            var scene=new PetScene();
            foreach(string skin in Preferences.Characters){
                shown.Character=skin;
                foreach(int width in new[]{120,480,800}){
                    shown.Width=width;scene.Configure(shown);
                    double measured=scene.BoardBounds.Width*width/PetScene.SceneWidth;
                    Expect(Math.Abs(measured-225)<2,"physical keyboard width independent of skin or pet size");
                    Expect(scene.Width>=scene.BoardBounds.Width && scene.Height>=scene.BoardBounds.Bottom,"keyboard fits the canvas");
                }
            }
            standard.IsChecked=true;Expect(!shown.Independent && !board.IsEnabled,"return to standard");
            independent.IsChecked=true;Expect(board.Value==225,"manual width recalled after standard preview");
            settings.Close();
        }
    }
}
