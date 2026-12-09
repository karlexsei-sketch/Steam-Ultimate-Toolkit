using System.IO;
namespace SteamCardProfitScanner;
// Public metadata is region-specific; ownership and playtime never enter this cache.
internal static class LibraryMetadata401
{
    static string Key(string region)=>"library-meta401/"+(System.Text.RegularExpressions.Regex.IsMatch(region,"^[A-Z]{2}$")?region:throw new InvalidDataException("Invalid region"))+".json";
    internal static Dictionary<int,GameMeta150> Read(string region,IEnumerable<int> owned,IEnumerable<GameMeta150> prior)
    {
        var ids=owned.ToHashSet();return prior.Concat(LocalState.Read<GameMeta150[]>(Key(region))??Array.Empty<GameMeta150>()).Where(x=>ids.Contains(x.AppId)&&!string.IsNullOrWhiteSpace(x.Name)).GroupBy(x=>x.AppId).ToDictionary(g=>g.Key,g=>g.OrderByDescending(x=>x.At).First());
    }
    static readonly object batchGate=new();
    internal static GameMeta150[] Merge(IEnumerable<GameMeta150> previous,IEnumerable<GameMeta150> incoming)=>previous.Concat(incoming).Where(x=>x.AppId>0&&!string.IsNullOrWhiteSpace(x.Name)).GroupBy(x=>x.AppId).Select(g=>g.OrderByDescending(x=>x.At).First()).OrderBy(x=>x.AppId).ToArray();
    internal static void Save(string region,GameMeta150 meta)=>SaveBatch(region,new[]{meta});
    internal static void SaveBatch(string region,IEnumerable<GameMeta150> batch){var incoming=batch.ToArray();if(incoming.Length==0)return;lock(batchGate){var key=Key(region);LocalState.Write(key,Merge(LocalState.Read<GameMeta150[]>(key)??Array.Empty<GameMeta150>(),incoming));}}
    internal static int[] Pending(IEnumerable<int> owned,IReadOnlyDictionary<int,GameMeta150> known,IReadOnlyDictionary<int,DateTimeOffset> unavailable)=>owned.Distinct().Where(x=>x>0&&!known.ContainsKey(x)&&!unavailable.ContainsKey(x)).Order().ToArray();
    internal static void Tests(){var now=DateTimeOffset.UtcNow;var known=new Dictionary<int,GameMeta150>{{1,new(1,"One","","","",null,"",now)}};var pending=Pending(Enumerable.Range(1,30000).Concat(new[]{1,2}),known,new Dictionary<int,DateTimeOffset>{{2,now}});if(pending.Length!=29998||pending[0]!=3||pending[^1]!=30000)throw new Exception("Metadata cursor");var merged=Merge(known.Values,new[]{known[1] with{At=now.AddMinutes(-1),Name="Old"},new GameMeta150(2,"Two","","","",null,"",now)});if(merged.Length!=2||merged[0].Name!="One"||merged[1].AppId!=2)throw new Exception("Metadata batch merge");}
}
