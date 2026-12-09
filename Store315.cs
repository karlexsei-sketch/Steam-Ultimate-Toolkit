using System.Globalization;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
namespace SteamCardProfitScanner;

internal static class Store315
{
    // Country identity must come from a whole label, not a substring or currency.
    // Keep nonmatching flags and words so that ambiguous/negative labels cannot match.
    static string Normalize(string value)=>Regex.Replace(value.Replace("\u200b", "").Replace("\u200e", "").Replace("\u200f", "").Replace("\ufeff", ""),@"\s+"," ").Trim();
    internal static string RegionText(HtmlNode cell)=>Normalize(Store318.Text(cell));
    internal static bool ExactCountry(string text,string region)
    {
        if(!Regex.IsMatch(region,@"\A[A-Z]{2}\z"))return false;
        var labels=new HashSet<string>(StringComparer.OrdinalIgnoreCase){region,Store306.RegionName(region)};
        try{var info=new RegionInfo(region);if(info.TwoLetterISORegionName==region){labels.Add(info.EnglishName);labels.Add(info.NativeName);}}catch(ArgumentException){}
        var s=Normalize(text);
        string flag=string.Concat(region.Select(c=>char.ConvertFromUtf32(0x1F1E6+c-'A')));
        if(s.StartsWith(flag,StringComparison.Ordinal))s=s[flag.Length..].Trim();
        else if(s.EndsWith(flag,StringComparison.Ordinal))s=s[..^flag.Length].Trim();
        s=s.Replace("\ufe0f", "").Trim();
        if(labels.Contains(s))return true;
        foreach(var label in labels.Where(x=>!x.Equals(region,StringComparison.OrdinalIgnoreCase)))
            if(s.Equals(label+" ("+region+")",StringComparison.OrdinalIgnoreCase)||s.Equals(label+" "+region,StringComparison.OrdinalIgnoreCase)||s.Equals(region+" "+label,StringComparison.OrdinalIgnoreCase))return true;
        return false;
    }
    internal static HtmlNode[] Cells(HtmlNode row)=>row.ChildNodes.Where(n=>n.Name is "td" or "th").ToArray();
    internal static bool PlainCells(HtmlNode[] cells)=>cells.All(c=>c.GetAttributeValue("colspan","1")=="1"&&c.GetAttributeValue("rowspan","1")=="1"&&c.SelectSingleNode(".//table")==null);
    // Diagnostic labels are limited to simple public country text, not arbitrary HTML.
    internal static string Sample(string text)=>Regex.IsMatch(text,@"\A[\p{L}\p{M} ()-]{1,48}\z")?text:"[нестандартная метка]";
    internal static void Tests()
    {
        var shop=StoreCompare221.Shops.Single(x=>x.Name=="KupiKod");const string url="https://steam.kupikod.com/ru-ru/games/game";
        const string prefix="<h1>Game</h1><p>Steam App ID 42</p><h2>Standard Edition — Steam Gift</h2><table><thead><tr><th>Регион</th><th>Цена</th><th>Наличие</th></tr></thead><tbody>";
        string Row(string region,string price="500 ₽",string stock="В наличии")=>"<tr><th scope='row'>"+region+"</th><td>"+price+"</td><td>"+stock+"</td></tr>";
        StoreCompare221.Offer[] Parse(string rows,string country="KZ")=>Store304.KupiTable(shop,42,"Game",prefix+rows+"</tbody></table>",url,country);
        foreach(var label in new[]{"Казахстан","KZ","Kazakhstan","Казахстан (KZ)","<span>Казахстан</span><span>KZ</span>","🇰🇿 Казахстан","Казахстан 🇰🇿","Казах&#8203;стан"}){
            var q=Parse(Row(label));if(q.Length!=1||q[0].DeclaredRegion!="KZ"||q[0].Price!=500)throw new Exception("Mixed cells or country label: "+label);
        }
        foreach(var label in new[]{"Не Казахстан","Россия / Казахстан","Казахстан (RU)","🇷🇺 Казахстан","KZT","🇰🇿","Казахстан и Россия","KZ RU","Россия"})if(Parse(Row(label)).Length!=0)throw new Exception("Ambiguous country: "+label);
        if(Parse(Row("Казахстан")+Row("KZ","600 ₽")).Length!=0||Parse(Row("Казахстан")+Row("KZ","500 ₽","Нет в наличии")).Length!=0)throw new Exception("Country aliases must preserve conflict detection");
        if(Parse(Row("Казахстан").Replace("<td>500","<td colspan='2'>500")).Length!=0)throw new Exception("Ambiguous table geometry");
        var fourCols=prefix.Replace("<th>Наличие</th>","<th>Наличие</th><th>Доставка</th>")+Row("Казахстан").Replace("</tr>","<td>15 минут</td></tr>")+"</tbody></table>";
        if(Store304.KupiTable(shop,42,"Game",fourCols,url,"KZ").Single().Price!=500)throw new Exception("Four-column public table shape");
        if(Parse(Row("Казахстан")+Row("Казахстан","600 ₽").Replace("<td>600","<td colspan='2'>600")).Length!=0)throw new Exception("Malformed competing row must not hide a conflict");
        if(Parse(Row("Весь мир")).Single().DeclaredRegion!=null)throw new Exception("Global is not proof of country");
        if(Parse(Row("Germany"),"DE").Single().DeclaredRegion!="DE")throw new Exception("ISO region English label");
        Store304.KupiTable(shop,42,"Game",prefix+Row("Россия")+"</tbody></table>",url,"KZ",out var diagnostic);
        if(!diagnostic.Contains("строки региона: 0")||!diagnostic.Contains("Россия")||!diagnostic.Contains("th-строки: 1"))throw new Exception("Bounded region diagnostics");
    }
}
