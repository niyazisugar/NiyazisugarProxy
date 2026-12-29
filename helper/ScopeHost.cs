using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

internal sealed class ScopeConfig {
 public string metrics{get;set;} public bool sessionMode{get;set;} public string commands{get;set;} public string server{get;set;} public int port{get;set;} public string username{get;set;} public string password{get;set;} public string[] paths{get;set;} public string log{get;set;}
}
internal sealed class ProcessScope:IDisposable {
 static readonly Guid Provider=new Guid("22fb2cd6-0e7b-422b-a0c7-2fad1fd0e716");
 readonly ConcurrentDictionary<int,string> owners=new ConcurrentDictionary<int,string>();
 readonly ConcurrentDictionary<int,long> births=new ConcurrentDictionary<int,long>();
 readonly ConcurrentDictionary<int,byte> initial=new ConcurrentDictionary<int,byte>();
 readonly HashSet<string> paths; readonly Action<string> log; readonly Action<uint> stopped;
 TraceEventSession session; Task events;
 internal ProcessScope(string[] targets,Action<string> log,Action<uint> stopped){
  paths=new HashSet<string>(targets.Select(Path.GetFullPath),StringComparer.OrdinalIgnoreCase);this.log=log;this.stopped=stopped;
  foreach(var process in Process.GetProcesses())using(process){initial[process.Id]=0;}
  session=new TraceEventSession("Nevi-AppScope-"+Guid.NewGuid().ToString("N"));
  session.Source.Dynamic.All+=Observe; events=Task.Run(()=>session.Source.Process());
  try{session.EnableProvider(Provider,TraceEventLevel.Informational,0x10);}catch{session.Dispose();throw;}
 }
 void Observe(TraceEvent e){
  if(e.ProviderGuid!=Provider||((int)e.ID!=1&&(int)e.ID!=2))return;
  try{
   int pid=Convert.ToInt32(e.PayloadByName("ProcessID"));
   object sequence=e.PayloadByName("ProcessSequenceNumber");
   long birth=sequence!=null?unchecked((long)Convert.ToUInt64(sequence)):Convert.ToDateTime(e.PayloadByName("CreateTime")).ToUniversalTime().ToFileTimeUtc();
   if((int)e.ID==2){long active;if(births.TryGetValue(pid,out active)&&active==birth){string ignored;long ignoredBirth;byte ignoredInitial;owners.TryRemove(pid,out ignored);births.TryRemove(pid,out ignoredBirth);initial.TryRemove(pid,out ignoredInitial);stopped((uint)pid);}return;}
   byte before;initial.TryRemove(pid,out before);string image=DosPath(NativeImage(e));births[pid]=birth;owners[pid]=image;
   if(paths.Contains(image))log("TARGET pid="+pid+" path="+image);
  }catch(Exception ex){log("IDENTITY_ERROR "+ex.Message);}
 }
 internal bool? Classify(uint pid){
  if(pid==(uint)Process.GetCurrentProcess().Id||initial.ContainsKey((int)pid))return false;
  string image;return owners.TryGetValue((int)pid,out image)?(bool?)paths.Contains(image):null;
 }
 internal bool? Decide(uint pid){
  if(pid==(uint)Process.GetCurrentProcess().Id||initial.ContainsKey((int)pid))return false;
  DateTime until=DateTime.UtcNow.AddSeconds(2);
  while(DateTime.UtcNow<until){string image;if(owners.TryGetValue((int)pid,out image))return paths.Contains(image);Thread.Sleep(10);}
  return null;
 }
 public void Dispose(){session?.Dispose();try{events?.Wait(2000);}catch{}}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern uint QueryDosDevice(string drive,StringBuilder target,int length);
[StructLayout(LayoutKind.Sequential)] struct PropertyDescriptor { public IntPtr Name; public uint Index; public uint Reserved; }
    [DllImport("tdh.dll")] static extern uint TdhGetPropertySize(IntPtr record,uint contexts,IntPtr context,uint properties,ref PropertyDescriptor property,out uint size);
    [DllImport("tdh.dll")] static extern uint TdhGetProperty(IntPtr record,uint contexts,IntPtr context,uint properties,ref PropertyDescriptor property,uint size,IntPtr buffer);
    static string NativeImage(TraceEvent e) {
        IntPtr record=Marshal.AllocHGlobal(112),name=Marshal.StringToHGlobalUni("ImageName"),buffer=IntPtr.Zero;
        try {
            Marshal.Copy(new byte[112],0,record,112);Marshal.WriteInt16(record,0,80);Marshal.WriteInt16(record,4,0x20);
            Marshal.WriteInt32(record,8,e.ThreadID);Marshal.WriteInt32(record,12,e.ProcessID);Marshal.Copy(e.ProviderGuid.ToByteArray(),0,IntPtr.Add(record,24),16);
            Marshal.WriteInt16(record,40,(short)e.ID);Marshal.WriteByte(record,42,checked((byte)e.Version));
            Marshal.WriteByte(record,44,(byte)e.Level);Marshal.WriteByte(record,45,(byte)e.Opcode);Marshal.WriteInt16(record,46,(short)e.Task);
            Marshal.WriteInt64(record,48,(long)e.Keywords);Marshal.WriteInt16(record,86,(short)e.EventDataLength);Marshal.WriteIntPtr(record,96,e.DataStart);
            var property=new PropertyDescriptor{Name=name,Index=UInt32.MaxValue};uint size;
            uint error=TdhGetPropertySize(record,0,IntPtr.Zero,1,ref property,out size);
            if(error!=0||size<2||size>65536)throw new Exception("TdhGetPropertySize(ImageName): "+error);
            buffer=Marshal.AllocHGlobal((int)size);error=TdhGetProperty(record,0,IntPtr.Zero,1,ref property,size,buffer);
            if(error!=0)throw new Exception("TdhGetProperty(ImageName): "+error);
            return Marshal.PtrToStringUni(buffer,(int)size/2)!.TrimEnd('\0');
        }finally{if(buffer!=IntPtr.Zero)Marshal.FreeHGlobal(buffer);Marshal.FreeHGlobal(name);Marshal.FreeHGlobal(record);}
    }
    static string DosPath(string path) {
        foreach(var drive in Environment.GetLogicalDrives()){
            var device=new StringBuilder(1024);
            if(QueryDosDevice(drive.Substring(0,2),device,device.Capacity)>0&&path.StartsWith(device.ToString()+"\\",StringComparison.OrdinalIgnoreCase))
                return drive.Substring(0,2)+path.Substring(device.Length);
        }
        return path.StartsWith(@"\\?\")?path.Substring(4):path;
    }

}
internal static class ScopeHost {
 static int Main(string[] args){
  if(args.Length==1&&args[0]=="--fixture"){Thread.Sleep(15000);return 0;}
  if(args.Length==1&&args[0]=="--ownership-test")return MultiProxyOwnershipTests.Run();
  return Run(args).GetAwaiter().GetResult();
 }
 static async Task<int> Run(string[] args){
  var metrics=new SessionMetricsStore();SessionProcessScope sessions=null;ScopeSocketAudit audit=null;ScopeTcpRelay relay=null;ProcessScope scope=null;Process parent=null;StreamWriter writer=null;
  try{
   if(args.Length!=4)throw new ArgumentException("Expected config, ready, stop and parent PID.");
   var config=new JavaScriptSerializer().Deserialize<ScopeConfig>(File.ReadAllText(args[0]));File.Delete(args[0]);
   if(config==null||config.paths==null||config.paths.Length<1||config.paths.Length>16||config.paths.Any(p=>!Path.IsPathRooted(p)||!File.Exists(p))||config.port<1||config.port>65535||String.IsNullOrWhiteSpace(config.server))throw new ArgumentException("Invalid application routing configuration.");
   parent=Process.GetProcessById(Int32.Parse(args[3]));
   writer=new StreamWriter(config.log,false,new UTF8Encoding(false)){AutoFlush=true};object gate=new object();
   Action<string> log=message=>{lock(gate){try{writer.WriteLine(DateTime.UtcNow.ToString("O")+" "+message);}catch(ObjectDisposedException){}}};
   if(config.sessionMode)sessions=new SessionProcessScope(config.paths,log,pid=>relay?.RemoveTrackedProcessId(pid));
   else scope=new ProcessScope(config.paths,log,pid=>relay?.RemoveTrackedProcessId(pid));
   Func<uint,bool?> classify=pid=>config.sessionMode?sessions.Classify(pid):scope.Classify(pid);
   Func<uint,bool?> decide=pid=>config.sessionMode?sessions.Decide(pid):scope.Decide(pid);
   audit=new ScopeSocketAudit(classify,log);audit.Start();
   long connectionId=0;
   relay=new ScopeTcpRelay(decide,async(connection,ct)=>{
    long id=Interlocked.Increment(ref connectionId);var watch=Stopwatch.StartNew();string phase="socks-handshake";
    string context="id="+id+" pid="+connection.ProcessId+" destination="+connection.OriginalDestination+" ";
    Action<string> report=message=>log(context+message);
    log("PROXY_CONNECT pid="+connection.ProcessId+" destination="+connection.OriginalDestination+" id="+id);
    ProxySession proxy=null;
    try{
     proxy=config.sessionMode?sessions.Session(connection.ProcessId):new ProxySession(config.server,config.port,config.username,config.password);
     proxy.Metrics.Begin();
     using(var upstream=await Socks5Connector.ConnectAsync(proxy.Server,proxy.Port,proxy.Username,proxy.Password,connection.OriginalDestination,ct)){
      proxy.Metrics.Ready(watch.ElapsedMilliseconds);phase="tcp-relay";report("SOCKS_READY elapsed_ms="+watch.ElapsedMilliseconds);
      await connection.RelayToAsync(upstream.GetStream(),ct,report,()=>upstream.Client.Shutdown(SocketShutdown.Send),proxy.Metrics.Add);
     }
    }catch(Exception ex){
     if(ct.IsCancellationRequested)report("CONNECTION_END phase="+phase+" reason=cancelled");
     else {proxy?.Metrics.Failed();var cause=ex;while(cause.InnerException!=null)cause=cause.InnerException;string socket=cause is SocketException se?" socket="+se.SocketErrorCode+" native="+se.NativeErrorCode:"";report("CONNECTION_ERROR phase="+phase+" type="+cause.GetType().Name+" hresult="+cause.HResult+socket+" message="+cause.Message);throw;}
    }finally{proxy?.Metrics.End();report("CONNECTION_CLOSED elapsed_ms="+watch.ElapsedMilliseconds);}

   },log);
   relay.Start();log("APP_SCOPE_READY helper=2.0.20 IPv4 TCP; process sessions or exact paths; no route or DNS changes");File.WriteAllText(args[1],"READY");
   while(!File.Exists(args[2])&&!parent.HasExited){
    if(config.sessionMode)SessionCommands.Process(config.commands,sessions,log,metrics);
    metrics.Write(config.metrics);
    await Task.Delay(50);
   }
   log("APP_SCOPE_STOP");return 0;
  }catch(Exception ex){if(writer!=null){try{writer.WriteLine("HOST_ERROR "+ex.Message);}catch{}}else Console.Error.WriteLine(ex.Message);return 1;}
  finally{audit?.Dispose();relay?.Dispose();scope?.Dispose();sessions?.Dispose();writer?.Dispose();parent?.Dispose();}
 }
}

