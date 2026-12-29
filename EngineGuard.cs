using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
// Ties sing-box to this process, so a crashed app cannot leave an orphan engine holding the tunnel.
static class EngineGuard {
    [StructLayout(LayoutKind.Sequential)]struct Basic {public long ProcessTime,JobTime;public uint Flags;public UIntPtr MinSet,MaxSet;public uint Active;public UIntPtr Affinity;public uint Priority,Scheduling;}
    [StructLayout(LayoutKind.Sequential)]struct IO {public ulong A,B,C,D,E,F;}
    [StructLayout(LayoutKind.Sequential)]struct Extended {public Basic Limits;public IO Counters;public UIntPtr ProcessMemory,JobMemory,PeakProcess,PeakJob;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateJobObject(IntPtr security,string name);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetInformationJobObject(IntPtr job,int kind,ref Extended value,int size);
    [DllImport("kernel32.dll",SetLastError=true)]static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
    static IntPtr job,scopeJob; // Deliberately kept open: Windows ends the engine when this handle closes.
    public static bool Attach(Process process) {return Attach(process,ref job,0x2000);} // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
    // The per-client engine starts the games itself; SILENT_BREAKAWAY_OK keeps them out of the job, so they survive it.
    public static bool AttachScope(Process process) {return Attach(process,ref scopeJob,0x3000);}
    static bool Attach(Process process,ref IntPtr job,uint flags) {
        try{
            if(job==IntPtr.Zero){
                IntPtr created=CreateJobObject(IntPtr.Zero,null);if(created==IntPtr.Zero)return false;
                var limits=new Extended();limits.Limits.Flags=flags;
                if(!SetInformationJobObject(created,9,ref limits,Marshal.SizeOf(typeof(Extended))))return false;
                job=created;
            }
            return AssignProcessToJobObject(job,process.Handle);
        }catch(Exception){return false;}
    }
    // Ends leftovers of this exact engine file only; other sing-box installations are untouched.
    public static int EndOrphans(string engine) {
        int ended=0;string expected=Path.GetFullPath(engine);
        foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(engine)))using(process)try{
            if(!String.Equals(process.MainModule.FileName,expected,StringComparison.OrdinalIgnoreCase))continue;
            process.Kill();process.WaitForExit(5000);ended++;
        }catch(Exception){}
        return ended;
    }
}
