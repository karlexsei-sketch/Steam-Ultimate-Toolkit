using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace SteamCardProfitScanner;

internal static class MarketPlus280
{
    internal sealed record Level(decimal Price,long Quantity,long Cumulative);
    internal sealed record Book(CardOrder Top,Level[] Bids,Level[] Asks);
    internal static Level[] Levels(JsonElement book,string field,bool bids,long best)
    {
        if(!book.TryGetProperty(field,out var array)||array.ValueKind==JsonValueKind.Null)return Array.Empty<Level>();
        if(array.ValueKind!=JsonValueKind.Array||array.GetArrayLength()%2!=0||array.GetArrayLength()>20000)throw new InvalidDataException("Некорректный формат уровней Steam.");
        var numbers=array.EnumerateArray().ToArray();var result=new List<Level>();long cumulative=0,previous=0;
        for(int i=0;i<numbers.Length;i+=2){if(!numbers[i].TryGetInt64(out long price)||!numbers[i+1].TryGetInt64(out long quantity)||price<=0||quantity<=0||(i==0&&price!=best)||(i>0&&(bids?price>=previous:price<=previous)))throw new InvalidDataException("Несогласованные уровни стакана Steam.");cumulative=checked(cumulative+quantity);result.Add(new(price/100m,quantity,cumulative));previous=price;}
        return result.ToArray();
    }
    internal sealed record Allocation(Guid Id,int MarketApp,string Hash,long Quantity);
    internal sealed record Realized(Guid Id,DateTimeOffset At,int App,string Item,string Currency,long Quantity,decimal Proceeds,decimal? Cost,decimal? Profit,string Status);
    internal sealed record Position(int App,string Item,string Currency,long Quantity,decimal? Cost,string Status);
    internal sealed record FifoReport(Realized[] Sales,int Unassigned,Position[] Positions,int OrphanLinks);
    internal static bool Valid(Allocation a)=>a.Id!=Guid.Empty&&Inventory210.Games.Any(g=>g.AppId==a.MarketApp)&&!string.IsNullOrWhiteSpace(a.Hash)&&a.Hash.Length<=500&&a.Quantity>0&&a.Quantity<=1_000_000;
    sealed class Lot(long quantity,decimal cost){internal long Quantity=quantity;internal decimal Cost=cost;}
    internal static FifoReport Fifo(LedgerEntry[] entries,Allocation[] allocations,DateTimeOffset now)
    {
        foreach(var e in entries)LedgerSync170.Validate(e,now);
        if(entries.Select(e=>e.Id).Distinct().Count()!=entries.Length||allocations.Any(a=>!Valid(a))||allocations.Select(a=>a.Id).Distinct().Count()!=allocations.Length)throw new InvalidDataException("Повтор ID или некорректная привязка журнала.");
        var ids=allocations.ToDictionary(a=>a.Id);var assigned=entries.Where(e=>ids.ContainsKey(e.Id)).ToArray();var output=new List<Realized>();var positions=new List<Position>();
        foreach(var group in assigned.GroupBy(e=>(e.Currency,ids[e.Id].MarketApp,ids[e.Id].Hash))){var queue=new Queue<Lot>();bool uncertain=false;
            foreach(var batch in group.OrderBy(e=>e.At).GroupBy(e=>e.At)){
                // Any timestamp tie leaves per-operation FIFO order unproven; do not claim later results either.
                if(batch.Skip(1).Any())uncertain=true;
                foreach(var e in batch.OrderBy(e=>e.Id)){var a=ids[e.Id];if(e.Kind=="Покупка"){queue.Enqueue(new Lot(a.Quantity,e.Amount));continue;}long remaining=a.Quantity;decimal cost=0;
                    while(remaining>0&&queue.TryPeek(out var lot)){long take=Math.Min(remaining,lot.Quantity);decimal part=take==lot.Quantity?lot.Cost:lot.Cost*take/lot.Quantity;cost+=part;lot.Cost-=part;lot.Quantity-=take;remaining-=take;if(lot.Quantity==0)queue.Dequeue();}
                    if(remaining>0)uncertain=true;
                    output.Add(new(e.Id,e.At,a.MarketApp,a.Hash,e.Currency,a.Quantity,e.Amount,uncertain?null:cost,uncertain?null:e.Amount-cost,uncertain?"Недостаточная или неоднозначная история":"FIFO по привязанным операциям"));
                }
            }
            long left=queue.Sum(l=>l.Quantity);
            positions.Add(new(group.Key.MarketApp,group.Key.Hash,group.Key.Currency,left,uncertain?null:queue.Sum(l=>l.Cost),uncertain?"История неполная или порядок неоднозначен":"Остаток по привязанному журналу"));
        }
        var entryIds=entries.Select(e=>e.Id).ToHashSet();
        return new(output.OrderByDescending(e=>e.At).ToArray(),entries.Length-assigned.Length,
            positions.OrderBy(x=>x.App).ThenBy(x=>x.Item,StringComparer.Ordinal).ThenBy(x=>x.Currency,StringComparer.Ordinal).ToArray(),
            allocations.Count(a=>!entryIds.Contains(a.Id)));
    }
    internal sealed record Valuation(DateTimeOffset At,DateTimeOffset InventoryAt,int App,string Country,string Currency,int Types,int Priced,long Quantity,long PricedQuantity,decimal? GrossAtAsk,DateTimeOffset? OldestQuote);
    internal static Valuation Value(InventoryUnified151 snapshot,int app,string cc,string currency,IEnumerable<Quote120> quotes,DateTimeOffset now)
    {
        var items=snapshot.Rows.Where(r=>r.Marketable).GroupBy(r=>r.Hash).Select(g=>(Hash:g.Key,Quantity:g.Sum(r=>r.Quantity))).ToArray();
        var wanted=items.Select(i=>i.Hash).ToHashSet(StringComparer.Ordinal);
        var prices=quotes.Where(q=>q.Country==cc&&q.Currency==currency&&q.At<=now&&now-q.At<=TimeSpan.FromHours(24)&&wanted.Contains(q.Hash)).GroupBy(q=>q.Hash).Select(g=>{
            var latest=g.Max(q=>q.At);var candidates=g.Where(q=>q.At==latest).Distinct().Take(2).ToArray();
            return (Hash:g.Key,Quote:candidates.Length==1?candidates[0]:null);
        }).Where(x=>x.Quote!=null).ToDictionary(x=>x.Hash,x=>x.Quote!);
        int priced=0;long qty=0;decimal value=0;DateTimeOffset? oldest=null;
        foreach(var item in items){if(!prices.TryGetValue(item.Hash,out var q)||!Inventory210.ValidAsk350Rc5(q))continue;priced++;qty=checked(qty+item.Quantity);value+=q.Sell*item.Quantity;if(oldest==null||q.At<oldest.Value)oldest=q.At;}
        return new(now,snapshot.At,app,cc,currency,items.Length,priced,items.Sum(i=>i.Quantity),qty,items.Length==0?0m:priced==0?null:value,oldest);
    }
    internal static string AllocationFile(string id)=>AccountData110.FileFor(id,"market-allocations280");
    internal static string ValueFile(string id,int app)=>AccountData110.FileFor(id,$"inventory-value280-{app}");
    internal static T[] Strict<T>(string file){var path=Path.Combine(LocalState.Folder,file);try{if(new FileInfo(path).Length>LedgerSync170.MaxBytes)throw new InvalidDataException("Слишком большой файл.");return Ledger318.Decode<T[]>(LedgerRecovery309.JsonBytes(path));}catch(FileNotFoundException){return Array.Empty<T>();}catch(DirectoryNotFoundException){return Array.Empty<T>();}}
    internal static void Tests()
    {
        using var doc=JsonDocument.Parse("{\"rgCompactBuyOrders\":[200,3,199,7]}");var bids=Levels(doc.RootElement,"rgCompactBuyOrders",true,200);if(bids.Length!=2||bids[1].Price!=1.99m||bids[1].Cumulative!=10)throw new Exception("Market280 depth");
        bool fail=false;try{Levels(doc.RootElement,"rgCompactBuyOrders",false,200);}catch(InvalidDataException){fail=true;}if(!fail)throw new Exception("Market280 depth order");
        var now=DateTimeOffset.UtcNow;var a=new LedgerEntry(Guid.NewGuid(),now.AddDays(-3),730,"Item","USD","Покупка",10m,"");var b=a with{Id=Guid.NewGuid(),At=now.AddDays(-2),Amount=9m};var c=a with{Id=Guid.NewGuid(),At=now.AddDays(-1),Kind="Продажа (чистыми)",Amount=20m};var d=c with{Id=Guid.NewGuid(),At=now};
        var report=Fifo(new[]{a,b,c,d},new[]{new Allocation(a.Id,730,"Item",2),new Allocation(b.Id,730,"Item",1),new Allocation(c.Id,730,"Item",3),new Allocation(d.Id,730,"Item",1)},now);if(report.Sales.Single(x=>x.Id==c.Id).Profit!=1m||report.Sales.Single(x=>x.Id==d.Id).Profit!=null)throw new Exception("Market280 FIFO");
        var tiedSale=d with{At=c.At};var tied=Fifo(new[]{a,b,c,tiedSale},new[]{new Allocation(a.Id,730,"Item",2),new Allocation(b.Id,730,"Item",1),new Allocation(c.Id,730,"Item",1),new Allocation(tiedSale.Id,730,"Item",1)},now);if(tied.Sales.Any(x=>x.Profit!=null||x.Cost!=null))throw new Exception("Market350RC2 tied sales");
        var snap=new InventoryUnified151(now.AddHours(-1),new[]{new InventoryEntry151("Item",null,"","","",2,true,true,"")});var value=Value(snap,730,"US","USD",new[]{new Quote120(now,"Item","US","USD",3,2,1,1)},now);if(value.GrossAtAsk!=6m||value.PricedQuantity!=2||Value(snap,730,"US","EUR",Array.Empty<Quote120>(),now).GrossAtAsk!=null)throw new Exception("Market280 valuation");
        var quote=new Quote120(now,"Item","US","USD",3,2,1,1);
        if(Value(snap,730,"US","USD",new[]{quote,quote},now).GrossAtAsk!=6m)throw new Exception("Market350 duplicate quote");
        if(Value(snap,730,"US","USD",new[]{quote,quote with{Sell=4m},quote with{At=now.AddMinutes(-1)}},now).GrossAtAsk!=null)throw new Exception("Market350 conflicting latest quote");
        if(Value(snap,730,"US","USD",new[]{quote with{At=now.AddHours(-25)}},now).GrossAtAsk!=null)throw new Exception("Market350 stale quote");
        foreach(var bad in new[]{quote with{Sell=1.001m},quote with{Sell=decimal.MaxValue},quote with{SellCount=0},quote with{Hash="Other"}})
            if(Value(snap,730,"US","USD",new[]{bad,quote with{At=now.AddMinutes(-1),Hash=bad.Hash}},now).GrossAtAsk!=null)throw new Exception("Market350RC5 invalid latest or unrelated quote");
    }
}

internal static class Skinport280
{
    internal sealed record Offer(string Item,string Variant,string Currency,decimal Price,long Quantity,DateTimeOffset Updated);
    static readonly HttpClient http=new(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.Brotli|DecompressionMethods.GZip}){Timeout=System.Threading.Timeout.InfiniteTimeSpan};
    static readonly SemaphoreSlim gate=new(1,1);static Offer[] cache=Array.Empty<Offer>();static DateTimeOffset fetched,nextTry;
    internal static Offer[] Parse(JsonElement root)
    {
        if(root.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Skinport: каталог не получен.");var output=new List<Offer>();foreach(var row in root.EnumerateArray()){
            if(row.GetProperty("currency").GetString()!="USD")throw new InvalidDataException("Skinport: несовпадение валюты.");if(!row.TryGetProperty("min_price",out var p)||p.ValueKind!=JsonValueKind.Number||!p.TryGetDecimal(out var price)||price<=0)continue;long q=row.GetProperty("quantity").GetInt64();if(q<=0)continue;string name=row.GetProperty("market_hash_name").GetString()??"";string version=row.TryGetProperty("version",out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";if(name.Length==0)continue;output.Add(new(name,version,"USD",price,q,DateTimeOffset.FromUnixTimeSeconds(row.GetProperty("updated_at").GetInt64())));}
        return output.ToArray();
    }
    internal static async Task<Offer[]> Find(string hash,CancellationToken ct)
    {
        await gate.WaitAsync(ct);try{var now=DateTimeOffset.UtcNow;if(now-fetched>=TimeSpan.FromMinutes(5)){if(now<nextTry)throw new InvalidDataException("Skinport: повтор запроса доступен через 5 минут.");nextTry=now.AddMinutes(5);using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(45));using var req=new HttpRequestMessage(HttpMethod.Get,"https://api.skinport.com/v1/items?app_id=730&currency=USD&tradable=0");req.Headers.Accept.ParseAdd("application/json");req.Headers.AcceptEncoding.ParseAdd("br");var read=await SteamLimits121.ReadBounded300(http,req,32*1024*1024,timeout.Token);using var res=read.Response;if(!res.IsSuccessStatusCode)throw new InvalidDataException($"Skinport: HTTP {(int)res.StatusCode}");using var d=JsonDocument.Parse(read.Body);cache=Parse(d.RootElement);fetched=DateTimeOffset.UtcNow;}
            return cache.Where(x=>x.Item==hash).OrderBy(x=>x.Price).ToArray();
        }finally{gate.Release();}
    }
    internal static void Tests(){using var d=JsonDocument.Parse("[{\"market_hash_name\":\"Test\",\"version\":\"Ruby\",\"currency\":\"USD\",\"min_price\":3.5,\"quantity\":2,\"updated_at\":1700000000},{\"currency\":\"USD\",\"min_price\":null}]");var x=Parse(d.RootElement).Single();if(x.Price!=3.5m||x.Variant!="Ruby")throw new Exception("Skinport280 parse");}
}

public sealed partial class SteamParser
{
    internal async Task<MarketPlus280.Book> OrderDepth280(string hash,string cc,string cur,long minFee,CancellationToken ct,int appId=753,bool depth=true,Func<string,CancellationToken,Task<JsonDocument>>? authenticatedRead=null)
    {
        Inventory210.Context(appId);int currency=Currencies.Ids[cur];var qp=Uri.EscapeDataString(JsonSerializer.Serialize(new object[]{appId,hash}));var link="https://steamcommunity.com/market/listings/"+appId+"/"+Uri.EscapeDataString(hash);
        var url=$"https://steamcommunity.com/market/orderbook?q=Load&qp={qp}&cc={cc}&l=english&currency={currency}";
        using var doc=authenticatedRead==null?await Get(url,ct,true,link):await authenticatedRead(url,ct);
        var d=doc.RootElement;if(!d.TryGetProperty("success",out _)&&d.TryGetProperty("data",out var outer))d=outer;
        if(!d.TryGetProperty("success",out var ok)||ok.ValueKind!=JsonValueKind.True||!d.TryGetProperty("data",out var book)||!Integer(book,"eCurrency",out var actual)||!Integer(book,"cSellOrders",out var sc)||!Integer(book,"cBuyOrders",out var bc)||sc<0||bc<0)throw new InvalidDataException("Steam не подтвердил стакан.");
        long Price(string key,long count){if(book.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Null&&count==0)return 0;if(!Integer(book,key,out var n)||n<0||(count>0&&n==0))throw new InvalidDataException("Некорректная цена Steam.");return n;}
        long sell=Price("amtMinSellOrder",sc),buy=Price("amtMaxBuyOrder",bc);string code=CurrencyCode(actual);
        var top=new CardOrder(hash,code,sell/100m,buy/100m,sc,bc,code==cur&&buy>0&&bc>0?ProfitCalculator.Net(buy,minFee)/100m:null,code==cur&&sell>0&&sc>0?ProfitCalculator.Net(sell,minFee)/100m:null);
        return new(top,depth?MarketPlus280.Levels(book,"rgCompactBuyOrders",true,buy):Array.Empty<MarketPlus280.Level>(),depth?MarketPlus280.Levels(book,"rgCompactSellOrders",false,sell):Array.Empty<MarketPlus280.Level>());
    }
}

public sealed partial class MainWindow
{
    void MarketDepthWindow280(string? initial=null,int initialApp=753,long initialQuantity=1)
    {
        var p=DetailPanel();p.Children.Add(Text120("Стакан: опубликованные Steam уровни, не обязательно весь рынок. Skinport: минимальная цена предложения CS2 в USD, без гарантии сопоставимости варианта, комиссии или вывода денег. Steam Wallet и деньги внешнего магазина не эквивалентны."));
        var bar=new WrapPanel();p.Children.Add(bar);var app=new ComboBox{Width=220,ItemsSource=Inventory210.Games,DisplayMemberPath="Name",SelectedItem=Inventory210.Games.FirstOrDefault(g=>g.AppId==initialApp)??Inventory210.Games[0]};var hash=new TextBox{Width=340,Text=initial??""};var cur=Currency120();AddSetting(bar,"Игра",app);AddSetting(bar,"Market hash name",hash);AddSetting(bar,"Валюта",cur);
        var quantity=new TextBox{Width=90,Text=Math.Clamp(initialQuantity,1,1_000_000).ToString(CultureInfo.InvariantCulture)};
        AddSetting(bar,"Количество для оценки",quantity);
        var execution=Text120("Сначала загрузите стакан.");p.Children.Add(execution);
        var info=Text120("");p.Children.Add(info);p.Children.Add(Text120("Заявки на покупку — цена, количество на уровне и накопленный объём"));var bids=Table09(Array.Empty<MarketPlus280.Level>(),170);p.Children.Add(bids);p.Children.Add(Text120("Предложения продажи"));var asks=Table09(Array.Empty<MarketPlus280.Level>(),170);p.Children.Add(asks);var compare=Text120("");p.Children.Add(compare);var ext=Table09(Array.Empty<Skinport280.Offer>(),170);p.Children.Add(ext);
        var w=Window150("Market PRO Plus — стакан и площадки",p,880);CancellationTokenSource? op=null;bool closed=false;
        MarketPlus280.Book? loaded=null;DateTimeOffset loadedAt=default;string loadedCountry="",loadedCurrency="";
        void Estimate(){
            execution.Text="Нет актуального стакана.";
            if(closed||op!=null||loaded==null)return;
            if(loadedCountry!=CheckedRegion120()||loadedCurrency!=Cur120(cur)||DateTimeOffset.UtcNow-loadedAt>TimeSpan.FromMinutes(5)){execution.Text="Стакан устарел или изменён регион/валюта. Обновите.";return;}
            if(!long.TryParse(quantity.Text,NumberStyles.None,CultureInfo.InvariantCulture,out long qty)||qty<1||qty>1_000_000){execution.Text="Введите количество от 1 до 1 000 000.";return;}
            try{
                var sale=Trading350.Estimate(loaded.Bids,qty,true,MinFee());var purchase=Trading350.Estimate(loaded.Asks,qty,false,MinFee());
                execution.Text=$"Снимок {loadedAt.ToLocalTime():HH:mm:ss}, актуальность оценки 5 мин. Продажа по заявкам: {sale.Filled}/{qty}, чистыми за доступное количество {(sale.Filled==0?"нет уровней":$"{sale.Total:0.00} {loadedCurrency}")}; покупка по предложениям: {purchase.Filled}/{qty}, стоимость доступного количества {(purchase.Filled==0?"нет уровней":$"{purchase.Total:0.00} {loadedCurrency}")}. Только опубликованная глубина; сделки не выполняются.";
            }catch(InvalidDataException e){execution.Text=e.Message;}
        }
        quantity.TextChanged+=(_,_)=>Estimate();
        void Clear(){loaded=null;execution.Text="Нет актуального стакана.";bids.ItemsSource=Array.Empty<MarketPlus280.Level>();asks.ItemsSource=Array.Empty<MarketPlus280.Level>();ext.ItemsSource=Array.Empty<Skinport280.Offer>();compare.Text="";}
        void InvalidateDepth(){if(op!=null||closed)return;Clear();info.Text="Параметры изменены. Загрузите актуальный стакан.";}
        app.SelectionChanged+=(_,_)=>InvalidateDepth();hash.TextChanged+=(_,_)=>InvalidateDepth();cur.SelectionChanged+=(_,_)=>InvalidateDepth();
        async Task Run(bool external){if(op!=null)return;var item=hash.Text.Trim();if(item.Length==0||item.Length>500)throw new InvalidDataException("Введите точное рыночное название предмета.");int game=((Inventory210.Game)app.SelectedItem).AppId;string currency=Cur120(cur),cc=CheckedRegion120();if(external&&(game!=730||currency!="USD"))throw new InvalidDataException("Для сравнения Skinport выберите Counter-Strike 2 и USD.");using var token=new CancellationTokenSource(TimeSpan.FromMinutes(2));op=token;app.IsEnabled=hash.IsEnabled=cur.IsEnabled=false;Clear();info.Text="Запрос Steam…";
            try{using var parser=new SteamParser{Log=Log};var account=steamId;var b=await parser.OrderDepth280(item,cc,currency,MinFee(),token.Token,game,authenticatedRead:account==null?null:(url,ct)=>ReadMarketBook395(account,url,ct));if(steamId!=account)throw new OperationCanceledException("Аккаунт изменился.");token.Token.ThrowIfCancellationRequested();if(closed)return;if(b.Top.Currency!=currency)throw new InvalidDataException("Steam вернул другую валюту: "+b.Top.Currency);bids.ItemsSource=b.Bids;asks.ItemsSource=b.Asks;loaded=b;loadedAt=DateTimeOffset.UtcNow;loadedCountry=cc;loadedCurrency=currency;info.Text=$"{item} (AppID {game}) • {DateTimeOffset.Now:g} {currency}; покупка: {b.Top.Buy:0.00} ({b.Top.BuyCount}), продажа: {b.Top.Sell:0.00} ({b.Top.SellCount}); опубликовано уровней {b.Bids.Length}/{b.Asks.Length}. Пустой уровень не означает отсутствие всего рынка.";
                if(external){var offers=await Skinport280.Find(item,token.Token);token.Token.ThrowIfCancellationRequested();if(closed)return;ext.ItemsSource=offers;var comparable=offers.Where(x=>x.Variant=="").ToArray();compare.Text=comparable.Length==1&&b.Top.Sell>0&&b.Top.SellCount>0?$"Skinport {comparable[0].Price:0.00} USD против Steam {b.Top.Sell:0.00} USD; разница Skinport − Steam: {comparable[0].Price-b.Top.Sell:+0.00;-0.00;0.00} USD ({(comparable[0].Price/b.Top.Sell-1)*100:+0.0;-0.0;0.0}%). Сравнение цен покупателя, не прибыли.":offers.Length==0?"Skinport: точного предложения в наличии нет.":"Варианты или отсутствующая цена Steam: автоматическая разница не вычисляется.";}
            }catch(Exception e){if(!closed){if(token.IsCancellationRequested){Clear();info.Text="Запрос отменён.";}else if(external&&bids.ItemsSource is MarketPlus280.Level[] shown&&shown.Length>0)compare.Text=e.Message;else info.Text=e.Message;}}finally{op=null;if(!closed){app.IsEnabled=hash.IsEnabled=cur.IsEnabled=true;Estimate();}}}
        bar.Children.Add(ButtonAsync155("Загрузить стакан",()=>Run(false)));bar.Children.Add(ButtonAsync155("Steam / Skinport (CS2, USD)",()=>Run(true)));bar.Children.Add(Button("Пересчитать объём",Estimate));bar.Children.Add(Button("Отмена",()=>op?.Cancel()));w.Closed+=(_,_)=>{closed=true;op?.Cancel();};w.ShowDialog();
    }
    void FifoWindow280(string id)
    {
        if(steamId!=id)throw new InvalidOperationException("Аккаунт изменился.");var ledger=AccountData110.FileFor(id,"ledger");string path=System.IO.Path.Combine(LocalState.Folder,ledger),key=MarketPlus280.AllocationFile(id);var p=DetailPanel();p.Children.Add(Text120("FIFO — только для записей, явно привязанных к точному предмету и количеству. Сумма покупки/продажи в журнале — за весь лот (продажа после комиссии). Не учитывает операции вне журнала, подарки, обмены, переоценки и варианты предметов. Не является балансом кошелька. Укажите полную историю приобретений и продаж, иначе расчёт условный."));
        var records=Table09(Array.Empty<LedgerEntry>(),220);p.Children.Add(records);var bar=new WrapPanel();p.Children.Add(bar);var app=new ComboBox{Width=220,ItemsSource=Inventory210.Games,DisplayMemberPath="Name",SelectedIndex=0};var hash=new TextBox{Width=320};var quantity=new TextBox{Width=70,Text="1"};AddSetting(bar,"Рыночный AppID",app);AddSetting(bar,"Точный Market hash name",hash);AddSetting(bar,"Количество",quantity);var info=Text120("");p.Children.Add(info);var allocations=Table09(Array.Empty<MarketPlus280.Allocation>(),140);p.Children.Add(allocations);var sales=Table09(Array.Empty<MarketPlus280.Realized>(),230);p.Children.Add(sales);
        p.Children.Add(Text120("Открытые позиции FIFO — остатки по журналу (не баланс Steam)"));
        var positions=Table09(Array.Empty<MarketPlus280.Position>(),170);p.Children.Add(positions);
        p.Children.Add(Text120("Сверка остатков с локальными снимками инвентаря. Валюты не суммируются в деньгах; количество сравнивается по точному AppID и названию. Предметы без привязанных операций показаны отдельно; их себестоимость неизвестна. Расхождение не является доказательством потери предмета."));
        var reconciliation=Table09(Array.Empty<Trading350.Reconciliation>(),180);var reconcileFilter=new CheckBox{Content="Только расхождения и неизвестные позиции",Margin=new Thickness(5)};p.Children.Add(reconcileFilter);p.Children.Add(reconciliation);
        Trading350.Reconciliation[] reconciliationRows=Array.Empty<Trading350.Reconciliation>();
        void FilterReconciliation(){reconciliation.ItemsSource=reconcileFilter.IsChecked==true?reconciliationRows.Where(r=>r.Difference!=0).ToArray():reconciliationRows;}
        reconcileFilter.Checked+=(_,_)=>FilterReconciliation();reconcileFilter.Unchecked+=(_,_)=>FilterReconciliation();
        var w=Window150("История операций — себестоимость FIFO",p,880);
        void Check(){if(steamId!=id)throw new InvalidOperationException("Аккаунт изменился.");}
        Dictionary<Guid,MarketPlus280.Allocation> displayedLinks=new();
        void Draw(){Check();var entries=LedgerSync170.ReadStrict(path);var linked=MarketPlus280.Strict<MarketPlus280.Allocation>(key);var result=MarketPlus280.Fifo(entries,linked,DateTimeOffset.UtcNow);displayedLinks=linked.ToDictionary(a=>a.Id);records.ItemsSource=entries.OrderByDescending(x=>x.At).ToArray();var entryIds=entries.Select(e=>e.Id).ToHashSet();allocations.ItemsSource=linked.Where(a=>entryIds.Contains(a.Id)).ToArray();sales.ItemsSource=result.Sales;positions.ItemsSource=result.Positions;
            reconciliationRows=Trading350.Reconcile(result,Inventory210.Games.ToDictionary(g=>g.AppId,g=>SteamParser.ReadInventory151(id,g.AppId)),DateTimeOffset.UtcNow);FilterReconciliation();
            info.Text=$"Не привязано операций: {result.Unassigned}; привязок без операции: {result.OrphanLinks}; продаж без известной себестоимости: {result.Sales.Count(x=>x.Profit==null)}. Условный итог FIFO по рассчитанным продажам: "+string.Join("; ",result.Sales.Where(x=>x.Profit.HasValue).GroupBy(x=>x.Currency).Select(g=>$"{g.Key}: {g.Sum(x=>x.Profit!.Value):0.00}"));}
        records.SelectionChanged+=(_,_)=>{if(records.SelectedItem is LedgerEntry e){displayedLinks.TryGetValue(e.Id,out var a);hash.Text=a?.Hash??"";quantity.Text=(a?.Quantity??1).ToString(CultureInfo.InvariantCulture);if(a!=null)app.SelectedItem=Inventory210.Games.First(g=>g.AppId==a.MarketApp);}};
        bar.Children.Add(Button("Привязать выбранную операцию",()=>{Check();if(records.SelectedItem is not LedgerEntry e)throw new InvalidDataException("Выберите операцию в журнале.");if(!long.TryParse(quantity.Text,NumberStyles.None,CultureInfo.InvariantCulture,out var qty))throw new InvalidDataException("Укажите целое количество.");var a=new MarketPlus280.Allocation(e.Id,((Inventory210.Game)app.SelectedItem).AppId,hash.Text.Trim(),qty);if(!MarketPlus280.Valid(a))throw new InvalidDataException("Некорректная привязка предмета.");if(!LedgerSync170.ReadStrict(path).Contains(e))throw new InvalidDataException("Журнал изменился; перечитайте данные.");var old=MarketPlus280.Strict<MarketPlus280.Allocation>(key);LocalState.Write(key,old.Where(x=>x.Id!=a.Id).Append(a).ToArray());Draw();}));
        bar.Children.Add(Button("Экспорт сверки JSON",()=>{
            Check();Draw();
            if(MessageBox.Show(w,"Отчёт содержит SteamID и сведения об инвентаре. Сохранить полную сверку?","Экспорт сверки",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            var picker=new Microsoft.Win32.SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="fifo-reconciliation.json"};if(picker.ShowDialog(w)!=true)return;Check();Draw();
            LedgerSafety312.ExportOutsideProfile(LocalState.Folder,picker.FileName,JsonSerializer.SerializeToUtf8Bytes(new{Format="SCPS-Reconciliation-1",SteamId=id,CapturedAt=DateTimeOffset.UtcNow,Rows=reconciliationRows},new JsonSerializerOptions{WriteIndented=true}));
        }));
        bar.Children.Add(Button("Импорт привязок JSON",()=>{
            Check();var picker=new Microsoft.Win32.OpenFileDialog{Filter="Привязки JSON (*.json)|*.json"};if(picker.ShowDialog(w)!=true)return;Check();
            var entries=LedgerSync170.ReadStrict(path);var existing=MarketPlus280.Strict<MarketPlus280.Allocation>(key);var packet=Trading350Rc7.Read(picker.FileName);
            var plan=Trading350Rc7.Prepare(id,entries,existing,packet,DateTimeOffset.UtcNow);
            if(plan.Added.Length==0){info.Text=$"Новых привязок нет; повторов: {plan.Identical}.";return;}
            var preview=DetailPanel();preview.Children.Add(Text120($"Аккаунт {id}; новых привязок {plan.Added.Length}, точных повторов {plan.Identical}. Существующие записи не изменяются."));preview.Children.Add(Table09(plan.Added,420));
            var dialog=DetailWindow("Предпросмотр импорта привязок",preview,1000,630);bool confirmed=false;
            preview.Children.Add(Button("Подтвердить импорт",()=>{confirmed=true;dialog.Close();}));dialog.ShowDialog();if(!confirmed)return;
            Check();if(!LedgerSync170.ReadStrict(path).SequenceEqual(entries)||!MarketPlus280.Strict<MarketPlus280.Allocation>(key).SequenceEqual(existing))throw new InvalidOperationException("Журнал или привязки изменились; повторите импорт.");
            LocalState.Write(key,plan.Combined);Draw();
        }));
        bar.Children.Add(Button("Экспорт привязок JSON",()=>{
            Check();var linked=MarketPlus280.Strict<MarketPlus280.Allocation>(key);var packet=new Trading350Rc7.Packet(Trading350Rc7.Format,id,linked);
            if(MessageBox.Show(w,"Экспорт содержит SteamID и ID операций. Сохранить отдельную копию?","Экспорт привязок",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            var picker=new Microsoft.Win32.SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="fifo-allocations.json"};if(picker.ShowDialog(w)!=true)return;Check();
            LedgerSafety312.ExportOutsideProfile(LocalState.Folder,picker.FileName,JsonSerializer.SerializeToUtf8Bytes(packet,new JsonSerializerOptions{WriteIndented=true}));
        }));
        bar.Children.Add(Button("Снять привязку",()=>{Check();if(records.SelectedItem is LedgerEntry e){LocalState.Write(key,MarketPlus280.Strict<MarketPlus280.Allocation>(key).Where(x=>x.Id!=e.Id).ToArray());Draw();}}));bar.Children.Add(Button("Перечитать",Draw));Draw();w.ShowDialog();
    }
    void InventoryValueWindow280(string id,int app)
    {
        var p=DetailPanel();p.Children.Add(Text120("Оценка существующего снимка инвентаря по минимальным предложениям Steam не старше 24 часов, до комиссий. Неоценённые предметы не считаются нулём. Это не гарантированная выручка; время снимка инвентаря отображается отдельно. Автоматический режим каждые 30 минут обновляет одну котировку и сохраняет оценку; при ошибке останавливается."));var cc=CheckedRegion120();var cur=Currency120();var bar=new WrapPanel();p.Children.Add(bar);AddSetting(bar,"Валюта",cur);var auto=new CheckBox{Content="Авто (1 запрос / 30 мин)",Margin=new Thickness(5)};bar.Children.Add(auto);var info=Text120("");p.Children.Add(info);var table=Table09(Array.Empty<MarketPlus280.Valuation>(),350);p.Children.Add(table);var chart=new StackPanel();p.Children.Add(chart);var w=Window150("Inventory PRO Plus — наблюдение стоимости",p,730);var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(30)};CancellationTokenSource? op=null;bool closed=false;int index=0;string key=MarketPlus280.ValueFile(id,app);
        void Check(){if(closed||steamId!=id||CheckedRegion120()!=cc)throw new OperationCanceledException("Аккаунт или регион изменились.");}
        Quote120[] Quotes()=>Read120<Quote120>(app==753?QuoteFile120:Inventory210.PriceFile(app));
        void Draw(bool save){Check();if(cur.SelectedItem is not string){info.Text="Валюта кошелька не подтверждена. Выберите валюту.";return;}var snap=SteamParser.ReadInventory151(id,app);if(snap==null){table.ItemsSource=Array.Empty<MarketPlus280.Valuation>();chart.Children.Clear();info.Text="Нет полного снимка инвентаря. Загрузите его в Inventory PRO.";return;}var currency=Cur120(cur);var now=DateTimeOffset.UtcNow;var value=MarketPlus280.Value(snap,app,cc,currency,Quotes(),now);var rows=MarketPlus280.Strict<MarketPlus280.Valuation>(key);if(save){rows=rows.Append(value).TakeLast(3000).ToArray();LocalState.Write(key,rows);}var filtered=rows.Where(x=>x.Country==cc&&x.Currency==currency).OrderBy(x=>x.At).ToArray();table.ItemsSource=filtered.Reverse().ToArray();chart.Children.Clear();var complete=filtered.Where(x=>x.Priced==x.Types&&x.GrossAtAsk.HasValue&&x.At-x.InventoryAt<=TimeSpan.FromHours(24)).ToArray();if(complete.Length>0){chart.Children.Add(Text120("График полных оценок; состав инвентаря может меняться"));chart.Children.Add(Chart120(complete.Select(x=>(x.At,x.GrossAtAsk!.Value)),Brush("#91CF78")));}info.Text=$"Снимок {snap.At.ToLocalTime():g}; оценено {value.Priced}/{value.Types} типов, {value.PricedQuantity}/{value.Quantity} предметов. Оценка: {(value.GrossAtAsk.HasValue?value.GrossAtAsk.Value.ToString("0.00",CultureInfo.CurrentCulture)+" "+currency:"неизвестна")}. "+(now-snap.At>TimeSpan.FromHours(24)?"Снимок инвентаря устарел.":"");}
        async Task Refresh(){if(op!=null)return;using var token=new CancellationTokenSource(TimeSpan.FromSeconds(70));op=token;cur.IsEnabled=false;try{Check();var snap=SteamParser.ReadInventory151(id,app)??throw new InvalidDataException("Нет снимка инвентаря.");if(DateTimeOffset.UtcNow-snap.At>TimeSpan.FromHours(24))throw new InvalidDataException("Снимок инвентаря устарел. Обновите его в Inventory PRO.");var items=snap.Rows.Where(r=>r.Marketable).Select(r=>r.Hash).Distinct().Order(StringComparer.Ordinal).ToArray();if(items.Length==0){Draw(true);return;}var hash=items[index%items.Length];var currency=Cur120(cur);using var parser=new SteamParser{Log=Log};var o=await parser.QuoteOrder(hash,cc,currency,MinFee(),token.Token,app);token.Token.ThrowIfCancellationRequested();Check();if(o.Currency!=currency)throw new InvalidDataException("Steam вернул другую валюту.");var q=new Quote120(DateTimeOffset.UtcNow,hash,cc,currency,o.Sell,o.Buy,o.SellCount,o.BuyCount);if(app==753)SaveQuote120(q);else LocalState.Write(Inventory210.PriceFile(app),Quotes().Append(q).TakeLast(12000).ToArray());index=(index+1)%items.Length;Draw(true);}catch(Exception e){if(!closed){info.Text=e.Message+" Автоостановка.";auto.IsChecked=false;}}finally{op=null;if(!closed)cur.IsEnabled=true;}}
        bar.Children.Add(Button("Включить в трее (30 мин)",()=>{Check();ConfigureInventoryMonitor350(id,app,cc,Cur120(cur),true);auto.IsChecked=false;info.Text="Фоновое задание включено. Управление — Планировщик.";}));bar.Children.Add(Button("Отключить в трее",()=>{Check();ConfigureInventoryMonitor350(id,app,cc,Cur120(cur),false);info.Text="Фоновое задание для выбранной валюты отключено.";}));bar.Children.Add(Button("Сохранить локальную оценку",()=>Draw(true)));bar.Children.Add(ButtonAsync155("Обновить одну котировку",Refresh));bar.Children.Add(Button("Отмена",()=>{auto.IsChecked=false;op?.Cancel();}));timer.Tick+=async(_,_)=>await Refresh();auto.Checked+=(_,_)=>timer.Start();auto.Unchecked+=(_,_)=>timer.Stop();cur.SelectionChanged+=(_,_)=>{try{Draw(false);}catch(Exception e){info.Text=e.Message;}};w.Closed+=(_,_)=>{closed=true;timer.Stop();op?.Cancel();};Draw(false);w.ShowDialog();
    }
}
