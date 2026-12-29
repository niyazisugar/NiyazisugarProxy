// Adapted from buraakoztoprak/socksproject native/NeviAppScope (2.0.21) at user request.
// The app talks to this helper over its standard streams, so proxy credentials are never written to disk.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class LaunchRequest {
 public string id{get;set;} public string path{get;set;} public string arguments{get;set;} public string server{get;set;} public int port{get;set;}
 public string username{get;set;} public string password{get;set;} public string gameIP{get;set;} public string key{get;set;}
}
internal sealed class ProxySession {
 internal readonly string Server,Username,Password;internal readonly int Port;internal readonly SessionMetrics Metrics;readonly IPAddress gameIP;
 internal ProxySession(string server,int port,string user,string password,IPAddress gameIP=null,SessionMetrics metrics=null){Server=server;Port=port;Username=user??"";Password=password??"";this.gameIP=gameIP;Metrics=metrics??new SessionMetrics(Guid.NewGuid().ToString("N"));}
 // Update hosts commonly refuse proxy addresses (HTTP 403), so web ports stay on the normal connection,
 // except towards the configured game server.
 internal bool Uses(IPEndPoint destination){return (gameIP!=null&&destination.Address.Equals(gameIP))||(destination.Port!=80&&destination.Port!=443);}
}
internal static class Host {
 static readonly object gate=new object();static StreamWriter output;
 static void Raw(string line){lock(gate){try{output.WriteLine(line);}catch(IOException){}catch(ObjectDisposedException){}}}
 static string Level(string message){
  foreach(string word in new[]{"HOST_ERROR","PROXY_ERROR","IDENTITY_ERROR","INJECT_ERROR","SYN_ERROR","PACKET_ERROR","LAUNCH_ERROR"})if(message.StartsWith(word,StringComparison.Ordinal))return "ERROR";
  foreach(string word in new[]{"OWNER_UNRESOLVED","IDENTITY_PENDING","SOCKET_AUDIT_OFF"})if(message.StartsWith(word,StringComparison.Ordinal))return "WARN";
  return message.StartsWith("SCOPE_",StringComparison.Ordinal)||message.StartsWith("CLIENT_",StringComparison.Ordinal)||message.StartsWith("PROXY_",StringComparison.Ordinal)?"INFO":"DEBUG";
 }
 static void Log(string message){Raw(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+" "+Level(message)+" "+message.Replace('\r',' ').Replace('\n',' '));}
 static int Main(string[] args){
  if(args.Length==1&&args[0]=="--fixture"){Thread.Sleep(15000);return 0;}
  if(args.Length==1&&args[0]=="--ownership-test")return OwnershipTests.Run();
  output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true};
  if(args.Length!=1||args[0]!="--serve"){Raw("Bu dosya NiyaziSUGAR Proxy tarafından çalıştırılır.");return 2;}
  return Serve();
 }
 static int Serve(){
  var metrics=new MetricsStore();ProcessSessions sessions=null;TcpRelay relay=null;SocketAudit audit=null;Timer reporter=null;
  try{
   sessions=new ProcessSessions(Log,pid=>relay?.EndProcess(pid));
   try{audit=new SocketAudit(sessions.Classify,Log);audit.Start();}catch(Exception ex){Log("SOCKET_AUDIT_OFF "+ex.Message);audit=null;}
   long next=0;
   relay=new TcpRelay(sessions.Decide,(connection,ct)=>Carry(sessions,connection,Interlocked.Increment(ref next),ct),Log);
   relay.Start();
   reporter=new Timer(_=>{string sample=metrics.Sample();if(sample!=null)Raw("@metrics "+sample);},null,1000,1000);
   Log("SCOPE_READY IPv4 TCP; route ve DNS değiştirilmedi");
   using(var input=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false))){
    // End of input means that the app has gone, so routing must stop with it.
    for(string line;(line=input.ReadLine())!=null&&line!="stop";)if(line.Length>0)Launch(line,sessions,metrics);
   }
   Log("SCOPE_STOP");return 0;
  }catch(Exception ex){Log("HOST_ERROR "+ex.Message);return 1;}
  finally{reporter?.Dispose();audit?.Dispose();relay?.Dispose();sessions?.Dispose();}
 }
 static void Launch(string line,ProcessSessions sessions,MetricsStore metrics){
  string id="",error=null;int pid=0;
  try{
   var request=new JavaScriptSerializer().Deserialize<LaunchRequest>(line);if(request==null)throw new ArgumentException("İstek geçersiz.");id=request.id??"";IPAddress game=null;
   if(!Path.IsPathRooted(request.path??"")||!File.Exists(request.path))throw new ArgumentException("Oyun dosyası bulunamadı.");
   if(Uri.CheckHostName(request.server)==UriHostNameType.Unknown||request.port<1||request.port>65535||String.IsNullOrEmpty(request.key))throw new ArgumentException("Proxy bilgisi geçersiz.");
   if(!String.IsNullOrEmpty(request.gameIP)&&!IPAddress.TryParse(request.gameIP,out game))throw new ArgumentException("Sunucu IP adresi geçersiz.");
   pid=sessions.Launch(request.path,new ProxySession(request.server,request.port,request.username,request.password,game,metrics.Get(request.key)),request.arguments??"");
   Log("CLIENT_STARTED pid="+pid+" proxy="+request.server+":"+request.port+" path="+request.path);
  }catch(Exception ex){error=ex is ArgumentException||ex is Win32Exception?ex.Message:"Client başlatılamadı ("+ex.GetType().Name+").";Log("LAUNCH_ERROR "+error);}
  Raw("@launched "+new JavaScriptSerializer().Serialize(new{id,pid,error}));
 }
 static async Task Carry(ProcessSessions sessions,ScopeConnection connection,long id,CancellationToken ct){
  string context=" id="+id+" pid="+connection.ProcessId+" hedef="+connection.OriginalDestination;
  var proxy=sessions.Session(connection.ProcessId);var watch=Stopwatch.StartNew();bool answered=false;TcpClient upstream=null;
  proxy.Metrics.Begin();
  try{
   try{upstream=await Socks5Connector.ConnectAsync(proxy.Server,proxy.Port,proxy.Username,proxy.Password,connection.OriginalDestination,ct);}
   catch(Exception ex){
    if(ct.IsCancellationRequested)return;
    string reason=Socks5Connector.Reason(ex);proxy.Metrics.Failed(reason);Log("PROXY_ERROR "+reason+context);return;
   }
   using(upstream){
    proxy.Metrics.Ready(watch.ElapsedMilliseconds);Log("PROXY_CONNECTED"+context+" ms="+watch.ElapsedMilliseconds);
    await connection.RelayToAsync(upstream.GetStream(),ct,message=>Log(message+context),()=>upstream.Client.Shutdown(SocketShutdown.Send),(outgoing,count)=>{
     proxy.Metrics.Add(outgoing,count);if(!outgoing&&!answered){answered=true;proxy.Metrics.Answered(1);}
    });
   }
  }catch(IOException){} // A game closing its connection is normal; RelayToAsync has logged the details.
  finally{if(answered)proxy.Metrics.Answered(-1);proxy.Metrics.End();}
 }
}
