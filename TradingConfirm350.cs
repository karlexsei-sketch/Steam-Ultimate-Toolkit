using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
namespace SteamCardProfitScanner;

// Evidence-bound batch confirmations, not inference from localized financial text.
internal static class TradingConfirm350
{
    internal const string Format="SCPS-MarketConfirmations-1";
    internal sealed record Confirmation(int RowIndex,string EvidenceHash,Trading350Rc8.Row Evidence,bool Confirmed,string ExternalId,string Date,string AppId,string Currency,string Kind,string Amount);
    internal sealed record Packet(string Format,string SteamId,Confirmation[] Rows);
    static string Hash(Trading350Rc8.ReviewRow row)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(row)));
    internal static Packet Template(string account,Trading350Rc8.Review review,int[] indices)
    {
        if(!SteamIdentity142.Valid(account)||indices.Length is <1 or >1000||indices.Distinct().Count()!=indices.Length||indices.Any(i=>i<0||i>=review.Rows.Length))
            throw new InvalidDataException("Выберите от 1 до 1000 разных строк.");
        return new(Format,account,indices.Select(i=>new Confirmation(i,Hash(review.Rows[i]),review.Rows[i].Evidence,false,"","","","","","")).ToArray());
    }
    internal static LedgerEntry[] Read(byte[] bytes,string account,Trading350Rc8.Review review,DateTimeOffset now)
    {
        if(bytes.LongLength>LedgerSync170.MaxBytes||!SteamIdentity142.Valid(account))throw new InvalidDataException("Недопустимый размер или аккаунт.");
        using var doc=JsonDocument.Parse(LedgerRecovery309.NormalizeJson(bytes));
        if(doc.RootElement.ValueKind!=JsonValueKind.Object||!Ledger316.UniqueFields(doc.RootElement))throw new InvalidDataException("Некорректный формат подтверждений.");
        var p=doc.RootElement.Deserialize<Packet>()??throw new InvalidDataException("Пакет отсутствует.");
        if(p.Format!=Format||p.SteamId!=account||p.Rows==null||p.Rows.Length is <1 or >1000||p.Rows.Any(r=>r==null)||p.Rows.Select(r=>r.RowIndex).Distinct().Count()!=p.Rows.Length)
            throw new InvalidDataException("Неверный аккаунт, формат или повтор строки.");
        var result=new List<LedgerEntry>();var ids=new HashSet<Guid>();
        foreach(var r in p.Rows){
            if(r.RowIndex<0||r.RowIndex>=review.Rows.Length||r.EvidenceHash!=Hash(review.Rows[r.RowIndex])||r.Evidence!=review.Rows[r.RowIndex].Evidence)
                throw new InvalidDataException("Строка не соответствует исходной сверке. Откройте те же снимки в том же порядке.");
            if(!r.Confirmed)continue;
            if(new[]{r.ExternalId,r.Date,r.AppId,r.Currency,r.Kind,r.Amount}.Any(string.IsNullOrWhiteSpace))throw new InvalidDataException("Не заполнены подтверждённые поля.");
            var entry=Trading350Rc8.Normalize(account,review.Rows[r.RowIndex],r.ExternalId,r.Date,r.AppId,r.Currency,r.Kind,r.Amount,now);
            if(!ids.Add(entry.Id))throw new InvalidDataException("Повтор внешнего ID сделки в пакете.");
            result.Add(entry);
        }
        if(result.Count==0)throw new InvalidDataException("Нет строк с Confirmed=true.");
        return result.ToArray();
    }
    internal static void Tests()
    {
        const string id="76561198000000000";var now=DateTimeOffset.UtcNow;
        var row=new Trading350Rc8.Row("history_row_1","1 Dec","Item","CS2","$1.00","+");
        var review=new Trading350Rc8.Review(new[]{new Trading350Rc8.ReviewRow(row,now,"ID DOM (не ID сделки)"),new Trading350Rc8.ReviewRow(row with{RowId="history_row_2"},now,"ID DOM (не ID сделки)")},0,0,0);
        var p=Template(id,review,new[]{0,1});
        var c=p.Rows[0] with{Confirmed=true,ExternalId="tx-1",Date=now.AddDays(-1).ToString("O",System.Globalization.CultureInfo.InvariantCulture),AppId="730",Currency="USD",Kind="Покупка",Amount="1.00"};
        LedgerEntry[] Parse(Packet x)=>Read(JsonSerializer.SerializeToUtf8Bytes(x),id,review,now);
        void Reject(Action act){try{act();}catch(InvalidDataException){return;}throw new Exception("Unsafe confirmation accepted");}
        if(Parse(p with{Rows=new[]{c,p.Rows[1]}}).Single().Amount!=1m)throw new Exception("Confirmation batch");
        Reject(()=>Parse(p));Reject(()=>Parse(p with{SteamId="76561198000000001"}));
        Reject(()=>Parse(p with{Rows=new[]{c with{EvidenceHash="bad"}}}));
        Reject(()=>Parse(p with{Rows=new[]{c,c}}));Reject(()=>Parse(p with{Rows=new[]{c with{ExternalId="history_row_1"}}}));
        Reject(()=>Parse(p with{Rows=new[]{c,p.Rows[1] with{Confirmed=true,ExternalId=c.ExternalId,Date=c.Date,AppId=c.AppId,Currency=c.Currency,Kind=c.Kind,Amount=c.Amount}}}));
    }
}
