using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

internal static class Trading350Pages
{
    internal const string Format="SCPS-MarketHistory-Batch-1";
    internal const int MaxPages=16;
    internal sealed record Bundle(string Format,string SteamId,Trading350Rc8.Page[] Pages,string StopReason);
    // Only the history paging control; never click listing, purchase, sale, or confirmation controls.
    internal const string NextScript="""
(()=>{
 if(location.protocol!=='https:'||location.host!=='steamcommunity.com'||location.pathname.replace(/\/$/,'')!=='/market')return 'missing';
 const host=document.querySelector('#tabContentsMyMarketHistory');
 if(!host||!host.getClientRects().length)return 'missing';
 const next=host.querySelectorAll('#my_market_history_btn_next, #my_market_history_pagebtn_next');
 if(next.length!==1)return 'missing';
 const b=next[0];
 if(!b.classList.contains('pagebtn')||!b.getClientRects().length)return 'missing';
 if(b.disabled||b.classList.contains('disabled')||b.getAttribute('aria-disabled')==='true')return 'disabled';
 b.click();return 'clicked';
})()
""";
    internal static bool SameRows(Trading350Rc8.Page a,Trading350Rc8.Page b)=>a.Rows.SequenceEqual(b.Rows);
    internal static byte[] Encode(string account,Trading350Rc8.Page[] pages,string reason,DateTimeOffset now)
    {
        if(pages.Length is <1 or >MaxPages||string.IsNullOrWhiteSpace(reason)||reason.Length>300)throw new InvalidDataException("Недопустимый пакет страниц.");
        foreach(var page in pages)Trading350Rc8.ParsePage(JsonSerializer.SerializeToUtf8Bytes(page),account,now);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new Bundle(Format,account,pages,reason));
        if(bytes.LongLength>LedgerSync170.MaxBytes)throw new InvalidDataException("Пакет превышает 32 МиБ.");
        return bytes;
    }
    internal static Trading350Rc8.Page[] Decode(byte[] bytes,string account,DateTimeOffset now)
    {
        if(bytes.LongLength>LedgerSync170.MaxBytes)throw new InvalidDataException("Пакет превышает 32 МиБ.");
        using var doc=JsonDocument.Parse(LedgerRecovery309.NormalizeJson(bytes));var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!Ledger316.UniqueFields(root)||!root.TryGetProperty("Format",out var format)||format.ValueKind!=JsonValueKind.String)throw new InvalidDataException("Не подтверждён формат истории.");
        if(format.GetString()==Trading350Rc8.Format)return new[]{Trading350Rc8.ParsePage(bytes,account,now)};
        if(format.GetString()!=Format||!root.TryGetProperty("SteamId",out var id)||id.ValueKind!=JsonValueKind.String||id.GetString()!=account||!root.TryGetProperty("StopReason",out var reason)||reason.ValueKind!=JsonValueKind.String||string.IsNullOrWhiteSpace(reason.GetString())||reason.GetString()!.Length>300||!root.TryGetProperty("Pages",out var pages)||pages.ValueKind!=JsonValueKind.Array||pages.GetArrayLength() is <1 or >MaxPages)throw new InvalidDataException("Другой SteamID или некорректный пакет страниц.");
        return pages.EnumerateArray().Select(p=>Trading350Rc8.ParsePage(System.Text.Encoding.UTF8.GetBytes(p.GetRawText()),account,now)).ToArray();
    }
    internal static void Tests()
    {
        const string id="76561198000000000";var now=DateTimeOffset.UtcNow;
        var r=new Trading350Rc8.Row("history_row_1","1 Dec","Card","Game","1 USD","+");
        var a=new Trading350Rc8.Page(Trading350Rc8.Format,id,now,new[]{r},false);var b=a with{Rows=new[]{r with{RowId="history_row_2"}}};
        void Check(bool ok){if(!ok)throw new Exception("Trading350Pages regression");}
        void Reject(Action test){try{test();}catch(InvalidDataException){return;}throw new Exception("Invalid history batch accepted");}
        var data=Encode(id,new[]{a,b},"Лимит страниц",now);var decoded=Decode(data,id,now);
        Check(decoded.Length==2&&SameRows(a,decoded[0])&&!SameRows(a,b));
        Check(Decode(JsonSerializer.SerializeToUtf8Bytes(a),id,now).Length==1);
        Reject(()=>Decode(data,"76561198000000001",now));Reject(()=>Encode(id,new[]{a,b with{SteamId="76561198000000001"}},"Лимит",now));
        Reject(()=>Encode(id,Enumerable.Repeat(a,17).ToArray(),"Лимит",now));
        Reject(()=>Decode(System.Text.Encoding.UTF8.GetBytes("{\"Format\":\"SCPS-MarketHistory-Batch-1\",\"Format\":\"SCPS-MarketHistory-Batch-1\"}"),id,now));
        Check(Trading350Rc8.Merge(id,decoded,now).Rows.Length==2);
    }
}
