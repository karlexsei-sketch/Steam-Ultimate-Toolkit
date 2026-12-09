namespace SteamCardProfitScanner;
internal static class LibraryRefresh144
{
    internal static TimeSpan Delay(DateTimeOffset now,DateTimeOffset? storeUntil,DateTimeOffset? communityUntil,bool ownershipVerified,int missing,bool failed)
    {
        // No retry before the relevant host's recorded cooldown. Normal missing titles may be delisted or DLC.
        var baseDelay=failed||!ownershipVerified?TimeSpan.FromMinutes(5):missing>0?TimeSpan.FromHours(6):TimeSpan.Zero;
        if(storeUntil is DateTimeOffset s&&(missing>0||!ownershipVerified)&&s-now>baseDelay)baseDelay=s-now;
        if(communityUntil is DateTimeOffset c&&!ownershipVerified&&c-now>baseDelay)baseDelay=c-now;
        return baseDelay;
    }
    internal static string CustomText(bool enabled,string? startup,string? fallback)=>enabled?(!string.IsNullOrWhiteSpace(startup)?startup.Trim():fallback?.Trim()??string.Empty):string.Empty;
}
