using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.ComponentModel;

record Memory(double Ram, double Free, double Commit, double Limit, double? Cpu)
{
    public double Used=>Ram-Free;
    public double RamPct=>100*Used/Ram;
    public double CommitPct=>100*Commit/Limit;
    public static int Level(double pct,bool commit)=>commit
        ? pct>=98?3:pct>=95?2:pct>=85?1:0
        : pct>=95?3:pct>=90?2:pct>=75?1:0;
}
record Proc(string Name,long Id,long Ram,long Commit);
record Group(string Name,long Bytes,Proc[] Items);
sealed class Metrics
{
    [StructLayout(LayoutKind.Sequential)]
    struct Performance {
        public uint Size;
        public ulong Commit, Limit, Peak, Physical, Available, Cache, Kernel, Paged, NonPaged, Page;
        public uint Handles, Processes, Threads;
    }
    [DllImport("psapi.dll",SetLastError=true)] static extern bool GetPerformanceInfo(out Performance p,int size);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int kind,IntPtr buffer,int length,out int needed);
    long lastIdle,lastTotal;
    public string PageFile {get; private set;}="Loading…";
    public void ReadPages(){
        const int size=65536;
        var buf=Marshal.AllocHGlobal(size);
        try{
            PageFile="Page file unavailable";
            if(NtQuerySystemInformation(18,buf,size,out int used)!=0 || used>size)return;
            long capacity=0, current=0;
            for(int i=0;i+32<=used;){
                capacity+=(uint)Marshal.ReadInt32(buf,i+4);
                current+=(uint)Marshal.ReadInt32(buf,i+8);
                int next=Marshal.ReadInt32(buf,i);
                if(next==0)break;
                if(next<32 || next>used-i)return;
                i+=next;
            }
            double mb=Environment.SystemPageSize/1048576d;
            PageFile=capacity==0?"No page file configured":$"Page file usage {current*mb:N0} / {capacity*mb:N0} MiB";
        }finally{Marshal.FreeHGlobal(buf);}
    }
    public Memory Read() {
        if(!GetPerformanceInfo(out var p,Marshal.SizeOf<Performance>()) || p.Physical==0 || p.Limit==0)
            throw new Win32Exception();
        double? cpu=null;
        if(GetSystemTimes(out long idle,out long kernel,out long user)){
            long total=kernel+user;
            if(lastTotal>0 && total>lastTotal) cpu=Math.Clamp(100d*(1-(double)(idle-lastIdle)/(total-lastTotal)),0,100);
            (lastTotal,lastIdle)=(total,idle);
        }
        double gb=p.Page/1073741824d;
        return new(p.Physical*gb,p.Available*gb,p.Commit*gb,p.Limit*gb,cpu);
    }
    // SYSTEM_PROCESS_INFORMATION, Windows x64. Private resident pages and private bytes
    // are distinct fields. Validate variable-length records before decoding names.
    public static List<Proc> Processes(){
        for(int size=1<<20;size<=64<<20;){
            IntPtr buf=Marshal.AllocHGlobal(size);
            try{
                int rc=NtQuerySystemInformation(5,buf,size,out var used);
                if(rc==unchecked((int)0xc0000004)){size=Math.Max(size*2,used+65536);continue;}
                if(rc!=0 || used>size) throw new InvalidOperationException($"NTSTATUS {rc:X}");
                List<Proc> result=[];
                for(int offset=0;offset+208<=used;){
                    var p=buf+offset;
                    int next=Marshal.ReadInt32(p);
                    int len=(ushort)Marshal.ReadInt16(p,56);
                    var ptr=Marshal.ReadIntPtr(p,64);
                    if(len>0 && ptr>=buf && ptr<=buf+used-len) {
                        var name=Marshal.PtrToStringUni(ptr,len/2)!;
                        if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) name=name[..^4];
                        result.Add(new(name,Marshal.ReadInt64(p,80),Math.Max(0,Marshal.ReadInt64(p,8)),Math.Max(0,Marshal.ReadInt64(p,200))));
                    }
                    if(next==0) break;
                    if(next<208 || next>used-offset) throw new InvalidOperationException("Process layout");
                    offset+=next;
                }
                return result;
            }finally{Marshal.FreeHGlobal(buf);}
        }
        throw new InvalidOperationException("Process snapshot too large");
    }
    public static Group[] Rank(IEnumerable<Proc> items,bool commit){
        long Value(Proc x)=>commit?x.Commit:x.Ram;
        return items.GroupBy(p=>p.Name,StringComparer.OrdinalIgnoreCase)
            .Select(g=>new Group(g.Key,g.Sum(Value),g.OrderByDescending(Value).ToArray()))
            .Where(g=>g.Bytes>0).OrderByDescending(g=>g.Bytes).ToArray();
    }
}
