using System.IO;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Net;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Forms = System.Windows.Forms;

namespace SteamCardProfitScanner;
public record ScanCheckpoint(string Key,int[] Completed,Result[] Rows,bool Done);
public record HistoryPoint(DateTimeOffset At,decimal Game,decimal Revenue,decimal CardAverage,Dictionary<string,decimal>? Cards=null);
public record AdvancedSettings(string MinProfit,string Roi,string Budget,string Liquidity,bool Tray);
public record RegionPrice(string Country,string Currency,decimal? Price,string Status);
public record CardOrder(string Card,string Currency,decimal Sell,decimal Buy,long SellCount,long BuyCount,decimal? NetBuy,decimal? NetSell);
public record RemainingDrop(int AppId,string Game,int Drops);
public sealed partial class SteamParser
{
    public async Task<RegionPrice> RegionPriceFor(int appId,string cc,CancellationToken ct)
    {
        using var d=await Get($"https://store.steampowered.com/api/appdetails?appids={appId}&filters=price_overview&cc={cc}&l=english",ct,true);
        return TryPrice(d.RootElement,appId,out var cur,out var price)?new(cc,cur,price/100m,"Цена магазина"):new(cc,"",null,"Нет доступной платной цены");
    }
    public async Task<List<CardOrder>> Verify(Result game,long minFee,CancellationToken ct,Action<string> progress)
    {
        var quote=(await GetQuotes(new[]{game.AppId},game.Currency,ct))[game.AppId];
        if(quote?.Hashes==null)throw new InvalidDataException("Нет подтверждённых типов карточек.");
        var list=new List<CardOrder>();int currency=Currencies.Ids[game.Currency];
        foreach(var hash in quote.Hashes)
        {
            progress($"Стакан Steam: {list.Count+1}/{quote.Hashes.Length} — {hash}");
            var qp=Uri.EscapeDataString(JsonSerializer.Serialize(new object[]{753,hash}));
            var link="https://steamcommunity.com/market/listings/753/"+Uri.EscapeDataString(hash);
            using var doc=await Get($"https://steamcommunity.com/market/orderbook?q=Load&qp={qp}&cc={game.Country}&l=english&currency={currency}",ct,true,link);
            var d=doc.RootElement;if(!d.TryGetProperty("success",out _)&&d.TryGetProperty("data",out var outer))d=outer;
            if(!d.TryGetProperty("success",out var ok)||ok.ValueKind!=JsonValueKind.True||!d.TryGetProperty("data",out var book)||!Integer(book,"eCurrency",out var actual))throw new InvalidDataException("Неизвестный ответ Steam orderbook.");
            string code=CurrencyCode(actual);if(!Integer(book,"amtMinSellOrder",out var sell)||!Integer(book,"amtMaxBuyOrder",out var buy)||sell<0||buy<0)throw new InvalidDataException("Нет подтверждённых цен стакана.");
            if(!Integer(book,"cSellOrders",out var sc)||!Integer(book,"cBuyOrders",out var bc)||sc<0||bc<0)throw new InvalidDataException("Steam не подтвердил количество заявок.");
            // Do not treat prices returned in another currency as exact local payouts.
            list.Add(new(hash,code,sell/100m,buy/100m,sc,bc,code==game.Currency&&buy>0&&bc>0?ProfitCalculator.Net(buy,minFee)/100m:null,code==game.Currency&&sell>0&&sc>0?ProfitCalculator.Net(sell,minFee)/100m:null));
        }
        return list;
    }
}
public sealed partial class MainWindow
{
    readonly TextBox minProfit=new(){Width=80},roi=new(){Width=70},budget=new(){Width=80},liquidity=new(){Width=65};
    readonly CheckBox trayOption=new(){Content="Сворачивать в трей при минимизации",Margin=new Thickness(8),IsChecked=true};
    Button? resumeButton,monitorButton,verifyButton,regionsButton;
    Forms.NotifyIcon? tray; bool exitRequested,extraBusy,resumeRequested;
    CancellationTokenSource? extraCancel;
    static decimal? Number(string text){if(string.IsNullOrWhiteSpace(text))return null;return decimal.TryParse(text.Trim().Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)?n:null;}
    bool AdvancedMatch(Result r)=>PassFilters(r,Number(minProfit.Text),Number(roi.Text),Number(budget.Text),Number(liquidity.Text));
    internal static bool PassFilters(Result r,decimal? profit,decimal? roi,decimal? budget,decimal? liquidity)=>(profit==null||r.Profit>=profit)&&(roi==null||(r.GamePrice>0&&100*r.Profit/r.GamePrice>=roi))&&(budget==null||r.GamePrice<=budget)&&(liquidity==null||r.MinListings>=liquidity);
    void SaveAdvanced(){try{LocalState.Write("advanced-v08.json",new AdvancedSettings(minProfit.Text,roi.Text,budget.Text,liquidity.Text,trayOption.IsChecked==true));}catch(Exception e){Log(e.Message);}}
    void AddAdvanced(StackPanel filter,WrapPanel actions)
    {
        var bar=new WrapPanel();filter.Children.Add(bar);
        AddSetting(bar,"Прибыль от",minProfit);AddSetting(bar,"ROI % от",roi);AddSetting(bar,"Бюджет до",budget);AddSetting(bar,"Лотов от",liquidity);bar.Children.Add(trayOption);
        foreach(var t in new[]{minProfit,roi,budget,liquidity})t.TextChanged+=(_,_)=>{t.ToolTip=Number(t.Text)==null&&!string.IsNullOrWhiteSpace(t.Text)?"Некорректное число — фильтр не применяется":null;CollectionViewSource.GetDefaultView(results).Refresh();};
        monitorButton=ButtonAsync155("Монитор скидок",async()=>{discounts.IsChecked=true;repeat.IsChecked=true;await Scan();});
        resumeButton=ButtonAsync155("Продолжить",async()=>{resumeRequested=true;await Scan();resumeRequested=false;});
        verifyButton=ButtonAsync155("Проверить лоты",async()=>await VerifySelected());regionsButton=ButtonAsync155("Регионы",async()=>await CompareRegions());
        var tools=new WrapPanel();filter.Children.Add(tools);tools.Children.Add(monitorButton);tools.Children.Add(resumeButton);tools.Children.Add(Button("История цен",ShowHistory));tools.Children.Add(verifyButton);tools.Children.Add(Button("Остаток карточек",ShowDrops));tools.Children.Add(regionsButton);tools.Children.Add(Button("В трей",HideToTray));
        var saved=LocalState.Read<AdvancedSettings>("advanced-v08.json");if(saved!=null){minProfit.Text=saved.MinProfit;roi.Text=saved.Roi;budget.Text=saved.Budget;liquidity.Text=saved.Liquidity;trayOption.IsChecked=saved.Tray;}
    }
    void UpdateAdvancedControls(bool idle){if(monitorButton!=null)monitorButton.IsEnabled=idle;if(resumeButton!=null)resumeButton.IsEnabled=idle&&LocalState.Read<ScanCheckpoint>(Checkpoint09) is {Done:false};if(verifyButton!=null)verifyButton.IsEnabled=idle;if(regionsButton!=null)regionsButton.IsEnabled=idle;}
    void InitAdvanced()
    {
        tray=new Forms.NotifyIcon{Icon=System.Drawing.SystemIcons.Application,Text="Steam Ultimate Toolkit",Visible=true};
        var menu=new Forms.ContextMenuStrip();menu.Items.Add("Открыть",null,(_,_)=>Dispatcher.Invoke(RestoreWindow));menu.Items.Add("Остановить сканирование",null,(_,_)=>Dispatcher.Invoke(()=>{scanning?.Cancel();extraCancel?.Cancel();}));menu.Items.Add("Остановить игровые сеансы",null,(_,_)=>Dispatcher.Invoke(StopHours105));menu.Items.Add("Убрать пользовательский статус",null,(_,_)=>Dispatcher.Invoke(StopDirectStatus112));menu.Items.Add("Выход",null,(_,_)=>Dispatcher.Invoke(()=>{exitRequested=true;Close();}));tray.ContextMenuStrip=menu;tray.DoubleClick+=(_,_)=>Dispatcher.Invoke(RestoreWindow);
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized&&trayOption.IsChecked==true)HideToTray();};
        Closing+=(_,e)=>{if(!exitRequested){e.Cancel=true;HideToTray();return;}SaveAdvanced();extraCancel?.Cancel();};
        Application.Current.SessionEnding+=(_,_)=>{exitRequested=true;};
        Closed+=(_,_)=>{if(tray!=null){tray.Visible=false;tray.ContextMenuStrip?.Dispose();tray.Dispose();}};
    }
    void HideToTray(){SaveSettings();SaveAdvanced();Hide();}
    void RestoreWindow(){Show();WindowState=WindowState.Normal;Activate();}
    static string ScanKey(string cc,int count,long fee,bool discounts,IReadOnlySet<int>? owned)=>$"{cc}|{count}|{fee}|{discounts}|"+(owned==null?"none":Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(string.Join(",",owned.Order())))));
    static string HistoryFile(Result r)=>$"history-v08/{r.AppId}-{r.Country}-{r.Currency}.json";
    void RecordHistory(Result r,CardQuote? quote)
    {
        try{var path=HistoryFile(r);var history=LocalState.Read<List<HistoryPoint>>(path)??new();var now=DateTimeOffset.UtcNow;
            
            var cards=quote?.Hashes!=null&&quote.Hashes.Length==quote.Prices.Length?quote.Hashes.Select((hash,i)=>(hash,price:Math.Round(quote.Prices[i]*quote.Rate/100m,2))).ToDictionary(x=>x.hash,x=>x.price):null;
            if(history.Count>0&&now-history[^1].At<TimeSpan.FromMinutes(10)&&history[^1].Game==r.GamePrice&&history[^1].Revenue==r.Revenue&&SameCards(history[^1].Cards,cards))return;
            history.Add(new(now,r.GamePrice,r.Revenue,r.Drops>0?r.Revenue/r.Drops:0,cards));if(history.Count>2000)history.RemoveRange(0,history.Count-2000);LocalState.Write(path,history);
        }catch(Exception e){Log("History: "+e.Message);}
    }
    static bool SameCards(Dictionary<string,decimal>? a,Dictionary<string,decimal>? b)=>a==null?b==null:b!=null&&a.Count==b.Count&&a.All(kv=>b.TryGetValue(kv.Key,out var value)&&value==kv.Value);
    Window DetailWindow(string title,UIElement content,double width=850,double height=560)=>new(){Title=title,Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=width,Height=height,MinWidth=500,MinHeight=240,Background=Brush("#101B28"),Foreground=Brush("#E4EDF6"),Content=content};
    StackPanel DetailPanel()=>new(){Margin=new Thickness(16)};
    Result? Selected(){if(grid.SelectedItem is Result r)return r;status.Text="Выберите игру в таблице.";return null;}
    void ShowHistory()
    {
        var r=Selected();if(r!=null)ShowHistoryFor(r);
    }
    void ShowHistoryFor(Result r)
    {
        var rows=LocalState.Read<List<HistoryPoint>>(HistoryFile(r))??new();var p=DetailPanel();
        p.Children.Add(new TextBlock{Text=$"{r.Name} • {r.Country} • {r.Currency} • {rows.Count} наблюдений",FontSize=18});
        p.Children.Add(new TextBlock{Text="Синий: цена игры; зелёный: оценочный доход от карточек; оранжевый: средний чистый доход за карточку. Данные накоплены локально.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)});
        var cardChoice=new ComboBox{ItemsSource=new[]{"Общий график"}.Concat(rows.SelectMany(x=>x.Cards?.Keys.AsEnumerable()??Enumerable.Empty<string>()).Distinct().Order()).ToList(),SelectedIndex=0,Margin=new Thickness(0,5,0,5)};p.Children.Add(cardChoice);
        var canvas=new Canvas{Width=720,Height=230,Background=Brush("#172635")};p.Children.Add(canvas);var axis=new TextBlock();p.Children.Add(axis);
        void Draw(){canvas.Children.Clear();if(rows.Count==0){axis.Text="История появится после сканирования в v0.8.";return;}var selected=cardChoice.SelectedItem as string;bool all=selected==null||selected=="Общий график";
            var series=all?new (string Color,Func<HistoryPoint,decimal?> Select)[]{("#79B9E7",x=>x.Game),("#91CF78",x=>x.Revenue),("#F4B477",x=>x.CardAverage)}:new (string,Func<HistoryPoint,decimal?>)[]{("#F4B477",x=>x.Cards!=null&&x.Cards.TryGetValue(selected!,out var v)?v:null)};
            decimal max=Math.Max(1,series.SelectMany(t=>rows.Select(t.Item2)).Where(v=>v.HasValue).Select(v=>v!.Value).DefaultIfEmpty(0).Max());var span=Math.Max(1,(rows[^1].At-rows[0].At).TotalSeconds);
            foreach(var (color,selector) in series){var line=new Polyline{Stroke=Brush(color),StrokeThickness=2};foreach(var x in rows){var value=selector(x);if(value==null){canvas.Children.Add(line);line=new Polyline{Stroke=Brush(color),StrokeThickness=2};continue;}var point=new Point(12+690*(x.At-rows[0].At).TotalSeconds/span,215-200*(double)(value.Value/max));line.Points.Add(point);var dot=new Ellipse{Width=5,Height=5,Fill=Brush(color),ToolTip=$"{x.At.ToLocalTime():g} — {value:0.00} {r.Currency}"};Canvas.SetLeft(dot,point.X-2.5);Canvas.SetTop(dot,point.Y-2.5);canvas.Children.Add(dot);}canvas.Children.Add(line);}axis.Text=$"{(all?"Общий график":"Цена лота карточки до комиссий (курс ≈ при конвертации)")} • 0–{max:0.##} {r.Currency} • {rows[0].At.ToLocalTime():g} — {rows[^1].At.ToLocalTime():g}";}
        cardChoice.SelectionChanged+=(_,_)=>Draw();Draw();
        p.Children.Add(new DataGrid{ItemsSource=rows.AsEnumerable().Reverse().ToList(),IsReadOnly=true,AutoGenerateColumns=true,Height=160});DetailWindow("История цен",p).ShowDialog();
    }
    async Task WithExtra(Func<CancellationToken,Task> task)
    {
        if(extraBusy||scanning!=null||auth!=null||libraryLoad!=null){MessageBox.Show(this,"Дождитесь завершения текущей операции Steam или отмените её в сканере.","Steam");return;}
        using var op=CancellationTokenSource.CreateLinkedTokenSource(shutdown110.Token);extraBusy=true;extraCancel=op;string? error=null;
        try{UpdateControls();await task(op.Token);}catch(OperationCanceledException){status.Text="Проверка остановлена.";}catch(Exception e){status.Text=e.Message;Log("Advanced: "+e.Message);error=e.Message;}
        finally{if(ReferenceEquals(extraCancel,op)){extraCancel=null;extraBusy=false;UpdateControls();}}
        // Release the operation before entering a nested modal message loop.
        if(error!=null&&!shutdown110.IsCancellationRequested)MessageBox.Show(Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.IsActive)??this,error,"Steam",MessageBoxButton.OK,MessageBoxImage.Warning);
    }
    async Task VerifySelected(){var r=Selected();if(r==null)return;await WithExtra(async ct=>{using var parser=new SteamParser{Log=Log};var orders=await parser.Verify(r,MinFee(),ct,s=>status.Text=s);var p=DetailPanel();var same=orders.All(x=>x.Currency==r.Currency);string Forecast(IEnumerable<decimal?> values){var a=values.ToArray();return a.All(x=>x.HasValue)?$"{a.Average(x=>x!.Value)*r.Drops-r.GamePrice:0.00} {r.Currency}":"нет полного набора цен";}p.Children.Add(new TextBlock{Text=same?$"{r.Name}: прогноз по заявкам {Forecast(orders.Select(x=>x.NetBuy))}; по лотам {Forecast(orders.Select(x=>x.NetSell))}":"Steam вернул другую валюту; точная региональная прибыль не рассчитана.",TextWrapping=TextWrapping.Wrap});p.Children.Add(new TextBlock{Text="Цены текущего стакана, не гарантия продажи. Количество выпадений и комиссии остаются оценочными.",TextWrapping=TextWrapping.Wrap});p.Children.Add(new DataGrid{ItemsSource=orders,IsReadOnly=true,AutoGenerateColumns=true,Height=370});status.Text="Проверка стакана завершена.";DetailWindow("Лоты и заявки покупателей",p,1050).ShowDialog();});}
    async Task CompareRegions(){var r=Selected();if(r==null)return;var p=DetailPanel();p.Children.Add(new TextBlock{Text="Введите коды стран через пробел или запятую. Цены показываются в родных валютах без ложного сравнения чисел." ,TextWrapping=TextWrapping.Wrap});var input=new TextBox{Text=string.Join(", ",new[]{r.Country,"KZ","RU","US","DE","TR","AR","IN","CN"}.Distinct()),Margin=new Thickness(0,8,0,8)};p.Children.Add(input);var w=DetailWindow("Сравнение регионов",p,650,250);bool ok=false;p.Children.Add(Button("Получить цены",()=>{ok=true;w.Close();}));w.ShowDialog();if(!ok)return;var codes=Regex.Split(input.Text.ToUpperInvariant(),@"[\s,;]+").Where(x=>x.Length>0).Distinct().ToArray();if(codes.Length==0||codes.Any(x=>!Regex.IsMatch(x,"^[A-Z]{2}$"))){status.Text="Некорректные коды стран.";return;}await WithExtra(async ct=>{using var parser=new SteamParser{Log=Log};var prices=new List<RegionPrice>();foreach(var cc in codes){status.Text=$"Регион {cc}: {prices.Count+1}/{codes.Length}";prices.Add(await parser.RegionPriceFor(r.AppId,cc,ct));}var panel=DetailPanel();panel.Children.Add(new TextBlock{Text=r.Name+" — цены Steam в исходной валюте"});panel.Children.Add(new DataGrid{ItemsSource=prices,IsReadOnly=true,AutoGenerateColumns=true,Height=420});status.Text="Сравнение завершено.";DetailWindow("Цены по регионам",panel).ShowDialog();});}
    internal static List<RemainingDrop> ParseBadges(string html)
    {
        var blocks=Regex.Split(html,@"<div\b[^>]*\bclass\s*=\s*['"" ]*badge_row(?=[\s'""])[^>]*>",RegexOptions.IgnoreCase);var rows=new Dictionary<int,RemainingDrop>();
        foreach(var block in blocks.Skip(1)){var link=Regex.Match(block,@"/gamecards/(\d+)/?(?=[?/'""\s<]|$)",RegexOptions.IgnoreCase);var drop=Regex.Match(block,@"(\d+)\s+card drops? remaining",RegexOptions.IgnoreCase);if(!link.Success||!drop.Success||!int.TryParse(link.Groups[1].Value,out var id)||!int.TryParse(drop.Groups[1].Value,out var n)||n<=0)continue;var title=Regex.Match(block,@"class\s*=\s*['""]badge_title['""][^>]*>\s*([^<]+)",RegexOptions.IgnoreCase);var name=title.Success?WebUtility.HtmlDecode(title.Groups[1].Value.Trim()):$"AppID {id}";rows[id]=new(id,name,n);}
        return rows.Values.ToList();
    }
    void ShowDrops(){var p=DetailPanel();p.Children.Add(new TextBlock{Text="Откройте свои значки Steam на английском. Убедитесь, что это тот же аккаунт, сохраните все нужные страницы HTML через Ctrl+S и импортируйте их. OpenID не предоставляет доступ к закрытым данным о выпадениях. Показываются только подтверждённые положительные остатки из выбранных страниц.",TextWrapping=TextWrapping.Wrap});var rows=new System.Collections.ObjectModel.ObservableCollection<RemainingDrop>();var table=new DataGrid{ItemsSource=rows,IsReadOnly=true,AutoGenerateColumns=true,Height=340};p.Children.Add(Button("Открыть значки Steam",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://steamcommunity.com/my/badges/?l=english&sort=c"){UseShellExecute=true})));var w=DetailWindow("Оставшиеся карточки",p);p.Children.Add(Button("Импорт HTML",()=>{try{var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter="HTML|*.html;*.htm|Все файлы|*.*"};if(dialog.ShowDialog(w)!=true)return;var parsed=dialog.FileNames.SelectMany(f=>ParseBadges(File.ReadAllText(f))).GroupBy(x=>x.AppId).Select(g=>g.Last()).Where(x=>ownedApps==null||ownedApps.Contains(x.AppId)).OrderByDescending(x=>x.Drops).ToList();rows.Clear();foreach(var x in parsed)rows.Add(x);if(rows.Count==0)MessageBox.Show(w,"Положительные остатки не распознаны. Проверьте язык, формат и выбранные страницы; это не означает, что карточек нет.");}catch(Exception e){MessageBox.Show(w,e.Message);}}));p.Children.Add(table);w.ShowDialog();}
}
