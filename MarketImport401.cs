using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
namespace SteamCardProfitScanner;
// Read-only first-party Steam history. The endpoint is undocumented; unknown records are not booked.
internal static class MarketImport401
{
    internal sealed record Page(LedgerEntry[] Rows,int Events,int Unresolved,bool More);
    static bool Number(JsonElement o,string key,out long n){n=0;return o.ValueKind==JsonValueKind.Object&&o.TryGetProperty(key,out var v)&&(v.ValueKind==JsonValueKind.Number||v.ValueKind==JsonValueKind.String)&&long.TryParse(v.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out n)&&n>=0;}
    static string Text(JsonElement o,string key)=>o.ValueKind==JsonValueKind.Object&&o.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    static JsonElement Child(JsonElement o,string key)=>o.ValueKind==JsonValueKind.Object&&o.TryGetProperty(key,out var v)?v:default;
    static string Id(JsonElement o,string key){var s=Text(o,key);return s.Length is >0 and <=20&&s.All(char.IsAsciiDigit)&&s.Any(c=>c!='0')?s:"";}
    static string? Currency(long code){if(code>=2000&&code<2100)code-=2000;return Currencies.Ids.FirstOrDefault(x=>x.Value==code).Key;}
    internal static Page Parse(JsonElement root,string id,DateTimeOffset now)
    {
        if(!SteamIdentity142.Valid(id))throw new InvalidDataException("Invalid account");
        var data=Child(root,"data");var events=Child(data,"rgEvents");var more=Child(data,"bMore");
        if(!Number(data,"eResult",out var result)||result!=1||events.ValueKind!=JsonValueKind.Array||events.GetArrayLength()>100||more.ValueKind is not (JsonValueKind.True or JsonValueKind.False))throw new InvalidDataException("Steam не подтвердил формат структурированной истории рынка.");
        var rows=new List<LedgerEntry>();int unresolved=0;
        foreach(var ev in events.EnumerateArray()){
            if(!Number(ev,"event_type",out var type)){unresolved++;continue;}if(type is not (3 or 4))continue;
            var purchase=Child(ev,"purchase");var asset=Child(purchase,"asset");var desc=Child(ev,"description");
            var listing=Id(ev,"listingid");var purchaseId=Id(ev,"purchaseid");if(purchaseId=="")purchaseId=Id(purchase,"purchaseid");
            var purchaseListing=Id(purchase,"listingid");if(listing==""||purchaseId==""||(purchaseListing!=""&&purchaseListing!=listing)||!Number(ev,"time_event",out var time)||time<1||time>now.ToUnixTimeSeconds()){unresolved++;continue;}
            bool assetApp=Number(asset,"appid",out var app),descApp=Number(desc,"appid",out var app2);if(!assetApp)app=app2;if((assetApp&&descApp&&app!=app2)||app is <=0 or >int.MaxValue){unresolved++;continue;}
            var purchaser=Id(purchase,"steamid_purchaser");if(purchaser!=""&&((type==4&&purchaser!=id)||(type==3&&purchaser==id))){unresolved++;continue;}
            long amount,code;decimal total;
            if(type==4){if(!Number(purchase,"paid_amount",out amount)||!Number(purchase,"paid_fee",out var fee)||!Number(purchase,"added_tax",out var tax)||!Number(purchase,"currencyid",out code)){unresolved++;continue;}total=(decimal)amount+fee+tax;}
            else{if(!Number(purchase,"received_amount",out amount)||!Number(purchase,"received_currencyid",out code)){unresolved++;continue;}total=amount;}
            var currency=Currency(code);if(currency==null||currency=="KWD"||total<=0||total>100_000_000_000m){unresolved++;continue;}
            var external=listing+"_"+purchaseId;var entry=new LedgerEntry(LedgerSync170.ExternalId304(id,"SteamMarket",external),DateTimeOffset.FromUnixTimeSeconds(time),(int)app,"AppID "+app.ToString(CultureInfo.InvariantCulture),currency,type==4?"Покупка":"Продажа (чистыми)",total/100m,"SteamMarket:"+external);
            LedgerSync170.Validate(entry,now);rows.Add(entry);
        }
        var unique=LedgerSync170.Compare(id,Array.Empty<LedgerEntry>(),new(id,rows.ToArray()),now).Added;
        return new(unique,events.GetArrayLength(),unresolved,more.GetBoolean());
    }
    internal static int Commit(string id,LedgerEntry[] rows)
    {
        var path=Path.Combine(LocalState.Folder,AccountData110.FileFor(id,"ledger"));var current=LedgerSync170.ReadStrict(path);var plan=LedgerSync170.Compare(id,current,new(id,rows),DateTimeOffset.UtcNow);
        if(plan.Added.Length==0)return 0;
        if(plan.Similar>0)throw new InvalidDataException("Возможное совпадение с существующими операциями: автоматическая запись отменена, журнал сохранён.");
        LedgerFiles311.Commit(path,id,current,LedgerBatch306.MergeChecked(current,plan.Added),Path.Combine(LocalState.Folder,AccountData110.FileFor(id,"ledger-before-import308")));return plan.Added.Length;
    }
    internal static void Tests(){const string id="76561198000000000";var now=DateTimeOffset.UtcNow;var raw="""
{"data":{"eResult":1,"bMore":false,"rgEvents":[{"event_type":4,"listingid":"1234567890123456789","purchaseid":"1234567890123456790","time_event":1700000000,"description":{"appid":753},"purchase":{"paid_amount":100,"paid_fee":15,"added_tax":2,"currencyid":2037}},{"event_type":3,"listingid":"2","purchaseid":"3","time_event":1700000001,"description":{"appid":730},"purchase":{"received_amount":200,"received_currencyid":2003}},{"event_type":4,"listingid":"4","time_event":1700000000}]}}
""";using var doc=JsonDocument.Parse(raw);var p=Parse(doc.RootElement,id,now);if(p.Rows.Length!=2||p.Unresolved!=1||p.More||p.Rows[0].Amount!=1.17m||p.Rows[0].Currency!="KZT"||p.Rows[1].Amount!=2m||p.Rows[1].Currency!="EUR"||p.Rows[1].Kind!="Продажа (чистыми)")throw new Exception("Market structured import");if(LedgerSync170.Compare(id,p.Rows,new(id,p.Rows),now).Identical!=2)throw new Exception("Market import duplicate");}
}
public sealed partial class MainWindow
{
    async Task<string> SyncMarketLedger401(string id,Panel host,CancellationToken ct,bool write)
    {
        if(steamId!=id)throw new OperationCanceledException();SteamLimits121.ThrowIfBlocked("steamcommunity.com");
        using var web=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false};host.Children.Add(web);
        try{var core=await Browser111.Init(web,id).WaitAsync(ct);Browser111.CheckExpected154(await Browser111.Probe154(core,"steamcommunity.com",ct)??"",id);
            int offset=0,unresolved=0,added=0;bool more=true;var all=new List<LedgerEntry>();
            for(int i=0;i<(write?16:1)&&more;i++){
                ct.ThrowIfCancellationRequested();if(steamId!=id)throw new OperationCanceledException();SteamLimits121.ThrowIfBlocked("steamcommunity.com");await Task.Delay(5000,ct);
                var url="https://steamcommunity.com/market/actions?q=QueryMyHistory&qp="+Uri.EscapeDataString("["+offset.ToString(CultureInfo.InvariantCulture)+",50]");
                await Browser111.Navigate(core,url,ct,recordLimits:true,requestHeaders:"x-valve-request-type: queryAction\r\nAccept: application/json\r\n");var source=core.Source;
                if(!Browser111.Page(source,"steamcommunity.com","/market/actions")||new Uri(source).Query!=new Uri(url).Query)throw new InvalidDataException("Steam перенаправил историю.");
                Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,ct)??"",id);using var raw=await Browser111.Read(core,"document.querySelector('pre')?.innerText ?? document.body?.innerText ?? ''",ct);var json=raw.RootElement.GetString()??"";
                if(json.Length>8_000_000)throw new InvalidDataException("История превышает лимит.");using var data=JsonDocument.Parse(json);var page=MarketImport401.Parse(data.RootElement,id,DateTimeOffset.UtcNow);
                Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,ct)??"",id);ct.ThrowIfCancellationRequested();if(steamId!=id||core.Source!=source)throw new OperationCanceledException();
                if(page.More&&page.Events==0)throw new InvalidDataException("Пустая промежуточная страница.");all.AddRange(page.Rows);offset+=page.Events;unresolved+=page.Unresolved;more=page.More;
            }
            if(!write&&unresolved>0&&all.Count==0)throw new InvalidDataException("Ни одна операция не распознана однозначно.");
            if(write){ct.ThrowIfCancellationRequested();if(steamId!=id)throw new OperationCanceledException();added=MarketImport401.Commit(id,all.ToArray());}
            return (more||unresolved>0?"PARTIAL: ":"")+$"Событий: {offset}; подтверждённых записей: {all.Count}; пропущено неоднозначных: {unresolved}; добавлено: {added}; "+(more?"охват частичный.":"конец истории достигнут.");
        }finally{host.Children.Remove(web);}
    }
}
