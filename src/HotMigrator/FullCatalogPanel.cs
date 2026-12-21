using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace HotMigrator;

public sealed class FullCatalogPanel : Grid
{
 static readonly IBrush Ink=Brush.Parse("#172C48"),Muted=Brush.Parse("#63758B"),Blue=Brush.Parse("#245EDB"),Line=Brush.Parse("#DFE6EF");
 readonly CatalogSetupService service;
 readonly ComboBox yearRange=new(){ItemsSource=new[]{"Tüm kaynak · 1968–2027","2010–2027"},SelectedIndex=0,HorizontalAlignment=HorizontalAlignment.Stretch};
 readonly TextBlock yearBadge=Text("1968 — 2027",15,Blue);
 readonly string[] names=["Başlangıç","Kaynakları okuma","Kataloğu hazırlama","Fotoğraflar"];
 readonly StackPanel steps=new(){Spacing=8};
 readonly StackPanel page=new(){Spacing=18};
 readonly TextBlock status=Text("Bu bilgisayar kontrol ediliyor…",14);
 readonly TextBlock stepLabel=Text("ADIM 1 / 4",12);
 readonly TextBlock connection=Text("Yerel veritabanı kontrol ediliyor…",13);
 readonly SelectableTextBlock folder=new(){Text="İndirme klasörü belirleniyor…",TextWrapping=TextWrapping.Wrap,FontSize=13,Foreground=Ink};
 readonly Button primary=Action("Kontrol ediliyor…",true),back=Action("Geri"),cancel=Action("İşlemi durdur");
 readonly ProgressBar activity=new(){IsIndeterminate=true,Height=4,IsVisible=false,Foreground=Blue};
 readonly PhotoPanel photos=new();
 SetupEnvironment? environment;List<SourceRecord> rows=[];CancellationTokenSource? operation;
 int step;bool inspected,catalogSaved;int added;

 public FullCatalogPanel() : this(new CatalogSetupService()) { }
 public FullCatalogPanel(CatalogSetupService service)
 {
  this.service=service;RowDefinitions=new("Auto,*,Auto");Margin=new Thickness(28);
  status.MaxLines=3;status.TextTrimming=TextTrimming.CharacterEllipsis;
  var header=new Grid{ColumnDefinitions=new("*,Auto"),Margin=new Thickness(0,0,0,26)};
  header.Children.Add(new StackPanel{Spacing=3,Children={Text("HOTMIGRATOR",23,Ink),Text("Katalog ve fotoğraf kurulumu",14,Muted)}});
  var badge=new Border{Background=Brush.Parse("#E4ECFD"),CornerRadius=new CornerRadius(10),Padding=new Thickness(14,9),VerticalAlignment=VerticalAlignment.Center,Child=yearBadge};
  Grid.SetColumn(badge,1);header.Children.Add(badge);Children.Add(header);

  var middle=new Grid{ColumnDefinitions=new("190,*,286"),ColumnSpacing=20};Grid.SetRow(middle,1);Children.Add(middle);
  middle.Children.Add(steps);
  var sheet=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(18),Padding=new Thickness(28),BorderBrush=Line,BorderThickness=new Thickness(1),Child=new ScrollViewer{Content=page,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled}};
  Grid.SetColumn(sheet,1);middle.Children.Add(sheet);
  var info=new StackPanel{Spacing=14,Children={
   Text("BU KURULUM",12,Muted),Text("Veriler nereden geliyor?",18,Ink),
   Source("1968–2027 · kaynakta bulunan yıllar","diecastDb · GitHub","github.com/danyjoy/diecastDb"),
   Text("Mainline: 1968–2027\nPremium: 2012–2027\nSilver: 2009, 2012–2027",13,Ink),
   Text("FOTOĞRAF KAYNAKLARI",11,Muted),Text("diecastDb kayıtlarındaki fotoğraf adresleri\nfindmyhw.com\n\nSağlam yerel dosyalar yeniden indirilmez.",13,Ink),
   new Border{Height=1,Background=Line,Margin=new Thickness(0,2)},
   Text("FOTOĞRAFLARIN KAYDEDİLDİĞİ YER",11,Muted),folder,
   Text("KATALOG HEDEFİ",11,Muted),connection,
   Text("HotCollect aynı yerel veritabanını ve fotoğraf arşivini kullanır.",12,Muted)
  }};
  var rail=new Border{Background=Brushes.White,CornerRadius=new CornerRadius(18),Padding=new Thickness(20),BorderBrush=Line,BorderThickness=new Thickness(1),Child=new ScrollViewer{Content=info,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled}};
  Grid.SetColumn(rail,2);middle.Children.Add(rail);

  var footer=new Grid{ColumnDefinitions=new("*,Auto,Auto,Auto"),Margin=new Thickness(210,22,0,0),ColumnSpacing=10};
  footer.Children.Add(new StackPanel{VerticalAlignment=VerticalAlignment.Center,Spacing=5,Children={stepLabel,status,activity}});
  foreach(var (button,col) in new[]{(cancel,1),(back,2),(primary,3)}){Grid.SetColumn(button,col);footer.Children.Add(button);}
  Grid.SetRow(footer,2);Children.Add(footer);
  yearRange.SelectionChanged+=(_,_)=>{service.FirstYear=yearRange.SelectedIndex==1?2010:1968;yearBadge.Text=service.YearRange;};
  back.Click+=(_,_)=>{step=0;Render();};cancel.Click+=(_,_)=>operation?.Cancel();
  primary.Click+=async(_,_)=>await Advance();
  AttachedToVisualTree+=async(_,_)=>{if(!inspected){inspected=true;await Inspect();}};
  Render();
 }
 static TextBlock Text(string s,double size=14,IBrush? brush=null)=>new(){Text=s,FontSize=size,Foreground=brush??Muted,TextWrapping=TextWrapping.Wrap};
 static Button Action(string label,bool main=false)=>new(){Content=label,Padding=new Thickness(18,12),MinHeight=46,CornerRadius=new CornerRadius(10),Background=main?Blue:Brushes.White,Foreground=main?Brushes.White:Ink,BorderBrush=main?Blue:Line,BorderThickness=new Thickness(1),FontWeight=FontWeight.SemiBold,VerticalAlignment=VerticalAlignment.Center};
 static Control Source(string years,string title,string url)=>new StackPanel{Spacing=4,Children={Text(years,12,Blue),Text(title,15,Ink),Text(url,12,Muted)}};
 static Border Note(string s)=>new(){Background=Brush.Parse("#EFF5FC"),CornerRadius=new CornerRadius(10),Padding=new Thickness(16),Child=Text(s,14,Ink)};

 async Task Inspect()=>await Run(async ct=>{
  environment=await service.InspectAsync(ct);UpdateLocation();
  status.Text=environment.Problems.Count>0?string.Join(" ",environment.Problems):environment.CatalogCount>0?"Kurulum bulundu. Fotoğraf durumunu doğrudan açabilirsiniz.":"Bilgisayar hazır. Başlamak için kaynakları okuyun.";
 });
 void UpdateLocation(){connection.Text=environment?.Database??"Yerel PostgreSQL";folder.Text=environment?.PhotoFolder??"Node.js 24 hazır olduğunda indirme klasörü burada görünür.";}
 void Render()
 {
  steps.Children.Clear();
  for(int i=0;i<names.Length;i++){
   var active=i==step;var label=(i<step?"✓":(i+1).ToString("00"))+"   "+names[i];
   steps.Children.Add(new Border{Padding=new Thickness(14,16),CornerRadius=new CornerRadius(12),Background=active?Ink:Brushes.Transparent,Child=Text(label,14,active?Brushes.White:Muted)});
  }
  page.Children.Clear();stepLabel.Text=$"ADIM {step+1} / 4";
  if(step==0)StartPage();
  if(step==1){page.Children.Add(Text("Kaynaklar okunuyor",29,Ink));page.Children.Add(Text(service.YearRange+" diecastDb kataloğu hazırlanıyor. Bu adımda veritabanına yazılmaz.",16));page.Children.Add(Note("Mainline · Premium · Silver\n\nYalnız sabit diecastDb dosyaları doğrulanır. Eski Fandom kayıtları aynı kodlu farklı varyantlar korunarak karşılaştırılır. Sonraki adımda bulunan kayıtları ve kayıt konumlarını görebilirsiniz."));}
  if(step==2)ReviewPage();
  if(step==3){if(service.Result is not null)page.Children.Add(Note(service.ResultDescription));page.Children.Add(photos);}
  Buttons();
 }
 void StartPage()
 {
  var existing=environment?.CatalogCount>0;
  page.Children.Add(Text(existing?"Bu bilgisayardaki katalog":"Yeni bilgisayarda buradan başlayın",29,Ink));
  page.Children.Add(Text("Verileri ve fotoğrafları dört adımda hazırlayın. Nerede kaldığınızı soldan takip edebilirsiniz.",16));
  if(existing){page.Children.Add(Note($"Bu bilgisayarda {environment!.CatalogCount:N0} katalog kaydı var."+(environment.Photos is {} p?$"\n{p.Ready:N0} / {p.Total:N0} fotoğraf hazır.":"")));
   var monitor=Action("Fotoğraf durumunu görüntüle");monitor.Click+=(_,_)=>{step=3;status.Text="Fotoğrafların güncel durumu gösteriliyor.";Render();};page.Children.Add(monitor);}
  page.Children.Add(Text("Çekilecek yıl aralığı",14,Ink));page.Children.Add(yearRange);
  page.Children.Add(Text("Nasıl ilerleyeceğiz?",18,Ink));
  page.Children.Add(Text("1. Bu bilgisayarı ve kayıt konumlarını kontrol et.\n2. diecastDb verilerini oku ve mevcut katalogla karşılaştır.\n3. Yedekle; güvenli eşleşmeleri birleştir ve eksikleri ekle.\n4. Fotoğrafları indir ve HotCollect'e hazırla.",15,Ink));
  page.Children.Add(Note("Eşleşen kayıtların kalıcı kimlikleri korunur. Eski Fandom kayıtları değişmeden önce veritabanı ve fotoğraf yedeği alınır. Kullanıcı verisine bağlı kayıtlar silinmez."));
  page.Children.Add(new Expander{Header="Mevcut koleksiyonumu taşıyorum",Content=Text("Mevcut HotCollect koleksiyonunuzu aynı kimliklerle kullanmak için önce tam veritabanı yedeğini geri yükleyin. Sıfırdan kurulum yeni yerel kimlikler oluşturur.",13)});
  if(environment?.Problems.Count>0)page.Children.Add(Note(string.Join("\n\n",environment.Problems)));
 }
 void ReviewPage()
 {
  page.Children.Add(Text(catalogSaved?"Katalog hazır":"Bulunan verileri kontrol edin",29,Ink));
  page.Children.Add(Text(catalogSaved?service.Result is null?$"{added:N0} yeni kayıt eklendi. Mevcut kayıtlar korundu.":service.ResultDescription:$"{service.YearRange} için {rows.Count:N0} diecastDb kaydı bulundu. Henüz veritabanına yazılmadı.",16));
  foreach(var group in rows.GroupBy(r=>r.Raw["segment"]?.GetValue<string>()).OrderBy(g=>g.Key))page.Children.Add(Text($"{group.Key}     {group.Count():N0} kayıt",17,Ink));
  page.Children.Add(Note(service.PlanDescription));
  page.Children.Add(Note("Veriler sağdaki katalog hedefine kaydedilir. Fotoğraflar belirtilen klasöre indirilir; aynı anda en fazla 20 fotoğraf işlenir."));
  page.Children.Add(Text("2027 kısmi. Her kategori yalnız kaynakta bulunan yılları içerir; eksik yıllar uydurulmaz. Kaynakta bulunmayan alanlar boş kalır.",12));
  var query=new TextBox{PlaceholderText="Model veya ürün kodu ara"};var list=new ListBox{Height=140};var detail=new TextBox{IsReadOnly=true,AcceptsReturn=true,Height=130,TextWrapping=TextWrapping.Wrap};
  List<SourceRecord> visible=[];
  void Filter(){detail.Text="";var q=query.Text??"";visible=rows.Where(r=>(r.Title+" "+r.Raw["sku"]+" "+r.Raw["release_year"]).Contains(q,StringComparison.OrdinalIgnoreCase)).Take(100).ToList();list.ItemsSource=visible.Select(r=>$"{r.Raw["release_year"]} · {r.Raw["sku"]} · {r.Title}").ToList();}
  query.TextChanged+=(_,_)=>Filter();list.SelectionChanged+=(_,_)=>{if(list.SelectedIndex>=0&&list.SelectedIndex<visible.Count){var r=visible[list.SelectedIndex];detail.Text=r.Url+"\n"+CatalogFields.Project(r.Raw).ToJsonString(new(){WriteIndented=true});}};Filter();
  page.Children.Add(new Expander{Header="Kayıtları incele",Content=new StackPanel{Spacing=8,Children={query,list,detail}}});
 }
 void Buttons()
 {
  var busy=operation!=null;activity.IsVisible=busy;cancel.IsVisible=busy;cancel.IsEnabled=busy;
  back.IsVisible=step is 1 or 2;back.IsEnabled=!busy;
  primary.IsEnabled=!busy;primary.Content=step switch{0 when environment==null||environment.Problems.Count>0=>"Yeniden kontrol et",0 when environment.CatalogCount>0=>"Kataloğu yeniden kontrol et",0=>"Başla · kaynakları oku",1=>"Yeniden dene",2 when catalogSaved=>"Fotoğrafları hazırla",2=>"Veri ve fotoğrafları hazırla",_=>"Başlangıca dön"};
 }
 async Task Advance()
 {
  if(operation!=null)return;
  if(step==3){step=0;await Inspect();return;}
  if(step==0&&(environment==null||environment.Problems.Count>0)){await Inspect();return;}
  if(step<2)await Run(async ct=>{step=1;catalogSaved=false;Render();status.Text="Veriler okunuyor…";rows=await service.LoadAsync(new Progress<string>(s=>{if(step==1&&operation!=null)status.Text=s;}),ct);step=2;status.Text="Önizleme hazır. Kayıt hedeflerini kontrol edip devam edin.";});
  else await Run(async ct=>{
   if(!catalogSaved){status.Text="Yedek alınıyor; diecastDb kataloğu kimlikler korunarak birleştiriliyor…";added=await service.SaveAsync(rows,ct);catalogSaved=true;if(environment!=null)environment=environment with{CatalogCount=environment.CatalogCount+added-(service.Result?.Archived??0)};}
   Render();status.Text="Fotoğraf indirme hazırlanıyor…";await service.PreparePhotosAsync(new Progress<string>(s=>{if(step==2&&operation!=null)status.Text=s;}),ct);
   step=3;status.Text="İndirme durumunu buradan takip edebilirsiniz.";
  });
 }
 async Task Run(Func<CancellationToken,Task> action)
 {
  if(operation!=null)return;operation=new();Buttons();
  try{await action(operation.Token);}catch(OperationCanceledException){status.Text="İşlem durduruldu. Tamamlanan dosyalar korunur; tekrar devam edebilirsiniz.";}
  catch(Exception ex){status.Text="Tamamlanamadı: "+ex.Message;}
  finally{operation.Dispose();operation=null;UpdateLocation();Render();}
 }
 public void Stop(){operation?.Cancel();photos.Stop();}
}
