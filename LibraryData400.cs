using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
namespace SteamCardProfitScanner;
// Account-specific verified XML playtime; names and hours are imported in one request.
internal static class LibraryData400
{
    internal sealed record Snapshot(DateTimeOffset At,Dictionary<int,decimal?> Hours,int[]? ObservedApps=null);
    static string FileFor(string id)=>AccountData110.FileFor(id,"library-hours400");
    internal static Dictionary<int,decimal?> ParseHours(string raw,string id)
    {
        var owned=SteamLibrary.ParsePublicXml(raw,id);
        using var reader=XmlReader.Create(new StringReader(raw),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=32_000_000});
        var rows=XDocument.Load(reader).Root!.Element("games")!.Elements("game");var result=new Dictionary<int,decimal?>();
        foreach(var row in rows){if(!int.TryParse(row.Element("appID")?.Value,out var app)||!owned.Contains(app))continue;
            var text=row.Element("hoursOnRecord")?.Value.Trim()??"";
            decimal? hours=Regex.IsMatch(text,@"^(?:\d+|\d{1,3}(?:,\d{3})+)(?:\.\d+)?$")&&decimal.TryParse(text,NumberStyles.Number,CultureInfo.InvariantCulture,out var n)&&n>=0?n:null;
            if(!result.TryGetValue(app,out var previous)||previous==null)result[app]=hours;
            else if(hours!=null&&hours!=previous)throw new InvalidDataException("Conflicting playtime values");
        }return result;
    }
    internal static Snapshot? Read(string id)=>SteamIdentity142.Valid(id)?LocalState.Read<Snapshot>(FileFor(id)):null;
    internal static bool Fresh(string id)=>Read(id) is { } s&&s.At<=DateTimeOffset.UtcNow&&DateTimeOffset.UtcNow-s.At<TimeSpan.FromMinutes(30);
    internal static void CaptureHours(string id,string raw)
    {
        try{var hours=ParseHours(raw,id);if(!hours.Any(x=>x.Value.HasValue))return;var previous=Read(id)?.Hours??new();foreach(var pair in hours.Where(x=>x.Value.HasValue))previous[pair.Key]=pair.Value;LocalState.Write(FileFor(id),new Snapshot(DateTimeOffset.UtcNow,previous,hours.Where(x=>x.Value.HasValue).Select(x=>x.Key).ToArray()));LibraryPro180.CaptureHours(id,hours);}
        catch(Exception e){Stability130.Report(e,"LibraryPlaytime400");}
    }
    internal static Dictionary<int,decimal?> Hours(string id)=>Read(id)?.Hours??new();
    internal static OwnedGame111[] MergeTitles(IEnumerable<OwnedGame111> fresh,IReadOnlyDictionary<int,string> prior,IReadOnlyDictionary<int,string> shared)
    {
        // The verified ownership set controls membership; other accounts only supply public titles.
        return LibraryHttp145.ApplyNames(LibraryHttp145.ApplyNames(fresh.GroupBy(x=>x.AppId).Select(g=>g.OrderBy(x=>string.IsNullOrWhiteSpace(x.Name)).First()),prior),shared);
    }
    internal static void Tests(){const string id="76561198000000000";string raw="<gamesList><steamID64>"+id+"</steamID64><games><game><appID>1</appID><hoursOnRecord>1,234.50</hoursOnRecord></game><game><appID>2</appID><hoursOnRecord>0</hoursOnRecord></game><game><appID>3</appID></game></games></gamesList>";var rows=ParseHours(raw,id);if(rows[1]!=1234.50m||rows[2]!=0||rows[3]!=null)throw new Exception("Playtime parsing");bool rejected=false;try{ParseHours(raw,"76561198000000001");}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Cross-account playtime");var titles=MergeTitles(new[]{new OwnedGame111(1,""),new OwnedGame111(1,"Current"),new OwnedGame111(2,""),new OwnedGame111(3,"")},new Dictionary<int,string>{{1,"Old"},{2,"Prior"}},new Dictionary<int,string>{{2,"Shared"},{3,"Shared"},{4,"Other account"}});if(titles.Length!=3||titles.Single(x=>x.AppId==1).Name!="Current"||titles.Single(x=>x.AppId==2).Name!="Prior"||titles.Single(x=>x.AppId==3).Name!="Shared")throw new Exception("Library merge membership and title precedence");}
}
