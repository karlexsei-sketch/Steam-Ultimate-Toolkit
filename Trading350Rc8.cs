using System.IO;
using System.Text.Json;
using System.Globalization;
namespace SteamCardProfitScanner;

// Evidence is not a transaction: rendered history strings have no proven timezone or currency.
internal static class Trading350Rc8
{
    internal const string Format="SCPS-MarketHistory-1";
    internal sealed record Row(string RowId,string Date,string Item,string Game,string Price,string Direction);
    internal sealed record Capture(Row[] Rows,bool Truncated);
    internal sealed record Page(string Format,string SteamId,DateTimeOffset CapturedAt,Row[] Rows,bool Truncated);
    internal sealed record ReviewRow(Row Evidence,DateTimeOffset CapturedAt,string State)
    {
        public string Date=>Evidence.Date;public string Item=>Evidence.Item;public string Game=>Evidence.Game;public string Price=>Evidence.Price;public string Direction=>Evidence.Direction;public string RowId=>Evidence.RowId;
    }
    internal sealed record Review(ReviewRow[] Rows,int Duplicates,int Conflicts,int PartialPages);
    internal static bool IsMarketPage(string? source)=>Uri.TryCreate(source,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IdnHost=="steamcommunity.com"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.AbsolutePath.TrimEnd('/')=="/market";
    internal const string Script="""
(()=>{
 if(location.protocol!=='https:'||location.host!=='steamcommunity.com'||location.pathname.replace(/\/$/,'')!=='/market')return null;
 const host=document.querySelector('#tabContentsMyMarketHistory');
 if(!host||!host.getClientRects().length)return null;
 const rows=Array.from(host.querySelectorAll('.market_listing_row'));
 const get=(r,s)=>{const n=r.querySelectorAll(s);return n.length===1?(n[0].innerText||n[0].textContent||'').trim():'';};
 const out=[];let truncated=rows.length>1000;
 for(const r of rows.slice(0,1000)){
  if(!r.getClientRects().length){truncated=true;continue;}
  const id=r.id||'';
  const row={RowId:/^history_row_[A-Za-z0-9_-]{1,116}$/.test(id)?id:'',Date:get(r,'.market_listing_listed_date_combined')||get(r,'.market_listing_listed_date'),Item:get(r,'.market_listing_item_name'),Game:get(r,'.market_listing_game_name'),Price:get(r,'.market_listing_price'),Direction:get(r,'.market_listing_gainorloss')};
  if(!row.Date||!row.Item||!row.Price||Object.values(row).some(x=>x.length>4000)){truncated=true;continue;}
  out.push(row);
 }
 return {Rows:out,Truncated:truncated};
})()
""";
    static bool ValidId(string id)=>id==""||(id.Length<=128&&id.StartsWith("history_row_",StringComparison.Ordinal)&&id.Length>12&&id.Skip(12).All(c=>char.IsAsciiLetterOrDigit(c)||c=='_'||c=='-'));
    static void ValidateRows(Row[] rows)
    {
        if(rows==null||rows.Length>1000||rows.Any(r=>r==null||new[]{r.RowId,r.Date,r.Item,r.Game,r.Price,r.Direction}.Any(s=>s==null||s.Length>4000)||!ValidId(r.RowId)||string.IsNullOrWhiteSpace(r.Date)||string.IsNullOrWhiteSpace(r.Item)||string.IsNullOrWhiteSpace(r.Price)))throw new InvalidDataException("Некорректный снимок истории рынка.");
    }
    static T Decode<T>(byte[] bytes) where T:class
    {
        if(bytes.Length>8_000_000)throw new InvalidDataException("Снимок превышает 8 МБ.");
        using var doc=JsonDocument.Parse(LedgerRecovery309.NormalizeJson(bytes));var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!Ledger316.UniqueFields(root)||!root.TryGetProperty("Truncated",out var flag)||flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False))throw new InvalidDataException("Не подтверждён формат снимка.");
        return root.Deserialize<T>()??throw new InvalidDataException("Снимок отсутствует.");
    }
    internal static Page ParseCapture(string raw,string account,DateTimeOffset now)
    {
        if(!SteamIdentity142.Valid(account)||raw.Length>8_000_000)throw new InvalidDataException("Недопустимый аккаунт или размер снимка.");
        var capture=Decode<Capture>(System.Text.Encoding.UTF8.GetBytes(raw));ValidateRows(capture.Rows);
        var page=new Page(Format,account,now,capture.Rows,capture.Truncated);
        // Include envelope overhead in the exported size limit.
        if(JsonSerializer.SerializeToUtf8Bytes(page).Length>8_000_000)throw new InvalidDataException("Снимок превышает 8 МБ.");
        return page;
    }
    internal static Page ParsePage(byte[] bytes,string account,DateTimeOffset now)
    {
        var page=Decode<Page>(bytes);if(!SteamIdentity142.Valid(account)||page.Format!=Format||page.SteamId!=account||page.CapturedAt==default||page.CapturedAt>now.AddMinutes(5))throw new InvalidDataException("Другой SteamID, формат или время снимка.");ValidateRows(page.Rows);return page;
    }
    internal static Review Merge(string account,Page[] pages,DateTimeOffset now)
    {
        if(pages.Length is <1 or >16)throw new InvalidDataException("Выберите от 1 до 16 снимков.");
        var validated=pages.Select(p=>ParsePage(JsonSerializer.SerializeToUtf8Bytes(p),account,now)).ToArray();
        var all=validated.SelectMany(p=>p.Rows.Select(r=>(Row:r,p.CapturedAt))).ToArray();
        var conflicts=all.Where(x=>x.Row.RowId!="").GroupBy(x=>x.Row.RowId,StringComparer.Ordinal).Where(g=>g.Select(x=>x.Row).Distinct().Skip(1).Any()).Select(g=>g.Key).ToHashSet(StringComparer.Ordinal);
        var seen=new HashSet<Row>();var result=new List<ReviewRow>();int duplicates=0;
        foreach(var x in all){var r=x.Row;if(r.RowId!=""&&!seen.Add(r)){duplicates++;continue;}result.Add(new(r,x.CapturedAt,r.RowId==""?"Без ID строки":conflicts.Contains(r.RowId)?"Конфликт ID строки":"ID DOM (не ID сделки)"));}
        return new(result.ToArray(),duplicates,conflicts.Count,validated.Count(p=>p.Truncated));
    }
    internal static Review Read(string[] paths,string account,DateTimeOffset now)
    {
        if(paths.Length is <1 or >16)throw new InvalidDataException("Выберите от 1 до 16 снимков.");
        long remaining=LedgerSync170.MaxBytes;var pages=new List<Page>();foreach(var path in paths){var bytes=LedgerRecovery309.ReadBounded(path,remaining);remaining-=bytes.LongLength;pages.AddRange(Trading350Pages.Decode(bytes,account,now));if(pages.Count>Trading350Pages.MaxPages)throw new InvalidDataException("Максимум 16 страниц суммарно.");}return Merge(account,pages.ToArray(),now);
    }
    // An owner must provide a stable external transaction ID and normalized fields independently.
    // Do not use DOM row IDs, localized date/price strings or inferred +/- as financial evidence.
    internal static LedgerEntry Normalize(string account,ReviewRow evidence,string externalId,string date,string app,string currency,string kind,string amount,DateTimeOffset now)
    {
        if(evidence.State=="Конфликт ID строки"||externalId.StartsWith("history_row_",StringComparison.OrdinalIgnoreCase)||string.IsNullOrWhiteSpace(externalId))throw new InvalidDataException("Конфликт снимка или неподтверждённый внешний ID сделки.");
        if(!DateTimeOffset.TryParseExact(date,"O",CultureInfo.InvariantCulture,DateTimeStyles.None,out var at)||!int.TryParse(app,NumberStyles.None,CultureInfo.InvariantCulture,out int appId)||!Inventory210.Games.Any(g=>g.AppId==appId)||!decimal.TryParse(amount,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var total)||total<=0||total>1_000_000_000m||total*100!=decimal.Truncate(total*100))throw new InvalidDataException("Нужны подтверждённые ISO-дата с часовым поясом, AppID и сумма с точкой (до двух десятичных знаков).");
        var row=evidence.Evidence;var entry=new LedgerEntry(LedgerSync170.ExternalId304(account,"SteamMarket",externalId),at,appId,row.Item,currency,kind,total,"Подтверждено пользователем по истории Steam; DOM="+row.RowId);
        LedgerSync170.Validate(entry,now);return entry;
    }
    internal static void Tests()
    {
        const string account="76561198000000000";var now=DateTimeOffset.UtcNow;var row=new Row("history_row_123_1","1 Dec","Item","CS2","$1.00","+");var noId=row with{RowId=""};
        void Check(bool ok,string name){if(!ok)throw new Exception("Market history RC8: "+name);}
        void Reject(Action act){try{act();}catch(InvalidDataException){return;}throw new Exception("Unsafe market evidence accepted");}
        var page=ParseCapture(JsonSerializer.Serialize(new Capture(new[]{row,noId},false)),account,now);
        Check(IsMarketPage("https://steamcommunity.com/market/")&&!IsMarketPage("https://steamcommunity.com.evil.example/market/")&&!IsMarketPage("https://steamcommunity.com/market/listings/730/x"),"scope");
        var review=Merge(account,new[]{page,page with{Rows=new[]{row,row with{Price="$2.00"},noId},Truncated=true}},now);
        Check(review.Rows.Length==4&&review.Conflicts==1&&review.Duplicates==1&&review.PartialPages==1,"conflicts and no-ID rows");
        Reject(()=>Merge(account,new[]{page with{SteamId="76561198000000001"}},now));Reject(()=>Merge(account,new[]{page with{Rows=new[]{row with{RowId="bad"}}}},now));
        var good=Merge(account,new[]{page},now).Rows[0];var date=now.AddDays(-1).ToString("O",CultureInfo.InvariantCulture);
        LedgerEntry Make(ReviewRow r,string id="trade-123",string amount="1.00")=>Normalize(account,r,id,date,"730","USD","Покупка",amount,now);
        var entry=Make(good);Check(entry.Amount==1m&&entry.Id==Make(good).Id,"normalized stable transaction");
        Reject(()=>Make(good,"history_row_123_1"));Reject(()=>Make(good,amount:"1.001"));Reject(()=>Make(review.Rows.First(x=>x.State=="Конфликт ID строки")));
        Check(LedgerSync170.Compare(account,new[]{entry},new(account,new[]{Make(good)}),now).Identical==1,"idempotent import");
        var other=Make(good,"trade-124","2.00");var plan=LedgerSync170.Compare(account,new[]{entry},new(account,new[]{entry,other,other}),now);
        Check(plan.Identical==2&&LedgerBatch306.MergeChecked(new[]{entry},plan.Added).SequenceEqual(new[]{entry,other}),"confirmed batch import");
        Reject(()=>LedgerSync170.Compare(account,new[]{entry},new(account,new[]{other,entry with{Amount=3m}}),now));
    }
}
