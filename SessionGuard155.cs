using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace SteamCardProfitScanner;
internal sealed class UserInput155Exception(string message):Exception(message) { }
internal static class SessionGuard155
{
    internal static async Task Verify(CoreWebView2 core,string id,CancellationToken ct)
    {
        var source=core.Source;
        if(!SteamIdentity142.Trusted(source))throw new InvalidOperationException("Открыт неподтверждённый сервис Steam.");
        if(id=="guest"){
            var actual=await Browser111.ReadIdentity154(core,ct);
            if(actual!=null||await Browser111.CookieIdentity154(core,source,ct)!=null)throw new InvalidOperationException("Обнаружена сессия в гостевом профиле. Используйте общую кнопку Steam.");
        }else if(SteamWebPages.InventoryJson(source,id)){
            var actual=await Browser111.CookieIdentity154(core,source,ct);
            Browser111.CheckExpected154(actual??"",id);
        }else await Browser111.RequireId(core,id,ct);
        if(core.Source!=source)throw new InvalidOperationException("Страница Steam изменилась.");
    }
    // All new top-level navigations hide the view until the latest document is verified.
    internal static void Attach(CoreWebView2 core,WebView2 web,string id,Func<bool> active,Func<bool> externalVerification,Action<string> status)
    {
        var navigation=new NavigationEpoch155();
        core.NavigationStarting+=(_,e)=>{
            if(!active())return;
            if(externalVerification()){navigation.Start(e.NavigationId);return;}
            if(Uri.TryCreate(e.Uri,UriKind.Absolute,out var target)&&SteamLimits121.BlockedUntil(target.IdnHost) is DateTimeOffset until){e.Cancel=true;status(SteamLimits121.BlockMessage(target.IdnHost,until));return;}
            if(!SteamIdentity142.Trusted(e.Uri)||new Uri(e.Uri).AbsolutePath.Split('/',StringSplitOptions.RemoveEmptyEntries).Any(x=>x.Equals("login",StringComparison.OrdinalIgnoreCase)||x.Equals("logout",StringComparison.OrdinalIgnoreCase))){e.Cancel=true;status("Для входа или смены аккаунта используйте общую кнопку Steam.");return;}
            navigation.Start(e.NavigationId);web.Visibility=Visibility.Hidden;status("Проверка аккаунта Steam…");
        };
        core.NavigationCompleted+=async(_,e)=>{
            if(!active()||externalVerification()||!navigation.Matches(e.NavigationId))return;
            long ticket=navigation.Epoch;
            try{
                SteamLimits121.RecordBrowserResponse(core.Source,e.HttpStatusCode);
                if((e.HttpStatusCode is 403 or 429 or 503)&&Uri.TryCreate(core.Source,UriKind.Absolute,out var source))throw SteamLimits121.Failure(source,e.HttpStatusCode);
                if(!e.IsSuccess||e.HttpStatusCode>=400)throw new IOException("Steam: HTTP "+e.HttpStatusCode+" / "+e.WebErrorStatus);
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(35));
                await Verify(core,id,timeout.Token);
                if(active()&&!externalVerification()&&navigation.IsCurrent(e.NavigationId,ticket)){web.Visibility=Visibility.Visible;status(id=="guest"?"Гостевой режим • публичные данные":"SteamID подтверждён • "+id);}
            }catch(Exception ex){if(active()&&!externalVerification()&&navigation.IsCurrent(e.NavigationId,ticket)){web.Visibility=Visibility.Hidden;status(ex is SteamAccessException?ex.Message:"Сессия не подтверждена. Восстановите общий вход Steam. "+ex.Message);if(ex is not SteamAccessException)Stability130.Report(ex,"BrowserNavigation156");}}
        };
    }
}

internal sealed class NavigationEpoch155
{
    ulong? current;
    internal long Epoch {get;private set;}
    internal void Start(ulong id){current=id;Epoch++;}
    internal bool Matches(ulong id)=>current==id;
    internal bool IsCurrent(ulong id,long epoch)=>Matches(id)&&Epoch==epoch;
    internal static void Tests(){var n=new NavigationEpoch155();if(n.Matches(1))throw new Exception("Unstarted navigation");n.Start(1);long first=n.Epoch;n.Start(2);if(n.IsCurrent(1,first)||!n.Matches(2))throw new Exception("Stale navigation");long second=n.Epoch;n.Start(2);if(n.IsCurrent(2,second)||!n.IsCurrent(2,n.Epoch))throw new Exception("Repeated navigation epoch");}
}
