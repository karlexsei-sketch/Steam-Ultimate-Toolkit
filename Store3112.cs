using HtmlAgilityPack;
using System.IO;
namespace SteamCardProfitScanner;

internal static class Store3112
{
    // A label is only a navigation candidate. Never infer the offer price, country or delivery from it.
    internal static bool LinkTitle(HtmlNode a,string game)
    {
        if(!Store318.Visible(a)||string.IsNullOrWhiteSpace(game))return false;
        var labels=new List<string>{Store318.Text(a),a.GetAttributeValue("aria-label",""),a.GetAttributeValue("title","")};
        labels.AddRange(a.Descendants("img").Where(Store318.Visible).Select(n=>n.GetAttributeValue("alt","")));
        var nonempty=labels.Select(Store318.Clean).Where(x=>x.Length>0).ToArray();
        return nonempty.Length>0&&nonempty.All(x=>StoreLive222.Matches(x,game));
    }
    internal static bool CardVisible(params HtmlNode[] nodes)=>nodes.All(Store318.Visible);
    internal static void Tests()
    {
        var shop=StoreCompare221.Shops.Single(s=>s.Name=="GabeStore");
        string? Candidate(string html)=>Store3110.RetailCandidate(shop,"Game",html);
        const string card="<a href='/game/game' aria-label='Game'><img alt='Game'></a>";
        if(Candidate(card)!="https://gabestore.ru/game/game"||Candidate("<a href='/game/game' title='Game'></a>")==null)throw new Exception("Accessible catalogue route");
        foreach(var bad in new[]{card.Replace("alt='Game'","alt='Game DLC'"),card.Replace("aria-label='Game'","aria-label='Other'"),card.Replace("<a ","<a hidden "),card.Replace("/game/game","/search/game"),card+card.Replace("/game/game","/game/other"),"<a href='/game/game'><img hidden alt='Game'></a>","<a href='/game/game' title='Game'>Other</a>"})if(Candidate(bad)!=null)throw new Exception("Ambiguous accessible route");
        var steam=StoreCompare221.Shops.Single(s=>s.Name=="SteamPay");
        const string html="<a class='catalog-item' href='/game/game'><div class='catalog-item__name'>Game</div><span class='catalog-item__price-span'>100 ₽</span></a>";
        int Count(string x)=>StoreLive222.ParseHtml(steam,42,"Game",x).Length;
        if(Count(html)!=1||Count(html.Replace("<a ","<a hidden "))!=0||Count(html.Replace("<span ","<span aria-hidden='true' "))!=0||Count(html.Replace("100 ₽","<span hidden>100 ₽</span>"))!=0||Count(html.Replace("Game</div>","<span hidden>Game</span></div>"))!=0)throw new Exception("Hidden catalogue evidence");
        var igm=StoreCompare221.Shops.Single(s=>s.Name=="IGM.GG");
        bool refused=false;try{StoreLive222.ParseJson(igm,42,"Game","{\"data\":{\"items\":[]},\"DATA\":{\"items\":[]}}");}catch(InvalidDataException){refused=true;}
        if(!refused)throw new Exception("Ambiguous catalogue JSON");
    }
}
