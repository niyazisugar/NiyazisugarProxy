using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class SessionMetrics {
 readonly string key;long sent,received,active,answered,lastSuccess,lastFailure;string error;
 internal SessionMetrics(string key){this.key=key;}
 internal void Begin(){Interlocked.Increment(ref active);}
 internal void End(){Interlocked.Decrement(ref active);}
 internal void Answered(int change){Interlocked.Add(ref answered,change);}
 internal void Ready(long milliseconds){Interlocked.Exchange(ref lastSuccess,DateTime.UtcNow.Ticks);Volatile.Write(ref error,null);}
 internal void Failed(string reason){Interlocked.Exchange(ref lastFailure,DateTime.UtcNow.Ticks);Volatile.Write(ref error,reason);}
 internal void Add(bool outgoing,int bytes){if(outgoing)Interlocked.Add(ref sent,bytes);else Interlocked.Add(ref received,bytes);}
 internal object Snapshot(){return new{key,sent=Interlocked.Read(ref sent),received=Interlocked.Read(ref received),active=Interlocked.Read(ref active),answered=Interlocked.Read(ref answered),error=Volatile.Read(ref error)};}
}
internal sealed class MetricsStore {
 readonly ConcurrentDictionary<string,SessionMetrics> items=new ConcurrentDictionary<string,SessionMetrics>();
 internal SessionMetrics Get(string key){return items.GetOrAdd(key,k=>new SessionMetrics(k));}
 internal string Sample(){return items.IsEmpty?null:new JavaScriptSerializer().Serialize(items.Values.Select(m=>m.Snapshot()).ToArray());}
}
