// Adapted from buraakoztoprak/socksproject tests/MultiProxyFixture.cs at user request.
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading;
class MultiProxyFixture {
 static int Main(string[] args){
  try{
   if(args[0]=="--child"){
    using(var child=Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"\""+args[1]+"\" "+args[2]+" "+args[3]){UseShellExecute=false})){File.WriteAllText(args[1]+".pid",child.Id.ToString());child.WaitForExit();return child.ExitCode;}
   }
   string prefix=args[0],destination=args[1];int port=Int32.Parse(args[2]);
   for(int round=0;round<2;round++){
    if(round==1){var until=DateTime.UtcNow.AddSeconds(30);while(!File.Exists(prefix+".go")&&DateTime.UtcNow<until)Thread.Sleep(25);if(!File.Exists(prefix+".go"))throw new Exception("Reconnect gate timed out");}
    using(var client=new TcpClient()){
     var connected=client.ConnectAsync(destination,port);if(!connected.Wait(15000))throw new Exception("Connect timed out");client.ReceiveTimeout=15000;
     int marker=client.GetStream().ReadByte();if(marker<0)throw new Exception("EOF");File.WriteAllText(prefix+"."+round,((char)marker).ToString());
    }
   }
   File.WriteAllText(prefix+".ready","done");Thread.Sleep(20000);return 0;
  }catch(Exception ex){File.WriteAllText(args[0]+".error",ex.ToString());return 1;}
 }
}
