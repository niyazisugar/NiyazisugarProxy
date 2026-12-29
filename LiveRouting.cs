using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;
sealed class LiveRouting : IDisposable {
    readonly string directory;readonly JavaScriptSerializer json=new JavaScriptSerializer();
    public string[] Paths;
    public string SelfPath; // This app carries the proxied traffic itself and must never be matched as a game.
    public LiveRouting(){directory=Path.Combine(Path.GetTempPath(),"NiyazisugarLive-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);Paths=new string[6];for(int i=0;i<Paths.Length;i++){Paths[i]=Path.Combine(directory,"rules-"+i+".json");Write(i,new object[0]);}}
    void Write(int index,object[] rules){string temp=Paths[index]+".tmp";File.WriteAllText(temp,json.Serialize(RoutingConfig.D("version",3,"rules",rules)),new UTF8Encoding(false));if(File.Exists(Paths[index]))File.Replace(temp,Paths[index],null);else File.Move(temp,Paths[index]);}
    public void Update(ClientRoute[] clients){
        // Sets 0-1: programs of the game folder. Sets 2-4: optional server IP, matched for any process.
        // Set 5: launchers. They download updates, and update hosts commonly refuse proxy addresses,
        // so a launcher stays on the normal connection except towards the configured server IP.
        var launchers=new List<object>();foreach(var c in clients)if(c!=null&&!String.IsNullOrEmpty(c.Launcher))launchers.Add(RoutingConfig.D("process_path_regex",new string[]{"(?i)^"+System.Text.RegularExpressions.Regex.Escape(c.Launcher)+"$"}));
        Write(5,launchers.ToArray());
        // Clear unknown-process fallbacks before changing ownership of a shared destination.
        Write(2,new object[0]);Write(3,new object[0]);Write(4,new object[0]);
        for(int i=0;i<2;i++){var c=clients[i];var rules=new List<object>();if(c!=null){rules.Add(RoutingConfig.D("process_path_regex",c.Patterns));}Write(i,rules.ToArray());}
        bool shared=clients[0]!=null&&clients[1]!=null&&RoutingConfig.SharedIP(clients);
        if(shared)Write(4,new object[]{RoutingConfig.D("ip_cidr",new string[]{RoutingConfig.ValidateFallback(clients[0].IP)})});
        else for(int i=0;i<2;i++)if(clients[i]!=null){string cidr=RoutingConfig.ValidateFallback(clients[i].IP);if(cidr!=null)Write(i+2,new object[]{RoutingConfig.D("ip_cidr",new string[]{cidr})});}
    }
    public Dictionary<string,object> Config(int[] ports,string iface){
        var config=RoutingConfig.Build(new ProxyItem{Host="127.0.0.1",Port=ports[0],User="",Password=""},iface,new string[]{"^$"},"");
        config["outbounds"]=new object[]{RoutingConfig.D("type","direct","tag","direct","bind_interface",iface),RoutingConfig.D("type","socks","tag","game-proxy-1","server","127.0.0.1","server_port",ports[0],"version","5"),RoutingConfig.D("type","socks","tag","game-proxy-2","server","127.0.0.1","server_port",ports[1],"version","5")};
        var route=(Dictionary<string,object>)config["route"];route.Remove("default_interface");var sets=new List<object>();for(int i=0;i<Paths.Length;i++)sets.Add(RoutingConfig.D("type","local","tag","slot-rules-"+i,"format","source","path",Paths[i]));route["rule_set"]=sets.ToArray();
        var rules=new List<object>{RoutingConfig.D("inbound",new string[]{"metin-tun"},"process_name",new string[]{"sing-box.exe"},"action","reject"),RoutingConfig.D("port",new int[]{53},"action","hijack-dns")};
        if(SelfPath!=null)rules.Add(RoutingConfig.D("process_path_regex",new string[]{"(?i)^"+System.Text.RegularExpressions.Regex.Escape(SelfPath)+"$"},"action","route","outbound","direct"));
        rules.Add(RoutingConfig.D("rule_set",new string[]{"slot-rules-4"},"network","tcp","action","reject"));
        for(int i=0;i<2;i++)rules.Add(RoutingConfig.D("rule_set",new string[]{"slot-rules-"+(i+2)},"network","tcp","action","route","outbound","game-proxy-"+(i+1)));
        rules.Add(RoutingConfig.D("rule_set",new string[]{"slot-rules-5"},"action","route","outbound","direct"));
        for(int i=0;i<2;i++){
            var set=new string[]{"slot-rules-"+i};
            rules.Add(RoutingConfig.D("rule_set",set,"ip_version",6,"action","reject"));
            // Separate patcher programs download over the web ports; game servers use their own ports.
            rules.Add(RoutingConfig.D("rule_set",set,"network","tcp","port",new int[]{80,443},"action","route","outbound","direct"));
            rules.Add(RoutingConfig.D("rule_set",set,"network","tcp","action","route","outbound","game-proxy-"+(i+1)));
            rules.Add(RoutingConfig.D("rule_set",set,"action","reject"));
        }
        route["rules"]=rules.ToArray();return config;
    }
    public void Dispose(){try{Directory.Delete(directory,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
}
