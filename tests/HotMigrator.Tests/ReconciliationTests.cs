using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using HotMigrator;
using Npgsql;
using Xunit;
namespace HotMigrator.Tests;

public sealed class ReconciliationDatabaseFact:FactAttribute {
 public ReconciliationDatabaseFact([System.Runtime.CompilerServices.CallerFilePath] string? file=null,[System.Runtime.CompilerServices.CallerLineNumber] int line=-1):base(file,line){if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("HOTMIGRATOR_RECONCILE_TEST_ADMIN")))Skip="Yerel uzlaştırma test veritabanı gerekli.";}
}
public class ReconciliationTests {
 static string Fixture=>Path.Combine(AppContext.BaseDirectory,"Fixtures","Reconciliation");
 public sealed record Data(List<ExistingCatalog> Existing,List<SourceRecord> Sources);
 static Data Read()=>JsonSerializer.Deserialize<Data>(File.ReadAllText(Path.Combine(Fixture,"records.json")))!;
 [Fact] public void ReconciliationPromotesOnlyUnambiguousVariantsAndArchivesUnlinkedLegacy(){
  var data=Read();var plan=CatalogReconciliation.Plan(data.Existing,data.Sources,new HashSet<Guid>(),"test");
  Assert.Equal(2,plan.Promotions.Count);Assert.Equal(2,plan.Insertions.Count);Assert.Equal(2,plan.Retirements.Count);Assert.True(plan.FieldsFilled>0);
  Assert.All(plan.Promotions,p=>{Assert.Contains(p.Previous.Id,data.Existing.Select(e=>e.Id));Assert.StartsWith("https://findmyhw.com/",p.Catalog["images"]![0]!.GetValue<string>());Assert.Equal(p.Previous.ImportedAt,data.Existing.Single(e=>e.Id==p.Previous.Id).ImportedAt);});
  Assert.Equal(2,plan.Insertions.Count(r=>r.Raw["sku"]!.GetValue<string>()=="R0926"));Assert.Equal(2,plan.Insertions.Select(r=>r.Raw["body_color"]!.GetValue<string>()).Distinct().Count());
 }
 [Fact] public void ReconciliationNeverRetiresReferencedAmbiguousOrUnmatchedRows(){
  var data=Read();var referenced=data.Existing.Select(e=>e.Id).ToHashSet();var plan=CatalogReconciliation.Plan(data.Existing,data.Sources,referenced,"test");
  Assert.Equal(2,plan.Promotions.Count);Assert.Equal(2,plan.Protected.Count);Assert.Empty(plan.Retirements);Assert.Equal(2,plan.Insertions.Count);
 }
 [Fact] public void ReconciliationKeepsExistingDiecastCanonicalIdRatherThanCreatingDuplicateSourceKey(){
  var data=Read();var source=data.Sources[0];var canonical=new ExistingCatalog(Guid.NewGuid(),source.Repository,source.Path,source.Id,source.Commit,source.Url,CatalogFields.Project(source.Raw),new(),DateTimeOffset.UtcNow);
  var plan=CatalogReconciliation.Plan([..data.Existing,canonical],data.Sources,new HashSet<Guid>(),"test");
  Assert.DoesNotContain(plan.Promotions,p=>p.Source.Path==source.Path&&p.Source.Id==source.Id);Assert.DoesNotContain(plan.Insertions,r=>r.Path==source.Path&&r.Id==source.Id);Assert.Contains(plan.Existing,e=>e.Id==canonical.Id);
 }
 [Fact] public async Task ReconciliationLoaderUsesManifestRangePinnedFilesAndRepairsDamagedCache(){
  var cache=Path.Combine(Path.GetTempPath(),"diecast-cache-test-"+Guid.NewGuid());var handler=new Pages();using var http=new HttpClient(handler);var client=new SnapshotClient(http);var ct=TestContext.Current.CancellationToken;
  try{var rows=await client.LoadRangeAsync(1968,1968,ct:ct,cache:cache);Assert.NotEmpty(rows);Assert.All(rows,r=>Assert.Equal(1968,r.Raw["release_year"]!.GetValue<int>()));Assert.Equal(2,handler.Calls);
   await client.LoadRangeAsync(1968,1968,ct:ct,cache:cache);Assert.Equal(2,handler.Calls);await File.WriteAllTextAsync(Path.Combine(cache,"1968","mainline.json"),"broken",ct);await client.LoadRangeAsync(1968,1968,ct:ct,cache:cache);Assert.Equal(3,handler.Calls);
  }finally{Directory.Delete(cache,true);}
 }
 sealed class Pages:HttpMessageHandler {public int Calls;protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){Calls++;Assert.StartsWith(SnapshotClient.BaseUrl,req.RequestUri!.AbsoluteUri);var file=req.RequestUri.AbsolutePath.EndsWith("index.json")?"index.json":"1968-mainline.json";Assert.DoesNotContain("fandom",req.RequestUri.AbsoluteUri);return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(File.ReadAllText(Path.Combine(Fixture,file)))});}}
 [ReconciliationDatabaseFact] public async Task ReconciliationSqlPreservesIdsAndOwnerReferencesAndSecondImportIsNoOp(){
  await using var db=await Scratch.Create();var data=Read();await db.Seed(data.Existing);var keep=data.Existing.Last();await db.Reference(data.Existing[0].Id);await db.Reference(keep.Id);
  var plan=await CatalogReconciliation.Preview(db.Connection,data.Sources);var archive=db.Archive();var result=await CatalogReconciliation.Apply(db.Connection,plan,_=>Task.FromResult(archive));
  Assert.Equal(2,result.Enriched);Assert.Equal(2,result.Added);Assert.Equal(1,result.Archived);Assert.Equal(1,result.Protected);
  await using(var c=new NpgsqlConnection(db.Connection)){await c.OpenAsync();foreach(var p in plan.Promotions){await using var cmd=new NpgsqlCommand("SELECT imported_at,source_repository,catalog->>'body_color',source_tracking ? 'reconciliation' FROM public.catalog_variants WHERE variant_id=@id",c);cmd.Parameters.AddWithValue("id",p.Previous.Id);await using var r=await cmd.ExecuteReaderAsync();Assert.True(await r.ReadAsync());Assert.Equal(p.Previous.ImportedAt,r.GetFieldValue<DateTimeOffset>(0));Assert.Equal("danyjoy/diecastDb",r.GetString(1));Assert.False(r.IsDBNull(2));Assert.True(r.GetBoolean(3));}}
  var again=await CatalogReconciliation.Preview(db.Connection,data.Sources);Assert.Equal(0,again.Changes);Assert.Single(again.Protected);await CatalogReconciliation.Apply(db.Connection,again,_=>throw new InvalidOperationException("No backup/write needed"));
 }
 [ReconciliationDatabaseFact] public async Task ReconciliationRejectsNewReferencesAfterPreviewBeforeWriting(){
  await using var db=await Scratch.Create();var data=Read();await db.Seed(data.Existing);var before=await db.Fingerprint();var plan=await CatalogReconciliation.Preview(db.Connection,data.Sources);await db.Reference(plan.Retirements[0].Id);
  await Assert.ThrowsAsync<InvalidOperationException>(()=>CatalogReconciliation.Apply(db.Connection,plan,_=>throw new IOException("backup should not run")));Assert.Equal(before,await db.Fingerprint());
 }
 [ReconciliationDatabaseFact] public async Task ReconciliationProtectsNewCascadeReferencesAfterPreview(){
  await using var db=await Scratch.Create();var data=Read();await db.Seed(data.Existing);var before=await db.Fingerprint();var plan=await CatalogReconciliation.Preview(db.Connection,data.Sources);
  await using var c=new NpgsqlConnection(db.Connection);await c.OpenAsync();await using(var insert=new NpgsqlCommand("CREATE TABLE cascade_owners(variant_id uuid REFERENCES public.catalog_variants(variant_id) ON DELETE CASCADE); INSERT INTO cascade_owners VALUES(@id)",c)){insert.Parameters.AddWithValue("id",plan.Retirements[0].Id);await insert.ExecuteNonQueryAsync();}
  await Assert.ThrowsAsync<InvalidOperationException>(()=>CatalogReconciliation.Apply(db.Connection,plan,_=>throw new IOException("backup should not run")));Assert.Equal(before,await db.Fingerprint());
  await using var count=new NpgsqlCommand("SELECT count(*) FROM cascade_owners",c);Assert.Equal(1L,await count.ExecuteScalarAsync());
 }
 [ReconciliationDatabaseFact] public async Task ReconciliationBackupFailureAndStalePreviewNeverWrite(){
  await using var db=await Scratch.Create();var data=Read();await db.Seed(data.Existing);var before=await db.Fingerprint();var plan=await CatalogReconciliation.Preview(db.Connection,data.Sources);
  await Assert.ThrowsAsync<IOException>(()=>CatalogReconciliation.Apply(db.Connection,plan,_=>throw new IOException("backup unavailable")));Assert.Equal(before,await db.Fingerprint());
  await using(var c=new NpgsqlConnection(db.Connection)){await c.OpenAsync();await using var cmd=new NpgsqlCommand("UPDATE public.catalog_variants SET source_tracking=source_tracking||'{\"test_marker\":true}'::jsonb WHERE variant_id=@id",c);cmd.Parameters.AddWithValue("id",data.Existing[0].Id);await cmd.ExecuteNonQueryAsync();}
  var changed=await db.Fingerprint();await Assert.ThrowsAsync<InvalidOperationException>(()=>CatalogReconciliation.Apply(db.Connection,plan,_=>throw new IOException("backup should not run")));Assert.Equal(changed,await db.Fingerprint());
 }
 [ReconciliationDatabaseFact] public async Task ReconciliationSqlCancellationAfterFirstPromotionRollsBackEverything(){
  await using var db=await Scratch.Create();var data=Read();await db.Seed(data.Existing);var before=await db.Fingerprint();var plan=await CatalogReconciliation.Preview(db.Connection,data.Sources);using var cancel=new CancellationTokenSource();
  plan=plan with{Promotions=new CancelPromotions(plan.Promotions,cancel)};
  await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>CatalogReconciliation.Apply(db.Connection,plan,_=>Task.FromResult(db.Archive()),cancel.Token));Assert.Equal(before,await db.Fingerprint());
 }
 sealed class CancelPromotions(IReadOnlyList<CatalogPromotion> rows,CancellationTokenSource cancel):IReadOnlyList<CatalogPromotion>{public int Count=>rows.Count;public CatalogPromotion this[int i]=>rows[i];public IEnumerator<CatalogPromotion> GetEnumerator(){yield return rows[0];cancel.Cancel();foreach(var row in rows.Skip(1))yield return row;}System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();}
 sealed class Scratch:IAsyncDisposable {
  readonly string admin,name;readonly string directory=Path.Combine(Path.GetTempPath(),"catalog-reconcile-"+Guid.NewGuid());public string Connection {get;}
  Scratch(string admin,string name){this.admin=admin;this.name=name;Connection=new NpgsqlConnectionStringBuilder(admin){Database=name}.ConnectionString;}
  public static async Task<Scratch> Create(){var cs=Environment.GetEnvironmentVariable("HOTMIGRATOR_RECONCILE_TEST_ADMIN")!;var b=new NpgsqlConnectionStringBuilder(cs);if(b.Host is not ("localhost" or "127.0.0.1")||b.Port!=54329)throw new InvalidOperationException("Local Compose tests only");b.Database="postgres";var name="hotmigrator_reconcile_test_"+Guid.NewGuid().ToString("N");await using var db=new NpgsqlConnection(b.ConnectionString);await db.OpenAsync();await using var cmd=new NpgsqlCommand("CREATE DATABASE "+name,db);await cmd.ExecuteNonQueryAsync();var fixture=new Scratch(b.ConnectionString,name);await new CatalogStore(fixture.Connection).SaveAsync([]);return fixture;}
  public string Archive(){Directory.CreateDirectory(directory);return directory;}
  public async Task Seed(IEnumerable<ExistingCatalog> rows){await using var db=new NpgsqlConnection(Connection);await db.OpenAsync();foreach(var r in rows){await using var cmd=new NpgsqlCommand("INSERT INTO public.catalog_variants VALUES(@id,@repo,@path,@sid,@commit,@url,@catalog::jsonb,@tracking::jsonb,@at)",db);foreach(var (k,v) in new (string,object)[]{("id",r.Id),("repo",r.Repository),("path",r.Path),("sid",r.SourceId),("commit",r.Commit),("url",r.Url),("catalog",r.Catalog.ToJsonString()),("tracking",r.Tracking.ToJsonString()),("at",r.ImportedAt)})cmd.Parameters.AddWithValue(k,v);await cmd.ExecuteNonQueryAsync();}}
  public async Task Reference(Guid id){await using var db=new NpgsqlConnection(Connection);await db.OpenAsync();await using var cmd=new NpgsqlCommand("CREATE TABLE IF NOT EXISTS test_owners(variant_id uuid REFERENCES public.catalog_variants(variant_id) ON DELETE RESTRICT); INSERT INTO test_owners VALUES(@id)",db);cmd.Parameters.AddWithValue("id",id);await cmd.ExecuteNonQueryAsync();}
  public async Task<string> Fingerprint(){await using var db=new NpgsqlConnection(Connection);await db.OpenAsync();await using var cmd=new NpgsqlCommand(CatalogReconciliation.FingerprintSql,db);return (string)(await cmd.ExecuteScalarAsync())!;}
  public async ValueTask DisposeAsync(){if(!name.StartsWith("hotmigrator_reconcile_test_",StringComparison.Ordinal))throw new InvalidOperationException();NpgsqlConnection.ClearAllPools();await using var db=new NpgsqlConnection(admin);await db.OpenAsync();await using var cmd=new NpgsqlCommand("DROP DATABASE "+name+" WITH (FORCE)",db);await cmd.ExecuteNonQueryAsync();if(Directory.Exists(directory))Directory.Delete(directory,true);}
 }
}
