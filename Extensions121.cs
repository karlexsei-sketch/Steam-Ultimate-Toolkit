using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace SteamCardProfitScanner;
// Public SDK v1: read-only snapshots, no Steam credentials, no mutation APIs.
public sealed record PluginGame121(int AppId,string Name);
public sealed record PluginContext121(int ApiVersion,string Region,IReadOnlyList<PluginGame121> Games);
public interface IScannerPlugin121
{
    int ApiVersion {get;}
    string Name {get;}
    string Run(PluginContext121 context);
}
internal record Extension121(string Path,string Kind,string Sha256);
public sealed partial class MainWindow
{
    const string ExtensionsFile121="extensions-v121.json";
    static string HashFile121(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
    sealed class PluginLoad121(string path):AssemblyLoadContext(isCollectible:true)
    {
        readonly AssemblyDependencyResolver resolver=new(path);
        protected override Assembly? Load(AssemblyName name){if(name.Name==typeof(IScannerPlugin121).Assembly.GetName().Name)return typeof(IScannerPlugin121).Assembly;var p=resolver.ResolveAssemblyToPath(name);if(p==null){var candidate=Path.Combine(Path.GetDirectoryName(path)!,name.Name+".dll");if(File.Exists(candidate))p=candidate;}return p==null?null:LoadFromAssemblyPath(p);}
    }
    internal static string RunDll121(string path,PluginContext121 data){var alc=new PluginLoad121(path);try{var a=alc.LoadFromAssemblyPath(path);var types=a.GetTypes().Where(t=>typeof(IScannerPlugin121).IsAssignableFrom(t)&&!t.IsAbstract&&!t.IsInterface).ToArray();if(types.Length!=1)throw new InvalidDataException("DLL должна содержать ровно одну реализацию IScannerPlugin121.");var plugin=(IScannerPlugin121)(Activator.CreateInstance(types[0])??throw new InvalidDataException("Нет конструктора."));if(plugin.ApiVersion!=1)throw new InvalidDataException("Несовместимая версия API.");return plugin.Run(data)??"";}finally{alc.Unload();}}
    void Extensions121(){var p=DetailPanel();p.Children.Add(Text120("SDK v1. DLL и скрипты запускаются в Windows Sandbox без сети и доступа к профилям Steam. Если песочница или нужный интерпретатор недоступны, запуск блокируется. Автозапуска нет; пароли и токены не передаются через API."));var list=new ListBox{Height=180,DisplayMemberPath="Path",ItemsSource=Read120<Extension121>(ExtensionsFile121)};p.Children.Add(list);var output=new TextBox{Height=200,IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};var bar=new WrapPanel();p.Children.Add(bar);p.Children.Add(output);var w=DetailWindow("Расширения DLL / скрипты",p,900,590);bool busy=false;CancellationTokenSource? cancel=null;
        void Save(IEnumerable<Extension121> a){var rows=a.ToArray();LocalState.Write(ExtensionsFile121,rows);list.ItemsSource=rows;}
        bar.Children.Add(Button("Подключить файл",()=>{if(busy)return;var d=new OpenFileDialog{Filter="Расширения|*.dll;*.ps1;*.py;*.js"};if(d.ShowDialog(w)!=true)return;string path=Path.GetFullPath(d.FileName);var kind=Path.GetExtension(path).ToLowerInvariant();if(kind is not (".dll" or ".ps1" or ".py" or ".js"))return;var hash=HashFile121(path);if(MessageBox.Show(w,$"Доверяете файлу?\n{path}\nSHA-256: {hash}\nРасширение запускается только в песочнице.","Подключить расширение",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;Save(Read120<Extension121>(ExtensionsFile121).Where(x=>!string.Equals(x.Path,path,StringComparison.OrdinalIgnoreCase)).Append(new Extension121(path,kind,hash)));}));
        bar.Children.Add(Button("Удалить из списка",()=>{if(!busy&&list.SelectedItem is Extension121 x)Save(Read120<Extension121>(ExtensionsFile121).Where(y=>y!=x));}));
        bar.Children.Add(ButtonAsync155("Запустить",async()=>{if(busy||list.SelectedItem is not Extension121 x)return;busy=true;try{if(!ExtensionEnabled140(x.Path))throw new InvalidDataException("Расширение отключено в Плагины PRO.");if(HashFile121(x.Path)!=x.Sha256)throw new InvalidDataException("Файл изменён; удалите запись и подключите заново.");if(MessageBox.Show(w,(x.Kind==".dll"?"Запустить DLL в Windows Sandbox?\n":"Запустить скрипт в Windows Sandbox?\n")+x.Path,"Расширения",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;output.Text="Выполнение…";if(x.Kind==".dll"){PluginCenter260.VerifyPin(x);var data=new PluginContext121(1,Region120(),(steamId==null?Array.Empty<OwnedGame111>():CachedGames111(steamId)).Select(g=>new PluginGame121(g.AppId,g.Name)).ToArray());cancel=new CancellationTokenSource(TimeSpan.FromMinutes(10));output.Text=await PluginSandbox401.Start(x.Path,x.Sha256,data,cancel.Token);}else{cancel=new CancellationTokenSource(TimeSpan.FromMinutes(10));output.Text=await PluginSandbox401.StartScript(x.Path,x.Sha256,cancel.Token);}if(output.Text.Length>64000)output.Text=output.Text[..64000];}catch(OperationCanceledException){output.Text="Ожидание остановлено. Если Windows Sandbox открыта, закройте её.";}catch(Exception e){output.Text=e.Message;}finally{cancel?.Dispose();cancel=null;busy=false;}}));
        bar.Children.Add(Button("Остановить расширение",()=>cancel?.Cancel()));w.Closing+=(_,e)=>{if(busy){cancel?.Cancel();e.Cancel=true;}};w.ShowDialog();
    }
}
