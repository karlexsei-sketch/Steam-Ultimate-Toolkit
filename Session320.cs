using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
namespace SteamCardProfitScanner;

// Selection is not authentication. An existing active account is never cleared just to open the picker.
internal static class Session320
{
    internal static bool CanSelect(string? current,string target,bool allowSwitch,IEnumerable<string> known)=>
        SteamIdentity142.Valid(target)&&(allowSwitch||target==current)&&known.Contains(target,StringComparer.Ordinal);
    internal static void RequireLibrarySnapshot(IReadOnlyCollection<int> previous,IReadOnlyCollection<int> received)
    {
        if(received.Count<previous.Count||received.Any(x=>x<=0)||received.Distinct().Count()!=received.Count)throw new InvalidOperationException("Публичный список меньше сохранённого или повреждён. Используйте авторизованный импорт; прежний список сохранён.");
    }
    internal static void Tests()
    {
        const string a="76561198000000000",b="76561198000000001",c="76561198000000002";
        var known=new[]{a,b};
        if(!CanSelect(a,b,true,known)||CanSelect(a,b,false,known)||!CanSelect(a,a,false,known)||CanSelect(a,c,true,known)||CanSelect(a,"0",true,known)||!CanSelect(null,b,true,known))throw new Exception("Account selection isolation");
        RequireLibrarySnapshot(new[]{1,2},new[]{1,2,3});
        bool rejected=false;try{RequireLibrarySnapshot(new[]{1,2},new[]{1});}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Truncated account library accepted");
        rejected=false;try{RequireLibrarySnapshot(new[]{1,2},new[]{1,1});}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Duplicate IDs conceal truncated library");
    }
}

public sealed partial class MainWindow
{
    // Read-only and opt-in: use the selected profile's WebView and never change steamId or the last-session file.
    async Task<SharedLogin143?> ProbeSaved320(Panel host,string id,CancellationToken ct)
    {
        if(!SteamIdentity142.Valid(id))throw new InvalidOperationException("Некорректный SteamID.");
        using var lease=SessionCoordinator160.Enter();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(130));var token=timeout.Token;
        SharedSession290.Clear(id);
        using var web=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false,Focusable=false};host.Children.Add(web);
        try{
            var core=await Browser111.Init(web,id).WaitAsync(token);
            var community=await Browser111.Probe154(core,"steamcommunity.com",token);
            if(community!=null)Browser111.CheckExpected154(community,id);
            var store=await Browser111.Probe154(core,"store.steampowered.com",token);
            if(store!=null){Browser111.CheckExpected154(store,id);await WalletCapture390.Capture(core,id,token);}
            token.ThrowIfCancellationRequested();
            if(community==null&&store==null)return null;
            var result=new SharedLogin143(id,community!=null,store!=null);SharedSession290.Record(result);return result;
        }finally{host.Children.Remove(web);}
    }
}
