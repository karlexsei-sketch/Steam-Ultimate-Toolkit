using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SteamCardProfitScanner;

// Offline analytics over the existing 753 quote history. No extra HTTP calls.
internal static class MarketAnalytics161
{
    internal sealed record Row(string Item,DateTimeOffset Observed,decimal Ask,decimal? Bid,decimal? MedianAsk,decimal? DeviationPct,decimal? SpreadPct,long Listings,long Orders,long? ReportedVolume,decimal? TurnoverProxy,decimal? DailyVolatilityPct,int DailyReturns,decimal? NetBid,decimal? NetAsk,long Owned,decimal? EstimatedOwnedNet);
    static bool Valid(decimal p)=>p>0&&p<=1_000_000_000m&&p*100==decimal.Truncate(p*100);
    static decimal? Net(decimal p,long count,long fee)=>Valid(p)&&count>0?Rules150.Net(p,fee)/100m:null;
    static decimal Median(decimal[] prices){Array.Sort(prices);int n=prices.Length;return n%2==1?prices[n/2]:(prices[n/2-1]+prices[n/2])/2;}
    // Sample standard deviation of close-to-close log returns, only consecutive UTC days.
    internal static (decimal? Value,int Samples) Volatility(IEnumerable<Quote120> quotes)
    {
        var days=quotes.Where(q=>Valid(q.Sell)&&q.SellCount>0).GroupBy(q=>q.At.UtcDateTime.Date).Select(g=>(Day:g.Key,Price:g.OrderBy(q=>q.At).Last().Sell)).OrderBy(x=>x.Day).ToArray();
        var returns=new List<double>();for(int i=1;i<days.Length;i++)if((days[i].Day-days[i-1].Day).Days==1)returns.Add(Math.Log((double)(days[i].Price/days[i-1].Price)));
        if(returns.Count<2)return(null,returns.Count);double mean=returns.Average();return ((decimal)(100*Math.Sqrt(returns.Sum(x=>(x-mean)*(x-mean))/(returns.Count-1))),returns.Count);
    }
    internal static Row[] Analyze(IEnumerable<Quote120> history,IEnumerable<InventoryCard> inventory,string country,string currency,long fee,DateTimeOffset now,int days)
    {
        if(days<1||days>365||fee<1)throw new ArgumentOutOfRangeException();
        var owned=inventory.Where(x=>x.Marketable&&x.Quantity>0).GroupBy(x=>x.Hash,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Quantity),StringComparer.Ordinal);
        return history.Where(q=>q.Country==country&&q.Currency==currency&&q.At<=now&&q.At>=now.AddDays(-days)&&!string.IsNullOrWhiteSpace(q.Hash)).GroupBy(q=>q.Hash,StringComparer.Ordinal).Select(g=>{
            var rows=g.OrderBy(q=>q.At).ToArray();var q=rows[^1];var old=rows.Where(x=>x.At.UtcDateTime.Date<q.At.UtcDateTime.Date&&Valid(x.Sell)&&x.SellCount>0).GroupBy(x=>x.At.UtcDateTime.Date).Select(x=>x.OrderBy(v=>v.At).Last().Sell).ToArray();
            decimal? median=old.Length>=3?Median(old):null;decimal? deviation=median.HasValue&&Valid(q.Sell)&&q.SellCount>0?100*(q.Sell/median.Value-1):null;
            decimal? spread=Valid(q.Sell)&&Valid(q.Buy)&&q.SellCount>0&&q.BuyCount>0&&q.Buy<=q.Sell?100*(q.Sell-q.Buy)/q.Sell:null;
            var vol=Volatility(rows);var bid=Net(q.Buy,q.BuyCount,fee);var ask=Net(q.Sell,q.SellCount,fee);long quantity=owned.GetValueOrDefault(q.Hash);
            return new Row(q.Hash,q.At,Valid(q.Sell)&&q.SellCount>0?q.Sell:0,Valid(q.Buy)&&q.BuyCount>0?q.Buy:null,median,deviation,spread,Math.Max(0,q.SellCount),Math.Max(0,q.BuyCount),q.Volume is >=0?q.Volume:null,q.Volume is >=0&&q.SellCount>0?(decimal)q.Volume.Value/q.SellCount:null,vol.Value,vol.Samples,bid,ask,quantity,bid.HasValue&&quantity>0?bid.Value*quantity:null);
        }).OrderByDescending(x=>x.EstimatedOwnedNet).ThenByDescending(x=>x.NetBid).ThenBy(x=>x.Item,StringComparer.Ordinal).ToArray();
    }
    // Same fee model as the existing calculator; find the smallest gross price that covers net cost.
    internal static decimal BreakEven(decimal cost,long fee)
    {
        if(cost<0||cost>1_000_000_000m||cost*100!=decimal.Truncate(cost*100)||fee<1||fee>1_000_000)throw new InvalidDataException("Введите себестоимость с точностью до двух знаков.");
        long target=(long)(cost*100);if(target==0)return 0;long lo=target,hi=checked(target*2+fee*2);
        while(lo<hi){long mid=lo+(hi-lo)/2;if(ProfitCalculator.Net(mid,fee)>=target)hi=mid;else lo=mid+1;}return lo/100m;
    }
    internal static void Tests()
    {
        void Check(bool value,string label){if(!value)throw new Exception("MarketAnalytics161: "+label);}
        var t=new DateTimeOffset(2026,1,4,0,0,0,TimeSpan.Zero);
        Quote120 Q(int day,decimal price,string currency="USD",string country="US")=>new(t.AddDays(day),"A",country,currency,price,price/2,10,20,5);
        var quotes=new[]{Q(-3,2),Q(-2,2),Q(-1,2),Q(0,4),Q(0,100,"EUR"),Q(0,100,"USD","DE"),Q(1,100)};
        var rows=Analyze(quotes,new[]{new InventoryCard("A",1,3,true),new InventoryCard("A",1,5,false)},"US","USD",1,t,30);
        Check(rows.Length==1&&rows[0].MedianAsk==2&&rows[0].DeviationPct==100&&rows[0].SpreadPct==50&&rows[0].Owned==3&&rows[0].TurnoverProxy==0.5m,"filters and market metrics");
        Check(rows[0].DailyReturns==3&&rows[0].DailyVolatilityPct>0,"daily volatility");
        Check(Volatility(new[]{Q(-3,2),Q(0,4)}).Value==null,"missing days not fabricated");
        Check(Analyze(new[]{Q(0,4)},Array.Empty<InventoryCard>(),"US","USD",1,t,30)[0].DeviationPct==null,"insufficient history");
        foreach(var cost in new[]{0.01m,0.10m,1m,10m,100m,1000000000m}){var gross=BreakEven(cost,1);long cents=(long)(gross*100);Check(ProfitCalculator.Net(cents,1)>=(long)(cost*100)&&ProfitCalculator.Net(cents-1,1)<(long)(cost*100),"minimal break-even");}
    }
}

public sealed partial class MainWindow
{
    void MarketAnalyticsWindow161()
    {
        var p=DetailPanel();p.Children.Add(Text120("Аналитика локальных снимков Steam (AppID 753), без новых запросов. Отклонение — от медианы предыдущих дневных снимков (минимум 3 дня), а не справедливая цена. Объём/лоты — грубый показатель оборота, не гарантия продажи. Волатильность — выборочное стандартное отклонение дневных лог-доходностей, без годового пересчёта. Старые цены могут быть неактуальны."));
        var cur=Currency120();var days=new ComboBox{ItemsSource=new[]{7,30,90,365},SelectedItem=30,Width=75};var filter=new TextBox{Width=220};var ownedOnly=new CheckBox{Content="Только мои продаваемые карточки"};var controls=new WrapPanel();p.Children.Add(controls);AddSetting(controls,"Валюта",cur);AddSetting(controls,"Дней",days);AddSetting(controls,"Поиск",filter);controls.Children.Add(ownedOnly);
        var info=Text120("");p.Children.Add(info);var table=Table09(Array.Empty<MarketAnalytics161.Row>(),340);table.SelectionMode=DataGridSelectionMode.Extended;table.SelectionUnit=DataGridSelectionUnit.FullRow;table.AutoGeneratingColumn+=(_,e)=>{e.Column.Header=e.PropertyName switch{"Item"=>"Предмет","Observed"=>"Снимок (местное время)","Ask"=>"Ask (0 = нет)","Bid"=>"Bid","MedianAsk"=>"Медиана Ask","DeviationPct"=>"Отклонение %","SpreadPct"=>"Спред %","Listings"=>"Лоты","Orders"=>"Заявки","ReportedVolume"=>"Объём Steam","TurnoverProxy"=>"Объём/лоты","DailyVolatilityPct"=>"Дневная волат. %","DailyReturns"=>"Дневных пар","NetBid"=>"Bid чистыми","NetAsk"=>"Ask чистыми","Owned"=>"Своих","EstimatedOwnedNet"=>"Оценка своих по Bid",_=>e.PropertyName};};p.Children.Add(table);
        var selected=Text120("");p.Children.Add(selected);var id=steamId;MarketAnalytics161.Row[] rows=Array.Empty<MarketAnalytics161.Row>();string currency="";var w=Window150("Market PRO — локальная аналитика",p,800);CancellationTokenSource? refresh400=null;bool closed400=false;
        void Selection(){var a=table.SelectedItems.OfType<MarketAnalytics161.Row>().Where(r=>r.Owned>0).ToArray();selected.Text=$"Выбрано типов: {a.Length}; карточек: {a.Sum(r=>r.Owned)}; условная чистая стоимость по последнему Bid: {(a.Any(r=>r.EstimatedOwnedNet.HasValue)?a.Where(r=>r.EstimatedOwnedNet.HasValue).Sum(r=>r.EstimatedOwnedNet!.Value).ToString("0.00")+" "+currency:"нет данных")}; без оценки: {a.Count(r=>!r.EstimatedOwnedNet.HasValue)} типов. Глубина рынка и фактическая цена не гарантированы. Продажа не выполняется.";}
        void Filter(){var q=filter.Text.Trim();table.ItemsSource=rows.Where(r=>(ownedOnly.IsChecked!=true||r.Owned>0)&&(q.Length==0||r.Item.Contains(q,StringComparison.CurrentCultureIgnoreCase))).ToArray();Selection();}
        void Refresh(){try{if(steamId!=id)throw new InvalidOperationException("Аккаунт изменился. Откройте окно заново.");var snapshot=id==null?null:SteamParser.ReadCards151(id);currency=Cur120(cur);rows=MarketAnalytics161.Analyze(Quotes170(currency),snapshot?.Cards??Array.Empty<InventoryCard>(),CheckedRegion120(),currency,MinFee(),(DateTimeOffset.UtcNow),(int)(days.SelectedItem??30));info.Text=$"Регион: {CheckedRegion120()}, валюта: {currency}. Типов с котировками: {rows.Length}; продаваемых типов без котировок: {snapshot?.Cards.Where(c=>c.Marketable).Select(c=>c.Hash).Distinct().Count(h=>!rows.Any(r=>r.Item==h))??0}. Снимок инвентаря: {snapshot?.At.ToLocalTime().ToString("g")??"нет"}. Сортируйте по заголовкам столбцов; Ctrl/Shift — выбор нескольких строк."+(rows.Length==0?" Нет сохранённых котировок. Используйте «Обновить котировки» или «Анализ отдельного предмета».":"");Filter();}catch(Exception ex){rows=Array.Empty<MarketAnalytics161.Row>();Filter();info.Text=ex.Message;}}
        filter.TextChanged+=(_,_)=>Filter();ownedOnly.Checked+=(_,_)=>Filter();ownedOnly.Unchecked+=(_,_)=>Filter();table.SelectionChanged+=(_,_)=>Selection();controls.Children.Add(Button("Пересчитать",Refresh));controls.Children.Add(ButtonAsync155("Обновить котировки (до 5)",async()=>{
            if(refresh400!=null)return;using var c=new CancellationTokenSource(TimeSpan.FromMinutes(3));refresh400=c;cur.IsEnabled=false;
            try{if(id==null||steamId!=id)throw new InvalidOperationException("Войдите через Steam.");var cc=CheckedRegion120();var selectedCurrency=Cur120(cur);var snapshot=SteamParser.ReadCards151(id)??throw new InvalidDataException("Сначала обновите инвентарь.");
                var last=Quotes170(selectedCurrency).Where(q=>q.Country==cc).GroupBy(q=>q.Hash).ToDictionary(g=>g.Key,g=>g.Max(q=>q.At));var items=snapshot.Cards.Where(x=>x.Marketable).Select(x=>x.Hash).Distinct().Where(x=>!last.TryGetValue(x,out var at)||DateTimeOffset.UtcNow-at>=TimeSpan.FromMinutes(30)).OrderBy(x=>last.GetValueOrDefault(x)).Take(5).ToArray();
                using var parser=new SteamParser{Log=Log};int count=0;foreach(var item in items){c.Token.ThrowIfCancellationRequested();if(steamId!=id)throw new OperationCanceledException();SteamLimits121.ThrowIfBlocked("steamcommunity.com");var book=await parser.OrderDepth280(item,cc,selectedCurrency,MinFee(),c.Token,depth:false,authenticatedRead:(url,token)=>ReadMarketBook395(id,url,token));if(book.Top.Currency!=selectedCurrency||steamId!=id)throw new InvalidDataException("Steam вернул другую валюту или изменился аккаунт.");c.Token.ThrowIfCancellationRequested();var o=book.Top;SaveQuote120(new Quote120(DateTimeOffset.UtcNow,item,cc,selectedCurrency,o.Sell,o.Buy,o.SellCount,o.BuyCount));count++;if(!closed400){Refresh();info.Text+=$" Обновлено {count}/{items.Length}.";}}
                if(!closed400&&items.Length==0)info.Text="Нет доступных устаревших котировок в инвентаре.";
            }catch(Exception e){if(!closed400){Refresh();info.Text+=" Остановлено: "+(e is OperationCanceledException?"отмена или тайм-аут":e.Message);}}finally{refresh400=null;if(!closed400)cur.IsEnabled=true;}
        }));controls.Children.Add(Button("Отмена обновления",()=>refresh400?.Cancel()));controls.Children.Add(Button("Анализ отдельного предмета",Market120));w.Closed+=(_,_)=>{closed400=true;refresh400?.Cancel();};controls.Children.Add(Button("Экспорт JSON",()=>{try{var d=new Microsoft.Win32.SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="market-analysis.json"};if(d.ShowDialog(w)!=true)return;File.WriteAllText(d.FileName,System.Text.Json.JsonSerializer.Serialize(new {Country=CheckedRegion120(),Currency=currency,PeriodDays=days.SelectedItem,Rows=table.ItemsSource.OfType<MarketAnalytics161.Row>().ToArray()},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));}catch(Exception ex){info.Text=ex.Message;}}));cur.SelectionChanged+=(_,_)=>Refresh();days.SelectionChanged+=(_,_)=>Refresh();
        var cost=new TextBox{Width=100,Text="1.00"};var result=Text120("");var b=new WrapPanel();p.Children.Add(b);AddSetting(b,"Себестоимость одного предмета",cost);b.Children.Add(Button("Точка безубыточности",()=>{try{var text=cost.Text.Trim().Replace(',','.');if(!decimal.TryParse(text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var value))throw new InvalidDataException("Некорректная цена.");result.Text=$"Минимальная цена покупателя: {MarketAnalytics161.BreakEven(value,MinFee()):0.00} {Cur120(cur)} (по действующей модели комиссий приложения, не гарантия выплаты Steam).";}catch(Exception ex){result.Text=ex.Message;}}));p.Children.Add(result);Refresh();w.ShowDialog();
    }
}
