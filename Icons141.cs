using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace SteamCardProfitScanner;

// Original 24x24 outline glyphs. No font, image downloads or external icon library.
internal static class Icons141
{
    static readonly Dictionary<string,string> Paths=new(StringComparer.Ordinal)
    {
        ["scan"]="M 8,3 H 5 Q 3,3 3,5 V 8 M 16,3 H 19 Q 21,3 21,5 V 8 M 3,16 V 19 Q 3,21 5,21 H 8 M 16,21 H 19 Q 21,21 21,19 V 16 M 14.5,10 A 4.5,4.5 0 1 1 5.5,10 A 4.5,4.5 0 1 1 14.5,10 M 13.2,13.2 L 17,17",
        ["tools"]="M 14,6 L 18,2 C 21,3 22,6 20,9 C 19,11 16,12 14,11 L 6,20 Q 4,22 2.5,20 Q 1,18 3,16 L 12,8 C 10,5 12,2 15,2 L 14,6 Z",
        ["farm"]="M 5,3 H 19 L 23,9 H 1 Z M 2,10 L 5,14 H 19 L 22,10 M 2,15 L 5,19 H 19 L 22,15 M 6,22 H 18",
        ["clock"]="M 22,12 A 10,10 0 1 1 2,12 A 10,10 0 1 1 22,12 M 12,6 V 12 L 16,14",
        ["users"]="M 14,7 A 4,4 0 1 1 6,7 A 4,4 0 1 1 14,7 M 2,21 V 18 Q 2,14 6,14 H 14 Q 18,14 18,18 V 21 M 18,4 Q 22,5 20,10 M 19,14 Q 23,15 23,19 V 21",
        ["analytics"]="M 3,21 H 22 M 4,18 V 14 M 9,18 V 10 M 14,18 V 6 M 19,18 V 3 M 3,10 L 9,5 L 13,7 L 20,1",
        ["level"]="M 2,18 L 9,11 L 13,15 L 22,6 M 15,6 H 22 V 13",
        ["workspace"]="M 3,3 H 10 V 14 H 3 Z M 14,3 H 21 V 10 H 14 Z M 3,18 H 10 V 21 H 3 Z M 14,14 H 21 V 21 H 14 Z",
        ["market"]="M 3,3 V 21 H 22 M 7,12 V 4 M 5,7 H 9 V 11 H 5 Z M 14,18 V 6 M 12,9 H 16 V 15 H 12 Z M 21,17 V 2 M 19,5 H 23 V 12 H 19 Z",
        ["duplicates"]="M 9,4 H 18 Q 21,4 21,7 V 16 Q 21,19 18,19 H 9 Q 6,19 6,16 V 7 Q 6,4 9,4 Z M 14,1 H 5 Q 2,1 2,4 V 13",
        ["achievements"]="M 7,3 H 17 V 11 Q 17,15 12,15 Q 7,15 7,11 Z M 7,5 H 3 V 8 Q 3,12 8,12 M 17,5 H 21 V 8 Q 21,12 16,12 M 12,15 V 20 M 7,21 H 17",
        ["free"]="M 3,10 H 21 V 21 H 3 Z M 2,6 H 22 V 10 H 2 Z M 12,6 V 21 M 12,6 C 3,6 5,0 9,2 Q 11,3 12,6 M 12,6 C 21,6 19,0 15,2 Q 13,3 12,6",
        ["rarity"]="M 2,8 L 7,3 H 17 L 22,8 L 12,22 Z M 2,8 H 22 M 7,3 L 9,8 L 12,22 L 15,8 L 17,3",
        ["security"]="M 12,2 L 21,6 V 11 Q 21,18 12,22 Q 3,18 3,11 V 6 Z M 8,12 L 11,15 L 16,9",
        ["plugins"]="M 3,3 H 10 V 6 A 3,3 0 1 0 16,6 V 3 H 21 V 10 H 18 A 3,3 0 1 0 18,16 H 21 V 21 H 14 V 18 A 3,3 0 1 0 8,18 V 21 H 3 V 14 H 6 A 3,3 0 1 0 6,8 H 3 Z",
        ["diagnostics"]="M 5,2 H 19 Q 22,2 22,5 V 19 Q 22,22 19,22 H 5 Q 2,22 2,19 V 5 Q 2,2 5,2 Z M 4,14 H 8 L 11,7 L 14,17 L 17,11 H 20",
        ["discount"]="M 2,3 H 12 L 22,13 L 13,22 L 2,11 Z M 7,7 H 7.2 M 10,15 L 16,9 M 10,10 H 10.2 M 16,15 H 16.2",
        ["mini"]="M 4,3 H 20 Q 22,3 22,5 V 19 Q 22,21 20,21 H 4 Q 2,21 2,19 V 5 Q 2,3 4,3 Z M 13,13 H 20 V 19 H 13 Z M 4,7 H 20",
        ["designer"]="M 12,2 C 6,2 2,6 2,12 C 2,18 7,22 12,22 C 15,22 15,19 14,17 C 13,15 15,14 17,14 C 21,14 22,11 22,9 C 22,5 17,2 12,2 Z M 7,8 H 7.1 M 12,5 H 12.1 M 17,8 H 17.1 M 6,14 H 6.1",
        ["sync"]="M 20,8 A 8.5,8.5 0 0 0 5,6 L 2,9 M 2,3 V 9 H 8 M 4,16 A 8.5,8.5 0 0 0 19,18 L 22,15 M 22,21 V 15 H 16",
        ["cloud"]="M 6,18 H 18 Q 23,18 23,13 Q 23,8 18,8 Q 16,2 10,4 Q 5,5 5,10 Q 1,10 1,14 Q 1,18 6,18 Z",
        ["server"]="M 3,3 H 21 V 10 H 3 Z M 3,14 H 21 V 21 H 3 Z M 6,6 H 7 M 6,17 H 7 M 11,6 H 18 M 11,17 H 18",
        ["wallet"]="M 3,5 H 19 Q 21,5 21,7 V 20 H 3 Q 1,20 1,18 V 7 Q 1,5 3,5 Z M 14,11 H 22 V 16 H 14 Z M 17,13.5 H 18",
        ["bell"]="M 5,17 V 10 Q 5,3 12,3 Q 19,3 19,10 V 17 L 22,19 H 2 Z M 9,21 Q 12,24 15,21",
        ["settings"]="M 9,2 H 15 L 16,6 L 20,7 L 22,12 L 19,15 L 19,19 L 14,22 L 12,19 L 8,22 L 4,19 L 5,15 L 2,12 L 4,7 L 8,6 Z M 16,12 A 4,4 0 1 1 8,12 A 4,4 0 1 1 16,12"
    };
    internal static FrameworkElement Create(string key,double size=20)
    {
        var path=new Path{Data=Geometry.Parse(Paths.TryGetValue(key,out var data)?data:Paths["workspace"]),Stroke=Theme110.Get("#79B9E7"),StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,IsHitTestVisible=false};
        var canvas=new Canvas{Width=24,Height=24,IsHitTestVisible=false};canvas.Children.Add(path);
        return new Viewbox{Width=size,Height=size,Stretch=Stretch.Uniform,Child=canvas,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center};
    }
    internal static void Validate(){foreach(var value in Paths.Values)Geometry.Parse(value);}
}
