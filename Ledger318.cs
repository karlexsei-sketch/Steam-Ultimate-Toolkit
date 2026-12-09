using System.IO;
using System.Text;
using System.Text.Json;
namespace SteamCardProfitScanner;
internal static class Ledger318
{
    // Reject duplicate fields before System.Text.Json can silently select the last value.
    internal static T Decode<T>(byte[] normalized) where T:class
    {
        using var doc=JsonDocument.Parse(normalized);
        if(!Ledger316.UniqueFields(doc.RootElement))throw new InvalidDataException("Повторяющиеся поля финансового JSON. Исходный файл не изменён.");
        return doc.RootElement.Deserialize<T>()??throw new InvalidDataException("Пустой финансовый JSON.");
    }
    internal static void Tests()
    {
        const string id="76561198000000000";var row=new LedgerEntry(Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(-1),753,"Card","USD","Покупка",1m,"");
        var valid=JsonSerializer.Serialize(new LedgerImport10(id,new[]{row}));
        if(LedgerSync170.ParseSnapshot(".json",Encoding.UTF8.GetBytes(valid),id).Entries.Single()!=row)throw new Exception("Valid finance import");
        foreach(var bad in new[]{valid.Replace("\"Amount\":1","\"Amount\":1,\"Amount\":2"),valid.Replace("\"Amount\":1","\"Amount\":1,\"amount\":2"),valid.Replace("\"SteamId\":","\"SteamId\":\"wrong\",\"SteamId\":")}){
            bool refused=false;try{LedgerSync170.ParseSnapshot(".json",Encoding.UTF8.GetBytes(bad),id);}catch(InvalidDataException){refused=true;}if(!refused)throw new Exception("Duplicate import field");
        }
        var root=Path.Combine(Path.GetTempPath(),"scps318-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            var path=Path.Combine(root,"ledger.json");var corrupted=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new[]{row}).Replace("\"Amount\":1","\"Amount\":1,\"Amount\":2"));File.WriteAllBytes(path,corrupted);
            bool refused=false;try{LedgerFiles311.Commit(path,id,new[]{row},Array.Empty<LedgerEntry>());}catch(InvalidDataException){refused=true;}
            if(!refused||!File.ReadAllBytes(path).SequenceEqual(corrupted))throw new Exception("Ambiguous active journal must remain unchanged");
            refused=false;try{HistoryIndex170.Read<LedgerEntry>(path,Path.Combine(root,"ledger.sqlite"),e=>(e.At,e.Currency,e.AppId.ToString()));}catch(InvalidDataException){refused=true;}
            if(!refused||!File.ReadAllBytes(path).SequenceEqual(corrupted))throw new Exception("Ambiguous ledger must not enter SQLite index");
            LedgerFiles311.WriteJson(path,new[]{row});if(LedgerSync170.ReadStrict(path).Single()!=row)throw new Exception("Valid ledger after fixture reset");
        }finally{LedgerFiles311.Retry(()=>Directory.Delete(root,true));}
    }
}
