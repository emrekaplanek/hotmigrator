using System.Globalization;
namespace HotMigrator.Prices;

// A read-only source quote, never an approved variant price or a history observation.
public sealed record PriceQuote(IReadOnlyList<PriceCandidate> Sources,PriceMarket Market) {
 public bool HasAmount=>Sources.Any(c=>c.Evidence.Amount>0);
 public string Display {
  get {
   var quoted=Sources.Where(c=>c.Evidence.Amount>0).ToList();if(quoted.Count==0)return "—\nKaynak tutarı bulunamadı";
   string F(decimal? amount)=>amount!.Value.ToString("0.##",CultureInfo.GetCultureInfo("tr-TR"));
   var currency=Market==PriceMarket.Turkey?"TL":"USD";
   var low=quoted.Min(c=>c.Evidence.Amount);var high=quoted.Max(c=>c.Evidence.Amount);
   var value=low==high?F(low):F(low)+"–"+F(high);
   bool old=quoted.Any(c=>c.Status==PriceStatus.SourceError||c.Evidence.ObservedAt.UtcDateTime.Date<DateTime.UtcNow.Date);
   return $"{value} {currency}\n{quoted.Count} aday · "+(old?"eski veri":"eşleşme belirsiz")+(quoted.Any(c=>c.Evidence.Mode=="Manual")?"\nElle girilen aday":"");
  }
 }
 // Legacy Manual false checkbox values mean unconfirmed, not an observed negative.
 // Keep these as explicitly unverified user drafts; never treat them as current approved offers.
 public static PriceQuote For(Guid vehicle,PriceMarket market,IEnumerable<PriceCandidate> candidates)=>new(candidates.Where(c=>c.VariantId==vehicle&&c.Market==market&&!c.Rejected&&!PriceRules.Excluded(c.Evidence.Product)&&(c.Evidence.Mode=="Manual"||(c.Evidence.Carded!=false&&c.Evidence.Unopened!=false&&c.Evidence.Single!=false&&(market!=PriceMarket.Turkey||c.Evidence.InStock!=false)))).ToList(),market);
 public string Links=>string.Join("\n",Sources.Select(c=>c.Evidence.Url).Distinct());
 public string Observed=>Sources.Count==0?"—":Sources.Max(c=>c.Evidence.ObservedAt).ToLocalTime().ToString("dd.MM.yyyy HH:mm");
}
