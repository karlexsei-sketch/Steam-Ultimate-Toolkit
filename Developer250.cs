using System.IO;
using System.Text.Json;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace SteamCardProfitScanner;

internal static class Developer250
{
    internal record KvRow(string Key,string Value);
    internal record IdRow(string Kind,string Id,string Source);
    internal record ApiRow(string Interface,string Method,int Version,string Verb,string Parameters);
    internal record ApiSnapshot(DateTimeOffset At,ApiRow[] Rows,ApiChange[]? LastChanges=null);
    internal record ApiChange(string Change,string Interface,string Method,int Version,string Before,string After);
    internal const string CatalogFile="developer-api-v250.json";
    internal const string CatalogUrl="https://api.steampowered.com/ISteamWebAPIUtil/GetSupportedAPIList/v1/";
    // Only selected, non-secret metadata is displayed. Never display raw configuration or tokens.
    static readonly HashSet<string> Visible=new(StringComparer.OrdinalIgnoreCase){"appid","name","installdir","buildid","stateflags","sizeondisk","bytesdownloaded","bytestodownload","manifest","size","packageid","subid","depotid","lastupdated","path"};
    static bool Positive(string s)=>uint.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out var id)&&id>0;
    internal static (KvRow[] Fields,IdRow[] Ids) Inspect(string raw)
    {
        var tree=LocalLibrary160.Parse(raw.TrimStart('\uFEFF'));var fields=new List<KvRow>();var ids=new List<IdRow>();
        void Walk(LocalLibrary160.Node node,string path,string section)
        {
            foreach(var pair in node.Values){var key=pair.Key;var value=pair.Value;string full=path+"/"+key;
                if(fields.Count>=20000)throw new InvalidDataException("Слишком много полей для просмотра.");
                fields.Add(new(full,Visible.Contains(key)?value:"[скрыто]"));
                var kind=key.ToLowerInvariant() switch{"appid"=>"AppID","packageid" or "subid"=>"PackageID","depotid"=>"DepotID",_=>null};
                if(kind!=null&&Positive(value))ids.Add(new(kind,value,full));
                if(Positive(key)&&section.Equals("apps",StringComparison.OrdinalIgnoreCase))ids.Add(new("AppID",key,full));
                if(Positive(key)&&(section.Equals("packages",StringComparison.OrdinalIgnoreCase)||section.Equals("subs",StringComparison.OrdinalIgnoreCase)))ids.Add(new("PackageID",key,full));
            }
            foreach(var pair in node.Children){var key=pair.Key;var full=path+"/"+key;
                if(Positive(key)&&(section.Equals("InstalledDepots",StringComparison.OrdinalIgnoreCase)||section.Equals("MountedDepots",StringComparison.OrdinalIgnoreCase)||section.Equals("SharedDepots",StringComparison.OrdinalIgnoreCase)||section.Equals("depots",StringComparison.OrdinalIgnoreCase)))ids.Add(new("DepotID",key,full));
                if(Positive(key)&&section.Equals("apps",StringComparison.OrdinalIgnoreCase))ids.Add(new("AppID",key,full));
                if(Positive(key)&&(section.Equals("packages",StringComparison.OrdinalIgnoreCase)||section.Equals("subs",StringComparison.OrdinalIgnoreCase)))ids.Add(new("PackageID",key,full));
                Walk(pair.Value,full,key);
            }
        }
        Walk(tree,"","");return(fields.ToArray(),ids.Distinct().OrderBy(x=>x.Kind).ThenBy(x=>x.Id).ToArray());
    }
    static string Field(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    internal static ApiRow[] ParseCatalog(string raw)
    {
        if(raw.Length>12_000_000)throw new InvalidDataException("Слишком большой каталог API.");
        using var doc=JsonDocument.Parse(raw);var rows=new List<ApiRow>();
        foreach(var i in doc.RootElement.GetProperty("apilist").GetProperty("interfaces").EnumerateArray()){
            var iface=Field(i,"name");if(iface.Length==0)throw new InvalidDataException("Интерфейс без имени.");
            foreach(var m in i.GetProperty("methods").EnumerateArray()){
                var name=Field(m,"name");var verb=Field(m,"httpmethod");int version=m.GetProperty("version").GetInt32();
                if(name.Length==0||verb.Length==0||version<=0)throw new InvalidDataException("Некорректное описание метода.");
                var parameters=new List<string>();if(m.TryGetProperty("parameters",out var ps))foreach(var p in ps.EnumerateArray()){
                    var param=Field(p,"name");var type=Field(p,"type");if(param.Length==0||type.Length==0)throw new InvalidDataException("Некорректный параметр API.");
                    bool optional=p.TryGetProperty("optional",out var o)&&o.ValueKind==JsonValueKind.True;parameters.Add(param+":"+type+(optional?"?":""));
                }
                rows.Add(new(iface,name,version,verb,string.Join(", ",parameters.OrderBy(x=>x,StringComparer.Ordinal))));if(rows.Count>30000)throw new InvalidDataException("Слишком много методов.");
            }
        }
        if(rows.Count==0||rows.GroupBy(x=>(x.Interface,x.Method,x.Version)).Any(g=>g.Count()!=1))throw new InvalidDataException("Каталог пуст или содержит неоднозначные методы.");
        return rows.OrderBy(x=>x.Interface,StringComparer.Ordinal).ThenBy(x=>x.Method,StringComparer.Ordinal).ThenBy(x=>x.Version).ToArray();
    }
    internal static ApiChange[] Diff(ApiRow[] before,ApiRow[] after){var a=before.ToDictionary(x=>(x.Interface,x.Method,x.Version));var b=after.ToDictionary(x=>(x.Interface,x.Method,x.Version));var changes=new List<ApiChange>();
        foreach(var key in a.Keys.Union(b.Keys).OrderBy(k=>k.Interface,StringComparer.Ordinal).ThenBy(k=>k.Method,StringComparer.Ordinal).ThenBy(k=>k.Version)){
            a.TryGetValue(key,out var old);b.TryGetValue(key,out var next);if(old==next)continue;changes.Add(new(old==null?"Добавлен":next==null?"Не виден в новом снимке":"Изменён",key.Interface,key.Method,key.Version,old==null?"":old.Verb+" "+old.Parameters,next==null?"":next.Verb+" "+next.Parameters));}
        return changes.ToArray();}
    internal static void Tests(){
        var kv=Inspect("\"AppState\" { \"appid\" \"42\" \"token\" \"secret\" \"InstalledDepots\" { \"123\" { \"manifest\" \"456\" } } \"packageid\" \"7\" }");
        if(kv.Ids.Length!=3||!kv.Ids.Any(x=>x.Kind=="DepotID"&&x.Id=="123")||kv.Fields.Any(x=>x.Value=="secret")||kv.Ids.Any(x=>x.Id=="456"))throw new Exception("Developer250 KV IDs/redaction");
        const string fixture="{\"apilist\":{\"interfaces\":[{\"name\":\"ITest\",\"methods\":[{\"name\":\"Get\",\"version\":1,\"httpmethod\":\"GET\",\"parameters\":[{\"name\":\"a\",\"type\":\"uint32\",\"optional\":false}]}]}]}}";
        var a=ParseCatalog(fixture);var b=ParseCatalog(fixture.Replace("uint32","uint64"));if(a.Length!=1||Diff(a,a).Length!=0||Diff(a,b).Single().Change!="Изменён"||Diff(a,Array.Empty<ApiRow>()).Length!=1)throw new Exception("Developer250 API diff");
        bool rejected=false;try{ParseCatalog("{\"apilist\":{\"interfaces\":[]}}");}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Developer250 empty catalog");
    }
}

public sealed partial class MainWindow
{
    void KeyValues250(){var p=DetailPanel();p.Children.Add(Text120("Только чтение текстовых VDF/ACF (не бинарных). Значения вне списка метаданных скрываются; имена ключей могут содержать личные данные. PackageID/DepotID показываются только при наличии в файле. Steam не запрашивается."));var bar=new WrapPanel();p.Children.Add(bar);var info=Text120("Выберите локальный файл.");p.Children.Add(info);var fields=Table09(Array.Empty<Developer250.KvRow>(),280);var ids=Table09(Array.Empty<Developer250.IdRow>(),180);p.Children.Add(ids);p.Children.Add(fields);var w=DetailWindow("VDF / ACF — AppID, PackageID, DepotID",p,1120,720);
        var search=new TextBox{Width=250};AddSetting(bar,"Фильтр полей",search);Developer250.KvRow[] all=Array.Empty<Developer250.KvRow>();void Draw(){var q=search.Text.Trim();fields.ItemsSource=all.Where(x=>x.Key.Contains(q,StringComparison.OrdinalIgnoreCase)||x.Value.Contains(q,StringComparison.OrdinalIgnoreCase)).ToArray();}search.TextChanged+=(_,_)=>Draw();
        bar.Children.Add(Button("Открыть VDF / ACF",()=>{var d=new OpenFileDialog{Filter="Steam KeyValues|*.vdf;*.acf"};if(d.ShowDialog(w)!=true)return;try{if(new FileInfo(d.FileName).Length>4_000_000)throw new InvalidDataException("Файл превышает 4 МБ.");var result=Developer250.Inspect(File.ReadAllText(d.FileName));all=result.Fields;ids.ItemsSource=result.Ids;Draw();info.Text=Path.GetFileName(d.FileName)+": полей "+all.Length+", ID "+result.Ids.Length;}catch(Exception e){all=Array.Empty<Developer250.KvRow>();ids.ItemsSource=Array.Empty<Developer250.IdRow>();Draw();info.Text=e.Message;}}));w.ShowDialog();}
    void ApiCatalog250(){var p=DetailPanel();p.Children.Add(Text120("Официальный список GetSupportedAPIList без ключа. Ограниченные методы могут быть скрыты. Наличие метода не означает право вызова. Обновление вручную; сравнивается предыдущий успешный снимок."));var bar=new WrapPanel();p.Children.Add(bar);var info=Text120("");p.Children.Add(info);var table=Table09(Array.Empty<Developer250.ApiRow>(),300);var diffs=Table09(Array.Empty<Developer250.ApiChange>(),180);p.Children.Add(table);p.Children.Add(diffs);var w=DetailWindow("Steam API — каталог и изменения",p,1200,750);var snapshot=LocalState.Read<Developer250.ApiSnapshot>(Developer250.CatalogFile);var search=new TextBox{Width=250};AddSetting(bar,"Поиск",search);CancellationTokenSource? running=null;bool closed=false;
        void Draw(){var q=search.Text.Trim();table.ItemsSource=(snapshot?.Rows??Array.Empty<Developer250.ApiRow>()).Where(x=>(x.Interface+" "+x.Method+" "+x.Verb+" "+x.Parameters).Contains(q,StringComparison.OrdinalIgnoreCase)).ToArray();}search.TextChanged+=(_,_)=>Draw();info.Text=snapshot==null?"Снимка нет.":$"Сохранённый снимок: {snapshot.At.LocalDateTime:g}; методов: {snapshot.Rows.Length}";Draw();diffs.ItemsSource=snapshot?.LastChanges??Array.Empty<Developer250.ApiChange>();
        bar.Children.Add(ButtonAsync155("Обновить каталог",async()=>{if(running!=null||closed)return;using var c=new CancellationTokenSource(TimeSpan.FromSeconds(45));running=c;try{using var h=Library111.Http();var raw=await SteamLimits121.Text(h,Developer250.CatalogUrl,c.Token);var rows=Developer250.ParseCatalog(raw);if(closed||c.IsCancellationRequested)return;var changes=snapshot==null?Array.Empty<Developer250.ApiChange>():Developer250.Diff(snapshot.Rows,rows);var next=new Developer250.ApiSnapshot(DateTimeOffset.UtcNow,rows,changes);LocalState.Write(Developer250.CatalogFile,next);snapshot=next;diffs.ItemsSource=changes;Draw();info.Text=$"Методов: {rows.Length}; изменений: {changes.Length}; {next.At.LocalDateTime:g}";}catch(OperationCanceledException){if(!closed)info.Text="Запрос отменён; предыдущий снимок сохранён.";}catch(Exception e){if(!closed)info.Text="Снимок не изменён: "+e.Message;}finally{running=null;}}));bar.Children.Add(Button("Отмена",()=>running?.Cancel()));bar.Children.Add(Button("API Explorer",Api150));w.Closed+=(_,_)=>{closed=true;running?.Cancel();};w.ShowDialog();}
    void PluginTest250(){var p=DetailPanel();p.Children.Add(Text120("DLL SDK v1 запускается в Windows Sandbox без сети. Передаются только вымышленные игры и регион; DLL не устанавливается. При отсутствии песочницы тест блокируется."));var info=Text120("Выберите DLL.");p.Children.Add(info);var bar=new WrapPanel();p.Children.Add(bar);var output=new TextBox{Height=250,AcceptsReturn=true,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};p.Children.Add(output);var w=DetailWindow("Тестовый запуск DLL",p,900,500);string? path=null,hash=null;CancellationTokenSource? running=null;bool closed=false;
        bar.Children.Add(Button("Выбрать DLL",()=>{if(running!=null)return;var d=new OpenFileDialog{Filter="Плагин DLL|*.dll"};if(d.ShowDialog(w)!=true)return;try{path=null;hash=null;var full=Path.GetFullPath(d.FileName);var name=AssemblyName.GetAssemblyName(full);var digest=HashFile121(full);path=full;hash=digest;info.Text=name.FullName+"\nSHA-256: "+hash;output.Text="Готов к тестовому запуску.";}catch(Exception e){output.Text=e.Message;}}));
        bar.Children.Add(ButtonAsync155("Запустить тест",async()=>{if(running!=null||path==null||hash==null||closed)return;var file=path;var digest=hash;if(MessageBox.Show(w,"Запустить DLL в Windows Sandbox?\n"+file,"Тест DLL",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;using var c=new CancellationTokenSource(TimeSpan.FromMinutes(5));running=c;try{if(HashFile121(file)!=digest)throw new InvalidDataException("DLL изменена; выберите повторно.");output.Text="Выполнение…";var context=new PluginContext121(1,"US",new[]{new PluginGame121(42,"Fixture A"),new PluginGame121(43,"Fixture B")});var result=await PluginSandbox401.Start(file,digest,context,c.Token);if(!closed)output.Text="PASS: DLL вернула результат (не доказательство безопасности)\n"+result;}catch(OperationCanceledException){if(!closed)output.Text="Тест отменён или истёк тайм-аут.";}catch(Exception e){if(!closed)output.Text="FAIL: "+e.Message;}finally{running=null;}}));bar.Children.Add(Button("Остановить",()=>running?.Cancel()));w.Closed+=(_,_)=>{closed=true;running?.Cancel();};w.ShowDialog();}
}
