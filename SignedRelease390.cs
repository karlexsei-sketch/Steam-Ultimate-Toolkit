using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace SteamCardProfitScanner;

internal static class SignedRelease390
{
    static (Version Version,int Rc) Parse(string text)
    {
        var m=Regex.Match(text,@"\A(\d{1,9})\.(\d{1,9})\.(\d{1,9})(?:-RC([1-9]\d{0,8}))?\z",RegexOptions.CultureInvariant);
        if(!m.Success)throw new InvalidDataException("Неизвестный формат версии релиза.");
        return (new Version(int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value),int.Parse(m.Groups[3].Value)),m.Groups[4].Success?int.Parse(m.Groups[4].Value):int.MaxValue);
    }
    internal static bool Newer(string candidate,string current)
    {
        var a=Parse(candidate);var b=Parse(current);
        int order=a.Version.CompareTo(b.Version);
        return order>0||(order==0&&a.Rc>b.Rc);
    }
    // Only modern published distributions; a signed source archive is not an installable update.
    internal static string Inspect(string zip,string expectedHash,string current)
    {
        using var file=File.OpenRead(zip);
        if(!Convert.ToHexString(SHA256.HashData(file)).Equals(expectedHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Архив изменился после проверки подписи.");
        file.Position=0;
        using var archive=new ZipArchive(file,ZipArchiveMode.Read);
        if(archive.Entries.Count>10000||archive.Entries.Sum(x=>x.Length)>500_000_000)throw new InvalidDataException("Слишком большой архив.");
        var files=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        var directories=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in archive.Entries){
            var raw=entry.FullName;
            bool directory=raw.EndsWith('/');
            var name=directory?raw[..^1]:raw;
            if(!SafePath(name)||(entry.ExternalAttributes>>16&0xF000)==0xA000)
                throw new InvalidDataException("Небезопасный путь в архиве.");
            if(directory){if(!directories.Add(name)||files.ContainsKey(name)||entry.Length!=0)throw new InvalidDataException("Конфликт каталога в архиве.");}
            else if(!files.TryAdd(name,entry)||directories.Contains(name))throw new InvalidDataException("Повторный путь в архиве.");
        }
        foreach(var name in files.Keys.Concat(directories)){
            int slash=name.IndexOf('/');
            while(slash>=0){if(files.ContainsKey(name[..slash]))throw new InvalidDataException("Конфликт файла и каталога.");slash=name.IndexOf('/',slash+1);}
        }
        if(!files.TryGetValue("release-manifest.json",out var match)||match.FullName!="release-manifest.json"||match.Length>8_000_000)
            throw new InvalidDataException("Нет однозначного манифеста опубликованного релиза.");
        using var stream=match.Open();
        using var reader=new StreamReader(stream,System.Text.Encoding.UTF8,true);
        using var doc=JsonDocument.Parse(reader.ReadToEnd());
        var manifest=doc.RootElement;
        if(manifest.GetProperty("schema").GetInt32()!=1)throw new InvalidDataException("Неизвестная схема манифеста.");
        var release=manifest.GetProperty("release").GetString()??"";
        if(!Newer(release,current))throw new InvalidDataException("Версия обновления не новее запущенной.");
        var payload=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in manifest.GetProperty("files").EnumerateArray()){
            var name=row.GetProperty("path").GetString()??"";
            var hash=row.GetProperty("sha256").GetString()??"";
            long length=row.GetProperty("length").GetInt64();
            if(!SafePath(name)||!payload.Add(name)||hash.Length!=64||!hash.All(Uri.IsHexDigit)||length<0||
               !files.TryGetValue("app/"+name,out var entry)||entry.FullName!="app/"+name||entry.Length!=length)
                throw new InvalidDataException("Состав архива не соответствует манифесту.");
            using var content=entry.Open();
            if(!Convert.ToHexString(SHA256.HashData(content)).Equals(hash,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Контрольная сумма файла не совпадает.");
        }
        if(!payload.Contains("SteamCardProfitScanner.exe")||!files.ContainsKey("app/SteamCardProfitScanner.exe")||
            files.Keys.Count(x=>x.StartsWith("app/",StringComparison.OrdinalIgnoreCase))!=payload.Count)
            throw new InvalidDataException("В архиве отсутствует EXE или обнаружены незаявленные файлы.");
        return release;
    }
    // The verified ZIP is the authority. Check the complete extracted app tree before any execution.
    internal static void VerifyExtractedApp(string zip,string app,string expectedHash)
    {
        using var file=File.OpenRead(zip);
        if(!Convert.ToHexString(SHA256.HashData(file)).Equals(expectedHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Подписанный ZIP изменён.");
        file.Position=0;using var archive=new ZipArchive(file,ZipArchiveMode.Read);
        var expected=new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in archive.Entries){if(!entry.FullName.StartsWith("app/",StringComparison.Ordinal)||entry.FullName.EndsWith('/'))continue;var rel=entry.FullName[4..];if(!SafePath(rel)||!expected.TryAdd(rel,entry))throw new InvalidDataException("Небезопасный состав приложения.");}
        if(!expected.ContainsKey("SteamCardProfitScanner.exe"))throw new InvalidDataException("Нет EXE обновления.");
        var root=Path.GetFullPath(app);var dirs=new Stack<string>();dirs.Push(root);var actual=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while(dirs.Count!=0){var dir=dirs.Pop();if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Ссылка в обновлении.");
            foreach(var path in Directory.EnumerateFileSystemEntries(dir)){
                var attr=File.GetAttributes(path);if((attr&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Ссылка в обновлении.");
                if((attr&FileAttributes.Directory)!=0){dirs.Push(path);continue;}
                var rel=Path.GetRelativePath(root,path).Replace('\\','/');
                if(!actual.Add(rel)||!expected.TryGetValue(rel,out var entry)||entry.FullName!="app/"+rel)throw new InvalidDataException("Незаявленный файл обновления.");
                using var onDisk=File.OpenRead(path);using var source=entry.Open();
                if(onDisk.Length!=entry.Length||!CryptographicOperations.FixedTimeEquals(SHA256.HashData(onDisk),SHA256.HashData(source)))throw new InvalidDataException("Файл обновления повреждён.");
            }
        }
        if(actual.Count!=expected.Count)throw new InvalidDataException("Неполный состав обновления.");
    }
    internal static bool AutomaticProfileCompatible(string zip,string expectedHash)
    {
        using var file=File.OpenRead(zip);if(!Convert.ToHexString(SHA256.HashData(file)).Equals(expectedHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Подписанный ZIP изменён.");
        file.Position=0;using var archive=new ZipArchive(file,ZipArchiveMode.Read);var entry=archive.GetEntry("release-manifest.json")??throw new InvalidDataException("Нет манифеста.");
        if(entry.Length>8_000_000)throw new InvalidDataException("Слишком большой манифест.");
        using var input=entry.Open();using var reader=new StreamReader(input,System.Text.Encoding.UTF8,true);using var doc=JsonDocument.Parse(reader.ReadToEnd());
        return doc.RootElement.TryGetProperty("profileSchema",out var schema)&&schema.ValueKind==JsonValueKind.Number&&schema.TryGetInt32(out int v)&&v==1;
    }
    internal static bool SafePath(string path)
    {
        if(path.Length==0||path.Length>240||path.Contains('\\'))return false;
        foreach(var part in path.Split('/')){
            if(part.Length==0||part.EndsWith('.')||part.EndsWith(' ')||part.Any(c=>c<32||"<>:\"|?*".Contains(c)))return false;
            var stem=part.Split('.')[0].TrimEnd(' ');
            if(Regex.IsMatch(stem,@"\A(?:CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³]|CONIN\$|CONOUT\$)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))return false;
        }
        return true;
    }
    internal static string Current()=>typeof(SignedRelease390).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]??throw new InvalidDataException("Версия приложения неизвестна.");
    internal static void Tests()
    {
        if(!Newer("3.9.0-RC10","3.9.0-RC2")||!Newer("3.9.0","3.9.0-RC10")||Newer("3.9.0-RC11","3.9.0")||Newer("3.9.0-RC2","3.9.0-RC2")||!Newer("4.0.0-RC1","3.9.0"))throw new Exception("Release order");
        var path=Path.Combine(Path.GetTempPath(),"scps-signed390-"+Guid.NewGuid().ToString("N")+".zip");
        try {
            using(var z=ZipFile.Open(path,ZipArchiveMode.Create)){
                using(var w=new StreamWriter(z.CreateEntry("release-manifest.json").Open(),new System.Text.UTF8Encoding(true)))w.Write(JsonSerializer.Serialize(new{schema=1,profileSchema=1,release="4.0.0-RC1",files=new[]{new{path="SteamCardProfitScanner.exe",length=7,sha256=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("fixture")))}}}));
                using(var w=new StreamWriter(z.CreateEntry("app/SteamCardProfitScanner.exe").Open()))w.Write("fixture");
            }
            string sha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
            if(Inspect(path,sha,"3.9.0-RC2")!="4.0.0-RC1")throw new Exception("Release inspection");
            if(!AutomaticProfileCompatible(path,sha))throw new Exception("Profile schema");
            var extracted=Path.Combine(Path.GetTempPath(),"scps-extract404-"+Guid.NewGuid().ToString("N"));
            try{ReleaseBackup.ExtractVerified(path,sha,extracted);var app=Path.Combine(extracted,"app");VerifyExtractedApp(path,app,sha);File.WriteAllText(Path.Combine(app,"SteamCardProfitScanner.exe"),"changed");bool rejected=false;try{VerifyExtractedApp(path,app,sha);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Altered extracted executable accepted");}finally{if(Directory.Exists(extracted))Directory.Delete(extracted,true);}

            void Reject(Action a){try{a();}catch(InvalidDataException){return;}throw new Exception("Expected rejection");}
            Reject(()=>Inspect(path,sha,"4.0.0"));
            Reject(()=>Inspect(path,new string('0',64),"3.9.0-RC2"));
            foreach(var bad in new[]{"../file","app/CON.txt","app/file.","app/file ","app/x:y","app//file","/file","app/\\file"})if(SafePath(bad))throw new Exception("Unsafe path accepted");
            using(var z=ZipFile.Open(path,ZipArchiveMode.Update)){using var w=new StreamWriter(z.CreateEntry("app/extra.dll").Open());w.Write("unexpected");}
            sha=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
            Reject(()=>Inspect(path,sha,"3.9.0-RC2"));
        }finally{File.Delete(path);}
    }
}
