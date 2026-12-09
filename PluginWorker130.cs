using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
namespace SteamCardProfitScanner;
internal static class PluginWorker130
{
    sealed record Request(string Path,string Hash,PluginContext121 Context,PluginCenter260.Dependency[] Dependencies);
    sealed record Reply(bool Success,string Text);
    static string Hash(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));}
    internal static int Run(string[] args)
    {
        if(args.Length!=3)return 2;
        try{var req=JsonSerializer.Deserialize<Request>(File.ReadAllText(args[1]))??throw new InvalidDataException("Empty request");if(req.Context.ApiVersion!=1||req.Dependencies==null||req.Dependencies.Length>4096)throw new InvalidDataException("Invalid plugin request");
            using var held=PluginFiles390.Open(req.Path,req.Hash,req.Dependencies);
            if(!PluginCenter260.SameFiles(req.Dependencies,PluginCenter260.Inspect(req.Path)))throw new InvalidDataException("Plugin dependencies changed");
            var text=MainWindow.RunDll121(req.Path,req.Context);if(text.Length>64000)text=text[..64000];File.WriteAllText(args[2],JsonSerializer.Serialize(new Reply(true,text)));return 0;
        }catch(Exception e){try{File.WriteAllText(args[2],JsonSerializer.Serialize(new Reply(false,e.GetType().Name+": plugin failed")));}catch{}return 1;}
    }
    internal static async Task<string> Start(string path,string hash,PluginContext121 context,CancellationToken ct)
    {
        var folder=Path.Combine(Path.GetTempPath(),"SCPS-plugin-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        var input=Path.Combine(folder,"input.json");var output=Path.Combine(folder,"output.json");
        try{ct.ThrowIfCancellationRequested();var deps=PluginCenter260.CaptureForRun(new Extension121(path,".dll",hash));File.WriteAllText(input,JsonSerializer.Serialize(new Request(path,hash,context,deps)));var exe=Environment.ProcessPath??throw new IOException("No executable path");var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=folder};
            if(string.Equals(Path.GetFileNameWithoutExtension(exe),"dotnet",StringComparison.OrdinalIgnoreCase))psi.ArgumentList.Add(typeof(Program).Assembly.Location);
            psi.ArgumentList.Add("--plugin-worker");psi.ArgumentList.Add(input);psi.ArgumentList.Add(output);
            using var process=Process.Start(psi)??throw new IOException("Не удалось запустить DLL-процесс.");
            try{await process.WaitForExitAsync(ct);}catch(OperationCanceledException){try{if(!process.HasExited){process.Kill(true);await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));}}catch{}throw;}
            if(!File.Exists(output)||new FileInfo(output).Length>1_000_000)throw new IOException("DLL-процесс не вернул корректный результат (код "+process.ExitCode+").");
            var result=JsonSerializer.Deserialize<Reply>(File.ReadAllText(output))??throw new IOException("Некорректный ответ DLL.");if(!result.Success||process.ExitCode!=0)throw new IOException(result.Text);return result.Text;
        }finally{try{Directory.Delete(folder,true);}catch{}}
    }
}
