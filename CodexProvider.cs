using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

record Quota(string Bucket,string Label,double Remaining,double? Minutes,DateTimeOffset? Reset,bool Main){
    public double? Marker(DateTimeOffset now){
        if(Minutes!=10080||Reset==null)return null;
        double left=(Reset.Value-now).TotalMinutes;
        return left is >0 and <=10080?100*left/10080:null;
    }
    public string ResetText(DateTimeOffset now){
        if(Reset==null)return "Reset unavailable";
        int m=(int)Math.Ceiling((Reset.Value-now).TotalMinutes);
        return m<=0?"Reset time passed":"Resets in "+(m>=1440?$"{m/1440}d {m%1440/60}h":m>=60?$"{m/60}h {m%60}m":$"{m}m");
    }
    public string Hint(DateTimeOffset now,bool stale){
        string reset=$"{ResetText(now)}  {Reset?.LocalDateTime:MMM d, yyyy HH:mm}";
        if(stale||Marker(now) is not double left)return reset;
        return reset+$"\nTime left {left:F1}% · {Remaining-left:+0.0;-0.0;0} pp"+
            (left<100?$" · {(100-Remaining)/(100-left):F2}× average":"");
    }
}
static partial class Official {
    public static JsonElement Field(this JsonElement obj,string key)=>obj.ValueKind==JsonValueKind.Object&&obj.TryGetProperty(key,out var v)?v:default;
    public static double? Number(JsonElement v)=>v.ValueKind==JsonValueKind.Null?null:
        v.ValueKind==JsonValueKind.Number&&v.TryGetDouble(out double n)&&double.IsFinite(n)?n:throw new FormatException();
    public static AccountLimits Limits(JsonElement response){
        var single=response.GetProperty("rateLimits");
        if(single.ValueKind!=JsonValueKind.Object)throw new FormatException();
        var map=response.Field("rateLimitsByLimitId");
        if(map.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null or JsonValueKind.Undefined))throw new FormatException();
        List<(string Id,JsonElement Value)> buckets=[];
        if(map.ValueKind==JsonValueKind.Object)
            foreach(var item in map.EnumerateObject())buckets.Add((item.Name,item.Value));
        if(buckets.Count==0)buckets.Add((single.Field("limitId").ToString(),single));
        List<Quota> result=[];
        foreach(var (id,bucket) in buckets){
            if(bucket.ValueKind!=JsonValueKind.Object)throw new FormatException();
            foreach(string key in new[]{"primary","secondary"}){
                var window=bucket.Field(key);
                if(window.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)continue;
                double used=Number(window.GetProperty("usedPercent"))??throw new FormatException();
                var mins=Number(window.GetProperty("windowDurationMins"));
                var seconds=Number(window.GetProperty("resetsAt"));
                var label=mins switch{300=>"5h",10080=>"Weekly",null=>key,_=>$"{mins} min"};
                result.Add(new(id,label,Math.Clamp(100-used,0,100),mins,
                    seconds==null?null:DateTimeOffset.FromUnixTimeSeconds((long)seconds),buckets.Count==1||id=="codex"));
            }
        }
        return Account(response,buckets,result.OrderBy(q=>q.Minutes??double.MaxValue).ToList());
    }
}
sealed class Endpoint<T>(Func<JsonElement,T> parse) where T:class {
    public T? Value {get;private set;}
    public DateTime? Updated {get;private set;}
    public string? Error {get;private set;}
    public bool Stale=>Error!=null&&Value!=null;
    public string Status=>(Error==null?Updated==null?"Loading…":"Updated":Stale?"Last known":"Unavailable")+
        (Updated==null?"":$" · {Updated?.ToLocalTime():MMM d HH:mm:ss}")+(Error==null?"":" · "+Error);
    public void Fail(string error)=>Error=error;
    public void Accept(JsonElement result){
        try{Value=parse(result);Updated=DateTime.UtcNow;Error=null;}
        catch(Exception){Fail("Invalid response");}
    }
}
sealed class CodexProvider:IDisposable {
    readonly CancellationTokenSource stop=new();
    readonly CodexCli cli=new();
    public readonly Endpoint<AccountLimits> Limits=new(Official.Limits);
    public readonly Endpoint<Usage> Activity=new(Official.ReadUsage);
    public bool Busy {get;private set;}
    public Quota? Find(string id)=>id switch{
        "codex.5h"=>Limits.Value?.Windows.FirstOrDefault(q=>q.Main&&q.Minutes==300),
        "codex.weekly"=>Limits.Value?.Windows.FirstOrDefault(q=>q.Main&&q.Minutes==10080),
        _=>null
    };
    public async Task Refresh(){
        if(Busy||stop.IsCancellationRequested)return;
        Busy=true;
        try {
            var replies=await Task.Run(()=>cli.Fetch(stop.Token));
            if(replies.TryGetValue(2,out var limits))Limits.Accept(limits);
            else Limits.Fail(cli.Failure);
            if(replies.TryGetValue(3,out var usage))Activity.Accept(usage);
            else Activity.Fail(cli.Failure);
        }finally{Busy=false;}
    }
    public void Dispose(){
        stop.Cancel();
        cli.Dispose();
    }
}

sealed class CodexCli:IDisposable {
    Process? child;
    public string Failure {get;private set;}="";
    static string Find(){
        const string vendor=@"vendor\x86_64-pc-windows-msvc\codex\codex.exe";
        foreach(var raw in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
            var dir=raw.Trim('"');
            if(!Path.IsPathFullyQualified(dir))continue;
            string npm=Path.Combine(dir,"node_modules","@openai");
            foreach(var path in new[]{Path.Combine(dir,"codex.exe"),Path.Combine(npm,"codex",vendor),
                Path.Combine(npm,"codex-win32-x64",vendor),Path.Combine(npm,"codex","node_modules","@openai","codex-win32-x64",vendor)})
                if(File.Exists(path))return path;
        }
        throw new FileNotFoundException();
    }
    async Task Send(object payload,CancellationToken ct){
        await child!.StandardInput.WriteLineAsync(JsonSerializer.Serialize(payload).AsMemory(),ct);
    }
    async Task<(int,JsonElement)> Read(CancellationToken ct){
        while(true){
            var line=await child!.StandardOutput.ReadLineAsync(ct)??throw new EndOfStreamException();
            using var doc=JsonDocument.Parse(line);
            var root=doc.RootElement;
            var id=root.Field("id");
            if(id.ValueKind!=JsonValueKind.Number||!id.TryGetInt32(out int key))continue;
            if(root.TryGetProperty("result",out var result))return (key,result.Clone());
            return (key,default);
        }
    }
    public async Task<Dictionary<int,JsonElement>> Fetch(CancellationToken stop){
        Dictionary<int,JsonElement> replies=[];
        Failure="Request failed · Check CLI sign-in";
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(30000);
        var ct=timeout.Token;
        try{
            if(child==null||child.HasExited){
                Dispose();
                child=Process.Start(new ProcessStartInfo(Find(),"app-server --listen stdio://"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
                    RedirectStandardError=true,StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8
                })??throw new IOException();
                _=child.StandardError.BaseStream.CopyToAsync(Stream.Null,stop);
                await Send(new{id=1,method="initialize",@params=new{
                    clientInfo=new{name="system_performance",title="System Performance",version="1.0"},
                    capabilities=new{experimentalApi=true}}},ct);
                var (id,result)=await Read(ct);
                if(id!=1||result.Field("userAgent").ValueKind!=JsonValueKind.String)throw new FormatException();
                await Send(new{method="initialized"},ct);
            }
            await Send(new{id=2,method="account/rateLimits/read",@params=new{}},ct);
            await Send(new{id=3,method="account/usage/read",@params=new{}},ct);
            HashSet<int> pending=[2,3];
            while(pending.Count>0){
                var (key,reply)=await Read(ct);
                if(pending.Remove(key)&&reply.ValueKind!=JsonValueKind.Undefined)replies.Add(key,reply);
            }
        }catch(Exception ex){
            Failure=ex switch{FileNotFoundException=>"CLI not found",OperationCanceledException=>"Timed out",
                JsonException or FormatException=>"Invalid CLI response",_=>"CLI disconnected"};
            Dispose();
        }
        if(stop.IsCancellationRequested)Dispose();
        return replies;
    }
    public void Dispose(){
        var process=Interlocked.Exchange(ref child,null);
        try{if(process is {HasExited:false})process.Kill();}
        catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        process?.Dispose();
    }
}
