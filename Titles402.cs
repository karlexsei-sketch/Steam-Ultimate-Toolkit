namespace SteamCardProfitScanner;
internal static class Titles402
{
    static readonly Dictionary<string,(string Ru,string De)> map=new(StringComparer.Ordinal){
        ["Achievement Notifier"]=("Уведомления о достижениях","Erfolgsbenachrichtigungen"),["Steam Server Manager"]=("Менеджер серверов Steam","Steam-Serververwaltung"),["Steam API Explorer"]=("Обозреватель API Steam","Steam-API-Explorer"),["Trade Manager"]=("Управление обменами","Handelsverwaltung"),["Market Pricing PRO"]=("Ценообразование Market PRO","Marktpreise PRO"),["Notifications"]=("Уведомления","Benachrichtigungen"),["Plugin Center"]=("Центр плагинов","Plugin-Zentrale"),["Developer Center"]=("Центр разработчика","Entwicklerzentrum"),["Steam achievements"]=("Достижения Steam","Steam-Erfolge")
    };
    internal static bool Known(string source)=>map.ContainsKey(source);
    internal static string? Translate(string source,string lang)=>map.TryGetValue(source,out var v)?lang=="ru"?v.Ru:lang=="de"?v.De:source:null;
}
