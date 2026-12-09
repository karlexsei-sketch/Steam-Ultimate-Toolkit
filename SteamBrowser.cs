using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;

internal static class SteamWebPages
{
    internal const string Cart = "https://store.steampowered.com/cart/";
    internal const string Badges = "https://steamcommunity.com/my/badges/?l=english&sort=c";
    internal const string Market = "https://steamcommunity.com/market/";
    internal const string Market753 = "https://steamcommunity.com/market/search?appid=753";
    internal const string PurchaseHistory = "https://store.steampowered.com/account/history/";
    internal const string Inventory753 = "https://steamcommunity.com/my/inventory/#753_6";
    internal static bool InventoryJson(string? url,string profile,int appId=753)
    {
        return profile.Length==17&&profile.All(c=>c>='0'&&c<='9')&&Allowed(url)&&Uri.TryCreate(url,UriKind.Absolute,out var uri)&&uri.IdnHost.Equals("steamcommunity.com",StringComparison.OrdinalIgnoreCase)&&uri.AbsolutePath.TrimEnd('/')=="/inventory/"+profile+"/"+appId+"/"+Inventory210.Context(appId);
    }
    internal static bool Allowed(string? url)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!=Uri.UriSchemeHttps||!uri.IsDefaultPort||!string.IsNullOrEmpty(uri.UserInfo))return false;
        var host=uri.IdnHost;
        return host.Equals("steamcommunity.com",StringComparison.OrdinalIgnoreCase)||host.EndsWith(".steamcommunity.com",StringComparison.OrdinalIgnoreCase)||host.Equals("steampowered.com",StringComparison.OrdinalIgnoreCase)||host.EndsWith(".steampowered.com",StringComparison.OrdinalIgnoreCase);
    }
}

public sealed partial class MainWindow
{
    // The embedded browser owns its login session. Do not export cookies or credentials.
    void OpenSteamInside(string initial, IReadOnlyList<Result>? purchaseList=null,string? selectedProfile=null,Action<string,string>? accountSnapshot=null)
    {
        if(!SteamWebPages.Allowed(initial))throw new InvalidDataException("Разрешены только HTTPS-страницы Steam.");
        string browserProfile=selectedProfile??Account09;
        if(browserProfile!="guest"&&!IdleWorker104.IsSteamId(browserProfile))throw new InvalidDataException("Некорректный SteamID.");
        var owner=Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.IsActive)??this;
        var w=new Window{Title=purchaseList!=null||initial==SteamWebPages.Cart?"Steam — корзина и оформление покупки":initial==SteamWebPages.Inventory753?"Steam — инвентарь (753)":"Steam — торговая площадка и аккаунт",Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Width=1200,Height=820,MinWidth=760,MinHeight=460,Background=Brush("#101B28"),Foreground=Brush("#E4EDF6")};
        var root=new DockPanel();w.Content=root;
        var top=new StackPanel{Margin=new Thickness(10)};DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var bar=new WrapPanel();top.Children.Add(bar);
        var hint=new TextBlock{Text="Используется общая браузерная сессия выбранного SteamID. При истечении входа восстановите его через верхнюю панель программы. При неподтверждённой сессии страница скрывается; закройте окно и восстановите общий вход. Профиль браузера: "+browserProfile,TextWrapping=TextWrapping.Wrap};top.Children.Add(hint);
        var address=new TextBlock{Text="Загрузка браузера…",TextWrapping=TextWrapping.Wrap,Foreground=Brush("#79B9E7"),Margin=new Thickness(0,4,0,0)};top.Children.Add(address);
        var browser=new WebView2{Visibility=Visibility.Hidden};
        if(purchaseList!=null){
            var side=new StackPanel{Width=260,Margin=new Thickness(10)};
            DockPanel.SetDock(side,Dock.Left);root.Children.Add(side);
            side.Children.Add(new TextBlock{Text="СОХРАНЁННЫЕ ИГРЫ",FontWeight=FontWeights.SemiBold,Foreground=Brush("#79B9E7")});
            side.Children.Add(new TextBlock{Text="Выберите игру, откройте её страницу и добавьте нужное издание кнопкой самого Steam. Затем откройте корзину Steam. Оплата только вручную.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)});
            var list=new ComboBox{ItemsSource=purchaseList,DisplayMemberPath=nameof(Result.Name),SelectedIndex=purchaseList.Count>0?0:-1,MinWidth=220};
            side.Children.Add(list);
            side.Children.Add(Button("Открыть выбранную игру",()=>{if(list.SelectedItem is Result game&&game.AppId>0)browser.CoreWebView2?.Navigate("https://store.steampowered.com/app/"+game.AppId+"/");}));
            side.Children.Add(Button("Корзина Steam / оформить",()=>browser.CoreWebView2?.Navigate(SteamWebPages.Cart)));
            side.Children.Add(new TextBlock{Text="Фактическая цена и валюта определяются аккаунтом Steam; локальная корзина не синхронизируется автоматически.",TextWrapping=TextWrapping.Wrap,Foreground=Brush("#9FB1C4"),Margin=new Thickness(0,8,0,0)});
        }
        root.Children.Add(browser);
        CoreWebView2? core=null;bool closed=false;
        void Navigate(string link){if(core!=null&&SteamWebPages.Allowed(link))core.Navigate(link);}
        bar.Children.Add(Button("Корзина Steam",()=>Navigate(SteamWebPages.Cart)));
        bar.Children.Add(Button("Торговая площадка",()=>Navigate(SteamWebPages.Market)));
        bar.Children.Add(Button("Предметы Steam (753)",()=>Navigate(SteamWebPages.Market753)));
        bar.Children.Add(Button("История покупок",()=>Navigate(SteamWebPages.PurchaseHistory)));
        bar.Children.Add(Button("Инвентарь Steam (753)",()=>Navigate(SteamWebPages.Inventory753)));
        bar.Children.Add(Button("Мои лоты, заявки и история",()=>Navigate(SteamWebPages.Market)));
        if(SteamWebPages.InventoryJson(initial,browserProfile))
        {
            string profile=browserProfile;
            // Read only the explicit inventory JSON document, never login pages/cookies.
            async Task<(string Json,string? Next)> ReadInventoryPage()
            {
                var c=core;var source=c?.Source;
                if(c==null||!SteamWebPages.InventoryJson(source,profile))throw new InvalidDataException("Откройте страницу JSON инвентаря этого SteamID.");
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(35));
                await SessionGuard155.Verify(c,profile,timeout.Token);
                if(closed||source!=c.Source)throw new InvalidDataException("Страница изменилась.");
                string raw=await c.ExecuteScriptAsync("document.querySelector('pre')?.innerText ?? document.body?.innerText ?? ''").WaitAsync(timeout.Token);
                if(closed||source!=c.Source)throw new InvalidDataException("Страница изменилась.");
                string json=JsonSerializer.Deserialize<string>(raw)??throw new InvalidDataException("JSON недоступен.");
                using var doc=JsonDocument.Parse(json);var page=SteamParser.ParseInventory(doc.RootElement);
                return (json,page.Next);
            }
            bar.Children.Add(ButtonAsync155("Сохранить JSON инвентаря",async()=>{try{var page=await ReadInventoryPage();if(closed)return;var d=new Microsoft.Win32.SaveFileDialog{Filter="JSON|*.json",FileName="steam-inventory-"+(page.Next??"last")+".json"};if(d.ShowDialog(w)==true){File.WriteAllText(d.FileName,page.Json);address.Text="Страница JSON сохранена. "+(page.Next==null?"Последняя страница.":"Сохраните и следующие страницы.");}}catch(Exception e){if(!closed)address.Text="JSON инвентаря: "+e.Message;}}));
            bar.Children.Add(ButtonAsync155("Следующая страница JSON",async()=>{try{var page=await ReadInventoryPage();if(closed)return;if(page.Next==null){address.Text="Это последняя страница.";return;}Navigate("https://steamcommunity.com/inventory/"+profile+"/753/6?l=english&count=2000&start_assetid="+page.Next);}catch(Exception e){if(!closed)address.Text="JSON инвентаря: "+e.Message;}}));
        }
        if(browserProfile!="guest")bar.Children.Add(ButtonAsync155("Сохранить строки истории покупок",async()=>{
            try{
                var c=core;if(c==null)return;var source=c.Source;
                if(!Ledger310.IsPurchasePage(source)){Navigate(SteamWebPages.PurchaseHistory);address.Text="Откройте историю покупок и повторите сохранение.";return;}
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
                await SessionGuard155.Verify(c,browserProfile,timeout.Token);
                if(closed||source!=c.Source||steamId!=browserProfile)return;
                var raw=await c.ExecuteScriptAsync(Ledger310.Script).WaitAsync(timeout.Token);
                if(closed||source!=c.Source||steamId!=browserProfile)return;
                await SessionGuard155.Verify(c,browserProfile,timeout.Token);
                if(closed||source!=c.Source||steamId!=browserProfile)return;
                var page=Ledger310.Parse(raw,browserProfile,DateTimeOffset.UtcNow);
                if(page.Rows.Length==0){address.Text="Подтверждённых строк истории не найдено; журнал не изменён.";return;}
                var save=new Microsoft.Win32.SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="steam-purchase-evidence.json"};
                if(save.ShowDialog(w)!=true||closed||steamId!=browserProfile)return;
                LedgerSafety312.ExportOutsideProfile(LocalState.Folder,save.FileName,JsonSerializer.SerializeToUtf8Bytes(page,new JsonSerializerOptions{WriteIndented=true}));
                address.Text=$"Сохранено строк: {page.Rows.Length}; со ссылками AppID: {page.Rows.Count(r=>r.AppIds is {Length:>0})}; конфликтов квитанций: {Ledger315.Conflicts(page.Rows)}. Только загруженная часть страницы; журнал не изменён. "+(page.Truncated?"Часть строк пропущена.":"");
            }catch(Exception e){if(!closed)address.Text="История покупок: "+e.Message;}
        }));
        if(browserProfile!="guest")bar.Children.Add(ButtonAsync155("Сохранить историю рынка (видимые строки)",async()=>{
            try{
                var c=core;if(c==null)return;var source=c.Source;
                if(!Trading350Rc8.IsMarketPage(source)){Navigate(SteamWebPages.Market);address.Text="Откройте вкладку истории рынка и повторите сохранение.";return;}
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(30));
                await SessionGuard155.Verify(c,browserProfile,timeout.Token);
                if(closed||source!=c.Source||steamId!=browserProfile)return;
                var raw=await c.ExecuteScriptAsync(Trading350Rc8.Script).WaitAsync(timeout.Token);
                if(closed||source!=c.Source||steamId!=browserProfile)return;
                await SessionGuard155.Verify(c,browserProfile,timeout.Token);
                if(closed||source!=c.Source||steamId!=browserProfile)return;
                var page=Trading350Rc8.ParseCapture(raw,browserProfile,DateTimeOffset.UtcNow);
                if(page.Rows.Length==0){address.Text="Откройте загруженную вкладку истории рынка Steam; видимые строки не найдены.";return;}
                var save=new Microsoft.Win32.SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="steam-market-evidence.json"};
                if(save.ShowDialog(w)!=true||closed||steamId!=browserProfile||source!=c.Source)return;
                LedgerSafety312.ExportOutsideProfile(LocalState.Folder,save.FileName,JsonSerializer.SerializeToUtf8Bytes(page));
                address.Text=$"Сохранено строк истории рынка: {page.Rows.Length}. Только текущая страница, журнал не изменён. "+(page.Truncated?"Есть пропущенные строки.":"");
            }catch(Exception e){if(!closed)address.Text="История рынка: "+e.Message;}
        }));
        if(browserProfile!="guest"){
            CancellationTokenSource? historyBatch=null;
            var cancelHistory=Button("Отменить сбор истории",()=>historyBatch?.Cancel());cancelHistory.Visibility=Visibility.Collapsed;top.Children.Add(cancelHistory);
            w.Closed+=(_,_)=>historyBatch?.Cancel();
            bar.Children.Add(ButtonAsync155("Собрать страницы истории рынка (до 16)",async()=>{
                if(historyBatch!=null||closed||core==null)return;
                var c=core;var source=c.Source;
                if(!Trading350Rc8.IsMarketPage(source)||steamId!=browserProfile){address.Text="Откройте вкладку своей истории рынка Steam.";return;}
                if(MessageBox.Show(w,"Собрать до 16 страниц начиная с текущей? Будут только переходы по кнопке следующей страницы истории рынка. Сделки и журнал не изменяются.","Сбор истории",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
                using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(4));historyBatch=timeout;
                var ct=timeout.Token;bool navigated=false;
                void OnNavigate(object? sender,CoreWebView2NavigationStartingEventArgs e){navigated=true;timeout.Cancel();}
                c.NavigationStarting+=OnNavigate;
                bar.IsEnabled=false;browser.IsEnabled=false;browser.IsHitTestVisible=false;cancelHistory.Visibility=Visibility.Visible;
                try{
                    void Check(){ct.ThrowIfCancellationRequested();if(closed||navigated||source!=c.Source||steamId!=browserProfile||browser.Visibility!=Visibility.Visible)throw new InvalidOperationException("Страница или аккаунт изменились.");if(SteamLimits121.BlockedUntil("steamcommunity.com") is DateTimeOffset until)throw new InvalidOperationException(SteamLimits121.BlockMessage("steamcommunity.com",until));}
                    async Task<Trading350Rc8.Page?> Read(){Check();var raw=await c.ExecuteScriptAsync(Trading350Rc8.Script).WaitAsync(ct);Check();if(raw=="null")return null;var page=Trading350Rc8.ParseCapture(raw,browserProfile,DateTimeOffset.UtcNow);return page.Rows.Length==0?null:page;}
                    Check();await SessionGuard155.Verify(c,browserProfile,ct);Check();
                    var first=await Read()??throw new InvalidDataException("Не найдены строки открытой истории рынка.");
                    await SessionGuard155.Verify(c,browserProfile,ct);Check();
                    var pages=new List<Trading350Rc8.Page>{first};long pageBytes=JsonSerializer.SerializeToUtf8Bytes(first).LongLength;string reason="Лимит 16 страниц";
                    while(pages.Count<Trading350Pages.MaxPages){
                        Check();await Task.Delay(2000,ct);await SessionGuard155.Verify(c,browserProfile,ct);Check();
                        var before=await Read();if(before==null||!Trading350Pages.SameRows(before,pages[^1])){reason="Текущая страница изменилась";break;}
                        var result=JsonSerializer.Deserialize<string>(await c.ExecuteScriptAsync(Trading350Pages.NextScript).WaitAsync(ct));Check();
                        if(result!="clicked"){reason=result=="disabled"?"Кнопка следующей страницы отключена":"Не распознана кнопка следующей страницы";break;}
                        Trading350Rc8.Page? candidate=null,stable=null;
                        for(int attempt=0;attempt<12;attempt++){
                            await Task.Delay(1000,ct);var next=await Read();
                            if(next==null||pages.Any(p=>Trading350Pages.SameRows(p,next))){candidate=null;continue;}
                            if(candidate!=null&&Trading350Pages.SameRows(candidate,next)){stable=next;break;}candidate=next;
                        }
                        if(stable==null){reason="Следующая страница не подтверждена";break;}
                        await SessionGuard155.Verify(c,browserProfile,ct);Check();
                        var verified=await Read();if(verified==null||!Trading350Pages.SameRows(stable,verified)){reason="Страница неустойчива";break;}
                        long size=JsonSerializer.SerializeToUtf8Bytes(verified).LongLength;if(pageBytes+size>LedgerSync170.MaxBytes-4096){reason="Лимит размера пакета";break;}
                        pages.Add(verified);pageBytes+=size;address.Text=$"Собрано страниц: {pages.Count}. Журнал не изменён.";
                    }
                    Check();await SessionGuard155.Verify(c,browserProfile,ct);Check();
                    var bytes=Trading350Pages.Encode(browserProfile,pages.ToArray(),reason,DateTimeOffset.UtcNow);
                    var save=new Microsoft.Win32.SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="steam-market-history-batch.json"};
                    if(save.ShowDialog(w)!=true)return;Check();
                    LedgerSafety312.ExportOutsideProfile(LocalState.Folder,save.FileName,bytes);
                    address.Text=$"Сохранено страниц: {pages.Count}; строк: {pages.Sum(p=>p.Rows.Length)}. {reason}. Полнота истории не подтверждена; журнал не изменён.";
                }catch(OperationCanceledException){if(!closed)address.Text="Сбор остановлен; пакет не сохранён.";}
                catch(Exception e){if(!closed)address.Text="Сбор истории: "+e.Message;}
                finally{historyBatch=null;if(!closed){c.NavigationStarting-=OnNavigate;bar.IsEnabled=true;browser.IsEnabled=true;browser.IsHitTestVisible=true;cancelHistory.Visibility=Visibility.Collapsed;}}
            }));
        }
        if(accountSnapshot!=null)bar.Children.Add(ButtonAsync155("Проверить вход / обновить баланс",async()=>{try{if(core==null)return;var source=core.Source;if(!Uri.TryCreate(source,UriKind.Absolute,out var uri)||uri.Host!="store.steampowered.com"||!uri.AbsolutePath.StartsWith("/account",StringComparison.Ordinal)) {Navigate("https://store.steampowered.com/account/");address.Text="Откройте страницу аккаунта и повторите проверку.";return;}using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));await Browser111.RequireId(core,browserProfile,timeout.Token);if(closed||source!=core.Source)return;var raw=await core.ExecuteScriptAsync("document.querySelector('#header_wallet_balance, .accountBalance')?.innerText || ''").WaitAsync(timeout.Token);if(closed||source!=core.Source)return;using var doc=JsonDocument.Parse(raw);var wallet=doc.RootElement.GetString()??"";var at=DateTimeOffset.UtcNow;await WalletCapture390.Capture(core,browserProfile,timeout.Token);if(closed||source!=core.Source||WalletCapture390.Read(browserProfile) is not { } confirmed||confirmed.At<at){address.Text="Свежий баланс не подтверждён.";return;}accountSnapshot(browserProfile,wallet.Trim());address.Text="SteamID подтверждён. "+(wallet.Length>0?"Баланс: "+wallet:"Баланс не найден.");}catch(Exception ex){if(!closed)address.Text=ex.Message;}}));
        bar.Children.Add(Button("Назад",()=>{if(core?.CanGoBack==true)core.GoBack();}));
        bar.Children.Add(Button("Обновить",()=>core?.Reload()));
        bar.Children.Add(Button("Закрыть",()=>w.Close()));
        w.Closed+=(_,_)=>{closed=true;browser.Dispose();};
        w.Loaded+=async(_,_)=>{
            try{
                // Per-account profiles are isolated; SessionGuard155 verifies each completed navigation.
                string profile=browserProfile;
                if(profile!="guest"&&(profile.Length!=17||profile.Any(c=>c<'0'||c>'9')))throw new InvalidDataException("Некорректный SteamID.");
                var folder=SteamSession126.Folder(profile);
                using var initTimeout=new CancellationTokenSource(TimeSpan.FromSeconds(35));
                var env=await SteamSession126.Environment152(folder).WaitAsync(initTimeout.Token);
                if(closed)return;
                await browser.EnsureCoreWebView2Async(env).WaitAsync(initTimeout.Token);
                if(closed)return;
                core=browser.CoreWebView2;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;
                core.Settings.IsWebMessageEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.NavigationStarting+=(_,e)=>{if(!SteamWebPages.Allowed(e.Uri)||(browserProfile=="guest"&&(!SteamIdentity142.Trusted(e.Uri)||new Uri(e.Uri).AbsolutePath.Contains("login",StringComparison.OrdinalIgnoreCase)))){e.Cancel=true;address.Text="Переход заблокирован. Для входа используйте общую кнопку Steam.";}else if(browserProfile=="guest")browser.Visibility=Visibility.Hidden;};
                SessionGuard155.Attach(core,browser,browserProfile,()=>!closed,()=>false,m=>address.Text=m);
                core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(SteamWebPages.Allowed(e.Uri))Navigate(e.Uri);else address.Text="Внешнее окно заблокировано.";};

                Navigate(initial);
            }catch(Exception e){if(!closed){address.Text="Не удалось открыть встроенный Steam. Проверьте Microsoft Edge WebView2 Runtime. "+e.Message;Log("WebView2 initialization: "+e.GetType().Name);}}
        };
        w.ShowDialog();
    }
}
