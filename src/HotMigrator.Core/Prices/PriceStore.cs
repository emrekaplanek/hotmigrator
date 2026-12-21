using System.Text.Json;
using Npgsql;
namespace HotMigrator.Prices;

public sealed class PriceStore {
 readonly string connection; readonly string schema;
 public string Target {get;}
 public PriceStore(string connection,string schema="price_tracking") {
  var b=new NpgsqlConnectionStringBuilder(connection);
  if(b.Host is not ("localhost" or "127.0.0.1")||!(b.Database is "hotmigrator_prices_local"||b.Database?.StartsWith("hotmigrator_prices_test",StringComparison.Ordinal)==true))throw new InvalidOperationException("Fiyat pilotu yalnız ayrı yerel hotmigrator_prices_local/test veritabanına yazabilir. Canlı katalog hedefi reddedildi.");
  if(!System.Text.RegularExpressions.Regex.IsMatch(schema,@"\Aprice_tracking(?:_test_[a-f0-9]+)?\z"))throw new ArgumentException("Şema adı geçersiz.");
  this.connection=b.ConnectionString;this.schema=schema;Target=$"{b.Host}:{b.Port} / {b.Database}";
 }
 string Sql(string sql)=>sql.Replace("price_tracking.",schema+".").Replace("SCHEMA IF NOT EXISTS price_tracking;","SCHEMA IF NOT EXISTS "+schema+";");
 async Task<NpgsqlConnection> Open(CancellationToken ct){var db=new NpgsqlConnection(connection);await db.OpenAsync(ct);return db;}
 static NpgsqlCommand Cmd(NpgsqlConnection db,string sql,params (string,object?)[] args){var c=new NpgsqlCommand(sql,db);foreach(var (k,v) in args)c.Parameters.Add(new NpgsqlParameter(k,v??DBNull.Value));return c;}
 public async Task Initialize(CancellationToken ct=default) {
  await using var db=await Open(ct);await using var tx=await db.BeginTransactionAsync(ct);
  using var stream=typeof(PriceStore).Assembly.GetManifestResourceStream("HotMigrator.Prices.schema.sql")!;using var reader=new StreamReader(stream);
  await using var cmd=Cmd(db,Sql(await reader.ReadToEndAsync(ct)));await cmd.ExecuteNonQueryAsync(ct);await tx.CommitAsync(ct);
 }
 public async Task<List<PriceVariant>> Variants(CancellationToken ct=default) {
  await using var db=await Open(ct);await using var cmd=Cmd(db,"SELECT variant_id,catalog::text FROM public.catalog_variants WHERE catalog->>'release_year'='2026' ORDER BY catalog->>'segment',source_id LIMIT 20");
  var result=new List<PriceVariant>();await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct)){using var j=JsonDocument.Parse(r.GetString(1));var v=PriceVariant.From(r.GetGuid(0),j.RootElement);v.Validate();result.Add(v);}return result;
 }
 async Task ValidateVariant(NpgsqlConnection db,Guid id,CancellationToken ct){await using var cmd=Cmd(db,"SELECT 1 FROM public.catalog_variants WHERE variant_id=@id AND catalog->>'release_year'='2026'",("id",id));if(await cmd.ExecuteScalarAsync(ct) is null)throw new InvalidOperationException("Varyant 2026 pilot kataloğunda yok.");}
 public async Task<PriceCandidate> AddCandidate(PriceVariant v,PriceMarket market,PriceEvidence e,CancellationToken ct=default) {
  v.Validate();PriceRules.ValidateUrl(market,e.Source,e.Url);if(e.Currency!=PriceRules.Currency(market))throw new InvalidOperationException("Para birimi hatalı.");
  await using var db=await Open(ct);await ValidateVariant(db,v.Id,ct);
  await using var cmd=Cmd(db,Sql("INSERT INTO price_tracking.matches(id,variant_id,market,source,url,evidence,status,checked_at,message) VALUES(@id,@v,@m,@s,@url,@e::jsonb,'Pending',@at,@msg) ON CONFLICT(variant_id,market,url) DO UPDATE SET evidence=excluded.evidence,checked_at=excluded.checked_at,message=excluded.message,status='Pending',approved=false,rejected=false,approved_identity=NULL WHERE @manual OR (NOT price_tracking.matches.approved AND NOT price_tracking.matches.rejected)"),
   ("manual",e.Mode=="Manual"),("id",Guid.NewGuid()),("v",v.Id),("m",market.ToString()),("s",e.Source),("url",e.Url),("e",JsonSerializer.Serialize(e)),("at",e.ObservedAt),("msg",PriceRules.Problem(v,market,e)??"Kimlik ve tutar doğrulanabilir; kullanıcı kaynak onayı bekleniyor."));
  await cmd.ExecuteNonQueryAsync(ct);return (await Candidates(v.Id,market,ct)).Single(x=>x.Evidence.Url==e.Url);
 }
 public async Task<List<PriceCandidate>> Candidates(Guid? variant=null,PriceMarket? market=null,CancellationToken ct=default) {
  await using var db=await Open(ct);await using var cmd=Cmd(db,Sql("SELECT id,variant_id,market,evidence::text,status,approved,rejected,approved_identity,message,checked_at FROM price_tracking.matches WHERE (@v::uuid IS NULL OR variant_id=@v) AND (@m::text IS NULL OR market=@m) ORDER BY checked_at DESC,id"),("v",variant),("m",market?.ToString()));
  var rows=new List<PriceCandidate>();await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct))rows.Add(new(r.GetGuid(0),r.GetGuid(1),Enum.Parse<PriceMarket>(r.GetString(2)),JsonSerializer.Deserialize<PriceEvidence>(r.GetString(3))!,Enum.Parse<PriceStatus>(r.GetString(4)),r.GetBoolean(5),r.GetBoolean(6),r.IsDBNull(7)?null:r.GetString(7),r.GetString(8),r.GetFieldValue<DateTimeOffset>(9)));return rows;
 }
 async Task State(NpgsqlConnection db,Guid v,PriceMarket m,PriceStatus status,string message,DateTimeOffset at,CancellationToken ct) {
  await using var cmd=Cmd(db,Sql("INSERT INTO price_tracking.market_checks VALUES(@v,@m,@s,@at,@msg) ON CONFLICT(variant_id,market) DO UPDATE SET status=excluded.status,checked_at=excluded.checked_at,message=excluded.message"),("v",v),("m",m.ToString()),("s",status.ToString()),("at",at),("msg",message));await cmd.ExecuteNonQueryAsync(ct);
 }
 public async Task Mark(Guid v,PriceMarket m,PriceStatus s,string message,CancellationToken ct=default){await using var db=await Open(ct);await ValidateVariant(db,v,ct);await State(db,v,m,s,message,DateTimeOffset.UtcNow,ct);}
 public async Task Decide(PriceVariant v,PriceCandidate candidate,bool approve,CancellationToken ct=default) {
  v.Validate();if(v.Id!=candidate.VariantId)throw new InvalidOperationException("Varyant kimliği farklı.");
  await using var db=await Open(ct);await using var tx=await db.BeginTransactionAsync(ct);await ValidateVariant(db,v.Id,ct);
  await using(var guard=Cmd(db,Sql("SELECT evidence::text FROM price_tracking.matches WHERE id=@id AND variant_id=@v AND market=@market FOR UPDATE"),("id",candidate.Id),("v",v.Id),("market",candidate.Market.ToString()))){var json=await guard.ExecuteScalarAsync(ct) as string;var current=json is null?null:JsonSerializer.Deserialize<PriceEvidence>(json);if(current!=candidate.Evidence)throw new InvalidOperationException("Aday değişti; yeniden okuyup onaylayın.");}
  var problem=PriceRules.Problem(v,candidate.Market,candidate.Evidence);if(approve&&problem is not null)throw new InvalidOperationException(problem);
  var status=approve?PriceStatus.Approved:PriceStatus.Uncertain;var msg=approve?"Kaynak kullanıcı tarafından onaylandı.":"Kaynak eşleşmesi kullanıcı tarafından reddedildi.";
  await using(var cmd=Cmd(db,Sql("UPDATE price_tracking.matches SET status=@s,approved=@a,rejected=@r,approved_identity=@f,message=@msg,checked_at=@at WHERE id=@id AND variant_id=@v"),("s",status.ToString()),("a",approve),("r",!approve),("f",approve?candidate.Evidence.Identity:null),("msg",msg),("at",candidate.Evidence.ObservedAt),("id",candidate.Id),("v",v.Id)))await cmd.ExecuteNonQueryAsync(ct);
  if(approve)await Observe(db,candidate,candidate.Evidence,ct);
  await State(db,v.Id,candidate.Market,status,msg,candidate.Evidence.ObservedAt,ct);await tx.CommitAsync(ct);
 }
 async Task Observe(NpgsqlConnection db,PriceCandidate c,PriceEvidence e,CancellationToken ct) {
  var key=PriceRules.Hash(c.Id+"|"+e.Identity+"|"+e.ObservedAt.ToUniversalTime().ToString("O")+"|"+e.Amount?.ToString(System.Globalization.CultureInfo.InvariantCulture)+"|"+e.Currency);
  await using var cmd=Cmd(db,Sql("INSERT INTO price_tracking.observations VALUES(@id,@match,@v,@m,@kind,@currency,@amount,@source,@url,@at,@mode,@key) ON CONFLICT(observation_key) DO NOTHING"),("id",Guid.NewGuid()),("match",c.Id),("v",c.VariantId),("m",c.Market.ToString()),("kind",PriceRules.Kind(c.Market)),("currency",e.Currency),("amount",e.Amount),("source",e.Source),("url",e.Url),("at",e.ObservedAt),("mode",e.Mode),("key",key));await cmd.ExecuteNonQueryAsync(ct);
 }
 public async Task Refreshed(PriceVariant v,PriceCandidate c,PriceEvidence? e,string? error,CancellationToken ct=default) {
  v.Validate();await using var db=await Open(ct);await using var tx=await db.BeginTransactionAsync(ct);
  await using(var guard=Cmd(db,Sql("SELECT approved,approved_identity FROM price_tracking.matches WHERE id=@id AND variant_id=@v AND market=@market FOR UPDATE"),("id",c.Id),("v",v.Id),("market",c.Market.ToString()))){await using var r=await guard.ExecuteReaderAsync(ct);if(!await r.ReadAsync(ct)||!r.GetBoolean(0)||r.IsDBNull(1)||r.GetString(1)!=c.ApprovedIdentity)throw new InvalidOperationException("Kaynak onayı değişti; yenileme uygulanmadı.");}
  var status=PriceStatus.SourceError;var approved=true;var msg=error??"Kaynak okunamadı; son geçerli fiyat korunuyor.";var at=DateTimeOffset.UtcNow;
  if(e is not null){PriceRules.ValidateUrl(c.Market,e.Source,e.Url);if(e.Url!=c.Evidence.Url)throw new InvalidOperationException("Yenileme URL değiştiremez.");at=e.ObservedAt;
   if(e.Identity!=c.ApprovedIdentity){status=PriceStatus.Pending;approved=false;msg="Sayfa ürün kimliği değişti veya tam doğrulanamadı; tekrar kaynak onayı gerekli. Son fiyat tarihsel olarak korundu.";}
   else if(PriceRules.Problem(v,c.Market,e) is {} problem){status=PriceStatus.Uncertain;msg=problem+" Son fiyat tarihsel olarak korundu.";}
   else{status=PriceStatus.Approved;msg="Onaylı kaynak yenilendi.";await Observe(db,c,e,ct);}}
  await using(var cmd=Cmd(db,Sql("UPDATE price_tracking.matches SET evidence=coalesce(@e::jsonb,evidence),status=@s,approved=@a,message=@msg,checked_at=@at WHERE id=@id"),("e",e is null?null:JsonSerializer.Serialize(e)),("s",status.ToString()),("a",approved),("msg",msg),("at",at),("id",c.Id)))await cmd.ExecuteNonQueryAsync(ct);
  await State(db,v.Id,c.Market,status,msg,at,ct);await tx.CommitAsync(ct);
 }
 public async Task<List<PricePoint>> History(Guid variant,PriceMarket market,CancellationToken ct=default) {
  await using var db=await Open(ct);await using var cmd=Cmd(db,Sql("SELECT amount,currency,source,url,observed_at,price_kind,mode FROM price_tracking.observations WHERE variant_id=@v AND market=@m ORDER BY observed_at DESC,id LIMIT 200"),("v",variant),("m",market.ToString()));var result=new List<PricePoint>();await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct))result.Add(new(r.GetDecimal(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetFieldValue<DateTimeOffset>(4),r.GetString(5),r.GetString(6)));return result;
 }
 public async Task<List<PriceRow>> Rows(CancellationToken ct=default) {
  var rows=new List<PriceRow>();var candidates=await Candidates(ct:ct);foreach(var v in await Variants(ct)){
   async Task<PriceCell> Cell(PriceMarket market){await using var db=await Open(ct);await using var cmd=Cmd(db,Sql("SELECT status,checked_at,message FROM price_tracking.market_checks WHERE variant_id=@v AND market=@m"),("v",v.Id),("m",market.ToString()));PriceStatus status=PriceStatus.Uncertain;DateTimeOffset? at=null;string msg="Henüz kontrol edilmedi.";await using(var r=await cmd.ExecuteReaderAsync(ct)){if(await r.ReadAsync(ct)){status=Enum.Parse<PriceStatus>(r.GetString(0));at=r.GetFieldValue<DateTimeOffset>(1);msg=r.GetString(2);}}return new(status,(await History(v.Id,market,ct)).FirstOrDefault(),at,msg,candidates.Count(c=>c.VariantId==v.Id&&c.Market==market&&!c.Approved&&!c.Rejected&&c.Evidence.Amount>0&&!PriceRules.Excluded(c.Evidence.Product)));}
   rows.Add(new(v,await Cell(PriceMarket.Turkey),await Cell(PriceMarket.Guide)));}return rows;
 }
}
