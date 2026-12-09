using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
namespace SteamCardProfitScanner;

internal static class ProfileEdit153
{
    internal static string Url(string id,string section)
    {
        if(!SteamIdentity142.Valid(id))throw new InvalidDataException("Некорректный SteamID.");
        if(section is not ("avatar" or "background" or "miniprofile" or "showcases" or "info"))throw new InvalidDataException("Неизвестный раздел профиля.");
        // /id/ takes a vanity slug, never a numeric SteamID64. The numeric
        // route addresses exactly the selected account even without a vanity URL.
        return $"https://steamcommunity.com/profiles/{id}/edit/{section}";
    }
}
internal record DiscountOffer153(int AppId,string Game,string Currency,decimal Original,decimal Current,int Percent,DateTimeOffset At);
internal record DiscountScan153(DiscountOffer153[] Rows,int Checked,int Unavailable,int Pages,bool Limited);
public sealed partial class SteamParser
{
    internal static DiscountOffer153? ParseDiscount153(JsonElement root,int id,string name,decimal threshold,DateTimeOffset at)
    {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty(id.ToString(CultureInfo.InvariantCulture),out var item)||item.ValueKind!=JsonValueKind.Object||!item.TryGetProperty("success",out var ok)||ok.ValueKind!=JsonValueKind.True||!item.TryGetProperty("data",out var data)||data.ValueKind!=JsonValueKind.Object||!data.TryGetProperty("price_overview",out var price)||price.ValueKind!=JsonValueKind.Object)return null;
        if(!Integer(price,"initial",out var initial)||!Integer(price,"final",out var final)||!Integer(price,"discount_percent",out var percent)||initial<=0||final<0||final>=initial||percent<=0||percent>100||percent<threshold)return null;
        string currency=Text(price,"currency");if(!Regex.IsMatch(currency,"^[A-Z]{3}$"))return null;
        return new(id,name,currency,initial/100m,final/100m,(int)percent,at);
    }
    internal async Task<DiscountScan153> LiveDiscounts153(string cc,decimal limit,Action<string> progress,Action<DiscountOffer153[]> partial,CancellationToken ct)
    {
        if(!Regex.IsMatch(cc,"^[A-Z]{2}$")||limit<0||limit>100)throw new InvalidDataException("Регион или порог скидки неверен.");
        var found=new List<DiscountOffer153>();var seen=new HashSet<int>();int pages=0,checkedCount=0,unavailable=0;bool limited=true;
        // Bounded discovery, official store search and its batch price endpoint.
        for(int start=0;start<250;start+=50){
            ct.ThrowIfCancellationRequested();progress($"Steam: страница {start/50+1}/5, проверено {checkedCount}, найдено {found.Count}…");
            using var doc=await Get($"https://store.steampowered.com/search/results/?query&start={start}&count=50&category1=998&specials=1&cc={cc}&l=english&infinite=1&sort_by=Price_ASC",ct,true,validate:d=>{_=StoreContract404.Parse(d.RootElement,start);});
            var contract=StoreContract404.Parse(doc.RootElement,start);pages++;
            var page=new Dictionary<int,string>();
            foreach(var row in contract.Rows){if(seen.Add(row.AppId))page[row.AppId]=row.Name;}
            if(contract.Rows.Length>0&&page.Count==0)throw new InvalidDataException("Steam повторил страницу каталога.");
            if(page.Count>0){
                using var prices=await Get($"https://store.steampowered.com/api/appdetails?appids={string.Join(",",page.Keys)}&filters=price_overview&cc={cc}&l=english",ct,true);
                foreach(var pair in page){ct.ThrowIfCancellationRequested();checkedCount++;
                    var row=ParseDiscount153(prices.RootElement,pair.Key,pair.Value,0,DateTimeOffset.UtcNow);
                    if(row==null){unavailable++;continue;}if(row.Percent>=limit)found.Add(row);
                }
            }
            partial(found.OrderByDescending(x=>x.Percent).ThenBy(x=>x.Current).ToArray());
            if(start+50>=contract.Total){limited=false;break;}
        }
        return new(found.OrderByDescending(x=>x.Percent).ThenBy(x=>x.Current).ToArray(),checkedCount,unavailable,pages,limited);
    }
}
public sealed partial class MainWindow
{
    void Discount140()
    {
        var p=DetailPanel();p.Children.Add(Text120("Текущие скидки магазина Steam и отдельно — отклонение от накопленной локальной истории. Скидка магазина не означает исторический минимум. Проверяются до пяти страниц (250 позиций поиска), самые дешёвые предложения первыми."));
        var threshold=new TextBox{Text="40",Width=80};var bar=new WrapPanel();AddSetting(bar,"Скидка от %",threshold);p.Children.Add(bar);
        var info=Text120("Подготовка…");p.Children.Add(info);var table=Table09(Array.Empty<DiscountOffer153>(),380);p.Children.Add(table);
        var w=DetailWindow("Аномальные скидки",p,1120,630);CancellationTokenSource? op=null;bool closed=false;string? region=null;
        var refresh=new Button{Content="Найти текущие скидки"};var cancel=Button("Отмена",()=>op?.Cancel());cancel.IsEnabled=false;
        async Task Load(){if(op!=null||closed)return;if(Number(threshold.Text) is not decimal limit||limit<0||limit>100){info.Text="Введите порог скидки от 0 до 100%.";return;}
            try{region=CheckedRegion120();}catch(Exception e){info.Text=e.Message;return;}
            var cts=new CancellationTokenSource();op=cts;refresh.IsEnabled=threshold.IsEnabled=false;cancel.IsEnabled=true;table.ItemsSource=Array.Empty<DiscountOffer153>();int partialCount=0;
            try{using var parser=new SteamParser{Log=Log};var data=await parser.LiveDiscounts153(region,limit,s=>{if(!closed)info.Text=s;},rows=>{partialCount=rows.Length;if(!closed)table.ItemsSource=rows;},cts.Token);if(closed)return;table.ItemsSource=data.Rows;info.Text=$"Регион {region}: найдено {data.Rows.Length}, проверено {data.Checked}, без подтверждённой скидочной цены {data.Unavailable}, страниц {data.Pages}. "+(data.Limited?"Проверена ограниченная выборка, не весь магазин. ":"")+(data.Rows.Length==0?"Попробуйте уменьшить порог или повторить позже.":"");}
            catch(OperationCanceledException){if(!closed)info.Text=$"Поиск отменён. Частичные результаты: {partialCount}.";}
            catch(Exception e){if(!closed)info.Text=$"Steam: {e.Message} Частичные результаты: {partialCount}.";Log("Discount153: "+e.Message);}
            finally{op=null;cts.Dispose();if(!closed){refresh.IsEnabled=threshold.IsEnabled=true;cancel.IsEnabled=false;}}
        }
        refresh.Click+=async(_,_)=>await Load();bar.Children.Add(refresh);bar.Children.Add(cancel);bar.Children.Add(Button("История цен / медиана",HistoricalDiscount153));bar.Children.Add(Button("Магазин",()=>{if(table.SelectedItem is DiscountOffer153 row&&region!=null)OpenSteamInside(SteamParser.StorePage(row.AppId,region));else info.Text="Выберите игру в таблице.";}));
        w.Loaded+=async(_,_)=>await Load();w.Closed+=(_,_)=>{closed=true;op?.Cancel();};w.ShowDialog();
    }
}
