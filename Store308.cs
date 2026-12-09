using System.Net;
using System.Text.RegularExpressions;
namespace SteamCardProfitScanner;

// Declared compatibility is not a guarantee of successful activation. Do not infer region from currency.
internal static class Store308
{
    internal static bool ProductPath(StoreCompare221.Shop shop,Uri uri)
    {
        if(shop.Name=="KupiKod")return Regex.IsMatch(uri.AbsolutePath,@"\A/ru-ru/games/[a-zA-Z0-9_-]+/?\z",RegexOptions.IgnoreCase);
        if(shop.Name=="Steam-account.ru")return uri.Query.Length==0&&uri.Fragment.Length==0&&Regex.IsMatch(uri.AbsolutePath,@"\A/oplata/[a-zA-Z0-9_-]{1,220}/?\z",RegexOptions.IgnoreCase);
        if(shop.Name=="Playerok")return Regex.IsMatch(uri.AbsolutePath,@"\A/products/[a-zA-Z0-9_-]+/?\z",RegexOptions.IgnoreCase);
        if(shop.Name!="SteamBuy")return Store3110.RetailPath(shop,uri);
        // SteamBuy publishes the same title under distinct platform routes. Accept only its Steam route.
        return Regex.IsMatch(uri.AbsolutePath,@"\A/steam/[a-zA-Z0-9_-]+/?\z",RegexOptions.IgnoreCase);
    }
    internal static string? ExplicitRegion(string game,string title,string selected)
    {
        if(StoreLive222.MarketKind(game,title)==null)return null;
        var clean=Store306.Undecorate(WebUtility.HtmlDecode(title));
        // Do not match country abbreviations occurring in the game title itself.
        var idx=clean.IndexOf(game,StringComparison.OrdinalIgnoreCase);if(idx<0)return null;
        var suffix=clean.Remove(idx,game.Length);
        string[] labels=selected switch{"RU"=>new[]{"RU","RUS","RF","РФ","Россия"},"KZ"=>new[]{"KZ","Казахстан"},"UA"=>new[]{"UA","UKR","Украина"},"BY"=>new[]{"BY","Беларусь"},_=>new[]{selected,Store306.RegionName(selected)}};
        if(!Regex.IsMatch(selected,@"\A[A-Z]{2}\z"))return null;
        return labels.Any(s=>Regex.IsMatch(suffix,@"(?<![\p{L}\p{N}])"+Regex.Escape(s)+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase))?selected:null;
    }
    internal static bool Comparable(StoreCompare221.Offer o,string region)
    {
        if(!Store309.IsFresh(o.At,DateTimeOffset.UtcNow)||string.IsNullOrEmpty(region)||o.DeclaredRegion!=region||o.Price<=0||o.Source.StartsWith("Сохранённая",StringComparison.Ordinal)||o.Source.StartsWith("Ручной",StringComparison.Ordinal))return false;
        if(o.Shop=="Steam (регион)")return o.Source=="Steam / сейчас";
        return o.Kind is "Ключ Steam" or "Подарок Steam";
    }
    internal static void Tests()
    {
        var shop=StoreCompare221.Shops.Single(x=>x.Name=="SteamBuy");
        const string bad="<div class='search-result__item'><a class='search-result__link' href='/bethesdanet/doom-eternal/'><span class='search-result__title'>DOOM Eternal</span></a><span class='search-result__cost'>749 ₽</span></div>";
        if(StoreLive222.ParseHtml(shop,782330,"DOOM Eternal",bad).Length!=0||StoreLive222.ParseHtml(shop,782330,"DOOM Eternal",bad.Replace("/bethesdanet/","/steam/")).Length!=1)throw new Exception("SteamBuy platform route");
        const string catalog="<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"DOOM Eternal\",\"url\":\"/bethesdanet/doom-eternal/\",\"offers\":{\"@type\":\"Offer\",\"price\":749,\"priceCurrency\":\"RUB\"}}</script>";
        if(StoreCompare221.ParseCatalog303(shop,782330,"DOOM Eternal",catalog).Length!=0||StoreCompare221.ParseCatalog303(shop,782330,"DOOM Eternal",catalog.Replace("/bethesdanet/","/steam/")).Length!=1)throw new Exception("Structured catalogue platform route");
        const string unavailable="<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game\",\"offers\":{\"@type\":\"Offer\",\"price\":100,\"priceCurrency\":\"RUB\",\"availability\":\"OutOfStock\"}}</script>";
        const string micro="<div itemscope itemtype='https://schema.org/Product'><meta itemprop='name' content='Game'><div itemprop='offers' itemscope itemtype='https://schema.org/Offer'><meta itemprop='price' content='99'><meta itemprop='priceCurrency' content='RUB'></div></div>";
        bool rejected=false;try{StoreCompare221.ParseProduct(unavailable+micro,"Game");}catch(System.IO.InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Explicit unavailable offer overrides fallback");
        var kupi=StoreCompare221.Shops.Single(x=>x.Name=="KupiKod");const string table="<h1>Game</h1><p>Steam App ID 42</p><h2>Standard Edition — Steam Gift</h2><table><tr><td>Регион</td><td>Цена</td><td>Наличие</td></tr><tr><td>Казахстан</td><td>500 ₽</td><td>В наличии</td></tr></table>";
        var regional=Store304.KupiTable(kupi,42,"Game",table,"https://steam.kupikod.com/ru-ru/games/game","KZ").Single();if(regional.DeclaredRegion!="KZ"||regional.Price!=500||!Comparable(regional,"KZ")||Comparable(regional,"RU"))throw new Exception("Regional table header and eligibility");
        if(ProductPath(shop,new Uri("https://steambuy.com/good/doom-eternal-microsoft-store/"))||ProductPath(shop,new Uri("https://steambuy.com/steam/../bethesdanet/doom-eternal/")))throw new Exception("Wrong platform URI");
        if(ExplicitRegion("Game","Game Steam KEY RU+CIS","KZ")!=null||ExplicitRegion("Game","Game Steam KEY RU+CIS","RU")!="RU"||ExplicitRegion("Game","Game Steam Gift KZ","KZ")!="KZ"||ExplicitRegion("Game KZ","Game KZ Steam KEY","KZ")!=null||ExplicitRegion("Game","Game Steam ACCOUNT KZ","KZ")!=null||ExplicitRegion("Game","Game Steam KEY GLOBAL","KZ")!=null)throw new Exception("Region declaration");
        var now=DateTimeOffset.UtcNow;var a=new StoreCompare221.Offer(Guid.Empty,42,"Steam (регион)","Game","Издание не уточнено","KZ",100,"RUB","https://store.steampowered.com/app/42/","Steam / сейчас",now){DeclaredRegion="KZ"};var b=a with{Shop="Test",Kind="Ключ Steam",Price=80,Source="Каталог",DeclaredRegion="KZ"};var wrong=b with{Shop="Wrong",DeclaredRegion="RU",Price=1};var unknown=b with{Shop="Unknown",DeclaredRegion=null,Price=2};var stale=b with{Shop="Stale",Source="Сохранённая котировка",Price=3};
        var rows=StoreLive222.Rows(new[]{a,b,wrong,unknown,stale},Array.Empty<StoreLive222.Result>(),"RUB",null,"KZ");if(rows.Single(x=>x.Store=="Steam (регион)").Difference!=20||rows.Single(x=>x.Store=="Test").Difference!=0||rows.Where(x=>x.Store is "Wrong" or "Unknown" or "Stale").Any(x=>x.Difference!=null))throw new Exception("Compare only matching declared region");
    }
}
