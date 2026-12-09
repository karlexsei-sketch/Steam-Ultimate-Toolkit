using System.IO;
namespace SteamCardProfitScanner;

internal static class Ledger314
{
    // Never use the coordination file itself as a backup destination. This also
    // prevents a replacement on platforms that permit renaming an open file.
    internal static void RequireSeparateBackup(string ledger,string backup)
    {
        string path=Path.GetFullPath(ledger),target=Path.GetFullPath(backup);
        var comparison=OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
        if(string.Equals(path,target,comparison)||string.Equals(path+".commit.lock",target,comparison))
            throw new InvalidDataException("Резервная копия совпадает с журналом или файлом блокировки.");
    }
    internal static void Tests()
    {
        var root=Path.Combine(Path.GetTempPath(),"scps-ledger314-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            string path=Path.Combine(root,"ledger.json");const string account="76561198000000000";
            var a=new LedgerEntry(Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(-1),753,"Card","USD","Покупка",1m,"");
            var b=a with{Id=Guid.NewGuid()};LedgerFiles311.WriteJson(path,new[]{a});
            var before=File.ReadAllBytes(path);
            foreach(var target in new[]{path,path+".commit.lock",Path.Combine(root,".","ledger.json.commit.lock")}){
                bool rejected=false;try{LedgerFiles311.Commit(path,account,new[]{a},new[]{b},target);}catch(InvalidDataException){rejected=true;}
                if(!rejected||!before.SequenceEqual(File.ReadAllBytes(path))||new FileInfo(path+".commit.lock").Length!=0)throw new Exception("Backup alias safety");
            }
            LedgerFiles311.Commit(path,account,new[]{a},new[]{b},Path.Combine(root,"backup.json"));
            if(!LedgerSync170.ReadStrict(path).SequenceEqual(new[]{b}))throw new Exception("Normal backup after refusal");
        }finally{LedgerFiles311.Retry(()=>Directory.Delete(root,true));}
    }
}
