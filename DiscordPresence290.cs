using System.Buffers.Binary;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace SteamCardProfitScanner;

// Opt-in local IPC only. No bot token, Steam credentials, account IDs, trades or prices are shared.
internal static class DiscordPresence290
{
    const int MaxFrame=262144;
    internal static bool ValidId(string id)=>id.Length is >=17 and <=20&&id.All(char.IsAsciiDigit)&&id[0]!='0'&&ulong.TryParse(id,out _);
    internal static byte[] Frame(int op,byte[] data){if(data.Length>MaxFrame)throw new InvalidDataException("Discord IPC: frame too large.");var result=new byte[8+data.Length];BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(0,4),op);BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4,4),data.Length);data.CopyTo(result,8);return result;}
    static async Task Send(Stream pipe,int op,byte[] data,CancellationToken ct){await pipe.WriteAsync(Frame(op,data).AsMemory(),ct);await pipe.FlushAsync(ct);}
    static Task Json(Stream pipe,int op,object value,CancellationToken ct)=>Send(pipe,op,JsonSerializer.SerializeToUtf8Bytes(value),ct);
    static async Task<(int Op,byte[] Payload)> Read(Stream pipe,CancellationToken ct){var header=new byte[8];await pipe.ReadExactlyAsync(header.AsMemory(),ct);int op=BinaryPrimitives.ReadInt32LittleEndian(header),len=BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(4));if(len<0||len>MaxFrame)throw new InvalidDataException("Discord IPC: неверный размер кадра.");var data=new byte[len];await pipe.ReadExactlyAsync(data.AsMemory(),ct);return(op,data);}
    static string? Field(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
    static async Task AwaitEvent(Stream pipe,string? nonce,CancellationToken ct){for(int i=0;i<32;i++){var frame=await Read(pipe,ct);if(frame.Op==3){await Send(pipe,4,frame.Payload,ct);continue;}if(frame.Op==2)throw new IOException("Discord завершил IPC-сессию.");if(frame.Op!=1)continue;using var doc=JsonDocument.Parse(frame.Payload);var root=doc.RootElement;var evt=Field(root,"evt");if(evt=="ERROR"&&(nonce==null||Field(root,"nonce")==nonce))throw new IOException("Discord отклонил запрос. Проверьте Application ID и настройки активности.");if(nonce==null&&evt=="READY"||nonce!=null&&Field(root,"nonce")==nonce&&Field(root,"cmd")=="SET_ACTIVITY")return;}throw new IOException("Discord не подтвердил запрос.");}
    static async Task<NamedPipeClientStream> Connect(CancellationToken ct){for(int i=0;i<10;i++){ct.ThrowIfCancellationRequested();var pipe=new NamedPipeClientStream(".","discord-ipc-"+i,PipeDirection.InOut,PipeOptions.Asynchronous);try{await pipe.ConnectAsync(250,ct);return pipe;}catch(TimeoutException){pipe.Dispose();}catch{pipe.Dispose();throw;}}throw new IOException("Локальный клиент Discord не найден. Запустите настольный Discord.");}
    static object Command(object? activity,string nonce)=>new{cmd="SET_ACTIVITY",args=new{pid=Environment.ProcessId,activity},nonce};
    internal static async Task Run(string id,IProgress<string> status,CancellationToken ct)
    {
        if(!ValidId(id))throw new InvalidDataException("Укажите Discord Application ID (не токен).");
        using var pipe=await Connect(ct);bool active=false;
        try{
            using(var init=CancellationTokenSource.CreateLinkedTokenSource(ct)){init.CancelAfter(TimeSpan.FromSeconds(8));await Json(pipe,0,new{v=1,client_id=id},init.Token);await AwaitEvent(pipe,null,init.Token);var nonce=Guid.NewGuid().ToString("N");await Json(pipe,1,Command(new{details="Steam Ultimate Toolkit",state="Мониторинг Steam",type=0},nonce),init.Token);await AwaitEvent(pipe,nonce,init.Token);active=true;}
            status.Report("Discord подтвердил публикацию статуса. Отключите в настройках или завершите приложение.");
            while(!ct.IsCancellationRequested){var frame=await Read(pipe,ct);if(frame.Op==3)await Send(pipe,4,frame.Payload,ct);else if(frame.Op==2)throw new IOException("Discord завершил IPC-сессию.");}
        }finally{if(active&&pipe.IsConnected){try{using var cleanup=new CancellationTokenSource(TimeSpan.FromSeconds(1));await Json(pipe,1,Command(null,Guid.NewGuid().ToString("N")),cleanup.Token);}catch(IOException){}catch(OperationCanceledException){}catch(ObjectDisposedException){}}}
    }
    internal static void Tests(){var frame=Frame(1,new byte[]{1,2,3});if(frame.Length!=11||BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(0,4))!=1||BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(4,4))!=3||frame[10]!=3||!ValidId("123456789012345678")||ValidId("token")||ValidId("00000000000000000"))throw new Exception("Discord IPC framing");}
}

public sealed partial class MainWindow
{
    CancellationTokenSource? discordLife301;
    string discordStatus301="Отключено.";
    string discordId301="";
    bool discordCleanup301;
    async Task StartDiscord301(string id)
    {
        if(discordLife301!=null)return;
        if(!DiscordPresence290.ValidId(id)){discordStatus301="Укажите Discord Application ID (не токен).";return;}
        if(!discordCleanup301){Closed+=(_,_)=>discordLife301?.Cancel();discordCleanup301=true;}
        using var life=new CancellationTokenSource();discordLife301=life;discordId301=id;discordStatus301="Подключение к локальному Discord…";
        try{await DiscordPresence290.Run(id,new Progress<string>(s=>{if(ReferenceEquals(discordLife301,life)&&!life.IsCancellationRequested)discordStatus301=s;}),life.Token);discordStatus301="Отключено.";}
        catch(OperationCanceledException)when(life.IsCancellationRequested){discordStatus301="Отключено.";}
        catch(OperationCanceledException){discordStatus301="Discord не ответил в отведённое время.";}
        catch(Exception e){discordStatus301=e.Message;}
        finally{discordLife301=null;}
    }
    void DiscordWindow290()
    {
        var p=DetailPanel();p.Children.Add(Text120("Опциональный статус через локальный Discord. Требуется Application ID своего приложения; токен или пароль не нужны. Публикуется только название программы и текст «Мониторинг Steam». После включения статус работает и в трее до отключения или выхода; автоматически при следующем запуске не включается."));
        var bar=new WrapPanel();p.Children.Add(bar);var id=new TextBox{Width=240,Text=discordId301};AddSetting(bar,"Discord Application ID",id);var info=Text120(discordStatus301);p.Children.Add(info);var w=DetailWindow("Discord Rich Presence",p,680,340);
        var enable=Button("Включить",()=>{_ = StartDiscord301(id.Text.Trim());});var disable=Button("Отключить",()=>discordLife301?.Cancel());bar.Children.Add(enable);bar.Children.Add(disable);
        void Draw(){info.Text=discordStatus301;enable.IsEnabled=discordLife301==null;disable.IsEnabled=discordLife301!=null;id.IsEnabled=discordLife301==null;}
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};timer.Tick+=(_,_)=>Draw();w.Closed+=(_,_)=>timer.Stop();Draw();timer.Start();w.ShowDialog();
    }
}
