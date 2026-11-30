using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Gerson.InputPet {
    sealed class ReleaseUpdate {
        const string Repo="Gerson369/jianshudazi";
        const int PackageLimit=64*1024*1024;
        internal sealed class Asset {
            public string name {get;set;}
            public string browser_download_url {get;set;}
            public string digest {get;set;}
            public long size {get;set;}
        }
        internal sealed class Release {
            public string tag_name {get;set;}
            public bool draft {get;set;}
            public bool prerelease {get;set;}
            public Asset[] assets {get;set;}
        }
        readonly Asset asset;
        internal readonly Version Version;
        ReleaseUpdate(Version version,Asset package){Version=version;asset=package;}

        internal static ReleaseUpdate Parse(string json,Version current){
            var release=new JavaScriptSerializer().Deserialize<Release>(json);
            if(release==null)throw new InvalidDataException("版本资料为空。");
            if(release.draft || release.prerelease)return null;
            string tag=release.tag_name??"";
            Version version;
            if(!Regex.IsMatch(tag,@"^v[0-9]+\.[0-9]+\.[0-9]+\z") || !Version.TryParse(tag.Substring(1),out version))
                throw new InvalidDataException("无法识别发布版本。");
            if(version<=current)return null;
            string name="JianShuDaZi-"+tag+"-windows-x64.zip";
            var package=(release.assets??new Asset[0]).SingleOrDefault(a=>a!=null && a.name==name);
            string address="https://github.com/"+Repo+"/releases/download/"+tag+"/"+name;
            if(package==null || package.browser_download_url!=address || package.size<=0 || package.size>PackageLimit ||
                !Regex.IsMatch(package.digest??"",@"^sha256:[0-9a-fA-F]{64}\z"))
                throw new InvalidDataException("发布包或 SHA-256 校验信息不完整。");
            return new ReleaseUpdate(version,package);
        }

        static void Get(string url,Stream output,int limit,bool allowAssetRedirect){
            var uri=new Uri(url);
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            for(int i=0;i<4;i++){
                var request=(HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent="JianShuDaZi/"+AppInfo.Version;
                request.AllowAutoRedirect=false;request.Timeout=15000;request.ReadWriteTimeout=20000;
                using(var response=(HttpWebResponse)request.GetResponse()){
                    if((int)response.StatusCode>=300 && (int)response.StatusCode<=399){
                        Uri next;
                        if(!allowAssetRedirect || !Uri.TryCreate(uri,response.Headers["Location"],out next) ||
                            next.Scheme!="https" || !next.IsDefaultPort || next.UserInfo.Length!=0 ||
                            (next.Host!="release-assets.githubusercontent.com" && next.Host!="objects.githubusercontent.com"))
                            throw new InvalidDataException("下载地址异常。");
                        uri=next;continue;
                    }
                    if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit)
                        throw new InvalidDataException("响应内容异常。");
                    using(var input=response.GetResponseStream())CopyLimited(input,output,limit);
                    return;
                }
            }
            throw new IOException("下载跳转过多。");
        }
        static void CopyLimited(Stream input,Stream output,long limit){
            byte[] buffer=new byte[81920];int count;long total=0;
            while((count=input.Read(buffer,0,buffer.Length))>0){
                total+=count;
                if(total>limit)throw new InvalidDataException("文件超过大小限制。");
                output.Write(buffer,0,count);
            }
        }
        internal static ReleaseUpdate Latest(){
            using(var response=new MemoryStream()){
                Get("https://api.github.com/repos/"+Repo+"/releases/latest",response,1024*1024,false);
                return Parse(Encoding.UTF8.GetString(response.ToArray()),new Version(AppInfo.Version));
            }
        }
        internal static string Hash(string path){
            using(var file=File.OpenRead(path))using(var hash=SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");
        }
        internal void Extract(string archive,string next){
            if(new FileInfo(archive).Length!=asset.size ||
                !String.Equals(Hash(archive),asset.digest.Substring(7),StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("下载包校验失败。");
            using(var file=File.OpenRead(archive))using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
                var entry=zip.Entries.SingleOrDefault(e=>e.FullName==AppInfo.Name+".exe");
                if(entry==null || entry.Length<=0 || entry.Length>PackageLimit)
                    throw new InvalidDataException("下载包缺少桌宠程序。");
                using(var input=entry.Open())using(var output=new FileStream(next,FileMode.CreateNew,FileAccess.Write))
                    CopyLimited(input,output,entry.Length);
            }
            var info=FileVersionInfo.GetVersionInfo(next);
            if(info.ProductName!=AppInfo.Name || info.ProductVersion!=Version.ToString())
                throw new InvalidDataException("程序版本与发布版本不一致。");
        }
        internal UpdateInstall Prepare(string executable){
            var install=new UpdateInstall(executable,Guid.NewGuid());
            Directory.CreateDirectory(install.DirectoryPath);
            try{
                string archive=Path.Combine(install.DirectoryPath,"package.zip");
                using(var output=new FileStream(archive,FileMode.CreateNew,FileAccess.Write))
                    Get(asset.browser_download_url,output,(int)asset.size,true);
                Extract(archive,install.Next);
                File.Delete(archive);
                File.Copy(executable,install.Helper);
                return install;
            }catch{install.Clean();throw;}
        }
    }
}
