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
            foreach(var skin in Preferences.Characters){CheckHands(skin);CheckKeyboardContact(skin);}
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
            var window=new PetWindow(optionsPath);
            window.Show(); Expect(new WindowInteropHelper(window).Handle!=IntPtr.Zero,"native window initialization");window.Close();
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
                Expect(scene.GazeTarget(time)==key,"typing pauses keep keyboard priority");
                time+=300;
                Expect(scene.GazeTarget(time).X>0,"ongoing drag takes over after typing stops");
                scene.Buttons(2);scene.Key(0x1e,true);scene.MouseAt(.9,.2);scene.Key(0x1e,false);
                time+=500;
                Expect(scene.GazeTarget(time)==key,"do not replay old mouse motion after typing");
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
            var scene=new PetScene(()=>1000);
            foreach(string skin in Preferences.Characters){
                foreach(string layout in new[]{"Gerson 108","Keychron V5 ANSI 旋钮","60 ANSI"}){
                    var prefs=new Preferences{Character=skin,Layout=layout};
                    var original=Rect.Empty;Point expectedMouse=new Point(),expectedKey=new Point(),right;
                    foreach(int width in new[]{180,268,480}){
                        prefs.Width=width;scene.Configure(prefs);scene.Reset();
                        scene.MouseAt(1,1);scene.Buttons(1);scene.Key(0x1e,true);
                        Point key;scene.HandTargets(1100,out key,out right);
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

