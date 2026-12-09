using System.Globalization;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace SteamCardProfitScanner;

// Read-only contract adapters. A changed/unknown response is never interpreted as an empty catalogue.
internal static class StoreContract404
{
    internal sealed record Row(int AppId,string Name);
    internal sealed record Page(int Total,Row[] Rows);
    static bool PositiveId(string text,out int value)=>int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out value)&&value>0;
    static bool AppLink(string text,out int id)
    {
        id=0;
        var link=WebUtility.HtmlDecode(text);
        if(link.StartsWith("/app/",StringComparison.Ordinal))link="https://store.steampowered.com"+link;
        if(!Uri.TryCreate(link,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.IdnHost!="store.steampowered.com"||!uri.IsDefaultPort||uri.UserInfo.Length!=0)return false;
        var match=Regex.Match(uri.AbsolutePath,@"\A/app/([0-9]+)(?:/|\z)",RegexOptions.CultureInvariant);
        return match.Success&&PositiveId(match.Groups[1].Value,out id);
    }
    static bool Class(HtmlNode node,string name)=>node.GetAttributeValue("class","").Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Contains(name,StringComparer.OrdinalIgnoreCase);
    internal static Page Parse(JsonElement root,int start)
    {
        if(start<0||root.ValueKind!=JsonValueKind.Object||!Store3110.UniqueJson(root))throw new InvalidDataException("Изменился формат каталога Steam.");
        if(!root.TryGetProperty("results_html",out _)&&root.TryGetProperty("response",out var response)&&response.ValueKind==JsonValueKind.Object)root=response;
        if(!root.TryGetProperty("results_html",out var html)||html.ValueKind!=JsonValueKind.String||!root.TryGetProperty("total_count",out var count)||
            (count.ValueKind!=JsonValueKind.Number&&count.ValueKind!=JsonValueKind.String)||!int.TryParse(count.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out int total)||total<0)
            throw new InvalidDataException("Steam изменил поля каталога: результаты и количество не подтверждены.");
        var raw=html.GetString()??"";if(raw.Length>8_000_000)throw new InvalidDataException("Слишком большой ответ каталога Steam.");
        var doc=new HtmlDocument();doc.LoadHtml(raw);
        var rows=new Dictionary<int,Row>();bool recognizedNonApp=false;
        foreach(var node in doc.DocumentNode.Descendants("a")){
            string attr=node.GetAttributeValue("data-ds-appid","");bool result=Class(node,"search_result_row");
            if(attr.Length==0&&!result)continue;
            if(!Store318.Visible(node))continue;
            var href=node.GetAttributeValue("href","");bool linked=AppLink(href,out var linkId);
            if(attr.Length!=0){
                // Packages/bundles can list many AppIDs; never attribute their price to one game.
                if(!PositiveId(attr,out int attributeId)){
                    if(Regex.IsMatch(attr,@"\A[0-9]+(?:,[0-9]+)+\z"))recognizedNonApp=true;
                    continue;
                }
                if(!linked){if(result&&Uri.TryCreate(WebUtility.HtmlDecode(href),UriKind.Absolute,out var package)&&package.Scheme=="https"&&package.IdnHost=="store.steampowered.com"&&package.IsDefaultPort&&package.UserInfo.Length==0&&(package.AbsolutePath.StartsWith("/sub/",StringComparison.Ordinal)||package.AbsolutePath.StartsWith("/bundle/",StringComparison.Ordinal)))recognizedNonApp=true;continue;}
                if(attributeId!=linkId)throw new InvalidDataException("Steam вернул противоречивый AppID каталога.");
            }else if(!linked){
                if(result&&Uri.TryCreate(WebUtility.HtmlDecode(href),UriKind.Absolute,out var package)&&package.Scheme=="https"&&package.IdnHost=="store.steampowered.com"&&package.IsDefaultPort&&package.UserInfo.Length==0&&(package.AbsolutePath.StartsWith("/sub/",StringComparison.Ordinal)||package.AbsolutePath.StartsWith("/bundle/",StringComparison.Ordinal)))recognizedNonApp=true;
                continue;
            }
            var label=node.Descendants().FirstOrDefault(x=>Class(x,"title"))?.InnerText??node.GetAttributeValue("aria-label","");
            var name=WebUtility.HtmlDecode(label).Trim();if(name.Length==0||name.Length>512)name=linkId.ToString(CultureInfo.InvariantCulture);
            rows.TryAdd(linkId,new Row(linkId,name));
        }
        if(rows.Count==0&&!recognizedNonApp&&start<total)throw new InvalidDataException("Steam сообщает о результатах, но структура строк каталога не распознана.");
        if(rows.Count>50||rows.Count>0&&start>=total)throw new InvalidDataException("Противоречивое количество результатов Steam.");
        return new Page(total,rows.Values.ToArray());
    }
    internal static bool Price(JsonElement root,int id,out string currency,out long price)
    {
        currency="";price=0;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty(id.ToString(CultureInfo.InvariantCulture),out var item)||item.ValueKind!=JsonValueKind.Object||
            !item.TryGetProperty("success",out var ok)||ok.ValueKind!=JsonValueKind.True||!item.TryGetProperty("data",out var d)||d.ValueKind!=JsonValueKind.Object||
            !d.TryGetProperty("price_overview",out var p)||p.ValueKind!=JsonValueKind.Object||!p.TryGetProperty("final",out var f)||(f.ValueKind!=JsonValueKind.Number&&f.ValueKind!=JsonValueKind.String)||
            !long.TryParse(f.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out var amount)||amount<=0||!p.TryGetProperty("currency",out var c)||c.ValueKind!=JsonValueKind.String)return false;
        var cur=c.GetString()??"";if(!Regex.IsMatch(cur,@"\A[A-Z]{3}\z",RegexOptions.CultureInvariant))return false;
        currency=cur;price=amount;return true;
    }
    internal static void Tests()
    {
        Page Fixture(string html,int total=2){using var d=JsonDocument.Parse(JsonSerializer.Serialize(new{results_html=html,total_count=total}));return Parse(d.RootElement,0);}
        var normal="<a data-ds-appid='123' class='search_result_row' href='https://store.steampowered.com/app/123/Test/'><span class='title'>A &amp; B</span></a>";
        var alternate="<a class='search_result_row other' href='https://store.steampowered.com/app/456/' aria-label='Fallback'></a>";
        var page=Fixture(normal+alternate);if(page.Rows.Length!=2||page.Rows[0]!=new Row(123,"A & B")||page.Rows[1]!=new Row(456,"Fallback"))throw new Exception("Store catalogue adapters");
        if(Fixture("<a class='search_result_row' href='https://store.steampowered.com/sub/999/'>Package</a>").Rows.Length!=0)throw new Exception("Package attributed to game");
        void Reject(string html){try{_=Fixture(html);}catch(InvalidDataException){return;}throw new Exception("Unknown catalogue accepted");}
        Reject("<html>login</html>");Reject(normal.Replace("/app/123/","/app/789/"));Reject(alternate.Replace("store.steampowered.com","untrusted.invalid"));
        if(Fixture(alternate.Replace("https://store.steampowered.com", "")).Rows.Single().AppId!=456)throw new Exception("Relative catalogue link");
        Reject(alternate.Replace("class=", "hidden class="));

        using var wrapped=JsonDocument.Parse(JsonSerializer.Serialize(new{response=new{results_html=alternate,total_count="1"}}));if(Parse(wrapped.RootElement,0).Rows.Length!=1)throw new Exception("Wrapped catalogue");
        using var prices=JsonDocument.Parse("{\"123\":{\"success\":true,\"data\":{\"price_overview\":{\"currency\":\"KZT\",\"final\":\"1500\"}}},\"456\":null}");
        if(!Price(prices.RootElement,123,out var currency,out long price)||currency!="KZT"||price!=1500||Price(prices.RootElement,456,out _,out _))throw new Exception("Price contract");
    }
}
