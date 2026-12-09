using System.Globalization;
namespace SteamCardProfitScanner;
internal static class GameSearch156
{
    internal static bool Matches(OwnedGame111 game,string query)
    {
        var tokens=query.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        var app=game.AppId.ToString(CultureInfo.InvariantCulture);
        // AppID is a separate exact lookup, not a substring match for every name token.
        return (tokens.Length==1&&string.Equals(tokens[0],app,StringComparison.Ordinal))
            ||tokens.All(token=>(game.Name??"").Contains(token,StringComparison.OrdinalIgnoreCase));
    }
    internal static void Tests()
    {
        var game=new OwnedGame111(730,"Counter-Strike 2");
        if(!Matches(game,"strike")||!Matches(game,"COUNTER 2")||!Matches(game,"730")||!Matches(game," ")||Matches(game,"counter 3")||Matches(game,"portal")||Matches(game,"73")||Matches(game,"counter 730")||!Matches(game,"2")||!Matches(game," 730 "))throw new Exception("Game library search");
        if(!Matches(new OwnedGame111(1,"Ведьмак 3"),"ВЕДЬМАК")||!Matches(new OwnedGame111(42,""),"42"))throw new Exception("Game library search: Cyrillic/AppID");
    }
}
