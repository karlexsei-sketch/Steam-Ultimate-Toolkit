using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;

// Account-scoped, append-only import of explicit item links to existing ledger entries.
internal static class Trading350Rc7
{
    internal sealed record Packet(string Format,string SteamId,MarketPlus280.Allocation[] Allocations);
    internal sealed record Plan(MarketPlus280.Allocation[] Added,int Identical,MarketPlus280.Allocation[] Combined);
    internal const string Format="SCPS-Allocations-1";
    internal static Packet Read(string path)=>Ledger318.Decode<Packet>(LedgerRecovery309.JsonBytes(path));
    internal static Plan Prepare(string account,LedgerEntry[] entries,MarketPlus280.Allocation[] current,Packet packet,DateTimeOffset now)
    {
        if(!IdleWorker104.IsSteamId(account)||packet==null||packet.Format!=Format||packet.SteamId!=account||packet.Allocations==null||packet.Allocations.Length>100000||current.Length>100000||entries.Length>100000)
            throw new InvalidDataException("Неверный формат, SteamID или превышен лимит привязок.");
        var ids=new HashSet<Guid>();foreach(var entry in entries){LedgerSync170.Validate(entry,now);if(!ids.Add(entry.Id))throw new InvalidDataException("Повтор ID в журнале.");}
        var map=new Dictionary<Guid,MarketPlus280.Allocation>();
        foreach(var a in current){if(a==null||!MarketPlus280.Valid(a)||!map.TryAdd(a.Id,a))throw new InvalidDataException("Повреждены существующие привязки.");}
        var added=new List<MarketPlus280.Allocation>();int identical=0;
        foreach(var a in packet.Allocations){
            if(a==null||!MarketPlus280.Valid(a)||!ids.Contains(a.Id))throw new InvalidDataException("Привязка некорректна или операция отсутствует в текущем журнале.");
            if(map.TryGetValue(a.Id,out var previous)){if(previous!=a)throw new InvalidDataException("Конфликт привязки: "+a.Id);identical++;continue;}
            map.Add(a.Id,a);added.Add(a);
            if(map.Count>100000)throw new InvalidDataException("Превышен лимит привязок.");
        }
        var combined=current.Concat(added).ToArray();
        if(JsonSerializer.SerializeToUtf8Bytes(combined).LongLength>LedgerSync170.MaxBytes)throw new InvalidDataException("Итоговый файл привязок превышает 32 МиБ.");
        return new(added.ToArray(),identical,combined);
    }
    internal static void Tests()
    {
        void Check(bool ok,string reason){if(!ok)throw new Exception("Trading350Rc7: "+reason);}
        void Reject(Action act,string reason){try{act();}catch(InvalidDataException){return;}throw new Exception("Trading350Rc7 accepted "+reason);}
        const string account="76561198000000000";var now=DateTimeOffset.UtcNow;
        var a=new LedgerEntry(Guid.NewGuid(),now.AddDays(-2),730,"Item","USD","Покупка",12m,"");
        var b=a with{Id=Guid.NewGuid(),At=now.AddDays(-1)};
        var link=new MarketPlus280.Allocation(a.Id,730,"Item",2);var other=link with{Id=b.Id};
        var packet=new Packet(Format,account,new[]{link,other,other});
        var plan=Prepare(account,new[]{a,b},new[]{link},packet,now);
        Check(plan.Added.SequenceEqual(new[]{other})&&plan.Identical==2&&plan.Combined.Length==2,"idempotent import");
        Check(Prepare(account,new[]{a,b},plan.Combined,packet,now).Added.Length==0,"repeat import");
        Reject(()=>Prepare(account,new[]{a,b},new[]{link},packet with{SteamId="76561198000000001"},now),"foreign account");
        Reject(()=>Prepare(account,new[]{a,b},new[]{link},packet with{Allocations=new[]{link with{Quantity=3}}},now),"conflict");
        Reject(()=>Prepare(account,new[]{a},new[]{link},packet,now),"missing operation");
        Reject(()=>Prepare(account,new[]{a,b},new[]{link},packet with{Allocations=new[]{other with{Quantity=0}}},now),"invalid quantity");
        Reject(()=>Prepare(account,new[]{a,b},new[]{link,link},packet,now),"duplicate existing links");
        var report=MarketPlus280.Fifo(new[]{a},new[]{link},now);
        var snap=new InventoryUnified151(now.AddMinutes(-1),new[]{new InventoryEntry151("Item",null,"","","",2,true,true,""),new InventoryEntry151("Other",null,"","","",3,true,true,"")});
        var result=Trading350.Reconcile(report,new Dictionary<int,InventoryUnified151?>{{730,snap}},now);
        Check(result.Length==2&&result.Single(x=>x.Item=="Item").Difference==0,"matched position");
        var unmatched=result.Single(x=>x.Item=="Other");Check(unmatched.InventoryQuantity==3&&unmatched.LedgerQuantity==null&&unmatched.Difference==null,"inventory-only unknown cost");
        var empty=Trading350.Reconcile(report,new Dictionary<int,InventoryUnified151?>{{730,snap with{Rows=Array.Empty<InventoryEntry151>()}}},now);
        Check(empty.Single().Difference==-2,"confirmed empty inventory");
        var stale=Trading350.Reconcile(report,new Dictionary<int,InventoryUnified151?>{{730,snap with{At=now.AddHours(-25)}}},now);
        Check(stale.Length==1&&stale.Single().Difference==null,"stale snapshot not expanded");
    }
}
