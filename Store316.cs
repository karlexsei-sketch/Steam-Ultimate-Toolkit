using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;

internal static class Store316
{
    static string Clean(string text)=>Regex.Replace(WebUtility.HtmlDecode(text),@"\s+"," ").Trim();
    static bool Hidden(HtmlNode n)=>n.Ancestors().Prepend(n).Any(a=>a.Name is "script" or "style" or "noscript" or "template" || a.Attributes["hidden"]!=null || a.GetAttributeValue("aria-hidden","")=="true" || Regex.IsMatch(a.GetAttributeValue("style",""),@"(?:display\s*:\s*none|visibility\s*:\s*hidden)",RegexOptions.IgnoreCase));
    static bool Old(HtmlNode n)=>n.Ancestors().Prepend(n).Any(a=>a.Name is "del" or "s" or "strike");
    static string Text(HtmlNode n)=>Clean(string.Join(" ",n.Descendants().Where(x=>x.NodeType==HtmlNodeType.Text&&!Hidden(x)&&!Old(x)).Select(x=>x.InnerText)));
    // Conservative fallback for the public SteamBuy multi-edition page. A price
    // belongs to an exact named card, bounded by the main heading and activation
    // section, not a recommendation or an unlabelled page-wide number.
    // No kind or country is inferred; the quote remains outside comparison.
    internal static (string Product,decimal Price,string Currency)? SteamBuyCard(string html,string game)
    =>SteamBuyCard(html,game,out _);
    internal static (string Product,decimal Price,string Currency)? SteamBuyCard(string html,string game,out string diagnostic)
    {
        diagnostic="Неподдерживаемая разметка или структурированный товар";
        if(html.Length>4_000_000||string.IsNullOrWhiteSpace(game)||html.Contains("schema.org/Product",StringComparison.OrdinalIgnoreCase))return null;
        var doc=new HtmlDocument();doc.LoadHtml(html);
        var nodes=doc.DocumentNode.Descendants().Take(30001).ToArray();if(nodes.Length>30000)return null;
        var headings=nodes.Where(n=>n.Name=="h1"&&!Hidden(n)).ToArray();
        if(headings.Length!=1||!StoreLive222.Matches(Text(headings[0]),"Купить "+game)){diagnostic="Не найден единственный точный заголовок игры";return null;}
        int start=Array.IndexOf(nodes,headings[0]);
        int end=Array.FindIndex(nodes,start+1,n=>n.NodeType==HtmlNodeType.Text&&!Hidden(n)&&Clean(n.InnerText)=="Активация:");
        if(end<0){diagnostic="Не найдена граница раздела активации";return null;}
        var scope=nodes.Skip(start+1).Take(end-start-1).ToHashSet();
        var prices=new List<decimal>();int cards=0;
        foreach(var name in scope.Where(n=>n.NodeType==HtmlNodeType.Text&&!Hidden(n)&&!Old(n)&&StoreLive222.Matches(Clean(n.InnerText),game))){
            bool foundCard=false;
            foreach(var card in name.Ancestors().Take(7)){
                if(!scope.Contains(card)||card.Descendants().Any(n=>!scope.Contains(n)))break;
                var text=Text(card);if(!text.EndsWith("Купить сейчас",StringComparison.OrdinalIgnoreCase)&&!text.EndsWith("Купить сейчас Добавить в корзину",StringComparison.OrdinalIgnoreCase))continue;
                cards++;foundCard=true;
                if(card.Descendants().Any(n=>!Hidden(n)&&(n.Attributes["disabled"]!=null||n.GetAttributeValue("aria-disabled","")=="true")))break;
                var title=Clean(name.InnerText);if(!text.StartsWith(title+" ",StringComparison.OrdinalIgnoreCase))break;
                string tail=text[title.Length..].Trim();
                var m=Regex.Match(tail,@"\A(?<price>[0-9][0-9 ]*(?:[.,][0-9]{1,2})?)\s*(?:₽|р\.?|руб\.?)\s*(?:экономия\s*[-−]?[0-9]{1,3}\s*%\s*)?(?:(?:Автодоставка|Мгновенная доставка)\s*)?(?:В наличии\s*)?Купить сейчас(?:\s+Добавить в корзину)?\z",RegexOptions.IgnoreCase,TimeSpan.FromSeconds(1));
                if(m.Success&&decimal.TryParse(m.Groups["price"].Value.Replace(" ","").Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var price)&&price>0&&price<=1_000_000_000m)prices.Add(price);
                break;
            }
            if(!foundCard){diagnostic="У точного названия не найден отдельный блок с кнопкой покупки";return null;}
        }
        diagnostic=$"Карточек базовой игры: {cards}; однозначных цен: {prices.Count}; различных цен: {prices.Distinct().Count()}";
        return cards>0&&cards==prices.Count&&prices.Distinct().Count()==1?(game,prices[0],"RUB"):null;
    }
    internal static void Tests()
    {
        const string card="<article><strong>Game</strong><span>2 289 р</span><span>экономия -36%</span><del>3599 р</del><span>Автодоставка</span><button>Купить сейчас</button></article>";
        const string deluxe="<article><strong>Game Deluxe Edition</strong><span>999 р</span><button>Купить сейчас</button></article>";
        string Page(string cards)=>"<h1>Купить Game</h1>"+cards+"<div>Активация:</div><div>Steam</div>"+card.Replace("2 289","1");
        var page=Page(card+deluxe);
        if(SteamBuyCard(page,"Game")?.Price!=2289||StoreCompare221.ParseProduct(page,"Game",steamBuyPage:true).Price!=2289)throw new Exception("SteamBuy bounded base card");
        foreach(var bad in new[]{Page(deluxe),Page(card+card.Replace("2 289","5")),Page(card.Replace("<del>","<span>").Replace("</del>","</span>")),Page(card.Replace("Купить сейчас","Нет в наличии")),Page(card.Replace("<button>","<button disabled>")),Page(card.Replace("<article>","<article hidden>")),page.Replace("Купить Game","Купить Other"),page.Replace("Активация:","Платформа"),Page(card.Replace("2 289 р","2 289 USD"))})if(SteamBuyCard(bad,"Game")!=null)throw new Exception("SteamBuy ambiguous card accepted");
        const string unavailable="<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game\",\"offers\":{\"@type\":\"Offer\",\"price\":100,\"priceCurrency\":\"RUB\",\"availability\":\"OutOfStock\"}}</script>";
        bool rejected=false;try{StoreCompare221.ParseProduct(unavailable+page,"Game",steamBuyPage:true);}catch(System.IO.InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Explicit stock refusal bypassed");
        var k=StoreCompare221.Shops.Single(x=>x.Name=="KupiKod");
        const string raw="{\"data\":[{\"name\":\"Game\",\"slug\":\"correct\",\"steam_app_id\":42},{\"name\":\"Game\",\"slug\":\"other\",\"steam_app_id\":43}]}";
        if(Store313.KupiCandidate(k,"Game",raw,42)!="https://steam.kupikod.com/ru-ru/games/correct"||Store313.KupiCandidate(k,"Game",raw,44)!=null||Store313.KupiCandidate(k,"Game",raw.Replace("43","42"),42)!=null||Store313.KupiCandidate(k,"Game",raw.Replace("42}","42,\"appid\":43}"),42)!=null)throw new Exception("Catalogue identity hints");
    }
}
