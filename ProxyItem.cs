using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
class ProxyItem {
    public const string Formats="Geçerli biçimler:\nadres:port\nadres:port:kullanıcı:şifre\nkullanıcı:şifre@adres:port\nBaşına socks5:// yazılabilir.";
    public string Host, User, Password;
    public int Port;
    public override string ToString() { return Host + ":" + Port; }
    static bool ValidHost(string host) {
        bool numeric=host.Length>0;foreach(char c in host)if(c!='.'&&(c<'0'||c>'9'))numeric=false;
        if(numeric){IPAddress ip;return host.Split('.').Length==4&&IPAddress.TryParse(host,out ip)&&ip.AddressFamily==AddressFamily.InterNetwork;}
        return host.IndexOf('.')>0&&Uri.CheckHostName(host)==UriHostNameType.Dns;
    }
    static bool Endpoint(string host,string port,out int number) {
        return Int32.TryParse(port,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out number)&&number>=1&&number<=65535&&ValidHost(host);
    }
    public static ProxyItem Parse(string input) {
        string text=input.Trim();int scheme=text.IndexOf("://",StringComparison.Ordinal);
        if(scheme>=0){
            string name=text.Substring(0,scheme).ToLowerInvariant();
            if(name!="socks5"&&name!="socks5h"&&name!="socks")throw new ArgumentException("Yalnızca SOCKS5 proxy desteklenir; '"+name+"' desteklenmiyor.");
            text=text.Substring(scheme+3).TrimEnd('/');
        }
        int port,at=text.LastIndexOf('@');
        if(at>0){
            string[] tail=text.Substring(at+1).Split(':');
            if(tail.Length==2&&Endpoint(tail[0],tail[1],out port)){
                string[] login=text.Substring(0,at).Split(new char[]{':'},2);
                if(login[0].Length==0)throw new ArgumentException(Formats);
                return new ProxyItem{Host=tail[0],Port=port,User=login[0],Password=login.Length==2?login[1]:""};
            }
        }
        string[] p=text.Split(new char[]{':'},4);
        if((p.Length!=2&&p.Length!=4)||!Endpoint(p[0],p[1],out port))throw new ArgumentException(Formats);
        return new ProxyItem{Host=p[0],Port=port,User=p.Length==4?p[2]:"",Password=p.Length==4?p[3]:""};
    }
    // Reads a list file. Bad lines are reported by number and never discard the valid ones.
    public static List<ProxyItem> ParseList(IEnumerable<string> lines,List<int> rejected) {
        var result=new List<ProxyItem>();int number=0;
        foreach(string line in lines){
            number++;if(String.IsNullOrWhiteSpace(line)||line.TrimStart().StartsWith("#",StringComparison.Ordinal))continue;
            try{result.Add(Parse(line));}catch(ArgumentException){rejected.Add(number);}
        }
        return result;
    }
}
