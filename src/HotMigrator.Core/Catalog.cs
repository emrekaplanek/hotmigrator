using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
namespace HotMigrator;
public sealed record SourceRecord(string Path, JsonObject Raw, JsonObject? FileMetadata = null,
 string Repository = "danyjoy/diecastDb", string? Revision = null, string? SourceUrl = null) {
 public string Id => Raw["id"]!.GetValue<string>();
 public string Title => Raw["title"]!.GetValue<string>();
 public string Commit => Revision ?? SnapshotClient.Commit;
 public string Url => SourceUrl ?? SnapshotClient.BaseUrl + Path;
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
 public async Task<List<SourceRecord>> LoadRangeAsync(int firstYear=1968,int lastYear=2027,IProgress<string>? progress=null,CancellationToken ct=default,string? cache=null) {
  if(firstYear<1968||lastYear>2027||firstYear>lastYear)throw new ArgumentOutOfRangeException(nameof(firstYear));
  cache??=Path.Combine(Directory.Exists(Path.Combine(CatalogWorkspace.Root,"cdn"))?Path.Combine(CatalogWorkspace.Root,".diecast-cache"):Path.Combine(Path.GetTempPath(),"hotmigrator-diecast-cache"),Commit);
  using var digestStream=typeof(SnapshotClient).Assembly.GetManifestResourceStream("HotMigrator.diecast-checksums.json")!;
  var digests=(await JsonSerializer.DeserializeAsync<Dictionary<string,string>>(digestStream,cancellationToken:ct))!;
  bool Digest(string path,string text)=>digests.TryGetValue(path,out var expected)&&Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))==expected;
  async Task<string> Read(string path,Func<string,bool> valid){
   var file=Path.Combine(cache,path.Replace('/',Path.DirectorySeparatorChar));
   if(File.Exists(file)){var cached=await File.ReadAllTextAsync(file,ct);try{if(Digest(path,cached)&&valid(cached))return cached;}catch(Exception ex)when(ex is JsonException or InvalidDataException or InvalidOperationException){} }
   var text=await http.GetStringAsync(BaseUrl+path,ct);if(!Digest(path,text)||!valid(text))throw new InvalidDataException("diecastDb dosyası doğrulanamadı: "+path);
   Directory.CreateDirectory(Path.GetDirectoryName(file)!);var temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{await File.WriteAllTextAsync(temp,text,ct);File.Move(temp,file,true);}finally{if(File.Exists(temp))File.Delete(temp);}return text;
  }
  bool Manifest(string text){using var j=JsonDocument.Parse(text);return j.RootElement.TryGetProperty("assortments",out var a)&&a.GetArrayLength()==3;}
  using var manifest=JsonDocument.Parse(await Read("index.json",Manifest));var paths=new List<string>();
  foreach(var assortment in manifest.RootElement.GetProperty("assortments").EnumerateArray()){
   var category=assortment.GetProperty("key").GetString();if(category is not ("mainline" or "premium" or "silver-series"))throw new InvalidDataException("Bilinmeyen diecastDb kategorisi.");
   foreach(var value in assortment.GetProperty("years").EnumerateArray()){if(!int.TryParse(value.GetString(),out var year))throw new InvalidDataException("Geçersiz kaynak yılı.");if(year>=firstYear&&year<=lastYear)paths.Add($"{year}/{category}.json");}
  }
  var result=new List<SourceRecord>();foreach(var path in paths.Distinct().OrderBy(p=>p,StringComparer.Ordinal)){
   progress?.Report("diecastDb okunuyor: "+path);
   var text=await Read(path,json=>{var records=Parse(path,json);var year=int.Parse(path.Split('/')[0],System.Globalization.CultureInfo.InvariantCulture);return records.All(r=>r.Raw["release_year"]?.GetValue<int>()==year);});
   result.AddRange(Parse(path,text));
  }
  if(result.Count==0)throw new InvalidDataException("Seçilen yıllarda diecastDb kaydı bulunamadı.");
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
 public async Task<int> SaveAsync(IReadOnlyList<SourceRecord> rows, CancellationToken ct = default, bool insertOnly = false) {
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
  var written = 0;
  foreach (var row in rows) {
   if (row.Repository != "danyjoy/diecastDb" && row.Repository != FandomClient.Repository)
    throw new InvalidDataException("Bilinmeyen katalog kaynağı.");
   if (row.Repository == FandomClient.Repository) FandomClient.Validate(row);
   var tracking = new JsonObject { ["file_metadata"] = row.FileMetadata?.DeepClone() };
   foreach (var key in new[] { "id", "sku_variation", "created_at", "updated_at" })
    if (row.Raw.ContainsKey(key)) tracking[key] = row.Raw[key]?.DeepClone();
   var sql = """
   INSERT INTO catalog_variants(variant_id,source_repository,source_path,source_id,source_commit,source_url,catalog,source_tracking)
   VALUES(@variant,@repository,@path,@id,@commit,@url,@catalog::jsonb,@tracking::jsonb)
   ON CONFLICT(source_repository,source_path,source_id)
   """ + (insertOnly || row.Repository == FandomClient.Repository ? " DO NOTHING;" : """
   DO UPDATE SET
    source_commit=excluded.source_commit,source_url=excluded.source_url,catalog=excluded.catalog,
    source_tracking=excluded.source_tracking, imported_at=now();
   """);
   await using var command = new NpgsqlCommand(sql, connection, tx);
   command.Parameters.AddWithValue("variant", Guid.NewGuid());
   command.Parameters.AddWithValue("path", row.Path);
   command.Parameters.AddWithValue("repository", row.Repository);
   command.Parameters.AddWithValue("id", row.Id);
   command.Parameters.AddWithValue("commit", row.Commit);
   command.Parameters.AddWithValue("url", row.Url);
   command.Parameters.AddWithValue("catalog", CatalogFields.Project(row.Raw).ToJsonString());
   command.Parameters.AddWithValue("tracking", tracking.ToJsonString());
   written += await command.ExecuteNonQueryAsync(ct);
  }
  await tx.CommitAsync(ct);
  return written;
 }
}
