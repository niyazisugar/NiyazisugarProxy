using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Sockets;
using System.Text;
internal static class Socks5Connector {
    internal static async Task<TcpClient> ConnectAsync(string server,int port,string? username,string? password,IPEndPoint destination,CancellationToken cancellation) {
        bool authenticate=!String.IsNullOrEmpty(username);
        if(authenticate!=!String.IsNullOrEmpty(password))throw new ArgumentException("SOCKS username and password must be supplied together.");
        byte[] user=Encoding.UTF8.GetBytes(username??""),pass=Encoding.UTF8.GetBytes(password??"");
        if(user.Length>255||pass.Length>255)throw new ArgumentException("SOCKS credentials exceed protocol limits.");
        var tcp=new TcpClient { NoDelay=true };
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancellation);timeout.CancelAfter(TimeSpan.FromSeconds(15));var ct=timeout.Token;
        using var registration=ct.Register(()=>tcp.Dispose());
        try{
            await tcp.ConnectAsync(server,port);var stream=tcp.GetStream();
            await stream.WriteAsync(new byte[]{5,1,authenticate?(byte)2:(byte)0},0,3,ct);
            byte[] hello=new byte[2];await ReadExactlyAsync(stream,hello,ct);
            if(hello[0]!=5||hello[1]!=(authenticate?2:0))throw new IOException("SOCKS server did not accept the configured authentication method.");
            if(authenticate){
                byte[] auth=new byte[3+user.Length+pass.Length];auth[0]=1;auth[1]=(byte)user.Length;user.CopyTo(auth,2);auth[2+user.Length]=(byte)pass.Length;pass.CopyTo(auth,3+user.Length);
                try{await stream.WriteAsync(auth,0,auth.Length,ct);}finally{Array.Clear(auth,0,auth.Length);}
                byte[] reply=new byte[2];await ReadExactlyAsync(stream,reply,ct);
                if(reply[0]!=1||reply[1]!=0)throw new IOException("SOCKS authentication failed.");
            }
            byte[] address=destination.Address.GetAddressBytes();
            if(address.Length!=4&&address.Length!=16)throw new ArgumentException("Unsupported destination address.");
            byte[] request=new byte[6+address.Length];request[0]=5;request[1]=1;request[3]=address.Length==4?(byte)1:(byte)4;address.CopyTo(request,4);request[request.Length-2]=(byte)(destination.Port>>8);request[request.Length-1]=(byte)destination.Port;
            await stream.WriteAsync(request,0,request.Length,ct);
            byte[] header=new byte[4];await ReadExactlyAsync(stream,header,ct);
            if(header[0]!=5||header[2]!=0||header[1]!=0)throw new IOException("SOCKS CONNECT rejected, status="+header[1]+".");
            int length;
            switch(header[3]){case 1:length=4;break;case 4:length=16;break;case 3:byte[] size=new byte[1];await ReadExactlyAsync(stream,size,ct);length=size[0];if(length==0)throw new IOException("Invalid SOCKS bound address.");break;default:throw new IOException("Invalid SOCKS reply address type.");}
            await ReadExactlyAsync(stream,new byte[length+2],ct);return tcp;
        }catch{tcp.Dispose();throw;}
        finally{Array.Clear(user,0,user.Length);Array.Clear(pass,0,pass.Length);}
    }
    static async Task ReadExactlyAsync(Stream stream,byte[] buffer,CancellationToken ct){int offset=0;while(offset<buffer.Length){int n=await stream.ReadAsync(buffer,offset,buffer.Length-offset,ct);if(n==0)throw new IOException("SOCKS server closed the connection.");offset+=n;}}
}
