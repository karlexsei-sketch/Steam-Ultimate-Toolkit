using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Xml.Linq;
namespace SteamCardProfitScanner;
// Windows Sandbox (optional Windows feature); no fallback to execution on the host.
internal static class PluginSandbox401
{
    const string GuestInput=@"C:\SCPSInput",GuestOutput=@"C:\SCPSOutput";
    static XElement Map(string host,string guest,bool readOnly)=>new("MappedFolder",new XElement("HostFolder",host),new XElement("SandboxFolder",guest),new XElement("ReadOnly",readOnly?"true":"false"));
    internal static XElement Config(string input,string output,string? command=null)=>new("Configuration",new XElement("VGpu","Disable"),new XElement("Networking","Disable"),new XElement("ClipboardRedirection","Disable"),new XElement("AudioInput","Disable"),new XElement("VideoInput","Disable"),new XElement("PrinterRedirection","Disable"),new XElement("ProtectedClient","Enable"),new XElement("MappedFolders",Map(input,GuestInput,true),Map(output,GuestOutput,false)),new XElement("LogonCommand",new XElement("Command",command??@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe -NoProfile -NonInteractive -Command ""& { Start-Process -FilePath 'C:\SCPSInput\app\SteamCardProfitScanner.exe' -ArgumentList '--plugin-worker','C:\SCPSInput\request.json','C:\SCPSOutput\reply.tmp' -Wait; if (Test-Path 'C:\SCPSOutput\reply.tmp' -PathType Leaf) { Move-Item -LiteralPath 'C:\SCPSOutput\reply.tmp' -Destination 'C:\SCPSOutput\reply.json' }; shutdown.exe /s /t 0 }""")));
    internal static async Task<string> Start(string path,string hash,PluginContext121 context,CancellationToken ct)
    {
        var launcher=Path.Combine(Environment.SystemDirectory,"WindowsSandbox.exe");if(!File.Exists(launcher))throw new InvalidOperationException("Песочница Windows недоступна. Для изолированного запуска включите Windows Sandbox. Запуск на основной системе отменён.");
        var appSource=AppContext.BaseDirectory;var exeName="SteamCardProfitScanner.exe";
        if(!File.Exists(Path.Combine(appSource,exeName))||!File.Exists(Path.Combine(appSource,"coreclr.dll")))throw new InvalidOperationException("Для песочницы нужна автономная установленная сборка приложения.");
        var root=Path.Combine(Path.GetTempPath(),"SCPS-sandbox401-"+Guid.NewGuid().ToString("N"));var input=Path.Combine(root,"input");var output=Path.Combine(root,"output");var plugins=Path.Combine(input,"plugin");var app=Path.Combine(input,"app");Directory.CreateDirectory(plugins);Directory.CreateDirectory(app);Directory.CreateDirectory(output);
        bool started=false;try{
            var deps=PluginCenter260.CaptureForRun(new Extension121(path,".dll",hash));using(var held=PluginFiles390.Open(path,hash,deps)){
                foreach(var file in new[]{path}.Concat(deps.Where(d=>!string.IsNullOrEmpty(d.Sha256)).Select(d=>d.Location)).Distinct(StringComparer.OrdinalIgnoreCase)){ct.ThrowIfCancellationRequested();File.Copy(file,Path.Combine(plugins,Path.GetFileName(file)));}
            }
            // Only the application/runtime binaries and its two runtime manifests, never the Steam profile or user data.
            foreach(var file in Directory.EnumerateFiles(appSource,"*",SearchOption.TopDirectoryOnly)){ct.ThrowIfCancellationRequested();var name=Path.GetFileName(file);if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;if(name.Equals(exeName,StringComparison.OrdinalIgnoreCase)||name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)||name is "SteamCardProfitScanner.deps.json" or "SteamCardProfitScanner.runtimeconfig.json")File.Copy(file,Path.Combine(app,name));}
            var guestDeps=deps.Select(d=>string.IsNullOrEmpty(d.Sha256)?d:d with{Location=GuestInput+@"\plugin\"+Path.GetFileName(d.Location)}).ToArray();
            File.WriteAllText(Path.Combine(input,"request.json"),JsonSerializer.Serialize(new{Path=GuestInput+@"\plugin\"+Path.GetFileName(path),Hash=hash,Context=context,Dependencies=guestDeps}));
            var config=Path.Combine(root,"run.wsb");Config(input,output).Save(config);var psi=new ProcessStartInfo(launcher){UseShellExecute=false};psi.ArgumentList.Add(config);ct.ThrowIfCancellationRequested();using var proc=Process.Start(psi)??throw new IOException("Песочница не запущена.");started=true;
            var reply=Path.Combine(output,"reply.json");while(!File.Exists(reply)){ct.ThrowIfCancellationRequested();await Task.Delay(500,ct);}
            if((File.GetAttributes(reply)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Недопустимый ответ песочницы.");using var stream=new FileStream(reply,FileMode.Open,FileAccess.Read,FileShare.Read);if(stream.Length>1_000_000)throw new InvalidDataException("Ответ песочницы превышает лимит.");using var doc=await JsonDocument.ParseAsync(stream,cancellationToken:ct);var r=doc.RootElement;var text=r.GetProperty("Text").GetString()??"";if(text.Length>64000)throw new InvalidDataException("Ответ превышает лимит.");if(!r.GetProperty("Success").GetBoolean())throw new IOException(text);return text;
        }finally{
            // A cancelled sandbox may outlive its launcher. Do not delete a still-mounted directory;
            // it is an isolated staging directory and contains no credentials. Close the sandbox on cancellation.
            if(!started)try{Directory.Delete(root,true);}catch{}
        }
    }
    // Only local interpreter distributions, no user environment or home directory are mapped.
    static string? Runtime(string name)
    {
        foreach(var raw in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator,StringSplitOptions.RemoveEmptyEntries)){
            try{var folder=raw.Trim('"');if(!Path.IsPathFullyQualified(folder)||folder.StartsWith(@"\\",StringComparison.Ordinal)||folder.Contains("WindowsApps",StringComparison.OrdinalIgnoreCase))continue;var candidate=Path.Combine(folder,name);if(File.Exists(candidate)&&(File.GetAttributes(candidate)&FileAttributes.ReparsePoint)==0)return candidate;}catch(IOException){}catch(ArgumentException){}
        }return null;
    }
    internal static async Task<string> StartScript(string path,string hash,CancellationToken ct)
    {
        var ext=Path.GetExtension(path).ToLowerInvariant();if(ext is not (".ps1" or ".py" or ".js"))throw new InvalidDataException("Неизвестный тип скрипта.");
        var launcher=Path.Combine(Environment.SystemDirectory,"WindowsSandbox.exe");if(!File.Exists(launcher))throw new InvalidOperationException("Windows Sandbox недоступна. Запуск скрипта на основной системе запрещён.");
        var root=Path.Combine(Path.GetTempPath(),"SCPS-sandbox401-"+Guid.NewGuid().ToString("N"));var input=Path.Combine(root,"input");var output=Path.Combine(root,"output");Directory.CreateDirectory(input);Directory.CreateDirectory(output);bool started=false;
        try{
            using(var held=PluginFiles390.Open(path,hash,Array.Empty<PluginCenter260.Dependency>()))File.Copy(path,Path.Combine(input,"script"+ext));
            long stagedBytes=0;int files=0;void Stage(string file,string destination){ct.ThrowIfCancellationRequested();if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка в интерпретаторе отклонена.");stagedBytes+=new FileInfo(file).Length;if(stagedBytes>256L*1024*1024||++files>20000)throw new IOException("Размер интерпретатора превышает лимит песочницы.");Directory.CreateDirectory(Path.GetDirectoryName(destination)!);File.Copy(file,destination);}
            var runtime=Path.Combine(input,"runtime");string exe,args;
            if(ext==".ps1"){exe=@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe";args=@"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File C:\SCPSInput\script.ps1";}
            else if(ext==".js"){var node=Runtime("node.exe")??throw new IOException("Node.js не найден в PATH. Изолированный запуск недоступен.");Stage(node,Path.Combine(runtime,"node.exe"));exe=GuestInput+@"\runtime\node.exe";args=GuestInput+@"\script.js";}
            else{
                var python=Runtime("python.exe")??throw new IOException("Python не найден в PATH. Изолированный запуск недоступен.");var home=Path.GetDirectoryName(python)!;
                if(!Directory.Exists(Path.Combine(home,"Lib"))&&!Directory.EnumerateFiles(home,"python*.zip").Any())throw new IOException("Для песочницы требуется автономная установка Python, не виртуальное окружение.");
                Stage(python,Path.Combine(runtime,"python.exe"));foreach(var file in Directory.EnumerateFiles(home,"*",SearchOption.TopDirectoryOnly).Where(f=>Path.GetFileName(f).StartsWith("python",StringComparison.OrdinalIgnoreCase)&&(Path.GetExtension(f) is ".dll" or ".zip" or "._pth")||Path.GetFileName(f).StartsWith("vcruntime",StringComparison.OrdinalIgnoreCase)&&Path.GetExtension(f)==".dll"))Stage(file,Path.Combine(runtime,Path.GetFileName(file)));
                void Walk(string folder,string dest){if(!Directory.Exists(folder))return;if((File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка в интерпретаторе отклонена.");foreach(var file in Directory.EnumerateFiles(folder))Stage(file,Path.Combine(dest,Path.GetFileName(file)));foreach(var sub in Directory.EnumerateDirectories(folder)){var name=Path.GetFileName(sub);if(name is "site-packages" or "__pycache__" or "test" or "tests")continue;Walk(sub,Path.Combine(dest,name));}}
                Walk(Path.Combine(home,"Lib"),Path.Combine(runtime,"Lib"));Walk(Path.Combine(home,"DLLs"),Path.Combine(runtime,"DLLs"));exe=GuestInput+@"\runtime\python.exe";args=@"-I -B C:\SCPSInput\script.py";
            }
            // All interpolated command fragments are fixed, never supplied by plugin source or path.
            var runner="Set-Location -LiteralPath $env:TEMP; $ErrorActionPreference='Stop'; try { $proc=Start-Process -FilePath '"+exe+"' -ArgumentList '"+args+"' -Wait -PassThru -RedirectStandardOutput 'C:\\Windows\\Temp\\scps-stdout.txt' -RedirectStandardError 'C:\\Windows\\Temp\\scps-stderr.txt'; $t='Exit code: '+$proc.ExitCode; foreach($f in @('C:\\Windows\\Temp\\scps-stdout.txt','C:\\Windows\\Temp\\scps-stderr.txt')) { $reader=[IO.StreamReader]::new($f); try { $buf=New-Object char[] 30000; $n=$reader.ReadBlock($buf,0,$buf.Length); $t+=\"`n\"+(-join $buf[0..([Math]::Max(0,$n-1))]) } finally { $reader.Dispose() } }; $r=@{Success=($proc.ExitCode -eq 0);Text=$t} } catch { $r=@{Success=$false;Text='Script execution failed'} }; $r | ConvertTo-Json -Compress | Set-Content -Encoding UTF8 -LiteralPath 'C:\\SCPSOutput\\reply.tmp'; Move-Item -LiteralPath 'C:\\SCPSOutput\\reply.tmp' -Destination 'C:\\SCPSOutput\\reply.json'; shutdown.exe /s /t 0";
            File.WriteAllText(Path.Combine(input,"run.ps1"),runner,new System.Text.UTF8Encoding(true));var config=Path.Combine(root,"run.wsb");Config(input,output,@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File C:\SCPSInput\run.ps1").Save(config);
            var psi=new ProcessStartInfo(launcher){UseShellExecute=false};psi.ArgumentList.Add(config);ct.ThrowIfCancellationRequested();using var proc=Process.Start(psi)??throw new IOException("Песочница не запущена.");started=true;
            var reply=Path.Combine(output,"reply.json");while(!File.Exists(reply)){ct.ThrowIfCancellationRequested();await Task.Delay(500,ct);}
            if((File.GetAttributes(reply)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Недопустимый ответ песочницы.");using var f=new FileStream(reply,FileMode.Open,FileAccess.Read,FileShare.Read);if(f.Length>1_000_000)throw new InvalidDataException("Ответ превышает лимит.");using var reader=new StreamReader(f);using var doc=JsonDocument.Parse(await reader.ReadToEndAsync(ct));var r=doc.RootElement;var text=r.GetProperty("Text").GetString()??"";if(text.Length>64000)throw new InvalidDataException("Ответ превышает лимит.");if(!r.GetProperty("Success").GetBoolean())throw new IOException(text);return text;
        }finally{if(!started)try{Directory.Delete(root,true);}catch{}}
    }
    internal static void Tests(){var x=Config(@"C:\temp\input",@"C:\temp\output");if(x.Element("Networking")?.Value!="Disable"||x.Element("ClipboardRedirection")?.Value!="Disable"||x.Descendants("MappedFolder").Count()!=2||x.Descendants("ReadOnly").Select(v=>v.Value).SequenceEqual(new[]{"true","false"})==false)throw new Exception("Sandbox config policy");}
}
