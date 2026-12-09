using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using System.Windows.Media.Imaging;
using QRCoder;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;

// No Steam cookies, tokens, passwords or QR codes are read or transferred.
// Only the badge list and remaining-drop text from the authenticated Steam page are used.
internal static class FarmBadges104
{
    internal static int? Remaining(string? text,bool explicitDropLabel=false)
    {
        if(string.IsNullOrWhiteSpace(text))return null;
        text=Regex.Replace(text,@"\s+"," ").Trim();
        var m=Regex.Match(text,@"\b(\d+)\s+card drops? remaining\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(m.Success&&int.TryParse(m.Groups[1].Value,out int n)&&n>=0)return n;
        if(Regex.IsMatch(text,@"\bno (?:more )?card drops? remaining\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return 0;
        m=Regex.Match(text,@"(?:осталось (?:выпадений карточек|выпадений):?\s*(\d+)|осталось (?:получить|выпасть)\s+(\d+)\s+карточ(?:ка|ки|ек)|(?:ещ[её]|осталось)\s+(\d+)\s+карточ(?:ка|ки|ек)\s+(?:может|могут|выпадет|выпадут|доступно)|(?:выпадет|выпадут)\s+(?:ещ[её]\s+)?(\d+)\s+карточ(?:ка|ки|ек))",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(m.Success&&int.TryParse(m.Groups.Cast<Group>().Skip(1).First(g=>g.Success).Value,out n))return n;
        if(explicitDropLabel){var ru=Regex.Match(text,@"осталось собрать\s+(\d+)\s+карточ(?:ка|ки|ек)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);if(ru.Success&&int.TryParse(ru.Groups[1].Value,out n))return n;}
        if(Regex.IsMatch(text,@"карточки (?:больше не выпадут|не выпадут больше)|больше не выпадет ни одной карточки|не осталось карточек для выпадения",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return 0;
        return null;
    }
    internal static string ListUrl(string profile,int page)=>"https://steamcommunity.com/profiles/"+profile+"/badges/?l=english&sort=c&p="+page.ToString(CultureInfo.InvariantCulture);
    internal static string CardUrl(string profile,int app)=>"https://steamcommunity.com/profiles/"+profile+"/gamecards/"+app.ToString(CultureInfo.InvariantCulture)+"/?l=english";
    internal static bool BadgePage(string? url,string type,int? app=null)
    {
        if(!SteamWebPages.Allowed(url)||!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.IdnHost!="steamcommunity.com")return false;
        var pattern=type=="list"?@"^/(?:profiles/\d+|id/[^/]+|my)/badges/?$":@"^/(?:profiles/\d+|id/[^/]+|my)/gamecards/"+app+@"/?$";
        return Regex.IsMatch(uri.AbsolutePath,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }
    // Same badge-row semantics as upstream, but restricted to the normal border and
    // explicit positive/zero drop messages. An unrecognised message is not zero.
    internal const string ListScript="""
    (() => {
      const rows = Array.from(document.querySelectorAll('.badge_row.is_link, .badge_row')).map(row => {
        let url, match;
        for (const link of row.querySelectorAll('a[href*="/gamecards/"]')) {
          try { const u=new URL(link.href,location.href); const m=u.pathname.match(/\/gamecards\/(\d+)\/?$/);
            if(u.protocol==='https:' && u.hostname==='steamcommunity.com' && m && u.searchParams.get('border')!=='1'){url=u;match=m;break;} } catch {}
        }
        if (!match) return null;
        const title = row.querySelector('.badge_title, .badge_title_row .badge_title');
        const first = title && Array.from(title.childNodes).find(n => n.nodeType===3 && n.textContent.trim());
        return {appId:Number(match[1]), name:(first?.textContent || title?.textContent || 'AppID '+match[1]).trim(),
          dropLabel:Array.from(row.querySelectorAll('.badge_title_stats_drops')).map(n=>n.textContent.trim()).join('\n'),
          drops:Array.from(row.querySelectorAll('.badge_title_stats_drops, .badge_title_stats .progress_info_bold, .badge_title_stats')).map(n=>n.textContent.trim()).join('\n')};
      }).filter(Boolean);
      let pages = 1;
      for (const a of document.querySelectorAll('a.pagelink, a.pagebtn, .pageLinks a, .profile_paging a, a[href*="p="]')) {
        try { const u=new URL(a.href,location.href); const p=Number(u.searchParams.get('p')); if(u.hostname==='steamcommunity.com' && /\/badges\/?$/.test(u.pathname) && Number.isInteger(p)&&p>pages)pages=p; } catch {}
      }
      return {steamId:String(window.g_steamID || ''), rows, pages,
        sheet:!!document.querySelector('.badges_sheet, .badge_row, .badges_empty, .badge_empty'),
        rawRows:document.querySelectorAll('.badge_row').length};
    })()
    """;
    internal const string CardScript="""
    (() => {
      const hours=document.querySelector('.badge_title_stats_playtime');
      const texts=[];
      for (const n of document.querySelectorAll('.badge_title_stats_drops, .badge_title_stats, .badge_progress_info .progress_info_bold')) texts.push(n.textContent);
      if(hours?.parentElement) texts.push(hours.parentElement.innerText);
      if(!texts.length)for(const n of document.querySelectorAll('.progress_info_bold'))texts.push(n.textContent);
      return {steamId:String(window.g_steamID || ''), dropLabel:Array.from(document.querySelectorAll('.badge_title_stats_drops')).map(n=>n.textContent.trim()).join('\n'), drops:texts.join('\n')};
    })()
    """;
}

internal sealed class FarmWindow104:Window
{
    readonly string profile;
    readonly Func<HashSet<int>> excluded;
    readonly Action<string> log;
    readonly Action<string> updateMain;
    readonly ObservableCollection<RemainingDrop> rows=new();
    readonly WebView2 web=new(){Width=1,Height=1,Visibility=Visibility.Hidden,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Focusable=false};
    readonly Func<bool> hoursActive;
    internal bool IsRunning=>operation!=null;
    internal string Summary140=>counters.Text;
    readonly TextBlock state=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6),Foreground=Theme110.Get("#9FB1C4")};
    readonly TextBlock counters=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(6)};
    readonly DataGrid table=new(){AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,SelectionMode=DataGridSelectionMode.Single};
    readonly Button load=new(){Content="Загрузить остатки"}, start=new(){Content="Начать фарм"}, stop=new(){Content="Остановить"}, next=new(){Content="Следующая игра"}, badges=new(){Content="Восстановить вход"}, retry=new(){Content="Проверить браузер"};
    readonly ComboBox order=new(){Width=170,ItemsSource=new[]{"Больше карточек","Меньше карточек","По названию"},SelectedIndex=0};
    readonly CheckBox selectedFirst=new(){Content="Начать с выбранной",IsChecked=true,Margin=new Thickness(5)};
    readonly TextBox customPresence152=new(){Width=260};
    readonly CheckBox usePresence152=new(){Content="Автостатус (как в накрутке часов)",Margin=new Thickness(5)};
    readonly Image statusQr152=new(){Width=185,Height=185,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed};
    DirectStatus112? directFarm152;
    void DrawQr152(string value){if(!Dispatcher.CheckAccess()){Dispatcher.InvokeAsync(()=>DrawQr152(value));return;}if(closing||operation==null||operation.IsCancellationRequested||string.IsNullOrEmpty(value)){statusQr152.Source=null;statusQr152.Visibility=Visibility.Collapsed;return;}using var gen=new QRCodeGenerator();using var data=gen.CreateQrCode(value,QRCodeGenerator.ECCLevel.M);using var qr=new PngByteQRCode(data);using var stream=new MemoryStream(qr.GetGraphic(6));var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();statusQr152.Source=bitmap;statusQr152.Visibility=Visibility.Visible;}
    CoreWebView2? core;
    CancellationTokenSource? operation;
    CancellationTokenSource? gameSkip;
    IdleSession104? session;
    bool closing,loadedQueue,initializing;
    string diagnostic="Операция ещё не запускалась.";
    DateTimeOffset pauseUntil;
    int collected;
    internal FarmWindow104(string profile,Func<HashSet<int>> excluded,Action<string> log,Action<string> updateMain,Action openLogin,Func<bool> hoursActive)
    {
        this.profile=profile;this.excluded=excluded;this.log=log;this.updateMain=updateMain;this.hoursActive=hoursActive;
        Title="Фарм карточек — Steam Ultimate Toolkit";Width=1180;Height=760;MinWidth=700;MinHeight=470;
        Background=Theme110.Get("#101B28");Foreground=Theme110.Get("#E4EDF6");
        var root=new DockPanel{Margin=new Thickness(12)};Content=root;
        var head=new StackPanel();DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
        head.Children.Add(new TextBlock{Text="ФАРМ КАРТОЧЕК · встроенный движок Idle Master",FontSize=21,FontWeight=FontWeights.SemiBold});
        head.Children.Add(new TextBlock{Text="SteamID: "+profile+" • Обычные карточки • Используется общая сессия входа в сканер. Аккаунт клиента Steam должен совпадать.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)});
        var bar=new WrapPanel();head.Children.Add(bar);foreach(var b in new[]{badges,load,start,stop,next,retry})bar.Children.Add(b);bar.Children.Add(order);bar.Children.Add(selectedFirst);
        var presenceBar=new WrapPanel();head.Children.Add(presenceBar);presenceBar.Children.Add(usePresence152);presenceBar.Children.Add(customPresence152);customPresence152.Text=LocalState.Read<string>(AccountData110.FileFor(profile,"farm-presence152"))??LocalState.Read<string>(AccountData110.FileFor(profile,"direct-status112"))??"";usePresence152.IsChecked=LocalState.Read<string>(AccountData110.FileFor(profile,"farm-presence-enabled152"))=="true";head.Children.Add(new TextBlock{Text="Один QR-вход SteamKit на сеанс фарма с автостатусом. Текст и AppID отправляются вместе при каждой смене игры. Steam сам определяет отображаемое название.",TextWrapping=TextWrapping.Wrap});
        var copy=new Button{Content="Копировать диагностику"};bar.Children.Add(copy);
        copy.Click+=(_,_)=>{try{Clipboard.SetText("Steam Ultimate Toolkit 1.8.1\n"+state.Text+"\n"+diagnostic);}catch(Exception ex){SetState("Не удалось скопировать диагностику: "+ex.Message);}};
        head.Children.Add(counters);head.Children.Add(state);head.Children.Add(statusQr152);
        var content=new Grid();root.Children.Add(content);
        table.Columns.Add(new DataGridTextColumn{Header="AppID",Binding=new System.Windows.Data.Binding(nameof(RemainingDrop.AppId)),Width=85});
        table.Columns.Add(new DataGridTextColumn{Header="Игра",Binding=new System.Windows.Data.Binding(nameof(RemainingDrop.Game)),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
        table.Columns.Add(new DataGridTextColumn{Header="Осталось",Binding=new System.Windows.Data.Binding(nameof(RemainingDrop.Drops)),Width=85});
        table.ItemsSource=rows;content.Children.Add(table);content.Children.Add(web);
        badges.Click+=(_,_)=>{if(operation==null){openLogin();loadedQueue=false;SetState("После проверки сессии нажмите «Загрузить остатки».");}};
        retry.Click+=async(_,_)=>{if(core==null)await Init();if(core!=null&&operation==null)await Run(false);};
        load.Click+=async(_,_)=>await Run(false);start.Click+=async(_,_)=>await StartFarm();stop.Click+=(_,_)=>Stop();next.Click+=(_,_)=>gameSkip?.Cancel();
        Loaded+=async(_,_)=>{await Init();if(core!=null&&!loadedQueue&&operation==null&&!closing)await Run(false);};Closing+=(_,e)=>{if(!closing){e.Cancel=true;Hide();}};
        Closed+=(_,_)=>{Stop();web.Dispose();};
        SetState("Значки загружаются в скрытом браузере. При необходимости нажмите «Восстановить вход».");Controls();
    }
    void SetState(string text){if(closing)return;state.Text=text;updateMain(text);counters.Text=$"Игр в очереди: {rows.Count}  •  Осталось карточек: {rows.Sum(r=>r.Drops)}  •  Получено по уменьшению остатка за запуск: {collected}";}
    void Controls(){bool busy=operation!=null;load.IsEnabled=!busy&&core!=null;start.IsEnabled=!busy&&core!=null;badges.IsEnabled=!busy&&core!=null;retry.IsEnabled=!busy&&!initializing;stop.IsEnabled=busy;next.IsEnabled=gameSkip!=null;order.IsEnabled=!busy;selectedFirst.IsEnabled=!busy;usePresence152.IsEnabled=customPresence152.IsEnabled=!busy;web.IsEnabled=!busy;}
    async Task Init()
    {
        if(core!=null||closing||initializing)return;initializing=true;Controls();
        try
        {
            var folder=SteamSession126.Folder(profile);
            var env=await SteamSession126.Environment152(folder);
            if(closing)return;await web.EnsureCoreWebView2Async(env);if(closing)return;
            core=web.CoreWebView2;core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;core.Settings.IsWebMessageEnabled=false;core.Settings.AreDevToolsEnabled=false;
            core.NavigationStarting+=(_,e)=>{if(!SteamWebPages.Allowed(e.Uri)){e.Cancel=true;SetState("Разрешены только HTTPS-страницы Steam.");}};
            core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(operation==null&&SteamWebPages.Allowed(e.Uri))core.Navigate(e.Uri);};
            SetState("Общая сессия Steam готова. Нажмите «Загрузить остатки». Восстановление входа требуется только при истечении сессии или несовпадении аккаунта.");
        }
        catch(Exception ex){SetState("Ошибка WebView2: "+ex.Message);log("Farm init: "+ex.GetType().Name);}
        finally{initializing=false;if(!closing)Controls();}
    }
    async Task Navigate(string url,string type,int? app,CancellationToken ct)
    {
        if(core==null)throw new InvalidOperationException("Браузер ещё не готов.");
        ct.ThrowIfCancellationRequested();
        if(pauseUntil>DateTimeOffset.Now)throw new IOException($"Steam ограничил запросы. Повторная проверка после {pauseUntil:g}.");
        if(SteamLimits121.BlockedUntil("steamcommunity.com") is DateTimeOffset blocked)throw new IOException($"Steam ограничил запросы сообщества до {blocked.ToLocalTime():g}.");
        var browser=core;
        var tcs=new TaskCompletionSource<(bool Success,int Http,string Error)>(TaskCreationOptions.RunContinuationsAsynchronously);
        ulong? navigationId=null;
        diagnostic=$"Этап: навигация Steam ({type}), AppID: {app?.ToString()??"—"}";
        // The dedicated WebView has no user navigation while the operation runs.
        // Capture its first navigation ID, not the exact URL string (Steam can canonicalize it).
        void Starting(object? _,CoreWebView2NavigationStartingEventArgs e){if(navigationId==null)navigationId=e.NavigationId;}
        void Completed(object? _,CoreWebView2NavigationCompletedEventArgs e){if(navigationId==e.NavigationId)tcs.TrySetResult((e.IsSuccess,e.HttpStatusCode,e.WebErrorStatus.ToString()));}
        browser.NavigationStarting+=Starting;browser.NavigationCompleted+=Completed;
        try{
            browser.Navigate(url);
            var result=await tcs.Task.WaitAsync(TimeSpan.FromSeconds(45),ct);
            diagnostic+=$"; HTTP {result.Http}; WebView2: {result.Error}";
            SteamLimits121.RecordBrowserResponse(url,result.Http);
            if(result.Http==429){pauseUntil=SteamLimits121.BlockedUntil("steamcommunity.com")??DateTimeOffset.Now.AddHours(1);throw SteamLimits121.Failure(new Uri(url),429);}
            if(result.Http==403)throw SteamLimits121.Failure(new Uri(url),403);
            if(result.Http>=400||!result.Success)throw new IOException($"Steam не загрузил страницу: HTTP {result.Http}, WebView2 {result.Error}.");
        }
        catch(TimeoutException){try{browser.Stop();}catch{}throw new TimeoutException("Steam не загрузил страницу за 45 секунд. Проверьте подключение и встроенный браузер.");}
        catch(OperationCanceledException){try{browser.Stop();}catch{}throw;}
        finally{browser.NavigationStarting-=Starting;browser.NavigationCompleted-=Completed;}
        if(!FarmBadges104.BadgePage(browser.Source,type,app))throw new InvalidOperationException("Steam перенаправил запрос. Нажмите «Восстановить вход» и повторите.");
    }
    async Task<JsonDocument> ReadDom(string script,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();if(core==null)throw new InvalidOperationException("Браузер не готов.");
        var browser=core;string source=browser.Source;
        await Browser111.RequireId(browser,profile,ct);
        var raw=await browser.ExecuteScriptAsync(script).WaitAsync(TimeSpan.FromSeconds(15),ct);
        var doc=JsonDocument.Parse(raw);
        if(browser.Source!=source||doc.RootElement.ValueKind!=JsonValueKind.Object)
        {doc.Dispose();diagnostic+="; страница изменилась";throw new InvalidOperationException("Страница значков изменилась. Повторите загрузку.");}
        diagnostic+="; аккаунт подтверждён";
        return doc;
    }
    async Task RefreshQueue(CancellationToken ct)
    {
        var found=new Dictionary<int,RemainingDrop>();int max=1,unknown=0,filtered=0,zero=0;var seenPages=new HashSet<string>();loadedQueue=false;rows.Clear();string? canonical=null;
        for(int page=1;page<=max;page++)
        {
            if(page>500)throw new InvalidOperationException("Слишком много страниц значков. Полный список не подтверждён.");
            SetState($"Загрузка значков: страница {page} / {max}…");
            var url=canonical==null?FarmBadges104.ListUrl(profile,page):canonical+"?l=english&sort=c&p="+page.ToString(CultureInfo.InvariantCulture);
            await Navigate(url,"list",null,ct);
            if(Uri.TryCreate(core?.Source,UriKind.Absolute,out var pageUri))canonical=pageUri.GetLeftPart(UriPartial.Path).TrimEnd('/')+"/";
            // Some Steam pages build the badge sheet after NavigationCompleted.
            for(int wait=0;wait<8;wait++){ct.ThrowIfCancellationRequested();using var probe=await Browser111.Read(core!,"!!document.querySelector('.badges_sheet,.badge_row,.badges_empty,.badge_empty')",ct);if(probe.RootElement.ValueKind==JsonValueKind.True)break;await Task.Delay(500,ct);}
            using var doc=await ReadDom(FarmBadges104.ListScript,ct);var r=doc.RootElement;
            if(!r.GetProperty("sheet").GetBoolean())throw new InvalidOperationException("Steam изменил страницу значков или скрыл список. Проверьте авторизацию через кнопку «Восстановить вход».");
            max=Math.Max(max,r.GetProperty("pages").GetInt32());
            diagnostic+=$"; страница {page}/{max}; строк значков {r.GetProperty("rawRows").GetInt32()}; распознано ссылок {r.GetProperty("rows").GetArrayLength()}";
            var entries=r.GetProperty("rows").EnumerateArray().ToArray();
            var signature=string.Join(",",entries.Select(x=>x.GetProperty("appId").ToString()));
            if(entries.Length>0&&!seenPages.Add(signature))throw new InvalidDataException("Steam повторил страницу значков. Очередь неполная; повторите загрузку позже.");
            var blocked=excluded();var allow=LocalState.Read<int[]>(AccountData110.FileFor(profile,"whitelist150"))??Array.Empty<int>();
            foreach(var item in entries)
            {
                if(!item.GetProperty("appId").TryGetInt32(out var id)||id<=0)continue;
                var n=FarmBadges104.Remaining(item.GetProperty("dropLabel").GetString(),true)??FarmBadges104.Remaining(item.GetProperty("drops").GetString());if(!n.HasValue){unknown++;continue;}if(n.Value==0){zero++;continue;}
                if(blocked.Contains(id)||!Rules150.AllowedGame(id,allow)){filtered++;continue;}
                found[id]=new RemainingDrop(id,item.GetProperty("name").GetString()??$"AppID {id}",n.Value);
            }
            rows.Clear();foreach(var row in found.Values.OrderByDescending(x=>x.Drops))rows.Add(row);
            SetState($"Страница {page}/{max}: игр {rows.Count}, без выпадений {zero}, исключено списками {filtered}, не распознано {unknown}.");
            if(page<max)await Task.Delay(1600,ct);
        }
        rows.Clear();foreach(var row in found.Values.OrderByDescending(x=>x.Drops))rows.Add(row);loadedQueue=true;
        SetState($"Очередь загружена: страниц {max}, без выпадений {zero}, исключено списками {filtered}, не распознано {unknown}. "+(rows.Count==0?"Положительные остатки не найдены. Проверьте белый/чёрный списки и значки Steam; при необходимости скопируйте диагностику.":"Можно начать фарм."));
        log($"Farm queue: pages={max}, games={rows.Count}, unknown={unknown}");
    }
    async Task<int> CheckDrops(int app,CancellationToken ct)
    {
        await Navigate(FarmBadges104.CardUrl(profile,app),"card",app,ct);using var doc=await ReadDom(FarmBadges104.CardScript,ct);
        return FarmBadges104.Remaining(doc.RootElement.GetProperty("dropLabel").GetString(),true)??FarmBadges104.Remaining(doc.RootElement.GetProperty("drops").GetString())??throw new InvalidOperationException($"Steam не подтвердил остаток карточек AppID {app}. Фарм остановлен, а игра не отмечена завершённой.");
    }
    async Task StartFarm()
    {
        if(operation!=null||closing)return;
        if(hoursActive()){diagnostic="Этап: проверка конфликта игровых сессий";SetState("Остановите сеанс часов и пользовательский статус перед запуском фарма.");return;}
        if(IdleWorker104.ActiveSteamId()!=profile){diagnostic="Этап: проверка локального клиента Steam";SetState("Запустите обычный клиент Steam и войдите в тот же SteamID.");return;}
        if(MessageBox.Show(this,"Idle Master имитирует запуск игры, используя Steamworks. Правила Steam ограничивают автоматизацию и имитацию игрового времени; возможны санкции. Используйте только при наличии соответствующего разрешения Valve. Не запускайте одновременно другие игры. Начать?","Фарм карточек",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
        if(usePresence152.IsChecked==true&&!DirectStatus112.ValidText(customPresence152.Text.Trim())){SetState("Введите текст статуса от 1 до 255 байт UTF-8 без управляющих символов.");return;}
        LocalState.Write(AccountData110.FileFor(profile,"farm-presence152"),customPresence152.Text.Trim());LocalState.Write(AccountData110.FileFor(profile,"farm-presence-enabled152"),usePresence152.IsChecked==true?"true":"false");
        await Run(true);
    }
    async Task Run(bool farm)
    {
        if(operation!=null||closing||core==null)return;
        var op=new CancellationTokenSource();operation=op;var ct=op.Token;Controls();
        try
        {
            if(!loadedQueue||!farm)await RefreshQueue(ct);
            if(!farm)return;
            collected=0;
            var pending=(order.SelectedIndex==1?rows.OrderBy(r=>r.Drops):order.SelectedIndex==2?rows.OrderBy(r=>r.Game,StringComparer.CurrentCultureIgnoreCase):rows.OrderByDescending(r=>r.Drops)).ToList();
            if(selectedFirst.IsChecked==true&&table.SelectedItem is RemainingDrop chosen&&pending.Remove(chosen))pending.Insert(0,chosen);
            foreach(var game in pending)
            {
                ct.ThrowIfCancellationRequested();if(excluded().Contains(game.AppId)||!Rules150.AllowedGame(game.AppId,LocalState.Read<int[]>(AccountData110.FileFor(profile,"whitelist150"))??Array.Empty<int>()))continue;
                var left=await CheckDrops(game.AppId,ct);UpdateRow(game,left);
                if(left==0)continue;
                using var skip=new CancellationTokenSource();gameSkip=skip;Controls();
                using var linked=CancellationTokenSource.CreateLinkedTokenSource(ct,skip.Token);var step=linked.Token;
                try
                {
                    diagnostic=$"Этап: запуск Steamworks; AppID {game.AppId}";
                    SetState("Запуск встроенного фарма: "+game.Game+"…");
                    using var worker=usePresence152.IsChecked==true?null:new IdleSession104(game.AppId,profile);session=worker;
                    if(worker!=null)await worker.WaitReady(step);
                    else{
                        if(directFarm152==null){var direct=new DirectStatus112(profile);directFarm152=direct;await direct.Connect(DrawQr152,SetState,ct);}
                        step.ThrowIfCancellationRequested();directFarm152!.Publish(customPresence152.Text.Trim(),game.AppId);
                    }
                    while(left>0)
                    {
                        var seconds=left==1?300:900;var until=Stopwatch.StartNew();
                        while(until.Elapsed.TotalSeconds<seconds)
                        {
                            step.ThrowIfCancellationRequested();if(worker!=null)worker.Check();else directFarm152!.Pump();var remain=TimeSpan.FromSeconds(Math.Max(0,seconds-until.Elapsed.TotalSeconds));
                            SetState($"Фарм: {game.Game} • осталось {left} • проверка через {remain:mm\\:ss}"+(worker==null?(directFarm152!.Confirmed?" • автостатус подтверждён":" • текст отправлен, отображение не подтверждено"):""));await Task.Delay(worker==null?250:1000,step);
                        }
                        if(worker!=null)worker.Check();else directFarm152!.Pump();var newLeft=await CheckDrops(game.AppId,step);collected+=Math.Max(0,left-newLeft);left=newLeft;UpdateRow(game,left);
                        log($"Farm: AppID {game.AppId}, remaining={left}");
                    }
                }
                catch(OperationCanceledException) when(skip.IsCancellationRequested&&!ct.IsCancellationRequested){SetState("Игра пропущена: "+game.Game);}
                finally{if(directFarm152?.Ready==true)try{directFarm152.ClearActivity152();}catch{}session=null;gameSkip=null;if(!closing)Controls();}
                await Task.Delay(2000,ct);
            }
            SetState(rows.Count==0?"Фарм завершён. Положительных остатков в загруженной очереди нет.":"Проход завершён. Пропущенные игры остались в очереди; обновите список перед новым проходом.");
        }
        catch(OperationCanceledException){if(!closing)SetState("Фарм остановлен. Остатки сохранены в текущем окне.");}
        catch(Exception ex){loadedQueue=false;if(!closing)SetState("Фарм остановлен: "+ex.Message);log("Farm: "+diagnostic+"; "+ex.GetType().Name+": "+ex.Message);}
        finally{session?.Dispose();session=null;directFarm152?.Dispose();directFarm152=null;gameSkip=null;operation=null;op.Dispose();DrawQr152("");if(!closing)Controls();}
    }
    void UpdateRow(RemainingDrop g,int left){var row=rows.FirstOrDefault(x=>x.AppId==g.AppId);if(row!=null){int at=rows.IndexOf(row);if(left==0)rows.RemoveAt(at);else rows[at]=g with{Drops=left};}else if(left>0)rows.Add(g with{Drops=left});if(left>0)table.SelectedItem=rows.FirstOrDefault(x=>x.AppId==g.AppId);}
    internal void Stop(){operation?.Cancel();session?.Dispose();session=null;directFarm152?.Dispose();directFarm152=null;}
    internal void Exit(){if(closing)return;closing=true;Stop();Close();}
}

public sealed partial class MainWindow
{
    FarmWindow104? farm104;
    TextBlock? farmStatus104;
    void AddFarm104(StackPanel main)
    {
        var panel=new StackPanel();var expander=new Expander{Header=new TextBlock{Text="ФАРМ КАРТОЧЕК",FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=Brush("#9FB1C4")},Foreground=Brush("#E4EDF6"),IsExpanded=false,Content=panel};main.Children.Add(PanelBox(expander));
        var buttons=new WrapPanel();panel.Children.Add(buttons);
        farmStatus104=new TextBlock{Text="Встроенный модуль использует общую авторизацию Steam.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4),Foreground=Brush("#9FB1C4")};panel.Children.Add(farmStatus104);
        buttons.Children.Add(Button("Панель фарма / очередь",OpenFarm104));
        buttons.Children.Add(Button("Остановить фарм",()=>farm104?.Stop()));
        buttons.Children.Add(Button("Значки Steam",()=>OpenSteamInside(SteamWebPages.Badges)));
        buttons.Children.Add(Button("Инвентарь Steam (753)",()=>OpenSteamInside(SteamWebPages.Inventory753)));
        panel.Children.Add(new TextBlock{Text="Idle Master: встроенный движок, один рабочий процесс нашего приложения на игру, без отдельного окна Idle Master. Работает при сворачивании в трей; полный выход и смена аккаунта останавливают его.",Foreground=Brush("#9FB1C4"),FontSize=11,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)});
        Closing+=(_,_)=>{if(exitRequested)CloseFarm104();};
        Application.Current.SessionEnding+=(_,_)=>CloseFarm104();
    }
    void OpenFarm104()
    {
        if(!IdleWorker104.IsSteamId(steamId)){status.Text="Сначала войдите через Steam в основном окне.";return;}
        if(farm104==null)farm104=new FarmWindow104(steamId!,()=>new HashSet<int>(blocked09),Log,s=>{if(farmStatus104!=null)farmStatus104.Text=s;},()=>{_ = SignIn(true);},()=>hoursOperation105!=null||customBusy111||directStatusOp112!=null){Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        farm104.Show();if(farm104.WindowState==WindowState.Minimized)farm104.WindowState=WindowState.Normal;farm104.Activate();
    }
    void CloseFarm104(){farm104?.Exit();farm104=null;if(farmStatus104!=null)farmStatus104.Text="Фарм остановлен.";}
}
