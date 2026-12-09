namespace SteamCardProfitScanner;

internal static class Store309
{
    // A previously fetched quote is not a current price indefinitely, even if its source label survived.
    internal static bool IsFresh(DateTimeOffset at,DateTimeOffset now)=>at>=now.AddHours(-1)&&at<=now.AddMinutes(1);
    internal static StoreCompare221.Offer[] Unique(IEnumerable<StoreCompare221.Offer> offers,out int conflicts)
    {
        conflicts=0;var result=new List<StoreCompare221.Offer>();
        foreach(var group in offers.GroupBy(x=>(x.Url,x.Kind,x.Region,x.DeclaredRegion))){
            // Do not arbitrarily select the last price from contradictory catalogue records.
            if(group.Select(x=>(x.Price,x.Currency)).Distinct().Count()!=1){conflicts++;continue;}
            result.Add(group.OrderByDescending(x=>x.At).First());
        }
        return result.ToArray();
    }
    internal static void Tests()
    {
        var now=DateTimeOffset.UtcNow;var a=new StoreCompare221.Offer(Guid.Empty,42,"Test","Game Steam KEY KZ","Ключ Steam","KZ",100,"RUB","https://example.com/game","Каталог",now){DeclaredRegion="KZ"};
        if(!IsFresh(now,now)||IsFresh(now.AddHours(-2),now)||IsFresh(now.AddMinutes(2),now)||Store308.Comparable(a with{At=now.AddHours(-2)},"KZ"))throw new Exception("Quote freshness");
        if(Unique(new[]{a,a with{Price=200}},out int conflicts).Length!=0||conflicts!=1)throw new Exception("Conflicting quote prices");
        if(Unique(new[]{a,a with{Currency="USD"}},out conflicts).Length!=0||conflicts!=1)throw new Exception("Conflicting quote currencies");
        if(Unique(new[]{a,a with{At=now.AddSeconds(-1)}},out conflicts).Single()!=a||conflicts!=0)throw new Exception("Identical price deduplication");
        if(Unique(new[]{a,a with{Region="RU",DeclaredRegion="RU",Price=200}},out conflicts).Length!=2||conflicts!=0)throw new Exception("Distinct regions");
    }
}
