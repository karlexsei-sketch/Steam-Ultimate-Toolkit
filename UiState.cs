using System.IO;
using System.Text.Json;
namespace SteamCardProfitScanner;
internal sealed record UiState(string Country,int Limit,long Fee,bool Discounts,bool Profitable,bool Repeat,bool HideOwned);
internal static class LocalState
{
    internal static string Folder => Audit301.PathFor("SteamCardProfitScanner");
    internal static T? Read<T>(string name) { try {if(PublicCache402.Eligible(name)){lock(writeGate)return PublicCache402.Read<T>(Folder,name);}return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(Folder,name)));}catch(FileNotFoundException){return default;}catch(DirectoryNotFoundException){return default;}catch(Exception e){Stability130.Report(e,"LocalStateRead155");System.Diagnostics.Trace.TraceWarning("Local state read: "+e.GetType().Name);return default;} }
    static readonly object writeGate=new();
    internal static void Write<T>(string name,T value) { lock(writeGate){Directory.CreateDirectory(Folder);var path=Path.Combine(Folder,name);Directory.CreateDirectory(Path.GetDirectoryName(path)!);var tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{var payload=JsonSerializer.Serialize(value);File.WriteAllText(tmp,payload);File.Move(tmp,path,true);if(PublicCache402.Eligible(name))PublicCache402.Mirror(Folder,name,payload);}finally{try{File.Delete(tmp);}catch(IOException){}}} }
}
