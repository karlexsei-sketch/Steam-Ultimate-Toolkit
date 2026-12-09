namespace SteamCardProfitScanner;
internal static class Store314
{
    internal static void Tests()
    {
        var shop=StoreCompare221.Shops.Single(x=>x.Name=="KupiKod");
        const string url="https://steam.kupikod.com/ru-ru/games/game";
        const string head="<h1>Game</h1><h1>Game</h1><p>Steam ID: 42</p>";
        const string start="<h2>Standard Edition — Steam Gift</h2><table><tr><th>Регион</th><th>Цена</th><th>Наличие</th></tr>";
        string Row(string region,string price,string stock)=>"<tr><td>"+region+"</td><td>"+price+"</td><td>"+stock+"</td></tr>";
        var ok=head+start+Row("Казахстан","500 ₽","В наличии")+"</table>";
        var quotes=Store304.KupiTable(shop,42,"Game",ok,url,"KZ",out var diagnostic);
        if(quotes.Single().Price!=500||quotes[0].DeclaredRegion!="KZ"||!diagnostic.Contains("котировки: 1"))throw new Exception("Repeated headings or Steam ID variant");
        foreach(var row in new[]{Row("KZ","600 ₽","В наличии"),Row("KZ","500 ₽","Нет в наличии"),Row("KZ","500 ₽ 700 ₽","В наличии")}){
            if(Store304.KupiTable(shop,42,"Game",ok+start+row+"</table>",url,"KZ").Length!=0)throw new Exception("Conflicting region rows");
        }
        if(Store304.KupiTable(shop,42,"Game",ok.Replace("<h1>Game</h1><h1>Game</h1>","<h1>Game</h1><h1>Other</h1>"),url,"KZ",out diagnostic).Length!=0||!diagnostic.Contains("h1:"))throw new Exception("Title diagnostic");
        if(Store304.KupiTable(shop,43,"Game",ok,url,"KZ",out diagnostic).Length!=0||!diagnostic.Contains("AppID"))throw new Exception("AppID diagnostic");
        if(Store304.KupiTable(shop,42,"Game",ok.Replace("Казахстан","Россия"),url,"KZ",out diagnostic).Length!=0||!diagnostic.Contains("строки региона: 0"))throw new Exception("Region diagnostic");
    }
}
