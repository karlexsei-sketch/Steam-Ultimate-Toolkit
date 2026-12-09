using System.Globalization;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;

internal static class Store304
{
    static string Text(HtmlNode n)=>Regex.Replace(WebUtility.HtmlDecode(n.InnerText),@"\s+"," ").Trim();
    static HtmlNode[] Nodes(HtmlNode n,string xpath)=>n.SelectNodes(xpath)?.ToArray()??Array.Empty<HtmlNode>();
    static string Value(HtmlNode n)=>WebUtility.HtmlDecode(n.GetAttributeValue("content",n.GetAttributeValue("href",n.InnerText))).Trim();
    static bool Property(HtmlNode n,string name)=>n.GetAttributeValue("itemprop","").Split(' ',StringSplitOptions.RemoveEmptyEntries).Contains(name,StringComparer.Ordinal);
    static bool Type(HtmlNode n,string name)=>n.GetAttributeValue("itemtype","").Split(' ',StringSplitOptions.RemoveEmptyEntries).Any(x=>x=="https://schema.org/"+name||x=="http://schema.org/"+name);
    static decimal? Price(string s){s=s.Replace(" ","").Replace("\u00a0","").Replace("\u202f","");return Regex.IsMatch(s,@"\A[0-9]+(?:[.,][0-9]{1,2})?\z")&&decimal.TryParse(s.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var value)&&value>0&&value<=1_000_000_000m?value:null;}
    // Only explicit schema Product/Offer pairs; never guess a price from arbitrary text.
    internal static (string Product,decimal Price,string Currency)[] Microdata(string html,string expected,bool marketplace=false)
    {
        var doc=new HtmlDocument();doc.LoadHtml(html);var hits=new HashSet<(string,decimal,string)>();
        foreach(var p in Nodes(doc.DocumentNode,"//*[@itemscope and @itemtype]").Where(n=>Type(n,"Product")).Take(30)){
            var fields=Nodes(p,".//*[@itemprop]");var names=fields.Where(n=>Property(n,"name")&&ReferenceEquals(n.Ancestors().FirstOrDefault(a=>a.Attributes["itemscope"]!=null),p)).Select(Value).Distinct().ToArray();
            if(names.Length!=1||!(marketplace?Store307.SameTitle(names[0],expected):StoreLive222.Matches(names[0],expected)))continue;
            foreach(var o in fields.Where(n=>Property(n,"offers")&&Type(n,"Offer")&&ReferenceEquals(n.Ancestors().FirstOrDefault(a=>a.Attributes["itemscope"]!=null),p)).Take(30)){
                string[] Get(string name)=>Nodes(o,".//*[@itemprop]").Where(n=>Property(n,name)&&ReferenceEquals(n.Ancestors().FirstOrDefault(a=>a.Attributes["itemscope"]!=null),o)).Select(Value).Distinct().ToArray();
                var prices=Get("price");var currencies=Get("priceCurrency");var stock=Get("availability");if(prices.Length!=1||currencies.Length!=1||!StoreCompare221.Currencies.Contains(currencies[0])||stock.Length>1||stock.Any(x=>x!="InStock"&&x!="https://schema.org/InStock"&&x!="http://schema.org/InStock"))continue;
                if(Price(prices[0]) is decimal amount)hits.Add((names[0],amount,currencies[0]));
            }
        }return hits.ToArray();
    }
    internal static StoreCompare221.Offer[] KupiTable(StoreCompare221.Shop shop,int app,string game,string html,string url,string region)=>KupiTable(shop,app,game,html,url,region,out _);
    internal static StoreCompare221.Offer[] KupiTable(StoreCompare221.Shop shop,int app,string game,string html,string url,string region,out string diagnostic)
    {
        var uri=StoreCompare221.ProductUri(shop,url);diagnostic="Неподтверждённый путь товара";if(!Store308.ProductPath(shop,uri))return Array.Empty<StoreCompare221.Offer>();
        var doc=new HtmlDocument();doc.LoadHtml(html);
        var h=Nodes(doc.DocumentNode,"//h1").Where(Store318.Visible).ToArray();
        diagnostic="Заголовок игры не подтверждён (h1: "+h.Length+")";
        // Responsive layouts can repeat the same heading, but conflicting headings are not accepted.
        if(h.Length==0||h.Any(x=>!StoreLive222.Matches(Text(x),game)))return Array.Empty<StoreCompare221.Offer>();
        var ids=Regex.Matches(Store318.Text(doc.DocumentNode),@"Steam\s+(?:App\s*)?ID\s*[:#]?\s*(\d+)(?!\d)",RegexOptions.IgnoreCase,TimeSpan.FromSeconds(2)).Select(m=>m.Groups[1].Value).Distinct().ToArray();
        diagnostic="Steam AppID не подтверждён (различных ID: "+ids.Length+")";
        if(ids.Length!=1||ids[0]!=app.ToString(CultureInfo.InvariantCulture))return Array.Empty<StoreCompare221.Offer>();
        var rows=new List<StoreCompare221.Offer>();
        var invalid=new HashSet<(string Kind,string Region)>();int editions=0,headers=0,matched=0,seen=0,thRows=0,badShape=0;var labels=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var t in Nodes(doc.DocumentNode,"//table").Take(50)){
            if(!Store318.Visible(t)||t.Ancestors().Any(a=>a.Name=="table"))continue;
            var heading=Store306.PreviousHeading(t);if(heading==null||!Store318.Visible(heading))continue;var label=Regex.Replace(Text(heading).Replace('—','-').Replace('–','-'),@"\s*-\s*"," - ");
            var kind=Store307.KupiKind(label);if(kind==null)continue;editions++;
            // Ignore nested tables: their cells and headers must never supply this edition's price.
            var ownRows=Nodes(t,".//tr").Where(r=>Store318.Visible(r)&&ReferenceEquals(r.Ancestors().FirstOrDefault(a=>a.Name=="table"),t)).ToArray();
            var header=ownRows.FirstOrDefault();if(header==null)continue;var headCells=Store315.Cells(header);if(!Store315.PlainCells(headCells)||Store310.RegionColumns(headCells.Select(Store318.Text).ToArray()) is not {} columns)continue;headers++;
            foreach(var row in ownRows.Skip(1).Take(100)){
                seen++;var cells=Store315.Cells(row);if(cells.Any(c=>c.Name=="th"))thRows++;
                if(cells.Length!=headCells.Length||!Store315.PlainCells(cells)){badShape++;invalid.Add((kind,region));invalid.Add((kind,"Весь мир"));continue;}
                var reg=Store315.RegionText(cells[columns.Region]);if(labels.Count<16)labels.Add(Store315.Sample(reg));bool exact=Store315.ExactCountry(reg,region);
                if(!exact&&reg!="Весь мир")continue;matched++;
                // Canonicalize alternative country spellings for conflict detection.
                string canonical=exact?region:reg;
                if(!Store318.Text(cells[columns.Stock]).Equals("В наличии",StringComparison.OrdinalIgnoreCase)||Nodes(cells[columns.Price],".//table").Length>0){invalid.Add((kind,canonical));continue;}
                foreach(var old in Nodes(cells[columns.Price],".//del|.//s|.//strike"))old.Remove();var raw=Store318.Text(cells[columns.Price]);
                if(!raw.EndsWith("₽",StringComparison.Ordinal)||Price(raw[..^1]) is not decimal price){invalid.Add((kind,canonical));continue;}
                rows.Add(new(Guid.Empty,app,shop.Name,game+" Standard Edition",kind,canonical+" / проверить активацию",price,"RUB",uri.AbsoluteUri,"Таблица магазина / заявленная цена",DateTimeOffset.UtcNow){DeclaredRegion=exact?region:null});
            }
        }
        var groups=rows.GroupBy(x=>(x.Kind,x.Region)).ToArray();
        var result=groups.Where(g=>!invalid.Contains((g.Key.Kind,g.First().DeclaredRegion??"Весь мир"))&&g.Select(x=>x.Price).Distinct().Count()==1).Select(g=>g.First()).Take(10).ToArray();
        int conflicts=groups.Count(g=>g.Select(x=>x.Price).Distinct().Count()>1);
        diagnostic=$"Таблицы базового издания: {editions}; корректные заголовки: {headers}; строки региона: {matched}; неподтверждённые группы: {invalid.Count}; конфликты цен: {conflicts}; котировки: {result.Length}; просмотрено строк: {seen}; th-строки: {thRows}; неподдерживаемая геометрия: {badShape}; метки регионов: {string.Join(", ",labels)}";
        return result;
    }
    internal static void Tests(){
        const string micro="<div itemscope itemtype='https://schema.org/Product'><meta itemprop='name' content='Game'><div itemprop='offers' itemscope itemtype='https://schema.org/Offer'><meta itemprop='price' content='123.45'><meta itemprop='priceCurrency' content='RUB'><link itemprop='availability' href='https://schema.org/InStock'></div></div>";
        if(Microdata(micro,"Game").Single().Price!=123.45m||Microdata(micro,"Other").Length!=0||Microdata(micro.Replace("InStock","OutOfStock"),"Game").Length!=0||Microdata(micro.Replace("RUB","XYZ"),"Game").Length!=0||Microdata(micro+micro.Replace("123.45","456"),"Game").Length!=2)throw new Exception("Store microdata");
        string Table(string title,string reg,string price,string stock)=>"<h2>"+title+"</h2><table><tr><th>Регион</th><th>Цена</th><th>Наличие</th></tr><tr><td>"+reg+"</td><td>"+price+"</td><td>"+stock+"</td></tr></table>";
        var html="<h1>Game</h1> Steam App ID 42 "+Table("Standard Edition — Steam Gift","Казахстан","2 294 ₽","В наличии")+Table("Standard Edition — Ключ Steam","Весь мир","983 ₽<del>1820 ₽</del>","В наличии")+Table("Deluxe Edition — Steam Gift","Казахстан","1 ₽","В наличии")+Table("Standard Edition — Steam Gift","Россия","1 ₽","В наличии")+Table("Standard Edition — Ключ Xbox One/Series","Весь мир","1 ₽","В наличии");
        var gg=StoreCompare221.Shops.Single(x=>x.Name=="GGsel");const string catalog="{\"data\":[{\"name\":\"Game STEAM KEY RU\",\"id_goods\":1,\"is_active\":true,\"hidden_from_search\":false,\"hidden_from_parents\":false,\"forbidden_type\":0,\"url\":\"game-key-123\",\"price_wmr\":100}],\"total\":1}";
        if(StoreLive222.ParseMarket(gg,42,"Game",catalog).Single().Price!=100||StoreLive222.ParseMarket(gg,42,"Game",catalog.Replace("STEAM KEY","STEAM ACCOUNT")).Length!=0||StoreLive222.ParseMarket(gg,42,"Game",catalog.Replace("is_active\":true","is_active\":false")).Length!=0)throw new Exception("GGsel direct JSON / flags");
        var k=StoreCompare221.Shops.Single(x=>x.Name=="KupiKod");var url="https://steam.kupikod.com/ru-ru/games/game";var r=KupiTable(k,42,"Game",html,url,"KZ");if(r.Length!=2||!r.Any(x=>x.Price==2294)||!r.Any(x=>x.Price==983)||KupiTable(k,43,"Game",html,url,"KZ").Length!=0||KupiTable(k,42,"Other",html,url,"KZ").Length!=0)throw new Exception("Kupi region / edition / identity");
    }
}
