using System.Windows;
using System.Windows.Media;
namespace SteamCardProfitScanner;
internal record Appearance110(string Mode,string Accent);
internal record Palette115(string Name,string Background,string Panel,string Alternate,string Input,string Header,string Border,string Divider,string Text,string Secondary,string Muted,string Accent,string Success,string Error,string Warning);
internal static class Theme110
{
    internal static readonly Palette115[] Palettes={
        new("Тёмная","#101B28","#172635","#1C2D3E","#203448","#253A4F","#30465B","#293C50","#E4EDF6","#C9DAEB","#9FB1C4","#387BB2","#91CF78","#EAA2A0","#E6B777"),
        new("Графит","#111216","#1A1C22","#20232B","#252831","#292D37","#3A3F4C","#30343E","#F3F4F6","#D9DDE6","#A6ADBD","#8194C4","#79D7A6","#FF9B9B","#F2C276"),
        new("Полночь","#090F24","#121B34","#17213D","#1C2948","#223052","#344665","#273656","#EDF1FF","#D5DEF7","#A1AFD0","#668AF7","#70D8B0","#FF9CA9","#F6C979"),
        new("Аврора","#0D1B19","#132824","#19322D","#1D3B34","#23443C","#34564E","#2A4840","#E8F5F0","#C6E6DA","#9CBFB2","#38BCA0","#8DDEA8","#F7A8A2","#EBD18B"),
        new("Лаванда","#171326","#211B34","#28203D","#30264A","#382D54","#50436E","#42365F","#F4EEFF","#E3D7F8","#BBAACE","#A78BFA","#8BDBA9","#FF9DAF","#F4CB84"),
        new("Светлая","#F2F5FA","#FFFFFF","#F5F7FB","#ECF1F7","#E4EBF5","#BCC9DA","#DCE4EF","#17283D","#334B63","#536B84","#397DC4","#236D49","#A82D42","#81551C")
    };
    internal static readonly string[] Modes=Palettes.Select(p=>p.Name).ToArray();
    internal static readonly string[] Accents={"Авто","#387BB2","#8058B8","#38865F","#B56B36","#668AF7","#38BCA0","#A78BFA","#D15B8C","#8194C4"};
    static readonly Dictionary<string,SolidColorBrush> brushes=new(StringComparer.OrdinalIgnoreCase);
    internal static Appearance110 Current{get;private set;}=new("Лаванда","Авто");
    internal static Appearance110 Normalize(Appearance110 a)=>new(Modes.Contains(a.Mode)?a.Mode:"Тёмная",Accents.Contains(a.Accent)?a.Accent:"Авто");
    static Color Parse(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    static double Linear(byte c){double n=c/255.0;return n<=0.04045?n/12.92:Math.Pow((n+0.055)/1.055,2.4);}
    static double Lum(Color c)=>0.2126*Linear(c.R)+0.7152*Linear(c.G)+0.0722*Linear(c.B);
    internal static double Contrast(Color a,Color b)=>(Math.Max(Lum(a),Lum(b))+0.05)/(Math.Min(Lum(a),Lum(b))+0.05);
    static Color Mix(Color a,Color b,double amount)=>Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*amount),(byte)Math.Round(a.G+(b.G-a.G)*amount),(byte)Math.Round(a.B+(b.B-a.B)*amount));
    static Color Accessible(Color color,Color against,Color toward,double ratio=4.5){for(int i=0;i<=20;i++){var c=Mix(color,toward,i/20.0);if(Contrast(c,against)>=ratio)return c;}return toward;}
    internal static Color Resolve(string hex,Appearance110 appearance)
    {
        var a=Normalize(appearance);var p=Palettes.First(x=>x.Name==a.Mode);var accent=Parse(a.Accent=="Авто"?p.Accent:a.Accent);var text=Parse(p.Text);var panel=Parse(p.Panel);var light=a.Mode=="Светлая";var toward=light?Colors.Black:Colors.White;
        var link=Accessible(accent,panel,toward);var fill=Accessible(accent,text,light?Colors.White:Colors.Black);
        return hex.ToUpperInvariant() switch{
            "#101B28"=>Parse(p.Background),"#172635"=>panel,"#1C2D3E"=>Parse(p.Alternate),"#203448"=>Parse(p.Input),"#253A4F"=>Parse(p.Header),"#30465B"=>Parse(p.Border),"#293C50"=>Parse(p.Divider),"#24394C"=>Parse(p.Input),
            "#47657E"=>Mix(Parse(p.Border),text,.24),"#E4EDF6"=>text,"#C9DAEB"=>Parse(p.Secondary),"#9FB1C4"=>Parse(p.Muted),"#8194A6"=>Parse(p.Muted),"#387BB2"=>fill,"#79B9E7"=>link,"#67ADE1"=>link,
            "#91CF78"=>Parse(p.Success),"#EAA2A0"=>Parse(p.Error),"#E6B777" or "#F4B477"=>Parse(p.Warning),
            "#355B7A"=>Mix(panel,accent,.24),"#294459"=>Mix(panel,accent,.13),"#2C4C68"=>Mix(panel,accent,.18),_=>Parse(hex)
        };
    }
    internal static SolidColorBrush Get(string hex){if(!brushes.TryGetValue(hex,out var b)||b.IsFrozen){b=new SolidColorBrush(Resolve(hex,Current));brushes[hex]=b;}return b;}
    internal static void Apply(Appearance110 a){Current=Normalize(a);foreach(var kv in brushes)if(!kv.Value.IsFrozen)kv.Value.Color=Resolve(kv.Key,Current);if(Application.Current is not null){var r=Application.Current.Resources;foreach(var hex in ResourceColors)r["Palette"+hex[1..]]=new SolidColorBrush(Resolve(hex,Current));r[SystemColors.HighlightBrushKey]=Get("#355B7A");r[SystemColors.HighlightTextBrushKey]=Get("#E4EDF6");r[SystemColors.InactiveSelectionHighlightBrushKey]=Get("#294459");r[SystemColors.InactiveSelectionHighlightTextBrushKey]=Get("#E4EDF6");r[SystemColors.ControlBrushKey]=Get("#203448");r[SystemColors.ControlTextBrushKey]=Get("#E4EDF6");r[SystemColors.WindowBrushKey]=Get("#172635");r[SystemColors.WindowTextBrushKey]=Get("#E4EDF6");}}
    internal static readonly string[] ResourceColors={"#101B28","#172635","#E4EDF6","#9FB1C4","#30465B","#203448","#387BB2","#79B9E7","#1C2D3E","#293C50","#253A4F","#C9DAEB","#355B7A","#67ADE1","#24394C","#2C4C68","#8194A6","#294459","#47657E","#91CF78","#EAA2A0","#E6B777"};
}
