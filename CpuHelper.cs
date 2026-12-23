using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using LibreHardwareMonitor.Hardware;
using System.Linq;

sealed class CpuHelper : IDisposable {
    readonly CancellationTokenSource stop=new();
    public volatile string Status="";
    public volatile bool Active;
    float temp;
    long updated;
    public float? Value=>Environment.TickCount64-Interlocked.Read(ref updated)<6000 && temp>0 ? temp : null;
    public async Task Start(){
        if(Active)return;
        Active=true;
        Status="Connecting…";
        try{
            var id=Guid.NewGuid();
            using var pipe=new NamedPipeServerStream("SystemPerformance-"+id,PipeDirection.In,1,
                PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            using var child=await Task.Run(()=>Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--cpu "+id){
                UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden}));
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            deadline.CancelAfter(15000);
            await pipe.WaitForConnectionAsync(deadline.Token);
            using var input=new StreamReader(pipe);
            while(!stop.IsCancellationRequested){
                deadline.CancelAfter(10000);
                var line=await input.ReadLineAsync(deadline.Token);
                if(line==null)break;
                if(float.TryParse(line,CultureInfo.InvariantCulture,out float n) && n>0 && n<150){
                    temp=n;Interlocked.Exchange(ref updated,Environment.TickCount64);Status="";
                }else{temp=0;Status="Check the PawnIO driver";}
            }
        }catch(System.ComponentModel.Win32Exception){Status="Access denied · Try again";}
        catch(Exception){Status="Disconnected · Try again";}
        finally{temp=0;Active=false;}
    }
    public static void Run(Guid id){
        using var pipe=new NamedPipeClientStream(".","SystemPerformance-"+id,PipeDirection.Out,
            PipeOptions.None,System.Security.Principal.TokenImpersonationLevel.Identification);
        pipe.Connect(8000);
        using var output=new StreamWriter(pipe){AutoFlush=true};
        using var cpu=new Hardware(true);
        while(pipe.IsConnected){
            var reading=cpu.Read();
            output.WriteLine(reading.Package?.ToString(CultureInfo.InvariantCulture)??"-");
            if(reading.Package==null)break;
            Thread.Sleep(2000);
        }
    }
    public void Dispose()=>stop.Cancel();
}
