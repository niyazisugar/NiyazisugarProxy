using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace NeviSocks {
internal sealed class TcpComparisonResult {
 internal string Route,Target,Phase,Outcome,Error; internal bool Connected;internal long Elapsed;
 internal string Line(){return "TCP_COMPARE route="+Route+" destination="+Target+" phase="+Phase+" connected="+Connected+" outcome="+Outcome+" elapsed_ms="+Elapsed+(Error==null?"":" error="+Error);}
}
internal static class TcpComparison {
 internal static async Task<string> RunAlpar(Profile profile){
  profile.Validate();
  var targets=new[]{new IPEndPoint(IPAddress.Parse("46.20.15.210"),31397),new IPEndPoint(IPAddress.Parse("217.65.75.203"),30001),new IPEndPoint(IPAddress.Parse("217.65.75.203"),30003)};
  var tasks=new List<Task<TcpComparisonResult>>();
  foreach(var target in targets){tasks.Add(Probe(profile,target,false,10000,4000));tasks.Add(Probe(profile,target,true,10000,4000));}
  var results=await Task.WhenAll(tasks);
  var text=new StringBuilder();text.AppendLine("NIYAZISUGAR_ALPAR2_TCP_COMPARE app="+Program.AppVersion+" utc="+DateTime.UtcNow.ToString("O"));
  text.AppendLine("No game application data or account credentials sent; normal proxy authentication is used on proxy probes.");
  text.AppendLine("Read timeout is inconclusive: a server may wait for application data. SOCKS success is not proof of game login.");
  foreach(var result in results)text.AppendLine(result.Line());
  return text.ToString();
 }
 internal static async Task<TcpComparisonResult> Probe(Profile profile,IPEndPoint destination,bool proxy,int connectMs,int readMs){
  var result=new TcpComparisonResult{Route=proxy?"proxy":"direct",Target=destination.ToString(),Phase="tcp_connect"};
  var watch=Stopwatch.StartNew();
  using(var tcp=new TcpClient(AddressFamily.InterNetwork){NoDelay=true})
  using(var deadline=new CancellationTokenSource(connectMs))
  using(deadline.Token.Register(()=>tcp.Close())){
   try{
    if(proxy)await tcp.ConnectAsync(profile.server,profile.port);else await tcp.ConnectAsync(destination.Address,destination.Port);
    var stream=tcp.GetStream();
    if(proxy)await Handshake(stream,profile,destination,deadline.Token,phase=>result.Phase=phase);
    result.Connected=true;result.Phase="first_read";deadline.CancelAfter(readMs);
    var first=new byte[1];int count=await stream.ReadAsync(first,0,1,deadline.Token);
    result.Outcome=count==0?"peer_eof":"first_byte_received";
   }catch(Exception ex){
    if(deadline.IsCancellationRequested)result.Outcome=result.Connected?"read_timeout":"connect_or_handshake_timeout";
    else{result.Outcome="failed";var cause=ex;while(cause.InnerException!=null)cause=cause.InnerException;
     var socket=cause as SocketException;result.Error=socket==null?cause.GetType().Name:socket.SocketErrorCode.ToString();
    }
   }
  }
  result.Elapsed=watch.ElapsedMilliseconds;return result;
 }
 static async Task Handshake(NetworkStream stream,Profile profile,IPEndPoint destination,CancellationToken ct,Action<string> phase){
  byte[] user=Encoding.UTF8.GetBytes(profile.username??""),password=Encoding.UTF8.GetBytes(profile.password??"");bool auth=user.Length>0;
  try{
   if(user.Length>255||password.Length>255||auth!=(password.Length>0))throw new InvalidDataException("SOCKS credential length");
   phase("socks_greeting");await stream.WriteAsync(new byte[]{5,1,auth?(byte)2:(byte)0},0,3,ct);
   byte[] hello=await Read(stream,2,ct);if(hello[0]!=5||hello[1]!=(auth?2:0))throw new InvalidDataException("SOCKS method rejected");
   if(auth){
    phase("socks_auth");byte[] request=new byte[3+user.Length+password.Length];request[0]=1;request[1]=(byte)user.Length;user.CopyTo(request,2);request[2+user.Length]=(byte)password.Length;password.CopyTo(request,3+user.Length);
    try{await stream.WriteAsync(request,0,request.Length,ct);}finally{Array.Clear(request,0,request.Length);}
    var answer=await Read(stream,2,ct);if(answer[0]!=1||answer[1]!=0)throw new InvalidDataException("SOCKS authentication rejected");
   }
   phase("socks_connect");var address=destination.Address.GetAddressBytes();
   byte[] connect={5,1,0,1,address[0],address[1],address[2],address[3],(byte)(destination.Port>>8),(byte)destination.Port};
   await stream.WriteAsync(connect,0,connect.Length,ct);var header=await Read(stream,4,ct);
   if(header[0]!=5||header[2]!=0)throw new InvalidDataException("SOCKS invalid response");
   if(header[1]!=0){phase("socks_rejected_"+header[1]);throw new InvalidDataException("SOCKS CONNECT rejected");}
   int size;if(header[3]==1)size=4;else if(header[3]==4)size=16;else if(header[3]==3){var length=await Read(stream,1,ct);size=length[0];if(size==0)throw new InvalidDataException("SOCKS address");}else throw new InvalidDataException("SOCKS address type");
   await Read(stream,size+2,ct);
  }finally{Array.Clear(user,0,user.Length);Array.Clear(password,0,password.Length);}
 }
 internal static async Task<byte[]> Read(Stream stream,int length,CancellationToken ct){
  byte[] data=new byte[length];int offset=0;while(offset<length){int count=await stream.ReadAsync(data,offset,length-offset,ct);if(count==0)throw new EndOfStreamException();offset+=count;}return data;
 }
}
}
