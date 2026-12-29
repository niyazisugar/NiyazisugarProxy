using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace NeviSocks {
internal static class SelfTests {
    internal static async Task<int> ScopeRun(string target,int port,string ready,string stop,string report) {
        using(var tunnel=new Tunnel()){
            try {
                await tunnel.Start(new Profile{server="127.0.0.1",port=port,username="scope-test",password="local-test"},target,true);
                File.WriteAllText(ready,"READY");DateTime until=DateTime.UtcNow.AddSeconds(75);
                while(!File.Exists(stop)&&DateTime.UtcNow<until){if(!tunnel.Running)throw new Exception("Integrated helper exited unexpectedly.");await Task.Delay(100);}
                if(!File.Exists(stop))throw new Exception("Integrated scope test timed out.");
                tunnel.Stop();File.Copy(tunnel.LogPath,report,true);return 0;
            }catch(Exception ex){tunnel.Stop();File.WriteAllText(report,"HOST_ERROR "+ex);return 1;}
        }
    }
    static void Assert(bool value,string text){if(!value)throw new Exception(text);}
    static void Reject(Action action,string text){bool rejected=false;try{action();}catch{rejected=true;}Assert(rejected,text);}
    public static int Run(string report) {
        var lines=new List<string>();string fixture=Path.Combine(Path.GetTempPath(),"NeviNative-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fixture);
        try {
            string target=Path.Combine(fixture,"Sezar","sezar.exe");Directory.CreateDirectory(Path.GetDirectoryName(target));File.WriteAllText(target,"fixture");string client=Path.Combine(Path.GetDirectoryName(target),"metin2client.bin");File.WriteAllText(client,"fixture");
            var paths=Config.TargetPaths(target);Assert(paths.Length==2&&paths.Contains(client),"same-folder client missing");Assert(!paths.Contains(Path.Combine(fixture,"Other","metin2client.bin")),"other server matched");
            var p=new Profile{server="192.0.2.1",port=5342,username="tester",password="example"};var config=Config.Build(p,p.server,"Ethernet 4",target,"engine.log");File.WriteAllText(report+".config.json",Data.Json.Serialize(config));
            var route=(Dictionary<string,object>)config["route"];Assert((string)route["final"]=="direct","default egress changed");var rules=(object[])route["rules"];var fallback=(Dictionary<string,object>)rules[1];Assert(((string[])fallback["ip_cidr"])[0]=="185.128.114.39/32"&&(string)fallback["network"]=="tcp","fallback scope changed");
            Assert((string)((Dictionary<string,object>)config["dns"])["strategy"]=="ipv4_only","DNS strategy changed");lines.Add("PASS routing and game path scope");
            string profileRoot=Path.Combine(fixture,"profiles");Directory.CreateDirectory(profileRoot);var settings=new Settings{profiles=new List<Profile>{p},game=target,selected=0};
            byte[] legacy=ProtectedData.Protect(Encoding.Unicode.GetBytes(Data.Json.Serialize(settings)),null,DataProtectionScope.CurrentUser);File.WriteAllText(Path.Combine(profileRoot,"profiles.dpapi"),BitConverter.ToString(legacy).Replace("-",""));
            var imported=Profiles.Load(profileRoot);Assert(imported.profiles[0].password==p.password&&imported.game==target,"legacy migration failed");Assert(File.Exists(Path.Combine(profileRoot,"profiles.dpapi")),"legacy backup changed");
            Profiles.Save(imported,profileRoot);Assert(Profiles.Load(profileRoot).profiles[0].server==p.server,"native profile roundtrip failed");Assert(!Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(profileRoot,"profiles-native.dat"))).Contains(p.password),"profile plaintext stored");
            string actualLegacy=Environment.GetEnvironmentVariable("NEVI_LEGACY_TEST");if(!String.IsNullOrEmpty(actualLegacy)){var migrated=Profiles.Load(actualLegacy);Assert(migrated.game=="legacy.exe"&&migrated.profiles[0].password=="legacy-password","PowerShell DPAPI migration failed");}
            lines.Add("PASS encrypted profiles and legacy DPAPI migration");
            ClientTabTests.Run(Path.Combine(fixture,"client-tabs"),report);lines.Add("PASS client tab migration, independent proxy/game settings, encrypted reload, close, overflow and profile selection");
            ProxyTelemetryTests.Run(report);lines.Add("PASS traffic rates, idle/reset/stale handling, quality, credential isolation and real TCP latency probe");
            PreviousVersion.Test(Path.Combine(fixture,"previous"));lines.Add("PASS proxy list, game and client tabs taken over from versions 1.x");
            var synthetic=new[]{new NetworkRoutes.Route{Index=1,NextHop=0,Metric=1},new NetworkRoutes.Route{Index=2,NextHop=1,Metric=25},new NetworkRoutes.Route{Index=3,NextHop=1,Metric=50},new NetworkRoutes.Route{Destination=1,Mask=UInt32.MaxValue,Index=1,NextHop=1,Metric=0}};
            Assert(NetworkRoutes.Choose(synthetic,new HashSet<uint>{1,2,3}).Index==2,"virtual or proxy-specific route was selected");
            File.WriteAllText(report+".network.json",Data.Json.Serialize(NetworkRoutes.Select()));
            lines.Add("PASS default route selection and zero-gateway exclusion");
            TestLoopGuard(fixture,lines);
            foreach(bool fail in new[]{false,true})Transaction(fail,lines);
            using(var child=Process.Start(new ProcessStartInfo("cmd.exe","/c ping -n 30 127.0.0.1 >nul"){UseShellExecute=false,CreateNoWindow=true})){
                IntPtr job=Job.Attach(child.Handle);Job.CloseHandle(job);Assert(child.WaitForExit(5000),"engine job did not close child");
            }lines.Add("PASS job cleanup after GUI exit");
            File.WriteAllText(report,String.Join(Environment.NewLine,lines));return 0;
        }catch(Exception e){lines.Add("FAIL "+e.ToString());File.WriteAllText(report,String.Join(Environment.NewLine,lines));return 1;}
        finally{try{Directory.Delete(fixture,true);}catch{}}
    }
    static void TestLoopGuard(string fixture,List<string> results) {
        string motor=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine","sing-box.exe");
        string[] repeated=Enumerable.Repeat("INFO router: found process path: "+motor,200).ToArray();
        Assert(MainForm.EngineLoop(repeated,motor),"engine loop not detected");
        Assert(!MainForm.EngineLoop(Enumerable.Repeat("INFO router: found process path: C:\\Games\\metin2client.bin",200),motor),"game traffic incorrectly treated as engine loop");
        string log=Path.Combine(fixture,"guard.log");
        using(var logger=new FileStream(log,FileMode.Create,FileAccess.Write,FileShare.ReadWrite)) {
            byte[] bytes=Encoding.UTF8.GetBytes(String.Join(Environment.NewLine,repeated));logger.Write(bytes,0,bytes.Length);logger.Flush();
            Assert(MainForm.ReadLog(log).Length==200,"active writer blocked log reading");
            using(var child=Process.Start(new ProcessStartInfo("cmd.exe","/c ping -n 30 127.0.0.1 >nul"){UseShellExecute=false,CreateNoWindow=true}))
            using(var form=new MainForm(null,false)) {
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var tunnel=(Tunnel)typeof(MainForm).GetField("tunnel",flags).GetValue(form);
                typeof(Tunnel).GetField("engine",flags).SetValue(tunnel,Process.GetProcessById(child.Id));
                typeof(Tunnel).GetField("job",flags).SetValue(tunnel,Job.Attach(child.Handle));
                typeof(Tunnel).GetProperty("LogPath").GetSetMethod(true).Invoke(tunnel,new object[]{log});
                var label=(Label)typeof(MainForm).GetField("status",flags).GetValue(form);
                bool stopped=false;DateTime until=DateTime.UtcNow.AddSeconds(15);
                using(var watcher=new System.Windows.Forms.Timer{Interval=100}) {
                    watcher.Tick+=delegate{if(child.HasExited){stopped=label.Text.StartsWith("Koruma:");form.Close();}else if(DateTime.UtcNow>until){form.Close();}};
                    watcher.Start();Application.Run(form);watcher.Stop();
                }
                Assert(stopped&&child.HasExited,"loop guard did not stop engine through real UI timer");
            }
        }
        results.Add("PASS live log sharing and automatic engine-loop shutdown");
    }
    static void Transaction(bool fail,List<string> lines) {
        string stage=Path.Combine(Updates.UpdatesHome,Guid.NewGuid().ToString("N"));string root=Path.Combine(stage,"install");Data.PrivateDirectory(stage);Directory.CreateDirectory(root);
        Process replacement=null,restored=null;
        try {
            foreach(string dir in new[]{stage,root})File.Copy(Application.ExecutablePath,Path.Combine(dir,"NiyazisugarProxy.exe"));File.WriteAllText(Path.Combine(stage,"version.txt"),Program.AppVersion+"\n");if(fail)File.WriteAllText(Path.Combine(root,"version.txt"),"1.0.0\n");
            var m=new UpdateManifest{schema=2,version=Program.AppVersion,commit=new string('a',40),files=new List<UpdateFile>()};
            foreach(string name in new[]{"NiyazisugarProxy.exe","version.txt"}){byte[] b=File.ReadAllBytes(Path.Combine(stage,name));m.files.Add(new UpdateFile{name=name,size=b.Length,sha256=Data.Hash(b)});}File.WriteAllText(Path.Combine(stage,"manifest.json"),Data.Json.Serialize(m));
            Updates.Verify(stage,m);string saved=m.files[0].name;m.files[0].name="../escape.exe";Reject(()=>Updates.Validate(m),"traversal accepted");m.files[0].name=saved;
            byte[] original=File.ReadAllBytes(Path.Combine(stage,"NiyazisugarProxy.exe"));File.AppendAllText(Path.Combine(stage,"NiyazisugarProxy.exe"),"tamper");Reject(()=>Updates.Verify(stage,m),"tampered exe accepted");File.WriteAllBytes(Path.Combine(stage,"NiyazisugarProxy.exe"),original);
            bool result=Updates.Apply(root,stage,Int32.MaxValue,true,delegate(string ready,bool restore){
                if(restore){string marker=Path.Combine(stage,"restored.txt");restored=Process.Start(new ProcessStartInfo(Path.Combine(root,"NiyazisugarProxy.exe"),"--smoke "+Data.Q(marker)){UseShellExecute=false,CreateNoWindow=true});return restored;}
                replacement=fail?Process.Start(new ProcessStartInfo("cmd.exe","/c exit 2"){UseShellExecute=false,CreateNoWindow=true}):Process.Start(new ProcessStartInfo(Path.Combine(root,"NiyazisugarProxy.exe"),"--ready "+Data.Q(ready)){UseShellExecute=false,CreateNoWindow=true});return Process.GetProcessById(replacement.Id);
            });
            Assert(result==!fail,"transaction result incorrect");Assert(File.ReadAllText(Path.Combine(root,"version.txt")).Trim()==(fail?"1.0.0":Program.AppVersion),"rollback/install file state incorrect");
            if(fail){Assert(restored!=null&&restored.WaitForExit(15000),"restored UI did not exit");Assert(File.Exists(Path.Combine(stage,"restored.txt")),"restored UI did not show");}
            lines.Add(fail?"PASS failed-start rollback and restored UI":"PASS verified install and replacement UI");
        }finally{
            if(replacement!=null){try{if(!replacement.HasExited){replacement.Kill();replacement.WaitForExit(5000);}}catch(ObjectDisposedException){}replacement.Dispose();}
            if(restored!=null){if(!restored.HasExited)restored.Kill();restored.Dispose();}
            try{Directory.Delete(stage,true);}catch{}
        }
    }
}
}

