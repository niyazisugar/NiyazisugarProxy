// Adapted from buraakoztoprak/socksproject (2.0.21) at user request.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

internal sealed class TcpRelay : IDisposable {
    [DllImport("WinDivert.dll",SetLastError=true)]static extern IntPtr WinDivertOpen(string filter,int layer,short priority,ulong flags);
    [DllImport("WinDivert.dll",SetLastError=true)]static extern bool WinDivertRecv(IntPtr handle,byte[] packet,uint capacity,out uint length,IntPtr address);
    [DllImport("WinDivert.dll",SetLastError=true)]static extern bool WinDivertSend(IntPtr handle,byte[] packet,uint length,out uint sent,IntPtr address);
    [DllImport("WinDivert.dll")]static extern bool WinDivertHelperCalcChecksums(byte[] packet,uint length,IntPtr address,ulong flags);
    [DllImport("WinDivert.dll")]static extern bool WinDivertShutdown(IntPtr handle,int how);
    [DllImport("WinDivert.dll")]static extern bool WinDivertClose(IntPtr handle);
    [DllImport("iphlpapi.dll")]static extern uint GetExtendedTcpTable(IntPtr table,ref uint size,bool sorted,int family,int kind,uint reserved);
    internal readonly struct Key:IEquatable<Key> {
 internal readonly uint Source,Destination;internal readonly ushort SourcePort,DestinationPort;
 internal Key(uint source,ushort sourcePort,uint destination,ushort destinationPort){Source=source;SourcePort=sourcePort;Destination=destination;DestinationPort=destinationPort;}
 public bool Equals(Key other)=>Source==other.Source&&SourcePort==other.SourcePort&&Destination==other.Destination&&DestinationPort==other.DestinationPort;
 public override bool Equals(object obj)=>obj is Key k&&Equals(k);
 public override int GetHashCode()=>unchecked((int)Source*397^(int)Destination^(SourcePort<<16)^DestinationPort);
}
    internal sealed class Lease {
        internal Key Key;internal uint Pid;internal ushort VirtualPort;internal uint Sequence;internal byte[] Address;
        internal DateTime Last=DateTime.UtcNow;internal DateTime? Closed;internal TcpClient? Client;internal readonly CancellationTokenSource Stop=new();
    }
    readonly Func<uint,IPEndPoint,bool?> decide;readonly Func<ScopeConnection,CancellationToken,Task> handler;readonly Action<string> log;
    readonly ConcurrentDictionary<Key,Lease> flows=new();readonly ConcurrentDictionary<ushort,Lease> replies=new();
    readonly ConcurrentDictionary<Key,uint> epochs=new();readonly ConcurrentDictionary<(Key,uint),byte> pending=new();
    readonly CancellationTokenSource stop=new();readonly object sendLock=new();
    int decisionRecords;
    void Decision(string message){if(Interlocked.Increment(ref decisionRecords)<=2000)log(message);else if(decisionRecords==2001)log("ROUTE_DIAGNOSTICS_LIMIT records=2000");}
    TcpListener? listener;IntPtr network;Task? pump,accept,cleanup;int nextPort=20000;
    internal TcpRelay(Func<uint,IPEndPoint,bool?> decide,Func<ScopeConnection,CancellationToken,Task> handler,Action<string>? log=null){this.decide=decide;this.handler=handler;this.log=log??(_=>{});}
    static ushort U16(byte[] b,int i)=>(ushort)((b[i]<<8)|b[i+1]);
    static uint U32(byte[] b,int i)=>BitConverter.ToUInt32(b,i);
    static void Put16(byte[] b,int i,ushort v){b[i]=(byte)(v>>8);b[i+1]=(byte)v;}
    static void Put32(byte[] b,int i,uint v)=>BitConverter.GetBytes(v).CopyTo(b,i);
    static bool IsLoopback(byte[] address)=>((ulong)BitConverter.ToInt64(address,8)&(1UL<<18))!=0;
    static IPAddress IP(uint address)=>new(BitConverter.GetBytes(address));
    internal void Start(){
        listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        network=WinDivertOpen("outbound and ip and tcp and not impostor",0,100,0);
        int error=Marshal.GetLastWin32Error();
        if(network==IntPtr.Zero||network==new IntPtr(-1)){listener.Stop();throw new IOException(OpenError(error));}
        pump=Task.Run(Pump);accept=Task.Run(Accept);cleanup=Task.Run(Cleanup);
    }
    static string OpenError(int code){
        string reason=code==5?"yönetici izni gerekiyor":code==2?"sürücü dosyası bulunamadı; antivirüs karantinaya almış olabilir":code==577||code==1275?"Windows veya güvenlik yazılımı sürücüyü engelledi":code==654?"uyumsuz eski bir WinDivert sürücüsü çalışıyor; bilgisayarı yeniden başlatın":"sürücü açılamadı";
        return "WinDivert: "+reason+" (kod "+code+").";
    }
    uint Owner(Key key){
        uint size=0;uint error=GetExtendedTcpTable(IntPtr.Zero,ref size,false,2,5,0);if(error!=122||size<4)return 0;
        for(int attempt=0;attempt<3;attempt++){IntPtr table=Marshal.AllocHGlobal((int)size);try{
            error=GetExtendedTcpTable(table,ref size,false,2,5,0);if(error==122)continue;if(error!=0)return 0;
            int count=Marshal.ReadInt32(table);if(count<0||4L+count*24L>size)return 0;
            for(int i=0;i<count;i++){IntPtr row=IntPtr.Add(table,4+i*24);
                ushort lp=(ushort)IPAddress.NetworkToHostOrder((short)Marshal.ReadInt32(row,8)),rp=(ushort)IPAddress.NetworkToHostOrder((short)Marshal.ReadInt32(row,16));
                if((uint)Marshal.ReadInt32(row,4)==key.Source&&lp==key.SourcePort&&(uint)Marshal.ReadInt32(row,12)==key.Destination&&rp==key.DestinationPort)return (uint)Marshal.ReadInt32(row,20);
            }return 0;
        }finally{Marshal.FreeHGlobal(table);}}return 0;
    }
    void Pump(){
        byte[] buffer=new byte[65535];IntPtr address=Marshal.AllocHGlobal(80);
        try{while(!stop.IsCancellationRequested&&WinDivertRecv(network,buffer,(uint)buffer.Length,out uint length,address)){
            byte[] packet=new byte[length],meta=new byte[80];Buffer.BlockCopy(buffer,0,packet,0,(int)length);Marshal.Copy(address,meta,0,80);
            try{Process(packet,meta);}catch(Exception e){log("PACKET_ERROR "+e.Message);Send(packet,meta,false);}
        }}finally{Marshal.FreeHGlobal(address);}
    }
    void Process(byte[] packet,byte[] meta){
        if(packet.Length<40){Send(packet,meta,false);return;}int header=(packet[0]&15)*4;
        if(header<20||packet.Length<header+20){Send(packet,meta,false);return;}
        Key key=new(U32(packet,12),U16(packet,header),U32(packet,16),U16(packet,header+2));int relay=((IPEndPoint)listener!.LocalEndpoint).Port;
        if(IsLoopback(meta)&&key.SourcePort==relay&&replies.TryGetValue(key.DestinationPort,out Lease? reply)){
            reply.Last=DateTime.UtcNow;Put32(packet,12,reply.Key.Destination);Put32(packet,16,reply.Key.Source);Put16(packet,header,reply.Key.DestinationPort);Put16(packet,header+2,reply.Key.SourcePort);
            byte[] inbound=(byte[])reply.Address.Clone();ulong bits=(ulong)BitConverter.ToInt64(inbound,8);bits&=~((1UL<<17)|(1UL<<18));BitConverter.GetBytes(bits).CopyTo(inbound,8);Send(packet,inbound,true);return;
        }
        // Preserve application IPC. Relay response translation above must run first.
        // Ordinary 127/8 traffic must never acquire a virtual proxy lease.
        if(IPAddress.IsLoopback(IP(key.Destination))){
            Send(packet,meta,false);return;
        }
        bool syn=(packet[header+13]&0x12)==2;uint sequence=U32(packet,header+4);
        if(syn){
            epochs[key]=sequence;
            if(flows.TryGetValue(key,out Lease? old)&&old.Sequence!=sequence){
                if(flows.TryRemove(key,out old)){replies.TryRemove(old.VirtualPort,out _);old.Closed=DateTime.UtcNow;old.Stop.Cancel();old.Client?.Dispose();}
            }
        }
        if(flows.TryGetValue(key,out Lease? lease)){Rewrite(packet,meta,header,lease);return;}
        if(!syn){Send(packet,meta,false);return;}
        if(!pending.TryAdd((key,sequence),0))return;
        _=Task.Run(async()=>{try{
            uint pid=0;for(int i=0;i<20&&!stop.IsCancellationRequested;i++){pid=Owner(key);if(pid!=0)break;await Task.Delay(10,stop.Token);}
            if(stop.IsCancellationRequested||!epochs.TryGetValue(key,out uint latest)||latest!=sequence)return;
            if(pid==0){log("OWNER_UNRESOLVED SYN retained for retransmission");return;}
            bool? verdict=pid==(uint)System.Diagnostics.Process.GetCurrentProcess().Id?false:decide(pid,new IPEndPoint(IP(key.Destination),key.DestinationPort));
            if(stop.IsCancellationRequested||!epochs.TryGetValue(key,out latest)||latest!=sequence)return;
            if(verdict is null){log("IDENTITY_PENDING pid="+pid+" SYN retained for retransmission");return;}
            if(verdict.Value)Decision("ROUTE_DECISION pid="+pid+" family=IPv4 protocol=TCP destination="+new IPEndPoint(IP(key.Destination),key.DestinationPort)+" action="+(verdict.Value?"proxy":"direct")+" reason="+(verdict.Value?"selected_path":"different_or_preexisting_process"));
            if(!verdict.Value){Send(packet,meta,false);return;}
            Lease fresh;
            for(;;){int port=Interlocked.Increment(ref nextPort);if(port>=39000){Interlocked.CompareExchange(ref nextPort,20000,port);continue;}
                fresh=new Lease{Key=key,Pid=pid,VirtualPort=(ushort)port,Sequence=sequence,Address=(byte[])meta.Clone()};if(replies.TryAdd(fresh.VirtualPort,fresh))break;
            }
            flows[key]=fresh;Rewrite(packet,meta,header,fresh);
        }catch(OperationCanceledException){}catch(Exception e){log("SYN_ERROR "+e.Message);}finally{pending.TryRemove((key,sequence),out _);if(!flows.TryGetValue(key,out Lease? active)||active.Sequence!=sequence)((ICollection<KeyValuePair<Key,uint>>)epochs).Remove(new KeyValuePair<Key,uint>(key,sequence));}});
    }
    void Rewrite(byte[] packet,byte[] meta,int header,Lease lease){
        lease.Last=DateTime.UtcNow;Put32(packet,12,0x0100007f);Put32(packet,16,0x0100007f);
        Put16(packet,header,lease.VirtualPort);Put16(packet,header+2,(ushort)((IPEndPoint)listener!.LocalEndpoint).Port);
        ulong bits=(ulong)BitConverter.ToInt64(meta,8);bits|=(1UL<<17)|(1UL<<18);BitConverter.GetBytes(bits).CopyTo(meta,8);Send(packet,meta,true);
    }
    void Send(byte[] packet,byte[] meta,bool changed){
        if(stop.IsCancellationRequested)return;lock(sendLock){if(stop.IsCancellationRequested)return;IntPtr address=Marshal.AllocHGlobal(80);
            try{Marshal.Copy(meta,0,address,80);if(changed&&!WinDivertHelperCalcChecksums(packet,(uint)packet.Length,address,0))throw new IOException("Packet checksum calculation failed");
                if(!WinDivertSend(network,packet,(uint)packet.Length,out uint sent,address)||sent!=packet.Length)log("INJECT_ERROR "+Marshal.GetLastWin32Error());
            }finally{Marshal.FreeHGlobal(address);}
        }
    }
    async Task Accept(){
        try{while(!stop.IsCancellationRequested){
            var tcp=await listener!.AcceptTcpClientAsync();ushort port=(ushort)((IPEndPoint)tcp.Client.RemoteEndPoint!).Port;
            if(!replies.TryGetValue(port,out Lease? lease)){tcp.Dispose();continue;}lease.Client=tcp;tcp.NoDelay=true;
            _=Task.Run(async()=>{using(tcp){using var linked=CancellationTokenSource.CreateLinkedTokenSource(stop.Token,lease.Stop.Token);
                try{await handler(new ScopeConnection(lease.Pid,new IPEndPoint(IP(lease.Key.Destination),lease.Key.DestinationPort),tcp),linked.Token);}
                catch(OperationCanceledException){}catch(Exception e){log("RELAY_ERROR "+e.Message);}finally{lease.Last=DateTime.UtcNow;lease.Closed=DateTime.UtcNow;}
            }});
        }}catch(OperationCanceledException){}catch(ObjectDisposedException){}
    }
    async Task Cleanup(){
        try{while(!stop.IsCancellationRequested){await Task.Delay(5000,stop.Token);
            foreach(var item in flows){if(!item.Value.Closed.HasValue||DateTime.UtcNow-item.Value.Closed.Value<TimeSpan.FromMinutes(1))continue;if(flows.TryRemove(item.Key,out Lease? lease)){replies.TryRemove(lease.VirtualPort,out _);epochs.TryRemove(item.Key,out _);lease.Stop.Cancel();lease.Client?.Dispose();}}
        }}catch(OperationCanceledException){}
    }
    internal void EndProcess(uint pid){foreach(var item in flows){if(item.Value.Pid==pid){item.Value.Stop.Cancel();item.Value.Client?.Dispose();}}}
    public void Dispose(){
        if(stop.IsCancellationRequested)return;stop.Cancel();listener?.Stop();
        if(network!=IntPtr.Zero&&network!=new IntPtr(-1)){WinDivertShutdown(network,0);try{pump?.Wait(TimeSpan.FromSeconds(2));}catch{}lock(sendLock){WinDivertClose(network);network=IntPtr.Zero;}}
        foreach(var item in flows){item.Value.Stop.Cancel();item.Value.Client?.Dispose();}
    }
}
internal sealed class ScopeConnection {
    internal uint ProcessId{get;}internal IPEndPoint OriginalDestination{get;}readonly TcpClient client;
    internal ScopeConnection(uint pid,IPEndPoint target,TcpClient client){ProcessId=pid;OriginalDestination=target;this.client=client;}
    internal async Task RelayToAsync(Stream upstream,CancellationToken ct,Action<string>? report=null,Action? shutdownUpstreamSend=null,Action<bool,int>? traffic=null){
        var log=report??(_=>{});long sent=0,received=0;var started=System.Diagnostics.Stopwatch.StartNew();
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct);
        var stream=client.GetStream();
        async Task<Exception?> Copy(Stream input,Stream output,string direction,bool outgoing){
            var buffer=new byte[32768];long total=0,nextReport=1048576;var prefix=new byte[32];int prefixLength=0;bool statusDone=outgoing;
            try{for(;;){
                int count=await input.ReadAsync(buffer,0,buffer.Length,linked.Token);
                if(count==0){log("TRANSFER_END direction="+direction+" reason=eof bytes="+total);if(outgoing)shutdownUpstreamSend?.Invoke();else client.Client.Shutdown(SocketShutdown.Send);return null;}
                await output.WriteAsync(buffer,0,count,linked.Token);total+=count;
                if(!statusDone){
                    int added=Math.Min(prefix.Length-prefixLength,count);Array.Copy(buffer,0,prefix,prefixLength,added);prefixLength+=added;
                    if(prefixLength>=5&&System.Text.Encoding.ASCII.GetString(prefix,0,5)!="HTTP/")statusDone=true;
                    else if(prefixLength>=12){
                        string header=System.Text.Encoding.ASCII.GetString(prefix,0,prefixLength);int space=header.IndexOf(' ');int status;
                        if(space>=0&&space+4<=prefixLength&&Int32.TryParse(header.Substring(space+1,3),out status)&&status>=100&&status<=599){log("HTTP_STATUS code="+status);statusDone=true;}
                    }
                    if(prefixLength==prefix.Length)statusDone=true;
                    if(statusDone)Array.Clear(prefix,0,prefix.Length);
                }
                if(outgoing)Interlocked.Add(ref sent,count);else Interlocked.Add(ref received,count);
                // Observability must never interrupt a client connection.
                try{traffic?.Invoke(outgoing,count);}catch{}
                if(total==count||total>=nextReport){log("TRANSFER_DATA direction="+direction+" bytes="+total);if(total>=nextReport)nextReport=total+1048576;}
            }}catch(Exception ex){
                if(linked.IsCancellationRequested){log("TRANSFER_END direction="+direction+" reason=cancelled bytes="+total);return null;}
                var cause=ex;while(cause.InnerException!=null)cause=cause.InnerException;
                string socket=cause is SocketException se?" socket="+se.SocketErrorCode+" native="+se.NativeErrorCode:"";
                log("TRANSFER_ERROR direction="+direction+" bytes="+total+" type="+cause.GetType().Name+" hresult="+cause.HResult+socket+" message="+cause.Message);
                return ex;
            }
        }
        var upload=Copy(stream,upstream,"client-to-server",true);var download=Copy(upstream,stream,"server-to-client",false);
        // Framework NetworkStream does not reliably interrupt pending socket I/O on token cancellation.
        // Closing both streams releases both copy tasks before the connection is reported closed.
        using var abort=linked.Token.Register(()=>{client.Close();try{upstream.Dispose();}catch{}});
        try{
            var ended=await Task.WhenAny(upload,download);var error=await ended;
            if(error!=null)throw new IOException("TCP transfer failed; see direction-specific record.",error);
            var remaining=ReferenceEquals(ended,upload)?download:upload;
            error=await remaining;
            if(error!=null)throw new IOException("TCP transfer failed; see direction-specific record.",error);
        }
        finally{
            linked.Cancel();await Task.WhenAll(upload,download);
            log("TRANSFER_SUMMARY sent="+Interlocked.Read(ref sent)+" received="+Interlocked.Read(ref received)+" elapsed_ms="+started.ElapsedMilliseconds);
        }
    }
}

