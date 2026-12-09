using System.IO;
using System.Text.Json;
using System.Windows;
namespace SteamCardProfitScanner;

// Explicit opt-in; jobs contain no key and only run for the current confirmed local profile.
internal static class SocialMonitor350
{
    internal const string Friends="Фоновый мониторинг друзей",Achievements="Фоновый мониторинг достижений";
    internal static bool IsSocial(Task110 t)=>t.Operation==Friends||t.Operation==Achievements;
    internal static bool Valid(Task110 t)=>SteamIdentity142.Valid(t.Account)&&t.Id!=Guid.Empty&&t.IntervalMinutes is >=30 and <=10080&&
        (t.Operation==Friends&&t.AppId==0||t.Operation==Achievements&&t.AppId>0);
    internal static bool SameScope(Task110 a,Task110 b)=>IsSocial(a)&&a.Operation==b.Operation&&a.Account==b.Account&&a.AppId==b.AppId;
    internal static bool CanRun(Task110 t,string? active,bool dialog)=>Valid(t)&&t.Account==active&&!dialog;
    internal static Task110[] Configure(Task110[] current,Task110 rule,bool enable)
    {
        if(!Valid(rule))throw new InvalidDataException("Некорректное задание мониторинга.");
        var rest=current.Where(x=>!SameScope(x,rule)).ToArray();
        if(!enable)return rest;
        if(rest.Length>=200)throw new InvalidDataException("Лимит 200 заданий планировщика.");
        return rest.Append(rule).ToArray();
    }
    internal static T? Read<T>(string file) where T:class
    {
        var path=Path.Combine(LocalState.Folder,file);
        try{return JsonSerializer.Deserialize<T>(LedgerRecovery309.NormalizeJson(LedgerRecovery309.ReadBounded(path,32_000_000)))
            ??throw new InvalidDataException("Повреждён снимок социального мониторинга.");}
        catch(FileNotFoundException){return null;}catch(DirectoryNotFoundException){return null;}
    }
    internal static void RequireAchievements(Social190.AchievementSnapshot? old,Social190.Achievement[] rows)
    {
        if(rows==null||rows.Any(x=>x==null||string.IsNullOrWhiteSpace(x.Key))||rows.Select(x=>x.Key).Distinct(StringComparer.Ordinal).Count()!=rows.Length)
            throw new InvalidDataException("Некорректный набор достижений.");
        if(old==null)return;
        if(old.Rows==null||old.History==null||old.Rows.Any(x=>x==null||string.IsNullOrWhiteSpace(x.Key))||old.Rows.Select(x=>x.Key).Distinct(StringComparer.Ordinal).Count()!=old.Rows.Length)
            throw new InvalidDataException("Повреждён прежний снимок достижений.");
        var keys=rows.Select(x=>x.Key).ToHashSet(StringComparer.Ordinal);
        if(old.Rows.Any(x=>!keys.Contains(x.Key)))throw new InvalidDataException("Набор достижений уменьшился; прежний снимок сохранён.");
    }
    internal static void Tests()
    {
        const string a="76561198000000000",b="76561198000000001";var now=DateTimeOffset.UtcNow;
        var f=new Task110(Guid.NewGuid(),a,Friends,now,30,true,"");
        var g=new Task110(Guid.NewGuid(),a,Achievements,now,30,true,"",730);
        void Check(bool ok){if(!ok)throw new Exception("SocialMonitor350 regression");}
        Check(Valid(f)&&Valid(g)&&!Valid(g with{AppId=0})&&!Valid(f with{AppId=730})&&!Valid(f with{IntervalMinutes=15}));
        Check(CanRun(g,a,false)&&!CanRun(g,b,false)&&!CanRun(g,a,true));
        Check(Configure(new[]{f,g},g with{Id=Guid.NewGuid()},true).Length==2);
        Check(Configure(new[]{f,g},g,false).SequenceEqual(new[]{f}));
        Check(Configure(new[]{f,g},g with{Account=b},true).Length==3);
        var old=Social190.UpdateAchievements(null,new[]{new Social190.Achievement("A","A",false,null)},now).Snapshot;
        var rows=new[]{new Social190.Achievement("A","A",true,1),new Social190.Achievement("B","B",false,null)};
        RequireAchievements(old,rows);Check(Social190.UpdateAchievements(old,rows,now).New.Length==1);
        bool rejected=false;try{RequireAchievements(old,new[]{rows[1]});}catch(InvalidDataException){rejected=true;}Check(rejected);
    }
}
public sealed partial class MainWindow
{
    bool socialDialog350;
    void ConfigureSocialMonitor350(string id,string op,int app,bool enable)
    {
        if(steamId!=id)throw new InvalidOperationException("Аккаунт изменился.");
        if(enable&&SecretVault200.Load(id)==null)throw new InvalidDataException("Сначала сохраните ключ Steam Web API через DPAPI.");
        var rule=new Task110(Guid.NewGuid(),id,op,DateTimeOffset.Now.AddMinutes(30),30,true,"Ожидает",app);
        LocalState.Write("tasks-v110.json",SocialMonitor350.Configure(ReadTasks110(),rule,enable));
    }
    async Task<string> RunSocialMonitor350(Task110 due,CancellationToken stop)
    {
        using var token=CancellationTokenSource.CreateLinkedTokenSource(stop);token.CancelAfter(TimeSpan.FromSeconds(60));
        extraBusy=true;extraCancel=token;UpdateControls();
        try{
            void Check(){
                token.Token.ThrowIfCancellationRequested();
                if(!SocialMonitor350.CanRun(due,steamId,socialDialog350)||!InventoryMonitor350.StillCurrent(due,ReadTasks110()))
                    throw new OperationCanceledException("Задание изменено.");
            }
            Check();var key=SecretVault200.Load(due.Account)??throw new InvalidDataException("Сохранённый ключ удалён или недоступен.");
            void BeforeSave(){Check();if(SecretVault200.Load(due.Account)!=key)throw new InvalidDataException("Ключ изменён; снимок не записан.");}
            if(due.Operation==SocialMonitor350.Friends){
                var rows=await Social190.Friends(due.Account,key,token.Token);BeforeSave();
                var file=AccountData110.FileFor(due.Account,"friends190");
                var old=SocialMonitor350.Read<Social190.FriendSnapshot>(file);
                if(old!=null&&(old.Friends==null||old.History==null))throw new InvalidDataException("Повреждён прежний снимок друзей.");
                var now=DateTimeOffset.UtcNow;var next=Social190.UpdateFriends(old,rows,now);
                LocalState.Write(file,next);
                var changes=next.History.Where(x=>x.Observed==now).ToArray();
                foreach(var c in changes)Event110.Write(due.Account,"Friends","Информация",$"{c.Change}: {c.SteamId}");
                return $"Друзей: {rows.Length}; изменений: {changes.Length}";
            }
            var achievements=await Social190.Achievements(due.Account,due.AppId,key,token.Token);BeforeSave();
            var history=Achievement230.HistoryFile(due.Account,due.AppId);
            var before=SocialMonitor350.Read<Social190.AchievementSnapshot>(history);
            SocialMonitor350.RequireAchievements(before,achievements);
            var result=Social190.UpdateAchievements(before,achievements,DateTimeOffset.UtcNow);
            LocalState.Write(history,result.Snapshot);
            foreach(var c in result.New)Event110.Write(due.Account,"Achievement","Информация",$"AppID {due.AppId}: {c.Name}");
            if(result.New.Length>0){
                var settings=LocalState.Read<AchievementSetting150>(AccountData110.FileFor(due.Account,"achievement-settings150"));
                if(settings?.AppId==due.AppId){
                    var plan=Notification402.Configure(settings.Visual!=false,settings.Color,settings.Sound,File.Exists);
                    if(plan.Visual){var msg=string.Join("; ",result.New.Take(5).Select(x=>x.Name));tray?.ShowBalloonTip(4000,Localize130.Text("Steam achievements"),msg.Length>200?msg[..200]:msg,System.Windows.Forms.ToolTipIcon.Info);}
                    try{if(plan.Wav is string wav)new System.Media.SoundPlayer(wav).Play();}catch{}
                }
            }
            return $"AppID {due.AppId}: {achievements.Count(x=>x.Earned)}/{achievements.Length}; новых: {result.New.Length}";
        }catch(OperationCanceledException)when(!stop.IsCancellationRequested&&token.IsCancellationRequested&&SocialMonitor350.CanRun(due,steamId,socialDialog350)&&InventoryMonitor350.StillCurrent(due,ReadTasks110())){
            throw new InvalidDataException("Истёк тайм-аут фонового мониторинга.");
        }catch(OperationCanceledException){throw;}
        catch(Exception){throw new InvalidDataException("Фоновый мониторинг недоступен; проверьте ключ, доступность Steam и снимок.");}
        finally{if(ReferenceEquals(extraCancel,token)){extraCancel=null;extraBusy=false;if(!shutdown110.IsCancellationRequested)UpdateControls();}}
    }
}
