using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;

// Only a local mapping from verified SteamID to a WebView2 directory is stored.
// The browser owns credentials. Only a validated SteamID prefix may be read in memory for verification.
internal static class SteamSession126
{
    static readonly Dictionary<string,Task<CoreWebView2Environment>> environments152=new(StringComparer.OrdinalIgnoreCase);
    internal static async Task<CoreWebView2Environment> Environment152(string folder)
    {
        Task<CoreWebView2Environment> pending;
        lock(environments152){if(!environments152.TryGetValue(folder,out var existing))environments152[folder]=pending=CoreWebView2Environment.CreateAsync(userDataFolder:folder);else pending=existing;}
        try{return await pending;}catch{lock(environments152){if(environments152.TryGetValue(folder,out var active)&&ReferenceEquals(active,pending))environments152.Remove(folder);}throw;}
    }
    static string Root=>Audit301.PathFor("SteamCardProfitScanner-WebView2");
    static readonly object mappingGate200=new();
    static string Mapping(string id)=>Path.Combine(Root,"session-mappings126",id+".txt");
    internal static bool ValidNewProfile(string? name)=>name!=null&&name.StartsWith("session-",StringComparison.Ordinal)&&Guid.TryParseExact(name[8..],"N",out _);
    internal static string Folder(string id)
    {
        lock(mappingGate200)return FolderLocked200(id);
    }
    static string FolderLocked200(string id)
    {
        if(id=="guest")return Path.Combine(Root,id);
        if(!SteamIdentity142.Valid(id))throw new InvalidDataException("Некорректный SteamID.");
        var mapping=Mapping(id);
        if(File.Exists(mapping))
        {
            var name=File.ReadAllText(mapping).Trim();
            if(!ValidNewProfile(name))throw new InvalidDataException("Некорректная привязка браузерной сессии.");
            EnsureUnique200(Path.GetDirectoryName(mapping)!,id,name);
            return Path.Combine(Root,name);
        }
        // Preserve existing profiles from v1.2.5 and earlier.
        return Path.Combine(Root,id);
    }
    internal static string NewName()=>"session-"+Guid.NewGuid().ToString("N");
    internal static string NewFolder(string name)=>ValidNewProfile(name)?Path.Combine(Root,name):throw new InvalidDataException("Некорректный профиль браузера.");
    internal static void EnsureUnique200(string folder,string id,string name)
    {
        if(!Directory.Exists(folder))return;
        foreach(var path in Directory.EnumerateFiles(folder,"*.txt",SearchOption.TopDirectoryOnly)){
            var other=Path.GetFileNameWithoutExtension(path);
            if(other!=id&&SteamIdentity142.Valid(other)&&string.Equals(File.ReadAllText(path).Trim(),name,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Профиль WebView2 уже привязан к другому аккаунту. Требуется новый вход.");
        }
    }
    internal static void Bind(string id,string name)
    {
        lock(mappingGate200)BindLocked200(id,name);
    }
    static void BindLocked200(string id,string name)
    {
        if(!SteamIdentity142.Valid(id)||!ValidNewProfile(name))throw new InvalidDataException("Некорректная привязка браузерной сессии.");
        var path=Mapping(id);Directory.CreateDirectory(Path.GetDirectoryName(path)!);EnsureUnique200(Path.GetDirectoryName(path)!,id,name);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllText(temp,name);File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static bool IsCallback(string? url,string? expected)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var actual)||!Uri.TryCreate(expected,UriKind.Absolute,out var back))return false;
        return actual.Scheme==Uri.UriSchemeHttp&&back.Scheme==Uri.UriSchemeHttp&&actual.Host=="127.0.0.1"&&back.Host=="127.0.0.1"&&actual.Port==back.Port&&actual.AbsolutePath==back.AbsolutePath&&actual.UserInfo.Length==0&&actual.Fragment.Length==0;
    }
}

internal sealed record SharedLogin143(string Id,bool Community,bool Store);

public sealed partial class MainWindow
{
    async Task<SharedLogin143> SignInShared126(CancellationToken ct,string? preferred=null,string? target320=null,bool allowSwitch320=true)
    {
        using var loginLease160=SessionCoordinator160.Enter();
        const string add="Добавить новый аккаунт";
        // Only accounts explicitly saved by this application after a verified login.
        var known=AccountData110.Accounts();
        string? expected=target320;
        if(!allowSwitch320&&preferred!=null){expected=preferred;}
        if(expected==null)
        {
            var picker=new Window{Owner=this,Title="Выбор аккаунта Steam",Width=470,Height=220,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=Brush("#101B28"),Foreground=Brush("#E4EDF6")};
            var p=new StackPanel{Margin=new Thickness(14)};picker.Content=p;
            p.Children.Add(new TextBlock{Text="Выберите сохранённый SteamID или новый аккаунт. Существующая веб-сессия будет использована повторно.",TextWrapping=TextWrapping.Wrap});
            var choices=new ComboBox{ItemsSource=known.Append(add).ToArray(),SelectedItem=preferred!=null&&known.Contains(preferred)?preferred:known.Length>0?known[0]:add,Margin=new Thickness(0,10,0,10)};p.Children.Add(choices);
            var buttons=new WrapPanel();p.Children.Add(buttons);
            buttons.Children.Add(Button("Продолжить",()=>{expected=choices.SelectedItem as string;picker.DialogResult=true;}));
            buttons.Children.Add(Button("Отмена",()=>picker.DialogResult=false));
            if(picker.ShowDialog()!=true)throw new OperationCanceledException("Вход отменён.");
            if(expected==add)expected=null;
        }
        ct.ThrowIfCancellationRequested();
        if(expected!=null&&(!SteamIdentity142.Valid(expected)||!known.Contains(expected,StringComparer.Ordinal)))throw new InvalidDataException("Некорректный выбранный SteamID.");
        string? fresh=expected==null?SteamSession126.NewName():null;
        string folder=fresh!=null?SteamSession126.NewFolder(fresh):SteamSession126.Folder(expected!);
        using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(ct);
        // Capture the token once. UI event continuations may finish after the
        // window has closed and the source has been disposed.
        var token=lifetime.Token;
        var w=new Window{Owner=Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.IsActive)??this,Title="Вход в Steam — общая сессия приложения",Width=920,Height=760,MinWidth=620,MinHeight=460,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Brush("#101B28"),Foreground=Brush("#E4EDF6")};
        var root=new DockPanel();w.Content=root;
        var header=new StackPanel{Margin=new Thickness(10)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
        header.Children.Add(new TextBlock{Text="Войдите на официальной странице Steam. После подтверждения эта сессия будет общей для всех веб-инструментов программы.",TextWrapping=TextWrapping.Wrap});
        var address=new TextBlock{Text="Проверка сохранённого входа…",TextWrapping=TextWrapping.Wrap};header.Children.Add(address);
        var bar=new WrapPanel();header.Children.Add(bar);
        var web=new WebView2();root.Children.Add(web);
        bool closed=false,checking=true,waiting=false;
        var done=new TaskCompletionSource<SharedLogin143>(TaskCreationOptions.RunContinuationsAsynchronously);
        w.Closed+=(_,_)=>{closed=true;waiting=false;if(!done.Task.IsCompletedSuccessfully)lifetime.Cancel();web.Dispose();};
        bar.Children.Add(Button("Отмена",()=>w.Close()));
        w.Show();
        try
        {
            var env=await SteamSession126.Environment152(folder).WaitAsync(TimeSpan.FromSeconds(35),token);
            await web.EnsureCoreWebView2Async(env).WaitAsync(TimeSpan.FromSeconds(35),token);
            token.ThrowIfCancellationRequested();
            var core=web.CoreWebView2;
            core.Settings.IsPasswordAutosaveEnabled=false;core.Settings.IsGeneralAutofillEnabled=false;core.Settings.IsWebMessageEnabled=false;core.Settings.AreDevToolsEnabled=false;core.Settings.AreHostObjectsAllowed=false;
            core.NavigationStarting+=(_,e)=>{if(!SteamWebPages.Allowed(e.Uri)){e.Cancel=true;if(!closed)address.Text="Внешний переход заблокирован.";}};
            core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(!closed&&SteamWebPages.Allowed(e.Uri))core.Navigate(e.Uri);};
            string? selected=expected;bool community=false,store=false;
            async Task VerifyBoth()
            {
                community=false;store=false;
                token.ThrowIfCancellationRequested();
                address.Text="Проверка входа в сообщество Steam…";
                var c=await Browser111.Probe154(core,"steamcommunity.com",token);
                if(c!=null){if(selected!=null)Browser111.CheckExpected154(c,selected);selected=c;}
                community=c!=null;
                token.ThrowIfCancellationRequested();
                address.Text="Проверка входа в магазин Steam…";
                var st=await Browser111.Probe154(core,"store.steampowered.com",token);
                if(st!=null){if(selected!=null)Browser111.CheckExpected154(st,selected);selected=st;}
                store=st!=null;
                if(st!=null)await WalletCapture390.Capture(core,st,token);
                token.ThrowIfCancellationRequested();
            }
            void FinishIfVerified(bool partial)
            {
                if(selected==null||(!community&&!store)||(!partial&&!(community&&store)&&!(community&&SteamLimits121.IsBlocked("store.steampowered.com"))&&!(store&&SteamLimits121.IsBlocked("steamcommunity.com"))))return;
                done.TrySetResult(new SharedLogin143(selected,community,store));
            }
            void Explain()
            {
                if(closed)return;
                address.Text=$"Сообщество: {(community?"подтверждено":"не подтверждено")} • магазин: {(store?"подтверждено":"не подтверждено")}. Завершите вход в недоступном сервисе или используйте подтверждённую часть сессии.";
            }
            void OpenLogin(string host)
            {
                if(closed||checking||done.Task.IsCompleted)return;
                if(SteamLimits121.IsBlocked(host)){address.Text=$"{host}: действует пауза Steam до {SteamLimits121.BlockedUntil(host)?.ToLocalTime():g}.";return;}
                waiting=true;address.Text="Выполните вход на странице Steam; затем дождитесь проверки или нажмите «Проверить вход».";
                core.Navigate(host=="steamcommunity.com"?"https://steamcommunity.com/login/home/?goto=%2Fmy%2F":"https://store.steampowered.com/login/?redir=account%2F");
            }
            async Task Check(bool automatic)
            {
                if(closed||checking||done.Task.IsCompleted||token.IsCancellationRequested)return;
                checking=true;
                try{
                    if(automatic){
                        if(!SteamIdentity142.Trusted(core.Source))return;
                        var found=await Browser111.ReadIdentity154(core,token);
                        if(found==null)return;
                        if(selected!=null)Browser111.CheckExpected154(found,selected);
                    }
                    waiting=false;
                    await VerifyBoth();
                    FinishIfVerified(false);
                    if(!done.Task.IsCompleted)Explain();
                }catch(OperationCanceledException)when(token.IsCancellationRequested){ }
                catch(Exception e){community=false;store=false;if(!closed&&!token.IsCancellationRequested){address.Text="Вход не подтверждён: "+e.Message;Stability130.Report(e,"SharedLoginCheck154");}}
                finally{checking=false;}
            }
            bar.Children.Add(Button("Вход в сообщество",()=>OpenLogin("steamcommunity.com")));
            bar.Children.Add(Button("Вход в магазин",()=>OpenLogin("store.steampowered.com")));
            bar.Children.Add(ButtonAsync155("Проверить вход",async()=>await Check(false)));
            bar.Children.Add(Button("Продолжить с подтверждённой сессией",()=>{if(!checking){FinishIfVerified(true);if(!done.Task.IsCompleted)address.Text="Сначала подтвердите хотя бы один сервис Steam.";}}));
            core.NavigationCompleted+=async(_,e)=>{if(waiting&&!checking&&!closed){SteamLimits121.RecordBrowserResponse(core.Source,e.HttpStatusCode);if((e.HttpStatusCode is 403 or 429 or 503)&&Uri.TryCreate(core.Source,UriKind.Absolute,out var uri)){waiting=false;address.Text=SteamLimits121.Failure(uri,e.HttpStatusCode).Message;return;}if(e.IsSuccess)await Check(true);}};
            // Steam OpenID only proves an identifier and introduces a separate
            // localhost callback. Use the actual authenticated web profile instead.
            try{await VerifyBoth();FinishIfVerified(false);}catch(Exception e)when(!token.IsCancellationRequested){community=false;store=false;address.Text="Сохранённый вход не подтверждён: "+e.Message;Stability130.Report(e,"SharedLoginRestore154");}
            checking=false;
            if(!done.Task.IsCompleted){
                if(!community&&!SteamLimits121.IsBlocked("steamcommunity.com"))OpenLogin("steamcommunity.com");
                else if(!store&&!SteamLimits121.IsBlocked("store.steampowered.com"))OpenLogin("store.steampowered.com");
                else Explain();
            }
            var verified=await done.Task.WaitAsync(token);
            token.ThrowIfCancellationRequested();
            if(fresh!=null)SteamSession126.Bind(verified.Id,fresh);
            return verified;
        }
        finally{if(!closed)w.Close();}
    }
}
