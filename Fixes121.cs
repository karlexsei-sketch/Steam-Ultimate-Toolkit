using System.IO;
using System.Net;
using System.Net.Http;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Text.Json;
using Microsoft.Web.WebView2.Wpf;
namespace SteamCardProfitScanner;
internal record SteamHttpObservation156(int Code,DateTimeOffset At,string Endpoint,string Source);
internal record SteamLimitOrigin156(DateTimeOffset Until,SteamHttpObservation156 Observation);
internal static class SteamLimits121
{
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,SemaphoreSlim> gates=new();
    static readonly SemaphoreSlim globalGate290=new(4,4);
    internal static int GlobalInFlight290=>4-globalGate290.CurrentCount;
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,DateTimeOffset> next=new();
    // Keep still-active legacy deadlines: v1.5.5 did not store the response code,
    // so it is not safe to assume an old deadline was caused by 403 rather than 429.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,DateTimeOffset> blocked=new(LocalState.Read<Dictionary<string,DateTimeOffset>>("steam-cooldown121.json")??new());
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,SteamHttpObservation156> observations=new();
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string,SteamLimitOrigin156> limitOrigins=new(LocalState.Read<Dictionary<string,SteamLimitOrigin156>>("steam-limit-origin156.json")??new());
    static readonly object saveGate=new();
    // Conservative heuristic, not an advertised Steam rate limit. Only requests issued by our HTTP queue.
    static readonly object riskGate390=new();
    static readonly Dictionary<string,Queue<DateTimeOffset>> recent390=new(StringComparer.OrdinalIgnoreCase);
    static int RiskCount390(string host,DateTimeOffset now,bool record)
    {
        lock(riskGate390){
            if(!recent390.TryGetValue(host,out var q)){if(!record)return 0;recent390[host]=q=new();}
            while(q.Count>0&&now-q.Peek()>=TimeSpan.FromMinutes(5))q.Dequeue();
            if(record)q.Enqueue(now);
            return q.Count;
        }
    }
    internal static bool Elevated390(string host,DateTimeOffset now)=>RiskCount390(host,now,false)>=30;
    internal static bool IsRateLimit(int code)=>code==429;
    internal static TimeSpan Cooldown(TimeSpan? delta,DateTimeOffset? date,DateTimeOffset now)=>SteamCore160.Delay(429,delta,date,now);
    internal static DateTimeOffset? BlockedUntil(string host)=>blocked.TryGetValue(host,out var until)&&until>DateTimeOffset.UtcNow?until:null;
    internal static bool IsBlocked(string host)=>BlockedUntil(host).HasValue;
    internal static (string Host,DateTimeOffset Until)[] ActiveLimits(DateTimeOffset now)=>blocked.ToArray().Where(x=>x.Value>now).OrderBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(x=>(x.Key,x.Value)).ToArray();
    internal static (string Service,SteamHttpObservation156 Observation)[] RecentDenials(DateTimeOffset now)=>observations.ToArray().Where(x=>x.Value.Code==403&&now-x.Value.At<=TimeSpan.FromMinutes(7)).OrderBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(x=>(x.Key,x.Value)).ToArray();
    internal static string Service(Uri uri)=>uri.IdnHost=="steamcommunity.com"&&(uri.AbsolutePath.Equals("/market",StringComparison.OrdinalIgnoreCase)||uri.AbsolutePath.StartsWith("/market/",StringComparison.OrdinalIgnoreCase))?"market":uri.IdnHost;
    // No URL queries, SteamIDs, profile names, credentials or response bodies in diagnostics.
    internal static string Endpoint(Uri uri){var parts=uri.AbsolutePath.Split('/',StringSplitOptions.RemoveEmptyEntries);if(parts.Length==0)return "/";if(parts[0] is "profiles" or "id" or "inventory")return "/"+parts[0]+"/…";if(parts[0]=="market"&&parts.Length>1&&(parts[1] is "actions" or "search" or "priceoverview" or "listings"))return "/market/"+parts[1];return "/"+parts[0]+"/";}
    internal static SteamHttpObservation156? LastObservation(string service)=>observations.TryGetValue(service,out var value)?value:null;
    internal static string BlockMessage(string host,DateTimeOffset until)=>limitOrigins.TryGetValue(host,out var origin)&&origin.Until==until&&SteamCore160.IsPause(origin.Observation.Code)?$"{host}: HTTP {origin.Observation.Code} ({origin.Observation.Source}, {origin.Observation.Endpoint}); локальная пауза до {until.ToLocalTime():g}. Новые запросы не отправляются.":$"{host}: сохранённая пауза до {until.ToLocalTime():g}. Причина из предыдущего сеанса не записана; запросы не отправляются до истечения срока.";
    internal static int? PauseCode(string host)=>limitOrigins.TryGetValue(host,out var origin)&&BlockedUntil(host)==origin.Until?origin.Observation.Code:null;
    internal static void ThrowIfBlocked(string host){if(BlockedUntil(host) is DateTimeOffset until)throw new SteamAccessException(BlockMessage(host,until),PauseCode(host));}
    internal static void Observe(Uri uri,int code,string source,TimeSpan? delta=null,DateTimeOffset? date=null)
    {
        if(code<=0)return;
        var now=DateTimeOffset.UtcNow;var observation=new SteamHttpObservation156(code,now,Endpoint(uri),source);
        observations[Service(uri)]=observation;
        if(code==403)MainWindow.Log($"Steam access HTTP 403 {uri.IdnHost}{observation.Endpoint} ({source}); host pause not created.");
        if(!SteamCore160.IsPause(code))return; // HTTP 403 is an access denial for this request, not a host-wide rate limit.
        string host=uri.IdnHost;var wait=SteamCore160.Delay(code,delta,date,now);var until=wait>DateTimeOffset.MaxValue-now?DateTimeOffset.MaxValue:now+wait;
        lock(saveGate){
            var actual=blocked.AddOrUpdate(host,until,(_,old)=>old>until?old:until);
            if(actual==until)limitOrigins[host]=new(actual,observation);
            try{LocalState.Write("steam-cooldown121.json",blocked.ToDictionary(x=>x.Key,x=>x.Value));LocalState.Write("steam-limit-origin156.json",limitOrigins.ToDictionary(x=>x.Key,x=>x.Value));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        MainWindow.Log($"Steam pause HTTP {code} {host}{observation.Endpoint} ({source}); "+BlockMessage(host,BlockedUntil(host)??until));
    }
    internal static void RecordBrowserResponse(string url,int code){if(Uri.TryCreate(url,UriKind.Absolute,out var uri)&&SteamIdentity142.Trusted(url))Observe(uri,code,"WebView2");}
    internal static SteamAccessException Failure(Uri uri,int code){var endpoint=uri.IdnHost+Endpoint(uri);if(code==403)return new SteamAccessException($"{endpoint}: HTTP 403 — доступ к этому запросу запрещён. Проверьте вход, приватность или доступность метода; HTTP 403 не создаёт общую паузу.",403);if(SteamCore160.IsPause(code))return new SteamAccessException(BlockedUntil(uri.IdnHost) is DateTimeOffset until?BlockMessage(uri.IdnHost,until):$"{endpoint}: HTTP {code} — временная недоступность или ограничение Steam.",code);return new SteamAccessException($"{endpoint}: HTTP {code}.",code);}
    internal static async Task<HttpResponseMessage> Send(HttpClient client,HttpRequestMessage req,CancellationToken ct,HttpCompletionOption completion=HttpCompletionOption.ResponseContentRead,Func<HttpResponseMessage,CancellationToken,Task>? consume=null)
    {
        var uri=req.RequestUri!;string host=uri.IdnHost;var gate=gates.GetOrAdd(host,_=>new SemaphoreSlim(1,1));
        var stats=SteamCore160.Host(host);var queued=System.Diagnostics.Stopwatch.StartNew();bool entered=false;
        Interlocked.Increment(ref stats.Queued);
        try{await gate.WaitAsync(ct);entered=true;}catch(OperationCanceledException){Interlocked.Increment(ref stats.Cancelled);throw;}
        finally{Interlocked.Decrement(ref stats.Queued);}
        try{
            ThrowIfBlocked(host);
            var now=DateTimeOffset.UtcNow;if(next.TryGetValue(host,out var due)&&due>now)await Task.Delay(due-now,ct);
            ThrowIfBlocked(host);
            // Acquire only after the host-specific delay; unrelated services can continue.
            Interlocked.Increment(ref stats.Queued);
            try{await globalGate290.WaitAsync(ct);}finally{Interlocked.Decrement(ref stats.Queued);}
            try{
            ThrowIfBlocked(host);
            Interlocked.Exchange(ref stats.LastQueueMs,queued.ElapsedMilliseconds);
            var sentAt=DateTimeOffset.UtcNow;
            bool steamHost=host is "steamcommunity.com" or "store.steampowered.com" or "api.steampowered.com";
            var risk=steamHost&&RiskCount390(host,sentAt,true)>=30;
            next[host]=sentAt.AddSeconds(risk?15:host=="steamcommunity.com"?5:2);
            var timer=System.Diagnostics.Stopwatch.StartNew();Interlocked.Increment(ref stats.InFlight);Interlocked.Increment(ref stats.Sent);
            try{
                var r=await client.SendAsync(req,completion,ct);var retry=r.Headers.RetryAfter;
                try{
                    stats.Response((int)r.StatusCode);Observe(uri,(int)r.StatusCode,"HTTP",retry?.Delta,retry?.Date);
                    if(consume!=null)await consume(r,ct);
                    return r;
                }catch{r.Dispose();throw;}
            }catch(HttpRequestException){Interlocked.Increment(ref stats.NetworkErrors);throw;}
            catch(OperationCanceledException)when(!ct.IsCancellationRequested){Interlocked.Increment(ref stats.NetworkErrors);throw;}
            finally{Interlocked.Exchange(ref stats.LastHttpMs,timer.ElapsedMilliseconds);Interlocked.Decrement(ref stats.InFlight);}
            }finally{globalGate290.Release();}
        }catch(SteamAccessException){Interlocked.Increment(ref stats.RejectedPaused);throw;}catch(OperationCanceledException)when(ct.IsCancellationRequested){Interlocked.Increment(ref stats.Cancelled);throw;}
        finally{if(entered)gate.Release();}
    }
    // Bounded streaming: consume while both queue permits are still held; no unbounded buffer.
    internal static async Task<(HttpResponseMessage Response,byte[] Body)> ReadBounded300(HttpClient client,HttpRequestMessage req,int max,CancellationToken ct)
    {
        if(max<=0)throw new ArgumentOutOfRangeException(nameof(max));
        byte[] body=Array.Empty<byte>();
        var response=await Send(client,req,ct,HttpCompletionOption.ResponseHeadersRead,async (r,token)=>{
            if(!r.IsSuccessStatusCode)return;
            if(r.Content.Headers.ContentLength>max)throw new InvalidDataException("Ответ слишком большой.");
            using var stream=await r.Content.ReadAsStreamAsync(token);
            using var buffer=new MemoryStream();var chunk=new byte[8192];int n;
            while((n=await stream.ReadAsync(chunk.AsMemory(),token))>0){if(buffer.Length+n>max)throw new InvalidDataException("Ответ слишком большой.");buffer.Write(chunk,0,n);}
            body=buffer.ToArray();
        });
        return(response,body);
    }
    internal static async Task<string> Text(HttpClient client,string url,CancellationToken ct){using var req=new HttpRequestMessage(HttpMethod.Get,url);using var r=await Send(client,req,ct);if((int)r.StatusCode is 429 or 403 or 503)throw Failure(req.RequestUri!,(int)r.StatusCode);if(!r.IsSuccessStatusCode)throw new InvalidDataException($"Steam HTTP {(int)r.StatusCode}.");return await r.Content.ReadAsStringAsync(ct);}
}
internal static class Xp121
{
    internal static (int Level,long XP) Parse(string html)
    {
        string s=WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(html,@"<(script|style)\b[^>]*>.*?</\1>"," ",RegexOptions.IgnoreCase|RegexOptions.Singleline),"<[^>]+>"," "));
        var m=Regex.Match(s,@"\bLevel\s+(\d+)\s+XP\s+([0-9][0-9,\u00a0\u202f ]*)",RegexOptions.IgnoreCase);
        if(!m.Success||!int.TryParse(m.Groups[1].Value,out var l)||l<0||l>=100000||!long.TryParse(Regex.Replace(m.Groups[2].Value,@"[^0-9]",""),out var xp)||xp<Math120.XP(l)||xp>=Math120.XP(l+1))throw new InvalidDataException("Steam не вернул согласованные текущий уровень и XP. Проверьте доступ к странице значков.");
        return(l,xp);
    }
}
internal record InventorySnapshot121(DateTimeOffset At,InventoryCard[] Cards);
public sealed partial class SteamParser
{
    internal async Task<Dictionary<int,RegionPrice>> Prices121(int[] ids,string cc,CancellationToken ct){using var d=await Get($"https://store.steampowered.com/api/appdetails?appids={string.Join(",",ids)}&filters=price_overview&cc={cc}&l=english",ct);if(d.RootElement.ValueKind!=JsonValueKind.Object||!ids.Any(id=>d.RootElement.TryGetProperty(id.ToString(),out _)))throw new InvalidDataException("Steam не вернул пакет цен.");return ids.ToDictionary(id=>id,id=>TryPrice(d.RootElement,id,out var cur,out var price)?new RegionPrice(cc,cur,price/100m,"Цена магазина"):new RegionPrice(cc,"",null,d.RootElement.TryGetProperty(id.ToString(),out _)?"Нет доступной платной цены":"Не оценено"));}
}
public sealed partial class MainWindow
{
    async Task<(int Level,long XP)> LoadXp121(string id,Panel host,CancellationToken ct)
    {
        string url=$"https://steamcommunity.com/profiles/{id}/badges/?l=english";
        using var http=Library111.Http();try{return Xp121.Parse(await SteamLimits121.Text(http,url,ct));}catch(InvalidDataException){}
        var web=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false};host.Children.Add(web);
        try{var c=await Browser111.Init(web,id);await Browser111.Navigate(c,url,ct);if(!Browser111.Page(c.Source,"steamcommunity.com",$"/profiles/{id}/badges"))throw new InvalidDataException("Steam перенаправил страницу значков.");await Browser111.RequireId(c,id,ct);using var j=await Browser111.Read(c,"document.body.innerText",ct);return Xp121.Parse(j.RootElement.GetString()??"");}finally{host.Children.Remove(web);web.Dispose();}
    }
    async Task<InventoryCard[]> Inventory121(string id,SteamParser parser,TextBlock info,CancellationToken ct,bool force=false)
    {
        string file=AccountData110.FileFor(id,"inventory-complete121");var old=SteamParser.ReadCards151(id);
        if(!force&&old!=null&&DateTimeOffset.UtcNow-old.At<TimeSpan.FromMinutes(30)){info.Text=$"Полный снимок инвентаря от {old.At.ToLocalTime():g}";return old.Cards;}
        try{return (await InventoryFor152(parser,id,ct)).Cards;}
        catch(SteamAccessException e){info.Text=e.Message+(old!=null?$" Последний полный снимок от {old.At.ToLocalTime():g}; новые рыночные запросы остановлены.":" Нет сохранённого полного снимка.");throw;}
    }
    void LibraryAnalytics121()
    {
        if(steamId==null){MessageBox.Show(this,"Войдите через Steam.");return;}
        var id=steamId;var p=DetailPanel();var info=Text120("Все AppID библиотеки; неизвестные часы и цены не считаются нулём.");p.Children.Add(info);var file=AccountData110.FileFor(id,"library-analysis120");var table=Table09(Read120<LibraryRow120>(file),400);var bar=new WrapPanel();p.Children.Add(bar);var w=DetailWindow("Аналитика всей библиотеки",p,1100,660);
        var picker=new ComboBox{DisplayMemberPath="Label",SelectedValuePath="AppId",Visibility=Visibility.Collapsed};p.Children.Add(picker);CancellationTokenSource? running=null;
        async Task Refresh(bool prices){if(running!=null)return;running=new();var ct=running.Token;try{await RefreshGames111(picker,info,p,ct,false,true,true);if(steamId!=id)return;var sourceState=info.Text;var games=CachedGames111(id);var cc=CheckedRegion120();var old=Read120<LibraryRow120>(file).Where(x=>x.Country==cc).GroupBy(x=>x.AppId).ToDictionary(g=>g.Key,g=>g.Last());var hours=LibraryData400.Hours(id);
            ct.ThrowIfCancellationRequested();if(steamId!=id)return;
            var rows=games.Select(g=>old.TryGetValue(g.AppId,out var r)?r with{Name=g.Label,Hours=hours.GetValueOrDefault(g.AppId)??r.Hours}:new LibraryRow120(g.AppId,g.Label,hours.GetValueOrDefault(g.AppId),cc,"",null,"Не оценено")).ToArray();void Save(){LocalState.Write(file,rows);table.ItemsSource=rows.ToArray();}Save();
            if(prices){using var parser=new SteamParser{Log=Log};var pending=rows.Select((r,i)=>(r,i)).Where(x=>x.r.State=="Не оценено").ToArray();for(int start=0;start<pending.Length;start+=40){ct.ThrowIfCancellationRequested();if(steamId!=id)throw new OperationCanceledException();var batch=pending.Skip(start).Take(40).ToArray();var result=await parser.Prices121(batch.Select(x=>x.r.AppId).ToArray(),cc,ct);foreach(var x in batch){var v=result[x.r.AppId];rows[x.i]=x.r with{Currency=v.Currency,Price=v.Price,State=v.Status};}Save();info.Text=$"Игр {rows.Length}; цены обработаны {rows.Count(x=>x.State!="Не оценено")}/{rows.Length}";}}
            if(!prices&&games.Any(g=>string.IsNullOrWhiteSpace(g.Name))){
                int lastDraw=0;void Names(OwnedGame111[] current){var names=current.ToDictionary(g=>g.AppId,g=>g.Label);int count=current.Count(g=>!string.IsNullOrWhiteSpace(g.Name));for(int i=0;i<rows.Length;i++)if(names.TryGetValue(rows[i].AppId,out var name))rows[i]=rows[i] with{Name=name};if(count-lastDraw>=100){Save();lastDraw=count;}}
                try{await RefreshGames111(picker,info,p,ct,true,true,false,true,Names);}finally{Save();}
            }
            info.Text=sourceState+"\n"+$"Игр: {rows.Length}; время известно: {rows.Count(x=>x.Hours.HasValue)}; 0 часов: {rows.Count(x=>x.Hours==0)}; без названия: {rows.Count(x=>x.Name.StartsWith("AppID ",StringComparison.Ordinal))}; цены: {rows.Count(x=>x.Price.HasValue)}. "+string.Join("; ",rows.Where(x=>x.Price.HasValue).GroupBy(x=>x.Currency).Select(g=>$"{g.Sum(x=>x.Price):0.00} {g.Key}"));
        }catch(OperationCanceledException){info.Text="Остановлено. Сохранённые данные не удалены.";}catch(Exception e){info.Text=e.Message;}finally{running.Dispose();running=null;}}
        bar.Children.Add(ButtonAsync155("Загрузить всю библиотеку",async()=>await Refresh(false)));bar.Children.Add(ButtonAsync155("Продолжить оценку всех цен",async()=>await Refresh(true)));bar.Children.Add(Button("Сбросить оценку цен",()=>{if(running!=null)return;LocalState.Write(file,Read120<LibraryRow120>(file).Select(x=>x with{Currency="",Price=null,State="Не оценено"}).ToArray());table.ItemsSource=Read120<LibraryRow120>(file);}));bar.Children.Add(ButtonAsync155("Загрузить названия",async()=>{if(running!=null)return;running=new();try{await RefreshGames111(picker,info,p,running.Token,true,true,false,true);var names=CachedGames111(id).ToDictionary(g=>g.AppId,g=>g.Label);var rows=Read120<LibraryRow120>(file).Select(r=>r with{Name=names.GetValueOrDefault(r.AppId,r.Name)}).ToArray();LocalState.Write(file,rows);table.ItemsSource=rows;}catch(OperationCanceledException){}catch(Exception e){info.Text=e.Message;}finally{running.Dispose();running=null;}}));bar.Children.Add(Button("История игрового времени",()=>PlaytimeHistory180(id)));bar.Children.Add(Button("Остановить",()=>running?.Cancel()));p.Children.Add(table);w.Closed+=(_,_)=>running?.Cancel();w.Loaded+=async(_,_)=>await Refresh(false);w.ShowDialog();
    }
}
