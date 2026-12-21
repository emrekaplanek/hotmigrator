using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia.LogicalTree;
using HotMigrator.Prices;
using Npgsql;
using Xunit;
namespace HotMigrator.Tests;

public class PriceDatabaseFact:FactAttribute { public PriceDatabaseFact([System.Runtime.CompilerServices.CallerFilePath] string? sourceFilePath=null,[System.Runtime.CompilerServices.CallerLineNumber] int sourceLineNumber=-1):base(sourceFilePath,sourceLineNumber){if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HOTMIGRATOR_PRICE_TEST_DB")))Skip="Ayrı fiyat test veritabanı gerekli.";} }
public class PriceTests {
 internal static readonly string Fixture=Path.Combine(AppContext.BaseDirectory,"Fixtures","Prices");
 internal static List<PriceVariant> Vehicles(){using var j=JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixture,"catalog-2026.json")));return j.RootElement.EnumerateArray().Select(r=>PriceVariant.From(r.GetProperty("variant_id").GetGuid(),r.GetProperty("catalog"))).ToList();}
 internal static PriceVariant Civic=>Vehicles().Single(v=>v.Sku=="JJK87");
 // Real known source amounts; manual identity/packaging attestations are simulated, NOT research confirmations.
 internal static PriceEvidence Manual(PriceVariant? variant=null,PriceMarket market=PriceMarket.Guide){var v=variant??Civic;return new(market==PriceMarket.Guide?"HWPriceGuide":"Akakçe",market==PriceMarket.Guide?"https://hwpriceguide.com/item/2026-mainlines-2018-honda-civic-type-r-metalflake-dark-green/":"https://www.akakce.com/oyuncak-araba/en-ucuz-hot-wheels-nightspeed-2018-honda-civic-type-r-jjk87-fiyati%2C1439216553.html",v.Title,v.Sku,2026,v.Series,v.Color,v.Rarity??"Normal",true,true,true,true,market==PriceMarket.Guide?3m:296.01m,PriceRules.Currency(market),DateTimeOffset.Parse("2026-09-10T03:30:00Z"),"Manual","İzole iş akışı testi; kullanıcı teyitleri simüle edildi. Gerçek pilot doğrulaması değildir.",true,v.Wheels);}
 internal static async Task<PriceStore> Store(){var store=new PriceStore(Environment.GetEnvironmentVariable("HOTMIGRATOR_PRICE_TEST_DB")!,"price_tracking_test_"+Guid.NewGuid().ToString("N"));await store.Initialize();return store;}
 [Fact] public void PricePilotUsesOnlySeventeenReal2026VariantsAndCoversSegmentsRaritiesAndSharedSku(){var v=Vehicles();Assert.Equal(17,v.Count);Assert.All(v,x=>Assert.Equal(2026,x.ReleaseYear));Assert.Contains(v,x=>x.Segment=="Mainline");Assert.Contains(v,x=>x.Segment=="Premium");Assert.Contains(v,x=>x.Segment=="Silver Series");Assert.Contains(v,x=>x.Rarity=="Chase");Assert.Contains(v,x=>x.Rarity=="Treasure Hunt");Assert.Contains(v,x=>x.Rarity=="Super Treasure Hunt");Assert.Equal(2,v.Count(x=>x.Sku=="JHW42"));}
 [Fact] public void PriceParserReadsOnlyPublicGuideAmountAndDoesNotInventConditionOrSku(){var e=PriceWebSource.Parse("HWPriceGuide",Manual().Url,File.ReadAllText(Path.Combine(Fixture,"guide-civic-2026.html")),DateTimeOffset.UtcNow);Assert.Equal(3m,e.Amount);Assert.Equal(2026,e.ReleaseYear);Assert.Equal("Nightspeed",e.Series);Assert.Null(e.Sku);Assert.Null(e.Carded);Assert.NotNull(PriceRules.Problem(Civic,PriceMarket.Guide,e));}
 [Fact] public void PriceTurkeyReadsPrimaryAggregateOfferAndExplicitPriceCardWithoutInventingYear(){
  var html=File.ReadAllText(Path.Combine(Fixture,"diecast-civic-2026.html"));var url="https://diecasttakip.com/urun/hot-wheels-2018-honda-civic-type-r-yesil-1-64-jjk87-da23f9/";
  var e=PriceWebSource.Parse("DiecastTakip",url,html,DateTimeOffset.UtcNow);Assert.Equal(337.5m,e.Amount);Assert.Equal("TRY",e.Currency);Assert.Equal("JJK87",e.Sku);Assert.True(e.InStock);Assert.Null(e.ReleaseYear);Assert.Null(e.Carded);Assert.NotNull(PriceRules.Problem(Civic,PriceMarket.Turkey,e));Assert.Contains("18 Aralık",e.Notes);
  var soldOut=PriceWebSource.Parse("DiecastTakip",url,html.Replace("1 mağazada stokta","Stokta yok"),DateTimeOffset.UtcNow);Assert.False(soldOut.InStock);
  var conflict=PriceWebSource.Parse("DiecastTakip",url,html.Replace("337,50 TL","827,10 TL"),DateTimeOffset.UtcNow);Assert.Null(conflict.Amount);
 }
 [Fact] public void PriceMatchingRejectsSkuOnlyAndSetLooseRarityColorOrStockMismatches(){var v=Civic;var e=Manual();Assert.Null(PriceRules.Problem(v,PriceMarket.Guide,e));Assert.NotNull(PriceRules.Problem(v,PriceMarket.Guide,e with{Color="Gloss White"}));Assert.NotNull(PriceRules.Problem(v,PriceMarket.Guide,e with{Product=e.Product+" set"}));Assert.NotNull(PriceRules.Problem(v,PriceMarket.Guide,e with{Carded=false,Product=e.Product+" kartonetsiz"}));Assert.NotNull(PriceRules.Problem(v,PriceMarket.Guide,e with{Rarity="Super Treasure Hunt"}));Assert.NotNull(PriceRules.Problem(v,PriceMarket.Guide,e with{Wheels=""}));Assert.NotNull(PriceRules.Problem(v,PriceMarket.Turkey,Manual(market:PriceMarket.Turkey) with{InStock=false}));}
 [Fact] public void PriceQuotesShowUnconfirmedAmountsWithoutChoosingFirstCandidateOrUsingOutOfStockOffers(){
  var v=Civic;var e=PriceWebSource.Parse("DiecastTakip","https://diecasttakip.com/urun/hot-wheels-2018-honda-civic-type-r-yesil-1-64-jjk87-da23f9/",File.ReadAllText(Path.Combine(Fixture,"diecast-civic-2026.html")),DateTimeOffset.UtcNow);
  PriceCandidate Candidate(PriceEvidence evidence,bool rejected=false)=>new(Guid.NewGuid(),v.Id,PriceMarket.Turkey,evidence,PriceStatus.Pending,false,rejected,null,"Aday",evidence.ObservedAt);
  var candidate=Candidate(e);var q=PriceQuote.For(v.Id,PriceMarket.Turkey,[candidate]);Assert.True(q.HasAmount);Assert.Contains("337,5 TL",q.Display);Assert.Contains("belirsiz",q.Display);Assert.Null(candidate.Evidence.ReleaseYear);
  q=PriceQuote.For(v.Id,PriceMarket.Turkey,[candidate,Candidate(Manual(market:PriceMarket.Turkey))]);Assert.Equal(2,q.Sources.Count);Assert.Contains("296,01–337,5 TL",q.Display);Assert.Contains("2 aday",q.Display);
  Assert.False(PriceQuote.For(v.Id,PriceMarket.Turkey,[Candidate(e with{InStock=false}),Candidate(e,true)]).HasAmount);
  var draft=PriceQuote.For(v.Id,PriceMarket.Turkey,[Candidate(e with{Mode="Manual",Carded=false,Unopened=false,Single=false,InStock=false})]);Assert.True(draft.HasAmount);Assert.Contains("Elle girilen aday",draft.Display);Assert.NotNull(PriceRules.Problem(v,PriceMarket.Turkey,draft.Sources[0].Evidence));
 }
 [Fact] public void PriceValidationListsAllMissingFieldsAndAcceptsKnownSeriesSpelling(){
  var v=Vehicles().Single(v=>v.Sku=="JJK35");var e=Manual(v) with{Series="HW J-Imports"};Assert.Empty(PriceRules.Problems(v,PriceMarket.Guide,e));
  var missing=PriceRules.Problems(v,PriceMarket.Guide,e with{Sku=null,Wheels=null,Rarity=null,Carded=false,Unopened=false,Single=false});Assert.Equal(4,missing.Count);Assert.Contains(missing,x=>x.Contains("Ürün kodu"));Assert.Contains(missing,x=>x.Contains("Jant"));Assert.Contains(missing,x=>x.Contains("Chase"));Assert.Contains(missing,x=>x.Contains("kartonetli"));
 }
 [Fact] public void PriceUrlsCannotUsePrivateHostsWrongMarketsOrDisallowedRobotsPaths(){Assert.Throws<InvalidOperationException>(()=>PriceRules.ValidateUrl(PriceMarket.Guide,"HWPriceGuide","https://127.0.0.1/item/a"));Assert.Throws<InvalidOperationException>(()=>PriceRules.ValidateUrl(PriceMarket.Turkey,"HWPriceGuide",Manual().Url));Assert.Throws<InvalidOperationException>(()=>new PriceStore("Host=localhost;Database=hotmigrator"));Assert.False(PriceWebSource.RobotsAllows("User-agent: *\nDisallow: /api/\nAllow: /", "/api/search"));Assert.True(PriceWebSource.RobotsAllows("User-agent: *\nDisallow: /api/\nAllow: /", "/urun/example"));}
 [PriceDatabaseFact] public async Task PriceHistoryIsIdempotentIndependentAndPreservedOnErrorIdentityChangeAndOutOfStock(){var store=await Store();var v=Civic;var e=Manual();var c=await store.AddCandidate(v,PriceMarket.Guide,e);Assert.Empty(await store.History(v.Id,PriceMarket.Guide));await store.Decide(v,c,true);await store.Decide(v,c,true);Assert.Single(await store.History(v.Id,PriceMarket.Guide));Assert.Empty(await store.History(v.Id,PriceMarket.Turkey));
  c=(await store.Candidates(v.Id,PriceMarket.Guide)).Single();await store.Refreshed(v,c,null,"HTTP 403");var row=(await store.Rows()).Single(r=>r.Vehicle.Id==v.Id);Assert.Equal(PriceStatus.SourceError,row.Guide.Status);Assert.Equal(3m,row.Guide.LastValid!.Amount);Assert.True(row.Guide.Stale);
  c=(await store.Candidates(v.Id,PriceMarket.Guide)).Single();await store.Refreshed(v,c,e with{Color="Gloss White",ObservedAt=DateTimeOffset.UtcNow},null);Assert.Single(await store.History(v.Id,PriceMarket.Guide));Assert.Equal(PriceStatus.Pending,(await store.Candidates(v.Id,PriceMarket.Guide)).Single().Status);
  var tr=Manual(market:PriceMarket.Turkey);var t=await store.AddCandidate(v,PriceMarket.Turkey,tr);await store.Decide(v,t,true);t=(await store.Candidates(v.Id,PriceMarket.Turkey)).Single();await store.Refreshed(v,t,tr with{InStock=false,ObservedAt=DateTimeOffset.UtcNow},null);var after=(await store.Rows()).Single(r=>r.Vehicle.Id==v.Id);Assert.Equal(296.01m,after.Turkey.LastValid!.Amount);Assert.Equal(PriceStatus.Uncertain,after.Turkey.Status);Assert.True(after.Turkey.Stale);
 }
 [PriceDatabaseFact] public async Task PriceSharedSkuVariantsCannotBeBoundToTheFirstResultAndRefreshReadsOnlyApprovedUrls(){var store=await Store();var all=Vehicles();var a=all.First(v=>v.Sku=="JHW42");var b=all.Last(v=>v.Sku=="JHW42");Assert.NotEqual(a.Id,b.Id);var e=Manual(a) with{Amount=null};var c=await store.AddCandidate(b,PriceMarket.Guide,e);await Assert.ThrowsAsync<InvalidOperationException>(()=>store.Decide(b,c,true));Assert.Empty(await store.History(b.Id,PriceMarket.Guide));
  var v=Civic;var good=await store.AddCandidate(v,PriceMarket.Guide,Manual());await store.Decide(v,good,true);await store.AddCandidate(v,PriceMarket.Turkey,Manual(market:PriceMarket.Turkey));var source=new ErrorSource();using var service=new PriceTrackingService(store,source);await service.Refresh(null,default);Assert.Single(source.ReadUrls);Assert.Equal(Manual().Url,source.ReadUrls[0]);Assert.Equal(3m,(await store.History(v.Id,PriceMarket.Guide)).Single().Amount);
 }
 [PriceDatabaseFact] public async Task PriceManualRecheckCanReopenRejectedOrApprovedUrlWithoutLosingHistory(){
  var store=await Store();var v=Civic;var e=Manual();var c=await store.AddCandidate(v,PriceMarket.Guide,e);await store.Decide(v,c,false);
  var automatic=await store.AddCandidate(v,PriceMarket.Guide,e with{Mode="Automatic"});Assert.True(automatic.Rejected);
  c=await store.AddCandidate(v,PriceMarket.Guide,e);Assert.False(c.Rejected);Assert.Equal(PriceStatus.Pending,c.Status);await store.Decide(v,c,true);
  c=await store.AddCandidate(v,PriceMarket.Guide,e with{ObservedAt=DateTimeOffset.UtcNow});Assert.False(c.Approved);Assert.Null(c.ApprovedIdentity);Assert.Single(await store.History(v.Id,PriceMarket.Guide));
  await Assert.ThrowsAsync<InvalidOperationException>(()=>store.Decide(v,c with{Market=PriceMarket.Turkey},false));
 }
 [Fact] public async Task PriceTurkeyDiscoversOnlySelectedSkuFromAdvertisedPublicSitemap(){
  var url="https://diecasttakip.com/urun/hot-wheels-2018-honda-civic-type-r-yesil-1-64-jjk87-da23f9/";var handler=new TurkeyPages(url);using var source=new PriceWebSource(handler);var result=await source.Search(Civic,PriceMarket.Turkey,TestContext.Current.CancellationToken);
  Assert.Single(result.Candidates);Assert.Equal(337.5m,result.Candidates[0].Amount);Assert.Equal(PriceStatus.Pending,result.Status);Assert.Equal(new[]{"/robots.txt","/sitemap.xml",new Uri(url).AbsolutePath},handler.Paths);
 }
 sealed class TurkeyPages(string url):HttpMessageHandler {
  public List<string> Paths=[];
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){var path=req.RequestUri!.AbsolutePath;Paths.Add(path);var body=path switch{
   "/robots.txt"=>"User-agent: *\nAllow: /\nDisallow: /api/",
   "/sitemap.xml"=>"<urlset xmlns='http://www.sitemaps.org/schemas/sitemap/0.9'><url><loc>"+url+"</loc></url><url><loc>https://diecasttakip.com/urun/hotwheels-nissan-skyline-gt-r-bnr34-jjk35-n521-3d9e68/</loc></url></urlset>",
   _ when path==new Uri(url).AbsolutePath=>File.ReadAllText(Path.Combine(Fixture,"diecast-civic-2026.html")),_=>throw new InvalidOperationException("Unexpected URL")};return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new StringContent(body)});}
 }
 [PriceDatabaseFact] public async Task PriceCandidateSearchCannotResetAnAlreadyApprovedManualSource(){
  var store=await Store();using var service=new PriceTrackingService(store,new ErrorSource());var v=Civic;
  await service.SaveAndApprove(v,PriceMarket.Guide,Manual(),TestContext.Current.CancellationToken);
  await service.SearchMarket([v],PriceMarket.Guide,null,TestContext.Current.CancellationToken);
  var row=(await store.Rows()).Single(r=>r.Vehicle.Id==v.Id);Assert.Equal(PriceStatus.Approved,row.Guide.Status);Assert.False(row.Guide.Stale);Assert.Single(await store.History(v.Id,PriceMarket.Guide));Assert.True((await store.Candidates(v.Id,PriceMarket.Guide)).Single().Approved);
 }
 internal sealed class ErrorSource:IPriceSource {public List<string> ReadUrls=[];public Task<SourceSearch> Search(PriceVariant v,PriceMarket m,CancellationToken ct)=>Task.FromResult(new SourceSearch([],PriceStatus.NotFound,"Bulunamadı"));public Task<PriceEvidence> Read(PriceCandidate c,CancellationToken ct){ReadUrls.Add(c.Evidence.Url);throw new InvalidOperationException("Kaynak HTTP 403; aşılmadı.");}}
}
public class PriceDesktopTests {
 static T Find<T>(Window w,string name) where T:Control=>w.GetVisualDescendants().OfType<T>().Single(x=>x.Name==name);
 static Button Button(Window w,string text)=>w.GetVisualDescendants().OfType<Button>().Single(b=>b.Content as string==text);
 static void Click(Window w,string text){Button(w,text).RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));Dispatcher.UIThread.RunJobs();if(text=="Fiyat Takibi")Find<ComboBox>(w,"PriceView").SelectedIndex=1;Dispatcher.UIThread.RunJobs();}
 static async Task Pump(Func<bool> done){var until=DateTime.UtcNow.AddSeconds(15);while(!done()&&DateTime.UtcNow<until){Dispatcher.UIThread.RunJobs();await Task.Delay(20);}Dispatcher.UIThread.RunJobs();Assert.True(done());}
 [AvaloniaFact] public async Task PriceRealScreenFlowSupportsManualConfirmationIndependentMarketsRejectionAndOldPriceOnError(){
  if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HOTMIGRATOR_PRICE_TEST_DB")))return;
  var store=await PriceTests.Store();var source=new PriceTests.ErrorSource();using var service=new PriceTrackingService(store,source);
  var setup=new NoImports();var window=new MainWindow(setup,()=>service);window.Show();Dispatcher.UIThread.RunJobs();Click(window,"Fiyat Takibi");
  await Pump(()=>Find<ListBox>(window,"PriceTable").ItemCount==17);var table=Find<ListBox>(window,"PriceTable");var row=table.Items.Cast<ListBoxItem>().Single(i=>((PriceRow)i.Tag!).Vehicle.Sku=="JJK87");table.SelectedItem=row;
  await Pump(()=>window.GetVisualDescendants().OfType<TextBlock>().Any(t=>t.Text?.Contains(PriceTests.Civic.Id.ToString())==true));
  var combo=window.GetVisualDescendants().OfType<ComboBox>().Single(c=>c.Items.Cast<object>().Any(x=>x?.ToString()=="Yurt dışı rehber fiyatı · USD"));combo.SelectedIndex=1;Dispatcher.UIThread.RunJobs();
  var expander=window.GetVisualDescendants().OfType<Expander>().Single();expander.IsExpanded=true;Dispatcher.UIThread.RunJobs();
  var e=PriceTests.Manual();var values=new Dictionary<string,string>{{"url",e.Url},{"product",e.Product},{"sku",e.Sku!},{"year","2026"},{"series",e.Series!},{"color",e.Color!},{"rarity",e.Rarity!},{"wheels",e.Wheels!},{"amount","3"},{"notes",e.Notes}};
  foreach(var (key,value) in values)Find<TextBox>(window,"Price_"+key).Text=value;
  foreach(var check in window.GetVisualDescendants().OfType<CheckBox>().Where(c=>c.Content is string text&&(text.StartsWith("Kaynakta")||text.StartsWith("Tekli;"))))check.IsChecked=true;
  Click(window,"Taslak kaydet");await Pump(()=>Find<ListBox>(window,"PriceCandidates").ItemCount==1&&Button(window,"Listeyi yenile").IsEnabled);
  var list=Find<ListBox>(window,"PriceCandidates");list.SelectedIndex=0;Dispatcher.UIThread.RunJobs();Click(window,"Kaynağı onayla");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);
  var history=await store.History(PriceTests.Civic.Id,PriceMarket.Guide);Assert.Single(history);Assert.Empty(await store.History(PriceTests.Civic.Id,PriceMarket.Turkey));
  Click(window,"Onaylı kaynakları yenile");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);Assert.Single(source.ReadUrls);Assert.Equal(3m,(await store.History(PriceTests.Civic.Id,PriceMarket.Guide)).Single().Amount);
  var data=(await store.Rows()).Single(r=>r.Vehicle.Sku=="JJK87");Assert.Equal(PriceStatus.SourceError,data.Guide.Status);Assert.True(data.Guide.Stale);Assert.Equal(0,setup.Loads);Assert.Equal(0,setup.Saves);Assert.Equal(0,setup.Downloads);
  if(Environment.GetEnvironmentVariable("HOTMIGRATOR_UI_PREVIEW") is {} dir){Directory.CreateDirectory(dir);expander.IsExpanded=false;Dispatcher.UIThread.RunJobs();using var screenshot=window.CaptureRenderedFrame();screenshot!.Save(Path.Combine(dir,"price-tracking-2026.png"),PngBitmapEncoderOptions.Default);}
  window.Close();
 }
 [AvaloniaFact] public async Task PriceScreenRejectsSharedSkuSetAndLooseCandidatesWithoutRecordingAPrice(){
  if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HOTMIGRATOR_PRICE_TEST_DB")))return;
  var store=await PriceTests.Store();var pair=PriceTests.Vehicles().Where(v=>v.Sku=="JHW42").ToArray();
  await store.AddCandidate(pair[1],PriceMarket.Guide,PriceTests.Manual(pair[0]) with{Amount=null});
  await store.AddCandidate(PriceTests.Civic,PriceMarket.Guide,PriceTests.Manual() with{Carded=false,Single=false});
  using var service=new PriceTrackingService(store,new PriceTests.ErrorSource());var window=new MainWindow(new NoImports(),()=>service);window.Show();Dispatcher.UIThread.RunJobs();Click(window,"Fiyat Takibi");
  await Pump(()=>Find<ListBox>(window,"PriceTable").ItemCount==17&&Button(window,"Listeyi yenile").IsEnabled);
  var table=Find<ListBox>(window,"PriceTable");table.SelectedItem=table.Items.Cast<ListBoxItem>().Single(i=>((PriceRow)i.Tag!).Vehicle.Id==pair[1].Id);
  await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);
  var combo=window.GetVisualDescendants().OfType<ComboBox>().Single(c=>c.Items.Cast<object>().Any(x=>x?.ToString()=="Yurt dışı rehber fiyatı · USD"));combo.SelectedIndex=1;
  await Pump(()=>Find<ListBox>(window,"PriceCandidates").ItemCount==1&&Button(window,"Listeyi yenile").IsEnabled);
  Find<ListBox>(window,"PriceCandidates").SelectedIndex=0;Dispatcher.UIThread.RunJobs();Click(window,"Kaynağı onayla");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);Assert.Empty(await store.History(pair[1].Id,PriceMarket.Guide));
  Click(window,"Kaynağı reddet");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);Assert.True((await store.Candidates(pair[1].Id,PriceMarket.Guide)).Single().Rejected);
  table=Find<ListBox>(window,"PriceTable");table.SelectedItem=table.Items.Cast<ListBoxItem>().Single(i=>((PriceRow)i.Tag!).Vehicle.Id==PriceTests.Civic.Id);
  await Pump(()=>Find<ListBox>(window,"PriceCandidates").Items.Cast<ListBoxItem>().Any(i=>((PriceCandidate)i.Tag!).VariantId==PriceTests.Civic.Id)&&Button(window,"Listeyi yenile").IsEnabled);
  Find<ListBox>(window,"PriceCandidates").SelectedIndex=0;Dispatcher.UIThread.RunJobs();Click(window,"Kaynağı onayla");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);Assert.Empty(await store.History(PriceTests.Civic.Id,PriceMarket.Guide));
  Click(window,"Kaynağı reddet");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);Assert.True((await store.Candidates(PriceTests.Civic.Id,PriceMarket.Guide)).Single().Rejected);window.Close();
 }
 [AvaloniaFact] public async Task PriceApprovalExplainsMissingEvidenceAndCanCompleteSourceThenConfirm(){
  if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HOTMIGRATOR_PRICE_TEST_DB")))return;
  var store=await PriceTests.Store();var v=PriceTests.Civic;
  var evidence=PriceWebSource.Parse("HWPriceGuide",PriceTests.Manual().Url,File.ReadAllText(Path.Combine(PriceTests.Fixture,"guide-civic-2026.html")),DateTimeOffset.UtcNow);
  await store.AddCandidate(v,PriceMarket.Guide,evidence);
  using var service=new PriceTrackingService(store,new PriceTests.ErrorSource());var window=new MainWindow(new NoImports(),()=>service);window.Show();Dispatcher.UIThread.RunJobs();Click(window,"Fiyat Takibi");
  await Pump(()=>Find<ListBox>(window,"PriceTable").ItemCount==17&&Button(window,"Listeyi yenile").IsEnabled);
  Find<ListBox>(window,"PriceTable").SelectedItem=Find<ListBox>(window,"PriceTable").Items.Cast<ListBoxItem>().Single(i=>((PriceRow)i.Tag!).Vehicle.Id==v.Id);
  await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);
  window.GetVisualDescendants().OfType<ComboBox>().Single(c=>c.Items.Cast<object>().Any(x=>x?.ToString()=="Yurt dışı rehber fiyatı · USD")).SelectedIndex=1;
  await Pump(()=>Find<ListBox>(window,"PriceCandidates").ItemCount==1&&Button(window,"Listeyi yenile").IsEnabled);
  Find<ListBox>(window,"PriceCandidates").SelectedIndex=0;Dispatcher.UIThread.RunJobs();Click(window,"Kaynağı onayla");
  await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);
  Assert.True(Find<Border>(window,"PriceFeedback").IsVisible);Assert.Contains("Onaylanamadı",Find<TextBlock>(window,"PriceFeedbackText").Text);Assert.Contains("Ürün kodu",Find<TextBlock>(window,"PriceFeedbackText").Text);Assert.Empty(await store.History(v.Id,PriceMarket.Guide));
  Click(window,"Kaynak bilgilerini tamamla");Dispatcher.UIThread.RunJobs();Assert.True(window.GetVisualDescendants().OfType<Expander>().Single().IsExpanded);
  Assert.Equal(evidence.Url,Find<TextBox>(window,"Price_url").Text);Assert.Equal("3",Find<TextBox>(window,"Price_amount").Text);Assert.Equal("",Find<TextBox>(window,"Price_sku").Text);Assert.Equal("",Find<TextBox>(window,"Price_wheels").Text);
  Assert.All(window.GetVisualDescendants().OfType<CheckBox>().Where(c=>c.Content is string text&&(text.StartsWith("Kaynakta")||text.StartsWith("Tekli;"))),c=>Assert.False(c.IsChecked));
  Click(window,"Kaydet ve onayla");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);
  var allErrors=Find<TextBlock>(window,"PriceFeedbackText").Text!;Assert.Contains("Ürün kodu",allErrors);Assert.Contains("Jant",allErrors);Assert.Contains("kartonetli",allErrors);Assert.Empty(await store.History(v.Id,PriceMarket.Guide));
  var verified=PriceTests.Manual();foreach(var (key,value) in new Dictionary<string,string>{{"product",verified.Product},{"sku",verified.Sku!},{"year","2026"},{"series",verified.Series!},{"color",verified.Color!},{"rarity",verified.Rarity!},{"wheels",verified.Wheels!},{"notes",verified.Notes}})Find<TextBox>(window,"Price_"+key).Text=value;
  foreach(var check in window.GetVisualDescendants().OfType<CheckBox>().Where(c=>c.Content is string text&&(text.StartsWith("Kaynakta")||text.StartsWith("Tekli;"))))check.IsChecked=true;
  Click(window,"Kaydet ve onayla");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);
  Assert.Contains("Onaylandı",Find<TextBlock>(window,"PriceFeedbackText").Text);Assert.DoesNotContain("ayrıca onay",Find<TextBlock>(window,"PriceFeedbackText").Text);Assert.Single(await store.History(v.Id,PriceMarket.Guide));Assert.Equal(PriceStatus.Approved,(await store.Rows()).Single(r=>r.Vehicle.Id==v.Id).Guide.Status);
  Assert.False(window.GetVisualDescendants().OfType<Expander>().Single().IsExpanded);
  Click(window,"Kaydet ve onayla");await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);Assert.Single(await store.History(v.Id,PriceMarket.Guide));
  var market=window.GetVisualDescendants().OfType<ComboBox>().Single(c=>c.Items.Cast<object>().Any(x=>x?.ToString()=="Yurt dışı rehber fiyatı · USD"));market.SelectedIndex=0;await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);
  Assert.Equal("",Find<TextBox>(window,"Price_url").Text);Assert.Equal("",Find<TextBox>(window,"Price_amount").Text);
  market.SelectedIndex=1;await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);Assert.Equal(evidence.Url,Find<TextBox>(window,"Price_url").Text);Assert.Equal("3",Find<TextBox>(window,"Price_amount").Text);window.Close();
 }
 [AvaloniaFact] public async Task PriceQuoteViewNeedsNoManualEntryOrApprovalAndKeepsApprovedPricesSeparate(){
  if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HOTMIGRATOR_PRICE_TEST_DB")))return;
  var store=await PriceTests.Store();var v=PriceTests.Civic;var e=PriceWebSource.Parse("DiecastTakip","https://diecasttakip.com/urun/hot-wheels-2018-honda-civic-type-r-yesil-1-64-jjk87-da23f9/",File.ReadAllText(Path.Combine(PriceTests.Fixture,"diecast-civic-2026.html")),DateTimeOffset.UtcNow);await store.AddCandidate(v,PriceMarket.Turkey,e);
  using var service=new PriceTrackingService(store,new PriceTests.ErrorSource());var setup=new NoImports();var window=new MainWindow(setup,()=>service);window.Show();Dispatcher.UIThread.RunJobs();
  // Do not use Click helper: this test intentionally exercises the default quote view.
  Button(window,"Fiyat Takibi").RaiseEvent(new RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));Dispatcher.UIThread.RunJobs();
  await Pump(()=>Find<ListBox>(window,"PriceTable").ItemCount==17&&Button(window,"Listeyi yenile").IsEnabled);
  Assert.Equal(0,Find<ComboBox>(window,"PriceView").SelectedIndex);Assert.False(Button(window,"Kaynağı onayla").IsVisible);Assert.False(window.GetVisualDescendants().OfType<Expander>().Single().IsVisible);
  var item=Find<ListBox>(window,"PriceTable").Items.Cast<ListBoxItem>().Single(i=>((PriceRow)i.Tag!).Vehicle.Id==v.Id);Assert.Contains("337,5 TL",string.Join(" ",((Control)item.Content!).GetLogicalDescendants().OfType<TextBlock>().Select(t=>t.Text)));Find<ListBox>(window,"PriceTable").SelectedItem=item;await Pump(()=>Button(window,"Listeyi yenile").IsEnabled);
  Find<ListBox>(window,"PriceCandidates").SelectedIndex=0;Dispatcher.UIThread.RunJobs();Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),t=>t.Text?.Contains("KATALOG  →  KAYNAK")==true);
  Assert.Empty(await store.History(v.Id,PriceMarket.Turkey));Assert.Null((await store.Rows()).Single(r=>r.Vehicle.Id==v.Id).Turkey.LastValid);
  Find<ComboBox>(window,"PriceView").SelectedIndex=1;Dispatcher.UIThread.RunJobs();item=Find<ListBox>(window,"PriceTable").Items.Cast<ListBoxItem>().Single(i=>((PriceRow)i.Tag!).Vehicle.Id==v.Id);Assert.DoesNotContain("337,5 TL",string.Join(" ",((Control)item.Content!).GetLogicalDescendants().OfType<TextBlock>().Select(t=>t.Text)));Assert.Equal(0,setup.Saves);Assert.Equal(0,setup.Loads);Assert.Equal(0,setup.Downloads);window.Close();
 }
 sealed class NoImports:CatalogSetupService {public int Loads,Saves,Downloads;public override Task<SetupEnvironment> InspectAsync(CancellationToken ct)=>Task.FromResult(new SetupEnvironment("Salt okunur kontrol",11979,null,null,[]));public override Task<List<SourceRecord>> LoadAsync(IProgress<string> p,CancellationToken ct){Loads++;throw new InvalidOperationException();}public override Task<int> SaveAsync(List<SourceRecord> r,CancellationToken ct){Saves++;throw new InvalidOperationException();}public override Task PreparePhotosAsync(IProgress<string> p,CancellationToken ct){Downloads++;throw new InvalidOperationException();}}
}
