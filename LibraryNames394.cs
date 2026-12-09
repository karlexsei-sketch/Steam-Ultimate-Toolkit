namespace SteamCardProfitScanner;
internal static class LibraryNames394
{
    internal const int BatchLimit=40;
    internal static bool Stop(int consecutiveMisses)=>consecutiveMisses>=10;
    internal static Dictionary<int,DateTimeOffset> Prune(Dictionary<int,DateTimeOffset>? old,DateTimeOffset now)=>(old??new()).Where(x=>x.Key>0&&x.Value<=now&&now-x.Value<TimeSpan.FromHours(24)).ToDictionary(x=>x.Key,x=>x.Value);
    internal static void Tests(){var now=DateTimeOffset.UtcNow;var d=Prune(new(){{1,now.AddHours(-23)},{2,now.AddHours(-24)},{3,now.AddMinutes(1)},{-4,now}},now);if(d.Count!=1||!d.ContainsKey(1)||Stop(9)||!Stop(10)||BatchLimit!=40)throw new Exception("Library negative cache and bounds");}
}
