using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace SteamCardProfitScanner;

internal static class LibraryPro180
{
    internal sealed record HoursPoint(int AppId,decimal Hours,DateTimeOffset At);
    internal sealed record BuildPoint(int AppId,string Name,string Library,string BuildId,DateTimeOffset At);
    internal sealed record Collection(string Name,string Query,string Mode,decimal? MaxHours,bool WithMetadata=false);
    internal sealed record FolderCandidate(string Library,string Folder,string Reason);
    internal static FolderCandidate[] Candidates(IEnumerable<LocalLibrary160.Installed> rows,CancellationToken ct)
    {
        var list=new List<FolderCandidate>();
        foreach(var group in rows.GroupBy(x=>LocalLibrary160.NormalizePath(x.Library),StringComparer.OrdinalIgnoreCase)){
            var known=group.Select(x=>x.InstallDir).Where(x=>!string.IsNullOrWhiteSpace(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Missing install directory makes comparison unsafe. Never recurse or follow junctions.
            if(group.Any(x=>string.IsNullOrWhiteSpace(x.InstallDir)))continue;
            var common=Path.Combine(group.Key,"steamapps","common");if(!Directory.Exists(common)||(File.GetAttributes(common)&FileAttributes.ReparsePoint)!=0)continue;
            foreach(var folder in Directory.EnumerateDirectories(common)){ct.ThrowIfCancellationRequested();if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)continue;
                if(!Path.GetFileName(folder).Equals("Steam Controller Configs",StringComparison.OrdinalIgnoreCase)&&!known.Contains(Path.GetFileName(folder)))list.Add(new(group.Key,folder,"Нет соответствующего installdir в прочитанных манифестах"));
            }
        }
        return list.ToArray();
    }
    internal static string PrimaryGenre(GameMeta150? meta)=>meta?.Genres.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??"Без жанра";
    internal static string BuildFile(string root)=>"local-builds180-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(LocalLibrary160.NormalizePath(root).ToUpperInvariant())))+".json";
    internal static HoursPoint[] AddHours(IEnumerable<HoursPoint> old,IEnumerable<KeyValuePair<int,decimal?>> values,DateTimeOffset now)
    {
        var history=old.OrderBy(x=>x.At).ToList();var latest=history.GroupBy(x=>x.AppId).ToDictionary(g=>g.Key,g=>g.Last());
        foreach(var pair in values.Where(x=>x.Key>0&&x.Value is >=0))
            if(!latest.TryGetValue(pair.Key,out var prev)||prev.Hours!=pair.Value!.Value)
                history.Add(new(pair.Key,pair.Value!.Value,now));
        return history.OrderBy(x=>x.At).TakeLast(100000).ToArray();
    }
    internal static void CaptureHours(string id,Dictionary<int,decimal?> hours)
    {
        if(!hours.Any(x=>x.Value is >=0))return;
        var file=AccountData110.FileFor(id,"playtime-history180");
        LocalState.Write(file,AddHours(LocalState.Read<HoursPoint[]>(file)??Array.Empty<HoursPoint>(),hours,DateTimeOffset.UtcNow));
    }
    internal static BuildPoint[] AddBuilds(IEnumerable<BuildPoint> old,IEnumerable<LocalLibrary160.Installed> rows,DateTimeOffset now)
    {
        var history=old.OrderBy(x=>x.At).ToList();
        var latest=history.GroupBy(x=>Key(x.AppId,x.Library)).ToDictionary(g=>g.Key,g=>g.Last());
        foreach(var row in rows.Where(x=>!string.IsNullOrWhiteSpace(x.BuildId)).GroupBy(x=>Key(x.AppId,x.Library)).Select(g=>g.First()))
            if(!latest.TryGetValue(Key(row.AppId,row.Library),out var last)||last.BuildId!=row.BuildId)
                history.Add(new(row.AppId,row.Name,LocalLibrary160.NormalizePath(row.Library),row.BuildId,now));
        return history.OrderBy(x=>x.At).TakeLast(100000).ToArray();
    }
    static string Key(int id,string path)=>id.ToString(CultureInfo.InvariantCulture)+"|"+LocalLibrary160.NormalizePath(path).ToUpperInvariant();
    internal static HashSet<int> Duplicates(IEnumerable<LocalLibrary160.Installed> rows)=>rows.GroupBy(x=>x.AppId).Where(g=>g.Select(x=>Key(x.AppId,x.Library)).Distinct().Count()>1).Select(g=>g.Key).ToHashSet();
    internal static bool Pending(LocalLibrary160.Installed row)=>row.DownloadBytes is >0&&row.DownloadedBytes.HasValue&&row.DownloadedBytes.Value<row.DownloadBytes.Value;
    internal static bool Matches(decimal? hours,GameMeta150? meta,string mode,decimal? max)=>mode switch
    {
        "Без времени (неизвестно)"=>!hours.HasValue,
        "Не запускались (0 ч)"=>hours==0,
        "Играли"=>hours is >0,
        "Мало часов"=>max.HasValue&&hours.HasValue&&hours.Value>0&&hours.Value<=max.Value,
        "Бесплатные"=>meta?.Free==true,
        "С DLC в метаданных"=>meta!=null&&!string.IsNullOrWhiteSpace(meta.Dlc),
        _=>true
    };
    internal static readonly string[] Modes={"Все","Без времени (неизвестно)","Не запускались (0 ч)","Играли","Мало часов","Бесплатные","С DLC в метаданных"};
    internal static void Tests()
    {
        var now=DateTimeOffset.UtcNow;var initial=new[]{new HoursPoint(1,2,now.AddDays(-1))};
        var result=AddHours(initial,new Dictionary<int,decimal?>{{1,2},{2,null},{3,0},{4,-1}},now);
        if(result.Length!=2||!result.Any(x=>x.AppId==3&&x.Hours==0))throw new Exception("Hours snapshots null and unchanged");
        if(AddHours(result,new Dictionary<int,decimal?>{{1,3}},now.AddDays(1)).Length!=3)throw new Exception("Hours changes");
        var a=new LocalLibrary160.Installed(1,"A",@"C:\Steam","A",1,1,2,"4","100");
        var b=a with{Library=@"D:\Steam"};
        var alias=a with{Library="c:/steam/"};if(Duplicates(new[]{a,alias}).Count!=0||!LocalLibrary160.NormalizePath(alias.Library).Equals(LocalLibrary160.NormalizePath(a.Library),StringComparison.OrdinalIgnoreCase))throw new Exception("Library path aliases");
        if(!Duplicates(new[]{a,b}).Contains(1)||Duplicates(new[]{a,a}).Count!=0||!Pending(a)||Pending(a with{DownloadedBytes=null}))throw new Exception("Local library states");
        var builds=AddBuilds(Array.Empty<BuildPoint>(),new[]{a,b},now);
        if(builds.Length!=2||AddBuilds(builds,new[]{a,b},now.AddDays(1)).Length!=2||AddBuilds(builds,new[]{a with{BuildId="101"}},now.AddDays(1)).Length!=3)throw new Exception("Build snapshots");
        if(PrimaryGenre(new GameMeta150(1,"A","Action, RPG","","",null,"",now))!="Action"||PrimaryGenre(null)!="Без жанра")throw new Exception("Genre classification");
        if(Matches(null,null,Modes[2],null)||!Matches(0,null,Modes[2],null)||Matches(null,null,Modes[4],2)||!Matches(1,null,Modes[4],2))throw new Exception("Smart collection missing hours");
    }
}

public sealed partial class MainWindow
{
    void PlaytimeHistory180(string id)
    {
        var p=DetailPanel();p.Children.Add(Text120("История подтверждённых суммарных часов Steam, с момента установки v1.8.0. Это не история отдельных игровых сессий. Неизвестные значения не записываются; уменьшение счётчика не заменяется нулём."));
        var file=AccountData110.FileFor(id,"playtime-history180");var rows=Read120<LibraryPro180.HoursPoint>(file);var games=CachedGames111(id).GroupBy(g=>g.AppId).ToDictionary(g=>g.Key,g=>g.First().Label);var search=new TextBox{Width=250};var bar=new WrapPanel();p.Children.Add(bar);AddSetting(bar,"Игра / AppID",search);
        var table=Table09(Array.Empty<object>(),350);p.Children.Add(table);var chart=new StackPanel();p.Children.Add(chart);var w=DetailWindow("История игрового времени",new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},1050,720);
        void Draw(){string q=search.Text.Trim();table.ItemsSource=rows.Where(r=>q.Length==0||games.GetValueOrDefault(r.AppId,"").Contains(q,StringComparison.OrdinalIgnoreCase)||r.AppId.ToString().Contains(q,StringComparison.Ordinal)).OrderByDescending(r=>r.At).Select(r=>new{r.AppId,Game=games.GetValueOrDefault(r.AppId,"AppID "+r.AppId),r.Hours,r.At}).Take(5000).ToArray();}
        search.TextChanged+=(_,_)=>Draw();var idBox=new TextBox{Width=100};AddSetting(bar,"AppID графика",idBox);bar.Children.Add(Button("График",()=>{if(!int.TryParse(idBox.Text,out var app)||app<=0)throw new InvalidDataException("Укажите AppID.");chart.Children.Clear();var points=HistoryRows170<LibraryPro180.HoursPoint>(file,"playtime-"+id,x=>(x.At,"",x.AppId.ToString(CultureInfo.InvariantCulture)),item:app.ToString(CultureInfo.InvariantCulture)).OrderBy(x=>x.At).ToArray();chart.Children.Add(Text120("Снимков: "+points.Length));if(points.Length>0)chart.Children.Add(Chart120(points.Select(x=>(x.At,x.Hours)),Brush("#79B9E7")));}));Draw();w.ShowDialog();
    }
}
