using System.IO;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace SteamCardProfitScanner;

public sealed partial class MainWindow
{
    Panel? sessionHost152;
    // The same per-account snapshot and pagination validation as the public loader.
    // For the selected account use its authenticated WebView2, not a new cookie jar.
    async Task<InventoryUnified151> InventoryFor152(SteamParser parser,string id,CancellationToken ct,bool forceRefresh=false,int appId=753)
    {
        var context=Inventory210.Context(appId);if(id!=steamId||sessionHost152==null)return await parser.Inventory151(id,ct,forceRefresh:forceRefresh,appId:appId);
        var host=sessionHost152;WebView2? browser=null;CoreWebView2? core=null;
        try{
            return await parser.Inventory151(id,ct,async(cursor,token)=>{
                token.ThrowIfCancellationRequested();if(steamId!=id)throw new OperationCanceledException("Аккаунт изменён.");
                if(SteamLimits121.IsBlocked("steamcommunity.com"))throw new SteamAccessException("Сообщество Steam: действует пауза до "+SteamLimits121.BlockedUntil("steamcommunity.com")?.ToLocalTime().ToString("g"));
                if(core==null){
                    browser=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false,Focusable=false};host.Children.Add(browser);
                    core=await Browser111.Init(browser,id).WaitAsync(token);
                    await Browser111.Navigate(core,SteamWebPages.Inventory753,token,recordLimits:true);
                    try{await Browser111.RequireId(core,id,token);}
                    catch(SteamIdentityUnavailable142Exception){
                        var confirmed=await Browser111.Probe154(core,"steamcommunity.com",token);
                        if(confirmed==null)throw new SteamIdentityUnavailable142Exception("Steam не подтвердил вход для обновления инвентаря. Проверьте общий вход.");
                        Browser111.CheckExpected154(confirmed,id);
                    }
                    if(steamId!=id)throw new OperationCanceledException("Аккаунт изменён.");
                }
                status.Text="Загрузка инвентаря Steam: "+(cursor==null?"первая страница":"следующая страница");
                await Task.Delay(5000,token);
                string url=$"https://steamcommunity.com/inventory/{id}/{appId}/{context}?l=english&count=2000"+(cursor==null?"":"&start_assetid="+cursor);
                await Browser111.Navigate(core,url,token,recordLimits:true);
                if(!SteamWebPages.InventoryJson(core.Source,id,appId)||new Uri(core.Source).Query!=new Uri(url).Query)throw new InvalidDataException("Steam перенаправил запрос инвентаря. Проверьте общий вход.");
                var source=core.Source;
                Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,token)??"",id);
                using var raw=await Browser111.Read(core,"document.querySelector('pre')?.innerText ?? document.body?.innerText ?? ''",token);
                Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,token)??"",id);
                if(steamId!=id||core.Source!=source)throw new InvalidDataException("Аккаунт или страница Steam изменились.");
                using var doc=JsonDocument.Parse(raw.RootElement.GetString()??"");return doc.RootElement.Clone();
            },forceRefresh:forceRefresh,appId:appId);
        }finally{if(browser!=null){host.Children.Remove(browser);browser.Dispose();}}
    }
    // Read-only request in the selected profile; never export authentication cookies.
    async Task<JsonDocument> ReadMarketBook395(string id,string url,CancellationToken ct)
    {
        if(steamId!=id||sessionHost152==null)throw new InvalidOperationException("Сессия Steam недоступна.");
        if(!Browser111.Page(url,"steamcommunity.com","/market/orderbook"))throw new InvalidDataException("Некорректный адрес стакана.");
        SteamLimits121.ThrowIfBlocked("steamcommunity.com");
        var host=sessionHost152;var browser=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false,Focusable=false};host.Children.Add(browser);
        try{
            var core=await Browser111.Init(browser,id).WaitAsync(ct);
            var actual=await Browser111.Probe154(core,"steamcommunity.com",ct);
            Browser111.CheckExpected154(actual??"",id);
            await Task.Delay(5000,ct);
            if(steamId!=id)throw new OperationCanceledException("Аккаунт изменился.");
            await Browser111.Navigate(core,url,ct,recordLimits:true);
            var source=core.Source;
            if(!Browser111.Page(source,"steamcommunity.com","/market/orderbook")||new Uri(source).Query!=new Uri(url).Query)throw new InvalidDataException("Steam перенаправил запрос стакана.");
            Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,ct)??"",id);
            using var raw=await Browser111.Read(core,"document.querySelector('pre')?.innerText ?? document.body?.innerText ?? ''",ct);
            Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,ct)??"",id);
            ct.ThrowIfCancellationRequested();if(steamId!=id||source!=core.Source)throw new InvalidDataException("Аккаунт или страница изменились.");
            var json=raw.RootElement.GetString()??"";if(json.Length>8_000_000)throw new InvalidDataException("Слишком большой ответ стакана.");
            return JsonDocument.Parse(json);
        }finally{host.Children.Remove(browser);browser.Dispose();}
    }
    ComboBox GamePicker152(StackPanel panel,TextBox app,string? profile,bool includeScan=false,bool searchByName=false)
    {
        var games=(profile==null?Array.Empty<OwnedGame111>():CachedGames111(profile))
            .Concat(includeScan?results.Select(x=>new OwnedGame111(x.AppId,x.Name)):Array.Empty<OwnedGame111>())
            .GroupBy(x=>x.AppId).Select(g=>g.OrderBy(x=>string.IsNullOrWhiteSpace(x.Name)).First())
            .Where(x=>searchByName||!string.IsNullOrWhiteSpace(x.Name)).OrderBy(x=>x.Label,StringComparer.CurrentCultureIgnoreCase).ToArray();
        var pick=new ComboBox{ItemsSource=games,DisplayMemberPath="Label",SelectedValuePath="AppId",IsTextSearchEnabled=true,IsEditable=!searchByName,IsSynchronizedWithCurrentItem=false,MinWidth=300,MaxWidth=690,HorizontalAlignment=HorizontalAlignment.Left};
        VirtualizingStackPanel.SetIsVirtualizing(pick,true);
        var template=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));pick.ItemsPanel=template;
        if(searchByName){
            panel.Children.Add(Text120("Поиск игры из библиотеки по названию или AppID"));
            var search=new TextBox{MinWidth=300,MaxWidth=690,HorizontalAlignment=HorizontalAlignment.Left,ToolTip="Введите часть названия игры или AppID"};
            search.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding(nameof(UIElement.IsEnabled)){Source=pick});
            panel.Children.Add(search);var matches=Text120($"В библиотеке: {games.Length}. Выберите игру из списка или введите AppID вручную.");panel.Children.Add(matches);
            search.TextChanged+=(_,_)=>{
                var filtered=games.Where(g=>GameSearch156.Matches(g,search.Text)).ToArray();
                var selected=pick.SelectedItem as OwnedGame111;
                if(selected!=null&&!filtered.Any(g=>g.AppId==selected.AppId)&&app.Text==selected.AppId.ToString())app.Clear();
                // Keep an existing selected item only if it is still in the results. Never auto-select on typing.
                var view=System.Windows.Data.CollectionViewSource.GetDefaultView(pick.ItemsSource);
                if(view!=null)view.Filter=o=>o is OwnedGame111 g&&GameSearch156.Matches(g,search.Text);
                matches.Text=$"Найдено: {filtered.Length} из {games.Length}"+(filtered.Length==0?". Измените запрос или введите AppID вручную.":". Выберите игру из списка.");
            };
        }else panel.Children.Add(Text120($"Выберите игру из списка ({games.Length}) или введите AppID вручную."));panel.Children.Add(pick);
        pick.SelectionChanged+=(_,_)=>{if(pick.SelectedItem is OwnedGame111 g)app.Text=g.AppId.ToString();};
        return pick;
    }
    Result? PickMarketGame152(string title)
    {
        var selected=grid.SelectedItem as Result;
        var p=DetailPanel();var app=new TextBox{Width=120,Text=selected?.AppId.ToString()??""};var pick=GamePicker152(p,app,steamId,true);
        var cur=Currency120();if(selected!=null&&Currencies.Ids.ContainsKey(selected.Currency))cur.SelectedItem=selected.Currency;
        if(selected!=null)pick.SelectedValue=selected.AppId;
        var bar=new WrapPanel();AddSetting(bar,"AppID",app);AddSetting(bar,"Валюта",cur);p.Children.Add(bar);
        var info=Text120("Регион берётся из параметров сканера; запускать сканирование не требуется.");p.Children.Add(info);
        Result? result=null;var w=DetailWindow(title,p,720,340);
        bar.Children.Add(Button("Продолжить",()=>{try{int id=App150(app.Text);var currency=Cur120(cur);var cc=CheckedRegion120();var name=pick.SelectedItem is OwnedGame111 g&&g.AppId==id?g.Label:results.FirstOrDefault(x=>x.AppId==id)?.Name??$"AppID {id}";result=results.FirstOrDefault(x=>x.AppId==id&&x.Currency==currency&&x.Country==cc)??new Result(id,name,cc,currency,0,0,0,0,0,0,"Без сканирования",SteamParser.StorePage(id,cc),SteamParser.MarketPage(id));w.DialogResult=true;}catch(Exception e){info.Text=e.Message;}}));
        bar.Children.Add(Button("Отмена",()=>w.DialogResult=false));w.ShowDialog();return result;
    }
    // Refresh a bounded batch, not just the table binding. Same quote loader, currency,
    // persistence and rate limiting as the existing price monitor.
    async Task RefreshQuotes152(DataGrid table,TextBlock info,Button refresh,Button cancel,CancellationToken ct)
    {
        var saved=Read120<Quote120>(QuoteFile120);
        var targets=saved.OrderByDescending(x=>x.At).DistinctBy(x=>(x.Hash,x.Country,x.Currency)).Take(25).ToArray();
        if(targets.Length==0){info.Text="Нет локальных котировок. Откройте «Анализ цен и стакана» и получите первую котировку.";return;}
        if(extraBusy||scanning!=null||auth!=null||libraryLoad!=null){info.Text="Другая операция Steam выполняется. Повторите после её завершения.";return;}
        extraBusy=true;extraCancel=CancellationTokenSource.CreateLinkedTokenSource(ct,shutdown110.Token);ct=extraCancel.Token;refresh.IsEnabled=false;cancel.IsEnabled=true;UpdateControls();int completed=0;
        try{using var parser=new SteamParser{Log=Log};foreach(var x in targets){ct.ThrowIfCancellationRequested();info.Text=$"Обновление котировок {completed+1}/{targets.Length}: {x.Hash}";await GetQuote120(parser,x.Hash,x.Country,x.Currency,ct);completed++;table.ItemsSource=Read120<Quote120>(QuoteFile120).Reverse().Take(500).ToArray();}info.Text=$"Обновлено {completed}/{targets.Length} котировок • {DateTime.Now:HH:mm:ss}.";}
        catch(OperationCanceledException){info.Text=$"Остановлено. Обновлено {completed}/{targets.Length}.";}
        catch(Exception e){info.Text=$"Обновлено {completed}/{targets.Length}. {e.Message}";Log("Quotes152: "+e.Message);}
        finally{extraCancel?.Dispose();extraCancel=null;extraBusy=false;refresh.IsEnabled=true;cancel.IsEnabled=false;UpdateControls();}
    }
}
