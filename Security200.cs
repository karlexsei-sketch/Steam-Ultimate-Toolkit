using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace SteamCardProfitScanner;

internal static class SecretVault200
{
    static string Folder=>Path.Combine(LocalState.Folder,"secrets-v200");
    static byte[] Entropy(string id)=>Encoding.UTF8.GetBytes("SteamCardProfitScanner/v200/web-api/"+id);
    static string FileFor(string folder,string id)=>SteamIdentity142.Valid(id)?Path.Combine(folder,id+".dpapi"):throw new InvalidDataException("Некорректный SteamID.");
    internal static void Save(string id,string key)=>SaveAt(Folder,id,key);
    internal static string? Load(string id)=>LoadAt(Folder,id);
    internal static void Remove(string id){var path=FileFor(Folder,id);if(File.Exists(path))File.Delete(path);}
    static void SaveAt(string folder,string id,string key)
    {
        var path=FileFor(folder,id);var plain=Encoding.ASCII.GetBytes(Social190.ValidateKey(key));
        byte[] encrypted;try{encrypted=ProtectedData.Protect(plain,Entropy(id),DataProtectionScope.CurrentUser);}finally{CryptographicOperations.ZeroMemory(plain);}
        Directory.CreateDirectory(folder);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{File.WriteAllBytes(tmp,encrypted);File.Move(tmp,path,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static string? LoadAt(string folder,string id)
    {
        var path=FileFor(folder,id);if(!File.Exists(path))return null;
        if(new FileInfo(path).Length>16384)throw new InvalidDataException("Повреждённое хранилище ключа.");
        var plain=ProtectedData.Unprotect(File.ReadAllBytes(path),Entropy(id),DataProtectionScope.CurrentUser);
        try{return Social190.ValidateKey(Encoding.ASCII.GetString(plain));}finally{CryptographicOperations.ZeroMemory(plain);}
    }
    internal static void Tests(string folder)
    {
        const string a="76561198000000000",b="76561198000000001",key="0123456789abcdef0123456789abcdef";
        SaveAt(folder,a,key);if(LoadAt(folder,a)!=key||LoadAt(folder,b)!=null||Encoding.UTF8.GetString(File.ReadAllBytes(FileFor(folder,a))).Contains(key,StringComparison.Ordinal))throw new Exception("DPAPI roundtrip/isolation");
        File.Copy(FileFor(folder,a),FileFor(folder,b));bool denied=false;try{LoadAt(folder,b);}catch(CryptographicException){denied=true;}if(!denied)throw new Exception("DPAPI account entropy");
        if(ReleaseBackup.Allowed("secrets-v200/"+a+".dpapi"))throw new Exception("Vault excluded from backups");
    }
}

internal static class Recovery200
{
    internal static string IndexFolder=>Path.Combine(LocalState.Folder,"history-index-v170");
    internal static bool Known(string name)=>name is "quotes.sqlite" or "portfolio.sqlite"||name.StartsWith("store-",StringComparison.Ordinal)&&name.EndsWith(".sqlite",StringComparison.Ordinal)&&SteamIdentity142.Valid(name[6..^7])||name.StartsWith("ledger-",StringComparison.Ordinal)&&name.EndsWith(".sqlite",StringComparison.Ordinal)&&SteamIdentity142.Valid(name[7..^7]);
    // The caller must have closed SQLite handles. Move derived artifacts, never JSON.
    internal static int Quarantine(string db)
    {
        if(!Known(Path.GetFileName(db)))throw new InvalidDataException("Неизвестный файл индекса.");
        var parent=Path.GetDirectoryName(db)!;var files=new[]{db,db+"-wal",db+"-shm",db+"-journal"}.Where(File.Exists).ToArray();if(files.Length==0)return 0;
        var target=Path.Combine(parent,"quarantine",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(target);
        var moved=new List<(string From,string To)>();
        try{foreach(var f in files){var to=Path.Combine(target,Path.GetFileName(f));File.Move(f,to);moved.Add((f,to));}}catch{foreach(var f in moved.AsEnumerable().Reverse())File.Move(f.To,f.From);throw;}
        return moved.Count;
    }
    internal static int ResetAll()
    {
        if(!Directory.Exists(IndexFolder))return 0;
        return Directory.EnumerateFiles(IndexFolder,"*.sqlite",SearchOption.TopDirectoryOnly).Where(p=>Known(Path.GetFileName(p))).Sum(Quarantine);
    }
    internal static void Tests(string folder)
    {
        var db=Path.Combine(folder,"quotes.sqlite");var json=Path.Combine(folder,"source.json");File.WriteAllText(db,"invalid database");File.WriteAllText(db+"-wal","sidecar");File.WriteAllText(json,"[]");
        if(Quarantine(db)!=2||File.Exists(db)||File.Exists(db+"-wal")||File.ReadAllText(json)!="[]"||!Directory.EnumerateFiles(Path.Combine(folder,"quarantine"),"quotes.sqlite",SearchOption.AllDirectories).Any())throw new Exception("Cache quarantine");
        if(Known("settings.json")||Known("ledger-../x.sqlite")||!Known("ledger-76561198000000000.sqlite"))throw new Exception("Cache allowlist");
    }
}

internal sealed class ProcessMeter200
{
    TimeSpan? previousCpu;long previousTime;
    internal static double CpuPercent(TimeSpan deltaCpu,TimeSpan elapsed,int processors)=>elapsed.TotalSeconds>0&&processors>0?Math.Clamp(100*deltaCpu.TotalSeconds/elapsed.TotalSeconds/processors,0,100):0;
    internal (double? Cpu,long Working,long Private,long Managed,int Threads,int Handles) Read()
    {
        using var p=Process.GetCurrentProcess();p.Refresh();var now=Stopwatch.GetTimestamp();var cpu=p.TotalProcessorTime;
        double? usage=previousCpu.HasValue?CpuPercent(cpu-previousCpu.Value,Stopwatch.GetElapsedTime(previousTime,now),Environment.ProcessorCount):null;
        previousCpu=cpu;previousTime=now;return (usage,p.WorkingSet64,p.PrivateMemorySize64,GC.GetTotalMemory(false),p.Threads.Count,p.HandleCount);
    }
    internal static string Format((double? Cpu,long Working,long Private,long Managed,int Threads,int Handles) v)=>$"CPU: {(v.Cpu.HasValue?v.Cpu.Value.ToString("0.0")+"%":"—")} • RAM: {v.Working/1048576d:0.0} MiB • Private: {v.Private/1048576d:0.0} MiB\nManaged: {v.Managed/1048576d:0.0} MiB • Потоки: {v.Threads} • Дескрипторы: {v.Handles}";
}

internal static class SafeMode200
{
    internal static void Run()
    {
        var app=new Application();var p=new StackPanel{Margin=new Thickness(20)};var w=new Window{Title="Steam Ultimate Toolkit — безопасный режим",Width=700,Height=330,MinWidth=450,MinHeight=280,WindowStartupLocation=WindowStartupLocation.CenterScreen,Content=p};
        p.Children.Add(new TextBlock{Text="Автономная диагностика: Steam, WebView2, плагины, планировщики и отложенное восстановление не запускаются. Исходные данные не удаляются.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap};p.Children.Add(status);var meter=new ProcessMeter200();var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
        void Sample(){try{status.Text=ProcessMeter200.Format(meter.Read());}catch{status.Text="Показатели недоступны.";}}
        var message=new TextBlock{TextWrapping=TextWrapping.Wrap};p.Children.Add(message);
        void AddButton(string title,Action action){var b=new Button{Content=title,Margin=new Thickness(0,5,0,0),Padding=new Thickness(6)};b.Click+=(_,_)=>{try{action();}catch(Exception e){Stability130.Report(e,"SafeMode200");message.Text="Операция не выполнена: "+e.GetType().Name;}};p.Children.Add(b);}
        AddButton("Открыть папку диагностики",()=>{Directory.CreateDirectory(Stability130.Folder);Process.Start(new ProcessStartInfo(Stability130.Folder){UseShellExecute=true});});
        AddButton("Переместить SQLite-индексы в карантин",()=>{if(MessageBox.Show(w,"Переместить только производные индексы? JSON и профили не затрагиваются. Индексы создадутся при следующем обращении.","Восстановление кэша",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;message.Text="Перемещено файлов: "+Recovery200.ResetAll();});
        AddButton("Закрыть",w.Close);timer.Tick+=(_,_)=>Sample();w.Closed+=(_,_)=>timer.Stop();Sample();timer.Start();app.Run(w);
    }
    internal static void Tests()
    {
        var folder=Path.Combine(Path.GetTempPath(),"scps200-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        try{SecretVault200.Tests(folder);Recovery200.Tests(folder);
            const string first="76561198000000000",second="76561198000000001",profile="session-0123456789abcdef0123456789abcdef";
            File.WriteAllText(Path.Combine(folder,first+".txt"),profile);SteamSession126.EnsureUnique200(folder,first,profile);bool conflict=false;try{SteamSession126.EnsureUnique200(folder,second,profile);}catch(InvalidDataException){conflict=true;}if(!conflict)throw new Exception("Browser mapping uniqueness");if(Math.Abs(ProcessMeter200.CpuPercent(TimeSpan.FromSeconds(2),TimeSpan.FromSeconds(1),4)-50)>0.01)throw new Exception("CPU normalization");}finally{Directory.Delete(folder,true);}
    }
}

public sealed partial class MainWindow
{
    void VaultButtons200(Panel bar,PasswordBox box,string id,Func<bool> busy)
    {
        bool Check()=>!busy()&&steamId==id;
        bar.Children.Add(Button("Сохранить ключ (DPAPI)",()=>{if(!Check())return;if(MessageBox.Show(this,"Сохранить ключ для этого SteamID, зашифровав его средствами текущего пользователя Windows?", "Steam Web API",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;SecretVault200.Save(id,box.Password.Trim());}));
        bar.Children.Add(Button("Загрузить сохранённый ключ",()=>{if(!Check())return;box.Password=SecretVault200.Load(id)??"";}));
        bar.Children.Add(Button("Удалить сохранённый ключ",()=>{if(!Check())return;if(MessageBox.Show(this,"Удалить сохранённый ключ этого аккаунта?","Steam Web API",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;SecretVault200.Remove(id);box.Clear();}));
    }
}
