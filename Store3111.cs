using System.IO;
using System.Net.Http;
using System.Net.Sockets;
namespace SteamCardProfitScanner;

// Limits include queue and redirects. A gateway failure is not a missing product.
internal static class Store3111
{
    internal static int TimeoutSeconds(string shop,int ordinary)=>shop=="GGsel"?Math.Min(12,ordinary):ordinary;
    internal static bool StopSearch(string shop,Exception error)=>error is SteamAccessException || error is StoreCompare221.StoreHttpException {Code:403 or 429 or 503} || (shop=="KupiKod"&&error is StoreCompare221.StoreHttpException {Code:502 or 504}) || Store3110.StopTransport(shop,error);
    // Preserve the exact URL path, including case and query; only an optional trailing slash is equivalent for validated KupiKod product paths.
    internal static string KupiKey(Uri uri)=>uri.GetLeftPart(UriPartial.Path).TrimEnd('/')+uri.Query+uri.Fragment;
    internal static TimeSpan DiagnosticInterval(bool visible)=>TimeSpan.FromMinutes(visible?1:5);
    internal static void Tests()
    {
        foreach(var code in new[]{403,429,503})foreach(var shop in StoreCompare221.Shops)
            if(!StopSearch(shop.Name,new StoreCompare221.StoreHttpException("test",code)))throw new Exception("Restricted response must stop: "+shop.Name);
        foreach(var code in new[]{502,504})if(!StopSearch("KupiKod",new StoreCompare221.StoreHttpException("test",code)))throw new Exception("Kupi gateway must stop");
        if(StopSearch("KupiKod",new StoreCompare221.StoreHttpException("test",404))||StopSearch("KupiKod",new InvalidDataException())||StopSearch("SteamBuy",new StoreCompare221.StoreHttpException("test",502)))throw new Exception("Unrelated fallback unexpectedly disabled");
        if(!StopSearch("GGsel",new TimeoutException())||!StopSearch("GGsel",new HttpRequestException())||!StopSearch("GGsel",new SocketException())||StopSearch("GGsel",new InvalidDataException()))throw new Exception("GGsel transport stop");
        if(TimeoutSeconds("GGsel",40)!=12||TimeoutSeconds("GGsel",8)!=8||TimeoutSeconds("KupiKod",40)!=40)throw new Exception("Shop deadline");
        var u=new Uri("https://steam.kupikod.com/ru-ru/games/game/");var v=new Uri("https://steam.kupikod.com/ru-ru/games/game");
        if(KupiKey(u)!=KupiKey(v)||KupiKey(u)==KupiKey(new Uri(v.AbsoluteUri+"?offer=2"))||KupiKey(u)==KupiKey(new Uri(v.AbsoluteUri.Replace("/game","/Game"))))throw new Exception("Kupi request identity");
        var retail=StoreCompare221.Shops.Single(s=>s.Name=="SteamPay");
        const string catalog="<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game\",\"url\":\"/game/game\",\"offers\":[{\"@type\":\"Offer\",\"price\":100,\"priceCurrency\":\"RUB\",\"availability\":\"InStock\"},{\"@type\":\"Offer\",\"availability\":\"OutOfStock\"}]}</script>";
        if(StoreCompare221.ParseCatalog303(retail,42,"Game",catalog).Length!=0||StoreCompare221.ParseCatalog303(retail,42,"Game",catalog.Replace("OutOfStock","InStock")).Length!=1||StoreCompare221.ParseCatalog303(retail,42,"Game",catalog.Replace("\"availability\":\"OutOfStock\"","\"availability\":\"OutOfStock\",\"url\":\"/game/other\"")).Length!=1)throw new Exception("Catalogue stock conflict by URL");
        if(DiagnosticInterval(true)!=TimeSpan.FromMinutes(1)||DiagnosticInterval(false)!=TimeSpan.FromMinutes(5))throw new Exception("Diagnostics cadence");
    }
}
