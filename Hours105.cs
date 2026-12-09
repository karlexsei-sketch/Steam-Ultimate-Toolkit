using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using QRCoder;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace SteamCardProfitScanner;

public sealed partial class MainWindow
{
    CancellationTokenSource? hoursOperation105;
    IdleSession104? hoursSession105;
    DirectStatus112? hoursDirect114;
    int hoursApp114;
    bool hoursBorrowed114;
    Action? hoursLibraryChanged111;
    internal static bool TryHours105(string text,out int minutes)=>int.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out minutes)&&minutes>=1&&minutes<=10080;
    void StopHours105(){hoursOperation105?.Cancel();hoursSession105?.Dispose();hoursSession105=null;if(hoursBorrowed114)StopDirectStatus112();else hoursDirect114?.Dispose();}
    void AddHours105(StackPanel main)
    {
        var panel=new StackPanel();
        var expander=new Expander{Header=new TextBlock{Text="НАКРУТКА ЧАСОВ / СТАТУС STEAM",FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=Brush("#9FB1C4")},IsExpanded=false,Foreground=Brush("#E4EDF6"),Content=panel};main.Children.Add(PanelBox(expander));
        var bar=new WrapPanel();panel.Children.Add(bar);
        var appId=new ComboBox{Width=300,Margin=new Thickness(4),IsEditable=true,IsTextSearchEnabled=true,DisplayMemberPath=nameof(OwnedGame111.Label),SelectedValuePath=nameof(OwnedGame111.AppId)};var gameSearch=new TextBox{Width=245,Margin=new Thickness(4),ToolTip="Введите часть названия игры или AppID"};var minutes=new TextBox{Text="60",Width=85,Margin=new Thickness(4)};var presence=new TextBox{Width=230,MaxLength=255,Margin=new Thickness(4)};
        AddSetting(bar,"Поиск игры",gameSearch);AddSetting(bar,"Игра из библиотеки",appId);AddSetting(bar,"Время (мин.)",minutes);AddSetting(bar,"Текст при старте / Rich Presence",presence);
        var autoStatus=new CheckBox{Content="Автоматически показывать текст статуса при запуске",IsChecked=true,Margin=new Thickness(4)};panel.Children.Add(autoStatus);
        var info=new TextBlock{Text="Ожидание запуска. Время сеанса локальное; запись часов подтверждает только Steam.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4),Foreground=Brush("#9FB1C4")};
        var start=new Button{Content="Начать",Margin=new Thickness(4),Padding=new Thickness(12,7,12,7)};
        var stopHours=Button("Остановить",StopHours105);stopHours.IsEnabled=false;
        var libraryInfo=new TextBlock{Text="Полная библиотека загружается автоматически при раскрытии раздела.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};panel.Children.Add(libraryInfo);
        VirtualizingStackPanel.SetIsVirtualizing(appId,true);VirtualizingStackPanel.SetVirtualizationMode(appId,VirtualizationMode.Recycling);appId.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
        var showUnknown=new CheckBox{Content="Показывать приложения без названия (AppID)",IsChecked=false,Margin=new Thickness(4)};panel.Children.Add(showUnknown);
        bool ShowGame(OwnedGame111 g)=>(showUnknown.IsChecked==true||!string.IsNullOrWhiteSpace(g.Name))&&GameSearch156.Matches(g,gameSearch.Text);
        var searchInfo=new TextBlock{Margin=new Thickness(4),Foreground=Brush("#9FB1C4"),TextWrapping=TextWrapping.Wrap};panel.Children.Add(searchInfo);
        void CountMatches()=>searchInfo.Text=$"Найдено игр: {appId.Items.Count}"+(appId.Items.Count==0?". Измените запрос или введите AppID вручную.":". Выберите игру из списка.");
        gameSearch.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding(nameof(UIElement.IsEnabled)){Source=appId});
        CancellationTokenSource? refresh=null;string? displayProfile=null;bool reloadRequested=false;
        void ShowCached(string profile,bool searchChanged=false){
            if(steamId!=profile||(!searchChanged&&appId.IsDropDownOpen))return;
            if(searchChanged)appId.IsDropDownOpen=false;
            var rows=CachedGames111(profile).Where(ShowGame).ToArray();var old=appId.SelectedValue;var typed=appId.Text;appId.ItemsSource=rows;
            if(old is int id&&rows.Any(g=>g.AppId==id))appId.SelectedValue=id;
            if(appId.SelectedIndex<0){
                if(!searchChanged&&old is not int&&int.TryParse(typed,NumberStyles.None,CultureInfo.InvariantCulture,out _))appId.Text=typed;
                else appId.Text="";
            }
            CountMatches();
        }
        gameSearch.TextChanged+=(_,_)=>{if(IdleWorker104.IsSteamId(steamId))ShowCached(steamId!,true);else CountMatches();};
        showUnknown.Checked+=(_,_)=>{if(IdleWorker104.IsSteamId(steamId))ShowCached(steamId!);};showUnknown.Unchecked+=(_,_)=>{if(IdleWorker104.IsSteamId(steamId))ShowCached(steamId!);};
        appId.DropDownClosed+=(_,_)=>{if(IdleWorker104.IsSteamId(steamId))ShowCached(steamId!);};
        async Task Reload(){
            if(refresh!=null)return;
            var profile=steamId;if(!IdleWorker104.IsSteamId(profile)){libraryInfo.Text="Войдите через Steam.";return;}
            var op=new CancellationTokenSource();refresh=op;reloadRequested=false;
            bool verified=false;var attemptedNames=new HashSet<int>();var retryMissingAt=DateTimeOffset.UtcNow.AddHours(6);
            try{
                if(displayProfile!=profile){displayProfile=profile;appId.ItemsSource=null;appId.Text="";gameSearch.Clear();CountMatches();}ShowCached(profile!);
                while(!op.IsCancellationRequested&&steamId==profile){
                    while(scanning!=null||auth!=null||libraryLoad!=null){libraryInfo.Text="Ожидание завершения другой операции Steam…";await Task.Delay(1000,op.Token);if(steamId!=profile)return;}
                    if(DateTimeOffset.UtcNow>=retryMissingAt){attemptedNames.Clear();retryMissingAt=DateTimeOffset.UtcNow.AddHours(6);}
                    bool failed=false;string detail="";
                    try{
                        await RefreshGames111(appId,libraryInfo,panel,op.Token,waitForRefresh:true,preferStore:true,namesOnly:verified,onOwnership:ok=>verified=verified||ok,deferRetries:true,attemptedNames:attemptedNames,pickerFilter:ShowGame,onDraw:_=>CountMatches(),autoSelectFirst:false);
                        if(!verified)detail=libraryInfo.Text;
                    }catch(OperationCanceledException)when(op.IsCancellationRequested){throw;}
                    catch(Exception e){failed=true;detail=e.Message;Log("Hours library refresh: "+e.GetType().Name);}
                    op.Token.ThrowIfCancellationRequested();if(steamId!=profile)return;
                    var rows=CachedGames111(profile!);int missing=rows.Count(g=>string.IsNullOrWhiteSpace(g.Name));ShowCached(profile!);
                    if(verified&&missing==0&&!failed){libraryInfo.Text=$"Загрузка завершена: {rows.Length} AppID из ответа Steam; все названия получены.";break;}
                    if(!failed&&verified&&rows.Any(g=>string.IsNullOrWhiteSpace(g.Name)&&!attemptedNames.Contains(g.AppId))){await Task.Delay(1000,op.Token);continue;}
                    var delay=LibraryRefresh144.Delay(DateTimeOffset.UtcNow,SteamLimits121.BlockedUntil("store.steampowered.com"),SteamLimits121.BlockedUntil("steamcommunity.com"),verified,missing,failed);
                    var until=DateTimeOffset.UtcNow+delay;
                    while(DateTimeOffset.UtcNow<until){op.Token.ThrowIfCancellationRequested();if(steamId!=profile)return;
                        var left=until-DateTimeOffset.UtcNow;libraryInfo.Text=$"Библиотека: {rows.Length} AppID • названия: {rows.Length-missing}/{rows.Length} • без названия: {missing} • "+(verified?"список Steam получен":"полнота списка не подтверждена")+$" • автоповтор через {Math.Ceiling(left.TotalMinutes)} мин. "+detail;
                        await Task.Delay(TimeSpan.FromSeconds(Math.Max(0.1,Math.Min(30,left.TotalSeconds))),op.Token);
                    }
                }
            }catch(OperationCanceledException){if(steamId==profile)libraryInfo.Text="Загрузка остановлена. Полученные названия сохранены.";}
            catch(Exception ex){if(steamId==profile)libraryInfo.Text=ex.Message;}
            finally{refresh=null;op.Dispose();if(reloadRequested&&steamId!=null&&!exitRequested)_=Reload();}
        }
        void Restart(){if(refresh!=null){reloadRequested=true;refresh.Cancel();}else _=Reload();}
        hoursLibraryChanged111=()=>{
            if(displayProfile!=steamId){displayProfile=steamId;appId.ItemsSource=null;appId.Text="";gameSearch.Clear();CountMatches();}
            if(refresh!=null){reloadRequested=steamId!=null&&expander.IsExpanded;refresh.Cancel();}
            if(steamId==null){libraryInfo.Text="Войдите через Steam.";return;}
            if(refresh==null&&expander.IsExpanded)_=Reload();
        };
        expander.Expanded+=async(_,_)=>await Reload();var refreshBtn=Button("Обновить игры",Restart);bar.Children.Add(refreshBtn);bar.Children.Add(Button("Остановить загрузку",()=>{reloadRequested=false;refresh?.Cancel();}));bar.Children.Add(ButtonAsync155("Общий вход Steam",async()=>await SignIn(true)));bar.Children.Add(Button("Из выбранной игры",()=>{if(grid.SelectedItem is Result r){appId.SelectedValue=r.AppId;if(appId.SelectedIndex<0)appId.Text=r.AppId.ToString(CultureInfo.InvariantCulture);}}));bar.Children.Add(start);bar.Children.Add(stopHours);panel.Children.Add(info);
        var hoursQr=new Image{Width=205,Height=205,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed,Margin=new Thickness(4)};panel.Children.Add(hoursQr);
        void DrawHoursQr(string value){if(!Dispatcher.CheckAccess()){Dispatcher.InvokeAsync(()=>DrawHoursQr(value));return;}if(string.IsNullOrEmpty(value)||hoursOperation105==null||hoursOperation105.IsCancellationRequested){hoursQr.Source=null;hoursQr.Visibility=Visibility.Collapsed;return;}using var gen=new QRCodeGenerator();using var data=gen.CreateQrCode(value,QRCodeGenerator.ECCLevel.M);using var qr=new PngByteQRCode(data);using var stream=new MemoryStream(qr.GetGraphic(6));var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();hoursQr.Source=bitmap;hoursQr.Visibility=Visibility.Visible;}
        start.Click+=async(_,_)=>{
            if(hoursOperation105!=null||customBusy111){info.Text="Остановите текущий сеанс.";return;}
            if(farm104?.IsRunning==true){info.Text="Сначала остановите фарм карточек.";return;}
            var profile=steamId;
            if(!IdleWorker104.IsSteamId(profile)||IdleWorker104.ActiveSteamId()!=profile){info.Text="Войдите в тот же аккаунт в сканере и клиенте Steam.";return;}
            var id=appId.SelectedValue is int selected?selected:int.TryParse(appId.Text.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out var manual)?manual:0;
            if(id<=0||!TryHours105(minutes.Text.Trim(),out var duration)){info.Text="Выберите игру и длительность от 1 до 10080 минут.";return;}
            if(!Allowed150(profile!,id)){info.Text="Игра не входит в белый список.";return;}
            string text=presence.Text.Trim();if(Encoding.UTF8.GetByteCount(text)>255||text.Any(char.IsControl)){info.Text="Rich Presence: до 255 байт UTF-8, без управляющих символов.";return;}
            string custom=LibraryRefresh144.CustomText(autoStatus.IsChecked==true,text,hoursStatusText114?.Invoke());bool combined=custom.Length>0;
            if(combined&&!DirectStatus112.ValidText(custom)){info.Text="Текст статуса: до 255 байт UTF-8, без управляющих символов.";return;}
            if(combined&&!CachedGames111(profile!).Any(g=>g.AppId==id)){info.Text="Для совместной активности выберите игру из загруженной библиотеки аккаунта.";return;}
            if(directStatusOp112!=null&&(!combined||directStatus112?.Ready!=true)){info.Text="Дождитесь авторизации статуса или остановите его.";return;}
            if(MessageBox.Show(this,combined?"Будет отправлена одна активность Steam с вашим текстом и выбранным AppID. Steam сам выбирает отображаемое название. Имитация времени ограничена правилами Steam; продолжайте только при разрешении Valve. Начать?":"Сеанс использует встроенный механизм Idle Master. Имитация времени ограничена правилами Steam; продолжайте только при наличии разрешения Valve. Не запускайте другие игры или фармеры одновременно. Начать?","Сеанс Steam",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            var op=new CancellationTokenSource();hoursOperation105=op;start.IsEnabled=false;stopHours.IsEnabled=true;appId.IsEnabled=minutes.IsEnabled=presence.IsEnabled=autoStatus.IsEnabled=false;
            try{
                if(combined){
                    hoursBorrowed114=directStatusOp112!=null&&directStatus112?.Ready==true;
                    var direct=hoursBorrowed114?directStatus112!:new DirectStatus112(profile!);hoursDirect114=direct;hoursApp114=id;
                    if(!hoursBorrowed114)await direct.Connect(url=>{if(ReferenceEquals(hoursOperation105,op))DrawHoursQr(url);},msg=>info.Text=msg,op.Token);
                    op.Token.ThrowIfCancellationRequested();if(steamId!=profile)throw new OperationCanceledException();direct.Publish(custom,id);LocalState.Write(AccountData110.FileFor(profile!,"direct-status112"),custom);
                }else{var session=new IdleSession104(id,profile!,text);hoursSession105=session;info.Text="Ожидание Steamworks…";await session.WaitReady(op.Token);}
                var watch=Stopwatch.StartNew();var target=TimeSpan.FromMinutes(duration);
                while(watch.Elapsed<target){op.Token.ThrowIfCancellationRequested();if(steamId!=profile)throw new OperationCanceledException();if(combined){if(hoursBorrowed114)hoursDirect114!.Check();else hoursDirect114!.Pump();}else hoursSession105!.Check();var remaining=target-watch.Elapsed;info.Text=$"AppID {id} • сеанс {watch.Elapsed:hh\\:mm\\:ss} • осталось {remaining:hh\\:mm\\:ss} (дни: {remaining.Days})"+(combined?(hoursDirect114!.Confirmed?" • текст активности подтверждён Steam":" • текст отправлен, замена названия Steam не подтверждена") : "");await Task.Delay(combined?250:1000,op.Token);}
                if(combined)hoursDirect114!.Check();else hoursSession105!.Check();info.Text="Сеанс завершён. Фактическое игровое время проверьте в Steam.";Log($"Hours: AppID {id}, session completed, requested minutes={duration}");
            }catch(OperationCanceledException){info.Text="Сеанс остановлен.";}catch(Exception ex){info.Text="Сеанс остановлен: "+ex.Message;Log("Hours: "+ex.Message);}
            finally{hoursSession105?.Dispose();hoursSession105=null;if(hoursBorrowed114){if(ReferenceEquals(directStatus112,hoursDirect114))StopDirectStatus112();}else hoursDirect114?.Dispose();hoursDirect114=null;hoursBorrowed114=false;hoursApp114=0;hoursOperation105=null;op.Dispose();DrawHoursQr("");start.IsEnabled=true;stopHours.IsEnabled=false;appId.IsEnabled=minutes.IsEnabled=presence.IsEnabled=autoStatus.IsEnabled=true;}
        };
        panel.Children.Add(new TextBlock{Text="В режиме автостатуса текст при старте (или текст из раздела ниже, если верхнее поле пустое) отправляется автоматически вместе с выбранным AppID. Steam может оставить официальное название игры. При выключенном автостатусе верхнее поле используется для обычного Rich Presence.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4),Foreground=Brush("#9FB1C4")});
        var statusBar=new WrapPanel();panel.Children.Add(statusBar);
        AddDirectStatus112(panel);
        statusBar.Children.Add(Button("Резервный способ: ярлык Steam",Custom111));
        statusBar.Children.Add(Button("Свой заголовок в Steam — инструкция",()=>MessageBox.Show(this,"В Steam выберите Игры → Добавить стороннюю игру. Укажите SteamCardProfitScanner.exe, в свойствах ярлыка задайте любое название и параметры запуска --status-holder. Запускайте этот ярлык непосредственно через Steam; откроется небольшое окно статуса. Закройте его для завершения. Это название стороннего приложения, а не подмена названия официальной игры. Видимость определяется настройками приватности Steam.","Свой заголовок Steam")));
        statusBar.Children.Add(Button("Копировать путь EXE",()=>{Clipboard.SetText(Environment.ProcessPath??"");info.Text="Путь скопирован.";}));
        statusBar.Children.Add(Button("Копировать параметр статуса",()=>Clipboard.SetText("--status-holder")));
        Closing+=(_,_)=>{if(exitRequested){reloadRequested=false;refresh?.Cancel();StopHours105();}};Application.Current.SessionEnding+=(_,_)=>{reloadRequested=false;refresh?.Cancel();StopHours105();};
    }
}
