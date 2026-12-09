using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace SteamCardProfitScanner;

internal static class LibraryPlus270
{
    internal sealed record ExternalGame(string Launcher,string Id,string Name,string Folder);
    internal sealed record News(string Id,string Title,DateTimeOffset Published);
    internal sealed record NewsSnapshot(int AppId,DateTimeOffset Checked,News[] Items);
    internal sealed record Art(string Url,int Width,int Height,int Score);
    internal sealed record DlcRow(int AppID,string Name,string Ownership,string Store);
    internal static string DlcName303(JsonElement root,int id,int parent)
    {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty(id.ToString(CultureInfo.InvariantCulture),out var item)||item.ValueKind!=JsonValueKind.Object||!item.TryGetProperty("success",out var ok)||ok.ValueKind!=JsonValueKind.True||!item.TryGetProperty("data",out var d)||d.ValueKind!=JsonValueKind.Object||!d.TryGetProperty("steam_appid",out var app)||app.ValueKind!=JsonValueKind.Number||!app.TryGetInt32(out var actual)||actual!=id||Str(d,"type")!="dlc")throw new InvalidDataException("Магазин не подтвердил метаданные DLC.");
        if(d.TryGetProperty("fullgame",out var full)&&full.ValueKind==JsonValueKind.Object&&full.TryGetProperty("appid",out var baseId)&&baseId.ToString()!=parent.ToString(CultureInfo.InvariantCulture))throw new InvalidDataException("DLC относится к другой игре.");
        var name=Str(d,"name");return name.Length>0?name:throw new InvalidDataException("Название DLC недоступно.");
    }
    internal sealed record MoveCheck(string Source,string Destination,long? Size,long? Free,string Status);
    internal static string Str(JsonElement e,string key)=>e.TryGetProperty(key,out var x)&&x.ValueKind==JsonValueKind.String?x.GetString()??"":"";
    internal static ExternalGame? Epic(JsonElement e)
    {
        var id=Str(e,"AppName");var name=Str(e,"DisplayName");var folder=Str(e,"InstallLocation");
        if(e.TryGetProperty("bIsIncompleteInstall",out var incomplete)&&incomplete.ValueKind==JsonValueKind.True)return null;
        return id.Length>0&&name.Length>0&&folder.Length>0?new("Epic",id,name,folder):null;
    }
    internal static ExternalGame[] Import(string epic, CancellationToken ct)
    {
        var result=new List<ExternalGame>();
        if(Directory.Exists(epic))foreach(var f in Directory.EnumerateFiles(epic,"*.item").Take(20000)){
            ct.ThrowIfCancellationRequested();try{if(new FileInfo(f).Length>2_000_000)continue;using var d=JsonDocument.Parse(File.ReadAllText(f));var g=Epic(d.RootElement);if(g!=null&&Directory.Exists(g.Folder))result.Add(g);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException){}
        }
        foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}){
            using var baseKey=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view);
            using var root=baseKey.OpenSubKey(@"SOFTWARE\GOG.com\Games");if(root==null)continue;
            foreach(var id in root.GetSubKeyNames()){ct.ThrowIfCancellationRequested();using var k=root.OpenSubKey(id);var name=k?.GetValue("gameName") as string;var folder=k?.GetValue("path") as string;if(!string.IsNullOrWhiteSpace(name)&&!string.IsNullOrWhiteSpace(folder)&&Directory.Exists(folder))result.Add(new("GOG",id,name,folder));}
        }
        return result.GroupBy(x=>(x.Launcher,x.Id,x.Folder.ToUpperInvariant())).Select(g=>g.First()).OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    }
    internal static bool Leaf(string value)=>!string.IsNullOrWhiteSpace(value)&&value is not "." and not ".."&&value.IndexOfAny(new[]{'/','\\',':'})<0&&value.IndexOfAny(Path.GetInvalidFileNameChars())<0&&value.TrimEnd(' ','.')==value;
    internal static MoveCheck Preflight(LocalLibrary160.Installed game,string target)
    {
        if(!Leaf(game.InstallDir))throw new InvalidDataException("Небезопасное имя каталога игры.");
        var source=Path.GetFullPath(Path.Combine(game.Library,"steamapps","common",game.InstallDir));
        var dest=Path.GetFullPath(Path.Combine(target,"steamapps","common",game.InstallDir));
        long? free=null;try{free=new DriveInfo(Path.GetPathRoot(dest)!).AvailableFreeSpace;}catch(IOException){}catch(UnauthorizedAccessException){}
        var reason=source.Equals(dest,StringComparison.OrdinalIgnoreCase)?"Тот же каталог":!Directory.Exists(source)?"Исходная папка не найдена":!Directory.Exists(Path.Combine(target,"steamapps"))?"Целевая библиотека недоступна":Directory.Exists(dest)||File.Exists(dest)||File.Exists(Path.Combine(target,"steamapps",$"appmanifest_{game.AppId}.acf"))?"Целевой каталог или манифест уже существует":LibraryPro180.Pending(game)?"Загрузка не завершена":!game.SizeBytes.HasValue||!free.HasValue?"Размер или свободное место неизвестны":free.Value<game.SizeBytes.Value?"Недостаточно свободного места":"Предварительно достаточно места; подтвердите перенос в Steam";
        return new(source,dest,game.SizeBytes,free,reason);
    }
    internal static News[] ParseNews(JsonElement root,int app)
    {
        var n=root.GetProperty("appnews");if(n.GetProperty("appid").GetInt32()!=app)throw new InvalidDataException("Несовпадение AppID новостей.");
        return n.GetProperty("newsitems").EnumerateArray().Select(x=>new News(Str(x,"gid"),Str(x,"title"),DateTimeOffset.FromUnixTimeSeconds(x.GetProperty("date").GetInt64()))).Where(x=>x.Id.Length>0&&x.Title.Length>0).DistinctBy(x=>x.Id).OrderByDescending(x=>x.Published).ToArray();
    }
    internal static bool ArtUrl(string raw)=>Uri.TryCreate(raw,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.IdnHost=="cdn.steamgriddb.com";
    internal static Art[] ParseArt(JsonElement root)
    {
        if(root.GetProperty("success").ValueKind!=JsonValueKind.True)throw new InvalidDataException("SteamGridDB не подтвердил ответ.");
        int Num(JsonElement x,string k)=>x.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var i)?i:0;
        return root.GetProperty("data").EnumerateArray().Select(x=>new Art(Str(x,"url"),Num(x,"width"),Num(x,"height"),Num(x,"score"))).Where(x=>ArtUrl(x.Url)&&x.Width>0&&x.Height>x.Width).OrderByDescending(x=>x.Score).Take(50).ToArray();
    }
    internal static async Task<JsonDocument> GridRequest(string path,string key,CancellationToken ct)
    {
        using var h=Library111.Http();using var req=new HttpRequestMessage(HttpMethod.Get,"https://www.steamgriddb.com/api/v2/"+path);
        req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
        var response=await SteamLimits121.ReadBounded300(h,req,4*1024*1024,ct);using var r=response.Response;if(!r.IsSuccessStatusCode)throw SteamLimits121.Failure(req.RequestUri!,(int)r.StatusCode);
        return JsonDocument.Parse(response.Body);
    }
    internal static void Tests()
    {
        using var d=JsonDocument.Parse("{\"AppName\":\"id\",\"DisplayName\":\"Game\",\"InstallLocation\":\"C:/Games\"}");if(Epic(d.RootElement)?.Name!="Game"||Leaf("../game")||Leaf("C:game")||!Leaf("Game"))throw new Exception("LibraryPlus270 Epic/path");
        using var n=JsonDocument.Parse("{\"appnews\":{\"appid\":42,\"newsitems\":[{\"gid\":\"1\",\"title\":\"Patch\",\"date\":1700000000}]}}");if(ParseNews(n.RootElement,42).Length!=1)throw new Exception("LibraryPlus270 news");
        bool refused=false;try{ParseNews(n.RootElement,43);}catch(InvalidDataException){refused=true;}if(!refused||ArtUrl("https://cdn.steamgriddb.com.evil.test/a.png")||!ArtUrl("https://cdn.steamgriddb.com/grid/a.png"))throw new Exception("LibraryPlus270 identity/URL");
        using var a=JsonDocument.Parse("{\"success\":true,\"data\":[{\"url\":\"https://cdn.steamgriddb.com/grid/a.png\",\"width\":600,\"height\":900,\"score\":4}]}");if(ParseArt(a.RootElement).Length!=1)throw new Exception("LibraryPlus270 art");
    }
}

public sealed partial class MainWindow
{
    static void OpenLibraryLink270(string url)=>Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
    void LibraryPlus270Window()
    {
        var p=DetailPanel();p.Children.Add(Text120("Library PRO Plus: локальные проверки, DLC, обложки и новости выбранных игр. Операции с установкой выполняет сам клиент Steam; приложение не перемещает игровые файлы и не меняет лицензии."));
        var bar=new WrapPanel();p.Children.Add(bar);var app=new TextBox{Width=110};AddSetting(bar,"AppID",app);
        var picker=new ComboBox{Width=300,DisplayMemberPath="Label",SelectedValuePath="AppId"};if(IdleWorker104.IsSteamId(steamId))picker.ItemsSource=CachedGames111(steamId!);AddSetting(bar,"Из библиотеки",picker);picker.SelectionChanged+=(_,_)=>{if(picker.SelectedValue is int id)app.Text=id.ToString(CultureInfo.InvariantCulture);};
        int App()=>App150(app.Text);var info=Text120("");p.Children.Add(info);var w=DetailWindow("Library PRO Plus",new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},1200,780);
        CancellationTokenSource? op=null;bool closed=false;var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(30)};
        async Task Run(Func<CancellationToken,Task> f){if(closed)return;if(op!=null){info.Text="Уже выполняется операция. Можно отменить её кнопкой Отмена.";return;}using var c=new CancellationTokenSource(TimeSpan.FromSeconds(90));op=c;try{await f(c.Token);}catch(OperationCanceledException){if(!closed)info.Text="Операция отменена или истёк тайм-аут.";}catch(Exception ex){if(!closed)info.Text=ex.Message;}finally{op=null;}}
        bar.Children.Add(Button("Отмена",()=>op?.Cancel()));
        bar.Children.Add(Button("Открыть игру в Steam",()=>OpenLibraryLink270("steam://nav/games/details/"+App())));
        p.Children.Add(Text120("DLC: список доступных дополнений из Store, не подтверждение владения. Для включения/выключения откройте игру в Steam → Свойства → DLC."));
        var dlcTable=Table09(Array.Empty<object>(),150);p.Children.Add(dlcTable);var dlcBar=new WrapPanel();p.Children.Add(dlcBar);
        dlcBar.Children.Add(ButtonAsync155("Загрузить DLC",()=>Run(async ct=>{int id=App();using var h=Library111.Http();using var d=JsonDocument.Parse(await SteamLimits121.Text(h,$"https://store.steampowered.com/api/appdetails?appids={id}&l=english",ct));var item=d.RootElement.GetProperty(id.ToString(CultureInfo.InvariantCulture));if(!item.GetProperty("success").GetBoolean())throw new InvalidDataException("Метаданные недоступны.");var data=item.GetProperty("data");if(!data.TryGetProperty("dlc",out var list)||list.ValueKind!=JsonValueKind.Array){dlcTable.ItemsSource=Array.Empty<object>();info.Text="Список DLC отсутствует в ответе; наличие дополнений неизвестно.";return;}var ids=list.EnumerateArray().Select(x=>x.GetInt32()).Where(x=>x>0).Distinct().Select(x=>new LibraryPlus270.DlcRow(x,"Не загружено","Не подтверждено","https://store.steampowered.com/app/"+x)).ToArray();if(closed||app.Text.Trim()!=id.ToString(CultureInfo.InvariantCulture))return;dlcTable.ItemsSource=ids;info.Text=$"AppID {id}: DLC в каталоге — {ids.Length}.";})));
        dlcBar.Children.Add(ButtonAsync155("Название выбранного DLC",()=>Run(async ct=>{if(dlcTable.SelectedItem is not LibraryPlus270.DlcRow row){info.Text="Выберите DLC в таблице.";return;}int parent=App();using var h=Library111.Http();using var req=new HttpRequestMessage(HttpMethod.Get,$"https://store.steampowered.com/api/appdetails?appids={row.AppID}&l=russian");var read=await SteamLimits121.ReadBounded300(h,req,2_000_000,ct);using var response=read.Response;if(!response.IsSuccessStatusCode)throw SteamLimits121.Failure(req.RequestUri!,(int)response.StatusCode);using var d=JsonDocument.Parse(read.Body);var name=LibraryPlus270.DlcName303(d.RootElement,row.AppID,parent);if(closed||ct.IsCancellationRequested||app.Text.Trim()!=parent.ToString(CultureInfo.InvariantCulture))return;dlcTable.ItemsSource=dlcTable.Items.OfType<LibraryPlus270.DlcRow>().Select(x=>x.AppID==row.AppID?x with{Name=name}:x).ToArray();info.Text="DLC: "+name+" · владение не подтверждено.";})));
        dlcBar.Children.Add(ButtonAsync155("Загрузить следующие 10 названий DLC",()=>Run(async ct=>{
            int parent=App();var all=dlcTable.Items.OfType<LibraryPlus270.DlcRow>().ToArray();var pending=all.Where(x=>x.Name=="Не загружено").Take(10).ToArray();
            if(pending.Length==0){info.Text="Нет незагруженных названий. При необходимости выберите отдельное DLC.";return;}
            using var h=Library111.Http();int loaded=0,unavailable=0;
            foreach(var row in pending){ct.ThrowIfCancellationRequested();if(closed||App()!=parent)return;
                try{using var req=new HttpRequestMessage(HttpMethod.Get,$"https://store.steampowered.com/api/appdetails?appids={row.AppID}&l=russian");var read=await SteamLimits121.ReadBounded300(h,req,2_000_000,ct);using var response=read.Response;if(!response.IsSuccessStatusCode)throw SteamLimits121.Failure(req.RequestUri!,(int)response.StatusCode);
                    using var doc=JsonDocument.Parse(read.Body);var name=LibraryPlus270.DlcName303(doc.RootElement,row.AppID,parent);if(closed||ct.IsCancellationRequested||App()!=parent)return;
                    all=all.Select(x=>x.AppID==row.AppID?x with{Name=name}:x).ToArray();loaded++;
                }catch(Exception ex)when(ex is InvalidDataException or JsonException or InvalidOperationException){if(closed||ct.IsCancellationRequested||App()!=parent)return;all=all.Select(x=>x.AppID==row.AppID?x with{Name="Недоступно / проверить отдельно"}:x).ToArray();unavailable++;}
                dlcTable.ItemsSource=all;info.Text=$"DLC: загружено {loaded}/{pending.Length}; недоступно {unavailable}. Владение не проверено.";
            }
        })));
        dlcBar.Children.Add(Button("DLC в Steam Store",()=>OpenLibraryLink270("https://store.steampowered.com/dlc/"+App())));
        p.Children.Add(Text120("Обложки SteamGridDB: ключ только на время окна; приложение не записывает его и не изменяет Steam. Откройте выбранную обложку, сохраните её и примените через контекстное меню библиотеки Steam."));
        var artBar=new WrapPanel();p.Children.Add(artBar);var key=new PasswordBox{Width=210};AddSetting(artBar,"API key",key);var artTable=Table09(Array.Empty<LibraryPlus270.Art>(),180);p.Children.Add(artTable);
        artBar.Children.Add(Button("Открыть SteamGridDB",()=>OpenLibraryLink270("https://www.steamgriddb.com/steam/"+App())));
        artBar.Children.Add(ButtonAsync155("Найти обложки",()=>Run(async ct=>{int id=App();var token=key.Password.Trim();if(token.Length==0)throw new InvalidDataException("Укажите API key SteamGridDB.");using var game=await LibraryPlus270.GridRequest("games/steam/"+id,token,ct);if(game.RootElement.GetProperty("success").ValueKind!=JsonValueKind.True)throw new InvalidDataException("Игра не найдена SteamGridDB.");var gid=game.RootElement.GetProperty("data").GetProperty("id").GetInt32();if(gid<=0)throw new InvalidDataException("Неизвестный ID SteamGridDB.");using var grids=await LibraryPlus270.GridRequest("grids/game/"+gid+"?dimensions=600x900&types=static",token,ct);var rows=LibraryPlus270.ParseArt(grids.RootElement);if(closed||app.Text.Trim()!=id.ToString(CultureInfo.InvariantCulture))return;artTable.ItemsSource=rows;info.Text=$"AppID {id}: найдено обложек {rows.Length}.";})));
        artBar.Children.Add(Button("Открыть выбранную обложку",()=>{if(artTable.SelectedItem is LibraryPlus270.Art a&&LibraryPlus270.ArtUrl(a.Url))OpenLibraryLink270(a.Url);}));
        p.Children.Add(Text120("Новости обновлений (не серверные BuildID). Проверяется только явно выбранный AppID каждые 30 минут, пока открыто окно. Новые записи — наблюдения, а не подтверждение установки патча."));
        var newsTable=Table09(Array.Empty<LibraryPlus270.News>(),220);p.Children.Add(newsTable);var newsBar=new WrapPanel();p.Children.Add(newsBar);int watch=0;
        async Task CheckNews(int id)=>await Run(async ct=>{var file="library-news270-"+id+".json";var old=LocalState.Read<LibraryPlus270.NewsSnapshot>(file);if(old!=null&&old.AppId==id&&old.Items!=null&&DateTimeOffset.UtcNow-old.Checked<TimeSpan.FromMinutes(30)&&old.Checked<=DateTimeOffset.UtcNow){newsTable.ItemsSource=old.Items;info.Text=$"AppID {id}: сохранённые новости, проверка {old.Checked.ToLocalTime():g}.";return;}using var h=Library111.Http();using var d=JsonDocument.Parse(await PublicMetadata290.Text(h,$"https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid={id}&count=30&maxlength=1",ct));var rows=LibraryPlus270.ParseNews(d.RootElement,id);if(closed||ct.IsCancellationRequested||app.Text.Trim()!=id.ToString(CultureInfo.InvariantCulture))return;var newItems=old==null||old.AppId!=id||old.Items==null?Array.Empty<LibraryPlus270.News>():rows.Where(x=>!old.Items.Any(y=>y.Id==x.Id)&&x.Published>=old.Checked).ToArray();LocalState.Write(file,new LibraryPlus270.NewsSnapshot(id,DateTimeOffset.UtcNow,rows));newsTable.ItemsSource=rows;info.Text=$"AppID {id}: {rows.Length} новостей, новых с предыдущей проверки: {newItems.Length}.";if(newItems.Length>0)tray?.ShowBalloonTip(4000,"Steam updates",$"AppID {id}: новые новости: {newItems.Length}",System.Windows.Forms.ToolTipIcon.Info);});
        newsBar.Children.Add(ButtonAsync155("Проверить новости",()=>CheckNews(App())));newsBar.Children.Add(ButtonAsync155("Следить за выбранной игрой",async()=>{watch=App();timer.Start();await CheckNews(watch);}));newsBar.Children.Add(Button("Остановить мониторинг",()=>{timer.Stop();watch=0;}));timer.Tick+=async(_,_)=>{if(watch>0)await CheckNews(watch);};
        app.TextChanged+=(_,_)=>{op?.Cancel();timer.Stop();watch=0;newsTable.ItemsSource=Array.Empty<LibraryPlus270.News>();dlcTable.ItemsSource=Array.Empty<object>();artTable.ItemsSource=Array.Empty<LibraryPlus270.Art>();};w.Closed+=(_,_)=>{closed=true;timer.Stop();op?.Cancel();key.Clear();};w.ShowDialog();
    }
    void ExternalLibrary270Window()
    {
        var p=DetailPanel();p.Children.Add(Text120("Импорт локальных установок Epic и GOG в отдельный каталог приложения. Steam, лицензии и ярлыки не изменяются. Неполные установки пропускаются; список не доказывает владение."));
        var folder=new TextBox{Width=500,Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"Epic","EpicGamesLauncher","Data","Manifests")};AddSetting(p,"Манифесты Epic",folder);var info=Text120("");p.Children.Add(info);
        var rows=LocalState.Read<LibraryPlus270.ExternalGame[]>("external-library270.json")??Array.Empty<LibraryPlus270.ExternalGame>();var table=Table09(rows,350);p.Children.Add(table);var w=DetailWindow("Другие лаунчеры — локальный каталог",p,1100,570);CancellationTokenSource? op=null;bool closed=false;
        p.Children.Add(ButtonAsync155("Импортировать локальные установки",async()=>{if(op!=null)return;using var c=new CancellationTokenSource(TimeSpan.FromSeconds(60));op=c;try{var selected=folder.Text.Trim();var found=await Task.Run(()=>LibraryPlus270.Import(selected,c.Token),c.Token);if(closed||c.IsCancellationRequested)return;LocalState.Write("external-library270.json",found);table.ItemsSource=found;info.Text=$"Найдено локальных установок: {found.Length}.";}catch(Exception ex){if(!closed)info.Text=ex.Message;}finally{op=null;}}));w.Closed+=(_,_)=>{closed=true;op?.Cancel();};w.ShowDialog();
    }
}
