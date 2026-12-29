// Integration scenario adapted from buraakoztoprak/socksproject native/NeviSocks/MultiProxyTests.cs (2.0.21) at user request.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
static class ScopeTests {
    static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
    static byte[] Read(Stream stream,int count){var bytes=new byte[count];int offset=0;while(offset<count){int n=stream.Read(bytes,offset,count-offset);if(n==0)throw new EndOfStreamException();offset+=n;}return bytes;}
    sealed class Server:IDisposable {
        readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);public int Port;
        public Server(Action<NetworkStream> handler){
            listener.Start();Port=((IPEndPoint)listener.LocalEndpoint).Port;
            var thread=new Thread(delegate(){try{while(true){var client=listener.AcceptTcpClient();var worker=new Thread(delegate(){try{using(client){client.ReceiveTimeout=10000;handler(client.GetStream());}}catch(Exception){}});worker.IsBackground=true;worker.Start();}}catch(Exception){}});thread.IsBackground=true;thread.Start();
        }
        public void Dispose(){listener.Stop();}
    }
    // Authenticated SOCKS5 server that answers with its marker instead of contacting the destination.
    sealed class Socks:IDisposable {
        readonly Server server;public int Accepted;public List<string> Targets=new List<string>();public ProxyItem Item;
        public Socks(char marker,string user,string password,string expectedPassword){
            server=new Server(delegate(NetworkStream s){
                var hello=Read(s,2);Read(s,hello[1]);s.Write(new byte[]{5,2},0,2);Read(s,1);string u=Encoding.UTF8.GetString(Read(s,Read(s,1)[0])),p=Encoding.UTF8.GetString(Read(s,Read(s,1)[0]));
                bool ok=u==user&&p==expectedPassword;s.Write(new byte[]{1,(byte)(ok?0:1)},0,2);if(!ok)return;
                var r=Read(s,10);lock(Targets)Targets.Add(r[4]+"."+r[5]+"."+r[6]+"."+r[7]+":"+(r[8]*256+r[9]));
                s.Write(new byte[]{5,0,0,1,127,0,0,1,0,0},0,10);s.WriteByte((byte)marker);Interlocked.Increment(ref Accepted);
            });
            Item=new ProxyItem{Host="127.0.0.1",Port=server.Port,User=user,Password=password};
        }
        public void Dispose(){server.Dispose();}
    }
    public static void Run(){
        var rates=new TrafficRates();long at=DateTime.UtcNow.Ticks,second=TimeSpan.TicksPerSecond;rates.Update(at,1024,2048);Assert(rates.Upload==0&&rates.Download==0,"first sample has no rate");
        rates.Update(at+second,2048,4096);Assert(rates.Upload==1024&&rates.Download==2048,"byte rate");rates.Update(at+second,2048,4096);Assert(rates.Download==2048,"repeated sample keeps rate");
        rates.Update(at+2*second,2048,4096);Assert(rates.Download==0,"idle rate");rates.Update(at+3*second,0,0);Assert(rates.Upload==0,"counter reset");
        Assert(TrafficRates.Text(1536)=="1,5 KB/s"&&TrafficRates.Quality(40,false)=="Çok iyi"&&TrafficRates.Quality(150,false)=="İyi"&&TrafficRates.Quality(40,true)=="Sorunlu"&&TrafficRates.Quality(null,false)=="Yanıt yok","rate text and quality");

        var p=new AppPreferences();p.Slots[0].Launcher="old.exe";p.Slots[0].IP="203.0.113.5";ClientTabs.Prepare(p);Assert(p.Clients.Count==1&&p.Clients[0].Launcher=="old.exe"&&p.Clients[0].Proxy==-1&&!p.PerClientProxy,"earlier settings become the first client");
        p.Clients[0].Proxy=2;ClientTabs.Add(p,3);Assert(p.Clients[1].Proxy==0&&p.ActiveClient==1&&p.Clients[1].Id==2,"next proxy");ClientTabs.Add(p,3);ClientTabs.ProxyRemoved(p,0,2);Assert(p.Clients[0].Proxy==1&&p.Clients[1].Proxy==0&&p.Clients[2].Proxy==0,"proxy removal keeps assignments");
        ClientTabs.Close(p,0);Assert(p.ActiveClient==1&&p.Clients[1].Id==3,"closing an earlier tab");string file=Path.GetTempFileName();try{p.SaveTo(file);var loaded=AppPreferences.LoadFrom(file);Assert(loaded.Clients.Count==2&&loaded.Slots.Length==2&&loaded.NextClient==4,"tabs persist and old layout stays readable");}finally{File.Delete(file);}
        Comparison().GetAwaiter().GetResult();Bundle();Channel();
        Console.WriteLine("Client tabs, live rates, TCP comparison, engine bundle and engine channel tests passed.");
    }
    static async Task Comparison(){
        Assert(TcpComparison.Parse(TcpComparison.Alpar2).Count==3,"default targets");foreach(string bad in new string[]{"","1.2.3.4","1.2.3:80","host:80","1.2.3.4:0"}){bool rejected=false;try{TcpComparison.Parse(bad);}catch(Exception){rejected=true;}Assert(rejected,"invalid target "+bad);}
        var target=new IPEndPoint(IPAddress.Parse("192.0.2.7"),30001);
        using(var hello=new Server(delegate(NetworkStream s){s.WriteByte(42);s.ReadByte();}))using(var silent=new Server(delegate(NetworkStream s){s.ReadByte();}))using(var good=new Socks('A',"u","secret","secret"))using(var wrong=new Socks('A',"u","secret","other")){
            var r=await TcpComparison.Probe(null,new IPEndPoint(IPAddress.Loopback,hello.Port),2000,500);Assert(r.Connected&&r.Outcome=="sunucu yanıt verdi","direct greeting");
            r=await TcpComparison.Probe(null,new IPEndPoint(IPAddress.Loopback,silent.Port),2000,200);Assert(r.Connected&&r.Outcome.StartsWith("sunucu sessiz")&&r.Error==null,"silence is not a failure");
            r=await TcpComparison.Probe(good.Item,target,2000,500);Assert(r.Connected&&r.Outcome=="sunucu yanıt verdi"&&good.Targets[0]=="192.0.2.7:30001","proxy greeting");
            r=await TcpComparison.Probe(wrong.Item,target,2000,500);Assert(!r.Connected&&r.Error.Contains("şifresi")&&!r.ToString().Contains("secret"),"proxy rejection");
        }
    }
    static void Bundle(){
        string root=Path.Combine(Path.GetTempPath(),"ScopeBundle-"+Guid.NewGuid().ToString("N")),source=Path.Combine(root,"src"),zip=Path.Combine(root,"local.zip"),home=Path.Combine(root,"home");
        Directory.CreateDirectory(source);
        try{
            string exe=Path.Combine(source,ScopeBundle.Executable);File.WriteAllText(exe,"engine");ZipFile.CreateFromDirectory(source,zip);
            var manifest=new ScopeManifest{sha256=Updates.Hash(zip),files=new Dictionary<string,string>{{ScopeBundle.Executable,Updates.Hash(exe)}}};
            Func<string> ensure=delegate{return ScopeBundle.Ensure(manifest,home,zip,"http://127.0.0.1:9/none",delegate{});};
            string installed=ensure();Assert(File.ReadAllText(installed)=="engine","bundle install");File.WriteAllText(installed,"tampered");Assert(File.ReadAllText(ensure())=="engine","changed engine is replaced");
            File.WriteAllText(installed,"tampered");File.WriteAllText(zip,"broken");bool rejected=false;try{ensure();}catch(Exception){rejected=true;}Assert(rejected,"unverified engine is never used");
        }finally{Directory.Delete(root,true);}
    }
    static void Channel(){
        var lines=new List<string>();var engine=new ScopeEngine("none.exe",lines.Add);var item=new ProxyItem{Host="192.0.2.1",Port=1080,User="u",Password="p"};
        Assert(engine.Stats(item).BytesDown==0,"no counters yet");engine.Receive("@metrics []");engine.Receive("2026-01-01 00:00:00 ERROR HOST_ERROR WinDivert: x");Assert(engine.Fatal=="WinDivert: x"&&lines.Count==1,"engine failure reason");
    }
    static void WaitFile(string file,string expected){
        var clock=Stopwatch.StartNew();while(!File.Exists(file)&&clock.ElapsedMilliseconds<25000)Thread.Sleep(50);Thread.Sleep(50);
        string error=file.Substring(0,file.LastIndexOf('.'))+".error";Assert(File.Exists(file),"no result "+file+(File.Exists(error)?" "+File.ReadAllText(error):""));string text=File.ReadAllText(file);Assert(text==expected,"unexpected result "+file+": "+text);
    }
    static void Until(Func<bool> condition,string message){var clock=Stopwatch.StartNew();while(!condition()){if(clock.ElapsedMilliseconds>12000)throw new Exception(message);Thread.Sleep(100);}}
    // Needs Windows, administrator rights and the real helper with its driver.
    public static void Integration(string helper,string fixture){
        string root=Path.Combine(Path.GetTempPath(),"ScopeRun-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);var started=new List<Process>();var log=new StringBuilder();
        Func<string,string> at=delegate(string name){return Path.Combine(root,name);};
        using(var a=new Socks('A',"user-a","password-a","password-a"))using(var b=new Socks('B',"user-b","password-b","password-b"))using(var wrong=new Socks('W',"user-w","password-w","different"))
        using(var plain=new Server(delegate(NetworkStream s){s.WriteByte((byte)'D');})){
            var ready=new ManualResetEvent(false);var engine=new ScopeEngine(helper,delegate(string line){lock(log)log.AppendLine(line);if(line.Contains("INFO SCOPE_READY"))ready.Set();});
            try{
                engine.Start();Assert(EngineGuard.AttachScope(engine.Process),"job object");engine.Listen();Assert(ready.WaitOne(20000),"engine start: "+engine.Fatal);
                Func<ProxyItem,string,string,string,Process> open=delegate(ProxyItem proxy,string arguments,string ip,string unused){var process=Process.GetProcessById(engine.Launch(proxy,fixture,ip,arguments));started.Add(process);return process;};
                string game=" 198.51.100.7 4000";
                open(a.Item,Updates.Quote(at("a"))+game,"","");WaitFile(at("a.0"),"A");open(b.Item,Updates.Quote(at("b"))+game,"","");WaitFile(at("b.0"),"B");
                File.WriteAllText(at("a.go"),"go");File.WriteAllText(at("b.go"),"go");WaitFile(at("a.1"),"A");WaitFile(at("b.1"),"B");
                open(a.Item,"--child "+Updates.Quote(at("child"))+game,"","");WaitFile(at("child.0"),"A");started.Add(Process.GetProcessById(Int32.Parse(File.ReadAllText(at("child.pid")))));File.WriteAllText(at("child.go"),"go");WaitFile(at("child.1"),"A");
                Assert(a.Accepted==4&&b.Accepted==2&&a.Targets[0]=="198.51.100.7:4000","connections per proxy "+a.Accepted+"/"+b.Accepted);
                // Web ports leave through the normal connection, except towards the configured game server.
                open(a.Item,Updates.Quote(at("webgame"))+" 198.51.100.7 443","198.51.100.7","");WaitFile(at("webgame.0"),"A");
                open(b.Item,Updates.Quote(at("web"))+" 198.51.100.7 80","","");Thread.Sleep(3000);Assert(!File.Exists(at("web.0"))&&b.Accepted==2,"web port bypasses the proxy");
                // Programs that the app did not start are untouched, also when they are the same file.
                var other=Process.Start(new ProcessStartInfo(fixture,Updates.Quote(at("direct"))+" 127.0.0.1 "+plain.Port){UseShellExecute=false});started.Add(other);WaitFile(at("direct.0"),"D");
                Until(delegate{var sa=engine.Stats(a.Item);var sb=engine.Stats(b.Item);return sa.BytesDown==5&&sb.BytesDown==2&&sa.LastError==null;},"live counters");
                open(wrong.Item,Updates.Quote(at("wrong"))+game,"","");Until(delegate{return engine.Stats(wrong.Item).LastError=="proxy kullanıcı adı veya şifresi yanlış";},"proxy login failure is reported");
                var alive=started.FindAll(delegate(Process x){return !x.HasExited;});Assert(alive.Count>=4,"clients are running");engine.Stop();Assert(engine.Process.WaitForExit(10000),"engine stops");Thread.Sleep(500);
                foreach(var process in alive)Assert(!process.HasExited||process.ExitCode!=-1,"stopping the engine must not end a game");Assert(alive.FindAll(delegate(Process x){return !x.HasExited;}).Count>=3,"games survive the engine");
                string text;lock(log)text=log.ToString();foreach(string secret in new string[]{"password-a","password-b","password-w","user-a"})Assert(!text.Contains(secret),"credentials in the engine log");
                Console.WriteLine("Per-client engine: two proxies with one EXE, reconnects, child processes, web ports, untouched programs, live counters, login failure and clean stop passed.");
            }catch(Exception){lock(log)Console.WriteLine(log.ToString());throw;}
            finally{foreach(var process in started)try{if(!process.HasExited)process.Kill();}catch(Exception){}try{if(!engine.Process.HasExited)engine.Process.Kill();}catch(Exception){}}
        }
    }
}
