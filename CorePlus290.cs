using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SteamCardProfitScanner;

// Only explicitly public, key-free metadata. Never cache prices, account data or authenticated requests here.
internal static class PublicMetadata290
{
    const int Limit=32, MaxChars=262144;
    static readonly object sync=new();
    static readonly Dictionary<string,(DateTimeOffset At,string Raw)> entries=new(StringComparer.Ordinal);
    static readonly SemaphoreSlim[] gates=Enumerable.Range(0,16).Select(_=>new SemaphoreSlim(1,1)).ToArray();
    internal static bool Eligible(Uri u)=>u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Fragment.Length==0&&u.IdnHost=="api.steampowered.com"&&(
        (u.AbsolutePath=="/ISteamUserStats/GetGlobalAchievementPercentagesForApp/v2/"&&Regex.IsMatch(u.Query,@"\A\?gameid=[1-9][0-9]{0,9}\z"))||
        (u.AbsolutePath=="/ISteamNews/GetNewsForApp/v2/"&&Regex.IsMatch(u.Query,@"\A\?appid=[1-9][0-9]{0,9}&count=30&maxlength=1\z")));
    internal static int Count{get{lock(sync)return entries.Count;}}
    internal static void Clear(){lock(sync)entries.Clear();}
    internal static async Task<string> Text(HttpClient client,string url,CancellationToken ct)
    {
        var uri=new Uri(url);if(!Eligible(uri)||client.DefaultRequestHeaders.Authorization!=null||client.DefaultRequestHeaders.Contains("Cookie"))throw new InvalidDataException("Недопустимый запрос публичного кэша.");
        var gate=gates[(int)((uint)StringComparer.Ordinal.GetHashCode(url)%(uint)gates.Length)];await gate.WaitAsync(ct);
        try{
            lock(sync){if(entries.TryGetValue(url,out var hit)&&SteamCore160.CacheAge(hit.At,DateTimeOffset.UtcNow,TimeSpan.FromMinutes(2))){SteamCore160.CacheHit(uri.IdnHost);return hit.Raw;}}
            using var request=new HttpRequestMessage(HttpMethod.Get,url);var response=await SteamLimits121.ReadBounded300(client,request,2*1024*1024,ct);using var http=response.Response;if(!http.IsSuccessStatusCode)throw SteamLimits121.Failure(uri,(int)http.StatusCode);var raw=System.Text.Encoding.UTF8.GetString(response.Body);ct.ThrowIfCancellationRequested();
            if(raw.Length<=MaxChars){using var json=JsonDocument.Parse(raw);var key=uri.AbsolutePath.Contains("GetNewsForApp",StringComparison.Ordinal)?"appnews":"achievementpercentages";
                if(json.RootElement.ValueKind==JsonValueKind.Object&&json.RootElement.TryGetProperty(key,out var value)&&value.ValueKind==JsonValueKind.Object){lock(sync){while(entries.Count>=Limit&&!entries.ContainsKey(url))entries.Remove(entries.OrderBy(x=>x.Value.At).First().Key);entries[url]=(DateTimeOffset.UtcNow,raw);}}}
            return raw;
        }finally{gate.Release();}
    }
    internal static void Tests(){const string root="https://api.steampowered.com/ISteamUserStats/GetGlobalAchievementPercentagesForApp/v2/";if(!Eligible(new Uri(root+"?gameid=730"))||Eligible(new Uri(root+"?gameid=730&key=secret"))||Eligible(new Uri("https://store.steampowered.com/api/appdetails?appids=730"))||Eligible(new Uri(root+"?gameid=0")))throw new Exception("Public metadata cache allowlist");}
}

internal static class SharedSession290
{
    internal sealed record Verification(string Id,bool Community,bool Store,DateTimeOffset At);
    static readonly object gate=new();
    static readonly Dictionary<string,Verification> latest=new(StringComparer.Ordinal);
    internal static void Record(SharedLogin143 login){if(!SteamIdentity142.Valid(login.Id)||(!login.Community&&!login.Store))throw new InvalidDataException("Steam session verification invalid.");lock(gate){if(latest.Count>=32&&!latest.ContainsKey(login.Id))latest.Remove(latest.OrderBy(x=>x.Value.At).First().Key);latest[login.Id]=new(login.Id,login.Community,login.Store,DateTimeOffset.UtcNow);}}
    internal static void Clear(string? id){if(id!=null)lock(gate)latest.Remove(id);}
    internal static Verification? Last(string? id){lock(gate)return id!=null&&latest.TryGetValue(id,out var v)?v:null;}
    internal static string Status(string? id){var v=Last(id);return v==null?"В текущем запуске общий вход для выбранного аккаунта не подтверждался.":$"Последняя проверка общего входа: {v.At.ToLocalTime():g}; сообщество {(v.Community?"да":"нет")}; магазин {(v.Store?"да":"нет")}. Это снимок, не гарантия действующей сессии.";}
    internal static void Tests(){var a="76561198000000000";var b="76561198000000001";Record(new SharedLogin143(a,true,false));if(Last(a)?.Community!=true||Last(b)!=null)throw new Exception("Session isolation");Clear(a);if(Last(a)!=null)throw new Exception("Session invalidation");lock(gate)latest.Clear();}
}

// Synthetic requests only: tests the real limiter without contacting any server.
internal static class QueueRegression290
{
    sealed class Handler:HttpMessageHandler
    {
        internal int Active,Peak;
        internal readonly TaskCompletionSource<bool> Four=new(TaskCreationOptions.RunContinuationsAsynchronously),Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){int n=Interlocked.Increment(ref Active);int old;do{old=Volatile.Read(ref Peak);if(old>=n)break;}while(Interlocked.CompareExchange(ref Peak,n,old)!=old);if(n>=4)Four.TrySetResult(true);try{await Release.Task.WaitAsync(ct);return new HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new StringContent("{}")};}finally{Interlocked.Decrement(ref Active);}}
    }
    internal static void Tests()=>Task.Run(async()=>{using var handler=new Handler();using var client=new HttpClient(handler,false);using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));async Task Request(int i){using var req=new HttpRequestMessage(HttpMethod.Get,$"https://qa290-{i}.invalid/");using var result=await SteamLimits121.Send(client,req,timeout.Token);if(!result.IsSuccessStatusCode)throw new Exception("Synthetic HTTP");}var jobs=Enumerable.Range(0,6).Select(Request).ToArray();try{await handler.Four.Task.WaitAsync(timeout.Token);if(SteamLimits121.GlobalInFlight290!=4)throw new Exception("Global concurrency");}finally{handler.Release.TrySetResult(true);await Task.WhenAll(jobs);}if(handler.Peak!=4||SteamLimits121.GlobalInFlight290!=0)throw new Exception("Global gate leak");}).GetAwaiter().GetResult();
}
