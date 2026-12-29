using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class ProxySession {
 internal readonly string Server,Username,Password;internal readonly int Port;internal readonly SessionMetrics Metrics;
 internal ProxySession(string server,int port,string user,string password,SessionMetrics metrics=null){Server=server;Port=port;Username=user;Password=password;Metrics=metrics??new SessionMetrics(Guid.NewGuid().ToString("N"));}
}
internal sealed class SessionRequest {
 public string path{get;set;} public string arguments{get;set;} public string server{get;set;} public int port{get;set;} public string username{get;set;} public string password{get;set;} public string metricsKey{get;set;}
}
internal static class SessionCommands {
 internal static void Process(string directory,SessionProcessScope scope,Action<string> log,SessionMetricsStore metrics){
  foreach(string file in Directory.GetFiles(directory,"*.request")){
   int pid=0;string error=null;
   try{
    if(new FileInfo(file).Length>32768)throw new Exception("İstek çok büyük.");
    var request=new JavaScriptSerializer().Deserialize<SessionRequest>(File.ReadAllText(file));
    if(request==null||!Path.IsPathRooted(request.path)||!File.Exists(request.path)||Uri.CheckHostName(request.server)==UriHostNameType.Unknown||request.port<1||request.port>65535||String.IsNullOrEmpty(request.username)!=String.IsNullOrEmpty(request.password))throw new Exception("Client veya proxy bilgisi geçersiz.");
    if(String.IsNullOrEmpty(request.metricsKey)||request.metricsKey.Length>64)throw new Exception("İstatistik anahtarı geçersiz.");
    var proxy=new ProxySession(request.server,request.port,request.username??"",request.password??"",metrics.Get(request.metricsKey));
    pid=scope.Launch(request.path,proxy,request.arguments??"");
    log("SESSION_STARTED pid="+pid+" proxy="+proxy.Server+":"+proxy.Port+" path="+request.path);
   }catch(Exception ex){error="Client başlatılamadı ("+ex.GetType().Name+"). EXE ve proxy ayarlarını kontrol et.";log("SESSION_START_ERROR type="+ex.GetType().Name);}
   finally{File.Delete(file);}
   string response=Path.ChangeExtension(file,"response");
   File.WriteAllText(response+".tmp",new JavaScriptSerializer().Serialize(new{pid,error}),new UTF8Encoding(false));File.Move(response+".tmp",response);
  }
 }
}
