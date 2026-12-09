using System.IO;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace SteamCardProfitScanner;

// Read-only Valve KeyValues subset used by local appmanifest files. No Steam login or requests.
internal static class LocalLibrary160
{
    internal sealed record Installed(int AppId,string Name,string Library,string InstallDir,long? SizeBytes,long? DownloadedBytes,long? DownloadBytes,string State,string BuildId);
    internal sealed class Node
    {
        internal readonly Dictionary<string,string> Values=new(StringComparer.OrdinalIgnoreCase);
        internal readonly Dictionary<string,Node> Children=new(StringComparer.OrdinalIgnoreCase);
        internal string Value(string key)=>Values.GetValueOrDefault(key,"");
    }
    static readonly Regex Tokens=new("\\G(?:\\s+|//[^\\r\\n]*|(?<quoted>\"(?:\\\\.|[^\"\\\\])*\")|(?<brace>[{}]))",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(2));
    internal static Node Parse(string raw)
    {
        if(raw.Length>4_000_000)throw new InvalidDataException("Файл Steam слишком большой.");
        int offset=0,count=0;var tokens=new List<string>();
        while(offset<raw.Length){var m=Tokens.Match(raw,offset);if(!m.Success)throw new InvalidDataException("Некорректный KeyValues Steam.");offset+=m.Length;
            if(m.Groups["brace"].Success)tokens.Add(m.Value);
            else if(m.Groups["quoted"].Success){var q=m.Value[1..^1];tokens.Add("\""+q.Replace("\\\"","\"").Replace("\\\\","\\"));}
            if(++count>300000)throw new InvalidDataException("Слишком много элементов KeyValues.");
        }
        int i=0;
        Node Read(bool nested,int depth){if(depth>24)throw new InvalidDataException("Слишком глубокий KeyValues.");var n=new Node();while(i<tokens.Count){var k=tokens[i++];if(k=="}"&&nested)return n;if(!k.StartsWith('"')||i>=tokens.Count)throw new InvalidDataException("Некорректный ключ Steam.");var v=tokens[i++];if(v=="{")n.Children[k[1..]]=Read(true,depth+1);else if(v.StartsWith('"'))n.Values[k[1..]]=v[1..];else throw new InvalidDataException("Некорректное значение Steam.");}if(nested)throw new InvalidDataException("Незакрытый блок Steam.");return n;}
        return Read(false,0);
    }
    static long? Number(string value)=>long.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out long n)&&n>=0?n:null;
    internal static Installed Manifest(string raw,string library,int expectedId)
    {
        var root=Parse(raw);if(!root.Children.TryGetValue("AppState",out var app)||!int.TryParse(app.Value("appid"),NumberStyles.None,CultureInfo.InvariantCulture,out var id)||id<=0||id!=expectedId)throw new InvalidDataException("AppID в манифесте не совпадает с именем файла.");
        var name=app.Value("name");var downloaded=Number(app.Value("BytesDownloaded"));var total=Number(app.Value("BytesToDownload"));var state=app.Value("StateFlags");
        return new(id,string.IsNullOrWhiteSpace(name)?"AppID "+id:name,library,app.Value("installdir"),Number(app.Value("SizeOnDisk")),downloaded,total,state,app.Value("buildid"));
    }
    internal static string[] Paths(string raw)
    {
        var root=Parse(raw);if(!root.Children.TryGetValue("libraryfolders",out var libs))throw new InvalidDataException("Не найден libraryfolders.");
        return libs.Children.Where(x=>int.TryParse(x.Key,out _)).Select(x=>x.Value.Value("path")).Concat(libs.Values.Where(x=>int.TryParse(x.Key,out _)).Select(x=>x.Value)).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static string NormalizePath(string path)=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Replace(Path.AltDirectorySeparatorChar,Path.DirectorySeparatorChar)));
    static bool LocalPath(string path)=>path.Length>=3&&char.IsAsciiLetter(path[0])&&path[1]==':'&&(path[2]=='\\'||path[2]=='/')&&Path.IsPathFullyQualified(path);
    static string Read(string path){if(new FileInfo(path).Length>4_000_000)throw new InvalidDataException("Файл Steam слишком большой.");return File.ReadAllText(path);}
    internal static (Installed[] Rows,string[] Warnings) Load(string root,CancellationToken ct)
    {
        if(!LocalPath(root))throw new InvalidDataException("Укажите локальный каталог Steam.");
        root=NormalizePath(root);var warnings=new List<string>();var paths=new List<string>{root};var config=Path.Combine(root,"steamapps","libraryfolders.vdf");
        try{if(File.Exists(config))paths.AddRange(Paths(Read(config)));else warnings.Add("libraryfolders.vdf отсутствует; проверен только указанный каталог.");}catch(Exception e)when(e is IOException or UnauthorizedAccessException or RegexMatchTimeoutException or InvalidDataException){warnings.Add("libraryfolders.vdf: "+e.GetType().Name);}
        foreach(var invalid in paths.Where(x=>!LocalPath(x)))warnings.Add("Пропущен неподдерживаемый путь библиотеки: "+invalid);
        var rows=new List<Installed>();
        foreach(var lib in paths.Where(LocalPath).Select(NormalizePath).Distinct(StringComparer.OrdinalIgnoreCase)){
            ct.ThrowIfCancellationRequested();var apps=Path.Combine(lib,"steamapps");if(!Directory.Exists(apps)){warnings.Add("Каталог недоступен: "+lib);continue;}
            try{foreach(var file in Directory.EnumerateFiles(apps,"appmanifest_*.acf",SearchOption.TopDirectoryOnly)){ct.ThrowIfCancellationRequested();var name=Path.GetFileNameWithoutExtension(file);if(!int.TryParse(name[12..],NumberStyles.None,CultureInfo.InvariantCulture,out var id)||id<=0)continue;
                try{rows.Add(Manifest(Read(file),lib,id));}catch(Exception e)when(e is IOException or UnauthorizedAccessException or RegexMatchTimeoutException or InvalidDataException){warnings.Add(name+": "+e.GetType().Name);}
            }}catch(Exception e)when(e is IOException or UnauthorizedAccessException){warnings.Add("Чтение каталога: "+e.GetType().Name);}
        }
        return (rows.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(x=>x.AppId).ToArray(),warnings.ToArray());
    }
    internal static void Tests()
    {
        const string raw="\"AppState\" { \"appid\" \"42\" \"name\" \"Test\" \"SizeOnDisk\" \"123456\" \"BytesToDownload\" \"999\" \"BytesDownloaded\" \"100\" \"StateFlags\" \"4\" }";
        var m=Manifest(raw,"test",42);if(m.AppId!=42||m.SizeBytes!=123456||m.DownloadBytes!=999||m.DownloadedBytes!=100)throw new Exception("Local manifest parsing");
        var paths=Paths("\"libraryfolders\" { \"0\" { \"path\" \"C:\\\\Steam\" } \"1\" \"D:\\\\Steam\" }");if(paths.Length!=2||paths[0]!="C:\\Steam"||paths[1]!="D:\\Steam")throw new Exception("Library paths parsing");
        bool refused=false;try{Manifest(raw,"test",43);}catch(InvalidDataException){refused=true;}if(!refused)throw new Exception("Manifest ID mismatch");
    }
}

public sealed partial class MainWindow
{
    void LocalLibraryWindow160()
    {
        var p=DetailPanel();p.Children.Add(Text120("Локальные манифесты Steam, не подтверждение владения. Размер и прогресс — сведения клиента Steam. Дубликаты означают несколько манифестов одного AppID на разных путях. Ничего не удаляется."));
        string root="";try{using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");root=key?.GetValue("SteamPath") as string??"";}catch(Exception e){Log("Steam path: "+e.GetType().Name);}
        var path=new TextBox{Text=root,Width=350};var filter=new TextBox{Width=210};var bar=new WrapPanel();p.Children.Add(bar);AddSetting(bar,"Каталог Steam",path);AddSetting(bar,"Поиск",filter);
        var mode=new ComboBox{Width=210,ItemsSource=new[]{"Все","Дубликаты AppID","Загрузка не завершена"},SelectedIndex=0};AddSetting(bar,"Фильтр",mode);
        var monitor=new CheckBox{Content="Следить каждые 60 с (в этом окне)",Margin=new Thickness(8)};bar.Children.Add(monitor);
        var info=Text120("Нажмите «Обновить список игр».");p.Children.Add(info);var table=Table09(Array.Empty<LocalLibrary160.Installed>(),390);table.AutoGeneratingColumn+=(_,e)=>{e.Column.Header=e.PropertyName switch{"Name"=>"Игра","Library"=>"Библиотека","InstallDir"=>"Папка установки","SizeBytes"=>"Размер (байт)","DownloadedBytes"=>"Загружено (байт)","DownloadBytes"=>"Объём загрузки (байт)","State"=>"Состояние","BuildId"=>"BuildID",_=>e.PropertyName};};p.Children.Add(table);var w=DetailWindow("Локальная библиотека Steam PRO",new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},1180,750);
        LocalLibrary160.Installed[] rows=Array.Empty<LocalLibrary160.Installed>();CancellationTokenSource? running=null;bool closed=false,complete=false;string? loadedRoot=null;var duplicates=new HashSet<int>();
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(60)};
        void Draw(){var q=filter.Text.Trim();table.ItemsSource=rows.Where(x=>(q.Length==0||x.Name.Contains(q,StringComparison.CurrentCultureIgnoreCase)||x.AppId.ToString().Contains(q,StringComparison.Ordinal))&&(mode.SelectedIndex!=1||duplicates.Contains(x.AppId))&&(mode.SelectedIndex!=2||LibraryPro180.Pending(x))).ToArray();}
        filter.TextChanged+=(_,_)=>Draw();mode.SelectionChanged+=(_,_)=>Draw();
        async Task Refresh(){if(running!=null||closed)return;using var c=new CancellationTokenSource();running=c;complete=false;try{var selected=path.Text.Trim();var result=await Task.Run(()=>LocalLibrary160.Load(selected,c.Token),c.Token);if(closed||c.IsCancellationRequested)return;rows=result.Rows;loadedRoot=selected;complete=result.Warnings.Length==0;duplicates=LibraryPro180.Duplicates(rows);Draw();var known=rows.Where(x=>x.SizeBytes.HasValue).ToArray();info.Text=$"Манифестов: {rows.Length}; размер по манифестам: {known.Sum(x=>(decimal)x.SizeBytes!.Value)/1073741824:0.00} ГиБ; неизвестный размер: {rows.Length-known.Length}; повторных AppID: {duplicates.Count}; незавершённых загрузок: {rows.Count(LibraryPro180.Pending)}. Предупреждений: {result.Warnings.Length}.";info.ToolTip=string.Join("\n",result.Warnings.Take(50));
            if(result.Warnings.Length==0){var file=LibraryPro180.BuildFile(selected);var old=Read120<LibraryPro180.BuildPoint>(file);var next=LibraryPro180.AddBuilds(old,rows,DateTimeOffset.UtcNow);if(next.Length!=old.Length||!next.SequenceEqual(old)){LocalState.Write(file,next);info.Text+=$" История BuildID обновлена ({next.Length} записей).";}}else info.Text+=" История не изменена: снимок неполный.";
        }catch(OperationCanceledException){}catch(Exception e){if(!closed)info.Text=e.Message;}finally{running=null;}}
        timer.Tick+=async(_,_)=>await Refresh();monitor.Checked+=(_,_)=>timer.Start();monitor.Unchecked+=(_,_)=>timer.Stop();
        bar.Children.Add(ButtonAsync155("Обновить список игр",Refresh));bar.Children.Add(Button("Остановить",()=>{monitor.IsChecked=false;running?.Cancel();}));
        bar.Children.Add(Button("История BuildID",()=>{if(loadedRoot==null){info.Text="Сначала прочитайте манифесты.";return;}var history=Read120<LibraryPro180.BuildPoint>(LibraryPro180.BuildFile(loadedRoot));var hp=DetailPanel();hp.Children.Add(Text120("Изменения наблюдаемого BuildID по AppID и пути библиотеки. Первое наблюдение — базовый снимок, не дата релиза."));hp.Children.Add(Table09(history.OrderByDescending(x=>x.At).Take(5000).ToArray(),420));DetailWindow("История BuildID",hp,1120,550).ShowDialog();}));
        bar.Children.Add(ButtonAsync155("Папки без манифеста",async()=>{if(!complete||loadedRoot==null){info.Text="Сначала получите полный снимок без предупреждений.";return;}if(running!=null)return;using var c=new CancellationTokenSource();running=c;try{var snapshot=rows;var candidates=await Task.Run(()=>LibraryPro180.Candidates(snapshot,c.Token),c.Token);if(closed||c.IsCancellationRequested)return;var cp=DetailPanel();cp.Children.Add(Text120("Кандидаты для ручной проверки: папки common без соответствующего installdir в прочитанных манифестах. Могут быть модами, общими файлами или активной загрузкой. Не удаляйте автоматически. Библиотеки без манифестов не обследуются."));cp.Children.Add(Table09(candidates,420));DetailWindow("Папки без манифеста",cp,1120,550).ShowDialog();}catch(OperationCanceledException){}catch(Exception e){if(!closed)info.Text=e.Message;}finally{running=null;}}));
        bar.Children.Add(ButtonAsync155("Измерить размер игры",async()=>{
            if(running!=null)return;
            if(!complete||table.SelectedItem is not LocalLibrary160.Installed game||!LibraryPlus270.Leaf(game.InstallDir)){info.Text="Выберите игру после полного чтения манифестов.";return;}
            var path=Path.Combine(game.Library,"steamapps","common",game.InstallDir);
            using var c=new CancellationTokenSource(TimeSpan.FromMinutes(2));running=c;
            try{
                info.Text="Измерение размера файлов…";
                var measured=await Task.Run(()=>LibrarySize390.Measure(path,c.Token),c.Token);
                if(closed||c.IsCancellationRequested)return;
                info.Text=$"AppID {game.AppId}: {measured.Bytes/1073741824m:N2} ГиБ ({measured.Bytes:N0} байт), файлов {measured.Files:N0}, пропущено ссылок {measured.SkippedLinks}. {measured.Status} Это логический размер файлов, не занятые кластеры диска.";
            }catch(OperationCanceledException){if(!closed)info.Text="Измерение отменено или истёк тайм-аут.";}catch(Exception e){if(!closed)info.Text=e.Message;}finally{running=null;}
        }));
        bar.Children.Add(Button("Подготовить перенос",()=>{
            if(!complete||loadedRoot==null||table.SelectedItem is not LocalLibrary160.Installed game){info.Text="Сначала прочитайте манифесты без предупреждений и выберите игру.";return;}
            var mp=DetailPanel();mp.Children.Add(Text120("Проверка места перед переносом: выберите целевую папку библиотеки Steam. Приложение не перемещает файлы. После проверки откройте Steam → Свойства игры → Установленные файлы → Переместить папку установки."));
            var target=new ComboBox{Width=500,IsEditable=true,ItemsSource=rows.Select(x=>x.Library).Append(loadedRoot).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()};AddSetting(mp,"Целевая библиотека",target);
            var msg=Text120("");mp.Children.Add(msg);mp.Children.Add(Button("Проверить",()=>{var t=target.Text.Trim();if(!Path.IsPathFullyQualified(t)||t.Length<3||t[1]!=':')throw new InvalidDataException("Укажите локальную библиотеку Steam.");var c=LibraryPlus270.Preflight(game,t);msg.Text=$"Источник: {c.Source}\nНазначение: {c.Destination}\nРазмер: {(c.Size.HasValue?(c.Size.Value/1073741824m).ToString("N2")+" ГиБ":"неизвестно")}; свободно: {(c.Free.HasValue?(c.Free.Value/1073741824m).ToString("N2")+" ГиБ":"неизвестно")}.\n{c.Status}";}));
            mp.Children.Add(Button("Открыть библиотеку Steam",()=>OpenLibraryLink270("steam://open/games")));DetailWindow("Подготовка переноса игры",mp,900,500).ShowDialog();
        }));
        w.Closed+=(_,_)=>{closed=true;timer.Stop();running?.Cancel();};w.ShowDialog();
    }
    void SteamDiagnosticsWindow160()
    {
        var p=DetailPanel();p.Children.Add(Text120("Статистика HTTP-клиентов приложения с текущего запуска. WebView2 имеет отдельный транспорт; его ответы учитываются в панели пауз, но не в счётчиках HTTP. Никаких новых запросов при открытии."));
        var info=Text120("");p.Children.Add(info);var table=Table09(SteamCore160.Snapshot(),320);p.Children.Add(table);
        var w=DetailWindow("Диагностика соединений Steam",p,1150,550);
        void Refresh(){table.ItemsSource=SteamCore160.Snapshot();var pauses=SteamLimits121.ActiveLimits(DateTimeOffset.UtcNow);info.Text=$"Общая параллельность HTTP: {SteamLimits121.GlobalInFlight290}/4; публичный кэш: {PublicMetadata290.Count}/32.\n"+SharedSession290.Status(steamId)+"\nОбщий вход: "+(SessionCoordinator160.Busy?"выполняется":"свободен")+". SteamKit2: "+(typeof(SteamKit2.SteamClient).Assembly.GetName().Version?.ToString()??"неизвестно")+"\n"+(pauses.Length==0?"Активных локальных пауз нет.":string.Join("\n",pauses.Select(x=>SteamLimits121.BlockMessage(x.Host,x.Until))));}
        p.Children.Add(Button("Обновить статистику",Refresh));p.Children.Add(Button("Очистить публичный кэш",()=>{PublicMetadata290.Clear();Refresh();}));Refresh();w.ShowDialog();
    }
}
