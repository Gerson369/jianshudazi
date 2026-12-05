using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Gerson.InputPet {
    static class DeviceInput {
        [StructLayout(LayoutKind.Sequential)] struct Device {public ushort Page,Usage;public uint Flags;public IntPtr Target;}
        [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices(Device[] devices,uint count,uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr input,uint cmd,IntPtr buffer,ref uint bytes,uint header);
        [DllImport("wtsapi32.dll")] static extern bool WTSRegisterSessionNotification(IntPtr window,uint flags);
        [DllImport("wtsapi32.dll")] static extern bool WTSUnRegisterSessionNotification(IntPtr window);
        [StructLayout(LayoutKind.Sequential)] public struct PixelPoint {public int X,Y;}

        internal static bool WatchSession(IntPtr window){return WTSRegisterSessionNotification(window,0);}
        internal static void UnwatchSession(IntPtr window){WTSUnRegisterSessionNotification(window);}
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out PixelPoint point);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

        internal static ControlAltKeys ReadControlAlt(){
            var keys=ControlAltKeys.None;
            for(int i=0;i<ControlAltRecovery.ScanIds.Length;i++)
                if(GetAsyncKeyState(0xa2+i)<0)keys|=(ControlAltKeys)(1<<i);
            return keys;
        }

        public static void Subscribe(IntPtr target,bool enabled) {
            var devices=new[]{new Device{Page=1,Usage=6,Flags=enabled?0x100u:1u,Target=enabled?target:IntPtr.Zero},
                              new Device{Page=1,Usage=2,Flags=enabled?0x100u:1u,Target=enabled?target:IntPtr.Zero}};
            if(!RegisterRawInputDevices(devices,2,(uint)Marshal.SizeOf(typeof(Device)))) throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        public static void Dispatch(IntPtr handle,IntPtr buffer,PetScene scene) {
            uint size=64, header=(uint)(8+2*IntPtr.Size);
            uint read=GetRawInputData(handle,0x10000003,buffer,ref size,header);
            if(read==uint.MaxValue || read<header+16 || read>64) return;
            Decode(buffer,(int)header,scene);
        }
        internal static void Decode(IntPtr buffer,int offset,PetScene scene) {
            if(Marshal.ReadInt32(buffer)==1) {
                int flags=(ushort)Marshal.ReadInt16(buffer,offset+2);
                int scan=(ushort)Marshal.ReadInt16(buffer,offset);
                int id=Keyboard.PhysicalId(scan,flags,(ushort)Marshal.ReadInt16(buffer,offset+6));
                bool pressed=(flags & 1)==0;
                scene.ObserveControlAltPacket(scan,id,pressed);
                scene.Key(id,pressed);
            } else if(Marshal.ReadInt32(buffer)==0) {
                const int verticalWheel=0x0400,horizontalWheel=0x0800;
                int flags=(ushort)Marshal.ReadInt16(buffer,offset+4);
                scene.Buttons(flags);
                if((flags & (verticalWheel|horizontalWheel))!=0){
                    int delta=Marshal.ReadInt16(buffer,offset+6);
                    if((flags & verticalWheel)!=0)scene.ScrollWheel(delta,false);
                    if((flags & horizontalWheel)!=0)scene.ScrollWheel(delta,true);
                }
            }
        }
    }
}
