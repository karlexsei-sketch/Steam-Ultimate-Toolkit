using System.Text.Json;
using System.Text.RegularExpressions;
namespace SteamCardProfitScanner;

internal static class Store313
{
    // Catalogue discovery is not a quote: the product table still must prove AppID,
    // edition, availability, currency and region. No price is taken from this JSON.
    internal static string? KupiCandidate(StoreCompare221.Shop shop,string game,string raw,int app=0)
    {
        using var doc=JsonDocument.Parse(raw);
        if(doc.RootElement.ValueKind!=JsonValueKind.Object||!doc.RootElement.TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Array||data.GetArrayLength()>100)return null;
        var matches=new HashSet<string>(StringComparer.Ordinal);var verified=new HashSet<string>(StringComparer.Ordinal);
        foreach(var x in data.EnumerateArray().Take(100)){
            if(x.ValueKind!=JsonValueKind.Object||!Store3110.UniqueJson(x)||!x.TryGetProperty("name",out var n)||n.ValueKind!=JsonValueKind.String||!StoreLive222.Matches(game,n.GetString()??"")||!x.TryGetProperty("slug",out var s)||s.ValueKind!=JsonValueKind.String)continue;
            var slug=s.GetString()??"";
            if(!Regex.IsMatch(slug,@"\A[a-zA-Z0-9_-]{1,180}\z"))continue;
            var uri=StoreCompare221.ProductUri(shop,"https://steam.kupikod.com/ru-ru/games/"+slug);
            if(!Store308.ProductPath(shop,uri))continue;
            // Optional explicit identity hints; never use a catalogue price. Unknown
            // fields are not proof, and the product table must still prove AppID.
            var ids=new List<int>();bool malformed=false;
            foreach(var field in new[]{"steam_app_id","steam_appid","appid"})if(x.TryGetProperty(field,out var value)){
                int id=0;bool valid=value.ValueKind==JsonValueKind.Number?value.TryGetInt32(out id):value.ValueKind==JsonValueKind.String&&int.TryParse(value.GetString(),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out id);
                if(!valid||id<=0)malformed=true;else ids.Add(id);
            }
            if(malformed||ids.Distinct().Count()>1||app>0&&ids.Count>0&&ids[0]!=app)continue;
            matches.Add(uri.AbsoluteUri);if(app>0&&ids.Count>0)verified.Add(uri.AbsoluteUri);
        }
        return verified.Count>0?(verified.Count==1?verified.Single():null):matches.Count==1?matches.Single():null;
    }
    internal static bool MaySearchCatalog(bool directOnly,bool allowFallback,int quotes,string? url)=>!directOnly&&allowFallback&&quotes==0&&url!=null;
    internal static void Tests()
    {
        if(StoreLive222.MarketKind("DOOM Eternal","$ $DOOM ETERNAL STEAM KEY")!="Ключ Steam"||StoreLive222.MarketKind("Game","$ Game STEAM ACCOUNT")!=null||StoreLive222.MarketKind("Game","$ Game 2 STEAM KEY")!=null)throw new Exception("Decorated title safety");
        var k=StoreCompare221.Shops.Single(x=>x.Name=="KupiKod");
        const string raw="{\"data\":[{\"name\":\"Game\",\"slug\":\"game-correct\"},{\"name\":\"Game Deluxe\",\"slug\":\"game-deluxe\"}]}";
        if(KupiCandidate(k,"Game",raw)!="https://steam.kupikod.com/ru-ru/games/game-correct"||KupiCandidate(k,"Other",raw)!=null||KupiCandidate(k,"Game",raw.Replace("game-correct","../bad"))!=null||KupiCandidate(k,"Game",raw.Replace("Game Deluxe","Game"))!=null)throw new Exception("Catalogue route identity");
        if(!MaySearchCatalog(false,true,0,"https://example.com")||MaySearchCatalog(false,false,0,"https://example.com")||MaySearchCatalog(true,true,0,"https://example.com")||MaySearchCatalog(false,true,1,"https://example.com"))throw new Exception("Catalogue fallback policy");
    }
}
