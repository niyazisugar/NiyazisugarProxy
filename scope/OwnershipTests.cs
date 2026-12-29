// Adapted from buraakoztoprak/socksproject (2.0.21) at user request.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

internal static class OwnershipTests {
 internal static int Run(){
  string report=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ownership-results.txt");
  Process a=null,b=null,direct=null;
  try{using(var scope=new ProcessSessions(_=>{},_=>{})){
   string exe=Process.GetCurrentProcess().MainModule.FileName;
   var game=new System.Net.IPEndPoint(System.Net.IPAddress.Parse("198.51.100.7"),4000);var web=new System.Net.IPEndPoint(game.Address,443);
   if(!new ProxySession("x",1,"","",game.Address).Uses(web)||new ProxySession("x",1,"","").Uses(web))throw new Exception("Web port rule failed.");
   var first=new ProxySession("192.0.2.1",1080,"a","secret-a");var second=new ProxySession("192.0.2.2",1081,"b","secret-b");
   a=Process.GetProcessById(scope.Launch(exe,first,"--fixture"));b=Process.GetProcessById(scope.Launch(exe,second,"--fixture"));
   direct=Process.Start(new ProcessStartInfo(exe,"--fixture"){UseShellExecute=false});
   var until=DateTime.UtcNow.AddSeconds(8);
   while(DateTime.UtcNow<until&&(scope.Classify((uint)a.Id)==null||scope.Classify((uint)b.Id)==null||scope.Classify((uint)direct.Id)==null))Thread.Sleep(25);
   if(scope.Decide((uint)a.Id,game)!=true||scope.Decide((uint)b.Id,game)!=true||scope.Decide((uint)direct.Id,game)!=false)throw new Exception("Same-path process ownership isolation failed.");
   if(!ReferenceEquals(scope.Session((uint)a.Id),first)||!ReferenceEquals(scope.Session((uint)b.Id),second))throw new Exception("Proxy session assignment changed.");
   int ended=a.Id;a.Kill();a.WaitForExit();until=DateTime.UtcNow.AddSeconds(5);
   while(DateTime.UtcNow<until&&scope.Classify((uint)ended)==true)Thread.Sleep(25);
   bool removed=false;try{scope.Session((uint)ended);}catch(IOException){removed=true;}
   if(!removed||!ReferenceEquals(scope.Session((uint)b.Id),second))throw new Exception("Exit cleanup affected another session.");
   File.WriteAllText(report,"PASS: same EXE/path, two fixed proxy sessions, manually started third process direct, web ports direct except the game server, exit cleanup isolated.");return 0;
  }}catch(Exception ex){File.WriteAllText(report,ex.ToString());return 1;}
  finally{foreach(var p in new[]{a,b,direct})if(p!=null){try{if(!p.HasExited)p.Kill();}catch{}p.Dispose();}}
 }
}
