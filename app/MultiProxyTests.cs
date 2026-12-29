using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NeviSocks {
internal static class MultiProxyTests {
 sealed class FakeSocks:IDisposable {
  readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);readonly char marker;readonly string user,password;readonly List<Task> clients=new List<Task>();readonly Task pump;
  internal int Count;internal int Port {get{return ((IPEndPoint)listener.LocalEndpoint).Port;}}
  internal FakeSocks(char marker,string user,string password){this.marker=marker;this.user=user;this.password=password;listener.Start();pump=Task.Run((Action)Accept);}
  static byte[] Read(Stream stream,int length){var b=new byte[length];int offset=0;while(offset<length){int n=stream.Read(b,offset,length-offset);if(n==0)throw new IOException("Unexpected EOF");offset+=n;}return b;}
  void Accept(){try{while(true){var client=listener.AcceptTcpClient();lock(clients)clients.Add(Task.Run(()=>Serve(client)));}}catch(SocketException){}catch(ObjectDisposedException){}}
  void Serve(TcpClient client){using(client){client.ReceiveTimeout=10000;var stream=client.GetStream();var hello=Read(stream,2);if(hello[0]!=5)throw new Exception("SOCKS version");Read(stream,hello[1]);stream.Write(new byte[]{5,2},0,2);
   if(Read(stream,1)[0]!=1)throw new Exception("Auth version");int n=Read(stream,1)[0];string u=Encoding.UTF8.GetString(Read(stream,n));n=Read(stream,1)[0];string p=Encoding.UTF8.GetString(Read(stream,n));if(u!=user||p!=password)throw new Exception("Wrong session credentials");stream.Write(new byte[]{1,0},0,2);
   var request=Read(stream,4);if(request[0]!=5||request[1]!=1||request[3]!=1)throw new Exception("SOCKS request");var endpoint=Read(stream,6);if(endpoint[0]!=198||endpoint[1]!=51||endpoint[2]!=100||endpoint[3]!=7)throw new Exception("Destination changed");
   stream.Write(new byte[]{5,0,0,1,127,0,0,1,0,0},0,10);stream.WriteByte((byte)marker);Interlocked.Increment(ref Count);
  }}
  public void Dispose(){listener.Stop();try{pump.Wait(2000);}catch{}lock(clients){if(!Task.WaitAll(clients.ToArray(),15000))throw new Exception("SOCKS handlers timed out");}}
 }
 static async Task WaitFile(string file,string expected){var until=DateTime.UtcNow.AddSeconds(25);while(!File.Exists(file)&&DateTime.UtcNow<until)await Task.Delay(50);if(!File.Exists(file)||File.ReadAllText(file)!=expected)throw new Exception("Unexpected fixture result: "+file);}
 internal static async Task<int> Run(string helper,string fixture,string report){
  string root=Path.Combine(Path.GetDirectoryName(report),Path.GetFileNameWithoutExtension(report)+"-fixtures");Directory.CreateDirectory(root);var processes=new List<Process>();
  try{using(var first=new FakeSocks('A',"user-a","password-a"))using(var second=new FakeSocks('B',"user-b","password-b"))using(var tunnel=new Tunnel()){
   var a=new Profile{server="127.0.0.1",port=first.Port,username="user-a",password="password-a"};var b=new Profile{server="127.0.0.1",port=second.Port,username="user-b",password="password-b"};
   await tunnel.Start(a,fixture,true,helper);
   string prefixA=Path.Combine(root,"a"),prefixB=Path.Combine(root,"b"),prefixChild=Path.Combine(root,"child");
   int pidA=await tunnel.Launch(a,fixture,Data.Q(prefixA)+" 198.51.100.7 80");processes.Add(Process.GetProcessById(pidA));await WaitFile(prefixA+".0","A");
   int pidB=await tunnel.Launch(b,fixture,Data.Q(prefixB)+" 198.51.100.7 80");processes.Add(Process.GetProcessById(pidB));await WaitFile(prefixB+".0","B");
   File.WriteAllText(prefixA+".go","go");File.WriteAllText(prefixB+".go","go");await WaitFile(prefixA+".1","A");await WaitFile(prefixB+".1","B");
   int parent=await tunnel.Launch(a,fixture,"--child "+Data.Q(prefixChild)+" 198.51.100.7 80");processes.Add(Process.GetProcessById(parent));await WaitFile(prefixChild+".0","A");processes.Add(Process.GetProcessById(Int32.Parse(File.ReadAllText(prefixChild+".pid"))));File.WriteAllText(prefixChild+".go","go");await WaitFile(prefixChild+".1","A");
   if(first.Count!=4||second.Count!=2)throw new Exception("Wrong per-proxy connection totals");
   var statsUntil=DateTime.UtcNow.AddSeconds(8);ProxyTrafficDocument stats=null;
   while(DateTime.UtcNow<statsUntil){stats=ProxyTelemetry.Read(tunnel.MetricsPath);if(stats!=null&&stats.items!=null){var records=stats.items;var ra=System.Linq.Enumerable.FirstOrDefault(records,r=>r.key==ProxyTelemetry.Key(a));var rb=System.Linq.Enumerable.FirstOrDefault(records,r=>r.key==ProxyTelemetry.Key(b));if(ra!=null&&rb!=null&&ra.received==4&&rb.received==2&&ra.sent==0&&rb.sent==0&&ra.successes==4&&rb.successes==2)break;}await Task.Delay(100);}
   if(stats==null||stats.items==null||!System.Linq.Enumerable.Any(stats.items,r=>r.key==ProxyTelemetry.Key(a)&&r.received==4&&r.successes==4)||!System.Linq.Enumerable.Any(stats.items,r=>r.key==ProxyTelemetry.Key(b)&&r.received==2&&r.successes==2))throw new Exception("Live per-proxy metrics do not match actual traffic");
   string metricsJson=File.ReadAllText(tunnel.MetricsPath);if(metricsJson.Contains(a.password)||metricsJson.Contains(a.username)||metricsJson.Contains(b.password)||metricsJson.Contains(b.username))throw new Exception("Metrics exposed credentials");
   using(var directServer=new TcpListenerDisposable()){
    string direct=Path.Combine(root,"direct");var p=Process.Start(new ProcessStartInfo(fixture,Data.Q(direct)+" 127.0.0.1 "+directServer.Port){UseShellExecute=false});processes.Add(p);await WaitFile(direct+".0","D");File.WriteAllText(direct+".go","go");await WaitFile(direct+".1","D");
   }
   string commandDirectory=(string)typeof(Tunnel).GetField("commands",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(tunnel);
   if(Directory.GetFiles(commandDirectory).Length!=0)throw new Exception("Request credentials remained on disk");
   var controls=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
   using(var form=new MainForm(null,false)){
    // Use the running production tunnel in the form to validate controls without a second engine.
    var uiTunnel=(Tunnel)typeof(MainForm).GetField("tunnel",controls).GetValue(form);
    typeof(Tunnel).GetField("engine",controls).SetValue(uiTunnel,Process.GetProcessById(Process.GetCurrentProcess().Id));
    typeof(Tunnel).GetField("appMode",controls).SetValue(uiTunnel,true);
    typeof(MainForm).GetMethod("SetControls",controls).Invoke(form,null);
    if(!((ComboBox)typeof(MainForm).GetField("combo",controls).GetValue(form)).Enabled||!((Button)typeof(MainForm).GetField("launch",controls).GetValue(form)).Enabled)throw new Exception("Proxy selection disabled while sessions run");
    typeof(Tunnel).GetField("engine",controls).SetValue(uiTunnel,null);
   }
   tunnel.Stop();foreach(var p in processes)if(p.HasExited)throw new Exception("Stopping helper killed a game client");
   File.Copy(tunnel.LogPath,Path.Combine(root,"engine.log"),true);
   string logs=File.ReadAllText(tunnel.LogPath);if(logs.Contains(a.password)||logs.Contains(b.password))throw new Exception("Credentials leaked to logs");
   if(Directory.Exists(commandDirectory))throw new Exception("Session command directory remained after stop");
   File.WriteAllText(report,"PASS: two SOCKS endpoints with distinct credentials, same EXE, immediate first packets, independent reconnects, child process inheritance, third direct client, enabled native UI controls, stop preserves game processes, credential cleanup, redacted logs, exact live per-proxy byte totals and successful handshakes.");return 0;
  }}catch(Exception ex){File.WriteAllText(report,ex.ToString());return 1;}
  finally{foreach(var p in processes){try{if(!p.HasExited)p.Kill();}catch{}p.Dispose();}}
 }
 sealed class TcpListenerDisposable:IDisposable {
  readonly TcpListener listener=new TcpListener(IPAddress.Loopback,0);readonly Task pump;internal int Port {get{return ((IPEndPoint)listener.LocalEndpoint).Port;}}
  internal TcpListenerDisposable(){listener.Start();pump=Task.Run(()=>{try{for(int i=0;i<2;i++)using(var c=listener.AcceptTcpClient())c.GetStream().WriteByte((byte)'D');}catch(SocketException){}});}
  public void Dispose(){listener.Stop();pump.Wait(2000);}
 }
}
}
