using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace NeviSocks {
public sealed class UpdateFile { public string name{get;set;} public int size{get;set;} public string sha256{get;set;} }
public sealed class UpdateManifest { public int schema{get;set;} public string version{get;set;} public string commit{get;set;} public List<UpdateFile> files{get;set;} }
internal static class Updates {
    internal const string Repository="niyazisugar/NiyazisugarProxy";
    internal static readonly string UpdatesHome=Path.Combine(Data.Home,"updates-native");
    static readonly string[] Allowed={"NiyazisugarProxy.exe","version.txt"};
    public static void Validate(UpdateManifest m) {
        Version v;if(m==null||m.schema!=2||!Version.TryParse(m.version,out v)||!Regex.IsMatch(m.version,"^[0-9]+\\.[0-9]+\\.[0-9]+$")||String.IsNullOrEmpty(m.commit)||!Regex.IsMatch(m.commit,"^[a-f0-9]{40}$")||m.files==null||m.files.Count!=2)throw new Exception("Guncelleme bildirimi gecersiz.");
        var seen=new HashSet<string>(StringComparer.Ordinal);foreach(var f in m.files)if(f==null||!Allowed.Contains(f.name)||!seen.Add(f.name)||f.size<1||f.size>2097152||String.IsNullOrEmpty(f.sha256)||!Regex.IsMatch(f.sha256,"^[a-f0-9]{64}$"))throw new Exception("Guncelleme dosya listesi gecersiz.");
    }
    internal static async Task<byte[]> Download(string url,int limit) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        using(var client=new HttpClient()){client.Timeout=TimeSpan.FromSeconds(30);client.DefaultRequestHeaders.UserAgent.ParseAdd("NiyazisugarProxy/"+Program.AppVersion);
            using(var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead)){response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>limit)throw new Exception("Guncelleme dosyasi cok buyuk.");
                using(var input=await response.Content.ReadAsStreamAsync())using(var output=new MemoryStream()) { byte[] buffer=new byte[16384];int n;while((n=await input.ReadAsync(buffer,0,buffer.Length))>0){if(output.Length+n>limit)throw new Exception("Indirme boyutu gecersiz.");output.Write(buffer,0,n);}return output.ToArray(); }
            }
        }
    }
    public static async Task<UpdateManifest> Check() {byte[] bytes=await Download("https://github.com/"+Repository+"/releases/latest/download/update.json",32768);var m=Data.Json.Deserialize<UpdateManifest>(Encoding.UTF8.GetString(bytes));Validate(m);return m;}
    public static async Task<string> Stage(UpdateManifest m) {
        Validate(m);string stage=Path.Combine(UpdatesHome,Guid.NewGuid().ToString("N"));Data.PrivateDirectory(stage);
        try {foreach(var f in m.files){byte[] bytes=await Download("https://github.com/"+Repository+"/releases/download/v"+m.version+"/"+f.name,f.size);if(bytes.Length!=f.size||Data.Hash(bytes)!=f.sha256)throw new Exception("Dosya butunlugu dogrulanamadi: "+f.name);File.WriteAllBytes(Path.Combine(stage,f.name),bytes);}
            File.WriteAllText(Path.Combine(stage,"manifest.json"),Data.Json.Serialize(m),new UTF8Encoding(false));Verify(stage,m);return stage;
        }catch{Directory.Delete(stage,true);throw;}
    }
    public static void Verify(string stage,UpdateManifest m){Validate(m);foreach(var f in m.files){byte[] bytes=File.ReadAllBytes(Path.Combine(stage,f.name));if(bytes.Length!=f.size||Data.Hash(bytes)!=f.sha256)throw new Exception("Dosya butunlugu dogrulanamadi: "+f.name);}
        if(File.ReadAllText(Path.Combine(stage,"version.txt")).Trim()!=m.version)throw new Exception("Surum bilgisi uyusmuyor.");
        var info=FileVersionInfo.GetVersionInfo(Path.Combine(stage,"NiyazisugarProxy.exe"));if(info.FileVersion!=new Version(m.version).ToString(3)+".0")throw new Exception("Derlenmis uygulama surumu uyusmuyor.");
    }
    public static void StartWorker(string stage) {
        string worker=Path.Combine(stage,"NiyazisugarUpdater.exe");File.Copy(Application.ExecutablePath,worker,true);
        Process.Start(new ProcessStartInfo(worker,"--apply "+Data.Q(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar))+" "+Data.Q(stage)+" "+Process.GetCurrentProcess().Id){UseShellExecute=false,CreateNoWindow=true});
    }
    internal static bool Apply(string root,string stage,int oldPid,bool quiet,Func<string,bool,Process> launcher) {
        root=Path.GetFullPath(root);stage=Path.GetFullPath(stage);
        if(!stage.StartsWith(Path.GetFullPath(UpdatesHome)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("Guncelleme klasoru gecersiz.");
        string backup=Path.Combine(stage,"backup");var changed=new List<string>();Process child=null;
        string ready=Path.Combine(stage,"ready.txt");
        try {
            try {using(var old=Process.GetProcessById(oldPid))if(!old.WaitForExit(20000))throw new Exception("Uygulama kapanmadi; guncelleme baslatilmadi.");}catch(ArgumentException){}
            var m=Data.Json.Deserialize<UpdateManifest>(File.ReadAllText(Path.Combine(stage,"manifest.json")));Verify(stage,m);
            // Versions before 2.1.0 did not install a version.txt.
            if(!File.Exists(Path.Combine(root,"version.txt")))File.WriteAllText(Path.Combine(root,"version.txt"),Program.AppVersion+Environment.NewLine);
            if(!File.Exists(Path.Combine(root,"NiyazisugarProxy.exe"))||!File.Exists(Path.Combine(root,"version.txt")))throw new Exception("Kurulum klasoru gecersiz.");
            Directory.CreateDirectory(backup);foreach(var name in Allowed){File.Copy(Path.Combine(root,name),Path.Combine(backup,name),true);changed.Add(name);File.Copy(Path.Combine(stage,name),Path.Combine(root,name),true);}
            if(File.Exists(ready))File.Delete(ready);
            child=launcher==null?Process.Start(new ProcessStartInfo(Path.Combine(root,"NiyazisugarProxy.exe"),"--ready "+Data.Q(ready)){UseShellExecute=false,CreateNoWindow=true}):launcher(ready,false);
            DateTime until=DateTime.UtcNow.AddSeconds(30);while(!child.HasExited&&!File.Exists(ready)&&DateTime.UtcNow<until){Thread.Sleep(200);child.Refresh();}
            if(child.HasExited||!File.Exists(ready)||File.ReadAllText(ready).Split('|').Last().Trim()!=m.version)throw new Exception("Yeni arayuz acilamadi; onceki surume donuluyor.");
            File.WriteAllText(Path.Combine(stage,"result.txt"),"OK "+m.version);return true;
        } catch(Exception error) {
            if(child!=null&&!child.HasExited){child.Kill();child.WaitForExit(5000);}
            var restoreErrors=new List<string>();foreach(var name in changed)try{File.Copy(Path.Combine(backup,name),Path.Combine(root,name),true);}catch(Exception e){restoreErrors.Add(e.Message);}
            string message=error.Message+Environment.NewLine+String.Join(Environment.NewLine,restoreErrors);File.WriteAllText(Path.Combine(stage,"result.txt"),message);
            if(!quiet)MessageBox.Show(message,"NiyaziSUGAR Proxy - Guncelleme hatasi");
            if(changed.Count>0&&restoreErrors.Count==0){if(launcher==null)Process.Start(new ProcessStartInfo(Path.Combine(root,"NiyazisugarProxy.exe")){UseShellExecute=false,CreateNoWindow=true});else launcher(ready,true);}
            return false;
        }finally{if(child!=null)child.Dispose();}
    }
}
}
