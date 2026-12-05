using System;
using System.Windows;
using System.Windows.Media;

namespace Gerson.InputPet {
    internal enum OctopusMotion { Gesture, Key, Ready, Swing, Spin }

    internal sealed class OctopusArt {
        const double Degrees = Math.PI / 180;
        const double UnitWidth = 100;
        static readonly double[] SixAngles = { -70, 70, -46, 46, -21, 21 };
        // Each half has an outer pair and an inner pair, mirrored left and right.
        const int RearArmCount = 4;
        static readonly double[] EightAngles = { -112, 112, -148, 148, -60, 60, -29, 29 };
        static readonly double[] EightLatitudes = { 15, 15, 44, 44, 29, 29, 54, 54 };
        static readonly double[] EightCalibers = { 1.62, 1.68, 1.75, 1.72 };
        static readonly double[] ReadyHooks = { .97, -.48, .95, .49 };
        static readonly double[] ReadyExitSlopes = { -1.24, -1.05, .26, .54 };

        static readonly Brush black = Solid(34, 34, 36);
        static readonly Brush shadow = Solid(52, 51, 50);
        static readonly Brush olive = Solid(123, 136, 116);
        static readonly Brush highlight = Solid(235, 220, 185);
        static readonly Brush brass = Solid(143, 90, 55);
        static readonly Brush brassLight = Solid(219, 165, 103);
        static readonly Brush gold = Solid(255, 207, 112);
        static readonly Brush eyeBacking = Linear(Color.FromRgb(255, 239, 186), Color.FromRgb(230, 194, 112));
        static readonly Brush eyeInk = Solid(62, 42, 38);
        static readonly Brush steel = Solid(109, 110, 109);
        static readonly Brush steelLight = Solid(172, 171, 161);
        static readonly Brush shadowGlass = Solid(50, 50, 57);
        static readonly Brush inkGlow = Solid(255, 170, 60, 40);
        static readonly Brush shell = Radial(new Point(.36,.18), (Color)ColorConverter.ConvertFromString("#F4E5CD"),
                                              (Color)ColorConverter.ConvertFromString("#DFC4A5"),
                                              (Color)ColorConverter.ConvertFromString("#A17F68"));
        static readonly Brush rim = Linear(Color.FromRgb(211, 204, 189), Color.FromRgb(84, 74, 75));
        static readonly Brush lens = Radial(new Point(.34,.19), Color.FromRgb(79, 78, 84),
                                             Color.FromRgb(52, 52, 59), Color.FromRgb(31, 30, 35));
        static readonly Brush sage = Linear(Color.FromRgb(177, 187, 162), Color.FromRgb(104, 119, 101));
        static readonly Brush barrel = Linear(Color.FromRgb(139, 137, 129), Color.FromRgb(66, 64, 64));
        static readonly Brush lightSpec = Solid(250, 242, 219, 96);
        static readonly Brush glassSpec = Solid(255, 255, 255, 39);
        static readonly Pen bodyEdge = RoundPen(black, 1.65);
        static readonly Pen partEdge = RoundPen(shadow, .65);
        static readonly Pen thinLight = RoundPen(highlight, .65);
        static readonly Pen capEdge = RoundPen(brassLight, .7);
        static readonly Pen darkSeam = RoundPen(brass, .72);
        static readonly Pen pincerEdge = RoundPen(black, .65);
        static readonly Pen cable = RoundPen(shadow, 2.1);
        static readonly Pen cableLight = RoundPen(steelLight, .7);
        static readonly Pen eightCable = RoundPen(shadow, 3);
        static readonly Pen eightCableLight = RoundPen(steelLight, .90);
        static readonly Pen linkSeam = RoundPen(shadow, .48);
        static readonly Pen shellAccent = RoundPen(olive, 1.05);
        static readonly Pen lensAccent = RoundPen(glassSpec, 1.2);
        static readonly Brush sleepyGold = Solid(225, 174, 94);
        static readonly Brush mouthGlint = Solid(255, 239, 184);

        static readonly EllipseGeometry bodyClip = Circle(49.35);
        static readonly Geometry crown = Outline(new Point(-43,-22), path => {
            path.BezierTo(new Point(-39,-36), new Point(-23,-47), new Point(-6,-49), true, true);
            path.BezierTo(new Point(-1,-48), new Point(-5,-39), new Point(-12,-36), true, true);
            path.BezierTo(new Point(-19,-34), new Point(-23,-29), new Point(-29,-24), true, true);
            path.BezierTo(new Point(-34,-27), new Point(-38,-26), new Point(-43,-22), true, true);
        });
        static readonly Geometry glassReflection = Outline(new Point(-27,-19), path => {
            path.BezierTo(new Point(-23,-26), new Point(-12,-31), new Point(-4,-31), true, true);
            path.LineTo(new Point(-3,-26), true, true);
            path.BezierTo(new Point(-12,-24), new Point(-18,-21), new Point(-24,-16), true, true);
        });
        static readonly Geometry smile = Outline(new Point(-4.4,6.5), path => {
            path.QuadraticBezierTo(new Point(0,7.8), new Point(4.4,6.5), true, true);
            path.QuadraticBezierTo(new Point(4.2,12.3), new Point(0,12.5), true, true);
            path.QuadraticBezierTo(new Point(-4.2,12.3), new Point(-4.4,6.5), true, true);
        });
        static readonly Brush faceHaze = EyeHaze();
        static readonly Geometry frontJaw = Jaw(-1);
        static readonly Geometry backJaw = Jaw(1);
        static readonly string[][] eyes = {
            new[] {"0011100", "0100010", "1000001"},
            new[] {"0011100", "0111110", "1100011"},
            new[] {"1100011", "0111110", "0000000"},
            new[] {"001100", "011110", "011110", "001100"},
            new[] {"0000000", "1100011", "0011100"},
            new[] {"1000001", "0111110"},
            new[] {"0011100", "0100010", "0100010", "0011100"},
            new[] {"0011100", "0111110", "1100011", "1000001"}
        };

        static readonly string[] curiousEye = { "00100", "01110", "00100" };
        static readonly string[] smallPixelLine = { "11" };
        // Mouths are indexed by the same expression as the eye patterns above.
        static readonly string[][] eightMouths = {
            new[] { "10001", "11011", "01110" },              // Smile
            new[] { "1000001", "1111111", "0111110", "0011100" }, // Grin
            new[] { "11111" },                               // Focus
            new[] { "0110", "1001", "1001", "1001", "0110" },    // Surprise
            smallPixelLine,                                    // Pursed lips
            new[] { "00001", "10011", "01110" },              // Smirk
            new[] { "110", "101", "011" },                    // Curiosity
            new[] { "1000001", "1222221", "1111111", "0111110" }  // Toothier grin
        };
        static readonly string[] yawningMouth = {
            "01110", "11011", "10001", "10001", "10001", "01110"
        };

        readonly double[] angles;

        internal OctopusArt(int armCount) {
            if (armCount != 6 && armCount != 8) throw new ArgumentOutOfRangeException("armCount");
            angles = armCount == 6 ? SixAngles : EightAngles;
        }

        internal double ArmAzimuth(double yaw, int arm) {
            return angles[arm] * Degrees + yaw;
        }

        internal bool Front(double yaw, int arm) {
            return Math.Cos(ArmAzimuth(yaw, arm)) >= 0;
        }

        internal Point Socket(Point center, double width, double yaw, int arm, double roll=0) {
            double phase = ArmAzimuth(yaw, arm);
            Vector fromCenter;
            if (angles.Length == 6) {
                fromCenter = new Vector(.467*Math.Sin(phase), .122+.321*Math.Cos(phase))*width;
            } else {
                double latitude=EightLatitudes[arm]*Degrees;
                fromCenter = new Vector(Math.Cos(latitude)*Math.Sin(phase),Math.Sin(latitude))*(.478*width);
            }
            return center + (roll==0 ? fromCenter : Rotate(fromCenter,roll*Degrees));
        }

        internal void DrawBody(DrawingContext dc, Point center, double width, double yaw,
                               double blink, int expression, double gazeX=0, double gazeY=0,
                               double sleep=0, double yawn=0, double roll=0) {
            if(roll!=0)dc.PushTransform(new RotateTransform(roll,center.X,center.Y));
            dc.PushTransform(new MatrixTransform(width / UnitWidth, 0, 0, width / UnitWidth, center.X, center.Y));
            dc.DrawEllipse(shell, bodyEdge, new Point(), 49.2, 49.2);
            dc.PushClip(bodyClip);
            double facing = Math.Cos(yaw);
            if (facing > .03) DrawFront(dc,Math.Sin(yaw),facing,blink,expression,gazeX,gazeY,angles.Length==8,sleep,yawn);
            if (facing < -.03) DrawBack(dc, -Math.Sin(yaw), -facing);
            dc.Pop();
            dc.DrawEllipse(null, bodyEdge, new Point(), 49.2, 49.2);
            dc.Pop();
            if(roll!=0)dc.Pop();
        }

        static void DrawFront(DrawingContext dc,double offset,double facing,double blink,int expression,
                              double gazeX,double gazeY,bool eight,double sleep,double yawn) {
            dc.PushTransform(new MatrixTransform(facing, 0, 0, 1, offset * 35, 0));
            dc.DrawGeometry(sage, partEdge, crown);
            dc.DrawEllipse(lightSpec, null, new Point(-1,-44.1), 8.2, 1.42);
            dc.DrawLine(darkSeam, new Point(25,-28), new Point(36,-37));
            dc.DrawLine(darkSeam, new Point(33,-16), new Point(47,-21));
            dc.DrawLine(darkSeam, new Point(-35,-15), new Point(-47,-19));
            dc.DrawLine(darkSeam, new Point(-15,37), new Point(-12,48));
            dc.DrawLine(darkSeam, new Point(15,37), new Point(12,48));
            dc.DrawLine(shellAccent, new Point(-13.8,41.5), new Point(-12.5,46.5));
            dc.DrawLine(shellAccent, new Point(13.8,41.5), new Point(12.5,46.5));
            DrawRivet(dc, new Point(-20,-39), 1.7);
            DrawRivet(dc, new Point(16,-40), 1.7);
            DrawRivet(dc, new Point(30,-31), 1.45);
            var faceCenter = new Point(0,eight ? -5 : -1);
            dc.DrawEllipse(rim, bodyEdge, faceCenter, eight ? 35.4 : 39.2, eight ? 35.4 : 39.2);
            dc.DrawEllipse(shadowGlass, partEdge, faceCenter, eight ? 33.4 : 36.8, eight ? 33.2 : 36.6);
            dc.DrawEllipse(lens, partEdge, faceCenter, eight ? 31.5 : 34.6, eight ? 31.4 : 34.5);
            dc.DrawGeometry(glassSpec, null, glassReflection);
            dc.DrawLine(lensAccent, new Point(23,21), new Point(19,25));
            DrawRivet(dc, new Point(-37.2,-1), 1.43);
            DrawRivet(dc, new Point(37.2,-1), 1.43);
            DrawRivet(dc, new Point(-7.5,42), 1.65);
            DrawRivet(dc, new Point(7.5,42), 1.65);
            dc.PushTransform(new TranslateTransform(Math.Max(-1, Math.Min(1, gazeX))*2.8,
                                                    Math.Max(-1, Math.Min(1, gazeY))*2.3));
            if(eight)DrawEightFace(dc,blink,expression,sleep,yawn);
            else DrawExpression(dc,blink,expression);
            dc.Pop();
            dc.Pop();
        }

        static void DrawBack(DrawingContext dc, double offset, double facing) {
            dc.PushTransform(new MatrixTransform(facing, 0, 0, 1, offset * 34, 0));
            dc.DrawEllipse(rim, partEdge, new Point(0,-.8), 33, 34);
            dc.DrawEllipse(sage, partEdge, new Point(0,-.8), 29.6, 30.5);
            dc.DrawEllipse(shell, partEdge, new Point(0,-.8), 24.5, 25.3);
            for (int i = -2; i <= 2; i++) {
                double halfWidth = 12.8 - Math.Abs(i) * 1.8;
                var slot = new Rect(-halfWidth, i * 3.1 - 2.8, halfWidth * 2, 1.42);
                dc.DrawRoundedRectangle(shadow, null, slot, .5, .5);
            }
            DrawRivet(dc, new Point(0,-24), 2.0);
            DrawRivet(dc, new Point(19,16), 1.8);
            DrawRivet(dc, new Point(-19,16), 1.8);
            dc.DrawRoundedRectangle(black, null, new Rect(-6,17,12,3), 1.4, 1.4);
            dc.DrawRoundedRectangle(gold, null, new Rect(-2.4,17.9,4.8,1.2), .6, .6);
            dc.Pop();
        }

        static void DrawRivet(DrawingContext dc, Point center, double radius) {
            dc.DrawEllipse(shadow, null, center, radius, radius);
            dc.DrawEllipse(rim, null, center, radius * .73, radius * .73);
            dc.DrawEllipse(lightSpec, null, center + new Vector(-radius*.23,-radius*.24), radius*.29, radius*.22);
        }

        static void DrawExpression(DrawingContext dc, double blink, int expression) {
            int index = Math.Max(0, Math.Min(eyes.Length - 1, expression));
            DrawEye(dc, new Point(-13.4,-2.0), eyes[index], blink);
            DrawEye(dc, new Point(13.4,-2.0), index == 5 ? eyes[0] : index == 6 ? curiousEye : eyes[index], blink);
            var glow = new Point(0,9.3);
            dc.DrawEllipse(inkGlow, null, glow, index == 1 || index == 7 ? 7.6 : 5.7, 4.6);
            switch (index) {
                case 2:
                case 4:
                    dc.DrawRoundedRectangle(gold, null, new Rect(-2.6,8.2,5.2,1.25), .35, .35);
                    break;
                case 3:
                    dc.DrawEllipse(gold, null, glow, 2.0, 3.5);
                    break;
                case 6:
                    dc.DrawEllipse(gold, null, glow + new Vector(1.4,0), 1.45, 2.2);
                    break;
                default:
                    bool broad = index == 1 || index == 7;
                    dc.PushTransform(new ScaleTransform(broad ? 1.24 : .92, broad ? 1.08 : .86, 0,7.6));
                    dc.DrawGeometry(gold, null, smile);
                    if (index == 7)
                        dc.DrawRoundedRectangle(lightSpec, null, new Rect(-2.8,7.7,5.6,1.1), .35, .35);
                    dc.Pop();
                    break;
            }
        }


        static void DrawEightFace(DrawingContext dc,double blink,int expression,double sleep,double yawn){
            double sleepy=BoxMotion.Smooth(Math.Max(sleep,yawn)*2.2);
            if(sleepy<1){
                if(sleepy>0)dc.PushOpacity(1-sleepy);
                DrawEightExpression(dc,blink,expression);
                if(sleepy>0)dc.Pop();
            }
            if(sleepy<=0)return;

            dc.PushOpacity(sleepy);
            dc.PushOpacity(.42+.22*yawn);
            dc.DrawEllipse(faceHaze,null,new Point(0,-.3),24,9);
            dc.Pop();
            double eyelid=Math.Max(.45,sleep);
            DrawSleepEye(dc,new Point(-12.3,-.9),eyelid);
            DrawSleepEye(dc,new Point(12.3,-.9),eyelid);
            DrawSleepMouth(dc,yawn);
            dc.Pop();
        }

        static void DrawSleepEye(DrawingContext dc,Point center,double eyelid){
            const int pixels=7;
            const double pitch=1.52;
            double opening=1-eyelid;
            double lidY=center.Y+1.52*eyelid;
            for(int column=0;column<pixels;column++){
                bool edge=column==0 || column==pixels-1;
                double x=center.X+(column-3)*pitch-.65;
                double y=lidY+(edge?-.40:0);
                dc.DrawRoundedRectangle(sleepyGold,null,new Rect(x,y,1.30,1.25),.19,.19);
                if(opening>.03 && column>0 && column<pixels-1){
                    double height=1.1*opening;
                    dc.DrawRoundedRectangle(sleepyGold,null,new Rect(x,y-.35-2.8*opening,1.30,height),.16,.16);
                }
            }
        }

        static void DrawSleepMouth(DrawingContext dc, double yawn) {
            double open = BoxMotion.Smooth(yawn);
            if (open < 1) {
                dc.PushOpacity(1 - open);
                DrawPixelMouth(dc, new Point(0, 10.4), smallPixelLine, sleepyGold);
                dc.Pop();
            }
            if (open <= .01) return;

            dc.PushOpacity(open);
            double scale = .5 + .5 * open;
            dc.PushTransform(new ScaleTransform(scale, scale, 0, 10.0));
            DrawPixelMouth(dc, new Point(0, 10.0), yawningMouth, gold);
            dc.Pop();
            dc.Pop();
        }

        static void DrawEightExpression(DrawingContext dc, double blink, int expression) {
            int pose = Math.Max(0, Math.Min(eyes.Length - 1, expression));
            dc.DrawEllipse(faceHaze, null, new Point(0,-1.4), 26, 10.5);
            var right = pose == 5 ? eyes[0] : pose == 6 ? curiousEye : eyes[pose];
            DrawEye(dc, new Point(-12.3,-2.6), eyes[pose], blink, true);
            DrawEye(dc, new Point(12.3,-2.6), right, blink, true);

            var mouthCenter = new Point(pose == 6 ? 1.55 : 0, 9.7);
            DrawPixelMouth(dc, mouthCenter, eightMouths[pose], gold);
            if (pose == 7) {
                DrawPixelMouth(dc, new Point(-8.4, 7), smallPixelLine, inkGlow);
                DrawPixelMouth(dc, new Point(8.4, 7), smallPixelLine, inkGlow);
            }
        }

        static void DrawPixelMouth(DrawingContext dc, Point center, string[] pattern, Brush fill) {
            const double pitch = 1.75;
            const double size = 1.45;
            var origin = center - new Vector(
                ((pattern[0].Length - 1) * pitch + size) * .5,
                ((pattern.Length - 1) * pitch + size) * .5);
            for (int row = 0; row < pattern.Length; row++) {
                for (int column = 0; column < pattern[row].Length; column++) {
                    char pixel = pattern[row][column];
                    if (pixel == '0') continue;

                    var tile = new Rect(origin.X + column * pitch, origin.Y + row * pitch, size, size);
                    dc.DrawRectangle(pixel == '2' ? mouthGlint : fill, null, tile);
                }
            }
        }

        static void DrawEye(DrawingContext dc, Point center, string[] pattern, double blink, bool eight=false) {
            double height = 1 - Math.Max(0, Math.Min(1, blink)) * .80;
            const double pitch = 1.75;
            var origin = center - new Vector(pattern[0].Length * pitch * .5, pattern.Length * height * pitch * .5);
            var band = new Rect(center.X-7.9,center.Y-5.12,15.8,10.24);
            if(!eight) {
                dc.DrawRoundedRectangle(inkGlow, null, new Rect(band.X-.85,band.Y-.65,band.Width+1.7,band.Height+1.3), 3.8,3.8);
                dc.DrawRoundedRectangle(eyeBacking, null, band, 3.15,3.15);
            }
            for (int row = 0; row < pattern.Length; row++)
                for (int col = 0; col < pattern[row].Length; col++) {
                    if (pattern[row][col] != '1') continue;
                    var box = new Rect(origin.X + col*pitch, origin.Y + row*pitch*height, 1.51, 1.53*height);
                    dc.DrawRoundedRectangle(eight ? gold : eyeInk, null, box, .24, .24*height);
                }
        }

        internal void DrawSocket(DrawingContext dc, Point center, double width, double yaw,
                                 int arm, double extension,double roll=0) {
            double phase = ArmAzimuth(yaw, arm);
            double facing = Math.Cos(phase);
            if (facing < 0) return;
            if(roll!=0)dc.PushTransform(new RotateTransform(roll,center.X,center.Y));
            Point socket = Socket(center, width, yaw, arm);
            double scale = width / UnitWidth;
            double compression = .50 + .50 * facing;
            bool eight = angles.Length == 8;
            double radius = eight ? 5.35 : 4.8;
            Vector radial=socket-center;
            if(radial.LengthSquared<.0001)radial=new Vector(0,1);
            radial.Normalize();
            if (eight) {
                compression=.12+.88*facing*Math.Cos(EightLatitudes[arm]*Degrees);
                dc.PushTransform(new MatrixTransform(radial.X*scale*compression,radial.Y*scale*compression,
                                                    -radial.Y*scale,radial.X*scale,socket.X,socket.Y));
                dc.DrawEllipse(shell, null, new Point(-.28,0), radius+.7,radius+.2);
            } else {
                dc.PushTransform(new MatrixTransform(scale*compression, 0, 0, scale, socket.X, socket.Y));
            }
            dc.DrawEllipse(shadow, null, new Point(), radius, radius);
            dc.DrawEllipse(brass, capEdge, new Point(), radius-.75, radius-.75);
            dc.DrawEllipse(black, null, new Point(), radius-1.72, radius-1.72);
            if (extension <= .035) {
                dc.DrawEllipse(barrel, null, new Point(), 2.47, 2.47);
                dc.DrawLine(cableLight, new Point(-1.45,-.3), new Point(1.4,-.3));
            }
            dc.Pop();
            if(roll!=0)dc.Pop();
        }

        internal void DrawArm(DrawingContext dc, Point socket, Point tip, int arm,
                              double aperture, double wristAngle, double keyPitch,
                              OctopusMotion motion=OctopusMotion.Gesture, double flex=0, double extension=1,
                              double gripperSize=1,double travellingBend=0) {
            if (extension <= 0) return;
            double scale = ArmScale(keyPitch);
            Vector turn;
            var path = BuildArmPath(socket,tip,arm,wristAngle,scale,motion,flex,gripperSize,out turn);
            if(path==null)return;
            if(travellingBend>0 && travellingBend<1)BendAlongArm(path,arm,scale,travellingBend);
            DrawPath(dc,path,extension,scale,arm,aperture,turn,gripperSize);
        }

        static void BendAlongArm(Point[] path,int arm,double scale,double progress){
            Vector direction=path[path.Length-1]-path[0];
            double length=direction.Length;
            double side=arm%2==0?-1:1;
            var outward=new Vector(-direction.Y,direction.X)/length;
            double magnitude=-side*Math.Min(9*scale,length*.085)*Math.Sin(Math.PI*progress);
            double bend=.13+.72*progress;
            int wrist=path.Length-2;
            // The flex travels down the links. The shoulder, wrist and contact target stay pinned.
            for(int i=1;i<wrist;i++){
                double distance=i/(double)wrist;
                double envelope=BoxMotion.Smooth(1-Math.Abs(distance-bend)*3.4);
                path[i]+=outward*(magnitude*envelope*Math.Sin(Math.PI*distance));
            }
        }

        internal Point ArmEndAt(Point socket, Point tip, int arm, double wristAngle,
                                double keyPitch, OctopusMotion motion, double flex, double extension,
                                double gripperSize) {
            if (extension <= 0) return socket;
            if (extension >= 1) return tip;
            Vector turn;
            var path = BuildArmPath(socket,tip,arm,wristAngle,ArmScale(keyPitch),motion,flex,gripperSize,out turn);
            if(path==null)return socket;
            var distances=PathDistances(path);
            double length=distances[distances.Length-1]*extension;
            return length<1.1?socket:RoutePoint(path,distances,length);
        }

        static double ArmScale(double keyPitch) {
            return Math.Max(.14,keyPitch/18.0);
        }

        Point[] BuildArmPath(Point socket, Point tip, int arm, double wristAngle,
                             double scale, OctopusMotion motion, double flex, double gripperSize,out Vector turn) {
            Vector travel=tip-socket;
            double length=travel.Length;
            turn=new Vector(0,1);
            if(length<1.1)return null;

            int pair=arm/2;
            double side=arm%2==0?-1:1;
            bool rear=angles.Length==8 && arm<RearArmCount;
            Vector heading=travel/length;
            Vector arrival;
            Point first;
            double approach;
            if(motion==OctopusMotion.Key){
                // Give short taps an elbow, and let long reaches bow before the vertical landing.
                double longReach=BoxMotion.Smooth((length/scale-135)/325);
                double spread=Math.Min(length*.42,(rear?49:33)*scale+longReach*24*scale);
                double forward=Math.Min(length*.20,(31+longReach*29)*scale);
                var outlet=new Vector(side, rear?.29:1.12);
                outlet.Normalize();
                first=socket+outlet*spread+heading*forward+new Vector(side*scale*38*longReach,0);
                arrival=turn;
                approach=Math.Min(length*.36,(34+longReach*46)*scale);
                if(flex<1){
                    // A waiting claw uncoils toward the cap before committing to a vertical landing.
                    Vector waiting=Rotate(heading,side*ReadyHooks[pair]*.93);
                    turn=arrival=Rotate(waiting,Vector.AngleBetween(waiting,arrival)*Degrees*flex);
                    first+=new Vector(side,-.48)*Math.Min(length*.35,22*scale)*(1-flex);
                    approach+=(1-flex)*Math.Min(length*.16,12*scale);
                }
            }else if(motion==OctopusMotion.Spin){
                // Bend behind the sweep of the rotating shoulder, regardless of its original side.
                arrival=Rotate(heading,-.48*flex);
                turn=Rotate(arrival,wristAngle);
                first=socket+Rotate(heading,.62*flex)*Math.Min(length*.64,58*scale);
                approach=Math.Min(length*.44,40*scale);
            }else{
                double hook=motion==OctopusMotion.Ready?ReadyHooks[pair]*(.76+.43*flex):
                    motion==OctopusMotion.Swing?.62*flex:-.58+.56*flex;
                arrival=Rotate(heading,side*hook);
                turn=Rotate(arrival,wristAngle);
                double lift=motion==OctopusMotion.Ready?ReadyExitSlopes[pair]:
                    motion==OctopusMotion.Swing?1.04:.08;
                var outlet=new Vector(side,lift);
                outlet.Normalize();
                double elbow=Math.Min(length*.78,(rear?77:61)*scale);
                var departure=heading*(motion==OctopusMotion.Swing?.63:.30)+outlet;
                departure.Normalize();
                first=socket+departure*elbow;
                double curlSpan=motion==OctopusMotion.Ready && pair==1?.44:.59;
                approach=Math.Min(length*(curlSpan+flex*.10),57*scale);
            }
            Point wrist=tip-turn*(8.2*GripperScale(length,scale,gripperSize));
            Point last=wrist-arrival*approach;
            if(motion==OctopusMotion.Ready && pair==2)
                last.Y=Math.Max(last.Y,socket.Y+5*scale);
            return SampleArmPath(socket,first,last,wrist,tip);
        }

        static Vector Rotate(Vector vector,double radians){
            double cos=Math.Cos(radians),sin=Math.Sin(radians);
            return new Vector(vector.X*cos-vector.Y*sin,vector.X*sin+vector.Y*cos);
        }

        static Point[] SampleArmPath(Point socket,Point first,Point last,Point wrist,Point tip){
            const int steps=32;
            var path=new Point[steps+2];
            for(int i=0;i<=steps;i++)path[i]=Curve(socket,first,last,wrist,i/(double)steps);
            path[steps+1]=tip;
            return path;
        }


        internal void DrawMouseArm(DrawingContext dc, Point socket, Point contact, Rect keyboard,
                                   double keyPitch, double extension,int arm) {
            if(extension<=0 || (contact-socket).LengthSquared<1.21)return;
            double scale=ArmScale(keyPitch);
            var path=MouseArmPath(socket,contact,keyboard,scale);
            if(keyboard.IsEmpty){
                DrawPath(dc,path,extension,scale,arm,.25);
                return;
            }

            // A shoulder can be dragged over the keyboard itself. Mask any overlapping links there.
            var bounds=new Rect(socket,contact);
            foreach(Point point in path)bounds.Union(point);
            bounds.Inflate(12*scale,12*scale);
            dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(bounds),
                                             new RectangleGeometry(keyboard)));
            DrawPath(dc,path,extension,scale,arm,.25);
            dc.Pop();
        }

        const int MouseSpanSteps=20;

        internal static Point[] MouseArmPath(Point socket,Point contact,Rect keyboard,double scale){
            Point[] direct=DirectMousePath(socket,contact,scale);
            if(keyboard.IsEmpty)return direct;

            // Leave space for the sleeve as well as its centreline. The tip still lands on the button.
            double clearance=Math.Min(5.8*scale,Math.Max(0,(contact.X-keyboard.Right)*.64));
            Rect obstacle=keyboard;
            obstacle.Inflate(clearance,clearance);
            if(!PathCrosses(direct,obstacle))return direct;

            Point[] detour=MouseDetour(socket,contact,keyboard,obstacle,scale);
            if(PathCrosses(detour,obstacle))return detour;
            return BlendMousePaths(direct,detour,obstacle);
        }

        static Point[] DirectMousePath(Point socket,Point contact,double scale){
            Vector travel=contact-socket;
            double distance=travel.Length;
            var path=new Point[2*MouseSpanSteps+1];
            if(distance<.001){
                for(int i=0;i<path.Length;i++)path[i]=socket;
                return path;
            }

            Vector heading=travel/distance;
            Vector launch=heading+new Vector(.38,0);
            launch.Normalize();
            Vector arrival=heading+new Vector(0,.31*Math.Sign(travel.Y));
            arrival.Normalize();
            Point first=socket+launch*Math.Min(distance*.33,96*scale);
            Point last=contact-arrival*Math.Min(distance*.30,82*scale);
            for(int i=0;i<path.Length;i++)
                path[i]=Curve(socket,first,last,contact,i/(double)(path.Length-1));
            return path;
        }

        static Point[] MouseDetour(Point socket,Point contact,Rect keyboard,Rect obstacle,double scale){
            double margin=Math.Max(3*scale,Math.Min(11*scale,(contact.X-keyboard.Right)*.77));
            double safeRight=keyboard.Right+margin;
            double span=Math.Abs(contact.Y-socket.Y);
            double arc=Math.Min(60*scale,Math.Max(0,span-170*scale)*.17);
            bool besideLeft=socket.X<obstacle.Left && socket.Y>=obstacle.Top && socket.Y<=obstacle.Bottom;
            bool below=socket.Y>obstacle.Bottom || (besideLeft && socket.Y>keyboard.Top+keyboard.Height/2);
            double vertical=below?-1:1;
            double routeY=below?keyboard.Bottom+margin+13*scale:
                Math.Min(keyboard.Top-margin-12*scale,contact.Y-24*scale);
            var corner=new Point(safeRight+arc*.28,routeY);
            double runway=corner.X-socket.X;
            double join=Math.Min(26*scale,Math.Max(5*scale,runway*.24));
            double slope=vertical*Math.Min(join*.54,Math.Abs(contact.Y-routeY)*.30);
            var approach=new Point(socket.X+runway*.27+arc,socket.Y+
                vertical*(arc*1.28-Math.Min(12*scale,runway*.12)));
            var shelf=new Point(corner.X-join,corner.Y-slope);
            var shoulder=new Point(corner.X+join,corner.Y+slope);
            var descent=new Point(contact.X+Math.Min(8*scale,join*.37),contact.Y-vertical*21*scale);
            if(besideLeft)
                return MouseSideDetour(socket,contact,corner,descent,obstacle.Left,scale);

            // Match tangents at the join so the arm turns around the edge in one sweep.
            var path=new Point[2*MouseSpanSteps+1];
            path[0]=socket;
            for(int i=1;i<=MouseSpanSteps;i++){
                double progress=i/(double)MouseSpanSteps;
                path[i]=Curve(socket,approach,shelf,corner,progress);
                path[MouseSpanSteps+i]=Curve(corner,shoulder,descent,contact,progress);
            }
            return path;
        }

        static Point[] MouseSideDetour(Point socket,Point contact,Point corner,Point descent,double leftEdge,double scale){
            // Rise or drop beside the keyboard before crossing its width.
            var startOfSweep=new Point(leftEdge-9*scale,corner.Y);
            var lift=new Point(socket.X,(socket.Y+corner.Y)/2);
            var round=new Point(startOfSweep.X-8*scale,startOfSweep.Y);
            var leaveCorner=new Point(corner.X+14*scale,corner.Y);
            int riseSteps=MouseSpanSteps/2;
            var path=new Point[2*MouseSpanSteps+1];
            for(int i=0;i<=riseSteps;i++)
                path[i]=Curve(socket,lift,round,startOfSweep,i/(double)riseSteps);
            for(int i=1;i<=MouseSpanSteps;i++)
                path[riseSteps+i]=startOfSweep+(corner-startOfSweep)*(i/(double)MouseSpanSteps);
            for(int i=1;i<=riseSteps;i++)
                path[riseSteps+MouseSpanSteps+i]=Curve(corner,leaveCorner,descent,contact,i/(double)riseSteps);
            return path;
        }

        static Point[] BlendMousePaths(Point[] direct,Point[] detour,Rect obstacle){
            var path=new Point[direct.Length];
            double blocked=0,clear=1;
            // Use just enough of the detour to clear the rim, avoiding a jump to a fixed elbow.
            for(int attempt=0;attempt<7;attempt++){
                double amount=(blocked+clear)*.5;
                InterpolateMousePath(direct,detour,path,amount);
                if(PathCrosses(path,obstacle))blocked=amount;
                else clear=amount;
            }
            InterpolateMousePath(direct,detour,path,clear);
            return path;
        }

        static void InterpolateMousePath(Point[] direct,Point[] detour,Point[] path,double amount){
            for(int i=0;i<path.Length;i++)
                path[i]=direct[i]+(detour[i]-direct[i])*amount;
        }

        static bool PathCrosses(Point[] path,Rect obstacle){
            for(int i=1;i<path.Length;i++){
                Point start=path[i-1],end=path[i];
                if(!obstacle.IntersectsWith(new Rect(start,end)))continue;
                double enter=0,leave=1;
                if(ClipAxis(start.X,end.X,obstacle.Left,obstacle.Right,ref enter,ref leave) &&
                   ClipAxis(start.Y,end.Y,obstacle.Top,obstacle.Bottom,ref enter,ref leave))return true;
            }
            return false;
        }

        static bool ClipAxis(double from,double to,double low,double high,ref double enter,ref double leave){
            double span=to-from;
            if(Math.Abs(span)<.00001)return from>=low && from<=high;
            double a=(low-from)/span,b=(high-from)/span;
            enter=Math.Max(enter,Math.Min(a,b));
            leave=Math.Min(leave,Math.Max(a,b));
            return enter<=leave;
        }

        void DrawPath(DrawingContext dc, Point[] path, double extension, double scale,
                      int arm, double aperture, Vector? finalDirection=null,double gripperSize=1) {
            if (extension <= 0) return;
            var distances = PathDistances(path);
            double total = distances[distances.Length - 1];
            double length = Math.Min(1, extension) * total;
            if (length < 1.1) return;
            // Both the arm and claw use the same wrist inset. The pointed tip stays on the target.
            double chord=(path[path.Length-1]-path[0]).Length;
            double gripScale=GripperScale(Math.Min(length,chord),scale,gripperSize);
            double wristDistance = length - 8.2 * gripScale;
            Point tip = RoutePoint(path, distances, length);
            Point wrist = RoutePoint(path, distances, wristDistance);
            Vector direction=extension>=1 && finalDirection.HasValue ? finalDirection.Value : tip-wrist;
            if (direction.LengthSquared < .01) return;
            direction.Normalize();
            Point gripperBase = tip - direction * (8.2 * gripScale);

            double visible = Math.Min(1, length / (9 * scale));
            double pitch = angles.Length==8?Math.Max(10.4*scale,total/72):Math.Max(8.7*scale,total/42);
            Point previous = path[0];
            dc.PushOpacity(visible);
            for (int index=0; ; index++) {
                double nextDistance=(index+1)*pitch;
                bool ends=nextDistance>=wristDistance;
                Point next=ends ? gripperBase : RoutePoint(path,distances,nextDistance);
                if ((next-previous).Length > .13) {
                    double taper=Math.Min(1,nextDistance/total);
                    DrawLink(dc,previous,next,LinkRadius(arm,taper)*visible,scale,index);
                }
                if (ends) break;
                previous=next;
            }
            DrawGripper(dc,gripperBase,direction,gripScale,aperture,angles.Length==8);
            dc.Pop();
        }

        double GripperScale(double length,double scale,double size){
            return Math.Min(scale*size,length*.075)*(angles.Length==8?.82:1);
        }

        double LinkRadius(int arm, double reach) {
            double radius=2.84-1.10*reach;
            if(angles.Length==6)return radius;
            // The reinforced sections narrow into a shared wrist and compact gripper.
            const double wristCaliber=1.20;
            double caliber=EightCalibers[arm/2];
            return radius*(caliber+(wristCaliber-caliber)*Math.Pow(reach,1.85));
        }

        static double[] PathDistances(Point[] path) {
            var distances = new double[path.Length];
            for (int i = 1; i < path.Length; i++)
                distances[i] = distances[i - 1] + (path[i] - path[i - 1]).Length;
            return distances;
        }

        static Point RoutePoint(Point[] path, double[] distances, double distance) {
            for (int i = 1; i < path.Length; i++) {
                double interval = distances[i] - distances[i - 1];
                if (distance >= distances[i] || interval < .0001) continue;
                double fraction = (distance - distances[i - 1]) / interval;
                return path[i - 1] + (path[i] - path[i - 1]) * fraction;
            }
            return path[path.Length - 1];
        }

        static Point Curve(Point start, Point first, Point last, Point end, double t) {
            double s = 1 - t;
            return start + (first - start) * (3 * s * s * t)
                         + (last - start) * (3 * s * t * t)
                         + (end - start) * (t * t * t);
        }

        void DrawLink(DrawingContext dc, Point from, Point to, double radius, double scale, int index) {
            Vector direction = to - from;
            double width = direction.Length / scale;
            direction.Normalize();
            dc.PushTransform(Frame(from, direction, scale));
            if(angles.Length==8){
                DrawEightLink(dc,width,radius,index==0);
                dc.Pop();
                return;
            }
            dc.DrawLine(cable, new Point(-.10,0), new Point(width+.08,0));
            dc.DrawLine(cableLight, new Point(0,-radius*.24), new Point(width,-radius*.24));
            double inset = width * .12;
            if (index == 0) {
                dc.DrawRoundedRectangle(barrel, partEdge, new Rect(0,-radius,width,2*radius), .6,.6);
                dc.DrawLine(cableLight, new Point(.35,-radius*.42), new Point(width*.87,-radius*.42));
            } else {
                var rect = new Rect(inset,-radius,width-2*inset,2*radius);
                dc.DrawRoundedRectangle(sage, partEdge, rect, radius*.49, radius*.49);
                dc.DrawLine(thinLight, new Point(width*.32,-radius*.58), new Point(width*.68,-radius*.58));
            }
            var axle = new Point(width - inset*.22, 0);
            dc.DrawEllipse(shadow, null, axle, radius*.57, radius*.57);
            dc.DrawEllipse(steel, null, axle, radius*.43, radius*.43);
            dc.DrawEllipse(index == 0 ? brassLight : steelLight, null, axle, radius*.22, radius*.22);
            dc.Pop();
        }

        static void DrawEightLink(DrawingContext dc,double width,double radius,bool root){
            dc.DrawLine(eightCable,new Point(),new Point(width,0));
            if(width<3.1)return;

            double inset=root?0:Math.Min(1.22,width*.16);
            var panel=new Rect(inset,-radius,width-2*inset,2*radius);
            double round=Math.Min(1.7,radius*.48);
            dc.DrawRoundedRectangle(root?barrel:sage,linkSeam,panel,round,round);
            dc.DrawLine(root?eightCableLight:thinLight,
                new Point(panel.Left+panel.Width*.22,-radius*.54),
                new Point(panel.Right-panel.Width*.23,-radius*.54));

            // The hinge straddles the seam. A partial plate at the wrist has room only for the sleeve.
            if(width<6.4)return;
            double hinge=Math.Min(radius*.48,1.7);
            var collar=new Rect(width-1.22,-hinge,2.0,hinge*2);
            dc.DrawRoundedRectangle(steel,linkSeam,collar,.65,.65);
            dc.DrawLine(root?capEdge:eightCableLight,
                new Point(width-.54,-hinge*.48),new Point(width-.54,hinge*.14));
        }

        static void DrawGripper(DrawingContext dc, Point wrist, Vector direction, double scale, double aperture, bool eight) {
            double open = Math.Max(0, Math.Min(1, aperture));
            double opening = eight ? .78+open*.18 : .71+open*1.16;
            dc.PushTransform(Frame(wrist,direction,scale));
            dc.PushTransform(new ScaleTransform(1,opening));
            if(eight){
                // At the working aperture the pointed jaw is still aligned to the contact point.
                double swing=31*Math.Max(0,(open-.25)/.75);
                DrawPincerJaw(dc,backJaw,steel,1,swing);
                DrawPincerJaw(dc,frontJaw,rim,-1,swing);
            }else{
                dc.DrawGeometry(steel,pincerEdge,backJaw);
                dc.DrawGeometry(rim,pincerEdge,frontJaw);
            }
            dc.Pop();
            dc.DrawEllipse(shadow, null, new Point(.55,0), 2.36, 2.18);
            dc.DrawEllipse(brassLight, partEdge, new Point(.62,0), 1.73, 1.64);
            dc.DrawEllipse(lightSpec, null, new Point(.33,-.39), .68, .55);
            dc.Pop();
        }

        static void DrawPincerJaw(DrawingContext dc,Geometry jaw,Brush metal,int side,double swing){
            dc.PushTransform(new RotateTransform(side*swing,.72,0));
            dc.DrawGeometry(metal,pincerEdge,jaw);
            dc.DrawLine(side<0?thinLight:cableLight,new Point(2.7,side*1.43),new Point(5.15,side*1.71));
            dc.Pop();
        }

        static Geometry Jaw(int side) {
            return Outline(new Point(.3,side*1.05), path => {
                path.LineTo(new Point(3.15,side*2.28), true,true);
                path.QuadraticBezierTo(new Point(6.0,side*2.35), new Point(7.52,side*1.21), true,true);
                path.QuadraticBezierTo(new Point(7.95,side*.78),
                    side < 0 ? new Point(8.2,0) : new Point(7.4,1.0), true,true);
                path.QuadraticBezierTo(new Point(6.33,side*.44), new Point(5.28,side*.61), true,true);
                path.LineTo(new Point(1.5,side*.35), true,true);
            });
        }

        static Geometry Outline(Point start, Action<StreamGeometryContext> draw) {
            var shape = new StreamGeometry();
            using (var path = shape.Open()) {
                path.BeginFigure(start, true, true);
                draw(path);
            }
            shape.Freeze();
            return shape;
        }

        static EllipseGeometry Circle(double radius) {
            var geometry = new EllipseGeometry(new Point(), radius, radius);
            geometry.Freeze();
            return geometry;
        }

        static MatrixTransform Frame(Point center, Vector direction, double scale) {
            return new MatrixTransform(direction.X * scale, direction.Y * scale,
                                       -direction.Y * scale, direction.X * scale, center.X, center.Y);
        }

        static Brush Solid(byte r, byte g, byte b, byte a = 255) {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }

        static Brush Linear(Color light, Color dark) {
            var brush = new LinearGradientBrush(light, dark, new Point(.28,0), new Point(.78,1));
            brush.Freeze();
            return brush;
        }

        static Brush EyeHaze() {
            var brush=new RadialGradientBrush { RadiusX=.5, RadiusY=.5 };
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(154,242,145,31),0));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(87,182,91,17),.53));
            brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,90,53,18),1));
            brush.Freeze();
            return brush;
        }
        static Brush Radial(Point origin, Color light, Color middle, Color dark) {
            var brush = new RadialGradientBrush {
                GradientOrigin=origin, Center=new Point(.46,.40), RadiusX=.70, RadiusY=.71
            };
            brush.GradientStops.Add(new GradientStop(light,0));
            brush.GradientStops.Add(new GradientStop(middle,.58));
            brush.GradientStops.Add(new GradientStop(dark,1));
            brush.Freeze();
            return brush;
        }

        static Pen RoundPen(Brush brush, double thickness) {
            var pen = new Pen(brush, thickness) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round };
            pen.Freeze();
            return pen;
        }
    }
}
