using System;

namespace Gerson.InputPet {
    [Flags]
    internal enum ControlAltKeys {
        None=0, LeftControl=1, RightControl=2, LeftAlt=4, RightAlt=8,
        Control=LeftControl|RightControl, Alt=LeftAlt|RightAlt
    }

    sealed class ControlAltRecovery {
        internal const int AltGrControlScan=0x21d;
        internal static readonly int[] ScanIds={0x1d,0x11d,0x38,0x138};
        ControlAltKeys raw, previous, restored, absentOnce;
        bool altGrControl;

        static ControlAltKeys KeyBit(int id){
            int index=Array.IndexOf(ScanIds,id);
            return index<0?ControlAltKeys.None:(ControlAltKeys)(1<<index);
        }

        internal void ObserveRaw(int scan,int id,bool pressed){
            if(scan==AltGrControlScan){
                altGrControl=pressed;
                return;
            }
            var bit=KeyBit(id);
            if(pressed)raw|=bit;
            else{
                raw&=~bit;
                previous&=~bit;
                if(bit==ControlAltKeys.RightAlt)altGrControl=false;
            }
            restored&=~bit;
            absentOnce&=~bit;
        }

        internal void Update(ControlAltKeys physical,PetScene scene){
            // AltGr can generate a left-Control shadow without a second physical key.
            if(altGrControl && (raw&ControlAltKeys.LeftControl)==0)physical&=~ControlAltKeys.LeftControl;
            var stable=physical & previous;
            var absent=restored & ~physical;
            var released=absent & absentOnce;
            absentOnce=absent & ~released;
            previous=physical;

            bool chord=(stable&ControlAltKeys.Control)!=0 && (stable&ControlAltKeys.Alt)!=0;
            for(int i=0;i<ScanIds.Length;i++){
                var bit=(ControlAltKeys)(1<<i);
                int id=ScanIds[i];
                if((released&bit)!=0){
                    scene.Key(id,false);
                    restored&=~bit;
                }
                if(!chord || (stable&bit)==0 || scene.IsPressed(id))continue;
                scene.Key(id,true);
                if(scene.IsPressed(id))restored|=bit;
            }
        }

        internal void Reset(){
            raw=previous=restored=absentOnce=ControlAltKeys.None;
            altGrControl=false;
        }
    }
}
