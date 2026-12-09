using System.IO;
namespace SteamCardProfitScanner;

internal static class Ledger315
{
    internal static void Validate(Ledger310.Row[] rows)
    {
        if(rows.Any(r=>r.AppIds is { } ids&&(ids.Length>100||ids.Any(id=>id<=0)||ids.Distinct().Count()!=ids.Length)))throw new InvalidDataException("Некорректные ссылки AppID в истории покупок.");
    }
    // Keep all evidence; do not choose an arbitrary amount or collapse distinct rows.
    internal static int Conflicts(Ledger310.Row[] rows)=>rows.Where(r=>r.TransactionId!=null).GroupBy(r=>r.TransactionId!,StringComparer.Ordinal).Count(g=>g.Select(r=>(r.Date,r.Items,r.Type,r.Total,string.Join(",",(r.AppIds??Array.Empty<int>()).OrderBy(i=>i)))).Distinct().Count()>1);
    internal static void Tests()
    {
        const string account="76561198000000000";var now=DateTimeOffset.UtcNow;
        const string row="{\"Date\":\"1 Dec\",\"Items\":\"Game\",\"Type\":\"Purchase\",\"Total\":\"$1.00\",\"TransactionId\":\"1234567890123456789\",\"AppIds\":[42,730]}";
        Ledger310.Page Parse(string rows)=>Ledger310.Parse("{\"Rows\":["+rows+"],\"Truncated\":false}",account,now);
        var page=Parse(row);if(page.Rows.Single().AppIds?.SequenceEqual(new[]{42,730})!=true)throw new Exception("AppID hints roundtrip");
        foreach(var bad in new[]{"[0]","[-1]","[42,42]","["+string.Join(",",Enumerable.Range(1,101))+"]"}){
            bool refused=false;try{Parse(row.Replace("[42,730]",bad));}catch(InvalidDataException){refused=true;}if(!refused)throw new Exception("Invalid AppID hints accepted");
        }
        if(Conflicts(Parse(row+","+row).Rows)!=0||Conflicts(Parse(row+","+row.Replace("$1.00","$2.00")).Rows)!=1||Conflicts(Parse(row+","+row.Replace("[42,730]","[730,42]")).Rows)!=0)throw new Exception("Receipt conflicts");
        if(Parse(row.Replace(",\"AppIds\":[42,730]","")).Rows.Single().AppIds!=null)throw new Exception("Legacy evidence compatibility");
    }
}
