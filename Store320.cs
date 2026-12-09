using HtmlAgilityPack;
namespace SteamCardProfitScanner;

// Known catalogue title nodes distinguish game name from surrounding price / discount text.
// Only an exact, visible, non-conflicting title can supply a route; this is never a quote.
internal static class Store320
{
    static bool HasClass(HtmlNode n,string value)=>n.GetAttributeValue("class","").Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries).Contains(value,StringComparer.Ordinal);
    static bool RouteTitle(string label,string game)=>StoreLive222.Matches(label,game)||StoreLive222.Matches(label,game+" (Steam)");
    internal static bool RetailLinkTitle(StoreCompare221.Shop shop,HtmlNode anchor,string game)
    {
        if(Store3112.LinkTitle(anchor,game))return true;
        if(!Store318.Visible(anchor)||string.IsNullOrWhiteSpace(game))return false;
        string? name=shop.Name switch{"SteamBuy"=>"search-result__title","SteamPay"=>"catalog-item__name","GabeStore"=>"shop-item__name","Zaka-Zaka"=>"game-block-name",_=>null};
        if(name==null)return false;
        var simple=new[]{Store318.Text(anchor),anchor.GetAttributeValue("aria-label",""),anchor.GetAttributeValue("title","")}.Concat(anchor.Descendants("img").Where(Store318.Visible).Select(n=>n.GetAttributeValue("alt",""))).Select(Store318.Clean).Where(x=>x.Length>0).ToArray();
        if(simple.Length>0&&simple.All(x=>RouteTitle(x,game)))return true;
        var nodes=anchor.Descendants().Prepend(anchor).Where(n=>(HasClass(n,name)||n.GetAttributeValue("itemprop","").Equals("name",StringComparison.Ordinal))&&Store318.Visible(n)).Take(3).ToArray();
        if(nodes.Length!=1||!RouteTitle(Store318.Text(nodes[0]),game))return false;
        // Explicit accessible labels and image alternatives must not contradict the selected name.
        var labels=new[]{anchor.GetAttributeValue("aria-label",""),anchor.GetAttributeValue("title","")}.Concat(anchor.Descendants("img").Where(Store318.Visible).Select(n=>n.GetAttributeValue("alt",""))).Select(Store318.Clean).Where(x=>x.Length>0);
        return labels.All(x=>RouteTitle(x,game));
    }
    internal static void Tests()
    {
        foreach(var pair in new[]{("SteamBuy","search-result__title","/steam/"),("SteamPay","catalog-item__name","/game/"),("GabeStore","shop-item__name","/game/"),("Zaka-Zaka","game-block-name","/game/")}){
            var shop=StoreCompare221.Shops.Single(s=>s.Name==pair.Item1);string html=$"<a href='{pair.Item3}game'><span class='{pair.Item2}'>Game</span><span>900 ₽</span></a>";
            string? Candidate(string h)=>Store3110.RetailCandidate(shop,"Game",h);
            if(Candidate(html.Replace("Game</span>","Game (Steam)</span>"))==null||Candidate(html.Replace("Game</span>","Game (Xbox)</span>"))!=null||Candidate(html.Replace($"class='{pair.Item2}'","itemprop='name'"))==null||Candidate(html.Replace("<span>900 ₽</span>","<span itemprop='name'>Other</span>"))!=null||Candidate(html)==null||Candidate(html.Replace("Game</span>","Game DLC</span>"))!=null||Candidate(html.Replace("<span class=","<span hidden class="))!=null||Candidate(html.Replace("<a href=","<a aria-label='Other' href="))!=null||Candidate(html+html.Replace("game'","other'"))!=null)throw new Exception("Visible exact retail route: "+pair.Item1);
        }
    }
}
