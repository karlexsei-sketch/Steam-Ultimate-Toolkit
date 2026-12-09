using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;
internal enum HealthState122 { Unknown, Available, Slow, ServerError, Limited, Forbidden, Unreachable }
internal static class Health122
{
    internal const string StatusSite="https://steamstat.us/";
    internal static readonly (string Name,string Url,bool Api)[] Targets={
        ("Магазин", "https://store.steampowered.com/", false),
        ("Сообщество", "https://steamcommunity.com/", false),
        ("Торговая площадка", "https://steamcommunity.com/market/", false),
        ("Web API", "https://api.steampowered.com/ISteamWebAPIUtil/GetServerInfo/v1/", true)
    };
    internal static HealthState122 Classify(int code,long elapsedMs,bool payloadValid=true)=>code switch {
        429 => HealthState122.Limited,
        403 => HealthState122.Forbidden,
        >=500 and <=599 => HealthState122.ServerError,
        >=200 and <=299 when payloadValid => HealthState122.Available,
        _ => HealthState122.Unknown
    };
    internal static bool SiteAllowed(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.IdnHost.Equals("steamstat.us",StringComparison.OrdinalIgnoreCase);
    internal static (string Text,string Color) Display(HealthState122 state)=>state switch {
        HealthState122.Available=>("Доступен","#91CF78"),
        HealthState122.Slow=>("Медленно","#E6B777"),
        HealthState122.ServerError=>("Ошибка сервера","#EAA2A0"),
        HealthState122.Limited=>("Пауза","#E6B777"),
        HealthState122.Forbidden=>("Отказ 403","#E6B777"),
        HealthState122.Unreachable=>("Нет связи","#EAA2A0"),
        _=>("Неизвестно","#9FB1C4")
    };
}
public sealed partial class MainWindow
{
    readonly CancellationTokenSource healthClose122=new();
    readonly TextBlock healthTime122=new(){Text="Ожидание проверки",FontSize=11,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
    readonly List<TextBlock> healthLabels122=new();
    Button? healthRefresh122;
    DispatcherTimer? healthTimer122;
    DispatcherTimer? cooldownTimer157;
    readonly TextBlock cooldownText157=new(){TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold,Margin=new Thickness(4)};
    Border? cooldownPanel157;
    readonly StackPanel headerStatus390=new();
    void DrawCooldown157()
    {
        if(cooldownPanel157==null||!IsVisible)return;
        var now=DateTimeOffset.UtcNow;
        var limits=SteamLimits121.ActiveLimits(now);
        var lines=new List<string>();var details=new List<string>();
        string ServiceName(string host)=>host switch{"steamcommunity.com"=>"Сообщество / торговая площадка","store.steampowered.com"=>"Магазин","api.steampowered.com"=>"Web API","market"=>"Торговая площадка",_=>host};
        foreach(var (host,until) in limits){lines.Add(ServiceName(host)+(SteamLimits121.PauseCode(host) is int code?" HTTP "+code:"")+": "+Cooldown157.Remaining(until,now));details.Add(SteamLimits121.BlockMessage(host,until));}
        if(pause120>now){lines.Add("Мониторинг цен: "+Cooldown157.Remaining(pause120,now));details.Add("Локальная пауза мониторинга после ошибки до "+pause120.ToLocalTime().ToString("g"));}
        foreach(var (service,observation) in SteamLimits121.RecentDenials(now)){
            var host=service=="market"?"steamcommunity.com":service;
            if(limits.Any(x=>x.Host==host))continue;
            lines.Add(ServiceName(service)+": HTTP 403, срок неизвестен");details.Add(ServiceName(service)+": последний отказ в доступе "+observation.At.ToLocalTime().ToString("g")+". Steam не сообщил время снятия ограничения.");
        }
        foreach(var host in new[]{"steamcommunity.com","store.steampowered.com","api.steampowered.com"})if(!limits.Any(x=>x.Host==host)&&SteamLimits121.Elevated390(host,now)){
            lines.Add(ServiceName(host)+": повышенный риск HTTP 429 — запросы замедлены");
            details.Add("Оценка по частоте собственных HTTP-запросов приложения, не известный лимит Steam. WebView2 и SteamKit2 не входят в этот счётчик.");
        }
        cooldownPanel157.Visibility=lines.Count==0?Visibility.Collapsed:Visibility.Visible;
        var text=lines.Count==0?"":"Ограничения Steam • "+string.Join("   |   ",lines);
        if(cooldownText157.Text!=text)cooldownText157.Text=text;
        var tip=string.Join("\n",details)+"\nОтсчёт локальной паузы; доступность после её окончания подтверждается только следующим ответом Steam.";
        if(!Equals(cooldownText157.ToolTip,tip))cooldownText157.ToolTip=tip;
    }
    bool healthBusy122;
    DateTimeOffset healthNext122, healthManual122;
    DateTimeOffset? healthLast122;
    bool healthDisposed122;
    Window? healthSite122;
    void AddHealth122(DockPanel root)
    {
        var line=new WrapPanel();
        line.Children.Add(new TextBlock{Text="STEAM • доступность с этого ПК",FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,10,0)});
        foreach(var target in Health122.Targets){var label=new TextBlock{Text=target.Name+": …",Foreground=Brush("#9FB1C4"),Margin=new Thickness(6,0,12,0),VerticalAlignment=VerticalAlignment.Center};healthLabels122.Add(label);line.Children.Add(label);}
        line.Children.Add(healthTime122);
        healthRefresh122=ButtonAsync155("Обновить",async()=>await RefreshHealth122());line.Children.Add(healthRefresh122);
        line.Children.Add(Button("steamstat.us ↗",OpenHealthSite122));
        line.Children.Add(Button("Диагностика соединений",SteamDiagnosticsWindow160));
        var panel=PanelBox(line);panel.Padding=new Thickness(8,3,8,3);DockPanel.SetDock(panel,Dock.Top);root.Children.Add(panel);
        cooldownText157.Foreground=Brush("#E6B777");cooldownPanel157=PanelBox(cooldownText157);cooldownPanel157.Padding=new Thickness(8,3,8,3);headerStatus390.Children.Add(cooldownPanel157);
        cooldownTimer157=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};cooldownTimer157.Tick+=(_,_)=>DrawCooldown157();DrawCooldown157();
        void SyncCooldownVisibility(){if(healthDisposed122||!IsLoaded||!IsVisible){cooldownTimer157.Stop();return;}DrawCooldown157();cooldownTimer157.Start();}
        Loaded+=(_,_)=>SyncCooldownVisibility();
        IsVisibleChanged+=(_,_)=>SyncCooldownVisibility();
        Closed+=(_,_)=>cooldownTimer157.Stop();
        healthTimer122=new DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
        healthTimer122.Tick+=async(_,_)=>{
            var now=DateTimeOffset.UtcNow;
            if(healthDisposed122)return;
            RefreshCommunityHealth156();
            healthRefresh122!.IsEnabled=!healthBusy122&&now>=healthManual122;
            if(!healthBusy122&&healthLast122.HasValue&&now-healthLast122.Value>TimeSpan.FromMinutes(7)){healthTime122.Text="Данные устарели";for(int i=0;i<healthLabels122.Count;i++){if(i==1||i==2)continue;healthLabels122[i].Text=Health122.Targets[i].Name+": —";healthLabels122[i].Foreground=Brush("#9FB1C4");}}
            if(!healthBusy122&&now>=healthNext122)await RefreshHealth122();
        };
        Loaded+=async(_,_)=>{if(!Audit301.Active&&!healthTimer122.IsEnabled&&!healthDisposed122){healthTimer122.Start();await RefreshHealth122();}};
        Closed+=(_,_)=>{healthDisposed122=true;healthTimer122.Stop();healthClose122.Cancel();};
    }
    void RefreshCommunityHealth156()
    {
        if(healthLabels122.Count<3)return;
        var now=DateTimeOffset.UtcNow;
        for(int i=1;i<=2;i++){
            var observation=SteamLimits121.LastObservation(i==1?"steamcommunity.com":"market");
            string text,detail,color;
            if(SteamLimits121.BlockedUntil("steamcommunity.com") is DateTimeOffset until){text="Пауза до "+until.ToLocalTime().ToString("HH:mm");detail=SteamLimits121.BlockMessage("steamcommunity.com",until);color="#E6B777";}
            else if(observation==null||now-observation.At>TimeSpan.FromMinutes(7)){text="Нет свежих данных";detail="Отдельные проверки отключены. Статус обновляется после фактического запроса этого сервиса.";color="#9FB1C4";}
            else {var display=Health122.Display(Health122.Classify(observation.Code,0));text=observation.Code==429?"Пауза завершена":display.Text;color=observation.Code==429?"#9FB1C4":display.Color;detail=$"Последний ответ: HTTP {observation.Code}; {observation.Source}; {observation.Endpoint}; {observation.At.ToLocalTime():g}. Не глобальный статус Steam.";}
            var label=healthLabels122[i];label.Text=Health122.Targets[i].Name+": "+text;label.Foreground=Brush(color);label.ToolTip=new ToolTip{Content=new TextBlock{Text=detail,TextWrapping=TextWrapping.Wrap,MaxWidth=520}};
        }
    }
    async Task RefreshHealth122()
    {
        if(healthBusy122||healthClose122.IsCancellationRequested||DateTimeOffset.UtcNow<healthManual122)return;
        healthManual122=DateTimeOffset.UtcNow.AddMinutes(1);healthBusy122=true;healthRefresh122!.IsEnabled=false;healthTime122.Text="Проверка…";
        var ct=healthClose122.Token;
        try{
            using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(12)};
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SteamCardProfitScanner/"+Stability130.Version154);
            RefreshCommunityHealth156();
            for(int i=0;i<Health122.Targets.Length;i++){
                if(i==1||i==2)continue; // passive status; no anonymous market/community traffic
                ct.ThrowIfCancellationRequested();var t=Health122.Targets[i];var state=HealthState122.Unknown;string detail="";
                try{
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(18));
                    using var req=new HttpRequestMessage(HttpMethod.Get,t.Url);
                    var sw=Stopwatch.StartNew();using var response=await SteamLimits121.Send(http,req,timeout.Token,t.Api?HttpCompletionOption.ResponseContentRead:HttpCompletionOption.ResponseHeadersRead);sw.Stop();
                    var code=(int)response.StatusCode;bool valid=true;
                    if(t.Api&&response.IsSuccessStatusCode){try{using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));valid=json.RootElement.ValueKind==JsonValueKind.Object&&(json.RootElement.TryGetProperty("servertime",out _)||json.RootElement.TryGetProperty("response",out var payload)&&payload.ValueKind==JsonValueKind.Object&&payload.TryGetProperty("servertime",out _));}catch(JsonException){valid=false;}}
                    state=Health122.Classify(code,sw.ElapsedMilliseconds,valid);detail=$"HTTP {code}; {sw.ElapsedMilliseconds} мс (с учётом очереди)"+(valid?"":"; неожиданный ответ API");
                }catch(SteamAccessException ex){state=ex.HttpStatus==503?HealthState122.ServerError:ex.HttpStatus==403?HealthState122.Forbidden:HealthState122.Limited;detail=ex.Message;}
                catch(OperationCanceledException)when(!ct.IsCancellationRequested){state=HealthState122.Unreachable;detail="Истекло время ожидания (включая очередь запросов).";}
                catch(HttpRequestException ex){state=HealthState122.Unreachable;detail=ex.Message;}
                catch(Exception ex)when(ex is not OperationCanceledException){state=HealthState122.Unknown;detail=ex.Message;}
                ct.ThrowIfCancellationRequested();var display=Health122.Display(state);var label=healthLabels122[i];label.Text=t.Name+": "+display.Text;label.Foreground=Brush(display.Color);label.ToolTip=new ToolTip{Content=new TextBlock{Text=$"{t.Url}\n{detail}\n{DateTimeOffset.Now:g}\nПроверка с этого ПК, не глобальный статус Steam.",TextWrapping=TextWrapping.Wrap,MaxWidth=500}};
            }
            healthLast122=DateTimeOffset.UtcNow;healthTime122.Text=$"Проверено {DateTimeOffset.Now:HH:mm:ss}";
        }catch(OperationCanceledException)when(ct.IsCancellationRequested){}
        finally{healthNext122=DateTimeOffset.UtcNow.AddMinutes(5);healthBusy122=false;if(!ct.IsCancellationRequested)healthTime122.ToolTip=new ToolTip{Content=new TextBlock{Text="Магазин и API: каждые 5 минут. Сообщество и рынок: только по фактическим запросам; отдельные фоновые проверки отключены.",TextWrapping=TextWrapping.Wrap,MaxWidth=500}};}
    }
    void OpenHealthSite122()
    {
        if(healthSite122!=null){healthSite122.Activate();return;}
        var browser=new WebView2();var note=new TextBlock{Text="steamstat.us • независимый мониторинг • обновляется самим сайтом",Margin=new Thickness(8),TextWrapping=TextWrapping.Wrap};
        var host=new DockPanel();DockPanel.SetDock(note,Dock.Top);host.Children.Add(note);host.Children.Add(browser);
        var w=new Window{Title="Steam Status — steamstat.us",Owner=this,Width=1040,Height=760,MinWidth=600,MinHeight=400,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=host,Background=Brush("#101B28"),Foreground=Brush("#E4EDF6")};healthSite122=w;bool closed=false;
        w.Closed+=(_,_)=>{closed=true;healthSite122=null;browser.Dispose();};
        w.Loaded+=async(_,_)=>{
            try{
                // Separate browser profile: never expose the Steam account session to this site.
                var dir=Path.Combine(Audit301.PathFor("SteamCardProfitScanner-WebView2"),"status-public122");
                var env=await CoreWebView2Environment.CreateAsync(userDataFolder:dir);if(closed)return;await browser.EnsureCoreWebView2Async(env);if(closed)return;var core=browser.CoreWebView2;
                core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;core.Settings.IsWebMessageEnabled=false;core.Settings.AreDevToolsEnabled=false;core.Settings.AreHostObjectsAllowed=false;
                core.NavigationStarting+=(_,e)=>{if(!Health122.SiteAllowed(e.Uri))e.Cancel=true;};core.NewWindowRequested+=(_,e)=>e.Handled=true;
                core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;core.DownloadStarting+=(_,e)=>e.Cancel=true;
                core.NavigationCompleted+=(_,e)=>{note.Text=e.IsSuccess?"steamstat.us • независимый мониторинг • обновляется самим сайтом":"Не удалось загрузить steamstat.us: "+e.WebErrorStatus;};
                core.Navigate(Health122.StatusSite);
            }catch(Exception ex){if(!closed)note.Text="Не удалось открыть steamstat.us. Проверьте WebView2 Runtime. "+ex.Message;}
        };w.Show();
    }
}
