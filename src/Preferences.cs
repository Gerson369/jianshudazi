using System;
using System.IO;
using System.Xml;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Linq;
using System.Windows;
namespace Gerson.InputPet {
    sealed class Preferences {
        public int Width=268, KeyboardPercent=100;
        public bool Independent;
        public bool StartWithWindows=true,AutoUpdate=true;
        public int KeyboardWidth;
        public LayoutChoice Template {get{return Layouts.All.FirstOrDefault(x=>x.Name==Layout)??Layouts.All[0];}}
        public double OriginalBoardWidth {get{return Template.BoardWidth(IsAnimal(Character));}}
        public double KeyboardScale {
            get{return Independent?KeyboardWidth*PetScene.SceneWidth/(Width*OriginalBoardWidth):0.92;}
        }
        public int DisplayedBoardWidth {get{return (int)Math.Round(OriginalBoardWidth*KeyboardScale*Width/PetScene.SceneWidth);}}
        static int LegacyKeyboardPercent(int width) {
            // Reserve a larger fraction of compact windows for readable key positions.
            double progress=Math.Max(0,Math.Min(1,(width-268)/212.0));
            return 100-(int)Math.Round(16*progress);
        }
        public string Character="工具箱", Layout="Gerson 108";
        public const string Octopus="机械八爪鱼";
        public static readonly string[] Characters={"工具箱","收音机","小相机","赤狐","奶油熊",Octopus};
        public static int OctopusArms(string character){return character==Octopus?8:0;}
        public static bool IsAnimal(string character){return character=="赤狐" || character=="奶油熊";}
        public static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Gerson","InputPet");
        public static Preferences Load(string file) {
            var p=new Preferences();
            if(!File.Exists(file))return p;
            try {
                var e=XElement.Load(file);
                bool start;
                if(bool.TryParse((string)e.Attribute("startWithWindows"),out start))p.StartWithWindows=start;
                bool updates;
                if(bool.TryParse((string)e.Attribute("autoUpdate"),out updates))p.AutoUpdate=updates;
                int value;
                if(int.TryParse((string)e.Attribute("width"),out value))p.Width=Math.Max(120,Math.Min(800,value));
                if(int.TryParse((string)e.Attribute("keyboard"),out value))p.KeyboardPercent=Math.Max(50,Math.Min(100,value));
                var character=(string)e.Attribute("character");
                if(character=="机械六爪")character=Octopus;
                if(Array.IndexOf(Characters,character)>=0)p.Character=character;
                p.Layout=(string)e.Attribute("layout")??p.Layout;
                string mode=(string)e.Attribute("sizeMode");
                p.Independent=mode=="independent" || (mode==null && p.KeyboardPercent!=LegacyKeyboardPercent(p.Width));
                if(p.Independent)p.KeyboardWidth=(int)Math.Round(p.OriginalBoardWidth*p.Width*p.KeyboardPercent/(100.0*PetScene.SceneWidth));
                if(int.TryParse((string)e.Attribute("keyboardWidth"),out value))p.KeyboardWidth=Math.Max(p.Independent?1:0,Math.Min(800,value));
            } catch(XmlException) {} catch(IOException) {}
            return p;
        }
        public void Save(string file) {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var temp=file+".tmp";
            new XElement("pet",new XAttribute("width",Width),new XAttribute("startWithWindows",StartWithWindows),new XAttribute("autoUpdate",AutoUpdate),new XAttribute("keyboard",KeyboardPercent),new XAttribute("sizeMode",Independent?"independent":"standard"),new XAttribute("keyboardWidth",KeyboardWidth),new XAttribute("character",Character),new XAttribute("layout",Layout)).Save(temp);
            if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
        }
        public Preferences Copy(){return (Preferences)MemberwiseClone();}
    }
    sealed class LayoutChoice {
        public readonly string Name, Family;
        public readonly List<Cap> Caps;
        public LayoutChoice(string name,List<Cap> caps,string family="Windows"){Name=name;Caps=caps;Family=family;}
        public double BoardWidth(bool animal){
            var b=Rect.Empty;foreach(var key in Caps)b.Union(key.Rect);
            b.Inflate(5,5);
            return b.Width*(animal?1+(b.Bottom+5-244)*.00085:1);
        }
        public override string ToString(){return Name+"  ·  "+Caps.Count+" 键";}
    }
    static class Layouts {
        public static readonly string[] Families={"Windows","macOS","Linux"};
        public static readonly List<LayoutChoice> All=Read();
        static List<LayoutChoice> Read(){
            var layouts=new List<LayoutChoice>{new LayoutChoice("Gerson 108",Keyboard.Build().Values.ToList())};
            foreach(string resource in new[]{"layouts.xml","platform-layouts.xml"}){
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
                    foreach(var element in XElement.Load(stream).Elements("layout"))layouts.Add(Parse(element));
            }
            var dir=Path.Combine(Preferences.Folder,"layouts");
            if(Directory.Exists(dir))foreach(string file in Directory.GetFiles(dir,"*.xml").OrderBy(f=>f,StringComparer.Ordinal)){
                try {var custom=ReadFile(file);if(layouts.All(x=>x.Name!=custom.Name))layouts.Add(custom);}
                catch(Exception ex) {System.Diagnostics.Debug.WriteLine(ex.Message);}
            }
            return layouts;
        }
        public static LayoutChoice ReadFile(string file){
            using(var reader=XmlReader.Create(file,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=256000,XmlResolver=null}))
                return Parse(XElement.Load(reader));
        }
        static double Coordinate(XElement e,string key,double fallback){
            string text=(string)e.Attribute(key);if(text==null)return fallback;
            double n=double.Parse(text,CultureInfo.InvariantCulture);
            if(double.IsNaN(n)||n<0||n>120)throw new FormatException("键位坐标超出范围");
            return n;
        }
        static LayoutChoice Parse(XElement e){
            string name=((string)e.Attribute("name")??"").Trim();
            if(e.Name!="layout" || name.Length==0 || name.Length>100)throw new FormatException("模板需要名称");
            string familyId=(string)e.Attribute("family")??"windows";
            string family=Families.FirstOrDefault(value=>String.Equals(value,familyId,StringComparison.OrdinalIgnoreCase));
            if(family==null)throw new FormatException("未知的键盘平台");
            var list=new List<Cap>();
            foreach(var k in e.Elements("key")){
                if(list.Count==512)throw new FormatException("最多支持 512 个键位");
                string label=(string)k.Attribute("label")??"";
                int id=Convert.ToInt32((string)k.Attribute("scan")??"0",16);
                double w=Coordinate(k,"w",1),h=Coordinate(k,"h",1);
                if(label.Length>16 || w<.2 || h<.2 || id<0 || id>0x2ff)throw new FormatException("无效的键帽参数");
                list.Add(new Cap(id,label,new Rect(Coordinate(k,"x",0),Coordinate(k,"y",0),w,h)));
            }
            if(list.Count==0)throw new FormatException("模板没有键位");
            double right=list.Max(k=>k.Rect.Right),bottom=list.Max(k=>k.Rect.Bottom);
            double unit=Math.Min(19,Math.Min(407/right,89/bottom*1.22));
            double yUnit=unit/1.22, x=216-right*unit/2,y=246-bottom*yUnit/2;
            return new LayoutChoice(name,list.Select(k=>new Cap(k.Id,k.Label,new Rect(x+k.Rect.X*unit,y+k.Rect.Y*yUnit,Math.Max(1,k.Rect.Width*unit-1.4),Math.Max(1,k.Rect.Height*yUnit-1.2)))).ToList(),family);
        }
    }
}
