using System.IO;
namespace SteamCardProfitScanner;

internal static class InventoryMonitor350
{
    internal const string Operation="Фоновая оценка инвентаря";
    internal static bool Valid(Task110 t)=>t.Operation==Operation&&SteamIdentity142.Valid(t.Account)&&Inventory210.Games.Any(g=>g.AppId==t.AppId)&&t.Country!=null&&t.Country.Length==2&&t.Country.All(c=>c is >= 'A' and <= 'Z')&&t.Currency!=null&&Currencies.Ids.ContainsKey(t.Currency)&&t.IntervalMinutes>=30&&t.IntervalMinutes<=10080&&t.Cursor>=0;
    internal static int Advance(int cursor)=>cursor==int.MaxValue?0:cursor+1;
    internal static string[] Items(InventoryUnified151 snap,DateTimeOffset now)
    {
        if(snap.At==default||snap.At>now||now-snap.At>TimeSpan.FromHours(24))throw new InvalidDataException("Нужен полный снимок инвентаря не старше 24 часов.");
        if(snap.Rows.Any(r=>r==null||r.Quantity<=0||string.IsNullOrWhiteSpace(r.Hash)))throw new InvalidDataException("Некорректная строка инвентаря.");
        return snap.Rows.Where(r=>r.Marketable).Select(r=>r.Hash).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
    }
    internal static bool SameScope(Task110 a,Task110 b)=>a.Operation==Operation&&b.Operation==Operation&&a.Account==b.Account&&a.AppId==b.AppId&&a.Country==b.Country&&a.Currency==b.Currency;
    internal static bool StillCurrent(Task110 due,Task110[] rules)=>rules.Count(x=>x.Id==due.Id)==1&&rules.Any(x=>x==due&&x.Enabled);
    internal static void Tests()
    {
        var now=DateTimeOffset.UtcNow;var t=new Task110(Guid.NewGuid(),"76561198000000000",Operation,now,30,true,"",730,"KZ","KZT",0);
        void Check(bool b){if(!b)throw new Exception("InventoryMonitor350 regression");}
        var legacy=System.Text.Json.JsonSerializer.Deserialize<PriceWatch120>("""{"Id":"00000000-0000-0000-0000-000000000001","Hash":"Card","Country":"KZ","Currency":"KZT","Target":1,"Below":true,"Enabled":true,"Next":"2026-01-01T00:00:00Z"}""");Check(legacy?.AppId==753);
        Check(Valid(t)&&!Valid(t with{IntervalMinutes=15})&&!Valid(t with{Currency="BAD"})&&!Valid(t with{AppId=1})&&!Valid(t with{Country="kz"}));
        Check(StillCurrent(t,new[]{t})&&!StillCurrent(t,new[]{t with{Enabled=false}})&&!StillCurrent(t,new[]{t,t})&&!StillCurrent(t,Array.Empty<Task110>()));
        Check(SameScope(t,t with{Cursor=9})&&!SameScope(t,t with{Currency="USD"})&&Advance(int.MaxValue)==0);
        var r=new InventoryEntry151("B",null,"","","",1,true,true,"");var snap=new InventoryUnified151(now,new[]{r,r with{Hash="A"},r,r with{Hash="C",Marketable=false}});
        Check(Items(snap,now).SequenceEqual(new[]{"A","B"}));
        bool rejected=false;try{Items(snap with{At=now.AddHours(-25)},now);}catch(InvalidDataException){rejected=true;}Check(rejected);
    }
}

public sealed partial class MainWindow
{
    void ConfigureInventoryMonitor350(string id,int app,string cc,string currency,bool enable)
    {
        if(steamId!=id)throw new InvalidOperationException("Аккаунт изменился.");
        var rule=new Task110(Guid.NewGuid(),id,InventoryMonitor350.Operation,DateTimeOffset.Now.AddMinutes(30),30,true,"Ожидает",app,cc,currency,0);
        if(!InventoryMonitor350.Valid(rule))throw new InvalidDataException("Некорректные параметры наблюдения.");
        var tasks=MarketPlus280.Strict<Task110>("tasks-v110.json");
        var existing=tasks.Where(t=>InventoryMonitor350.SameScope(t,rule)).ToArray();
        if(enable&&existing.Any(t=>t.Enabled))return;
        if(enable&&tasks.Length>=200&&existing.Length==0)throw new InvalidDataException("Лимит 200 заданий планировщика.");
        var rest=tasks.Where(t=>!InventoryMonitor350.SameScope(t,rule)).ToArray();
        LocalState.Write("tasks-v110.json",enable?rest.Append(rule).ToArray():rest);
    }
    async Task<string> RunInventoryMonitor350(Task110 due,CancellationToken stop)
    {
        if(!InventoryMonitor350.Valid(due))throw new InvalidDataException("Некорректное задание.");
        using var token=CancellationTokenSource.CreateLinkedTokenSource(stop);token.CancelAfter(TimeSpan.FromSeconds(70));
        extraBusy=true;extraCancel=token;UpdateControls();
        try{
            void Check(){token.Token.ThrowIfCancellationRequested();if(!InventoryMonitor350.StillCurrent(due,ReadTasks110()))throw new OperationCanceledException("Задание изменено.");}
            Check();var snap=SteamParser.ReadInventory151(due.Account,due.AppId)??throw new InvalidDataException("Нет полного снимка инвентаря.");
            var items=InventoryMonitor350.Items(snap,DateTimeOffset.UtcNow);
            string file=due.AppId==753?QuoteFile120:Inventory210.PriceFile(due.AppId);
            Quote120? q=null;
            if(items.Length>0){
                var hash=items[due.Cursor%items.Length];
                using var parser=new SteamParser{Log=Log};
                var o=await parser.QuoteOrder(hash,due.Country,due.Currency,MinFee(),token.Token,due.AppId);
                Check();if(o.Currency!=due.Currency)throw new InvalidDataException("Steam вернул другую валюту.");
                q=new Quote120(DateTimeOffset.UtcNow,hash,due.Country,due.Currency,o.Sell,o.Buy,o.SellCount,o.BuyCount);
            }
            Check();var latest=SteamParser.ReadInventory151(due.Account,due.AppId)??throw new InvalidDataException("Снимок исчез.");
            if(latest.At!=snap.At||!latest.Rows.SequenceEqual(snap.Rows))throw new InvalidDataException("Снимок изменился, оценка отложена.");
            var now=DateTimeOffset.UtcNow;InventoryMonitor350.Items(latest,now);
            var quotes=MarketPlus280.Strict<Quote120>(file);
            var updated=q==null?quotes:quotes.Append(q).TakeLast(12000).ToArray();
            var value=MarketPlus280.Value(latest,due.AppId,due.Country,due.Currency,updated,now);
            var key=MarketPlus280.ValueFile(due.Account,due.AppId);
            var history=MarketPlus280.Strict<MarketPlus280.Valuation>(key).Append(value).TakeLast(3000).ToArray();
            Check();if(q!=null)LocalState.Write(file,updated);LocalState.Write(key,history);
            return $"AppID {due.AppId}; {due.Country}/{due.Currency}; оценено {value.Priced}/{value.Types} типов; {value.PricedQuantity}/{value.Quantity} шт.; частичная стоимость {value.GrossAtAsk?.ToString("0.00")??"нет данных"}";
        }catch(OperationCanceledException)when(!stop.IsCancellationRequested&&InventoryMonitor350.StillCurrent(due,ReadTasks110())){
            throw new InvalidDataException("Фоновое наблюдение остановлено или истёк тайм-аут; следующая попытка не ранее чем через час.");
        }finally{if(ReferenceEquals(extraCancel,token)){extraCancel=null;extraBusy=false;if(!shutdown110.IsCancellationRequested)UpdateControls();}}
    }
}
