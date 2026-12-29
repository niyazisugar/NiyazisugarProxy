using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Web.Script.Serialization;
static class RelayTests {
    sealed class Fake : IDisposable {
        TcpListener listener=new TcpListener(IPAddress.Loopback,0);List<TcpClient> clients=new List<TcpClient>();bool closed;readonly byte marker;
        public int Port {get{return ((IPEndPoint)listener.LocalEndpoint).Port;}}
        public Fake(byte value){marker=value;listener.Start();Task.Run((Action)Accept);}
        void Accept(){while(!closed){try{var client=listener.AcceptTcpClient();lock(clients)clients.Add(client);Task.Run(delegate{try{client.ReceiveTimeout=client.SendTimeout=3000;var stream=client.GetStream();byte[] hello=Read(stream,3);if(hello[0]!=5||hello[2]!=2)throw new Exception("Expected auth");stream.Write(new byte[]{5,2},0,2);var auth=Read(stream,2);var user=Read(stream,auth[1]);int n=stream.ReadByte();var password=Read(stream,n);if(Encoding.UTF8.GetString(user)!="test-user"||Encoding.UTF8.GetString(password)!="test-password")throw new Exception("Authentication mismatch");stream.Write(new byte[]{1,0},0,2);Read(stream,10);stream.Write(new byte[]{5,0,0,1,127,0,0,1,0,80},0,10);client.ReceiveTimeout=0;while(stream.ReadByte()>=0)stream.WriteByte(marker);}catch(Exception){}finally{client.Close();}});}catch(Exception){if(closed)return;}}}
        public void Dispose(){closed=true;listener.Stop();lock(clients)foreach(var client in clients)client.Close();}
    }
    static byte[] Read(Stream stream,int count){var bytes=new byte[count];int offset=0;while(offset<count){int n=stream.Read(bytes,offset,count-offset);if(n==0)throw new EndOfStreamException();offset+=n;}return bytes;}
    static TcpClient Connect(int port,byte destination=99){var socket=new TcpClient();socket.Connect(IPAddress.Loopback,port);socket.ReceiveTimeout=socket.SendTimeout=3000;var stream=socket.GetStream();stream.Write(new byte[]{5,1,0},0,3);var methods=Read(stream,2);if(methods[1]!=0)throw new Exception("Relay methods");stream.Write(new byte[]{5,1,0,1,192,0,2,destination,0,80},0,10);if(Read(stream,10)[1]!=0)throw new Exception("Relay connect");return socket;}
    static void Echo(TcpClient socket,byte marker){var stream=socket.GetStream();stream.WriteByte(42);if(stream.ReadByte()!=marker)throw new Exception("Wrong upstream proxy");}
    public static void VerifyLiveEngine(string binary,string iface){
        using(var first=new Fake(65))using(var second=new Fake(66))using(var a=new SlotRelay())using(var b=new SlotRelay())using(var live=new LiveRouting()){
            a.SetProxy(new ProxyItem{Host="127.0.0.1",Port=first.Port,User="test-user",Password="test-password"});b.SetProxy(new ProxyItem{Host="127.0.0.1",Port=second.Port,User="test-user",Password="test-password"});
            var slotOne=new ClientRoute{Proxy=new ProxyItem{Host="127.0.0.1",Port=first.Port},Patterns=new string[]{"^no-such-game-one$"},IP="192.0.2.99",Tag="game-proxy-1"};
            live.Update(new ClientRoute[]{slotOne,null});var config=live.Config(new int[]{a.Port,b.Port},iface);
            var reservation=new TcpListener(IPAddress.Loopback,0);reservation.Start();int port=((IPEndPoint)reservation.LocalEndpoint).Port;reservation.Stop();
            config["inbounds"]=new object[]{RoutingConfig.D("type","socks","tag","test-in","listen","127.0.0.1","listen_port",port)};
            string path=Path.GetTempFileName();File.WriteAllText(path,new JavaScriptSerializer().Serialize(config));
            try{using(var process=new Process{StartInfo=new ProcessStartInfo(binary,"run -c "+Updates.Quote(path)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true}}){
                var ready=new ManualResetEvent(false);var output=new System.Text.StringBuilder();DataReceivedEventHandler log=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null){lock(output)output.AppendLine(e.Data);if(e.Data.Contains("sing-box started"))ready.Set();}};process.ErrorDataReceived+=log;process.OutputDataReceived+=log;
                process.Start();process.BeginErrorReadLine();process.BeginOutputReadLine();try{
                    if(!ready.WaitOne(10000))throw new Exception("Live engine startup failed: "+output);
                    using(var active=Connect(port)){Echo(active,65);
                        live.Update(new ClientRoute[]{slotOne,new ClientRoute{Proxy=new ProxyItem{Host="127.0.0.1",Port=second.Port},Patterns=new string[]{"^no-such-game-two$"},IP="192.0.2.100",Tag="game-proxy-2"}});
                        bool routed=false;var timer=Stopwatch.StartNew();while(timer.ElapsedMilliseconds<15000){try{using(var later=Connect(port,100))Echo(later,66);routed=true;break;}catch(Exception){Thread.Sleep(250);}}
                        if(!routed)throw new Exception("Runtime second-slot rule reload failed: "+output);Echo(active,65);
                        b.Stop();live.Update(new ClientRoute[]{slotOne,null});Echo(active,65);
                        Console.WriteLine("Real sing-box runtime rule reload preserved the first TCP session while adding/stopping slot two.");
                    }
                }finally{if(!process.HasExited){process.Kill();process.WaitForExit(5000);}ready.Dispose();}
            }}finally{File.Delete(path);}
        }
    }
    static void Until(Func<bool> condition,string message){var timer=Stopwatch.StartNew();while(!condition()){if(timer.ElapsedMilliseconds>5000)throw new Exception(message);Thread.Sleep(20);}}
    static int StartServer(Action<NetworkStream> handler,List<TcpListener> open){var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();open.Add(listener);var thread=new Thread(delegate(){try{while(true){var client=listener.AcceptTcpClient();var worker=new Thread(delegate(){try{using(client)handler(client.GetStream());}catch(Exception){}});worker.IsBackground=true;worker.Start();}}catch(Exception){}});thread.IsBackground=true;thread.Start();return ((IPEndPoint)listener.LocalEndpoint).Port;}
    static bool Echoes(string address,int port){
        for(int attempt=0;attempt<3;attempt++)try{using(var socket=new TcpClient()){socket.ReceiveTimeout=4000;var pending=socket.BeginConnect(IPAddress.Parse(address),port,null,null);if(!pending.AsyncWaitHandle.WaitOne(4000))continue;socket.EndConnect(pending);var stream=socket.GetStream();stream.WriteByte(41);if(stream.ReadByte()==42)return true;}}catch(Exception){Thread.Sleep(300);}
        return false;
    }
    // The test proxy cannot answer HTTP, so a real reply proves the connection bypassed it.
    static bool Web(){
        for(int attempt=0;attempt<5;attempt++)try{using(var socket=new TcpClient()){socket.ReceiveTimeout=8000;socket.Connect("github.com",80);var stream=socket.GetStream();var request=Encoding.ASCII.GetBytes("HEAD / HTTP/1.0\r\nHost: github.com\r\n\r\n");stream.Write(request,0,request.Length);if(Encoding.ASCII.GetString(Read(stream,5))=="HTTP/")return true;}}catch(Exception){Thread.Sleep(500);}
        return false;
    }
    static void WithTunnel(string binary,Dictionary<string,object> config,Action action){
        string file=Path.GetTempFileName();var output=new StringBuilder();var ready=new ManualResetEvent(false);
        try{
            File.WriteAllText(file,new JavaScriptSerializer().Serialize(config),new UTF8Encoding(false));
            using(var engine=new Process{StartInfo=new ProcessStartInfo(binary,"run -c "+Updates.Quote(file)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true}}){
                DataReceivedEventHandler read=delegate(object sender,DataReceivedEventArgs e){if(e.Data==null)return;lock(output)output.AppendLine(e.Data);if(e.Data.Contains("sing-box started"))ready.Set();};
                engine.OutputDataReceived+=read;engine.ErrorDataReceived+=read;engine.Start();engine.BeginOutputReadLine();engine.BeginErrorReadLine();
                try{if(!ready.WaitOne(45000))throw new Exception("Tunnel start failed");action();}
                catch(Exception ex){lock(output)throw new Exception(ex.Message+"\n"+output);}
                finally{if(!engine.HasExited)engine.Kill();engine.WaitForExit(5000);}
            }
        }finally{File.Delete(file);}
    }
    // Windows only: opens the real tunnel, sends this process through relay and proxy, kills the engine
    // the way the Stop button does and starts again immediately.
    public static void VerifyTunnel(string binary,string adapter){
        var servers=new List<TcpListener>();string self=Process.GetCurrentProcess().MainModule.FileName;
        try{using(var relay=new SlotRelay())using(var unused=new SlotRelay())using(var live=new LiveRouting()){
            relay.SetProxy(new ProxyItem{Host="127.0.0.1",Port=StartServer(delegate(NetworkStream stream){Read(stream,3);stream.Write(new byte[]{5,0},0,2);Read(stream,10);stream.Write(new byte[]{5,0,0,1,0,0,0,0,0,0},0,10);int value;while((value=stream.ReadByte())>=0)stream.WriteByte((byte)(value+1));},servers)});
            live.Update(new ClientRoute[]{new ClientRoute{Proxy=new ProxyItem{Host="127.0.0.1",Port=1},Patterns=new string[]{"(?i)^"+System.Text.RegularExpressions.Regex.Escape(self)+"$"},IP="203.0.113.8",Tag="game-proxy-1"},null});
            for(int run=1;run<=3;run++){
                string file=Path.GetTempFileName(),log="";bool started=false;var sync=new object();
                try{
                    File.WriteAllText(file,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(live.Config(new int[]{relay.Port,unused.Port},adapter)),new UTF8Encoding(false));
                    using(var engine=new Process{StartInfo=new ProcessStartInfo(binary,"run -c "+Updates.Quote(file)){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true}}){
                        DataReceivedEventHandler read=delegate(object sender,DataReceivedEventArgs e){if(e.Data==null)return;lock(sync){log+=e.Data+"\n";if(e.Data.Contains("sing-box started"))started=true;}};
                        engine.OutputDataReceived+=read;engine.ErrorDataReceived+=read;var timer=Stopwatch.StartNew();engine.Start();engine.BeginOutputReadLine();engine.BeginErrorReadLine();
                        try{
                            while(true){lock(sync)if(started)break;if(engine.HasExited||timer.ElapsedMilliseconds>45000){Thread.Sleep(300);lock(sync)throw new Exception("Tunnel start "+run+" failed: "+log);}Thread.Sleep(50);}
                            long opened=timer.ElapsedMilliseconds;string problem="";bool carried=false;
                            for(int attempt=0;attempt<10&&!carried;attempt++)try{using(var game=new TcpClient()){game.ReceiveTimeout=5000;var pending=game.BeginConnect(IPAddress.Parse(run==1?"203.0.113.8":"203.0.113.99"),5000,null,null);if(!pending.AsyncWaitHandle.WaitOne(5000))throw new Exception("connect timeout");game.EndConnect(pending);var stream=game.GetStream();stream.WriteByte(41);carried=stream.ReadByte()==42;if(carried&&relay.Stats().Verified<1)throw new Exception("Carried traffic not reported");}}catch(Exception ex){problem=ex.Message;Thread.Sleep(500);}
                            if(!carried)lock(sync)throw new Exception("Tunnel traffic "+run+" failed: "+problem+"\n"+log);
                            Console.WriteLine("Tunnel run "+run+": started in "+opened+" ms, process traffic reached the proxy.");
                        }finally{if(!engine.HasExited)engine.Kill();engine.WaitForExit(5000);}
                    }
                }finally{File.Delete(file);}
            }
            // As the launcher, this process must use the normal connection except towards the server IP.
            var launcher=new ClientRoute{Proxy=new ProxyItem{Host="127.0.0.1",Port=1},Patterns=new string[]{"(?i)^"+System.Text.RegularExpressions.Regex.Escape(self)+"$"},IP="203.0.113.8",Tag="game-proxy-1",Launcher=self};
            live.Update(new ClientRoute[]{launcher,null});
            WithTunnel(binary,live.Config(new int[]{relay.Port,unused.Port},adapter),delegate{
                if(!Web())throw new Exception("Launcher download did not use the normal connection");
                if(!Echoes("203.0.113.8",5000))throw new Exception("Server IP of a launcher did not use the proxy");
                if(Echoes("203.0.113.99",5000))throw new Exception("Launcher traffic to another address used the proxy");
            });
            Console.WriteLine("Launcher downloads use the normal connection; its server IP uses the proxy.");
            launcher.Launcher=null;live.Update(new ClientRoute[]{launcher,null});
            WithTunnel(binary,live.Config(new int[]{relay.Port,unused.Port},adapter),delegate{
                if(!Web())throw new Exception("Patcher web download did not use the normal connection");
                if(!Echoes("203.0.113.99",5000))throw new Exception("Game traffic did not use the proxy");
            });
            Console.WriteLine("Patcher web downloads use the normal connection; game ports use the proxy.");
        }}finally{foreach(var server in servers)server.Stop();}
        Console.WriteLine("Real Windows tunnel restart and process routing test passed.");
    }
    public static void RunReliability(){
        var servers=new List<TcpListener>();var idle=new List<TcpClient>();var messages=new List<string>();
        try{using(var relay=new SlotRelay(delegate(string line){lock(messages)messages.Add(line);})){
            // The server answers only after the client has finished sending: nothing may be lost.
            int port=StartServer(delegate(NetworkStream stream){Read(stream,3);stream.Write(new byte[]{5,0},0,2);Read(stream,10);stream.Write(new byte[]{5,0,0,1,0,0,0,0,0,0},0,10);while(stream.ReadByte()>=0);Thread.Sleep(200);stream.Write(new byte[100000],0,100000);},servers);
            relay.SetProxy(new ProxyItem{Host="127.0.0.1",Port=port});
            using(var socket=Connect(relay.Port)){Until(delegate{return relay.Stats().Open==1;},"open session count");if(relay.Stats().Verified!=0)throw new Exception("Unanswered session counted as verified");var stream=socket.GetStream();stream.WriteByte(1);socket.Client.Shutdown(SocketShutdown.Send);Read(stream,100000);Until(delegate{return relay.Stats().BytesDown==100000;},"Traffic counter");}
            Until(delegate{return relay.Stats().Open==0;},"closed session still counted");
            for(int i=0;i<150;i++){var socket=new TcpClient();socket.Connect(IPAddress.Loopback,relay.Port);idle.Add(socket);}
            var timer=Stopwatch.StartNew();using(Connect(relay.Port)){}if(timer.ElapsedMilliseconds>2500)throw new Exception("Idle peers block new sessions: "+timer.ElapsedMilliseconds);

            relay.SetProxy(new ProxyItem{Host="127.0.0.1",Port=StartServer(delegate(NetworkStream stream){Read(stream,3);stream.Write(new byte[]{5,2},0,2);var head=Read(stream,2);Read(stream,head[1]);Read(stream,stream.ReadByte());stream.Write(new byte[]{1,1},0,2);},servers),User="secret-user",Password="secret-password"});
            Fails(relay,"şifresi yanlış");
            relay.SetProxy(new ProxyItem{Host="127.0.0.1",Port=StartServer(delegate(NetworkStream stream){Read(stream,3);var http=Encoding.ASCII.GetBytes("HTTP/1.1 400 Bad Request\r\n\r\n");stream.Write(http,0,http.Length);},servers)});
            Fails(relay,"SOCKS5 değil");
            var closed=new TcpListener(IPAddress.Loopback,0);closed.Start();int unused=((IPEndPoint)closed.LocalEndpoint).Port;closed.Stop();
            relay.SetProxy(new ProxyItem{Host="127.0.0.1",Port=unused});Fails(relay,"bağlanılamadı");
            lock(messages){if(messages.Count!=3)throw new Exception("Expected three reports, got "+messages.Count);foreach(string line in messages)if(line.Contains("secret-"))throw new Exception("Credentials in relay log");}
            relay.Stop();if(relay.Stats().LastError!=null)throw new Exception("Stop keeps an old error");
        }}finally{foreach(var socket in idle)socket.Close();foreach(var server in servers)server.Stop();}
        Console.WriteLine("Half-close delivery, stalled-peer, traffic verification and proxy error reporting tests passed.");
    }
    static void Fails(SlotRelay relay,string expected){bool connected=false;try{using(Connect(relay.Port))connected=true;}catch(Exception){}if(connected)throw new Exception("Failing proxy accepted");Until(delegate{var error=relay.Stats().LastError;return error!=null&&error.Contains(expected);},"Missing proxy error: "+expected+" / "+relay.Stats().LastError);}
    public static void Run(){using(var first=new Fake(65))using(var second=new Fake(66))using(var a=new SlotRelay())using(var b=new SlotRelay()){
        a.SetProxy(new ProxyItem{Host="127.0.0.1",Port=first.Port,User="test-user",Password="test-password"});
        using(var active=Connect(a.Port)){Echo(active,65);b.SetProxy(new ProxyItem{Host="127.0.0.1",Port=second.Port,User="test-user",Password="test-password"});using(var later=Connect(b.Port)){Echo(later,66);Echo(active,65);b.Stop();Echo(active,65);}a.SetProxy(new ProxyItem{Host="127.0.0.1",Port=second.Port,User="test-user",Password="test-password"});Echo(active,65);using(var changed=Connect(a.Port))Echo(changed,66);}
    }Console.WriteLine("Authenticated SOCKS forwarding and independent-slot connection preservation passed.");}
}
