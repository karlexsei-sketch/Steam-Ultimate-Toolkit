using System.Globalization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;

internal static class Store319
{
    // A seller's explicit delivery instructions are evidence, not an independent activation test.
    internal static string? SteamBuyKind(string html,string game)
    {
        if(html.Length>4_000_000)return null;
        var doc=new HtmlDocument();doc.LoadHtml(html);
        var heads=doc.DocumentNode.Descendants("h1").Where(Store318.Visible).ToArray();
        if(heads.Length!=1||!StoreLive222.Matches(Store318.Text(heads[0]),"Купить "+game))return null;
        var nodes=doc.DocumentNode.Descendants().Take(30001).ToArray();if(nodes.Length>30000)return null;
        var text=nodes.Skip(Array.IndexOf(nodes,heads[0])+1).Where(n=>n.NodeType==HtmlNodeType.Text&&Store318.Visible(n)).Select(n=>Store318.Clean(n.InnerText)).Where(s=>s.Length>0).ToArray();
        const string heading="Активация продукта в Steam";
        if(text.Count(t=>t==heading)!=1)return null;
        int start=Array.IndexOf(text,heading),end=Array.IndexOf(text,"Минимальные системные требования",start+1);
        if(end<=start+1||end-start>100)return null;
        var section=string.Join(" ",text.Skip(start+1).Take(end-start-1));if(section.Length>4000)return null;
        if(Regex.IsMatch(section,@"не\s+(?:будет\s+)?(?:отправлен\w*|выдан\w*|предоставлен\w*)|не\s+в\s+виде\s+подарка|не\s+является\s+подарком",RegexOptions.IgnoreCase))return null;
        // Negative instructions must not satisfy the positive delivery phrases below.
        if(Regex.IsMatch(section,@"\b(?:не|нельзя|невозможно|запрещено|без)\s+(?:(?:нужно|надо|можно|следует|будет|требуется|необходимо|вам|полученный|введённый)\s+){0,4}(?:ввест\w*|введ\w*|ввод\w*|активир\w*|получ\w*|ключ\w*|подар\w*|гифт\w*|отправ\w*|выда\w*)|(?:ключ|подарок|гифт)\s+не\s+(?:выда\w*|предостав\w*|отправ\w*|доступ\w*|требу\w*)",RegexOptions.IgnoreCase))return null;
        bool gift=Regex.IsMatch(section,@"(?:в виде подарка|в виде гифта|в виде подарка \(гифта\))",RegexOptions.IgnoreCase)&&Regex.IsMatch(section,@"\bбот(?:а|у|ом)?\b",RegexOptions.IgnoreCase)&&Regex.IsMatch(section,@"(?:ссылк[ауи] на (?:свой |ваш )?профиль|SteamID)",RegexOptions.IgnoreCase);
        bool key=Regex.IsMatch(section,@"введите (?:полученный )?ключ активации",RegexOptions.IgnoreCase)&&Regex.IsMatch(section,@"активировать (?:продукт в|через) Steam",RegexOptions.IgnoreCase);
        if(gift==key)return null;
        if(gift&&Regex.IsMatch(section,@"ключ активации|steam key|код активации",RegexOptions.IgnoreCase))return null;
        if(key&&Regex.IsMatch(section,@"подар(?:ок|ка|ком)|гифт|\bбот(?:а|у|ом)?\b",RegexOptions.IgnoreCase))return null;
        return gift?"Подарок Steam":"Ключ Steam";
    }
    // Join only an adjacent number and a standalone RUB symbol; do not join arbitrary page text.
    internal static decimal? PlayerokPrice(string[] texts)
    {
        const string number=@"(?:[0-9]+|[0-9]{1,3}(?: [0-9]{3})+)(?:[.,][0-9]{1,2})?";
        var values=new List<decimal>();
        for(int i=0;i<texts.Length;i++){
            var s=texts[i];
            if(s=="₽")return null; // orphan currency
            if(i+1<texts.Length&&texts[i+1]=="₽"&&Regex.IsMatch(s,"\\A"+number+"\\z")){s+=" ₽";i++;}
            var m=Regex.Match(s,"\\A("+number+")\\s*₽\\z");
            if(!m.Success){if(s.Contains('₽')||Regex.IsMatch(s,@"[$€₴₸]|\b(?:USD|EUR|KZT|UAH)\b",RegexOptions.IgnoreCase))return null;continue;}
            if(!decimal.TryParse(m.Groups[1].Value.Replace(" ","").Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var v)||v<=0||v>1_000_000_000m)return null;
            values.Add(v);
        }
        return values.Count==1?values[0]:null;
    }
    internal static void Tests()
    {
        const string prefix="<h1>Купить Game</h1><div>Активация:</div><div>Steam</div><div>Регион:</div><div>Россия, Казахстан</div><div>Язык:</div><h2>Активация продукта в Steam</h2>";
        const string gift="<ol><li>Предоставьте ссылку на свой профиль в Steam или SteamID</li><li>Добавьте нашего бота в друзья</li><li>Игра будет отправлена вам в виде подарка (гифта).</li></ol>";
        const string key="<ol><li>Активировать продукт в Steam</li><li>Введите ключ активации.</li></ol>";
        const string end="<h2>Минимальные системные требования</h2>";
        if(SteamBuyKind(prefix+gift+end,"Game")!="Подарок Steam"||SteamBuyKind(prefix+key+end,"Game")!="Ключ Steam")throw new Exception("SteamBuy delivery instructions");
        foreach(var bad in new[]{prefix+gift+key+end,prefix+gift,prefix+end+gift,prefix+"<div hidden>"+gift+"</div>"+end,prefix.Replace("Купить Game","Купить Other")+gift+end,prefix+gift.Replace("бота","продавца")+end,prefix+gift.Replace("будет отправлена","не будет отправлена")+end,prefix+key.Replace("Введите","Не введите")+end,prefix+key.Replace("Активировать","Нельзя активировать")+end,prefix+gift+"<p>Подарок не доступен</p>"+end,prefix+gift+end+"<h2>Активация продукта в Steam</h2>"})if(SteamBuyKind(bad,"Game")!=null)throw new Exception("Ambiguous delivery");
        var o=new StoreCompare221.Offer(Guid.Empty,42,"SteamBuy","Game","Не проверен","Проверить регион",100,"RUB","https://steambuy.com/steam/game-russia/","Страница",DateTimeOffset.UtcNow);
        var actual=Store318.SteamBuyEvidence(o,prefix+gift+end,"Game","KZ");if(actual.Kind!="Подарок Steam"||actual.DeclaredRegion!="KZ"||!Store308.Comparable(actual,"KZ"))throw new Exception("Delivery/region combination");
        if(PlayerokPrice(new[]{"1 299","₽","-20%","1599"})!=1299||PlayerokPrice(new[]{"849 ₽"})!=849)throw new Exception("Split currency");
        foreach(var bad in new[]{new[]{"₽","849"},new[]{"849 ₽","900","₽"},new[]{"1 2","₽"},new[]{"849 ₽","10 USD"},new[]{"0","₽"},new[]{"849 ₽","цена 900 ₽"}})if(PlayerokPrice(bad)!=null)throw new Exception("Ambiguous price");
        const string page="<section><span>849</span><span>₽</span><h1>Game Steam KEY RU</h1><div>Способ получения</div><div>Ключ активации</div><button>Купить</button></section>";
        if(Store318.PlayerokCard(page,"Game Steam KEY RU")?.Price!=849)throw new Exception("Split price integration");
    }
}
