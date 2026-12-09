using System.Globalization;
using System.Net.Http;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SteamCardProfitScanner;

internal static class Social190
{
    internal sealed record Friend(string SteamId,long? Since);
    internal sealed record Profile(string SteamId,string Name,int? State,string Game);
    internal sealed record FriendChange(DateTimeOffset Observed,string SteamId,string Change);
    internal sealed record FriendSnapshot(DateTimeOffset At,Friend[] Friends,FriendChange[] History);
    internal sealed record Achievement(string Key,string Name,bool Earned,long? UnlockUnix);
    internal sealed record AchievementChange(DateTimeOffset Observed,string Key,string Name,long? UnlockUnix);
    internal sealed record AchievementSnapshot(DateTimeOffset At,Achievement[] Rows,AchievementChange[] History);

    static InvalidDataException Invalid()=>new("Steam вернул неполные или недоступные данные; предыдущий снимок сохранён.");
    static string Str(JsonElement e,string key)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    static long? Number(JsonElement e,string key)=>e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt64(out long n)?n:null;
    static JsonElement ArrayAt(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var a)&&a.ValueKind==JsonValueKind.Array?a:throw Invalid();
    internal static Friend[] ParseFriends(JsonElement root)
    {
        if(!root.TryGetProperty("friendslist",out var list))throw Invalid();
        var result=new Dictionary<string,Friend>(StringComparer.Ordinal);
        foreach(var e in ArrayAt(list,"friends").EnumerateArray()){
            string id=Str(e,"steamid");if(!SteamIdentity142.Valid(id)||Str(e,"relationship")!="friend"||result.ContainsKey(id))throw Invalid();
            long? since=Number(e,"friend_since");result.Add(id,new(id,since is >0?since:null));
        }
        return result.Values.OrderBy(x=>x.SteamId,StringComparer.Ordinal).ToArray();
    }
    internal static FriendSnapshot UpdateFriends(FriendSnapshot? old,Friend[] current,DateTimeOffset now)
    {
        var history=(old?.History??Array.Empty<FriendChange>()).ToList();
        if(old!=null){var before=old.Friends.Select(x=>x.SteamId).ToHashSet(StringComparer.Ordinal);var after=current.Select(x=>x.SteamId).ToHashSet(StringComparer.Ordinal);
            history.AddRange(after.Except(before).Order().Select(x=>new FriendChange(now,x,"Добавлен")));
            history.AddRange(before.Except(after).Order().Select(x=>new FriendChange(now,x,"Удалён")));}
        return new(now,current,history.TakeLast(20000).ToArray());
    }
    internal static Profile[] ParseProfiles(JsonElement root,IEnumerable<string> requested)
    {
        if(!root.TryGetProperty("response",out var response))throw Invalid();var allowed=requested.ToHashSet(StringComparer.Ordinal);var rows=new List<Profile>();var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var e in ArrayAt(response,"players").EnumerateArray()){
            var id=Str(e,"steamid");if(!allowed.Contains(id)||!seen.Add(id))throw Invalid();
            var state=Number(e,"personastate");var visibility=Number(e,"communityvisibilitystate");rows.Add(new(id,Str(e,"personaname"),visibility==3&&state is >=0 and <=6?(int?)state:null,Str(e,"gameextrainfo")));
        }return rows.ToArray();
    }
    internal static Achievement[] ParseAchievements(JsonElement root,string expected)
    {
        if(!root.TryGetProperty("playerstats",out var stats)||!stats.TryGetProperty("success",out var success)||success.ValueKind!=JsonValueKind.True||Str(stats,"steamID")!=expected)throw Invalid();
        var seen=new HashSet<string>(StringComparer.Ordinal);var rows=new List<Achievement>();
        foreach(var e in ArrayAt(stats,"achievements").EnumerateArray()){
            var key=Str(e,"apiname");var earned=Number(e,"achieved");if(string.IsNullOrWhiteSpace(key)||!seen.Add(key)||earned is not (0 or 1))throw Invalid();
            var name=Str(e,"name");var time=Number(e,"unlocktime");rows.Add(new(key,name.Length>0?name:key,earned==1,earned==1&&time is >0?time:null));
        }return rows.ToArray();
    }
    internal static (AchievementSnapshot Snapshot,AchievementChange[] New) UpdateAchievements(AchievementSnapshot? old,Achievement[] rows,DateTimeOffset now)
    {
        var previous=old?.Rows.ToDictionary(x=>x.Key,StringComparer.Ordinal);var history=(old?.History??Array.Empty<AchievementChange>()).ToList();
        var known=history.Select(x=>x.Key).ToHashSet(StringComparer.Ordinal);
        var earned=rows.Where(x=>x.Earned&&previous!=null&&previous.TryGetValue(x.Key,out var before)&&!before.Earned&&known.Add(x.Key)).Select(x=>new AchievementChange(now,x.Key,x.Name,x.UnlockUnix)).ToArray();
        history.AddRange(earned);return (new(now,rows,history.TakeLast(20000).ToArray()),earned);
    }
    internal static string ValidateKey(string key){if(key.Length!=32||!key.All(Uri.IsHexDigit))throw new UserInput155Exception("Укажите 32-значный Steam Web API key.");return key;}
    // Only fixed Steam API endpoints; no redirect, no disk cache, no URL/body/key in diagnostics.
    static async Task<JsonDocument> Request(string method,string args,string key,CancellationToken ct)
    {
        ValidateKey(key);using var http=Library111.Http();var url="https://api.steampowered.com/"+method+"/?key="+key+"&"+args;
        try{using var req=new HttpRequestMessage(HttpMethod.Get,url);var read=await SteamLimits121.ReadBounded300(http,req,8_000_000,ct);using var response=read.Response;if(!response.IsSuccessStatusCode)throw SteamLimits121.Failure(req.RequestUri!,(int)response.StatusCode);return JsonDocument.Parse(read.Body);}
        catch(OperationCanceledException){throw;}
        catch(SteamAccessException){throw;}
        catch(Exception){throw new InvalidDataException("Steam Web API: ответ недоступен или некорректен. Проверьте подключение, ключ и приватность.");}
    }
    internal static async Task<Friend[]> Friends(string id,string key,CancellationToken ct){if(!SteamIdentity142.Valid(id))throw Invalid();using var d=await Request("ISteamUser/GetFriendList/v1","steamid="+id+"&relationship=friend",key,ct);return ParseFriends(d.RootElement);}
    internal static async Task<Profile[]> Profiles(IEnumerable<Friend> friends,string key,CancellationToken ct)
    {
        var rows=new List<Profile>();foreach(var batch in friends.Select(x=>x.SteamId).Distinct().Chunk(100)){using var d=await Request("ISteamUser/GetPlayerSummaries/v2","steamids="+string.Join(",",batch),key,ct);rows.AddRange(ParseProfiles(d.RootElement,batch));}return rows.ToArray();
    }
    internal static async Task<Achievement[]> Achievements(string id,int app,string key,CancellationToken ct){if(!SteamIdentity142.Valid(id)||app<=0)throw Invalid();using var d=await Request("ISteamUserStats/GetPlayerAchievements/v1","steamid="+id+"&appid="+app.ToString(CultureInfo.InvariantCulture)+"&l=russian",key,ct);return ParseAchievements(d.RootElement,id);}
    internal static string Persona(int? state)=>state switch{0=>"Не в сети",1=>"В сети",2=>"Занят",3=>"Нет на месте",4=>"Отсутствует",5=>"Ищет обмен",6=>"Ищет игру",_=>"Недоступно"};
    internal static string Unix(long? n)=>n is >0 and <=253402300799L?DateTimeOffset.FromUnixTimeSeconds(n.Value).ToLocalTime().ToString("g",CultureInfo.CurrentCulture):"—";
    internal static void Tests()
    {
        const string a="76561198000000000",b="76561198000000001";var now=DateTimeOffset.UtcNow;
        using var f=JsonDocument.Parse("{\"friendslist\":{\"friends\":[{\"steamid\":\""+a+"\",\"relationship\":\"friend\",\"friend_since\":123}]}}");
        var rows=ParseFriends(f.RootElement);var initial=UpdateFriends(null,rows,now);if(rows.Length!=1||initial.History.Length!=0)throw new Exception("Social initial friend baseline");
        var changed=UpdateFriends(initial,new[]{new Friend(b,null)},now.AddMinutes(1));if(changed.History.Length!=2||UpdateFriends(changed,changed.Friends,now).History.Length!=2)throw new Exception("Social friend diff");
        using var bad=JsonDocument.Parse("{}");bool rejected=false;try{ParseFriends(bad.RootElement);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Social invalid friends response");
        var start=UpdateAchievements(null,new[]{new Achievement("A","Test",false,null),new Achievement("B","Existing",true,1)},now);
        var update=UpdateAchievements(start.Snapshot,new[]{new Achievement("A","Test",true,2),new Achievement("B","Existing",true,1),new Achievement("C","New schema",true,3)},now);
        if(start.New.Length!=0||update.New.Length!=1||update.New[0].Key!="A"||UpdateAchievements(update.Snapshot,update.Snapshot.Rows,now).New.Length!=0)throw new Exception("Social achievement baseline or duplicate");
        using var x=JsonDocument.Parse("{\"playerstats\":{\"success\":true,\"steamID\":\""+a+"\",\"achievements\":[{\"apiname\":\"A\",\"achieved\":1,\"unlocktime\":3}]}}");
        if(ParseAchievements(x.RootElement,a)[0].Name!="A")throw new Exception("Achievement API name fallback");rejected=false;try{ParseAchievements(x.RootElement,b);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Achievement wrong account");
    }
}

public sealed partial class MainWindow
{
    void SocialFriends190()
    {
        string id=Need150(steamId);var file=AccountData110.FileFor(id,"friends190");var snapshot=LocalState.Read<Social190.FriendSnapshot>(file);var profiles=new Dictionary<string,Social190.Profile>();
        var p=DetailPanel();p.Children.Add(Text120("Локальная история друзей текущего аккаунта. Первый успешный ответ — исходный снимок. Изменения наблюдаются при проверке, а не в точный момент добавления/удаления. Закрытые списки Steam не обходятся. Ключ Web API сохраняется только по отдельному подтверждению (DPAPI Windows)."));
        var bar=new WrapPanel();p.Children.Add(bar);var key=new PasswordBox{Width=250,MaxLength=32};AddSetting(bar,"Steam Web API key",key);var search=new TextBox{Width=190};AddSetting(bar,"Поиск",search);var loadProfiles=new CheckBox{Content="Имена и статусы",IsChecked=true};bar.Children.Add(loadProfiles);
        var info=Text120("");p.Children.Add(info);var table=Table09(Array.Empty<object>(),260);p.Children.Add(table);p.Children.Add(Text120("История изменений (последние 2000)"));var history=Table09(Array.Empty<object>(),210);p.Children.Add(history);var w=Window150("Друзья Steam PRO",p,800);
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(10)};CancellationTokenSource? op=null;bool closed=false;
        VaultButtons200(bar,key,id,()=>op!=null);
        bar.Children.Add(Button("Фоновый мониторинг друзей: включить",()=>{ConfigureSocialMonitor350(id,SocialMonitor350.Friends,0,true);info.Text="Мониторинг списка друзей каждые 30 мин; текущий аккаунт, закрытое окно."; }));
        bar.Children.Add(Button("Фоновый мониторинг друзей: выключить",()=>{ConfigureSocialMonitor350(id,SocialMonitor350.Friends,0,false);info.Text="Фоновый мониторинг выключен."; }));

        void Draw(){string q=search.Text.Trim();table.ItemsSource=(snapshot?.Friends??Array.Empty<Social190.Friend>()).Select(f=>{profiles.TryGetValue(f.SteamId,out var profile);return new{SteamID=f.SteamId,Name=profile?.Name??"",Status=Social190.Persona(profile?.State),Game=profile?.Game??"",Since=Social190.Unix(f.Since)};}).Where(x=>x.SteamID.Contains(q,StringComparison.Ordinal)||x.Name.Contains(q,StringComparison.OrdinalIgnoreCase)).ToArray();history.ItemsSource=(snapshot?.History??Array.Empty<Social190.FriendChange>()).Reverse().Take(2000).ToArray();}
        async Task Refresh(){if(op!=null||closed||extraBusy)return;if(steamId!=id){timer.Stop();info.Text="Аккаунт изменён. Откройте окно заново.";return;}var local=new CancellationTokenSource(TimeSpan.FromMinutes(2));op=local;try{
            string secret=Social190.ValidateKey(key.Password.Trim());info.Text="Загрузка списка друзей…";var rows=await Social190.Friends(id,secret,local.Token);local.Token.ThrowIfCancellationRequested();if(closed||steamId!=id)return;
            var next=Social190.UpdateFriends(snapshot,rows,DateTimeOffset.UtcNow);LocalState.Write(file,next);if(snapshot!=null)foreach(var change in next.History.Where(x=>x.Observed==next.At))Event110.Write(id,"Friends","Информация",$"{change.Change}: {change.SteamId}");snapshot=next;profiles.Clear();Draw();info.Text=$"Друзей: {rows.Length} · {next.At.ToLocalTime():g}";
            if(loadProfiles.IsChecked==true){try{var visible=await Social190.Profiles(rows,secret,local.Token);if(closed||steamId!=id||local.IsCancellationRequested)return;profiles=visible.ToDictionary(x=>x.SteamId,StringComparer.Ordinal);Draw();info.Text+=$" · Профилей: {profiles.Count}";}catch(Exception e){if(!closed)info.Text+=" · Имена/статусы недоступны: "+e.GetType().Name;}}
        }catch(OperationCanceledException){if(!closed)info.Text="Проверка отменена или истёк тайм-аут.";}catch(SteamAccessException e){if(!closed)info.Text=e.Message;}catch(Exception e){if(!closed)info.Text=e is UserInput155Exception?e.Message:"Список друзей недоступен; прежний снимок сохранён ("+e.GetType().Name+").";}finally{op=null;local.Dispose();}}
        search.TextChanged+=(_,_)=>Draw();bar.Children.Add(ButtonAsync155("Обновить",Refresh));bar.Children.Add(ButtonAsync155("Мониторинг 10 мин",async()=>{Social190.ValidateKey(key.Password.Trim());timer.Start();await Refresh();}));bar.Children.Add(Button("Остановить",()=>{timer.Stop();op?.Cancel();}));bar.Children.Add(Button("Список друзей Steam",()=>OpenSteamInside("https://steamcommunity.com/my/friends/",selectedProfile:id)));bar.Children.Add(Button("Приглашения Steam",()=>OpenSteamInside("https://steamcommunity.com/my/friends/pending",selectedProfile:id)));
        var profileId=new TextBox{Width=180};AddSetting(bar,"SteamID64",profileId);bar.Children.Add(Button("Открыть профиль",()=>{var target=profileId.Text.Trim();if(!SteamIdentity142.Valid(target))throw new UserInput155Exception("Некорректный SteamID64.");OpenSteamInside("https://steamcommunity.com/profiles/"+target+"/",selectedProfile:id);}));timer.Tick+=async(_,_)=>await Refresh();w.Closed+=(_,_)=>{closed=true;timer.Stop();op?.Cancel();key.Clear();};Draw();info.Text=snapshot==null?"Нет сохранённого снимка.":$"Снимок {snapshot.At.ToLocalTime():g}, друзей: {snapshot.Friends.Length}.";socialDialog350=true;try{w.ShowDialog();}finally{socialDialog350=false;}
    }

    void SocialAchievements190()
    {
        string id=Need150(steamId);var p=DetailPanel();p.Children.Add(Text120("События конкретных достижений по Web API. Первый снимок не создаёт уведомлений. Событие записывается при переходе 0 → 1; недоступные данные не заменяют снимок. История локальная по аккаунту и игре. Ключ сохраняется только по отдельному подтверждению (DPAPI Windows)."));
        var app=new TextBox{Width=90};GamePicker152(p,app,id,searchByName:true);var bar=new WrapPanel();p.Children.Add(bar);AddSetting(bar,"AppID",app);var key=new PasswordBox{Width=250,MaxLength=32};AddSetting(bar,"Steam Web API key",key);
        var settingFile=AccountData110.FileFor(id,"achievement-settings150");var saved=LocalState.Read<AchievementSetting150>(settingFile);var sound=new TextBox{Width=250,Text=saved?.Sound??""};var color=new ComboBox{ItemsSource=new[]{"Theme","Green","Gold"},SelectedItem=saved?.Color??"Theme",Width=90};if(color.SelectedIndex<0)color.SelectedIndex=0;var visual=new CheckBox{Content="Показ уведомлений",IsChecked=saved?.Visual??true};AddSetting(bar,"WAV",sound);AddSetting(bar,"Цвет",color);bar.Children.Add(visual);if(saved!=null)app.Text=saved.AppId.ToString(CultureInfo.InvariantCulture);
        var info=Text120("");p.Children.Add(info);var banner=Text120("");banner.TextWrapping=TextWrapping.Wrap;p.Children.Add(banner);var table=Table09(Array.Empty<object>(),230);p.Children.Add(table);p.Children.Add(Text120("История: время Steam и наблюдавшиеся события (если доступны)"));var history=Table09(Array.Empty<object>(),170);p.Children.Add(history);var comparison=Text120("");p.Children.Add(comparison);var friends=LocalState.Read<Social190.FriendSnapshot>(AccountData110.FileFor(id,"friends190"));var friend=new ComboBox{Width=205,ItemsSource=(friends?.Friends??Array.Empty<Social190.Friend>()).Select(f=>f.SteamId).ToArray()};AddSetting(bar,"Друг (из снимка)",friend);
        var w=Window150("Achievement PRO — история и уведомления",p,820);var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(10)};CancellationTokenSource? op=null;bool closed=false;int active=0;Social190.AchievementSnapshot? snapshot=null;Achievement230.RaritySnapshot? rarity=null;Social190.Achievement[]? friendRows=null;
        VaultButtons200(bar,key,id,()=>op!=null);
        bar.Children.Add(Button("Фоновый мониторинг игры: включить",()=>{if(op!=null)return;int game=App150(app.Text);ConfigureSocialMonitor350(id,SocialMonitor350.Achievements,game,true);LocalState.Write(settingFile,new AchievementSetting150(game,sound.Text,color.SelectedItem as string??"Theme",visual.IsChecked==true));info.Text=$"AppID {game}: мониторинг каждые 30 мин; текущий аккаунт, закрытое окно."; }));
        bar.Children.Add(Button("Фоновый мониторинг игры: выключить",()=>{ConfigureSocialMonitor350(id,SocialMonitor350.Achievements,App150(app.Text),false);info.Text="Фоновое задание игры удалено."; }));

        string FileFor(int game)=>Achievement230.HistoryFile(id,game);
        var filter=new ComboBox{ItemsSource=new[]{"Все","Полученные","Недостающие","Редкие (≤5%)"},SelectedIndex=0,Width=180};AddSetting(bar,"Фильтр",filter);
        var search=new TextBox{Width=170};AddSetting(bar,"Достижение",search);
        var rarityInfo=Text120("");p.Children.Add(rarityInfo);var libraryInfo=Text120("");p.Children.Add(libraryInfo);var libraryTable=Table09(Array.Empty<object>(),220);libraryTable.Visibility=Visibility.Collapsed;p.Children.Add(libraryTable);
        void Draw(){
            var percentages=(rarity?.Rows??Array.Empty<Achievement230.Rarity>()).GroupBy(x=>x.Key,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.First().Percent,StringComparer.Ordinal);
            var other=friendRows?.ToDictionary(x=>x.Key,StringComparer.Ordinal);
            var data=(snapshot?.Rows??Array.Empty<Social190.Achievement>()).Select(x=>{double? percent=percentages.TryGetValue(x.Key,out var value)?value:null;bool? friendEarned=other!=null&&other.TryGetValue(x.Key,out var f)?f.Earned:null;return new{x.Key,x.Name,x.Earned,Percent=percent,Rarity=Achievement230.Classify(percent),FriendEarned=friendEarned,Unlocked=Social190.Unix(x.UnlockUnix)};});
            var q=search.Text.Trim();table.ItemsSource=data.Where(x=>(q.Length==0||x.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||x.Key.Contains(q,StringComparison.OrdinalIgnoreCase))&&(filter.SelectedIndex switch{1=>x.Earned,2=>!x.Earned,3=>x.Percent is <=5,_=>true})).OrderBy(x=>x.Percent??double.MaxValue).ThenBy(x=>x.Name).ToArray();
            history.ItemsSource=Achievement230.History(snapshot).Take(2000).Select(x=>new{x.Name,x.Key,x.EarnedNow,Unlocked=Social190.Unix(x.UnlockUnix),x.Observed}).ToArray();
            rarityInfo.Text=rarity==null?"Глобальная редкость: нет сохранённых данных.":$"Глобальная редкость: {rarity.Rows.Length} · снимок {rarity.At.ToLocalTime():g} (процент игроков, получивших достижение).";
            if(snapshot!=null){var progress=Achievement230.Summarize(snapshot.Rows,rarity);rarityInfo.Text+=$" Прогресс: {progress.Earned}/{progress.Total} · "+(progress.Percent.HasValue?$"{progress.Percent:0.0}%":"нет данных")+(progress.Complete?(progress.Confirmed?" · 100%: наборы совпадают":" · 100% по личному снимку; набор не подтверждён"):"");}
        }
        filter.SelectionChanged+=(_,_)=>Draw();search.TextChanged+=(_,_)=>Draw();friend.SelectionChanged+=(_,_)=>{friendRows=null;comparison.Text="";Draw();};
        void LibraryProgress(){if(steamId!=id)return;var games=CachedGames111(id);var rows=games.Select(g=>{var snap=LocalState.Read<Social190.AchievementSnapshot>(FileFor(g.AppId));var pr=Achievement230.Summarize(snap?.Rows??Array.Empty<Social190.Achievement>(),Achievement230.Cached(g.AppId));return new{g.AppId,Game=g.Label,Earned=snap==null?(int?)null:pr.Earned,Total=snap==null?(int?)null:pr.Total,pr.Percent,State=snap==null?"Нет снимка":pr.Complete?(pr.Confirmed?"100% (набор совпадает)":"100% по снимку"):pr.Total==0?"Нет данных":"В процессе",Checked=snap?.At};}).ToArray();libraryTable.ItemsSource=rows.OrderByDescending(x=>x.Percent??-1).ThenBy(x=>x.Game).ToArray();libraryTable.Visibility=Visibility.Visible;libraryInfo.Text=$"Библиотека: {rows.Length}; снимков: {rows.Count(x=>x.Checked.HasValue)}; 100% по снимкам: {rows.Count(x=>x.Percent==100)}; подтверждённые совпадением наборов: {rows.Count(x=>x.State=="100% (набор совпадает)")}. Без сетевых запросов; не показатель прохождения сюжета.";}
        bar.Children.Add(Button("Прогресс библиотеки (кэш)",LibraryProgress));
        bar.Children.Add(ButtonAsync155("Загрузить редкость",async()=>{if(op!=null||closed||steamId!=id)return;timer.Stop();SelectGame();int game=active;var local=new CancellationTokenSource(TimeSpan.FromSeconds(45));op=local;try{var fresh=await Achievement230.Refresh(game,local.Token);if(!closed&&steamId==id&&active==game&&!local.IsCancellationRequested){rarity=fresh;Draw();}}catch(OperationCanceledException){if(!closed)rarityInfo.Text="Загрузка редкости отменена или истёк тайм-аут; прежние данные сохранены.";}catch(Exception e){if(!closed)rarityInfo.Text=e is SteamAccessException?e.Message:"Редкость недоступна; прежний снимок сохранён.";}finally{op=null;local.Dispose();}}));
        void Notify(Social190.AchievementChange[] changes){if(changes.Length==0)return;var message=string.Join("; ",changes.Take(5).Select(x=>x.Name))+(changes.Length>5?$" (+{changes.Length-5})":"");var plan=Notification402.Configure(visual.IsChecked==true,color.SelectedItem as string,sound.Text,File.Exists);if(plan.Visual){banner.Text="Новые достижения: "+message;banner.Background=Brush(Notification402.BrushColor(plan.Color));tray?.ShowBalloonTip(4000,Localize130.Text("Steam achievements"),message.Length>200?message[..200]:message,System.Windows.Forms.ToolTipIcon.Info);}try{if(plan.Wav is string wav)new System.Media.SoundPlayer(wav).Play();}catch{}}
        async Task Refresh(){if(op!=null||closed||active<=0||extraBusy)return;if(steamId!=id){timer.Stop();info.Text="Аккаунт изменён. Мониторинг остановлен.";return;}int game=active;var local=new CancellationTokenSource(TimeSpan.FromSeconds(45));op=local;try{string secret=Social190.ValidateKey(key.Password.Trim());var rows=await Social190.Achievements(id,game,secret,local.Token);local.Token.ThrowIfCancellationRequested();if(closed||steamId!=id)return;var old=SocialMonitor350.Read<Social190.AchievementSnapshot>(FileFor(game));SocialMonitor350.RequireAchievements(old,rows);var result=Social190.UpdateAchievements(old,rows,DateTimeOffset.UtcNow);LocalState.Write(FileFor(game),result.Snapshot);snapshot=result.Snapshot;foreach(var earned in result.New)Event110.Write(id,"Achievement","Информация",$"AppID {game}: {earned.Name}");Draw();Notify(result.New);if(libraryTable.Visibility==Visibility.Visible)LibraryProgress();info.Text=$"AppID {game}: {rows.Count(x=>x.Earned)}/{rows.Length} · {snapshot.At.ToLocalTime():g}";}catch(OperationCanceledException){if(!closed)info.Text="Проверка отменена или истёк тайм-аут.";}catch(SteamAccessException e){if(!closed)info.Text=e.Message;}catch(Exception e){if(!closed)info.Text=e is UserInput155Exception?e.Message:"Достижения недоступны; прежний снимок сохранён ("+e.GetType().Name+").";}finally{op=null;local.Dispose();}}
        void SelectGame(){active=App150(app.Text);snapshot=LocalState.Read<Social190.AchievementSnapshot>(FileFor(active));rarity=Achievement230.Cached(active);friendRows=null;comparison.Text="";Draw();info.Text=snapshot==null?"Нет снимка для AppID "+active:$"AppID {active}: {snapshot.Rows.Count(x=>x.Earned)}/{snapshot.Rows.Length} · {snapshot.At.ToLocalTime():g}";}
        bar.Children.Add(Button("Выбрать звук",()=>{var d=new OpenFileDialog{Filter="WAV|*.wav"};if(d.ShowDialog()==true)sound.Text=d.FileName;}));bar.Children.Add(Button("Предпросмотр уведомления",()=>Notify(new[]{new Social190.AchievementChange(DateTimeOffset.UtcNow,"preview","Пример уведомления",null)})));bar.Children.Add(Button("Сохранить настройки",()=>LocalState.Write(settingFile,new AchievementSetting150(App150(app.Text),sound.Text,color.SelectedItem as string??"Theme",visual.IsChecked==true))));bar.Children.Add(Button("История",()=>{if(op==null){timer.Stop();SelectGame();}}));bar.Children.Add(ButtonAsync155("Обновить",async()=>{if(op==null){timer.Stop();SelectGame();await Refresh();}}));bar.Children.Add(ButtonAsync155("Мониторинг 10 мин",async()=>{if(op==null){Social190.ValidateKey(key.Password.Trim());SelectGame();LocalState.Write(settingFile,new AchievementSetting150(active,sound.Text,color.SelectedItem as string??"Theme",visual.IsChecked==true));timer.Start();await Refresh();}}));bar.Children.Add(Button("Остановить",()=>{timer.Stop();op?.Cancel();}));
        bar.Children.Add(ButtonAsync155("Сравнить прогресс",async()=>{if(op!=null||closed||steamId!=id)return;timer.Stop();SelectGame();if(snapshot==null||friend.SelectedItem is not string target){comparison.Text="Сначала обновите свой прогресс и выберите друга из снимка друзей.";return;}var local=new CancellationTokenSource(TimeSpan.FromSeconds(45));op=local;try{var rows=await Social190.Achievements(target,active,Social190.ValidateKey(key.Password.Trim()),local.Token);if(!closed&&steamId==id&&!local.IsCancellationRequested&&friend.SelectedItem is string selected&&selected==target){friendRows=rows;var diff=Achievement230.Compare(snapshot.Rows,rows);comparison.Text=$"AppID {active}: вы {snapshot.Rows.Count(x=>x.Earned)}/{snapshot.Rows.Length}; друг {rows.Count(x=>x.Earned)}/{rows.Length}. Общие: {diff.SharedEarned}; только у вас: {diff.OnlyMine}; только у друга: {diff.OnlyFriend}; ни у кого: {diff.Neither}; несопоставимые: {diff.Unknown}.";Draw();}}catch(Exception e){if(!closed)comparison.Text=e is SteamAccessException?e.Message:"Прогресс друга недоступен; проверьте приватность и ключ.";}finally{op=null;local.Dispose();}}));
        timer.Tick+=async(_,_)=>await Refresh();w.Closed+=(_,_)=>{closed=true;timer.Stop();op?.Cancel();key.Clear();};if(saved!=null&&saved.AppId>0)SelectGame();socialDialog350=true;try{w.ShowDialog();}finally{socialDialog350=false;}
    }
}
