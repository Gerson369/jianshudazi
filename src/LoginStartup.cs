using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Microsoft.Win32;

namespace Gerson.InputPet {
    sealed class LoginStartup {
        internal const string ValueName="键鼠搭子";
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly string command;
        readonly Func<string> read;
        readonly Action<string> write;

        internal LoginStartup(string executable,Func<string> readCommand,Action<string> writeCommand) {
            if(!Path.IsPathRooted(executable))throw new ArgumentException("需要程序的完整路径。","executable");
            command="\""+Path.GetFullPath(executable)+"\"";
            read=readCommand;write=writeCommand;
        }

        internal static LoginStartup ForCurrentProcess() {
            using(var process=Process.GetCurrentProcess())
                return ForRegistry(process.MainModule.FileName,Registry.CurrentUser,RunKey);
        }

        internal static LoginStartup ForRegistry(string executable,RegistryKey userRoot,string runSubKey) {
            return new LoginStartup(executable,delegate {
                using(var key=userRoot.OpenSubKey(runSubKey,false)){
                    if(key==null)return null;
                    return (string)key.GetValue(ValueName,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
                }
            },value=>{
                if(value==null){
                    using(var key=userRoot.OpenSubKey(runSubKey,true)){
                        if(key!=null)key.DeleteValue(ValueName,false);
                    }
                }else{
                    using(var key=userRoot.CreateSubKey(runSubKey))
                        key.SetValue(ValueName,value,RegistryValueKind.String);
                }
            });
        }

        bool SetIfChanged(string previous,string desired) {
            if(String.Equals(previous,desired,StringComparison.OrdinalIgnoreCase))return false;
            write(desired);return true;
        }

        internal void Apply(bool enabled) {
            SetIfChanged(read(),enabled?command:null);
        }

        // A moved portable copy can be launched while another instance is still closing.
        // Serialize this repair with a settings save so a concurrent opt-out always survives.
        static void WithChoiceLock(Action update) {
            using(var gate=new Mutex(false,@"Local\Gerson.InputPet.LoginChoice")){
                try{gate.WaitOne();}catch(AbandonedMutexException){}
                try{update();}finally{gate.ReleaseMutex();}
            }
        }

        internal void RepairOnRelaunch(string settingsFile) {
            WithChoiceLock(delegate{
                if(!Preferences.Load(settingsFile).StartWithWindows)return;
                string previous=read();
                if(String.Equals(previous,command,StringComparison.OrdinalIgnoreCase))return;
                if(previous!=null && File.Exists(previous.Trim('"')))return;
                SetIfChanged(previous,command);
            });
        }

        internal void Save(Preferences next,string settingsFile) {
            WithChoiceLock(()=>Commit(next,settingsFile));
        }

        void Commit(Preferences next,string settingsFile) {
            string previous=read(),desired=next.StartWithWindows?command:null;
            bool changed=SetIfChanged(previous,desired);
            try{next.Save(settingsFile);}
            catch(Exception saveError){
                // Restore the login setting if its companion settings file could not be committed.
                if(changed){
                    try{
                        if(String.Equals(read(),desired,StringComparison.OrdinalIgnoreCase))write(previous);
                    }catch(Exception restoreError){
                        throw new IOException("设置未保存，恢复登录项时出错。"+restoreError.Message,saveError);
                    }
                }
                throw;
            }
        }
    }
}