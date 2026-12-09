using System.IO;
using System.Runtime.CompilerServices;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SteamCardProfitScanner;

public record StoreGame(int AppId, string Name, string Currency, long Price, int SetSize);
public record Result(int AppId, string Name, string Country, string Currency, decimal GamePrice, int Drops, decimal Revenue, decimal Profit, decimal MinimumProfit, int MinListings, string Status, string Store, string Market);
public static class ProfitCalculator
{
    // Values are in hundredths of the wallet currency, including JPY/KRW.
    // Configurable fee assumptions; not a promise of the exact Steam payout.
    public static long Net(long gross, long minFee = 1)
    {
        if (gross <= 0 || minFee < 1) return 0;
        long lo = 0, hi = gross;
        while (lo < hi)
        {
            long mid = lo + (hi - lo + 1) / 2;
            decimal total = mid + Math.Max(minFee, Math.Floor(mid * .05m)) + Math.Max(minFee, Math.Floor(mid * .10m));
            if (total <= gross) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

}
public static class Currencies
{
    public static readonly Dictionary<string,int> Ids = new() { ["USD"]=1,["GBP"]=2,["EUR"]=3,["CHF"]=4,["RUB"]=5,["PLN"]=6,["BRL"]=7,["JPY"]=8,["NOK"]=9,["IDR"]=10,["MYR"]=11,["PHP"]=12,["SGD"]=13,["THB"]=14,["VND"]=15,["KRW"]=16,["UAH"]=18,["MXN"]=19,["CAD"]=20,["AUD"]=21,["NZD"]=22,["CNY"]=23,["INR"]=24,["CLP"]=25,["PEN"]=26,["COP"]=27,["ZAR"]=28,["HKD"]=29,["TWD"]=30,["SAR"]=31,["AED"]=32,["ILS"]=35,["KZT"]=37,["KWD"]=38,["QAR"]=39,["CRC"]=40,["UYU"]=41 };
    // Strict currency markers: ambiguous bare $, ¥, kr etc. are not accepted.
    static readonly Dictionary<string,string> Markers = new() { ["EUR"]="€",["GBP"]="£",["RUB"]="₽|руб",["PLN"]="zł",["BRL"]="R\\$",["IDR"]="Rp",["MYR"]="RM",["PHP"]="₱",["THB"]="฿",["VND"]="₫",["KRW"]="₩",["UAH"]="₴",["INR"]="₹",["ILS"]="₪",["KZT"]="₸",["CRC"]="₡",["HKD"]="HK\\$",["TWD"]="NT\\$",["SGD"]="(?<![A-Z])S\\$",["USD"]="US\\$",["CAD"]="CDN\\$|CA\\$",["AUD"]="AU\\$|(?<![A-Z])A\\$",["NZD"]="NZ\\$" };
    public static bool Matches(string text,string currency) => Regex.IsMatch(text, $@"(?<![A-Z]){Regex.Escape(currency)}(?![A-Z])", RegexOptions.IgnoreCase) || (Markers.TryGetValue(currency,out var p) && Regex.IsMatch(text,p,RegexOptions.IgnoreCase));
    public static string[] Countries => CultureInfo.GetCultures(CultureTypes.SpecificCultures).Select(c => { try { return new RegionInfo(c.Name).TwoLetterISORegionName; } catch { return ""; } }).Where(s=>Regex.IsMatch(s,"^[A-Z]{2}$")).Distinct().Order().ToArray();
}
public sealed class SteamAccessException(string message,int? httpStatus=null) : Exception(message) { public int? HttpStatus {get;}=httpStatus; }
public sealed partial class SteamParser : IDisposable
{
    static readonly HttpClient http = CreateHttp151();
    static HttpClient CreateHttp151(){var client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(25)};client.DefaultRequestHeaders.UserAgent.ParseAdd("SteamCardProfitScanner/"+Stability130.Version154);return client;}
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,(DateTime Time,string Json)> cache = new();
    readonly Dictionary<string,int> suggestedBatch = new();
    public int SuggestBatch(string currency)=>suggestedBatch.GetValueOrDefault(currency,10);
    public int Requests { get; private set; }
    public int Cached { get; private set; }
    public int NoPrice { get; private set; }
    public int OwnedSkipped { get; private set; }
    public int BlockedSkipped { get; private set; }
    public int Discovered { get; private set; }
    public string Detail { get; private set; } = "";
    public void ResetCounters(){Requests=Cached=NoPrice=Discovered=OwnedSkipped=BlockedSkipped=0;rates.Clear();}
    public Action<string>? Log {get;set;}
    readonly string diskCache=Path.Combine(LocalState.Folder,"http-cache-v1");
    static readonly object diskMaintenance300=new();
    static DateTime nextMaintenance300;
    public SteamParser() { MaintainDiskCache300(); }
    void MaintainDiskCache300()
    {
        lock(diskMaintenance300){var now=DateTime.UtcNow;if(now<nextMaintenance300)return;nextMaintenance300=now.AddMinutes(1);
            try{Directory.CreateDirectory(diskCache);PruneDisk300(diskCache,now);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    // Only derived cache files with our exact hashed names. Ignore links and unrelated data.
    internal static void PruneDisk300(string folder,DateTime now)
    {
        long bytes=0;int count=0;
        foreach(var f in new DirectoryInfo(folder).EnumerateFiles("*.json").Where(f=>Regex.IsMatch(f.Name,@"\A[0-9A-F]{64}\.json\z")&&(f.Attributes&FileAttributes.ReparsePoint)==0).OrderByDescending(f=>f.LastWriteTimeUtc)){
            try{if(f.LastWriteTimeUtc>now||now-f.LastWriteTimeUtc>TimeSpan.FromMinutes(10)||count>=128||f.Length>64L*1024*1024-bytes)f.Delete();else{bytes+=f.Length;count++;}}catch(FileNotFoundException){}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    string CacheFile(string url)=>Path.Combine(diskCache,System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url)))+".json");
    // A bounded stripe pool coalesces identical cacheable public requests across modules.
    // Explicit live scans/order books bypass the cache, retaining original semantics.
    static readonly SemaphoreSlim[] requestGates151=Enumerable.Range(0,64).Select(_=>new SemaphoreSlim(1,1)).ToArray();
    async Task<JsonDocument> Get(string url,CancellationToken ct,bool fresh=false,string? referer=null,Action<JsonDocument>? validate=null)
    {
        if(fresh||referer!=null||!SteamCore160.CanCache(new Uri(url)))return await GetCore151(url,ct,true,referer,validate);
        var gate=requestGates151[(int)((uint)StringComparer.Ordinal.GetHashCode(url)% (uint)requestGates151.Length)];await gate.WaitAsync(ct);
        try{return await GetCore151(url,ct,false,referer,validate);}finally{gate.Release();}
    }
    async Task<JsonDocument> GetCore151(string url,CancellationToken ct,bool fresh,string? referer,Action<JsonDocument>? validate)
    {
        ct.ThrowIfCancellationRequested();
        var uri=new Uri(url); string host=uri.Host;
        if(!SteamIdentity142.Trusted(uri.AbsoluteUri)||host!="steamcommunity.com"&&host!="store.steampowered.com")throw new InvalidOperationException("Only Steam HTTPS endpoints allowed");
        var file=CacheFile(url);
        JsonDocument Validated(string raw){var parsed=JsonDocument.Parse(raw);try{validate?.Invoke(parsed);return parsed;}catch{parsed.Dispose();throw;}}
        void Invalidate(){cache.TryRemove(url,out _);try{if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)==0)File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}}
        if(!fresh&&cache.TryGetValue(url,out var hit)&&SteamCore160.CacheAge(hit.Time,DateTimeOffset.UtcNow,TimeSpan.FromMinutes(10))){
            try{var doc=Validated(hit.Json);Cached++;SteamCore160.CacheHit(host);return doc;}
            catch(Exception e)when(e is JsonException or InvalidDataException){Invalidate();Log?.Invoke("Steam contract: invalid cached response discarded.");}
        }
        try{if(!fresh&&File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)==0&&SteamCore160.CacheAge(File.GetLastWriteTimeUtc(file),DateTimeOffset.UtcNow,TimeSpan.FromMinutes(10))&&new FileInfo(file).Length<8_000_000){var doc=Validated(await File.ReadAllTextAsync(file,ct));Cached++;SteamCore160.CacheHit(host);return doc;}}
        catch(Exception e)when(e is JsonException or InvalidDataException){Invalidate();Log?.Invoke("Steam contract: invalid disk response discarded.");}
        catch(Exception e)when(e is IOException or UnauthorizedAccessException){Log?.Invoke("Cache read: "+e.GetType().Name);}
        for(int attempt=0;;attempt++)
        {
            Requests++;
            try{
                using var req=new HttpRequestMessage(HttpMethod.Get,uri);
                req.Headers.Accept.ParseAdd("application/json");
                if(uri.AbsolutePath=="/market/actions") { req.Headers.TryAddWithoutValidation("x-valve-request-type","queryAction"); req.Headers.Referrer=new Uri("https://steamcommunity.com/market/"); }
                if(referer!=null){req.Headers.Referrer=new Uri(referer);req.Headers.TryAddWithoutValidation("x-valve-request-type","queryAction");}
                using var requestTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);requestTimeout.CancelAfter(TimeSpan.FromSeconds(25));
                var bounded=await SteamLimits121.ReadBounded300(http,req,16_000_000,requestTimeout.Token);
                using var r=bounded.Response;
                Log?.Invoke($"HTTP {(int)r.StatusCode} {host}{SteamLimits121.Endpoint(uri)}");
                if(attempt<2&&((int)r.StatusCode is 502 or 504)){Log?.Invoke("Temporary HTTP error; retry "+(attempt+1));await Task.Delay(TimeSpan.FromSeconds(5*(attempt+1)),ct);continue;}
                if(!r.IsSuccessStatusCode)throw SteamLimits121.Failure(uri,(int)r.StatusCode);
                string raw=new System.Text.UTF8Encoding(false,true).GetString(bounded.Body).TrimStart('\ufeff');
                JsonDocument parsed;
                try { parsed=Validated(raw); } catch(JsonException){ throw new SteamAccessException($"{host}{uri.AbsolutePath}: вместо JSON получен другой формат."); }
                if(!fresh&&referer==null&&SteamCore160.CanCache(uri)){
                if(cache.Count>=64)foreach(var expired in cache.OrderBy(x=>x.Value.Time).Take(16).ToArray())cache.TryRemove(expired.Key,out _);if(raw.Length<=256_000)cache[url]=(DateTime.UtcNow,raw);
                try{if(raw.Length<4_000_000){Directory.CreateDirectory(diskCache);var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,raw);File.Move(temp,file,true);MaintainDiskCache300();}finally{try{File.Delete(temp);}catch{}}}}catch(Exception e){Log?.Invoke("Cache write: "+e.Message);}
                }
                return parsed;
            }catch(Exception e) when(attempt<2&&!ct.IsCancellationRequested&&(e is HttpRequestException||e is OperationCanceledException)){
                Log?.Invoke($"Temporary network error: {e.Message}; retry {attempt+1}");await Task.Delay(TimeSpan.FromSeconds(5*(attempt+1)),ct);
            }
        }
    }
    public static string StorePage(int id,string country) => $"https://store.steampowered.com/app/{id}/?cc={Uri.EscapeDataString(country.Trim().ToLowerInvariant())}";
    public static string MarketPage(int id) => $"https://steamcommunity.com/market/search?appid=753&category_Game=app_{id}&category_item_class=item_class_2&category_cardborder=cardborder_0";
    public void Dispose() { /* Shared cookie-free client lives for the application process. */ }
    static bool TryPrice(JsonElement root,int id,out string currency,out long price)=>StoreContract404.Price(root,id,out currency,out price);
    public async IAsyncEnumerable<StoreGame> FindGames(string country,int count,bool discountsOnly,[EnumeratorCancellation] CancellationToken ct,IReadOnlySet<int>? owned=null,IReadOnlySet<int>? blocked=null,Func<StoreGame,decimal>? priority=null)
    {
        var ids=new HashSet<int>();int start=0,paid=0;
        while(count==0 || paid<count)
        {
            StoreContract404.Page? parsedPage=null;
            using var doc=await Get($"https://store.steampowered.com/search/results/?query&start={start}&count=50&category1=998&category2=29&cc={country}&l=english&infinite=1&sort_by=Price_ASC&hidef2p=1{(discountsOnly?"&specials=1":"")}",ct,validate:d=>{parsedPage=StoreContract404.Parse(d.RootElement,start);});
            var contract=parsedPage??throw new InvalidDataException("Каталог Steam не проверен.");
            var page=new Dictionary<int,string>();int newIds=0;
            foreach(var row in contract.Rows)
            {
                int id=row.AppId;if(!ids.Add(id))continue;
                Discovered++;newIds++;
                if(owned?.Contains(id)==true){OwnedSkipped++;continue;}
                if(blocked?.Contains(id)==true){BlockedSkipped++;continue;}
                page[id]=row.Name;
            }
            if(contract.Rows.Length>0&&newIds==0)throw new InvalidDataException("Steam повторил страницу каталога.");
            if(page.Count==0)
            {
                start+=50;
                if(start>=contract.Total)yield break;
                continue;
            }
            // Steam appdetails accepts multiple appids when filters=price_overview.
            // Missing entries are skipped with a counter, not treated as free or zero.
            string url=$"https://store.steampowered.com/api/appdetails?appids={string.Join(",",page.Keys)}&filters=price_overview&cc={country}&l=english";
            using var prices=await Get(url,ct,validate:d=>{if(d.RootElement.ValueKind!=JsonValueKind.Object||!Store3110.UniqueJson(d.RootElement)||!page.Keys.Any(id=>d.RootElement.TryGetProperty(id.ToString(CultureInfo.InvariantCulture),out _)))throw new InvalidDataException("Пакетный ответ магазина не содержит подтверждённых AppID.");});
            var priceRoot=prices.RootElement;
            var games=new List<StoreGame>();
            foreach(var (id,name) in page)
            {
                if(!TryPrice(priceRoot,id,out string currency,out long price)){NoPrice++;continue;}
                games.Add(new(id,name,currency,price,0));
            }
            var eligible=games.OrderBy(g=>g.Price).Take(count==0?int.MaxValue:Math.Max(0,count-paid));
            foreach(var game in priority==null?eligible:eligible.OrderByDescending(priority).ThenBy(g=>g.Price))
            {
                yield return game;paid++;
                if(count>0&&paid>=count)yield break;
            }
            start+=50;
            if(start>=contract.Total)yield break;
        }
    }
    readonly Dictionary<(int,string),(DateTime Time,CardQuote? Quote)> quotes=new();
    readonly Dictionary<string,decimal> rates=new();
    public static string BuildSearch(int[] ids,int currency,int start)
    {
        var arg=new {appid=753,strQuery="",filters=new Dictionary<string,string[]>{{"Game",ids.Select(i=>$"app_{i}").ToArray()},{"item_class",new[]{"item_class_2"}},{"cardborder",new[]{"cardborder_0"}}},accessoryFilters=new Dictionary<string,string[]>(),propertyFilters=new Dictionary<string,string[]>(),price=new {eCurrency=currency},start,count=100,sort=1,direction=1};
        return "https://steamcommunity.com/market/actions?q=Search&qp="+Uri.EscapeDataString(JsonSerializer.Serialize(new[]{arg}))+"&l=english";
    }
    static JsonElement FindEnvelope(JsonElement e,int depth=0)
    {
        if(depth>8)return default;
        if(e.ValueKind==JsonValueKind.Object){if(e.TryGetProperty("results",out var r)&&r.ValueKind==JsonValueKind.Array&&e.TryGetProperty("total_count",out _))return e;foreach(var p in e.EnumerateObject()){var found=FindEnvelope(p.Value,depth+1);if(found.ValueKind!=JsonValueKind.Undefined)return found;}}
        if(e.ValueKind==JsonValueKind.Array)foreach(var p in e.EnumerateArray()){var found=FindEnvelope(p,depth+1);if(found.ValueKind!=JsonValueKind.Undefined)return found;}
        return default;
    }
    static string Text(JsonElement e,string name)=>e.TryGetProperty(name,out var v)?v.ToString():"";
    static bool Integer(JsonElement e,string name,out long value)=>long.TryParse(Text(e,name),NumberStyles.Integer,CultureInfo.InvariantCulture,out value);
    public static long ParseMoney(string text,string currency)
    {
        // English-language Steam price display, currency must be explicit or supplied by response enum.
        if(currency=="USD" && text.TrimStart().StartsWith("$")){} else if(!Currencies.Matches(text,currency))throw new InvalidDataException("Не подтверждена валюта цены: "+currency+" / "+text);
        var m=Regex.Match(text,@"\d[\d,.\s\u00a0\u202f]*"); if(!m.Success)throw new InvalidDataException("Цена не распознана.");
        string n=Regex.Replace(m.Value,@"\s","").TrimEnd('.',',');
        if(n.Contains('.')&&n.Contains(',')){if(n.LastIndexOf(',')>n.LastIndexOf('.'))n=n.Replace(".","").Replace(',','.');else n=n.Replace(",","");}
        else if(n.Contains(',')){int pos=n.LastIndexOf(',');if(n.Length-pos-1==2)n=n.Replace(',','.');else n=n.Replace(",","");}
        if(!decimal.TryParse(n,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var x)||x<0)throw new InvalidDataException("Цена не распознана: "+text);
        return checked((long)Math.Round(x*100,0,MidpointRounding.AwayFromZero));
    }
    static string CurrencyCode(long id)=>Currencies.Ids.FirstOrDefault(kv=>kv.Value==id).Key??throw new InvalidDataException("Неизвестный код валюты Steam: "+id);
    static (int Id,string Hash,string Currency,long Gross,int Listings) ReadRow(JsonElement row,HashSet<int> requested)
    {
        string hash=Text(row,"strHash");if(string.IsNullOrEmpty(hash))hash=Text(row,"market_hash_name");
        var match=Regex.Match(hash,@"^(\d+)-");
        if(!match.Success||!int.TryParse(match.Groups[1].Value,out int id)||!requested.Contains(id))throw new InvalidDataException("Steam вернул предмет вне фильтра игр: "+hash);
        if(hash.Contains("(Foil",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Steam вернул фольгированную карточку: "+hash);
        if(!Integer(row,"eCurrency",out long curr))throw new InvalidDataException("Steam не указал валюту строки.");
        string currency=CurrencyCode(curr);
        long gross;
        if(Integer(row,"unMinSellPrice",out long rawPrice)&&rawPrice>0)gross=rawPrice;
        else if(Integer(row,"unMinSellSubtotal",out rawPrice)&&rawPrice>0)gross=rawPrice;
        else {string display=Text(row,"strMinSellSubtotal");if(string.IsNullOrWhiteSpace(display))display=Text(row,"strMinSellPrice");if(string.IsNullOrWhiteSpace(display))throw new InvalidDataException("Нет цены карточки: "+hash);gross=ParseMoney(display,currency);}
        long count=0;foreach(string k in new[]{"unQuantity","unSellCount","sell_listings","unListingCount","unNumListings"})if(Integer(row,k,out count))break;
        if(gross<=0)throw new InvalidDataException("Нулевая цена: "+hash);
        return(id,hash,currency,gross,(int)Math.Clamp(count,0,int.MaxValue));
    }
    public async Task<Dictionary<int,CardQuote?>> GetQuotes(int[] ids,string currency,CancellationToken ct)
    {
        if(!Currencies.Ids.TryGetValue(currency,out int cur))throw new InvalidDataException("Steam Market не поддерживает валюту "+currency);
        foreach(int id in ids.Distinct()){
            if(quotes.TryGetValue((id,currency),out var memory)&&DateTime.UtcNow-memory.Time<TimeSpan.FromMinutes(10))continue;
            var saved=LocalState.Read<CardQuote>($"quotes-v10/{id}-{currency}.json");
            if(saved!=null&&DateTimeOffset.UtcNow-saved.Updated<TimeSpan.FromMinutes(10)&&saved.Updated<=DateTimeOffset.UtcNow&&saved.Prices is {Length:>=2}&&saved.Prices.All(x=>x>0)&&saved.Hashes?.Length==saved.Prices.Length&&saved.Rate>0&&Currencies.Ids.ContainsKey(saved.Currency))quotes[(id,currency)]=(saved.Updated.UtcDateTime,saved);
        }
        var needed=ids.Distinct().Where(id=>!quotes.TryGetValue((id,currency),out var hit)||DateTime.UtcNow-hit.Time>=TimeSpan.FromMinutes(hit.Quote==null?2:10)).ToArray();
        Cached+=ids.Length-needed.Length;
        if(needed.Length>0)
        {
            var wanted=needed.ToHashSet();var rows=new Dictionary<string,(int Id,string Hash,string Currency,long Gross,int Listings)>();int start=0;long total=-1;
            do {
                using var doc=await Get(BuildSearch(needed,cur,start),ct);
                var env=FindEnvelope(doc.RootElement);
                if(env.ValueKind==JsonValueKind.Undefined || !Integer(env,"total_count",out long nextTotal)||nextTotal<0||nextTotal>5000){Log?.Invoke("Ответ Steam (до 1200 символов): "+doc.RootElement.GetRawText()[..Math.Min(doc.RootElement.GetRawText().Length,1200)]);throw new InvalidDataException("Неизвестный формат ответа Steam Market. См. журнал.");}
                if(total>=0&&total!=nextTotal)throw new InvalidDataException("Число результатов изменилось при пагинации; повторите позже.");total=nextTotal;
                var list=env.GetProperty("results");int n=list.GetArrayLength();
                if(n==0&&start<total)throw new InvalidDataException("Пустая страница Steam Market.");
                foreach(var row in list.EnumerateArray()){
                    try{var q=ReadRow(row,wanted);if(!rows.TryAdd(q.Hash,q))throw new InvalidDataException("Повтор предмета: "+q.Hash);}
                    catch(InvalidDataException e){Log?.Invoke("Строка Steam: "+row.GetRawText()[..Math.Min(row.GetRawText().Length,1200)]);throw new InvalidDataException(e.Message,e);}
                }
                start+=n; if(start>total)throw new InvalidDataException("Несогласованное число результатов Steam Market.");
            }while(start<total);
            // Adjust only from a complete, validated response; keep original max batch and rate limits.
            if(needed.Length>=2){int next=total>100?Math.Max(2,needed.Length/2):total<70?Math.Min(10,needed.Length+1):needed.Length;suggestedBatch[currency]=next;}
            foreach(int id in needed){var r=rows.Values.Where(x=>x.Id==id).ToArray();if(r.Length<2){quotes[(id,currency)]=(DateTime.UtcNow,null);continue;}
                if(r.Select(x=>x.Currency).Distinct().Count()!=1)throw new InvalidDataException("Разные валюты карточек одной игры.");
                string from=r[0].Currency;decimal rate=await Rate(from,currency,ct);
                var quote=new CardQuote(r.Select(x=>x.Gross).ToArray(),r.Min(x=>x.Listings),from,rate,DateTimeOffset.UtcNow,r.Select(x=>x.Hash).ToArray());
                quotes[(id,currency)]=(DateTime.UtcNow,quote);
                try{LocalState.Write($"quotes-v10/{id}-{currency}.json",quote);}catch(Exception e){Log?.Invoke("Quote cache: "+e.Message);}
            }
        }
        return ids.Distinct().ToDictionary(id=>id,id=>quotes[(id,currency)].Quote);
    }
    async Task<decimal> Rate(string from,string to,CancellationToken ct)
    {
        if(from==to)return 1m; string key=from+"/"+to;if(rates.TryGetValue(key,out var hit))return hit;
        async Task<long> RefPrice(string c){using var d=await Get($"https://steamcommunity.com/market/priceoverview/?appid=440&currency={Currencies.Ids[c]}&market_hash_name={Uri.EscapeDataString("Mann Co. Supply Crate Key")}",ct);var r=d.RootElement;var p=Text(r,"median_price");if(string.IsNullOrWhiteSpace(p))throw new InvalidDataException("Steam не вернул медианную цену для курса "+c);return ParseMoney(p,c);}
        long a=await RefPrice(from),b=await RefPrice(to);if(a<=0||b<=0)throw new InvalidDataException("Steam не вернул курс "+key);decimal rate=(decimal)b/a;rates[key]=rate;Log?.Invoke($"Оценочный курс Steam {key}: {rate}");return rate;
    }
    public static Result? EvaluateQuote(StoreGame game,string country,CardQuote? q,long minFee)
    {
        if(q==null||q.Prices.Length<2||game.Price<=0)return null;
        var net=q.Prices.Select(v=>ProfitCalculator.Net((long)Math.Floor(v*q.Rate),minFee)).ToArray();int drops=(net.Length+1)/2;
        decimal revenue=net.Average(v=>(decimal)v)*drops/100m,cost=game.Price/100m;
        string status=$"Оценка по {net.Length} рыночным типам; {q.Currency}{(q.Currency!=game.Currency?" → "+game.Currency+" (курс Steam ≈)":"")}; минимум комиссии задан вручную";
        return new Result(game.AppId,game.Name,country,game.Currency,cost,drops,Math.Round(revenue,2),Math.Round(revenue-cost,2),Math.Round(net.Min()*drops/100m-cost,2),q.Listings,status,StorePage(game.AppId,country),MarketPage(game.AppId));
    }
}
public record CardQuote(long[] Prices,int Listings,string Currency,decimal Rate,DateTimeOffset Updated,string[]? Hashes=null);
