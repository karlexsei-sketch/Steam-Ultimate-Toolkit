using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;

internal static class Store3110
{
    // A link found in a catalogue is only a route to verify, never a quote.
    internal static bool RetailPath(StoreCompare221.Shop shop,Uri uri)=>shop.Name switch{
        "Zaka-Zaka" or "GabeStore" or "SteamPay"=>Regex.IsMatch(uri.AbsolutePath,@"\A/game/[a-zA-Z0-9_-]{1,220}/?\z"),
        "GGsel"=>Store306.GgselLink(uri.GetLeftPart(UriPartial.Path))!=null,
        _=>true};
    internal static string? RetailCandidate(StoreCompare221.Shop shop,string game,string html)
    {
        if(shop.Name is not ("SteamBuy" or "Zaka-Zaka" or "GabeStore" or "SteamPay")||html.Length>4_000_000)return null;
        var doc=new HtmlDocument();doc.LoadHtml(html);
        var nodes=doc.DocumentNode.Descendants().Take(30001).ToArray();if(nodes.Length>30000)return null;
        var links=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var a in nodes.Where(n=>n.Name=="a"&&Store318.Visible(n))){
            if(!Store320.RetailLinkTitle(shop,a,game))continue;
            var href=a.GetAttributeValue("href","");if(href.Length==0||href.Length>500)continue;
            try{var u=StoreCompare221.ProductUri(shop,new Uri(new Uri(shop.Site),href).AbsoluteUri);
                if(u.Query.Length==0&&u.Fragment.Length==0&&Store308.ProductPath(shop,u))links.TryAdd(u.AbsoluteUri.TrimEnd('/'),u.AbsoluteUri);
            }catch(Exception e)when(e is UriFormatException or InvalidDataException){}
        }
        return links.Count==1?links.Values.Single():null;
    }
    // No second request after a transport failure on GGsel. HTTP restrictions are
    // handled by the existing shared cooldown and must not trigger fallbacks.
    internal static bool StopTransport(string shop,Exception e)=>shop=="GGsel"&&(e is TimeoutException or HttpRequestException or SocketException);
    internal static bool UniqueJson(JsonElement value){
        if(value.ValueKind==JsonValueKind.Array)return value.EnumerateArray().All(UniqueJson);
        if(value.ValueKind!=JsonValueKind.Object)return true;
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return value.EnumerateObject().All(p=>names.Add(p.Name)&&UniqueJson(p.Value));
    }
    internal static bool InStock(string value)=>value.Equals("InStock",StringComparison.OrdinalIgnoreCase)||value.Equals("https://schema.org/InStock",StringComparison.OrdinalIgnoreCase)||value.Equals("http://schema.org/InStock",StringComparison.OrdinalIgnoreCase);
    internal static void Tests(){
        foreach(var name in new[]{"Zaka-Zaka","GabeStore","SteamPay","SteamBuy"}){
            var shop=StoreCompare221.Shops.Single(x=>x.Name==name);var route=name=="SteamBuy"?"/steam/":"/game/";
            var good="<a href='"+route+"game'><span>Game</span></a>";
            if(RetailCandidate(shop,"Game",good)!=new Uri(new Uri(shop.Site),route+"game").AbsoluteUri)throw new Exception("Exact catalogue route: "+name);
            foreach(var bad in new[]{good.Replace("Game","Game Deluxe"),good.Replace("<a ","<a hidden "),good+good.Replace("game'","other'"),good.Replace(route+"game","https://evil.example"+route+"game"),good.Replace(route+"game","/search/game"),good.Replace("game'","game?offer=2'")})if(RetailCandidate(shop,"Game",bad)!=null)throw new Exception("Unsafe catalogue route: "+name);
        }
        var kupi=StoreCompare221.Shops.Single(x=>x.Name=="KupiKod");
        const string table="<h1>Game</h1><p>Steam App ID 42</p><h2>Standard Edition — Steam Gift</h2><table><tr><th>Регион</th><th>Цена</th><th>Наличие</th></tr><tr><td>Казахстан</td><td>500 ₽</td><td>В наличии</td></tr></table>";
        int Kupi(string html)=>Store304.KupiTable(kupi,42,"Game",html,"https://steam.kupikod.com/ru-ru/games/game","KZ").Length;
        if(Kupi(table)!=1||Kupi(table.Replace("<p>","<p hidden>"))!=0||Kupi(table.Replace("<table>","<table aria-hidden='TRUE'>"))!=0||Kupi(table.Replace("<td>500 ₽","<td><span hidden>500 ₽</span>"))!=0)throw new Exception("Kupi hidden evidence");
        if(!StopTransport("GGsel",new TimeoutException())||!StopTransport("GGsel",new HttpRequestException())||StopTransport("GabeStore",new TimeoutException())||StopTransport("GGsel",new InvalidDataException()))throw new Exception("Transport fallback policy");
        const string player="<section><h1>Game Steam KEY RU</h1><span>849 ₽</span><div>Способ получения:</div><div>Ключ активации</div><button>Купить товар</button></section>";
        if(Store318.PlayerokCard(player,"Game Steam KEY RU")?.Price!=849||Store318.PlayerokCard(player.Replace("<section>","<section aria-hidden='TRUE'>"),"Game Steam KEY RU")!=null)throw new Exception("Playerok visible action labels");
        if(!InStock("https://schema.org/InStock")||InStock("https://evil.example/InStock")||InStock("OutOfStock"))throw new Exception("Availability URI");
        using var d=JsonDocument.Parse("{\"a\":1,\"A\":2}");if(UniqueJson(d.RootElement))throw new Exception("Ambiguous JSON");
        const string p="<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game\",\"offers\":[{\"@type\":\"Offer\",\"price\":100,\"priceCurrency\":\"RUB\",\"availability\":\"InStock\"}]}</script>";
        if(StoreCompare221.ParseProduct(p,"Game").Price!=100)throw new Exception("Structured price");
        foreach(var bad in new[]{p.Replace("\"price\":100","\"price\":100,\"price\":200"),p.Replace("InStock","https://evil.example/InStock"),p.Replace("}]}","},{\"@type\":\"Offer\",\"availability\":\"OutOfStock\"}]}") ,p.Replace("}]}","},{\"@type\":\"Offer\",\"price\":100,\"priceCurrency\":\"RUB\",\"availability\":\"OutOfStock\"}]} ")}){
            bool refused=false;try{StoreCompare221.ParseProduct(bad,"Game");}catch(InvalidDataException){refused=true;}if(!refused)throw new Exception("Conflicting structured offer accepted");
        }
    }
}
