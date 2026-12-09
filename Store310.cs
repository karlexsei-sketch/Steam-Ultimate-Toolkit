using System.Text.RegularExpressions;
namespace SteamCardProfitScanner;

internal static class Store310
{
    // Reject conflicting rows before any arbitrary URL deduplication.
    internal static StoreCompare221.Offer[] CatalogUnique(IEnumerable<StoreCompare221.Offer> rows)=>rows.GroupBy(x=>x.Url,StringComparer.Ordinal).Where(g=>g.Select(x=>(x.Price,x.Currency,x.Product,x.Kind,x.Region)).Distinct().Count()==1).Select(g=>g.OrderByDescending(x=>x.At).First()).ToArray();
    internal static string? SteamBuyAlternate(string direct)
    {
        if(!Uri.TryCreate(direct,UriKind.Absolute,out var u)||u.Scheme!="https"||u.Host!="steambuy.com"||!u.IsDefaultPort||u.UserInfo.Length!=0||u.Query.Length!=0||u.Fragment.Length!=0)return null;
        var m=Regex.Match(u.AbsolutePath,@"\A/steam/([a-z0-9-]+)-russia/\z");return m.Success?"https://steambuy.com/steam/"+m.Groups[1].Value+"/":null;
    }
    internal static (int Region,int Price,int Stock)? RegionColumns(string[] headers)
    {
        int Find(string value){var matches=headers.Select((h,i)=>(h,i)).Where(x=>x.h.Equals(value,StringComparison.OrdinalIgnoreCase)).Select(x=>x.i).ToArray();return matches.Length==1?matches[0]:-1;}
        int region=Find("Регион"),price=Find("Цена"),stock=Find("Наличие");return region>=0&&price>=0&&stock>=0?(region,price,stock):null;
    }
    internal static bool FreshRates(StoreCompare221.Rates? fx,DateTimeOffset now)=>fx!=null&&fx.At<=now&&fx.Next>now;
    internal static void Tests()
    {
        var shop=StoreCompare221.Shops.Single(x=>x.Name=="SteamPay");const string card="<a class='catalog-item' href='/game/game'><span class='catalog-item__name'>Game</span><span class='catalog-item__price-span'>100 ₽</span></a>";
        if(StoreLive222.ParseHtml(shop,42,"Game",card+card).Length!=1||StoreLive222.ParseHtml(shop,42,"Game",card+card.Replace("100 ₽","200 ₽")).Length!=0)throw new Exception("Catalogue conflict before deduplication");
        if(SteamBuyAlternate("https://steambuy.com/steam/doom-eternal-russia/")!="https://steambuy.com/steam/doom-eternal/"||SteamBuyAlternate("https://steambuy.com/bethesdanet/game-russia/")!=null||SteamBuyAlternate("https://steambuy.com.evil.example/steam/game-russia/")!=null)throw new Exception("SteamBuy route alternatives");
        var k=StoreCompare221.Shops.Single(x=>x.Name=="KupiKod");const string html="<h1>Game</h1><p>Steam App ID 42</p><h2>Standard Edition — Steam Gift</h2><table><tr><th>Цена</th><th>Наличие</th><th>Регион</th></tr><tr><td>500 ₽</td><td>В наличии</td><td>Казахстан</td></tr></table>";
        if(Store304.KupiTable(k,42,"Game",html,"https://steam.kupikod.com/ru-ru/games/game","KZ").Single().Price!=500||RegionColumns(new[]{"Регион","Цена","Цена","Наличие"})!=null||Store308.ProductPath(k,new Uri("https://steam.kupikod.com/ru-ru/games/")))throw new Exception("Regional header binding");
        var now=DateTimeOffset.UtcNow;var fx=new StoreCompare221.Rates(now.AddHours(-2),now.AddHours(-1),new());if(FreshRates(fx,now)||!FreshRates(fx with{Next=now.AddHours(1)},now))throw new Exception("FX expiry");
    }
}
