using System.IO;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Windows.Controls.Primitives;

using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace SteamCardProfitScanner;
public static class Program
{
    static void RunStatusHolder105(){var app=new Application();var close=new Button{Content="Завершить показ статуса",Margin=new Thickness(18),Padding=new Thickness(12)};var w=new Window{Title="Steam Ultimate Toolkit — статус",Width=420,Height=160,Content=close,WindowStartupLocation=WindowStartupLocation.CenterScreen};close.Click+=(_,_)=>w.Close();app.Run(w);}
    [STAThread] public static void Main(string[] args)
    {
        if(args.Length>0&&args[0]=="--achievement-worker152"){Environment.ExitCode=AchievementWorker152.Run(args);return;}
        if(args.Length>0&&args[0]=="--idle-worker"){Environment.ExitCode=IdleWorker104.Run(args);return;}
        if(args.Length==1&&args[0]=="--status-holder"){RunStatusHolder105();return;}
        if(args.Length>0&&(args[0]=="--audit-ui"||args[0]=="--audit-screenshots"||args[0]=="--audit-screenshots-en"||args[0]=="--audit-offline"||args[0]=="--audit-webview"||args[0]=="--audit-sqlite"||args[0]=="--audit-public"||args[0]=="--audit-tray"||args[0]=="--audit-tray-soak")){if(args.Length!=2){Environment.ExitCode=2;return;}try{Audit301.Setup(args[1]);}catch{Environment.ExitCode=2;return;}if(args[0]=="--audit-ui"||args[0]=="--audit-screenshots"||args[0]=="--audit-screenshots-en"){Audit301.RunUi(args[0]!="--audit-ui",args[0]=="--audit-screenshots-en"?"en":"ru");return;}if(args[0]=="--audit-webview"){Audit301.RunWebView();return;}if(args[0]=="--audit-sqlite"){AuditSqlite302.Run();return;}if(args[0]=="--audit-public"){AuditPublic303.Run();return;}if(args[0]=="--audit-tray"){AuditTray307.Run();return;}if(args[0]=="--audit-tray-soak"){AuditTray307.Run(true);return;}}
        if(args.Contains("--self-test")||(args.Length==2&&args[0]=="--audit-offline")) { try{if(!Audit301.Active)Audit301.Setup(Guid.NewGuid().ToString("N"),true);SelfTests.Run();}catch(Exception ex){Environment.ExitCode=1;try{File.WriteAllText(Audit301.ResultFile,"FAIL: "+ex.GetType().Name+": "+ex.Message+Environment.NewLine);}catch{}} finally{Audit301.CleanupLegacy();} return; }
        if(args.Length>0&&args[0]=="--plugin-worker"){Environment.ExitCode=PluginWorker130.Run(args);return;}
        bool activation=args.Length==2&&args[0]=="--activate-update"&&Guid.TryParseExact(args[1],"N",out _);
        using var single=new Mutex(false,@"Local\SteamCardProfitScanner-v130-main");
        bool first;try{first=single.WaitOne(activation?TimeSpan.FromSeconds(10):TimeSpan.Zero);}catch(AbandonedMutexException){first=true;}
        if(!first){MessageBox.Show("Steam Ultimate Toolkit уже запущен. Проверьте системный трей.","Steam Ultimate Toolkit");return;}
        Stability130.Install();
        if(args.Contains("--safe-mode")){SafeMode200.Run();return;}
        if(args.Length==0&&AutoUpdate404.TryActivate(single)!=AutoUpdate404.Activation.Continue)return;
        if(!ReleaseBackup.ApplyPending())return;
        var app=new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("Theme.xaml",UriKind.Relative)});
        Localize130.Install();
        Theme110.Apply(LocalState.Read<Appearance110>("appearance-v110.json")??Theme110.Current);
        app.DispatcherUnhandledException+=(_,e)=>{Stability130.Report(e.Exception,"UI");e.Handled=true;MessageBox.Show("Ошибка интерфейса. Локальный отчёт записан в папку diagnostics. Рекомендуется перезапуск.","Steam Ultimate Toolkit");};
        try{if(args.Length==2&&args[0]=="--global-live"&&Guid.TryParseExact(args[1],"N",out _))GlobalAudit400.StartupRun=args[1];var main=new MainWindow();if(activation){bool marked=false;main.ContentRendered+=(_,_)=>{if(marked)return;marked=true;try{AutoUpdate404.MarkHealthy(args[1]);}catch(Exception e){Stability130.Report(e,"AutoUpdateHealth404");}};}if(GlobalAudit400.StartupRun is string run){bool launched=false;main.ContentRendered+=(_,_)=>{if(launched)return;launched=true;_ = main.Dispatcher.BeginInvoke(new Action(async()=>{await main.EnsureStartupSession400();main.OpenGlobal400(run);}));};}app.Run(main);}catch(Exception ex){Stability130.Report(ex,"Startup");throw;}
    }
}
public sealed partial class MainWindow:Window
{
    readonly ObservableCollection<Result> results=new();
    readonly ComboBox country=new(){IsEditable=true,Width=85,ItemsSource=Currencies.Countries};
    readonly TextBox limit=new(){Text="100",Width=65};
    readonly TextBox fee=new(){Text="1",Width=70};
    readonly CheckBox hideOwned=new(){Content="Скрывать игры из моей библиотеки",IsEnabled=false,Margin=new Thickness(8)};
    readonly TextBlock libraryStatus=new(){Text="Библиотека: не загружена",VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(8)};
    readonly Button loginButton=new(){Content="Войти через Steam",Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};
    readonly Button logoutButton=new(){Content="Выйти",Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};
    readonly Button refreshLibrary=new(){Content="Обновить библиотеку",Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};
    readonly Button importLibrary=new(){Content="Импорт из Steam",Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};
    string? steamId;
    HashSet<int>? ownedApps;
    DateTimeOffset libraryUpdated;
    bool manualLibrary;
    CancellationTokenSource? libraryLoad;
    readonly CheckBox discounts=new(){Content="Только скидки",Margin=new Thickness(8)};
    readonly CheckBox profitable=new(){Content="Только прибыльные",IsChecked=false,Margin=new Thickness(8)};
    readonly CheckBox repeat=new(){Content="Повторять каждые 60 минут",Margin=new Thickness(8)};
    readonly TextBlock status=new(){Text="Готово. Нажмите «Сканировать Steam» для получения реальных цен.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,0)};
    readonly TextBlock identity=new(){Text="Steam: не подключён (вход необязателен для цен)",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8)};
    readonly DataGrid grid=new(){AutoGenerateColumns=false,IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,CanUserAddRows=false,Margin=new Thickness(0,8,0,8)};
    readonly Button scan=new(){Content="Сканировать Steam",Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};
    readonly Button stop=new(){Content="Стоп",IsEnabled=false,Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};
    CancellationTokenSource? scanning,auth;
    readonly TextBlock checkedMetric=new(){Text="0",FontSize=27,FontWeight=FontWeights.SemiBold};
    readonly TextBlock profitMetric=new(){Text="0",FontSize=27,FontWeight=FontWeights.SemiBold,Foreground=Brush("#91CF78")};
    readonly TextBlock ownedMetric=new(){Text="0",FontSize=27,FontWeight=FontWeights.SemiBold};
    readonly TextBlock requestMetric=new(){Text="0",FontSize=27,FontWeight=FontWeights.SemiBold};
    readonly ProgressBar progress=new(){Minimum=0,Maximum=100,Margin=new Thickness(0,8,0,0)};
    readonly TextBox search=new(){Width=210};
    bool preferredHideOwned=true;
    static SolidColorBrush Brush(string hex)=>Theme110.Get(hex);
    static Border PanelBox(UIElement content)=>new(){Background=Brush("#172635"),BorderBrush=Brush("#30465B"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(14),Margin=new Thickness(0,0,0,8),Child=content};
    static Border Metric(string title,TextBlock value){var p=new StackPanel();p.Children.Add(new TextBlock{Text=title,Foreground=Brush("#9FB1C4"),FontSize=12});p.Children.Add(value);var b=PanelBox(p);b.Margin=new Thickness(0,0,8,8);return b;}
    void Metrics(int checkedCount,SteamParser parser,int count){checkedMetric.Text=checkedCount.ToString();profitMetric.Text=results.Count(r=>r.Profit>0).ToString();ownedMetric.Text=parser.OwnedSkipped.ToString();requestMetric.Text=parser.Requests.ToString();progress.IsIndeterminate=count==0&&scanning!=null; progress.Value=count>0?Math.Min(100,100d*checkedCount/count):0;}
    void LoadSettings(){var saved=LocalState.Read<UiState>("settings.json");if(saved==null)return;country.Text=saved.Country;limit.Text=saved.Limit.ToString();fee.Text=saved.Fee.ToString();discounts.IsChecked=saved.Discounts;profitable.IsChecked=saved.Profitable;repeat.IsChecked=saved.Repeat;preferredHideOwned=saved.HideOwned;}
    void SaveSettings(){try{if(int.TryParse(limit.Text,out var n)&&n>=0&&long.TryParse(fee.Text,out var f)&&f>0)LocalState.Write("settings.json",new UiState(country.Text.Trim().ToUpperInvariant(),n,f,discounts.IsChecked==true,profitable.IsChecked==true,repeat.IsChecked==true,preferredHideOwned));}catch(Exception e){Log("Settings: "+e.Message);}}
    void Export(){try{var d=new Microsoft.Win32.SaveFileDialog{Filter="CSV (*.csv)|*.csv",FileName="steam-card-profit.csv"};if(d.ShowDialog(this)!=true)return;string Cell(string v)=>"\""+(v.Length>0&&"=+-@\t\r".Contains(v[0])?"'"+v:v).Replace("\"","\"\"")+"\"";string Num(decimal v)=>v.ToString(CultureInfo.InvariantCulture);using var w=new StreamWriter(d.FileName,false,new UTF8Encoding(true));w.WriteLine("AppID;Game;Country;Currency;Price;Drops;Revenue;Profit;MinimumProfit;MinListings;Status;Store;Market");foreach(Result r in grid.Items)w.WriteLine(string.Join(";",r.AppId.ToString(),Cell(r.Name),r.Country,r.Currency,Num(r.GamePrice),r.Drops.ToString(),Num(r.Revenue),Num(r.Profit),Num(r.MinimumProfit),r.MinListings.ToString(),Cell(r.Status),Cell(r.Store),Cell(r.Market)));status.Text="CSV сохранён: "+d.FileName;}catch(Exception e){status.Text="Ошибка экспорта: "+e.Message;}}

    public MainWindow()
    {
        Title="Steam Ultimate Toolkit — "+Stability130.Version154;Width=1370;Height=840;MinWidth=900;MinHeight=650;
        Background=Brush("#101B28");Foreground=Brush("#E4EDF6");FontFamily=new FontFamily("Segoe UI");FontSize=13;
        country.Text=RegionInfo.CurrentRegion.TwoLetterISORegionName;LoadSettings();
        var root=new DockPanel{Margin=new Thickness(14)};Content=root;AddHeader141(root);AddHealth122(root);
        var top=new StackPanel();
        // Keep the results grid visible when the tool section wraps on smaller windows.
        var topScroll=new ScrollViewer{Content=top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=500};
        DockPanel.SetDock(topScroll,Dock.Top);
        var scannerPage=new DockPanel();scannerPage.Children.Add(topScroll);
        scannerPage.SizeChanged+=(_,e)=>topScroll.MaxHeight=Math.Max(160,e.NewSize.Height*0.48);
        var header=new DockPanel{Margin=new Thickness(0,0,0,12)};top.Children.Add(header);
        var themeButton=Button("Оформление",AppearanceWindow110);themeButton.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(themeButton,Dock.Right);header.Children.Add(themeButton);var diagnostics=Button("Диагностика",Diagnostics130);DockPanel.SetDock(diagnostics,Dock.Right);header.Children.Add(diagnostics);
        var brand=new StackPanel();header.Children.Add(brand);
        brand.Children.Add(PageTitle141("Сканер"));
        var metrics=new UniformGrid{Columns=4};top.Children.Add(metrics);
        metrics.Children.Add(Metric("ПРОВЕРЕНО",checkedMetric));metrics.Children.Add(Metric("ПРИБЫЛЬНЫХ",profitMetric));metrics.Children.Add(Metric("ИЗ БИБЛИОТЕКИ",ownedMetric));metrics.Children.Add(Metric("HTTP-ЗАПРОСОВ",requestMetric));
        var account=new StackPanel();top.Children.Add(PanelBox(account));
        account.Children.Add(new TextBlock{Text="АККАУНТ STEAM",FontWeight=FontWeights.SemiBold,Foreground=Brush("#9FB1C4"),FontSize=12});
        var loginBar=new WrapPanel();account.Children.Add(loginBar);
        loginBar.Children.Add(new TextBlock{Text="Общий вход Steam — в верхней панели, доступен со всех страниц.",TextWrapping=TextWrapping.Wrap});
        var libraryBar=new WrapPanel();account.Children.Add(libraryBar);
        libraryBar.Children.Add(hideOwned);libraryBar.Children.Add(refreshLibrary);libraryBar.Children.Add(importLibrary);libraryBar.Children.Add(libraryStatus);
        refreshLibrary.Click+=async(_,_)=>{try{await RefreshLibrary();}catch(Exception e){CommandError155(e);}};importLibrary.Click+=async(_,_)=>{try{await ImportLibrary();}catch(Exception e){CommandError155(e);}};
        var filter=new StackPanel();top.Children.Add(PanelBox(filter));filter.Children.Add(new TextBlock{Text="ПАРАМЕТРЫ СКАНИРОВАНИЯ",FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=Brush("#9FB1C4")});
        var settings=new WrapPanel{Margin=new Thickness(0,5,0,0)};filter.Children.Add(settings);
        AddSetting(settings,"Страна (ISO)",country);AddSetting(settings,"Лимит (0 = все)",limit);AddSetting(settings,"Мин. комиссия (×0,01)",fee);settings.Children.Add(profitable);settings.Children.Add(discounts);settings.Children.Add(repeat);
        var actions=new WrapPanel();filter.Children.Add(actions);actions.Children.Add(scan);actions.Children.Add(stop);scan.Background=Brush("#387BB2");scan.FontWeight=FontWeights.SemiBold;
        scan.Click+=async(_,_)=>{try{await Scan();}catch(Exception e){CommandError155(e);}};stop.Click+=(_,_)=>{scanning?.Cancel();extraCancel?.Cancel();};
        actions.Children.Add(Button("Журнал",OpenLog));actions.Children.Add(Button("Магазин",()=>OpenSelected(false)));actions.Children.Add(Button("Карточки",()=>OpenSelected(true)));actions.Children.Add(Button("Экспорт CSV",Export));actions.Children.Add(Button("Excel / JSON",ExportScan260));actions.Children.Add(Button("Корзина игр",ShowBasket09));actions.Children.Add(Button("Календарь скидок",Calendar10));actions.Children.Add(Button("Аномальные скидки",Discount140));
        AddSetting(actions,"Поиск игры",search);
        AddAdvanced(filter,actions);var sections=new StackPanel();LoadProfile09();AddFarm104(sections);AddHours105(sections);Add120(sections);AddLevelUp123(sections);
        var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);scannerPage.Children.Add(footer);footer.Children.Add(progress);footer.Children.Add(status);footer.Children.Add(new TextBlock{Text="+ — добавить в корзину; Steam ↗ — магазин выбранного региона; прибыль ↗ — карточки игры. Доход и прибыль — оценки, а не гарантированные продажи.",Foreground=Brush("#9FB1C4"),FontSize=11,Margin=new Thickness(0,5,0,0)});
        grid.ItemsSource=results;var view=CollectionViewSource.GetDefaultView(results);view.Filter=o=>o is Result r&&!blocked09.Contains(r.AppId)&&AdvancedMatch(r)&&(profitable.IsChecked!=true||r.Profit>0)&&(hideOwned.IsChecked!=true||ownedApps?.Contains(r.AppId)!=true)&&(string.IsNullOrWhiteSpace(search.Text)||r.Name.Contains(search.Text,StringComparison.OrdinalIgnoreCase)||r.AppId.ToString().Contains(search.Text));view.SortDescriptions.Add(new System.ComponentModel.SortDescription(nameof(Result.Profit),System.ComponentModel.ListSortDirection.Descending));
        profitable.Checked+=(_,_)=>view.Refresh();profitable.Unchecked+=(_,_)=>view.Refresh();search.TextChanged+=(_,_)=>view.Refresh();
        hideOwned.Checked+=(_,_)=>{preferredHideOwned=true;view.Refresh();};hideOwned.Unchecked+=(_,_)=>{if(ownedApps!=null)preferredHideOwned=false;view.Refresh();};
        Col("Название игры",nameof(Result.Name),235);grid.Columns.Add(new ResultLinkColumn(false,r=>AddBasket102(r),true,"+"){Header="+",Binding=new Binding(nameof(Result.Name)),Width=38,IsReadOnly=true,CanUserSort=false});grid.Columns.Add(new ResultLinkColumn(false,r=>OpenResult(r,false),false,"↗"){Header="Steam",Binding=new Binding(nameof(Result.Store)),Width=65,IsReadOnly=true,CanUserSort=false});Col("Регион",nameof(Result.Country),65);Col("Валюта",nameof(Result.Currency),70);Col("Цена игры",nameof(Result.GamePrice),95);Col("Выпадет ≈",nameof(Result.Drops),90);Col("Доход ≈",nameof(Result.Revenue),95);LinkCol("Прибыль ≈ ↗",nameof(Result.Profit),115,true);Col("Мин. сценарий*",nameof(Result.MinimumProfit),120);Col("Мин. лотов",nameof(Result.MinListings),95);Col("Статус",nameof(Result.Status),250);

        scannerPage.Children.Add(grid);var sessionHost141=new StackPanel{Height=1,IsHitTestVisible=false};sessionHost152=sessionHost141;DockPanel.SetDock(sessionHost141,Dock.Top);root.Children.Add(sessionHost141);BuildNavigation140(root,scannerPage,sections);InitAdvanced();if(!Audit301.Active){if(GlobalAudit400.StartupRun==null){Init110();Init120();InitFree140();}InitStability130(sessionHost141);}UpdateControls();Closed+=(_,_)=>{SaveSettings();scanning?.Cancel();auth?.Cancel();libraryLoad?.Cancel();};
    }
    void UpdateControls()
    {
        CheckMarketProfile140();bool idle=scanning==null&&auth==null&&libraryLoad==null&&!extraBusy;
        loginButton.IsEnabled=idle;loginButton.Content=steamId==null?"Войти через Steam":"Аккаунт Steam";loginButton.ToolTip="Общий вход, восстановление сессии и смена аккаунта";logoutButton.IsEnabled=idle&&steamId!=null;
        country.IsEnabled=idle;limit.IsEnabled=idle;fee.IsEnabled=idle;discounts.IsEnabled=idle;refreshLibrary.IsEnabled=idle&&steamId!=null;importLibrary.IsEnabled=idle&&steamId!=null;
        hideOwned.IsEnabled=idle&&ownedApps!=null;scan.IsEnabled=idle;stop.IsEnabled=scanning!=null||extraBusy;UpdateAdvancedControls(idle);if(tools09!=null)tools09.IsEnabled=idle;
    }
    void ClearLibrary()
    {
        ownedApps=null;hideOwned.IsChecked=false;manualLibrary=false;libraryUpdated=default;
        libraryStatus.Text="Библиотека: не загружена";
        CollectionViewSource.GetDefaultView(results).Refresh();
    }
    async Task SignIn(bool reauthenticate=false,string? target320=null)
    {
        if(auth!=null||scanning!=null||libraryLoad!=null||extraBusy||(!reauthenticate&&steamId!=null))return;
        var previous=steamId;bool confirmed155=false;
        // Existing tool windows can retain an account-specific snapshot or pending operation.
        bool allowSwitch320=previous==null||!Application.Current.Windows.OfType<Window>().Any(w=>w!=this&&w.IsLoaded);
        if(target320!=null&&!Session320.CanSelect(previous,target320,allowSwitch320,AccountData110.Accounts())){status.Text="Закройте открытые инструменты и выберите сохранённый аккаунт.";return;}
        auth=new();UpdateControls();
        try
        {
            identity.Text="Ожидание подтверждения во встроенном Steam…";
            string? priorFolder=previous==null?null:SteamSession126.Folder(previous);
            var signed=await SignInShared126(auth.Token,previous,target320,allowSwitch320);
            auth.Token.ThrowIfCancellationRequested();
            if(previous!=null&&previous!=signed.Id&&Application.Current.Windows.OfType<Window>().Any(w=>w!=this&&w.IsLoaded))throw new InvalidOperationException("Перед сменой аккаунта закройте открытые инструменты.");
            LocalState.Write("last-session130.json",signed.Id);
            SharedSession290.Record(signed);
            if(previous!=signed.Id){SharedSession290.Clear(previous);StopDirectStatus112();StopHours105();CloseFarm104();ClearLibrary();}
            else if(priorFolder!=SteamSession126.Folder(signed.Id))CloseFarm104();
            ResetMarket140();steamId=signed.Id;identity.Text="SteamID: "+steamId+(signed.Community&&signed.Store?" • вход подтверждён":" • частичная веб-сессия");
            identity.ToolTip="Сообщество: "+(signed.Community?"подтверждено":"не подтверждено")+"; магазин: "+(signed.Store?"подтверждено":"не подтверждено")+". При истечении входа Steam может потребовать авторизацию.";try{if(previous!=steamId)RememberAccount09();else Event110.Account=steamId;}catch(Exception e){Log("Profile: "+e.Message);LoadProfile09();}if(previous!=steamId)results.Clear();confirmed155=true;
        }
        catch(OperationCanceledException){identity.Text=previous==null?"Окно входа закрыто или операция отменена.":"SteamID: "+previous+" • вход не перепроверен";}
        catch(Exception e){identity.Text=previous==null?"Вход не подтверждён":"SteamID: "+previous+" • вход не перепроверен";identity.ToolTip=e.Message;status.Text=e.Message;Stability130.Report(e,"SharedLogin154");Log("Login: "+e.GetType().Name);}
        finally{auth.Dispose();auth=null;UpdateControls();}
        if(confirmed155&&steamId!=null){var saved=LocalState.Read<int[]>("library-"+steamId+".json");if(saved is {Length:>0})SetLibrary(saved.ToHashSet(),true);await RefreshLibrary();}if(confirmed155)hoursLibraryChanged111?.Invoke();
    }
    void SignOut()
    {
        if(scanning!=null||auth!=null||libraryLoad!=null||extraBusy)return;
        if(Application.Current.Windows.OfType<Window>().Any(w=>w!=this&&w.IsLoaded)){status.Text="Перед отключением аккаунта закройте открытые инструменты.";return;}
        SharedSession290.Clear(steamId);StopDirectStatus112();StopHours105();CloseFarm104();LocalState.Write<string?>("last-session130.json",null);steamId=null;ResetMarket140();Event110.Account="guest";ClearLibrary();hoursLibraryChanged111?.Invoke();results.Clear();LoadProfile09();identity.Text="Steam: не подключён (вход необязателен для цен)";identity.ToolTip=null;UpdateControls();
    }
    void SetLibrary(HashSet<int> apps,bool manual)
    {
        ownedApps=apps;manualLibrary=manual;libraryUpdated=DateTimeOffset.Now;
        libraryStatus.Text=$"Библиотека: {apps.Count} AppID • {(manual?"импорт":"Steam")} • {libraryUpdated:HH:mm}";
        hideOwned.IsChecked=preferredHideOwned;CollectionViewSource.GetDefaultView(results).Refresh();
        Log($"Library: {apps.Count} AppID, source={(manual?"import":"public Steam")}");
        try{if(steamId!=null)LocalState.Write("library-"+steamId+".json",apps.ToArray());}catch(Exception e){Log("Library cache: "+e.Message);}
    }
    async Task RefreshLibrary()
    {
        if(steamId==null||scanning!=null||auth!=null||libraryLoad!=null)return;
        libraryLoad=new();UpdateControls();libraryStatus.Text="Загрузка библиотеки Steam…";
        try{var id=steamId;var ct=libraryLoad.Token;OwnedGame111[] games;bool verifiedStore=false;var host=sessionHost152;
            try{if(host==null)throw new InvalidOperationException("Браузер Steam недоступен.");using var web=new Microsoft.Web.WebView2.Wpf.WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false};host.Children.Add(web);
                try{var c=await Browser111.Init(web,id).WaitAsync(ct);var ids=await Browser111.OwnedStore400(c,id,ct);var prior=CachedGames111(id).ToDictionary(g=>g.AppId,g=>g.Name);games=ids.Select(app=>new OwnedGame111(app,prior.GetValueOrDefault(app,""))).ToArray();verifiedStore=true;if(!SteamLimits121.IsBlocked("steamcommunity.com")){try{Browser111.CheckExpected154(await Browser111.Probe154(c,"steamcommunity.com",ct)??"",id);var (named,_)=await Browser111.LibraryNames145(c,id,ct);games=LibraryHttp145.ApplyNames(games,named.GroupBy(g=>g.AppId).ToDictionary(g=>g.Key,g=>g.First().Name));}catch(Exception ex)when(!ct.IsCancellationRequested){Log("Library titles/hours: "+ex.GetType().Name);}}}
                finally{host.Children.Remove(web);}}
            catch(Exception e)when(!ct.IsCancellationRequested){Log("Authenticated store library: "+e.GetType().Name);
                try{if(host==null)throw new InvalidOperationException("Браузер Steam недоступен.");SteamLimits121.ThrowIfBlocked("steamcommunity.com");using var community=new Microsoft.Web.WebView2.Wpf.WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false};host.Children.Add(community);
                    try{var core=await Browser111.Init(community,id).WaitAsync(ct);Browser111.CheckExpected154(await Browser111.Probe154(core,"steamcommunity.com",ct)??"",id);var (rows,xml)=await Browser111.LibraryNames145(core,id,ct);if(!xml)throw new InvalidDataException("Полнота списка не подтверждена.");games=rows;}finally{host.Children.Remove(community);}}
                catch(Exception ex)when(!ct.IsCancellationRequested){Log("Authenticated community library: "+ex.GetType().Name);SteamLimits121.ThrowIfBlocked("steamcommunity.com");games=await Library111.Public(id,ct);}}
            ct.ThrowIfCancellationRequested();if(steamId!=id)return;var previous=LocalState.Read<int[]>("library-"+id+".json")??Array.Empty<int>();if(previous.Length>games.Length)throw new InvalidDataException("Steam вернул меньший список; предыдущие данные сохранены.");var previousNames=CachedGames111(id).ToDictionary(g=>g.AppId,g=>g.Name);var sharedNames=LocalState.Read<Dictionary<int,string>>("library-name-cache130.json")??new();games=LibraryData400.MergeTitles(games,previousNames,sharedNames);LibraryHttp145.MergeNames(sharedNames,games);LocalState.Write("library-name-cache130.json",sharedNames);LocalState.Write(Library111.FileFor(id),games);SetLibrary(games.Select(g=>g.AppId).ToHashSet(),verifiedStore);}
        catch(Exception e){libraryStatus.Text=(ownedApps!=null?"Предыдущий список сохранён. ":"")+e.Message;Log("Library refresh failed: "+e.GetType().Name+": "+e.Message);}
        finally{libraryLoad.Dispose();libraryLoad=null;UpdateControls();}
    }
    async Task ImportLibrary()
    {
        if(steamId==null||scanning!=null||auth!=null||libraryLoad!=null||extraBusy)return;
        var p=DetailPanel();var message=Text120("Импорт через общую сессию Steam. Пароли и cookies не считываются.");p.Children.Add(message);
        var picker=new ComboBox{DisplayMemberPath="Label",SelectedValuePath="AppId",Visibility=Visibility.Collapsed};p.Children.Add(picker);
        using var op=new CancellationTokenSource();var w=DetailWindow("Импорт библиотеки Steam",p,760,270);bool closed=false,loading=true;
        p.Children.Add(Button("Остановить / закрыть",()=>w.Close()));w.Closed+=(_,_)=>{closed=true;op.Cancel();};
        p.Children.Add(Button("Импорт сохранённого JSON",()=>{if(loading){message.Text="Дождитесь окончания автоматического импорта.";return;}
            if(MessageBox.Show(w,"Принадлежность локального JSON текущему SteamID не проверяется автоматически. Продолжить только для своего выбранного аккаунта?","Импорт JSON",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="JSON (*.json)|*.json|Все файлы (*.*)|*.*",CheckFileExists=true};if(dialog.ShowDialog(w)!=true)return;
            var ids=SteamLibrary.ParseStoreExport(File.ReadAllText(dialog.FileName));SetLibrary(ids,true);UpdateControls();message.Text=$"Импортировано {ids.Count} AppID из локального файла.";}));
        w.Loaded+=async(_,_)=>{try{await RefreshGames111(picker,message,p,op.Token,false,true,true);}catch(OperationCanceledException){}catch(Exception e){if(!closed)message.Text=e.Message;}finally{loading=false;}};
        w.ShowDialog();await Task.CompletedTask;
    }
    void Col(string header,string prop,double width){var c=new DataGridTextColumn{Header=header,Binding=new Binding(prop),Width=width};if(prop==nameof(Result.Profit)||prop==nameof(Result.MinimumProfit)){var style=new Style(typeof(TextBlock));style.Setters.Add(new Setter(TextBlock.ForegroundProperty,new Binding(prop){Converter=new ProfitBrushConverter()}));c.ElementStyle=style;}grid.Columns.Add(c);}
    static void CommandError155(Exception e){if(e is OperationCanceledException)return;if(e is not UserInput155Exception)Stability130.Report(e,"Command");MessageBox.Show(e.Message,"Steam Ultimate Toolkit",MessageBoxButton.OK,MessageBoxImage.Warning);if(e is not UserInput155Exception)Log("UI: "+e.GetType().Name);}
    static Button Button(string title,Action action){var b=new Button{Content=title,Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};b.Click+=(_,_)=>{try{action();}catch(Exception e){CommandError155(e);}};return b;}
    static Button ButtonAsync155(string title,Func<Task> action){var b=new Button{Content=title,Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};b.Click+=async(_,_)=>{try{await action();}catch(Exception e){CommandError155(e);}};return b;}
    static Action SafeAction155(Func<Task> action)=>async()=>{try{await action();}catch(Exception e){CommandError155(e);}};
    static void AddSetting(Panel panel,string title,Control c){panel.Children.Add(new TextBlock{Text=title,Margin=new Thickness(8),VerticalAlignment=VerticalAlignment.Center});panel.Children.Add(c);}
    long MinFee()=>long.TryParse(fee.Text,out var n)&&n>=1&&n<=1000000?n:throw new InvalidDataException("Минимальная комиссия: целое число от 1 до 1000000.");
    void LinkCol(string header,string prop,double width,bool market)
    {
        grid.Columns.Add(new ResultLinkColumn(market,r=>{if(market)OpenResult(r,true);else AddBasket102(r);},!market)
        {
            Header=header,Binding=new Binding(prop),SortMemberPath=prop,Width=width,IsReadOnly=true
        });
    }
    void OpenSelected(bool market){if(grid.SelectedItem is Result r)OpenResult(r,market);}
    void OpenResult(Result r,bool market)
    {
        try { Process.Start(new ProcessStartInfo(market?r.Market:r.Store){UseShellExecute=true}); }
        catch(Exception e){status.Text="Не удалось открыть страницу Steam: "+e.Message;Log("Open link: "+e.Message);}
    }
    static string LogPath=>Path.Combine(LocalState.Folder,"scan.log");
    static readonly object logGate155=new();
    internal static void Log(string message)
    {
        Event110.WriteLegacy(message);
        try { lock(logGate155){Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!); if(File.Exists(LogPath)&&new FileInfo(LogPath).Length>=4_000_000)File.Move(LogPath,LogPath+".old",true); File.AppendAllText(LogPath,$"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");} } catch(Exception e) { System.Diagnostics.Trace.TraceWarning("Scan log write: "+e.GetType().Name); }
    }
    void OpenLog()
    {
        Log("Журнал открыт");
        try { Process.Start(new ProcessStartInfo("notepad.exe",$"\"{LogPath}\""){UseShellExecute=true}); } catch(Exception e) { status.Text=e.Message; }
    }
    async Task Scan()
    {
        if(scanning!=null||auth!=null||libraryLoad!=null||extraBusy)return;
        string cc=country.Text.Trim().ToUpperInvariant();
        if(!System.Text.RegularExpressions.Regex.IsMatch(cc,"^[A-Z]{2}$")||!int.TryParse(limit.Text,out int count)||count<0){status.Text="Укажите двухбуквенный код страны и лимит 0 или больше.";return;}
        long min;try{min=MinFee();}catch(Exception e){status.Text=e.Message;return;}
        SaveSettings();SaveAdvanced();scanning=new();var ct=scanning.Token;UpdateControls();
        try
        {
            using var parser=new SteamParser{Log=Log};
            bool onlyDiscounts=discounts.IsChecked==true;
            do
            {
                SteamLimits121.ThrowIfBlocked("steamcommunity.com");
                SteamLimits121.ThrowIfBlocked("store.steampowered.com");
                string libraryWarning="";
                if(hideOwned.IsChecked==true)
                {
                    if(steamId==null||ownedApps==null)throw new InvalidDataException("Библиотека не загружена.");
                    if(!manualLibrary&&DateTimeOffset.Now-libraryUpdated>TimeSpan.FromMinutes(10))
                    {
                        status.Text="Обновление библиотеки Steam…";
                        try{
                            var refreshed=await SteamLibrary.LoadPublic(steamId,ct);
                            if(refreshed.Count<ownedApps.Count)throw new InvalidDataException("Steam вернул меньше игр, чем в сохранённой библиотеке; обновите список через авторизованный импорт.");
                            SetLibrary(refreshed,false);
                        }catch(SteamAccessException e)when(e.HttpStatus==403&&ownedApps!=null&&ownedApps.Count>0){
                            libraryWarning=$" Используется сохранённая библиотека от {libraryUpdated:g}: публичное обновление отклонено (HTTP 403).";
                            Log(libraryWarning);libraryStatus.Text=libraryWarning.Trim();
                        }
                    }
                }
                var excluded=hideOwned.IsChecked==true?ownedApps:null;
                status.Text=$"Получение каталога Steam — {cc}…"+libraryWarning;
                Log($"LIVE v{Stability130.Version154} start region={cc}, limit={count}, discounts={onlyDiscounts}, hideOwned={excluded!=null}");
                parser.ResetCounters();int checkedCount=0,skipped=0,errors=0;
                var signature=ScanKey(cc,count,min,onlyDiscounts,excluded)+"|blacklist="+string.Join(",",blocked09.Order());
                var completed=new HashSet<int>();
                if(resumeRequested){var cp=LocalState.Read<ScanCheckpoint>(Checkpoint09);if(cp==null||cp.Key!=signature||cp.Done)throw new InvalidDataException("Нет подходящего незавершённого сканирования. Проверьте регион, лимит, скидки, комиссию и библиотеку.");results.Clear();completed.UnionWith(cp.Completed);foreach(var row in cp.Rows)results.Add(row);checkedCount=completed.Count;skipped=checkedCount-results.Count;}
                else results.Clear();
                resumeRequested=false;
                void Checkpoint(bool done)=>LocalState.Write(Checkpoint09,new ScanCheckpoint(signature,completed.ToArray(),results.ToArray(),done));
                Checkpoint(false);
                Metrics(checkedCount,parser,count);var batch=new List<StoreGame>(10);
                async Task ProcessBatch()
                {
                    if(batch.Count==0)return;
                    status.Text=$"Steam Market: пакет {batch.Count} игр • проверено {checkedCount} • HTTP {parser.Requests}";
                    var data=await parser.GetQuotes(batch.Select(g=>g.AppId).ToArray(),batch[0].Currency,ct);
                    var newRows=new List<Result>();
                    foreach(var game in batch)
                    {
                        ct.ThrowIfCancellationRequested();checkedCount++;completed.Add(game.AppId);
                        var result=SteamParser.EvaluateQuote(game,cc,data[game.AppId],min);
                        if(result==null){skipped++;Log($"AppID {game.AppId}: меньше двух доступных типов карточек");continue;}
                        results.Add(result);newRows.Add(result);RecordHistory(result,data[game.AppId]);try{UpdateWatch09(result);}catch(Exception e){Log("Watch: "+e.Message);}
                        Log($"AppID {game.AppId}: {result.Name}, {result.GamePrice} {result.Currency}, profit={result.Profit}");
                    }
                    Checkpoint(false);Notify09(newRows);batch.Clear();Metrics(checkedCount,parser,count);
                    status.Text=$"Проверено: {checkedCount} • оценено: {results.Count} • прибыльных: {results.Count(r=>r.Profit>0)} • пропущено: {skipped} • из библиотеки: {parser.OwnedSkipped} • чёрный список: {parser.BlockedSkipped} • HTTP: {parser.Requests}";
                }
                // Flush the first page early for visible results; later requests remain batched.
                await foreach(var game in parser.FindGames(cc,count,onlyDiscounts,ct,excluded,blocked09,g=>Priority10(g,cc)))
                {
                    if(completed.Contains(game.AppId))continue;
                    if(batch.Count>0&&batch[0].Currency!=game.Currency)await ProcessBatch();
                    batch.Add(game);
                    if(batch.Count>=(checkedCount==0?1:parser.SuggestBatch(batch[0].Currency)))await ProcessBatch();
                }
                await ProcessBatch();
                status.Text=$"Каталог: {parser.Discovered}; без цены: {parser.NoPrice}; из библиотеки: {parser.OwnedSkipped} • чёрный список: {parser.BlockedSkipped}; проверено: {checkedCount}; оценено: {results.Count}; прибыльных: {results.Count(r=>r.Profit>0)}; пропущено: {skipped}; ошибок: {errors}; HTTP: {parser.Requests}, кэш: {parser.Cached}."+libraryWarning;
                Checkpoint(true);SaveSummary09(cc,checkedCount,parser.Requests);Log(status.Text);progress.IsIndeterminate=false;progress.Value=100;
                if(repeat.IsChecked!=true)break;
                
                status.Text+=" Следующая проверка через 60 минут."; await Task.Delay(TimeSpan.FromHours(1),ct);
            }while(repeat.IsChecked==true);
        }
        catch(OperationCanceledException){status.Text="Сканирование остановлено или истекло время ожидания.";}
        catch(Exception e){status.Text="Сканирование остановлено: "+e.Message;Log(status.Text);}
        finally{resumeRequested=false;scanning.Dispose();scanning=null;progress.IsIndeterminate=false;UpdateControls();}
    }
}

internal sealed class ProfitBrushConverter : IValueConverter {public object Convert(object value,Type targetType,object parameter,CultureInfo culture)=>Theme110.Get(value is decimal d?(d>0?"#91CF78":d<0?"#EAA2A0":"#E4EDF6"):"#E4EDF6");public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>throw new NotSupportedException();}


// Read-only link cells preserve the row's data context even after sorting/filtering.
internal sealed class ResultLinkColumn(bool market,Action<Result> open,bool basket=false,string? fixedText=null) : DataGridTextColumn
{
    protected override FrameworkElement GenerateElement(DataGridCell cell,object dataItem)
    {
        var label=new TextBlock{TextDecorations=System.Windows.TextDecorations.Underline,
            TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        if(fixedText!=null)label.Text=fixedText;else BindingOperations.SetBinding(label,TextBlock.TextProperty,Binding);
        if(market) BindingOperations.SetBinding(label,TextBlock.ForegroundProperty,
            new Binding(nameof(Result.Profit)){Converter=new ProfitBrushConverter()});
        else label.Foreground=Theme110.Get("#79B9E7");
        var button=new Button{Content=label,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,
            Padding=new Thickness(0),Margin=new Thickness(0),MinHeight=0,
            HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,
            Cursor=System.Windows.Input.Cursors.Hand,
            ToolTip=market?"Открыть обычные карточки этой игры на торговой площадке Steam":basket?"Добавить игру в корзину будущих покупок":"Открыть страницу игры в магазине Steam (регион строки)"};
        System.Windows.Automation.AutomationProperties.SetName(button,
            market?"Открыть карточки игры":basket?"Добавить игру в корзину":"Открыть игру в магазине");
        button.Click+=(_,_)=>{if(button.DataContext is Result r)open(r);};
        return button;
    }
}
