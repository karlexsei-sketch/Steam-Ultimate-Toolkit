using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace SteamCardProfitScanner;

// CI-only entry point. One password submission per account, no challenge bypass.
internal static class AuthorizedAudit409
{
    sealed record Result(int Account,string Check,string State,string Reason);
    sealed record Credentials(string? Login,string? Secret);
    static readonly List<Result> Rows=new();
    static void Add(int n,string check,string state,string reason)=>Rows.Add(new(n,check,state,reason));
    static Credentials Take(int n)
    {
        string l="STEAM_TEST_LOGIN_"+n,p="STEAM_TEST_PASSWORD_"+n;
        var value=new Credentials(Environment.GetEnvironmentVariable(l),Environment.GetEnvironmentVariable(p));
        Environment.SetEnvironmentVariable(l,null);
        Environment.SetEnvironmentVariable(p,null);
        return value;
    }
    static bool LoginPage(string? url)=>SteamIdentity142.Trusted(url)&&Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.IdnHost=="store.steampowered.com"&&u.AbsolutePath.TrimEnd('/')=="/login";
    const string Form="""
        const valid=()=>location.origin==='https://store.steampowered.com'&&/^\/login\/?$/.test(location.pathname);
        const shown=e=>e instanceof HTMLElement&&e.getClientRects().length>0&&getComputedStyle(e).visibility==='visible';
        const visible=e=>shown(e)&&!e.disabled&&!e.readOnly;
        const forms=()=>[...document.forms].map(f=>({p:[...f.querySelectorAll('input[type=password]')].filter(visible),u:[...f.querySelectorAll('input[type=text],input[type=email],input:not([type])')].filter(visible),b:[...f.querySelectorAll('button[type=submit],button:not([type]),input[type=submit]')].filter(shown)})).filter(x=>x.p.length===1&&x.u.length===1&&x.b.length===1);
        """;
    const string Challenge="(()=>!!document.querySelector('input[autocomplete=one-time-code],iframe[src*=captcha]') || /confirm your sign in|check your email|enter the code|approve.*sign.in|подтвердите вход/i.test(document.body?.innerText||''))()";
    static async Task<bool> Bool(CoreWebView2 c,string script,CancellationToken ct)
    {
        using var result=await Browser111.Read(c,script,ct);
        return result.RootElement.ValueKind==JsonValueKind.True;
    }
    static void Configure(CoreWebView2 c)
    {
        c.Settings.IsPasswordAutosaveEnabled=false;c.Settings.IsGeneralAutofillEnabled=false;
        c.Settings.IsWebMessageEnabled=false;c.Settings.AreDevToolsEnabled=false;c.Settings.AreHostObjectsAllowed=false;
        c.NavigationStarting+=(_,e)=>{if(!SteamWebPages.Allowed(e.Uri))e.Cancel=true;};
        c.NewWindowRequested+=(_,e)=>e.Handled=true;
        c.NavigationCompleted+=(_,e)=>SteamLimits121.RecordBrowserResponse(c.Source,e.HttpStatusCode);
    }
    static async Task<string?> Login(Window host,int n,Credentials cred,CancellationToken ct)
    {
        if(string.IsNullOrEmpty(cred.Login)||string.IsNullOrEmpty(cred.Secret)){Add(n,"login","BLOCKED","MISSING_SECRET");return null;}
        var fresh=SteamSession126.NewName();
        using var web=new WebView2();host.Content=web;
        try{
            var env=await SteamSession126.Environment152(SteamSession126.NewFolder(fresh)).WaitAsync(TimeSpan.FromSeconds(35),ct);
            await web.EnsureCoreWebView2Async(env).WaitAsync(TimeSpan.FromSeconds(35),ct);
            var core=web.CoreWebView2;Configure(core);
            await Browser111.Navigate(core,"https://store.steampowered.com/login/?redir=account%2F&l=english",ct,true);
            var until=DateTimeOffset.UtcNow.AddSeconds(35);bool ready=false;
            while(DateTimeOffset.UtcNow<until){
                ct.ThrowIfCancellationRequested();
                if(LoginPage(core.Source)){
                    if(await Bool(core,Challenge,ct)){Add(n,"login","BLOCKED","GUARD_OR_CHALLENGE");return null;}
                    if(await Bool(core,"(()=>{"+Form+"return valid()&&forms().length===1;})()",ct)){ready=true;break;}
                }
                await Task.Delay(1000,ct);
            }
            if(!ready||!LoginPage(core.Source)){Add(n,"login","BLOCKED","LOGIN_FORM_NOT_FOUND");return null;}
            host.Activate();
            web.Focus();
            await Task.Delay(750,ct);
            // Use browser input rather than assigning React-controlled DOM values.
            // Only an empty, focused field on the confirmed first-party login page.
            foreach(var field in new[]{"u","p"}){
                if(!LoginPage(core.Source)||await Bool(core,Challenge,ct)){Add(n,"login","BLOCKED","GUARD_OR_CHALLENGE");return null;}
                if(!await Bool(core,"(()=>{"+Form+"if(!valid())return false;const f=forms();if(f.length!==1)return false;const e=f[0]."+field+"[0];if(e.value)return false;e.focus();return document.activeElement===e;})()",ct)){Add(n,"login","BLOCKED","INPUT_FOCUS_UNCONFIRMED");return null;}
                if(!LoginPage(core.Source)){Add(n,"login","BLOCKED","FORM_INPUT_UNCONFIRMED");return null;}
                var value=field=="u"?cred.Login:cred.Secret;
                if(!await Bool(core,"(()=>{"+Form+"if(!valid())return false;const f=forms();return f.length===1&&document.activeElement===f[0]."+field+"[0];})()",ct)){Add(n,"login","BLOCKED","INPUT_FOCUS_UNCONFIRMED");return null;}
                await core.CallDevToolsProtocolMethodAsync("Input.insertText",JsonSerializer.Serialize(new{text=value})).WaitAsync(TimeSpan.FromSeconds(10),ct);
                await Task.Delay(750,ct);
                if(!LoginPage(core.Source)){Add(n,"login","BLOCKED","FORM_INPUT_UNCONFIRMED");return null;}
                if(!await Bool(core,"(()=>{"+Form+"if(!valid())return false;const f=forms();return f.length===1&&f[0]."+field+"[0].value==="+JsonSerializer.Serialize(value)+";})()",ct)){Add(n,"login","BLOCKED","INPUT_NOT_RETAINED");return null;}
            }
            // Let the site's own form validation enable submission; never override disabled controls.
            until=DateTimeOffset.UtcNow.AddSeconds(20);
            bool enabled=false;
            while(DateTimeOffset.UtcNow<until&&LoginPage(core.Source)){
                ct.ThrowIfCancellationRequested();
                if(await Bool(core,Challenge,ct)){Add(n,"login","BLOCKED","GUARD_OR_CHALLENGE");return null;}
                if(await Bool(core,"(()=>{"+Form+"if(!valid())return false;const f=forms();return f.length===1&&visible(f[0].b[0])&&!!f[0].u[0].value&&!!f[0].p[0].value;})()",ct)){enabled=true;break;}
                await Task.Delay(500,ct);
            }
            if(!enabled){
                string reason="SUBMIT_NOT_READY";
                if(LoginPage(core.Source)){
                    if(!await Bool(core,"(()=>{"+Form+"return valid()&&forms().length===1;})()",ct))reason="LOGIN_FORM_CHANGED";
                    else if(!await Bool(core,"(()=>{"+Form+"return valid()&&forms().length===1&&forms()[0].u[0].value==="+JsonSerializer.Serialize(cred.Login)+";})()",ct))reason="LOGIN_TEXT_CHANGED";
                    else if(!await Bool(core,"(()=>{"+Form+"return valid()&&forms().length===1&&forms()[0].p[0].value==="+JsonSerializer.Serialize(cred.Secret)+";})()",ct))reason="PASSWORD_TEXT_CHANGED";
                    else reason="SITE_SUBMIT_DISABLED";
                }
                Add(n,"login","BLOCKED",reason);return null;
            }
            if(!LoginPage(core.Source)||!await Bool(core,"(()=>{"+Form+"if(!valid())return false;const f=forms();if(f.length!==1||!visible(f[0].b[0])||!f[0].u[0].value||!f[0].p[0].value)return false;f[0].b[0].click();return true;})()",ct)){Add(n,"login","BLOCKED","SUBMIT_UNCONFIRMED");return null;}
            until=DateTimeOffset.UtcNow.AddSeconds(65);bool signed=false;
            while(DateTimeOffset.UtcNow<until){
                ct.ThrowIfCancellationRequested();
                if(SteamLimits121.IsBlocked("store.steampowered.com")){Add(n,"login","BLOCKED","STEAM_COOLDOWN");return null;}
                if(LoginPage(core.Source)&&await Bool(core,Challenge,ct)){
                    Add(n,"login","BLOCKED","GUARD_OR_CHALLENGE");return null;
                }
                if(!LoginPage(core.Source)&&SteamIdentity142.Trusted(core.Source)&&await Browser111.ReadIdentity154(core,ct)!=null){signed=true;break;}
                await Task.Delay(1000,ct);
            }
            if(!signed){
                string reason="LOGIN_UNCONFIRMED";
                if(LoginPage(core.Source)){
                    if(await Bool(core,Challenge,ct))reason="GUARD_OR_CHALLENGE";
                    else if(await Bool(core,"(()=>/incorrect (?:account name|password)|password is incorrect|invalid password|incorrect login|check your password/i.test(document.body?.innerText||''))()",ct))reason="CREDENTIALS_REJECTED";
                    else if(await Bool(core,"(()=>/too many (?:login|sign.in|attempts)|try again later/i.test(document.body?.innerText||''))()",ct))reason="STEAM_LOGIN_RESTRICTED";
                }
                Add(n,"login","BLOCKED",reason);return null;
            }
            var store=await Browser111.Probe154(core,"store.steampowered.com",ct);
            var community=await Browser111.Probe154(core,"steamcommunity.com",ct);
            var id=store??community;
            if(id==null){Add(n,"login","BLOCKED","IDENTITY_UNCONFIRMED");return null;}
            if(store!=null&&community!=null)Browser111.CheckExpected154(community,store);
            SteamSession126.Bind(id,fresh);
            Add(n,"login",store!=null&&community!=null?"PASS":"PARTIAL",store!=null&&community!=null?"BOTH_HOSTS":store!=null?"STORE_ONLY":"COMMUNITY_ONLY");
            return id;
        }catch(OperationCanceledException){Add(n,"login","BLOCKED","TIMEOUT");return null;}
        catch(SteamAccessException){Add(n,"login","BLOCKED","STEAM_ACCESS");return null;}
        catch(Exception){Add(n,"login","FAIL","RUNTIME_ERROR");return null;}
        finally{host.Content=null;}
    }
    static async Task Restore(Window host,int n,string id,CancellationToken ct,bool read)
    {
        using var web=new WebView2();host.Content=web;
        string check=read?"restore":"switch";
        try{
            var core=await Browser111.Init(web,id).WaitAsync(ct);
            var store=await Browser111.Probe154(core,"store.steampowered.com",ct);
            if(store!=null)Browser111.CheckExpected154(store,id);
            var community=await Browser111.Probe154(core,"steamcommunity.com",ct);
            if(community!=null)Browser111.CheckExpected154(community,id);
            Add(n,check,store!=null&&community!=null?"PASS":store!=null||community!=null?"PARTIAL":"BLOCKED",store!=null&&community!=null?"BOTH_HOSTS":store!=null?"STORE_ONLY":community!=null?"COMMUNITY_ONLY":"IDENTITY_UNCONFIRMED");
            if(!read)return;
            check="library";
            if(store==null){Add(n,"library","BLOCKED","STORE_UNCONFIRMED");Add(n,"wallet","BLOCKED","STORE_UNCONFIRMED");return;}
            try{
                var owned=await Browser111.OwnedStore400(core,id,ct);
                Add(n,"library","PASS",owned.Count>0?"OWNERSHIP_VERIFIED":"EMPTY_LIBRARY_CONFIRMED");
            }
            catch(InvalidDataException){Add(n,"library","BLOCKED","EXPORT_UNCONFIRMED");}
            catch(SteamAccessException){Add(n,"library","BLOCKED","STEAM_ACCESS");}
            catch(OperationCanceledException){Add(n,"library","BLOCKED","TIMEOUT");}
            catch(Exception){Add(n,"library","FAIL","RUNTIME_ERROR");}
            check="wallet";
            var verified=await Browser111.Probe154(core,"store.steampowered.com",ct);
            if(verified==null){Add(n,"wallet","BLOCKED","STORE_UNCONFIRMED");return;}
            Browser111.CheckExpected154(verified,id);
            var at=DateTimeOffset.UtcNow;
            await WalletCapture390.Capture(core,id,ct);
            var wallet=WalletCapture390.Read(id);
            bool fresh=wallet!=null&&wallet.At>=at;
            string reason="WALLET_UNCONFIRMED";
            if(!fresh){
                var source=core.Source;
                await Browser111.RequireId(core,id,ct);
                if(source==core.Source&&Browser111.AccountPage154(source,"store.steampowered.com")){
                    using var shape=await Browser111.Read(core,"(()=>({label:!!(document.querySelector('#header_wallet_balance')?.innerText?.trim()||document.querySelector('.accountBalance')?.innerText?.trim()),currency:window.g_rgWalletInfo?.wallet_currency!=null}))()",ct);
                    await Browser111.RequireId(core,id,ct);
                    if(source==core.Source&&shape.RootElement.ValueKind==JsonValueKind.Object){
                        bool label=shape.RootElement.TryGetProperty("label",out var l)&&l.ValueKind==JsonValueKind.True;
                        bool currency=shape.RootElement.TryGetProperty("currency",out var c)&&c.ValueKind==JsonValueKind.True;
                        reason=!label&&!currency?"WALLET_FIELDS_ABSENT":!label?"WALLET_BALANCE_ABSENT":!currency?"WALLET_CURRENCY_UNCONFIRMED":"WALLET_PARSE_UNCONFIRMED";
                    }
                }
            }
            Add(n,"wallet",fresh?"PASS":"BLOCKED",fresh?"WALLET_VERIFIED":reason);
        }catch(OperationCanceledException){Add(n,check,"BLOCKED","TIMEOUT");}
        catch(SteamAccessException){Add(n,check,"BLOCKED","STEAM_ACCESS");}
        catch(Exception){Add(n,check,"FAIL","RUNTIME_ERROR");}
        finally{host.Content=null;}
    }
    static async Task Extra(Window host,int n,string id,CancellationToken ct)
    {
        using var web=new WebView2();host.Content=web;
        string check="inventory";
        async Task Run(string name,string service,Func<CancellationToken,Task<string>> action)
        {
            check=name;
            if(ct.IsCancellationRequested){Add(n,name,"BLOCKED","TIMEOUT");return;}
            if(SteamLimits121.IsBlocked(service)){Add(n,name,"BLOCKED","STEAM_COOLDOWN");return;}
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(100));
            try{Add(n,name,"PASS",await action(timeout.Token));}
            catch(OperationCanceledException){Add(n,name,"BLOCKED","TIMEOUT");}
            catch(SteamAccessException){Add(n,name,"BLOCKED","STEAM_ACCESS");}
            catch(InvalidDataException){Add(n,name,"BLOCKED","LIVE_DATA_UNCONFIRMED");}
            catch(JsonException){Add(n,name,"BLOCKED","LIVE_DATA_UNCONFIRMED");}
            catch(Exception){Add(n,name,"FAIL","RUNTIME_ERROR");}
        }
        try{
            var core=await Browser111.Init(web,id).WaitAsync(ct);
            async Task<JsonElement> ReadJson(string url,Func<string,bool> valid,CancellationToken token){
                SteamLimits121.ThrowIfBlocked("steamcommunity.com");
                Browser111.CheckExpected154(await Browser111.Probe154(core,"steamcommunity.com",token)??"",id);
                await Task.Delay(5000,token);
                await Browser111.Navigate(core,url,token,recordLimits:true);
                var source=core.Source;
                if(!valid(source)||new Uri(source).Query!=new Uri(url).Query)throw new InvalidDataException("Unexpected response route");
                Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,token)??"",id);
                using var raw=await Browser111.Read(core,"document.querySelector('pre')?.innerText ?? document.body?.innerText ?? ''",token);
                Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,token)??"",id);
                if(core.Source!=source)throw new InvalidDataException("Response changed");
                token.ThrowIfCancellationRequested();
                using var json=JsonDocument.Parse(raw.RootElement.GetString()??"");return json.RootElement.Clone();
            }
            await Run("inventory","steamcommunity.com",async token=>{
                using var parser=new SteamParser();
                var at=DateTimeOffset.UtcNow;
                var inv=await parser.Inventory151(id,token,async(cursor,pageToken)=>{
                    if(cursor!=null&&!cursor.All(char.IsAsciiDigit))throw new InvalidDataException("Invalid inventory cursor");
                    string url=$"https://steamcommunity.com/inventory/{id}/753/6?l=english&count=2000"+(cursor==null?"":"&start_assetid="+cursor);
                    return await ReadJson(url,source=>SteamWebPages.InventoryJson(source,id,753),pageToken);
                },forceRefresh:true,appId:753);
                if(inv.At<at)throw new InvalidDataException("Stale snapshot");
                return inv.Rows.Length==0?"EMPTY_INVENTORY_VERIFIED":"INVENTORY_VERIFIED";
            });
            check="achievements";
            if(ct.IsCancellationRequested||SteamLimits121.IsBlocked("store.steampowered.com")||SteamLimits121.IsBlocked("steamcommunity.com"))Add(n,check,"BLOCKED",ct.IsCancellationRequested?"TIMEOUT":"STEAM_COOLDOWN");
            else{
                using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
                limit.CancelAfter(TimeSpan.FromSeconds(110));
                try{
                    var owned=await Browser111.OwnedStore400(core,id,limit.Token);
                    if(owned.Count==0)Add(n,check,"BLOCKED","NO_OWNED_GAMES");
                    else{
                        var games=owned.Select(app=>new OwnedGame111(app,"Verified ownership")).ToArray();
                        var candidates=GlobalAudit400.AchievementCandidates(games,new Dictionary<int,decimal?>());
                        bool confirmed=false;
                        foreach(var appId in candidates){
                            SteamLimits121.ThrowIfBlocked("steamcommunity.com");
                            await Task.Delay(3000,limit.Token);
                            try{var progress=await Achievement303.BrowserProgress(core,id,appId,limit.Token);
                                if(progress.Total>0&&progress.Earned>=0&&progress.Earned<=progress.Total){confirmed=true;break;}
                            }catch(InvalidDataException){}
                        }
                        Add(n,check,confirmed?"PASS":"BLOCKED",confirmed?"ACHIEVEMENTS_VERIFIED":"NO_VERIFIED_ACHIEVEMENTS");
                    }
                }catch(OperationCanceledException){Add(n,check,"BLOCKED","TIMEOUT");}
                catch(SteamAccessException){Add(n,check,"BLOCKED","STEAM_ACCESS");}
                catch(InvalidDataException){Add(n,check,"BLOCKED","LIVE_DATA_UNCONFIRMED");}
                catch(JsonException){Add(n,check,"BLOCKED","LIVE_DATA_UNCONFIRMED");}
                catch(Exception){Add(n,check,"FAIL","RUNTIME_ERROR");}
            }
            // Public quotation in an explicitly selected currency, not the wallet currency.
            // Exactly one account slot runs this probe; no order is submitted.
            if(n==1)await Run("market","steamcommunity.com",async token=>{
                using var parser=new SteamParser();
                var book=await parser.OrderDepth280("Mann Co. Supply Crate Key","US","USD",1,token,440,
                    authenticatedRead:async(url,t)=>JsonDocument.Parse((await ReadJson(url,source=>Browser111.Page(source,"steamcommunity.com","/market/orderbook"),t)).GetRawText()));
                if(book.Top.Currency!="USD"||book.Bids.Length==0||book.Asks.Length==0)throw new InvalidDataException("Unconfirmed order book");
                return "EXPLICIT_USD_BOOK_VERIFIED";
            });
        }catch(OperationCanceledException){if(!Rows.Any(r=>r.Account==n&&r.Check==check))Add(n,check,"BLOCKED","TIMEOUT");}
        catch(SteamAccessException){if(!Rows.Any(r=>r.Account==n&&r.Check==check))Add(n,check,"BLOCKED","STEAM_ACCESS");}
        catch(Exception){if(!Rows.Any(r=>r.Account==n&&r.Check==check))Add(n,check,"FAIL","RUNTIME_ERROR");}
        finally{host.Content=null;}
    }
    [STAThread] public static void Main(string[] args)
    {
        var credentials=Enumerable.Range(1,4).ToDictionary(n=>n,Take);
        if(args.Length!=2||!Guid.TryParseExact(args[0],"N",out _)){Environment.ExitCode=2;return;}
        bool complete=false;
        try{
            Audit301.Setup(args[0]);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var host=new Window{Title="Private CI Steam audit",Width=1000,Height=800,ShowInTaskbar=false};
            app.DispatcherUnhandledException+=(_,e)=>{e.Handled=true;Add(0,"runner","FAIL","RUNTIME_ERROR");app.Shutdown(1);};
            host.Loaded+=async(_,_)=>{
                using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(28));var ct=timeout.Token;
                try{
                    var signed=new Dictionary<int,string>();
                    bool restricted=false;
                    foreach(var n in Enumerable.Range(1,4)){
                        if(restricted||SteamLimits121.IsBlocked("store.steampowered.com")){
                            Add(n,"login","BLOCKED","STEAM_COOLDOWN");continue;
                        }
                        if(ct.IsCancellationRequested){Add(n,"login","BLOCKED","TIMEOUT");continue;}
                        using var attempt=CancellationTokenSource.CreateLinkedTokenSource(ct);
                        attempt.CancelAfter(TimeSpan.FromMinutes(3));
                        var accountHost=new Window{Title="Private CI Steam audit",Width=1000,Height=800,ShowInTaskbar=false};
                        accountHost.Show();
                        try{
                            var id=await Login(accountHost,n,credentials[n],attempt.Token);
                            if(id!=null)signed.Add(n,id);
                        }finally{accountHost.Close();host.Activate();}
                        restricted=Rows.Any(r=>r.Account==n&&r.Check=="login"&&r.Reason=="STEAM_LOGIN_RESTRICTED");
                        if(n<4&&!ct.IsCancellationRequested)await Task.Delay(1500,ct);
                    }
                    bool unique=signed.Values.Distinct(StringComparer.Ordinal).Count()==signed.Count;
                    bool distinct=unique&&signed.Values.Select(SteamSession126.Folder).Distinct(StringComparer.OrdinalIgnoreCase).Count()==signed.Count;
                    Add(0,"isolation",!distinct?"FAIL":signed.Count==4?"PASS":signed.Count>=2?"PARTIAL":"BLOCKED",
                        !distinct?"SAME_IDENTITY_OR_PROFILE":signed.Count==4?"DISTINCT_PROFILES":signed.Count>=2?"PARTIAL_DISTINCT_PROFILES":"TWO_IDENTITIES_REQUIRED");
                    // Duplicate identities may have overwritten profile mappings: never test an ambiguous mapping.
                    if(distinct){
                        foreach(var account in signed){
                            using var readTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                            readTimeout.CancelAfter(TimeSpan.FromMinutes(2));
                            await Restore(host,account.Key,account.Value,readTimeout.Token,true);
                        }
                        if(signed.Count>=2){
                            // Revisit every distinct profile after accessing other profiles.
                            foreach(var account in signed){
                                using var switchTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
                                switchTimeout.CancelAfter(TimeSpan.FromSeconds(100));
                                await Restore(host,account.Key,account.Value,switchTimeout.Token,false);
                            }
                        }
                    }
                    // Preserve the previously accepted session checks before additional network probes.
                    if(distinct){
                        foreach(var account in signed)await Extra(host,account.Key,account.Value,ct);
                    }
                    complete=true;
                }catch(Exception){Add(0,"runner","FAIL","RUNTIME_ERROR");}
                finally{host.Content=null;app.Shutdown();}
            };
            app.Run(host);
        }catch(Exception){Add(0,"runner","FAIL","RUNTIME_ERROR");}
        finally{try{File.WriteAllText(args[1],JsonSerializer.Serialize(new{schema=1,completed=complete,results=Rows.ToArray()}));}catch{complete=false;}}
        Environment.ExitCode=complete&&!Rows.Any(r=>r.State=="FAIL")?0:1;
    }
}
