using System.IO;
namespace SteamCardProfitScanner;

// Local, read-only estimates. No Steam mutations and no network requests.
internal static class Trading350
{
    internal sealed record Execution(long Requested,long Filled,decimal Total);
    internal static Execution Estimate(MarketPlus280.Level[] levels,long quantity,bool sell,long minFee)
    {
        if(quantity<1||quantity>1_000_000||minFee<1||levels.Length>10_000)
            throw new InvalidDataException("Некорректные параметры оценки объёма.");
        long cumulative=0,filled=0;decimal total=0,previous=0;
        // Validate every level even if earlier levels already satisfy the requested amount.
        foreach(var level in levels)
        {
            if(level.Price<=0||level.Price>1_000_000_000m||level.Price*100!=decimal.Truncate(level.Price*100)
                ||level.Quantity<=0||level.Quantity>long.MaxValue-cumulative
                ||(cumulative>0&&(sell?level.Price>=previous:level.Price<=previous)))
                throw new InvalidDataException("Некорректный уровень стакана.");
            cumulative+=level.Quantity;
            if(level.Cumulative!=cumulative)throw new InvalidDataException("Несогласованный объём стакана.");
            previous=level.Price;
            long take=Math.Min(quantity-filled,level.Quantity);
            if(take==0)continue;
            total+=take*(sell?Rules150.Net(level.Price,minFee)/100m:level.Price);
            filled+=take;
        }
        return new(quantity,filled,total);
    }

    internal sealed record Reconciliation(int App,string Item,long? LedgerQuantity,long? InventoryQuantity,long? Difference,DateTimeOffset? InventoryAt,string Status);
    internal static Reconciliation[] Reconcile(MarketPlus280.FifoReport report,IReadOnlyDictionary<int,InventoryUnified151?> snapshots,DateTimeOffset now)
    {
        // Do not add monetary values across currencies. Inventory has no currency; compare quantities only.
        var inventory=new Dictionary<int,Dictionary<string,long>>();
        foreach(var (app,snapshot) in snapshots)
        {
            if(snapshot==null||snapshot.At==default||snapshot.At>now||now-snapshot.At>TimeSpan.FromHours(24)||snapshot.Rows==null
                ||snapshot.Rows.Any(r=>r==null||string.IsNullOrWhiteSpace(r.Hash)||r.Quantity<=0))continue;
            try{inventory[app]=snapshot.Rows.GroupBy(r=>r.Hash,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Sum(r=>r.Quantity),StringComparer.Ordinal);}
            catch(OverflowException){/* Invalid snapshot: do not treat it as empty. */}
        }
        var linked=report.Positions.GroupBy(p=>(p.App,p.Item)).Select(g=>{
            int app=g.Key.App;string item=g.Key.Item;
            long? ledger=g.Any(p=>p.Cost==null)||report.Unassigned!=0||report.OrphanLinks!=0?null:g.Sum(p=>p.Quantity);
            DateTimeOffset? at=snapshots.TryGetValue(app,out var snapshot)?snapshot?.At:null;
            long? actual=inventory.TryGetValue(app,out var rows)?rows.GetValueOrDefault(item):null;
            long? difference=ledger.HasValue&&actual.HasValue?actual.Value-ledger.Value:null;
            string status=ledger==null?"Неполный или неоднозначный журнал":actual==null?"Нет свежего корректного снимка":difference==0?"Совпадает по журналу":"Расхождение; проверьте историю, подарки и обмены";
            return new Reconciliation(app,item,ledger,actual,difference,at,status);
        }).ToList();
        var known=linked.Select(x=>(x.App,x.Item)).ToHashSet();
        foreach(var (app,rows) in inventory)
            foreach(var (item,quantity) in rows)
                if(!known.Contains((app,item)))linked.Add(new(app,item,null,quantity,null,snapshots[app]?.At,"Нет привязанных операций; происхождение и себестоимость неизвестны"));
        return linked.OrderBy(x=>x.App).ThenBy(x=>x.Item,StringComparer.Ordinal).ToArray();
    }
    internal static void Tests()
    {
        void Check(bool ok,string reason){if(!ok)throw new Exception("Trading350: "+reason);}
        var bids=new[]{new MarketPlus280.Level(10m,2,2),new MarketPlus280.Level(9m,3,5)};
        var sell=Estimate(bids,7,true,1);
        Check(sell.Requested==7&&sell.Filled==5&&sell.Total==(2*Rules150.Net(10m,1)+3*Rules150.Net(9m,1))/100m,"partial sale across price levels");
        var buy=Estimate(new[]{new MarketPlus280.Level(11m,1,1),new MarketPlus280.Level(12m,3,4)},3,false,1);
        Check(buy.Filled==3&&buy.Total==35m,"buy across price levels");
        Check(Estimate(Array.Empty<MarketPlus280.Level>(),2,true,1).Filled==0,"empty depth");
        bool rejected=false;try{Estimate(new[]{bids[0],bids[1] with{Cumulative=4}},1,true,1);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"validate unused levels");
        var now=DateTimeOffset.UtcNow;
        var a=new LedgerEntry(Guid.NewGuid(),now.AddDays(-3),730,"Item","USD","Покупка",12m,"");
        var b=a with{Id=Guid.NewGuid(),At=now.AddDays(-2),Kind="Продажа (чистыми)",Amount=8m};
        var allocations=new[]{new MarketPlus280.Allocation(a.Id,730,"Item",3),new MarketPlus280.Allocation(b.Id,730,"Item",1)};
        var report=MarketPlus280.Fifo(new[]{a,b},allocations,now);
        Check(report.Positions.Single().Quantity==2&&report.Positions.Single().Cost==8m&&report.Sales.Single().Profit==4m,"FIFO open position and profit");
        var snapshot=new InventoryUnified151(now.AddMinutes(-1),new[]{new InventoryEntry151("Item",null,"","","",3,true,true,"")});
        var snapshots=new Dictionary<int,InventoryUnified151?>{{730,snapshot}};
        Check(Reconcile(report,snapshots,now).Single().Difference==1,"inventory mismatch");
        snapshots[730]=snapshot with{At=now.AddHours(-25)};
        Check(Reconcile(report,snapshots,now).Single().Difference==null,"stale inventory");
        snapshots[730]=snapshot;
        Check(Reconcile(report with{Unassigned=1},snapshots,now).Single().LedgerQuantity==null,"unassigned ledger");
        Check(Reconcile(report with{OrphanLinks=1},snapshots,now).Single().Difference==null,"orphan link");
        var tied=MarketPlus280.Fifo(new[]{a,b with{At=a.At}},allocations,now);
        Check(tied.Positions.Single().Cost==null&&Reconcile(tied,snapshots,now).Single().LedgerQuantity==null,"ambiguous FIFO");
        var other=a with{Id=Guid.NewGuid(),Currency="EUR",Amount=9m};
        var multi=MarketPlus280.Fifo(new[]{a,b,other},allocations.Append(new MarketPlus280.Allocation(other.Id,730,"Item",1)).ToArray(),now);
        Check(multi.Positions.Length==2&&Reconcile(multi,snapshots,now).Single().Difference==0,"currency-separated cost, quantity combined");
    }
}
