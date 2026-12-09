using System.IO;
using System.Net;
using System.Net.Http;
namespace SteamCardProfitScanner;
internal static class Regression300
{
    sealed class Handler:HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("12345678")});
    }
    internal static void Tests()
    {
        if(!SteamCore160.CanCache(new Uri("https://store.steampowered.com/api/appdetails?appids=730"))||SteamCore160.CanCache(new Uri("https://store.steampowered.com/api/appdetails?key=secret"))||SteamCore160.CanCache(new Uri("https://steamcommunity.com/my/home"))||SteamCore160.CanCache(new Uri("https://store.steampowered.com:444/api/appdetails")))throw new Exception("Cache allowlist");
        Task.Run(async ()=>{using var client=new HttpClient(new Handler());using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(10));using var r=new HttpRequestMessage(HttpMethod.Get,"https://qa300-body.invalid/");var ok=await SteamLimits121.ReadBounded300(client,r,8,cts.Token);using(ok.Response){if(ok.Body.Length!=8)throw new Exception("Bounded response");}bool rejected=false;using var bad=new HttpRequestMessage(HttpMethod.Get,"https://qa300-oversize.invalid/");try{var result=await SteamLimits121.ReadBounded300(client,bad,7,cts.Token);result.Response.Dispose();}catch(InvalidDataException){rejected=true;}if(!rejected||SteamLimits121.GlobalInFlight290!=0)throw new Exception("Oversize response or gate leak");}).GetAwaiter().GetResult();
        var folder=Path.Combine(Path.GetTempPath(),"scps300-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);try{var now=DateTime.UtcNow;string name=new string('A',64)+".json";var expired=Path.Combine(folder,name);File.WriteAllText(expired,"{}");File.SetLastWriteTimeUtc(expired,now.AddHours(-1));var keep=Path.Combine(folder,"settings.json");File.WriteAllText(keep,"{}");SteamParser.PruneDisk300(folder,now);if(File.Exists(expired)||!File.Exists(keep))throw new Exception("Cache prune scope");}finally{Directory.Delete(folder,true);}
    }
}
