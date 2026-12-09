using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

// Bounded retry for Windows ERROR_SHARING_VIOLATION / ERROR_LOCK_VIOLATION only.
// Never retry permission errors, malformed data, or a non-idempotent financial operation.
internal static class LedgerFiles311
{
    static readonly int[] Delays={25,50,100,200,400};
    internal static bool IsSharing(IOException ex)=>ex.HResult==unchecked((int)0x80070020)||ex.HResult==unchecked((int)0x80070021);
    // Win32 can map a denied replacement of an open destination to ERROR_ACCESS_DENIED.
    // Recognize it only as an expected refusal in negative tests, never as a retryable error.
    internal static bool IsDenied(Exception ex)=>ex is IOException io&&IsSharing(io)||
        (ex is IOException or UnauthorizedAccessException)&&ex.HResult==unchecked((int)0x80070005);
    internal static T Retry<T>(Func<T> operation,Action<int>? wait=null)
    {
        for(int i=0;;i++){
            try{return operation();}
            catch(IOException ex) when(IsSharing(ex)&&i<Delays.Length){if(wait==null)Thread.Sleep(Delays[i]);else wait(Delays[i]);}
        }
    }
    internal static void Retry(Action operation)=>Retry(()=>{operation();return true;});
    internal static FileStream OpenRead(string path)=>Retry(()=>new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete));
    internal static void WriteAtomic(string path,byte[] bytes)=>WriteAtomicCore(path,bytes,(source,destination)=>File.Move(source,destination,true));
    // The replace action is injectable only for deterministic failure regression tests.
    internal static void WriteAtomicCore(string path,byte[] bytes,Action<string,string> replace)
    {
        if(bytes.LongLength>LedgerSync170.MaxBytes)throw new InvalidDataException("JSON превышает 32 МиБ.");
        path=Path.GetFullPath(path);string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        string stage="directory";bool created=false;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            stage="create-temp";
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                created=true;stage="write-temp";stream.Write(bytes);stage="flush-temp";stream.Flush(true);
            }
            stage="replace";Retry(()=>replace(temp,path)); // stream closed before rename; never delete original first
        }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){ex.Data["LedgerStage"]=stage;throw;}
        finally{
            if(created){try{Retry(()=>File.Delete(temp));}catch(IOException ex){System.Diagnostics.Trace.TraceWarning("Ledger temp cleanup: "+ex.GetType().Name);}catch(UnauthorizedAccessException){System.Diagnostics.Trace.TraceWarning("Ledger temp cleanup denied");}}
        }
    }
    internal static void PreserveBackup312(string backupPath,byte[] nextBackup)
    {
        // Do not silently destroy the previous recovery point if the subsequent active commit fails.
        byte[] old;
        try{old=LedgerRecovery309.ReadBounded(backupPath);}catch(FileNotFoundException){return;}catch(DirectoryNotFoundException){return;}
        if(old.AsSpan().SequenceEqual(nextBackup))return;
        string archive=backupPath+".previous-"+Guid.NewGuid().ToString("N")+".json";
        WriteAtomic(archive,old);
        if(!LedgerRecovery309.ReadBounded(archive).AsSpan().SequenceEqual(old))throw new IOException("Не удалось подтвердить сохранение предыдущей копии журнала.");
    }
    internal static void WriteJson<T>(string path,T value)=>WriteAtomic(path,JsonSerializer.SerializeToUtf8Bytes(value));
    static readonly object Gate=new();
    internal static void Commit(string path,string account,LedgerEntry[] expected,LedgerEntry[] target,string? backupPath=null)
    {
        lock(Gate){
            using var lease=LedgerLease313.Acquire(path);
            if(!LedgerSync170.ReadStrict(path).SequenceEqual(expected))throw new InvalidOperationException("Журнал изменился. Повторите операцию.");
            if(account=="guest"&&backupPath==null){
                var now=DateTimeOffset.UtcNow;
                foreach(var entry in expected.Concat(target))LedgerSync170.Validate(entry,now);
                if(expected.Length>100000||target.Length>100000||expected.Select(e=>e.Id).Distinct().Count()!=expected.Length||target.Select(e=>e.Id).Distinct().Count()!=target.Length)throw new InvalidDataException("Некорректный локальный журнал.");
            }else LedgerRecovery309.Prepare(account,expected,new LedgerImport10(account,target),DateTimeOffset.UtcNow);
            var next=JsonSerializer.SerializeToUtf8Bytes(target);
            if(next.LongLength>LedgerSync170.MaxBytes)throw new InvalidDataException("Журнал превышает 32 МиБ.");
            // Backup must be readable by the same bounded reader before changing active data.
            if(backupPath!=null){
                Ledger314.RequireSeparateBackup(path,backupPath);
                if(string.Equals(Path.GetFullPath(path),Path.GetFullPath(backupPath),OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal))throw new InvalidDataException("Путь резервной копии совпадает с журналом.");
                var backupBytes=JsonSerializer.SerializeToUtf8Bytes(new LedgerImport10(account,expected));
                if(backupBytes.LongLength>LedgerSync170.MaxBytes)throw new InvalidDataException("Копия превышает 32 МиБ.");
                PreserveBackup312(backupPath,backupBytes);
                WriteAtomic(backupPath,backupBytes);
                if(!LedgerRecovery309.ReadBounded(backupPath).AsSpan().SequenceEqual(backupBytes))throw new IOException("Не удалось подтвердить запись новой резервной копии.");
            }
            LedgerLease313.RequireUnchanged(path,expected);
            WriteAtomic(path,next);
        }
    }
    internal static void Tests()
    {
        string stage="retry schedule";
        try{TestsCore(value=>stage=value);}catch(Exception ex){ex.Data["LedgerTestStage"]=stage;throw;}
    }
    static void TestsCore(Action<string> stage)
    {
        int attempts=0;var waits=new List<int>();
        var result=Retry(()=>{if(++attempts<3)throw new IOException("fixture",unchecked((int)0x80070020));return 7;},waits.Add);
        if(result!=7||attempts!=3||!waits.SequenceEqual(new[]{25,50}))throw new Exception("Sharing retry schedule");
        attempts=0;bool exhausted=false;try{Retry<int>(()=>{attempts++;throw new IOException("fixture",unchecked((int)0x80070021));},_=>{});}catch(IOException){exhausted=true;}
        if(!exhausted||attempts!=6)throw new Exception("Sharing retry bound");
        attempts=0;try{Retry<int>(()=>{attempts++;throw new IOException("fixture",unchecked((int)0x80070005));},_=>{});}catch(IOException){}if(attempts!=1)throw new Exception("Non-sharing error retried");
        stage("create fixture directory");string root=Path.Combine(Path.GetTempPath(),"scps-ledger311-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            const string account="76561198000000000";var a=new LedgerEntry(Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(-1),753,"Card","USD","Покупка",1m,"");var b=a with{Id=Guid.NewGuid()};
            stage("initial write");string path=Path.Combine(root,"ledger.json"),backup=Path.Combine(root,"backup.json");WriteJson(path,new[]{a});
            stage("commit and backup");Commit(path,account,new[]{a},new[]{a,b},backup);
            if(!LedgerSync170.ReadStrict(path).SequenceEqual(new[]{a,b})||JsonSerializer.Deserialize<LedgerImport10>(LedgerRecovery309.JsonBytes(backup))?.Entries.Single()!=a)throw new Exception("Commit and backup");
            stage("stale commit");bool stale=false;try{Commit(path,account,new[]{a},new[]{b},backup);}catch(InvalidOperationException){stale=true;}if(!stale||LedgerSync170.ReadStrict(path).Length!=2)throw new Exception("Stale commit");
            if(OperatingSystem.IsWindows()){
                stage("locked destination replacement");bool blocked=false;using(var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){try{WriteJson(path,new[]{b});}catch(Exception ex) when(IsDenied(ex)&&Equals(ex.Data["LedgerStage"],"replace")){blocked=true;}}
                if(!blocked||!LedgerSync170.ReadStrict(path).SequenceEqual(new[]{a,b}))throw new Exception("Locked destination was changed");
                stage("locked source read");blocked=false;using(var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.None)){try{LedgerRecovery309.ReadBounded(path);}catch(IOException ex) when(IsSharing(ex)){blocked=true;}}
                if(!blocked||LedgerSync170.ReadStrict(path).Length!=2)throw new Exception("Locked read recovery");
            }
            stage("failed backup");string impossible=Path.Combine(root,"directory-backup");Directory.CreateDirectory(impossible);
            bool backupFailed=false;try{Commit(path,account,new[]{a,b},new[]{a},impossible);}catch(IOException){backupFailed=true;}catch(UnauthorizedAccessException){backupFailed=true;}
            if(!backupFailed||LedgerSync170.ReadStrict(path).Length!=2)throw new Exception("Failed backup changed ledger");
            stage("restore and cleanup");Commit(path,account,new[]{a,b},new[]{a});if(!LedgerSync170.ReadStrict(path).SequenceEqual(new[]{a})||Directory.GetFiles(root,"*.tmp").Length!=0)throw new Exception("Recovery or cleanup");
            stage("guest commit");Commit(Path.Combine(root,"guest.json"),"guest",Array.Empty<LedgerEntry>(),new[]{a});
            if(LedgerSync170.ReadStrict(Path.Combine(root,"guest.json")).Single()!=a)throw new Exception("Guest ledger compatibility");
            stage("CSV snapshot");string csv="SteamId;Id;At;AppId;Game;Currency;Kind;Amount;Note\n"+account+";"+a.Id.ToString("D")+";"+a.At.ToString("O")+";753;Card;USD;Покупка;1;\n";
            var packet=LedgerSync170.ParseSnapshot(".csv",System.Text.Encoding.UTF8.GetBytes(csv),account);
            if(packet.Entries.Single()!=a)throw new Exception("CSV bounded snapshot");
            stage("duplicate commit");bool bad=false;try{Commit(path,account,new[]{a},new[]{a,a});}catch(InvalidDataException){bad=true;}if(!bad||LedgerSync170.ReadStrict(path).Single()!=a)throw new Exception("Duplicate commit");
        }catch(Exception ex){
            // Preserve the initial failure rather than hiding it with a secondary cleanup exception.
            try{Retry(()=>Directory.Delete(root,true));}catch(Exception cleanup) when(cleanup is IOException or UnauthorizedAccessException){ex.Data["LedgerCleanup"]=cleanup.GetType().Name;}
            throw;
        }
        stage("fixture cleanup");Retry(()=>Directory.Delete(root,true));
    }
}
