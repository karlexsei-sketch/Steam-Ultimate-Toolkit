using System.IO;
using System.Text.Json;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;
// Extract only a concrete marketplace route with an explicit, exact base-game Steam key/gift title.
// The catalogue URL is not a price source: the selected product page must independently confirm price/title.
internal static class Store402
{
    internal sealed record Candidate(string Title,string Url);
    // Derive only the public, game-specific GGsel catalogue route. No credentials or protected search API.
    internal static string? PublicMarketCatalogue(StoreCompare221.Shop shop,string game)
    {
        if(shop.Name!="GGsel"||game.Length>180||!System.Text.RegularExpressions.Regex.IsMatch(game,@"\A[\x20-\x7e™®’–—]+\z"))return null;
        var slug=System.Text.RegularExpressions.Regex.Replace(game.ToLowerInvariant(),@"[^a-z0-9]+","-").Trim('-');
        return slug.Length>=2?"https://ggsel.net/catalog/"+slug+"-steam":null;
    }
    internal static Candidate? PlayerokCandidate(StoreCompare221.Shop shop,string game,string html)
    {
        if(shop.Name!="Playerok")return null;
        var candidates=MarketCandidates(shop,game,html);
        return candidates.Length==1?candidates[0]:null;
    }
    // Every candidate must have an exact key/gift label and a same-site product URL.
    // Multiple legitimate sellers are not an identity conflict. No catalogue text becomes a price.
    internal static Candidate[] MarketCandidates(StoreCompare221.Shop shop,string game,string html)
    {
        if(shop.Name is not ("Playerok" or "GGsel")||html.Length>4_000_000)return Array.Empty<Candidate>();
        var doc=new HtmlDocument();doc.LoadHtml(html);var nodes=doc.DocumentNode.Descendants().Take(30001).ToArray();if(nodes.Length>30000)return Array.Empty<Candidate>();
        var found=new Dictionary<string,Candidate>(StringComparer.Ordinal);var conflicts=new HashSet<string>(StringComparer.Ordinal);
        foreach(var a in nodes.Where(n=>n.Name=="a"&&Store318.Visible(n))){
            var marked=a.Descendants().Where(n=>n.GetAttributeValue("itemprop","")=="name"&&Store318.Visible(n)).Take(2).ToArray();if(marked.Length>1)continue;
            var accessible=new[]{a.GetAttributeValue("aria-label",""),a.GetAttributeValue("title","")}.Select(Store318.Clean).Where(x=>x.Length>0).ToArray();
            var visible=marked.Length==1?Store318.Text(marked[0]):Store318.Text(a);
            // For a composite card accept a single exact title text node, not its price or discount.
            if(marked.Length==0&&StoreLive222.MarketKind(game,visible)==null){
                var textNodes=a.Descendants().Where(n=>n.NodeType==HtmlNodeType.Text&&Store318.Visible(n)).Select(n=>Store318.Clean(n.InnerText)).Where(x=>x.Length>0).ToArray();
                var titles=textNodes.Where(n=>StoreLive222.MarketKind(game,n)!=null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if(titles.Length!=1)continue;
                visible=titles[0];
                if(textNodes.Any(x=>!Store307.SameTitle(x,visible)&&!System.Text.RegularExpressions.Regex.IsMatch(x,@"\A(?:[0-9][0-9 ,.]*\s*₽?|[-−]?[0-9]{1,3}%|₽)\z")))continue;
            }
            var names=accessible.Append(visible).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var title=names.FirstOrDefault(n=>StoreLive222.MarketKind(game,n)!=null);
            if(title==null||names.Any(n=>!Store307.SameTitle(n,title)))continue;
            try{
                var href=a.GetAttributeValue("href","");if(href.Length==0||href.Length>500)continue;
                var u=StoreCompare221.ProductUri(shop,new Uri(new Uri(shop.Site),href).AbsoluteUri);
                if(u.Query.Length!=0||u.Fragment.Length!=0||!Store308.ProductPath(shop,u))continue;
                var k=u.AbsoluteUri.TrimEnd('/');
                if(conflicts.Contains(k))continue;
                if(found.TryGetValue(k,out var old)&&!Store307.SameTitle(old.Title,title)){found.Remove(k);conflicts.Add(k);continue;}
                found[k]=new(title,u.AbsoluteUri);
            }catch(Exception e)when(e is InvalidDataException or UriFormatException){}
        }
        return found.Values.Take(12).ToArray();
    }
    // Structured ItemList product URL without a quoted price: route only, then re-fetch product.
    internal static string? RetailRoute(StoreCompare221.Shop shop,string game,string html)
    {
        if(shop.Name is not ("SteamBuy" or "SteamPay" or "GabeStore" or "Zaka-Zaka")||html.Length>4_000_000)return null;
        var doc=new HtmlDocument();doc.LoadHtml(html);var links=new Dictionary<string,string>(StringComparer.Ordinal);var count=0;
        string S(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
        void Visit(JsonElement e,int depth){if(depth>6||++count>1000)return;if(e.ValueKind==JsonValueKind.Array){foreach(var child in e.EnumerateArray().Take(200))Visit(child,depth+1);return;}if(e.ValueKind!=JsonValueKind.Object||!Store3110.UniqueJson(e))return;
            if(S(e,"@type")=="Product"&&StoreLive222.Matches(S(e,"name"),game)&&S(e,"url") is {Length:>0 and <=500} link)try{var uri=StoreCompare221.ProductUri(shop,new Uri(new Uri(shop.Site),link).AbsoluteUri);if(uri.Query.Length==0&&uri.Fragment.Length==0&&Store308.ProductPath(shop,uri))links[uri.AbsoluteUri.TrimEnd('/')]=uri.AbsoluteUri;}catch(Exception ex)when(ex is InvalidDataException or UriFormatException){}
            foreach(var key in new[]{"@graph","itemListElement","item","mainEntity"})if(e.TryGetProperty(key,out var child))Visit(child,depth+1);
        }
        foreach(var script in (doc.DocumentNode.SelectNodes("//script[@type='application/ld+json']")?.ToArray()??Array.Empty<HtmlNode>()).Take(20))try{using var data=JsonDocument.Parse(script.InnerHtml);Visit(data.RootElement,0);}catch(JsonException){}
        return count<=1000&&links.Count==1?links.Values.Single():null;
    }
    // The public catalogue has /oplata/<slug> routes. The slug alone is never evidence of a price or availability.
    internal static (string Product,decimal Price,string Currency) SteamAccountProduct(string html,string game)
    {
        if(html.Length>4_000_000)throw new InvalidDataException("Слишком большая страница товара");
        var doc=new HtmlDocument();doc.LoadHtml(html);var heads=doc.DocumentNode.Descendants("h1").Where(Store318.Visible).Take(2).ToArray();
        if(heads.Length!=1||!StoreLive222.Matches(Store318.Text(heads[0]),"Купить "+game+" - ключ Steam"))throw new InvalidDataException("Точное название ключа Steam не подтверждено");
        var nodes=doc.DocumentNode.Descendants().Take(30001).ToArray();if(nodes.Length>30000)throw new InvalidDataException("Слишком сложная страница товара");
        if(nodes.Where(n=>n.NodeType==HtmlNodeType.Text&&Store318.Visible(n)).Select(n=>Store318.Clean(n.InnerText)).Any(t=>t.Equals("Товар закончился",StringComparison.OrdinalIgnoreCase)||t.Equals("Нет в наличии",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Товар недоступен");
        // Require the existing strict parser; don't turn an arbitrary visible price into an offer.
        return StoreCompare221.ParseProduct(html,game);
    }
    internal static async Task<StoreCompare221.Offer> VerifyPlayerok(StoreCompare221.Shop shop,int app,string game,Candidate candidate,CancellationToken ct){var p=await StoreCompare221.ReadProduct(shop,candidate.Url,candidate.Title,ct);var kind=StoreLive222.MarketKind(game,p.Product)??throw new InvalidDataException("Тип Steam не подтверждён");return new(Guid.Empty,app,shop.Name,p.Product,kind,"Проверить регион",p.Price,p.Currency,candidate.Url,"Страница "+shop.Name+" / подтверждённая цена; условия проверить",DateTimeOffset.UtcNow);}
    internal static void Tests(){var accountShop=StoreCompare221.Shops.Single(x=>x.Name=="Steam-account.ru");if(StoreLive222.DirectUrl(accountShop,"DOOM Eternal")!="https://steam-account.ru/oplata/doom-eternal"||Store308.ProductPath(accountShop,new Uri("https://steam-account.ru/search/game")))throw new Exception("Steam-account route");const string accountPage="<h1>Купить Game - ключ Steam</h1><script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game\",\"offers\":{\"@type\":\"Offer\",\"price\":595,\"priceCurrency\":\"RUB\",\"availability\":\"InStock\"}}</script>";if(SteamAccountProduct(accountPage,"Game").Price!=595)throw new Exception("Steam-account structured offer");foreach(var wrong in new[]{accountPage+"<p>Товар закончился</p>",accountPage.Replace("ключ Steam","аккаунт Steam"),accountPage.Replace("InStock","OutOfStock")}){bool rejected=false;try{SteamAccountProduct(wrong,"Game");}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Unavailable or wrong Steam-account product");}var shop=StoreCompare221.Shops.Single(x=>x.Name=="Playerok");const string good="<a href='/products/game-123' aria-label='Game Steam KEY RU'>Game Steam KEY RU</a>";if(PlayerokCandidate(shop,"Game",good)?.Title!="Game Steam KEY RU")throw new Exception("Playerok route");foreach(var bad in new[]{good.Replace("KEY","ACCOUNT"),good.Replace("Game Steam","Game DLC Steam"),good.Replace("<a ","<a hidden "),good+good.Replace("123","456"),good.Replace("/products/game-123","https://example.com/products/game-123"),good.Replace("/products/","/search/")})if(PlayerokCandidate(shop,"Game",bad)!=null)throw new Exception("Ambiguous route accepted");var retail=StoreCompare221.Shops.Single(x=>x.Name=="GabeStore");const string route="<script type='application/ld+json'>{\"@type\":\"ItemList\",\"itemListElement\":[{\"item\":{\"@type\":\"Product\",\"name\":\"Game\",\"url\":\"/game/game\"}}]}</script>";if(RetailRoute(retail,"Game",route)!="https://gabestore.ru/game/game"||RetailRoute(retail,"Game",route.Replace("/game/game","https://evil.example/game/game"))!=null||RetailRoute(retail,"Game",route+route.Replace("/game/game","/game/other"))!=null)throw new Exception("Retail route evidence");
        var gg=StoreCompare221.Shops.Single(x=>x.Name=="GGsel");
        if(PublicMarketCatalogue(gg,"DOOM Eternal")!="https://ggsel.net/catalog/doom-eternal-steam"||PublicMarketCatalogue(gg,"Игра")!=null||PublicMarketCatalogue(shop,"Game")!=null)throw new Exception("Public market catalogue route");
        const string composite="<a href='/products/game-123'><span>849 ₽</span><span>Game Steam KEY RU</span><span>-20%</span></a>";
        if(MarketCandidates(shop,"Game",composite).Length!=1||MarketCandidates(shop,"Game",composite+composite.Replace("123","456")).Length!=2||MarketCandidates(shop,"Game",composite.Replace("849 ₽","Other game")).Length!=0||MarketCandidates(shop,"Game",composite.Replace("KEY RU","ACCOUNT RU")).Length!=0)throw new Exception("Multiple exact market cards");
        const string ggCard="<a href='/catalog/product/game-key-123'>Game Steam KEY RU</a>";
        if(MarketCandidates(gg,"Game",ggCard).Length!=1||MarketCandidates(gg,"Game",ggCard.Replace("/catalog/product/","/catalog/")).Length!=0||MarketCandidates(gg,"Game",ggCard+ggCard.Replace("KEY RU","GIFT RU")).Length!=0)throw new Exception("GGsel product route and conflicting titles");
    }
}
