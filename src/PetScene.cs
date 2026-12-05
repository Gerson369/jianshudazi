using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Gerson.InputPet {
    sealed partial class PetScene : FrameworkElement {
        public const int SceneWidth=552, SceneHeight=302;
        Dictionary<int,Cap> caps;
        List<Cap> keycaps;
        string skin="工具箱";
        Animal animal;
        MechanicalCharacter mechanicalCharacter;
        long lastTap=-1000;
        Vector eyeFollow;
        double headFollow;
        int gazeKey=-1;
        const int TypingGraceMs=400;
        long keyboardGazeUntil,lastMouseGaze=-1;
        Point leftPaw,rightPaw,restLeft,restRight;
        Vector leftVelocity,rightVelocity;
        double headDip;
        const int ContactMs=65;
        readonly Reach leftReach=new Reach(),rightReach=new Reach();
        bool receivedPointer;
        const int MouseReturnMs=420, ReleaseMs=145;
        long lastMouseUse=-5000;
        sealed class Strike {
            public int Key; public bool Left,Superseded; public long Time;
            public long ContactAt=-1;
        }
        sealed class Reach {
            public Strike Strike; public Point From; public long Began;
            public double Duration;
            public void Begin(Strike target,Point position,Point destination,long now) {
                Strike=target; From=position; Began=now;
                // Short neighboring taps complete sooner than a reach across the number pad.
                Duration=Math.Min(70,23+.12*(destination-position).Length);
            }
        }
        readonly List<Strike> strikes=new List<Strike>();
        public static int HeightFor(string character){return Preferences.IsAnimal(character)?Animal.Height:SceneHeight;}
        bool showLetters=true;
        readonly HashSet<int> down=new HashSet<int>();
        bool heldKeyChord;

        readonly Stopwatch clock=Stopwatch.StartNew();
        DrawingGroup board;
        double petScale=1,boardScale=1,boardCenterY=244,canvasLeft,petCenterX,mouseTravel;
        double animalScale=1,mouseScale=1,canvasTop,displayScale=1;
        internal double PreviewHeight {get{return HeightFor(skin)-canvasTop;}}
        internal Rect BoardBounds {get{return board.Bounds;}}
        readonly BitmapSource body=Asset("body"), paw=Asset("paw"), mouse=Asset("mouse");
        readonly Brush frame=ColorBrush("#4c5047"), ivory=ColorBrush("#f3ecdb"), ink=ColorBrush("#30352f"), orange=ColorBrush("#f19440");
        readonly Typeface face=new Typeface("Segoe UI");
        readonly Pen outline=new Pen(ColorBrush("#757668"),0.6);
        readonly Character character;
        readonly Func<long> animationTime;
        readonly BoxBehavior boxBehavior;
        bool boxAnimationEnabled;
        Expression expression, settling;
        long releaseAt=-1000;
        long lastFrame;
        public bool LettersVisible {get{return showLetters;}}
        long lastActivity;
        int mouseButtons;
        readonly long[] mouseFlash=new long[3];
        readonly MouseGrip grip=new MouseGrip();
        readonly TuningDial dial=new TuningDial();
        readonly MouseWheel wheel=new MouseWheel();
        internal double WheelPhase {get{return wheel.Phase;}}
        internal Vector WheelMotion(long now){return wheel.Motion(now);}
        public bool ButtonLit(int index){return (mouseButtons & (1<<index))!=0 || mouseFlash[index]!=0;}
        Point pointer=new Point(.5,.32);
        public Point MouseCenter {
            get{
                var b=BoardBounds;
                return new Point(b.Right+8+22*mouseScale+pointer.X*mouseTravel,
                    b.Top+b.Height*.54+(pointer.Y-.5)*Math.Min(32,b.Height*.40));
            }
        }
        internal bool IsPressed(int id){return down.Contains(id);}
        bool PressPhysicalKey(int id){
            if(down.Count==0)heldKeyChord=false;
            bool first=down.Add(id);
            heldKeyChord|=down.Count>1;
            return first;
        }
        public bool Lit(int id){
            if(octopusKeys!=null)return octopusKeys.Lit(id);
            foreach(var stroke in strikes)if(stroke.Key==id && stroke.ContactAt>=0)return true;
            return false;
        }
        internal bool KeycapLit(int id){return AnimatedKeycaps && (Modifier(id) || heldKeyChord)?down.Contains(id):Lit(id);}
        internal Point KeyContactPoint(int id){return KeyCenter(caps[id]);}
        internal void VisibleFingertips(out Point left,out Point right){
            left=leftPaw;
            if(animal!=null){right=rightPaw;return;}
            var mouse=MousePose(animationTime(),SystemParameters.ClientAreaAnimation);
            if(mechanicalCharacter==null){right=mouse.Tip;return;}
            var hand=MechanicalCharacter.MouseHand(2*pointer.X-1,mouse);
            right=hand.Pad(mouse.Roll.Grip>0 ? 2 : Math.Max(0,mouse.ContactButton));
        }
        static SolidColorBrush ColorBrush(string hex) {
            var brush=(SolidColorBrush)new BrushConverter().ConvertFromString(hex); brush.Freeze(); return brush;
        }
        internal static BitmapSource Asset(string name) {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".png")) {
                var img=new BitmapImage(); img.BeginInit(); img.CacheOption=BitmapCacheOption.OnLoad;
                img.StreamSource=stream; img.EndInit(); img.Freeze(); return img;
            }
        }
        public PetScene(Func<long> animationClock=null,uint? behaviorSeed=null) {
            animationTime=animationClock ?? (()=>clock.ElapsedMilliseconds);
            character=new Character(body);
            lastActivity=animationTime();
            boxBehavior=new BoxBehavior(behaviorSeed ?? BoxBehavior.NewSessionSeed(),lastActivity);
            boxAnimationEnabled=SystemParameters.ClientAreaAnimation;
            Width=SceneWidth; Height=SceneHeight;
            Configure(new Preferences{Width=480});
        }
        public void Configure(Preferences settings) {
            var template=settings.Template;
            bool isAnimal=Preferences.IsAnimal(settings.Character);
            petScale=settings.Independent?1:template.BoardWidth(isAnimal)/Layouts.All[0].BoardWidth(isAnimal);
            displayScale=settings.Width*petScale/SceneWidth;
            // Hit targets share the pet's local coordinates; the board keeps its requested screen width.
            double scale=boardScale=settings.KeyboardScale/petScale;
            boardCenterY=(isAnimal?408:244)+42*Math.Max(0,scale-1);
            keycaps=template.Caps.Select(k=>new Cap(k.Id,k.Label,new Rect(218+(k.Rect.X-218)*scale,boardCenterY+(k.Rect.Y-244)*scale,k.Rect.Width*scale,k.Rect.Height*scale))).ToList();
            animalScale=(isAnimal && !settings.Independent) ? .35 : 1;
            double keySize=keycaps.Select(k=>Math.Min(k.Rect.Width,k.Rect.Height)).OrderBy(n=>n).ElementAt(keycaps.Count/2);
            mouseScale=isAnimal?Math.Max(1.65,Math.Min(2.8,keySize*4.7/44)):1;
            caps=keycaps.Where(k=>k.Id>0).GroupBy(k=>k.Id).ToDictionary(g=>g.Key,g=>g.First());
            showLetters=settings.Width*settings.KeyboardScale>=370;
            bool changedSkin=skin!=settings.Character;
            if(changedSkin){
                skin=settings.Character;
                animal=Preferences.IsAnimal(skin)?new Animal(skin=="赤狐"):null;
                mechanicalCharacter=skin=="收音机" || skin=="小相机"?new MechanicalCharacter(skin=="收音机"):null;
                ConfigureOctopus(Preferences.OctopusArms(skin));
                controlAltRecovery.Reset();
                Height=HeightFor(skin);
                RestartExpression(animationTime());
            }
            var bounds=Rect.Empty;foreach(var key in keycaps)bounds.Union(key.Rect);
            bounds.Inflate(5*scale,5*scale);
            board=new DrawingGroup();
            using(var dc=board.Open()) {
                var baseRect=bounds;baseRect.Offset(0,(isAnimal?5:2)*scale);
                BoardSurface(dc,baseRect,ColorBrush("#32362f"),null,7);
                BoardSurface(dc,bounds,frame,null,7);
                foreach(var cap in keycaps) DrawCap(dc,cap,false);
            }
            board.Freeze();
            var footprint=BoardBounds;
            petCenterX=footprint.Left+footprint.Width*.5+(octopus==null?Math.Min(51,footprint.Width*.12):0);
            mouseTravel=Math.Min(22,footprint.Width*.06);
            restLeft=isAnimal?HomeKey(0x21,bounds,.32):new Point(Math.Max(footprint.Left,petCenterX-134),190);
            restRight=isAnimal?HomeKey(0x24,bounds,.60):MouseCenter;
            leftPaw=restLeft;rightPaw=restRight;leftVelocity=rightVelocity=new Vector();
            leftReach.Strike=rightReach.Strike=null;
            strikes.RemoveAll(s=>!down.Contains(s.Key) || !caps.ContainsKey(s.Key));
            foreach(var strike in strikes)strike.ContactAt=-1;
            UpdateViewport(footprint);
            if(octopus!=null)SetOctopusLayout();
            floatingKeys.Clear();
            InvalidateVisual();
        }
        void UpdateViewport(Rect footprint){
            double bodyMargin=animal!=null?185:130;
            double left=Math.Min(footprint.Left,Math.Min(restLeft.X-14,petCenterX-bodyMargin))-5;
            double right=Math.Max(petCenterX+bodyMargin,footprint.Right+8+mouseTravel+44*mouseScale)+5;
            double top=Math.Min(350*(1-animalScale),footprint.Top-20);
            double mouseBottom=footprint.Top+footprint.Height*.54+16+20*mouseScale;
            double bottom=Math.Max(HeightFor(skin),Math.Max(footprint.Bottom+3,mouseBottom));
            if(octopus!=null){
                Point head=OctopusBaseCentre(footprint);
                left=Math.Min(left,head.X-137);
                right=Math.Max(right,head.X+137);
                top=Math.Min(top,head.Y-OctopusWidth/2-30);
                bottom=Math.Max(bottom,head.Y+111);
            }
            canvasLeft=Math.Floor(left);
            canvasTop=Math.Floor(top);
            Width=Math.Ceiling((right-canvasLeft)*petScale);
            Height=Math.Ceiling((bottom-canvasTop)*petScale);
        }

        Point OnDesk(Point p){
            return animal==null?p:new Point(218+(p.X-218)*(1+(p.Y-boardCenterY)/boardScale*.00085),p.Y);
        }
        Point KeyCenter(Cap key){return OnDesk(new Point(key.Rect.X+key.Rect.Width*.5,key.Rect.Y+key.Rect.Height*.5));}
        Point HomeKey(int scan,Rect bounds,double fraction){
            Cap key;
            if(caps.TryGetValue(scan,out key))return KeyCenter(key);
            var near=new Point(bounds.X+bounds.Width*fraction,bounds.Y+bounds.Height*.55);
            return KeyCenter(keycaps.OrderBy(k=>(KeyCenter(k)-near).LengthSquared).First());
        }
        void BoardSurface(DrawingContext dc,Rect rect,Brush fill,Pen edge,double radius){
            if(animal==null){dc.DrawRoundedRectangle(fill,edge,rect,radius,radius);return;}
            var surface=new StreamGeometry();
            using(var g=surface.Open()){
                g.BeginFigure(OnDesk(rect.TopLeft),true,true);
                g.LineTo(OnDesk(rect.TopRight),true,false);g.LineTo(OnDesk(rect.BottomRight),true,false);
                g.LineTo(OnDesk(rect.BottomLeft),true,false);
            }
            dc.DrawGeometry(fill,edge,surface);
        }
        static bool Modifier(int id){
            return id==0x1d || id==0x11d || id==0x2a || id==0x36 || id==0x38 || id==0x138 || id==0x15b || id==0x15c;
        }
        void DrawModifierHold(DrawingContext dc,Cap cap){
            // A held chord modifier may outnumber the hands. Keep its raw state distinct from a depressed key.
            var rect=cap.Rect;
            var point=OnDesk(new Point(rect.X+rect.Width*.2,rect.Y+rect.Height*.78));
            double radius=Math.Max(.7,Math.Min(1.6,rect.Height*.11));
            dc.DrawEllipse(frame,null,point,radius,radius);
        }
        void DrawCap(DrawingContext dc,Cap cap,bool pressed) {
            var rect=cap.Rect;
            if(pressed) rect.Offset(0,1);
            if(animal!=null){var baseRect=rect;baseRect.Offset(0,1.4);BoardSurface(dc,baseRect,outline.Brush,null,2);}
            BoardSurface(dc,rect,pressed?orange:ivory,outline,2);
            if(!showLetters || rect.Width<5)return;
            var text=new FormattedText(cap.Label,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,(cap.Label.Length>2?7:9)*boardScale,ink,1.0);
            text.MaxTextWidth=Math.Max(1,rect.Width);text.MaxLineCount=1;text.Trimming=TextTrimming.CharacterEllipsis;
            dc.DrawText(text,OnDesk(new Point(rect.X+(rect.Width-text.Width)/2,rect.Y+(rect.Height-text.Height)/2-.2)));
        }
        public void Key(int id,bool pressed) {
            Wake();
            if(!caps.ContainsKey(id) && (pressed || !down.Contains(id)))return;
            if(!pressed && AnimatedKeycaps && Modifier(id))ReleaseFloatingKey(id,animationTime());
            if(octopus!=null){OctopusKey(id,pressed);return;}
            if(pressed) {
                long now=animationTime();
                bool first=PressPhysicalKey(id);
                if(first){
                    gazeKey=id;
                    if(AnimatedKeycaps && Modifier(id))FloatKey(id,KeyContactPoint(id),now);
                }
                keyboardGazeUntil=now+TypingGraceMs;
                if(first || !strikes.Exists(s=>s.Key==id))BeginStrike(id,now);
                lastTap=now;
            }
            else if(down.Remove(id)){
                keyboardGazeUntil=animationTime()+TypingGraceMs;
                if(id==gazeKey && down.Count>0)
                    gazeKey=strikes.Where(k=>down.Contains(k.Key)).Select(k=>k.Key).DefaultIfEmpty(-1).Last();
            }
            // Some keyboards send Pause without a matching break.
            if(id==0x245) down.Remove(id);
            if(!pressed)ExpireStrikes(animationTime());
            if(!SystemParameters.ClientAreaAnimation)UpdateHands(animationTime(),0,false);
            BoxInput(pressed?BoxGesture.Typing:BoxGesture.None,animationTime());
            InvalidateVisual();
        }
        void BeginStrike(int id,long now){
            bool left=KeyContactPoint(id).X<(restLeft.X+restRight.X)*.5;
            if(strikes.Count>0){
                var last=strikes[strikes.Count-1];
                if(now-last.Time<260 && last.Left==left && !strikes.Any(k=>k.Left!=left && down.Contains(k.Key)))left=!left;
            }
            strikes.RemoveAll(s=>s.Key==id);
            bool oneHand=animal==null || UsingMouse(now);
            foreach(var previous in strikes)if(oneHand || previous.Left==left)previous.Superseded=true;
            var stroke=new Strike{Key=id,Left=left,Time=now};
            strikes.Add(stroke);
            SelectReaches(now);
        }
        public void ScrollWheel(int delta,bool horizontal){
            if(delta==0 || octopusDragging)return;
            Wake();lastMouseUse=lastMouseGaze=animationTime();
            wheel.Input(delta,horizontal,lastMouseUse);
            if(octopus!=null)OctopusMouse(lastMouseUse);
            if(mechanicalCharacter!=null)dial.Turn(Math.Max(-2,Math.Min(2,delta/120.0)),lastMouseUse);
            BoxInput(BoxGesture.Scrolling,lastMouseUse,Math.Sign(delta));
            InvalidateVisual();
        }
        MouseGrip.Pose MousePose(long now,bool animate){
            return grip.At(MouseCenter,now,animate,mouseScale,
                animate?wheel.Finger(now):new MouseWheel.FingerPose{Grip=(mechanicalCharacter!=null || octopus!=null) && wheel.Active(now)?1:0});
        }
        public void Buttons(int flags) {
            flags&=~0xC00;
            if(flags==0 || octopusDragging)return;
            grip.Input(flags,animationTime());
            Wake();
            bool mouseDown=(flags&21)!=0;
            bool mouseReleased=(flags&42)!=0 && mouseButtons!=0;
            if(mouseDown){
                lastMouseUse=lastTap=animationTime();
                if(octopus!=null)OctopusMouse(lastMouseUse);
            }
            if((flags & 63)!=0)lastMouseGaze=animationTime();
            for(int i=0;i<3;i++) {
                if((flags & (1<<(i*2)))!=0) {mouseButtons |= 1<<i; mouseFlash[i]=clock.ElapsedMilliseconds+150;}
                if((flags & (2<<(i*2)))!=0) mouseButtons &= ~(1<<i);
            }
            if(octopus!=null && (mouseDown || mouseReleased)){
                long now=animationTime();
                if(mouseReleased && mouseButtons==0 && !mouseDown)
                    OctopusMouseReleased(now);
                TickOctopus(now,SystemParameters.ClientAreaAnimation);
            }
            BoxInput(mouseDown?BoxGesture.Clicking:BoxGesture.None,animationTime());
            InvalidateVisual();
        }
        static double Clamp(double n) {return Math.Max(0,Math.Min(1,n));}
        public void MouseAt(double x,double y) {
            var next=new Point(Clamp(x),Clamp(y));
            if(next==pointer){receivedPointer=true;return;}
            if(receivedPointer){
                lastMouseUse=lastMouseGaze=animationTime();
                if(octopus!=null)OctopusMouse(lastMouseUse);
                BoxInput(BoxGesture.Tracking,lastMouseUse);
            }
            receivedPointer=true;
            Wake();pointer=next; InvalidateVisual();
        }
        void Wake() {
            long now=animationTime();
            if(animal!=null && now-lastActivity>=4200 && expression.Moving){settling=expression;releaseAt=now;}
            lastActivity=now;
        }
        void RestartExpression(long now) {
            boxBehavior.Reset(now); dial.Reset();
            if(animal==null && (down.Count!=0 || mouseButtons!=0))boxBehavior.Input(BoxGesture.None,now,true);
            expression=settling=new Expression(); releaseAt=-1000;
            lastActivity=lastFrame=now;
        }
        void BoxInput(BoxGesture kind,long now,int direction=1) {
            if(animal!=null || !boxAnimationEnabled)return;
            if(kind!=BoxGesture.Typing && (down.Count!=0 || now<keyboardGazeUntil))kind=BoxGesture.None;
            boxBehavior.Input(kind,now,down.Count!=0 || mouseButtons!=0,direction);
        }
        public void Reset() {
            Wake();
            down.Clear();heldKeyChord=false;strikes.Clear();leftReach.Strike=rightReach.Strike=null;mouseButtons=0;lastMouseUse=-5000;receivedPointer=false;
            leftPaw=restLeft;rightPaw=restRight;leftVelocity=rightVelocity=new Vector();
            Array.Clear(mouseFlash,0,3); InvalidateVisual();
            grip.Reset();wheel.Reset();eyeFollow=new Vector();headFollow=headDip=0;lastTap=-1000;
            gazeKey=-1;keyboardGazeUntil=0;lastMouseGaze=-1;
            if(octopus!=null)ResetOctopus(animationTime());
            floatingKeys.Clear();
            controlAltRecovery.Reset();
            RestartExpression(animationTime());
        }
        internal Vector GazeTarget(long time){
            // Keep the eyes on the keys between strokes; only ongoing mouse use takes over.
            bool watchingMouse=down.Count==0 && time>=keyboardGazeUntil
                && (mouseButtons!=0 || lastMouseGaze>=keyboardGazeUntil);
            Cap cap;
            Point target;
            if(watchingMouse)target=MouseCenter;
            else if(octopus!=null){
                if(!octopusAttention.TryTarget(out target) &&
                    !(octopusAttention.LooksAtFloatingKey(time) && TryGetFloatingGaze(time,out target)))
                    return new Vector();
            }else if(caps.TryGetValue(gazeKey,out cap))target=KeyCenter(cap);
            else return new Vector();
            double eyeHeight=animal==null?130:365+(172-365)*animalScale;
            Point eyes=octopus==null?new Point(petCenterX,eyeHeight):OctopusBaseCentre(BoardBounds)-new Vector(0,8);
            var direction=target-eyes;
            if(direction.LengthSquared<1)return new Vector();
            direction.Normalize();
            return direction;
        }
        internal void HandPreview(){
            if(animal!=null){
                lastMouseUse=animationTime();HandTargets(lastMouseUse,out leftPaw,out rightPaw);
                leftVelocity=rightVelocity=new Vector();
            }
            InvalidateVisual();
        }
        Expression NextExpression(long time,bool animate) {
            if(animal==null){
                if(boxAnimationEnabled!=animate){boxAnimationEnabled=animate;RestartExpression(time);}
                if(!animate)return new Expression();
                boxBehavior.Advance(time);
                return boxBehavior.Sample(time);
            }
            var next=animate?Expression.At(time,down.Count!=0 || mouseButtons!=0?0:time-lastActivity):new Expression();
            double relax=1-BoxMotion.Smooth((time-releaseAt)/210.0);
            next.Turn+=settling.Turn*relax; next.Gaze+=settling.Gaze*relax;
            if(animate)next.CloseBox(settling,time-releaseAt);
            next.Lift+=settling.Lift*relax;
            return next;
        }
        internal Expression CurrentExpression {get{return expression;}}
        internal MechanicalMotion PartsAt(long time, bool animate) {
            return animate ? expression.Parts.WithInput(dial.At(time),grip.PrimaryDepth(time)) : new MechanicalMotion();
        }
        internal BoxGesture CurrentBoxGesture {get{return boxBehavior.CurrentGesture;}}
        public void Tick() {
            long time=animationTime();
            if(octopus!=null)TickOctopus(time,SystemParameters.ClientAreaAnimation);
            if(AdvanceFloatingKeys(time))InvalidateVisual();
            if(wheel.Active(time) || wheel.Active(lastFrame) || (animal==null && (grip.Animating(time) || grip.Animating(lastFrame))))InvalidateVisual();
            if(mechanicalCharacter!=null && (dial.Turning(time) || dial.Turning(lastFrame)))InvalidateVisual();
            var next=NextExpression(time,SystemParameters.ClientAreaAnimation);
            double seconds=Math.Min(.25,Math.Max(0,time-lastFrame)/1000.0);lastFrame=time;
            ExpireStrikes(time);
            UpdateHands(time,seconds,SystemParameters.ClientAreaAnimation);
            if(SystemParameters.ClientAreaAnimation){
                double attention=down.Count>0 || mouseButtons!=0?1:1-Clamp((time-lastActivity-320)/520.0);
                Vector target=GazeTarget(time)*attention;
                bool responding=attention>0 || eyeFollow.Length+Math.Abs(headFollow)+Math.Abs(headDip)>.002;
                eyeFollow+=(target-eyeFollow)*(1-Math.Exp(-seconds*24));
                headFollow+=(eyeFollow.X-headFollow)*(1-Math.Exp(-seconds*(skin=="奶油熊"?5:8)));
                headDip+=(Expression.TapResponse(time-lastTap)-headDip)*(1-Math.Exp(-seconds*18));
                if(animal!=null || responding)InvalidateVisual();
            }
            if(expression.Moving || next.Moving || (mechanicalCharacter!=null && (expression.Parts.Moving || next.Parts.Moving))) {expression=next;InvalidateVisual();}
            long now=clock.ElapsedMilliseconds;

            for(int i=0;i<3;i++)if(mouseFlash[i]!=0 && mouseFlash[i]<=now){mouseFlash[i]=0;InvalidateVisual();}
        }
        internal static bool FollowHand(ref Point hand,ref Vector velocity,Point target,double seconds,bool returning){
            Vector offset=hand-target;
            if(offset.LengthSquared<.0004 && velocity.LengthSquared<.09){
                bool moved=hand!=target;hand=target;velocity=new Vector();return moved;
            }
            // Exact critically damped motion retains momentum when a new key interrupts a reach.
            double rate=returning?24:55, decay=Math.Exp(-rate*seconds);
            Vector impulse=velocity+rate*offset;
            hand=target+(offset+seconds*impulse)*decay;
            velocity=(velocity-rate*seconds*impulse)*decay;
            return true;
        }
        static readonly Pen armEdge=ArmPen("#67755f",10), armBase=ArmPen("#939f81",8), armLight=ArmPen("#b9c3a8",3);
        static Pen ArmPen(string color,double width) {
            var pen=new Pen(ColorBrush(color),width){StartLineCap=PenLineCap.Flat,EndLineCap=PenLineCap.Round};
            pen.Freeze();return pen;
        }
        static void Arm(DrawingContext dc,Point socket,bool left,Point wrist,double upperReach=0,Vector palm=default(Vector)) {
            int side=left?-1:1;
            var joint=new Point(socket.X-side*1.3,socket.Y);
            var curve=new StreamGeometry();
            using(var path=curve.Open()) {
                path.BeginFigure(joint,false,false);
                Point shoulder,forearm;
                ArmControls(socket,wrist,side,out shoulder,out forearm,upperReach,palm);
                path.BezierTo(shoulder,forearm,wrist,true,false);
            }
            dc.DrawGeometry(null,armEdge,curve);dc.DrawGeometry(null,armBase,curve);
            dc.PushTransform(new TranslateTransform(0,-1.3));dc.DrawGeometry(null,armLight,curve);dc.Pop();
        }
        internal static void ArmControls(Point socket,Point wrist,int side,out Point shoulder,out Point forearm,double upperReach=0,Vector palm=default(Vector)){
            double across=Math.Max(0,(socket.X-wrist.X)*side);
            double turn=Clamp(across/100);
            double drop=Math.Max(0,wrist.Y-socket.Y);
            double bend=Math.Min(50,21+Math.Abs(wrist.X-socket.X)*.17);
            // A single continuous sweep distributes the turn between the socket and wrist.
            shoulder=new Point(socket.X+side*bend*(1+.35*turn),socket.Y+4+drop*.92*turn);
            forearm=new Point(wrist.X+side*across*.47*turn,wrist.Y-25);
            shoulder.X+=(socket.X-shoulder.X)*.32*upperReach;
            shoulder.Y+=30*upperReach;
            forearm+=(wrist-palm*Math.Min(43,23+across*.12)-forearm)*upperReach;
        }
        internal double UpperReach(Point hand){
            var board=BoardBounds;
            double right=Clamp(((hand.X-board.Left)/board.Width-.38)/.27);
            double high=Clamp((.62-(hand.Y-board.Top)/board.Height)/.4);
            return right*high;
        }
        internal static Matrix KeyboardPalm(Point tip,Point socket,double upperReach){
            double angle=Math.Atan2(Math.Max(0,tip.X-socket.X),Math.Max(1,tip.Y-socket.Y))*180/Math.PI;
            var rotation=Matrix.Identity;
            rotation.RotateAt(-Math.Min(52,angle)*upperReach,tip.X,tip.Y);
            return rotation;
        }
        bool UsingMouse(long time){return mouseButtons!=0 || time-lastMouseUse<MouseReturnMs || wheel.Active(time);}
        bool Expired(Strike stroke,long time){
            if(down.Contains(stroke.Key))return false;
            if(stroke.ContactAt>=0)return time-stroke.ContactAt>=ContactMs;
            // One missed dispatcher frame must not swallow a lone press that ended before landing.
            if(!stroke.Superseded && (stroke==leftReach.Strike || stroke==rightReach.Strike))return false;
            // A newly chosen pending key may still be crossing the keyboard on a 30ms timer.
            if(leftReach.Strike==stroke && time-leftReach.Began<100)return false;
            if(rightReach.Strike==stroke && time-rightReach.Began<100)return false;
            return time-stroke.Time>=ReleaseMs;
        }
        void ExpireStrikes(long now){
            for(int i=strikes.Count-1;i>=0;i--)if(Expired(strikes[i],now)){strikes.RemoveAt(i);InvalidateVisual();}
        }
        void Goals(long time,out Strike left,out Strike right){
            left=right=null;bool oneHand=animal==null || UsingMouse(time);
            foreach(var stroke in strikes){
                if(Expired(stroke,time) || (stroke.Superseded && !down.Contains(stroke.Key)))continue;
                // After a tapped letter lands, a still-held chord key can reclaim the free hand.
                if(oneHand || stroke.Left){
                    if(left==null || stroke.ContactAt<0 || down.Contains(stroke.Key) || !down.Contains(left.Key))left=stroke;
                }else{
                    if(right==null || stroke.ContactAt<0 || down.Contains(stroke.Key) || !down.Contains(right.Key))right=stroke;
                }
            }
        }
        Point FreeRight(long time){
            if(animal==null)return MouseCenter;
            return UsingMouse(time)?MousePose(time,SystemParameters.ClientAreaAnimation).Tip:restRight;
        }
        internal void HandTargets(long time,out Point left,out Point right){
            Strike a,b;Goals(time,out a,out b);
            left=a==null?restLeft:KeyContactPoint(a.Key);
            right=b==null?FreeRight(time):KeyContactPoint(b.Key);
        }
        void SelectReach(Reach reach,Strike goal,bool isLeft,Point position,long now){
            if(reach.Strike==goal)return;
            var current=reach.Strike;
            bool oneHand=animal==null || UsingMouse(now);
            if(current!=null && current.ContactAt<0 && strikes.Contains(current)
                && !(goal!=null && Modifier(current.Key) && !Modifier(goal.Key))
                && isLeft==(oneHand || current.Left) && now-reach.Began<95 && !Expired(current,now))return;
            if(goal==null){reach.Strike=null;return;}
            reach.Begin(goal,position,KeyContactPoint(goal.Key),now);
        }
        void SelectReaches(long now){
            Strike a,b;Goals(now,out a,out b);
            SelectReach(leftReach,a,true,leftPaw,now);SelectReach(rightReach,b,false,rightPaw,now);
        }
        bool AdvanceHand(Reach reach,ref Point hand,ref Vector velocity,Point rest,bool returning,long now,double seconds,bool animate){
            if(reach.Strike==null){
                if(animate)return FollowHand(ref hand,ref velocity,rest,seconds,returning);
                bool changed=hand!=rest;hand=rest;velocity=new Vector();return changed;
            }
            var strike=reach.Strike;var target=KeyContactPoint(strike.Key);
            double progress=animate?Clamp((now-reach.Began)/reach.Duration):1;
            double ease=progress*progress*(3-2*progress);
            Point next=reach.From+(target-reach.From)*ease;
            if(progress<1)next.Y-=Math.Min(6,caps[strike.Key].Rect.Height*.42)*Math.Sin(Math.PI*progress);
            else next=target;
            bool contact=progress>=1 && strike.ContactAt<0;
            if(contact){
                strike.ContactAt=now;
                if(skin=="工具箱" && !Modifier(strike.Key))FloatKey(strike.Key,target,now);
            }
            bool moved=next!=hand;
            velocity=seconds>0 && progress<1?(next-hand)/seconds:new Vector();hand=next;
            return moved || contact;
        }
        void UpdateHands(long now,double seconds,bool animate){
            SelectReaches(now);
            bool moved=AdvanceHand(leftReach,ref leftPaw,ref leftVelocity,restLeft,true,now,seconds,animate);
            if(animal!=null){
                Point free=FreeRight(now);
                moved|=AdvanceHand(rightReach,ref rightPaw,ref rightVelocity,free,free==restRight,now,seconds,animate);
            }
            // Start the next reach at this contact, keeping this frame at its exact landing point.
            if(moved){SelectReaches(now);InvalidateVisual();}
        }
        void DrawClickRing(DrawingContext dc,int button,Point centre) {
            Brush signal=button==1?ColorBrush("#479bce"):orange;
            if(button==1)dc.PushTransform(new RotateTransform(MouseGrip.RightRingAngle,centre.X,centre.Y));
            dc.DrawEllipse(null,new Pen(signal,1.3*mouseScale),centre,3.6*mouseScale,(button==1?3.6*MouseGrip.RightRingAspect:2.7)*mouseScale);
            if(button==1)dc.Pop();
        }
        void DrawKeyboard(DrawingContext dc){
            dc.DrawDrawing(board);
            if(strikes.Count==0 && (octopusKeys==null || (octopusKeys.ContactCount==0 && down.Count==0)))return;
            foreach(var cap in keycaps){
                if(KeycapLit(cap.Id))DrawCap(dc,cap,true);
                else if(Modifier(cap.Id) && IsPressed(cap.Id))DrawModifierHold(dc,cap);
            }
        }
        void DrawMouseShell(DrawingContext dc,MouseGrip.Pose pose,long now,bool animate){
            dc.DrawImage(mouse,pose.Shell);
            wheel.Draw(dc,pose.Shell,now,animate,displayScale);
        }
        protected override void OnRender(DrawingContext dc) {
            base.OnRender(dc);
            dc.PushTransform(new MatrixTransform(petScale,0,0,petScale,-canvasLeft*petScale,-canvasTop*petScale));
            bool animate=SystemParameters.ClientAreaAnimation;
            if(octopus!=null){
                DrawKeyboard(dc);
                long now=animationTime();
                DrawOctopus(dc,now,animate);
                DrawFloatingKeys(dc,now,animate);
                dc.Pop();
                return;
            }
            bool box=animal==null;
            var pose=animate?expression:new Expression();
            if(animate){
                pose.Gaze=Math.Max(-1,Math.Min(1,pose.Gaze+.92*eyeFollow.X));
                pose.GazeDown=eyeFollow.Y;
                pose.Turn+=.62*headFollow;
                if(box)pose.Lift-=.47*headDip;
            }
            var placement=Character.Placement(pose);
            placement.Translate(petCenterX-269,0);
            Point l=leftPaw,r=rightPaw;
            var posture=box?Matrix.Identity:Animal.Posture(l,r,restLeft,restRight);
            if(!box){
                posture.ScaleAt(animalScale,animalScale,Animal.Center,365);
                posture.Translate(petCenterX-Animal.Center,0);
            }
            double upperReach=box?UpperReach(l):0;
            if(box){
                double reach=SystemParameters.ClientAreaAnimation?Math.Max(-1,Math.Min(1,(l.X-restLeft.X)/135)):0;
                placement.RotateAt(2*reach,petCenterX,182);
                double lead=SystemParameters.ClientAreaAnimation?Math.Max(-12,Math.Min(12,leftVelocity.X*.016))*upperReach:0;
                double cross=Clamp((l.X+lead-petCenterX)/110);
                double room=Math.Max(0,MouseCenter.X-petCenterX-118);
                placement.Translate(10*reach+Math.Min(32,room*.55)*cross+Math.Min(9,room*.12)*upperReach,0);
            }else{
                animal.Draw(dc,pose,animate?animationTime():0,animate?headDip:0,posture);
            }
            DrawKeyboard(dc);
            var left=new Rect(l.X-24*52.5/110,l.Y-32*148.5/149,24,32);
            var socket=Character.Socket(placement,true);
            var palm=KeyboardPalm(l,socket,upperReach);
            var leftWrist=palm.Transform(new Point(left.X+left.Width*.5,left.Y+left.Height*.12));
            long mouseTime=animationTime();
            var gripPose=MousePose(mouseTime,animate);
            var keyHand = new MechanicalCharacter.HandPose();
            var mouseHand = new MechanicalCharacter.MouseHandPose();
            if(box){
                if(mechanicalCharacter!=null){
                    placement=MechanicalCharacter.Placement(pose,petCenterX,l,restLeft);
                    var parts=PartsAt(mouseTime,animate);
                    mechanicalCharacter.Draw(dc,placement,pose,parts);
                    var stroke=leftReach.Strike;
                    double age=animate && stroke!=null && stroke.ContactAt>=0 ? mouseTime-stroke.ContactAt : -1;
                    keyHand=MechanicalCharacter.KeyboardHand(l-restLeft,age);
                    mouseHand=MechanicalCharacter.MouseHand(2*pointer.X-1,gripPose);
                    mechanicalCharacter.Arm(dc,placement,true,keyHand.Wrist(l));
                    mechanicalCharacter.Arm(dc,placement,false,mouseHand.Wrist);
                }else{
                character.Draw(dc,placement,pose);
                Arm(dc,Character.Socket(placement,false),false,gripPose.Wrist);
                Arm(dc,socket,true,leftWrist,upperReach,palm.Transform(new Vector(0,1)));
                character.SocketLip(dc,placement,true);character.SocketLip(dc,placement,false);
                }
            }
            DrawMouseShell(dc,gripPose,mouseTime,animate);
            if(mechanicalCharacter!=null){
                for(int button=0;button<3;button++) if(gripPose.Pressure(button)>=.999)
                    DrawClickRing(dc,button,gripPose.Button(button));
            }else if(gripPose.ContactButton>=0 && (box || (r-gripPose.Tip).Length<3)){
                DrawClickRing(dc,gripPose.ContactButton,gripPose.Button(gripPose.ContactButton));
            }
            if(box){
                if(mechanicalCharacter!=null){
                    mechanicalCharacter.DrawMouseHand(dc,mouseHand);
                    mechanicalCharacter.Hand(dc,l,keyHand);
                }else{
                dc.DrawImage(paw,gripPose.Hand);
                dc.PushTransform(new MatrixTransform(palm));dc.DrawImage(paw,left);dc.Pop();
                }
            }
            else{
                animal.Foreleg(dc,true,l,posture,SystemParameters.ClientAreaAnimation?leftVelocity:new Vector());
                animal.Foreleg(dc,false,r,posture,SystemParameters.ClientAreaAnimation?rightVelocity:new Vector());
            }
            if(skin=="工具箱")DrawFloatingKeys(dc,mouseTime,animate);
            dc.Pop();
        }
    }
}
