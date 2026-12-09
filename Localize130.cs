using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace SteamCardProfitScanner;
// Exact UI-label translations only. Do not translate input, model values, Steam text or binding sources.
internal static class Localize130
{
    static readonly Dictionary<string,string[]> labels=new(StringComparer.Ordinal);
    static readonly ConditionalWeakTable<DependencyObject,Dictionary<DependencyProperty,(string Source,string Last)>> applied=new();
    static string language="ru";
    internal static void Install()
    {
        using var stream=typeof(Localize130).Assembly.GetManifestResourceStream("SteamCardProfitScanner.Locales130.tsv");
        if(stream!=null){using var reader=new System.IO.StreamReader(stream);string? line;while((line=reader.ReadLine())!=null){var a=line.Split('\t');if(a.Length==3)labels[a[0]]=a;}}
        language=LocalState.Read<Layout120>("layout-v120.json")?.Language??"ru";
        EventManager.RegisterClassHandler(typeof(Window),FrameworkElement.LoadedEvent,new RoutedEventHandler((s,_)=>{if(s is Window w)Apply(w);}));
    }
    internal static string Text(string source)=>Titles402.Translate(source,language)??(labels.TryGetValue(source,out var a)?a[language=="en"?1:language=="de"?2:0]:source);
    internal static void SetLanguage(string value){language=value is "en" or "de"?value:"ru";if(Application.Current!=null)foreach(Window w in Application.Current.Windows)Apply(w);}
    static void Change(DependencyObject d,DependencyProperty prop)
    {
        if(BindingOperations.IsDataBound(d,prop)||d.GetValue(prop) is not string current)return;
        var saved=applied.GetOrCreateValue(d);var source=saved.TryGetValue(prop,out var previous)&&previous.Last==current?previous.Source:current;
        if(!labels.ContainsKey(source)&&!Titles402.Known(source)&&!(prop==DataGridColumn.HeaderProperty&&Headers402.Known(source)))return;var text=prop==DataGridColumn.HeaderProperty?Headers402.Translate(source,language,Text):Text(source);saved[prop]=(source,text);if(text!=current)d.SetCurrentValue(prop,text);
    }
    internal static void ApplyHeaders(DataGrid grid){foreach(var column in grid.Columns)Change(column,DataGridColumn.HeaderProperty);}
    internal static void Apply(DependencyObject root)
    {
        if(root is Window)Change(root,Window.TitleProperty);
        if(root is Button or CheckBox or RadioButton or Label)Change(root,ContentControl.ContentProperty);
        if(root is TextBlock)Change(root,TextBlock.TextProperty);
        if(root is Expander or GroupBox or TabItem)Change(root,HeaderedContentControl.HeaderProperty);
        if(root is MenuItem)Change(root,MenuItem.HeaderProperty);
        if(root is DataGrid grid)ApplyHeaders(grid);
        // Logical children do not include virtualized table cells or ComboBox item containers.
        if(root is DataGrid or ComboBox or ListBox or TextBox)return;
        foreach(var child in LogicalTreeHelper.GetChildren(root))if(child is DependencyObject node)Apply(node);
    }
}
