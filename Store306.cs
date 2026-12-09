using System.Net;
using System.Text;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;

internal static class Store306
{
    internal static string Undecorate(string s){var b=new StringBuilder();foreach(var r in s.EnumerateRunes()){if((Rune.GetUnicodeCategory(r) is UnicodeCategory.OtherSymbol or UnicodeCategory.ModifierSymbol)||(r.Value is 0xFE0F or 0x200D))b.Append(' ');else b.Append(r.ToString());}return b.ToString().Trim();}
    // Explicit text nodes, separated at element boundaries. Do not inspect embedded scripts for AppID.
    internal static string VisibleText(HtmlNode root)=>Regex.Replace(string.Join(" ",root.Descendants().Where(n=>n.NodeType==HtmlNodeType.Text&&!n.Ancestors().Any(a=>a.Name is "script" or "style" or "noscript")).Select(n=>WebUtility.HtmlDecode(n.InnerText))),@"\s+"," ").Trim();
    internal static HtmlNode? PreviousHeading(HtmlNode table)
    {
        // Document order is independent of XPath engine reverse-axis behavior.
        HtmlNode? heading=null;
        foreach(var node in table.OwnerDocument.DocumentNode.Descendants()){
            if(ReferenceEquals(node,table))return heading;
            if(node.Name is "h1" or "h2" or "h3" or "h4" or "h5" or "h6")heading=node;
            if(node.Name=="table")heading=null; // no reuse of another table's heading
        }
        return null;
    }
    internal static string RegionName(string region)=>region switch{"KZ"=>"Казахстан","RU"=>"Россия","UA"=>"Украина","BY"=>"Беларусь","TR"=>"Турция","AR"=>"Аргентина","CN"=>"Китай","BR"=>"Бразилия","AM"=>"Армения","AZ"=>"Азербайджан","KG"=>"Кыргызстан","MD"=>"Молдова","TJ"=>"Таджикистан","UZ"=>"Узбекистан","TM"=>"Туркменистан","GE"=>"Грузия",_=>region};
    static JsonElement Field(JsonElement x,string k)=>x.ValueKind==JsonValueKind.Object&&x.TryGetProperty(k,out var v)?v:default;
    static bool? Flag(JsonElement x)=>x.ValueKind switch{JsonValueKind.True=>true,JsonValueKind.False=>false,JsonValueKind.Number when x.TryGetInt32(out var n)&&n is 0 or 1=>n==1,_=>null};
    internal static bool GgselVisible(JsonElement x)
    {
        var flag=Field(x,"forbidden_type");return Flag(Field(x,"is_active"))==true&&Flag(Field(x,"hidden_from_search"))==false&&Flag(Field(x,"hidden_from_parents"))==false&&flag.ValueKind==JsonValueKind.Number&&flag.TryGetInt32(out var n)&&n==0;
    }
    internal static string? GgselLink(string raw)
    {
        // Keep literal paths/IDs; do not double-escape a full product path or accept a foreign host.
        if(Regex.IsMatch(raw,@"\A[a-zA-Z0-9_-]{1,220}\z"))return "/catalog/product/"+raw;
        if(Regex.IsMatch(raw,@"\A/(?:en/)?catalog/product/[a-zA-Z0-9_-]{1,220}/?\z"))return raw;
        if(Uri.TryCreate(raw,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&(u.Host=="ggsel.net"||u.Host=="www.ggsel.net")&&u.Query.Length==0&&u.Fragment.Length==0&&Regex.IsMatch(u.AbsolutePath,@"\A/(?:en/)?catalog/product/[a-zA-Z0-9_-]{1,220}/?\z"))return u.AbsoluteUri;
        return null;
    }
    static IEnumerable<JsonElement> Walk(JsonElement e,int depth=0)
    {
        if(depth>12)yield break;
        if(e.ValueKind==JsonValueKind.Object){
            if((Field(e,"id_goods").ValueKind is JsonValueKind.Number or JsonValueKind.String)&&Field(e,"name").ValueKind==JsonValueKind.String&&Field(e,"price_wmr").ValueKind!=JsonValueKind.Undefined){yield return e;yield break;}
            foreach(var prop in e.EnumerateObject().Take(100))foreach(var item in Walk(prop.Value,depth+1))yield return item;
        }else if(e.ValueKind==JsonValueKind.Array)foreach(var child in e.EnumerateArray().Take(150))foreach(var item in Walk(child,depth+1))yield return item;
    }
    static void Collect(string json,List<JsonElement> output)
    {
        if(output.Count>=100)return;
        try{using var d=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=64});foreach(var item in Walk(d.RootElement).Take(100-output.Count))output.Add(item.Clone());}catch(JsonException){}
    }
    internal static JsonElement[] GgselItems(string raw)
    {
        var result=new List<JsonElement>();if(raw.TrimStart().StartsWith("{",StringComparison.Ordinal)||raw.TrimStart().StartsWith("[",StringComparison.Ordinal))Collect(raw,result);
        else{
            var doc=new HtmlDocument();doc.LoadHtml(raw);
            foreach(var script in (doc.DocumentNode.SelectNodes("//script[@type='application/json' or @id='__NEXT_DATA__']")?.ToArray()??Array.Empty<HtmlNode>()).Take(20))Collect(script.InnerHtml,result);
            // Existing embedded catalogue form, without executing JavaScript.
            if(result.Count==0){var m=Regex.Match(raw,"""["]data["]\s*:\s*(\[\s*\{\s*["]id_goods["].*?\}\s*\])\s*,\s*["]total["]""",RegexOptions.Singleline,TimeSpan.FromSeconds(2));if(m.Success)Collect(m.Groups[1].Value,result);}
        }
        return result.ToArray();
    }
    internal static string AuditState(StoreLive222.Result r)=>r.Offers.Length==0?"BLOCKED":r.Status.StartsWith("Получено частично",StringComparison.Ordinal)?"PARTIAL":"PASS";
    internal static void Tests(){
        const string item="""{"id_goods":1,"name":"Game STEAM KEY RU","price_wmr":123,"is_active":1,"hidden_from_search":0,"hidden_from_parents":0,"forbidden_type":0,"url":"/catalog/product/game-key-123"}""";
        var gg=StoreCompare221.Shops.Single(s=>s.Name=="GGsel");var nested="<script id='__NEXT_DATA__' type='application/json'>{\"props\":{\"pageProps\":{\"data\":["+item+"]}}}</script>";
        if(StoreLive222.ParseMarket(gg,42,"Game",nested).Single().Price!=123||StoreLive222.ParseMarket(gg,42,"Game",nested.Replace("\"hidden_from_search\":0,","" )).Length!=0||StoreLive222.ParseMarket(gg,42,"Game",nested.Replace("game-key-123","../evil")).Length!=0)throw new Exception("GGsel nested data / flags / URL");
        if(GgselLink("https://evil.example/catalog/product/game")!=null||GgselLink("https://ggsel.net/en/catalog/product/game") is null)throw new Exception("GGsel URL validation");
        if(StoreLive222.MarketKind("Game","[РФ+СНГ] 👑 Game 👑 | 🔑Steam KEY🔑")!="Ключ Steam"||StoreLive222.MarketKind("Game","Game Steam KEY Deluxe")!=null||StoreLive222.MarketKind("Game","Game Steam KEY 2")!=null)throw new Exception("Decorated title / strict rejection");
        var k=StoreCompare221.Shops.Single(s=>s.Name=="KupiKod");var table="<table><tr><th>Регион</th><th>Цена</th><th>Наличие</th></tr><tr><td>Турция</td><td>100 ₽<del>200 ₽</del></td><td>В наличии</td></tr></table>";
        var html="<h1>Game</h1><div><span>Steam App ID</span><span>42</span></div><section><h2>Standard Edition—Steam Gift</h2>"+table+"</section><section><h2>Deluxe Edition — Steam Gift</h2>"+table.Replace("100 ₽","1 ₽")+"</section>";
        var q=Store304.KupiTable(k,42,"Game",html,"https://steam.kupikod.com/ru-ru/games/game","TR");if(q.Length!=1||q[0].Price!=100||AuditState(new("KupiKod",q,"Получено частично: каталог"))!="PARTIAL"||AuditState(new("KupiKod",q,"Получено сейчас"))!="PASS")throw new Exception("Kupi split AppID / heading / audit state");
    }
}
