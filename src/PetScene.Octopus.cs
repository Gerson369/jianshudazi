using System;
using System.Windows;
using System.Windows.Media;

namespace Gerson.InputPet {
    sealed partial class PetScene {
        static readonly int[] MouseArmPreference={1,5,3,7,6,2,4,0};
        const double OctopusWidth=141, OctopusHeight=94;
        const double RelaxedClawSize=1.76, RelaxedClawAperture=.59, WorkingClawAperture=.25;

        OctopusArt octopus;
        readonly OctopusActivity octopusActivity=new OctopusActivity();
        readonly OctopusAssist octopusAssist=new OctopusAssist();
        static readonly Vector[] ReadyFan={
            new Vector(-94,-20),new Vector(93,-13),
            new Vector(-111,8),new Vector(111,4),
            new Vector(-85,61),new Vector(90,64),
            new Vector(-56,90),new Vector(56,87)
        };
        static readonly Vector[] DisplayFan={
            new Vector(-117,-60),new Vector(104,-46),
            new Vector(-129,-8),new Vector(129,-13),
            new Vector(-110,58),new Vector(117,62),
            new Vector(-69,104),new Vector(82,92)
        };
        static readonly Vector[] SpinReach={
            new Vector(130,96),new Vector(114,88),
            new Vector(125,103),new Vector(106,85)
        };
        OctopusKeys octopusKeys;
        readonly OctopusIdle octopusIdle=new OctopusIdle();
        readonly OctopusAttention octopusAttention=new OctopusAttention();
        bool octopusDragging;
        int octopusMouseArm=-1;
        Vector octopusHeadOffset;
        Point[] octopusSockets,octopusPrepared;
        OctopusArmVisual[] octopusVisuals;

        struct OctopusArmVisual {
            public Point Root,Tip;
            public bool Front,MouseRoute;
            public OctopusMotion Motion;
            public double Extension,Aperture,Wrist,Flex,GripperSize;
            public bool Visible {get{return Extension>.001 && (Tip-Root).LengthSquared>1;}}
        }

        void ConfigureOctopus(int armCount){
            octopus=armCount==0?null:new OctopusArt(armCount);
            octopusKeys=armCount==0?null:new OctopusKeys(armCount);
            octopusSockets=new Point[armCount];
            octopusPrepared=new Point[armCount];
            octopusVisuals=new OctopusArmVisual[armCount];
            octopusActivity.Reset();octopusAssist.Reset();
            octopusMouseArm=-1;
            octopusIdle.Reset(animationTime());
            octopusAttention.Reset();
        }

        void SetOctopusLayout(){
            long now=animationTime();
            octopusKeys.Reset();
            octopusAssist.Reset();
            octopusAttention.Reset();
            foreach(var key in down){
                if(!caps.ContainsKey(key))continue;
                Point target=KeyContactPoint(key);
                octopusKeys.Press(key,target,now);
                RecordOctopusAttention(key,target,now);
            }
        }

        void ResetOctopus(long now){
            octopusActivity.Reset();octopusAssist.Reset();
            octopusMouseArm=-1;
            octopusKeys.Reset();
            octopusIdle.Reset(now);
            octopusAttention.Reset();
        }

        void RecordOctopusAttention(int id,Point target,long now){
            Rect board=BoardBounds;
            octopusAttention.Press(target,OctopusBaseCentre(board),board.Width,Modifier(id),now);
        }

        bool OctopusInputHeld {get{return down.Count>0 || mouseButtons!=0;}}

        void OctopusKey(int id,bool pressed){
            long now=animationTime();
            bool animate=SystemParameters.ClientAreaAnimation;
            bool wasHeld=OctopusInputHeld;
            keyboardGazeUntil=now+TypingGraceMs;
            if(pressed && PressPhysicalKey(id)){
                gazeKey=id;
                octopusIdle.Wake(now,animate,wasHeld);
                Point target=KeyContactPoint(id);
                octopusKeys.Press(id,target,now);
                RecordOctopusAttention(id,target,now);
                if(!Modifier(id))octopusAssist.Key(now);
                FloatKey(id,target,now+(animate && !Modifier(id)?28:0));
                // Pause is a physical scan code with no guaranteed key-up packet.
                if(id==0x245){
                    down.Remove(id);
                    TickOctopus(now,animate);
                    octopusKeys.Release(id,now);
                    if(down.Count==0)octopusAttention.Release(now);
                }
            }
            if(!pressed && down.Remove(id)){
                octopusIdle.Wake(now,animate,wasHeld);
                octopusKeys.Release(id,now);
                if(down.Count==0)octopusAttention.Release(now);
                if(id==gazeKey && down.Count>0){
                    gazeKey=octopusKeys.LatestHeldKey();
                    if(caps.ContainsKey(gazeKey) && !Modifier(gazeKey)){
                        Rect board=BoardBounds;
                        octopusAttention.FocusHeldKey(KeyContactPoint(gazeKey),OctopusBaseCentre(board),board.Width,now);
                    }
                }
            }
            TickOctopus(now,animate);
            InvalidateVisual();
        }

        void OctopusMouse(long now){
            if(octopusDragging)return;
            octopusActivity.MoveMouse(now);
            octopusIdle.Wake(now,SystemParameters.ClientAreaAnimation,OctopusInputHeld);
        }

        void OctopusMouseReleased(long now){
            octopusActivity.ReleaseMouse(now);
            octopusIdle.Wake(now,SystemParameters.ClientAreaAnimation,true);
        }

        internal OctopusIdlePose OctopusIdleAt(long now,bool animate){
            bool motion=animate && !octopusDragging;
            var pose=octopusIdle.Sample(now,OctopusInputHeld || octopusDragging,motion);
            if(motion){
                pose.Lean=octopusAttention.LeanAt(now);
                pose.Lift+=octopusAttention.LiftAt(now);
                if(mouseButtons==0 && octopusAttention.Smiles(now))pose.Expression=5;
            }
            return pose;
        }

        Point OctopusDefaultCentre(Rect keyboard){
            return new Point(petCenterX,Math.Min(OctopusHeight,keyboard.Top-OctopusWidth/2-23));
        }

        Point OctopusBaseCentre(Rect keyboard){
            return OctopusDefaultCentre(keyboard)+octopusHeadOffset;
        }

        Point OctopusCentre(OctopusIdlePose pose){
            return OctopusBaseCentre(BoardBounds)+new Vector(pose.Lean,-pose.Lift);
        }

        Point ScenePoint(Point world){
            return new Point((world.X-canvasLeft)*petScale,(world.Y-canvasTop)*petScale);
        }

        internal bool HasOctopus {get{return octopus!=null;}}
        internal Point KeyboardAnchorInScene {get{return ScenePoint(BoardBounds.TopLeft);}}
        internal Rect OctopusHeadInScene {
            get {
                if(!HasOctopus)return Rect.Empty;
                var centre=ScenePoint(OctopusCentre(OctopusIdleAt(animationTime(),SystemParameters.ClientAreaAnimation)));
                double radius=OctopusWidth*petScale/2;
                return new Rect(centre.X-radius,centre.Y-radius,2*radius,2*radius);
            }
        }

        internal void MoveOctopusHead(Point scenePoint){
            if(!HasOctopus)return;
            var world=new Point(scenePoint.X/petScale+canvasLeft,scenePoint.Y/petScale+canvasTop);
            var bounds=BoardBounds;
            octopusHeadOffset=world-OctopusDefaultCentre(bounds);
            UpdateViewport(bounds);
            InvalidateVisual();
        }

        internal void SetOctopusDragging(bool dragging){
            if(!HasOctopus || octopusDragging==dragging)return;
            var centre=OctopusCentre(OctopusIdleAt(animationTime(),SystemParameters.ClientAreaAnimation));
            octopusDragging=dragging;
            octopusHeadOffset=centre-OctopusDefaultCentre(BoardBounds);
            Reset();
        }

        internal void ShowOctopusArms(){
            if(!HasOctopus || octopusDragging)return;
            long now=animationTime();
            bool animate=SystemParameters.ClientAreaAnimation;
            octopusIdle.Wake(now,animate,OctopusInputHeld);
            octopusAssist.Show(now);
            TickOctopus(now,animate);
            InvalidateVisual();
        }

        OctopusArmVisual ReadyOctopusArm(int arm,Point root,Point centre,OctopusIdlePose pose,long now,bool animate){
            double show=octopusAssist.DisplayAmount(now,animate);
            double ripple=animate?Math.Sin(now/235.0+arm*.91):0;
            double side=arm%2==0?-1:1;
            Point target=centre+ReadyFan[arm]+(DisplayFan[arm]-ReadyFan[arm])*show;
            target.X+=side*ripple*(2.2+show*3.4);
            target.Y+=ripple*(2.6+show*5.7);
            double tuck=octopusAssist.TuckAmount(arm,now,animate);
            if(tuck>0){
                Point raised=centre+new Vector(ReadyFan[arm].X*.85,ReadyFan[arm].Y-28);
                target+=(raised-target)*tuck;
            }
            if(centre.Y<BoardBounds.Top)target.Y=Math.Min(target.Y,BoardBounds.Top-13);
            return new OctopusArmVisual{
                Root=root,Tip=target,Front=octopus.Front(pose.Yaw,arm),Motion=OctopusMotion.Ready,
                Extension=octopusAssist.Extent(arm,now,animate),
                Aperture=RelaxedClawAperture+.10*ripple+show*(.17+.09*ripple),
                Wrist=side*(ripple*(.075+show*.33)-.42*tuck),
                Flex=.39+show*.37+ripple*(.1+.13*show),GripperSize=RelaxedClawSize
            };
        }

        void TickOctopus(long now,bool animate){
            bool mousing=octopusActivity.UpdateMouse(now,mouseButtons!=0 && !octopusDragging,animate);
            var pose=OctopusIdleAt(now,animate);
            var centre=OctopusCentre(pose);
            for(int arm=0;arm<octopusSockets.Length;arm++){
                Point root=octopus.Socket(centre,OctopusWidth,pose.Yaw,arm,pose.Roll);
                octopusSockets[arm]=root;
                var ready=ReadyOctopusArm(arm,root,centre,pose,now,animate);
                var idle=IdleOctopusArm(arm,root,centre,pose);
                var prepared=ready.Extension>idle.Extension?ready:idle;
                octopusPrepared[arm]=prepared.Visible
                    ? octopus.ArmEndAt(root,prepared.Tip,arm,prepared.Wrist,18*boardScale,
                        prepared.Motion,prepared.Flex,prepared.Extension,prepared.GripperSize)
                    : root;
            }
            bool useMouse=octopusActivity.ReservesMouse(now,animate);
            if(!useMouse)octopusMouseArm=-1;
            else if(octopusMouseArm<0)octopusMouseArm=ChooseOctopusMouseArm();
            bool reaching=octopusKeys.Update(now,animate,octopusMouseArm,octopusSockets,octopusPrepared);
            int busy=useMouse?1<<octopusMouseArm:0;
            for(int arm=0;arm<octopusSockets.Length;arm++){
                Point tip;
                if(octopusKeys.TryGetTip(arm,out tip))busy|=1<<arm;
            }
            Point? mouseTarget=useMouse?(Point?)MousePose(now,animate).Tip:null;
            int avoid=FindOctopusAvoidMask(busy,centre,mouseTarget,now,animate);
            bool showing=octopusAssist.Update(now,busy,avoid,animate);
            if(animate || mousing || reaching || showing)InvalidateVisual();
        }

        int ChooseOctopusMouseArm(){
            foreach(int arm in MouseArmPreference){
                Point assigned;
                if(arm<octopusSockets.Length && !octopusKeys.TryGetActiveTarget(arm,out assigned))return arm;
            }
            return MouseArmPreference[0];
        }

        int FindOctopusAvoidMask(int busy,Point centre,Point? mouseTarget,long now,bool animate){
            if(busy==0)return 0;
            int left=-1,right=-1;
            double leftDistance=31*boardScale,rightDistance=leftDistance;
            for(int arm=0;arm<octopusSockets.Length;arm++){
                if((busy&(1<<arm))!=0)continue;
                Point origin=octopusSockets[arm];
                if((octopusPrepared[arm]-origin).LengthSquared<20)continue;
                // Compare the normal resting lane so a claw already yielding does not pop straight back.
                Point tip=centre+ReadyFan[arm];
                Point elbow=origin+(tip-origin)*.72;
                double keepTuck=5*boardScale*octopusAssist.TuckAmount(arm,now,animate);
                bool leftArm=arm%2==0;
                double nearest=leftArm?leftDistance:rightDistance;
                for(int working=0;working<octopusSockets.Length;working++){
                    Point keyTarget;
                    if(working==octopusMouseArm && mouseTarget.HasValue)keyTarget=mouseTarget.Value;
                    else if(!octopusKeys.TryGetActiveTarget(working,out keyTarget))continue;
                    Point root=octopusSockets[working];
                    Vector route=keyTarget-root;
                    double length=route.Length;
                    if(length<1)continue;
                    Vector tangent=route/length;
                    Point laneStart=root+tangent*Math.Min(18*boardScale,length*.22);
                    Point laneEnd=root+tangent*Math.Min(150*boardScale,length);
                    double distance=Math.Min(DistanceToRoute(elbow,laneStart,laneEnd),
                        DistanceToRoute(tip,laneStart,laneEnd));
                    nearest=Math.Min(nearest,distance-keepTuck);
                }
                if(leftArm && nearest<leftDistance){left=arm;leftDistance=nearest;}
                else if(!leftArm && nearest<rightDistance){right=arm;rightDistance=nearest;}
            }
            return (left<0?0:1<<left)|(right<0?0:1<<right);
        }

        static double DistanceToRoute(Point point,Point start,Point end){
            Vector line=end-start;
            double projection=Clamp(Vector.Multiply(point-start,line)/line.LengthSquared);
            return (point-(start+line*projection)).Length;
        }

        OctopusArmVisual IdleOctopusArm(int arm,Point root,Point centre,OctopusIdlePose pose){
            double extension=0,aperture=.25,wrist=0,flex=.35;
            var motion=OctopusMotion.Gesture;
            Point target=root;
            double side=arm%2==0?-1:1;
            int count=octopusVisuals.Length;
            if(arm==pose.WaveArm%count && pose.Wave>0){
                target=centre+new Vector(side*(106+4*Math.Sin(pose.Wrist)),-54+(arm/2)*5);
                extension=pose.Wave;
                aperture=pose.Aperture;
                wrist=pose.Wrist;
                flex=.46+.36*Math.Sin(pose.Wrist);
            }
            if((arm==pose.PlayArm%count || arm==pose.PlayPartner%count) && pose.Play>extension){
                double nod=Math.Sin(pose.Wrist);
                target=centre+new Vector(side*(110+7*nod),14+side*12*nod);
                extension=pose.Play;
                aperture=pose.Aperture;
                wrist=side*.42*nod;
                flex=.4+.33*nod;
            }
            if(arm==pose.InspectArm%count && pose.Inspect>extension){
                target=centre+new Vector(side*(93-4*pose.InspectAperture),-31+5*Math.Abs(pose.InspectWrist));
                extension=pose.Inspect;
                aperture=pose.InspectAperture;
                wrist=-side*2.2+pose.InspectWrist;
                flex=.73;
            }
            if(arm==pose.NapArm%count && pose.Nap>extension){
                target=centre+new Vector(side*(89-22*pose.NapDroop),74+44*pose.NapDroop);
                if(centre.Y<BoardBounds.Top)target.Y=Math.Min(target.Y,BoardBounds.Top-14);
                extension=pose.Nap;
                aperture=.59-.16*pose.NapDroop;
                wrist=pose.NapWrist;
                motion=OctopusMotion.Swing;
                flex=.33-.54*pose.NapDroop;
            }
            if(pose.Spin>extension)return SpinningOctopusArm(arm,root,centre,pose);

            return new OctopusArmVisual{
                Root=root,Tip=target,Extension=extension,
                Aperture=aperture,Wrist=wrist,Motion=motion,Flex=flex,Front=octopus.Front(pose.Yaw,arm),
                GripperSize=RelaxedClawSize
            };
        }

        OctopusArmVisual SpinningOctopusArm(int arm,Point root,Point centre,OctopusIdlePose pose){
            int pair=arm/2;
            double direction=pose.SpinDirection;
            double azimuth=octopus.ArmAzimuth(pose.Yaw,arm)-direction*(.25+.065*pair);
            double across=Math.Sin(azimuth),depth=Math.Cos(azimuth);
            Vector reach=SpinReach[pair];
            Point target=centre+new Vector(reach.X*across,depth*(depth>=0?reach.Y:87.5+pair*.95));
            if(centre.Y<BoardBounds.Top)target.Y=Math.Min(target.Y,BoardBounds.Top-10);
            return new OctopusArmVisual{
                Root=root,Tip=target,Front=octopus.Front(pose.Yaw,arm),Motion=OctopusMotion.Spin,
                Extension=BoxMotion.Smooth(pose.Spin/(.77+.025*pair)),
                Aperture=.48+.12*across,Wrist=.20*direction*depth,Flex=direction*(.62+.14*across),
                GripperSize=RelaxedClawSize
            };
        }

        void PositionOctopusArms(Point centre,OctopusIdlePose pose,MouseGrip.Pose mouse,long now,bool animate){
            double mouseExtension=octopusActivity.MouseExtension(now,animate);
            for(int arm=0;arm<octopusVisuals.Length;arm++){
                Point root=octopus.Socket(centre,OctopusWidth,pose.Yaw,arm,pose.Roll);
                var visual=IdleOctopusArm(arm,root,centre,pose);
                Point key,nominal;
                double reach;
                if(arm==octopusMouseArm && octopusActivity.ReservesMouse(now,animate)){
                    visual.MouseRoute=true;
                    visual.GripperSize=1;
                    visual.Extension=mouseExtension;
                    visual.Tip=mouse.Tip;
                }else if(octopusKeys.TryGetArmPath(arm,out nominal,out reach)){
                    visual.Tip=nominal;
                    visual.Motion=OctopusMotion.Key;
                    visual.Aperture=WorkingClawAperture;
                    visual.GripperSize=1;
                    visual.Wrist=0;
                    visual.Flex=1;
                    visual.Extension=reach;
                }else if(octopusKeys.TryGetTip(arm,out key)){
                    visual.Tip=key;
                    visual.Motion=OctopusMotion.Key;
                    visual.Wrist=0;
                    visual.Flex=octopusKeys.KeyAim(arm);
                    double relaxed=1-BoxMotion.Smooth(visual.Flex/.76);
                    visual.GripperSize=1+(RelaxedClawSize-1)*relaxed;
                    visual.Aperture=WorkingClawAperture+(RelaxedClawAperture-WorkingClawAperture)*relaxed;
                    visual.Extension=1;
                }else{
                    var ready=ReadyOctopusArm(arm,root,centre,pose,now,animate);
                    if(ready.Extension>visual.Extension)visual=ready;
                }
                octopusVisuals[arm]=visual;
            }
        }

        void RenderOctopusArms(DrawingContext dc,bool front){
            double keyPitch=18*boardScale;
            for(int arm=0;arm<octopusVisuals.Length;arm++){
                var visual=octopusVisuals[arm];
                if(visual.Front!=front || !visual.Visible)continue;
                if(visual.MouseRoute)
                    octopus.DrawMouseArm(dc,visual.Root,visual.Tip,BoardBounds,keyPitch,visual.Extension,arm);
                else{
                    double bend=visual.Motion==OctopusMotion.Key && octopusKeys.IsReaching(arm)?visual.Extension:0;
                    octopus.DrawArm(dc,visual.Root,visual.Tip,arm,visual.Aperture,visual.Wrist,
                        keyPitch,visual.Motion,visual.Flex,visual.Extension,visual.GripperSize,bend);
                }
            }
        }

        void DrawOctopus(DrawingContext dc,long now,bool animate){
            var pose=OctopusIdleAt(now,animate);
            var centre=OctopusCentre(pose);
            var mouse=MousePose(now,animate);
            DrawMouseShell(dc,mouse,now,animate);
            if(octopusDragging)return;
            if(mouse.ContactButton>=0 && octopusActivity.MouseExtension(now,animate)>.99)
                DrawClickRing(dc,mouse.ContactButton,mouse.Button(mouse.ContactButton));
            PositionOctopusArms(centre,pose,mouse,now,animate);
            RenderOctopusArms(dc,false);
            int expression=octopusAssist.Showing(now)?7:pose.Expression;
            DrawOctopusHead(dc,centre,OctopusWidth,pose,expression,false);
            RenderOctopusArms(dc,true);
        }

        internal void DrawGrabbedHead(DrawingContext dc,Point center,double width){
            DrawOctopusHead(dc,center,width,new OctopusIdlePose(),0,true);
        }

        void DrawOctopusHead(DrawingContext dc,Point center,double width,OctopusIdlePose pose,int expression,bool stowed){
            Vector gaze=eyeFollow;
            if(pose.InspectFocus>0){
                var towardPincer=new Vector(pose.InspectArm%2==0?-.96:.96,-.60);
                gaze+=(towardPincer-gaze)*pose.InspectFocus;
            }
            octopus.DrawBody(dc,center,width,pose.Yaw,pose.Blink,expression,gaze.X,gaze.Y,
                pose.Sleep,pose.Yawn,pose.Roll);
            for(int arm=0;arm<octopusVisuals.Length;arm++)
                if(octopus.Front(pose.Yaw,arm))
                    octopus.DrawSocket(dc,center,width,pose.Yaw,arm,stowed?0:octopusVisuals[arm].Extension,pose.Roll);
        }

        void SampleOctopusArms(long time,bool animate){
            var pose=OctopusIdleAt(time,animate);
            PositionOctopusArms(OctopusCentre(pose),pose,MousePose(time,animate),time,animate);
        }

        internal int VisibleOctopusArms(long time){
            if(octopus==null)return 0;
            SampleOctopusArms(time,SystemParameters.ClientAreaAnimation);
            int visible=0;
            foreach(var arm in octopusVisuals)if(arm.Visible)visible++;
            return visible;
        }

        internal double OctopusGripperSizeAt(int arm,long time,bool animate){
            SampleOctopusArms(time,animate);
            var visual=octopusVisuals[arm];
            return visual.Visible?visual.GripperSize:0;
        }

        internal double OctopusTuckAmountAt(int arm,long now,bool animate){
            return octopusAssist.TuckAmount(arm,now,animate);
        }

        internal Rect RenderedBoardBounds {
            get {
                var board=BoardBounds;
                return new Rect((board.X-canvasLeft)*petScale,(board.Y-canvasTop)*petScale,
                    board.Width*petScale,board.Height*petScale);
            }
        }

        internal int OctopusContacts {get{return octopusKeys==null?0:octopusKeys.ContactCount;}}
        internal bool OctopusTip(int arm,out Point tip){return octopusKeys.TryGetTip(arm,out tip);}
        internal double OctopusMouseReachAt(long time,bool animate){return octopusActivity.MouseExtension(time,animate);}
        internal int OctopusMouseArm {get{return octopusMouseArm;}}
        internal bool OctopusArmPath(int arm,out Point tip,out double extent){return octopusKeys.TryGetArmPath(arm,out tip,out extent);}
        internal Point OctopusSocketAt(int arm,long time,bool animate){
            var pose=OctopusIdleAt(time,animate);
            return octopus.Socket(OctopusCentre(pose),OctopusWidth,pose.Yaw,arm,pose.Roll);
        }
    }
}
