using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Steamworks;

namespace SteamCardProfitScanner;

// Only the local Steam client, current account and one licensed AppID are used.
// No protected-stat overrides, no timestamp edits, no account credentials.
internal sealed record AchievementRow152(string ApiName,string Name,string Description,bool Unlocked);
internal sealed record AchievementReply152(AchievementRow152[] Rows,string Message,bool Saved);
internal static class AchievementWorker152
{
    static string Folder(string key)=>Path.Combine(Path.GetTempPath(),"SCPS-achievements-"+key);
    static void Check(string id,uint app,Process parent)
    {
        if(parent.HasExited||IdleWorker104.ActiveSteamId()!=id||!SteamUser.BLoggedOn()||SteamUser.GetSteamID().m_SteamID.ToString(CultureInfo.InvariantCulture)!=id||SteamUtils.GetAppID().m_AppId!=app||!SteamApps.BIsSubscribedApp(new AppId_t(app)))
            throw new InvalidOperationException("Steam не подтвердил аккаунт, лицензию или AppID.");
    }
    static AchievementRow152[] Snapshot()
    {
        uint count=SteamUserStats.GetNumAchievements();
        if(count>100000)throw new InvalidDataException("Неожиданный размер списка достижений.");
        var rows=new List<AchievementRow152>();
        for(uint i=0;i<count;i++){
            string key=SteamUserStats.GetAchievementName(i);
            if(string.IsNullOrWhiteSpace(key)||!SteamUserStats.GetAchievement(key,out bool unlocked))throw new InvalidOperationException("Steam ещё не предоставил полное состояние достижений.");
            string name=SteamUserStats.GetAchievementDisplayAttribute(key,"name");
            rows.Add(new(key,string.IsNullOrWhiteSpace(name)?key:name,SteamUserStats.GetAchievementDisplayAttribute(key,"desc")??"",unlocked));
        }
        if(rows.Select(x=>x.ApiName).Distinct(StringComparer.Ordinal).Count()!=rows.Count)throw new InvalidDataException("Повтор идентификаторов достижений.");
        return rows.ToArray();
    }
    internal static int Run(string[] args)
    {
        if(args.Length!=6||!uint.TryParse(args[1],out var app)||app==0||!SteamIdentity142.Valid(args[2])||!int.TryParse(args[3],out var pid)||pid<=0||!Guid.TryParseExact(args[4],"N",out _)||args[5] is not ("read" or "unlock"))return 1;
        string id=args[2],folder=Folder(args[4]);if(!Directory.Exists(folder))return 1;
        bool init=false;AchievementReply152 reply;bool writing=false;
        try{
            using var parent=Process.GetProcessById(pid);
            if(parent.HasExited||!Environment.Is64BitProcess||IdleWorker104.ActiveSteamId()!=id)throw new InvalidOperationException("Требуется Windows x64 и тот же аккаунт в клиенте Steam.");
            Environment.SetEnvironmentVariable("SteamAppId",app.ToString(CultureInfo.InvariantCulture));
            if(!SteamAPI.Init())throw new InvalidOperationException("Steamworks не запустился. Проверьте клиент, лицензию и права запуска.");
            init=true;Check(id,app,parent);
            // Older wrappers expose RequestCurrentStats; recent SDK versions preload stats.
            var request=typeof(SteamUserStats).GetMethod("RequestCurrentStats",Type.EmptyTypes);
            if(request!=null&&request.Invoke(null,null) is bool accepted&&!accepted)throw new InvalidOperationException("Steam отклонил запрос статистики.");
            var wait=Stopwatch.StartNew();AchievementRow152[] rows=Array.Empty<AchievementRow152>();bool loaded=false;
            while(wait.Elapsed<TimeSpan.FromSeconds(15)){
                Check(id,app,parent);SteamAPI.RunCallbacks();
                try{rows=Snapshot();if(rows.Length>0){loaded=true;break;}}catch(InvalidOperationException){}
                Thread.Sleep(100);
            }
            if(!loaded)throw new InvalidOperationException("Steam не вернул полный список: игра без достижений или статистика недоступна.");
            if(args[5]=="read")reply=new(rows,$"Получено {rows.Length}; открыто {rows.Count(x=>x.Unlocked)}.",false);
            else{
                var requested=JsonSerializer.Deserialize<string[]>(File.ReadAllText(Path.Combine(folder,"request.json")))??Array.Empty<string>();
                var wanted=requested.ToHashSet(StringComparer.Ordinal);
                if(wanted.Count==0||wanted.Any(key=>!rows.Any(x=>x.ApiName==key)))throw new InvalidDataException("Список достижений изменился. Обновите его перед подтверждением.");
                var locked=rows.Where(x=>wanted.Contains(x.ApiName)&&!x.Unlocked).ToArray();
                if(locked.Length==0)reply=new(rows,"Выбранные достижения уже открыты.",false);
                else{
                    bool done=false,ok=false;
                    using var stored=Callback<UserStatsStored_t>.Create(c=>{if(c.m_nGameID!=(ulong)app)return;done=true;ok=c.m_eResult==EResult.k_EResultOK;});
                    int applied=0,rejected=0;writing=true;
                    foreach(var row in locked){Check(id,app,parent);if(SteamUserStats.SetAchievement(row.ApiName))applied++;else rejected++;}
                    if(applied==0)reply=new(rows,$"Steam отклонил все {rejected} изменений. Защищённые достижения не обходятся.",false);
                    else{
                        Check(id,app,parent);if(!SteamUserStats.StoreStats())throw new InvalidOperationException("Steam не принял сохранение статистики. Проверьте результат в официальном клиенте.");
                        var watch=Stopwatch.StartNew();while(!done&&watch.Elapsed<TimeSpan.FromSeconds(30)){Check(id,app,parent);SteamAPI.RunCallbacks();Thread.Sleep(100);}
                        if(!done||!ok)throw new InvalidOperationException("Steam не подтвердил сохранение. Результат неизвестен; проверьте официальный профиль перед повтором.");
                        rows=Snapshot();int nowOpen=rows.Count(x=>wanted.Contains(x.ApiName)&&x.Unlocked);
                        reply=new(rows,$"Steam подтвердил StoreStats. Выбрано {wanted.Count}, открыто в снимке {nowOpen}, отклонено при установке {rejected}.",true);
                    }
                }
            }
        }catch(Exception e){reply=new(Array.Empty<AchievementRow152>(),e.Message+(writing?" Некоторые изменения могли быть отправлены; проверьте Steam перед повтором.":""),false);}
        finally{if(init)try{SteamAPI.Shutdown();}catch{}}
        try{File.WriteAllText(Path.Combine(folder,"reply.json"),JsonSerializer.Serialize(reply));return 0;}catch{return 2;}
    }
    internal static async Task<AchievementReply152> Execute(int app,string id,string[]? selected,CancellationToken ct)
    {
        if(app<=0||!SteamIdentity142.Valid(id)||IdleWorker104.ActiveSteamId()!=id)throw new InvalidOperationException("Войдите в тот же аккаунт в официальном клиенте Steam.");
        var key=Guid.NewGuid().ToString("N");var folder=Folder(key);Directory.CreateDirectory(folder);
        try{
            if(selected!=null)File.WriteAllText(Path.Combine(folder,"request.json"),JsonSerializer.Serialize(selected));
            var exe=Environment.ProcessPath??throw new InvalidOperationException("Не найден исполняемый файл.");
            var start=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=AppContext.BaseDirectory};
            if(Path.GetFileNameWithoutExtension(exe).Equals("dotnet",StringComparison.OrdinalIgnoreCase))start.ArgumentList.Add(typeof(Program).Assembly.Location);
            foreach(var a in new[]{"--achievement-worker152",app.ToString(CultureInfo.InvariantCulture),id,Environment.ProcessId.ToString(CultureInfo.InvariantCulture),key,selected==null?"read":"unlock"})start.ArgumentList.Add(a);
            using var worker=Process.Start(start)??throw new InvalidOperationException("Не запущен Steamworks worker.");
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);timeout.CancelAfter(TimeSpan.FromSeconds(65));
            try{await worker.WaitForExitAsync(timeout.Token);}catch{try{if(!worker.HasExited){worker.Kill();await worker.WaitForExitAsync();}}catch{}throw;}
            var path=Path.Combine(folder,"reply.json");if(worker.ExitCode!=0||!File.Exists(path))throw new InvalidOperationException("Рабочий процесс не вернул результат (код "+worker.ExitCode+").");
            return JsonSerializer.Deserialize<AchievementReply152>(File.ReadAllText(path))??throw new InvalidDataException("Ответ достижений не прочитан.");
        }finally{try{Directory.Delete(folder,true);}catch{}}
    }
}

public sealed partial class MainWindow
{
    void AchievementManager152()
    {
        var id=Need150(steamId);var p=DetailPanel();var app=new TextBox{Width=110};var pick=GamePicker152(p,app,id,searchByName:true);
        var bar=new WrapPanel();AddSetting(bar,"AppID",app);p.Children.Add(bar);
        var info=Text120("Steamworks использует тот же аккаунт в настольном клиенте. Изменения — только для своих игр при наличии разрешения разработчика/Valve. Защищённые достижения не обходятся.");p.Children.Add(info);
        var table=Table09(Array.Empty<AchievementRow152>(),380);table.SelectionMode=DataGridSelectionMode.Extended;table.SelectionUnit=DataGridSelectionUnit.FullRow;p.Children.Add(table);
        var w=Window150("Разблокировка достижений Steam",p,720);CancellationTokenSource? op=null;int loadedApp=0;AchievementRow152[] loaded=Array.Empty<AchievementRow152>();
        void SetRows(AchievementRow152[] rows,int game){loaded=rows;loadedApp=game;table.ItemsSource=rows;}
        bool Ready(){if(steamId!=id||IdleWorker104.ActiveSteamId()!=id){info.Text="Войдите в тот же аккаунт в клиенте Steam.";return false;}if(farm104?.IsRunning==true||hoursOperation105!=null||customBusy111||directStatusOp112!=null){info.Text="Остановите фарм, игровые сеансы и статус перед изменением достижений.";return false;}return true;}
        async Task Run(string[]? keys){if(op!=null||!Ready())return;int game;try{game=App150(app.Text);}catch(Exception e){info.Text=e.Message;return;}
            if(keys!=null&&(game!=loadedApp||keys.Length==0)){info.Text="Сначала загрузите список и выберите недостающие достижения.";return;}
            if(keys!=null&&MessageBox.Show(w,$"Отправить изменения для {keys.Length} достижений AppID {game}? Операция влияет на профиль Steam и может нарушать правила игры. Продолжайте только при наличии разрешения.","Подтверждение Steam",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            op=new();info.Text="Ожидание Steamworks…";app.IsEnabled=pick.IsEnabled=false;
            try{var reply=await AchievementWorker152.Execute(game,id,keys,op.Token);if(reply.Rows.Length>0)SetRows(reply.Rows,game);else SetRows(Array.Empty<AchievementRow152>(),0);info.Text=reply.Message;}
            catch(OperationCanceledException){SetRows(Array.Empty<AchievementRow152>(),0);info.Text="Операция отменена или истёк тайм-аут; если отправлялись изменения, проверьте профиль Steam.";}
            catch(Exception e){SetRows(Array.Empty<AchievementRow152>(),0);info.Text=e.Message;}
            finally{op.Dispose();op=null;app.IsEnabled=pick.IsEnabled=true;}
        }
        pick.SelectionChanged+=async(_,_)=>{if(pick.SelectedItem is OwnedGame111 game&&op==null){SetRows(Array.Empty<AchievementRow152>(),0);app.Text=game.AppId.ToString();await Run(null);}};
        bar.Children.Add(ButtonAsync155("Загрузить достижения",async()=>await Run(null)));
        bar.Children.Add(Button("Выбрать все",()=>table.SelectAll()));
        bar.Children.Add(Button("Снять выделение",()=>table.UnselectAll()));
        bar.Children.Add(ButtonAsync155("Открыть выбранные",async()=>await Run(table.SelectedItems.OfType<AchievementRow152>().Where(x=>!x.Unlocked).Select(x=>x.ApiName).ToArray())));
        bar.Children.Add(ButtonAsync155("Открыть все недостающие",async()=>await Run(loaded.Where(x=>!x.Unlocked).Select(x=>x.ApiName).ToArray())));
        bar.Children.Add(Button("Отмена",()=>op?.Cancel()));
        bar.Children.Add(Button("Официальная статистика",()=>OpenSteamInside($"https://steamcommunity.com/profiles/{id}/stats/{App150(app.Text)}/?tab=achievements",selectedProfile:id)));
        w.Closed+=(_,_)=>op?.Cancel();w.ShowDialog();
    }
}
