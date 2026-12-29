// Adapted from buraakoztoprak/socksproject (2.0.21) at user request.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class SuspendedLaunch {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup { public int cb;public string reserved,desktop,title;public int x,y,xs,ys,xc,yc,fill,flags;public short show,reserved2;public IntPtr data,input,output,error; }
 [StructLayout(LayoutKind.Sequential)] struct Info {public IntPtr process,thread;public int pid,tid;}
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string app,StringBuilder command,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr env,string directory,ref Startup startup,out Info info);
 [DllImport("kernel32.dll",SetLastError=true)] static extern uint ResumeThread(IntPtr thread);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint code);
 internal static int Start(string path,Action<int> register,string arguments=""){
  path=Path.GetFullPath(path);var startup=new Startup{cb=Marshal.SizeOf(typeof(Startup))};Info info;
  if(!CreateProcess(path,new StringBuilder("\""+path+"\" "+arguments),IntPtr.Zero,IntPtr.Zero,false,4,IntPtr.Zero,Path.GetDirectoryName(path),ref startup,out info))throw new Win32Exception();
  try{register(info.pid);if(ResumeThread(info.thread)==UInt32.MaxValue)throw new Win32Exception();return info.pid;}
  catch{TerminateProcess(info.process,1);throw;}
  finally{CloseHandle(info.thread);CloseHandle(info.process);}
 }
}
