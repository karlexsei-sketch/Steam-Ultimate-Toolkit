using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
namespace SteamCardProfitScanner;
internal record Workspace140(string Name,string[] Order,string[] Hidden);
internal record WorkspaceStore140(string Active,Workspace140[] Layouts);
public sealed partial class MainWindow
{
    readonly Dictionary<string,(string Ru,string En,string De,Action Action)> tiles140=new();
    UniformGrid? workspace140;
    Window? mini140;
    Action? selectMarket140;
    WebView2? marketWeb140;string? marketAccount140;Grid? marketHost140;TextBlock? marketState140;bool marketInit140;
    void CheckMarketProfile140(){if(marketWeb140!=null&&marketAccount140!=steamId)ResetMarket140();}
    void ResetMarket140(){var old=marketWeb140;marketWeb140=null;marketAccount140=null;marketInit140=false;if(old!=null){marketHost140?.Children.Remove(old);old.Dispose();}if(marketState140!=null)marketState140.Text="Откройте площадку для текущего аккаунта.";}
    static readonly string[] legacyDefault140={"market","duplicates","level","achievements","free","discount","rarity","mini","security","designer","plugins","diagnostics","sync"};
    static readonly string[] default140={"duplicates","level","achievements","free","rarity","security","plugins","diagnostics","market","discount","mini","designer","sync"};
    WorkspaceStore140 ReadWorkspace140(){var stored=LocalState.Read<WorkspaceStore140>("workspace-v140.json");if(stored==null)return new("Default",new[]{new Workspace140("Default",default140,Array.Empty<string>())});return stored with{Layouts=stored.Layouts.Select(l=>l.Name=="Default"&&l.Hidden.Length==0&&l.Order.SequenceEqual(legacyDefault140)?l with{Order=default140}:l).ToArray()};}
    Workspace140 ActiveWorkspace140(WorkspaceStore140 s)=>s.Layouts.FirstOrDefault(x=>x.Name==s.Active)??new("Default",default140,Array.Empty<string>());
    internal static string[] Normalize140(IEnumerable<string> ids)=>ids.Where(default140.Contains).Concat(default140).Distinct().ToArray();
    static TextBlock PageTitle141(string label)=>new(){Text=label,FontSize=26,FontWeight=FontWeights.ExtraBold,Margin=new Thickness(0,0,0,8),TextWrapping=TextWrapping.Wrap};
    static Button NavButton141(string label,string icon,Action action)
    {
        var b=Button(label,action);b.Style=(Style)Application.Current.FindResource("Nav141");b.ClearValue(Control.PaddingProperty);b.ClearValue(FrameworkElement.MarginProperty);
        var line=new DockPanel{LastChildFill=true};var glyph=Icons141.Create(icon,16);glyph.Margin=new Thickness(0,0,9,0);DockPanel.SetDock(glyph,Dock.Left);line.Children.Add(glyph);
        line.Children.Add(new TextBlock{Text=label,FontSize=13,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap});b.Content=line;AutomationProperties.SetName(b,label);return b;
    }
    void AddHeader141(DockPanel root)
    {
        var head=new DockPanel{Margin=new Thickness(0,0,0,10)};var version=new TextBlock{Text="v"+Stability130.Version154,Foreground=Brush("#9FB1C4"),FontSize=12,VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(version,Dock.Right);head.Children.Add(version);
        var actions=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};DockPanel.SetDock(actions,Dock.Right);head.Children.Add(actions);
        loginButton.Click+=async(_,_)=>{try{await SignIn(true);}catch(Exception e){CommandError155(e);}};logoutButton.Click+=(_,_)=>SignOut();
        actions.Children.Add(identity);identity.FontSize=11;identity.TextTrimming=TextTrimming.CharacterEllipsis;identity.MaxWidth=330;actions.Children.Add(loginButton);actions.Children.Add(logoutButton);
        head.Children.Add(new TextBlock{Text="STEAM / CARD PROFIT",FontSize=15,FontWeight=FontWeights.Medium,VerticalAlignment=VerticalAlignment.Center});
        var frame=new Border{BorderBrush=Brush("#30465B"),BorderThickness=new Thickness(0,0,0,1),Margin=new Thickness(0,0,0,10),Padding=new Thickness(0,0,0,5),Child=head};DockPanel.SetDock(frame,Dock.Top);root.Children.Add(frame);
        var actionStatus=new DockPanel{Margin=new Thickness(0,0,0,6)};
        var cancel=Button("Отмена операции",()=>{scanning?.Cancel();extraCancel?.Cancel();});cancel.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=stop});DockPanel.SetDock(cancel,Dock.Right);actionStatus.Children.Add(cancel);
        var activity=new TextBlock{FontSize=12,Foreground=Brush("#9FB1C4"),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};activity.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Text"){Source=status});headerStatus390.Children.Add(activity);actionStatus.Children.Add(headerStatus390);DockPanel.SetDock(actionStatus,Dock.Top);root.Children.Add(actionStatus);
    }
    void BuildNavigation140(DockPanel root,DockPanel scannerPage,StackPanel sections)
    {
        var shell=new Grid();shell.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(180)});shell.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});root.Children.Add(shell);
        var side=new StackPanel();var sideScroll=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        shell.Children.Add(new Border{Background=Brush("#172635"),CornerRadius=new CornerRadius(10),Padding=new Thickness(8),Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Stretch,Child=sideScroll});
        var body=new Grid();Grid.SetColumn(body,1);shell.Children.Add(body);var pages=new List<(Button Button,FrameworkElement Page,Expander? Expander)>();
        void Select(int i){for(int j=0;j<pages.Count;j++){var x=pages[j];x.Page.Visibility=j==i?Visibility.Visible:Visibility.Collapsed;x.Button.Tag=j==i?"selected":null;if(x.Expander!=null)x.Expander.IsExpanded=j==i;} }
        void Add(string label,string icon,FrameworkElement page,Expander? exp=null){int index=pages.Count;var b=NavButton141(label,icon,()=>Select(index));side.Children.Add(b);body.Children.Add(page);pages.Add((b,page,exp));if(Audit301.Active)auditPages301.Add((label,()=>Select(index),page));}
        var elements=sections.Children.OfType<Border>().ToArray();sections.Children.Clear();
        StackPanel Existing(int i,string title){var box=elements[i];var exp=(Expander)box.Child;var tpl=new ControlTemplate(typeof(Expander));var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(ContentPresenter.ContentSourceProperty,"Content");tpl.VisualTree=presenter;exp.Template=tpl;exp.IsExpanded=true;var page=new StackPanel();page.Children.Add(PageTitle141(title));page.Children.Add(box);return page;}
        var work=new StackPanel();work.Children.Add(PageTitle141("Рабочее пространство"));
        work.Children.Add(Text120("Сводка данных. Все инструменты находятся в тематических разделах бокового меню."));
        work.Children.Add(Existing(2,"Виджеты аналитики"));
        Register140();
        work.Children.Add(Button("Настроить быстрые действия",ConfigureWorkspace140));
        workspace140=new UniformGrid{Columns=3,Margin=new Thickness(0,8,0,8)};
        work.Children.Add(workspace140);DrawWorkspace140();
        Add("Главная","workspace",Scroll151(work));
        Add("Сканер","scan",scannerPage);
        int marketIndex=pages.Count;Add("Торговый терминал","market",MarketPage140());selectMarket140=()=>Select(marketIndex);
        Add("Инвентарь PRO","rarity",Hub151("Инвентарь PRO",("Инвентарь PRO","rarity",Inventory150),("Оценка инвентаря","analytics",SafeAction155(()=>ShowInventory09())),("Снимок инвентаря","duplicates",InventorySnapshot09),("Дубликаты карточек","duplicates",Duplicates140),("Редкость инвентаря","rarity",Rarity140),("Коллекции","farm",Collection120),("Booster Packs","farm",SafeAction155(()=>Booster10())),("Самоцветы","rarity",Gems10)));
        Add("Библиотека PRO","farm",Hub151("Библиотека PRO",("Каталог игр","farm",Library150),("Локальная библиотека Steam","farm",LocalLibraryWindow160),("Library PRO Plus — DLC и обложки","farm",LibraryPlus270Window),("Другие лаунчеры — Epic/GOG","farm",ExternalLibrary270Window),("Библиотека: аналитика","analytics",LibraryAnalytics121),("Отзывы Steam","analytics",Reviews150),("Бесплатные игры","free",Free140),("Аномальные скидки","discount",Discount140),("Белый список игр","security",Whitelist150),("Чёрный список","security",Blacklist09),("Избранное","free",Watch09)));
        side.Children.Add(NavButton141("Steam Store PRO","discount",StorePro220));
        side.Children.Add(NavButton141("Market PRO","market",MarketAnalyticsWindow161));
        var farm=Existing(0,"Фарм карточек");farm.Children.Add(Tools151(("Очередь запуска игр","clock",LaunchQueue10)));Add("Фарм карточек","farm",Scroll151(farm));
        var hours=Existing(1,"Накрутка часов / статус");hours.Children.Add(Tools151(("Статус Steam","clock",Status111),("Игровые сессии","clock",Games110),("Остановить игровые сеансы","clock",StopHours105)));Add("Накрутка часов","clock",Scroll151(hours));
        Add("Достижения","achievements",Hub151("Достижения",("Аналитика достижений","achievements",Achievement140),("Разблокировка достижений Steam","achievements",Achievements120),("Уведомления о достижениях","achievements",Achievement150),("Achievement PRO — история и события","achievements",SocialAchievements190)));
        var level=Existing(3,"Повышение уровня Steam");level.Children.Add(Tools151(("Калькулятор значка","level",SafeAction155(()=>Badge09())),("Калькулятор XP","level",Xp120),("Оптимизатор уровня","level",Level140)));Add("Повышение уровня","level",Scroll151(level));
        Add("Аккаунты","users",Hub151("Аккаунты",("Менеджер аккаунтов","users",Accounts110),("Проверка сессий Steam","security",Connection150),("Центр безопасности","security",Security140),("Друзья и профили","users",Friends150),("Конструктор профиля","designer",Designer140),("Менеджер подарков","free",Gifts150),("CD-ключи","tools",Keys111),("Планировщик","clock",Tasks110)));
        Add("Steam Cloud","cloud",Hub151("Steam Cloud",("Облачные сохранения","cloud",Cloud150),("Steam Backup — версии файлов","cloud",BackupWindow240)));
        Add("Steam Workshop","tools",Hub151("Steam Workshop",("Подписки и коллекции","tools",Workshop150)));
        Add("Steam Server","server",Hub151("Steam Server",("SteamCMD и серверы","server",Server150)));
        Add("Финансы","wallet",Hub151("Финансы",("Покупки и продажи","wallet",Ledger09),("Импорт операций Steam","sync",Sync10),("Сверка операций","sync",Reconcile140),("Бюджет кошелька","wallet",Wallet10),("Портфель","analytics",PortfolioWindow120),("Аналитика","analytics",Dashboard09),("Отчёты","analytics",Reports10)));
        Add("Developer Center PRO","plugins",Hub151("Developer Center PRO",("VDF / ACF и идентификаторы","tools",KeyValues250),("Каталог API и изменения","tools",ApiCatalog250),("Тестовый запуск DLL","plugins",PluginTest250),("SDK и шаблоны DLL","plugins",Developer150),("Steam API Explorer","tools",Api150),("JSON-плагины","plugins",Plugins120),("DLL и скрипты","plugins",Extensions121),("Plugin Center PRO — зависимости","plugins",PluginsPro140)));
        Add("Уведомления","bell",Hub151("Уведомления",("Центр уведомлений","bell",Notifications120),("Оповещения о прибыли","bell",Alerts09),("Мониторинг цен","market",Watch120),("Журнал событий","diagnostics",Logs110)));
        Add("Настройки","settings",Hub151("Настройки",("О программе","settings",()=>MessageBox.Show(this,"Steam Ultimate Toolkit — "+Stability130.Version154+"\nАвтор проекта / Project author: karlexsei-sketch aka Pzynex\nСторонние компоненты / Third-party components: THIRD_PARTY_NOTICES.md","О программе / About")),("Оформление","settings",AppearanceWindow110),("Язык и виджеты","settings",LayoutDialog120),("Самодиагностика","diagnostics",Diagnostics140),("Комплексная проверка","diagnostics",GlobalLive400),("Диагностика процесса","diagnostics",Diagnostics130),("Диагностика соединений Steam","diagnostics",SteamDiagnosticsWindow160),("Discord Rich Presence","users",DiscordWindow290),("Резервная копия","sync",Backup10),("Обновление из ZIP","sync",Update10)));
        side.Children.Add(new Border{Height=1,Background=Brush("#30465B"),Margin=new Thickness(5,9,5,7)});side.Children.Add(NavButton141("Мини-панель Steam","mini",Mini140));Select(0);Closed+=(_,_)=>{mini140?.Close();ResetMarket140();};
    }
    void Register140(){void R(string id,string ru,string en,string de,Action a)=>tiles140[id]=(ru,en,de,a);
        R("market","Торговый терминал","Market terminal","Marktterminal",()=>selectMarket140?.Invoke());R("duplicates","Дубликаты карточек","Card duplicates","Kartenduplikate",Duplicates140);R("level","Оптимизатор уровня","Level optimizer","Leveloptimierer",Level140);R("achievements","Аналитика достижений","Achievement analytics","Erfolgsanalyse",Achievement140);R("free","Бесплатные раздачи","Free giveaways","Gratisaktionen",Free140);R("discount","Аномальные скидки","Unusual discounts","Ungewöhnliche Rabatte",Discount140);R("rarity","Редкость инвентаря","Inventory rarity","Inventarseltenheit",Rarity140);R("mini","Мини-панель Steam","Steam mini panel","Steam-Minifenster",Mini140);R("security","Центр безопасности","Security center","Sicherheitscenter",Security140);R("designer","Конструктор профиля","Profile designer","Profildesigner",Designer140);R("plugins","Плагины PRO","Plugins PRO","Plugins PRO",PluginsPro140);R("diagnostics","Самодиагностика","Diagnostics","Diagnose",Diagnostics140);R("sync","Сверка операций","Reconciliation","Abgleich",Reconcile140);}
    static string ShortTile141(string id,string fallback)=>id switch{"duplicates"=>"Дубликаты","level"=>"Оптимизатор XP","achievements"=>"Достижения","free"=>"Бесплатные игры","rarity"=>"Редкость","security"=>"Безопасность","diagnostics"=>"Диагностика",_=>fallback};
    void DrawWorkspace140()
    {
        if(workspace140==null)return;workspace140.Children.Clear();var s=ReadWorkspace140();var active=ActiveWorkspace140(s);
        foreach(var id in Normalize140(active.Order).Where(x=>!active.Hidden.Contains(x))){
            var t=tiles140[id];var label=ShortTile141(id,t.Ru);bool dragged=false;Point? origin=null;
            var card=Button(label,()=>{if(!dragged)t.Action();dragged=false;});card.Style=(Style)Application.Current.FindResource("Tile141");card.ClearValue(Control.PaddingProperty);card.ClearValue(FrameworkElement.MarginProperty);
            var content=new StackPanel();var icon=Icons141.Create(id,23);icon.HorizontalAlignment=HorizontalAlignment.Left;icon.Margin=new Thickness(0,0,0,6);content.Children.Add(icon);
            content.Children.Add(new TextBlock{Text=label,FontSize=14,TextWrapping=TextWrapping.Wrap});card.Content=content;card.ToolTip=Localize130.Text(t.Ru);AutomationProperties.SetName(card,Localize130.Text(label));
            card.PreviewMouseLeftButtonDown+=(_,e)=>{origin=e.GetPosition(card);dragged=false;};
            card.PreviewMouseMove+=(_,e)=>{if(e.LeftButton!=MouseButtonState.Pressed||origin is not Point start||dragged)return;var delta=e.GetPosition(card)-start;if(Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance)return;dragged=true;origin=null;card.ReleaseMouseCapture();e.Handled=true;DragDrop.DoDragDrop(card,new DataObject("SCP-widget140",id),DragDropEffects.Move);};
            card.PreviewMouseLeftButtonUp+=(_,e)=>{origin=null;if(dragged){e.Handled=true;dragged=false;}};
            card.AllowDrop=true;card.DragOver+=(_,e)=>{e.Effects=e.Data.GetDataPresent("SCP-widget140")?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;};
            card.Drop+=(_,e)=>{if(e.Data.GetData("SCP-widget140") is not string from||from==id)return;var order=Normalize140(active.Order).ToList();if(!order.Remove(from))return;order.Insert(order.IndexOf(id),from);SaveWorkspace140(s,active with{Order=order.ToArray()});DrawWorkspace140();e.Handled=true;};
            workspace140.Children.Add(card);
        }
        Localize130.Apply(workspace140);
    }
    void SaveWorkspace140(WorkspaceStore140 store,Workspace140 layout){LocalState.Write("workspace-v140.json",new WorkspaceStore140(layout.Name,store.Layouts.Where(x=>x.Name!=layout.Name).Append(layout).ToArray()));}
    void ConfigureWorkspace140(){var p=DetailPanel();var store=ReadWorkspace140();var active=ActiveWorkspace140(store);var name=new TextBox{Text=active.Name};var list=new ComboBox{ItemsSource=store.Layouts.Select(x=>x.Name).ToArray(),SelectedItem=store.Active};p.Children.Add(list);p.Children.Add(Button("Загрузить компоновку",()=>{if(list.SelectedItem is string n){LocalState.Write("workspace-v140.json",ReadWorkspace140() with{Active=n});DrawWorkspace140();} }));p.Children.Add(Text120("Название новой или существующей компоновки"));p.Children.Add(name);var checks=Normalize140(active.Order).Select(id=>(id,check:new CheckBox{Content=tiles140[id].Ru,IsChecked=!active.Hidden.Contains(id),Margin=new Thickness(4)})).ToArray();foreach(var x in checks)p.Children.Add(x.check);p.Children.Add(Button("Сохранить",()=>{var n=name.Text.Trim();if(n.Length==0||n.Length>80)throw new System.IO.InvalidDataException("Введите название до 80 символов.");SaveWorkspace140(ReadWorkspace140(),new(n,Normalize140(active.Order),checks.Where(x=>x.check.IsChecked!=true).Select(x=>x.id).ToArray()));DrawWorkspace140();}));DetailWindow("Рабочее пространство",new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},630,650).ShowDialog();}
    FrameworkElement MarketPage140(){
        var root=new DockPanel();var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);header.Children.Add(new TextBlock{Text="Торговый терминал Steam",FontSize=24,FontWeight=FontWeights.SemiBold});header.Children.Add(Text120("Лоты, заявки и история — официальный интерфейс Steam. Покупки и продажи подтверждайте самостоятельно. Котировки ниже — локальные снимки."));
        var bar=new WrapPanel();header.Children.Add(bar);marketState140=Text120("Откройте площадку для текущего аккаунта.");header.Children.Add(marketState140);
        var tabs=new TabControl{Background=Brush("#172635"),Foreground=Brush("#E4EDF6")};root.Children.Add(tabs);marketHost140=new Grid();var webTab=new TabItem{Header="Площадка и операции",Content=marketHost140};tabs.Items.Add(webTab);var quotes=new DockPanel();var table=Table09(Read120<Quote120>(QuoteFile120).Reverse().Take(500).ToArray(),400);table.ClearValue(FrameworkElement.HeightProperty);var quoteInfo=Text120("Локальная история. Обновление запрашивает до 25 последних уникальных котировок Steam.");var quoteBar=new WrapPanel();CancellationTokenSource? quoteOp=null;var refresh=new Button{Content="Обновить локальные котировки"};var cancelQuotes=Button("Отмена",()=>quoteOp?.Cancel());cancelQuotes.IsEnabled=false;refresh.Click+=async(_,_)=>{if(quoteOp!=null)return;quoteOp=new CancellationTokenSource();try{await RefreshQuotes152(table,quoteInfo,refresh,cancelQuotes,quoteOp.Token);}catch(OperationCanceledException){quoteInfo.Text="Обновление отменено.";}catch(Exception e){quoteInfo.Text=e.Message;Stability130.Report(e,"RefreshQuotes155");}finally{quoteOp.Dispose();quoteOp=null;}};quoteBar.Children.Add(refresh);quoteBar.Children.Add(cancelQuotes);quoteBar.Children.Add(Button("Перечитать историю",()=>{var rows=Read120<Quote120>(QuoteFile120).Reverse().Take(500).ToArray();table.ItemsSource=rows;quoteInfo.Text=$"Локальные записи: {rows.Length}.";}));DockPanel.SetDock(quoteBar,Dock.Top);quotes.Children.Add(quoteBar);DockPanel.SetDock(quoteInfo,Dock.Top);quotes.Children.Add(quoteInfo);quotes.Children.Add(table);tabs.Items.Add(new TabItem{Header="Котировки",Content=quotes});tabs.Items.Add(new TabItem{Header="Цены и обмены",Content=Scroll151(Tools151(("Market Pricing PRO","market",SafeAction155(()=>Sale10())),("Trade Manager","sync",Trade150),("Риск и ликвидность","analytics",SafeAction155(()=>Risk09())),("Прогноз продажи","analytics",Forecast10),("Анализ рынка предметов","market",Market120)))});
        string lastTarget=SteamWebPages.Market;
        async Task Navigate(string url){
            lastTarget=url;
            if(SteamLimits121.BlockedUntil(new Uri(url).IdnHost) is DateTimeOffset until){marketState140!.Text=SteamLimits121.BlockMessage(new Uri(url).IdnHost,until);return;}
            if(auth!=null||marketInit140){marketState140!.Text="Выполняется проверка входа. Дождитесь завершения или повторите операцию.";return;}
            if(steamId==null){marketState140!.Text="Открываю общий вход Steam…";await SignIn();if(steamId==null){marketState140.Text="Вход не подтверждён. Используйте общую кнопку Steam.";return;}}
            if(steamId is not string id)return;
            CheckMarketProfile140();tabs.SelectedItem=webTab;
            var web=marketWeb140;
            if(web==null){web=new WebView2{Visibility=Visibility.Hidden};marketAccount140=id;marketWeb140=web;marketHost140.Children.Add(web);}
            web.Visibility=Visibility.Hidden;marketInit140=true;
            try{
                marketState140.Text="Проверка сессии на странице Steam…";
                var core=web.CoreWebView2;
                if(core==null){
                    core=await Browser111.Init(web,id).WaitAsync(TimeSpan.FromSeconds(35));
                    if(marketWeb140!=web||steamId!=id)return;
                    SessionGuard155.Attach(core,web,id,()=>marketWeb140==web&&steamId==id,()=>marketInit140,m=>marketState140!.Text=m);
                    core.NewWindowRequested+=(_,e)=>{e.Handled=true;if(marketWeb140==web&&steamId==id&&!marketInit140&&SteamIdentity142.Trusted(e.Uri))core.Navigate(e.Uri);};

                }
                if(marketWeb140!=web||steamId!=id)return;
                core.Settings.AreHostObjectsAllowed=false;
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(125));
                await Browser111.NavigateVerified154(core,url,id,timeout.Token);
                if(marketWeb140!=web||steamId!=id)return;
                marketState140.Text="SteamID подтверждён • "+id;
                web.Visibility=Visibility.Visible;
            }
            catch(Exception e){if(marketWeb140==web){ResetMarket140();marketState140!.Text="Не удалось открыть Steam: "+e.Message;if(e is not SteamAccessException)Stability130.Report(e,"MarketNavigation156:"+new Uri(url).Host);}}
            finally{if(marketWeb140==web)marketInit140=false;}
        }
        async Task Recover(){
            if(marketInit140||auth!=null){marketState140!.Text="Проверка уже выполняется.";return;}
            if(steamId==null){await SignIn();if(steamId!=null)await Navigate(lastTarget);return;}
            var target=lastTarget;
            await SignIn(true);
            if(steamId!=null)await Navigate(target);
        }
        bar.Children.Add(ButtonAsync155("Мои лоты, заявки и история",async()=>await Navigate(SteamWebPages.Market)));bar.Children.Add(ButtonAsync155("Карточки на рынке",async()=>await Navigate(SteamWebPages.Market753)));bar.Children.Add(ButtonAsync155("История покупок",async()=>await Navigate(SteamWebPages.PurchaseHistory)));bar.Children.Add(Button("Анализ цен и стакана",Market120));bar.Children.Add(Button("Market PRO",MarketAnalyticsWindow161));bar.Children.Add(Button("Стакан / сторонние площадки",()=>MarketDepthWindow280()));bar.Children.Add(ButtonAsync155("Восстановить вход",()=>Recover()));bar.Children.Add(ButtonAsync155("Обновить страницу",async()=>{var current=marketWeb140?.CoreWebView2?.Source;await Navigate(SteamIdentity142.Trusted(current)&&new Uri(current!).Host==new Uri(lastTarget).Host?current!:lastTarget);}));return root;
    }
    void Mini140(){if(mini140!=null){mini140.Activate();return;}var p=DetailPanel();var info=Text120("");p.Children.Add(info);p.Children.Add(Button("Открыть главное окно",RestoreWindow));var w=new Window{Title="Steam mini",Width=365,Height=330,Topmost=true,ShowInTaskbar=true,Background=Brush("#101B28"),Foreground=Brush("#E4EDF6"),Content=p};mini140=w;var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};void Draw(){info.Text=string.Join("\n",healthLabels122.Select(x=>x.Text))+"\n"+(steamId==null?"Steam: гость":"Баланс (последний снимок): "+AccountData110.Read(steamId).Wallet)+"\n"+(farmStatus104?.Text??"Фарм: нет данных")+"\n"+(farm104?.Summary140??"");}timer.Tick+=(_,_)=>Draw();w.Closed+=(_,_)=>{timer.Stop();mini140=null;};Draw();timer.Start();w.Show();}
}
