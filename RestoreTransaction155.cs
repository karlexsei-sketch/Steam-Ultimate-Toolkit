using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;
internal static class RestoreTransaction155
{
    const string DirectoryName="restore-v155.transaction";
    const string JournalName="journal.json";
    internal sealed record Entry(string Name,bool Existed);
    static string Target(string root,string name){
        if(!ReleaseBackup.Allowed(name))throw new InvalidDataException("Недопустимый путь резервной копии.");
        var path=Path.GetFullPath(Path.Combine(root,name));
        var prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Недопустимый путь.");
        // Reject directory junctions and file symlinks before reading or replacing anything.
        for(string? current=path;current!=null&&current.StartsWith(prefix,StringComparison.OrdinalIgnoreCase);current=Path.GetDirectoryName(current)){
            if((File.Exists(current)||Directory.Exists(current))&&(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка в пути восстановления запрещена.");
        }
        return path;
    }
    internal static void AtomicWrite(string path,string text){
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){using(var writer=new StreamWriter(stream,leaveOpen:true)){writer.Write(text);writer.Flush();}stream.Flush(true);}File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static void CopyAtomic(string source,string dest){
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);var tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var input=File.OpenRead(source))using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){input.CopyTo(output);output.Flush(true);}File.Move(tmp,dest,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    internal static void Recover(string root){
        var txn=Path.Combine(root,DirectoryName);if(!Directory.Exists(txn))return;
        if((File.GetAttributes(txn)&FileAttributes.ReparsePoint)!=0)throw new IOException("Недопустимый каталог транзакции.");
        var journal=Path.Combine(txn,JournalName);
        if(File.Exists(journal)){
            var entries=JsonSerializer.Deserialize<Entry[]>(File.ReadAllText(journal))??throw new InvalidDataException("Повреждён журнал восстановления.");
            foreach(var e in entries){var dest=Target(root,e.Name);if(e.Existed){var original=Target(Path.Combine(txn,"original"),e.Name);CopyAtomic(original,dest);}else if(File.Exists(dest))File.Delete(dest);}
            File.Delete(journal); // Recovery is complete; cleanup can be retried independently.
        }
        Directory.Delete(txn,true);
    }
    internal static void Apply(string root,IReadOnlyDictionary<string,string> data,Action<int>? afterWrite=null){
        Recover(root);var txn=Path.Combine(root,DirectoryName);Directory.CreateDirectory(txn);
        var journal=Path.Combine(txn,JournalName);
        var entries=new List<Entry>();
        try{
            foreach(var item in data){using var parsed=JsonDocument.Parse(item.Value);var dest=Target(root,item.Key);bool existed=File.Exists(dest);if(Directory.Exists(dest))throw new IOException("Целевой путь является каталогом.");if(existed)CopyAtomic(dest,Target(Path.Combine(txn,"original"),item.Key));entries.Add(new(item.Key,existed));}
            // No target is changed before all original files and the rollback journal exist.
            AtomicWrite(journal,JsonSerializer.Serialize(entries));int i=0;
            foreach(var item in data){AtomicWrite(Target(root,item.Key),item.Value);afterWrite?.Invoke(++i);}
            File.Delete(journal); // Commit point. A crash before this point triggers rollback.
        }catch{Recover(root);throw;}
        // Cleanup failure after commit must not be treated as a failed transaction.
        try{Directory.Delete(txn,true);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static void Tests(){
        var root=Path.Combine(Path.GetTempPath(),"SteamScanner-restore-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            var settings=Path.Combine(root,"settings.json");var other=Path.Combine(root,"accounts-v09.json");File.WriteAllText(settings,"{\"old\":1}");
            var data=new Dictionary<string,string>{{"settings.json","{\"new\":2}"},{"accounts-v09.json","[]"}};
            bool failed=false;try{Apply(root,data,i=>{if(i==2)throw new IOException("Injected failure");});}catch(IOException){failed=true;}
            if(!failed||File.ReadAllText(settings)!="{\"old\":1}"||File.Exists(other))throw new Exception("Restore rollback failed");
            Apply(root,data);if(File.ReadAllText(settings)!=data["settings.json"]||!File.Exists(other))throw new Exception("Restore commit failed");
            var txn=Path.Combine(root,DirectoryName);var orig=Path.Combine(txn,"original");Directory.CreateDirectory(orig);File.WriteAllText(Path.Combine(orig,"settings.json"),"{\"crash\":1}");AtomicWrite(Path.Combine(txn,JournalName),JsonSerializer.Serialize(new[]{new Entry("settings.json",true),new Entry("accounts-v09.json",false)}));Recover(root);
            if(File.ReadAllText(settings)!="{\"crash\":1}"||File.Exists(other)||Directory.Exists(txn))throw new Exception("Interrupted restore recovery failed");
        }finally{Directory.Delete(root,true);}
    }
}
