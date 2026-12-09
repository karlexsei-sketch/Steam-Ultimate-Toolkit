using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Globalization;
namespace SteamCardProfitScanner;

public sealed partial class MainWindow
{
    void ReviewMarketHistory350(string id,Window owner,Action onCommit)
    {
        void Ensure(){if(steamId!=id)throw new InvalidOperationException("Аккаунт изменился. Откройте окно заново.");}
        Ensure();var picker=new Microsoft.Win32.OpenFileDialog{Filter="Снимки и пакеты истории рынка (*.json)|*.json",Multiselect=true};
        if(picker.ShowDialog(owner)!=true)return;Ensure();
        var review=Trading350Rc8.Read(picker.FileNames,id,DateTimeOffset.UtcNow);Ensure();
        var panel=DetailPanel();panel.Children.Add(Text120($"Строк: {review.Rows.Length}; повторов с одинаковым DOM ID и полями: {review.Duplicates}; конфликтов ID: {review.Conflicts}; частичных страниц: {review.PartialPages}. DOM ID не подтверждает ID сделки. Снимки не подтверждают полную историю; сверяйте с оригиналом Steam."));
        var table=Table09(review.Rows,300);panel.Children.Add(table);
        var status=Text120("Выберите строку для просмотра; суммы в журнал не добавляются автоматически.");panel.Children.Add(status);
        var fields=new WrapPanel();panel.Children.Add(fields);
        var external=new TextBox{Width=220};var at=new TextBox{Width=260};var app=new ComboBox{Width=220,ItemsSource=Inventory210.Games,DisplayMemberPath="Name",SelectedIndex=-1};
        var currency=new ComboBox{Width=95,ItemsSource=Currencies.Ids.Keys.Order().ToArray(),SelectedIndex=-1};var kind=new ComboBox{Width=150,ItemsSource=new[]{"Покупка","Продажа (чистыми)"},SelectedIndex=-1};var amount=new TextBox{Width=100};
        AddSetting(fields,"Подтверждённый ID сделки (не DOM)",external);AddSetting(fields,"Дата ISO 8601 (O)",at);AddSetting(fields,"AppID",app);AddSetting(fields,"Валюта",currency);AddSetting(fields,"Тип",kind);AddSetting(fields,"Сумма всего лота",amount);
        panel.Children.Add(Text120("Дата: например 2026-01-01T12:00:00.0000000+00:00. Сумма с точкой, продажа — после комиссии. Не угадывайте ID, время, тип операции или валюту. Без точного ID оставьте строку только в отчёте."));
        var w=DetailWindow("История рынка — сверка и подтверждение",new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},1150,760);
        table.SelectionChanged+=(_,_)=>{external.Clear();at.Clear();app.SelectedIndex=-1;currency.SelectedIndex=-1;kind.SelectedIndex=-1;amount.Clear();if(table.SelectedItem is Trading350Rc8.ReviewRow row){var e=row.Evidence;status.Text=$"Дата: {e.Date} | Предмет: {e.Item} | Игра: {e.Game} | Цена: {e.Price} | Направление: {e.Direction} | {row.State}";}};
        var bar=new WrapPanel();panel.Children.Add(bar);
        bar.Children.Add(Button("Экспорт отчёта JSON",()=>{
            Ensure();var save=new Microsoft.Win32.SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="market-history-review.json"};if(save.ShowDialog(w)!=true)return;Ensure();
            if(picker.FileNames.Any(f=>string.Equals(Path.GetFullPath(f),Path.GetFullPath(save.FileName),StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Нельзя перезаписывать исходный снимок.");
            LedgerSafety312.ExportOutsideProfile(LocalState.Folder,save.FileName,JsonSerializer.SerializeToUtf8Bytes(new{Format="SCPS-MarketReview-1",SteamId=id,Review=review}));
        }));
        var staged=new List<LedgerEntry>();var stagedTable=Table09(Array.Empty<LedgerEntry>(),180);
        panel.Children.Add(Text120("Пакет подтверждённых операций (только локальный журнал):"));panel.Children.Add(stagedTable);
        LedgerEntry SelectedEntry(){
            Ensure();if(table.SelectedItem is not Trading350Rc8.ReviewRow row||app.SelectedItem is not Inventory210.Game game||currency.SelectedItem is not string cur||kind.SelectedItem is not string direction)throw new InvalidDataException("Выберите строку и заполните все подтверждённые поля.");
            return Trading350Rc8.Normalize(id,row,external.Text.Trim(),at.Text.Trim(),game.AppId.ToString(CultureInfo.InvariantCulture),cur,direction,amount.Text.Trim(),DateTimeOffset.UtcNow);
        }
        void DrawStaged()=>stagedTable.ItemsSource=staged.ToArray();
        bar.Children.Add(Button("Шаблон подтверждений JSON (выбранные строки)",()=>{
            Ensure();var selected=table.SelectedItems.Cast<Trading350Rc8.ReviewRow>().Select(r=>Array.FindIndex(review.Rows,x=>ReferenceEquals(x,r))).ToArray();
            var packet=TradingConfirm350.Template(id,review,selected);
            var save=new Microsoft.Win32.SaveFileDialog{Filter="JSON (*.json)|*.json",FileName="market-confirmations.json"};
            if(save.ShowDialog(w)!=true)return;Ensure();
            if(picker.FileNames.Any(f=>string.Equals(Path.GetFullPath(f),Path.GetFullPath(save.FileName),StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Нельзя перезаписывать исходный снимок.");
            LedgerSafety312.ExportOutsideProfile(LocalState.Folder,save.FileName,JsonSerializer.SerializeToUtf8Bytes(packet,new JsonSerializerOptions{WriteIndented=true}));
            status.Text="Заполните подтверждённые поля в JSON, установите Confirmed=true только для проверенных строк; затем загрузите файл. Исходные Evidence и EvidenceHash не менять.";
        }));
        bar.Children.Add(Button("Загрузить подтверждения JSON в пакет",()=>{
            Ensure();var open=new Microsoft.Win32.OpenFileDialog{Filter="JSON (*.json)|*.json"};
            if(open.ShowDialog(w)!=true)return;Ensure();
            var entries=TradingConfirm350.Read(LedgerRecovery309.ReadBounded(open.FileName,LedgerSync170.MaxBytes),id,review,DateTimeOffset.UtcNow);
            var plan=LedgerSync170.Compare(id,staged.ToArray(),new(id,entries),DateTimeOffset.UtcNow);
            if(plan.Added.Length>1000-staged.Count)throw new InvalidDataException("Лимит 1000 подтверждённых операций.");
            Ensure();staged.AddRange(plan.Added);DrawStaged();
            status.Text=$"Добавлено в предварительный пакет: {plan.Added.Length}; повторов: {plan.Identical}. Журнал не изменён.";
        }));
        bar.Children.Add(Button("Добавить подтверждённую строку в пакет",()=>{
            var entry=SelectedEntry();
            var plan=LedgerSync170.Compare(id,staged.ToArray(),new(id,new[]{entry}),DateTimeOffset.UtcNow);
            if(plan.Added.Length==0){status.Text="Такая запись уже в пакете.";return;}
            if(staged.Count>=1000)throw new InvalidDataException("Лимит 1000 подтверждённых операций.");
            staged.Add(entry);DrawStaged();status.Text=$"В пакете {staged.Count} записей. Журнал не изменён.";
        }));
        bar.Children.Add(Button("Удалить из пакета",()=>{Ensure();if(stagedTable.SelectedItem is LedgerEntry entry){staged.Remove(entry);DrawStaged();}}));
        bar.Children.Add(Button("Проверить и импортировать пакет",()=>{
            Ensure();if(staged.Count==0)return;
            string path=Path.Combine(LocalState.Folder,AccountData110.FileFor(id,"ledger"));
            var existing=LedgerSync170.ReadStrict(path);
            var plan=LedgerSync170.Compare(id,existing,new(id,staged.ToArray()),DateTimeOffset.UtcNow);
            if(plan.Added.Length==0){status.Text="Все записи пакета уже в журнале.";return;}
            var merged=LedgerBatch306.MergeChecked(existing,plan.Added);
            var summary=string.Join("\n",LedgerSync170.Summarize(plan.Added).Select(s=>$"{s.Currency}: покупки {s.Costs:0.00}; продажи {s.Income:0.00}; операций {s.Count}"));
            if(MessageBox.Show(w,$"Добавить {plan.Added.Length} подтверждённых записей? Повторов: {plan.Identical}; похожих: {plan.Similar}.\n{summary}\nЭто локальный импорт, не сделки Steam.","Импорт пакета",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            Ensure();LedgerFiles311.Commit(path,id,existing,merged,Path.Combine(LocalState.Folder,AccountData110.FileFor(id,"ledger-before-import308")));
            staged.Clear();DrawStaged();onCommit();status.Text="Пакет импортирован. Создана резервная копия журнала.";
        }));
        bar.Children.Add(Button("Проверить и импортировать выбранную операцию",()=>{
            Ensure();if(table.SelectedItem is not Trading350Rc8.ReviewRow row||app.SelectedItem is not Inventory210.Game game||currency.SelectedItem is not string cur||kind.SelectedItem is not string direction)throw new InvalidDataException("Выберите строку и заполните все подтверждённые поля.");
            var entry=Trading350Rc8.Normalize(id,row,external.Text.Trim(),at.Text.Trim(),game.AppId.ToString(CultureInfo.InvariantCulture),cur,direction,amount.Text.Trim(),DateTimeOffset.UtcNow);
            string path=Path.Combine(LocalState.Folder,AccountData110.FileFor(id,"ledger"));var existing=LedgerSync170.ReadStrict(path);var plan=LedgerSync170.Compare(id,existing,new(id,new[]{entry}),DateTimeOffset.UtcNow);
            if(plan.Added.Length==0){status.Text="Операция с этим ID уже имеется в журнале.";return;}
            if(MessageBox.Show(w,$"Добавить подтверждённую запись в локальный журнал?\n{entry.At:O}\n{entry.Game} / AppID {entry.AppId}\n{entry.Kind}: {entry.Amount} {entry.Currency}\nПохожих операций: {plan.Similar}.\nЭто не покупка или продажа в Steam. Проверьте исходную строку и внешний ID.","Импорт операции",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            Ensure();var merged=LedgerBatch306.MergeChecked(existing,plan.Added);LedgerFiles311.Commit(path,id,existing,merged,Path.Combine(LocalState.Folder,AccountData110.FileFor(id,"ledger-before-import308")));onCommit();status.Text="Операция добавлена в локальный журнал. Создана резервная копия. Привязку количества к FIFO можно выполнить отдельно.";
        }));w.ShowDialog();
    }
}
