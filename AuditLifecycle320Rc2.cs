using System.Diagnostics;
using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

// Bounded audit-only lifecycle evidence. Never records messages, paths, cookies or account data.
internal sealed class AuditLifecycle320Rc2
{
    readonly string path;
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly object gate=new();
    int count;
    internal string? FirstFailure {get;private set;}
    internal AuditLifecycle320Rc2(string path)=>this.path=path;
    internal void Note(string stage,Exception? error=null,bool failure=false)
    {
        lock(gate){
            if(failure)FirstFailure??=stage+(error==null?"":": "+error.GetType().Name);
            if(count>=128)return;
            try{
                var frames=error==null?Array.Empty<string>():new StackTrace(error,false).GetFrames()?.Take(30).Select(f=>f.GetMethod()?.DeclaringType?.FullName+"."+f.GetMethod()?.Name).ToArray()??Array.Empty<string>();
                File.AppendAllText(path,JsonSerializer.Serialize(new{utc=DateTimeOffset.UtcNow,seconds=clock.Elapsed.TotalSeconds,stage,exceptionType=error?.GetType().FullName,hresult=error?.HResult,frames,failure})+Environment.NewLine);count++;
            }catch{} // Diagnostic failure must not hide original failure.
        }
    }
    // Windows readers/antivirus can briefly deny atomic rename. Retry only sharing/lock violations.
    internal static void RetrySharing(Action action,Action<int>? delay=null)
    {
        for(int attempt=0;;attempt++){
            try{action();return;}
            catch(IOException e)when(attempt<4&&((e.HResult&0xffff) is 32 or 33)){(delay??(ms=>Thread.Sleep(ms)))(20*(attempt+1));}
        }
    }
    internal static void Publish(string path,string json)
    {
        string temp=path+".tmp";
        RetrySharing(()=>File.WriteAllText(temp,json));
        RetrySharing(()=>File.Move(temp,path,true));
    }
    internal string IncompleteReason()=>FirstFailure??"Premature exit";
    internal static void Tests(){
        int attempts=0;RetrySharing(()=>{if(++attempts<3)throw new IOException("fixture",unchecked((int)0x80070020));},_=>{});if(attempts!=3)throw new Exception("Sharing retry");
        attempts=0;try{RetrySharing(()=>{attempts++;throw new IOException("fixture",unchecked((int)0x80070020));},_=>{});throw new Exception("Persistent error swallowed");}catch(IOException){if(attempts!=5)throw new Exception("Retry bound");}
        attempts=0;try{RetrySharing(()=>{attempts++;throw new IOException("fixture",unchecked((int)0x80070070));},_=>{});throw new Exception("Disk full swallowed");}catch(IOException){if(attempts!=1)throw new Exception("Unrelated I/O retried");}
        var path=Audit301.PathFor("lifecycle-fixture-"+Guid.NewGuid().ToString("N")+".jsonl");
        try{var trace=new AuditLifecycle320Rc2(path);if(trace.IncompleteReason()!="Premature exit")throw new Exception("Default exit reason");
            trace.Note("sample",new InvalidOperationException("SECRET_FIXTURE"),true);trace.Note("later",new IOException("SECRET_FIXTURE"),true);
            if(trace.IncompleteReason()!="sample: InvalidOperationException")throw new Exception("First failure overwritten");
            for(int i=0;i<150;i++)trace.Note("event");var lines=File.ReadAllLines(path);
            if(lines.Length!=128||lines.Any(l=>l.Contains("SECRET_FIXTURE")))throw new Exception("Bounded redacted trace");
            foreach(var line in lines){using var doc=JsonDocument.Parse(line);if(!doc.RootElement.TryGetProperty("stage",out _))throw new Exception("Missing lifecycle stage");}
        }finally{File.Delete(path);}
    }
}
