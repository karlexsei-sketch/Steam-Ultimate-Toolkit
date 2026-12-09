using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;
namespace SteamCardProfitScanner;

internal static class Achievement315
{
    // Only explicit achievement counters; never infer progress from percentages or random page numbers.
    static readonly string[] Patterns={
        @"\b(?:unlocked|earned)\s+([0-9]+)\s+of\s+([0-9]+)\s+achievements\b",
        @"\b([0-9]+)\s+of\s+([0-9]+)\s*(?:\([0-9.,]+%\))?\s*achievements\s+(?:earned|unlocked)\b",
        @"\b(?:получено|открыто|разблокировано)\s+([0-9]+)\s+из\s+([0-9]+)\s+достижений\b",
        @"\b([0-9]+)\s+из\s+([0-9]+)\s*(?:\([0-9.,]+%\))?\s*достижений\s+(?:получено|открыто|разблокировано)\b"
    };
    internal static (int Earned,int Total) Parse(string text)
    {
        static InvalidDataException Invalid()=>new("Steam не вернул однозначный прогресс достижений.");
        if(text.Length>4_000_000)throw Invalid();
        var found=new HashSet<(int Earned,int Total)>();
        foreach(var pattern in Patterns)foreach(Match m in Regex.Matches(text,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromSeconds(2))){
            if(!int.TryParse(m.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out int earned)||!int.TryParse(m.Groups[2].Value,NumberStyles.None,CultureInfo.InvariantCulture,out int total)||total<=0||earned>total)throw Invalid();
            found.Add((earned,total));
            if(found.Count>1)throw Invalid();
        }
        return found.Count==1?found.Single():throw Invalid();
    }
    internal static void Tests()
    {
        foreach(var text in new[]{"You have unlocked 6 of 29 achievements","6 of 29 (20.7%) achievements earned","Получено 6 из 29 достижений","6 из 29 (20,7%) достижений получено","earned 6\u00a0of\u202f29 achievements","earned 6 of 29 achievements\nunlocked 6 of 29 achievements"})if(Parse(text)!=(6,29))throw new Exception("Progress counter: "+text);
        if(Parse("earned 0 of 29 achievements")!=(0,29))throw new Exception("Zero achievements earned");
        foreach(var text in new[]{"unlocked 6 of 29 achievements\n7 of 29 achievements earned","earned 30 of 29 achievements","earned 0 of 0 achievements","20.7%","earned 2147483648 of 29 achievements","earned 6 of 29 achievements\nopened 5 of 10 achievements\nПолучено 5 из 10 достижений"}){
            bool rejected=false;try{Parse(text);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Ambiguous counter accepted");
        }
    }
}
