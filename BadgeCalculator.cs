using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SteamCardProfitScanner;

internal sealed record BadgeCardRow(string Карточка,long? В_инвентаре,decimal Купить,decimal Продажа_чистыми);
internal sealed record BadgeEstimate(BadgeCardRow[] Rows,decimal Full,decimal NetFull,decimal? Missing,decimal? OwnedNet);
internal static class BadgeMath
{
    internal static string? Currency(string? selected,string? confirmed)=>new[]{selected,confirmed}.FirstOrDefault(c=>c!=null&&Currencies.Ids.ContainsKey(c));
    internal static bool UsableCache(CardQuote? q,DateTimeOffset now)=>q!=null&&q.Updated<=now&&now-q.Updated<=TimeSpan.FromHours(24)&&q.Hashes is {Length:>=2}&&q.Prices!=null&&q.Hashes.Length==q.Prices.Length&&q.Prices.All(x=>x>0)&&q.Hashes.All(x=>!string.IsNullOrWhiteSpace(x))&&q.Hashes.Distinct().Count()==q.Hashes.Length&&q.Rate>0&&Currencies.Ids.ContainsKey(q.Currency);
    internal static BadgeEstimate Calculate(CardQuote q,IReadOnlyDictionary<string,long>? owned,long minFee)
    {
        if(q.Hashes==null||q.Hashes.Length<2||q.Hashes.Length!=q.Prices.Length||q.Hashes.Any(string.IsNullOrWhiteSpace)||q.Hashes.Distinct().Count()!=q.Hashes.Length||q.Prices.Any(x=>x<=0)||q.Rate<=0)
            throw new InvalidDataException("Steam не вернул достаточный набор цен обычных карточек.");
        var rows=q.Hashes.Select((h,i)=>new BadgeCardRow(h,owned==null?null:owned.GetValueOrDefault(h),
            Math.Round(q.Prices[i]*q.Rate/100m,2),ProfitCalculator.Net((long)Math.Floor(q.Prices[i]*q.Rate),minFee)/100m)).ToArray();
        return new(rows,rows.Sum(x=>x.Купить),rows.Sum(x=>x.Продажа_чистыми),owned==null?null:rows.Where(x=>x.В_инвентаре==0).Sum(x=>x.Купить),owned==null?null:rows.Where(x=>x.В_инвентаре>0).Sum(x=>x.Продажа_чистыми));
    }
}

public sealed partial class MainWindow
{
    Task Badge09()
    {
        var selected=grid.SelectedItem as Result;
        var p=DetailPanel();
        p.Children.Add(new TextBlock{Text="Выберите игру из результатов или введите её AppID из адреса магазина Steam. Сканирование всего каталога не требуется.",TextWrapping=TextWrapping.Wrap});
        var gameChoice=new ComboBox{DisplayMemberPath="Label",SelectedValuePath="AppId",Margin=new Thickness(0,8,0,4),MinWidth=280,IsTextSearchEnabled=true};
        var id=new TextBox{Text=selected?.AppId.ToString()??"",Width=125};
        var cur=new ComboBox{ItemsSource=Currencies.Ids.Keys.Order().ToArray(),Width=115,SelectedItem=WalletCurrency09()};
        var line=new WrapPanel();AddSetting(line,"AppID игры",id);AddSetting(line,"Валюта расчёта",cur);
        var libraryInfo=Text120("");var searchBox=new TextBox{Margin=new Thickness(0,5,0,0)};
        OwnedGame111[] All()=> (steamId==null?Array.Empty<OwnedGame111>():CachedGames111(steamId)).Concat(results.Select(r=>new OwnedGame111(r.AppId,r.Name))).GroupBy(x=>x.AppId).Select(g=>g.OrderBy(x=>string.IsNullOrWhiteSpace(x.Name)).First()).OrderBy(x=>x.Label,StringComparer.CurrentCultureIgnoreCase).ToArray();
        var games=All();void Filter(){string query=searchBox.Text.Trim();gameChoice.ItemsSource=games.Where(x=>x.Label.Contains(query,StringComparison.CurrentCultureIgnoreCase)).ToArray();libraryInfo.Text=$"Игр: {games.Length} • найдено: {gameChoice.Items.Count}";}
        searchBox.TextChanged+=(_,_)=>Filter();gameChoice.SelectionChanged+=(_,_)=>{if(gameChoice.SelectedItem is OwnedGame111 r){id.Text=r.AppId.ToString();if(cur.SelectedItem==null&&WalletCurrency09() is string confirmed)cur.SelectedItem=confirmed;}};
        Filter();if(selected!=null)gameChoice.SelectedValue=selected.AppId;
        p.Children.Add(Text120("Поиск по библиотеке и результатам сканера"));p.Children.Add(searchBox);p.Children.Add(gameChoice);p.Children.Add(libraryInfo);p.Children.Add(line);p.Children.Add(Text120("Расчёт использует цены карточек на торговой площадке, а не цену игры в магазине. Если валюта кошелька неизвестна, выберите её вручную."));
        CancellationTokenSource? refresh=null;var refreshButton=ButtonAsync155("Загрузить библиотеку Steam",async()=>{if(refresh!=null||steamId==null)return;refresh=new();try{await RefreshGames111(gameChoice,libraryInfo,p,refresh.Token,true,true);games=All();Filter();}catch(OperationCanceledException){}catch(Exception e){libraryInfo.Text=e.Message;}finally{refresh.Dispose();refresh=null;}});p.Children.Add(refreshButton);
        p.Children.Add(Button("Остановить загрузку",()=>refresh?.Cancel()));
        var loadOwn=new CheckBox{Content="Загрузить мой инвентарь Steam для расчёта недостающих карточек",IsEnabled=steamId!=null,IsChecked=steamId!=null&&inventory09==null,Margin=new Thickness(4,8,4,8)};
        p.Children.Add(loadOwn);
        var message=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=Brush("#79B9E7")};p.Children.Add(message);
        var output=DetailPanel();output.Margin=new Thickness(0,8,0,0);
        var w=DetailWindow("Калькулятор значка — выбор игры",new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},900,740);
        bool closed=false;CancellationTokenSource? calculation=null;
        var controls=new WrapPanel();p.Children.Add(controls);
        var calculate=new Button{Content="Рассчитать",Margin=new Thickness(4),Padding=new Thickness(12,7,12,7)};
        var cancel=Button("Остановить расчёт",()=>calculation?.Cancel());cancel.IsEnabled=false;
        controls.Children.Add(calculate);controls.Children.Add(cancel);p.Children.Add(output);
        calculate.Click+=async(_,_)=>{
            if(calculation!=null)return;
            if(refresh!=null){message.Text="Остановите загрузку библиотеки или дождитесь её завершения.";return;}
            if(!int.TryParse(id.Text.Trim(),out int appId)||appId<=0){message.Text="Введите корректный AppID игры.";return;}
            if(cur.SelectedItem is not string currency||!Currencies.Ids.ContainsKey(currency)){message.Text="Выберите валюту расчёта.";return;}
            if(extraBusy||scanning!=null||auth!=null||libraryLoad!=null){message.Text="Дождитесь окончания текущей операции.";return;}
            var profile=steamId;bool fetchOwn=loadOwn.IsChecked==true;var name=games.FirstOrDefault(x=>x.AppId==appId)?.Label??("AppID "+appId);
            using var op=new CancellationTokenSource();calculation=op;extraBusy=true;extraCancel=op;UpdateControls();calculate.IsEnabled=false;cancel.IsEnabled=true;refreshButton.IsEnabled=false;output.Children.Clear();
            try{
                var ct=op.Token;using var parser=new SteamParser{Log=Log};var warnings=new List<string>();
                message.Text="Получение котировок карточек Steam…";
                CardQuote? q;try{q=(await parser.GetQuotes(new[]{appId},currency,ct)).GetValueOrDefault(appId);}
                catch(SteamAccessException e){q=LocalState.Read<CardQuote>($"quotes-v10/{appId}-{currency}.json");if(!BadgeMath.UsableCache(q,DateTimeOffset.UtcNow))throw;warnings.Add("Торговая площадка ограничена; использованы сохранённые цены: "+e.Message);}
                if(q==null)throw new InvalidDataException("Steam не вернул доступные цены обычных карточек для AppID "+appId+".");
                ct.ThrowIfCancellationRequested();
                InventoryCard[]? inventory=null;
                if(profile!=null&&steamId==profile){
                    var snapshot=SteamParser.ReadCards151(profile);
                    inventory=inventory09??snapshot?.Cards;
                    if(fetchOwn){try{message.Text="Загрузка инвентаря…";inventory=await Inventory121(profile,parser,message,ct);ct.ThrowIfCancellationRequested();if(steamId==profile)inventory09=inventory;}
                        catch(OperationCanceledException){throw;}catch(Exception e){warnings.Add("Инвентарь не обновлён: "+e.Message);Log("Badge inventory: "+e.GetType().Name);}}
                    if(inventory!=null&&(!fetchOwn||warnings.Any(x=>x.StartsWith("Инвентарь не обновлён:"))))warnings.Add("Недостающие карточки рассчитаны по ранее загруженному инвентарю; актуальность не подтверждена."+(snapshot!=null?$" Последний полный снимок: {snapshot.At.ToLocalTime():g}.":""));
                    else if(inventory!=null&&fetchOwn&&SteamParser.ReadCards151(profile) is { } used)warnings.Add($"Снимок инвентаря: {used.At.ToLocalTime():g} (кэш до 30 минут).");
                }
                ct.ThrowIfCancellationRequested();if(closed||steamId!=profile)return;
                var own=inventory?.Where(x=>x.AppId==appId).GroupBy(x=>x.Hash).ToDictionary(g=>g.Key,g=>g.Sum(x=>x.Quantity));
                var est=BadgeMath.Calculate(q,own,MinFee());
                output.Children.Add(new TextBlock{Text=$"{name} • {currency} • {est.Rows.Length} типов карточек",FontSize=18,TextWrapping=TextWrapping.Wrap});
                output.Children.Add(Text120($"Котировки: {q.Updated.ToLocalTime():g}"));
                output.Children.Add(new TextBlock{Text=$"Купить полный набор ≈ {est.Full:0.00}\nПродать полный набор (чистыми) ≈ {est.NetFull:0.00}\n"+(est.Missing is decimal missing&&est.OwnedNet is decimal net?$"Докупить ≈ {missing:0.00}\nОтказ от продажи имеющихся ≈ {net:0.00}\nЭкономическая стоимость крафта ≈ {missing+net:0.00}":"Инвентарь не загружен: недостающие карточки неизвестны."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)});
                foreach(var warning in warnings)output.Children.Add(new TextBlock{Text=warning,TextWrapping=TextWrapping.Wrap,Foreground=Brush("#E6B777")});
                output.Children.Add(Text120("Оценка по доступным на рынке обычным карточкам. Полнота набора, уровень значка, награды и возможность продажи каждой карточки не подтверждены. "+(q.Currency!=currency?"Пересчёт валют приблизительный.":"")));
                output.Children.Add(Table09(est.Rows,300));output.Children.Add(Button("Карточки этой игры в Steam",()=>OpenSteamInside(SteamParser.MarketPage(appId))));
                message.Text="Стоимость набора рассчитана.";status.Text=message.Text;
            }catch(OperationCanceledException){if(!closed)message.Text="Расчёт остановлен.";}
            catch(Exception e){if(!closed){message.Text=e.Message;status.Text=e.Message;}Log("Badge: "+e.GetType().Name+": "+e.Message);}
            finally{calculation=null;extraCancel=null;extraBusy=false;UpdateControls();if(!closed){calculate.IsEnabled=true;cancel.IsEnabled=false;refreshButton.IsEnabled=true;}}
        };
        w.Closed+=(_,_)=>{closed=true;refresh?.Cancel();calculation?.Cancel();};
        w.ShowDialog();return Task.CompletedTask;
    }
}
