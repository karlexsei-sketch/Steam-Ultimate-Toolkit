using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;
internal static class Store318
{
    internal static string Clean(string s)=>Regex.Replace(WebUtility.HtmlDecode(s),@"\s+"," ").Trim();
    internal static bool Visible(HtmlNode n)=>!n.Ancestors().Prepend(n).Any(a=>a.Name is "script" or "style" or "template" or "noscript" or "del" or "s" or "strike" || a.Attributes["hidden"]!=null || a.GetAttributeValue("aria-hidden","").Trim().Equals("true",StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(a.GetAttributeValue("style",""),@"display\s*:\s*none|visibility\s*:\s*hidden",RegexOptions.IgnoreCase));
    internal static string Text(HtmlNode n)=>Clean(string.Join(" ",n.Descendants().Where(x=>x.NodeType==HtmlNodeType.Text&&Visible(x)).Select(x=>x.InnerText)));
    // Only the bounded, labelled activation section. The URL suffix is not evidence.
    internal static string? SteamBuyRegion(string html,string game,string country)
    {
        if(html.Length>4_000_000||!Regex.IsMatch(country,@"\A[A-Z]{2}\z"))return null;
        var doc=new HtmlDocument();doc.LoadHtml(html);
        var headings=doc.DocumentNode.Descendants("h1").Where(Visible).ToArray();
        if(headings.Length!=1||!StoreLive222.Matches(Text(headings[0]),"Купить "+game))return null;
        var nodes=doc.DocumentNode.Descendants().Take(30001).ToArray();if(nodes.Length>30000)return null;
        var text=nodes.Skip(Array.IndexOf(nodes,headings[0])+1).Where(n=>n.NodeType==HtmlNodeType.Text&&Visible(n)).Select(n=>Clean(n.InnerText)).Where(s=>s.Length>0).ToArray();
        if(text.Count(t=>t=="Активация:")!=1||text.Count(t=>t=="Регион:")!=1||text.Count(t=>t=="Язык:")!=1)return null;
        int a=Array.IndexOf(text,"Активация:");if(a<0||a+1>=text.Length||!text[a+1].Equals("Steam",StringComparison.OrdinalIgnoreCase))return null;
        int r=Array.IndexOf(text,"Регион:",a+1);if(r!=a+2)return null;
        int l=Array.IndexOf(text,"Язык:",r+1);if(l<=r+1||l-r>32)return null;
        var raw=string.Join(" ",text.Skip(r+1).Take(l-r-1));if(raw.Length>600)return null;
        var parts=raw.Split(new[]{',',';'},StringSplitOptions.TrimEntries);if(parts.Length==0||parts.Any(string.IsNullOrWhiteSpace))return null;
        // Restrict to known positive country labels. Unknown or negative wording is not evidence.
        string[] codes={"RU","BY","KZ","UA","AM","AZ","GE","KG","MD","TJ","TM","UZ","AR","TR","US","GB","DE","FR","PL","CH","CA","BR","CN","JP","AU","IN","KR"};
        bool Match(string label,string code)=>Store315.ExactCountry(label,code)||(code=="KG"&&label=="Кыргизстан")||(code=="MD"&&label=="Республика Молдова");
        if(parts.Any(p=>!codes.Any(c=>Match(p,c))))return null;
        return parts.Any(p=>Match(p,country))?country:null;
    }
    internal static StoreCompare221.Offer SteamBuyEvidence(StoreCompare221.Offer offer,string html,string game,string country)
    {
        var declared=SteamBuyRegion(html,game,country);
        // A country list alone does not identify the delivery method.
        var regional=declared==null?offer:offer with{DeclaredRegion=declared,Region=declared+" / заявлен на странице; тип проверить",Source=offer.Source+"; страна заявлена в разделе активации"};
        var kind=Store319.SteamBuyKind(html,game);
        return kind==null?regional:regional with{Kind=kind,Region=declared==null?regional.Region:declared+" / проверить активацию",Source=regional.Source+"; способ доставки заявлен в инструкции"};
    }
    // Playerok fallback: require exact visible title, explicit key method, enabled purchase
    // control and one currency-labelled amount in a small local block. Never take a page-wide price.
    internal static (string Product,decimal Price,string Currency)? PlayerokCard(string html,string expected)
    {
        if(html.Length>4_000_000)return null;
        var doc=new HtmlDocument();doc.LoadHtml(html);var heads=doc.DocumentNode.Descendants("h1").Where(Visible).ToArray();
        if(heads.Length!=1||!Store307.SameTitle(Text(heads[0]),expected))return null;
        foreach(var block in heads[0].Ancestors().Take(5)){
            if(block.Name is "body" or "html" || block.Descendants().Take(301).Count()>300)break;
            if(block.Descendants().Any(n=>Visible(n)&&(n.Name is "h2" or "h3")))break;
            var texts=block.Descendants().Where(n=>n.NodeType==HtmlNodeType.Text&&Visible(n)).Select(n=>Clean(n.InnerText)).Where(s=>s.Length>0).ToArray();
            if(texts.Length>60||texts.Contains("Описание")||texts.Any(s=>s is "Продано" or "Нет в наличии" or "Товар недоступен"))break;
            var buttons=block.Descendants("button").Where(n=>Visible(n)&&(Text(n) is "Купить" or "Купить сейчас" or "Купить товар")).ToArray();
            if(buttons.Length==0)continue;
            if(buttons.Length!=1||buttons[0].Attributes["disabled"]!=null||buttons[0].GetAttributeValue("aria-disabled","").Trim().Equals("true",StringComparison.OrdinalIgnoreCase))return null;
            if(buttons[0].Ancestors().Any(n=>(n.Name=="fieldset"&&n.Attributes["disabled"]!=null)||n.GetAttributeValue("aria-disabled","").Trim().Equals("true",StringComparison.OrdinalIgnoreCase)))return null;
            texts=texts.Select(t=>t=="Способ получения:"?"Способ получения":t).ToArray();
            if(texts.Count(t=>t=="Способ получения")!=1)return null;
            int method=Array.IndexOf(texts,"Способ получения");if(method<0||method+1>=texts.Length||texts[method+1]!="Ключ активации")return null;
            var price=Store319.PlayerokPrice(texts);
            if(price is not decimal amount)return null;
            return(Text(heads[0]),amount,"RUB");
        }
        return null;
    }
    internal static void Tests()
    {
        var hiddenFixture=new HtmlDocument();hiddenFixture.LoadHtml("<div aria-hidden=' TRUE '><a>Game</a></div>");if(Visible(hiddenFixture.DocumentNode.Descendants("a").Single()))throw new Exception("Whitespace hidden ancestor");
        const string region="<h1>Купить Game</h1><div>Активация:</div><div><img alt='Steam'>Steam</div><div>Регион:</div><div>Россия, Казахстан, Республика Молдова, Кыргизстан</div><div>Язык:</div>";
        if(SteamBuyRegion(region,"Game","KZ")!="KZ"||SteamBuyRegion(region,"Game","RU")!="RU"||SteamBuyRegion(region,"Game","US")!=null)throw new Exception("SteamBuy declared countries");
        if(SteamBuyRegion(region.Replace(", ","; "),"Game","KZ")!="KZ"||SteamBuyRegion(region.Replace("Россия, Казахстан","Россия; кроме Казахстана"),"Game","KZ")!=null)throw new Exception("Delimited country evidence");
        foreach(var bad in new[]{region.Replace("Россия, Казахстан","Россия, кроме Казахстана"),region.Replace("Steam</div>","Xbox</div>"),region.Replace("Язык:","Описание"),region.Replace("Купить Game","Купить Other"),region.Replace("<div>Россия","<div hidden>Россия"),region+"<div>Регион:</div><div>США</div>",region+"<div>Активация:</div><div>Xbox</div>"})if(SteamBuyRegion(bad,"Game","KZ")!=null)throw new Exception("Unsafe SteamBuy country");
        var o=new StoreCompare221.Offer(Guid.Empty,42,"SteamBuy","Game","Не проверен","Проверить регион",100,"RUB","https://steambuy.com/steam/game-russia/","Страница",DateTimeOffset.UtcNow);
        var enriched=SteamBuyEvidence(o,region,"Game","KZ");if(enriched.DeclaredRegion!="KZ"||Store308.Comparable(enriched,"KZ"))throw new Exception("Region is not delivery type");
        const string page="<section><h1>Game Steam KEY RU</h1><span>849 ₽</span><del>1999 ₽</del><div>Способ получения</div><div>Ключ активации</div><button>Купить</button></section>";
        const string title="Game Steam KEY RU";
        if(PlayerokCard(page,title)?.Price!=849||StoreCompare221.ParseProduct(page,title,true,playerokPage:true).Price!=849)throw new Exception("Playerok scoped price");
        foreach(var bad in new[]{page.Replace("849 ₽","849 USD"),page.Replace("849 ₽","849 ₽</span><span>10 ₽"),page.Replace("<button>","<button disabled>"),page.Replace("<button>","<button aria-disabled='TRUE'>"),page.Replace("<button>Купить</button>","<fieldset disabled><button>Купить</button></fieldset>"),page.Replace("<button>Купить</button>","<div aria-disabled='true'><button>Купить</button></div>"),page.Replace("<button>","<div>Способ получения</div><div>Аккаунт</div><button>"),page.Replace("Ключ активации","Аккаунт"),page.Replace("Game Steam KEY RU","Other Steam KEY RU"),page.Replace("</section>","<span>Продано</span></section>")})if(PlayerokCard(bad,title)!=null)throw new Exception("Unsafe Playerok fallback");
        const string sold="<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game Steam KEY RU\",\"offers\":{\"@type\":\"Offer\",\"price\":849,\"priceCurrency\":\"RUB\",\"availability\":\"OutOfStock\"}}</script>";
        bool refused=false;try{StoreCompare221.ParseProduct(sold+page,title,true,playerokPage:true);}catch(System.IO.InvalidDataException){refused=true;}if(!refused)throw new Exception("Playerok explicit sold overrides fallback");
    }
}
