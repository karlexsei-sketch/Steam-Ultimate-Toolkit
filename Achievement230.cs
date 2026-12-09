using System.Globalization;
using System.IO;
using System.Text.Json;

namespace SteamCardProfitScanner;

internal static class Achievement230
{
    internal sealed record Rarity(string Key,double Percent);
    internal sealed record RaritySnapshot(DateTimeOffset At,Rarity[] Rows);
    internal sealed record Progress(int Earned,int Total,double? Percent,bool Complete,bool Confirmed);
    internal sealed record Comparison(int SharedEarned,int OnlyMine,int OnlyFriend,int Neither,int Unknown);
    internal sealed record HistoryRow(string Key,string Name,long? UnlockUnix,DateTimeOffset? Observed,bool EarnedNow);
    static string FileFor(int app)=>"achievement-rarity230-"+app.ToString(CultureInfo.InvariantCulture)+".json";
    internal static RaritySnapshot? Cached(int app)=>app>0?LocalState.Read<RaritySnapshot>(FileFor(app)):null;
    internal static Rarity[] ParseRarity(JsonElement root)
    {
        if(!root.TryGetProperty("achievementpercentages",out var p)||!p.TryGetProperty("achievements",out var list)||list.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("Нет глобальной статистики Steam.");
        var seen=new Dictionary<string,double>(StringComparer.Ordinal);var rows=new List<Rarity>();
        foreach(var e in list.EnumerateArray()){
            if(e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty("name",out var n)||n.ValueKind!=JsonValueKind.String||string.IsNullOrWhiteSpace(n.GetString())||!e.TryGetProperty("percent",out var v)||!TryPercent(v,out var percent))throw new InvalidDataException("Некорректная глобальная статистика Steam: имя или процент.");
            var key=n.GetString()!;if(seen.TryGetValue(key,out var prior)){if(prior!=percent)throw new InvalidDataException("Steam вернул противоречивые проценты одного достижения.");continue;}
            seen.Add(key,percent);rows.Add(new(key,percent));
        }
        if(rows.Count==0)throw new InvalidDataException("Steam не вернул глобальные достижения; прежний снимок сохранён.");
        return rows.OrderBy(x=>x.Percent).ThenBy(x=>x.Key,StringComparer.Ordinal).ToArray();
    }
    internal static bool TryPercent(JsonElement v,out double percent)
    {
        percent=0;
        bool ok=v.ValueKind==JsonValueKind.Number?v.TryGetDouble(out percent):v.ValueKind==JsonValueKind.String&&double.TryParse(v.GetString(),NumberStyles.Float,CultureInfo.InvariantCulture,out percent);
        return ok&&double.IsFinite(percent)&&percent>=0&&percent<=100;
    }
    internal static async Task<RaritySnapshot> Refresh(int app,CancellationToken ct)
    {
        if(app<=0)throw new InvalidDataException("Некорректный AppID.");
        var cached=Cached(app);if(cached!=null&&cached.Rows.Length>0){var age=DateTimeOffset.UtcNow-cached.At;if(age>=TimeSpan.Zero&&age<TimeSpan.FromHours(24))return cached;}
        using var http=Library111.Http();var raw=await PublicMetadata290.Text(http,"https://api.steampowered.com/ISteamUserStats/GetGlobalAchievementPercentagesForApp/v2/?gameid="+app.ToString(CultureInfo.InvariantCulture),ct);
        using var doc=JsonDocument.Parse(raw);var fresh=new RaritySnapshot(DateTimeOffset.UtcNow,ParseRarity(doc.RootElement));ct.ThrowIfCancellationRequested();LocalState.Write(FileFor(app),fresh);return fresh;
    }
    internal static string Classify(double? p)=>p switch{null=>"Нет данных",<=1=>"Очень редкое",<=5=>"Редкое",<=20=>"Необычное",_=>"Обычное"};
    internal static Progress Summarize(Social190.Achievement[] rows,RaritySnapshot? rarity)
    {
        var keys=rows.Select(x=>x.Key).ToHashSet(StringComparer.Ordinal);
        if(keys.Count!=rows.Length||keys.Any(string.IsNullOrWhiteSpace))return new(0,0,null,false,false);
        var earned=rows.Count(x=>x.Earned);
        bool confirmed=rows.Length>0&&keys.Count==rows.Length&&rarity!=null&&rarity.Rows.Length==rows.Length&&keys.SetEquals(rarity.Rows.Select(x=>x.Key));
        return new(earned,rows.Length,rows.Length>0?100d*earned/rows.Length:null,rows.Length>0&&earned==rows.Length,confirmed);
    }
    internal static Comparison Compare(Social190.Achievement[] mine,Social190.Achievement[] friend)
    {
        var a=mine.ToDictionary(x=>x.Key,StringComparer.Ordinal);var b=friend.ToDictionary(x=>x.Key,StringComparer.Ordinal);int both=0,own=0,other=0,neither=0,unknown=0;
        foreach(var key in a.Keys.Union(b.Keys,StringComparer.Ordinal)){if(!a.TryGetValue(key,out var m)||!b.TryGetValue(key,out var f)){unknown++;continue;}if(m.Earned&&f.Earned)both++;else if(m.Earned)own++;else if(f.Earned)other++;else neither++;}
        return new(both,own,other,neither,unknown);
    }
    internal static HistoryRow[] History(Social190.AchievementSnapshot? snapshot)
    {
        if(snapshot==null)return Array.Empty<HistoryRow>();
        var observed=snapshot.History.GroupBy(x=>x.Key,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.OrderBy(x=>x.Observed).First(),StringComparer.Ordinal);
        var current=snapshot.Rows.ToDictionary(x=>x.Key,StringComparer.Ordinal);
        return current.Values.Where(x=>x.Earned).Select(x=>new HistoryRow(x.Key,x.Name,x.UnlockUnix??observed.GetValueOrDefault(x.Key)?.UnlockUnix,observed.GetValueOrDefault(x.Key)?.Observed,true))
            .Concat(observed.Values.Where(x=>!current.TryGetValue(x.Key,out var row)||!row.Earned).Select(x=>new HistoryRow(x.Key,x.Name,x.UnlockUnix,x.Observed,false)))
            .OrderByDescending(x=>x.UnlockUnix??x.Observed?.ToUnixTimeSeconds()??0).ThenBy(x=>x.Key,StringComparer.Ordinal).ToArray();
    }
    internal static string HistoryFile(string id,int app)=>AccountData110.FileFor(id,"achievement-history190-"+app.ToString(CultureInfo.InvariantCulture));
    internal static void Tests()
    {
        using var doc=JsonDocument.Parse("{\"achievementpercentages\":{\"achievements\":[{\"name\":\"A\",\"percent\":0},{\"name\":\"B\",\"percent\":25}]}}");
        var rare=new RaritySnapshot(DateTimeOffset.UtcNow,ParseRarity(doc.RootElement));if(rare.Rows[0].Percent!=0||Classify(null)!="Нет данных"||Classify(0)!="Очень редкое")throw new Exception("Achievement rarity");
        using var malformed=JsonDocument.Parse("{\"achievementpercentages\":{\"achievements\":[{\"name\":\"A\",\"percent\":101}]}}");bool rejected=false;try{ParseRarity(malformed.RootElement);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Achievement invalid percent");
        var mine=new[]{new Social190.Achievement("A","A",true,123),new Social190.Achievement("B","B",true,null)};var complete=Summarize(mine,rare);if(!complete.Complete||!complete.Confirmed||complete.Percent!=100||Summarize(Array.Empty<Social190.Achievement>(),rare).Complete||Summarize(mine.Take(1).ToArray(),rare).Confirmed)throw new Exception("Achievement completion");
        if(Summarize(new[]{mine[0],mine[0]},rare).Complete||Summarize(new[]{mine[0],mine[0]},rare).Percent!=null)throw new Exception("Achievement350 duplicate keys");
        var cmp=Compare(mine,new[]{new Social190.Achievement("A","A",false,null),new Social190.Achievement("C","C",true,123)});if(cmp.OnlyMine!=1||cmp.Unknown!=2||cmp.OnlyFriend!=0)throw new Exception("Achievement comparison unknown");
        var history=History(new Social190.AchievementSnapshot(DateTimeOffset.UtcNow,mine,Array.Empty<Social190.AchievementChange>()));if(history.Length!=2||history[0].Observed!=null||history[0].UnlockUnix!=123)throw new Exception("Achievement baseline history");
    }
}
