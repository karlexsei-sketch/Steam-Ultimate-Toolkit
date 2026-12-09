using System.IO;
using System.Text;
using System.Text.Json;
namespace SteamCardProfitScanner;
internal static class Safety317
{
    internal static void Tests()
    {
        const string card="<article><strong>Game</strong><span>659 р</span><span>экономия -82%</span><del>3599 р</del><span>Мгновенная доставка</span><button>Купить сейчас</button><button>Добавить в корзину</button></article>";
        string Page(string body)=>"<h1>Купить Game</h1>"+body+"<div>Активация:</div><div>Steam</div>";
        if(Store316.SteamBuyCard(Page(card),"Game")?.Price!=659)throw new Exception("SteamBuy delivery variant");
        foreach(var bad in new[]{card.Replace("Купить сейчас","Нет в наличии"),card.Replace("<button>Добавить","<button disabled>Добавить"),card.Replace("659 р","659 USD"),card.Replace("<strong>Game","<strong>Game Deluxe")})if(Store316.SteamBuyCard(Page(bad),"Game")!=null)throw new Exception("Unsafe SteamBuy card");
        const string account="76561198000000000";var now=DateTimeOffset.UtcNow;
        var page=new Ledger310.Page(account,now,new[]{new Ledger310.Row("1 Dec","Game","Purchase","$1.00")},false);
        var json=JsonSerializer.Serialize(page);
        foreach(var invalid in new[]{json.Replace("\"Total\":\"$1.00\"","\"Total\":\"$1.00\",\"Total\":\"$2.00\""),json.Replace("\"Total\":\"$1.00\"","\"Total\":\"$1.00\",\"total\":\"$2.00\"")}){
            bool refused=false;try{Ledger316.Parse(Encoding.UTF8.GetBytes(invalid),account,now);}catch(InvalidDataException){refused=true;}if(!refused)throw new Exception("Duplicate nested financial evidence fields");
        }
        if(Ledger316.Parse(Encoding.UTF8.GetBytes(json),account,now).Rows.Length!=1)throw new Exception("Valid legacy snapshot");
    }
}
