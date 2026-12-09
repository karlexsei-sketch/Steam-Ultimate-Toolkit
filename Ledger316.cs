using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

// Read-only review of captured rows. No interpretation of dates, prices or currencies,
// no conversion to LedgerEntry and no writes to the active financial journal.
internal static class Ledger316
{
    internal sealed record EvidenceRow(int Snapshot,DateTimeOffset CapturedAt,string Date,string Items,string Type,string Total,string Receipt,string AppIds,string State);
    internal sealed record Review(EvidenceRow[] Rows,int DuplicateCount,int ConflictCount,int PartialSnapshots,int SnapshotCount);
    internal static bool UniqueFields(JsonElement value)
    {
        if(value.ValueKind==JsonValueKind.Array)return value.EnumerateArray().All(UniqueFields);
        if(value.ValueKind!=JsonValueKind.Object)return true;
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return value.EnumerateObject().All(p=>names.Add(p.Name)&&UniqueFields(p.Value));
    }
    internal static Ledger310.Page Parse(byte[] bytes,string account,DateTimeOffset now)
    {
        if(bytes.Length>8_000_000||!SteamIdentity142.Valid(account))throw new InvalidDataException("Недопустимый размер снимка или аккаунт.");
        var normalized=LedgerRecovery309.NormalizeJson(bytes);using var document=JsonDocument.Parse(normalized);
        if(document.RootElement.ValueKind!=JsonValueKind.Object||!document.RootElement.TryGetProperty("Truncated",out var partial)||partial.ValueKind is not (JsonValueKind.True or JsonValueKind.False)||!UniqueFields(document.RootElement))throw new InvalidDataException("Формат снимка не подтверждён.");
        var page=document.RootElement.Deserialize<Ledger310.Page>()??throw new InvalidDataException("Снимок отсутствует.");
        if(page.SteamId!=account||page.CapturedAt==default||page.CapturedAt>now.AddMinutes(5)||page.Rows==null||page.Rows.Length>1000)throw new InvalidDataException("Снимок не соответствует аккаунту, времени или формату.");
        return Ledger310.Parse(JsonSerializer.Serialize(new Ledger310.Capture(page.Rows,page.Truncated)),account,page.CapturedAt);
    }
    internal static Review Merge(string account,IReadOnlyList<Ledger310.Page> pages,DateTimeOffset now)
    {
        if(!SteamIdentity142.Valid(account)||pages.Count is <1 or >16)throw new InvalidDataException("Выберите от 1 до 16 снимков текущего аккаунта.");
        var valid=pages.Select(p=>Parse(JsonSerializer.SerializeToUtf8Bytes(p),account,now)).ToArray();
        var all=valid.SelectMany((p,i)=>p.Rows.Select(r=>(Snapshot:i+1,p.CapturedAt,Row:r))).ToArray();
        if(all.Length>16000)throw new InvalidDataException("Превышен лимит строк.");
        string Apps(Ledger310.Row r)=>string.Join(",",(r.AppIds??Array.Empty<int>()).OrderBy(x=>x));
        var conflicts=all.Where(x=>x.Row.TransactionId!=null).GroupBy(x=>x.Row.TransactionId!,StringComparer.Ordinal).Where(g=>g.Select(x=>(x.Row.Date,x.Row.Items,x.Row.Type,x.Row.Total,Apps(x.Row))).Distinct().Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.Ordinal);
        var seen=new HashSet<(string Receipt,string Date,string Items,string Type,string Total,string AppIds)>();var rows=new List<EvidenceRow>();int duplicates=0;
        foreach(var entry in all){var r=entry.Row;var apps=Apps(r);string state="Без ID квитанции";
            if(r.TransactionId is string receipt){
                if(!seen.Add((receipt,r.Date,r.Items,r.Type,r.Total,apps))){duplicates++;continue;}
                state=conflicts.Contains(receipt)?"Конфликт квитанции":"ID указан в снимке";
            }
            rows.Add(new(entry.Snapshot,entry.CapturedAt,r.Date,r.Items,r.Type,r.Total,r.TransactionId??"",apps,state));
        }
        return new(rows.ToArray(),duplicates,conflicts.Count,valid.Count(p=>p.Truncated),valid.Length);
    }
    internal static Review Read(string[] files,string account,DateTimeOffset now)
    {
        if(files.Length is <1 or >16)throw new InvalidDataException("Выберите от 1 до 16 JSON-снимков.");
        long total=0;var pages=new List<Ledger310.Page>();foreach(var file in files){
            if(new FileInfo(file).Length>8_000_000)throw new InvalidDataException("Снимок превышает 8 МБ.");
            var bytes=LedgerRecovery309.ReadBounded(file,Math.Min(8_000_000L,LedgerSync170.MaxBytes-total));total+=bytes.LongLength;if(total>LedgerSync170.MaxBytes)throw new InvalidDataException("Суммарный размер превышает 32 МиБ.");
            pages.Add(Parse(bytes,account,now));
        }
        return Merge(account,pages,now);
    }
    internal static void Tests()
    {
        const string id="76561198000000000";var now=DateTimeOffset.UtcNow;
        var row=new Ledger310.Row("1 Dec","Game","Purchase","$1.00"){TransactionId="1234567890123456789",AppIds=new[]{42,730}};
        var noId=row with{TransactionId=null};var page=new Ledger310.Page(id,now,new[]{row,noId},false);
        var other=page with{Rows=new[]{row with{AppIds=new[]{730,42}},row with{Total="$2.00"},noId},Truncated=true};
        var review=Merge(id,new[]{page,other},now);
        if(review.Rows.Length!=4||review.DuplicateCount!=1||review.ConflictCount!=1||review.PartialSnapshots!=1||review.Rows.Count(r=>r.State=="Конфликт квитанции")!=2||review.Rows.Count(r=>r.Receipt=="")!=2)throw new Exception("Evidence deduplication/conflicts");
        foreach(var bad in new[]{page with{SteamId="76561198000000001"},page with{CapturedAt=now.AddDays(1)},page with{Rows=new[]{row with{AppIds=new[]{0}}}}}){
            bool refused=false;try{Merge(id,new[]{page,bad},now);}catch(InvalidDataException){refused=true;}if(!refused)throw new Exception("Invalid evidence accepted");
        }
        bool missing=false;try{Parse(System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(page).Replace(",\"Truncated\":false","")),id,now);}catch(InvalidDataException){missing=true;}if(!missing)throw new Exception("Missing completeness flag");
        if(Parse(JsonSerializer.SerializeToUtf8Bytes(page),id,now).Rows.Single(r=>r.TransactionId!=null).TransactionId!=row.TransactionId)throw new Exception("Receipt precision");
    }
}
