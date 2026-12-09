using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace SteamCardProfitScanner;

internal static class Store220
{
    internal sealed record Watch(int AppId,string Name,decimal? Target);
    internal sealed record Snapshot(int AppId,string Name,string Region,string Currency,decimal? Price,decimal? Original,int[]? Dlc,DateTimeOffset At);
    internal sealed record Change(int AppId,string Game,string Region,DateTimeOffset At,string Event);
    internal sealed record Reminder(DateTime Day,string Title);
    internal sealed record Row(int AppId,string Name,string Currency,decimal? Current,decimal? LocalLow,decimal? Target,DateTimeOffset? Checked,int? DLC);
    internal sealed record Deal(string Shop,decimal USD,decimal? RegularUSD,string DealId);
    internal sealed record Comparison(Deal[] Deals,decimal? HistoricalUSD,DateTimeOffset? HistoricalDate);
    static InvalidDataException Invalid()=>new("Неполный или некорректный ответ; прежние данные сохранены.");
    static string Str(JsonElement e,string k)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    static int? Int(JsonElement e,string k)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Number&&v.TryGetInt32(out var n)?n:null;
    static string Identifier(JsonElement e,string k)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(k,out var v)?(v.ValueKind==JsonValueKind.String?v.GetString()??"":v.ValueKind==JsonValueKind.Number?v.GetRawText():""):"";
    static decimal? Money(string s)=>decimal.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n)&&n>=0?n:null;
    internal static int[] Wishlist(JsonElement root)
    {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("response",out var r)||r.ValueKind!=JsonValueKind.Object||!r.TryGetProperty("items",out var a)||a.ValueKind!=JsonValueKind.Array||a.GetArrayLength()>20000)throw Invalid();
        var ids=new HashSet<int>();foreach(var item in a.EnumerateArray()){var id=Int(item,"appid");if(id is not >0||!ids.Add(id.Value))throw Invalid();}return ids.Order().ToArray();
    }
    internal static Snapshot Parse(JsonElement root,int id,string region,DateTimeOffset now)
    {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty(id.ToString(CultureInfo.InvariantCulture),out var e)||e.ValueKind!=JsonValueKind.Object||!e.TryGetProperty("success",out var ok)||ok.ValueKind!=JsonValueKind.True||!e.TryGetProperty("data",out var d)||d.ValueKind!=JsonValueKind.Object||Int(d,"steam_appid")!=id)throw Invalid();
        var name=Str(d,"name");if(string.IsNullOrWhiteSpace(name))throw Invalid();
        decimal? price=null,original=null;string currency="";
        if(d.TryGetProperty("price_overview",out var p)&&p.ValueKind==JsonValueKind.Object){var c=Str(p,"currency");var f=Int(p,"final");var i=Int(p,"initial");if(c.Length==3&&c.All(x=>x is >= 'A' and <= 'Z')&&f is >=0&&i is >=0&&f<=i){currency=c;price=f.Value/100m;original=i.Value/100m;}}
        int[]? dlc=null;if(d.TryGetProperty("dlc",out var a)&&a.ValueKind==JsonValueKind.Array){var ids=new HashSet<int>();bool valid=true;foreach(var x in a.EnumerateArray()){if(x.ValueKind!=JsonValueKind.Number||!x.TryGetInt32(out var n)||n<=0){valid=false;break;}ids.Add(n);}if(valid)dlc=ids.Order().ToArray();}
        return new(id,name,region,currency,price,original,dlc,now);
    }
    internal static Change[] Changes(Snapshot[] old,Snapshot next,decimal? target)
    {
        var prior=old.Where(x=>x.AppId==next.AppId&&x.Region==next.Region).OrderByDescending(x=>x.At).ToArray();var changes=new List<Change>();
        var p=prior.FirstOrDefault(x=>x.Currency==next.Currency&&x.Price.HasValue);
        if(p?.Price is decimal before&&next.Price is decimal after){if(after<before)changes.Add(new(next.AppId,next.Name,next.Region,next.At,$"Снижение цены: {before} → {after} {next.Currency}"));if(target.HasValue&&before>target.Value&&after<=target.Value)changes.Add(new(next.AppId,next.Name,next.Region,next.At,"Достигнута целевая цена"));}
        var known=prior.FirstOrDefault(x=>x.Dlc!=null)?.Dlc;if(known!=null&&next.Dlc!=null)foreach(var dlc in next.Dlc.Except(known))changes.Add(new(next.AppId,next.Name,next.Region,next.At,$"Новый обнаруженный DLC: AppID {dlc}"));return changes.ToArray();
    }
    internal static Row[] Rows(Watch[] watch,Snapshot[] history,string region)=>watch.Select(w=>{var h=history.Where(x=>x.AppId==w.AppId&&x.Region==region).OrderByDescending(x=>x.At).ToArray();var last=h.FirstOrDefault();var currency=h.FirstOrDefault(x=>x.Price.HasValue)?.Currency??"";var prices=h.Where(x=>x.Currency==currency&&x.Price.HasValue).Select(x=>x.Price!.Value).ToArray();return new Row(w.AppId,last?.Name??w.Name,currency,last?.Price,prices.Length>0?prices.Min():null,w.Target,last?.At,last?.Dlc?.Length);}).ToArray();
    static readonly HttpClient web=new(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(25)};
    static async Task<JsonDocument> Request(string url,CancellationToken ct){var raw=await SteamLimits121.Text(web,url,ct);if(raw.Length>4_000_000)throw Invalid();return JsonDocument.Parse(raw);}
    internal static async Task<int[]> Import(string id,CancellationToken ct){if(!SteamIdentity142.Valid(id))throw Invalid();using var d=await Request("https://api.steampowered.com/IWishlistService/GetWishlist/v1/?steamid="+id,ct);return Wishlist(d.RootElement);}
    internal static async Task<Comparison> Compare(int app,CancellationToken ct)
    {
        if(app<=0)throw Invalid();const string baseUrl="https://www.cheapshark.com/api/1.0/";
        using var found=await CheapSharkRequest(baseUrl+"games?steamAppID="+app.ToString(CultureInfo.InvariantCulture),ct);
        if(found.RootElement.ValueKind!=JsonValueKind.Array)throw Invalid();
        var matches=found.RootElement.EnumerateArray().Where(x=>Identifier(x,"steamAppID")==app.ToString(CultureInfo.InvariantCulture)).Select(x=>Identifier(x,"gameID")).Where(x=>x.Length is >0 and <=12&&x.All(char.IsAsciiDigit)).Distinct().ToArray();
        if(matches.Length!=1)throw new InvalidDataException("CheapShark: точное однозначное совпадение AppID не найдено.");
        using var details=await CheapSharkRequest(baseUrl+"games?id="+matches[0],ct);using var stores=await CheapSharkRequest(baseUrl+"stores",ct);
        return ParseComparison(details.RootElement,stores.RootElement,app);
    }
    static async Task<JsonDocument> CheapSharkRequest(string url,CancellationToken ct)=>JsonDocument.Parse(await StoreCompare221.Fetch(new Uri(url),ct,4_000_000));
    internal static bool ActiveStore(JsonElement s)=>s.ValueKind==JsonValueKind.Object&&s.TryGetProperty("isActive",out var v)&&(v.ValueKind==JsonValueKind.True||Identifier(s,"isActive")=="1");
    internal static Comparison ParseComparison(JsonElement root,JsonElement stores,int app)
    {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("info",out var info)||Identifier(info,"steamAppID")!=app.ToString(CultureInfo.InvariantCulture)||!root.TryGetProperty("deals",out var deals)||deals.ValueKind!=JsonValueKind.Array||stores.ValueKind!=JsonValueKind.Array)throw Invalid();
        var names=new Dictionary<string,string>();foreach(var s in stores.EnumerateArray()){string id=Identifier(s,"storeID"),name=Str(s,"storeName");if(id.Length>0&&name.Length>0&&ActiveStore(s))names[id]=name;}
        var rows=new List<Deal>();foreach(var d in deals.EnumerateArray()){var id=Str(d,"dealID");var p=Money(Identifier(d,"price"));if(names.TryGetValue(Identifier(d,"storeID"),out var name)&&p.HasValue&&id.Length is >0 and <=512)rows.Add(new(name,p.Value,Money(Identifier(d,"retailPrice")),id));}
        decimal? low=null;DateTimeOffset? at=null;if(root.TryGetProperty("cheapestPriceEver",out var h)&&h.ValueKind==JsonValueKind.Object){low=Money(Identifier(h,"price"));if(h.TryGetProperty("date",out var dt)&&dt.ValueKind==JsonValueKind.Number&&dt.TryGetInt64(out var n)&&n is >0 and <=253402300799L)at=DateTimeOffset.FromUnixTimeSeconds(n);}
        return new(rows.OrderBy(x=>x.USD).ToArray(),low,at);
    }
    internal static void Tests()
    {
        using var w=JsonDocument.Parse("{\"response\":{\"items\":[{\"appid\":42}]}}");if(!Wishlist(w.RootElement).SequenceEqual(new[]{42}))throw new Exception("wishlist parse");
        using var bad=JsonDocument.Parse("{\"response\":{}}");bool rejected=false;try{Wishlist(bad.RootElement);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new Exception("wishlist incomplete");
        var now=DateTimeOffset.UtcNow;using var p=JsonDocument.Parse("{\"42\":{\"success\":true,\"data\":{\"steam_appid\":42,\"name\":\"Game\",\"price_overview\":{\"currency\":\"EUR\",\"final\":500,\"initial\":1000},\"dlc\":[99]}}}");var s=Parse(p.RootElement,42,"DE",now);var prior=s with{Price=9,Dlc=new[]{98},At=now.AddDays(-1)};
        if(s.Price!=5||Changes(new[]{prior},s,6).Length!=3||Changes(new[]{prior with{Region="US"}},s,6).Length!=0||Rows(new[]{new Watch(42,"Game",6)},new[]{prior,s},"DE")[0].LocalLow!=5)throw new Exception("store snapshot or region separation");
        using var data=JsonDocument.Parse("{\"info\":{\"steamAppID\":\"42\"},\"deals\":[{\"storeID\":\"1\",\"dealID\":\"abc\",\"price\":\"3.99\",\"retailPrice\":\"10.00\"}],\"cheapestPriceEver\":{\"price\":\"2.00\",\"date\":1700000000}}");using var shops=JsonDocument.Parse("[{\"storeID\":\"1\",\"storeName\":\"Steam\",\"isActive\":1}]");var result=ParseComparison(data.RootElement,shops.RootElement,42);if(result.Deals.Length!=1||result.Deals[0].USD!=3.99m||result.HistoricalUSD!=2m)throw new Exception("CheapShark parse");
    }
}
public sealed partial class SteamParser
{
    internal async Task<Store220.Snapshot> StoreSnapshot220(int id,string cc,CancellationToken ct){using var d=await Get($"https://store.steampowered.com/api/appdetails?appids={id}&cc={cc}&l=english",ct,true);return Store220.Parse(d.RootElement,id,cc,DateTimeOffset.UtcNow);}
}
public sealed partial class MainWindow
{
    void StorePro220()
    {
        string account=Need150(steamId),region=CheckedRegion120();string Key(string name)=>AccountData110.FileFor(account,"store220-"+name);
        var watch=Read120<Store220.Watch>(Key("watch-"+region));var history=Read120<Store220.Snapshot>(Key("history"));var changes=Read120<Store220.Change>(Key("events"));var reminders=Read120<Store220.Reminder>(Key("calendar"));
        var p=DetailPanel();p.Children.Add(Text120($"Steam Store PRO · {region} · {account}. Список и целевые цены отдельны для региона; сравнение магазинов с пересчётом RUB / UAH / KZT / USD. Импорт дополняет локальный список, не изменяя Steam. Мониторинг только в открытом окне."));
        var bar=new WrapPanel();p.Children.Add(bar);var app=new TextBox{Width=90};var name=new TextBox{Width=180};var target=new TextBox{Width=90};var search=new TextBox{Width=160};AddSetting(bar,"AppID",app);AddSetting(bar,"Название",name);AddSetting(bar,"Цель",target);AddSetting(bar,"Поиск",search);
        var info=Text120("");p.Children.Add(info);var table=Table09(Array.Empty<Store220.Row>(),290);p.Children.Add(table);var w=Window150("Steam Store PRO",p,850);var life=new CancellationTokenSource();bool busy=false,closed=false;
        void Draw(){var selected=(table.SelectedItem as Store220.Row)?.AppId;var rows=Store220.Rows(watch,history,region).Where(x=>x.Name.Contains(search.Text,StringComparison.OrdinalIgnoreCase)||x.AppId.ToString().Contains(search.Text)).OrderBy(x=>x.Name).ToArray();table.ItemsSource=rows;if(selected.HasValue)table.SelectedItem=rows.FirstOrDefault(x=>x.AppId==selected);}
        void Save(){LocalState.Write(Key("watch-"+region),watch);Draw();}
        int App()=>int.TryParse(app.Text,out var n)&&n>0?n:throw new UserInput155Exception("Укажите положительный AppID.");
        bool Active()=>!closed&&steamId==account&&!life.IsCancellationRequested;
        async Task Run(Func<CancellationToken,Task> fn){if(busy||!Active())return;busy=true;try{await fn(life.Token);}catch(OperationCanceledException)when(life.IsCancellationRequested){}catch(Exception e){if(!closed)info.Text=e.Message;Log("Store220: "+e.GetType().Name);}finally{busy=false;if(closed)life.Dispose();}}
        table.SelectionChanged+=(_,_)=>{if(table.SelectedItem is Store220.Row row){app.Text=row.AppId.ToString();name.Text=row.Name;target.Text=row.Target?.ToString(CultureInfo.CurrentCulture)??"";}};search.TextChanged+=(_,_)=>Draw();
        bar.Children.Add(Button("Добавить / изменить",()=>{if(busy||!Active())return;var id=App();decimal? t=null;if(!string.IsNullOrWhiteSpace(target.Text)){if(!decimal.TryParse(target.Text,out var n)||n<0)throw new UserInput155Exception("Некорректная целевая цена.");t=n;}watch=watch.Where(x=>x.AppId!=id).Append(new Store220.Watch(id,string.IsNullOrWhiteSpace(name.Text)?$"AppID {id}":name.Text.Trim(),t)).ToArray();Save();}));
        bar.Children.Add(Button("Удалить из наблюдения",()=>{if(busy||!Active())return;if(table.SelectedItem is Store220.Row row){watch=watch.Where(x=>x.AppId!=row.AppId).ToArray();Save();}}));
        bar.Children.Add(ButtonAsync155("Импорт Steam Wishlist",()=>Run(async ct=>{var ids=await Store220.Import(account,ct);if(!Active())return;var known=watch.Select(x=>x.AppId).ToHashSet();watch=watch.Concat(ids.Where(x=>known.Add(x)).Select(x=>new Store220.Watch(x,$"AppID {x}",null))).ToArray();Save();info.Text=$"Получено {ids.Length} AppID. Локальные записи сохранены.";})));
        async Task Refresh(int id,CancellationToken ct){using var parser=new SteamParser{Log=Log};var next=await parser.StoreSnapshot220(id,region,ct);if(!Active())return;var targetPrice=watch.FirstOrDefault(x=>x.AppId==id)?.Target;var events=Store220.Changes(history,next,targetPrice);history=history.Append(next).GroupBy(x=>(x.AppId,x.Region)).SelectMany(g=>g.OrderBy(x=>x.At).TakeLast(500)).ToArray();changes=changes.Concat(events).TakeLast(10000).ToArray();LocalState.Write(Key("history"),history);LocalState.Write(Key("events"),changes);foreach(var change in events)Event110.Write(account,"Store","Информация",$"{change.Game} ({change.Region}): {change.Event}");Draw();info.Text=$"{next.Name}: {(next.Price.HasValue?$"{next.Price} {next.Currency}":"цена недоступна")}. "+string.Join("; ",events.Select(x=>x.Event));if(events.Length>0)System.Media.SystemSounds.Asterisk.Play();}
        bar.Children.Add(ButtonAsync155("Проверить выбранную игру",()=>Run(ct=>Refresh(App(),ct))));
        var auto=new CheckBox{Content="Автопроверка: 1 игра / 30 мин",Margin=new Thickness(5)};bar.Children.Add(auto);var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(30)};int cursor=0;timer.Tick+=async(_,_)=>{if(!busy&&Active()&&watch.Length>0&&!SteamLimits121.IsBlocked("store.steampowered.com")){var id=watch[cursor%watch.Length].AppId;cursor=(cursor+1)%watch.Length;await Run(ct=>Refresh(id,ct));}};auto.Checked+=(_,_)=>timer.Start();auto.Unchecked+=(_,_)=>timer.Stop();
        var tools=new WrapPanel();p.Children.Add(tools);tools.Children.Add(Button("История выбранной",()=>{var id=App();var panel=DetailPanel();panel.Children.Add(Table09(HistoryRows170<Store220.Snapshot>(Key("history"),"store-"+account,x=>(x.At,x.Currency,x.Region+":"+x.AppId.ToString(CultureInfo.InvariantCulture)),item:region+":"+id.ToString(CultureInfo.InvariantCulture)).OrderByDescending(x=>x.At).Select(x=>new{x.At,x.Name,x.Currency,x.Price,x.Original,DLC=x.Dlc?.Length}).ToArray(),450));DetailWindow("История цен Steam",panel,900,580).ShowDialog();}));
        tools.Children.Add(Button("События / DLC",()=>{var panel=DetailPanel();panel.Children.Add(Text120("DLC: наблюдаемое изменение списка, не дата релиза. Неизвестный список не считается пустым."));panel.Children.Add(Table09(changes.OrderByDescending(x=>x.At).ToArray(),450));DetailWindow("События магазина",panel,980,570).ShowDialog();}));

        tools.Children.Add(Button("Персональный календарь",()=>{if(busy||!Active())return;var panel=DetailPanel();panel.Children.Add(Text120("Добавляйте известные даты вручную. Исторические снижения находятся в событиях; не являются будущими распродажами."));var date=new DatePicker{SelectedDate=DateTime.Today};var title=new TextBox{Width=300};var t=Table09(reminders.OrderBy(x=>x.Day).ToArray(),320);var b=new WrapPanel();panel.Children.Add(b);AddSetting(b,"Дата",date);AddSetting(b,"Событие",title);void SaveCalendar(){LocalState.Write(Key("calendar"),reminders);t.ItemsSource=reminders.OrderBy(x=>x.Day).ToArray();}b.Children.Add(Button("Добавить",()=>{if(date.SelectedDate is DateTime day&&!string.IsNullOrWhiteSpace(title.Text)){reminders=reminders.Append(new Store220.Reminder(day.Date,title.Text.Trim())).Distinct().ToArray();SaveCalendar();}}));b.Children.Add(Button("Удалить",()=>{if(t.SelectedItem is Store220.Reminder r){reminders=reminders.Where(x=>x!=r).ToArray();SaveCalendar();}}));panel.Children.Add(t);DetailWindow("Календарь распродаж",panel,900,520).ShowDialog();}));
        tools.Children.Add(Button("Календарь истории скидок",Calendar10));tools.Children.Add(Button("Локальные обновления игр",LocalLibraryWindow160));tools.Children.Add(Button("Открыть wishlist Steam",()=>OpenSteamInside($"https://store.steampowered.com/wishlist/profiles/{account}/",selectedProfile:account)));
        StoreComparePanel222(p,w,account,region,app,name);
        w.Closed+=(_,_)=>{closed=true;timer.Stop();life.Cancel();if(!busy)life.Dispose();};Draw();w.ShowDialog();
    }
}
