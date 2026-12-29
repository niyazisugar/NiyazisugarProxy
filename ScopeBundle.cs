// Adapted from buraakoztoprak/socksproject native/NeviSocks/AppScopeBundle.cs (2.0.21) at user request.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Web.Script.Serialization;
class ScopeManifest {public string sha256 {get;set;} public Dictionary<string,string> files {get;set;}}
// The per-client engine is a separate, optional download. Its hashes are fixed inside this EXE at build time.
static class ScopeBundle {
    public const string Archive="NiyazisugarScope.zip",Executable="NiyazisugarScope.exe";
    static ScopeManifest Manifest() {
        ScopeManifest value=null;
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("scope-manifest.json"))
            if(stream!=null)using(var reader=new StreamReader(stream))value=new JavaScriptSerializer().Deserialize<ScopeManifest>(reader.ReadToEnd());
        if(value==null||String.IsNullOrEmpty(value.sha256)||value.files==null||!value.files.ContainsKey(Executable))throw new Exception("Bu derlemede client başına proxy motoru bulunmuyor.");
        return value;
    }
    static string Root() {return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NiyazisugarProxy","scope");}
    internal static bool Valid(string directory,ScopeManifest manifest) {
        try{foreach(var file in manifest.files)if(Updates.Hash(Path.Combine(directory,file.Key))!=file.Value)return false;return true;}
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    public static string Ensure(Action<string> log) {
        return Ensure(Manifest(),Root(),Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Archive),"https://github.com/niyazisugar/NiyazisugarProxy/releases/download/v"+Updates.Current.ToString(3)+"/"+Archive,log);
    }
    internal static string Ensure(ScopeManifest manifest,string root,string local,string url,Action<string> log) {
        string home=Path.Combine(root,manifest.sha256.Substring(0,16));
        if(Valid(home,manifest))return Path.Combine(home,Executable);
        Directory.CreateDirectory(root);string stage=home+"-"+Guid.NewGuid().ToString("N"),archive=stage+".zip";
        try{
            if(File.Exists(local)&&Updates.Hash(local)==manifest.sha256)File.Copy(local,archive);
            else{
                log("Client başına proxy motoru indiriliyor; SHA256 doğrulanacak.");
                try{using(var client=Updates.Client())client.DownloadFile(url,archive);}
                catch(WebException ex){throw new Exception("Client başına proxy motoru indirilemedi: "+ex.Message);}
                if(Updates.Hash(archive)!=manifest.sha256)throw new Exception("İndirilen motor doğrulanamadı; kurulmadı.");
            }
            Directory.CreateDirectory(stage);
            using(var zip=ZipFile.OpenRead(archive))foreach(var entry in zip.Entries){
                if(entry.FullName!=entry.Name||!manifest.files.ContainsKey(entry.Name))throw new Exception("Motor paketinde beklenmeyen dosya var.");
                entry.ExtractToFile(Path.Combine(stage,entry.Name));
            }
            if(!Valid(stage,manifest))throw new Exception("Motor dosyaları doğrulanamadı. Güvenlik yazılımı bir dosyayı silmiş olabilir.");
            if(Directory.Exists(home))Directory.Delete(home,true);
            Directory.Move(stage,home);Clean(root,home);
            return Path.Combine(home,Executable);
        }finally{
            try{if(File.Exists(archive))File.Delete(archive);if(Directory.Exists(stage))Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    // Engines of earlier versions; Windows can still hold a driver file open, so this is best effort.
    static void Clean(string root,string keep) {
        foreach(string old in Directory.GetDirectories(root))if(!String.Equals(old,keep,StringComparison.OrdinalIgnoreCase))
            try{Directory.Delete(old,true);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
}
