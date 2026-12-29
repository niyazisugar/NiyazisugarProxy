// Takes over the proxy list and game files that NiyazisugarProxy 1.x saved. The old files are left untouched.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
namespace NeviSocks {
internal static class PreviousVersion {
    sealed class Item {public string Host{get;set;} public int Port{get;set;} public string User{get;set;} public string Password{get;set;}}
    sealed class Vault {public Item[] Items{get;set;} public int[] Selected{get;set;}}
    sealed class Client {public int Proxy{get;set;} public string Launcher{get;set;}}
    sealed class Preferences {public Client[] Slots{get;set;} public Client[] Clients{get;set;} public int ActiveClient{get;set;}}
    static readonly byte[] Entropy=Encoding.UTF8.GetBytes("NiyazisugarProxy/proxy-list/v1");
    internal static Settings Import(string directory) {
        var settings=new Settings();var positions=new Dictionary<int,int>();
        try{
            string file=Path.Combine(directory,"proxies.dat");
            if(File.Exists(file)){
                byte[] clear=ProtectedData.Unprotect(File.ReadAllBytes(file),Entropy,DataProtectionScope.CurrentUser);Vault vault;
                try{vault=Data.Json.Deserialize<Vault>(Encoding.UTF8.GetString(clear));}finally{Array.Clear(clear,0,clear.Length);}
                for(int i=0;i<vault.Items.Length;i++)try{
                    var profile=new Profile{server=vault.Items[i].Host,port=vault.Items[i].Port,username=vault.Items[i].User??"",password=vault.Items[i].Password??""};profile.Validate();
                    positions[i]=settings.profiles.Count;settings.profiles.Add(profile);
                }catch(Exception){} // One unusable entry must not lose the rest of the list.
                settings.selected=Position(positions,vault.Selected==null||vault.Selected.Length==0?0:vault.Selected[0]);
            }
            file=Path.Combine(directory,"preferences.json");
            if(File.Exists(file)){
                var saved=Data.Json.Deserialize<Preferences>(File.ReadAllText(file));
                if(saved.Clients!=null&&saved.Clients.Length>0){
                    settings.clientTabs=saved.Clients.Select((c,i)=>new ClientTab{id=i+1,selected=Position(positions,c.Proxy),game=c.Launcher??""}).ToList();
                    settings.activeTab=Math.Max(0,Math.Min(saved.ActiveClient,saved.Clients.Length-1));settings.game=settings.clientTabs[settings.activeTab].game;
                }else if(saved.Slots!=null&&saved.Slots.Length>0&&saved.Slots[0]!=null)settings.game=saved.Slots[0].Launcher??"";
            }
        }catch(Exception){} // An unreadable old file means starting with what could be read.
        return settings;
    }
    static int Position(Dictionary<int,int> positions,int old){int value;return positions.TryGetValue(old,out value)?value:0;}
    internal static void Test(string directory) {
        Directory.CreateDirectory(directory);
        byte[] clear=Encoding.UTF8.GetBytes("{\"Items\":[{\"Host\":\"192.0.2.1\",\"Port\":1080,\"User\":\"only-user\",\"Password\":\"\"},{\"Host\":\"192.0.2.2\",\"Port\":1081,\"User\":\"u\",\"Password\":\"p\"},{\"Host\":\"192.0.2.3\",\"Port\":1082,\"User\":\"\",\"Password\":\"\"}],\"Selected\":[2,-1]}");
        File.WriteAllBytes(Path.Combine(directory,"proxies.dat"),ProtectedData.Protect(clear,Entropy,DataProtectionScope.CurrentUser));
        string file=Path.Combine(directory,"preferences.json");File.WriteAllText(file,"{\"Light\":false,\"Servers\":[],\"Slots\":[{\"Launcher\":\"C:\\\\Oyun\\\\a.exe\",\"Files\":[],\"IP\":\"\"},{}]}");
        var old=Import(directory);if(old.profiles.Count!=2||old.profiles[0].password!="p"||old.selected!=1||old.game!="C:\\Oyun\\a.exe")throw new Exception("1.5 settings were not taken over");
        File.WriteAllText(file,"{\"Slots\":[{},{}],\"Clients\":[{\"Id\":1,\"Proxy\":1,\"Launcher\":\"a.exe\"},{\"Id\":4,\"Proxy\":2,\"Launcher\":\"b.exe\"}],\"ActiveClient\":1}");
        old=Import(directory);ClientTabs.Prepare(old);if(old.clientTabs.Count!=2||old.clientTabs[0].selected!=0||old.clientTabs[1].selected!=1||old.activeTab!=1||old.game!="b.exe"||old.nextTab!=3)throw new Exception("1.6 client tabs were not taken over");
        File.WriteAllText(Path.Combine(directory,"proxies.dat"),"broken");if(Import(directory).profiles.Count!=0)throw new Exception("Unreadable old list");
    }
}
}
