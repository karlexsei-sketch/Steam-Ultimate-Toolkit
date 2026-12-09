using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace SteamCardProfitScanner;

public static class SteamLibrary
{
    public const string BrowserExportUrl="https://store.steampowered.com/dynamicstore/userdata/?l=english";
    public static async Task<HashSet<int>> LoadPublic(string steamId,CancellationToken ct)
    {
        if(!Regex.IsMatch(steamId,"^[0-9]{17}$"))throw new InvalidDataException("Некорректный SteamID.");
        using var http=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(25)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SteamCardProfitScanner/"+Stability130.Version154);
        string raw=await LibraryHttp145.Text(http,Library111.GameUrl(steamId),ct);
        return ParsePublicXml(raw,steamId);
    }
    public static HashSet<int> ParsePublicXml(string raw,string steamId)
    {
        XDocument doc;
        try{using var reader=XmlReader.Create(new StringReader(raw),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=32_000_000});doc=XDocument.Load(reader);}
        catch(XmlException){throw new InvalidDataException("Steam не вернул XML библиотеки. Возможно, список игр закрыт или метод изменился. Используйте импорт из Steam.");}
        var root=doc.Root;
        if(root?.Name.LocalName!="gamesList"||root.Element("steamID64")?.Value.Trim()!=steamId||root.Element("error")!=null||root.Element("games") is not XElement games)
            throw new InvalidDataException("Steam не подтвердил доступ к библиотеке этого аккаунта. Используйте импорт из Steam.");
        var ids=new HashSet<int>();
        foreach(var game in games.Elements("game"))
        {
            if(!int.TryParse(game.Element("appID")?.Value,out int id)||id<=0)throw new InvalidDataException("Некорректный AppID в библиотеке Steam.");
            ids.Add(id);
        }
        // An empty public XML feed can also mean that game details are hidden.
        if(ids.Count==0)throw new InvalidDataException("Steam вернул пустой список; невозможно отличить пустую библиотеку от закрытой. Используйте импорт из Steam.");
        return ids;
    }
    public static HashSet<int> ParseStoreExport(string raw)=>ParseStoreExport(raw,false);
    // Only the verified browser path may opt in to an authenticated empty library.
    internal static HashSet<int> ParseStoreExport(string raw,bool verifiedIdentity)
    {
        using var doc=JsonDocument.Parse(raw);var root=doc.RootElement;
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("rgOwnedApps",out var apps)||apps.ValueKind!=JsonValueKind.Array)
            throw new InvalidDataException("Файл не содержит rgOwnedApps. Сохраните JSON по ссылке магазина Steam.");
        var ids=new HashSet<int>();
        foreach(var app in apps.EnumerateArray())
        {
            if(!int.TryParse(app.ToString(),out int id)||id<=0)throw new InvalidDataException("Некорректный AppID в экспорте Steam.");
            ids.Add(id);
        }
        if(ids.Count==0&&!verifiedIdentity)throw new InvalidDataException("Steam вернул пустой список. Проверьте, что в браузере выполнен вход в нужный аккаунт.");
        return ids;
    }
}
