using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HotMigrator;
using System.Text.Json.Nodes;
using Xunit;
[assembly: AvaloniaTestApplication(typeof(HotMigrator.Tests.TestApp))]
namespace HotMigrator.Tests;
public static class TestApp {
 public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions{UseHeadlessDrawing=false});
}
public class DesktopTests {
 static Button Button(Window window,string label)=>window.GetVisualDescendants().OfType<Button>().Single(b=>b.Content as string==label);
 static void Click(Window window,string label){Button(window,label).RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));Dispatcher.UIThread.RunJobs();}
 static void Capture(Window window,string name){
  if(Environment.GetEnvironmentVariable("HOTMIGRATOR_UI_PREVIEW") is not {Length:>0} dir)return;
  Directory.CreateDirectory(dir);Dispatcher.UIThread.RunJobs();using var bitmap=window.CaptureRenderedFrame();Assert.NotNull(bitmap);bitmap.Save(Path.Combine(dir,name+".png"),PngBitmapEncoderOptions.Default);
 }
 [AvaloniaFact] public void FreshMachineShowsOneStartingPointAndSourcesAndDestinationsWithoutConsentCheckboxes() {
  var service=new FakeSetup();var window=new MainWindow(service);window.Show();Dispatcher.UIThread.RunJobs();
  Assert.Empty(window.GetVisualDescendants().OfType<TabControl>());
  Assert.Empty(window.GetVisualDescendants().OfType<CheckBox>());
  Assert.True(Button(window,"Başla · kaynakları oku").IsEnabled);
  var text=string.Join("\n",window.GetVisualDescendants().OfType<TextBlock>().Select(t=>t.Text));
  Assert.Contains("Yeni bilgisayarda buradan başlayın",text);Assert.DoesNotContain("hotwheels.fandom.com",text);Assert.Contains("1968–2027",text);Assert.Contains("findmyhw.com",text);Assert.Contains("github.com/danyjoy/diecastDb",text);
  Assert.Contains(window.GetVisualDescendants().OfType<SelectableTextBlock>(),t=>t.Text==service.Folder);
  Assert.Equal(0,service.Loads);Assert.Equal(0,service.Saves);Assert.Equal(0,service.Downloads);
  Capture(window,"wizard-start");window.Width=960;window.Height=700;Capture(window,"wizard-start-small");window.Close();
 }
 [AvaloniaFact] public void SourcePreviewDoesNotWriteAndPhotoRetryDoesNotResaveTheCatalog() {
  var service=new FakeSetup{FailPhotos=true};var window=new MainWindow(service);window.Show();Dispatcher.UIThread.RunJobs();
  Click(window,"Başla · kaynakları oku");
  Assert.Equal(1,service.Loads);Assert.Equal(0,service.Saves);Assert.Equal(0,service.Downloads);
  Assert.True(Button(window,"Veri ve fotoğrafları hazırla").IsEnabled);Capture(window,"wizard-review");
  Click(window,"Veri ve fotoğrafları hazırla");Assert.Equal(1,service.Saves);Assert.Equal(1,service.Downloads);
  Assert.True(Button(window,"Fotoğrafları hazırla").IsEnabled);
  service.FailPhotos=false;Click(window,"Fotoğrafları hazırla");Assert.Equal(1,service.Saves);Assert.Equal(2,service.Downloads);
  Assert.True(Button(window,"Başlangıca dön").IsEnabled);window.Close();
 }
 [AvaloniaFact] public void ExistingCatalogCanOpenDownloadStatusWithoutReadingSourcesOrWritingRecords() {
  var service=new FakeSetup{Existing=11979};var window=new MainWindow(service);window.Show();Dispatcher.UIThread.RunJobs();
  Capture(window,"wizard-existing");Click(window,"Fotoğraf durumunu görüntüle");
  Assert.Equal(0,service.Loads);Assert.Equal(0,service.Saves);Assert.Equal(0,service.Downloads);
  window.Close();
 }
 [AvaloniaFact] public void SourceFailureKeepsWritesDisabledAndOffersRetry() {
  var service=new FakeSetup{FailLoad=true};var window=new MainWindow(service);window.Show();Dispatcher.UIThread.RunJobs();Click(window,"Başla · kaynakları oku");
  Assert.Equal(0,service.Saves);Assert.Equal(0,service.Downloads);Assert.True(Button(window,"Yeniden dene").IsEnabled);
  Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(),b=>b.Content as string=="Veri ve fotoğrafları hazırla");window.Close();
 }
 sealed class FakeSetup:CatalogSetupService {
  public int Loads,Saves,Downloads;public long Existing;public bool FailPhotos,FailLoad;
  public string Folder=>Path.Combine(Path.GetTempPath(),"HotMigrator photos","public");
  public override Task<SetupEnvironment> InspectAsync(CancellationToken ct)=>Task.FromResult(new SetupEnvironment("localhost:54329 / hotmigrator",Existing,Folder,new(41436,41436,40449,0,null,"finished",null,false,Folder),[]));
  public override Task<List<SourceRecord>> LoadAsync(IProgress<string> p,CancellationToken ct){Loads++;return FailLoad?Task.FromException<List<SourceRecord>>(new InvalidDataException("Kaynak okunamadı")):Task.FromResult(new List<SourceRecord>{new("2010",new JsonObject{["id"]="one",["title"]="'67 Shelby GT500",["sku"]="R0916",["release_year"]=2010,["segment"]="Mainline"}),new("2014",new JsonObject{["id"]="two",["title"]="Repo Duty",["sku"]="BFC27",["release_year"]=2014,["segment"]="Mainline"})});}
  public override Task<int> SaveAsync(List<SourceRecord> rows,CancellationToken ct){Saves++;return Task.FromResult(rows.Count);}
  public override Task PreparePhotosAsync(IProgress<string> p,CancellationToken ct){Downloads++;return FailPhotos?Task.FromException(new InvalidOperationException("Fotoğraf servisi kapalı")):Task.CompletedTask;}
 }
}
