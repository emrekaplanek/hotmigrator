using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
namespace HotMigrator;
public sealed class MainWindow : Window {
 readonly TextBlock status = new() { Text = "Sabit snapshot: 2015–2027 • 39 dosya • 8.587 kayıt", TextWrapping = Avalonia.Media.TextWrapping.Wrap };
 readonly TextBox search = new() { PlaceholderText = "Model, SKU, kaynak ID, yıl veya kategori ara" };
 readonly ListBox list = new() { MinHeight = 250 };
 readonly TextBox details = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
 readonly Button load = new() { Content = "1. Snapshot'ı incele" };
 readonly Button save = new() { Content = "2. Yerel SQL kataloğuna kaydet", IsEnabled = false };
 readonly Button cancel = new() { Content = "İptal", IsEnabled = false };
 List<SourceRecord> rows = [];
 List<SourceRecord> visible = [];
 CancellationTokenSource? operation;
 public MainWindow() {
  Title = "HotMigrator — Katalog çekme uygulaması"; Width = 1150; Height = 760;
  var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto"), Margin = new Thickness(20) };
  var heading = new StackPanel { Spacing = 5, Children = {
   new TextBlock { Text = "HotCollect Katalog", FontSize = 27 },
   new TextBlock { Text = "Gayriresmî statik JSON • Piyasa değerlemesi içermez • Fotoğraflar yalnız URL olarak saklanır" }
  }};
  grid.Children.Add(heading);
  var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new Thickness(0,16), Children = { load, save, cancel } };
  Grid.SetRow(buttons,1); grid.Children.Add(buttons);
  Grid.SetRow(search,2); grid.Children.Add(search);
  var body = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Margin = new Thickness(0,12) };
  body.Children.Add(list); Grid.SetColumn(details,1); body.Children.Add(details);
  Grid.SetRow(body,3); grid.Children.Add(body); Grid.SetRow(status,4); grid.Children.Add(status); var photos = new PhotoPanel();
  Content = new TabControl { Items = {
   new TabItem { Header = "Katalog", Content = grid },
   new TabItem { Header = "Fotoğraf indirme", Content = photos }
  }};
  Closed += (_,_) => photos.Stop();
  load.Click += async (_,_) => await Run(async ct => {
   using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
   rows = await new SnapshotClient(http).LoadAsync(new Progress<string>(s => status.Text = s),ct);
   Refresh(); status.Text = $"{rows.Count:N0} kayıt doğrulandı. SQL'e kaydetmek için ikinci düğmeyi kullan.";
  });
  save.Click += async (_,_) => await Run(async ct => {
   var cs = Environment.GetEnvironmentVariable("HOTMIGRATOR_DB");
   if (string.IsNullOrWhiteSpace(cs)) throw new InvalidOperationException("HOTMIGRATOR_DB bağlantı değişkenini ayarlayın. README'ye bakın.");
   status.Text = "SQL işlemi sürüyor…";
   var count = await new CatalogStore(cs).SaveAsync(rows,ct);
   status.Text = $"{count:N0} kayıt kaydedildi. Mevcut kalıcı ID'ler korundu.";
  });
  cancel.Click += (_,_) => operation?.Cancel();
  search.TextChanged += (_,_) => Refresh();
  list.SelectionChanged += (_,_) => {
   if (list.SelectedIndex >= 0 && list.SelectedIndex < visible.Count) {
    var row = visible[list.SelectedIndex];
    details.Text = $"Kaynak: {SnapshotClient.BaseUrl}{row.Path}\nKaynak ID: {row.Id}\n\n" + CatalogFields.Project(row.Raw).ToJsonString(new() { WriteIndented = true });
   }
  };
  Closing += (_,_) => operation?.Cancel();
 }
 void Refresh() {
  list.SelectedIndex = -1;
  details.Text = "";
  var q = search.Text ?? "";
  visible = rows.Where(r => (r.Title + " " + r.Id + " " + r.Path).Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();
  list.ItemsSource = visible.Select(r => $"{r.Path} | {r.Id} | {r.Title}").ToList();
 }
 async Task Run(Func<CancellationToken,Task> action) {
  operation = new(); load.IsEnabled = save.IsEnabled = false; cancel.IsEnabled = true;
  try { await action(operation.Token); }
  catch (OperationCanceledException) { status.Text = "İşlem iptal edildi; tamamlanmamış SQL işlemi geri alınır."; }
  catch (Exception ex) { status.Text = "İşlem başarısız: " + ex.Message; }
  finally { operation.Dispose(); operation = null; load.IsEnabled = true; save.IsEnabled = rows.Count > 0; cancel.IsEnabled = false; }
 }
}
