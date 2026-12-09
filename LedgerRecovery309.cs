using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

internal static class LedgerRecovery309
{
    internal sealed record Plan(int Removed,int Added,int Changed);
    internal static byte[] ReadBounded(string path,long maxBytes=LedgerSync170.MaxBytes)
    {
        using var stream=LedgerFiles311.OpenRead(path);
        long length=stream.Length;
        if(maxBytes<0||maxBytes>LedgerSync170.MaxBytes||length>maxBytes)throw new InvalidDataException("Файл превышает допустимый остаток лимита чтения.");
        var bytes=new byte[(int)length];stream.ReadExactly(bytes);
        if(stream.ReadByte()!=-1)throw new InvalidDataException("Файл изменился при чтении.");
        return bytes;
    }
    internal static byte[] JsonBytes(string path)=>NormalizeJson(ReadBounded(path));
    internal static byte[] NormalizeJson(byte[] bytes)
    {
        // Preserve support for UTF-8 BOM from exported JSON.
        if(bytes.AsSpan().StartsWith(new byte[]{0xEF,0xBB,0xBF}))return bytes[3..];
        if(!bytes.AsSpan().StartsWith(new byte[]{0xFF,0xFE})&&!bytes.AsSpan().StartsWith(new byte[]{0xFE,0xFF})&&!bytes.AsSpan().StartsWith(new byte[]{0,0,0xFE,0xFF}))return bytes;
        // Preserve prior File.ReadAllText support for BOM-marked UTF-16/32.
        using var stream=new MemoryStream(bytes,false);using var reader=new StreamReader(stream,detectEncodingFromByteOrderMarks:true);
        var utf8=System.Text.Encoding.UTF8.GetBytes(reader.ReadToEnd());if(utf8.LongLength>LedgerSync170.MaxBytes)throw new InvalidDataException("JSON превышает 32 МиБ после перекодирования.");return utf8;
    }
    internal static Plan Prepare(string account,LedgerEntry[] current,LedgerImport10 backup,DateTimeOffset now)
    {
        if(backup.SteamId!=account||backup.Entries==null||backup.Entries.Length>100000||current.Length>100000)throw new InvalidDataException("Копия не соответствует аккаунту или превышает лимит.");
        // Compare against an empty ledger to validate fields, ID uniqueness and account.
        LedgerSync170.Compare(account,current,new LedgerImport10(account,Array.Empty<LedgerEntry>()),now);
        LedgerSync170.Compare(account,backup.Entries,new LedgerImport10(account,Array.Empty<LedgerEntry>()),now);
        LedgerBatch306.MergeChecked(Array.Empty<LedgerEntry>(),backup.Entries);
        var before=current.ToDictionary(e=>e.Id);var target=backup.Entries.ToDictionary(e=>e.Id);
        return new(before.Keys.Count(k=>!target.ContainsKey(k)),target.Keys.Count(k=>!before.ContainsKey(k)),target.Count(kv=>before.TryGetValue(kv.Key,out var old)&&old!=kv.Value));
    }
    internal static void Tests()
    {
        const string id="76561198000000000";var now=DateTimeOffset.UtcNow;var a=new LedgerEntry(Guid.NewGuid(),now.AddDays(-1),753,"Card","USD","Покупка",1m,"");var b=a with{Id=Guid.NewGuid()};var c=a with{Id=Guid.NewGuid()};
        var p=Prepare(id,new[]{a,b},new LedgerImport10(id,new[]{a with{Amount=2m},c}),now);
        if(p!=new Plan(1,1,1))throw new Exception("Restore preview");
        void Reject(LedgerImport10 packet){try{Prepare(id,new[]{a},packet,now);}catch(InvalidDataException){return;}throw new Exception("Unsafe restore accepted");}
        Reject(new LedgerImport10("76561198000000001",new[]{a}));Reject(new LedgerImport10(id,new[]{a,a}));Reject(new LedgerImport10(id,new[]{a with{Amount=-1}}));
        string root=Path.Combine(Path.GetTempPath(),"scps-recovery309-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        string file=Path.Combine(root,"bom.json"),large=Path.Combine(root,"oversize.json");string stage="BOM write";
        try{
            LedgerFiles311.WriteAtomic(file,new System.Text.UTF8Encoding(true).GetPreamble().Concat(JsonSerializer.SerializeToUtf8Bytes(new[]{a})).ToArray());
            stage="BOM read";if(JsonSerializer.Deserialize<LedgerEntry[]>(JsonBytes(file))?.Single()!=a)throw new Exception("BOM JSON");
            stage="Oversize fixture creation";using(var stream=new FileStream(large,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.SetLength(LedgerSync170.MaxBytes+1);}
            stage="Per-read budget";bool budgetRejected=false;try{ReadBounded(file,1);}catch(InvalidDataException){budgetRejected=true;}if(!budgetRejected)throw new Exception("Per-read budget ignored");
            stage="Oversize read";bool rejected=false;try{ReadBounded(large);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Oversize file accepted");
        }catch(IOException ex){throw new IOException("LedgerRecovery309 stage: "+stage+"; "+ex.Message,ex);}
        finally{LedgerFiles311.Retry(()=>Directory.Delete(root,true));}
    }
}
