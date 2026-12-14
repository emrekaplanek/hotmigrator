using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
namespace HotMigrator;
public sealed record SourceRecord(string Path, JsonObject Raw, JsonObject? FileMetadata = null) {
 public string Id => Raw["id"]!.GetValue<string>();
 public string Title => Raw["title"]!.GetValue<string>();
}
public static class CatalogFields {
 public static readonly string[] Selected = ["title", "sku", "release_year", "series_name", "assortment", "segment", "rarity", "mainline_index", "series_index", "scale", "country_of_origin", "body_color", "base_material", "base_color", "wheel_types", "oem", "interior_colors", "casting_number", "images"];
 public static JsonObject Project(JsonObject raw) {
  var result = new JsonObject();
  foreach (var key in Selected) if (raw.ContainsKey(key)) result[key] = raw[key]?.DeepClone();
  return result;
 }
}
public sealed class SnapshotClient(HttpClient http) {
 public const string Commit = "3528f69990f948099944a7bccf1050f7afce99fc";
 public const string BaseUrl = "https://raw.githubusercontent.com/danyjoy/diecastDb/" + Commit + "/data/";
 public async Task<List<SourceRecord>> LoadAsync(IProgress<string>? progress = null, CancellationToken ct = default) {
  var result = new List<SourceRecord>();
  foreach (var year in Enumerable.Range(2015, 13)) foreach (var category in new[] { "mainline", "premium", "silver-series" }) {
   var path = $"{year}/{category}.json";
   progress?.Report($"Okunuyor: {path}");
   var text = await http.GetStringAsync(BaseUrl + path, ct);
   result.AddRange(Parse(path, text));
  }
  if (result.Count != 8587) throw new InvalidDataException("Snapshot toplamı 8587 olmalı.");
  foreach (var (category, expected) in new[] { ("mainline", 5544), ("premium", 1717), ("silver-series", 1326) })
   if (result.Count(r => r.Path.EndsWith($"/{category}.json")) != expected) throw new InvalidDataException("Kategori toplamı uyuşmuyor.");
  return result;
 }
 public static List<SourceRecord> Parse(string path, string json) {
  var root = JsonNode.Parse(json)!.AsObject();
  var cars = root["cars"]!.AsArray();
  if (root["count"]!.GetValue<int>() != cars.Count) throw new InvalidDataException("Dosya sayımı uyuşmuyor: " + path);
  var metadata = (JsonObject)root.DeepClone();
  metadata.Remove("cars");
  var rows = cars.Select(c => new SourceRecord(path, c!.AsObject(), metadata)).ToList();
  if (rows.Any(r => string.IsNullOrWhiteSpace(r.Id)) || rows.Select(r => r.Id).Distinct().Count() != rows.Count)
   throw new InvalidDataException("Eksik veya tekrarlanan kaynak ID: " + path);
  return rows;
 }
}
public sealed class CatalogStore(string connectionString) {
 public async Task<int> SaveAsync(IReadOnlyList<SourceRecord> rows, CancellationToken ct = default) {
  await using var connection = new NpgsqlConnection(connectionString);
  await connection.OpenAsync(ct);
  await using var tx = await connection.BeginTransactionAsync(ct);
  const string ddl = """
  CREATE TABLE IF NOT EXISTS catalog_variants (
   variant_id uuid PRIMARY KEY,
   source_repository text NOT NULL,
   source_path text NOT NULL,
   source_id text NOT NULL,
   source_commit text NOT NULL,
   source_url text NOT NULL,
   catalog jsonb NOT NULL,
   source_tracking jsonb NOT NULL,
   imported_at timestamptz NOT NULL DEFAULT now(),
   UNIQUE(source_repository, source_path, source_id)
  );
  """;
  await using (var schema = new NpgsqlCommand(ddl, connection, tx)) await schema.ExecuteNonQueryAsync(ct);
  foreach (var row in rows) {
   var tracking = new JsonObject { ["file_metadata"] = row.FileMetadata?.DeepClone() };
   foreach (var key in new[] { "id", "sku_variation", "created_at", "updated_at" })
    if (row.Raw.ContainsKey(key)) tracking[key] = row.Raw[key]?.DeepClone();
   const string sql = """
   INSERT INTO catalog_variants(variant_id,source_repository,source_path,source_id,source_commit,source_url,catalog,source_tracking)
   VALUES(@variant,'danyjoy/diecastDb',@path,@id,@commit,@url,@catalog::jsonb,@tracking::jsonb)
   ON CONFLICT(source_repository,source_path,source_id) DO UPDATE SET
    source_commit=excluded.source_commit,source_url=excluded.source_url,catalog=excluded.catalog,
    source_tracking=excluded.source_tracking, imported_at=now();
   """;
   await using var command = new NpgsqlCommand(sql, connection, tx);
   command.Parameters.AddWithValue("variant", Guid.NewGuid());
   command.Parameters.AddWithValue("path", row.Path);
   command.Parameters.AddWithValue("id", row.Id);
   command.Parameters.AddWithValue("commit", SnapshotClient.Commit);
   command.Parameters.AddWithValue("url", SnapshotClient.BaseUrl + row.Path);
   command.Parameters.AddWithValue("catalog", CatalogFields.Project(row.Raw).ToJsonString());
   command.Parameters.AddWithValue("tracking", tracking.ToJsonString());
   await command.ExecuteNonQueryAsync(ct);
  }
  await tx.CommitAsync(ct);
  return rows.Count;
 }
}
