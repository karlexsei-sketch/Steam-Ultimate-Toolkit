using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

internal static class LedgerSafety312
{
    internal static void ExportOutsideProfile(string profileDirectory,string destination,byte[] bytes)
    {
        string root=Path.GetFullPath(profileDirectory),target=Path.GetFullPath(destination);
        string relative=Path.GetRelativePath(root,target);
        if(!Path.IsPathRooted(relative)&&relative!=".."&&!relative.StartsWith(".."+Path.DirectorySeparatorChar,StringComparison.Ordinal)&&!relative.StartsWith(".."+Path.AltDirectorySeparatorChar,StringComparison.Ordinal))
            throw new InvalidOperationException("Выберите папку вне каталога внутренних данных программы.");
        LedgerFiles311.WriteAtomic(target,bytes);
    }
    internal static void Tests()
    {
        string root=Path.Combine(Path.GetTempPath(),"scps-ledger312-"+Guid.NewGuid().ToString("N"));
        string stage="fixture directory";Directory.CreateDirectory(root);
        try{
            string path=Path.Combine(root,"ledger.json"),backup=Path.Combine(root,"backup.json");
            const string account="76561198000000000";
            var a=new LedgerEntry(Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(-1),753,"Card","USD","Покупка",1m,"");
            var b=a with{Id=Guid.NewGuid()};var c=a with{Id=Guid.NewGuid()};
            LedgerFiles311.WriteJson(path,new[]{a});var original=File.ReadAllBytes(path);
            stage="injected access denied";int attempts=0;bool refused=false;
            try{LedgerFiles311.WriteAtomicCore(path,JsonSerializer.SerializeToUtf8Bytes(new[]{b}),(temp,destination)=>{
                attempts++;using(var read=new FileStream(temp,FileMode.Open,FileAccess.Read,FileShare.None)){if(read.Length==0)throw new Exception("Empty temp");}
                throw new UnauthorizedAccessException("Injected access denied");
            });}catch(UnauthorizedAccessException ex) when(Equals(ex.Data["LedgerStage"],"replace")){refused=true;}
            if(!refused||attempts!=1||!original.SequenceEqual(File.ReadAllBytes(path))||Directory.GetFiles(root,"*.tmp").Length!=0)throw new Exception("Denied replacement altered ledger or retried");
            stage="backup generation";
            LedgerFiles311.Commit(path,account,new[]{a},new[]{a,b},backup);var oldBackup=File.ReadAllBytes(backup);
            LedgerFiles311.Commit(path,account,new[]{a,b},new[]{a,b,c},backup);
            var archived=Directory.GetFiles(root,"backup.json.previous-*.json");
            if(archived.Length!=1||!oldBackup.SequenceEqual(File.ReadAllBytes(archived[0]))||!LedgerSync170.ReadStrict(path).SequenceEqual(new[]{a,b,c}))throw new Exception("Previous recovery point lost");
            stage="same-path backup refusal";var current=File.ReadAllBytes(path);refused=false;
            try{LedgerFiles311.Commit(path,account,new[]{a,b,c},new[]{a},path);}catch(InvalidDataException){refused=true;}
            if(!refused||!current.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("Backup alias altered ledger");
            if(OperatingSystem.IsWindows()){
                stage="real locked commit";refused=false;var priorBackup=File.ReadAllBytes(backup);
                using(var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    try{LedgerFiles311.Commit(path,account,new[]{a,b,c},new[]{b},backup);}
                    catch(Exception ex) when(LedgerFiles311.IsDenied(ex)&&Equals(ex.Data["LedgerStage"],"replace")){refused=true;}
                }
                if(!refused||!current.SequenceEqual(File.ReadAllBytes(path))||!Directory.GetFiles(root,"backup.json.previous-*.json").Any(f=>priorBackup.SequenceEqual(File.ReadAllBytes(f))))throw new Exception("Failed commit lost original or previous backup");
                stage="real read-only destination";refused=false;
                File.SetAttributes(path,File.GetAttributes(path)|FileAttributes.ReadOnly);
                try{LedgerFiles311.WriteJson(path,new[]{b});}catch(Exception ex) when(LedgerFiles311.IsDenied(ex)&&Equals(ex.Data["LedgerStage"],"replace")){refused=true;}
                finally{File.SetAttributes(path,File.GetAttributes(path)&~FileAttributes.ReadOnly);}
                if(!refused||!current.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("Read-only journal changed");
            }
            stage="export path guard";refused=false;
            try{ExportOutsideProfile(root,path,new byte[]{1});}catch(InvalidOperationException){refused=true;}
            if(!refused||!current.SequenceEqual(File.ReadAllBytes(path)))throw new Exception("Export overwrote active data");
            string inner=Path.Combine(root,"profile");Directory.CreateDirectory(inner);string output=Path.Combine(root,"export.json");
            ExportOutsideProfile(inner,output,new byte[]{1,2,3});if(!File.ReadAllBytes(output).SequenceEqual(new byte[]{1,2,3}))throw new Exception("Outside-profile export failed");
            stage="post-failure recovery";LedgerFiles311.Commit(path,account,new[]{a,b,c},new[]{a});
            if(!LedgerSync170.ReadStrict(path).SequenceEqual(new[]{a})||Directory.GetFiles(root,"*.tmp").Length!=0)throw new Exception("Recovery after denial failed");
        }catch(Exception ex){
            ex.Data["LedgerTestStage"]=stage;
            try{LedgerFiles311.Retry(()=>Directory.Delete(root,true));}catch(Exception cleanup) when(cleanup is IOException or UnauthorizedAccessException){ex.Data["LedgerCleanup"]=cleanup.GetType().Name;}
            throw;
        }
        try{LedgerFiles311.Retry(()=>Directory.Delete(root,true));}catch(Exception ex){ex.Data["LedgerTestStage"]="fixture cleanup";throw;}
    }
}
