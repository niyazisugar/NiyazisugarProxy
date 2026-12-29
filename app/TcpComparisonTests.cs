using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace NeviSocks {
internal static class TcpComparisonTests {
 internal static int Run(string report){
  try{Checks().GetAwaiter().GetResult();File.WriteAllText(report,"PASS direct and authenticated proxy greeting, EOF, read timeout, rejection, zero application payload and credential-free reports");return 0;}
  catch(Exception ex){File.WriteAllText(report,ex.ToString());return 1;}
 }
 static async Task Checks(){
  var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
  try{
   var server=Task.Run(async delegate{using(var client=await listener.AcceptTcpClientAsync()){var stream=client.GetStream();await stream.WriteAsync(new byte[]{42},0,1);var data=new byte[1];if(await stream.ReadAsync(data,0,1)!=0)throw new Exception("Direct probe sent application data");}});
   var result=await TcpComparison.Probe(null,(IPEndPoint)listener.LocalEndpoint,false,2000,150);
   await server;if(!result.Connected||result.Outcome!="first_byte_received")throw new Exception("Direct first byte missing");
  }finally{listener.Stop();}
  foreach(string mode in new[]{"data","silence","eof","auth","reject","bad_bound"}){
   listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
   try{
    var proxy=new Profile{server="127.0.0.1",port=((IPEndPoint)listener.LocalEndpoint).Port,username="fixture-user",password="fixture-secret"};
    var server=Task.Run(async delegate{
     using(var client=await listener.AcceptTcpClientAsync()){
      var stream=client.GetStream();var ct=CancellationToken.None;
      var hello=await TcpComparison.Read(stream,3,ct);if(hello[0]!=5||hello[1]!=1||hello[2]!=2)throw new Exception("Greeting");
      await stream.WriteAsync(new byte[]{5,2},0,2);
      var auth=await TcpComparison.Read(stream,2,ct);if(auth[0]!=1)throw new Exception("Auth version");
      var user=await TcpComparison.Read(stream,auth[1],ct);var size=await TcpComparison.Read(stream,1,ct);var password=await TcpComparison.Read(stream,size[0],ct);
      if(Encoding.UTF8.GetString(user)!=proxy.username||Encoding.UTF8.GetString(password)!=proxy.password)throw new Exception("Fixture authentication");
      await stream.WriteAsync(new byte[]{1,mode=="auth"?(byte)1:(byte)0},0,2);if(mode=="auth")return;
      var request=await TcpComparison.Read(stream,10,ct);
      if(request[0]!=5||request[1]!=1||request[3]!=1||request[4]!=192||request[5]!=0||request[6]!=2||request[7]!=7||request[8]!=117||request[9]!=49)throw new Exception("Wrong CONNECT destination");
      if(mode=="reject"){await stream.WriteAsync(new byte[]{5,7,0,1},0,4);return;}
      if(mode=="bad_bound"){await stream.WriteAsync(new byte[]{5,0,0,3,0},0,5);return;}
      await stream.WriteAsync(new byte[]{5,0,0,1,0,0,0,0,0,0},0,10);
      if(mode=="eof")return;
      if(mode=="data")await stream.WriteAsync(new byte[]{42},0,1);
      var data=new byte[1];if(await stream.ReadAsync(data,0,1)!=0)throw new Exception("Proxy probe sent application data");
     }
    });
    var result=await TcpComparison.Probe(proxy,new IPEndPoint(IPAddress.Parse("192.0.2.7"),30001),true,2000,150);
    if(await Task.WhenAny(server,Task.Delay(3000))!=server)throw new Exception("Fixture did not stop");await server;
    string expected=mode=="data"?"first_byte_received":mode=="silence"?"read_timeout":mode=="eof"?"peer_eof":"failed";
    if(result.Outcome!=expected)throw new Exception("Wrong outcome "+mode+" "+result.Line());
    if(result.Connected!=(mode=="data"||mode=="silence"||mode=="eof"))throw new Exception("Connected state incorrect");
    if(result.Line().Contains(proxy.password)||result.Line().Contains(proxy.username))throw new Exception("Credentials in diagnostics");
   }finally{listener.Stop();}
  }
 }
}
}