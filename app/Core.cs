using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace NeviSocks {
internal static class Data {
    public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2097152 };
    public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NiyazisugarProxy");
    public static Dictionary<string,object> D(params object[] pairs) { var d=new Dictionary<string,object>(); for(int i=0;i<pairs.Length;i+=2)d.Add((string)pairs[i],pairs[i+1]); return d; }
    public static string Q(string value) { if(value.IndexOf('"')>=0)throw new ArgumentException("Dosya yolu gecersiz.");return "\""+value+"\""; }
    public static string Hash(byte[] bytes) { using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(); }
    public static void PrivateDirectory(string path) {
        Directory.CreateDirectory(path); var acl=new DirectorySecurity(); acl.SetAccessRuleProtection(true,false);
        foreach(var sid in new[]{WindowsIdentity.GetCurrent().User, new SecurityIdentifier("S-1-5-18")})
            acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        Directory.SetAccessControl(path,acl);
    }
    public static string Redact(string message, Profile p) { if(!String.IsNullOrEmpty(p.password))message=message.Replace(p.password,"[GIZLI]");if(!String.IsNullOrEmpty(p.username))message=message.Replace(p.username,"[GIZLI]");return message; }
}
public sealed class Profile {
    public string server {get;set;} public int port {get;set;} public string username {get;set;} public string password {get;set;}
    public override string ToString() { return server+":"+port; }
    public void Validate() { if(String.IsNullOrWhiteSpace(server)||Uri.CheckHostName(server)==UriHostNameType.Unknown||port<1||port>65535)throw new Exception("Gecerli sunucu ve 1-65535 arasinda port gir.");if(String.IsNullOrEmpty(username)!=String.IsNullOrEmpty(password))throw new Exception("Kullanici adi ve sifreyi birlikte gir veya bos birak."); }
}
public sealed class Settings { public List<Profile> profiles {get;set;} public string game {get;set;} public int selected {get;set;} public bool appMode {get;set;} public bool multiProxyReady {get;set;} public List<ClientTab> clientTabs {get;set;} public int activeTab {get;set;} public int nextTab {get;set;} public Settings(){profiles=new List<Profile>();game="";} }
internal static class Profiles {
    internal static string NativeFile { get { return Path.Combine(Data.Home,"profiles-native.dat"); } }
    public static void Save(Settings value,string directory=null) {
        directory=directory??Data.Home;string nativeFile=Path.Combine(directory,"profiles-native.dat");Directory.CreateDirectory(directory);byte[] bytes=Encoding.UTF8.GetBytes(Data.Json.Serialize(value));
        try { byte[] encrypted=ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);string temp=nativeFile+".tmp";File.WriteAllBytes(temp,encrypted);if(File.Exists(nativeFile))File.Replace(temp,nativeFile,null);else File.Move(temp,nativeFile); }
        finally { Array.Clear(bytes,0,bytes.Length); }
    }
    public static Settings Load(string directory=null) {
        directory=directory??Data.Home;string nativeFile=Path.Combine(directory,"profiles-native.dat");
        if(File.Exists(nativeFile)) { byte[] clear=ProtectedData.Unprotect(File.ReadAllBytes(nativeFile),null,DataProtectionScope.CurrentUser);try{return Validate(Data.Json.Deserialize<Settings>(Encoding.UTF8.GetString(clear)));}finally{Array.Clear(clear,0,clear.Length);} }
        string legacy=Path.Combine(directory,"profiles.dpapi");if(!File.Exists(legacy))return directory==Data.Home?PreviousVersion.Import(directory):new Settings();
        // ConvertFrom-SecureString without a key stores current-user DPAPI bytes as hex.
        string hex=File.ReadAllText(legacy).Trim();if(hex.Length%2!=0)throw new Exception("Eski kayit okunamadi.");
        byte[] encrypted=new byte[hex.Length/2];for(int i=0;i<encrypted.Length;i++)encrypted[i]=Convert.ToByte(hex.Substring(i*2,2),16);
        byte[] plain=ProtectedData.Unprotect(encrypted,null,DataProtectionScope.CurrentUser);
        try { var settings=Validate(Data.Json.Deserialize<Settings>(Encoding.Unicode.GetString(plain)));Save(settings,directory);return settings; }finally{Array.Clear(plain,0,plain.Length);}
    }
    static Settings Validate(Settings s) { if(s==null)throw new Exception("Kayit okunamadi.");if(s.profiles==null)s.profiles=new List<Profile>();foreach(var p in s.profiles)p.Validate();return s; }
    public static List<Profile> Import(string path) {
        var result=new List<Profile>();int n=0;foreach(string raw in File.ReadLines(path)) { n++;string line=raw.Trim();if(line.Length==0||line.StartsWith("#"))continue;string[] parts=line.Split(new[]{':'},4);int port;
            if(parts.Length!=4||!Int32.TryParse(parts[1],out port))throw new Exception("Satir "+n+": IP:PORT:KULLANICI:SIFRE bekleniyor.");
            var p=new Profile{server=parts[0],port=port,username=parts[2],password=parts[3]};p.Validate();result.Add(p);
        }if(result.Count==0)throw new Exception("Listede proxy bulunamadi.");return result;
    }
}
internal static class Config {
    public static string[] TargetPaths(string path) { var selected=Path.GetFullPath(path);var list=new List<string>{selected};string client=Path.Combine(Path.GetDirectoryName(selected),"metin2client.bin");if(File.Exists(client)&&!String.Equals(client,selected,StringComparison.OrdinalIgnoreCase))list.Add(client);return list.ToArray(); }
    public static Dictionary<string,object> Build(Profile p,string address,string iface,string target,string log) {
        var paths=TargetPaths(target);
        return Data.D("log",Data.D("level","info","timestamp",true,"output",log),
            "inbounds",new object[]{Data.D("type","tun","tag","nevi-tun","interface_name","NiyazisugarProxy","address",new[]{"172.28.250.1/30","fdfe:dcba:9876::1/126"},"mtu",1500,"auto_route",true,"strict_route",true,"stack","mixed","dns_mode","hijack")},
            "dns",Data.D("servers",new object[]{Data.D("type","https","tag","direct-dns","server","1.1.1.1","server_port",443,"path","/dns-query","tls",Data.D("enabled",true,"server_name","cloudflare-dns.com"),"detour","direct")},"final","direct-dns","strategy","ipv4_only"),
            "outbounds",new object[]{Data.D("type","direct","tag","direct","bind_interface",iface),Data.D("type","socks","tag","sezar-proxy","server",address,"server_port",p.port,"version","5","username",p.username??"","password",p.password??"","bind_interface",iface)},
            "route",Data.D("default_interface",iface,"find_process",true,"rules",new object[]{Data.D("port",new[]{53},"action","hijack-dns"),Data.D("ip_cidr",new[]{"185.128.114.39/32"},"network","tcp","action","route","outbound","sezar-proxy"),Data.D("process_path",paths,"ip_version",6,"action","reject"),Data.D("process_path",paths,"action","route","outbound","sezar-proxy")},"final","direct"));
    }
}
internal sealed class Tunnel : IDisposable {
    Process engine;IntPtr job=IntPtr.Zero;string config,scopeReady,scopeStop,commands;bool appMode;public bool SessionMode {get{return appMode;}}public string Motor=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine","sing-box.exe");public string MetricsPath {get;private set;} public string LogPath {get;private set;} public bool Running {get{return engine!=null&&!engine.HasExited;}} public bool HasEngine {get{return engine!=null;}}
    [DllImport("dnsapi.dll")]static extern bool DnsFlushResolverCache();
    public async Task Start(Profile p,string target,bool applicationMode=false,string testHelper=null) {
        if(engine!=null)throw new Exception("Once mevcut baglantiyi durdur.");p.Validate();
        if(!Path.IsPathRooted(target)||!File.Exists(target))throw new Exception("EXE sec ile Sezar2 dosyasini sec.");
        appMode=applicationMode;if(appMode){if(Process.GetProcessesByName("NeviSOCKS-MultiProxy-Test").Length>0)throw new Exception("Önce çoklu proxy test uygulamasını kapat.");await StartScope(p,target,testHelper);return;}
        string exe=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine","sing-box.exe");if(!File.Exists(exe))exe=await Task.Run(()=>EngineBootstrap.Ensure(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sing-box.exe")));Motor=exe;
        IPAddress[] ips=await Task.Run(()=>Dns.GetHostAddresses(p.server));var address=ips.FirstOrDefault(x=>x.AddressFamily==AddressFamily.InterNetwork);if(address==null)throw new Exception("Proxy IPv4 olarak cozumlenemedi.");
        var adapter=NetworkRoutes.Select();
        Directory.CreateDirectory(Data.Home);
        File.WriteAllText(Path.Combine(Data.Home,"network-native.json"),Data.Json.Serialize(adapter));
        string runtime=Path.Combine(Data.Home,"runtime");Data.PrivateDirectory(runtime);config=Path.Combine(runtime,"active.json");LogPath=Path.Combine(runtime,"engine.log");
        if(File.Exists(LogPath))File.Delete(LogPath);
        File.WriteAllText(config,Data.Json.Serialize(Config.Build(p,address.ToString(),adapter.alias,target,LogPath)),new UTF8Encoding(false));
        try {
            var check=new ProcessStartInfo(exe,"check -c "+Data.Q(config)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
            using(var process=Process.Start(check)) {
                var error=process.StandardError.ReadToEndAsync();var output=process.StandardOutput.ReadToEndAsync();
                bool finished=await Task.Run(()=>process.WaitForExit(10000));if(!finished){process.Kill();throw new Exception("Motor kontrolu zaman asimina ugradi.");}
                string details=await error+await output;if(process.ExitCode!=0)throw new Exception("Yapilandirma gecersiz: "+Data.Redact(details,p));
            }
            DnsFlushResolverCache();
            engine=Process.Start(new ProcessStartInfo(exe,"run -c "+Data.Q(config)){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)});
            job=Job.Attach(engine.Handle);
        }catch{Stop();throw;}
    }
    async Task StartScope(Profile p,string target,string testHelper=null) {
        string exe=testHelper??await AppScopeBundle.Ensure();
        string runtime=Path.Combine(Data.Home,"runtime");Data.PrivateDirectory(runtime);
        config=Path.Combine(runtime,"app-scope.json");LogPath=Path.Combine(runtime,"engine.log");scopeReady=Path.Combine(runtime,"app-scope.ready");scopeStop=Path.Combine(runtime,"app-scope.stop");commands=Path.Combine(runtime,"sessions-"+Guid.NewGuid().ToString("N"));Data.PrivateDirectory(commands);MetricsPath=Path.Combine(runtime,"metrics-"+Guid.NewGuid().ToString("N")+".json");
        foreach(string file in new[]{LogPath,scopeReady,scopeStop})if(File.Exists(file))File.Delete(file);
        File.WriteAllText(config,Data.Json.Serialize(Data.D("server",p.server,"port",p.port,"username",p.username??"","password",p.password??"","paths",Config.TargetPaths(target),"log",LogPath,"sessionMode",true,"commands",commands,"metrics",MetricsPath)),new UTF8Encoding(false));
        try {
            engine=Process.Start(new ProcessStartInfo(exe,Data.Q(config)+" "+Data.Q(scopeReady)+" "+Data.Q(scopeStop)+" "+Process.GetCurrentProcess().Id){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)});
            job=Job.Attach(engine.Handle,true);
            DateTime until=DateTime.UtcNow.AddSeconds(15);
            while(!engine.HasExited&&!File.Exists(scopeReady)&&DateTime.UtcNow<until)await Task.Delay(100);
            if(engine.HasExited||!File.Exists(scopeReady))throw new Exception("Uygulama modu baslatilamadi. runtime/engine.log dosyasini kontrol et.");
        }catch{Stop();throw;}
    }
    public async Task<int> Launch(Profile profile,string target,string arguments="") {
        if(!Running)throw new Exception("Önce bağlan.");profile.Validate();
        if(!Path.IsPathRooted(target)||!File.Exists(target))throw new Exception("Geçerli oyun EXE dosyasını seç.");
        if(!appMode){using(var process=Process.Start(new ProcessStartInfo(target){WorkingDirectory=Path.GetDirectoryName(target),UseShellExecute=true}))return process.Id;}
        string request=Path.Combine(commands,Guid.NewGuid().ToString("N")+".request"),response=Path.ChangeExtension(request,"response");
        try{
            File.WriteAllText(request+".tmp",Data.Json.Serialize(Data.D("path",Path.GetFullPath(target),"arguments",arguments,"server",profile.server,"port",profile.port,"username",profile.username??"","password",profile.password??"","metricsKey",ProxyTelemetry.Key(profile))),new UTF8Encoding(false));File.Move(request+".tmp",request);
            DateTime until=DateTime.UtcNow.AddSeconds(15);
            while(Running&&!File.Exists(response)&&DateTime.UtcNow<until)await Task.Delay(50);
            if(!File.Exists(response))throw new Exception("Client başlatma yanıtı alınamadı. Kayıtları kontrol et.");
            var result=Data.Json.Deserialize<LaunchResult>(File.ReadAllText(response));
            if(result==null||result.pid<1)throw new Exception(result==null?"Başlatma yanıtı geçersiz.":result.error);return result.pid;
        }finally{foreach(string file in new[]{request,request+".tmp",response})try{File.Delete(file);}catch{}}
    }
    sealed class LaunchResult {public int pid{get;set;}public string error{get;set;}}
    public void Stop() {
        if(appMode&&engine!=null){try{File.WriteAllText(scopeStop,"STOP");engine.WaitForExit(3000);}catch{}}

        if(job!=IntPtr.Zero){Job.CloseHandle(job);job=IntPtr.Zero;}
        if(engine!=null){try{if(!engine.WaitForExit(3000)){engine.Kill();engine.WaitForExit(3000);}}finally{engine.Dispose();engine=null;}}
        if(config!=null){try{File.Delete(config);}catch{}config=null;}
        if(commands!=null){try{Directory.Delete(commands,true);}catch{}commands=null;}
        if(MetricsPath!=null){foreach(string file in new[]{MetricsPath,MetricsPath+".tmp"})try{File.Delete(file);}catch{}MetricsPath=null;}
    }
    public void Dispose(){Stop();}
}
internal static class Job {
    [StructLayout(LayoutKind.Sequential)]struct Basic{public long a,b;public uint flags;public UIntPtr min,max;public uint count;public UIntPtr affinity;public uint priority,scheduling;}
    [StructLayout(LayoutKind.Sequential)]struct IO{public ulong a,b,c,d,e,f;}
    [StructLayout(LayoutKind.Sequential)]struct Extended{public Basic basic;public IO io;public UIntPtr a,b,c,d;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateJobObject(IntPtr attributes,string name);
    [DllImport("kernel32.dll")]static extern bool SetInformationJobObject(IntPtr job,int type,IntPtr info,uint size);
    [DllImport("kernel32.dll")]static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    [DllImport("kernel32.dll")]public static extern bool CloseHandle(IntPtr handle);
    public static IntPtr Attach(IntPtr process,bool allowBreakaway=false){var job=CreateJobObject(IntPtr.Zero,null);if(job==IntPtr.Zero)throw new Exception("Motor yasam dongusu olusturulamadi.");var info=new Extended();info.basic.flags=0x2000|(allowBreakaway?0x1000u:0u);int size=Marshal.SizeOf(info);var ptr=Marshal.AllocHGlobal(size);try{Marshal.StructureToPtr(info,ptr,false);if(!SetInformationJobObject(job,9,ptr,(uint)size)||!AssignProcessToJobObject(job,process)){CloseHandle(job);throw new Exception("Motor yasam dongusune baglanamadi.");}}finally{Marshal.FreeHGlobal(ptr);}return job;}
}
}

