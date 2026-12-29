// Adapted from buraakoztoprak/socksproject (2.0.21) at user request.
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Passive socket-layer observer. Never diverts or injects packets.
internal sealed class SocketAudit:IDisposable {
 [DllImport("WinDivert.dll",SetLastError=true)]static extern IntPtr WinDivertOpen(string filter,int layer,short priority,ulong flags);
 [DllImport("WinDivert.dll",EntryPoint="WinDivertRecv",SetLastError=true)]static extern bool Receive(IntPtr handle,IntPtr packet,uint length,IntPtr received,IntPtr address);
 [DllImport("WinDivert.dll")]static extern bool WinDivertShutdown(IntPtr handle,int how);
 [DllImport("WinDivert.dll")]static extern bool WinDivertClose(IntPtr handle);
 [DllImport("WinDivert.dll")]static extern bool WinDivertHelperFormatIPv6Address(IntPtr address,StringBuilder text,uint length);
 readonly Func<uint,bool?> classify;readonly Action<string> log;readonly bool excludeSelf;
 readonly BlockingCollection<byte[]> events=new BlockingCollection<byte[]>(2048);
 readonly CancellationTokenSource stop=new CancellationTokenSource();IntPtr handle;Task pump,worker;int recorded,dropped;
 internal SocketAudit(Func<uint,bool?> classify,Action<string> log,bool excludeSelf=true){this.classify=classify;this.log=log;this.excludeSelf=excludeSelf;}
 internal void Start(){
  handle=WinDivertOpen("true",3,0,5); // SOCKET + SNIFF + RECV_ONLY, per WinDivert socketdump.
  if(handle==new IntPtr(-1))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(),"Socket audit unavailable");
  worker=Task.Run((Action)Report);pump=Task.Run((Action)Read);
  log("SOCKET_AUDIT_READY passive IPv4 IPv6 TCP UDP; attempts are not connection success");
 }
 void Read(){
  IntPtr address=Marshal.AllocHGlobal(80);
  try{while(!stop.IsCancellationRequested&&Receive(handle,IntPtr.Zero,0,IntPtr.Zero,address)){
   byte kind=Marshal.ReadByte(address,9);if(kind!=4&&kind!=3)continue;
   uint pid=unchecked((uint)Marshal.ReadInt32(address,32));if(excludeSelf&&pid==(uint)Process.GetCurrentProcess().Id)continue;
   byte[] copy=new byte[80];Marshal.Copy(address,copy,0,80);
   if(!events.TryAdd(copy))Interlocked.Increment(ref dropped);
  }}finally{Marshal.FreeHGlobal(address);events.CompleteAdding();}
 }
 void Report(){
  try{foreach(byte[] data in events.GetConsumingEnumerable(stop.Token)){
   uint pid=BitConverter.ToUInt32(data,32);bool? selected=classify(pid);
   for(int i=0;selected==null&&i<20&&!stop.IsCancellationRequested;i++){if(stop.Token.WaitHandle.WaitOne(10))break;selected=classify(pid);}
   if(stop.IsCancellationRequested)break;
   // Limit output; never log packet data, web requests or proxy credentials.
   IntPtr memory=Marshal.AllocHGlobal(80);
   try{
    Marshal.Copy(data,0,memory,80);var address=new StringBuilder(64);
    if(!WinDivertHelperFormatIPv6Address(IntPtr.Add(memory,52),address,64))continue;
    if(selected!=true)continue; // Other programs are not recorded.
    if(Interlocked.Increment(ref recorded)>2000){Interlocked.Increment(ref dropped);continue;}
    int protocol=data[72];bool ipv6=(BitConverter.ToUInt32(data,8)&(1u<<20))!=0;
    string scope=selected==true?"selected":selected==false?"other":"unknown";
    string route=selected==true&&protocol==6&&!ipv6?"await_route_decision":selected==true?"outside_proxy_scope":"direct_or_unresolved";
    log("SOCKET_ATTEMPT pid="+pid+" scope="+scope+" event="+(data[9]==4?"connect":"bind")+" family="+(ipv6?"IPv6":"IPv4")+" protocol="+(protocol==6?"TCP":protocol==17?"UDP":protocol.ToString())+" destination=["+address+"]:"+BitConverter.ToUInt16(data,70)+" local_port="+BitConverter.ToUInt16(data,68)+" route="+route);
   }finally{Marshal.FreeHGlobal(memory);}
  }}catch(OperationCanceledException){}
 }
 public void Dispose(){
  if(stop.IsCancellationRequested)return;stop.Cancel();
  if(handle!=IntPtr.Zero&&handle!=new IntPtr(-1)){WinDivertShutdown(handle,1);try{pump?.Wait(2000);}catch{}WinDivertClose(handle);handle=IntPtr.Zero;}
  try{worker?.Wait(2000);}catch{}log("SOCKET_AUDIT_STOP omitted="+dropped+" records="+Math.Min(recorded,2000));
 }
}
