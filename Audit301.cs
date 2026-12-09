using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;

// Explicit opt-in, disposable data root, never points at an existing user profile.
internal static class Audit301
{
    internal static string? Root {get;private set;}
    static bool legacyMarker;
    internal static bool Active=>Root!=null;
    internal static string PathFor(string name)=>Path.Combine(Root??Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),name);
    internal static string ResultFile=>Active&&!legacyMarker?Path.Combine(Root!,"selftest.txt"):Path.Combine(Path.GetTempPath(),"SteamCardProfitScanner-selftest.txt");
    internal static void Setup(string id,bool legacy=false){if(!Guid.TryParseExact(id,"N",out var guid))throw new ArgumentException("Audit requires a new GUID in N format.");var path=Path.Combine(Path.GetTempPath(),"SCPS-audit-"+guid.ToString("N"));if(Directory.Exists(path)||File.Exists(path))throw new IOException("Audit root already exists.");Directory.CreateDirectory(path);Root=path;legacyMarker=legacy;}
    internal static void CleanupLegacy(){if(!legacyMarker||Root==null)return;var path=Root;try{Directory.Delete(path,true);Root=null;}catch{Environment.ExitCode=1;}}
    internal static string ScreenshotLanguage {get;private set;}="ru";
    internal static readonly List<object> LanguageReview=new();
    internal static void WriteUi(bool pass,string stage,string[] pages,string? error=null){File.WriteAllText(Path.Combine(Root!,"ui-smoke.json"),JsonSerializer.Serialize(new{pass,stage,pages,error,version=Stability130.Version154,language=ScreenshotLanguage,languageReview=LanguageReview.ToArray()},new JsonSerializerOptions{WriteIndented=true}));}
    internal static void RunUi(bool screenshots=false,string language="ru"){var seen=new List<string>();try{ScreenshotLanguage=language;if(screenshots)LocalState.Write("layout-v120.json",new Layout120(Array.Empty<string>(),Array.Empty<string>(),language));var app=new Application();app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("Theme.xaml",UriKind.Relative)});Localize130.Install();Theme110.Apply(Theme110.Current);app.DispatcherUnhandledException+=(_,e)=>{e.Handled=true;Environment.ExitCode=1;WriteUi(false,"dispatcher",seen.ToArray(),e.Exception.GetType().Name);app.Shutdown(1);};var w=new MainWindow();bool started=false;w.ContentRendered+=(_,_)=>{if(started)return;started=true;w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{try{w.RunAuditUi301(seen,screenshots);WriteUi(true,"navigation-tray",seen.ToArray());}catch(Exception e){Environment.ExitCode=1;WriteUi(false,"navigation-tray",seen.ToArray(),e.GetType().Name+": "+e.Message);}finally{w.CloseAudit301();}}));};app.Run(w);if(!File.Exists(Path.Combine(Root!,"ui-smoke.json"))){WriteUi(false,"premature-exit",seen.ToArray());Environment.ExitCode=1;}}catch(Exception e){Environment.ExitCode=1;WriteUi(false,"startup",seen.ToArray(),e.GetType().Name+": "+e.Message);}}
    internal static void RunWebView()
    {
        const string first="76561198000000000",second="76561198000000001";
        AuditTree320.Sample? treeFixture=null;
        void Result(bool pass,string? error=null){File.WriteAllText(Path.Combine(Root!,"webview-smoke.json"),JsonSerializer.Serialize(new{pass,error,version=Stability130.Version154,treeFixture}));}
        try{
            if(SteamSession126.Folder(first)==SteamSession126.Folder(second))throw new InvalidOperationException("Browser profile isolation");
            var app=new Application();using var web=new WebView2();var w=new Window{Title="SCPS audit — WebView2 local fixture",Width=640,Height=480,Content=web};bool started=false;
            w.Loaded+=async(_,_)=>{if(started)return;started=true;try{
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(50));
                var env=await SteamSession126.Environment152(SteamSession126.Folder(first)).WaitAsync(timeout.Token);
                await web.EnsureCoreWebView2Async(env).WaitAsync(timeout.Token);
                var core=web.CoreWebView2;core.Settings.IsWebMessageEnabled=false;core.Settings.AreHostObjectsAllowed=false;
                // Only a data document; no navigation to Steam, no cookies or account credentials.
                core.NavigationStarting+=(_,e)=>{if(!e.Uri.StartsWith("data:text/html",StringComparison.Ordinal)&&e.Uri!="about:blank")e.Cancel=true;};
                var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                core.NavigationCompleted+=(_,e)=>done.TrySetResult(e.IsSuccess);
                core.NavigateToString("<html><body><div id='qa'>SCPS-301</div></body></html>");
                if(!await done.Task.WaitAsync(timeout.Token))throw new InvalidDataException("Local HTML navigation failed");
                var json=await core.ExecuteScriptAsync("document.getElementById('qa').textContent").WaitAsync(timeout.Token);
                if(JsonSerializer.Deserialize<string>(json)!="SCPS-301")throw new InvalidDataException("Local DOM extraction failed");
                var snapshot=AuditTree320.Capture(Environment.ProcessId);treeFixture=AuditTree320.Measure(0,snapshot.Rows,snapshot.Unreadable,0,null,Environment.ProcessorCount);
                Result(true);
            }catch(Exception e){Environment.ExitCode=1;Result(false,e.GetType().Name+": "+e.Message);}finally{w.Close();}};
            app.Run(w);if(!File.Exists(Path.Combine(Root!,"webview-smoke.json"))){Environment.ExitCode=1;Result(false,"Premature exit");}
        }catch(Exception e){Environment.ExitCode=1;Result(false,e.GetType().Name+": "+e.Message);}
    }

}

public sealed partial class MainWindow
{
    readonly List<(string Label,Action Select,FrameworkElement Page)> auditPages301=new();
    internal void RunAuditUi301(List<string> seen,bool screenshots=false){if(!Audit301.Active)throw new InvalidOperationException("Audit only.");if(auditPages301.Count!=17)throw new InvalidOperationException("Missing navigation pages.");foreach(var page in auditPages301){page.Select();UpdateLayout();if(page.Page.Visibility!=Visibility.Visible||auditPages301.Count(x=>x.Page.Visibility==Visibility.Visible)!=1)throw new InvalidOperationException("Navigation: "+page.Label);seen.Add(page.Label);if(screenshots){Localize130.Apply(this);UpdateLayout();SaveScreenshot301(seen.Count);}}auditPages301[0].Select();HideToTray();if(IsVisible)throw new InvalidOperationException("Tray hide failed.");RestoreWindow();if(!IsVisible)throw new InvalidOperationException("Tray restore failed.");}
    // Render only the WPF client area in the disposable audit profile; no desktop capture.
    void SaveScreenshot301(int index)
    {
        if(!Audit301.Active || Content is not FrameworkElement view)throw new InvalidOperationException("Isolated screenshot mode required.");
        var width=(int)Math.Ceiling(view.ActualWidth);var height=(int)Math.Ceiling(view.ActualHeight);
        if(width<400||height<300||width>4096||height>4096)throw new InvalidOperationException("Unexpected screenshot dimensions.");
        // Inspect rendered visual children only. No account or user profile is loaded.
        var unresolved=new HashSet<string>(StringComparer.Ordinal);
        void Inspect(DependencyObject node){
            if(node is FrameworkElement element&&(!element.IsVisible||element.ActualWidth<=0||element.ActualHeight<=0))return;
            string? value=node switch{System.Windows.Controls.TextBlock t=>t.Text,System.Windows.Controls.AccessText a=>a.Text,_=>null};
            if(Audit301.ScreenshotLanguage=="en"&&!string.IsNullOrWhiteSpace(value)&&System.Text.RegularExpressions.Regex.IsMatch(value,@"[\u0400-\u04FF]"))unresolved.Add(value);
            int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for(int i=0;i<count;i++)Inspect(System.Windows.Media.VisualTreeHelper.GetChild(node,i));
        }
        Inspect(view);
        Audit301.LanguageReview.Add(new{page=index,untranslated=unresolved.Order(StringComparer.Ordinal).ToArray()});
        var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(view);
        var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        var dir=Path.Combine(Audit301.Root!,"screenshots");Directory.CreateDirectory(dir);
        using var file=new FileStream(Path.Combine(dir,$"screen-{index:00}.png"),FileMode.CreateNew);png.Save(file);
    }
    internal void CloseAudit301(){exitRequested=true;Close();}
}
