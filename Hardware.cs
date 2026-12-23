using System;
using System.Linq;
using LibreHardwareMonitor.Hardware;

sealed record HardwareReading(string Cpu, string Gpu, float? Package, float? Core, float? Hot, float? Power, float? Load, float? Used, float? Total, string Error = "");
sealed class Hardware(bool cpuOnly=false) : IDisposable
{
    readonly Computer pc = new() { IsCpuEnabled=true, IsGpuEnabled=!cpuOnly };
    bool opened;
    public HardwareReading Read()
    {
        try {
            if(!opened) { pc.Open(); opened=true; }
            var cpu=pc.Hardware.FirstOrDefault(h=>h.HardwareType==HardwareType.Cpu);
            var gpu=pc.Hardware.FirstOrDefault(h=>h.HardwareType==HardwareType.GpuNvidia);
            string error="";
            IHardware? Refresh(IHardware? item) {
                try { item?.Update(); return item; }
                catch(Exception e) { error=e.GetType().Name; return null; }
            }
            cpu=Refresh(cpu); gpu=Refresh(gpu);
            static float? Value(IHardware? h, SensorType type, params string[] names) =>
                names.Select(n=>h?.Sensors.FirstOrDefault(s=>s.SensorType==type && s.Name==n)?.Value)
                     .FirstOrDefault(v=>v.HasValue && float.IsFinite(v.Value));
            float? Temp(IHardware? h,string n) => Value(h,SensorType.Temperature,n) is >0 and <150 and float t ? t : null;
            return new(cpu?.Name??"CPU",gpu?.Name??"NVIDIA GPU",
                Temp(cpu,"CPU Package"),Temp(gpu,"GPU Core"),Temp(gpu,"GPU Hot Spot"),
                Value(gpu,SensorType.Power,"GPU Package","GPU Power","GPU Core"),
                Value(gpu,SensorType.Load,"GPU Core"),Value(gpu,SensorType.SmallData,"GPU Memory Used"),
                Value(gpu,SensorType.SmallData,"GPU Memory Total"),error);
        } catch(Exception e) {return new("CPU","NVIDIA GPU",null,null,null,null,null,null,null,e.GetType().Name);}
    }
    public string Dump() => string.Join("\n",pc.Hardware.SelectMany(h=>h.Sensors)
        .Where(s=>s.SensorType is SensorType.Temperature or SensorType.Power or SensorType.SmallData or SensorType.Load)
        .Select(s=>$"{s.SensorType} {s.Name} {s.Value}"));
    public void Dispose() {if(opened) pc.Close();}
}
