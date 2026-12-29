// Adapted from buraakoztoprak/socksproject native/NeviSocks/TcpComparison.cs (2.0.21) at user request.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
sealed class TcpComparisonResult {
    public string Target,Outcome,Error;public bool Proxy,Connected;public long ConnectMs;
    public override string ToString() {
        return (Proxy?"Proxy   ":"Doğrudan")+"  "+(Connected?"bağlandı, "+ConnectMs+" ms":"bağlanamadı")+(Error==null?"":" ("+Error+")")+(Connected?" · "+Outcome:"");
    }
}
// Compares opening a TCP connection directly and through the proxy. No game or account data is sent.
static class TcpComparison {
    public const string Alpar2="46.20.15.210:31397\r\n217.65.75.203:30001\r\n217.65.75.203:30003";
    public static List<IPEndPoint> Parse(string text) {
        var targets=new List<IPEndPoint>();
        foreach(string raw in text.Split(new char[]{'\r','\n',' ',',',';'},StringSplitOptions.RemoveEmptyEntries)){
            string[] parts=raw.Split(':');IPAddress ip;int port;
            if(parts.Length!=2||parts[0].Split('.').Length!=4||!IPAddress.TryParse(parts[0],out ip)||!Int32.TryParse(parts[1],out port)||port<1||port>65535)throw new Exception("Hedefi IP:PORT biçiminde yazın: "+raw);
            targets.Add(new IPEndPoint(ip,port));
        }
        if(targets.Count==0||targets.Count>6)throw new Exception("1 ile 6 arasında hedef yazın.");return targets;
    }
    public static async Task<string> Run(ProxyItem proxy,List<IPEndPoint> targets) {
        var tasks=new List<Task<TcpComparisonResult>>();
        foreach(var target in targets){tasks.Add(Probe(null,target,10000,4000));tasks.Add(Probe(proxy,target,10000,4000));}
        var results=await Task.WhenAll(tasks).ConfigureAwait(false);var text=new StringBuilder();
        for(int i=0;i<results.Length;i++){if(i%2==0)text.AppendLine((i>0?"\r\n":"")+results[i].Target);text.AppendLine("  "+results[i]);}
        return text.ToString();
    }
    public static async Task<TcpComparisonResult> Probe(ProxyItem proxy,IPEndPoint target,int connectMs,int readMs) {
        var result=new TcpComparisonResult{Proxy=proxy!=null,Target=target.ToString()};var watch=Stopwatch.StartNew();bool expired=false;
        using(var tcp=new TcpClient(AddressFamily.InterNetwork){NoDelay=true})
        using(var deadline=new Timer(delegate{expired=true;tcp.Close();},null,connectMs,Timeout.Infinite)){
            try{
                if(proxy==null)await tcp.ConnectAsync(target.Address,target.Port).ConfigureAwait(false);
                else{await tcp.ConnectAsync(proxy.Host,proxy.Port).ConfigureAwait(false);var stream=tcp.GetStream();await Task.Run(delegate{ProxyProbe.OpenSocks(stream,proxy,target.Address.ToString(),target.Port);}).ConfigureAwait(false);}
                result.Connected=true;result.ConnectMs=Math.Max(1,watch.ElapsedMilliseconds);deadline.Change(readMs,Timeout.Infinite);
                int count=await tcp.GetStream().ReadAsync(new byte[1],0,1).ConfigureAwait(false);
                result.Outcome=count==0?"sunucu bağlantıyı kapattı":"sunucu yanıt verdi";
            }catch(Exception ex){
                while(ex.InnerException!=null)ex=ex.InnerException;var socket=ex as SocketException;
                if(expired){if(result.Connected)result.Outcome="sunucu sessiz (arıza anlamına gelmez)";else result.Error="zaman aşımı";}
                else{result.Outcome="bağlantı kesildi";result.Error=socket!=null?socket.SocketErrorCode.ToString():ex is IOException?ex.Message:ex.GetType().Name;}
            }
        }
        return result;
    }
}
