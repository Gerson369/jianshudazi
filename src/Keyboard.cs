using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;

namespace Gerson.InputPet {
    sealed class Cap {
        public readonly int Id;
        public readonly string Label;
        public readonly Rect Rect;
        public Cap(int id, string label, Rect rect) { Id=id; Label=label; Rect=rect; }
    }

    // IBM PC set-1 physical positions; 0x100 distinguishes the extended block.
    static class Keyboard {
        const double Unit=18;
        public static Dictionary<int,Cap> Build() {
            var keys=new Dictionary<int,Cap>();
            Row(keys,0,0,"01:Esc _1 3B:F1 3C:F2 3D:F3 3E:F4 _.5 3F:F5 40:F6 41:F7 42:F8 _.5 43:F9 44:F10 57:F11 58:F12");
            Row(keys,0,1.3,"29:` 02:1 03:2 04:3 05:4 06:5 07:6 08:7 09:8 0A:9 0B:0 0C:- 0D:= 0E:Back:2");
            Row(keys,0,2.3,"0F:Tab:1.5 10:Q 11:W 12:E 13:R 14:T 15:Y 16:U 17:I 18:O 19:P 1A:[ 1B:] 2B:\\:1.5");
            Row(keys,0,3.3,"3A:Caps:1.75 1E:A 1F:S 20:D 21:F 22:G 23:H 24:J 25:K 26:L 27:; 28:' 1C:Enter:2.25");
            Row(keys,0,4.3,"2A:Shift:2.25 2C:Z 2D:X 2E:C 2F:V 30:B 31:N 32:M 33:, 34:. 35:/ 36:Shift:2.75");
            Row(keys,0,5.3,"1D:Ctrl:1.25 15B:Win:1.25 38:Alt:1.25 39:Space:6.25 138:Alt:1.25 15C:Win:1.25 15D:≡:1.25 11D:Ctrl:1.25");
            Row(keys,15.35,0,"137:Prt 46:Scr 245:Pau");
            Row(keys,15.35,1.3,"152:Ins 147:Hom 149:Pg↑");
            Row(keys,15.35,2.3,"153:Del 14F:End 151:Pg↓");
            Row(keys,16.35,4.3,"148:↑");
            Row(keys,15.35,5.3,"14B:← 150:↓ 14D:→");
            Row(keys,18.7,0,"121:Calc 120:Mute 12E:Vol− 130:Vol+");
            Row(keys,18.7,1.3,"45:Num 135:/ 37:* 4A:-");
            Row(keys,18.7,2.3,"47:7 48:8 49:9 4E:+:1:2");
            Row(keys,18.7,3.3,"4B:4 4C:5 4D:6");
            Row(keys,18.7,4.3,"4F:1 50:2 51:3 11C:↵:1:2");
            Row(keys,18.7,5.3,"52:0:2 53:.");
            return keys;
        }
        static void Row(Dictionary<int,Cap> keys,double x,double y,string row) {
            foreach(string token in row.Split(' ')) {
                if(token[0]=='_') { x+=double.Parse(token.Substring(1),CultureInfo.InvariantCulture); continue; }
                string[] fields=token.Split(':');
                int id=Convert.ToInt32(fields[0],16);
                double width=fields.Length>2 ? double.Parse(fields[2],CultureInfo.InvariantCulture) : 1;
                double height=fields.Length>3 ? double.Parse(fields[3],CultureInfo.InvariantCulture) : 1;
                keys.Add(id,new Cap(id,fields[1],new Rect(15+x*Unit,202+y*14,width*Unit-1.8,height*14-2)));
                x+=width;
            }
        }
        public static int PhysicalId(int scan,int flags,int virtualKey) {
            if(virtualKey==255 || scan==0xff || scan==ControlAltRecovery.AltGrControlScan) return -1;
            if(virtualKey==0xb7) return 0x121;
            if(virtualKey==0xad) return 0x120;
            if(virtualKey==0xae) return 0x12e;
            if(virtualKey==0xaf) return 0x130;
            if(virtualKey==0x13) return 0x245;
            if(virtualKey==0x2c) return 0x137;
            if(virtualKey==0x90) return 0x45;
            if((flags & 4)!=0) return -1;
            if(virtualKey>=0xa2 && virtualKey<=0xa5)return ControlAltRecovery.ScanIds[virtualKey-0xa2];
            if(scan==0 && (virtualKey==0x11 || virtualKey==0x12))
                scan=virtualKey==0x11?0x1d:0x38;
            return scan+((flags & 2)!=0 ? 0x100 : 0);
        }
    }
}
