using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace SteamCardProfitScanner;

internal static class LevelUp123
{
    internal const string PartnerUrl = "https://slvlup.com/r/3maij6";
    internal const string DirectUrl = "https://steamlvlup.com/levelup";
    internal const string StoreUrl = "https://steamlvlup.com/";
    internal static bool Allowed(string? url)
    {
        if(!Uri.TryCreate(url,UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)) return false;
        return uri.IdnHost.ToLowerInvariant() is "steamlvlup.com" or "www.steamlvlup.com" or "slvlup.com" or "www.slvlup.com" or "steamcommunity.com" or "store.steampowered.com" or "login.steampowered.com";
    }
    internal static string ProfileFolder(bool partner) => Path.Combine(Audit301.PathFor("SteamCardProfitScanner-LevelUp-WebView2"), partner ? "partner" : "direct");
}

public sealed partial class MainWindow
{
    void AddLevelUp123(Panel main)
    {
        var content = new StackPanel{Margin=new Thickness(0,6,0,0)};
        content.Children.Add(new TextBlock{Text="STEAMLVLUP — внешний сервис подбора наборов карточек и повышения уровня Steam.",TextWrapping=TextWrapping.Wrap,Foreground=Brush("#E4EDF6")});
        var buttons=new WrapPanel();content.Children.Add(buttons);
        var partnerButton=Button("Повысить уровень • Партнёр",()=>OpenLevelUp123(true));
        partnerButton.ToolTip="Партнёрский переход: разработчик приложения может получить вознаграждение за покупки.";
        System.Windows.Automation.AutomationProperties.SetHelpText(partnerButton,"Партнёрский переход: разработчик приложения может получить вознаграждение за покупки.");
        buttons.Children.Add(partnerButton);
        main.Children.Add(PanelBox(new Expander{Header="ПОВЫШЕНИЕ УРОВНЯ STEAM",IsExpanded=false,Content=content}));
    }

    void OpenLevelUp123(bool partner)
    {
        string initial=partner?LevelUp123.PartnerUrl:LevelUp123.DirectUrl;
        var owner=Application.Current.Windows.OfType<Window>().FirstOrDefault(x=>x.IsActive)??this;
        var window=new Window{Title="Повышение уровня Steam — STEAMLVLUP",Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=1200,Height=820,MinWidth=720,MinHeight=480,Background=Brush("#101B28"),Foreground=Brush("#E4EDF6")};
        var root=new DockPanel();window.Content=root;
        var panel=new StackPanel{Margin=new Thickness(12)};DockPanel.SetDock(panel,Dock.Top);root.Children.Add(panel);
        panel.Children.Add(new TextBlock{Text=partner?"Внешний сервис • партнёрская ссылка. Разработчик приложения может получить вознаграждение за покупки.":"Внешний сервис • открыт без реферальной ссылки приложения.",FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Foreground=Brush("#E4EDF6")});
        panel.Children.Add(new TextBlock{Text="Для входа используйте только официальный домен Steam. Проверьте аккаунт, цену и получателя обмена. Покупки и обмены подтверждаются самостоятельно. Сессия отделена от основного браузера Steam.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,4),Foreground=Brush("#9FB1C4")});
        var buttons=new WrapPanel();panel.Children.Add(buttons);
        var address=new TextBlock{Text="Загрузка…",TextWrapping=TextWrapping.Wrap,Foreground=Brush("#79B9E7")};panel.Children.Add(address);
        var browser=new WebView2();root.Children.Add(browser);
        CoreWebView2? core=null;bool closed=false;
        void Navigate(string url){if(!closed&&core!=null&&LevelUp123.Allowed(url))core.Navigate(url);}
        buttons.Children.Add(Button("Калькулятор уровня",()=>Navigate(LevelUp123.DirectUrl)));
        buttons.Children.Add(Button("Магазин наборов",()=>Navigate(LevelUp123.StoreUrl)));
        buttons.Children.Add(Button("Назад",()=>{if(core?.CanGoBack==true)core.GoBack();}));
        buttons.Children.Add(Button("Обновить",()=>core?.Reload()));
        buttons.Children.Add(Button(partner?"Открыть в браузере (партнёрская)":"Открыть в браузере",()=>Process.Start(new ProcessStartInfo(initial){UseShellExecute=true})));
        buttons.Children.Add(Button("Закрыть",()=>window.Close()));
        window.Closed+=(_,_)=>{closed=true;browser.Dispose();};
        window.Loaded+=async(_,_)=>{
            try{
                var env=await CoreWebView2Environment.CreateAsync(userDataFolder:LevelUp123.ProfileFolder(partner));
                if(closed)return;
                await browser.EnsureCoreWebView2Async(env);
                if(closed)return;
                core=browser.CoreWebView2;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.Settings.IsGeneralAutofillEnabled=false;
                core.Settings.IsWebMessageEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.AreDevToolsEnabled=false;
                core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
                core.DownloadStarting+=(_,e)=>{e.Cancel=true;};
                core.NavigationStarting+=(_,e)=>{
                    if(!LevelUp123.Allowed(e.Uri)){e.Cancel=true;address.Text="Внешний переход заблокирован. Если нужен платёж или вход через другое окно, используйте кнопку «Открыть в браузере».";return;}
                    if(Uri.TryCreate(e.Uri,UriKind.Absolute,out var uri))address.Text="Сайт: "+uri.GetLeftPart(UriPartial.Authority);
                };
                core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(LevelUp123.Allowed(e.Uri))Navigate(e.Uri);else address.Text="Внешнее окно заблокировано. При необходимости откройте сервис в обычном браузере.";};
                core.NavigationCompleted+=(_,e)=>{if(!e.IsSuccess&&e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled)address.Text="Не удалось загрузить страницу: "+e.WebErrorStatus+". Попробуйте обычный браузер.";};
                Navigate(initial);
            }catch(Exception e){if(!closed){address.Text="Не удалось открыть WebView2. Проверьте Microsoft Edge WebView2 Runtime или используйте обычный браузер.";Log("LevelUp WebView2: "+e.GetType().Name);}}
        };
        window.ShowDialog();
    }
}
