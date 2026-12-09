using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
namespace SteamCardProfitScanner;

internal static class StoreCompare221
{
    internal sealed record Shop(string Name,string Site);
    internal sealed record Offer(Guid Id,int AppId,string Shop,string Product,string Kind,string Region,decimal Price,string Currency,string Url,string Source,DateTimeOffset At){public string? DeclaredRegion{get;init;}}
    internal sealed record Rates(DateTimeOffset At,DateTimeOffset Next,Dictionary<string,decimal> Values);
    internal sealed record Row(string Store,string Product,string Type,string Region,decimal Original,string Currency,decimal? RUB,decimal? UAH,decimal? KZT,decimal? USD,string Source,DateTimeOffset At,Guid Id,string Url);
    internal static readonly string[] Currencies={"RUB","UAH","KZT","USD"};
    internal static readonly string[] Kinds={"Ключ Steam","Подарок Steam","Аккаунт (не эквивалент ключу)","Другое / не уточнено"};
    internal static readonly Shop[] Shops={new("SteamBuy","https://steambuy.com/"),new("Zaka-Zaka","https://zaka-zaka.com/"),new("Steam-account.ru","https://steam-account.ru/"),new("IGM.GG","https://igm.gg/"),new("GabeStore","https://gabestore.ru/"),new("Playerok","https://playerok.com/steam/games"),new("SteamPay","https://steampay.com/"),new("KupiKod","https://steam.kupikod.com/ru-ru"),new("GGsel","https://ggsel.net/"),new("Plati.Market","https://plati.market/")};
    static readonly HttpClient client=new(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=System.Net.DecompressionMethods.GZip|System.Net.DecompressionMethods.Deflate|System.Net.DecompressionMethods.Brotli}){Timeout=System.Threading.Timeout.InfiniteTimeSpan};
    static readonly SemaphoreSlim rateGate=new(1,1);
    const string Cache="fx-rates221.json";
    static DateTimeOffset nextTry;
    static bool Valid(Rates? r,DateTimeOffset now)=>r!=null&&r.Values!=null&&r.At<=now.AddMinutes(5)&&r.At>=now.AddDays(-7)&&r.Next>r.At&&r.Next<=r.At.AddDays(3)&&Currencies.All(c=>r.Values.TryGetValue(c,out var v)&&v>=0.000001m&&v<1000000)&&r.Values["USD"]==1;
    internal static Rates? Cached()=>LocalState.Read<Rates>(Cache) is {} r&&Valid(r,DateTimeOffset.UtcNow)?r:null;
    internal static Rates ParseRates(JsonElement root,DateTimeOffset now)
    {
        if(root.GetProperty("result").GetString()!="success"||root.GetProperty("base_code").GetString()!="USD")throw new InvalidDataException("Ответ сервиса курсов не подтверждён.");
        var at=DateTimeOffset.FromUnixTimeSeconds(root.GetProperty("time_last_update_unix").GetInt64());var next=DateTimeOffset.FromUnixTimeSeconds(root.GetProperty("time_next_update_unix").GetInt64());var data=root.GetProperty("rates");
        var values=data.EnumerateObject().Where(x=>x.Name.Length==3&&x.Value.ValueKind==JsonValueKind.Number&&x.Value.TryGetDecimal(out var value)&&value>=0.000001m&&value<1000000).ToDictionary(x=>x.Name,x=>x.Value.GetDecimal());var r=new Rates(at,next,values);return Valid(r,now)?r:throw new InvalidDataException("Неполные или устаревшие курсы валют.");
    }
    internal static async Task<Rates> RefreshRates(CancellationToken ct)
    {
        await rateGate.WaitAsync(ct);try{var old=Cached();var now=DateTimeOffset.UtcNow;if(old!=null&&old.Next>now)return old;if(nextTry>now)throw new InvalidDataException("Повторная проверка курса доступна через час.");nextTry=now.AddHours(1);
            var text=await Fetch(new Uri("https://open.er-api.com/v6/latest/USD"),ct,200000);using var d=JsonDocument.Parse(text);var r=ParseRates(d.RootElement,DateTimeOffset.UtcNow);LocalState.Write(Cache,r);return r;
        }finally{rateGate.Release();}
    }
    internal static decimal? Convert(decimal price,string from,string to,Rates? r)
    {if(price<0||price>1000000000m||string.IsNullOrWhiteSpace(from)||!Currencies.Contains(to))return null;if(from==to)return price;if(r==null||!r.Values.TryGetValue(from,out var a)||!r.Values.TryGetValue(to,out var b)||a<0.000001m||a>=1000000m||b<0.000001m||b>=1000000m)return null;return Math.Round(price/a*b,2,MidpointRounding.AwayFromZero);}
    internal static Uri ProductUri(Shop shop,string url)
    {if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo.Length!=0||u.IdnHost.TrimEnd('.')!=u.IdnHost||!HostMatches(shop,u)||u.AbsolutePath=="/")throw new InvalidDataException("Укажите HTTPS-ссылку на конкретный товар выбранной площадки.");return u;}
    static bool HostMatches(Shop shop,Uri u){var host=new Uri(shop.Site).IdnHost;return u.IdnHost.Equals(host,StringComparison.OrdinalIgnoreCase)||u.IdnHost.Equals("www."+host,StringComparison.OrdinalIgnoreCase);}
    internal sealed class StoreHttpException(string message,int code):IOException(message){internal int Code=>code;}
    internal static async Task<string> Fetch(Uri uri,CancellationToken ct,int max,string? json=null,int timeoutSeconds=40,Func<Uri,bool>? allowedProductPath=null)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        string Host(Uri u)=>u.IdnHost.StartsWith("www.",StringComparison.OrdinalIgnoreCase)?u.IdnHost[4..]:u.IdnHost;
        var original=uri;
        try{for(int i=0;i<4;i++){
            if(allowedProductPath!=null&&!allowedProductPath(uri))throw new InvalidDataException("Ссылка ведёт на неподтверждённую платформу.");
            using var req=new HttpRequestMessage(json==null?HttpMethod.Get:HttpMethod.Post,uri);req.Headers.UserAgent.ParseAdd("SteamCardProfitScanner/"+Stability130.Version154);
            if(json!=null){req.Content=new StringContent(json,System.Text.Encoding.UTF8,"application/json");req.Headers.TryAddWithoutValidation("x-igm-app","igm");req.Headers.TryAddWithoutValidation("x-igm-locale","ru");}
            if(uri.IdnHost=="steambuy.com"&&uri.AbsolutePath=="/sb/api/catalog/live")req.Headers.TryAddWithoutValidation("X-Requested-With","XMLHttpRequest");
            var read=await SteamLimits121.ReadBounded300(client,req,max,timeout.Token);using var res=read.Response;int code=(int)res.StatusCode;
            if(code is 301 or 302 or 303 or 307 or 308){var location=res.Headers.Location;if(json!=null||location==null)throw new StoreHttpException($"{uri.Host}: перенаправление каталога HTTP {code}.",code);var target=location.IsAbsoluteUri?location:new Uri(uri,location);if(target.Scheme!="https"||!target.IsDefaultPort||target.UserInfo.Length!=0||!Host(original).Equals(Host(target),StringComparison.OrdinalIgnoreCase))throw new StoreHttpException($"{uri.Host}: перенаправление на другой сайт отклонено.",code);uri=target;continue;}
            if(!res.IsSuccessStatusCode)throw new StoreHttpException($"{uri.Host}: HTTP {code} — "+(code switch{403=>"сайт отклонил запрос",429=>"лимит запросов",502=>"ошибка шлюза магазина",504=>"тайм-аут шлюза магазина",503=>"сервис временно недоступен",404=>"страница не найдена",_=>"ответ магазина недоступен"}),code);
            return System.Text.Encoding.UTF8.GetString(read.Body);
        }throw new InvalidDataException("Слишком много перенаправлений магазина.");}
        catch(OperationCanceledException)when(!ct.IsCancellationRequested){throw new TimeoutException($"{original.Host}: время ожидания ответа истекло ({timeoutSeconds} с, включая очередь).");}
    }
    static string S(JsonElement e,string k)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    static bool Type(JsonElement e,string type)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty("@type",out var v)&&(v.ValueKind==JsonValueKind.String&&v.GetString()==type||v.ValueKind==JsonValueKind.Array&&v.EnumerateArray().Any(x=>x.ValueKind==JsonValueKind.String&&x.GetString()==type));
    static IEnumerable<JsonElement> Nodes(JsonElement e,int depth=0){if(depth>5)yield break;if(e.ValueKind==JsonValueKind.Array){foreach(var x in e.EnumerateArray())foreach(var y in Nodes(x,depth+1))yield return y;}else if(e.ValueKind==JsonValueKind.Object){yield return e;if(e.TryGetProperty("@graph",out var g))foreach(var y in Nodes(g,depth+1))yield return y;}}
    internal static (string Product,decimal Price,string Currency) ParseProduct(string html,string expected,bool marketplace=false,bool steamBuyPage=false,bool playerokPage=false)
    {var hits=new HashSet<(string Product,decimal Price,string Currency)>();bool explicitOffer=false,conflictingStock=false;var pattern="<script\\b[^>]*\\btype\\s*=\\s*['\"]application/ld\\+json['\"][^>]*>(.*?)</script\\s*>";foreach(Match m in Regex.Matches(html,pattern,RegexOptions.IgnoreCase|RegexOptions.Singleline,TimeSpan.FromSeconds(2))){try{using var d=JsonDocument.Parse(m.Groups[1].Value);foreach(var p in Nodes(d.RootElement)){if(!Type(p,"Product")||!(marketplace?Store307.SameTitle(S(p,"name"),expected):StoreLive222.Matches(S(p,"name"),expected))||!p.TryGetProperty("offers",out var offers))continue;explicitOffer=true;if(!Store3110.UniqueJson(p)){conflictingStock=true;continue;}foreach(var o in Nodes(offers)){if(!Type(o,"Offer"))continue;var availability=S(o,"availability");if(availability.Length>0&&!Store3110.InStock(availability)){conflictingStock=true;continue;}if(!o.TryGetProperty("price",out var raw))continue;var currency=S(o,"priceCurrency");var value=raw.ValueKind==JsonValueKind.String?raw.GetString():raw.ValueKind==JsonValueKind.Number?raw.GetRawText():null;if(Currencies.Contains(currency)&&decimal.TryParse(value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price)&&price>0&&price<=1000000000m)hits.Add((S(p,"name"),price,currency));}}}catch(JsonException){}}
        if(hits.Count==0&&!explicitOffer)foreach(var row in Store304.Microdata(html,expected,marketplace))hits.Add(row);if(hits.Count==0&&marketplace&&!explicitOffer&&Store307.ProductMeta(html,expected) is {} meta)hits.Add(meta);if(hits.Count==0&&!explicitOffer&&playerokPage&&Store318.PlayerokCard(html,expected) is {} player)hits.Add(player);string detail="";if(hits.Count==0&&!explicitOffer&&steamBuyPage&&Store316.SteamBuyCard(html,expected,out detail) is {} card)hits.Add(card);return !conflictingStock&&hits.Count==1?hits.Single():throw new InvalidDataException("Однозначная цена и точное название товара в структурированных данных не найдены. Введите проверенную цену вручную."+(detail.Length>0?" SteamBuy: "+detail:""));}
    static IEnumerable<JsonElement> CatalogNodes303(JsonElement e,int depth=0)
    {
        if(depth>6)yield break;
        if(e.ValueKind==JsonValueKind.Array){foreach(var x in e.EnumerateArray().Take(200))foreach(var child in CatalogNodes303(x,depth+1))yield return child;}
        else if(e.ValueKind==JsonValueKind.Object){yield return e;foreach(var key in new[]{"@graph","itemListElement","item","mainEntity"})if(e.TryGetProperty(key,out var node))foreach(var child in CatalogNodes303(node,depth+1))yield return child;}
    }
    // Catalog JSON-LD is a secondary source; require a concrete Product/Offer,
    // explicit currency and a same-shop product URL. No price from aggregate offers.
    internal static Offer[] ParseCatalog303(Shop shop,int app,string game,string html)
    {
        var rows=new List<Offer>();var unavailable=new HashSet<string>(StringComparer.Ordinal);var doc=new HtmlAgilityPack.HtmlDocument();doc.LoadHtml(html);
        foreach(var script in (doc.DocumentNode.SelectNodes("//script[@type='application/ld+json']")?.ToArray()??Array.Empty<HtmlAgilityPack.HtmlNode>()).Take(30)){
            try{using var d=JsonDocument.Parse(script.InnerHtml);foreach(var p in CatalogNodes303(d.RootElement).Take(200)){
                if(!Type(p,"Product")||!Store3110.UniqueJson(p)||!p.TryGetProperty("offers",out var offers))continue;
                var title=S(p,"name");var kind=StoreLive222.MarketKind(game,title);if(kind==null&&!StoreLive222.Matches(game,title))continue;
                if(kind==null&&(shop.Name is "GGsel" or "Plati.Market" or "Playerok" or "Steam-account.ru"))continue;
                foreach(var o in Nodes(offers).Take(30)){
                    if(!Type(o,"Offer"))continue;
                    var link=S(o,"url");if(link.Length==0)link=S(p,"url");if(link.Length==0)continue;
                    try{
                        var u=ProductUri(shop,new Uri(new Uri(shop.Site),link).AbsoluteUri);if(!Store308.ProductPath(shop,u))continue;
                        var stock=S(o,"availability");if(stock.Length>0&&!Store3110.InStock(stock)){unavailable.Add(u.AbsoluteUri);continue;}
                        if(!o.TryGetProperty("price",out var priceNode))continue;
                        var currency=S(o,"priceCurrency");var raw=priceNode.ValueKind==JsonValueKind.String?priceNode.GetString():priceNode.ValueKind==JsonValueKind.Number?priceNode.GetRawText():null;
                        if(!Currencies.Contains(currency)||!decimal.TryParse(raw,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price)||price<=0||price>1000000000m)continue;
                        rows.Add(new(Guid.Empty,app,shop.Name,title,kind??"Не проверен","Проверить регион",price,currency,u.AbsoluteUri,"Каталог JSON-LD / заявленная цена",DateTimeOffset.UtcNow));
                    }catch(Exception e)when(e is UriFormatException or InvalidDataException){}
                }
            }}catch(JsonException){}
        }
        return Store310.CatalogUnique(rows.Where(x=>!unavailable.Contains(x.Url))).Take(20).ToArray();
    }
    internal static async Task<(string Product,decimal Price,string Currency)> ReadProduct(Shop shop,string url,string expected,CancellationToken ct){var html=await Fetch(ProductUri(shop,url),ct,4000000,timeoutSeconds:Store3111.TimeoutSeconds(shop.Name,40),allowedProductPath:u=>Store308.ProductPath(shop,u));return ParseProduct(html,expected,shop.Name is "Playerok" or "GGsel" or "Steam-account.ru",steamBuyPage:shop.Name=="SteamBuy",playerokPage:shop.Name=="Playerok");}
    internal static Row MakeRow(Offer o,Rates? r)=>new(o.Shop,o.Product,o.Kind,o.Region,o.Price,o.Currency,Convert(o.Price,o.Currency,"RUB",r),Convert(o.Price,o.Currency,"UAH",r),Convert(o.Price,o.Currency,"KZT",r),Convert(o.Price,o.Currency,"USD",r),o.Source,o.At,o.Id,o.Url);
    internal static decimal? SortValue(Row r,string currency)=>currency switch{"RUB"=>r.RUB,"UAH"=>r.UAH,"KZT"=>r.KZT,"USD"=>r.USD,_=>null};
    internal static void Tests(){var now=DateTimeOffset.FromUnixTimeSeconds(1700000100);using var d=JsonDocument.Parse("{\"result\":\"success\",\"base_code\":\"USD\",\"time_last_update_unix\":1700000000,\"time_next_update_unix\":1700086400,\"rates\":{\"USD\":1,\"RUB\":100,\"UAH\":40,\"KZT\":500}}");var r=ParseRates(d.RootElement,now);if(Convert(100,"RUB","UAH",r)!=40||Convert(40,"UAH","KZT",r)!=500||Convert(1,"USD","RUB",null)!=null||Convert(7,"UAH","UAH",null)!=7)throw new Exception("FX conversion");if(Shops.Length!=10)throw new Exception("Shop catalog");bool bad=false;try{ProductUri(Shops[0],"https://steambuy.com.evil.example/game");}catch(InvalidDataException){bad=true;}if(!bad)throw new Exception("Host check");var x=ParseProduct("<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game\",\"offers\":{\"@type\":\"Offer\",\"price\":\"500\",\"priceCurrency\":\"RUB\"}}</script>","Game");if(x.Price!=500||x.Currency!="RUB")throw new Exception("Product price");}
}
