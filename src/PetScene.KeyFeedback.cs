using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Gerson.InputPet {
    sealed partial class PetScene {
        const int FloatingKeyMs=540, HeldKeyFadeMs=170;
        readonly List<FloatingKey> floatingKeys=new List<FloatingKey>();
        readonly ControlAltRecovery controlAltRecovery=new ControlAltRecovery();

        sealed class FloatingKey {
            public int Id;
            public bool Held;
            public string Label;
            public Point Origin;
            public long Began,Released=-1;
        }

        bool AnimatedKeycaps {get{return octopus!=null || skin=="工具箱";}}

        internal void ObserveControlAltPacket(int scan,int id,bool pressed){
            if(AnimatedKeycaps)controlAltRecovery.ObserveRaw(scan,id,pressed);
        }

        internal void SyncControlAlt(ControlAltKeys down){
            if(AnimatedKeycaps)controlAltRecovery.Update(down,this);
        }

        void FloatKey(int id,Point origin,long now){
            string label=caps[id].Label.Trim();
            if(label.Length==0)return;
            bool held=Modifier(id);
            if(held)floatingKeys.RemoveAll(key=>key.Held && key.Id==id);
            floatingKeys.Add(new FloatingKey{Id=id,Held=held,Label=label,Origin=origin,Began=now});
        }

        void ReleaseFloatingKey(int id,long now){
            foreach(var key in floatingKeys)
                if(key.Held && key.Id==id && key.Released<0)key.Released=now;
        }

        bool AdvanceFloatingKeys(long now){
            bool visible=floatingKeys.Count!=0;
            floatingKeys.RemoveAll(key=>key.Held?key.Released>=0 && now-key.Released>=HeldKeyFadeMs:now-key.Began>=FloatingKeyMs);
            return visible;
        }

        void DrawFloatingKeys(DrawingContext dc,long now,bool animate){
            foreach(var key in floatingKeys){
                if(now>=key.Began)DrawFloatingKey(dc,key,now,animate);
            }
        }

        void DrawFloatingKey(DrawingContext dc,FloatingKey key,long now,bool animate){
            double progress=Clamp((now-key.Began)/(double)FloatingKeyMs);
            Point centre=FloatingKeyPosition(key,progress,animate);
            double size=Math.Max(9,Math.Min(19,14*boardScale));
            var text=new FormattedText(key.Label,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,face,size*.61,ink,1.0);
            text.MaxTextWidth=3.5*size;
            text.MaxLineCount=1;
            text.Trimming=TextTrimming.CharacterEllipsis;
            double width=Math.Max(size,text.Width+size*.38);
            var tile=new Rect(centre.X-width/2,centre.Y-size/2,width,size);
            var side=tile;
            side.Offset(0,1.6);
            double opacity=key.Held?(key.Released<0?1:1-Clamp((now-key.Released)/(double)HeldKeyFadeMs)):
                1-Clamp((progress-.66)/.34);
            dc.PushOpacity(opacity*.98);
            dc.DrawRoundedRectangle(orange,null,side,3,3);
            dc.DrawRoundedRectangle(ivory,outline,tile,3,3);
            dc.DrawText(text,new Point(centre.X-text.Width/2,centre.Y-text.Height/2));
            dc.Pop();
        }

        static Point FloatingKeyPosition(FloatingKey key,double progress,bool animate){
            double rise=animate?14+(key.Held?39:50)*BoxMotion.Smooth(progress):21;
            return key.Origin-new Vector(0,rise);
        }

        bool TryGetFloatingGaze(long now,out Point position){
            for(int i=floatingKeys.Count-1;i>=0;i--){
                var key=floatingKeys[i];
                long age=now-key.Began;
                if(age<0 || (!key.Held && age>=FloatingKeyMs) ||
                    (key.Released>=0 && now-key.Released>=HeldKeyFadeMs))continue;
                position=FloatingKeyPosition(key,Clamp(age/(double)FloatingKeyMs),true);
                return true;
            }
            position=new Point();
            return false;
        }

        internal int FloatingKeyCount {get{return floatingKeys.Count;}}
        internal bool FloatingKeyVisible(int id,long time){
            foreach(var key in floatingKeys)
                if(key.Id==id && time>=key.Began && (key.Held?key.Released<0:time-key.Began<FloatingKeyMs))return true;
            return false;
        }
    }
}
