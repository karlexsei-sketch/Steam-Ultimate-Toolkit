using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
namespace SteamCardProfitScanner;

// Short, isolated tray baseline. No thresholds or extrapolation to an authorized, loaded account.
internal static class AuditTray307
{
    internal const int DurationSeconds=120, IntervalSeconds=5, ExpectedSamples=DurationSeconds/IntervalSeconds+1;
    internal sealed record Sample(double Seconds,double? CpuPercent,long WorkingSetBytes,long PrivateBytes,int Threads,int Handles,double CpuSeconds);
    internal sealed record Summary(double ElapsedSeconds,double CpuSeconds,double AverageCpuPercent,double PeakCpuPercent,long PeakWorkingSetBytes);
    internal static Summary? Summarize(IReadOnlyList<Sample> samples,int start,int end,int processors)
    {
        if(start<0||end<=start||end>=samples.Count||processors<=0)return null;
        var a=samples[start];var b=samples[end];var elapsed=b.Seconds-a.Seconds;var cpu=b.CpuSeconds-a.CpuSeconds;
        if(elapsed<=0||cpu<0)return null;
        var range=samples.Skip(start+1).Take(end-start).ToArray();
        return new(elapsed,cpu,cpu/elapsed/processors*100,range.Max(x=>x.CpuPercent??0),samples.Skip(start).Take(end-start+1).Max(x=>x.WorkingSetBytes));
    }
    internal static void Tests()
    {
        var rows=new[]{new Sample(0,null,100,50,1,1,0),new Sample(5,2,110,50,1,1,0.4),new Sample(15,1,105,50,1,1,0.8)};
        var summary=Summarize(rows,0,2,4)??throw new Exception("Missing CPU summary");
        if(Math.Abs(summary.AverageCpuPercent-100*0.8/15/4)>0.000001||summary.PeakCpuPercent!=2||summary.PeakWorkingSetBytes!=110||Summarize(rows,0,3,4)!=null||Summarize(rows,0,2,0)!=null)throw new Exception("Weighted CPU summary");
    }
    internal static void Run(bool soak=false)
    {
        int seconds=soak?900:DurationSeconds;int expected=seconds/IntervalSeconds+1;
        var lifecycle=new AuditLifecycle320Rc2(Audit301.PathFor(soak?"tray-soak-lifecycle.jsonl":"tray-smoke-lifecycle.jsonl"));
        bool finished=false;
        var rows=new List<Sample>(expected);var tree=new List<AuditTree320.Sample>(expected);var memory=new List<AuditMemory320Rc3.Sample>(expected);
        string stem=soak?"tray-soak":"tray-smoke";string journal=Audit301.PathFor(stem+"-samples.jsonl"),progress=Audit301.PathFor(stem+"-progress.json");AuditTree320.ProcessRow[]? previousTree=null;double previousTreeAt=0;
        void Save(bool pass,bool completed,string? error=null){var path=Audit301.PathFor(soak?"tray-soak.json":"tray-smoke.json");AuditLifecycle320Rc2.Publish(path,JsonSerializer.Serialize(new{pass,completed,error,release=typeof(Program).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().Single().InformationalVersion.Split('+')[0],firstFailure=lifecycle.FirstFailure,version=Stability130.Version154,expectedSeconds=seconds,expectedSamples=expected,logicalProcessors=Environment.ProcessorCount,first30Seconds=Summarize(rows,0,6,Environment.ProcessorCount),remaining90Seconds=Summarize(rows,6,24,Environment.ProcessorCount),overall=Summarize(rows,0,rows.Count-1,Environment.ProcessorCount),privateDeltaBytes=rows.Count>1?rows[^1].PrivateBytes-rows[0].PrivateBytes:(long?)null,peakPrivateBytes=rows.Count>0?rows.Max(x=>x.PrivateBytes):(long?)null,scope="Isolated empty profile; original main process samples retained; separate observed process-tree samples (CPU lower bound; exited/inaccessible children may be missed).",samples=rows.ToArray(),treeSamples=tree.ToArray(),memorySamples=memory.ToArray(),managedDeltaBytes=memory.Count>1?memory[^1].ManagedBytes-memory[0].ManagedBytes:(long?)null,allocatedDeltaBytes=memory.Count>1?memory[^1].AllocatedBytes-memory[0].AllocatedBytes:(long?)null,treeObservedAverageCpuPercent=AuditTree320.Average(tree),treeObservedPeakCpuPercent=tree.Count>1?tree.Max(x=>x.ObservedCpuPercent):(double?)null,treePrivateDeltaBytes=tree.Count>1?tree[^1].PrivateBytes-tree[0].PrivateBytes:(long?)null,treePeakPrivateBytes=tree.Count>0?tree.Max(x=>x.PrivateBytes):(long?)null,treePeakWorkingSetBytes=tree.Count>0?tree.Max(x=>x.WorkingSetBytes):(long?)null,treePeakProcessCount=tree.Count>0?tree.Max(x=>x.ProcessCount):0,treePeakWebViewCount=tree.Count>0?tree.Max(x=>x.WebViewCount):0,treeUnreadableTotal=tree.Sum(x=>x.Unreadable),treeArrivals=tree.Sum(x=>x.Arrived),treeDepartures=tree.Sum(x=>x.Departed)},new JsonSerializerOptions{WriteIndented=true}));}
        void SaveFailure(){try{Save(false,false,lifecycle.IncompleteReason());}catch(Exception e){lifecycle.Note("failure-marker-write",e,true);}}
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>lifecycle.Note("domain-unhandled",e.ExceptionObject as Exception,true);
        try{
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("Theme.xaml",UriKind.Relative)});Localize130.Install();Theme110.Apply(Theme110.Current);
            lifecycle.Note("application-created");
            app.DispatcherUnhandledException+=(_,e)=>{lifecycle.Note("dispatcher",e.Exception,true);Environment.ExitCode=1;e.Handled=true;try{SaveFailure();}finally{app.Shutdown(1);}};
            app.SessionEnding+=(_,e)=>lifecycle.Note("windows-session-ending-"+e.ReasonSessionEnding,null,!finished);
            app.Exit+=(_,e)=>lifecycle.Note("application-exit-"+e.ApplicationExitCode,null,!finished);
            var w=new MainWindow();bool started=false;
            w.Closing+=(_,e)=>lifecycle.Note(e.Cancel?"window-close-cancelled":"window-closing",null,!e.Cancel&&!finished);
            w.Closed+=(_,_)=>lifecycle.Note("window-closed",null,!finished);
            Save(false,false);
            w.ContentRendered+=async(_,_)=>{if(started)return;started=true;try{
                lifecycle.Note("content-rendered");w.AuditHide307();lifecycle.Note("hidden-to-tray");using var process=Process.GetCurrentProcess();var clock=Stopwatch.StartNew();process.Refresh();var lastCpu=process.TotalProcessorTime;double last=0;
                for(int i=0;i<expected;i++){
                    if(i>0)await Task.Delay(TimeSpan.FromSeconds(IntervalSeconds));if(w.IsVisible)throw new InvalidOperationException("Tray restored during sample");process.Refresh();double now=clock.Elapsed.TotalSeconds;var cpu=process.TotalProcessorTime;double? pct=i==0?null:Math.Max(0,(cpu-lastCpu).TotalSeconds/Math.Max(.001,now-last)/Environment.ProcessorCount*100);
                    rows.Add(new(now,pct,process.WorkingSet64,process.PrivateMemorySize64,process.Threads.Count,process.HandleCount,cpu.TotalSeconds));last=now;lastCpu=cpu;
                    var snapshot=AuditTree320.Capture(process.Id);double treeAt=clock.Elapsed.TotalSeconds;
                    tree.Add(AuditTree320.Measure(treeAt,snapshot.Rows,snapshot.Unreadable,previousTreeAt,previousTree,Environment.ProcessorCount));previousTree=snapshot.Rows;previousTreeAt=treeAt;
                    memory.Add(AuditMemory320Rc3.Capture(now));
                    AuditMemory320Rc3.Append(journal,rows[^1],tree[^1],memory[^1]);
                    AuditLifecycle320Rc2.Publish(progress,JsonSerializer.Serialize(new{count=rows.Count,seconds=now}));
                    if(AuditMemory320Rc3.Checkpoint(rows.Count))Save(false,false);
                }
                w.AuditRestore307();finished=true;lifecycle.Note("restored-and-completed");Save(true,true);
            }catch(Exception e){Environment.ExitCode=1;lifecycle.Note("sampling",e,true);SaveFailure();}finally{
                    try{w.CloseAudit301();}catch(Exception e){Environment.ExitCode=1;lifecycle.Note("cleanup",e,true);SaveFailure();}
                    finally{app.Shutdown(Environment.ExitCode);}
                }};
            app.Run(w);if(!finished||lifecycle.FirstFailure!=null||rows.Count!=expected||tree.Count!=expected||memory.Count!=expected){Environment.ExitCode=1;SaveFailure();}
        }catch(Exception e){Environment.ExitCode=1;lifecycle.Note("startup-or-run",e,true);SaveFailure();}
    }
}
public sealed partial class MainWindow
{
    internal void AuditHide307(){if(!Audit301.Active)throw new InvalidOperationException("Audit only");HideToTray();if(IsVisible||cooldownTimer157?.IsEnabled==true)throw new InvalidOperationException("Tray hide or cooldown timer stop failed");}
    internal void AuditRestore307(){RestoreWindow();if(!IsVisible||cooldownTimer157?.IsEnabled!=true)throw new InvalidOperationException("Tray restore or cooldown timer restart failed");}
}
