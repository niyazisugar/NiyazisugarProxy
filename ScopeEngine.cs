// Client side of scope/NiyazisugarScope. Requests, metrics and logs use the helper's standard streams.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
class ScopeRecord {internal long SampledAt;public string key {get;set;} public long sent {get;set;} public long received {get;set;} public long active {get;set;} public long answered {get;set;} public string error {get;set;}}
class ScopeReply {public string id {get;set;} public int pid {get;set;} public string error {get;set;}}
sealed class ScopeEngine {
    readonly object gate=new object();readonly string salt=Guid.NewGuid().ToString("N");readonly Action<string> log;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly Dictionary<string,ScopeRecord> records=new Dictionary<string,ScopeRecord>();readonly Dictionary<string,ScopeReply> replies=new Dictionary<string,ScopeReply>();
    StreamWriter input;public string Fatal;public readonly Process Process;
    public ScopeEngine(string executable,Action<string> log) {
        this.log=log;
        Process=new Process{StartInfo=new ProcessStartInfo{FileName=executable,Arguments="--serve",WorkingDirectory=Path.GetDirectoryName(executable),UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8}};
        Process.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(e.Data!=null)Receive(e.Data);};
        Process.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){if(!String.IsNullOrEmpty(e.Data)){Fatal=e.Data;log(e.Data);}};
    }
    public void Start() {Process.Start();input=new StreamWriter(Process.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};}
    public void Listen() {Process.BeginOutputReadLine();Process.BeginErrorReadLine();}
    internal void Receive(string line) {
        if(line.StartsWith("@metrics ",StringComparison.Ordinal)){
            var sample=json.Deserialize<ScopeRecord[]>(line.Substring(9));lock(gate)foreach(var record in sample){record.SampledAt=DateTime.UtcNow.Ticks;records[record.key]=record;}return;
        }
        if(line.StartsWith("@launched ",StringComparison.Ordinal)){
            var reply=json.Deserialize<ScopeReply>(line.Substring(10));lock(gate){replies[reply.id]=reply;Monitor.PulseAll(gate);}return;
        }
        int error=line.IndexOf("HOST_ERROR ",StringComparison.Ordinal);if(error>=0)Fatal=line.Substring(error+11);
        log(line);
    }
    // A per-run salted hash: counters of two logins on the same proxy stay apart without exposing them.
    string Key(ProxyItem proxy) {
        using(var sha=System.Security.Cryptography.SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(json.Serialize(new string[]{salt,proxy.Host.ToLowerInvariant(),proxy.Port.ToString(),proxy.User??"",proxy.Password??""}))));
    }
    // Blocks until the helper has started the program; call it from a worker thread.
    public int Launch(ProxyItem proxy,string path,string gameIP,string arguments) {
        string id=Guid.NewGuid().ToString("N");
        string request=new JavaScriptSerializer().Serialize(RoutingConfig.D("id",id,"path",Path.GetFullPath(path),"arguments",arguments??"","server",proxy.Host,"port",proxy.Port,"username",proxy.User??"","password",proxy.Password??"","gameIP",String.IsNullOrWhiteSpace(gameIP)?"":gameIP.Trim(),"key",Key(proxy)));
        lock(gate){
            input.WriteLine(request);var clock=Stopwatch.StartNew();ScopeReply reply;
            while(!replies.TryGetValue(id,out reply)){
                if(Process.HasExited||clock.ElapsedMilliseconds>15000)throw new Exception("Client başlatma yanıtı alınamadı. Logları inceleyin.");
                Monitor.Wait(gate,250);
            }
            replies.Remove(id);if(reply.pid<1)throw new Exception(reply.error??"Client başlatılamadı.");return reply.pid;
        }
    }
    public RelayStats Stats(ProxyItem proxy) {
        ScopeRecord record;string key=Key(proxy);
        lock(gate){if(!records.TryGetValue(key,out record))return new RelayStats();return new RelayStats{Open=(int)record.active,Verified=(int)record.answered,BytesUp=record.sent,BytesDown=record.received,LastError=record.error,SampledAt=record.SampledAt};}
    }
    // Closing the input ends the helper cleanly; games keep running.
    public void Stop() {
        try{input.WriteLine("stop");input.Close();}catch(IOException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}
    }
}
