using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;
internal static class Stability130
{
    internal static string Version154=>typeof(Stability130).Assembly.GetName().Version?.ToString(3)??"unknown";
    internal static string Folder=>Path.Combine(LocalState.Folder,"diagnostics");
    static readonly object gate=new();
    internal static void Install()
    {
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{if(e.ExceptionObject is Exception ex)Report(ex,"Unhandled");};
        TaskScheduler.UnobservedTaskException+=(_,e)=>{Report(e.Exception,"Task");e.SetObserved();};
    }
    // No exception messages, request bodies, URLs, cookies, or process dumps are captured.
    internal static void Report(Exception e,string source)
    {
        try{lock(gate){Directory.CreateDirectory(Folder);var file=Path.Combine(Folder,$"crash-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.json");
            var frames=new StackTrace(e,false).GetFrames()?.Take(40).Select(f=>f.GetMethod()?.DeclaringType?.FullName+"."+f.GetMethod()?.Name).ToArray()??Array.Empty<string>();
            File.WriteAllText(file,JsonSerializer.Serialize(new{Version=Version154,At=DateTimeOffset.UtcNow,Source=source,Type=e.GetType().FullName,e.HResult,Frames=frames}));
            foreach(var old in Directory.EnumerateFiles(Folder,"crash-*.json").OrderByDescending(File.GetLastWriteTimeUtc).Skip(50))File.Delete(old);
        }}catch{}
    }
    internal static void Sample(bool visible)
    {
        try{lock(gate){Directory.CreateDirectory(Folder);using var proc=Process.GetCurrentProcess();proc.Refresh();var path=Path.Combine(Folder,"memory.csv");if(File.Exists(path)&&new FileInfo(path).Length>2_000_000)File.Move(path,path+".old",true);if(!File.Exists(path))File.WriteAllText(path,"utc,visible,working_set_bytes,private_bytes,managed_bytes,threads,handles\n");File.AppendAllText(path,$"{DateTimeOffset.UtcNow:O},{visible},{proc.WorkingSet64},{proc.PrivateMemorySize64},{GC.GetTotalMemory(false)},{proc.Threads.Count},{proc.HandleCount}\n");}}catch{}
    }
    internal static void Tests()
    {
        foreach(var file in new[]{"extensions-v121.json","steam-cooldown121.json","library-name-cache130.json","profiles-v09/76561198000000000/direct-status112.json"})if(!ReleaseBackup.Allowed(file))throw new Exception("Backup allowlist: "+file);
        foreach(var file in new[]{"../settings.json","session-mappings126/76561198000000000.txt","profiles-v09/76561198000000000/token.json","cookies.json","profiles-v09/guest/keys.json"})if(ReleaseBackup.Allowed(file))throw new Exception("Unsafe backup path: "+file);
        var now=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);
        if(SteamLimits121.Cooldown(null,null,now)!=TimeSpan.FromHours(1)||SteamLimits121.Cooldown(TimeSpan.FromSeconds(30),null,now)!=TimeSpan.FromSeconds(30)||SteamLimits121.Cooldown(null,now.AddHours(3),now)!=TimeSpan.FromHours(3))throw new Exception("Retry-After policy");
        if(SteamLimits121.IsRateLimit(403)||!SteamLimits121.IsRateLimit(429)||SteamLimits121.IsRateLimit(503))throw new Exception("HTTP access/limit distinction");
        if(SteamLimits121.Service(new Uri("https://steamcommunity.com/market/actions?q=test"))!="market"||SteamLimits121.Service(new Uri("https://steamcommunity.com/my/"))!="steamcommunity.com")throw new Exception("Health service scope");
        if(SteamLimits121.Endpoint(new Uri("https://steamcommunity.com/profiles/76561198000000000/games/?secret=x")).Contains("765611"))throw new Exception("Diagnostic redaction");
        if(SteamLimits121.Cooldown(null,now.AddSeconds(120),now)!=TimeSpan.FromSeconds(120))throw new Exception("Retry-After date");
        var data=Enumerable.Range(1,30000).ToArray();var restored=SteamLibrary.ParseStoreExport(JsonSerializer.Serialize(new{rgOwnedApps=data.Concat(data.Take(500))}));if(!restored.SetEquals(data))throw new Exception("30k library import/dedupe");
    }
}
public sealed partial class MainWindow
{
    readonly CancellationTokenSource stabilityClose130=new();
    DispatcherTimer? memoryTimer130;
    bool triedSession130;
    Task? restoreTask400;
    internal Task EnsureStartupSession400()=>restoreTask400??=RestoreStartupSession400();
    async Task RestoreStartupSession400(){if(triedSession130||sessionHost152==null)return;triedSession130=true;try{await RestoreSession130(sessionHost152);}catch(OperationCanceledException){}catch(Exception e){Stability130.Report(e,"SessionRestore");}}
    internal string RestoreResult400 {get;private set;}="Не запускалось";
    void InitStability130(Panel host)
    {
        memoryTimer130=new DispatcherTimer{Interval=Store3111.DiagnosticInterval(IsVisible)};
        IsVisibleChanged+=(_,_)=>{if(memoryTimer130!=null)memoryTimer130.Interval=Store3111.DiagnosticInterval(IsVisible);};
        memoryTimer130.Tick+=(_,_)=>Stability130.Sample(IsVisible);memoryTimer130.Start();
        Stability130.Sample(IsVisible);
        InitAutoUpdate404();
        Loaded+=async(_,_)=>await EnsureStartupSession400();
        Closed+=(_,_)=>{memoryTimer130?.Stop();stabilityClose130.Cancel();Stability130.Sample(false);};
    }
    async Task RestoreSession130(Panel host)
    {
        var expected=LocalState.Read<string>("last-session130.json");
        if(!File.Exists(Path.Combine(LocalState.Folder,"last-session130.json"))&&AccountData110.Accounts() is {Length:1} known)expected=known[0];
        if(!SteamIdentity142.Valid(expected)||!AccountData110.Accounts().Contains(expected!,StringComparer.Ordinal)){RestoreResult400="Нет выбранного сохранённого профиля";return;}if(steamId!=null||auth!=null||scanning!=null||libraryLoad!=null){RestoreResult400="Другая операция или активный профиль";return;}
        using var linked=CancellationTokenSource.CreateLinkedTokenSource(stabilityClose130.Token);linked.CancelAfter(TimeSpan.FromSeconds(150));auth=linked;UpdateControls();
        var web=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false,Focusable=false};host.Children.Add(web);
        try{using var lease=SessionCoordinator160.Enter();identity.Text="Проверка сохранённой сессии Steam…";var core=await Browser111.Init(web,expected!).WaitAsync(linked.Token);
            bool community=await Browser111.VerifySession143(core,expected!,SteamWebPages.Market,"steamcommunity.com","/market",linked.Token);
            bool store=await Browser111.VerifySession143(core,expected!,"https://store.steampowered.com/account/","store.steampowered.com","/account",linked.Token);
            RestoreResult400=$"Сообщество: {(community?"подтверждено":"не подтверждено")}; магазин: {(store?"подтверждено":"не подтверждено")}";
            if(!community&&!store)throw new SteamIdentityUnavailable142Exception("Сохранённая сессия не подтверждена. Войдите через общую кнопку Steam.");
            linked.Token.ThrowIfCancellationRequested();
            LocalState.Write("last-session130.json",expected);SharedSession290.Record(new SharedLogin143(expected!,community,store));steamId=expected;RememberAccount09();identity.Text="SteamID: "+steamId+(community&&store?" • сессия восстановлена":" • частичная веб-сессия");identity.ToolTip="Сообщество: "+(community?"подтверждено":"не подтверждено")+"; магазин: "+(store?"подтверждено":"не подтверждено");var saved=LocalState.Read<int[]>("library-"+steamId+".json");if(saved is {Length:>0})SetLibrary(saved.ToHashSet(),true);
        }catch(Exception e){RestoreResult400+="; "+e.GetType().Name;SharedSession290.Clear(expected);steamId=null;Event110.Account="guest";ClearLibrary();LoadProfile09();identity.Text="Сессия Steam не восстановлена — войдите через Steam.";if(e is not OperationCanceledException)Stability130.Report(e,"SessionRestore");}
        finally{host.Children.Remove(web);web.Dispose();auth=null;UpdateControls();}
        if(steamId!=null&&!stabilityClose130.IsCancellationRequested){if(GlobalAudit400.StartupRun==null)await RefreshLibrary();hoursLibraryChanged111?.Invoke();}
    }
    void Diagnostics130()
    {
        var p=DetailPanel();p.Children.Add(Text120($"v{Stability130.Version154} • Только текущий процесс (без Steam и WebView2). CPU нормализован по логическим процессорам, RAM-снимки: раз в минуту при видимом окне, раз в 5 минут в трее."));
        var live=Text120("");p.Children.Add(live);var meter=new ProcessMeter200();var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        void Sample(){try{live.Text=ProcessMeter200.Format(meter.Read());}catch{live.Text="Показатели недоступны.";}}
        timer.Tick+=(_,_)=>Sample();Sample();
        p.Children.Add(Button("Открыть папку диагностики",()=>{Directory.CreateDirectory(Stability130.Folder);Process.Start(new ProcessStartInfo(Stability130.Folder){UseShellExecute=true});}));
        p.Children.Add(Button("Записать снимок памяти",()=>Stability130.Sample(IsVisible)));
        var w=DetailWindow("Диагностика",p,740,380);w.Closed+=(_,_)=>timer.Stop();timer.Start();w.ShowDialog();
    }
}
