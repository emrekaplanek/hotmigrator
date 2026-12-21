using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
namespace HotMigrator.Prices;

// Public HTML only. No cookies, browser impersonation, private APIs, challenge solving or account access.
public sealed class PriceWebSource : IPriceSource, IDisposable {
 readonly HttpClient http; readonly SemaphoreSlim gate=new(1); readonly Dictionary<string,string> robots=new();
 List<string>? turkeyProducts;
 DateTimeOffset last; public PriceWebSource(HttpMessageHandler? handler=null){http=handler is null?new(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}):new(handler);http.Timeout=TimeSpan.FromSeconds(18);http.DefaultRequestHeaders.UserAgent.ParseAdd("HotMigratorPricePilot/1.0");}
 public void Dispose(){http.Dispose();gate.Dispose();}
 public static bool RobotsAllows(string text,string path) {
  var groups=new List<(List<string> agents,List<(bool allow,string pattern)> rules)>();List<string> agents=[];List<(bool,string)> rules=[];bool hasRule=false;
  foreach(var raw in text.Split('\n')){var line=raw.Split('#')[0].Trim();var pair=line.Split(':',2);if(pair.Length!=2)continue;var key=pair[0].Trim().ToLowerInvariant();var value=pair[1].Trim();
   if(key=="user-agent"){if(hasRule){groups.Add((agents,rules));agents=[];rules=[];hasRule=false;}agents.Add(value.ToLowerInvariant());}
   else if(key is "allow" or "disallow"){hasRule=true;if(value.Length>0)rules.Add((key=="allow",value));}}
  groups.Add((agents,rules));var selected=groups.Where(g=>g.agents.Any(a=>a!="*"&&"hotmigratorpricepilot".Contains(a))).ToList();if(selected.Count==0)selected=groups.Where(g=>g.agents.Contains("*")).ToList();
  var matches=selected.SelectMany(g=>g.rules).Where(r=>Regex.IsMatch(path,"^"+Regex.Escape(r.pattern).Replace("\\*",".*").Replace("\\$","$"))).OrderByDescending(r=>r.pattern.Length).ThenByDescending(r=>r.allow).ToList();return matches.Count==0||matches[0].allow;
 }
 async Task<string> Fetch(Uri u,CancellationToken ct,bool robotsRequest=false) {
  if(!robotsRequest){if(!robots.TryGetValue(u.Host,out var policy)){policy=await Fetch(new Uri(u.GetLeftPart(UriPartial.Authority)+"/robots.txt"),ct,true);robots[u.Host]=policy;}if(!RobotsAllows(policy,u.PathAndQuery))throw new InvalidOperationException("robots.txt bu yolu otomatik okumaya kapatıyor; elle kontrol edin.");}
  await gate.WaitAsync(ct);try{var wait=TimeSpan.FromSeconds(1)-(DateTimeOffset.UtcNow-last);if(wait>TimeSpan.Zero)await Task.Delay(wait,ct);last=DateTimeOffset.UtcNow;
   using var response=await http.GetAsync(u,HttpCompletionOption.ResponseHeadersRead,ct);
   if((int)response.StatusCode is >=300 and <400)throw new InvalidOperationException("Kaynak yönlendirme yaptı; yeni URL elle incelenmeli.");
   if(response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests or HttpStatusCode.Unauthorized)throw new InvalidOperationException($"Kaynak erişimi kısıtlı (HTTP {(int)response.StatusCode}); engel aşılmadı.");
   response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>2_000_000)throw new InvalidOperationException("Kaynak sayfası pilot boyut sınırını aşıyor.");
   await using var stream=await response.Content.ReadAsStreamAsync(ct);using var buffer=new MemoryStream();var block=new byte[8192];int count;while((count=await stream.ReadAsync(block,ct))>0){if(buffer.Length+count>2_000_000)throw new InvalidOperationException("Kaynak boyut sınırı.");buffer.Write(block,0,count);}var html=System.Text.Encoding.UTF8.GetString(buffer.ToArray());
   if(!robotsRequest&&Regex.IsMatch(html,@"<title[^>]*>\s*(Just a moment|Access denied)|cf-chl-|captcha-container",RegexOptions.IgnoreCase))throw new InvalidOperationException("CAPTCHA/erişim kontrolü var; otomatik işlem durdu.");return html;
  }finally{gate.Release();}
 }
 public async Task<SourceSearch> Search(PriceVariant v,PriceMarket market,CancellationToken ct) {
  v.Validate();if(PriceRules.Excluded(v.Series))return new([],PriceStatus.Uncertain,"Katalog kaydı set/multipack; yalnız kartonetli tekli teklif uygundur.");
  var source=market==PriceMarket.Guide?"HWPriceGuide":"DiecastTakip";var host=market==PriceMarket.Guide?"hwpriceguide.com":"diecasttakip.com";
  var path=market==PriceMarket.Guide?"/search/?q=":"/modeller/?q=";
  try{
   var urls=new List<string>();
   if(market==PriceMarket.Turkey){
    // The public HTML list is unfiltered server-side. Discover only selected SKUs
    // from the site's advertised public sitemap; never call its /api/ routes.
    if(turkeyProducts is null){
     using var reader=XmlReader.Create(new StringReader(await Fetch(new Uri("https://diecasttakip.com/sitemap.xml"),ct)),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
     turkeyProducts=XDocument.Load(reader).Descendants().Where(n=>n.Name.LocalName=="loc").Select(n=>n.Value.Trim()).Where(url=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.Host=="diecasttakip.com"&&u.AbsolutePath.StartsWith("/urun/",StringComparison.Ordinal)).Distinct().ToList();
    }
    if(!string.IsNullOrWhiteSpace(v.Sku))urls=turkeyProducts.Where(url=>Regex.IsMatch(new Uri(url).AbsolutePath,@"(?:^|[-/])"+Regex.Escape(v.Sku)+@"(?:[-/]|$)",RegexOptions.IgnoreCase)).Take(8).ToList();
   }
   else foreach(var term in new[]{v.Sku,v.Title+" 2026"}){
    var search=new Uri("https://"+host+path+Uri.EscapeDataString(term));var doc=await new HtmlParser().ParseDocumentAsync(await Fetch(search,ct),ct);
    urls=doc.QuerySelectorAll("a[href]").Where(a=>PriceRules.N(a.TextContent).Contains(PriceRules.N(v.Title))||PriceRules.N(a.TextContent).Contains(PriceRules.N(v.Sku))).Select(a=>new Uri(search,a.GetAttribute("href")!)).Where(u=>u.Host==host&&u.AbsolutePath.StartsWith(market==PriceMarket.Guide?"/item/":"/urun/",StringComparison.Ordinal)&&u.AbsolutePath.Length>8)
     .Where(u=>market!=PriceMarket.Guide||u.AbsolutePath.Contains("2026",StringComparison.Ordinal)).Select(u=>u.GetLeftPart(UriPartial.Path)).Distinct().Take(8).ToList();
    if(urls.Count>0)break;
   }
   var candidates=new List<PriceEvidence>();var errors=new List<string>();foreach(var url in urls){try{var u=PriceRules.ValidateUrl(market,source,url);var html=await Fetch(u,ct);var evidence=Parse(source,url,html,DateTimeOffset.UtcNow);if((evidence.ReleaseYear==2026||evidence.ReleaseYear is null)&&!PriceRules.Excluded(evidence.Product))candidates.Add(evidence);}catch(Exception ex)when(ex is not OperationCanceledException){errors.Add(ex.Message);}}
   if(candidates.Count>0)return new(candidates,PriceStatus.Pending,$"{candidates.Count} aday; ilk sonuç bağlanmadı. Kimlik/ambalaj ve fiyat onayı gerekli.");
   if(errors.Count>0)return new([],PriceStatus.SourceError,string.Join("; ",errors.Distinct()));
   return new([],PriceStatus.Uncertain,market==PriceMarket.Turkey?"DiecastTakip kamuya açık ürün adreslerinde bu kod için uygun aday doğrulanamadı. Akakçe otomatik erişimi doğrulanmadı; elle kontrol edebilirsiniz.":"2026 için kamuya açık aday doğrulanamadı. Giriş/ödeme duvarı aşılmaz; elle URL ve doğrulanmış tutar girebilirsiniz.");
  }catch(Exception ex)when(ex is not OperationCanceledException){return new([],PriceStatus.SourceError,ex.Message+" Elle kontrol kullanılabilir.");}
 }
 public async Task<PriceEvidence> Read(PriceCandidate c,CancellationToken ct) {
  if(c.Evidence.Source=="Akakçe")throw new InvalidOperationException("Akakçe otomatik okuyucusu bu pilotta doğrulanmadı; elle yeniden kontrol edin.");
  var url=PriceRules.ValidateUrl(c.Market,c.Evidence.Source,c.Evidence.Url);return Parse(c.Evidence.Source,c.Evidence.Url,await Fetch(url,ct),DateTimeOffset.UtcNow);
 }
 public static PriceEvidence Parse(string source,string url,string html,DateTimeOffset at) {
  var doc=new HtmlParser().ParseDocument(html);var title=Regex.Replace(doc.QuerySelector("h1")?.TextContent??"",@"\s+"," ").Trim();
  string Visible(AngleSharp.Dom.INode node)=>node.NodeType==AngleSharp.Dom.NodeType.Text?node.TextContent+" ":node.NodeName is "SCRIPT" or "STYLE" or "NOSCRIPT"?"":string.Concat(node.ChildNodes.Select(Visible));
  var text=WebUtility.HtmlDecode(doc.Body is null?"":Visible(doc.Body));text=Regex.Replace(text,@"\s+"," ");
  // Ignore other vehicles, reviews, footer and price-history rows when interpreting identity or guide value.
  var h=text.IndexOf(title,StringComparison.Ordinal);if(h>=0)text=text[h..];var end=new[]{text.IndexOf("## Reviews",StringComparison.Ordinal),text.IndexOf("More 2026",StringComparison.Ordinal),text.IndexOf("Collector opinions",StringComparison.Ordinal)}.Where(x=>x>0).DefaultIfEmpty(text.Length).Min();text=text[..end];
  string? Field(string label,string next){var m=Regex.Match(text,label+@"\s*:\s*(.*?)\s*(?="+next+@"\s*:|$)",RegexOptions.IgnoreCase);return m.Success?m.Groups[1].Value.Trim():null;}
  string? sku=Field("(?:SKU|Product code|Ürün kodu)","Year|Color|Sub Series|Renk|Seri|Katalog yılı");
  int? year=null;var y=Regex.Match(text,source=="HWPriceGuide"?@"\bYear\s*:\s*([0-9]{4})\b":@"(?:Katalog çıkış yılı|Katalog yılı|Çıkış yılı|Release year)\s*:\s*([0-9]{4})\b",RegexOptions.IgnoreCase);if(y.Success)year=int.Parse(y.Groups[1].Value,CultureInfo.InvariantCulture);
  var color=Field("Color","Sub Series|Case|Number");var series=Field("Sub Series","Sub Series Number|Case|Number");
  decimal? amount=null;string currency=source=="HWPriceGuide"?"USD":"TRY";
  if(source=="HWPriceGuide"){
   var m=Regex.Match(text,@"Guide price\s*\$\s*([0-9]+(?:\.[0-9]{1,2})?)",RegexOptions.IgnoreCase);if(m.Success&&decimal.TryParse(m.Groups[1].Value,NumberStyles.Number,CultureInfo.InvariantCulture,out var price))amount=price;
   title=Regex.Replace(title,@"^Hot Wheels 2026 (?:Mainline|Premium|Silver Label|Silver)\s+", "",RegexOptions.IgnoreCase);title=Regex.Replace(title,@"\s+Price Guide$", "",RegexOptions.IgnoreCase);title=Regex.Replace(title,@"\s+\([^)]*\)$", "");
  }
  bool? inStock=null;string? priceDate=null;
  if(source=="DiecastTakip"){
   // Only the primary product's public offer metadata and current price card;
   // never read historical chart values or similar-product prices.
   foreach(var script in doc.QuerySelectorAll("script[type='application/ld+json']"))try{
    using var json=JsonDocument.Parse(script.TextContent);
    IEnumerable<JsonElement> Nodes(JsonElement n){if(n.ValueKind==JsonValueKind.Array)return n.EnumerateArray().SelectMany(Nodes);if(n.ValueKind==JsonValueKind.Object&&n.TryGetProperty("@graph",out var g))return Nodes(g);return [n];}
    foreach(var n in Nodes(json.RootElement)){
     if(n.ValueKind!=JsonValueKind.Object||!n.TryGetProperty("@type",out var type)||type.ToString()!="Product"||!n.TryGetProperty("name",out var name)||PriceRules.N(name.GetString())!=PriceRules.N(title))continue;
     if(n.TryGetProperty("sku",out var code))sku=code.ToString();
     if(!n.TryGetProperty("offers",out var offer)||offer.ValueKind!=JsonValueKind.Object||!offer.TryGetProperty("priceCurrency",out var cur)||cur.GetString()!="TRY")continue;
     JsonElement pr;
     if(offer.TryGetProperty("price",out pr)&&decimal.TryParse(pr.ToString(),NumberStyles.Number,CultureInfo.InvariantCulture,out var direct))amount=direct;
     else if(offer.TryGetProperty("@type",out var offerType)&&offerType.GetString()=="AggregateOffer"&&offer.TryGetProperty("offerCount",out var count)&&int.TryParse(count.ToString(),out var qty)&&qty>0&&offer.TryGetProperty("lowPrice",out pr)&&decimal.TryParse(pr.ToString(),NumberStyles.Number,CultureInfo.InvariantCulture,out var low))amount=low;
    }
   }catch(JsonException){}
   var priceBox=doc.QuerySelector(".fiyat-kutu");
   var shown=priceBox?.QuerySelector(".buyuk-fiyat")?.TextContent.Trim();
   if(shown is not null&&Regex.IsMatch(shown,@"^[0-9.]+(?:,[0-9]{1,2})?\s*TL$")){
    var number=shown.Replace("TL","").Trim();
    if(decimal.TryParse(number,NumberStyles.Number,CultureInfo.GetCultureInfo("tr-TR"),out var displayed))amount=amount is null||amount==displayed?displayed:null;
   }
   priceDate=priceBox?.QuerySelector(".fiyat-ust .soluk")?.TextContent.Trim();
   var stock=doc.QuerySelectorAll(".ozellik div").FirstOrDefault(n=>n.QuerySelector("dt")?.TextContent.Trim()=="Mağaza")?.QuerySelector("dd")?.TextContent;
   if(stock is not null){var stockCount=Regex.Match(stock,@"([0-9]+)\s*mağazada\s+stokta");if(stockCount.Success)inStock=int.Parse(stockCount.Groups[1].Value,CultureInfo.InvariantCulture)>0;else if(Regex.IsMatch(stock,"stokta yok|stok yok|tükendi",RegexOptions.IgnoreCase))inStock=false;}
   if(string.IsNullOrWhiteSpace(sku)){
    var codes=Regex.Matches(title.ToUpperInvariant(),@"(?<![A-Z0-9])[A-Z]{3}[0-9]{2}(?![A-Z0-9])").Select(m=>m.Value).Distinct().ToList();if(codes.Count==1)sku=codes[0];
   }
  }
  var notes=amount is null?"Kamuya açık ürün tutarı doğrulanamadı; üyelik/duvar aşılmadı.":"Kamuya açık sayfada tutar okundu; kimlik ve açılmamış kartonetli tekli koşulları ayrıca doğrulanmalı.";
  if(priceDate is not null)notes+=" Kaynağın fiyat başlığı: "+priceDate+". Gözlem zamanı sayfanın kontrol zamanıdır.";
  return new(source,url,title,sku,year,series,color,null,null,null,null,inStock,amount,currency,at,"Automatic",notes);

 }
}
public class PriceTrackingService : IDisposable {
 protected readonly PriceStore store; readonly IPriceSource source; public string Target=>store.Target;
 public PriceTrackingService(PriceStore store,IPriceSource source){this.store=store;this.source=source;}
 public static PriceTrackingService FromEnvironment(){
  var cs=Environment.GetEnvironmentVariable("HOTMIGRATOR_PRICE_DB");
  // Normal desktop launcher supplies the catalog connection. Reuse only its local connection
  // settings, changing the database BEFORE creating a PriceStore; never initialize here.
  if(string.IsNullOrEmpty(cs)&&Environment.GetEnvironmentVariable("HOTMIGRATOR_DB") is {Length:>0} catalog){var b=new Npgsql.NpgsqlConnectionStringBuilder(catalog){Database="hotmigrator_prices_test"};cs=b.ConnectionString;}
  if(string.IsNullOrEmpty(cs))throw new InvalidOperationException("Fiyat pilotu hazırlanmadı. scripts/price-pilot.py prepare komutunu çalıştırın. Canlı veritabanı kullanılmaz.");
  return new(new PriceStore(cs),new PriceWebSource());
 }
 public virtual Task<List<PriceRow>> Load(CancellationToken ct)=>store.Rows(ct);
 public virtual Task<List<PriceCandidate>> Candidates(Guid v,PriceMarket market,CancellationToken ct)=>store.Candidates(v,market,ct);
 public Task<List<PriceCandidate>> AllCandidates(CancellationToken ct)=>store.Candidates(ct:ct);
 public virtual Task<List<PricePoint>> History(Guid v,PriceMarket market,CancellationToken ct)=>store.History(v,market,ct);
 public virtual Task Search(IReadOnlyList<PriceVariant> selected,IProgress<string>? progress,CancellationToken ct)=>SearchMarkets(selected,Enum.GetValues<PriceMarket>(),progress,ct);
 public Task SearchMarket(IReadOnlyList<PriceVariant> selected,PriceMarket market,IProgress<string>? progress,CancellationToken ct)=>SearchMarkets(selected,[market],progress,ct);
 async Task SearchMarkets(IReadOnlyList<PriceVariant> selected,IReadOnlyList<PriceMarket> markets,IProgress<string>? progress,CancellationToken ct){
  if(selected.Count is <1 or >20||selected.Select(v=>v.Id).Distinct().Count()!=selected.Count)throw new InvalidOperationException("1–20 farklı 2026 varyant seçin.");
  foreach(var v in selected){v.Validate();foreach(var market in markets){progress?.Report(v.Title+" · "+market);var result=await source.Search(v,market,ct);
    foreach(var e in result.Candidates)await store.AddCandidate(v,market,e,ct);
    // Candidate discovery must never undo an explicit source approval. Only
    // Refresh rechecks that approved URL and can change its current price status.
    if(!(await store.Candidates(v.Id,market,ct)).Any(c=>c.Approved&&!c.Rejected))await store.Mark(v.Id,market,result.Status,result.Message,ct);}}
 }
 public virtual async Task SaveManual(PriceVariant v,PriceMarket market,PriceEvidence e,CancellationToken ct){if(e.Mode!="Manual")throw new InvalidOperationException("Elle giriş yöntemi gerekli.");await store.AddCandidate(v,market,e,ct);await store.Mark(v.Id,market,PriceStatus.Pending,"Elle girilen kaynak onay bekliyor.",ct);}
 public async Task SaveAndApprove(PriceVariant v,PriceMarket market,PriceEvidence e,CancellationToken ct){
  if(e.Mode!="Manual")throw new InvalidOperationException("Elle doğrulama gerekli.");
  var problems=PriceRules.Problems(v,market,e);if(problems.Count>0)throw new InvalidOperationException(string.Join("\n",problems));
  await SaveManual(v,market,e,ct);
  var candidate=(await store.Candidates(v.Id,market,ct)).Single(c=>c.Evidence.Url==e.Url);
  await store.Decide(v,candidate,true,ct);
 }
 public virtual Task MarkNotFound(PriceVariant v,PriceMarket market,CancellationToken ct)=>store.Mark(v.Id,market,PriceStatus.NotFound,"Kullanıcı bu pazarda uygun 2026 teklifi bulamadı; önceki fiyat varsa tarihsel olarak korunur.",ct);
 public virtual Task Decide(PriceVariant v,PriceCandidate c,bool approve,CancellationToken ct)=>store.Decide(v,c,approve,ct);
 public virtual async Task Refresh(IProgress<string>? progress,CancellationToken ct){
  var variants=(await store.Variants(ct)).ToDictionary(v=>v.Id);foreach(var c in (await store.Candidates(ct:ct)).Where(c=>c.Approved&&!c.Rejected)){
   progress?.Report(c.Evidence.Url);PriceEvidence? e=null;string? error=null;try{e=await source.Read(c,ct);}catch(Exception ex)when(ex is not OperationCanceledException){error=ex.Message;}
   await store.Refreshed(variants[c.VariantId],c,e,error,ct);}
 }
 public void Dispose(){if(source is IDisposable d)d.Dispose();}
}
