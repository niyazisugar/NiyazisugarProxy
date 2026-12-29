using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class SessionMetrics {
 internal readonly string Key;
 long sent,received,successes,failures,active,lastSuccess,lastFailure,lastHandshake;
 internal SessionMetrics(string key){Key=key;}
 internal void Begin(){Interlocked.Increment(ref active);}
 internal void End(){Interlocked.Decrement(ref active);}
 internal void Ready(long milliseconds){Interlocked.Increment(ref successes);Interlocked.Exchange(ref lastHandshake,milliseconds);Interlocked.Exchange(ref lastSuccess,DateTime.UtcNow.Ticks);}
 internal void Failed(){Interlocked.Increment(ref failures);Interlocked.Exchange(ref lastFailure,DateTime.UtcNow.Ticks);}
 internal void Add(bool outgoing,int bytes){if(outgoing)Interlocked.Add(ref sent,bytes);else Interlocked.Add(ref received,bytes);}
 internal object Snapshot(){return new{key=Key,sent=Interlocked.Read(ref sent),received=Interlocked.Read(ref received),active=Interlocked.Read(ref active),successes=Interlocked.Read(ref successes),failures=Interlocked.Read(ref failures),lastSuccess=Interlocked.Read(ref lastSuccess),lastFailure=Interlocked.Read(ref lastFailure),handshakeMs=Interlocked.Read(ref lastHandshake)};}
}
internal sealed class SessionMetricsStore {
 readonly ConcurrentDictionary<string,SessionMetrics> items=new ConcurrentDictionary<string,SessionMetrics>();
 DateTime next=DateTime.MinValue;
 internal SessionMetrics Get(string key){return items.GetOrAdd(key,k=>new SessionMetrics(k));}
 internal void Write(string path){
  if(String.IsNullOrEmpty(path)||DateTime.UtcNow<next)return;next=DateTime.UtcNow.AddSeconds(1);
  try{
   string json=new JavaScriptSerializer().Serialize(new{sampleTicks=DateTime.UtcNow.Ticks,items=items.Values.Select(m=>m.Snapshot()).ToArray()});
   File.WriteAllText(path+".tmp",json,new UTF8Encoding(false));
   if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
}
