using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

// Audit-only telemetry. No forced collections, no personal data, no normal-runtime polling.
internal static class AuditMemory320Rc3
{
    internal sealed record Sample(double Seconds,long ManagedBytes,long HeapAtLastGcBytes,long FragmentedAtLastGcBytes,long AllocatedBytes,int Gen0,int Gen1,int Gen2);
    internal static Sample Capture(double seconds)
    {
        var info=GC.GetGCMemoryInfo();
        return new(seconds,GC.GetTotalMemory(false),info.HeapSizeBytes,info.FragmentedBytes,GC.GetTotalAllocatedBytes(false),GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2));
    }
    // Full reports are checkpoints, not a per-sample operation. Each sample is also
    // independently persisted in JSONL, so an abrupt exit does not discard the interval.
    internal static bool Checkpoint(int count)=>count>0&&count%12==0;
    internal static void Append(string path,AuditTray307.Sample process,AuditTree320.Sample tree,Sample memory)
    {
        string line=JsonSerializer.Serialize(new{process,tree,memory})+Environment.NewLine;
        // No retry around AppendAllText: a partial write must never be duplicated.
        File.AppendAllText(path,line);
    }
    internal static void Tests()
    {
        if(Checkpoint(0)||Checkpoint(1)||Checkpoint(11)||!Checkpoint(12)||!Checkpoint(180)||Checkpoint(181))throw new Exception("Checkpoint cadence");
        var a=Capture(0);var b=Capture(5);
        if(a.ManagedBytes<0||a.AllocatedBytes<0||b.AllocatedBytes<a.AllocatedBytes||b.Gen0<a.Gen0||b.Gen1<a.Gen1||b.Gen2<a.Gen2)throw new Exception("GC counters");
        var file=Audit301.PathFor("memory-fixture-"+Guid.NewGuid().ToString("N")+".jsonl");
        try{
            var p=new AuditTray307.Sample(0,null,100,50,1,1,0);
            var t=new AuditTree320.Sample(0,1,0,0,0,0,null,100,50);
            Append(file,p,t,a);Append(file,p with{Seconds=5},t with{Seconds=5},b);
            var lines=File.ReadAllLines(file);if(lines.Length!=2)throw new Exception("Independent sample journal");
            using var doc=JsonDocument.Parse(lines[1]);if(doc.RootElement.GetProperty("memory").GetProperty("Seconds").GetDouble()!=5)throw new Exception("Sample journal timestamp");
        }finally{File.Delete(file);}
    }
}
