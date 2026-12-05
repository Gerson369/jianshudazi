using System;
using System.Diagnostics;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace Gerson.InputPet {
    sealed class UpdateInstall {
        const string Prefix=".jianshudazi-update-";
        internal readonly string Target,DirectoryPath;
        readonly Guid id;
        internal string Next {get{return Path.Combine(DirectoryPath,"next.exe");}}
        internal string Helper {get{return Path.Combine(DirectoryPath,"apply.exe");}}
        string Backup {get{return Path.Combine(DirectoryPath,"previous.exe");}}
        string RestoreMarker {get{return Path.Combine(DirectoryPath,"restored-previous");}}
        internal bool RestoredPrevious {get{return File.Exists(RestoreMarker);}}
        string ReadyName {get{return @"Local\JianShuDaZi.Updated."+id.ToString("N");}}
        internal UpdateInstall(string target,Guid id){
            Target=Path.GetFullPath(target);this.id=id;
            DirectoryPath=Path.Combine(Path.GetDirectoryName(Target),Prefix+id.ToString("N"));
        }
        internal static string RunningFile {get{return Assembly.GetExecutingAssembly().Location;}}
        static Process Start(string file,string arguments){
            return Process.Start(new ProcessStartInfo(file,arguments){
                UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)});
        }
        internal void Begin(){
            string args=String.Format(CultureInfo.InvariantCulture,"--apply-update {0} \"{1}\" {2} {3}",
                Process.GetCurrentProcess().Id,Path.GetFileName(Target),ReleaseUpdate.Hash(Target),ReleaseUpdate.Hash(Next));
            using(Start(Helper,args)){}
        }
        internal static int Apply(string[] args){
            string current=RunningFile,folder=Path.GetDirectoryName(current);
            string name=Path.GetFileName(folder);
            Guid id;int pid;
            if(args.Length!=5 || !name.StartsWith(Prefix,StringComparison.Ordinal) ||
                !Guid.TryParseExact(name.Substring(Prefix.Length),"N",out id) ||
                Path.GetFileName(args[2])!=args[2] || !String.Equals(Path.GetExtension(args[2]),".exe",StringComparison.OrdinalIgnoreCase) ||
                !int.TryParse(args[1],out pid) || pid<=0)return 2;
            var install=new UpdateInstall(Path.Combine(Path.GetDirectoryName(folder),args[2]),id);
            if(!String.Equals(current,install.Helper,StringComparison.OrdinalIgnoreCase))return 2;
            return install.ReplaceAndRestart(pid,args[3],args[4]);
        }
        bool AwaitParent(int parentId){
            Process parent;
            try{parent=Process.GetProcessById(parentId);}catch(ArgumentException){return true;}
            using(parent){
                try{
                    if(parent.HasExited)return true;
                    if(!String.Equals(parent.MainModule.FileName,Target,StringComparison.OrdinalIgnoreCase))return false;
                    return parent.WaitForExit(20000);
                }catch(InvalidOperationException){if(parent.HasExited)return true;throw;}
                 catch(Win32Exception){if(parent.HasExited)return true;throw;}
            }
        }
        internal bool ReplaceOriginal(string expectedHash){
            for(int i=0;;i++){
                if(ReleaseUpdate.Hash(Target)!=expectedHash)return false;
                try{File.Replace(Next,Target,Backup);break;}
                catch(IOException){if(i==19)throw;Thread.Sleep(150);}
            }
            // If the portable file changed between verification and replacement, put it back intact.
            if(ReleaseUpdate.Hash(Backup)==expectedHash)return true;
            File.Replace(Backup,Target,null);
            return false;
        }
        int ReplaceAndRestart(int parentId,string oldHash,string nextHash){
            if(ReleaseUpdate.Hash(Helper)!=oldHash)return 2;
            bool replaced=false;
            string restart="--after-update "+id.ToString("N");
            try{
                if(!AwaitParent(parentId))throw new IOException("原程序仍在运行。");
                if(ReleaseUpdate.Hash(Next)!=nextHash)throw new InvalidDataException("暂存程序已改变。");
                using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,ReadyName)){
                    if(!ReplaceOriginal(oldHash))return 2;
                    replaced=true;
                    using(var updated=Start(Target,restart)){
                        for(int i=0;i<240;i++){
                            if(ready.WaitOne(250))return 0;
                            if(updated.HasExited)break;
                        }
                        if(!updated.HasExited){updated.Kill();updated.WaitForExit();}
                    }
                    throw new IOException("新版未能启动。");
                }
            }catch(Exception error){
                Trace.WriteLine(error);
                if(replaced){
                    if(ReleaseUpdate.Hash(Target)!=nextHash || ReleaseUpdate.Hash(Backup)!=oldHash)throw;
                    File.Replace(Backup,Target,null);
                }
                if(File.Exists(Target) && ReleaseUpdate.Hash(Target)==oldHash){
                    MarkRestoredPrevious();
                    using(Start(Target,restart)){}
                }
                return 1;
            }
        }
        void MarkRestoredPrevious(){
            try{File.WriteAllText(RestoreMarker,String.Empty);}
            catch(IOException error){Trace.WriteLine(error);}
            catch(UnauthorizedAccessException error){Trace.WriteLine(error);}
        }
        internal void Ready(){
            EventWaitHandle signal;
            if(EventWaitHandle.TryOpenExisting(ReadyName,out signal)){
                using(signal)signal.Set();
            }
            Task.Run(delegate{
                for(int i=0;i<40;i++){
                    try{Clean();return;}catch(IOException){Thread.Sleep(250);}catch(UnauthorizedAccessException){Thread.Sleep(250);}
                }
            });
        }
        internal void Clean(){
            // Remove only our files. A different file in the directory is left untouched.
            if(!Directory.Exists(DirectoryPath))return;
            File.Delete(Helper);
            File.Delete(Next);
            File.Delete(Path.Combine(DirectoryPath,"package.zip"));
            File.Delete(Backup);
            File.Delete(RestoreMarker);
            Directory.Delete(DirectoryPath);
        }
    }
}
