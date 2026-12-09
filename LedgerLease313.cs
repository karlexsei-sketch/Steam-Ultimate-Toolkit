using System.IO;
namespace SteamCardProfitScanner;

internal static class LedgerLease313
{
    // Persistent lock file: never unlink it after releasing the handle (race with next owner).
    // Coordinates writers using this protocol and the same path; not arbitrary external writers.
    internal static FileStream Acquire(string path)
    {
        string full=Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        try{return LedgerFiles311.Retry(()=>new FileStream(full+".commit.lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None));}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){ex.Data["LedgerStage"]="commit-lock";throw;}
    }
    internal static void RequireUnchanged(string path,LedgerEntry[] expected)
    {
        if(!LedgerSync170.ReadStrict(path).SequenceEqual(expected))throw new InvalidOperationException("Журнал изменился при подготовке резервной копии. Повторите операцию.");
    }
    internal static void Tests()
    {
        string root=Path.Combine(Path.GetTempPath(),"scps-ledger313-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            string path=Path.Combine(root,"ledger.json");
            var a=new LedgerEntry(Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(-1),753,"Card","USD","Покупка",1m,"");
            var b=a with{Id=Guid.NewGuid()};LedgerFiles311.WriteJson(path,new[]{a});
            using(var held=Acquire(path)){
                if(OperatingSystem.IsWindows()){
                    bool blocked=false;try{LedgerFiles311.Commit(path,"76561198000000000",new[]{a},new[]{b});}catch(Exception ex) when(LedgerFiles311.IsDenied(ex)&&Equals(ex.Data["LedgerStage"],"commit-lock")){blocked=true;}
                    if(!blocked||!LedgerSync170.ReadStrict(path).SequenceEqual(new[]{a}))throw new Exception("Commit lock failed");
                }
            }
            LedgerFiles311.Commit(path,"76561198000000000",new[]{a},new[]{b});
            RequireUnchanged(path,new[]{b});bool stale=false;try{RequireUnchanged(path,new[]{a});}catch(InvalidOperationException){stale=true;}
            if(!stale||!LedgerSync170.ReadStrict(path).SequenceEqual(new[]{b})||!File.Exists(path+".commit.lock"))throw new Exception("Stale snapshot or lock lifecycle");
        }finally{LedgerFiles311.Retry(()=>Directory.Delete(root,true));}
    }
}
