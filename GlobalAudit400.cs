using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace SteamCardProfitScanner;
internal static class GlobalAudit400
{
    internal static string? StartupRun;
    internal sealed record Result(string Scenario,string State,string Evidence);
    internal static string ReportPath(string run)=>Path.Combine(LocalState.Folder,"diagnostics","global-acceptance-"+Guid.ParseExact(run,"N").ToString("N")+".json");
    internal static void Save(string run,IEnumerable<Result> rows,bool complete)
    {
        var path=ReportPath(run);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp=path+".tmp";File.WriteAllText(tmp,JsonSerializer.Serialize(new{release=SignedRelease390.Current(),scope="Authorized read-only scenarios; not complete 82-requirement acceptance",completed=complete,results=rows.ToArray()},new JsonSerializerOptions{WriteIndented=true}));File.Move(tmp,path,true);
    }
    internal static int VerifyReports(string ledgerPath,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();var entries=LedgerSync170.ReadStrict(ledgerPath);var rows=ReleaseMath.Reports(entries,DateTimeOffset.Now);
        var decoded=JsonSerializer.Deserialize<Report10[]>(JsonSerializer.SerializeToUtf8Bytes(rows))??throw new InvalidDataException("Report JSON");
        if(!rows.SequenceEqual(decoded))throw new InvalidDataException("Report JSON roundtrip");
        // Use an anonymized copy with the real report's shape; do not persist balances or titles.
        var tmp=Path.Combine(Path.GetTempPath(),"scps-report-"+Guid.NewGuid().ToString("N")+".xlsx");
        try{PluginCenter260.WriteXlsx(tmp,new[]{"Период","Валюта","Расходы","Доходы","Итого","ROI","Операций"},rows.Select(r=>new object?[]{r.Period,r.Currency,0m,0m,0m,null,r.Operations}));
            using var zip=System.IO.Compression.ZipFile.OpenRead(tmp);using var stream=(zip.GetEntry("xl/worksheets/sheet1.xml")??throw new InvalidDataException("Excel sheet")).Open();
            var sheet=System.Xml.Linq.XDocument.Load(stream);System.Xml.Linq.XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            if(sheet.Descendants(ns+"row").Count()!=rows.Length+1)throw new InvalidDataException("Excel row count");ct.ThrowIfCancellationRequested();return rows.Length;
        }finally{File.Delete(tmp);}
    }
    // Only games in this run's verified ownership set may be used. Missing hours
    // do not mean the account has never played, nor that achievements are unavailable.
    internal static int[] AchievementCandidates(IEnumerable<OwnedGame111> owned,IReadOnlyDictionary<int,decimal?> hours)
    {
        var ids=owned.Where(x=>x.AppId>0).Select(x=>x.AppId).ToHashSet();
        return hours.Where(x=>ids.Contains(x.Key)&&x.Value is >0).OrderByDescending(x=>x.Value).Select(x=>x.Key)
            .Concat(new[]{1091500,730,570,440,620,400,105600}.Where(ids.Contains))
            .Concat(owned.Where(x=>x.AppId>0&&!string.IsNullOrWhiteSpace(x.Name)).Select(x=>x.AppId).Order())
            .Distinct().Take(3).ToArray();
    }
    internal static void Tests()
    {
        if(!Audit301.Active)throw new InvalidOperationException("Isolated audit required.");
        const string a="76561198000000100",b="76561198000000101";
        var candidates=AchievementCandidates(new[]{new OwnedGame111(730,"Fixture"),new OwnedGame111(42,"Fixture")},new Dictionary<int,decimal?>{{99,100m},{42,2m}});
        if(!candidates.SequenceEqual(new[]{42,730})||!AchievementCandidates(new[]{new OwnedGame111(730,"")},new Dictionary<int,decimal?>()).SequenceEqual(new[]{730})||AchievementCandidates(Array.Empty<OwnedGame111>(),new Dictionary<int,decimal?>{{42,2m}}).Length!=0)throw new Exception("Achievement candidate ownership and missing hours");
        var first=Enumerable.Range(1,30000).ToArray();var second=Enumerable.Range(29999,10).ToArray();
        string Make(int[] apps)=>JsonSerializer.Serialize(new{rgOwnedApps=apps});
        var ownedA=SteamLibrary.ParseStoreExport(Make(first));var ownedB=SteamLibrary.ParseStoreExport(Make(second));
        if(ownedA.Count!=30000||ownedB.Count!=10||ownedA.Intersect(ownedB).Count()!=2)throw new Exception("Large library fixture");
        LocalState.Write("library-"+a+".json",ownedA.ToArray());LocalState.Write("library-"+b+".json",ownedB.ToArray());
        LocalState.Write(AccountData110.FileFor(a,"wallet-confirmed390"),new WalletSnapshot390("KZT",123.45m,DateTimeOffset.UtcNow));
        LocalState.Write(AccountData110.FileFor(b,"wallet-confirmed390"),new WalletSnapshot390("EUR",10m,DateTimeOffset.UtcNow));
        if(LocalState.Read<int[]>("library-"+a+".json")?.Length!=30000||LocalState.Read<int[]>("library-"+b+".json")?.Length!=10||WalletCapture390.Read(a)?.Currency!="KZT"||WalletCapture390.Read(b)?.Currency!="EUR"||SteamSession126.Folder(a)==SteamSession126.Folder(b))throw new Exception("Profile isolation");
        bool rejected=false;try{Browser111.CheckExpected154(a,b);}catch(InvalidOperationException){rejected=true;}if(!rejected)throw new Exception("Cross-account identity accepted");
        var named=LibraryHttp145.ApplyNames(first.Select(x=>new OwnedGame111(x,"")),new Dictionary<int,string>{{1,"Game"},{30000,"Last"}});
        if(named.Length!=30000||named.Count(x=>x.Name.Length>0)!=2)throw new Exception("Bulk title merge");
        rejected=false;try{SteamLibrary.ParseStoreExport("{\"rgOwnedApps\":[]}");}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Unverified empty ownership accepted");
        if(SteamLibrary.ParseStoreExport(Make(Array.Empty<int>()),verifiedIdentity:true).Count!=0)throw new Exception("Verified empty library rejected");
        rejected=false;try{SteamLibrary.ParseStoreExport("{}",verifiedIdentity:true);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Malformed authenticated export accepted");
        var path=Path.Combine(LocalState.Folder,"global-report-fixture400.json");var now=DateTimeOffset.Now;
        LocalState.Write("global-report-fixture400.json",new[]{new LedgerEntry(Guid.NewGuid(),now.AddMinutes(-1),42,"Fixture","KZT","Покупка",10m,""),new LedgerEntry(Guid.NewGuid(),now.AddMinutes(-1),42,"Fixture","USD","Продажа (чистыми)",3m,"")});
        try{if(VerifyReports(path,CancellationToken.None)<2)throw new Exception("Financial report and export fixture");}finally{File.Delete(path);}
    }
}
public sealed partial class MainWindow
{
    bool globalBusy400;
    void GlobalLive400()=>OpenGlobal400(Guid.NewGuid().ToString("N"));
    internal void OpenGlobal400(string run)
    {
        if(globalBusy400)return;globalBusy400=true;
        var p=DetailPanel();var state=Text120("Автоматическая проверка. Только чтение Steam, без покупок, продаж, ключей и изменения профиля.");p.Children.Add(state);
        var progress=Text120("Подготовка проверки…");p.Children.Add(progress);
        var clock=System.Diagnostics.Stopwatch.StartNew();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        var rows=new System.Collections.ObjectModel.ObservableCollection<GlobalAudit400.Result>();var table=Table09(rows,340);p.Children.Add(table);
        var picker=new ComboBox{DisplayMemberPath="Label",SelectedValuePath="AppId",Visibility=Visibility.Collapsed};p.Children.Add(picker);
        var w=DetailWindow("Комплексная проверка Steam",p,850,550);using var life=new CancellationTokenSource(TimeSpan.FromMinutes(8));var ct=life.Token;bool done=false,started=false;
        void UpdateProgress()=>progress.Text=$"Проверок завершено: {rows.Count} • прошло: {clock.Elapsed.TotalSeconds:0} с • "+(ct.IsCancellationRequested?"отмена…":"проверка выполняется");
        timer.Tick+=(_,_)=>UpdateProgress();
        void Add(string scenario,string result,string evidence){rows.Add(new(scenario,result,evidence));GlobalAudit400.Save(run,rows,false);UpdateProgress();}
        async Task Run(string scenario,string? host,Func<Task<string>> check)
        {
            if(ct.IsCancellationRequested){Add(scenario,"SKIPPED","Отменено");return;}
            if(host!=null&&SteamLimits121.IsBlocked(host)){Add(scenario,"BLOCKED","Защитная пауза Steam");return;}
            try{state.Text=scenario;var evidence=await check();Add(scenario,evidence.StartsWith("PARTIAL: ",StringComparison.Ordinal)?"PARTIAL":"PASS",evidence);}
            catch(OperationCanceledException){Add(scenario,"BLOCKED","Отмена или тайм-аут");}
            catch(SteamAccessException e){Add(scenario,"BLOCKED",e.HttpStatus.HasValue?"HTTP "+e.HttpStatus:"Ограничение Steam");}
            catch(Exception e){Add(scenario,"FAIL",e.Data["HistoryStage401"] is string code?code:e.GetType().Name);}
        }
        p.Children.Add(Button("Остановить",()=>life.Cancel()));
        p.Children.Add(Button("Открыть папку отчёта",()=>{var dir=Path.GetDirectoryName(GlobalAudit400.ReportPath(run))!;Directory.CreateDirectory(dir);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true});}));
        w.Closing+=(_,e)=>{if(!done){e.Cancel=true;life.Cancel();}};
        w.Loaded+=async(_,_)=>{if(started)return;started=true;timer.Start();try{
            var deadline=DateTimeOffset.UtcNow.AddMinutes(3);while((auth!=null||libraryLoad!=null||scanning!=null)&&DateTimeOffset.UtcNow<deadline){await Task.Delay(500,ct);}
            string? id=steamId;var startedAt=DateTimeOffset.UtcNow;
            bool Same()=>id!=null&&steamId==id&&!ct.IsCancellationRequested;
            if(!Same()||auth!=null||libraryLoad!=null||scanning!=null){Add("Сессия Steam","BLOCKED",RestoreResult400);foreach(var scenario in new[]{"Библиотека Steam","Игровое время","Валюта и баланс кошелька","Inventory PRO — свежий полный снимок","Market PRO — стакан","Личный прогресс достижений","История покупок Steam","Структурированная история рынка","Локальный финансовый журнал","Финансовые отчёты и экспорт","Проверка резервных копий"})Add(scenario,"BLOCKED","Нет подтверждённой сессии");}
            else{
                var session=SharedSession290.Last(id);Add("Сессия Steam",session is {Community:true,Store:true}?"PASS":"PARTIAL",RestoreResult400);
                bool verified=false;await Run("Библиотека Steam",null,async()=>{await RefreshGames111(picker,state,p,ct,false,true,true,onOwnership:ok=>verified=ok);if(!Same()||!verified)throw new InvalidDataException("Ownership not verified");var games=CachedGames111(id!);var named=games.Count(x=>!string.IsNullOrWhiteSpace(x.Name));return (named==games.Length?"":"PARTIAL: ")+$"AppID: {games.Length}; с названием: {named}";});
                var playtime=LibraryData400.Read(id!);if(!verified||playtime==null||!LibraryData400.Fresh(id!)||playtime.ObservedApps is not {Length:>0})Add("Игровое время","BLOCKED","Steam не предоставил подтверждённое игровое время");else Add("Игровое время",playtime.At>=startedAt?"PASS":"PARTIAL",$"Игры с подтверждёнными часами: {playtime.ObservedApps!.Length}");
                await Run("Валюта и баланс кошелька","store.steampowered.com",async()=>{if(!Same())throw new OperationCanceledException();var wallet=WalletCapture390.Read(id);if(wallet==null||wallet.At<startedAt){using var web=new Microsoft.Web.WebView2.Wpf.WebView2{Width=1,Height=1,Visibility=Visibility.Hidden};p.Children.Add(web);try{var core=await Browser111.Init(web,id!).WaitAsync(ct);Browser111.CheckExpected154(await Browser111.Probe154(core,"store.steampowered.com",ct)??"",id!);await WalletCapture390.Capture(core,id!,ct);}finally{p.Children.Remove(web);}wallet=WalletCapture390.Read(id);}if(!Same()||wallet==null||wallet.At<startedAt)throw new InvalidDataException("Wallet not refreshed");return "Валюта подтверждена: "+wallet.Currency+"; баланс получен (значение не включено в отчёт).";});
                InventoryUnified151? inv=null;await Run("Inventory PRO — свежий полный снимок","steamcommunity.com",async()=>{if(!Same())throw new OperationCanceledException();using var parser=new SteamParser{Log=Log};var at=DateTimeOffset.UtcNow;inv=await InventoryFor152(parser,id!,ct,true);if(!Same()||inv.At<at)throw new InvalidDataException("Inventory not fresh");return $"Типов: {inv.Items.Length}; предметов: {inv.Rows.Sum(x=>x.Quantity)}";});
                var item=inv?.Rows.FirstOrDefault(x=>x.Marketable);var currency=WalletCapture390.Read(id)?.Currency;
                if(item==null||currency==null)Add("Market PRO — стакан","BLOCKED","Нет свежего рыночного предмета или подтверждённой валюты.");
                else await Run("Market PRO — стакан","steamcommunity.com",async()=>{if(!Same())throw new OperationCanceledException();using var parser=new SteamParser{Log=Log};var book=await parser.OrderDepth280(item.Hash,CheckedRegion120(),currency,MinFee(),ct,authenticatedRead:(url,token)=>ReadMarketBook395(id!,url,token));if(!Same()||book.Top.Currency!=currency)throw new InvalidDataException("Currency mismatch");return (book.Bids.Length==0||book.Asks.Length==0?"PARTIAL: ":"")+$"Валюта: {currency}; уровни: {book.Bids.Length}/{book.Asks.Length}";});
                await Run("История покупок Steam","store.steampowered.com",()=>CaptureHistory401(id!,p,ct,false,save:false));
                await Run("Структурированная история рынка","steamcommunity.com",async()=>{
                    try{return await SyncMarketLedger401(id!,p,ct,false);}
                    catch(Exception e)when(e is InvalidDataException or JsonException){
                        var evidence=await CaptureHistory401(id!,p,ct,true,save:false);
                        return "PARTIAL: структурированный формат не подтверждён; "+evidence;
                    }
                });
                await Run("Локальный финансовый журнал",null,async()=>{if(!Same())throw new OperationCanceledException();var count=await Task.Run(()=>{
                    var path=Path.Combine(LocalState.Folder,AccountData110.FileFor(id!,"ledger"));var entries=LedgerSync170.ReadStrict(path);LedgerSync170.Compare(id!,entries,new LedgerImport10(id!,Array.Empty<LedgerEntry>()),DateTimeOffset.UtcNow);return entries.Length;},ct);if(!Same())throw new OperationCanceledException();return $"Проверка целостности: {count} операций; журнал не изменён.";});
                var ledgerPath=Path.Combine(LocalState.Folder,AccountData110.FileFor(id!,"ledger"));
                if(!File.Exists(ledgerPath))Add("Финансовые отчёты и экспорт","NOT_TESTED","Нет локальных операций; экспорт проверяется отдельно на фикстурах.");
                else await Run("Финансовые отчёты и экспорт",null,async()=>{if(!Same())throw new OperationCanceledException();var count=await Task.Run(()=>GlobalAudit400.VerifyReports(ledgerPath,ct),ct);if(!Same())throw new OperationCanceledException();if(count==0)throw new InvalidDataException("No report rows");return $"Строк отчётов: {count}; проверены JSON и Excel, без сохранения финансовых данных в итоговом архиве.";});
                var backupRoot=Path.Combine(LocalState.Folder,"game-backup-v240",id!);
                if(!Directory.Exists(backupRoot))Add("Проверка резервных копий","NOT_TESTED","Нет локальных версий сохранений для этого аккаунта.");
                else await Run("Проверка резервных копий",null,async()=>{if(!Same())throw new OperationCanceledException();var count=await Task.Run(()=>Backup240.VerifyLatest400(backupRoot,ct),ct);if(!Same())throw new OperationCanceledException();if(count==0)throw new InvalidDataException("No complete backup versions");return $"Проверено последних версий: {count} (до 8 хранилищ); SHA-256 и размеры, без восстановления.";});

                var candidates=verified?GlobalAudit400.AchievementCandidates(CachedGames111(id!),LibraryData400.Hours(id!)):Array.Empty<int>();
                if(candidates.Length==0)Add("Личный прогресс достижений","BLOCKED","Нет подходящей игры из подтверждённой библиотеки");
                else await Run("Личный прогресс достижений","steamcommunity.com",async()=>{if(!Same())throw new OperationCanceledException();using var web=new Microsoft.Web.WebView2.Wpf.WebView2{Width=1,Height=1,Visibility=Visibility.Hidden};p.Children.Add(web);try{var core=await Browser111.Init(web,id!).WaitAsync(ct);int attempts=0;foreach(var app in candidates){
                    if(!Same())throw new OperationCanceledException();SteamLimits121.ThrowIfBlocked("steamcommunity.com");attempts++;
                    try{var result=await Achievement303.BrowserProgress(core,id!,app,ct);if(!Same())throw new OperationCanceledException();return $"Достижения: {result.Earned}/{result.Total}";}
                    catch(InvalidDataException)when(attempts<candidates.Length&&!ct.IsCancellationRequested&&!SteamLimits121.IsBlocked("steamcommunity.com")){await Task.Delay(3000,ct);}
                }throw new InvalidDataException("No verified achievement result");}finally{p.Children.Remove(web);}});
            }
            await Run("Локальная библиотека",null,async()=>{string root="";using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))root=key?.GetValue("SteamPath") as string??"";if(string.IsNullOrWhiteSpace(root))throw new InvalidDataException("Steam root absent");var loaded=await Task.Run(()=>LocalLibrary160.Load(root,ct),ct);if(loaded.Rows.GroupBy(x=>(x.AppId,LocalLibrary160.NormalizePath(x.Library).ToUpperInvariant())).Any(g=>g.Count()>1))throw new InvalidDataException("Duplicate manifest path");if(loaded.Warnings.Length>0)throw new IOException("Manifest scan incomplete");return $"Манифестов: {loaded.Rows.Length}; повторов одного пути: 0";});
            Add("Операции с изменениями аккаунта","NOT_TESTED","Покупки, продажи, активация ключей и игровые сеансы не выполняются автоматически.");
            Add("Два реальных аккаунта","NOT_TESTED","Тестовые профили проверяются отдельно в изолированном аудите.");
            Add("Остальные требования 82","NOT_TESTED","Нет полного автоматизированного сценария для каждого требования; не считаются принятыми.");
        }catch(OperationCanceledException){Add("Выполнение","BLOCKED","Отменено");}catch(Exception e){Add("Выполнение","FAIL",e.GetType().Name);}finally{done=true;timer.Stop();globalBusy400=false;GlobalAudit400.Save(run,rows,true);progress.Text=$"Завершено проверок: {rows.Count} • прошло: {clock.Elapsed.TotalSeconds:0} с";state.Text="Проверка завершена. Отчёт сохранён; PASS не означает принятие всех 82 требований.";if(GlobalAudit400.StartupRun==run){w.Close();_ = Dispatcher.BeginInvoke(new Action(()=>{exitRequested=true;Close();}));}}};
        w.ShowDialog();
    }
}
