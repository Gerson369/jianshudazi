using System;
using System.IO;

namespace Gerson.InputPet {
    static class LoginStartupCheck {
        static void Expect(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("Login startup: "+detail);
        }

        internal static void Run(string imagePath) {
            string root=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(imagePath)),"login-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try{CheckPreferenceAndEntry(root);}finally{Directory.Delete(root,true);}
        }

        static void CheckPreferenceAndEntry(string root) {
            string options=Path.Combine(root,"settings.xml"), first=Path.Combine(root,"原位置.exe");
            string moved=Path.Combine(root,"带 空格 & %ProgramFiles% #.exe");
            string entry=null;int writes=0;bool refuse=false;
            Func<string> read=()=>entry;
            Action<string> write=value=>{
                if(refuse)throw new UnauthorizedAccessException("test write was refused");
                entry=value;writes++;
            };
            var original=new LoginStartup(first,read,write);
            var relocated=new LoginStartup(moved,read,write);
            Expect(Preferences.Load(options).StartWithWindows,"fresh preferences");
            File.WriteAllText(options,"<pet width='353' character='赤狐'/>");
            var pref=Preferences.Load(options);
            Expect(pref.StartWithWindows && pref.Width==353 && pref.Character=="赤狐","read old preferences");
            original.Apply(true);original.Apply(true);
            Expect(entry=="\""+first+"\"" && writes==1,"quoted path and idempotent registration");
            File.WriteAllText(first,"test file");
            relocated.RepairOnRelaunch(options);
            Expect(writes==1,"opening a backup while running changed the live entry");
            File.Delete(first);
            relocated.RepairOnRelaunch(options);
            Expect(entry=="\""+moved+"\"" && writes==2,"moved/missing executable was not repaired");
            original.Apply(true);relocated.Apply(true);
            Expect(entry=="\""+moved+"\"" && writes==4,"normal launch did not follow portable file movement");

            var disabled=pref.Copy();disabled.StartWithWindows=false;
            Expect(pref.StartWithWindows && entry!=null,"draft modified the active choice");
            relocated.Save(disabled,options);
            var saved=Preferences.Load(options);
            Expect(!saved.StartWithWindows && saved.Width==353 && entry==null,"save opt-out");
            original.Apply(saved.StartWithWindows);original.RepairOnRelaunch(options);
            Expect(entry==null && writes==5,"disabled preference was re-enabled");
            refuse=true;
            try{relocated.Save(pref,options);throw new Exception("registry failure was ignored");}
            catch(UnauthorizedAccessException){}
            Expect(!Preferences.Load(options).StartWithWindows && entry==null,"failed registration changed preference");
            refuse=false;
            var blocked=Path.Combine(root,"cannot-be-directory");File.WriteAllText(blocked,"x");
            original.Apply(true);
            string previous=entry;
            try{relocated.Save(pref,Path.Combine(blocked,"settings.xml"));throw new Exception("file failure was ignored");}
            catch(IOException){}
            Expect(entry==previous,"settings failure did not restore actual previous Run entry");
            relocated.Save(pref,options);
            Expect(entry=="\""+moved+"\"" && Preferences.Load(options).StartWithWindows,"re-enable after save");
        }
    }
}