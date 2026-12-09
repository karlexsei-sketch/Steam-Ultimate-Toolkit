using System.IO;
using System.Text;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using SteamKit2;
using SteamKit2.Authentication;
using SteamKit2.Internal;
using QRCoder;

namespace SteamCardProfitScanner;

// A separate, explicitly authorized Steam client session. No credentials or tokens on disk.
internal sealed class DirectStatus112 : IDisposable
{
    readonly SteamClient client=new();
    readonly CallbackManager callbacks;
    readonly SteamUser user;
    readonly SteamFriends friends;
    readonly string expectedId;
    bool connected,loggedOn,disconnected,blocked,disposed,sent;
    string? problem;
    string current="";
    public bool Ready=>loggedOn&&!disposed&&!blocked&&!disconnected;
    public bool Confirmed {get;private set;}
    internal static bool ValidText(string value)=>!string.IsNullOrWhiteSpace(value)&&Encoding.UTF8.GetByteCount(value)<=255&&!value.Any(char.IsControl);
    internal static CMsgClientGamesPlayed MakeActivity(string value,int appId=0)
    {
        var body=new CMsgClientGamesPlayed();
        if(appId<0)throw new ArgumentOutOfRangeException(nameof(appId));
        if(value.Length>0&&!ValidText(value))throw new ArgumentException("Статус: от 1 до 255 байт UTF-8, без управляющих символов.");
        // Non-Steam activity identifier used by the client protocol. Never a registered game AppID.
        if(value.Length>0)body.games_played.Add(new CMsgClientGamesPlayed.GamePlayed{game_id=15190414816125648896UL,game_extra_info=value});
        if(appId>0)body.games_played.Add(new CMsgClientGamesPlayed.GamePlayed{game_id=(ulong)appId});
        return body;
    }
    public DirectStatus112(string expectedId)
    {
        this.expectedId=expectedId;
        user=client.GetHandler<SteamUser>()!;friends=client.GetHandler<SteamFriends>()!;
        callbacks=new CallbackManager(client);
        callbacks.Subscribe<SteamClient.ConnectedCallback>(_=>connected=true);
        callbacks.Subscribe<SteamClient.DisconnectedCallback>(_=>{disconnected=true;loggedOn=false;});
        callbacks.Subscribe<SteamUser.LoggedOnCallback>(c=>{
            if(c.Result!=EResult.OK){problem="Steam отклонил вход: "+c.Result;return;}
            if(c.ClientSteamID?.ConvertToUInt64().ToString(CultureInfo.InvariantCulture)!=expectedId){problem="Вы подтвердили другой SteamID. Статус не отправлен.";return;}
            loggedOn=true;
        });
        callbacks.Subscribe<SteamUser.LoggedOffCallback>(c=>{loggedOn=false;problem="Steam завершил сессию: "+c.Result;});
        callbacks.Subscribe<SteamUser.PlayingSessionStateCallback>(c=>{if(c.PlayingBlocked){blocked=true;problem="Steam сообщает об активной игровой сессии. Статус остановлен; другая сессия не прерывается.";}});
        callbacks.Subscribe<SteamFriends.PersonaStateCallback>(c=>{
            if(c.FriendID.ConvertToUInt64().ToString(CultureInfo.InvariantCulture)==expectedId&&sent&&c.GameName==current)Confirmed=true;
        });
    }
    public void Check(){if(disposed)throw new OperationCanceledException();if(problem!=null)throw new InvalidOperationException(problem);if(disconnected)throw new IOException("Подключение к Steam закрыто.");}
    async Task PumpUntil(Task work,CancellationToken ct)
    {
        while(!work.IsCompleted){ct.ThrowIfCancellationRequested();callbacks.RunCallbacks();Check();await Task.Delay(75,ct);}
        await work;ct.ThrowIfCancellationRequested();callbacks.RunCallbacks();Check();
    }
    async Task WaitFor(Func<bool> done,TimeSpan timeout,CancellationToken ct)
    {
        var clock=Stopwatch.StartNew();
        while(!done()){ct.ThrowIfCancellationRequested();callbacks.RunCallbacks();Check();if(clock.Elapsed>=timeout)throw new TimeoutException("Steam не ответил вовремя.");await Task.Delay(75,ct);}
        Check();
    }
    public async Task Connect(Action<string> qr,Action<string> state,CancellationToken ct)
    {
        using var loginLease160=SessionCoordinator160.Enter();
        state("Подключение к Steam…");client.Connect();await WaitFor(()=>connected,TimeSpan.FromSeconds(35),ct);
        using var loginTimeout=CancellationTokenSource.CreateLinkedTokenSource(ct);loginTimeout.CancelAfter(TimeSpan.FromMinutes(4));var token=loginTimeout.Token;
        var begin=client.Authentication.BeginAuthSessionViaQRAsync(new AuthSessionDetails{DeviceFriendlyName="Steam Ultimate Toolkit — статус",IsPersistentSession=false});
        await PumpUntil(begin,token);var session=await begin;
        session.ChallengeURLChanged=()=>{if(!token.IsCancellationRequested&&!disposed)qr(session.ChallengeURL);};qr(session.ChallengeURL);
        state("Отсканируйте QR в мобильном Steam и подтвердите вход. SteamID должен совпадать с профилем сканера.");
        var poll=session.PollingWaitForResultAsync(token);await PumpUntil(poll,token);var result=await poll;
        qr("");state("Проверка SteamID…");
        user.LogOn(new SteamUser.LogOnDetails{Username=result.AccountName,AccessToken=result.RefreshToken});
        await WaitFor(()=>loggedOn,TimeSpan.FromSeconds(35),token);
        // Allow Steam's playing-session-state notification to arrive before publishing.
        var clock=Stopwatch.StartNew();while(clock.Elapsed<TimeSpan.FromSeconds(2)){token.ThrowIfCancellationRequested();callbacks.RunCallbacks();Check();await Task.Delay(75,token);}
        Check();
    }
    public void Publish(string value,int appId=0)
    {
        Check();if(!Ready)throw new InvalidOperationException("Нет авторизованной сессии.");if(!ValidText(value))throw new ArgumentException("Введите корректный текст статуса.");
        var activity=MakeActivity(value,appId);
        var msg=new ClientMsgProtobuf<CMsgClientGamesPlayed>(EMsg.ClientGamesPlayedWithDataBlob);msg.Body.games_played.AddRange(activity.games_played);
        if(!sent)friends.SetPersonaState(EPersonaState.Online);
        current=value;Confirmed=false;client.Send(msg);sent=true;
    }
    public void ClearActivity152(){Check();if(!Ready)return;client.Send(new ClientMsgProtobuf<CMsgClientGamesPlayed>(EMsg.ClientGamesPlayedWithDataBlob));sent=false;Confirmed=false;current="";}
    public void Pump(){callbacks.RunCallbacks();Check();}
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        try{if(loggedOn&&!blocked&&!disconnected&&sent){client.Send(new ClientMsgProtobuf<CMsgClientGamesPlayed>(EMsg.ClientGamesPlayedWithDataBlob));}}catch{}
        try{if(loggedOn&&!disconnected)user.LogOff();}catch{}
        try{client.Disconnect();}catch{}
        loggedOn=false;
    }
}

public sealed partial class MainWindow
{
    DirectStatus112? directStatus112;
    Func<string>? hoursStatusText114;
    CancellationTokenSource? directStatusOp112;
    void StopDirectStatus112(){if(hoursDirect114!=null){hoursOperation105?.Cancel();if(!hoursBorrowed114)hoursDirect114.Dispose();}directStatusOp112?.Cancel();directStatus112?.Dispose();}
    void AddDirectStatus112(StackPanel panel)
    {
        var section=new StackPanel{Margin=new Thickness(4)};panel.Children.Add(section);
        section.Children.Add(new TextBlock{Text="ПОЛЬЗОВАТЕЛЬСКИЙ СТАТУС STEAM",FontWeight=FontWeights.SemiBold,Margin=new Thickness(4)});
        section.Children.Add(new TextBlock{Text="Произвольный текст активности под ником (стороннее приложение, без создания ярлыка). Для прямого сеанса подтвердите вход QR-кодом. При запуске часов с автоматическим статусом используется эта же сессия; не запускайте одновременно фарм или другую игру. Видимость зависит от Steam и приватности.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)});
        var bar=new WrapPanel();section.Children.Add(bar);
        var input=new TextBox{Width=350,MaxLength=255,Margin=new Thickness(4)};AddSetting(bar,"Текст статуса",input);
        var apply=new Button{Content="Показать статус",Margin=new Thickness(4)};bar.Children.Add(apply);
        var stop=new Button{Content="Убрать статус",IsEnabled=false,Margin=new Thickness(4)};bar.Children.Add(stop);
        var state=new TextBlock{Text="Статус не установлен.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};section.Children.Add(state);
        var qrImage=new Image{Width=205,Height=205,HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed,Margin=new Thickness(4)};section.Children.Add(qrImage);
        string? loadedProfile=null;
        void Reload(){if(loadedProfile==steamId)return;loadedProfile=steamId;input.Text=IdleWorker104.IsSteamId(steamId)?LocalState.Read<string>(AccountData110.FileFor(steamId!,"direct-status112"))??"":"";}
        hoursStatusText114=()=>{Reload();return input.Text.Trim();};
        section.Loaded+=(_,_)=>Reload();
        input.GotKeyboardFocus+=(_,_)=>Reload();
        void DrawQr(string value){if(!Dispatcher.CheckAccess()){Dispatcher.InvokeAsync(()=>DrawQr(value));return;}if(directStatusOp112==null||directStatusOp112.IsCancellationRequested||string.IsNullOrEmpty(value)){qrImage.Source=null;qrImage.Visibility=Visibility.Collapsed;return;}using var gen=new QRCodeGenerator();using var data=gen.CreateQrCode(value,QRCodeGenerator.ECCLevel.M);using var qr=new PngByteQRCode(data);using var stream=new MemoryStream(qr.GetGraphic(6));var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();qrImage.Source=bitmap;qrImage.Visibility=Visibility.Visible;}
        stop.Click+=(_,_)=>StopDirectStatus112();
        apply.Click+=async(_,_)=>{
            Reload();var profile=steamId;string value=input.Text.Trim();
            if(!IdleWorker104.IsSteamId(profile)){state.Text="Сначала войдите через Steam в основном окне.";return;}
            if(!DirectStatus112.ValidText(value)){state.Text="Введите текст до 255 байт UTF-8, без управляющих символов.";return;}
            if(directStatusOp112!=null){if(directStatus112?.Ready==true){try{directStatus112.Publish(value,hoursBorrowed114?hoursApp114:0);LocalState.Write(AccountData110.FileFor(profile!,"direct-status112"),value);state.Text="Новый текст отправлен Steam: "+value;}catch(Exception ex){state.Text=ex.Message;StopDirectStatus112();}}return;}
            if(hoursDirect114?.Ready==true&&hoursApp114>0){try{hoursDirect114.Publish(value,hoursApp114);LocalState.Write(AccountData110.FileFor(profile!,"direct-status112"),value);state.Text="Текст обновлён в текущем сеансе часов.";}catch(Exception ex){state.Text=ex.Message;StopHours105();}return;}
            if(hoursOperation105!=null||farm104?.IsRunning==true||customBusy111){state.Text="Сначала остановите игровые сеансы и фарм.";return;}
            if(MessageBox.Show(this,"Будет открыта отдельная сессия Steam и установлен статус «В сети» с вашим текстом активности. Закройте реальные игры. Другие игровые сеансы не будут принудительно отключены. Продолжить?","Пользовательский статус",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return;
            var op=new CancellationTokenSource();directStatusOp112=op;apply.IsEnabled=false;stop.IsEnabled=true;
            try{
                var session=new DirectStatus112(profile!);directStatus112=session;await session.Connect(url=>{if(ReferenceEquals(directStatusOp112,op))DrawQr(url);},s=>state.Text=s,op.Token);
                if(steamId!=profile)throw new OperationCanceledException();session.Publish(value);LocalState.Write(AccountData110.FileFor(profile!,"direct-status112"),value);
                state.Text="Текст отправлен Steam: "+value+". Проверьте отображение в списке друзей.";apply.Content="Обновить текст";apply.IsEnabled=true;
                Event110.Write(profile!,"Пользовательский статус","Информация","Активность отправлена Steam");
                while(!op.IsCancellationRequested&&steamId==profile){session.Pump();if(session.Confirmed&&!state.Text.StartsWith("Steam подтвердил"))state.Text="Steam подтвердил текст активности для текущей сессии. Видимость для друзей зависит от настроек Steam.";await Task.Delay(200,op.Token);}
                state.Text="Статус снят; сессия завершена.";
            }catch(OperationCanceledException){state.Text=op.IsCancellationRequested?"Статус остановлен.":"Авторизация не завершена вовремя.";}
            catch(Exception ex){state.Text="Сессия остановлена: "+ex.Message;Event110.Write(profile!,"Пользовательский статус","Ошибка",ex.Message);}
            finally{directStatus112?.Dispose();directStatus112=null;directStatusOp112=null;op.Dispose();DrawQr("");apply.Content="Показать статус";apply.IsEnabled=true;stop.IsEnabled=false;}
        };
        Closing+=(_,_)=>{if(exitRequested)StopDirectStatus112();};Application.Current.SessionEnding+=(_,_)=>StopDirectStatus112();
    }
}
