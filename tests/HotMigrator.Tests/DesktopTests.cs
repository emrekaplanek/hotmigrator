using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using HotMigrator;
using Xunit;
[assembly: AvaloniaTestApplication(typeof(HotMigrator.Tests.TestApp))]
namespace HotMigrator.Tests;
public static class TestApp {
 public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
public class DesktopTests {
 [AvaloniaFact] public void DesktopWindowStartsWithImportDisabled() {
  var window = new MainWindow(); window.Show();
  Assert.Equal("HotMigrator — Katalog çekme uygulaması",window.Title);
  var buttons = window.GetVisualDescendants().OfType<Button>().ToList();
  Assert.Contains(buttons,b => (string?)b.Content == "1. Snapshot'ı incele" && b.IsEnabled);
  Assert.Contains(buttons,b => (string?)b.Content == "2. Yerel SQL kataloğuna kaydet" && !b.IsEnabled);
  window.Close();
 }
}
