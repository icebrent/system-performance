using System;
using System.Linq;
using System.Collections.Generic;

enum Source { Memory, Hardware, Codex }
enum Detail { Memory, Cpu, Gpu, Codex }
enum Plot { Meter, Trend, Badge }
record Reading(double? Value,DateTime? At,string Text,string Tone,string Status);
record Metric(string Id,string Name,string Short,string Unit,Source Source,Detail Detail,Plot Plot,
    Func<Sample,double?> Select,string Format="0"){
    static string QuotaTone(double? value)=>value switch{null=>"muted",>30=>"green",>10=>"warning",_=>"danger"};
    public static Reading ReadQuota(CodexProvider codex,Quota? quota){
        var value=quota?.Remaining;
        var limits=codex.Limits;
        string status=value==null?"Unavailable":value>30?"Healthy":value>10?"Low":"Critical";
        return new(value,limits.Updated,(limits.Stale&&value!=null?"~ ":"")+(value==null?"—":$"{value:0}%"),
            limits.Stale?"muted":QuotaTone(value),status+" · "+limits.Status+"\n"+quota?.Hint(DateTimeOffset.Now,limits.Stale));
    }
    public bool IsQuota=>Source==Source.Codex&&Plot==Plot.Meter;
    public static Reading ReadPlan(CodexProvider codex){
        var limits=codex.Limits;
        var plan=limits.Value?.Plan;
        if(string.IsNullOrEmpty(plan))return new(null,limits.Updated,"—","muted",limits.Status);
        return new(null,limits.Updated,(limits.Stale?"~ ":"")+plan,limits.Stale?"muted":"blue",plan+" · "+limits.Status);
    }
    public Reading Read(Sampling data,CodexProvider codex){
        if(Plot==Plot.Badge)return ReadPlan(codex);
        if(IsQuota)return ReadQuota(codex,codex.Find(Id));
        var sample=data.history.LastOrDefault();
        double? value=sample==null?null:Select(sample);
        DateTime? at=Source==Source.Hardware && sample!=null?data.HardwareAt:sample?.At;
        int level=value is double n && Detail==Detail.Memory?Memory.Level(n,Id=="commit"):0;
        string status=sample==null?"Loading…":value==null?Id=="cpu.temp"?"CPU temperature unavailable · Check Preferences":"Unavailable":
            level switch{1=>"Elevated",2=>"High",3=>"Critical",_=>"Current"};
        return new(value,at,value!=null?value.Value.ToString(Format)+Unit:"—",
            value==null?"muted":level>0?Design.Tone(level):Detail.Accent(),status);
    }
}
static class Catalog {
    public static readonly string[] Categories=["CPU","GPU","Memory","Codex"];
    public static string Label(this Detail detail)=>detail switch{
        Detail.Cpu=>"CPU",Detail.Gpu=>"GPU",_=>detail.ToString()
    };
    public static string Accent(this Detail detail)=>detail switch{
        Detail.Cpu=>"cpu",Detail.Gpu=>"blue",Detail.Memory=>"memory",_=>"green"
    };
    public static string Category(string id)=>All[id].Detail.Label();
    static readonly Metric[] definitions=[
        new("ram","RAM","RAM","%",Source.Memory,Detail.Memory,Plot.Meter,s=>s.Ram),
        new("commit","Committed","Commit","%",Source.Memory,Detail.Memory,Plot.Meter,s=>s.Commit),
        new("cpu.temp","CPU Package","CPU"," °C",Source.Hardware,Detail.Cpu,Plot.Trend,s=>s.CpuTemp,"F1"),
        new("cpu.load","CPU usage","CPU","%",Source.Memory,Detail.Cpu,Plot.Meter,s=>s.CpuLoad),
        new("gpu.temp","GPU temperature","GPU"," °C",Source.Hardware,Detail.Gpu,Plot.Trend,s=>s.GpuTemp,"F1"),
        new("gpu.hot","GPU Hot Spot","Hot"," °C",Source.Hardware,Detail.Gpu,Plot.Trend,s=>s.Hot,"F1"),
        new("gpu.power","GPU power","Power"," W",Source.Hardware,Detail.Gpu,Plot.Trend,s=>s.Power,"F1"),
        new("gpu.load","GPU usage","GPU","%",Source.Hardware,Detail.Gpu,Plot.Meter,s=>s.Load),
        new("vram","VRAM","VRAM","%",Source.Hardware,Detail.Gpu,Plot.Meter,s=>s.Vram),
        new("codex.plan","Codex Plan","Codex Plan","",Source.Codex,Detail.Codex,Plot.Badge,_=>null),
        new("codex.5h","Codex 5h","5h","%",Source.Codex,Detail.Codex,Plot.Meter,_=>null),
        new("codex.weekly","Codex Weekly","Weekly","%",Source.Codex,Detail.Codex,Plot.Meter,_=>null)
    ];
    public static readonly IReadOnlyDictionary<string,Metric> All=definitions.ToDictionary(x=>x.Id);
}
