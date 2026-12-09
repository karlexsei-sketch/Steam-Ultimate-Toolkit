using System.IO;
using System.Text.Json;

namespace SteamCardProfitScanner;
// Explicit opt-in audit, fixed public IDs, disposable state, no API keys or cookies.
internal static class AuditPublic303
{
    internal sealed record QuoteEvidence(string Product,string Kind,string Region,decimal Price,string Currency,string Path,string Parser,string? DeclaredRegion,bool Comparable);
    internal sealed record Check(string Source,string State,int Count,string Details){public int ComparableCount{get;init;} public long ElapsedMs{get;init;} public QuoteEvidence[] Quotes{get;init;}=Array.Empty<QuoteEvidence>();}
    internal static void Run(){try{RunAsync().GetAwaiter().GetResult();}catch(Exception e){File.WriteAllText(Audit301.PathFor("public-services-error.json"),JsonSerializer.Serialize(new{completed=false,error=e.GetType().Name,version=Stability130.Version154}));Environment.ExitCode=1;}}
    static async Task RunAsync(){
        using var lifetime=new CancellationTokenSource(TimeSpan.FromMinutes(6));var ct=lifetime.Token;
        var jobs=new List<(string Name,Func<CancellationToken,Task<Check>> Run)>();
        jobs.Add(("Steam rarity (1091500)",async token=>{var r=await Achievement230.Refresh(1091500,token);return new("Steam rarity (1091500)","PASS",r.Rows.Length,"Public rarity response parsed; personal progress not tested.");}));
        jobs.Add(("Steam Store (782330 / KZ)",async token=>{using var parser=new SteamParser();var r=await parser.StoreSnapshot220(782330,"KZ",token);return new Check("Steam Store (782330 / KZ)",r.Price.HasValue?"PASS":"BLOCKED",r.Price.HasValue?1:0,"Regional price presence; not a purchase or independent quote validation."){ComparableCount=r.Price.HasValue&&r.Region=="KZ"?1:0,Quotes=r.Price is decimal price?new[]{new QuoteEvidence(r.Name,"Издание не уточнено",r.Region,price,r.Currency,"https://store.steampowered.com/app/782330/","Steam / сейчас",r.Region,r.Region=="KZ")}:Array.Empty<QuoteEvidence>()};}));
        jobs.Add(("CheapShark",async token=>{var r=await Store220.Compare(782330,token);return new("CheapShark",r.Deals.Length>0?"PASS":"BLOCKED",r.Deals.Length,"Exact AppID match; offer availability and activation not verified.");}));
        foreach(var shop in StoreCompare221.Shops)jobs.Add((shop.Name,async token=>{
            // Fixed public audit candidates only, no prices prefilled and no default links for user accounts.
            var candidate=shop.Name switch{
                "Playerok"=>new StoreCompare221.Offer(Guid.Empty,782330,shop.Name,"DOOM Eternal ключ (СНГ) (Steam)","Ключ Steam","Проверить регион",0,"RUB","https://playerok.com/products/d1362adc7a60-doom-eternal-klyuch-sng-steam","Audit candidate",DateTimeOffset.UtcNow),
                "GGsel"=>new StoreCompare221.Offer(Guid.Empty,782330,shop.Name,"DOOM ETERNAL STEAM KEY","Ключ Steam","Проверить регион",0,"RUB","https://ggsel.net/en/catalog/product/doom-eternal-steam-key-3650584","Audit candidate",DateTimeOffset.UtcNow),
                _=>null};
            var links=candidate is null?Array.Empty<StoreCompare221.Offer>():new[]{candidate!};
            var r=await StoreLive222.Search(shop,782330,"DOOM Eternal",links,token,"KZ");
            var state=Store306.AuditState(r);if(shop.Name=="Playerok"&&r.Offers.Length>0)state="PARTIAL";
            return new Check(shop.Name,state,r.Offers.Length,r.Status+(candidate is null?"":" | Public direct-link candidate; no automatic discovery or activation confirmation.")){ComparableCount=r.Offers.Count(o=>Store308.Comparable(o,"KZ")),Quotes=r.Offers.Select(o=>new QuoteEvidence(o.Product,o.Kind,o.Region,o.Price,o.Currency,Uri.TryCreate(o.Url,UriKind.Absolute,out var u)?u.GetLeftPart(UriPartial.Path):"",o.Source,o.DeclaredRegion,Store308.Comparable(o,"KZ"))).ToArray()};
        }));
        var finished=new List<Check>();var sync=new object();
        void Save(bool completed){var path=Audit301.PathFor("public-services.json");File.WriteAllText(path+".tmp",JsonSerializer.Serialize(new{completed,version=Stability130.Version154,at=DateTimeOffset.UtcNow,expected=jobs.Count,scope="Public read-only; PASS = response parsed; PARTIAL = fallback or direct-link response, not full automatic discovery; BLOCKED = no confirmed response; ComparableCount = selected country explicitly declared, not verified activation; no personal progress or transaction test.",checks=finished.ToArray()},new JsonSerializerOptions{WriteIndented=true}));File.Move(path+".tmp",path,true);}
        Save(false);using var gate=new SemaphoreSlim(3);
        async Task<Check> Probe((string Name,Func<CancellationToken,Task<Check>> Run) j){
            try{await gate.WaitAsync(ct);}catch(OperationCanceledException){return new(j.Name,"BLOCKED",0,"Audit time limit reached.");}
            var watch=System.Diagnostics.Stopwatch.StartNew();
            try{using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(85));var result=await j.Run(timeout.Token);return result with{ElapsedMs=watch.ElapsedMilliseconds};}
            catch(SteamAccessException e){return new Check(j.Name,"BLOCKED",0,e.Message){ElapsedMs=watch.ElapsedMilliseconds};}catch(OperationCanceledException){return new Check(j.Name,"BLOCKED",0,"Timeout/cancelled."){ElapsedMs=watch.ElapsedMilliseconds};}catch(InvalidDataException e){return new Check(j.Name,"BLOCKED",0,e.Message){ElapsedMs=watch.ElapsedMilliseconds};}catch(Exception e){return new Check(j.Name,"BLOCKED",0,e.GetType().Name){ElapsedMs=watch.ElapsedMilliseconds};}
            finally{gate.Release();}
        }
        await Task.WhenAll(jobs.Select(async j=>{var result=await Probe(j);lock(sync){finished.Add(result);Save(false);}}));lock(sync)Save(true);
    }
}
