using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;

sealed class Sampling : IDisposable {
    bool busy,closed;
    public DateTime HardwareAt;
    public readonly Metrics metrics=new();
    public readonly Hardware device=new();
    public readonly CpuHelper helper=new();
    public readonly List<Sample> history=[];
    public int tick;
    public Memory? mem;
    public HardwareReading? hw;
    public List<Proc> tasks=[];
    public double peakRam,peakCommit;
    public void Dispose(){
        closed=true;
        helper.Dispose();
        if(!busy)device.Dispose();
    }
    public async Task Refresh(){
        if(busy||closed)return;
        busy=true;
        try {
            var instant=DateTime.UtcNow;
            bool refresh=history.Count==0 || (instant-history[^1].At).TotalSeconds>3;
            var reading=await Task.Run(()=>{
                Memory? m=null;
                try{m=metrics.Read();}catch(Win32Exception){}
                var h=tick%2==0||refresh?device.Read():hw;
                List<Proc> apps=tasks;
                if(tick%3==0||refresh){
                    metrics.ReadPages();
                    try{apps=Metrics.Processes();}catch{apps=[];}
                }
                return (m,h,apps);
            });
            if(closed){device.Dispose();return;}
            (mem,hw,tasks)=reading;
            if(tick%2==0||refresh)HardwareAt=DateTime.UtcNow;
            tick++;
            if(mem is {} m){
                peakRam=Math.Max(peakRam,m.RamPct);peakCommit=Math.Max(peakCommit,m.CommitPct);
            }
            var now=DateTime.UtcNow;
            history.RemoveAll(s=>(now-s.At).TotalSeconds>300 || now<s.At);
            history.Add(new(now,mem?.RamPct,hw?.Package??helper.Value,hw?.Core,mem?.Cpu,hw?.Power,hw?.Hot,hw?.Load,mem?.CommitPct,hw?.Total>0?100d*hw.Used/hw.Total:null));
            if(history.Count>320)history.RemoveAt(0);

        }finally{busy=false;}
    }
}
