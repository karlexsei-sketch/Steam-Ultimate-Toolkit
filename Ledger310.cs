using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

// Local evidence from the owner's authenticated Steam Store purchase-history page.
// Display strings are deliberately not interpreted as amounts, currency, UTC dates or AppIDs.
internal static class Ledger310
{
    internal sealed record Row(string Date,string Items,string Type,string Total){public string? TransactionId{get;init;}public int[]? AppIds{get;init;}}
    internal sealed record Page(string SteamId,DateTimeOffset CapturedAt,Row[] Rows,bool Truncated);
    internal sealed record Capture(Row[] Rows,bool Truncated);
    internal static bool IsPurchasePage(string? url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IdnHost=="store.steampowered.com"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.AbsolutePath.TrimEnd('/')=="/account/history";
    internal const string Script="""
(()=>{
 if(location.protocol!=='https:'||location.host!=='store.steampowered.com'||location.pathname.replace(/\/$/,'')!=='/account/history') return null;
 const table=document.querySelector('table.wallet_table');
 if(!table) return null;
 const rows=Array.from(table.querySelectorAll('tr.wallet_table_row'));
 const get=(row,selector)=>{const nodes=row.querySelectorAll(selector);return nodes.length===1?(nodes[0].innerText||nodes[0].textContent||'').trim():'';};
 // Read explicit receipt links only; never execute onclick, open receipts, or infer an ID from a price.
 const receiptId=row=>{
   const ids=new Set();let invalid=false;
   const urls=Array.from(row.querySelectorAll('a[href]')).map(a=>a.getAttribute?.('href')||'');
   const handler=row.getAttribute?.('onclick')||'';
   for(const m of handler.matchAll(/(['"])(https:\/\/(?:help|store)\.steampowered\.com\/[^'"\s<>]+)\1/g))urls.push(m[2]);
   if(urls.length>30)return {id:null,incomplete:true};
   for(const value of urls){
     try{
       const u=new URL(value,location.href||'https://store.steampowered.com/account/history/');
       if(u.protocol!=='https:'||u.username||u.password||u.port)continue;
       if(!((u.hostname==='help.steampowered.com'&&/^\/(?:[a-z-]+\/)?wizard\/HelpWithTransaction\/?$/i.test(u.pathname))||(u.hostname==='store.steampowered.com'&&/^\/account\/receipt\/?$/i.test(u.pathname))))continue;
       const id=u.searchParams.getAll('transid');if(id.length===1&&/^[0-9]{1,20}$/.test(id[0])&&!/^0+$/.test(id[0]))ids.add(id[0]);else if(id.length>0)invalid=true;
     }catch{}
   }
   return {id:!invalid&&ids.size===1?Array.from(ids)[0]:null,incomplete:invalid||ids.size>1};
 };
 // Collect explicit app links only from the unique item cell. A receipt can cover
 // several games or a bundle; these are hints, not a per-game cost allocation.
 const appIds=row=>{
   const itemCells=row.querySelectorAll('.wht_items');
   if(itemCells.length!==1)return [];
   const links=Array.from(itemCells[0].querySelectorAll?.('a[href]')||[]);
   if(links.length>100)return null;
   const ids=new Set();
   for(const a of links){
     try{
       const u=new URL(a.getAttribute?.('href')||'',location.href||'https://store.steampowered.com/account/history/');
       if(u.protocol!=='https:'||u.hostname!=='store.steampowered.com'||u.port||u.username||u.password)continue;
       const m=u.pathname.match(/^\/app\/([1-9][0-9]{0,9})(?:\/|$)/);
       if(m){const id=Number(m[1]);if(id<=2147483647)ids.add(id);}
     }catch{}
   }
   return Array.from(ids).sort((a,b)=>a-b);
 };
 const out=[];let truncated=rows.length>1000;
 for(const r of rows.slice(0,1000)){
   const date=get(r,'.wht_date'), items=get(r,'.wht_items'), type=get(r,'.wht_type'), total=get(r,'.wht_total');
   if([date,items,type,total].some(s=>s.length>4000)){truncated=true;continue;}
   if(date&&items&&type&&total){const entry={Date:date,Items:items,Type:type,Total:total};const receipt=receiptId(r);if(receipt.incomplete)truncated=true;if(receipt.id)entry.TransactionId=receipt.id;const apps=appIds(r);if(apps===null)truncated=true;else if(apps.length)entry.AppIds=apps;out.push(entry);}
   else truncated=true;
 }
 return {Rows:out,Truncated:truncated};
})()
""";
    internal static Page Parse(string raw,string account,DateTimeOffset now)
    {
        if(!SteamIdentity142.Valid(account)||raw.Length>8_000_000)throw new InvalidDataException("Недопустимый аккаунт или размер истории.");
        var capture=JsonSerializer.Deserialize<Capture>(raw)??throw new InvalidDataException("Таблица истории покупок не найдена.");
        if(capture.Rows==null||capture.Rows.Length>1000||capture.Rows.Any(r=>r==null||new[]{r.Date,r.Items,r.Type,r.Total}.Any(s=>string.IsNullOrWhiteSpace(s)||s.Length>4000)))throw new InvalidDataException("Неподтверждённый формат истории покупок.");
        if(capture.Rows.Any(r=>r.TransactionId is string id&&(id.Length<1||id.Length>20||id.Any(c=>!char.IsAsciiDigit(c))||id.All(c=>c=='0'))))throw new InvalidDataException("Некорректный идентификатор квитанции.");
        Ledger315.Validate(capture.Rows);
        return new(account,now,capture.Rows,capture.Truncated);
    }
    internal static void Tests()
    {
        const string id="76561198000000000";var now=DateTimeOffset.UtcNow;
        var page=Parse("{\"Rows\":[{\"Date\":\"01 Dec\",\"Items\":\"Game\",\"Type\":\"Purchase\",\"Total\":\"$1.00\"}],\"Truncated\":false}",id,now);
        if(page.SteamId!=id||page.Rows.Single().Total!="$1.00"||page.CapturedAt!=now||!IsPurchasePage("https://store.steampowered.com/account/history/")||IsPurchasePage("https://store.steampowered.com.evil.example/account/history/")||IsPurchasePage("https://store.steampowered.com/account/history/other"))throw new Exception("Purchase evidence scope");
        string folder=Path.Combine(Path.GetTempPath(),"scps-ledger310-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        try{var source=Path.Combine(folder,"ledger.json");var index=Path.Combine(folder,"ledger.sqlite");var entry=new LedgerEntry(Guid.NewGuid(),now.AddDays(-1),42,"Game","USD","Покупка",1m,"");
            File.WriteAllText(source,JsonSerializer.Serialize(new[]{entry}),new System.Text.UTF8Encoding(true));
            if(HistoryIndex170.Read<LedgerEntry>(source,index,e=>(e.At,e.Currency,e.Game)).Single()!=entry)throw new Exception("SQLite UTF-8 BOM index");
            File.WriteAllText(source,JsonSerializer.Serialize(new[]{entry with{Amount=2m}}),System.Text.Encoding.Unicode);
            if(HistoryIndex170.Read<LedgerEntry>(source,index,e=>(e.At,e.Currency,e.Game)).Single().Amount!=2m)throw new Exception("SQLite UTF-16 BOM index refresh");
        }finally{Directory.Delete(folder,true);}
        const string receipt="{\"Rows\":[{\"Date\":\"01 Dec\",\"Items\":\"Game\",\"Type\":\"Purchase\",\"Total\":\"$1.00\",\"TransactionId\":\"1234567890123456789\"}],\"Truncated\":false}";
        if(Parse(receipt,id,now).Rows.Single().TransactionId!="1234567890123456789")throw new Exception("Receipt ID precision");
        bool badReceipt=false;try{Parse(receipt.Replace("1234567890123456789","bad"),id,now);}catch(InvalidDataException){badReceipt=true;}if(!badReceipt)throw new Exception("Invalid receipt ID accepted");
        foreach(var raw in new[]{"null","{\"Rows\":[{\"Date\":\"\"}],\"Truncated\":false}"}){bool rejected=false;try{Parse(raw,id,now);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Malformed evidence accepted");}
    }
}
