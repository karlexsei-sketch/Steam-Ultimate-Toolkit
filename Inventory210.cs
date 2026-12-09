using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace SteamCardProfitScanner;

internal static class Inventory210
{
    internal record Game(int AppId,string Name);
    internal static readonly Game[] Games={new(753,"Карточки и предметы Steam"),new(730,"Counter-Strike 2"),new(570,"Dota 2"),new(440,"Team Fortress 2")};
    internal static int Context(int app)=>app switch{753=>6,730 or 570 or 440=>2,_=>throw new ArgumentOutOfRangeException(nameof(app))};
    // Only explicitly supplied restriction text; no inferred end date from a boolean flag.
    internal static string Restriction(JsonElement d)
    {
        var lines=new List<string>();
        foreach(var field in new[]{"owner_descriptions","descriptions"})
            if(d.TryGetProperty(field,out var a)&&a.ValueKind==JsonValueKind.Array)
                foreach(var item in a.EnumerateArray())
                    if(item.ValueKind==JsonValueKind.Object&&item.TryGetProperty("value",out var v)&&v.ValueKind==JsonValueKind.String&&v.GetString() is string s&&Regex.IsMatch(s,@"\b(tradable|trade|marketable|market)\s+(after|until|on|restriction|lock)\b|\b(not tradable|not marketable|trade protected)\b",RegexOptions.IgnoreCase))
                        lines.Add(s.Length>500?s[..500]:s);
        foreach(var field in new[]{"market_tradable_restriction","market_marketable_restriction"})
            if(d.TryGetProperty(field,out var duration)&&long.TryParse(duration.ToString(),out var n)&&n>0)lines.Add(field+": "+n+" (длительность по Steam; не дата)");
        return string.Join("; ",lines.Distinct());
    }
    internal static long Gems(long quantity,long each){if(quantity<0||each<0)throw new ArgumentOutOfRangeException();return checked(quantity*each);}
    // Local, read-only estimate of selected rows. No price is inferred from a missing/conflicting quote.
    internal sealed record SelectedValue(string Item,long Quantity,DateTimeOffset? QuoteAt,decimal? GrossPerUnit,decimal? NetTotal,string Status);
    internal static bool ValidAsk350Rc5(Quote120 q)=>q.Sell>0&&q.SellCount>0&&q.Sell<=1_000_000_000m&&q.Sell*100==decimal.Truncate(q.Sell*100);
    internal static SelectedValue[] EstimateSelection(IEnumerable<InventoryEntry151> selected,IEnumerable<Quote120> quotes,string country,string currency,long fee,DateTimeOffset now)
    {
        if(fee<1||!Currencies.Ids.ContainsKey(currency))throw new InvalidDataException("Некорректная валюта или комиссия.");
        var rows=selected.ToArray();
        if(rows.Any(r=>r.Quantity<=0||string.IsNullOrWhiteSpace(r.Hash)))throw new InvalidDataException("Некорректная строка инвентаря.");
        var wanted=rows.Where(r=>r.Marketable).Select(r=>r.Hash).ToHashSet(StringComparer.Ordinal);
        if(wanted.Count==0&&rows.Length==0)return Array.Empty<SelectedValue>();
        var prices=quotes.Where(q=>q.Country==country&&q.Currency==currency&&q.At<=now&&now-q.At<=TimeSpan.FromHours(24)&&wanted.Contains(q.Hash)).GroupBy(q=>q.Hash,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>{var latest=g.Max(q=>q.At);return g.Where(q=>q.At==latest).Distinct().Take(2).ToArray();},StringComparer.Ordinal);
        var output=new List<SelectedValue>();
        foreach(var item in rows.GroupBy(r=>(r.Hash,r.Marketable)))
        {
            long quantity=item.Sum(r=>r.Quantity);string hash=item.Key.Hash;
            if(!item.Key.Marketable){output.Add(new(hash,quantity,null,null,null,"Не продаётся"));continue;}
            if(!prices.TryGetValue(hash,out var candidates)){output.Add(new(hash,quantity,null,null,null,"Нет свежей котировки"));continue;}
            if(candidates.Length!=1){output.Add(new(hash,quantity,candidates[0].At,null,null,"Конфликт котировок"));continue;}
            var q=candidates[0];
            if(!ValidAsk350Rc5(q)){output.Add(new(hash,quantity,q.At,null,null,"Нет корректной цены предложения"));continue;}
            output.Add(new(hash,quantity,q.At,q.Sell,checked(Rules150.Net(q.Sell,fee)/100m*quantity),"Оценка по минимальному предложению"));
        }
        return output.OrderBy(x=>x.Item,StringComparer.Ordinal).ToArray();
    }
    internal static void SelectionTests350Rc4()
    {
        var now=DateTimeOffset.UtcNow;var row=new InventoryEntry151("Item",null,"","","",2,true,true,"");
        var quote=new Quote120(now,"Item","KZ","KZT",10m,8m,2,3);
        SelectedValue[] Estimate(InventoryEntry151[] selected,params Quote120[] prices)=>EstimateSelection(selected,prices,"KZ","KZT",1,now);
        var good=Estimate(new[]{row,row with{Quantity=3}},quote,quote).Single();
        if(good.Quantity!=5||good.NetTotal!=Rules150.Net(10m,1)/100m*5||good.GrossPerUnit!=10m)throw new Exception("Inventory350RC4 grouped net estimate");
        if(Estimate(new[]{row},quote,quote with{Sell=11m},quote with{At=now.AddMinutes(-1)}).Single().NetTotal!=null)throw new Exception("Inventory350RC4 conflicting latest");
        if(Estimate(new[]{row},quote with{At=now.AddHours(-25)},quote with{At=now.AddMinutes(1)},quote with{Country="US"},quote with{Currency="USD"}).Single().NetTotal!=null)throw new Exception("Inventory350RC4 scope and freshness");
        if(Estimate(new[]{row},quote with{SellCount=0},quote with{At=now.AddMinutes(-1)}).Single().NetTotal!=null)throw new Exception("Inventory350RC4 latest unavailable");
        var mixed=Estimate(new[]{row,row with{Marketable=false}},quote);
        if(mixed.Length!=2||mixed.Count(x=>x.NetTotal.HasValue)!=1||mixed.Sum(x=>x.Quantity)!=4||Estimate(Array.Empty<InventoryEntry151>(),quote).Length!=0)throw new Exception("Inventory350RC4 partial coverage");
        if(Estimate(new[]{row},quote with{Sell=1.001m}).Single().NetTotal!=null)throw new Exception("Inventory350RC4 fractional minor unit");
        if(Estimate(new[]{row},quote with{Hash="Other"}).Single().NetTotal!=null||Estimate(new[]{row},quote with{Sell=decimal.MaxValue}).Single().NetTotal!=null)throw new Exception("Inventory350RC5 unrelated or excessive quote");
    }
    internal static string PriceFile(int app)=>$"inventory-price210-{app}.json";
    internal static void Tests()
    {
        if(Restriction(JsonDocument.Parse("{}").RootElement)!=""||Context(753)!=6||Context(730)!=2||Context(570)!=2||Context(440)!=2||Gems(4,80)!=320)throw new Exception("Inventory210 contexts/gems");
        using var d=JsonDocument.Parse("""
        {"success":1,"total_inventory_count":1,"assets":[{"appid":730,"contextid":"2","assetid":"1","classid":"1","instanceid":"0","amount":"1"}],"descriptions":[{"appid":730,"classid":"1","instanceid":"0","market_hash_name":"Test item","type":"Rifle","marketable":1,"tradable":0,"tags":[{"category":"Rarity","localized_tag_name":"Rare"}],"owner_descriptions":[{"value":"Tradable After Dec 12, 2026"}]}]}
        """);
        var r=SteamParser.ParseInventory151(new[]{d.RootElement},DateTimeOffset.UtcNow,730).Rows.Single();
        if(r.Rarity!="Rare"||r.Tradable||r.Restriction!="Tradable After Dec 12, 2026"||r.CardAppId!=null)throw new Exception("Inventory210 metadata");
        bool rejected=false;try{SteamParser.ParseInventory151(new[]{d.RootElement},DateTimeOffset.UtcNow,440);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Inventory210 wrong app");
        if(!SteamWebPages.InventoryJson("https://steamcommunity.com/inventory/76561198000000000/730/2?l=english","76561198000000000",730)||SteamWebPages.InventoryJson("https://steamcommunity.com/inventory/76561198000000000/570/2","76561198000000000",730))throw new Exception("Inventory210 URL");
    }
}

public sealed partial class MainWindow
{
    void InventoryWindow210(string id)
    {
        var p=DetailPanel();var bar=new WrapPanel();p.Children.Add(bar);
        var game=new ComboBox{Width=240,ItemsSource=Inventory210.Games,DisplayMemberPath="Name",SelectedIndex=0};AddSetting(bar,"Инвентарь",game);
        var search=new TextBox{Width=210};AddSetting(bar,"Поиск",search);
        var grouping=new ComboBox{Width=120,ItemsSource=new[]{"Нет","Редкость","Тип"},SelectedIndex=0};AddSetting(bar,"Группировка",grouping);
        var market=new CheckBox{Content="Продаваемые"};var trade=new CheckBox{Content="Обмениваемые"};bar.Children.Add(market);bar.Children.Add(trade);
        var info=Text120("Снимки по SteamID и AppID; неизвестный срок не вычисляется.");p.Children.Add(info);
        var table=Table09(Array.Empty<InventoryEntry151>(),320);table.SelectionMode=DataGridSelectionMode.Extended;table.SelectionUnit=DataGridSelectionUnit.FullRow;var header=new FrameworkElementFactory(typeof(TextBlock));header.SetBinding(TextBlock.TextProperty,new Binding("Name"));header.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);table.GroupStyle.Add(new GroupStyle{HeaderTemplate=new DataTemplate{VisualTree=header}});p.Children.Add(table);
        var actions=new WrapPanel();p.Children.Add(actions);var currency=Currency120();AddSetting(actions,"Валюта",currency);
        var history=Table09(Array.Empty<Quote120>(),140);var chart=new StackPanel();p.Children.Add(chart);p.Children.Add(history);
        var gems=new TextBox{Width=70};AddSetting(actions,"Самоцветов за предмет (по Steam)",gems);
        var w=Window150("Inventory PRO — игры и история",p,850);CancellationTokenSource? op=null;bool closed=false;
        int App()=>((Inventory210.Game)game.SelectedItem).AppId;
        void CheckAccount(){if(steamId!=id||closed)throw new OperationCanceledException("Аккаунт или окно изменились.");}
        int snapshotApp=0;InventoryUnified151? snapshot=null;
        void Draw(bool reload=false){CheckAccount();int selectedApp=App();if(reload||snapshotApp!=selectedApp){snapshot=SteamParser.ReadInventory151(id,selectedApp);snapshotApp=selectedApp;}var snap=snapshot;var rows=snap?.Rows??Array.Empty<InventoryEntry151>();var q=search.Text.Trim();var filtered=rows.Where(x=>(x.Hash.Contains(q,StringComparison.OrdinalIgnoreCase)||x.Kind.Contains(q,StringComparison.OrdinalIgnoreCase)||x.Type.Contains(q,StringComparison.OrdinalIgnoreCase)||x.Rarity.Contains(q,StringComparison.OrdinalIgnoreCase))&&(market.IsChecked!=true||x.Marketable)&&(trade.IsChecked!=true||x.Tradable)).ToArray();var view=new ListCollectionView(filtered);if(grouping.SelectedIndex==1)view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(InventoryEntry151.Rarity)));if(grouping.SelectedIndex==2)view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(InventoryEntry151.Type)));table.ItemsSource=view;info.Text=snap==null?"Нет полного снимка. Нажмите Обновить.":$"Снимок: {snap.At.ToLocalTime():g}; показано {filtered.Length}/{rows.Length}; количество: {filtered.Sum(x=>x.Quantity)}. Пустой срок = неизвестен.";}
        Quote120[] Quotes(int app)=>app==753?Read120<Quote120>(QuoteFile120):Read120<Quote120>(Inventory210.PriceFile(app));
        void ShowHistory(){chart.Children.Clear();history.ItemsSource=Array.Empty<Quote120>();if(closed||steamId!=id)return;if(table.SelectedItem is not InventoryEntry151 row)return;int app=App();var cur=Cur120(currency);var country=CheckedRegion120();var quotes=(app==753?Quotes170(cur,row.Hash):HistoryRows170<Quote120>(Inventory210.PriceFile(app),"inventory-"+app,q=>(q.At,q.Currency,q.Hash),cur,row.Hash)).Where(x=>x.Country==country).OrderBy(x=>x.At).ToArray();history.ItemsSource=quotes.Reverse().ToArray();if(quotes.Any(x=>x.SellCount>0)){chart.Children.Add(Text120("Минимальная цена предложения — история наблюдений"));chart.Children.Add(Chart120(quotes.Where(x=>x.SellCount>0).Select(x=>(x.At,x.Sell)),Brush("#79B9E7")));}}
        var searchDelay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};searchDelay.Tick+=(_,_)=>{searchDelay.Stop();if(!closed&&steamId==id)Draw();};
        game.SelectionChanged+=(_,_)=>{searchDelay.Stop();Draw();ShowHistory();};search.TextChanged+=(_,_)=>{searchDelay.Stop();searchDelay.Start();};grouping.SelectionChanged+=(_,_)=>Draw();foreach(var c in new[]{market,trade}){c.Checked+=(_,_)=>Draw();c.Unchecked+=(_,_)=>Draw();}table.SelectionChanged+=(_,_)=>ShowHistory();currency.SelectionChanged+=(_,_)=>ShowHistory();
        bar.Children.Add(ButtonAsync155("Обновить",async()=>{if(op!=null)return;int app=App();using var token=new CancellationTokenSource(TimeSpan.FromMinutes(5));op=token;game.IsEnabled=false;try{CheckAccount();info.Text="Загрузка инвентаря…";using var parser=new SteamParser{Log=Log};await InventoryFor152(parser,id,token.Token,true,app);CheckAccount();Draw(true);}catch(Exception e){if(!closed)info.Text=e.Message+" Последний полный снимок сохранён.";}finally{op=null;game.IsEnabled=true;}}));
        bar.Children.Add(Button("Перечитать локальный снимок",()=>Draw(true)));bar.Children.Add(Button("Отмена",()=>op?.Cancel()));
        actions.Children.Add(ButtonAsync155("Записать котировку",async()=>{if(op!=null||table.SelectedItem is not InventoryEntry151 row||!row.Marketable)return;int app=App();string cur=Cur120(currency),cc=CheckedRegion120();using var token=new CancellationTokenSource(TimeSpan.FromSeconds(60));op=token;game.IsEnabled=false;try{CheckAccount();using var parser=new SteamParser{Log=Log};var o=await parser.QuoteOrder(row.Hash,cc,cur,MinFee(),token.Token,app);token.Token.ThrowIfCancellationRequested();CheckAccount();if(o.Currency!=cur)throw new InvalidDataException("Валюта Steam не совпала.");var q=new Quote120(DateTimeOffset.UtcNow,row.Hash,cc,cur,o.Sell,o.Buy,o.SellCount,o.BuyCount);if(app==753)SaveQuote120(q);else LocalState.Write(Inventory210.PriceFile(app),Quotes(app).Append(q).TakeLast(12000).ToArray());ShowHistory();info.Text="Котировка сохранена.";}catch(Exception e){if(!closed)info.Text=e.Message;}finally{op=null;game.IsEnabled=true;}}));
        actions.Children.Add(Button("Оценить выбранные (Ctrl/Shift)",()=>{
            CheckAccount();if(op!=null){info.Text="Дождитесь окончания текущей операции.";return;}
            var selected=table.SelectedItems.OfType<InventoryEntry151>().ToArray();if(selected.Length==0){info.Text="Выберите одну или несколько строк инвентаря.";return;}
            int app=App();string cur=Cur120(currency),cc=CheckedRegion120();long fee=MinFee();
            var quotes=app==753?Quotes170(cur):HistoryRows170<Quote120>(Inventory210.PriceFile(app),"inventory-"+app,q=>(q.At,q.Currency,q.Hash),cur);
            var estimate=Inventory210.EstimateSelection(selected,quotes,cc,cur,fee,DateTimeOffset.UtcNow);
            var priced=estimate.Where(x=>x.NetTotal.HasValue).ToArray();var panel=DetailPanel();
            panel.Children.Add(Text120($"AppID {app}; регион {cc}; валюта {cur}; снимок: {snapshot?.At.ToLocalTime():g}. Оценено {priced.Sum(x=>x.Quantity)} из {estimate.Sum(x=>x.Quantity)} шт. Чистая частичная оценка: {(priced.Length==0?"нет данных":priced.Sum(x=>x.NetTotal!.Value).ToString("0.00"))} {cur}."));
            panel.Children.Add(Text120("Только локальные котировки не старше 24 часов. Комиссия по модели приложения, цена предложения не гарантирует продажу или выплату Steam. Операции продажи не выполняются."));
            panel.Children.Add(Table09(estimate,320));Window150("Оценка выбранных предметов",panel,900).ShowDialog();
        }));
        actions.Children.Add(Button("Наблюдение стоимости",()=>{CheckAccount();InventoryValueWindow280(id,App());}));
        actions.Children.Add(Button("Стакан / площадки",()=>{CheckAccount();if(table.SelectedItem is InventoryEntry151 row&&row.Marketable)MarketDepthWindow280(row.Hash,App(),row.Quantity);}));
        actions.Children.Add(Button("Лот Steam",()=>{CheckAccount();if(table.SelectedItem is InventoryEntry151 row&&row.Marketable)OpenSteamInside($"https://steamcommunity.com/market/listings/{App()}/"+Uri.EscapeDataString(row.Hash),selectedProfile:id);}));
        actions.Children.Add(Button("Рассчитать самоцветы",()=>{if(App()!=753||table.SelectedItem is not InventoryEntry151 row||!long.TryParse(gems.Text,out long each)||each<0){info.Text="Выберите предмет Steam и введите количество самоцветов за единицу, показанное Steam.";return;}info.Text=$"Предварительно: {Inventory210.Gems(row.Quantity,each)} самоцветов за {row.Quantity} шт. Переработка не выполняется.";}));
        actions.Children.Add(ButtonAsync155("Недостающие карточки",async()=>{CheckAccount();await Badge09();}));
        w.Closed+=(_,_)=>{closed=true;searchDelay.Stop();op?.Cancel();};Draw();w.ShowDialog();
    }
}
