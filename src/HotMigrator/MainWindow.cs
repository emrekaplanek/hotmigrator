using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Layout;
using HotMigrator.Prices;

namespace HotMigrator;

public sealed class MainWindow : Window
{
 public MainWindow() : this(new CatalogSetupService()) { }
 public MainWindow(CatalogSetupService service, Func<PriceTrackingService>? priceFactory=null) {
  Title="HotMigrator — Katalog kurulumu";Width=1240;Height=850;MinWidth=960;MinHeight=700;
  Background=Brush.Parse("#F3F6FA");
  RequestedThemeVariant=ThemeVariant.Light;
  var wizard=new FullCatalogPanel(service);PriceTrackingPanel? price=null;
  var host=new ContentControl();var shell=new Grid{RowDefinitions=new("Auto,*")};
  Button Navigation(string label)=>new(){Content=label,Padding=new Avalonia.Thickness(16,10),MinHeight=40,CornerRadius=new Avalonia.CornerRadius(10),BorderThickness=new Avalonia.Thickness(0),FontSize=13,FontWeight=FontWeight.SemiBold};
  var catalogButton=Navigation("Katalog ve fotoğraflar");var priceButton=Navigation("Fiyat Takibi");
  shell.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Spacing=8,Margin=new Avalonia.Thickness(28,12,28,0),Children={catalogButton,priceButton}});
  Grid.SetRow(host,1);shell.Children.Add(host);Content=shell;
  void SelectNavigation(bool prices){foreach(var (button,selected) in new[]{(catalogButton,!prices),(priceButton,prices)}){button.Background=selected?Brush.Parse("#172C48"):Brushes.Transparent;button.Foreground=selected?Brushes.White:Brush.Parse("#63758B");}}
  void ShowPrices(){price??=new PriceTrackingPanel(priceFactory);host.Content=price;Title="HotMigrator — Fiyat Takibi · 2026";SelectNavigation(true);}
  catalogButton.Click+=(_,_)=>{host.Content=wizard;Title="HotMigrator — Katalog kurulumu";SelectNavigation(false);};priceButton.Click+=(_,_)=>ShowPrices();
  if(Environment.GetEnvironmentVariable("HOTMIGRATOR_START_PAGE")=="prices")ShowPrices();else{host.Content=wizard;SelectNavigation(false);}
  Closing+=(_,_)=>{wizard.Stop();price?.Stop();};
 }
}
