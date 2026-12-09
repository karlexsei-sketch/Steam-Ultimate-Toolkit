using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;
internal static class Achievement303
{
    // /my is Steam's own authenticated route; vanity URLs may be its canonical destination.
    internal static bool MyStatsPage(string? source,string profile,int app,bool allowAlias=false)
    {
        if(app<=0||!SteamIdentity142.Valid(profile)||!SteamWebPages.Allowed(source)||!Uri.TryCreate(source,UriKind.Absolute,out var u)||u.IdnHost!="steamcommunity.com")return false;
        var parts=u.AbsolutePath.Trim('/').Split('/');
        if(parts.Length is <4 or >5||parts[2]!="stats"||(parts.Length==5&&parts[4]!="achievements"))return false;
        var numeric=app.ToString(CultureInfo.InvariantCulture);if(parts[3]!=numeric&&(!allowAlias||!Regex.IsMatch(parts[3],@"\A[A-Za-z0-9_-]{1,128}\z")||parts[3].All(char.IsAsciiDigit)))return false;
        return (parts[0]=="profiles"&&parts[1]==profile)||(parts[0]=="id"&&Regex.IsMatch(parts[1],@"\A[A-Za-z0-9_-]{1,128}\z"));
    }
    internal static async Task<(int Earned,int Total)> BrowserProgress(CoreWebView2 c,string profile,int app,CancellationToken ct)
    {
        await Browser111.Navigate(c,"https://steamcommunity.com/my/?l=english",ct);
        await Browser111.RequireId(c,profile,ct);
        var profileSource=c.Source;
        await Browser111.Navigate(c,$"https://steamcommunity.com/my/stats/{app}/?tab=achievements&l=english",ct);
        var source=c.Source;
        if(!MyStatsPage(source,profile,app,true))throw new InvalidDataException("Steam не подтвердил адрес личной статистики этой игры. Проверьте вход в сообщество или используйте Web API key.");
        await Browser111.RequireId(c,profile,ct);
        // Verify vanity ownership via the viewed profile metadata, not the signed-in header alone.
        if(new Uri(source).AbsolutePath.StartsWith("/id/",StringComparison.Ordinal)){
            using var owner=await Browser111.Read(c,"String(window.g_rgProfileData?.steamid || '')",ct);
            var canonical=new Uri(profileSource);var sameVanity=canonical.IdnHost=="steamcommunity.com"&&canonical.AbsolutePath.TrimEnd('/')==string.Join("/",new Uri(source).AbsolutePath.Split('/').Take(3));
            var viewed=owner.RootElement.GetString();
            if((!string.IsNullOrEmpty(viewed)&&viewed!=profile)||(viewed!=profile&&!sameVanity))throw new InvalidDataException("Не удалось подтвердить владельца страницы достижений. Используйте Web API key.");
        }
        if(!MyStatsPage(source,profile,app)){
            // Vanity game slugs alone are not sufficient: require an explicit matching AppID.
            using var proof=await Browser111.Read(c,"(() => {const ids=new Set();for(const v of [window.g_nAppID,window.g_AppID])if(/^\\d+$/.test(String(v)))ids.add(String(v));for(const a of document.querySelectorAll('#game_info a[href], .game_name a[href], .game_header a[href]')){try{const u=new URL(a.href,location.href),m=u.pathname.match(/^\\/app\\/(\\d+)(?:\\/|$)/);if(u.protocol==='https:'&&u.hostname==='store.steampowered.com'&&!u.port&&!u.username&&!u.password&&m)ids.add(m[1]);}catch(_){}}return [...ids];})()",ct);
            if(proof.RootElement.ValueKind!=System.Text.Json.JsonValueKind.Array||proof.RootElement.GetArrayLength()!=1||proof.RootElement[0].GetString()!=app.ToString(CultureInfo.InvariantCulture))throw new InvalidDataException("Steam заменил AppID названием в адресе; идентификатор игры не подтверждён. Используйте Web API key.");
        }
        using var raw=await Browser111.Read(c,"document.body.innerText",ct);
        if(c.Source!=source)throw new InvalidDataException("Страница достижений изменилась во время чтения.");
        return Math140.ParseProgress(raw.RootElement.GetString()??"");
    }
    internal static void Tests(){
        const string id="76561198000000000";
        if(!MyStatsPage("https://steamcommunity.com/profiles/"+id+"/stats/42/?tab=achievements",id,42)||!MyStatsPage("https://steamcommunity.com/id/Example/stats/42/achievements/",id,42)||MyStatsPage("https://steamcommunity.com/profiles/76561198000000001/stats/42/",id,42)||MyStatsPage("https://steamcommunity.com/id/Example/stats/43/",id,42)||MyStatsPage("https://steamcommunity.com.evil.example/id/Example/stats/42/",id,42)||MyStatsPage("https://steamcommunity.com/id/Example/stats/42/global/",id,42))throw new Exception("Achievement route validation");
        if(MyStatsPage("https://steamcommunity.com/id/Example/stats/Cyberpunk2077/",id,42)||!MyStatsPage("https://steamcommunity.com/id/Example/stats/Cyberpunk2077/",id,42,true)||MyStatsPage("https://steamcommunity.com/id/Example/stats/43/",id,42,true))throw new Exception("Achievement alias must be proven");
        using var raw=System.Text.Json.JsonDocument.Parse("{\"achievementpercentages\":{\"achievements\":[{\"name\":\"A\",\"percent\":\"12.5\"},{\"name\":\"A\",\"percent\":12.5},{\"name\":\"B\",\"percent\":0}]}}");
        var rows=Achievement230.ParseRarity(raw.RootElement);if(rows.Length!=2||rows[1].Percent!=12.5)throw new Exception("Achievement numeric string / duplicate");
        foreach(var invalid in new[]{"\"NaN\"","\"101\"","\"-1\"","null","\"12,5\""}){using var d=System.Text.Json.JsonDocument.Parse(invalid);if(Achievement230.TryPercent(d.RootElement,out _))throw new Exception("Achievement bad percent");}
        using var shops=System.Text.Json.JsonDocument.Parse("[{\"isActive\":true},{\"isActive\":\"1\"},{\"isActive\":0}]");var arr=shops.RootElement.EnumerateArray().ToArray();if(!Store220.ActiveStore(arr[0])||!Store220.ActiveStore(arr[1])||Store220.ActiveStore(arr[2]))throw new Exception("CheapShark active store representations");
        var shop=StoreCompare221.Shops.Single(x=>x.Name=="Zaka-Zaka");
        var offers=StoreCompare221.ParseCatalog303(shop,42,"Game","<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game\",\"url\":\"/game/game/\",\"offers\":{\"@type\":\"Offer\",\"price\":\"42\",\"priceCurrency\":\"RUB\"}}</script>");
        if(offers.Length!=1||offers[0].Price!=42||offers[0].Currency!="RUB")throw new Exception("Catalog JSON-LD exact product");
        if(StoreCompare221.ParseCatalog303(shop,42,"Other", "<script type='application/ld+json'>{\"@type\":\"Product\",\"name\":\"Game\",\"url\":\"/game/game/\",\"offers\":{\"@type\":\"Offer\",\"price\":42,\"priceCurrency\":\"RUB\"}}</script>").Length!=0)throw new Exception("Catalog wrong game");

        using var dlc=System.Text.Json.JsonDocument.Parse("{\"99\":{\"success\":true,\"data\":{\"steam_appid\":99,\"type\":\"dlc\",\"name\":\"DLC title\",\"fullgame\":{\"appid\":\"42\"}}}}");if(LibraryPlus270.DlcName303(dlc.RootElement,99,42)!="DLC title")throw new Exception("DLC metadata identity");

    }
}
public sealed partial class MainWindow
{
    void Achievement303Window()
    {
        var p=DetailPanel();var app=new TextBox{Width=110};GamePicker152(p,app,steamId,searchByName:true);var bar=new WrapPanel();AddSetting(bar,"AppID",app);p.Children.Add(bar);
        var info=Text120("Глобальная статистика без ключа. Личный прогресс: введённый или сохранённый Web API key; без ключа — авторизованное сообщество Steam.");p.Children.Add(info);
        var earned=new TextBox{Width=100};AddSetting(bar,"Получено",earned);var key=new PasswordBox{Width=180,MaxLength=32};AddSetting(bar,"Web API key (необязательно)",key);
        var table=Table09(Array.Empty<object>(),380);p.Children.Add(table);var w=DetailWindow("Аналитика достижений",p,1050,700);
        int total=0;CancellationTokenSource? op=null;bool closed=false;int Id()=>int.TryParse(app.Text,out var id)&&id>0?id:throw new InvalidDataException("Укажите AppID.");
        async Task Run(Func<CancellationToken,Task> f){if(closed||op!=null){if(!closed)info.Text="Операция выполняется. Можно нажать Отмена.";return;}using var local=CancellationTokenSource.CreateLinkedTokenSource(shutdown110.Token);local.CancelAfter(TimeSpan.FromSeconds(120));op=local;try{info.Text="Загрузка…";await f(local.Token);}catch(OperationCanceledException){if(!closed)info.Text="Операция отменена или истёк тайм-аут.";}catch(Exception e){if(!closed)info.Text=e.Message;}finally{op=null;}}
        app.TextChanged+=(_,_)=>{op?.Cancel();total=0;earned.Clear();table.ItemsSource=Array.Empty<object>();};
        bar.Children.Add(ButtonAsync155("Глобальная статистика",()=>Run(async ct=>{int id=Id();var rarity=await Achievement230.Refresh(id,ct);if(closed||ct.IsCancellationRequested||Id()!=id)return;total=rarity.Rows.Length;table.ItemsSource=rarity.Rows.Select(a=>new{Name=a.Key,a.Percent,Rarity=Achievement230.Classify(a.Percent)}).ToArray();info.Text=$"Всего глобальных достижений: {total} · снимок {rarity.At.ToLocalTime():g}.";})));
        bar.Children.Add(Button("Прогресс",()=>{if(total<=0||!int.TryParse(earned.Text,out var n)||n<0||n>total){info.Text="Загрузите статистику и введите число полученных.";return;}info.Text=$"Прогресс: {n}/{total} ({100d*n/total:0.0}%).";}));
        bar.Children.Add(ButtonAsync155("Загрузить мой прогресс",()=>Run(async ct=>{string profile=Need150(steamId);int id=Id();(int Earned,int Total) v;Social190.Achievement[]? apiRows=null;var secret=key.Password.Trim();if(secret.Length==0)secret=SecretVault200.Load(profile)??"";if(secret.Length>0){var rows=await Social190.Achievements(profile,id,secret,ct);if(rows.Length==0)throw new InvalidDataException("Steam API не вернул достижения.");apiRows=rows;v=(rows.Count(x=>x.Earned),rows.Length);}else{var web=new WebView2{Width=1,Height=1,Visibility=Visibility.Hidden};p.Children.Add(web);try{var c=await Browser111.Init(web,profile);ct.ThrowIfCancellationRequested();v=await Achievement303.BrowserProgress(c,profile,id,ct);}finally{p.Children.Remove(web);web.Dispose();}}if(closed||ct.IsCancellationRequested||steamId!=profile||Id()!=id)return;earned.Text=v.Earned.ToString(CultureInfo.InvariantCulture);total=v.Total;info.Text=$"Прогресс Steam: {v.Earned}/{total} ({100d*v.Earned/total:0.0}%).";if(apiRows!=null){var file=Achievement230.HistoryFile(profile,id);var old=LocalState.Read<Social190.AchievementSnapshot>(file);var updated=Social190.UpdateAchievements(old,apiRows,DateTimeOffset.UtcNow);LocalState.Write(file,updated.Snapshot);foreach(var change in updated.New)Event110.Write(profile,"Achievement","Информация",$"AppID {id}: {change.Name}");info.Text+=" Снимок сохранён в Achievement PRO.";}})));
        bar.Children.Add(Button("Последний снимок прогресса",()=>{if(op!=null)return;var profile=Need150(steamId);var snapshot=LocalState.Read<Social190.AchievementSnapshot>(Achievement230.HistoryFile(profile,Id()));if(snapshot==null||snapshot.Rows==null||snapshot.Rows.Length==0){info.Text="Нет сохранённого снимка. Обновите достижения в Achievement PRO.";return;}total=snapshot.Rows.Length;var count=snapshot.Rows.Count(x=>x.Earned);earned.Text=count.ToString(CultureInfo.InvariantCulture);info.Text=$"Сохранённый снимок (не текущий запрос Steam): {count}/{total} · {snapshot.At.ToLocalTime():g}.";}));
        bar.Children.Add(Button("Загрузить сохранённый ключ",()=>{if(op!=null)return;key.Password=SecretVault200.Load(Need150(steamId))??"";if(key.Password.Length==0)info.Text="Сохранённого ключа нет. Можно использовать авторизованное сообщество.";}));
        bar.Children.Add(Button("Отмена",()=>op?.Cancel()));bar.Children.Add(Button("Мои достижения",()=>OpenSteamInside($"https://steamcommunity.com/my/stats/{Id()}/?tab=achievements")));
        w.Closed+=(_,_)=>{closed=true;op?.Cancel();key.Clear();};w.ShowDialog();
    }
}
