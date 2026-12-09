using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http;

namespace SteamCardProfitScanner;

// Process-wide metrics: never records credentials, URLs, account IDs or content.
internal sealed record RequestMetrics160(string Host,int Queued,int InFlight,long Sent,long Succeeded,long Denied,long Limited,long Unavailable,long OtherHttp,long NetworkErrors,long Cancelled,long RejectedPaused,long CacheHits,long LastQueueMs,long LastHttpMs);
internal static class SteamCore160
{
    internal sealed class HostState
    {
        internal int Queued,InFlight;
        internal long Sent,Succeeded,Denied,Limited,Unavailable,OtherHttp,NetworkErrors,Cancelled,RejectedPaused,CacheHits,LastQueueMs,LastHttpMs;
        internal void Response(int code){if(code>=200&&code<300)Interlocked.Increment(ref Succeeded);else if(code==403)Interlocked.Increment(ref Denied);else if(code==429)Interlocked.Increment(ref Limited);else if(code==503)Interlocked.Increment(ref Unavailable);else Interlocked.Increment(ref OtherHttp);}
        internal RequestMetrics160 Snapshot(string host)=>new(host,Volatile.Read(ref Queued),Volatile.Read(ref InFlight),Interlocked.Read(ref Sent),Interlocked.Read(ref Succeeded),Interlocked.Read(ref Denied),Interlocked.Read(ref Limited),Interlocked.Read(ref Unavailable),Interlocked.Read(ref OtherHttp),Interlocked.Read(ref NetworkErrors),Interlocked.Read(ref Cancelled),Interlocked.Read(ref RejectedPaused),Interlocked.Read(ref CacheHits),Interlocked.Read(ref LastQueueMs),Interlocked.Read(ref LastHttpMs));
    }
    static readonly ConcurrentDictionary<string,HostState> hosts=new(StringComparer.OrdinalIgnoreCase);
    internal static HostState Host(string host)=>hosts.GetOrAdd(host,_=>new HostState());
    internal static RequestMetrics160[] Snapshot()=>hosts.Select(x=>x.Value.Snapshot(x.Key)).OrderBy(x=>x.Host).ToArray();
    internal static void CacheHit(string host)=>Interlocked.Increment(ref Host(host).CacheHits);
    internal static bool IsPause(int code)=>code is 429 or 503;
    // Respect Retry-After; fallback is a conservative local delay, not a prediction of server recovery.
    internal static TimeSpan Delay(int code,TimeSpan? delta,DateTimeOffset? date,DateTimeOffset now)
    {
        if(!IsPause(code))return TimeSpan.Zero;
        var wait=delta??(date.HasValue?date.Value-now:code==429?TimeSpan.FromHours(1):TimeSpan.FromMinutes(1));
        return wait<TimeSpan.FromSeconds(30)?TimeSpan.FromSeconds(30):wait;
    }
    internal static bool CacheAge(DateTimeOffset at,DateTimeOffset now,TimeSpan ttl)=>at<=now&&now-at<ttl;
    internal static bool CanCache(Uri uri)=>uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo.Length==0&&uri.Fragment.Length==0&&
        ((uri.IdnHost=="store.steampowered.com"&&uri.AbsolutePath is "/api/appdetails" or "/api/appdetails/" or "/search/results/")||
         (uri.IdnHost=="steamcommunity.com"&&uri.AbsolutePath is "/market/priceoverview/" or "/market/search/render/"))&&
        !uri.Query.TrimStart('?').Split('&').Any(x=>Uri.UnescapeDataString(x.Split('=')[0]) is var key&&new[]{"key","access_token","token","sessionid","steamid","auth","password"}.Contains(key,StringComparer.OrdinalIgnoreCase));
    internal static void Tests()
    {
        var now=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);
        void Check(bool yes,string test){if(!yes)throw new Exception("SteamCore160: "+test);}
        Check(!IsPause(403)&&Delay(403,null,null,now)==TimeSpan.Zero,"403 no pause");
        Check(Delay(429,null,null,now)==TimeSpan.FromHours(1),"429 fallback");
        Check(Delay(503,null,null,now)==TimeSpan.FromMinutes(1),"503 fallback");
        Check(Delay(503,TimeSpan.FromMinutes(3),null,now)==TimeSpan.FromMinutes(3),"503 delta");
        Check(Delay(429,null,now.AddMinutes(4),now)==TimeSpan.FromMinutes(4),"429 date");
        Check(Delay(429,TimeSpan.Zero,null,now)==TimeSpan.FromSeconds(30),"minimum delay");
        Check(!CacheAge(now.AddSeconds(1),now,TimeSpan.FromMinutes(1))&&!CacheAge(now.AddMinutes(-1),now,TimeSpan.FromMinutes(1)),"future and expired cache");
        Check(CacheAge(now.AddSeconds(-1),now,TimeSpan.FromMinutes(1)),"valid cache");
        Check(!CanCache(new Uri("https://steamcommunity.com/inventory/123/753/6")),"no inventory cache");
        var h=new HostState();foreach(var code in new[]{200,403,429,503,502})h.Response(code);var s=h.Snapshot("test");
        Check(s.Succeeded==1&&s.Denied==1&&s.Limited==1&&s.Unavailable==1&&s.OtherHttp==1,"diagnostic classification");
    }
}

// Sign-in is an exclusive UI operation. Its release is exception-safe and it never owns credentials.
internal static class SessionCoordinator160
{
    static int signingIn;
    internal static bool Busy=>Volatile.Read(ref signingIn)!=0;
    internal static IDisposable Enter()
    {
        if(Interlocked.CompareExchange(ref signingIn,1,0)!=0)throw new InvalidOperationException("Вход Steam уже выполняется. Завершите или отмените текущее окно авторизации.");
        return new Lease();
    }
    sealed class Lease:IDisposable
    {
        int released;
        public void Dispose(){if(Interlocked.Exchange(ref released,1)==0)Interlocked.Exchange(ref signingIn,0);}
    }
    internal static void Tests()
    {
        var a=Enter();try{bool rejected=false;try{using var b=Enter();}catch(InvalidOperationException){rejected=true;}if(!Busy||!rejected)throw new Exception("Concurrent login accepted");}finally{a.Dispose();}
        using var c=Enter();a.Dispose();if(!Busy)throw new Exception("Old login lease released new login");
    }
}
