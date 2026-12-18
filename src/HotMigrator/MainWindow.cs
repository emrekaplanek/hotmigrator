using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace HotMigrator;

public sealed class MainWindow : Window
{
 public MainWindow() : this(new CatalogSetupService()) { }
 public MainWindow(CatalogSetupService service) {
  Title="HotMigrator — Katalog kurulumu";Width=1240;Height=850;MinWidth=960;MinHeight=700;
  Background=Brush.Parse("#F3F6FA");
  RequestedThemeVariant=ThemeVariant.Light;
  var wizard=new FullCatalogPanel(service);Content=wizard;
  Closing+=(_,_)=>wizard.Stop();
 }
}
