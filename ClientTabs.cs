// Adapted from buraakoztoprak/socksproject native/NeviSocks/ClientTabs.cs (2.0.21) at user request.
using System;
using System.Collections.Generic;
class ClientTab {
    public int Id {get;set;} public int Proxy {get;set;} // Proxy is an index into the encrypted list; -1 when unset.
    public string Launcher {get;set;} public string[] Files {get;set;} public string IP {get;set;}
    internal DateTime LaunchedAt=DateTime.MaxValue;
}
static class ClientTabs {
    public const int Limit=8;
    public static void Prepare(AppPreferences p) {
        p.Clients=p.Clients??new List<ClientTab>();p.Clients.RemoveAll(delegate(ClientTab t){return t==null;});
        // Settings written by earlier versions hold one client in the first slot.
        if(p.Clients.Count==0)p.Clients.Add(new ClientTab{Id=1,Proxy=-1,Launcher=p.Slots[0].Launcher,Files=p.Slots[0].Files,IP=p.Slots[0].IP});
        if(p.Clients.Count>Limit)p.Clients.RemoveRange(Limit,p.Clients.Count-Limit);
        p.ActiveClient=Math.Max(0,Math.Min(p.ActiveClient,p.Clients.Count-1));
        foreach(var tab in p.Clients)p.NextClient=Math.Max(p.NextClient,tab.Id+1);
    }
    public static bool Add(AppPreferences p,int proxies) {
        if(p.Clients.Count>=Limit)return false;var current=p.Clients[p.ActiveClient];
        p.Clients.Add(new ClientTab{Id=p.NextClient++,Proxy=proxies==0?-1:(Math.Max(0,current.Proxy)+1)%proxies,Launcher=current.Launcher,Files=current.Files,IP=current.IP});
        p.ActiveClient=p.Clients.Count-1;return true;
    }
    public static void Close(AppPreferences p,int index) {
        if(p.Clients.Count<2)return;p.Clients.RemoveAt(index);
        if(index<p.ActiveClient)p.ActiveClient--;p.ActiveClient=Math.Min(p.ActiveClient,p.Clients.Count-1);
    }
    // Keeps every client on its own proxy when an entry is deleted from the list.
    public static void ProxyRemoved(AppPreferences p,int index,int remaining) {
        foreach(var tab in p.Clients)if(tab.Proxy>index)tab.Proxy--;else if(tab.Proxy==index)tab.Proxy=Math.Min(index,remaining-1);
    }
}
