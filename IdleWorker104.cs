// Steam API worker adapted from the Steamworks.NET initialisation pattern of
// Idle Master Extended (jshackles / Jonas Nilson / contributors), GPL-2.0.
// Source: https://github.com/jonas-med-ett-s/idle_master_extended/blob/develop/steam-idle%20Source/steam-idle/Program.cs
// Changes: no WinForms UI; explicit account/license checks, callbacks and clean shutdown.
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Steamworks;

namespace SteamCardProfitScanner;

internal static class IdleWorker104
{
    internal static bool IsSteamId(string? id)=>id is {Length:17} && id.All(c=>c>='0'&&c<='9');
    internal static string EventName(string key)=>"Local\\SCPS-Idle-"+key;
    internal static string StatusPath(string key)=>Path.Combine(Path.GetTempPath(),"SCPS-Idle-"+key+".txt");
    // Avoid initialising Steam for a different user from the selected profile.
    internal static string? ActiveSteamId()
    {
        using var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
        if(key?.GetValue("ActiveUser") is not int value||value==0)return null;
        return (76561197960265728UL+unchecked((uint)value)).ToString(CultureInfo.InvariantCulture);
    }
    internal static int Run(string[] args)
    {
        if((args.Length!=5&&args.Length!=6)||!uint.TryParse(args[1],out var app)||app==0||!IsSteamId(args[2])||!int.TryParse(args[3],out var parentId)||parentId<=0||!Guid.TryParseExact(args[4],"N",out _))return 1;
        string expected=args[2],key=args[4];bool initialized=false,presenceSet=false;
        string customStatus=args.Length==6?args[5]:"";
        if(System.Text.Encoding.UTF8.GetByteCount(customStatus)>255||customStatus.Any(char.IsControl))return 1;
        void Report(string s){try{File.WriteAllText(StatusPath(key),s);}catch{}}
        try
        {
            using var parent=Process.GetProcessById(parentId);
            using var stop=EventWaitHandle.OpenExisting(EventName(key));
            if(parent.HasExited||stop.WaitOne(0))return 0;
            if(!Environment.Is64BitProcess)throw new InvalidOperationException("Для модуля фарма требуется Windows x64 и .NET x64.");
            if(ActiveSteamId()!=expected)throw new InvalidOperationException("Клиент Steam не запущен или в нём выбран другой аккаунт.");
            // Same technique as upstream steam-idle, isolated to this child process.
            Environment.SetEnvironmentVariable("SteamAppId",app.ToString(CultureInfo.InvariantCulture));
            if(!SteamAPI.Init())throw new InvalidOperationException("SteamAPI.Init вернул false. Проверьте клиент Steam, лицензию игры и уровень прав запуска.");
            initialized=true;
            var steamApp=new AppId_t(app);
            if(!SteamUser.BLoggedOn()||SteamUser.GetSteamID().m_SteamID.ToString(CultureInfo.InvariantCulture)!=expected||SteamUtils.GetAppID().m_AppId!=app||!SteamApps.BIsSubscribedApp(steamApp))
                throw new InvalidOperationException("Steam не подтвердил аккаунт, AppID или лицензию игры.");
            if(customStatus.Length>0){presenceSet=SteamFriends.SetRichPresence("status",customStatus);if(!presenceSet)throw new InvalidOperationException("Steam не принял текст Rich Presence.");}
            Report("READY");
            while(!stop.WaitOne(250)&&!parent.HasExited)
            {
                SteamAPI.RunCallbacks();
                if(!SteamUser.BLoggedOn()||SteamUser.GetSteamID().m_SteamID.ToString(CultureInfo.InvariantCulture)!=expected||ActiveSteamId()!=expected)
                    throw new InvalidOperationException("Клиент Steam отключён или аккаунт изменился.");
            }
            return 0;
        }
        catch(Exception e){Report("ERROR: "+e.Message);return 2;}
        finally{if(initialized){if(presenceSet)try{SteamFriends.ClearRichPresence();}catch{}try{SteamAPI.Shutdown();}catch{}}}
    }
}

internal sealed class IdleSession104 : IDisposable
{
    readonly string key=Guid.NewGuid().ToString("N");
    readonly EventWaitHandle stop;
    Process? child;
    bool disposed;
    internal IdleSession104(int appId,string profile,string? customStatus=null)
    {
        if(appId<=0||!IdleWorker104.IsSteamId(profile)||IdleWorker104.ActiveSteamId()!=profile)
            throw new InvalidOperationException("Сначала войдите в тот же аккаунт в обычном клиенте Steam.");
        stop=new EventWaitHandle(false,EventResetMode.ManualReset,IdleWorker104.EventName(key));
        try
        {
            var executable=Environment.ProcessPath??throw new InvalidOperationException("Не найден путь к приложению.");
            var start=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=AppContext.BaseDirectory};
            if(Path.GetFileNameWithoutExtension(executable).Equals("dotnet",StringComparison.OrdinalIgnoreCase))start.ArgumentList.Add(typeof(Program).Assembly.Location);
            foreach(var a in new[]{"--idle-worker",appId.ToString(CultureInfo.InvariantCulture),profile,Environment.ProcessId.ToString(CultureInfo.InvariantCulture),key})start.ArgumentList.Add(a);
            if(!string.IsNullOrWhiteSpace(customStatus))start.ArgumentList.Add(customStatus);
            child=Process.Start(start)??throw new InvalidOperationException("Рабочий процесс не запущен.");
        }
        catch{stop.Dispose();throw;}
    }
    internal string Status(){try{return File.Exists(IdleWorker104.StatusPath(key))?File.ReadAllText(IdleWorker104.StatusPath(key)):"";}catch(IOException){return "";}}
    internal void Check()
    {
        var s=Status();if(s.StartsWith("ERROR:",StringComparison.Ordinal))throw new InvalidOperationException(s);
        if(child==null||child.HasExited)throw new InvalidOperationException("Рабочий процесс Steam завершился (код "+child?.ExitCode+"). "+s);
    }
    internal async Task WaitReady(CancellationToken ct)
    {
        var watch=Stopwatch.StartNew();
        while(watch.Elapsed<TimeSpan.FromSeconds(25))
        {
            ct.ThrowIfCancellationRequested();Check();if(Status()=="READY")return;await Task.Delay(250,ct);
        }
        throw new TimeoutException("Steam API не подтвердил запуск за 25 секунд.");
    }
    public void Dispose()
    {
        if(disposed)return;disposed=true;
        try{stop.Set();if(child!=null&&!child.HasExited&&!child.WaitForExit(4000)){child.Kill();child.WaitForExit(1000);}}catch{}
        finally{child?.Dispose();stop.Dispose();try{File.Delete(IdleWorker104.StatusPath(key));}catch{}}
    }
}
