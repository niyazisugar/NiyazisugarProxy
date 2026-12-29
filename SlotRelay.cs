using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

sealed class RelayStats {
    public int Verified;          // Open sessions that have received data back through the proxy.
    public int Open;              // Sessions the proxy accepted and that are still open.
    public long BytesUp,BytesDown;
    public long SampledAt=DateTime.UtcNow.Ticks;
    public string LastError;      // Null after a later session succeeds.
}

// Local TCP SOCKS5 bridge between sing-box and the selected proxy. Fully asynchronous: a slow or
// dead peer never occupies a worker thread. Existing sessions keep the proxy they started with.
sealed class SlotRelay : IDisposable {
    const int HandshakeTimeout=15000,HalfCloseIdle=30000,BufferSize=16384;
    sealed class Session {
        public TcpClient Client,Upstream;public bool Opened,Verified;public long LastActivity;
        public void Close(){Client.Close();var other=Upstream;if(other!=null)other.Close();}
    }
    sealed class ProxyException : Exception {public ProxyException(string message):base(message){}}

    readonly TcpListener listener;readonly object gate=new object();readonly HashSet<Session> sessions=new HashSet<Session>();
    readonly Action<string> log;
    ProxyItem proxy;volatile bool disposed;long up,down;string lastError,lastLogged;DateTime lastLoggedAt;

    public int Port {get{return ((IPEndPoint)listener.LocalEndpoint).Port;}}
    public SlotRelay():this(null){}
    public SlotRelay(Action<string> log){
        this.log=log;listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        Task.Run((Func<Task>)Accept);
    }
    public void SetProxy(ProxyItem value){
        lock(gate){
            proxy=value==null?null:new ProxyItem{Host=value.Host,Port=value.Port,User=value.User,Password=value.Password};
            up=down=0;lastError=null;
        }
    }
    public void Stop(){
        Session[] open;
        lock(gate){proxy=null;lastError=null;open=new Session[sessions.Count];sessions.CopyTo(open);}
        foreach(var session in open)session.Close();
    }
    public RelayStats Stats(){
        lock(gate){
            var result=new RelayStats{BytesUp=up,BytesDown=down,LastError=lastError};
            foreach(var session in sessions){if(session.Opened)result.Open++;if(session.Verified)result.Verified++;}
            return result;
        }
    }
    public void Dispose(){disposed=true;Stop();listener.Stop();}

    async Task Accept(){
        while(!disposed){
            TcpClient client=null;bool failed=false;
            try{client=await listener.AcceptTcpClientAsync().ConfigureAwait(false);}
            catch(ObjectDisposedException){return;}
            catch(InvalidOperationException){return;}
            catch(SocketException){if(disposed)return;failed=true;}
            if(failed){await Task.Delay(100).ConfigureAwait(false);continue;}
            var ignored=Serve(client);
        }
    }
    async Task Serve(TcpClient client){
        var session=new Session{Client=client};ProxyItem target;
        lock(gate){target=disposed?null:proxy;if(target!=null)sessions.Add(session);}
        if(target==null){client.Close();return;}
        try{
            // Closing the sockets is what cancels pending reads on .NET Framework.
            using(var deadline=new Timer(delegate{session.Close();},null,HandshakeTimeout,Timeout.Infinite)){
                Tune(client);
                if(!await Handshake(session,target).ConfigureAwait(false))return;
                deadline.Change(Timeout.Infinite,Timeout.Infinite);
            }
            lock(gate){session.Opened=true;lastError=null;}
            await Forward(session).ConfigureAwait(false);
        }catch(Exception){
            // Proxy failures are reported in Handshake; everything else is a normal disconnect.
        }finally{
            session.Close();lock(gate)sessions.Remove(session);
        }
    }
    async Task<bool> Handshake(Session session,ProxyItem target){
        Stream input=session.Client.GetStream();
        var hello=await Read(input,2).ConfigureAwait(false);if(hello[0]!=5)return false;
        var methods=await Read(input,hello[1]).ConfigureAwait(false);
        if(Array.IndexOf(methods,(byte)0)<0){await Write(input,new byte[]{5,255}).ConfigureAwait(false);return false;}
        await Write(input,new byte[]{5,0}).ConfigureAwait(false);
        var head=await Read(input,4).ConfigureAwait(false);if(head[0]!=5)return false;
        if(head[1]!=1){await Write(input,new byte[]{5,7,0,1,0,0,0,0,0,0}).ConfigureAwait(false);return false;}
        var request=await Address(input,head).ConfigureAwait(false);

        byte[] reply=null;string error=null;
        try{reply=await OpenUpstream(session,target,request).ConfigureAwait(false);}
        catch(ProxyException ex){error=ex.Message;}
        catch(EndOfStreamException){error="proxy bağlantıyı erken kapattı";}
        catch(SocketException ex){error="proxy adresine bağlanılamadı ("+ex.SocketErrorCode+")";}
        catch(IOException){error="proxy bağlantısı kesildi";}
        // The deadline closes the sockets; .NET Framework surfaces that as several exception types.
        catch(Exception){error="proxy zaman aşımına uğradı";}
        if(error==null){await Write(input,reply).ConfigureAwait(false);return true;}
        lock(gate)if(disposed||proxy==null)return false;
        Report(error,Destination(request));
        try{await Write(input,new byte[]{5,5,0,1,0,0,0,0,0,0}).ConfigureAwait(false);}catch(Exception){}
        return false;
    }
    async Task<byte[]> OpenUpstream(Session session,ProxyItem target,byte[] request){
        var upstream=new TcpClient();
        lock(gate){if(disposed||proxy==null||!sessions.Contains(session)){upstream.Close();throw new ObjectDisposedException("relay");}session.Upstream=upstream;}
        await upstream.ConnectAsync(target.Host,target.Port).ConfigureAwait(false);
        Tune(upstream);Stream output=upstream.GetStream();
        bool auth=!String.IsNullOrEmpty(target.User);byte wanted=(byte)(auth?2:0);
        await Write(output,new byte[]{5,1,wanted}).ConfigureAwait(false);
        var choice=await Read(output,2).ConfigureAwait(false);
        if(choice[0]!=5)throw new ProxyException("sunucu SOCKS5 değil; HTTP veya SOCKS4 proxy olabilir");
        if(choice[1]!=wanted)throw new ProxyException(auth?"proxy kullanıcı adı/şifre girişini desteklemiyor":"proxy kullanıcı adı ve şifre istiyor");
        if(auth){
            byte[] user=Encoding.UTF8.GetBytes(target.User),password=Encoding.UTF8.GetBytes(target.Password??"");
            if(user.Length>255||password.Length>255)throw new ProxyException("proxy kullanıcı adı veya şifresi çok uzun");
            var packet=new byte[3+user.Length+password.Length];packet[0]=1;packet[1]=(byte)user.Length;
            Buffer.BlockCopy(user,0,packet,2,user.Length);packet[2+user.Length]=(byte)password.Length;
            Buffer.BlockCopy(password,0,packet,3+user.Length,password.Length);
            await Write(output,packet).ConfigureAwait(false);
            if((await Read(output,2).ConfigureAwait(false))[1]!=0)throw new ProxyException("proxy kullanıcı adı veya şifresi yanlış");
        }
        await Write(output,request).ConfigureAwait(false);
        var head=await Read(output,4).ConfigureAwait(false);
        if(head[0]!=5)throw new ProxyException("proxy geçersiz yanıt verdi");
        if(head[1]!=0)throw new ProxyException(Reason(head[1]));
        return await Address(output,head).ConfigureAwait(false);
    }
    async Task Forward(Session session){
        session.LastActivity=DateTime.UtcNow.Ticks;
        Task sending=Pump(session,session.Client,session.Upstream,true),receiving=Pump(session,session.Upstream,session.Client,false);
        var first=await Task.WhenAny(sending,receiving).ConfigureAwait(false);
        if(first.IsFaulted){session.Close();}
        else{
            // One side finished sending. Let the other direction deliver what is still on its way.
            var rest=first==sending?receiving:sending;
            while(!rest.IsCompleted){
                await Task.WhenAny(rest,Task.Delay(1000)).ConfigureAwait(false);
                if(!rest.IsCompleted&&new TimeSpan(DateTime.UtcNow.Ticks-Interlocked.Read(ref session.LastActivity)).TotalMilliseconds>HalfCloseIdle)session.Close();
            }
        }
        try{await Task.WhenAll(sending,receiving).ConfigureAwait(false);}catch(Exception){}
    }
    async Task Pump(Session session,TcpClient from,TcpClient to,bool upward){
        Stream source=from.GetStream(),destination=to.GetStream();var buffer=new byte[BufferSize];int count;
        while((count=await source.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))>0){
            Interlocked.Exchange(ref session.LastActivity,DateTime.UtcNow.Ticks);
            await destination.WriteAsync(buffer,0,count).ConfigureAwait(false);
            lock(gate){if(upward)up+=count;else{down+=count;session.Verified=true;}}
        }
        to.Client.Shutdown(SocketShutdown.Send);
    }
    void Report(string error,string destination){
        string message="Proxy hatası: "+error+" (hedef "+destination+")";
        lock(gate){
            lastError=error;
            if(message==lastLogged&&(DateTime.UtcNow-lastLoggedAt).TotalSeconds<10)return;
            lastLogged=message;lastLoggedAt=DateTime.UtcNow;
        }
        if(log!=null)log(LogBook.Line("ERROR",message));
    }
    // Game packets are small and latency-sensitive, so do not let Nagle hold them back.
    static void Tune(TcpClient socket){
        socket.NoDelay=true;
        try{
            socket.Client.SetSocketOption(SocketOptionLevel.Socket,SocketOptionName.KeepAlive,true);
            var values=new byte[12];BitConverter.GetBytes(1).CopyTo(values,0);BitConverter.GetBytes(30000).CopyTo(values,4);BitConverter.GetBytes(5000).CopyTo(values,8);
            socket.Client.IOControl(IOControlCode.KeepAliveValues,values,null);
        }catch(Exception){} // Optional tuning only.
    }
    static async Task<byte[]> Read(Stream stream,int count){
        var bytes=new byte[count];int offset=0;
        while(offset<count){int n=await stream.ReadAsync(bytes,offset,count-offset).ConfigureAwait(false);if(n==0)throw new EndOfStreamException();offset+=n;}
        return bytes;
    }
    static Task Write(Stream stream,byte[] bytes){return stream.WriteAsync(bytes,0,bytes.Length);}
    // Reads the variable-length SOCKS address and port, returning the complete message.
    static async Task<byte[]> Address(Stream stream,byte[] head){
        var message=new MemoryStream();message.Write(head,0,4);int length;
        if(head[3]==1)length=4;else if(head[3]==4)length=16;
        else if(head[3]==3){byte n=(await Read(stream,1).ConfigureAwait(false))[0];message.WriteByte(n);length=n;}
        else throw new IOException("SOCKS address type");
        var rest=await Read(stream,length+2).ConfigureAwait(false);message.Write(rest,0,rest.Length);return message.ToArray();
    }
    static string Destination(byte[] request){
        int port=(request[request.Length-2]<<8)|request[request.Length-1];
        if(request[3]==3)return Encoding.ASCII.GetString(request,5,request[4])+":"+port;
        var address=new byte[request.Length-6];Buffer.BlockCopy(request,4,address,0,address.Length);return new IPAddress(address)+":"+port;
    }
    static string Reason(byte code){
        switch(code){
            case 2:return "proxy bu hedefe izin vermiyor";
            case 3:return "proxy hedef ağa ulaşamıyor";
            case 4:return "proxy hedef sunucuya ulaşamıyor";
            case 5:return "hedef sunucu bağlantıyı reddetti";
            default:return "proxy bağlantıyı reddetti (SOCKS kodu "+code+")";
        }
    }
}
