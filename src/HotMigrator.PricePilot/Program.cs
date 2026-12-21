using System.Text.Json;
using HotMigrator.Prices;
var connection=Environment.GetEnvironmentVariable("HOTMIGRATOR_PRICE_DB")??throw new InvalidOperationException("Fiyat pilotu bağlantısı gerekli.");
var store=new PriceStore(connection);using var cancellation=new CancellationTokenSource();Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;cancellation.Cancel();};
if(args.FirstOrDefault()=="init"){await store.Initialize(cancellation.Token);Console.WriteLine("Ayrı fiyat pilotu tabloları hazır.");return;}
using var service=new PriceTrackingService(store,new PriceWebSource());
if(args.FirstOrDefault() is "research" or "research-tl"){
 var vehicles=await store.Variants(cancellation.Token);Console.WriteLine($"Seçilen {vehicles.Count} gerçek 2026 varyant; fiyatlar otomatik onaylanmaz.");
 if(args[0]=="research-tl")await service.SearchMarket(vehicles,PriceMarket.Turkey,new Progress<string>(Console.WriteLine),cancellation.Token);else await service.Search(vehicles,new Progress<string>(Console.WriteLine),cancellation.Token);
}
var rows=await store.Rows(cancellation.Token);var candidates=await store.Candidates(ct:cancellation.Token);
bool Verified(PriceCell c)=>c.Status==PriceStatus.Approved&&c.LastValid is not null&&!c.Stale;
Console.WriteLine(JsonSerializer.Serialize(new { pilot_year=2026,variants=rows.Count,verified_try=rows.Count(r=>Verified(r.Turkey)),verified_usd=rows.Count(r=>Verified(r.Guide)),verified_both=rows.Count(r=>Verified(r.Turkey)&&Verified(r.Guide)),target=store.Target,
 rows=rows.Select(r=>new {r.Vehicle.Id,r.Vehicle.Title,r.Vehicle.Sku,r.Vehicle.Series,r.Vehicle.Color,r.Vehicle.Segment,r.Vehicle.Rarity,Turkey=r.Turkey,Guide=r.Guide,candidates=candidates.Where(c=>c.VariantId==r.Vehicle.Id).Select(c=>new {c.Evidence.Source,c.Evidence.Url,c.Evidence.Amount,c.Evidence.Currency,c.Evidence.ObservedAt,c.Status,c.Message,c.Evidence.Mode})})},new JsonSerializerOptions{WriteIndented=true}));
