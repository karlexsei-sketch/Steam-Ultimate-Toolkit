using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

// Combine normalized exports before the existing single preview/commit. No writes on a conflict.
internal static class LedgerBatch306
{
    internal static LedgerImport10 Read(string[] paths,string account)
    {
        if(paths.Length is <1 or >32)throw new InvalidDataException("Выберите от 1 до 32 файлов.");
        long bytes=0;var rows=new List<LedgerEntry>();
        foreach(var path in paths){
            var snapshot=LedgerRecovery309.ReadBounded(path,LedgerSync170.MaxBytes-bytes);bytes=checked(bytes+snapshot.LongLength);if(bytes>LedgerSync170.MaxBytes)throw new InvalidDataException("Общий размер импорта превышает 32 МиБ.");
            var packet=LedgerSync170.ParseSnapshot(Path.GetExtension(path),snapshot,account);if(packet.SteamId!=account||packet.Entries==null)throw new InvalidDataException("Другой SteamID или отсутствуют операции в одном из файлов.");
            if(packet.Entries.Length>100000-rows.Count)throw new InvalidDataException("Максимум 100000 операций во всех файлах.");rows.AddRange(packet.Entries);
        }
        return new(account,rows.ToArray());
    }
    internal static LedgerEntry[] MergeChecked(LedgerEntry[] current,LedgerEntry[] added)
    {
        if(added.Length>100000-current.Length)throw new InvalidDataException("Итоговый журнал превысит 100000 операций. Импорт не выполнен.");
        var combined=current.Concat(added).ToArray();
        if(JsonSerializer.SerializeToUtf8Bytes(combined).LongLength>LedgerSync170.MaxBytes)throw new InvalidDataException("Итоговый журнал превысит 32 МиБ. Импорт не выполнен.");
        return combined;
    }
    internal static void Tests(){
        const string id="76561198000000000";var at=DateTimeOffset.UtcNow.AddDays(-1);var item=new LedgerEntry(Guid.NewGuid(),at,753,"Card","USD","Покупка",1m,"");
        var root=Path.Combine(Path.GetTempPath(),"scps-batch306-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{var a=Path.Combine(root,"a.json");var b=Path.Combine(root,"b.json");File.WriteAllText(a,JsonSerializer.Serialize(new LedgerImport10(id,new[]{item})));File.WriteAllText(b,JsonSerializer.Serialize(new LedgerImport10(id,new[]{item,item with{Id=Guid.NewGuid()}})));var p=Read(new[]{a,b},id);var plan=LedgerSync170.Compare(id,Array.Empty<LedgerEntry>(),p,DateTimeOffset.UtcNow);if(plan.Added.Length!=2||plan.Identical!=1||MergeChecked(new[]{item},new[]{item with{Id=Guid.NewGuid()}}).Length!=2)throw new Exception("Batch duplicate");bool oversized=false;try{MergeChecked(new LedgerEntry[100000],new[]{item});}catch(InvalidDataException){oversized=true;}if(!oversized)throw new Exception("Batch merged row limit");
            File.WriteAllText(b,JsonSerializer.Serialize(new LedgerImport10(id,new[]{item with{Amount=2m}})));bool reject=false;try{LedgerSync170.Compare(id,Array.Empty<LedgerEntry>(),Read(new[]{a,b},id),DateTimeOffset.UtcNow);}catch(InvalidDataException){reject=true;}if(!reject)throw new Exception("Batch conflict");
            File.WriteAllText(b,JsonSerializer.Serialize(new LedgerImport10("76561198000000001",new[]{item})));reject=false;try{Read(new[]{a,b},id);}catch(InvalidDataException){reject=true;}if(!reject)throw new Exception("Batch account isolation");
        }finally{Directory.Delete(root,true);}
    }
}
