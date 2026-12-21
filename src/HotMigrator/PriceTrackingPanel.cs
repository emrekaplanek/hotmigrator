using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using HotMigrator.Prices;
namespace HotMigrator;

public sealed class PriceTrackingPanel : Grid {
 static readonly IBrush Ink=Brush.Parse("#172C48"),Muted=Brush.Parse("#63758B"),Blue=Brush.Parse("#245EDB"),Line=Brush.Parse("#DFE6EF");
 readonly TextBlock totalMetric=T("—",27),tlMetric=T("—",27),usdMetric=T("—",27),bothMetric=T("—",27),target=T("Yerel fiyat veritabanı kontrol ediliyor…",12),selection=T("Araştırmak istediğiniz araçları işaretleyin.",12,Muted);
 readonly TextBlock tlHint=T("Onaylı mağaza teklifi",11,Muted),usdHint=T("Onaylı rehber değeri",11,Muted);
 readonly ProgressBar activity=new(){IsIndeterminate=true,Height=3,Foreground=Blue,IsVisible=false};
 readonly TextBlock feedbackText=T("",13);
 readonly Border feedback=new(){IsVisible=false,CornerRadius=new CornerRadius(10),Padding=new Thickness(12),Margin=new Thickness(0,10,0,0)};
 readonly Expander manualEditor=new(){Header="Doğrulanmış kaynağı elle gir",HorizontalAlignment=HorizontalAlignment.Stretch};
 readonly Button saveApprove=B("Kaydet ve onayla");
 (Guid Vehicle,PriceMarket Market)? formContext;
 readonly Dictionary<(Guid Vehicle,PriceMarket Market),FormDraft> drafts=new();
 sealed record FormDraft(Dictionary<string,string?> Values,bool[] Checks,string? Source,bool Expanded);
 readonly Button complete=B("Kaynak bilgilerini tamamla");
 readonly ScrollViewer detailsScroll=new(){HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled};
 readonly TextBlock detailMeta=T("Araç seçtikten sonra pazarı ve kaynak adaylarını inceleyebilirsiniz.",12,Muted),identity=T("",10,Muted);
 readonly Func<PriceTrackingService> factory; PriceTrackingService? service; readonly CancellationTokenSource lifetime=new();
 readonly ListBox table=new(){Name="PriceTable"};readonly ListBox candidates=new(){Name="PriceCandidates",MinHeight=100};
 readonly Button history=B("Fiyat geçmişini göster");
 readonly ComboBox view=new(){Name="PriceView",ItemsSource=new[]{"Kaynak fiyatları · aday","Onaylı fiyatlar"},SelectedIndex=0,MinWidth=230};
 readonly TextBlock viewNote=T("Kaynakta okunan tutarlar adaydır; varyant eşleşmesi kesin değildir. Veri girişi veya onay gerekmez.",12,Muted),comparison=T("",12,Muted);
 readonly TextBlock tlCaption=T("TÜRKİYE · ADAY",11,Muted),usdCaption=T("YURT DIŞI · ADAY",11,Muted),bothCaption=T("İKİ PAZARDA ADAY",11,Muted);
 readonly Grid headerRow=Row("Seç","Araç","Seri","Kod","Varyant / kategori","TL · kaynak adayı","USD · kaynak adayı","Gözlem tarihi","Kaynak bağlantıları");
 List<PriceCandidate> allCandidates=[];
 bool QuoteView=>view.SelectedIndex==0;
 readonly ComboBox market=new(){ItemsSource=new[]{"Türkiye mağaza fiyatı · TL","Yurt dışı rehber fiyatı · USD"},SelectedIndex=0,MinWidth=260};
 readonly ComboBox source=new(){ItemsSource=new[]{"DiecastTakip","Akakçe"},SelectedIndex=0};
 readonly TextBlock status=T("2026 pilotu okunuyor…",12,Muted),detail=T("Ayrıntıları görmek için bir araç seçin.",17),candidateText=T("Kaynak adayları burada görünecek.",13);
 readonly Button load=B("Listeyi yenile"),search=B("Kaynak ara"),refresh=B("Onaylı kaynakları yenile"),approve=B("Kaynağı onayla"),reject=B("Kaynağı reddet"),save=B("Taslak kaydet"),notFound=B("Bu pazarda bulunamadı"),open=B("Kaynağı aç"),cancel=B("İşlemi iptal et");
 readonly Dictionary<string,TextBox> inputs=new();readonly CheckBox carded=C("Kaynakta kartonetli olduğu doğrulandı"),sealedBox=C("Kaynakta açılmamış olduğu doğrulandı"),single=C("Tekli; set/lot/rastgele/ek ürün yok"),stock=C("Mağazada şu anda stokta"),fallback=C("DiecastTakip'te doğru varyant/geçerli fiyat bulunamadı");
 readonly HashSet<Guid> selected=[];List<PriceRow> rows=[];List<PriceCandidate> matches=[];PriceRow? active;PriceCandidate? chosen;bool busy,started;
 CancellationTokenSource? operation;
 public PriceTrackingPanel(Func<PriceTrackingService>? factory=null){
  this.factory=factory??PriceTrackingService.FromEnvironment;
  Margin=new Thickness(28,22,28,22);RowDefinitions=new("Auto,Auto,1.1*,1*,Auto");RowSpacing=16;

  var header=new Grid{ColumnDefinitions=new("*,Auto")};
  header.Children.Add(new StackPanel{Spacing=3,Children={T("HOTMIGRATOR",23),viewNote}});
  var badge=new Border{Background=Brush.Parse("#E4ECFD"),CornerRadius=new CornerRadius(10),Padding=new Thickness(14,9),VerticalAlignment=VerticalAlignment.Center,Child=T("2026 · PİLOT",15,Blue)};
  Grid.SetColumn(badge,1);header.Children.Add(badge);Children.Add(header);

  var metrics=new Grid{ColumnDefinitions=new("*,*,*,*"),ColumnSpacing=12};
  var cards=new[]{Metric("KATALOG VARYANTI",totalMetric,"Yalnız 2026 · en fazla 20 araç"),Metric(tlCaption,tlMetric,tlHint),Metric(usdCaption,usdMetric,usdHint),Metric(bothCaption,bothMetric,T("Her iki pazarda kaynak kaydı",11,Muted))};
  for(int i=0;i<cards.Length;i++){Grid.SetColumn(cards[i],i);metrics.Children.Add(cards[i]);}Grid.SetRow(metrics,1);Children.Add(metrics);

  search.Background=approve.Background=saveApprove.Background=Blue;search.Foreground=approve.Foreground=saveApprove.Foreground=Brushes.White;
  search.BorderBrush=approve.BorderBrush=saveApprove.BorderBrush=Blue;reject.Foreground=Brush.Parse("#AC3546");
  view.MinHeight=40;view.CornerRadius=new CornerRadius(8);view.BorderBrush=Line;view.Margin=new Thickness(0,0,8,4);
  market.HorizontalAlignment=HorizontalAlignment.Stretch;market.Padding=new Thickness(12,9);market.CornerRadius=new CornerRadius(8);market.BorderBrush=Line;
  source.HorizontalAlignment=HorizontalAlignment.Stretch;source.CornerRadius=new CornerRadius(8);source.BorderBrush=Line;

  var listContent=new Grid{RowDefinitions=new("Auto,*"),RowSpacing=12};
  var tools=new Grid{ColumnDefinitions=new("*,Auto"),ColumnSpacing=12};
  tools.Children.Add(new StackPanel{Spacing=3,Children={T("01   Araçları seçin",18),selection}});
  var actions=new WrapPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Children={view,load,refresh,search}};
  Grid.SetColumn(actions,1);tools.Children.Add(actions);listContent.Children.Add(tools);
  var tableArea=new Grid{RowDefinitions=new("Auto,*"),MinWidth=1185};
  headerRow.Background=Brush.Parse("#EFF4FC");foreach(var label in headerRow.Children.OfType<TextBlock>()){label.FontWeight=FontWeight.SemiBold;label.Foreground=Muted;}
  tableArea.Children.Add(headerRow);table.Background=Brushes.Transparent;table.BorderThickness=new Thickness(0);table.Padding=new Thickness(0);Grid.SetRow(table,1);tableArea.Children.Add(table);
  var scroll=new ScrollViewer{Content=tableArea,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,VerticalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled};
  Grid.SetRow(scroll,1);listContent.Children.Add(scroll);var listCard=Card(listContent,18);Grid.SetRow(listCard,2);Children.Add(listCard);

  var details=new StackPanel{Spacing=12,Children={T("02   Kaynakları inceleyin",18),new StackPanel{Spacing=4,Children={detail,detailMeta,identity}},market,Note(candidateText),candidates,comparison,new WrapPanel{Children={open,approve,reject,notFound,complete}}}};
  candidates.Background=Brush.Parse("#F8FAFD");candidates.BorderBrush=Line;candidates.BorderThickness=new Thickness(1);candidates.CornerRadius=new CornerRadius(10);candidates.Padding=new Thickness(4);
  var manual=new StackPanel{Spacing=12};manual.Children.Add(T("Kaynakta doğruladığınız bilgileri girin ve Kaydet ve onayla ile bitirin. Eksik bilgilerle devam etmek için Taslak kaydet kullanabilirsiniz.",13,Muted));manual.Children.Add(source);
  var fields=new Grid{ColumnDefinitions=new("*,*"),ColumnSpacing=12};int index=0;
  foreach(var (key,label) in new[]{("url","Kaynak ürün URL'si"),("product","Kaynakta araç adı"),("sku","Kaynak ürün kodu"),("year","Katalog çıkış yılı (2026)"),("series","Kaynak seri adı"),("color","Kaynak renk"),("rarity","Normal / Chase / Treasure Hunt / Super Treasure Hunt"),("wheels","Kaynak jant / varyant"),("amount","Doğrulanmış tutar · boş bırakılabilir"),("notes","Kanıt / kontrol notu")}){
   var box=new TextBox{PlaceholderText=label,Name="Price_"+key,MinHeight=40,Padding=new Thickness(12,9),CornerRadius=new CornerRadius(8),BorderBrush=Line,Background=Brush.Parse("#FAFBFE")};AutomationProperties.SetName(box,label);inputs[key]=box;
   if(index%2==0)fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));var field=new StackPanel{Spacing=5,Margin=new Thickness(0,0,0,8),Children={T(label,12,Muted),box}};Grid.SetColumn(field,index%2);Grid.SetRow(field,index/2);fields.Children.Add(field);index++;
  }
  manual.Children.Add(fields);foreach(var c in new[]{carded,sealedBox,single,stock,fallback})manual.Children.Add(c);manual.Children.Add(new WrapPanel{Children={saveApprove,save}});
  manualEditor.Content=manual;manualEditor.BorderBrush=Line;manualEditor.BorderThickness=new Thickness(1);manualEditor.CornerRadius=new CornerRadius(10);manualEditor.Padding=new Thickness(12);details.Children.Add(manualEditor);complete.Click+=(_,_)=>CompleteSelected();
  history.Name="PriceHistory";history.Command=new SimpleCommand(async()=>await Run(async ct=>{if(active is null)return;var points=await service!.History(active.Vehicle.Id,Market,ct);candidateText.Text=points.Count==0?"Bu pazarda onaylı fiyat geçmişi yok.":string.Join("\n",points.Select(p=>$"{p.Time:dd.MM.yyyy HH:mm} · {p.Amount} {(p.Currency=="TRY"?"TL":p.Currency)} · {(p.Kind=="StoreOffer"?"Mağaza teklifi":"Rehber değeri")} · {p.Source} · {(p.Mode=="Manual"?"Elle kontrol":"Otomatik okuma")}\n{p.Url}"));}));details.Children.Add(history);

  var lower=new Grid{ColumnDefinitions=new("*,286"),ColumnSpacing=20};
  detailsScroll.Content=details;
  feedback.Name="PriceFeedback";feedbackText.Name="PriceFeedbackText";feedback.Child=new ScrollViewer{Content=feedbackText,MaxHeight=112,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled};
  var review=new Grid{RowDefinitions=new("*,Auto")};review.Children.Add(detailsScroll);Grid.SetRow(feedback,1);review.Children.Add(feedback);lower.Children.Add(Card(review,20));
  var info=new StackPanel{Spacing=12,Children={T("BU ARAŞTIRMA",11,Muted),T("Fiyatlar nereden geliyor?",18),T("TÜRKİYE · TL",11,Blue),T("DiecastTakip → Akakçe",15),T("Stokta bulunan mağaza teklifi. Önce DiecastTakip, geçerli eşleşme yoksa Akakçe.",12,Muted),
   new WrapPanel{Children={Link("DiecastTakip'te ara",()=>active is null?"https://diecasttakip.com/":"https://diecasttakip.com/modeller/?q="+Uri.EscapeDataString(active.Vehicle.Sku)),Link("Akakçe · elle kontrol",()=>"https://www.akakce.com/")}},
   T("YURT DIŞI · USD",11,Blue),T("HWPriceGuide",15),T("Rehber değeridir; gerçekleşmiş satış kaydı değildir. TL ile kur dönüşümü yapılmaz.",12,Muted),Link("HWPriceGuide'da ara",()=>active is null?"https://hwpriceguide.com/":"https://hwpriceguide.com/search/?q="+Uri.EscapeDataString(active.Vehicle.Sku)),
   new Border{Height=1,Background=Line},T("HANGİ TEKLİFLER?",11,Muted),T("Yalnız açılmamış, kartonetli tekli araçlar. Set, lot ve ek ürünlü paketler kapsam dışı.",12,Muted),T("KAYIT KONUMU",11,Muted),target,T("Katalog ve fotoğraf aktarımından bağımsızdır.",12,Muted)}};
  var rail=Card(new ScrollViewer{Content=info,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled},20);Grid.SetColumn(rail,1);lower.Children.Add(rail);Grid.SetRow(lower,3);Children.Add(lower);
  var footer=new Grid{ColumnDefinitions=new("*,Auto"),ColumnSpacing=16};status.MaxLines=2;status.TextTrimming=TextTrimming.CharacterEllipsis;footer.Children.Add(new StackPanel{Spacing=6,VerticalAlignment=VerticalAlignment.Center,Children={status,activity}});Grid.SetColumn(cancel,1);footer.Children.Add(cancel);Grid.SetRow(footer,4);Children.Add(footer);
  view.SelectionChanged+=(_,_)=>{feedback.IsVisible=false;RenderTable();RenderCandidates();Buttons();if(active is not null)SourceSummary();status.Text=QuoteView?"Kaynak fiyatları gösteriliyor; veri girişi veya onay gerekmez.":"Onaylı fiyatlar gösteriliyor.";};
  load.Click+=async(_,_)=>await Run(async ct=>await Load(ct));
  search.Click+=async(_,_)=>await Run(async ct=>{var vehicles=rows.Where(r=>selected.Contains(r.Vehicle.Id)).Select(r=>r.Vehicle).ToList();await service!.Search(vehicles,new Progress<string>(s=>status.Text=s),ct);await Load(ct);});
  refresh.Click+=async(_,_)=>await Run(async ct=>{await service!.Refresh(new Progress<string>(s=>status.Text=s),ct);await Load(ct);});
  cancel.Click+=(_,_)=>operation?.Cancel();
  notFound.Click+=async(_,_)=>await Run(async ct=>{if(active is null)throw new InvalidOperationException("Önce araç seçin.");await service!.MarkNotFound(active.Vehicle,Market,ct);await Load(ct);});
  table.SelectionChanged+=async(_,_)=>{if(table.SelectedItem is ListBoxItem item&&item.Tag is PriceRow row){CaptureForm();active=row;await Run(async ct=>await Detail(ct));}};
  market.SelectionChanged+=async(_,_)=>{if(service is null)return;CaptureForm();source.ItemsSource=Market==PriceMarket.Turkey?new[]{"DiecastTakip","Akakçe"}:new[]{"HWPriceGuide"};source.SelectedIndex=0;stock.IsVisible=fallback.IsVisible=Market==PriceMarket.Turkey;await Run(async ct=>await Detail(ct));};
  candidates.SelectionChanged+=(_,_)=>{chosen=candidates.SelectedItem is ListBoxItem item?item.Tag as PriceCandidate:null;feedback.IsVisible=false;Compare();Buttons();};
  open.Click+=(_,_)=>{if(chosen is not null)Open(chosen.Evidence.Url);};
  approve.Click+=async(_,_)=>await Decision(true);reject.Click+=async(_,_)=>await Decision(false);
  save.Click+=async(_,_)=>await SaveForm(false);
  saveApprove.Click+=async(_,_)=>await SaveForm(true);
  AttachedToVisualTree+=async(_,_)=>{if(!started){started=true;await Run(async ct=>{service=this.factory();await Load(ct);});}};Buttons();
 }
 PriceMarket Market=>market.SelectedIndex==1?PriceMarket.Guide:PriceMarket.Turkey;
 PriceEvidence FormEvidence(){
  var amountText=inputs["amount"].Text?.Trim();decimal? amount=null;
  if(!string.IsNullOrEmpty(amountText)){if(!decimal.TryParse(amountText,NumberStyles.AllowDecimalPoint,CultureInfo.GetCultureInfo("tr-TR"),out var parsed)||parsed<=0)throw new InvalidOperationException("Pozitif tutarı virgülle girin; bilinmiyorsa boş bırakın.");amount=parsed;}
  int? year=int.TryParse(inputs["year"].Text,out var parsedYear)?parsedYear:null;if(year is not (null or 2026))throw new InvalidOperationException("Bu pilot yalnız katalog çıkış yılı 2026 içindir.");
  string S(string k)=>inputs[k].Text?.Trim()??"";
  return new(source.SelectedItem?.ToString()??"",S("url"),S("product"),S("sku"),year,S("series"),S("color"),S("rarity"),carded.IsChecked==true?true:null,sealedBox.IsChecked==true?true:null,single.IsChecked==true?true:null,stock.IsChecked==true?true:null,amount,PriceRules.Currency(Market),DateTimeOffset.UtcNow,"Manual",S("notes"),fallback.IsChecked==true,S("wheels"));
 }
 async Task SaveForm(bool confirm)=>await Run(async ct=>{
  if(active is null)throw new InvalidOperationException("Önce araç seçin.");var e=FormEvidence();var problems=PriceRules.Problems(active.Vehicle,Market,e);
  if(confirm&&problems.Count>0){ShowFeedback("Onaylanamadı. Şu bilgileri tamamlayın:\n• "+string.Join("\n• ",problems),true);return;}
  var existing=matches.FirstOrDefault(c=>c.Evidence.Url==e.Url);
  if(confirm&&existing is {Approved:true}&&(e with{ObservedAt=existing.Evidence.ObservedAt,Mode=existing.Evidence.Mode})==existing.Evidence){ShowFeedback("Bu kaynak zaten onaylı. Yeni bir fiyat kaydı oluşturulmadı.",false);return;}
  if(confirm)await service!.SaveAndApprove(active.Vehicle,Market,e,ct);else await service!.SaveManual(active.Vehicle,Market,e,ct);
  await Load(ct);candidates.SelectedItem=candidates.Items.Cast<ListBoxItem>().FirstOrDefault(i=>((PriceCandidate)i.Tag!).Evidence.Url==e.Url);
  if(confirm){manualEditor.IsExpanded=false;ShowFeedback("Onaylandı. Fiyat tabloya ve fiyat geçmişine kaydedildi; işlem tamamlandı.",false);}
  else ShowFeedback(problems.Count==0?"Taslak kaydedildi; henüz onaylanmadı. Kaydet ve onayla ile bitirebilirsiniz.":"Taslak kaydedildi; henüz onaylanmadı. Eksikler:\n• "+string.Join("\n• ",problems),problems.Count>0);
 });
 async Task Decision(bool yes){
  if(yes&&manualEditor.IsExpanded&&formContext==(active?.Vehicle.Id,Market)&&!string.IsNullOrWhiteSpace(inputs["url"].Text)){await SaveForm(true);return;}
  await Run(async ct=>{
   if(active is null||chosen is null)throw new InvalidOperationException("Önce aday kaynak seçin.");
   var problems=yes?PriceRules.Problems(active.Vehicle,chosen.Market,chosen.Evidence):[];
   if(problems.Count>0){ShowFeedback("Onaylanamadı. Kaynak bilgilerini tamamla ile şu bilgileri girin:\n• "+string.Join("\n• ",problems),true);return;}
   await service!.Decide(active.Vehicle,chosen,yes,ct);await Load(ct);await Detail(ct);
   ShowFeedback(yes?"Kaynak onaylandı. Fiyat tabloya ve fiyat geçmişine kaydedildi.":"Kaynak reddedildi. Bu aday fiyat olarak kullanılmayacak.",false);
  });
 }
 void CaptureForm(){if(formContext is {} key)drafts[key]=new(inputs.ToDictionary(x=>x.Key,x=>x.Value.Text),new[]{carded,sealedBox,single,stock,fallback}.Select(c=>c.IsChecked==true).ToArray(),source.SelectedItem?.ToString(),manualEditor.IsExpanded);formContext=null;}
 void RestoreForm(){
  if(active is null)return;var next=(active.Vehicle.Id,Market);if(formContext==next)return;CaptureForm();formContext=next;
  drafts.TryGetValue(next,out var draft);foreach(var (key,box) in inputs)box.Text=draft is not null?draft.Values[key]:"";
  var checks=new[]{carded,sealedBox,single,stock,fallback};for(int i=0;i<checks.Length;i++)checks[i].IsChecked=draft?.Checks[i]==true;
  if(draft?.Source is {} src&&source.Items.Cast<object>().Contains(src))source.SelectedItem=src;manualEditor.IsExpanded=draft?.Expanded==true;
 }
 void ShowFeedback(string message,bool error){feedbackText.Text=message;feedbackText.Foreground=Brush.Parse(error?"#9F283D":"#1B7659");feedback.Background=Brush.Parse(error?"#FFF0F2":"#EAF7F0");feedback.IsVisible=true;}
 void CompleteSelected(){
  if(busy||chosen is null)return;var e=chosen.Evidence;formContext=(chosen.VariantId,chosen.Market);
  // Copy only actual source evidence. Never invent missing identity or packaging from the catalog.
  source.SelectedItem=e.Source;
  var values=new Dictionary<string,string?>{{"url",e.Url},{"product",e.Product},{"sku",e.Sku},{"year",e.ReleaseYear?.ToString(CultureInfo.InvariantCulture)},{"series",e.Series},{"color",e.Color},{"rarity",e.Rarity},{"wheels",e.Wheels},{"amount",e.Amount?.ToString("0.####",CultureInfo.GetCultureInfo("tr-TR"))},{"notes",e.Notes}};
  foreach(var (key,value) in values)inputs[key].Text=value??"";
  carded.IsChecked=e.Carded==true;sealedBox.IsChecked=e.Unopened==true;single.IsChecked=e.Single==true;stock.IsChecked=e.InStock==true;fallback.IsChecked=e.AkakceFallback;
  manualEditor.IsExpanded=true;feedback.IsVisible=false;
  Avalonia.Threading.Dispatcher.UIThread.Post(()=>{manualEditor.BringIntoView();inputs["url"].Focus();});
 }
 public void Stop(){lifetime.Cancel();operation?.Cancel();service?.Dispose();}
 async Task Run(Func<CancellationToken,Task> work){if(busy)return;busy=true;feedback.IsVisible=false;operation=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);Buttons();try{await work(operation.Token);status.Text=feedback.IsVisible?feedbackText.Text:"İşlem tamamlandı. Fiyat araştırması katalog aktarımı veya fotoğraf indirmesi başlatmaz.";}catch(OperationCanceledException){status.Text="İşlem iptal edildi; tamamlanmış kayıtlar korunuyor.";}catch(Exception ex){status.Text="Fiyat Takibi: "+ex.Message;ShowFeedback("İşlem tamamlanamadı: "+ex.Message,true);}finally{operation.Dispose();operation=null;busy=false;Buttons();}}
 async Task Load(CancellationToken ct){rows=await service!.Load(ct);allCandidates=await service.AllCandidates(ct);var id=active?.Vehicle.Id;RenderTable();target.Text=service.Target+"\nAyrı yerel fiyat veritabanı";
  if(id.HasValue)active=rows.FirstOrDefault(r=>r.Vehicle.Id==id);if(active is not null)await Detail(ct);
 }
 void RenderTable(){
  if(headerRow.Children[5] is TextBlock trHeader)trHeader.Text=QuoteView?"TL · kaynak adayı":"TL · onaylı fiyat";
  if(headerRow.Children[6] is TextBlock us)us.Text=QuoteView?"USD · kaynak adayı":"USD · onaylı fiyat";
  if(headerRow.Children[7] is TextBlock date)date.Text=QuoteView?"Gözlem tarihi":"Son kontrol";
  table.ItemsSource=rows.Select(r=>{
  var turkey=PriceQuote.For(r.Vehicle.Id,PriceMarket.Turkey,allCandidates);var guide=PriceQuote.For(r.Vehicle.Id,PriceMarket.Guide,allCandidates);
  var choose=new CheckBox{IsChecked=selected.Contains(r.Vehicle.Id),Name="PriceSelect_"+r.Vehicle.Sku};AutomationProperties.SetName(choose,r.Vehicle.Title+" fiyat araştırması seçimi");choose.IsCheckedChanged+=(_,_)=>{if(choose.IsChecked==true)selected.Add(r.Vehicle.Id);else selected.Remove(r.Vehicle.Id);SelectionSummary();};
  var line=Row("",r.Vehicle.Title,r.Vehicle.Series,r.Vehicle.Sku,r.Vehicle.Variant+" · "+r.Vehicle.Segment,QuoteView?turkey.Display:Cell(r.Turkey),QuoteView?guide.Display:Cell(r.Guide),QuoteView?(turkey.Sources.Concat(guide.Sources).OrderByDescending(c=>c.Evidence.ObservedAt).FirstOrDefault()?.Evidence.ObservedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm")??"—"):r.Checked,QuoteView?string.Join("\n",new[]{turkey.Links,guide.Links}.Where(s=>s.Length>0)):string.Join("\n",new[]{r.Turkey.LastValid?.Url,r.Guide.LastValid?.Url}.Where(s=>s is not null)));line.Children.RemoveAt(0);line.Children.Insert(0,choose);
  foreach(var text in line.Children.OfType<TextBlock>()){text.MaxLines=3;text.TextTrimming=TextTrimming.CharacterEllipsis;ToolTip.SetTip(text,text.Text);}
  if(line.Children[1] is TextBlock title){title.FontWeight=FontWeight.SemiBold;title.FontSize=13;}
  foreach(var (cell,column) in new[]{(r.Turkey,5),(r.Guide,6)})if(line.Children[column] is TextBlock value)value.Foreground=!QuoteView&&cell.Status==PriceStatus.Approved&&!cell.Stale?Brush.Parse("#1B7659"):cell.Status==PriceStatus.SourceError?Brush.Parse("#AC3546"):Muted;
  return new ListBoxItem{Content=new Border{BorderBrush=Line,BorderThickness=new Thickness(0,0,0,1),Child=line},Tag=r,Padding=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch};}).ToList();
  int tr=rows.Count(r=>r.Turkey.Status==PriceStatus.Approved&&r.Turkey.LastValid is not null&&!r.Turkey.Stale),usd=rows.Count(r=>r.Guide.Status==PriceStatus.Approved&&r.Guide.LastValid is not null&&!r.Guide.Stale),both=rows.Count(r=>r.Turkey.Status==PriceStatus.Approved&&r.Guide.Status==PriceStatus.Approved&&!r.Turkey.Stale&&!r.Guide.Stale&&r.Turkey.LastValid is not null&&r.Guide.LastValid is not null);
  int trCandidates=rows.Count(r=>PriceQuote.For(r.Vehicle.Id,PriceMarket.Turkey,allCandidates).HasAmount),usCandidates=rows.Count(r=>PriceQuote.For(r.Vehicle.Id,PriceMarket.Guide,allCandidates).HasAmount),bothCandidates=rows.Count(r=>PriceQuote.For(r.Vehicle.Id,PriceMarket.Turkey,allCandidates).HasAmount&&PriceQuote.For(r.Vehicle.Id,PriceMarket.Guide,allCandidates).HasAmount);
  tlCaption.Text=QuoteView?"TÜRKİYE · ADAY":"TÜRKİYE · ONAYLI";usdCaption.Text=QuoteView?"YURT DIŞI · ADAY":"YURT DIŞI · ONAYLI";bothCaption.Text=QuoteView?"İKİ PAZARDA ADAY":"İKİ PAZARDA ONAYLI";
  tlHint.Text=$"{trCandidates} araçta kaynak tutarı · {tr} onaylı";usdHint.Text=$"{usCandidates} araçta kaynak tutarı · {usd} onaylı";
  totalMetric.Text=rows.Count.ToString();tlMetric.Text=(QuoteView?trCandidates:tr).ToString();usdMetric.Text=(QuoteView?usCandidates:usd).ToString();bothMetric.Text=(QuoteView?bothCandidates:both).ToString();SelectionSummary();
  viewNote.Text=QuoteView?"Kaynak tutarları adaydır; varyant eşleşmesi kesin değildir. Veri girişi veya onay gerekmez.":"Yalnız tam doğrulanıp onaylanan fiyatlar. Eksik veya belirsiz tutarlar boş kalır.";
 }
 void SourceSummary(){if(active is null)return;var cell=Market==PriceMarket.Turkey?active.Turkey:active.Guide;candidateText.Text=QuoteView?"Kaynakta okunan fiyat adayları. Eşleşme kesin değildir; form doldurmanız veya onay vermeniz gerekmez.":PriceRules.StatusText(cell.Status)+" · "+cell.Message;Compare();}
 void Compare(){
  comparison.IsVisible=QuoteView&&active is not null&&chosen is not null;if(!comparison.IsVisible)return;
  var v=active!.Vehicle;var e=chosen!.Evidence;string S(string? value)=>string.IsNullOrWhiteSpace(value)?"kaynakta yok":value;
  comparison.Text=$"KATALOG  →  KAYNAK (yalnız karşılaştırma)\nKod: {v.Sku} → {S(e.Sku)}\nKatalog yılı: 2026 → {e.ReleaseYear?.ToString()??"kaynakta yok"}\nSeri: {v.Series} → {S(e.Series)}\nRenk: {v.Color} → {S(e.Color)}\nJant: {v.Wheels} → {S(e.Wheels)}\nNadirlik: {v.Rarity??"Normal"} → {S(e.Rarity)}\nAmbalaj: {(e.Carded==true&&e.Unopened==true&&e.Single==true?"açılmamış kartonetli tekli":"kaynakta tam doğrulanmadı")}";
 }

 static string Cell(PriceCell c)=>c.Display+"\n"+PriceRules.StatusText(c.Status)+(c.LastValid is null?"":"\n"+c.LastValid.Time.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
 async Task Detail(CancellationToken ct){chosen=null;feedback.IsVisible=false;if(active is null)return;RestoreForm();detail.Text=active.Vehicle.Title+" · "+active.Vehicle.Sku;detailMeta.Text=active.Vehicle.Series+" · 2026\n"+active.Vehicle.Variant;identity.Text="Kalıcı variant_id: "+active.Vehicle.Id;detailsScroll.Offset=new Vector(0,0);
  SourceSummary();
  matches=await service!.Candidates(active.Vehicle.Id,Market,ct);RenderCandidates();
 }
 void RenderCandidates(){
  var previous=chosen?.Id;var visible=QuoteView&&active is not null?PriceQuote.For(active.Vehicle.Id,Market,matches).Sources:matches;
  candidates.ItemsSource=visible.Select(c=>new ListBoxItem{Tag=c,Padding=new Thickness(12),HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=new StackPanel{Spacing=5,Children={T(c.Evidence.Source+" · "+c.Evidence.Product,14),T($"{c.Evidence.Amount?.ToString()??"Tutar bilinmiyor"} {c.Evidence.Currency} · {PriceRules.StatusText(c.Status)}",13,Blue),T(QuoteView?(c.Evidence.Mode=="Manual"?"Elle girilen aday; varyant eşleşmesi onaylı değildir.":"Kaynakta okunan aday; varyant eşleşmesi onaylı değildir."):c.Message,12,Muted),T(c.Evidence.Url,11,Muted)}}}).ToList();if(previous.HasValue)candidates.SelectedItem=candidates.Items.Cast<ListBoxItem>().FirstOrDefault(i=>((PriceCandidate)i.Tag!).Id==previous);Compare();Buttons();
 }
 void Buttons(){refresh.IsVisible=history.IsVisible=notFound.IsVisible=approve.IsVisible=reject.IsVisible=complete.IsVisible=manualEditor.IsVisible=!QuoteView;view.IsEnabled=!busy;load.IsEnabled=!busy;search.IsEnabled=!busy&&service is not null;refresh.IsEnabled=!busy&&service is not null;notFound.IsEnabled=!busy&&active is not null;save.IsEnabled=saveApprove.IsEnabled=!busy&&service is not null;complete.IsEnabled=approve.IsEnabled=reject.IsEnabled=open.IsEnabled=!busy&&chosen is not null;cancel.IsVisible=activity.IsVisible=busy;cancel.IsEnabled=busy;market.IsEnabled=!busy;table.IsEnabled=!busy;}
 void SelectionSummary()=>selection.Text=selected.Count==0?"Araştırmak istediğiniz araçları işaretleyin.":$"{selected.Count} araç seçildi · kaynak aramasına hazır";
 static Border Card(Control content,double padding)=>new(){Background=Brushes.White,CornerRadius=new CornerRadius(18),BorderBrush=Line,BorderThickness=new Thickness(1),Padding=new Thickness(padding),Child=content};
 static Border Note(Control content)=>new(){Background=Brush.Parse("#EFF5FC"),CornerRadius=new CornerRadius(10),Padding=new Thickness(14),Child=content};
 static Border Metric(string label,TextBlock value,string hint)=>Metric(label,value,T(hint,11,Muted));
 static Border Metric(string label,TextBlock value,Control hint)=>Metric(T(label,11,Muted),value,hint);
 static Border Metric(Control label,TextBlock value,Control hint)=>Card(new StackPanel{Spacing=3,Children={label,value,hint}},14);
 static Grid Row(params string[] cells){var g=new Grid{ColumnDefinitions=new("32,175,125,62,190,125,125,100,180"),ColumnSpacing=8,Margin=new Thickness(0),MinHeight=44};for(int i=0;i<cells.Length;i++){var t=T(cells[i],12);t.Margin=new Thickness(4,10);Grid.SetColumn(t,i);g.Children.Add(t);}return g;}
 static TextBlock T(string s,double size=13,IBrush? brush=null)=>new(){Text=s,FontSize=size,TextWrapping=TextWrapping.Wrap,Foreground=brush??Ink};
 static Button B(string text)=>new(){Content=text,MinHeight=40,Padding=new Thickness(14,10),Margin=new Thickness(0,0,6,4),CornerRadius=new CornerRadius(10),Background=Brushes.White,Foreground=Ink,BorderBrush=Line,BorderThickness=new Thickness(1),FontWeight=FontWeight.SemiBold,FontSize=12,VerticalAlignment=VerticalAlignment.Center};
 static CheckBox C(string text)=>new(){Content=text,IsChecked=false};
 static Button Link(string text,Func<string> url){var b=B(text);b.Click+=(_,_)=>Open(url());return b;}
 static void Open(string url){try{var u=new Uri(url);if(u.Scheme=="https"&&new[]{"diecasttakip.com","akakce.com","hwpriceguide.com"}.Any(h=>u.Host==h||u.Host=="www."+h))Process.Start(new ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});}catch(Exception){}}
 sealed class SimpleCommand(Func<Task> action):System.Windows.Input.ICommand{public event EventHandler? CanExecuteChanged {add{}remove{}}public bool CanExecute(object? p)=>true;public async void Execute(object? p)=>await action();}
}
