using System;
using System.Collections.Generic;
using System.Linq;
namespace NeviSocks {
public sealed class ClientTab {
 public int id{get;set;} public int selected{get;set;} public string game{get;set;}
}
internal static class ClientTabs {
 internal static void Prepare(Settings settings){
  if(settings.clientTabs==null)settings.clientTabs=new List<ClientTab>();
  settings.clientTabs=settings.clientTabs.Where(t=>t!=null).ToList();
  if(settings.clientTabs.Count==0)settings.clientTabs.Add(new ClientTab{id=1,selected=settings.selected,game=settings.game??""});
  settings.activeTab=Math.Max(0,Math.Min(settings.activeTab,settings.clientTabs.Count-1));
  settings.nextTab=Math.Max(settings.nextTab,settings.clientTabs.Max(t=>t.id)+1);
 }
 internal static void Add(Settings settings){
  var current=settings.clientTabs[settings.activeTab];
  settings.clientTabs.Add(new ClientTab{id=settings.nextTab++,selected=settings.profiles.Count>0?(Math.Max(0,current.selected)+1)%settings.profiles.Count:0,game=current.game??""});
  settings.activeTab=settings.clientTabs.Count-1;
 }
 internal static void Close(Settings settings,int index){
  if(settings.clientTabs.Count<=1)return;
  settings.clientTabs.RemoveAt(index);
  if(index<settings.activeTab)settings.activeTab--;
  settings.activeTab=Math.Min(settings.activeTab,settings.clientTabs.Count-1);
 }
}
}
