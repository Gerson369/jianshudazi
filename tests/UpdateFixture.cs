using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
[assembly:AssemblyProduct(Gerson.InputPet.AppInfo.Name)]
[assembly:AssemblyInformationalVersion(Gerson.InputPet.AppInfo.Version)]
namespace Gerson.InputPet {
    static class AppInfo {
        internal const string Name="键鼠搭子";
#if NEW
        internal const string Version="2.0.0";
#else
        internal const string Version="1.0.0";
#endif
    }
    static class UpdateFixture {
        static int Main(string[] args){
            string target=Assembly.GetExecutingAssembly().Location;
            if(args[0]=="--changed-target"){
                var staged=new UpdateInstall(args[1],Guid.NewGuid());
                string expected=ReleaseUpdate.Hash(staged.Target);
                Directory.CreateDirectory(staged.DirectoryPath);
                try{
                    File.Copy(target,staged.Next);
                    File.WriteAllText(staged.Target,"externally replaced");
                    return !staged.ReplaceOriginal(expected) && File.ReadAllText(staged.Target)=="externally replaced"?0:1;
                }finally{staged.Clean();}
            }
            if(args[0]=="--apply-update")return UpdateInstall.Apply(args);
            if(args[0]=="--after-update"){
#if BROKEN
                return 1;
#else
                var resumed=new UpdateInstall(target,Guid.ParseExact(args[1],"N"));
                string folder=Path.GetDirectoryName(target);
                File.WriteAllText(Path.Combine(folder,"restart-status.txt"),resumed.RestoredPrevious?"restored":"updated");
                File.WriteAllText(Path.Combine(folder,"restarted.txt"),AppInfo.Version);
                resumed.Ready();
                for(int i=0;i<100 && Directory.Exists(resumed.DirectoryPath);i++)Thread.Sleep(100);
                return 0;
#endif
            }
            ReleaseUpdate update;
            try{update=ReleaseUpdate.Parse(File.ReadAllText(args[1]),new Version(AppInfo.Version));}
            catch(InvalidDataException){return 4;}
            if(update==null)return 3;
            var install=new UpdateInstall(target,Guid.NewGuid());
            Directory.CreateDirectory(install.DirectoryPath);
            try{
                update.Extract(args[0],install.Next);
                File.Copy(target,install.Helper);
                install.Begin();
                if(args.Length>2 && args[2]=="--tamper-staged")File.AppendAllText(install.Next,"modified");
            }catch(InvalidDataException){install.Clean();return 4;}
            return 0;
        }
    }
}