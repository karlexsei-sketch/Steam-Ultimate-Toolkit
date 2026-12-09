using System.IO;
using Microsoft.Data.Sqlite;
namespace SteamCardProfitScanner;

internal static class Ledger319
{
    // Validate the entire authoritative snapshot before filtering (not just displayed rows).
    internal static LedgerEntry[] ValidateSnapshot(LedgerEntry[] rows)
    {
        if(rows.Length>100000)throw new InvalidDataException("Журнал превышает 100000 операций.");
        var ids=new HashSet<Guid>();var now=DateTimeOffset.UtcNow;
        foreach(var row in rows){LedgerSync170.Validate(row,now);if(!ids.Add(row.Id))throw new InvalidDataException("Повтор ID в журнале.");}
        return rows;
    }
    internal static T[] Filter<T>(T[] rows,Func<T,(DateTimeOffset At,string Currency,string Key)> describe,string? currency,string? item)
        =>rows.Where(row=>{var d=describe(row);return(currency==null||d.Currency==currency)&&(item==null||d.Key==item);}).ToArray();
    internal static void Tests()
    {
        var a=new LedgerEntry(Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(-1),753,"Card","USD","Покупка",1m,"");
        var b=a with{Id=Guid.NewGuid(),Currency="EUR",AppId=730,Amount=2m};
        var root=Path.Combine(Path.GetTempPath(),"scps319-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{
            string source=Path.Combine(root,"ledger.json"),index=Path.Combine(root,"ledger.sqlite");
            LedgerFiles311.WriteJson(source,new[]{a,b});var original=File.ReadAllBytes(source);
            LedgerEntry[] Read(string? cur=null)=>HistoryIndex170.Read<LedgerEntry>(source,index,e=>(e.At,e.Currency,e.AppId.ToString(System.Globalization.CultureInfo.InvariantCulture)),cur);
            void Tamper(string sql){using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=index,Pooling=false}.ToString());db.Open();using var cmd=db.CreateCommand();cmd.CommandText=sql;cmd.ExecuteNonQuery();}
            long Marker(){using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=index,Pooling=false}.ToString());db.Open();using var cmd=db.CreateCommand();cmd.CommandText="SELECT count(*) FROM snapshot";return Convert.ToInt64(cmd.ExecuteScalar());}
            if(!Read().SequenceEqual(new[]{a,b})||Marker()!=1)throw new Exception("Initial index");
            Tamper("UPDATE history SET payload=replace(payload,'\"Amount\":1','\"Amount\":9') WHERE ordinal=0");
            if(Read("USD").Single()!=a||Marker()!=0||!Read().SequenceEqual(new[]{a,b})||Marker()!=1)throw new Exception("Tampered payload was trusted or index not rebuilt");
            Tamper("UPDATE history SET currency='EUR' WHERE ordinal=0");
            if(Read("USD").Single()!=a||Read("EUR").Single()!=b)throw new Exception("Tampered filter was trusted");
            Tamper("UPDATE history SET payload='not json' WHERE ordinal=0");
            if(Read("USD").Single()!=a||!Read().SequenceEqual(new[]{a,b})||!File.ReadAllBytes(source).SequenceEqual(original))throw new Exception("Malformed cache must not alter JSON");
            LedgerFiles311.WriteJson(source,new[]{a,b,b});var duplicate=File.ReadAllBytes(source);bool refused=false;
            try{Read("USD");}catch(InvalidDataException){refused=true;}
            if(!refused||!File.ReadAllBytes(source).SequenceEqual(duplicate))throw new Exception("Hidden duplicate ID");
            LedgerFiles311.WriteJson(source,new[]{a,b with{Amount=-1}});refused=false;try{Read("USD");}catch(InvalidDataException){refused=true;}
            if(!refused)throw new Exception("Hidden invalid amount");
        }finally{LedgerFiles311.Retry(()=>Directory.Delete(root,true));}
    }
}
