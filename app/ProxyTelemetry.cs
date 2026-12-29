using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
namespace NeviSocks {
public sealed class ProxyTrafficRecord {
 public string key{get;set;} public long sent{get;set;} public long received{get;set;} public long active{get;set;} public long successes{get;set;} public long failures{get;set;} public long lastSuccess{get;set;} public long lastFailure{get;set;} public long handshakeMs{get;set;}
}
public sealed class ProxyTrafficDocument {public long sampleTicks{get;set;}public ProxyTrafficRecord[] items{get;set;}}
internal sealed class ProxyTrafficRates {
 long ticks,sent,received;internal double Upload,Download;
 internal void Update(long timestamp,long outgoing,long incoming){
  if(timestamp==ticks)return;
  double elapsed=(timestamp-ticks)/(double)TimeSpan.TicksPerSecond;
  if(ticks==0||elapsed<=0||elapsed>10||outgoing<sent||incoming<received){Upload=Download=0;}
  else{Upload=(outgoing-sent)/elapsed;Download=(incoming-received)/elapsed;}
  ticks=timestamp;sent=outgoing;received=incoming;
 }
}
internal static class ProxyTelemetry {
 static readonly string Salt=Guid.NewGuid().ToString("N");
 internal static string Key(Profile profile){return Data.Hash(Encoding.UTF8.GetBytes(Data.Json.Serialize(new[]{Salt,profile.server.ToLowerInvariant(),profile.port.ToString(CultureInfo.InvariantCulture),profile.username??"",profile.password??""})));}
 internal static bool Fresh(ProxyTrafficDocument document){return document!=null&&document.sampleTicks<=DateTime.UtcNow.Ticks&&DateTime.UtcNow.Ticks-document.sampleTicks<TimeSpan.FromSeconds(5).Ticks;}
 internal static ProxyTrafficDocument Read(string path){
  if(String.IsNullOrEmpty(path))return null;
  try{using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(file.Length>1048576)return null;using(var reader=new StreamReader(file))return Data.Json.Deserialize<ProxyTrafficDocument>(reader.ReadToEnd());
  }}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
 }
 internal static string Rate(double value){return value>=1048576?(value/1048576).ToString("0.0")+" MB/s":value>=1024?(value/1024).ToString("0.0")+" KB/s":value.ToString("0")+" B/s";}
 internal static int Quality(int? milliseconds,ProxyTrafficRecord record){
  if(!milliseconds.HasValue)return 0;
  if(record!=null&&record.lastFailure>record.lastSuccess&&DateTime.UtcNow.Ticks-record.lastFailure<TimeSpan.FromSeconds(30).Ticks)return 1;
  return milliseconds<=80?4:milliseconds<=180?3:milliseconds<=350?2:1;
 }
 internal static async Task<int?> Probe(Profile profile){
  using(var client=new TcpClient()){
   var watch=Stopwatch.StartNew();Task connect=null;
   try{connect=client.ConnectAsync(profile.server,profile.port);if(await Task.WhenAny(connect,Task.Delay(3000))!=connect){client.Close();connect.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);return null;}
    await connect;return (int)Math.Max(1,watch.ElapsedMilliseconds);
   }catch(SocketException){return null;}catch(ObjectDisposedException){return null;}catch(ArgumentException){return null;}
  }
 }
}
}
