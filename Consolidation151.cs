using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace SteamCardProfitScanner;

// One complete public inventory per account. The three existing formats are
// compatibility projections, never separate HTTP loaders.
internal record InventoryEntry151(string Hash,int? CardAppId,string Kind,string Type,string Rarity,long Quantity,bool Marketable,bool Tradable,string Image,string Restriction="");
internal record InventoryUnified151(DateTimeOffset At,InventoryEntry151[] Rows)
{
    [JsonIgnore] public InventoryCard[] Cards=>Rows.Where(x=>x.CardAppId.HasValue).GroupBy(x=>(x.Hash,x.CardAppId,x.Marketable)).Select(g=>new InventoryCard(g.Key.Hash,g.Key.CardAppId!.Value,g.Sum(x=>x.Quantity),g.Key.Marketable)).ToArray();
    [JsonIgnore] public Item140[] Rarity=>Rows.GroupBy(x=>(x.Hash,x.Kind,x.Rarity,x.Marketable)).Select(g=>new Item140(g.Key.Hash,g.Key.Kind,g.Key.Rarity,g.Sum(x=>x.Quantity),g.Key.Marketable)).ToArray();
    [JsonIgnore] public Item150[] Items=>Rows.GroupBy(x=>(x.Hash,x.Type,x.Marketable,x.Tradable,x.Image,x.Rarity)).Select(g=>new Item150(g.Key.Hash,g.Key.Type,g.Sum(x=>x.Quantity),g.Key.Marketable,g.Key.Tradable,g.Key.Image,g.Key.Rarity)).ToArray();
}
public sealed partial class SteamParser
{
    static readonly ConcurrentDictionary<string,SemaphoreSlim> inventoryGates151=new();
    internal static string InventoryFile151(string id,int app=753)=>AccountData110.FileFor(id,app==753?"inventory-unified151":$"inventory-unified210-{app}");
    internal static InventoryUnified151? ReadInventory151(string id,int app=753)=>LocalState.Read<InventoryUnified151>(InventoryFile151(id,app)) is {Rows: not null} s?s:null;
    internal static InventorySnapshot121? ReadCards151(string id)=>ReadInventory151(id) is { } s?new InventorySnapshot121(s.At,s.Cards):LocalState.Read<InventorySnapshot121>(AccountData110.FileFor(id,"inventory-complete121"));
    internal static ItemSnapshot140? ReadRarity151(string id)=>ReadInventory151(id) is { } s?new ItemSnapshot140(s.At,s.Rarity):LocalState.Read<ItemSnapshot140>(AccountData110.FileFor(id,"items-v140"));
    internal static ItemsSnapshot150? ReadItems151(string id)=>ReadInventory151(id) is { } s?new ItemsSnapshot150(s.At,s.Items):LocalState.Read<ItemsSnapshot150>(AccountData110.FileFor(id,"inventory-pro150"));
    internal static InventoryUnified151 ParseInventory151(IEnumerable<JsonElement> pages,DateTimeOffset at,int appId=753)
    {
        var context=Inventory210.Context(appId);var rows=new List<InventoryEntry151>();var assets=new HashSet<string>();var cursors=new HashSet<string>();long? total=null;bool finished=false;
        foreach(var root in pages){
            if(finished)throw new InvalidDataException("Лишняя страница после конца инвентаря.");
            var parsed=ParseInventory(root);
            if(!Integer(root,"total_inventory_count",out var n)||n<0||total.HasValue&&total.Value!=n)throw new InvalidDataException("Инвентарь изменился; снимок не сохранён.");total=n;
            if(root.TryGetProperty("assets",out var aa)&&aa.GetArrayLength()>0){
                var desc=root.GetProperty("descriptions").EnumerateArray().GroupBy(x=>(Text(x,"classid"),Text(x,"instanceid"))).ToDictionary(g=>g.Key,g=>g.Last());
                foreach(var a in aa.EnumerateArray()){
                    var asset=Text(a,"assetid");if(asset.Length==0||!assets.Add(asset)||!Integer(a,"amount",out var count)||count<=0||!desc.TryGetValue((Text(a,"classid"),Text(a,"instanceid")),out var x))throw new InvalidDataException("Неполная страница инвентаря.");
                    if(a.TryGetProperty("appid",out _)&&Text(a,"appid")!=appId.ToString()||a.TryGetProperty("contextid",out _)&&Text(a,"contextid")!=context.ToString()||x.TryGetProperty("appid",out _)&&Text(x,"appid")!=appId.ToString())throw new InvalidDataException("Предмет другого инвентаря.");
                    string kind="Неизвестно",rare="Не указана";bool foil=false,card=false;
                    if(x.TryGetProperty("tags",out var tags))foreach(var t in tags.EnumerateArray()){string cat=Text(t,"category"),v=Text(t,"localized_tag_name"),key=Text(t,"internal_name");if(cat=="item_class"){kind=v.Length>0?v:key;if(key=="item_class_2")card=true;}if(cat is "droprate" or "Rarity" or "rarity")rare=v.Length>0?v:key;if((cat is "Type" or "type")&&kind=="Неизвестно")kind=v.Length>0?v:key;if(cat=="cardborder"&&key=="cardborder_1")foil=true;}
                    if(foil)rare="Foil";
                    string hash=Text(x,"market_hash_name");int? app=null;if(card&&appId==753){var match=Regex.Match(hash,@"^(\d+)-");if(match.Success&&int.TryParse(match.Groups[1].Value,out int cardAppId))app=cardAppId;}bool hasHash=!string.IsNullOrWhiteSpace(hash);if(!hasHash)hash=Text(x,"name");if(string.IsNullOrWhiteSpace(hash))hash="classid "+Text(x,"classid")+"/"+Text(x,"instanceid");
                    bool market=hasHash&&Integer(x,"marketable",out var m)&&m==1,trade=Integer(x,"tradable",out var t2)&&t2==1;string icon=Text(x,"icon_url");if(!Regex.IsMatch(icon,@"\A[a-zA-Z0-9_/-]+\z"))icon="";
                    rows.Add(new(hash,app,kind,Text(x,"type"),rare,count,market,trade,icon,Inventory210.Restriction(x)));
                }
            }
            if(parsed.Next!=null&&!cursors.Add(parsed.Next))throw new InvalidDataException("Повтор страницы инвентаря.");finished=parsed.Next==null;
        }
        if(!finished||total!=assets.Count)throw new InvalidDataException("Неполный инвентарь; снимок не сохранён.");
        return new(at,rows.GroupBy(x=>(x.Hash,x.CardAppId,x.Kind,x.Type,x.Rarity,x.Marketable,x.Tradable,x.Image,x.Restriction)).Select(g=>new InventoryEntry151(g.Key.Hash,g.Key.CardAppId,g.Key.Kind,g.Key.Type,g.Key.Rarity,g.Sum(x=>x.Quantity),g.Key.Marketable,g.Key.Tradable,g.Key.Image,g.Key.Restriction)).ToArray());
    }
    internal static bool UseInventoryCache155(bool forceRefresh,TimeSpan age)=>!forceRefresh&&age>=TimeSpan.Zero&&age<TimeSpan.FromSeconds(60);
    internal async Task<InventoryUnified151> Inventory151(string id,CancellationToken ct,Func<string?,CancellationToken,Task<JsonElement>>? browserPage=null,bool forceRefresh=false,int appId=753)
    {
        var context=Inventory210.Context(appId);if(!IdleWorker104.IsSteamId(id))throw new InvalidDataException("Некорректный SteamID.");var gate=inventoryGates151.GetOrAdd(id+":"+appId,_=>new(1,1));await gate.WaitAsync(ct);
        try{
            var cached=ReadInventory151(id,appId);var age=cached==null?TimeSpan.MaxValue:DateTimeOffset.UtcNow-cached.At;
            if(cached!=null&&UseInventoryCache155(forceRefresh,age)){Log?.Invoke("Inventory: shared complete snapshot "+cached.At.ToLocalTime().ToString("g"));return cached;}
            var pages=new List<JsonElement>();var cursors=new HashSet<string>();string? cursor=null;
            do{JsonElement r;if(browserPage!=null)r=await browserPage(cursor,ct);else{using var d=await Get($"https://steamcommunity.com/inventory/{id}/{appId}/{context}?l=english&count=2000"+(cursor==null?"":"&start_assetid="+cursor),ct,true);r=d.RootElement.Clone();}var p=ParseInventory(r);pages.Add(r);cursor=p.Next;if(cursor!=null&&!cursors.Add(cursor))throw new InvalidDataException("Повтор страницы инвентаря.");}while(cursor!=null);
            var snap=ParseInventory151(pages,DateTimeOffset.UtcNow,appId);ct.ThrowIfCancellationRequested();
            LocalState.Write(InventoryFile151(id,appId),snap);
            return snap;
        }finally{gate.Release();}
    }
    internal static void Tests151(){
        using var d=JsonDocument.Parse("""
        {"success":1,"total_inventory_count":2,"assets":[{"assetid":"1","classid":"1","instanceid":"0","amount":"2"},{"assetid":"2","classid":"2","instanceid":"0","amount":"1"}],"descriptions":[{"classid":"1","instanceid":"0","market_hash_name":"42-card","type":"Trading Card","marketable":1,"tradable":1,"icon_url":"test","tags":[{"category":"item_class","internal_name":"item_class_2"},{"category":"cardborder","internal_name":"cardborder_1"}]},{"classid":"2","instanceid":"0","name":"Background","type":"Profile Background","marketable":0,"tradable":0}]}
        """);var at=DateTimeOffset.UtcNow;var s=ParseInventory151(new[]{d.RootElement},at);if(s.At!=at||s.Cards.Length!=1||s.Cards[0].Quantity!=2||s.Rarity.Length!=2||!s.Rarity.Any(x=>x.Rarity=="Foil")||s.Items.Length!=2||!s.Items.Any(x=>x.Tradable))throw new Exception("Inventory unified projection");
        bool rejected=false;try{ParseInventory151(new[]{d.RootElement,d.RootElement},at);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Inventory duplicate page");
        using var empty=JsonDocument.Parse("{\"success\":1,\"total_inventory_count\":0}");if(ParseInventory151(new[]{empty.RootElement},at).Rows.Length!=0)throw new Exception("Empty inventory");
        var serialized=JsonSerializer.Serialize(s);var restored=JsonSerializer.Deserialize<InventoryUnified151>(serialized);if(restored==null||restored.Rows.Length!=2||restored.Cards[0].Quantity!=2||serialized.Contains("\"Cards\""))throw new Exception("Inventory snapshot roundtrip");
        using var incomplete=JsonDocument.Parse("{\"success\":1,\"total_inventory_count\":1,\"assets\":[],\"descriptions\":[]}");rejected=false;try{ParseInventory151(new[]{incomplete.RootElement},at);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("Incomplete inventory");
    }
}
public sealed partial class MainWindow
{
    // Cards are shortcuts to canonical tool implementations, not new loaders.
    FrameworkElement Hub151(string title,params (string Label,string Icon,Action Run)[] tools){var p=new StackPanel();p.Children.Add(PageTitle141(title));p.Children.Add(Tools151(tools));return Scroll151(p);}
    static ScrollViewer Scroll151(FrameworkElement p)=>new(){Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
    static bool AccountTool155(string label)=>label is "Инвентарь PRO" or "Каталог игр" or "Белый список игр" or "Облачные сохранения" or "Подписки и коллекции" or "Друзья и профили" or "Менеджер подарков" or "Уведомления о достижениях" or "Trade Manager";
    UniformGrid Tools151(params (string Label,string Icon,Action Run)[] tools){var grid=new UniformGrid{Columns=2};foreach(var t in tools){var b=NavButton141(t.Label,t.Icon,SafeAction155(async()=>{if(t.Label!="Остановить игровые сеансы"&&(scanning!=null||auth!=null||extraBusy||libraryLoad!=null)){MessageBox.Show(this,"Дождитесь завершения текущей операции.");return;}if(steamId==null&&AccountTool155(t.Label)){await SignIn();if(steamId==null){status.Text="Для инструмента требуется подтверждённый вход Steam.";return;}}t.Run();}));b.Style=(Style)Application.Current.FindResource("Tile141");b.ClearValue(Control.PaddingProperty);b.ClearValue(FrameworkElement.MarginProperty);var content=new StackPanel();var icon=Icons141.Create(t.Icon,23);icon.HorizontalAlignment=HorizontalAlignment.Left;icon.Margin=new Thickness(0,0,0,6);content.Children.Add(icon);content.Children.Add(new TextBlock{Text=t.Label,TextWrapping=TextWrapping.Wrap,FontSize=14});b.Content=content;grid.Children.Add(b);}return grid;}
}
