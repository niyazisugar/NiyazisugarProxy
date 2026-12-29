using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
namespace NeviSocks {
internal static class ProxyTelemetryTests {
 static void Assert(bool value,string message){if(!value)throw new Exception(message);}
 internal static void Run(string report){
  var rates=new ProxyTrafficRates();long at=DateTime.UtcNow.Ticks;rates.Update(at,1024,2048);Assert(rates.Upload==0&&rates.Download==0,"First sample invented throughput");
  rates.Update(at+TimeSpan.TicksPerSecond,2048,4096);Assert(rates.Upload==1024&&rates.Download==2048,"Wrong byte rate");
  rates.Update(at+TimeSpan.TicksPerSecond,2048,4096);Assert(rates.Download==2048,"Repeated snapshot changed rate");
  rates.Update(at+2*TimeSpan.TicksPerSecond,2048,4096);Assert(rates.Download==0&&rates.Upload==0,"Idle connection showed traffic");
  rates.Update(at+3*TimeSpan.TicksPerSecond,0,0);Assert(rates.Download==0&&rates.Upload==0,"Counter reset produced negative speed");
  Assert(!ProxyTelemetry.Fresh(new ProxyTrafficDocument{sampleTicks=DateTime.UtcNow.AddSeconds(-10).Ticks}),"Stale telemetry treated as live");
  Assert(ProxyTelemetry.Quality(40,null)==4&&ProxyTelemetry.Quality(150,null)==3&&ProxyTelemetry.Quality(250,null)==2&&ProxyTelemetry.Quality(null,null)==0,"Quality thresholds incorrect");
  Assert(ProxyTelemetry.Quality(40,new ProxyTrafficRecord{lastFailure=DateTime.UtcNow.Ticks})==1,"Recent SOCKS failure ignored");
  var first=new Profile{server="127.0.0.1",port=1080,username="u",password="one"};var second=new Profile{server="127.0.0.1",port=1080,username="u",password="two"};
  Assert(ProxyTelemetry.Key(first)!=ProxyTelemetry.Key(second),"Different proxy credentials share metrics");
  var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();try{
   var accept=listener.AcceptTcpClientAsync();int port=((IPEndPoint)listener.LocalEndpoint).Port;var measured=Task.Run(()=>ProxyTelemetry.Probe(new Profile{server="127.0.0.1",port=port})).GetAwaiter().GetResult();using(var client=accept.GetAwaiter().GetResult())Assert(measured.HasValue&&measured.Value>=1,"TCP latency probe failed");
  }finally{listener.Stop();}
  // Render representative metrics into the existing native form for layout inspection.
  string profileRoot=Path.Combine(Path.GetTempPath(),"NeviHealth-"+Guid.NewGuid().ToString("N"));
  try{using(var form=new MainForm(null,false,profileRoot)){
   var health=(ProxyHealthView)typeof(MainForm).GetField("health",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(form);
   form.Show();System.Windows.Forms.Application.DoEvents();health.ShowValues("48 ms","↓ 12.4 KB/s  ↑ 2.1 KB/s","Çok iyi",4);
   using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(0,0,form.Width,form.Height));image.Save(report+".health.png",System.Drawing.Imaging.ImageFormat.Png);}form.Close();
  }}finally{try{Directory.Delete(profileRoot,true);}catch{}}
 }
}
}
