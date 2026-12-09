using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;
internal record OwnedGame111(int AppId,string Name)
{
    public string Label=>string.IsNullOrWhiteSpace(Name)?$"AppID {AppId}":$"{Name} ({AppId})";
}
internal static class Library111
{
    internal static OwnedGame111[] Parse(string raw,string profile)
    {
        var ids=SteamLibrary.ParsePublicXml(raw,profile);
        using var reader=XmlReader.Create(new StringReader(raw),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
        var games=XDocument.Load(reader).Root!.Element("games")!;
        return games.Elements("game").Select(g=>new OwnedGame111(int.Parse(g.Element("appID")!.Value,CultureInfo.InvariantCulture),g.Element("name")?.Value.Trim()??"")).Where(g=>ids.Contains(g.AppId)).GroupBy(g=>g.AppId).Select(g=>g.OrderBy(x=>string.IsNullOrWhiteSpace(x.Name)).First()).ToArray();
    }
    internal static HttpClient Http()=>new(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(20)};
    internal static string FileFor(string id)=>AccountData110.FileFor(id,"library-names111");
    internal static string GameUrl(string id)=>$"https://steamcommunity.com/profiles/{id}/games/?tab=all&xml=1";
    internal static async Task<OwnedGame111[]> Public(string profile,CancellationToken ct)
    {
        using var http=Http();http.DefaultRequestHeaders.UserAgent.ParseAdd("SteamCardProfitScanner/"+Stability130.Version154);
        var raw=await LibraryHttp145.Text(http,GameUrl(profile),ct);var games=Parse(raw,profile);LibraryData400.CaptureHours(profile,raw);return games;
    }
    internal sealed class NameThrottle(TimeSpan delay):IOException("Steam временно ограничил запросы названий.") { internal TimeSpan Delay {get;}=delay; }
    internal static async Task<string?> Name(HttpClient http,int app,CancellationToken ct)
    {
        using var r=await LibraryHttp145.Get(http,$"https://store.steampowered.com/api/appdetails?appids={app}&filters=basic&l=english",ct);
        if((int)r.StatusCode==429){var now=DateTimeOffset.UtcNow;var retry=r.Headers.RetryAfter;var delay=SteamLimits121.BlockedUntil("store.steampowered.com") is DateTimeOffset until?until-now:SteamLimits121.Cooldown(retry?.Delta,retry?.Date,now);throw new NameThrottle(delay>TimeSpan.Zero?delay:TimeSpan.Zero);}
        if((int)r.StatusCode>=500)throw new HttpRequestException("Steam HTTP "+(int)r.StatusCode);
        if((int)r.StatusCode is 401 or 403)throw new InvalidOperationException("Steam запретил запросы названий (HTTP "+(int)r.StatusCode+"). Остановлено.");
        if((int)r.StatusCode is 404 or 410)return null;
        if(!r.IsSuccessStatusCode)throw new HttpRequestException("Steam HTTP "+(int)r.StatusCode);
        using var j=JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct));
        if(j.RootElement.ValueKind!=JsonValueKind.Object||!j.RootElement.TryGetProperty(app.ToString(CultureInfo.InvariantCulture),out var entry)||entry.ValueKind!=JsonValueKind.Object)throw new HttpRequestException("Steam не вернул ожидаемый AppID в ответе названия.");
        if(entry.TryGetProperty("success",out var success)&&success.ValueKind==JsonValueKind.False)return null;
        if(!entry.TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Object||!data.TryGetProperty("name",out var name)||name.ValueKind!=JsonValueKind.String)throw new HttpRequestException("Steam вернул неполные данные названия.");
        return name.GetString();
    }
}
internal static class Browser111
{
    internal static async Task<CoreWebView2> Init(WebView2 web,string id)
    {
        if(!IdleWorker104.IsSteamId(id))throw new InvalidDataException("Некорректный SteamID.");
        var folder=SteamSession126.Folder(id);
        using var initTimeout=new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var env=await SteamSession126.Environment152(folder).WaitAsync(initTimeout.Token);
        await web.EnsureCoreWebView2Async(env).WaitAsync(initTimeout.Token);
        var c=web.CoreWebView2;c.Settings.IsPasswordAutosaveEnabled=false;c.Settings.IsGeneralAutofillEnabled=false;c.Settings.IsWebMessageEnabled=false;c.Settings.AreDevToolsEnabled=false;c.Settings.AreHostObjectsAllowed=false;
        c.NavigationStarting+=(_,e)=>{if(!SteamWebPages.Allowed(e.Uri))e.Cancel=true;};c.NewWindowRequested+=(_,e)=>{e.Handled=true;};return c;
    }
    internal static async Task Navigate(CoreWebView2 c,string url,CancellationToken ct,bool recordLimits=false,string? requestHeaders=null)
    {
        var target=new Uri(url);string host=target.IdnHost;SteamLimits121.ThrowIfBlocked(host);
        var t=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);ulong? nav=null;int httpStatus=0;string? webError=null;Uri responseUri=target;
        void Start(object? s,CoreWebView2NavigationStartingEventArgs e){
            if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out var actual)||!SteamWebPages.Allowed(e.Uri))return;
            if(nav==null&&actual.IdnHost==host&&actual.AbsolutePath.TrimEnd('/')==target.AbsolutePath.TrimEnd('/'))nav=e.NavigationId;
            if(nav!=e.NavigationId)return;
            responseUri=actual;
            if(SteamLimits121.BlockedUntil(actual.IdnHost) is DateTimeOffset until){e.Cancel=true;t.TrySetException(new SteamAccessException(SteamLimits121.BlockMessage(actual.IdnHost,until)));}
        }
        void Done(object? s,CoreWebView2NavigationCompletedEventArgs e){if(nav==e.NavigationId){httpStatus=e.HttpStatusCode;webError=e.WebErrorStatus.ToString();SteamLimits121.RecordBrowserResponse(responseUri.AbsoluteUri,httpStatus);t.TrySetResult(e.IsSuccess&&httpStatus<400);}}
        c.NavigationStarting+=Start;c.NavigationCompleted+=Done;
        try{if(requestHeaders==null)c.Navigate(url);else c.NavigateWithWebResourceRequest(c.Environment.CreateWebResourceRequest(url,"GET",null,requestHeaders));if(!await t.Task.WaitAsync(TimeSpan.FromSeconds(35),ct)){if(httpStatus is 403 or 429 or 503)throw SteamLimits121.Failure(responseUri,httpStatus);throw new IOException($"{host}: Steam не загрузил страницу (HTTP {httpStatus}, {webError??"неизвестная ошибка"}).");}}catch(TimeoutException){try{c.Stop();}catch{}throw;}catch(OperationCanceledException){try{c.Stop();}catch{}throw;}finally{c.NavigationStarting-=Start;c.NavigationCompleted-=Done;}
    }
    internal static async Task<(OwnedGame111[] Games,bool Xml)> LibraryNames145(CoreWebView2 c,string profile,CancellationToken ct)
    {
        var url=Library111.GameUrl(profile);
        bool htmlReady=false;
        try{
            await Navigate(c,url,ct,recordLimits:true);
            if(!Uri.TryCreate(c.Source,UriKind.Absolute,out var actual)||!LibraryHttp145.IsGamesPage(actual))throw new InvalidDataException("Steam перенаправил библиотеку. Проверьте вход в сообщество.");
            using var xml=await Read(c,"new XMLSerializer().serializeToString(document)",ct);
            try{var raw=xml.RootElement.GetString()??"";var games=Library111.Parse(raw,profile);LibraryData400.CaptureHours(profile,raw);return(games,true);}catch(InvalidDataException){}
            htmlReady=LibraryHttp145.GamesPageForNames(c.Source,profile)&&!actual.Query.Contains("xml=1",StringComparison.OrdinalIgnoreCase);
        }catch(Exception e)when(!ct.IsCancellationRequested&&!SteamLimits121.IsBlocked("steamcommunity.com")&&(e is IOException||e is InvalidDataException||e is TimeoutException)){
            if(Uri.TryCreate(c.Source,UriKind.Absolute,out var page)&&LibraryHttp145.IsLogin(page))throw new InvalidDataException("Steam требует вход в сообщество.");
        }
        // XML may have been replaced by HTML. Canonical vanity URLs may supply names, never ownership.
        if(!htmlReady)await Navigate(c,$"https://steamcommunity.com/profiles/{profile}/games/?tab=all&l=english",ct,recordLimits:true);
        if(!LibraryHttp145.GamesPageForNames(c.Source,profile))throw new InvalidDataException("Steam изменил адрес профиля; источник названий не подтверждён.");
        var source=c.Source;
        try{await RequireId(c,profile,ct);}catch(SteamIdentityUnavailable142Exception){
            CheckExpected154(await Probe154(c,"steamcommunity.com",ct)??"",profile);
            await Navigate(c,$"https://steamcommunity.com/profiles/{profile}/games/?tab=all&l=english",ct,recordLimits:true);
            if(!LibraryHttp145.GamesPageForNames(c.Source,profile))throw new InvalidDataException("Страница названий изменилась.");source=c.Source;
            CheckExpected154(await CookieIdentity154(c,source,ct)??"",profile);
        }
        using var list=await Read(c,LibraryHttp145.GamesConfigScript,ct);
        CheckExpected154(await CookieIdentity154(c,source,ct)??"",profile);
        if(c.Source!=source||!LibraryHttp145.GamesPageForNames(c.Source,profile))throw new InvalidDataException("Страница игр изменилась.");
        return(LibraryHttp145.ParseGamesConfig(list.RootElement),false);
    }
    internal static async Task<HashSet<int>> OwnedStore400(CoreWebView2 c,string profile,CancellationToken ct)
    {
        var actual=await Probe154(c,"store.steampowered.com",ct);
        CheckExpected154(actual??"",profile);
        await WalletCapture390.Capture(c,profile,ct);
        await Navigate(c,SteamLibrary.BrowserExportUrl,ct,recordLimits:true);
        var source=c.Source;
        if(!Page(source,"store.steampowered.com","/dynamicstore/userdata")||new Uri(source).Query!=new Uri(SteamLibrary.BrowserExportUrl).Query)throw new InvalidDataException("Steam перенаправил импорт библиотеки.");
        CheckExpected154(await CookieIdentity154(c,source,ct)??"",profile);
        using var j=await Read(c,"document.querySelector('pre')?.innerText ?? document.body?.innerText ?? ''",ct);
        if(j.RootElement.ValueKind!=JsonValueKind.String)throw new InvalidDataException("Steam не вернул JSON библиотеки.");
        var ids=SteamLibrary.ParseStoreExport(j.RootElement.GetString()??"",verifiedIdentity:true);
        CheckExpected154(await CookieIdentity154(c,source,ct)??"",profile);
        ct.ThrowIfCancellationRequested();if(c.Source!=source)throw new InvalidDataException("Страница библиотеки изменилась.");
        return ids;
    }
    internal static bool Page(string? source,string host,string path)=>SteamWebPages.Allowed(source)&&Uri.TryCreate(source,UriKind.Absolute,out var u)&&u.Host==host&&u.AbsolutePath.TrimEnd('/')==path.TrimEnd('/');
    internal static async Task<JsonDocument> Read(CoreWebView2 c,string script,CancellationToken ct)=>JsonDocument.Parse(await c.ExecuteScriptAsync(script).WaitAsync(TimeSpan.FromSeconds(20),ct));
    internal static string Id(JsonElement root)=>root.TryGetProperty("id",out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    // A logged-in page may omit identity globals; validate host-specific secure
    // cookies against the server-rendered signed-in header, never the viewed profile.
    internal static async Task<string?> CookieIdentity154(CoreWebView2 c,string source,CancellationToken ct)
    {
        if(!SteamIdentity142.Trusted(source)||c.Source!=source)throw new InvalidOperationException("Страница Steam изменилась.");
        var cookies=await c.CookieManager.GetCookiesAsync(source).WaitAsync(ct);
        if(c.Source!=source)throw new InvalidOperationException("Страница Steam изменилась.");
        var ids=cookies.Where(x=>x.IsSecure&&x.Name=="steamLoginSecure").Select(x=>SteamIdentity142.CookieId152(x.Value)).Where(x=>x!=null).Distinct().ToArray();
        if(ids.Length>1)throw new InvalidOperationException("В браузере конфликт сессий Steam.");
        return ids.SingleOrDefault();
    }
    internal static async Task<string?> ReadIdentity154(CoreWebView2 c,CancellationToken ct)
    {
        var source=c.Source;
        if(!SteamIdentity142.Trusted(source))return null;
        using var d=await Read(c,SteamIdentity142.Script,ct);
        if(c.Source!=source)throw new InvalidOperationException("Страница Steam изменилась.");
        var root=d.RootElement;
        if(root.ValueKind!=JsonValueKind.Object)return null;
        var state=root.TryGetProperty("status",out var st)&&st.ValueKind==JsonValueKind.String?st.GetString():null;
        if(state=="conflict")throw new InvalidOperationException("Steam вернул противоречивые идентификаторы входа.");
        using var guest=await Read(c,SteamIdentity142.GuestScript154,ct);
        if(c.Source!=source)throw new InvalidOperationException("Страница Steam изменилась.");
        if(guest.RootElement.ValueKind==JsonValueKind.True)return null;
        var cookie=await CookieIdentity154(c,source,ct);
        string? actual=state=="ok"?Id(root):null;
        if(SteamIdentity142.Valid(actual)){
            if(cookie!=null&&cookie!=actual)throw new InvalidOperationException("Steam вернул несовпадающие идентификаторы страницы и сессии.");
            return actual;
        }
        using var header=await Read(c,SteamIdentity142.HeaderScript,ct);
        if(c.Source!=source)throw new InvalidOperationException("Страница Steam изменилась.");
        return header.RootElement.ValueKind==JsonValueKind.True?cookie:null;
    }
    internal static void CheckExpected154(string actual,string expected)
    {
        if(!SteamIdentity142.Valid(expected)||actual!=expected)throw new InvalidOperationException("Сессия Steam принадлежит другому аккаунту. Выберите нужный аккаунт в общей панели входа.");
    }
    internal static async Task RequireId(CoreWebView2 c,string id,CancellationToken ct)
    {
        if(!SteamIdentity142.Valid(id))throw new InvalidDataException("Некорректный выбранный SteamID.");
        var source=c.Source;
        if(!SteamIdentity142.Trusted(source))throw new SteamIdentityUnavailable142Exception("Откройте официальную страницу Steam.");
        for(int attempt=0;attempt<5;attempt++){
            ct.ThrowIfCancellationRequested();
            var actual=await ReadIdentity154(c,ct);
            if(c.Source!=source)throw new InvalidOperationException("Страница Steam изменилась. Повторите проверку.");
            if(actual!=null){CheckExpected154(actual,id);return;}
            if(attempt<4)await Task.Delay(600,ct);
        }
        throw new SteamIdentityUnavailable142Exception("Steam не подтвердил текущий вход на этой странице.");
    }
    internal static bool AccountPage154(string? source,string host)
    {
        if(!SteamIdentity142.Trusted(source)||!Uri.TryCreate(source,UriKind.Absolute,out var u)||u.Host!=host)return false;
        var path=u.AbsolutePath.TrimEnd('/');
        if(host=="store.steampowered.com")return path=="/account";
        var segments=path.Split('/',StringSplitOptions.RemoveEmptyEntries);
        return segments.Length==2&&(segments[0]=="id"||segments[0]=="profiles");
    }
    internal static async Task<string?> Probe154(CoreWebView2 core,string host,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();if(SteamLimits121.IsBlocked(host))return null;
        try{
            using var check=CancellationTokenSource.CreateLinkedTokenSource(ct);check.CancelAfter(TimeSpan.FromSeconds(45));var token=check.Token;
            await Navigate(core,host=="steamcommunity.com"?"https://steamcommunity.com/my/":"https://store.steampowered.com/account/",token,recordLimits:true);
            if(!AccountPage154(core.Source,host))return null;
            for(int i=0;i<5;i++){
                var actual=await ReadIdentity154(core,token);
                if(actual!=null)return actual;
                if(i<4)await Task.Delay(600,token);
            }
            return null;
        }catch(Exception e)when(!ct.IsCancellationRequested&&(e is SteamIdentityUnavailable142Exception or IOException or TimeoutException or OperationCanceledException or SteamAccessException)){return null;}
    }
    internal static async Task<bool> VerifySession143(CoreWebView2 core,string id,string url,string host,string path,CancellationToken ct)
    {
        var actual=await Probe154(core,host,ct);
        if(actual==null)return false;
        CheckExpected154(actual,id);if(host=="store.steampowered.com"){using var walletTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);walletTimeout.CancelAfter(TimeSpan.FromSeconds(8));try{await WalletCapture390.Capture(core,id,walletTimeout.Token);}catch(OperationCanceledException)when(!ct.IsCancellationRequested){}}return true;
    }
    // Verify the requested page directly when possible; probe the actual account
    // page only if the destination omits identity data. Never accept a guest
    // or another account. Programmatic writes still require RequireId.
    internal static async Task NavigateVerified154(CoreWebView2 core,string url,string id,CancellationToken ct)
    {
        var target=new Uri(url);
        if(!SteamIdentity142.Trusted(url))throw new InvalidOperationException("Недопустимый адрес Steam.");
        await Navigate(core,url,ct,recordLimits:true);
        if(!Page(core.Source,target.Host,target.AbsolutePath))throw new SteamIdentityUnavailable142Exception("Steam перенаправил страницу. Проверьте общий вход.");
        var actual=await ReadIdentity154(core,ct);
        if(actual!=null){CheckExpected154(actual,id);return;}
        actual=await Probe154(core,target.Host,ct);
        if(actual==null){SteamLimits121.ThrowIfBlocked(target.Host);throw new SteamIdentityUnavailable142Exception("Вход в сервис не подтверждён. Проверьте общий вход Steam.");}
        CheckExpected154(actual,id);
        await Navigate(core,url,ct,recordLimits:true);
        if(!Page(core.Source,target.Host,target.AbsolutePath))throw new SteamIdentityUnavailable142Exception("Steam перенаправил страницу. Проверьте общий вход.");
        var source=core.Source;
        actual=await ReadIdentity154(core,ct);
        if(actual!=null){CheckExpected154(actual,id);return;}
        using var guest=await Read(core,SteamIdentity142.GuestScript154,ct);
        if(core.Source!=source||guest.RootElement.ValueKind!=JsonValueKind.False)throw new SteamIdentityUnavailable142Exception("Steam не подтвердил страницу операции.");
        actual=await CookieIdentity154(core,source,ct);
        if(actual==null)throw new SteamIdentityUnavailable142Exception("На целевой странице отсутствует подтверждённая сессия Steam.");
        CheckExpected154(actual,id);
    }
    internal const string Register="https://store.steampowered.com/account/registerkey?l=english";
    internal static bool RegisterPage(string? url)=>Page(url,"store.steampowered.com","/account/registerkey");
    internal record KeyResponse111(bool Success,int? Detail);
    internal static KeyResponse111 ParseKeyResponse(string raw)
    {
        using var d=JsonDocument.Parse(raw);var r=d.RootElement;
        if(r.ValueKind!=JsonValueKind.Object||!r.TryGetProperty("success",out var ok)||ok.ValueKind!=JsonValueKind.Number||!ok.TryGetInt32(out var result))throw new InvalidDataException("Неизвестный ответ Steam.");
        int? detail=r.TryGetProperty("purchase_result_details",out var value)&&value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out var n)?n:null;
        return new(result==1,detail);
    }
    internal static async Task<KeyResponse111> ActivateKey(CoreWebView2 c,string id,string key,CancellationToken ct)
    {
        var response=new TaskCompletionSource<KeyResponse111>(TaskCreationOptions.RunContinuationsAsynchronously);
        async void Received(object? sender,CoreWebView2WebResourceResponseReceivedEventArgs e)
        {
            if(!Page(e.Request.Uri,"store.steampowered.com","/account/ajaxregisterkey")||e.Request.Method!="POST")return;
            try{if(e.Response.StatusCode!=200)throw new IOException("Steam HTTP "+e.Response.StatusCode);using var stream=await e.Response.GetContentAsync();if(stream==null)throw new IOException("Steam не вернул результат.");using var reader=new StreamReader(stream);var body=await reader.ReadToEndAsync(ct);response.TrySetResult(ParseKeyResponse(body));}catch(Exception ex){response.TrySetException(ex);}
        }
        c.WebResourceResponseReceived+=Received;
        try{using var result=await Read(c,KeyScript(key,id),ct);if(result.RootElement.ValueKind!=JsonValueKind.String||result.RootElement.GetString()!="submitted")throw new InvalidOperationException("Форма Steam не подтвердила отправку.");return await response.Task.WaitAsync(TimeSpan.FromSeconds(35),ct);}
        finally{c.WebResourceResponseReceived-=Received;}
    }
    internal static string KeyScript(string key,string id)=>"(()=>{if(location.hostname!=='store.steampowered.com'||location.pathname.replace(/\\/$/,'')!=='/account/registerkey'||String(window.g_steamID||'')!=="+JsonSerializer.Serialize(id)+")return 'account';const input=document.querySelector('#product_key,input[name=product_key]'),agree=document.querySelector('#accept_ssa'),button=document.querySelector('#register_btn');if(!input||!agree||!button)return 'form';input.value="+JsonSerializer.Serialize(key)+";input.dispatchEvent(new Event('input',{bubbles:true}));input.dispatchEvent(new Event('change',{bubbles:true}));if(!agree.checked)agree.click();if(!agree.checked||button.disabled)return 'form';button.click();return 'submitted';})()";
}
public sealed partial class MainWindow
{
    OwnedGame111[] CachedGames111(string id)
    {
        var ids=(steamId==id?ownedApps:null)??(LocalState.Read<int[]>("library-"+id+".json")??Array.Empty<int>()).ToHashSet();
        var cached=(LocalState.Read<OwnedGame111[]>(Library111.FileFor(id))??Array.Empty<OwnedGame111>()).GroupBy(x=>x.AppId).ToDictionary(x=>x.Key,x=>x.First().Name);
        foreach(var r in results)if(!string.IsNullOrWhiteSpace(r.Name))cached[r.AppId]=r.Name;
        var shared=LocalState.Read<Dictionary<int,string>>("library-name-cache130.json")??new();
        foreach(var app in ids)if(string.IsNullOrWhiteSpace(cached.GetValueOrDefault(app))&&shared.TryGetValue(app,out var name)&&!string.IsNullOrWhiteSpace(name))cached[app]=name;
        return ids.Select(x=>new OwnedGame111(x,cached.GetValueOrDefault(x,""))).OrderBy(x=>string.IsNullOrWhiteSpace(x.Name)).ThenBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(x=>x.AppId).ToArray();
    }
    readonly SemaphoreSlim gamesRefreshGate114=new(1,1);
    async Task RefreshGames111(ComboBox picker,TextBlock state,Panel host,CancellationToken ct,bool resolveNames=true,bool waitForRefresh=false,bool preferStore=true,bool namesOnly=false,Action<OwnedGame111[]>? onDraw=null,Action<bool>? onOwnership=null,bool deferRetries=false,HashSet<int>? attemptedNames=null,Func<OwnedGame111,bool>? pickerFilter=null,bool autoSelectFirst=true)
    {
        var requestedProfile=steamId;
        if(waitForRefresh)await gamesRefreshGate114.WaitAsync(ct);
        else if(!await gamesRefreshGate114.WaitAsync(0,ct)){if(IdleWorker104.IsSteamId(requestedProfile)){var old=picker.SelectedValue;var rows=CachedGames111(requestedProfile!);picker.ItemsSource=pickerFilter==null?rows:rows.Where(pickerFilter).ToArray();if(old is int app)picker.SelectedValue=app;if(autoSelectFirst&&picker.SelectedIndex<0&&picker.Items.Count>0)picker.SelectedIndex=0;state.Text=$"Библиотека обновляется в другом окне. Сейчас доступно {rows.Length} игр.";}return;}
        try{if(steamId!=requestedProfile)return;await RefreshGamesCore114(picker,state,host,ct,resolveNames,preferStore,namesOnly,onDraw,onOwnership,deferRetries,attemptedNames,pickerFilter,autoSelectFirst);}finally{gamesRefreshGate114.Release();}
    }
    async Task RefreshGamesCore114(ComboBox picker,TextBlock state,Panel host,CancellationToken ct,bool resolveNames,bool preferStore,bool namesOnly,Action<OwnedGame111[]>? onDraw,Action<bool>? onOwnership,bool deferRetries,HashSet<int>? attemptedNames,Func<OwnedGame111,bool>? pickerFilter,bool autoSelectFirst)
    {
        if(scanning!=null||auth!=null||libraryLoad!=null){state.Text="Дождитесь завершения текущей загрузки или сканирования.";return;}var id=steamId;if(!IdleWorker104.IsSteamId(id)){picker.ItemsSource=null;state.Text="Войдите через Steam.";return;}string profile=id!;
        bool firstDraw=true;void Draw(){if(steamId!=profile||(deferRetries&&picker.IsDropDownOpen))return;var old=picker.SelectedValue;var typed=picker.Text;var rows=CachedGames111(profile);picker.ItemsSource=pickerFilter==null?rows:rows.Where(pickerFilter).ToArray();if(old is int i)picker.SelectedValue=i;if(picker.SelectedIndex<0){if(!string.IsNullOrWhiteSpace(typed)&&(autoSelectFirst||old is not int))picker.Text=typed;else if(autoSelectFirst&&firstDraw&&picker.Items.Count>0)picker.SelectedIndex=0;else if(!autoSelectFirst)picker.Text="";}firstDraw=false;onDraw?.Invoke(rows);}
        Draw();state.Text="Загрузка библиотеки Steam…";OwnedGame111[]? fresh=null;string? sourceWarning=null;bool storeVerified=false;
        void RememberNames(IEnumerable<OwnedGame111> rows){var saved=LocalState.Read<Dictionary<int,string>>("library-name-cache130.json")??new();LibraryHttp145.MergeNames(saved,rows);LocalState.Write("library-name-cache130.json",saved);}
        if(!namesOnly){if(!preferStore)try{fresh=await Library111.Public(profile,ct);RememberNames(fresh);if(fresh.Length<CachedGames111(profile).Length){fresh=null;throw new InvalidDataException("Публичный список меньше сохранённого.");}}catch(Exception ex) when(!ct.IsCancellationRequested){state.Text=ex.Message;sourceWarning=ex.Message;}
        if(!namesOnly&&(fresh==null||preferStore)&&!SteamLimits121.IsBlocked("store.steampowered.com")){
            // Same profile's existing browser, no cookies or credentials are extracted.
            var web=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false,Focusable=false,HorizontalAlignment=HorizontalAlignment.Left};host.Children.Add(web);
            try{state.Text="Библиотека: проверка списка лицензий Steam…";var c=await Browser111.Init(web,profile).WaitAsync(ct);var ids=await Browser111.OwnedStore400(c,profile,ct);if(steamId!=profile)throw new OperationCanceledException("Аккаунт изменён.");var old=CachedGames111(profile).Concat(fresh??Array.Empty<OwnedGame111>()).GroupBy(x=>x.AppId).ToDictionary(g=>g.Key,g=>g.OrderBy(x=>string.IsNullOrWhiteSpace(x.Name)).First().Name);var storeGames=ids.Select(x=>new OwnedGame111(x,old.GetValueOrDefault(x,""))).ToArray();
                if(storeGames.Length<Math.Max(CachedGames111(profile).Length,fresh?.Length??0))throw new InvalidDataException("Авторизованный список меньше предыдущего; сохранённый список не сокращён автоматически.");
                fresh=storeGames;storeVerified=true;sourceWarning=null;
                // The authenticated XML feed can supply thousands of names in a single page. It is only a name source, never an ownership source.
                if((fresh.Any(x=>string.IsNullOrWhiteSpace(x.Name))||!LibraryData400.Fresh(profile))&&!SteamLimits121.IsBlocked("steamcommunity.com")){
                    try{state.Text=$"Библиотека: {fresh.Length} AppID; получение названий и игрового времени…";var (parsed,_)=await Browser111.LibraryNames145(c,profile,ct);RememberNames(parsed);fresh=LibraryHttp145.ApplyNames(fresh,parsed.ToDictionary(x=>x.AppId,x=>x.Name));}
                    catch(Exception ex)when(!ct.IsCancellationRequested){Log("Authenticated library names unavailable: "+ex.GetType().Name);}
                }
            }catch(Exception e) when(!ct.IsCancellationRequested){sourceWarning=e.Message;state.Text=sourceWarning;}finally{host.Children.Remove(web);web.Dispose();}
        }
        }
        if(preferStore&&!namesOnly&&fresh==null&&!SteamLimits121.IsBlocked("steamcommunity.com")){
            state.Text="Библиотека: резервный публичный источник Steam…";try{var candidate=await Library111.Public(profile,ct);RememberNames(candidate);if(candidate.Length<CachedGames111(profile).Length)throw new InvalidDataException("Публичный список меньше сохранённого.");fresh=candidate;sourceWarning=null;}
            catch(Exception e)when(!ct.IsCancellationRequested){sourceWarning??=e.Message;}
        }
        if(!namesOnly&&fresh==null&&!SteamLimits121.IsBlocked("steamcommunity.com")){
            var web=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false,Focusable=false};host.Children.Add(web);
            try{var c=await Browser111.Init(web,profile).WaitAsync(ct);Browser111.CheckExpected154(await Browser111.Probe154(c,"steamcommunity.com",ct)??"",profile);
                var (candidate,xmlVerified)=await Browser111.LibraryNames145(c,profile,ct);RememberNames(candidate);
                if(xmlVerified&&candidate.Length>=CachedGames111(profile).Length){fresh=candidate;sourceWarning=null;}
                else sourceWarning="Названия сохранены; полнота списка Steam не подтверждена.";
            }catch(Exception e)when(!ct.IsCancellationRequested){sourceWarning=e.Message;Log("Hours library source: "+e.GetType().Name);}finally{host.Children.Remove(web);web.Dispose();}
        }
        ct.ThrowIfCancellationRequested();if(steamId!=profile)return;Draw();
        while(scanning!=null||libraryLoad!=null||auth!=null){ct.ThrowIfCancellationRequested();if(steamId!=profile)return;state.Text="Ожидание завершения другой операции Steam…";await Task.Delay(1000,ct);}
        if(fresh!=null){var prior=CachedGames111(profile).ToDictionary(x=>x.AppId,x=>x.Name);var sharedTitles=LocalState.Read<Dictionary<int,string>>("library-name-cache130.json")??new();fresh=LibraryData400.MergeTitles(fresh,prior,sharedTitles);LocalState.Write(Library111.FileFor(profile),fresh);LibraryHttp145.MergeNames(sharedTitles,fresh);LocalState.Write("library-name-cache130.json",sharedTitles);var ids=fresh.Select(x=>x.AppId).ToHashSet();if(scanning==null&&auth==null&&libraryLoad==null)SetLibrary(ids,storeVerified);Draw();}
        onOwnership?.Invoke(fresh!=null&&(!deferRetries||storeVerified));
        if(!resolveNames){state.Text=$"Библиотека: {CachedGames111(profile).Length} AppID. "+(fresh==null?"Используется сохранённый список; обновление Steam не подтверждено.":"Получен список Steam.")+(sourceWarning==null?"":" "+sourceWarning);return;}
        if(namesOnly&&CachedGames111(profile).Any(x=>string.IsNullOrWhiteSpace(x.Name))&&!SteamLimits121.IsBlocked("steamcommunity.com")){
            using var browser=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false};host.Children.Add(browser);
            try{var core=await Browser111.Init(browser,profile).WaitAsync(ct);var (named,_)=await Browser111.LibraryNames145(core,profile,ct);if(steamId==profile)RememberNames(named);}
            catch(Exception e)when(!ct.IsCancellationRequested){Log("Bulk names: "+e.GetType().Name);}finally{host.Children.Remove(browser);}
        }
        var cache=CachedGames111(profile).ToDictionary(x=>x.AppId);
        var shared=LocalState.Read<Dictionary<int,string>>("library-name-cache130.json")??new();
        foreach(var g in cache.Values.ToArray())if(!string.IsNullOrWhiteSpace(g.Name))shared[g.AppId]=g.Name;else if(shared.TryGetValue(g.AppId,out var n)&&!string.IsNullOrWhiteSpace(n))cache[g.AppId]=g with{Name=n};
        foreach(var other in AccountData110.Accounts().Where(x=>x!=profile))foreach(var g in LocalState.Read<OwnedGame111[]>(Library111.FileFor(other))??Array.Empty<OwnedGame111>())if(!string.IsNullOrWhiteSpace(g.Name))shared[g.AppId]=g.Name;
        foreach(var g in cache.Values.ToArray())if(string.IsNullOrWhiteSpace(g.Name)&&shared.TryGetValue(g.AppId,out var n))cache[g.AppId]=g with{Name=n};
        LocalState.Write(Library111.FileFor(profile),cache.Values.ToArray());LocalState.Write("library-name-cache130.json",shared);Draw();
        var negativeFile=AccountData110.FileFor(profile,"library-name-unavailable394");
        var now=DateTimeOffset.UtcNow;
        var negative=LibraryNames394.Prune(LocalState.Read<Dictionary<int,DateTimeOffset>>(negativeFile),now);
        var pendingNames=cache.Values.Where(x=>string.IsNullOrWhiteSpace(x.Name)&&!negative.ContainsKey(x.AppId)&&(attemptedNames==null||!attemptedNames.Contains(x.AppId)));
        var missing=pendingNames.Take(LibraryNames394.BatchLimit).ToArray();
        int knownAtStart=cache.Values.Count(x=>!string.IsNullOrWhiteSpace(x.Name));
        int completed=0,unavailable=0,consecutiveMisses=0;bool dirty=false,negativeDirty=false;
        void SaveNames(){if(negativeDirty){LocalState.Write(negativeFile,negative);negativeDirty=false;}if(!dirty)return;LocalState.Write(Library111.FileFor(profile),cache.Values.ToArray());LocalState.Write("library-name-cache130.json",shared);dirty=false;Draw();}
        try{
            using var http=Library111.Http();http.DefaultRequestHeaders.UserAgent.ParseAdd("SteamCardProfitScanner/"+Stability130.Version154);
            foreach(var g in missing){
                ct.ThrowIfCancellationRequested();if(steamId!=profile)return;
                string? name=null;int transient=0;
                while(true){
                    ct.ThrowIfCancellationRequested();if(steamId!=profile)return;
                    state.Text=$"Названия игр: {knownAtStart+completed-unavailable}/{cache.Count} • обработано {completed}/{missing.Length} • не найдено {unavailable}";
                    try{name=await Library111.Name(http,g.AppId,ct);break;}
                    catch(Library111.NameThrottle){SaveNames();throw;}
                    catch(Exception ex) when(!ct.IsCancellationRequested&&(ex is HttpRequestException||ex is TaskCanceledException||ex is JsonException)){
                        transient++;if(deferRetries)throw new IOException("Временная ошибка сети. Прогресс сохранён.",ex);if(transient>=5)throw new IOException("Пять последовательных сетевых ошибок. Прогресс сохранён; продолжите позже.",ex);
                        SaveNames();var delay=TimeSpan.FromSeconds(Math.Min(300,15*Math.Pow(2,transient-1)));state.Text=$"Ошибка сети. Автоповтор через {delay.TotalSeconds:0} с. Обработано {completed}/{missing.Length}.";await Task.Delay(delay,ct);
                    }
                }
                ct.ThrowIfCancellationRequested();if(steamId!=profile)return;
                if(!string.IsNullOrWhiteSpace(name)){cache[g.AppId]=g with{Name=name};shared[g.AppId]=name;dirty=true;consecutiveMisses=0;}else{unavailable++;consecutiveMisses++;negative[g.AppId]=DateTimeOffset.UtcNow;negativeDirty=true;}
                completed++;attemptedNames?.Add(g.AppId);
                if(completed%10==0)SaveNames();
                if(LibraryNames394.Stop(consecutiveMisses))break;
                if(completed<missing.Length)await Task.Delay(completed%45==0?15000:2000,ct);
            }
        }finally{SaveNames();}
        var final=CachedGames111(profile);int unresolved=final.Count(x=>string.IsNullOrWhiteSpace(x.Name));state.Text=$"Библиотека: {final.Length} • названия: {final.Length-unresolved} • без названия: {unresolved}."+(fresh==null?" Сохранённые данные; обновление Steam не подтверждено.":"")+(unresolved>0?$" Не найдены или отложены названия: {unresolved}. Обработано {completed} за этот проход. Неудачные поиски отложены на 24 ч; серия без результатов остановлена автоматически.":" Все известные названия получены.")+(sourceWarning==null?"":" "+sourceWarning);

    }
    void Status111()
    {
        if(!IdleWorker104.IsSteamId(steamId)){MessageBox.Show(this,"Сначала войдите через Steam.");return;}var id=steamId!;var p=DetailPanel();var state=new TextBlock{Text="Выберите состояние. Оно применяется к активному аккаунту клиента Steam.",TextWrapping=TextWrapping.Wrap};p.Children.Add(state);var bar=new WrapPanel();p.Children.Add(bar);
        foreach(var item in new[]{("Онлайн","online"),("Отошёл","away"),("Невидимый","invisible"),("Не в сети","offline")})bar.Children.Add(Button(item.Item1,()=>{if(steamId!=id||IdleWorker104.ActiveSteamId()!=id)throw new InvalidOperationException("Войдите в этот же аккаунт в клиенте Steam.");Process.Start(new ProcessStartInfo("steam://friends/status/"+item.Item2){UseShellExecute=true});state.Text="Команда отправлена: "+item.Item1+". Проверьте фактическое состояние в Steam.";Event110.Write(id,"Статус Steam","Информация","Команда: "+item.Item2);}));
        p.Children.Add(Button("Открыть Steam Chat",()=>OpenSteamInside("https://steamcommunity.com/chat/")));DetailWindow("Статус Steam",p,680,250).ShowDialog();
    }
    void Keys111()
    {
        if(!IdleWorker104.IsSteamId(steamId)){MessageBox.Show(this,"Сначала войдите через Steam.");return;}
        string id=steamId!;
        var w=new Window{Title="Активация CD-ключей",Owner=this,Width=820,Height=650,MinWidth=560,MinHeight=400,Background=Brush("#101B28"),Foreground=Brush("#E4EDF6"),WindowStartupLocation=WindowStartupLocation.CenterOwner};
        var root=new DockPanel{Margin=new Thickness(18)};w.Content=root;
        // Keep the actual WebView2 initialized and navigable, but never display its surface.
        var web=new WebView2{Width=960,Height=640,Visibility=Visibility.Hidden,IsHitTestVisible=false,Focusable=false};
        var hiddenHost=new Grid{Width=1,Height=1,ClipToBounds=true,IsHitTestVisible=false,Focusable=false};hiddenHost.Children.Add(web);DockPanel.SetDock(hiddenHost,Dock.Bottom);root.Children.Add(hiddenHost);
        var p=new StackPanel();root.Children.Add(new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        var intro=new StackPanel();p.Children.Add(PanelBox(intro));
        intro.Children.Add(new TextBlock{Text="АКТИВАЦИЯ ИГР",FontSize=20,FontWeight=FontWeights.SemiBold});
        intro.Children.Add(new TextBlock{Text="SteamID: "+id,Foreground=Brush("#9FB1C4"),Margin=new Thickness(0,5,0,8)});
        intro.Children.Add(new TextBlock{Text="Введите ключ или несколько ключей (по одному на строку). Активация необратима. Steam обрабатывает запрос в скрытой авторизованной сессии. Полные ключи не сохраняются в истории.",TextWrapping=TextWrapping.Wrap});
        var raw=new TextBox{AcceptsReturn=true,Height=90,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,12,0,8),FontFamily=new System.Windows.Media.FontFamily("Consolas")};intro.Children.Add(raw);
        var agree=new CheckBox{Content=new TextBlock{Text="Принимаю соглашение подписчика Steam и подтверждаю активацию на этом аккаунте.",TextWrapping=TextWrapping.Wrap},Margin=new Thickness(0,3,0,8)};intro.Children.Add(agree);
        var bar=new WrapPanel();intro.Children.Add(bar);
        var activate=new Button{Content="Активировать",Padding=new Thickness(16,8,16,8),Margin=new Thickness(4),Background=Brush("#387BB2"),FontWeight=FontWeights.SemiBold};bar.Children.Add(activate);
        var stop=new Button{Content="Остановить очередь",Padding=new Thickness(12,7,12,7),Margin=new Thickness(4),IsEnabled=false};bar.Children.Add(stop);
        var login=new Button{Content="Войти в Steam",Padding=new Thickness(12,7,12,7),Margin=new Thickness(4)};bar.Children.Add(login);
        bar.Children.Add(Button("Соглашение Steam",()=>OpenSteamInside("https://store.steampowered.com/subscriber_agreement/",selectedProfile:id)));
        var state=new TextBlock{Text="Готово к активации. Если вход не выполнен, нажмите «Войти в Steam».",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,6)};intro.Children.Add(state);
        var prog=new ProgressBar{Minimum=0,Maximum=1,Value=0,Margin=new Thickness(0,4,0,6)};intro.Children.Add(prog);
        var hist=new ObservableCollection<KeyRecord110>(LocalState.Read<KeyRecord110[]>(AccountData110.FileFor(id,"key-history110"))??Array.Empty<KeyRecord110>());
        var historyPanel=new StackPanel();p.Children.Add(PanelBox(historyPanel));historyPanel.Children.Add(new TextBlock{Text="ИСТОРИЯ АКТИВАЦИИ",FontWeight=FontWeights.SemiBold,Foreground=Brush("#9FB1C4")});historyPanel.Children.Add(Table09(hist,250));
        CoreWebView2? c=null;using var lifetime=new CancellationTokenSource();bool busy=false,stopRequested=false;var keys=new Queue<string>();string? pending=null;
        string Mask(string key)=>"…"+key.Substring(Math.Max(0,key.Length-4));
        void Record(string key,string result){hist.Insert(0,new(DateTimeOffset.Now,Mask(key),result));LocalState.Write(AccountData110.FileFor(id,"key-history110"),hist.ToArray());Event110.Write(id,"CD-ключи","Информация",result);}
        void Busy(bool value){busy=value;activate.IsEnabled=!value;stop.IsEnabled=value;login.IsEnabled=!value;raw.IsEnabled=!value;agree.IsEnabled=!value;}
        void PutBack(){raw.Text=string.Join(Environment.NewLine,keys);keys.Clear();}
        stop.Click+=(_,_)=>{stopRequested=true;state.Text="Остановка после текущего ответа Steam…";};
        login.Click+=async(_,_)=>{if(!busy)try{await SignIn(true);if(steamId!=id)state.Text="Выбран другой аккаунт. Закройте окно ключей.";}catch(Exception e){CommandError155(e);}};
        activate.Click+=async(_,_)=>{
            if(busy)return;
            if(steamId!=id||agree.IsChecked!=true){state.Text="Проверьте аккаунт и подтвердите соглашение.";return;}
            if(pending!=null){state.Text="Результат предыдущего ключа неизвестен. Сначала проверьте его в лицензиях Steam и подтвердите обработку ниже.";return;}
            var rows=raw.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(rows.Length==0||rows.Any(x=>!Regex.IsMatch(x,@"^[A-Za-z0-9-]{5,80}$"))){state.Text="Введите корректный ключ или список ключей.";return;}
            // The explicit checkbox plus Activate click is the user's confirmation for this account and batch.
            keys=new Queue<string>(rows);Busy(true);stopRequested=false;prog.Maximum=rows.Length;prog.Value=0;int done=0;
            try{
                state.Text="Проверка авторизации Steam…";
                c??=await Browser111.Init(web,id);
                while(keys.Count>0&&!stopRequested){
                    if(steamId!=id||agree.IsChecked!=true)throw new InvalidOperationException("Аккаунт или согласие изменились.");
                    await Browser111.Navigate(c,Browser111.Register,lifetime.Token);
                    if(!Browser111.RegisterPage(c.Source))throw new InvalidOperationException("Требуется вход: нажмите «Войти в Steam», завершите авторизацию и повторите.");
                    await Browser111.RequireId(c,id,lifetime.Token);
                    if(stopRequested||steamId!=id)break;
                    pending=keys.Dequeue();Record(pending,"Отправка начата; результат пока неизвестен");state.Text=$"Активация {Mask(pending)} • осталось {keys.Count}";
                    var response=await Browser111.ActivateKey(c,id,pending,lifetime.Token);done++;prog.Value=done;
                    if(response.Success){Record(pending,"Активирован — подтверждено Steam");pending=null;state.Text=$"Успешно активирован. Осталось {keys.Count}.";}
                    else{var detail=response.Detail?.ToString(CultureInfo.InvariantCulture)??"не указан";Record(pending,"Steam отклонил ключ; код "+detail);pending=null;state.Text=$"Steam отклонил ключ (код {detail}). Очередь остановлена. Не отправлено: {keys.Count}.";break;}
                    if(keys.Count>0&&!stopRequested)await Task.Delay(TimeSpan.FromSeconds(5),lifetime.Token);
                }
                if(stopRequested)state.Text=$"Остановлено. Не отправлено: {keys.Count}.";
            }catch(OperationCanceledException){if(!lifetime.IsCancellationRequested)state.Text="Операция отменена.";}
            catch(Exception e){if(!lifetime.IsCancellationRequested){if(pending!=null){Record(pending,"Результат не подтверждён; не повторять автоматически");state.Text="Результат не подтверждён. Проверьте лицензии Steam. Очередь остановлена.";}else state.Text=e.Message+" Очередь остановлена.";}}
            finally{if(!lifetime.IsCancellationRequested){PutBack();Busy(false);}else busy=false;}
        };
        var recovery=new WrapPanel();historyPanel.Children.Add(recovery);
        recovery.Children.Add(Button("Лицензии Steam (проверка)",()=>OpenSteamInside("https://store.steampowered.com/account/licenses/",selectedProfile:id)));
        recovery.Children.Add(Button("Подтвердить проверку неизвестного результата",()=>{if(busy||pending==null)return;if(MessageBox.Show(w,"Вы проверили результат предыдущего ключа? Ключ не будет автоматически отправлен повторно.","Проверка",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;Record(pending,"Результат проверен пользователем; статус не подтверждён программой");pending=null;state.Text="Можно продолжить активацию оставшихся ключей.";}));
        w.Closing+=(_,e)=>{if(busy){e.Cancel=true;stopRequested=true;state.Text="Дождитесь результата текущего ключа.";}};
        w.Closed+=(_,_)=>{lifetime.Cancel();raw.Clear();keys.Clear();pending=null;web.Dispose();};w.ShowDialog();
    }
}
