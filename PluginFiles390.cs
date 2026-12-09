using System.IO;
using System.Security.Cryptography;
namespace SteamCardProfitScanner;

// Hold read-only handles while running trusted plugin code. Not a sandbox:
// dynamic dependencies and native code can still access the user's resources.
internal sealed class PluginFiles390 : IDisposable
{
    readonly List<FileStream> streams=new();
    internal static PluginFiles390 Open(string path,string hash,PluginCenter260.Dependency[] dependencies)
    {
        var guard=new PluginFiles390();
        try
        {
            var full=Path.GetFullPath(path);
            var root=Path.GetDirectoryName(full)!;
            var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{full,hash}};
            foreach(var row in dependencies)
            {
                if(string.IsNullOrEmpty(row.Sha256))continue;
                var file=Path.GetFullPath(row.Location);
                if(!string.Equals(Path.GetDirectoryName(file),root,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Dependency is outside plugin directory.");
                if(files.TryGetValue(file,out var existing)&&existing!=row.Sha256)
                    throw new InvalidDataException("Conflicting dependency hashes.");
                files[file]=row.Sha256;
            }
            if(files.Count>129)throw new InvalidDataException("Too many plugin files.");
            foreach(var pair in files)
            {
                if((File.GetAttributes(pair.Key)&FileAttributes.ReparsePoint)!=0)
                    throw new InvalidDataException("Plugin file is a reparse point.");
                var stream=new FileStream(pair.Key,FileMode.Open,FileAccess.Read,FileShare.Read);
                guard.streams.Add(stream);
                if(!string.Equals(Convert.ToHexString(SHA256.HashData(stream)),pair.Value,StringComparison.Ordinal))
                    throw new InvalidDataException("Plugin file changed.");
                stream.Position=0;
            }
            return guard;
        }
        catch{guard.Dispose();throw;}
    }
    public void Dispose(){foreach(var s in streams)s.Dispose();streams.Clear();}
    internal static void Tests()
    {
        var folder=Path.Combine(Path.GetTempPath(),"scps-plugin390-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var main=Path.Combine(folder,"main.dll");var dep=Path.Combine(folder,"dep.dll");
            File.WriteAllText(main,"main");File.WriteAllText(dep,"dep");
            string Digest(string p)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)));
            var hash=Digest(main);
            var deps=new[]{new PluginCenter260.Dependency("main.dll","dep","1","1",dep,"local",Digest(dep))};
            using(Open(main,hash,deps)){}
            File.WriteAllText(dep,"changed");
            bool rejected=false;
            try{using var guard=Open(main,hash,deps);}catch(InvalidDataException){rejected=true;}
            if(!rejected)throw new Exception("PluginFiles390 changed dependency");
            // Failure must release all acquired handles.
            File.WriteAllText(main,"updated");
        }
        finally{Directory.Delete(folder,true);}
    }
}
