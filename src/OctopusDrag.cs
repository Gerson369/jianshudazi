using System;
using System.Windows;

namespace Gerson.InputPet {
    [Flags]
    internal enum OctopusEdge {
        None=0, Left=1, Right=2, Top=4, Bottom=8
    }

    internal struct OctopusDragPosition {
        internal readonly Point Center;
        internal readonly OctopusEdge Snapped;
        internal OctopusDragPosition(Point center,OctopusEdge snapped) {
            Center=center;
            Snapped=snapped;
        }
    }

    internal sealed class OctopusDrag {
        const double SnapDip=14, ReleaseMarginDip=6, DeliberatePushDip=16, GrabDip=26, AlignDip=12;
        readonly Vector offset;
        readonly Size radius;
        readonly Rect initialWorkArea;
        readonly Vector dpi;
        readonly OctopusEdge canPush;
        Rect lastWorkArea;
        OctopusEdge pushed;
        internal OctopusEdge Snapped {get; private set;}

        internal OctopusDrag(Point cursor,Rect head,Rect workArea,Vector pixelsPerDip,OctopusEdge lastSnap) {
            var center=new Point(head.Left+head.Width/2,head.Top+head.Height/2);
            offset=center-cursor;
            radius=new Size(head.Width/2,head.Height/2);
            initialWorkArea=lastWorkArea=workArea;
            dpi=pixelsPerDip;
            canPush=lastSnap & AlignedEdges(center);
            Snapped=canPush;
        }

        OctopusEdge AlignedEdges(Point center){
            OctopusEdge aligned=OctopusEdge.None;
            if(Math.Abs(center.X-(initialWorkArea.Left+radius.Width))<=AlignDip*dpi.X)aligned|=OctopusEdge.Left;
            if(Math.Abs(center.X-(initialWorkArea.Right-radius.Width))<=AlignDip*dpi.X)aligned|=OctopusEdge.Right;
            if(Math.Abs(center.Y-(initialWorkArea.Top+radius.Height))<=AlignDip*dpi.Y)aligned|=OctopusEdge.Top;
            if(Math.Abs(center.Y-(initialWorkArea.Bottom-radius.Height))<=AlignDip*dpi.Y)aligned|=OctopusEdge.Bottom;
            return aligned;
        }

        internal OctopusDragPosition Follow(Point cursor,Rect workArea) {
            var target=cursor+offset;
            var enabled=workArea==initialWorkArea?canPush:OctopusEdge.None;
            OctopusEdge snapped=OctopusEdge.None;
            if(workArea!=lastWorkArea)Snapped=OctopusEdge.None;
            double x=FitAxis(target.X,workArea.Left,workArea.Right,radius.Width,dpi.X,
                             OctopusEdge.Left,OctopusEdge.Right,enabled,ref snapped);
            double y=FitAxis(target.Y,workArea.Top,workArea.Bottom,radius.Height,dpi.Y,
                             OctopusEdge.Top,OctopusEdge.Bottom,enabled,ref snapped);
            lastWorkArea=workArea;
            Snapped=snapped;
            return new OctopusDragPosition(new Point(x,y),snapped);
        }

        double FitAxis(double position,double start,double end,double half,double scale,
                       OctopusEdge low,OctopusEdge high,OctopusEdge enabled,ref OctopusEdge snapped) {
            double lower=start+half, upper=end-half;
            if(upper<=lower)return (start+end)/2;
            double push=DeliberatePushDip*scale;
            double grab=Math.Min(GrabDip*scale,half);
            if((enabled&low)!=0 && position<lower-push)pushed|=low;
            if((enabled&high)!=0 && position>upper+push)pushed|=high;
            if((enabled&pushed&low)!=0 && position<lower)return Math.Max(start-half+grab,position);
            if((enabled&pushed&high)!=0 && position>upper)return Math.Min(end+half-grab,position);
            double snap=Math.Min(SnapDip*scale,(upper-lower)*.32);
            double release=Math.Min(ReleaseMarginDip*scale,(upper-lower)*.12);
            double lowZone=snap+((Snapped&low)!=0?release:0);
            double highZone=snap+((Snapped&high)!=0?release:0);
            if(position<=lower+lowZone){snapped|=low;return lower;}
            if(position>=upper-highZone){snapped|=high;return upper;}
            return position;
        }

        internal static void Check(){
            var work=new Rect(100,50,800,540);
            var head=new Rect(390,225,100,100);
            var dpi=new Vector(1.5,1.5);
            var drag=new OctopusDrag(new Point(440,275),head,work,dpi,OctopusEdge.None);
            var right=drag.Follow(new Point(935,300),work);
            var left=drag.Follow(new Point(90,300),work);
            var top=drag.Follow(new Point(440,25),work);
            var bottom=drag.Follow(new Point(440,700),work);
            if(right.Center.X!=850 || left.Center.X!=150 || top.Center.Y!=100 || bottom.Center.Y!=540)
                throw new InvalidOperationException("octopus first drag stays within all work-area edges");
            if(bottom.Snapped!=OctopusEdge.Bottom || drag.Follow(new Point(440,300),work).Snapped!=OctopusEdge.None)
                throw new InvalidOperationException("octopus snaps only in the edge zone");

            var jitter=new OctopusDrag(new Point(440,275),head,work,dpi,OctopusEdge.None);
            if(jitter.Follow(new Point(170,275),work).Center.X!=150 ||
               jitter.Follow(new Point(173,275),work).Center.X!=150 ||
               jitter.Follow(new Point(171,275),work).Center.X!=150 ||
               jitter.Follow(new Point(183,275),work).Snapped!=OctopusEdge.None)
                throw new InvalidOperationException("octopus edge does not jump while the cursor wavers at the snap threshold");

            var edgeHead=new Rect(100,225,100,100);
            var next=new OctopusDrag(new Point(150,275),edgeHead,work,dpi,OctopusEdge.Left);
            if(next.Follow(new Point(138,275),work).Center.X!=150 || next.Follow(new Point(117,275),work).Center.X!=117)
                throw new InvalidOperationException("octopus needs a new outward push to leave the edge");
            if(next.Follow(new Point(80,275),work).Center.X!=89)
                throw new InvalidOperationException("octopus keeps a visible grab area after deliberate overflow");
            var nextScreen=new Rect(-800,0,900,600);
            if(next.Follow(new Point(95,275),nextScreen).Center.X!=50)
                throw new InvalidOperationException("octopus does not carry overflow permission between monitors");

            var offsetDrag=new OctopusDrag(new Point(420,240),head,work,dpi,OctopusEdge.None);
            if(offsetDrag.Follow(new Point(500,280),work).Center!=new Point(520,315))
                throw new InvalidOperationException("octopus keeps the same pointer grip offset while dragging");
        }
    }
}
