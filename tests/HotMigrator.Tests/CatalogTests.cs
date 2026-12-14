using HotMigrator;
using System.Text.Json.Nodes;
using Npgsql;
using System.Runtime.CompilerServices;
using Xunit;
namespace HotMigrator.Tests;
public sealed class DatabaseFactAttribute : FactAttribute {
 public DatabaseFactAttribute([CallerFilePath] string? sourceFilePath = null, [CallerLineNumber] int sourceLineNumber = -1) : base(sourceFilePath, sourceLineNumber) { if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("HOTMIGRATOR_TEST_DB"))) Skip = "HOTMIGRATOR_TEST_DB gerekli"; }
}
public class CatalogTests {
 [DatabaseFact] public async Task FailureRollsBackRowsAlreadyWritten() {
  var cs = Environment.GetEnvironmentVariable("HOTMIGRATOR_TEST_DB")!;
  var store = new CatalogStore(cs);
  await store.SaveAsync([]);
  var path = "test/rollback/" + Guid.NewGuid();
  var first = new SourceRecord(path,new JsonObject { ["id"] = "first", ["title"] = "Rollback test" });
  var invalid = new SourceRecord(path,new JsonObject { ["id"] = 123, ["title"] = "Invalid source ID" });
  await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveAsync([first,invalid]));
  await AssertNoRows(cs,path);
 }
 [DatabaseFact] public async Task CancellationRollsBackRowsAlreadyWritten() {
  var cs = Environment.GetEnvironmentVariable("HOTMIGRATOR_TEST_DB")!;
  var store = new CatalogStore(cs);
  await store.SaveAsync([]);
  using var cancellation = new CancellationTokenSource();
  var path = "test/cancel/" + Guid.NewGuid();
  var first = new SourceRecord(path,new JsonObject { ["id"] = "first", ["title"] = "Cancel test" });
  var second = new SourceRecord(path,new JsonObject { ["id"] = "second", ["title"] = "Cancel test" });
  await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
   store.SaveAsync(new CancelAfterFirstRow(first,second,cancellation),cancellation.Token));
  await AssertNoRows(cs,path);
 }
 static async Task AssertNoRows(string cs,string path) {
  await using var db = new NpgsqlConnection(cs); await db.OpenAsync();
  await using var command = new NpgsqlCommand("SELECT count(*) FROM catalog_variants WHERE source_path=@path",db);
  command.Parameters.AddWithValue("path",path);
  Assert.Equal(0L,await command.ExecuteScalarAsync());
 }
 sealed class CancelAfterFirstRow(SourceRecord first,SourceRecord second,CancellationTokenSource cancellation) : IReadOnlyList<SourceRecord> {
  public int Count => 2;
  public SourceRecord this[int index] => index switch { 0 => first, 1 => second, _ => throw new ArgumentOutOfRangeException(nameof(index)) };
  public IEnumerator<SourceRecord> GetEnumerator() {
   yield return first;
   cancellation.Cancel();
   yield return second;
  }
  System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
 }
 [Fact] public void ProjectionPreservesEmptyValuesAndSelectedFields() {
  var raw = JsonNode.Parse("""{"id":"HYX26_1","sku":"HYX26","mainline_index":null,"series_index":"2/10","oem":"","images":[],"casting_designer":"X"}""")!.AsObject();
  var projected = CatalogFields.Project(raw);
  Assert.True(projected.ContainsKey("mainline_index")); Assert.Null(projected["mainline_index"]);
  Assert.Equal("2/10",projected["series_index"]!.GetValue<string>());
  Assert.Equal("",projected["oem"]!.GetValue<string>());
  Assert.Empty(projected["images"]!.AsArray());
  Assert.False(projected.ContainsKey("casting_designer")); Assert.False(projected.ContainsKey("id"));
  Assert.False(projected.ContainsKey("wheel_types"));
 }
 [Fact] public void ParsingKeepsSameSkuWheelVariantsSeparate() {
  var rows = SnapshotClient.Parse("2015/mainline.json", """{"count":2,"cars":[{"id":"CFH97_1","sku":"CFH97","wheel_types":"MC5"},{"id":"CFH97_2","sku":"CFH97","wheel_types":"PR5"}]}""");
  Assert.Equal(2,rows.Count); Assert.NotEqual(rows[0].Id,rows[1].Id);
 }
 [Fact] public void CountMismatchFails() => Assert.Throws<InvalidDataException>(() => SnapshotClient.Parse("test", """{"count":1,"cars":[]}"""));
 [Fact] public void DuplicateSourceIdsFail() => Assert.Throws<InvalidDataException>(() => SnapshotClient.Parse("test", """{"count":2,"cars":[{"id":"same"},{"id":"same"}]}"""));
 [DatabaseFact] public async Task SnapshotAndSqlRoundtrip() {
  var cs = Environment.GetEnvironmentVariable("HOTMIGRATOR_TEST_DB");
  using var http = new HttpClient();
  var rows = await new SnapshotClient(http).LoadAsync();
  Assert.Equal(8587, rows.Count);
  var store = new CatalogStore(cs!);
  await store.SaveAsync(rows);
  await using var db = new NpgsqlConnection(cs!); await db.OpenAsync();
  async Task<Guid> Id(string source) {
   await using var cmd = new NpgsqlCommand("SELECT variant_id FROM catalog_variants WHERE source_id=@id",db);
   cmd.Parameters.AddWithValue("id",source); return (Guid)(await cmd.ExecuteScalarAsync())!;
  }
  var first = await Id("CFH97_1"); var second = await Id("CFH97_2"); Assert.NotEqual(first,second);
  await store.SaveAsync(rows); Assert.Equal(first,await Id("CFH97_1")); Assert.Equal(second,await Id("CFH97_2"));
  await using var count = new NpgsqlCommand("SELECT count(*) FROM catalog_variants",db);
  Assert.Equal(8587L,await count.ExecuteScalarAsync());
  await using var missing = new NpgsqlCommand("SELECT catalog->'mainline_index' = 'null'::jsonb AND catalog->>'series_index' = '2/10' FROM catalog_variants WHERE source_id='HYX26_1'",db);
  Assert.Equal(true,await missing.ExecuteScalarAsync());
  await using var wheels = new NpgsqlCommand("SELECT count(DISTINCT catalog->>'wheel_types') FROM catalog_variants WHERE source_id IN ('CFH97_1','CFH97_2')",db);
  Assert.Equal(2L,await wheels.ExecuteScalarAsync());
  await using var photos = new NpgsqlCommand("SELECT count(*) FROM catalog_variants WHERE jsonb_array_length(catalog->'images') > 0",db);
  Assert.Equal(8527L,await photos.ExecuteScalarAsync());
  await using var scales = new NpgsqlCommand("SELECT count(*) FROM catalog_variants WHERE catalog->>'scale'='1/43'",db);
  Assert.Equal(36L,await scales.ExecuteScalarAsync());
 }
}
