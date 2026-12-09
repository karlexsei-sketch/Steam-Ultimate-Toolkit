using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
using System.IO;
namespace SteamCardProfitScanner;
internal static class AccountIsolation401
{
    internal static void Tests()
    {
        const string a="76561198000000110",b="76561198000000111";
        if(!Audit301.Active)throw new InvalidOperationException("Isolated audit required.");
        var now=DateTimeOffset.UtcNow;
        var first=new LedgerEntry(Guid.NewGuid(),now,753,"A","KZT","Покупка",10m,"");
        var second=new LedgerEntry(Guid.NewGuid(),now,730,"B","EUR","Продажа (чистыми)",5m,"");
        LocalState.Write(AccountData110.FileFor(a,"ledger"),new[]{first});LocalState.Write(AccountData110.FileFor(b,"ledger"),new[]{second});
        LocalState.Write(AccountData110.FileFor(a,"wallet-confirmed390"),new WalletSnapshot390("KZT",123m,now));LocalState.Write(AccountData110.FileFor(b,"wallet-confirmed390"),new WalletSnapshot390("EUR",5m,now));
        if(LocalState.Read<LedgerEntry[]>(AccountData110.FileFor(a,"ledger"))?.Single()!=first||LocalState.Read<LedgerEntry[]>(AccountData110.FileFor(b,"ledger"))?.Single()!=second||WalletCapture390.Read(a)?.Currency!="KZT"||WalletCapture390.Read(b)?.Currency!="EUR"||SteamSession126.Folder(a)==SteamSession126.Folder(b))throw new Exception("Account financial data crossed");
        bool rejected=false;try{AccountData110.FileFor(a,"../ledger");}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Profile traversal allowed");
        rejected=false;try{LedgerSync170.Compare(a,new[]{first},new(b,new[]{second}),now);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Cross-account import allowed");
    }
}

public sealed partial class MainWindow
{
    // Refresh an explicitly selected profile without switching the active account.
    async Task<HashSet<int>> RefreshProfile401(Panel host,string id,CancellationToken ct)
    {
        if(!AccountData110.Accounts().Contains(id,StringComparer.Ordinal))throw new InvalidDataException("Неизвестный профиль Steam.");
        using var lease=SessionCoordinator160.Enter();
        using var web=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden,IsHitTestVisible=false};host.Children.Add(web);
        try{var core=await Browser111.Init(web,id).WaitAsync(ct);var ids=await Browser111.OwnedStore400(core,id,ct);
            Session320.RequireLibrarySnapshot(LocalState.Read<int[]>("library-"+id+".json")??Array.Empty<int>(),ids);
            var prior=(LocalState.Read<OwnedGame111[]>(Library111.FileFor(id))??Array.Empty<OwnedGame111>()).GroupBy(g=>g.AppId).ToDictionary(g=>g.Key,g=>g.First().Name);
            var names=LocalState.Read<Dictionary<int,string>>("library-name-cache130.json")??new();
            var rows=LibraryData400.MergeTitles(ids.Select(app=>new OwnedGame111(app,"")),prior,names);
            ct.ThrowIfCancellationRequested();LocalState.Write(Library111.FileFor(id),rows);LocalState.Write("library-"+id+".json",ids.Order().ToArray());return ids;
        }finally{host.Children.Remove(web);}
    }
}
