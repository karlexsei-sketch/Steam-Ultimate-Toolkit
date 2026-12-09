using System.Globalization;
namespace SteamCardProfitScanner;
internal static class Cooldown157
{
    internal static string Remaining(DateTimeOffset until,DateTimeOffset now)
    {
        var seconds=(long)Math.Max(0,Math.Ceiling((until-now).TotalSeconds));
        return string.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}:{2:00}",seconds/3600,seconds/60%60,seconds%60);
    }
    internal static void Tests()
    {
        var now=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);
        foreach(var x in new[]{(0d,"00:00:00"),(-1d,"00:00:00"),(0.01d,"00:00:01"),(60d,"00:01:00"),(3661d,"01:01:01"),(90061d,"25:01:01")})
            if(Remaining(now.AddSeconds(x.Item1),now)!=x.Item2)throw new Exception("Cooldown countdown: "+x.Item2);
    }
}
