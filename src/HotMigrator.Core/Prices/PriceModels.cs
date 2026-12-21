using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace HotMigrator.Prices;

public enum PriceMarket { Turkey, Guide }
public enum PriceStatus { Pending, Approved, NotFound, Uncertain, SourceError }
public sealed record PriceVariant(Guid Id, string Title, string Sku, string Series, string Color, string Wheels, string Segment, string? Rarity, int ReleaseYear) {
 public string Variant => $"{Color} · {Wheels} · {Rarity ?? "Normal"}";
 public void Validate() { if(ReleaseYear!=2026 || Id==Guid.Empty) throw new InvalidOperationException("Fiyat pilotu yalnız katalog çıkış yılı 2026 olan kalıcı varyantları kullanır."); }
 public static PriceVariant From(Guid id, JsonElement c) {
  string S(string k)=>c.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
  return new(id,S("title"),S("sku"),S("series_name"),S("body_color"),S("wheel_types"),S("segment"),string.IsNullOrEmpty(S("rarity"))?null:S("rarity"),c.GetProperty("release_year").GetInt32());
 }
}
public sealed record PriceEvidence(string Source, string Url, string Product, string? Sku, int? ReleaseYear,
 string? Series, string? Color, string? Rarity, bool? Carded, bool? Unopened, bool? Single,
 bool? InStock, decimal? Amount, string Currency, DateTimeOffset ObservedAt, string Mode, string Notes,
 bool AkakceFallback = false, string? Wheels = null) {
 public string Identity => PriceRules.Hash(JsonSerializer.Serialize(new { Source, Url, Product, Sku, ReleaseYear, Series, Color, Rarity, Wheels, Carded, Unopened, Single }));
}
public sealed record PriceCandidate(Guid Id, Guid VariantId, PriceMarket Market, PriceEvidence Evidence,
 PriceStatus Status, bool Approved, bool Rejected, string? ApprovedIdentity, string Message, DateTimeOffset CheckedAt);
public sealed record PricePoint(decimal Amount, string Currency, string Source, string Url, DateTimeOffset Time, string Kind, string Mode);
public sealed record PriceCell(PriceStatus Status, PricePoint? LastValid, DateTimeOffset? CheckedAt, string Message, int PendingPricedSources=0) {
 public bool Stale => LastValid is not null && (Status!=PriceStatus.Approved || CheckedAt>LastValid.Time);
 public string Display => LastValid is null?"—":$"{LastValid.Amount.ToString("0.##",CultureInfo.GetCultureInfo("tr-TR"))} {(LastValid.Currency=="TRY"?"TL":LastValid.Currency)}"+(Stale?" · eski":"");
}
public sealed record PriceRow(PriceVariant Vehicle, PriceCell Turkey, PriceCell Guide) {
 public string Checked => (new[]{Turkey.CheckedAt,Guide.CheckedAt}.Max())?.ToLocalTime().ToString("dd.MM.yyyy HH:mm")??"—";
}
public sealed record SourceSearch(IReadOnlyList<PriceEvidence> Candidates, PriceStatus Status, string Message);
public interface IPriceSource {
 Task<SourceSearch> Search(PriceVariant vehicle, PriceMarket market, CancellationToken ct);
 Task<PriceEvidence> Read(PriceCandidate candidate, CancellationToken ct);
}
public static class PriceRules {
 public static string Hash(string text)=>Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
 public static string N(string? text)=>Regex.Replace((text??"").Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[^\p{L}\p{N}]+"," ").Trim();
 public static string StatusText(PriceStatus s)=>s switch {PriceStatus.Pending=>"Onay bekliyor",PriceStatus.Approved=>"Onaylı",PriceStatus.NotFound=>"Bulunamadı",PriceStatus.Uncertain=>"Belirsiz",_=>"Kaynak hatası"};
 public static string Currency(PriceMarket market)=>market==PriceMarket.Turkey?"TRY":"USD";
 public static string Kind(PriceMarket market)=>market==PriceMarket.Turkey?"StoreOffer":"GuideValue";
 public static bool Excluded(string text)=>Regex.IsMatch(N(text),@"\b(loose|kartonetsiz|açılmış|acilmis|lot|koli|random|rastgele|multipack|çoklu|coklu|protector|koruma|bundle|[2-9] pack|seti|set|taşıyıcı|tasiyici)\b",RegexOptions.IgnoreCase);
 public static string? Problem(PriceVariant v, PriceMarket market, PriceEvidence e)=>Problems(v,market,e).FirstOrDefault();
 public static IReadOnlyList<string> Problems(PriceVariant v,PriceMarket market,PriceEvidence e) {
  var problems=new List<string>();
  v.Validate(); ValidateUrl(market,e.Source,e.Url);
  if(Excluded(e.Product)||Excluded(e.Notes)||Excluded(v.Series))problems.Add("Set/lot/kartonetsiz/rastgele veya ek ürünlü teklif kapsam dışı.");
  if(e.ReleaseYear!=2026)problems.Add("Katalog çıkış yılı 2026 kaynakta doğrulanmadı; üretim/telif yılı kabul edilmez.");
  if(N(e.Sku)!=N(v.Sku)||string.IsNullOrWhiteSpace(v.Sku))problems.Add("Ürün kodu eşleşmedi veya kaynakta yok.");
  if(!N(e.Product).Contains(N(v.Title),StringComparison.Ordinal))problems.Add("Araç/model kimliği farklı veya belirsiz.");
  if(string.IsNullOrWhiteSpace(v.Series)||SeriesKey(e.Series)!=SeriesKey(v.Series))problems.Add("Seri eşleşmesi doğrulanmadı.");
  if(string.IsNullOrWhiteSpace(v.Color)||N(e.Color)!=N(v.Color))problems.Add("Renk/varyant eşleşmesi doğrulanmadı.");
  if(!string.IsNullOrWhiteSpace(v.Wheels)&&N(e.Wheels)!=N(v.Wheels))problems.Add("Jant/varyant ayrımı doğrulanmadı.");
  if(N(e.Rarity)!=N(v.Rarity??"Normal"))problems.Add("Normal / Chase / TH / STH ayrımı doğrulanmadı.");
  if(e.Carded!=true||e.Unopened!=true||e.Single!=true)problems.Add("Açılmamış, kartonetli, tekli ürün olduğu doğrulanmadı.");
  if(market==PriceMarket.Turkey && e.InStock!=true)problems.Add("Stokta değil veya stok doğrulanamadı; güncel mağaza teklifi sayılmaz.");
  if(e.Source=="Akakçe"&&!e.AkakceFallback)problems.Add("Akakçe için önce DiecastTakip'te geçerli eşleşme bulunamadığını doğrulayın.");
  if(e.Currency!=Currency(market)||e.Amount is null or <=0 or >999999999)problems.Add("Geçerli tutar ve doğru para birimi doğrulanmadı.");
  if(e.Mode is not ("Manual" or "Automatic")||string.IsNullOrWhiteSpace(e.Notes))problems.Add("Gözlem yöntemi ve kaynak kanıtı gerekli.");
  if(e.ObservedAt>DateTimeOffset.UtcNow.AddMinutes(5))problems.Add("Gözlem zamanı gelecekte olamaz.");
  return problems;
 }
 static string SeriesKey(string? s)=>N(s) switch{"hw j imports"=>"hw j import","aero styles"=>"aerostyles",var key=>key};
 public static Uri ValidateUrl(PriceMarket market,string source,string url) {
  var host=source switch {"DiecastTakip"=>"diecasttakip.com","Akakçe"=>"akakce.com","HWPriceGuide"=>"hwpriceguide.com",_=>throw new InvalidOperationException("Desteklenmeyen kaynak.")};
  if((market==PriceMarket.Guide)!=(source=="HWPriceGuide"))throw new InvalidOperationException("Kaynak ve pazar uyumsuz.");
  if(!Uri.TryCreate(url,UriKind.Absolute,out var u)||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo.Length!=0||(u.Host!=host&&u.Host!="www."+host)||u.Fragment.Length!=0||url.Length>2000)throw new InvalidOperationException("Kaynak yalnız belirtilen sitenin HTTPS ürün bağlantısı olabilir.");
  if(u.AbsolutePath=="/"||Regex.IsMatch(u.AbsolutePath,@"^/(api|giris|kayit|hesabim|login|subscribe|profile|cdn-cgi)(/|$)",RegexOptions.IgnoreCase))throw new InvalidOperationException("Ürün sayfası bağlantısı gerekli; giriş/API sayfası kullanılamaz.");
  return u;
 }
}
