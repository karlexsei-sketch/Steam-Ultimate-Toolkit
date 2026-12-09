using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
namespace SteamCardProfitScanner;

public record PurchaseBasketItem(Result Game,DateTimeOffset SavedAt);
internal record PurchaseBasketPreferences(string Country,string Currency,decimal Budget);
internal static class PurchaseBasket
{
    internal static bool Same(Result a,Result b)=>a.AppId==b.AppId&&a.Country==b.Country&&a.Currency==b.Currency;
    internal static PurchaseBasketItem[] Add(IEnumerable<PurchaseBasketItem> current,IEnumerable<Result> games,DateTimeOffset now)
    {
        var rows=current.ToDictionary(x=>(x.Game.AppId,x.Game.Country,x.Game.Currency));
        foreach(var g in games)rows[(g.AppId,g.Country,g.Currency)]=new(g,now);
        return rows.Values.ToArray();
    }
    internal static IEnumerable<PurchaseBasketItem> Filter(IEnumerable<PurchaseBasketItem> rows,string cc,string cur)=>rows.Where(x=>x.Game.Country==cc&&x.Game.Currency==cur);
}

public sealed partial class MainWindow
{
    PurchaseBasketItem[] ReadBasket102()=>ReadRows09<PurchaseBasketItem>("purchase-basket");
    void AddBasket102(Result r)
    {
        try{
            if(ownedApps?.Contains(r.AppId)==true){status.Text="Игра уже есть в библиотеке: "+r.Name;return;}
            var old=ReadBasket102();var exists=old.Any(x=>PurchaseBasket.Same(x.Game,r));
            var next=PurchaseBasket.Add(old,new[]{r},DateTimeOffset.Now);WriteRows09("purchase-basket",next);
            grid.SelectedItem=r;status.Text=(exists?"Корзина обновлена: ":"Добавлено в корзину: ")+r.Name+$" • всего {next.Length}";
        }catch(Exception e){status.Text="Не удалось сохранить корзину: "+e.Message;Log("Basket: "+e.Message);}
    }
    static void BasketColumn102(DataGrid t,string label,string path,double width,string? format=null)
    {
        var b=new Binding(path);if(format!=null)b.StringFormat="{0:"+format+"}";
        t.Columns.Add(new DataGridTextColumn{Header=label,Binding=b,Width=width,IsReadOnly=true});
    }
    void ShowBasket09()
    {
        var p=DetailPanel();var profile=Account09;var prefs=LocalState.Read<PurchaseBasketPreferences>(ProfileFile09("basket-settings"));
        var visible=grid.Items.OfType<Result>().Where(r=>!blocked09.Contains(r.AppId)&&ownedApps?.Contains(r.AppId)!=true).ToArray();
        string cc=country.Text.Trim().ToUpperInvariant();if(!Currencies.Countries.Contains(cc))cc="US";
        string? defaultCurrency=WalletCurrency09();
        var currencies=Currencies.Ids.Keys.Order().ToArray();
        var region=new ComboBox{ItemsSource=Currencies.Countries,SelectedItem=prefs!=null&&Currencies.Countries.Contains(prefs.Country)?prefs.Country:cc,Width=90};
        var cur=new ComboBox{ItemsSource=currencies,SelectedItem=currencies.Contains(defaultCurrency??"")?defaultCurrency:prefs!=null&&currencies.Contains(prefs.Currency)?prefs.Currency:null,Width=120};
        var money=new TextBox{Text=(prefs!=null&&Equals(cur.SelectedItem,prefs.Currency)?prefs.Budget:0m).ToString(CultureInfo.InvariantCulture),Width=120};
        var line=new WrapPanel();AddSetting(line,"Регион",region);AddSetting(line,"Валюта бюджета",cur);AddSetting(line,"Бюджет",money);p.Children.Add(line);
        p.Children.Add(new TextBlock{Text="Профиль: "+profile+". Цены берутся из результатов Steam только в выбранных регионе и валюте. Другие валюты не конвертируются. Если данных нет, выполните сканирование нужного региона.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)});
        string Region()=>region.SelectedItem as string??"";string Currency()=>cur.SelectedItem as string??"";
        var summary=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
        var planStatus=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
        var saved=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,SelectionMode=DataGridSelectionMode.Single,Height=220};
        BasketColumn102(saved,"Игра","Game.Name",260);BasketColumn102(saved,"AppID","Game.AppId",85);BasketColumn102(saved,"Цена","Game.GamePrice",100,"0.00");BasketColumn102(saved,"Прибыль ≈","Game.Profit",100,"0.00");BasketColumn102(saved,"Валюта","Game.Currency",85);BasketColumn102(saved,"Регион","Game.Country",75);BasketColumn102(saved,"Сохранено","SavedAt.LocalDateTime",145,"g");
        var planTable=new DataGrid{AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,SelectionMode=DataGridSelectionMode.Single,Height=220};
        var planGames=Array.Empty<Result>();bool busy=false;int revision=0;bool closed=false;
        void RefreshSaved(){var all=ReadBasket102();var rows=PurchaseBasket.Filter(all,Region(),Currency()).OrderByDescending(x=>x.Game.Profit).ToArray();saved.ItemsSource=rows;summary.Text=$"Сохранено: {rows.Length} (всего в профиле: {all.Length}) • стоимость: {rows.Sum(x=>x.Game.GamePrice):0.00} {Currency()} • ожидаемая прибыль: {rows.Sum(x=>x.Game.Profit):0.00} {Currency()}. Цены — снимки на дату добавления, не текущие котировки.";}
        void AddGames(IEnumerable<Result> games){var add=games.Where(r=>r.Country==Region()&&r.Currency==Currency()&&!blocked09.Contains(r.AppId)&&ownedApps?.Contains(r.AppId)!=true).ToArray();if(add.Length==0){planStatus.Text="Нет подходящих игр для добавления.";return;}WriteRows09("purchase-basket",PurchaseBasket.Add(ReadBasket102(),add,DateTimeOffset.Now));RefreshSaved();planStatus.Text=$"Добавлено или обновлено: {add.Length}. Покупка не выполнялась.";}
        planTable.Columns.Add(new ResultLinkColumn(false,r=>{try{AddGames(new[]{r});}catch(Exception e){planStatus.Text=e.Message;}},true){Header="Игра +",Binding=new Binding(nameof(Result.Name)),SortMemberPath=nameof(Result.Name),Width=285});
        BasketColumn102(planTable,"AppID",nameof(Result.AppId),85);BasketColumn102(planTable,"Цена",nameof(Result.GamePrice),100,"0.00");BasketColumn102(planTable,"Прибыль ≈",nameof(Result.Profit),100,"0.00");BasketColumn102(planTable,"Валюта",nameof(Result.Currency),85);
        void ResetPlan(){revision++;planGames=Array.Empty<Result>();planTable.ItemsSource=planGames;planStatus.Text="Подбор из текущих видимых результатов: "+visible.Count(x=>x.Country==Region()&&x.Currency==Currency())+" игр. Нажмите «Рассчитать корзину».";}
        var savedButtons=new WrapPanel();savedButtons.Children.Add(Button("Открыть магазин",()=>{if(saved.SelectedItem is PurchaseBasketItem e)OpenSteamInside("https://store.steampowered.com/app/"+e.Game.AppId+"/");}));savedButtons.Children.Add(Button("Удалить выбранную",()=>{if(saved.SelectedItem is PurchaseBasketItem e){WriteRows09("purchase-basket",ReadBasket102().Where(x=>!PurchaseBasket.Same(x.Game,e.Game)));RefreshSaved();}}));
        savedButtons.Children.Add(Button("Очистить выбранный регион / валюту",()=>{if(MessageBox.Show("Удалить сохранённые игры только для "+Region()+" / "+Currency()+"?","Корзина",MessageBoxButton.YesNo)==MessageBoxResult.Yes){WriteRows09("purchase-basket",ReadBasket102().Where(x=>x.Game.Country!=Region()||x.Game.Currency!=Currency()));RefreshSaved();}}));
        savedButtons.Children.Add(Button("Корзина Steam / оформить покупку",()=>OpenSteamInside(SteamWebPages.Cart,PurchaseBasket.Filter(ReadBasket102(),Region(),Currency()).Where(x=>ownedApps?.Contains(x.Game.AppId)!=true&&!blocked09.Contains(x.Game.AppId)).Select(x=>x.Game).ToArray())));
        p.Children.Add(new TextBlock{Text="МОЯ КОРЗИНА",FontWeight=FontWeights.SemiBold,Foreground=Brush("#79B9E7")});p.Children.Add(summary);p.Children.Add(savedButtons);p.Children.Add(saved);
        p.Children.Add(new TextBlock{Text="ПОДБОР ПОД БЮДЖЕТ",FontWeight=FontWeights.SemiBold,Foreground=Brush("#79B9E7"),Margin=new Thickness(0,14,0,0)});
        var planButtons=new WrapPanel();var calculate=ButtonAsync155("Рассчитать корзину",async()=>{
            if(busy)return;if(Number(money.Text) is not decimal b||b<0||!Currencies.Ids.ContainsKey(Currency())){planStatus.Text="Введите неотрицательный бюджет и валюту.";return;}
            var candidates=visible.Where(r=>r.Country==Region()&&r.Currency==Currency()).ToArray();if(candidates.Length==0){ResetPlan();planStatus.Text="Нет результатов в "+Region()+" / "+Currency()+". Просканируйте нужный регион.";return;}
            busy=true;int requested=++revision;planGames=Array.Empty<Result>();planTable.ItemsSource=planGames;planStatus.Text="Расчёт корзины…";try{var plan=await Task.Run(()=>BasketOptimizer.Choose(candidates,b));if(closed||requested!=revision)return;planGames=plan.Games;planTable.ItemsSource=planGames;planStatus.Text=$"Игр: {planGames.Length} • Затраты: {planGames.Sum(r=>r.GamePrice):0.00} • Прогноз прибыли: {planGames.Sum(r=>r.Profit):0.00} {Currency()} • {(plan.Optimal?"Оптимум среди отобранных игр":"Приближённый подбор")}";}catch(Exception e){if(!closed&&requested==revision)planStatus.Text=e.Message;}finally{busy=false;}
        });planButtons.Children.Add(calculate);planButtons.Children.Add(Button("Добавить весь подбор",()=>AddGames(planGames)));planButtons.Children.Add(Button("Открыть магазин выбранной игры",()=>{if(planTable.SelectedItem is Result r)OpenSteamInside("https://store.steampowered.com/app/"+r.AppId+"/");}));p.Children.Add(planButtons);p.Children.Add(planStatus);p.Children.Add(planTable);
        var w=DetailWindow("Корзина игр — "+profile,new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},1100,780);
        region.SelectionChanged+=(_,_)=>{RefreshSaved();ResetPlan();};cur.SelectionChanged+=(_,_)=>{money.Text="0";RefreshSaved();ResetPlan();};money.TextChanged+=(_,_)=>ResetPlan();
        w.Closed+=(_,_)=>{closed=true;try{if(Currencies.Ids.ContainsKey(Currency())&&Number(money.Text) is decimal b&&b>=0)LocalState.Write(ProfileFile09("basket-settings"),new PurchaseBasketPreferences(Region(),Currency(),b));}catch(Exception e){Log("Basket settings: "+e.Message);}};
        RefreshSaved();ResetPlan();w.ShowDialog();
    }
}
