using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Text.Json;

namespace SteamCardProfitScanner;

// GET-only library redirects. Each hop passes through the existing per-host limiter.
internal static class LibraryHttp145
{
    internal static bool IsGamesPage(Uri uri)=>uri.Scheme==Uri.UriSchemeHttps&&uri.IsDefaultPort&&string.IsNullOrEmpty(uri.UserInfo)&&uri.IdnHost=="steamcommunity.com"&&Regex.IsMatch(uri.AbsolutePath.TrimEnd('/'),@"^/(profiles/[0-9]{17}|id/[^/]+)/games$",RegexOptions.CultureInvariant);
    // A canonical vanity URL reached from the requested numeric profile is a title source only.
    internal static bool GamesPageForNames(string? url,string profile)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&IsGamesPage(u)&&(u.AbsolutePath.StartsWith("/id/",StringComparison.Ordinal)||u.AbsolutePath.TrimEnd('/')=="/profiles/"+profile+"/games");
    internal static bool IsLogin(Uri uri)=>Regex.IsMatch(uri.AbsolutePath,@"^/(login|openid)(/|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    internal static Uri Redirect(Uri current,Uri? location)
    {
        if(location==null||!Uri.TryCreate(current,location,out var target)||target==null)throw new InvalidDataException("Steam вернул перенаправление без адреса.");
        if(!SteamIdentity142.Trusted(target.AbsoluteUri))throw new InvalidDataException("Небезопасное перенаправление Steam отклонено.");
        if(IsLogin(target))throw new InvalidDataException("Steam требует авторизацию библиотеки. Используйте общий вход Steam.");
        if(target.IdnHost!=current.IdnHost)throw new InvalidDataException("Steam перенаправил запрос библиотеки на другой сервис.");
        if(IsGamesPage(current)&&IsGamesPage(target))return target;
        if(current.IdnHost=="store.steampowered.com"&&current.AbsolutePath.TrimEnd('/')=="/api/appdetails"&&target.AbsolutePath.TrimEnd('/')=="/api/appdetails"&&target.Query==current.Query)return target;
        throw new InvalidDataException("Steam перенаправил запрос на неподдерживаемую страницу библиотеки.");
    }
    internal static async Task<HttpResponseMessage> Get(HttpClient http,string url,CancellationToken ct)
    {
        var current=new Uri(url);var seen=new HashSet<string>(StringComparer.Ordinal);
        for(int hop=0;hop<=5;hop++){
            ct.ThrowIfCancellationRequested();
            if(!seen.Add(current.AbsoluteUri))throw new InvalidDataException("Steam вернул циклическое перенаправление библиотеки.");
            using var req=new HttpRequestMessage(HttpMethod.Get,current);
            var response=await SteamLimits121.Send(http,req,ct);
            if((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308))return response;
            using(response){current=Redirect(current,response.Headers.Location);}
        }
        throw new InvalidDataException("Слишком много перенаправлений библиотеки Steam.");
    }
    // The public library XML serves ownership, names and hours. Only verified
    // numeric-profile XML is cached, and never cookies or authenticated pages.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,(DateTimeOffset At,string Raw)> libraryXml151=new();
    static readonly SemaphoreSlim[] libraryGates151=Enumerable.Range(0,32).Select(_=>new SemaphoreSlim(1,1)).ToArray();
    internal static async Task<string> Text(HttpClient http,string url,CancellationToken ct)
    {
        var uri=new Uri(url);var match=Regex.Match(uri.AbsolutePath,@"^/profiles/([0-9]{17})/games/?$");
        if(!IsGamesPage(uri)||!match.Success||uri.Query!="?tab=all&xml=1")return await TextCore151(http,url,ct);
        var id=match.Groups[1].Value;var gate=libraryGates151[(int)((uint)StringComparer.Ordinal.GetHashCode(id)%(uint)libraryGates151.Length)];await gate.WaitAsync(ct);
        try{
            if(libraryXml151.TryGetValue(id,out var hit)&&SteamCore160.CacheAge(hit.At,DateTimeOffset.UtcNow,TimeSpan.FromSeconds(45))){SteamCore160.CacheHit(uri.IdnHost);return hit.Raw;}
            var raw=await TextCore151(http,url,ct);SteamLibrary.ParsePublicXml(raw,id);ct.ThrowIfCancellationRequested();
            if(libraryXml151.Count>=16)libraryXml151.Clear();if(raw.Length<=8_000_000)libraryXml151[id]=(DateTimeOffset.UtcNow,raw);return raw;
        }finally{gate.Release();}
    }
    static async Task<string> TextCore151(HttpClient http,string url,CancellationToken ct)
    {
        using var response=await Get(http,url,ct);
        if((int)response.StatusCode is 403 or 429 or 503)throw SteamLimits121.Failure(new Uri(url),(int)response.StatusCode);
        if(!response.IsSuccessStatusCode)throw new InvalidDataException($"Библиотека Steam: HTTP {(int)response.StatusCode}.");
        return await response.Content.ReadAsStringAsync(ct);
    }
    // Steam's normal games page can contain the names in its page configuration.
    // Read only the app ID and title, not authentication data. Do not infer ownership from this fallback.
    internal const string GamesConfigScript = """
        (() => {
            const raw = document.getElementById('gameslist_config')?.getAttribute('data-profile-gameslist');
            if (!raw) return null;
            try {
                const list = JSON.parse(raw).rgGames;
                if (!Array.isArray(list)) return null;
                return list.filter(g => g && typeof g === "object").map(g => ({appid: g.appid ?? g.appID, name: g.name ?? g.Name}));
            } catch (_) { return null; }
        })()
        """;
    internal static OwnedGame111[] ParseGamesConfig(JsonElement list)
    {
        if(list.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Steam не вернул названия на странице игр.");
        var names=new Dictionary<int,string>();
        foreach(var row in list.EnumerateArray()){
            if(row.ValueKind!=JsonValueKind.Object||!row.TryGetProperty("appid",out var app)||!int.TryParse(app.ToString(),out int id)||id<=0||!row.TryGetProperty("name",out var title)||title.ValueKind!=JsonValueKind.String)continue;
            var name=title.GetString()?.Trim();if(!string.IsNullOrWhiteSpace(name))names[id]=name;
        }
        if(names.Count==0)throw new InvalidDataException("Steam не вернул доступных названий на странице игр.");
        return names.Select(x=>new OwnedGame111(x.Key,x.Value)).ToArray();
    }
    internal static void MergeNames(Dictionary<int,string> cache,IEnumerable<OwnedGame111> rows)
    {
        foreach(var row in rows)if(row.AppId>0&&!string.IsNullOrWhiteSpace(row.Name))cache[row.AppId]=row.Name.Trim();
    }
    internal static OwnedGame111[] ApplyNames(IEnumerable<OwnedGame111> rows,IReadOnlyDictionary<int,string> cache)=>rows.Select(x=>string.IsNullOrWhiteSpace(x.Name)&&cache.TryGetValue(x.AppId,out var n)&&!string.IsNullOrWhiteSpace(n)?x with{Name=n}:x).ToArray();
}
