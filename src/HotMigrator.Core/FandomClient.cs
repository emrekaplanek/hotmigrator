using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;

namespace HotMigrator;

public sealed record FandomSource(string Page, string Segment, string Series, int? Year = null, long? BaselineRevision = null);
public sealed record FandomPageResult(string Page, long Revision, int Records, int MissingPhotos, int SkippedRows);
public sealed record FandomSnapshot(List<SourceRecord> Records, List<FandomPageResult> Pages);

public sealed class FandomClient(HttpClient http, string? cacheDirectory = null)
{
 public const string Repository = "hotwheels.fandom.com";
 public const string Api = "https://hotwheels.fandom.com/api.php";
 public static readonly FandomSource[] Sources = [
  ..Enumerable.Range(2010,5).Select((y,i) => new FandomSource($"List of {y} Hot Wheels","Mainline","Mainline",y,new long[]{815649,824207,778347,790643,824210}[i])),
  new("2010 Hot Wheels Garage","Premium","Hot Wheels Garage",2010,807640),
  new("2011 Hot Wheels Garage","Premium","Hot Wheels Garage",2011,818490),
  new("Dragstrip Demons","Premium","Dragstrip Demons",null,807648),
  new("Speed Machines (2010)","Premium","Speed Machines",2010,824084),
  new("Hot Wheels Delivery","Premium","Hot Wheels Delivery",null,824082),
  new("Vintage Racing Series (2011)","Premium","Vintage Racing",2011,797035),
  new("Hot Wheels Racing Series (2012)","Premium","Hot Wheels Racing",2012,777192),
  new("Nostalgic Brands","Premium","Nostalgic Brands",null,798356),
  new("2012 Hot Wheels Boulevard","Premium","Hot Wheels Boulevard",2012,818320),
  new("2013 Hot Wheels Boulevard","Premium","Hot Wheels Boulevard",2013,699818),
  new("2013 Pop Culture","Premium","Pop Culture",2013,811399),
  new("2014 Pop Culture","Premium","Pop Culture",2014,783625),
  new("2013 Retro Entertainment","Premium","Retro Entertainment",2013,820644),
  new("2014 Hot Wheels Entertainment","Premium","Hot Wheels Entertainment",2014,710426),
  // Compatibility groups for the existing catalog; these were not named Silver in 2010.
  new("The Hot Ones (2011)","Silver","The Hot Ones",null,826941),
  new("Flying Customs Series (2013)","Silver","Flying Customs",2013,774708),
  new("Cool Classics","Silver","Cool Classics",null,709071),
  new("Fast & Furious Series","Silver","Fast & Furious",null,812768),
  new("Cars of the Decades Series","Silver","Cars of the Decades",null,808133),
  new("Batman Vehicles Then and Now Series (2012)","Silver","Batman Vehicles Then and Now",2012,805527),
  new("HW Road Trippin' Series","Silver","HW Road Trippin'",null,815751)
 ];

 public async Task<FandomSnapshot> LoadAsync(IProgress<string>? progress = null, CancellationToken ct = default, bool refresh = false)
 {
  var records = new List<SourceRecord>(); var pages = new List<FandomPageResult>();
  foreach (var source in Sources)
  {
   ct.ThrowIfCancellationRequested(); progress?.Report($"Fandom: {source.Page}");
   var json = await ReadPageAsync(source,refresh,ct);
   var parsed = Parse(source,json);
   if(parsed.Records.Count == 0) throw new InvalidDataException($"{source.Page}: 2010–2014 kaydı bulunamadı. Eksik kaynakla içe aktarma durduruldu.");
   records.AddRange(parsed.Records); pages.AddRange(parsed.Pages);
  }
  return new(records.DistinctBy(r => (r.Repository,r.Path,r.Id)).ToList(),pages);
 }

 async Task<string> ReadPageAsync(FandomSource source, bool refresh, CancellationToken ct)
 {
  var page=source.Page;
  var file = cacheDirectory == null ? null : Path.Combine(cacheDirectory,Hash(page)+".json");
  if (!refresh && file != null && File.Exists(file)) {
   var cached=await File.ReadAllTextAsync(file,ct);
   try {if(source.BaselineRevision==null||JsonNode.Parse(cached)?["parse"]?["revid"]?.GetValue<long>()==source.BaselineRevision)return cached;}
   catch(Exception ex) when(ex is System.Text.Json.JsonException or InvalidOperationException) { /* Refetch a damaged cache; never import partial content. */ }
  }
  // Read the public MediaWiki API instead of scraping the browser page (which can return 403).
  var identity=!refresh && source.BaselineRevision is {} revision ? "oldid="+revision.ToString(CultureInfo.InvariantCulture) : "page="+Uri.EscapeDataString(page.Replace(' ','_'));
  var url = Api + "?action=parse&"+identity+"&prop=text%7Crevid&redirects=1&format=json";
  using var response = await http.GetAsync(url,ct);
  if (!response.IsSuccessStatusCode)
   throw new HttpRequestException($"Fandom API HTTP {(int)response.StatusCode}: {page}. İstek durduruldu.",null,response.StatusCode);
  var json = await response.Content.ReadAsStringAsync(ct);
  var root = JsonNode.Parse(json)?.AsObject();
  if(root?["error"] != null || root?["parse"]?["text"]?["*"] == null)
   throw new InvalidDataException($"Fandom API sayfayı döndürmedi: {page}");
  if(!refresh && source.BaselineRevision is {} expected && root["parse"]?["revid"]?.GetValue<long>()!=expected)
   throw new InvalidDataException($"Fandom kaynak revizyonu uyuşmuyor: {page}");
  if(file != null) { Directory.CreateDirectory(cacheDirectory!); var temp=file+"."+Guid.NewGuid()+".tmp"; try { await File.WriteAllTextAsync(temp,json,ct); File.Move(temp,file,true); } finally { File.Delete(temp); } }
  return json;
 }

 public static FandomSnapshot Parse(FandomSource source, string json)
 {
  var root = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidDataException("Fandom JSON boş.");
  var page = root["parse"] ?? throw new InvalidDataException("Fandom sayfası bulunamadı: "+source.Page);
  var title=page["title"]!.GetValue<string>(); var revision=page["revid"]!.GetValue<long>();
  var doc = new HtmlParser().ParseDocument(page["text"]!["*"]!.GetValue<string>());
  var records = new List<SourceRecord>(); int skipped=0; var headings=new SortedDictionary<int,string>();
  foreach(var element in doc.QuerySelectorAll("h2,h3,h4,h5,h6,table"))
  {
   if(element.LocalName != "table")
   {
    int level=int.Parse(element.LocalName[1..],CultureInfo.InvariantCulture);
    foreach(var key in headings.Keys.Where(k=>k>=level).ToList()) headings.Remove(key);
    headings[level]=Text(element); continue;
   }
   if(element.ParentElement?.Closest("table") != null) continue;
   var grid=Expand(element); if(grid.Count<2)continue;
   var header=grid[0].Select(c=>Key(c == null ? "" : Text(c))).ToArray();
   int model=Find(header,"modelname","castingname","casting"); if(model<0)continue;
   var scope=string.Join(" / ",headings.Values);
   int? year=source.Year;
   // A nested theme heading does not erase its parent year. Heading years override page defaults.
   foreach(var heading in headings.Values.Reverse()) {
    var years=Regex.Matches(heading,@"\b(19|20)\d{2}\b").Select(m=>int.Parse(m.Value,CultureInfo.InvariantCulture)).Distinct().ToArray();
    if(years.Length==1) {year=years[0];break;}
   }
   foreach(var cells in grid.Skip(1))
   {
    string? Get(params string[] names) { var i=Find(header,names);return i<0||i>=cells.Count||cells[i]==null ? null : Text(cells[i]!); }
    var name=model<cells.Count && cells[model]!=null ? Text(cells[model]!) : "";
    if(string.IsNullOrWhiteSpace(name)||Key(name)==header[model])continue;
    var rowYear=Get("year"); int? release=year;
    if(rowYear!=null)release=int.TryParse(rowYear,out var ry)?ry:null;
    if(release is not (>=2010 and <=2014)) { skipped++;continue; }
    var images = new JsonArray();
    for(int i=0;i<Math.Min(header.Length,cells.Count);i++)
     if(header[i].Contains("photo")||header[i] is "modelcar")
      foreach(var link in cells[i]?.QuerySelectorAll("a[href]").ToArray() ?? [])
       if(IsImage(link.GetAttribute("href"),out var image) && !images.Any(n=>n!.GetValue<string>()==image))images.Add(image);
    var raw = new JsonObject(); foreach(var field in CatalogFields.Selected)raw[field]=null;
    var sku=Get("toy","toy#","toynumber");
    if(sku is "" or "N/A" or "n/a" or "—" or "-")sku=null;
    var series=source.Segment=="Mainline" ? Get("series") : source.Series;
    raw["title"]=name;raw["sku"]=sku;raw["release_year"]=release.Value;
    var catalogSegment=source.Segment=="Silver"?"Silver Series":source.Segment;
    raw["segment"]=catalogSegment;raw["assortment"]=catalogSegment;raw["series_name"]=series;
    raw["mainline_index"]=Get("col","col#","collection#");raw["series_index"]=Get("series#","#inseries");
    raw["body_color"]=Get("bodycolor","color");raw["wheel_types"]=Get("wheeltype","wheelstype");
    raw["country_of_origin"]=Get("country");raw["interior_colors"]=Get("interiorcolor");
    // Split material only when explicitly supplied, never infer it from a product group.
    var baseValue=Get("basecolortype","basecolor/type");
    if(baseValue!=null) {
     var parts=Regex.Split(baseValue,@"\s*/\s*");
     if(parts.Length==2){raw["base_color"]=parts[0];raw["base_material"]=parts[1];}
    } else raw["base_color"]=Get("basecolor");
    raw["images"]=images;
    var columns=new JsonObject();for(int i=0;i<Math.Min(header.Length,cells.Count);i++)if(cells[i]!=null)columns[header[i]]=Text(cells[i]!);
    // A code is not a variant key. Keep every distinct source description/photo separate.
    // Image identity ignores revision/thumbnail suffixes, so URL refreshes do not change the key.
    var signature = new JsonObject { ["year"]=release.Value,["segment"]=source.Segment,["columns"]=columns.DeepClone(),
     ["photo_keys"]=new JsonArray(images.Select(n=>(JsonNode?)JsonValue.Create(ImageKey(n!.GetValue<string>()))).ToArray()) };
    raw["id"]="fandom-"+Hash(signature.ToJsonString());
    var metadata=new JsonObject { ["source_page"]=title,["revision"]=revision,["section"]=scope,["source_columns"]=columns,
     ["classification"]="HotMigrator compatibility group; original series retained",["license_url"]="https://www.fandom.com/licensing",
     ["photo_rights_verified"]=false };
    var record=new SourceRecord(title.Replace(' ','_'),raw,metadata,Repository,revision.ToString(CultureInfo.InvariantCulture),
     "https://hotwheels.fandom.com/wiki/"+Uri.EscapeDataString(title.Replace(' ','_'))+"?oldid="+revision);
    Validate(record);records.Add(record);
   }
  }
  records=records.DistinctBy(r=>r.Id).ToList();
  return new(records,[new(title,revision,records.Count,records.Count(r=>r.Raw["images"]!.AsArray().Count==0),skipped)]);
 }

 // Expand rowspans/colspans before reading columns. Shared SKUs must not shift into adjacent fields.
 static List<List<IElement?>> Expand(IElement table)
 {
  var result=new List<List<IElement?>>(); var pending=new Dictionary<int,(IElement Cell,int Remaining)>();
  foreach(var tr in table.QuerySelectorAll("tr").Where(r=>r.Closest("table")==table))
  {
   var row=new Dictionary<int,IElement>();
   foreach(var (col,entry) in pending.ToArray()) {row[col]=entry.Cell;if(entry.Remaining==1)pending.Remove(col);else pending[col]=(entry.Cell,entry.Remaining-1);}
   int x=0;
   foreach(var cell in tr.Children.Where(c=>c.LocalName is "td" or "th")) {
    while(row.ContainsKey(x))x++;
    var colspan=int.TryParse(cell.GetAttribute("colspan"),out var c)?Math.Clamp(c,1,100):1;
    var rowspan=int.TryParse(cell.GetAttribute("rowspan"),out var r)?Math.Clamp(r,1,5000):1;
    for(int i=0;i<colspan;i++) {row[x]=cell;if(rowspan>1)pending[x]=(cell,rowspan-1);x++;}
   }
   if(row.Count>0)result.Add(Enumerable.Range(0,row.Keys.Max()+1).Select(i=>row.GetValueOrDefault(i)).ToList());
  }
  return result;
 }
 static int Find(string[] headers, params string[] names)=>Array.FindIndex(headers,h=>names.Any(n=>h==Key(n)));
 static string Key(string s)=>Regex.Replace(s.ToLowerInvariant(),@"[^a-z0-9#]","");
 static string Text(IElement element) {
  var clone=(IElement)element.Clone(true);
  foreach(var e in clone.QuerySelectorAll("script,style,sup,.mw-editsection"))e.Remove();
  foreach(var e in clone.QuerySelectorAll("br"))e.Replace(clone.Owner!.CreateTextNode(" / "));
  return Regex.Replace(clone.TextContent.Replace('\u200b',' ').Replace('\u00a0',' '),@"\s+"," ").Trim();
 }
 static string Hash(string s)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
 public static string ImageKey(string s) { var u=new Uri(s);return Uri.UnescapeDataString(u.AbsolutePath.Split("/revision/")[0]); }
 public static bool IsImage(string? value, out string url) {
  url="";
  if(!Uri.TryCreate(value,UriKind.Absolute,out var u)||u.Scheme!="https"||u.Host!="static.wikia.nocookie.net"||!u.AbsolutePath.StartsWith("/hotwheels/images/",StringComparison.Ordinal))return false;
  if(!Regex.IsMatch(u.AbsolutePath,@"\.(jpg|jpeg|png|webp)(/revision/|$)",RegexOptions.IgnoreCase)||Regex.IsMatch(u.AbsolutePath,@"no[_ -]?(image|photo)|image[_ -]?needed|placeholder",RegexOptions.IgnoreCase))return false;
  url=u.GetLeftPart(UriPartial.Path).Split("/revision/")[0]+"/revision/latest";
  return true;
 }
 public static void Validate(SourceRecord record) {
  if(record.Repository!=Repository || record.Raw["release_year"]?.GetValue<int>() is not (>=2010 and <=2014)
   || record.Raw["segment"]?.GetValue<string>() is not ("Mainline" or "Premium" or "Silver Series")
   || !record.Id.StartsWith("fandom-",StringComparison.Ordinal) || string.IsNullOrWhiteSpace(record.Revision)
   || !Uri.TryCreate(record.SourceUrl,UriKind.Absolute,out var url)||url.Scheme!="https"||url.Host!=Repository)
   throw new InvalidDataException("Fandom kaydı kaynak/yıl/kategori doğrulamasını geçemedi.");
  foreach(var image in record.Raw["images"]?.AsArray() ?? [])if(!IsImage(image?.GetValue<string>(),out _))throw new InvalidDataException("Fandom fotoğraf adresi geçersiz.");
 }
}
