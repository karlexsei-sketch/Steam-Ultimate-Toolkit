using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
namespace SteamCardProfitScanner;
// Immutable account-specific evidence; rendered date/price strings are not fabricated ledger entries.
internal static class HistoryImport401
{
    internal static string Key(string account,string kind)=>AccountData110.FileFor(account,kind switch{"purchase"=>"auto-purchase401","market"=>"auto-market401",_=>throw new InvalidDataException("Unknown history type")});
    internal sealed record Archive(string SteamId,string Kind,DateTimeOffset At,string[] Snapshots);
    internal static Archive Merge(string id,string kind,Archive? prior,string snapshot,DateTimeOffset now)
    {
        _=Key(id,kind);if(snapshot.Length>8_000_000)throw new InvalidDataException("History snapshot too large");
        if(prior!=null&&(prior.SteamId!=id||prior.Kind!=kind||prior.Snapshots==null||prior.Snapshots.Length>16))throw new InvalidDataException("History archive identity mismatch");
        string Fingerprint(string json){using var d=JsonDocument.Parse(json);var e=d.RootElement;if(e.GetProperty("SteamId").GetString()!=id)throw new InvalidDataException("Cross-account snapshot");return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(e.GetProperty("Rows").GetRawText()+"|"+e.GetProperty("Truncated").GetRawText())));}
        var digest=Fingerprint(snapshot);var old=prior?.Snapshots??Array.Empty<string>();var seen=old.Select(Fingerprint).ToHashSet();if(seen.Contains(digest))return prior!;
        var merged=old.Append(snapshot).TakeLast(16).ToList();while(merged.Count>1&&merged.Sum(x=>(long)Encoding.UTF8.GetByteCount(x))>24_000_000)merged.RemoveAt(0);
        return new(id,kind,now,merged.ToArray());
    }
    internal static void Save(string id,string kind,object page){var key=Key(id,kind);var snapshot=JsonSerializer.Serialize(page);var old=LocalState.Read<Archive>(key);var next=Merge(id,kind,old,snapshot,DateTimeOffset.UtcNow);if(!ReferenceEquals(old,next))LocalState.Write(key,next);}
    internal const string OpenMarketHistory="""
(()=>{if(location.protocol!=='https:'||location.host!=='steamcommunity.com'||location.pathname.replace(/\/$/,'')!=='/market')return false;const host=document.querySelector('#tabContentsMyMarketHistory');if(host&&host.getClientRects().length)return true;const tab=document.querySelectorAll('#tabMyMarketHistory');if(tab.length!==1||!tab[0].getClientRects().length)return false;tab[0].click();return true;})()
""";
    // The legacy HTML history endpoint is read-only; parse the detached document without executing its scripts.
    internal const string MarketRenderUrl="https://steamcommunity.com/market/myhistory/render/?query=&start=0&count=10";
    internal const string MarketRenderScript="""
(()=>{
 if(location.protocol!=='https:'||location.host!=='steamcommunity.com'||location.pathname.replace(/\/$/,'')!=='/market/myhistory/render')return null;
 const raw=document.querySelector('pre')?.textContent??document.body?.textContent??'';
 if(raw.length>8000000)return null;
 let data;try{data=JSON.parse(raw);}catch{return null;}
 if(!(data.success===true||data.success===1)||data.start!==0||!Number.isSafeInteger(data.total_count)||data.total_count<0||typeof data.results_html!=='string'||data.results_html.length>8000000)return null;
 const template=document.createElement('template');template.innerHTML=data.results_html;
 const rows=Array.from(template.content.querySelectorAll('.market_listing_row'));
 const get=(r,s)=>{const n=r.querySelectorAll(s);return n.length===1?(n[0].textContent||'').trim():'';};
 let truncated=data.total_count>rows.length||rows.length>1000;const out=[];
 for(const r of rows.slice(0,1000)){
   const id=r.id||'';const date=get(r,'.market_listing_listed_date_combined')||get(r,'.market_listing_listed_date');
   const row={RowId:/^history_row_[A-Za-z0-9_-]{1,116}$/.test(id)?id:'',Date:date,Item:get(r,'.market_listing_item_name'),Game:get(r,'.market_listing_game_name'),Price:get(r,'.market_listing_price'),Direction:get(r,'.market_listing_gainorloss')};
   if(!row.Date||!row.Item||!row.Price||Object.values(row).some(x=>x.length>4000)){truncated=true;continue;}out.push(row);
 }
 if(data.total_count===0&&rows.length!==0||data.total_count>0&&out.length===0)return null;
 return {Rows:out,Truncated:truncated};
})()
""";
    internal static void Tests(){const string a="76561198000000000",b="76561198000000001";var now=DateTimeOffset.UtcNow;string Json(string id)=>JsonSerializer.Serialize(new Ledger310.Page(id,now,new[]{new Ledger310.Row("1 Dec","Game","Purchase","2 EUR")},false));var initial=Merge(a,"purchase",null,Json(a),now);var duplicate=Merge(a,"purchase",initial,Json(a),now);if(!ReferenceEquals(initial,duplicate)||Key(a,"purchase")==Key(b,"purchase"))throw new Exception("History dedup/isolation");bool rejected=false;try{Merge(a,"purchase",initial,Json(b),now);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Cross-account history accepted");}
}
public sealed partial class MainWindow
{
    async Task<string> CaptureHistory401(string id,Panel host,CancellationToken ct,bool market,bool save=true)
    {
        if(steamId!=id)throw new OperationCanceledException();var domain=market?"steamcommunity.com":"store.steampowered.com";SteamLimits121.ThrowIfBlocked(domain);
        // Desktop viewport avoids the mobile layout of 1x1 history views. Keep it invisible.
        using var web=new WebView2{Width=1100,Height=720,Visibility=Visibility.Hidden,IsHitTestVisible=false};
        var surface=new Canvas{Width=1,Height=1,ClipToBounds=true,IsHitTestVisible=false};surface.Children.Add(web);host.Children.Add(surface);
        string stage=market?"MARKET_NAVIGATION":"PURCHASE_NAVIGATION";
        try{var core=await Browser111.Init(web,id).WaitAsync(ct);await Browser111.NavigateVerified154(core,market?SteamWebPages.Market:SteamWebPages.PurchaseHistory,id,ct);var source=core.Source;
            void Check(){ct.ThrowIfCancellationRequested();if(steamId!=id||source!=core.Source)throw new OperationCanceledException();SteamLimits121.ThrowIfBlocked(domain);}
            Check();if(!market){
                Ledger310.Page? previousPurchase=null;
                for(int attempt=0;attempt<15;attempt++){
                    Check();stage="PURCHASE_TABLE_MISSING";var raw=await core.ExecuteScriptAsync(Ledger310.Script).WaitAsync(ct);
                    if(raw!="null"){
                        stage="PURCHASE_CAPTURE_INVALID";Ledger310.Page page;
                        try{page=Ledger310.Parse(raw,id,DateTimeOffset.UtcNow);}
                        catch(Exception e)when(e is InvalidDataException or JsonException){previousPurchase=null;await Task.Delay(1000,ct);continue;}
                        stage=page.Rows.Length==0?"PURCHASE_ROWS_MISSING":"PURCHASE_UNSTABLE";
                        if(previousPurchase!=null&&page.Rows.Length>0&&previousPurchase.Truncated==page.Truncated&&JsonSerializer.Serialize(previousPurchase.Rows)==JsonSerializer.Serialize(page.Rows)){
                            stage="PURCHASE_IDENTITY";await SessionGuard155.Verify(core,id,ct);Check();stage="PURCHASE_SAVE";if(save)HistoryImport401.Save(id,"purchase",page);
                            return $"PARTIAL: Покупки: {page.Rows.Length} строк видимой таблицы; полный охват истории не подтверждён.";
                        }
                        previousPurchase=page;
                    }else previousPurchase=null;
                    await Task.Delay(1000,ct);
                }
                throw new InvalidDataException("Нет стабильного подтверждённого снимка покупок.");
            }
            // The structured endpoint is tried by the caller. This legacy render is evidence only.
            stage="MARKET_RENDER";
            try{
                await Browser111.Navigate(core,HistoryImport401.MarketRenderUrl,ct,recordLimits:true);source=core.Source;Check();
                if(!Browser111.Page(source,"steamcommunity.com","/market/myhistory/render")||new Uri(source).Query!=new Uri(HistoryImport401.MarketRenderUrl).Query)throw new InvalidDataException("Steam изменил страницу истории.");
                Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,ct)??"",id);Check();
                var rendered=await core.ExecuteScriptAsync(HistoryImport401.MarketRenderScript).WaitAsync(ct);
                if(rendered=="null")throw new InvalidDataException("Формат HTML-истории не подтверждён.");
                var renderPage=Trading350Rc8.ParseCapture(rendered,id,DateTimeOffset.UtcNow);
                Browser111.CheckExpected154(await Browser111.CookieIdentity154(core,source,ct)??"",id);Check();
                stage="MARKET_SAVE";if(save)HistoryImport401.Save(id,"market",renderPage);
                return $"PARTIAL: Рынок: {renderPage.Rows.Length} строк HTML-истории; финансовые поля не нормализованы.";
            }catch(Exception e)when(!ct.IsCancellationRequested&&!SteamLimits121.IsBlocked(domain)&&stage=="MARKET_RENDER"&&(e is InvalidDataException or JsonException or IOException or TimeoutException)){
                stage="MARKET_NAVIGATION";await Browser111.NavigateVerified154(core,SteamWebPages.Market,id,ct);source=core.Source;Check();
            }
            stage="MARKET_TAB_MISSING";
            bool tabReady=false;for(int attempt=0;attempt<5;attempt++){Check();if(await core.ExecuteScriptAsync(HistoryImport401.OpenMarketHistory).WaitAsync(ct)=="true"){tabReady=true;break;}await Task.Delay(1000,ct);}
            if(!tabReady)throw new InvalidDataException("Вкладка истории рынка не найдена.");
            Trading350Rc8.Page? previous=null;
            for(int attempt=0;attempt<30;attempt++){await Task.Delay(1000,ct);Check();stage="MARKET_TABLE_MISSING";var raw=await core.ExecuteScriptAsync(Trading350Rc8.Script).WaitAsync(ct);if(raw=="null")continue;stage="MARKET_CAPTURE_INVALID";var page=Trading350Rc8.ParseCapture(raw,id,DateTimeOffset.UtcNow);stage=page.Rows.Length==0?"MARKET_ROWS_MISSING":"MARKET_UNSTABLE";if(page.Rows.Length==0)continue;if(previous==null||!Trading350Pages.SameRows(previous,page)){previous=page;continue;}stage="MARKET_IDENTITY";await SessionGuard155.Verify(core,id,ct);Check();stage="MARKET_SAVE";if(save)HistoryImport401.Save(id,"market",page);return $"PARTIAL: Рынок: {page.Rows.Length} строк первой страницы; полный охват не подтверждён.";}
            throw new InvalidDataException("История рынка не подтверждена.");
        }catch(Exception e){e.Data["HistoryStage401"]=stage;throw;}finally{host.Children.Remove(surface);}
    }
}
