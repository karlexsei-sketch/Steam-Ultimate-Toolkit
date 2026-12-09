using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.VisualBasic.FileIO;

namespace SteamCardProfitScanner;

// The existing JSON ledger remains authoritative. SQLite is a rebuildable local index.
internal static class LedgerSync170
{
    internal const long MaxBytes=32L*1024*1024;
    internal sealed record Plan(LedgerEntry[] Added,int Identical,int Similar);
    internal sealed record Summary(string Currency,decimal Costs,decimal Income,decimal Net,int Count);
    internal static void Validate(LedgerEntry? e,DateTimeOffset now)
    {
        if(e==null||e.Id==Guid.Empty||e.AppId<=0||e.Amount<=0||e.Amount>1_000_000_000m||e.At==default||e.At>now||e.Game==null||e.Game.Length>1000||e.Note==null||e.Note.Length>10000||e.Currency==null||!Currencies.Ids.ContainsKey(e.Currency)||e.Kind is not ("Покупка" or "Продажа (чистыми)"))throw new InvalidDataException("Некорректная операция (ID, AppID, дата, валюта, тип или сумма).");
    }
    internal static Plan Compare(string account,LedgerEntry[] existing,LedgerImport10 packet,DateTimeOffset now)
    {
        if(!IdleWorker104.IsSteamId(account)||packet.SteamId!=account||packet.Entries==null||packet.Entries.Length>100000)throw new InvalidDataException("Не совпадает SteamID, нет операций или превышен лимит.");
        var index=new Dictionary<Guid,LedgerEntry>();
        foreach(var e in existing){Validate(e,now);if(!index.TryAdd(e.Id,e))throw new InvalidDataException("Повтор ID в существующем журнале. Исправьте источник до импорта.");}
        var added=new List<LedgerEntry>();int same=0,similar=0;
        // Similar rows are warnings, not automatic duplicates: two valid transactions can share all fields.
        var fingerprints=existing.Select(Fingerprint).ToHashSet();
        foreach(var e in packet.Entries){Validate(e,now);if(index.TryGetValue(e.Id,out var old)){if(old!=e)throw new InvalidDataException("Конфликт ID операции: "+e.Id);same++;continue;}if(!fingerprints.Add(Fingerprint(e)))similar++;index.Add(e.Id,e);added.Add(e);}
        return new(added.ToArray(),same,similar);
    }
    static (long Time,int App,string Currency,string Kind,decimal Amount) Fingerprint(LedgerEntry e)=>(e.At.UtcTicks,e.AppId,e.Currency,e.Kind,e.Amount);
    // Stable IDs for normalized external exports. No fuzzy deduplication of identical-looking trades.
    internal static Guid ExternalId304(string account,string source,string externalId)
    {
        if(!SteamIdentity142.Valid(account)||source is not ("SteamMarket" or "SteamPurchase")||string.IsNullOrWhiteSpace(externalId)||externalId.Length>128||externalId.Any(c=>!char.IsAsciiLetterOrDigit(c)&&c!='-'&&c!='_'&&c!=':'))throw new InvalidDataException("Некорректный идентификатор внешней операции.");
        var bytes=SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("SCPS-ledger-v304|"+account+"|"+source+"|"+externalId));return new Guid(bytes.AsSpan(0,16));
    }
    internal static LedgerImport10 Parse(string path,string account)
    {
        return ParseSnapshot(Path.GetExtension(path),LedgerRecovery309.ReadBounded(path),account);
    }
    internal static LedgerImport10 ParseSnapshot(string extension,byte[] bytes,string account)
    {
        if(bytes.LongLength>MaxBytes)throw new InvalidDataException("Размер импорта превышает 32 МиБ.");
        if(extension.Equals(".json",StringComparison.OrdinalIgnoreCase))return Ledger318.Decode<LedgerImport10>(LedgerRecovery309.NormalizeJson(bytes));
        if(!extension.Equals(".csv",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Поддерживается JSON или CSV.");
        using var input=new MemoryStream(bytes,false);
        using var parser=new TextFieldParser(input,System.Text.Encoding.UTF8,true){TextFieldType=FieldType.Delimited,HasFieldsEnclosedInQuotes=true,TrimWhiteSpace=false};parser.SetDelimiters(";");
        var header=parser.ReadFields()??Array.Empty<string>();
        bool external=header.SequenceEqual(new[]{"SteamId","Source","ExternalId","At","AppId","Game","Currency","Kind","Amount","Note"});
        if(!external&&!header.SequenceEqual(new[]{"SteamId","Id","At","AppId","Game","Currency","Kind","Amount","Note"}))throw new InvalidDataException("Не совпадают заголовки CSV. Используйте шаблон.");
        var entries=new List<LedgerEntry>();while(!parser.EndOfData){
            var f=parser.ReadFields();int shift=external?1:0;
            if(f==null||f.Length!=9+shift||f[0]!=account||!DateTimeOffset.TryParseExact(f[2+shift],"O",CultureInfo.InvariantCulture,DateTimeStyles.None,out var at)||!int.TryParse(f[3+shift],NumberStyles.None,CultureInfo.InvariantCulture,out int app)||!decimal.TryParse(f[7+shift],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var amount))throw new InvalidDataException("Некорректная строка CSV или другой SteamID.");
            Guid id;if(external)id=ExternalId304(account,f[1],f[2]);else if(!Guid.TryParseExact(f[1],"D",out id))throw new InvalidDataException("Некорректный GUID операции.");
            entries.Add(new(id,at,app,f[4+shift],f[5+shift],f[6+shift],amount,f[8+shift]));if(entries.Count>100000)throw new InvalidDataException("Максимум 100000 операций.");}
        return new(account,entries.ToArray());
    }
    internal static LedgerEntry[] ReadStrict(string file)
    {
        try{return Ledger318.Decode<LedgerEntry[]>(LedgerRecovery309.JsonBytes(file));}catch(FileNotFoundException){return Array.Empty<LedgerEntry>();}catch(DirectoryNotFoundException){return Array.Empty<LedgerEntry>();}
    }
    internal static Summary[] Summarize(IEnumerable<LedgerEntry> data)=>data.GroupBy(e=>e.Currency).OrderBy(g=>g.Key).Select(g=>{var costs=g.Where(e=>e.Kind=="Покупка").Sum(e=>e.Amount);var income=g.Where(e=>e.Kind=="Продажа (чистыми)").Sum(e=>e.Amount);return new Summary(g.Key,costs,income,income-costs,g.Count());}).ToArray();
    internal static void Tests()
    {
        void Check(bool ok,string msg){if(!ok)throw new Exception("LedgerSync170: "+msg);}
        string account="76561198000000000";var now=DateTimeOffset.UtcNow;var a=new LedgerEntry(Guid.NewGuid(),now.AddDays(-1),753,"Card","USD","Покупка",2m,"");var b=a with{Id=Guid.NewGuid(),Kind="Продажа (чистыми)",Amount=3m};var c=a with{Id=Guid.NewGuid()};
        var plan=Compare(account,new[]{a},new(account,new[]{a,b,b,c}),now);Check(plan.Added.Length==2&&plan.Identical==2&&plan.Similar==1,"duplicate and similar");
        bool reject=false;try{Compare(account,new[]{a},new(account,new[]{a with{Amount=4}}),now);}catch(InvalidDataException){reject=true;}Check(reject,"conflict");reject=false;try{Compare(account,new[]{a},new("76561198000000001",new[]{b}),now);}catch(InvalidDataException){reject=true;}Check(reject,"account isolation");
        var summary=Summarize(new[]{a,b,b with{Currency="EUR"}});Check(summary.Length==2&&summary.Single(s=>s.Currency=="USD").Net==1m,"currency separation");
        string folder=Path.Combine(Path.GetTempPath(),"scps170-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);try{var csv=Path.Combine(folder,"input.csv");File.WriteAllText(csv,"SteamId;Id;At;AppId;Game;Currency;Kind;Amount;Note\n"+account+";"+a.Id.ToString("D")+";"+a.At.ToString("O")+";753;\"Card; title\";USD;Покупка;2.00;\"a;b\"\n");var parsed=Parse(csv,account);Check(parsed.Entries.Single().Game=="Card; title"&&parsed.Entries[0].Amount==2m&&parsed.Entries[0].Note=="a;b","CSV quoted fields");var external=Path.Combine(folder,"external.csv");File.WriteAllText(external,"SteamId;Source;ExternalId;At;AppId;Game;Currency;Kind;Amount;Note\n"+account+";SteamMarket;trade-123;"+a.At.ToString("O")+";753;Card;USD;Покупка;2.00;note\n");var p1=Parse(external,account);var p2=Parse(external,account);Check(p1.Entries.Single()==p2.Entries.Single()&&Compare(account,p1.Entries,p2,now).Identical==1&&ExternalId304(account,"SteamPurchase","trade-123")!=p1.Entries[0].Id,"external stable IDs");HistoryIndex170.Tests(folder,a,b);}finally{Directory.Delete(folder,true);}
    }
}

internal static class HistoryIndex170
{
    // Per-source SQLite files, no credentials or cross-account ledger queries. JSON is authoritative.
    internal const string Schema="""
        CREATE TABLE IF NOT EXISTS snapshot (id INTEGER PRIMARY KEY CHECK(id=1), digest TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS history (ordinal INTEGER PRIMARY KEY, utc INTEGER NOT NULL, currency TEXT NOT NULL, item TEXT NOT NULL, payload TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS history_currency_time ON history(currency,utc);
        CREATE INDEX IF NOT EXISTS history_item_time ON history(item,utc);
        CREATE INDEX IF NOT EXISTS history_currency_item_order ON history(currency,item,ordinal);
        """;
    internal static T[] Read<T>(string source,string database,Func<T,(DateTimeOffset At,string Currency,string Key)> describe,string? currency=null,string? item=null)
    {
        byte[] bytes;try{bytes=LedgerRecovery309.ReadBounded(source);}catch(FileNotFoundException){bytes="[]"u8.ToArray();}catch(DirectoryNotFoundException){bytes="[]"u8.ToArray();}
        var validatedLedger=typeof(T)==typeof(LedgerEntry)?Ledger318.Decode<LedgerEntry[]>(LedgerRecovery309.NormalizeJson(bytes)):null;
        if(validatedLedger!=null)Ledger319.ValidateSnapshot(validatedLedger);
        string digest=Convert.ToHexString(SHA256.HashData(bytes));Directory.CreateDirectory(Path.GetDirectoryName(database)!);
        using var db=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=database,Mode=SqliteOpenMode.ReadWriteCreate,Pooling=false,DefaultTimeout=3}.ToString());db.Open();
        using(var schema=db.CreateCommand()){schema.CommandText=Schema;schema.ExecuteNonQuery();}
        using var tx=db.BeginTransaction();using var check=db.CreateCommand();check.Transaction=tx;check.CommandText="SELECT digest FROM snapshot WHERE id=1";
        if(!string.Equals(check.ExecuteScalar() as string,digest,StringComparison.Ordinal)){
            var rows=validatedLedger!=null?(T[])(object)validatedLedger:JsonSerializer.Deserialize<T[]>(LedgerRecovery309.NormalizeJson(bytes))??throw new InvalidDataException("Источник истории содержит null.");
            using var clear=db.CreateCommand();clear.Transaction=tx;clear.CommandText="DELETE FROM history; DELETE FROM snapshot;";clear.ExecuteNonQuery();
            using var insert=db.CreateCommand();insert.Transaction=tx;insert.CommandText="INSERT INTO history(ordinal,utc,currency,item,payload) VALUES($n,$t,$c,$i,$p)";
            var n=insert.Parameters.Add("$n",SqliteType.Integer);var t=insert.Parameters.Add("$t",SqliteType.Integer);var c=insert.Parameters.Add("$c",SqliteType.Text);var i=insert.Parameters.Add("$i",SqliteType.Text);var p=insert.Parameters.Add("$p",SqliteType.Text);
            for(int k=0;k<rows.Length;k++){var row=rows[k];if(row is null)throw new InvalidDataException("Пустая запись истории.");var d=describe(row);n.Value=k;t.Value=d.At.UtcTicks;c.Value=d.Currency;i.Value=d.Key;p.Value=JsonSerializer.Serialize(row);insert.ExecuteNonQuery();}
            using var marker=db.CreateCommand();marker.Transaction=tx;marker.CommandText="INSERT INTO snapshot VALUES(1,$digest)";marker.Parameters.AddWithValue("$digest",digest);marker.ExecuteNonQuery();
        }
        using var query=db.CreateCommand();query.Transaction=tx;query.CommandText="SELECT payload FROM history WHERE 1=1"+(currency==null?"":" AND currency=$currency")+(item==null?"":" AND item=$item")+" ORDER BY ordinal";if(currency!=null)query.Parameters.AddWithValue("$currency",currency);if(item!=null)query.Parameters.AddWithValue("$item",item);
        var output=new List<T>();bool malformed=false;
        using(var reader=query.ExecuteReader()){while(reader.Read()){
            try{
                var value=validatedLedger!=null?(T)(object)Ledger318.Decode<LedgerEntry>(System.Text.Encoding.UTF8.GetBytes(reader.GetString(0))):JsonSerializer.Deserialize<T>(reader.GetString(0));
                if(value is null)throw new InvalidDataException("Повреждённый индекс.");output.Add(value);
            }catch(Exception ex) when(validatedLedger!=null&&(ex is JsonException or InvalidDataException)){malformed=true;break;}
        }}
        if(validatedLedger!=null){
            var trusted=Ledger319.Filter((T[])(object)validatedLedger,describe,currency,item);
            if(malformed||!output.SequenceEqual(trusted)){
                // The JSON is authoritative; invalidate the derived marker and rebuild on the next read.
                using var invalidate=db.CreateCommand();invalidate.Transaction=tx;invalidate.CommandText="DELETE FROM snapshot WHERE id=1";invalidate.ExecuteNonQuery();
                tx.Commit();System.Diagnostics.Trace.TraceWarning("Ledger SQLite index mismatch; source JSON used, index invalidated.");return trusted;
            }
        }
        tx.Commit();return output.ToArray();
    }
    internal static void Tests(string folder,LedgerEntry a,LedgerEntry b)
    {
        string source=Path.Combine(folder,"ledger.json"),db=Path.Combine(folder,"index.sqlite");File.WriteAllText(source,JsonSerializer.Serialize(new[]{a,b with{Currency="EUR"}}));
        LedgerEntry[] Read(string? c=null)=>HistoryIndex170.Read<LedgerEntry>(source,db,e=>(e.At,e.Currency,e.AppId.ToString(CultureInfo.InvariantCulture)),c);
        if(Read().Length!=2||Read("USD").Single()!=a||Read("EUR").Single().Amount!=b.Amount)throw new Exception("SQLite filter/roundtrip");
        File.WriteAllText(source,JsonSerializer.Serialize(new[]{b}));if(Read().Single()!=b)throw new Exception("SQLite replacement after source change");File.Delete(source);if(Read().Length!=0)throw new Exception("SQLite stale data after deletion");
        // Simulate a damaged derived index without altering the authoritative JSON.
        string damaged=Path.Combine(folder,"quotes.sqlite");File.WriteAllText(damaged,"not sqlite");File.WriteAllText(source,JsonSerializer.Serialize(new[]{a}));
        bool broken=false;try{HistoryIndex170.Read<LedgerEntry>(source,damaged,e=>(e.At,e.Currency,e.Game));}catch(SqliteException ex)when(ex.SqliteErrorCode is 11 or 26){broken=true;}if(!broken)throw new Exception("Corrupt SQLite detection");
        Recovery200.Quarantine(damaged);if(HistoryIndex170.Read<LedgerEntry>(source,damaged,e=>(e.At,e.Currency,e.Game)).Single()!=a)throw new Exception("SQLite rebuild from JSON");
    }
}
