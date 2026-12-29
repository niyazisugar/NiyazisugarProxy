// Adapted from buraakoztoprak/socksproject (2.0.21) at user request.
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

internal sealed class ProcessSessions:IDisposable {
 static readonly Guid Provider=new Guid("22fb2cd6-0e7b-422b-a0c7-2fad1fd0e716");
 readonly ConcurrentDictionary<int,string> owners=new ConcurrentDictionary<int,string>();
 readonly ConcurrentDictionary<int,long> births=new ConcurrentDictionary<int,long>();
 readonly ConcurrentDictionary<int,byte> initial=new ConcurrentDictionary<int,byte>();
 readonly object launchGate=new object();
 readonly ConcurrentDictionary<int,ProxySession> sessions=new ConcurrentDictionary<int,ProxySession>();
 readonly Action<string> log; readonly Action<uint> stopped;
 TraceEventSession session; Task events;
 internal ProcessSessions(Action<string> log,Action<uint> stopped){
  this.log=log;this.stopped=stopped;
  foreach(var process in Process.GetProcesses())using(process){initial[process.Id]=0;}
  session=new TraceEventSession("NiyazisugarScope-"+Guid.NewGuid().ToString("N"));
  session.Source.Dynamic.All+=Observe; events=Task.Run(()=>session.Source.Process());
  try{session.EnableProvider(Provider,TraceEventLevel.Informational,0x10);}catch{session.Dispose();throw;}
 }
 void Observe(TraceEvent e){
  if(e.ProviderGuid!=Provider||((int)e.ID!=1&&(int)e.ID!=2))return;
  try{
   int pid=Convert.ToInt32(e.PayloadByName("ProcessID"));
   object sequence=e.PayloadByName("ProcessSequenceNumber");
   long birth=sequence!=null?unchecked((long)Convert.ToUInt64(sequence)):Convert.ToDateTime(e.PayloadByName("CreateTime")).ToUniversalTime().ToFileTimeUtc();
   if((int)e.ID==2){long active;if(births.TryGetValue(pid,out active)&&active==birth){string ignored;long ignoredBirth;byte ignoredInitial;ProxySession ended;sessions.TryRemove(pid,out ended);owners.TryRemove(pid,out ignored);births.TryRemove(pid,out ignoredBirth);initial.TryRemove(pid,out ignoredInitial);stopped((uint)pid);}else if(!births.ContainsKey(pid)){byte gone;initial.TryRemove(pid,out gone);}return;}
   lock(launchGate){
   ProxySession inherited;int parentId=Convert.ToInt32(e.PayloadByName("ParentProcessID"));
   if(sessions.TryGetValue(parentId,out inherited))sessions.TryAdd(pid,inherited);
   byte before;initial.TryRemove(pid,out before);string image=DosPath(NativeImage(e));births[pid]=birth;owners[pid]=image;
   if(sessions.ContainsKey(pid))log("CLIENT_PROCESS pid="+pid+" path="+image);
   }
  }catch(Exception ex){log("IDENTITY_ERROR "+ex.Message);}
 }
 internal bool? Classify(uint pid){
  if(pid==(uint)Process.GetCurrentProcess().Id||initial.ContainsKey((int)pid))return false;
  string image;return owners.TryGetValue((int)pid,out image)?(bool?)sessions.ContainsKey((int)pid):null;
 }
 // Null keeps the first packet waiting: an unidentified connection is never silently sent direct.
 internal bool? Decide(uint pid,IPEndPoint destination){
  if(pid==(uint)Process.GetCurrentProcess().Id||initial.ContainsKey((int)pid))return false;
  DateTime until=DateTime.UtcNow.AddSeconds(2);
  while(DateTime.UtcNow<until){
   string image;ProxySession session;
   if(owners.TryGetValue((int)pid,out image))return sessions.TryGetValue((int)pid,out session)&&session.Uses(destination);
   Thread.Sleep(10);
  }
  return null;
 }
 internal ProxySession Session(uint pid){ProxySession value;if(!sessions.TryGetValue((int)pid,out value))throw new IOException("Process session ended.");return value;}
 internal int Launch(string path,ProxySession proxy,string arguments=""){
  lock(launchGate){return SuspendedLaunch.Start(path,pid=>{long old;births.TryRemove(pid,out old);sessions[pid]=proxy;byte ignored;initial.TryRemove(pid,out ignored);owners[pid]=path;},arguments);}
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
