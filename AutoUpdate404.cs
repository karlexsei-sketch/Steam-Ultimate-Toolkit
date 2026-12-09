using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SteamCardProfitScanner;

// Publisher-controlled channel. No Steam credentials, cookies, redirects or execution of downloaded scripts.
// The independently pinned RSA key is the trust root; latest.json is only a download hint.
internal static class AutoUpdate404
{
    internal sealed record Settings(string BaseUrl,string PublicKey,string Fingerprint,bool AutoActivate=false);
    internal sealed record Ready(string Release,string Sha256,string Directory,DateTimeOffset At,bool OfflinePassed=false);
    internal sealed record State(string Status,string? Release,DateTimeOffset At);
    internal sealed record ActiveRelease(Ready Candidate,Settings Trust);
    const string ConfigFile="update-channel404.json",ReadyFile="update-ready404.json",StateFile="update-state404.json",QuarantineFile="update-quarantine404.json",ActiveFile="update-active404.json";
    internal const string PublisherPublicKey = """
-----BEGIN PUBLIC KEY-----
MIIBojANBgkqhkiG9w0BAQEFAAOCAY8AMIIBigKCAYEAuyFW5JTv2fJgoWrrnJq7
U6/5sVmlA34e4qeyoeOxWrjVVvziy3zAIoEQcTBoxJ1VgBVo8YZ5mRqvAyw6yV+T
5rAqab1aEsqwYvpLk9C7zobXsnac3RczgYVmub+0b8qXa5l1ZSWLFkCMgxzVyPJN
M57vyOHUbIGCsqVZeeNv6/FfxnwXK1jtO4erpvaHQk3FsB6/+4kI7369PDqcu5wj
Mutg6cJkbvOp9FRYLpzX1Ol8BrgeiZme8R9xsmD0lxQ4rRHPzq95E8ZKFUapyF+a
fpgH8o1st701uNopmqwdhUFI4bmf9vl1DKG6k0w33pjrpAv3nT2+UgtmInw7S5+2
MvDa6sQlOp198bhv1Ph29ZI2KgReDRX4V0JindnfTgIY7wXvpgNm54a9aPDC/XuV
TBGAO/gYbDdJadsJxJJNLRxhRbWLsQzNJG/ZxPJ+zEh/dkkTwXWMUnyd1luumf6b
KKvfitxI7wDdzrQot9j0UgLSKZ2PbFCiOWJVo1VXNVhVAgMBAAE=
-----END PUBLIC KEY-----
""";
    internal const string PublisherFingerprint="186FF9CA0159646BE25EDB39DB967592CC9A93686B9BF20D357D83D81BA24231";
    internal const string PublisherChannel="https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/releases/latest/download/";
    const string PublisherReleasePath="/karlexsei-sketch/Steam-Ultimate-Toolkit/releases/";
    static bool IsPublisherRedirect(Uri origin,Uri target)
    {
        if(origin.Scheme!=Uri.UriSchemeHttps||origin.Host!="github.com"||!origin.IsDefaultPort||origin.UserInfo.Length!=0||origin.Query.Length!=0||origin.Fragment.Length!=0)return false;
        string asset=Path.GetFileName(origin.AbsolutePath);
        if(asset is not ("latest.json" or "release.zip" or "release.sig")||origin.AbsolutePath!=PublisherReleasePath+"latest/download/"+asset)return false;
        if(!target.IsAbsoluteUri||target.Scheme!=Uri.UriSchemeHttps||!target.IsDefaultPort||target.UserInfo.Length!=0||target.Fragment.Length!=0||target.IsLoopback)return false;
        if(target.Host is "release-assets.githubusercontent.com" or "objects.githubusercontent.com" or "github-releases.githubusercontent.com")return true;
        if(target.Host!="github.com"||target.Query.Length!=0)return false;
        string prefix=PublisherReleasePath+"download/";
        if(!target.AbsolutePath.StartsWith(prefix,StringComparison.Ordinal))return false;
        string[] parts=target.AbsolutePath[prefix.Length..].Split('/');
        return parts.Length==2&&parts[1]==asset&&System.Text.RegularExpressions.Regex.IsMatch(parts[0],@"\Av?[0-9]{1,9}\.[0-9]{1,9}\.[0-9]{1,9}(?:-RC[1-9][0-9]{0,8})?\z");
    }
    static async Task<HttpResponseMessage> FetchResponse(Uri origin,CancellationToken ct)
    {
        var current=origin;
        for(int hop=0;hop<=3;hop++)
        {
            using var request=new HttpRequestMessage(HttpMethod.Get,current);
            var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false);
            if((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308))return response;
            try
            {
                if(hop==3||response.Headers.Location is not Uri location||!Uri.TryCreate(current,location,out var target)||!IsPublisherRedirect(origin,target))
                    throw new InvalidDataException("Недопустимое перенаправление канала обновлений.");
                current=target;
            }
            finally{response.Dispose();}
        }
        throw new InvalidDataException("Слишком много перенаправлений.");
    }
    const long MaximumArchive=500_000_000;
    static readonly SemaphoreSlim gate=new(1,1);
    static readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=System.Threading.Timeout.InfiniteTimeSpan};
    static string Root=>Path.Combine(LocalState.Folder,"updates404");
    internal static Settings? Config()=>LocalState.Read<Settings>(ConfigFile);
    internal static State? Last()=>LocalState.Read<State>(StateFile);
    static Uri Channel(string url)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme!=Uri.UriSchemeHttps||!u.IsDefaultPort||u.UserInfo.Length!=0||u.Query.Length!=0||u.Fragment.Length!=0||!u.AbsolutePath.EndsWith('/')||u.IsLoopback)
            throw new InvalidDataException("Нужен HTTPS-адрес каталога публикации без параметров, с / в конце.");
        return u;
    }
    internal static void Validate(Settings settings)
    {
        _=Channel(settings.BaseUrl);
        if(settings.PublicKey.Length>65536||settings.PublicKey.Contains("PRIVATE KEY",StringComparison.OrdinalIgnoreCase)||!(settings.PublicKey.Contains("-----BEGIN PUBLIC KEY-----",StringComparison.Ordinal)||settings.PublicKey.Contains("-----BEGIN RSA PUBLIC KEY-----",StringComparison.Ordinal))||settings.Fingerprint.Length!=64||!settings.Fingerprint.All(Uri.IsHexDigit)||!PluginCenter260.PublicKeyFingerprint(settings.PublicKey).Equals(settings.Fingerprint,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Не совпадает независимый отпечаток публичного ключа.");
    }
    internal static void Save(Settings settings){Validate(settings);var previous=Config();LocalState.Write(ConfigFile,settings);if(previous?.Fingerprint!=settings.Fingerprint||previous?.BaseUrl!=settings.BaseUrl)LocalState.Write<Ready?>(ReadyFile,null);}
    internal static void Disable(){LocalState.Write<Settings?>(ConfigFile,null);}
    static async Task Fetch(Uri uri,string path,long limit,CancellationToken ct)
    {
        using var response=await FetchResponse(uri,ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength is long expected&&(expected<=0||expected>limit))throw new InvalidDataException("Недопустимый размер обновления.");
        using var source=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var target=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true);
        byte[] buffer=new byte[65536];long total=0;int read;
        while((read=await source.ReadAsync(buffer.AsMemory(),ct).ConfigureAwait(false))!=0){total+=read;if(total>limit)throw new InvalidDataException("Превышен допустимый размер обновления.");await target.WriteAsync(buffer.AsMemory(0,read),ct).ConfigureAwait(false);}
        if(total==0||response.Content.Headers.ContentLength is long size&&size!=total)throw new InvalidDataException("Неполная загрузка обновления.");
    }
    static string ReadHint(string path)
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        var r=doc.RootElement;
        if(r.ValueKind!=JsonValueKind.Object||r.GetProperty("schema").GetInt32()!=1)throw new InvalidDataException("Неизвестная схема канала.");
        var version=r.GetProperty("release").GetString()??"";
        // Also validates the version syntax; no file paths or URLs are taken from the hint.
        _=SignedRelease390.Newer(version,"0.0.0");return version;
    }
    static void SafeDelete(string root)
    {
        if(!Directory.Exists(root))return;
        var pending=new Stack<string>();pending.Push(root);
        while(pending.Count!=0){var dir=pending.Pop();if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Небезопасный временный каталог.");foreach(var file in Directory.EnumerateFileSystemEntries(dir)){var attr=File.GetAttributes(file);if((attr&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка во временном каталоге.");if((attr&FileAttributes.Directory)!=0)pending.Push(file);}}
        Directory.Delete(root,true);
    }
    static bool SafeEntry(string path)=>File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
    static bool SafeDir(string path)=>Directory.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
    internal static string? ReadyDirectory()
    {
        var state=LocalState.Read<Ready>(ReadyFile);var config=Config();
        return state==null||config==null?null:VerifyReady(state,config);
    }
    static string? VerifyReady(Ready state,Settings config)
    {
        if(!state.OfflinePassed)return null;
        Validate(config);
        if(!SignedRelease390.Newer(state.Release,SignedRelease390.Current()))return null;
        var folder=Path.Combine(Root,state.Release+"-"+state.Sha256);
        if(state.Sha256.Length!=64||!state.Sha256.All(Uri.IsHexDigit)||!string.Equals(folder,state.Directory,StringComparison.OrdinalIgnoreCase)||!SafeDir(Root)||!SafeDir(folder))return null;
        var zip=Path.Combine(folder,"release.zip");var sig=Path.Combine(folder,"release.sig");
        if(!SafeEntry(zip)||!SafeEntry(sig)||new FileInfo(sig).Length>16384||new FileInfo(zip).Length>MaximumArchive)return null;
        var hash=PluginCenter260.VerifyArchive(zip,config.PublicKey,File.ReadAllBytes(sig),config.Fingerprint);
        if(!hash.Equals(state.Sha256,StringComparison.OrdinalIgnoreCase)||SignedRelease390.Inspect(zip,hash,SignedRelease390.Current())!=state.Release)return null;
        return folder;
    }
    internal static async Task<State> Check(CancellationToken ct)
    {
        if(!await gate.WaitAsync(0,ct).ConfigureAwait(false))return new("BUSY",null,DateTimeOffset.UtcNow);
        string? work=null;string? version=null;
        State Result(string status){var s=new State(status,version,DateTimeOffset.UtcNow);LocalState.Write(StateFile,s);return s;}
        try{
            var config=Config();if(config==null)return Result("DISABLED");Validate(config);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromMinutes(8));var token=timeout.Token;
            var channel=Channel(config.BaseUrl);Directory.CreateDirectory(Root);
            if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)throw new IOException("Небезопасный каталог обновлений.");
            work=Path.Combine(Root,"pending-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);
            var hint=Path.Combine(work,"latest.json");await Fetch(new Uri(channel,"latest.json"),hint,16384,token).ConfigureAwait(false);version=ReadHint(hint);
            if(!SignedRelease390.Newer(version,SignedRelease390.Current()))return Result("CURRENT");
            var active=LocalState.Read<ActiveRelease>(ActiveFile);
            if(active!=null&&!SignedRelease390.Newer(version,active.Candidate.Release))return Result("CURRENT");
            var previous=LocalState.Read<Ready>(ReadyFile);
            if(previous!=null&&!SignedRelease390.Newer(version,previous.Release)){
                string? oldFolder=null;try{oldFolder=VerifyReady(previous,config);}catch{}
                if(oldFolder!=null){version=previous.Release;return Result(IsQuarantined(previous.Sha256)?"ACTIVATION_FAILED":"READY");}
            }
            var zip=Path.Combine(work,"release.zip");var signature=Path.Combine(work,"release.sig");
            await Fetch(new Uri(channel,"release.sig"),signature,16384,token).ConfigureAwait(false);
            await Fetch(new Uri(channel,"release.zip"),zip,MaximumArchive,token).ConfigureAwait(false);
            var hash=PluginCenter260.VerifyArchive(zip,config.PublicKey,File.ReadAllBytes(signature),config.Fingerprint);
            if(SignedRelease390.Inspect(zip,hash,SignedRelease390.Current())!=version)throw new InvalidDataException("Версия подписанного архива отличается от канала.");
            // Extract to an isolated directory and execute the signed candidate's existing offline test entry point.
            // The audit ID forces a new temporary profile; Steam credentials and installed files are not passed to it.
            var payload=Path.Combine(work,"payload");ReleaseBackup.ExtractVerified(zip,hash,payload);
            SignedRelease390.VerifyExtractedApp(zip,Path.Combine(payload,"app"),hash);
            await TestCandidate(Path.Combine(payload,"app","SteamCardProfitScanner.exe"),version,token).ConfigureAwait(false);
            SignedRelease390.VerifyExtractedApp(zip,Path.Combine(payload,"app"),hash);
            var dest=Path.Combine(Root,version+"-"+hash);token.ThrowIfCancellationRequested();
            if(Config()!=config)throw new InvalidOperationException("Канал изменён во время проверки.");
            if(Directory.Exists(dest)){
                if(!SafeDir(dest)||!SafeDir(Path.Combine(dest,"payload")))throw new InvalidDataException("Небезопасная существующая версия.");
                var oldZip=Path.Combine(dest,"release.zip");var oldSig=Path.Combine(dest,"release.sig");
                if((File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0||new FileInfo(oldSig).Length>16384||new FileInfo(oldZip).Length>MaximumArchive||PluginCenter260.VerifyArchive(oldZip,config.PublicKey,File.ReadAllBytes(oldSig),config.Fingerprint)!=hash||SignedRelease390.Inspect(oldZip,hash,SignedRelease390.Current())!=version)throw new InvalidDataException("Существующая копия повреждена.");
                SignedRelease390.VerifyExtractedApp(oldZip,Path.Combine(dest,"payload","app"),hash);
            }else{Directory.Move(work,dest);work=null;}
            LocalState.Write(ReadyFile,new Ready(version,hash,dest,DateTimeOffset.UtcNow,true));return Result("READY");
        }catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
        catch(Exception){return Result("CHECK_FAILED");}
        finally{try{if(work!=null)SafeDelete(work);}finally{gate.Release();}}
    }
    static async Task TestCandidate(string exe,string release,CancellationToken ct)
    {
        var id=Guid.NewGuid().ToString("N");var root=Path.Combine(Path.GetTempPath(),"SCPS-audit-"+id);
        if(Directory.Exists(root)||File.Exists(root))throw new IOException("Временный каталог теста уже существует.");
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(exe)!};
        start.ArgumentList.Add("--audit-offline");start.ArgumentList.Add(id);
        using var child=Process.Start(start)??throw new IOException("Не удалось запустить проверку обновления.");
        try{
            await child.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            var report=Path.Combine(root,"selftest.txt");
            if(child.ExitCode!=0||!File.Exists(report)||new FileInfo(report).Length>2_000_000)throw new InvalidDataException("Обновление не прошло автономные тесты.");
            string line=File.ReadLines(report).FirstOrDefault()??"";
            var match=System.Text.RegularExpressions.Regex.Match(line,@"\APASS: ([1-9][0-9]*)/([1-9][0-9]*) offline groups v([0-9]+\.[0-9]+\.[0-9]+)\z");
            if(!match.Success||match.Groups[1].Value!=match.Groups[2].Value||match.Groups[3].Value!=release.Split('-')[0])throw new InvalidDataException("Отчёт автономного теста не подтверждён.");
        }finally{
            if(!child.HasExited){child.Kill(true);using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(10));await child.WaitForExitAsync(cleanup.Token).ConfigureAwait(false);}
            SafeDelete(root);
        }
    }
    // Activation is only at a normal restart, not during trading or scanning. The old binary is never overwritten.
    internal enum Activation { Continue, Redirected, AlreadyRunning }
    static string HealthPath(string id)=>Path.Combine(Root,"health-"+id+".ready");
    internal static void MarkHealthy(string id)
    {
        if(!Guid.TryParseExact(id,"N",out _))return;
        Directory.CreateDirectory(Root);if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)return;
        using var stream=new FileStream(HealthPath(id),FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        using var writer=new StreamWriter(stream);writer.Write(SignedRelease390.Current());
    }
    static string[] Quarantined()=>LocalState.Read<string[]>(QuarantineFile)??Array.Empty<string>();
    static bool IsQuarantined(string hash)=>Quarantined().Contains(hash,StringComparer.OrdinalIgnoreCase);
    static void Quarantine(string hash)=>LocalState.Write(QuarantineFile,Quarantined().Where(x=>x.Length==64).Append(hash).Distinct(StringComparer.OrdinalIgnoreCase).TakeLast(20).ToArray());
    internal static Activation TryActivate(Mutex single)
    {
        // Never interfere with an explicitly requested profile restore.
        if(File.Exists(Path.Combine(LocalState.Folder,"restore-v10.pending"))||Directory.Exists(Path.Combine(LocalState.Folder,"restore-v155.transaction")))return Activation.Continue;
        try{
            var config=Config();var staged=LocalState.Read<Ready>(ReadyFile);var active=LocalState.Read<ActiveRelease>(ActiveFile);
            // A disabled/reconfigured channel stops new downloads, not the last confirmed version.
            if(config is {AutoActivate:true}&&staged!=null&&staged.OfflinePassed&&SignedRelease390.Newer(staged.Release,SignedRelease390.Current())&&
                (active==null||SignedRelease390.Newer(staged.Release,active.Candidate.Release))&&!IsQuarantined(staged.Sha256)){
                var result=Launch(single,staged,config);if(result!=Activation.Continue)return result;
            }
            if(active!=null&&active.Candidate.OfflinePassed&&SignedRelease390.Newer(active.Candidate.Release,SignedRelease390.Current())&&!IsQuarantined(active.Candidate.Sha256))return Launch(single,active.Candidate,active.Trust);
        }catch(Exception){/* Corrupt update metadata cannot prevent the installed version from starting. */}
        return Activation.Continue;
    }
    static Activation Launch(Mutex single,Ready ready,Settings trust)
    {
        bool released=false;Process? child=null;string? health=null;
        try{
            var folder=VerifyReady(ready,trust);if(folder==null)throw new InvalidDataException("Обновление не подтверждено.");
            var zip=Path.Combine(folder,"release.zip");
            if(!SignedRelease390.AutomaticProfileCompatible(zip,ready.Sha256))return Activation.Continue;
            var payload=Path.Combine(folder,"payload");if(!SafeDir(payload))throw new InvalidDataException("Небезопасный каталог обновления.");
            var app=Path.Combine(payload,"app");SignedRelease390.VerifyExtractedApp(zip,app,ready.Sha256);
            var id=Guid.NewGuid().ToString("N");health=HealthPath(id);if(File.Exists(health))throw new IOException("Конфликт маркера запуска.");
            var start=new ProcessStartInfo(Path.Combine(app,"SteamCardProfitScanner.exe")){UseShellExecute=false,WorkingDirectory=app};
            start.ArgumentList.Add("--activate-update");start.ArgumentList.Add(id);
            // The child must acquire the same mutex; release only immediately before handoff.
            single.ReleaseMutex();released=true;
            child=Process.Start(start)??throw new IOException("Не удалось запустить обновление.");
            var watch=Stopwatch.StartNew();
            while(watch.Elapsed<TimeSpan.FromSeconds(45)&&!child.HasExited){
                if(SafeEntry(health)&&new FileInfo(health).Length<=128&&File.ReadAllText(health)==ready.Release){
                    if(!child.WaitForExit(2000)){
                        // Store the old trust root with the active version; rotating the channel does not downgrade it.
                        LocalState.Write(ActiveFile,new ActiveRelease(ready,trust));
                        try{LocalState.Write(StateFile,new State("ACTIVATED",ready.Release,DateTimeOffset.UtcNow));}catch{}
                        return Activation.Redirected;
                    }
                    break;
                }
                Thread.Sleep(200);
            }
            throw new IOException("Обновление не подтвердило запуск интерфейса.");
        }catch(Exception){
            // Quarantine this exact signed archive. The caller can still try the last confirmed version.
            // Do not revert or delete user data, since that could lose real account changes.
            try{Quarantine(ready.Sha256);LocalState.Write(StateFile,new State("ACTIVATION_FAILED",ready.Release,DateTimeOffset.UtcNow));}catch{}
            if(child!=null){try{if(!child.HasExited){child.Kill(true);child.WaitForExit(5000);}}catch{}}
            if(!released)return Activation.Continue;
            try{return single.WaitOne(TimeSpan.FromSeconds(5))?Activation.Continue:Activation.AlreadyRunning;}catch(AbandonedMutexException){return Activation.Continue;}
        }finally{child?.Dispose();if(health!=null){try{File.Delete(health);}catch{}}}
    }
    internal static void Tests()
    {
        if(PluginCenter260.PublicKeyFingerprint(PublisherPublicKey)!=PublisherFingerprint)throw new Exception("Publisher key mismatch");
        var official=new Uri(PublisherChannel+"release.zip");
        if(!IsPublisherRedirect(official,new Uri("https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/releases/download/v4.0.1-RC1/release.zip"))||
           !IsPublisherRedirect(official,new Uri("https://release-assets.githubusercontent.com/example?token=test")))throw new Exception("GitHub release redirect");
        foreach(var badRedirect in new[]{"http://release-assets.githubusercontent.com/a","https://evil.example/a","https://release-assets.githubusercontent.com.evil.example/a","https://github.com/another/project/releases/download/v4.0.1/release.zip","https://github.com/karlexsei-sketch/Steam-Ultimate-Toolkit/releases/download/v4.0.1/release.sig","https://release-assets.githubusercontent.com:8443/a"})
            if(IsPublisherRedirect(official,new Uri(badRedirect)))throw new Exception("Unsafe release redirect");
        if(IsPublisherRedirect(new Uri("https://example.invalid/release.zip"),new Uri("https://release-assets.githubusercontent.com/a")))throw new Exception("Custom channel redirect");
        foreach(var bad in new[]{"http://example.invalid/","https://example.invalid","https://example.invalid/a?x=1","https://example.invalid:8080/","https://localhost/","https://example.invalid/#x",new UriBuilder("https","example.invalid"){UserName="user"}.Uri.AbsoluteUri}){
            // A host root URL may be normalized by Uri to '/'; that canonical form is harmless.
            if(bad=="https://example.invalid")continue;
            try{_=Channel(bad);}catch(InvalidDataException){continue;}throw new Exception("Unsafe update channel");
        }
        if(Channel("https://example.invalid/releases/").AbsolutePath!="/releases/")throw new Exception("Update channel");
        var dir=Path.Combine(Path.GetTempPath(),"scps-update404-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try{var hint=Path.Combine(dir,"latest.json");File.WriteAllText(hint,"{\"schema\":1,\"release\":\"4.0.1-RC1\"}");if(ReadHint(hint)!="4.0.1-RC1")throw new Exception("Update hint");File.WriteAllText(hint,"{\"schema\":1,\"release\":\"../x\"}");try{_=ReadHint(hint);}catch(InvalidDataException){return;}throw new Exception("Unsafe release hint");}finally{SafeDelete(dir);}
    }
}

public sealed partial class MainWindow
{
    DispatcherTimer? autoUpdateTimer404;
    async Task CheckUpdates404()
    {
        if(Audit301.Active||GlobalAudit400.StartupRun!=null||AutoUpdate404.Config()==null||stabilityClose130.IsCancellationRequested)return;
        try{await Task.Run(()=>AutoUpdate404.Check(stabilityClose130.Token),stabilityClose130.Token);}catch(OperationCanceledException){}catch(Exception e){Stability130.Report(e,"AutoUpdate404");}
    }
    void InitAutoUpdate404()
    {
        if(Audit301.Active||GlobalAudit400.StartupRun!=null)return;
        autoUpdateTimer404=new DispatcherTimer{Interval=TimeSpan.FromHours(6)};
        autoUpdateTimer404.Tick+=async(_,_)=>await CheckUpdates404();autoUpdateTimer404.Start();
        bool first=false;Loaded+=async(_,_)=>{if(first)return;first=true;await CheckUpdates404();};
        Closed+=(_,_)=>autoUpdateTimer404?.Stop();
    }
    void UpdateChannel404()
    {
        var p=DetailPanel();Note10(p,"Канал издателя: автоматически проверяется при запуске и раз в 6 часов. Без доверенного ключа и адреса канал отключён. Подписанная версия проходит автономные тесты в отдельном профиле. При включённом автозапуске она запускается при следующем обычном старте; старая версия сохраняется, при неудачном запуске используется она.");
        var old=AutoUpdate404.Config();var url=new TextBox{Text=old?.BaseUrl??AutoUpdate404.PublisherChannel,Width=620};var fingerprint=new TextBox{Text=old?.Fingerprint??AutoUpdate404.PublisherFingerprint,Width=620};var pem=old?.PublicKey??AutoUpdate404.PublisherPublicKey;var activate=new CheckBox{Content="Активировать проверенные совместимые обновления при следующем запуске",IsChecked=old?.AutoActivate??true,Margin=new Thickness(4)};
        Note10(p,"HTTPS-каталог публикации (latest.json, release.zip, release.sig)");p.Children.Add(url);Note10(p,"SHA-256 SPKI открытого ключа из независимого доверенного источника");p.Children.Add(fingerprint);p.Children.Add(activate);
        var info=Text120("");p.Children.Add(info);var w=DetailWindow("Автоматическая проверка обновлений",p,760,460);
        void Refresh(){var s=AutoUpdate404.Last();info.Text=s==null?"Проверка ещё не выполнялась.":$"{s.Status} • {s.Release??"—"} • {s.At.ToLocalTime():g}";}
        p.Children.Add(Button("Выбрать открытый PEM-ключ",()=>{var d=new OpenFileDialog{Filter="Открытый ключ|*.pem;*.pub"};if(d.ShowDialog(w)!=true)return;if(new FileInfo(d.FileName).Length>65536)throw new InvalidDataException("Слишком большой ключ.");pem=File.ReadAllText(d.FileName);info.Text="Ключ загружен; сверка отпечатка обязательна.";}));
        p.Children.Add(Button("Сохранить канал",()=>{AutoUpdate404.Save(new(url.Text.Trim(),pem,fingerprint.Text.Trim(),activate.IsChecked==true));info.Text="Канал сохранён.";}));
        p.Children.Add(ButtonAsync155("Проверить сейчас",async()=>{await CheckUpdates404();Refresh();}));
        p.Children.Add(Button("Отключить канал",()=>{AutoUpdate404.Disable();info.Text="Канал отключён.";}));
        p.Children.Add(ButtonAsync155("Открыть проверенный ZIP",async()=>{var folder=await Task.Run(AutoUpdate404.ReadyDirectory);if(folder==null){info.Text="Нет проверенного обновления.";return;}Open10(folder);}));
        Refresh();w.ShowDialog();
    }
}
