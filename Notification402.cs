using System.IO;
namespace SteamCardProfitScanner;
internal static class Notification402
{
    internal sealed record Plan(bool Visual,string Color,string? Wav);
    internal static Plan Configure(bool visual,string? color,string? sound,Func<string,bool> exists){var selected=color is "Green" or "Gold"?color:"Theme";var wav=!string.IsNullOrWhiteSpace(sound)&&Path.GetExtension(sound).Equals(".wav",StringComparison.OrdinalIgnoreCase)&&exists(sound)?sound:null;return new(visual,selected,wav);}
    internal static string BrushColor(string color)=>color switch{"Green"=>"#21593A","Gold"=>"#70501D",_=>"#253A4F"};
    internal static void Tests(){var a=Configure(false,"Gold","alarm.wav",_=>true);if(a.Visual||a.Wav!="alarm.wav"||BrushColor(a.Color)!="#70501D")throw new Exception("Notification settings");var b=Configure(true,"unknown","x.exe",_=>true);if(!b.Visual||b.Wav!=null||b.Color!="Theme")throw new Exception("Notification mute or invalid color");if(Configure(true,"Green","missing.wav",_=>false).Wav!=null||Configure(false,"Green","",_=>true).Wav!=null)throw new Exception("Notification disabled sound");}
}
