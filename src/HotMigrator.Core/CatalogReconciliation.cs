using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Npgsql;

namespace HotMigrator;

public sealed record ExistingCatalog(Guid Id,string Repository,string Path,string SourceId,string Commit,string Url,JsonObject Catalog,JsonObject Tracking,DateTimeOffset ImportedAt);
public sealed record CatalogPromotion(ExistingCatalog Previous,SourceRecord Source,JsonObject Catalog);
public sealed record CatalogReconciliationPlan(string Fingerprint,IReadOnlyList<ExistingCatalog> Existing,IReadOnlyList<SourceRecord> Sources,IReadOnlyList<CatalogPromotion> Promotions,IReadOnlyList<SourceRecord> Insertions,IReadOnlyList<ExistingCatalog> Retirements,IReadOnlyList<ExistingCatalog> Protected) {
 public int Changes=>Promotions.Count+Insertions.Count+Retirements.Count;
 public int FieldsFilled=>Promotions.Sum(p=>CatalogFields.Selected.Count(k=>!CatalogReconciliation.HasValue(p.Previous.Catalog[k])&&CatalogReconciliation.HasValue(p.Catalog[k])));
}
public sealed record CatalogReconciliationResult(int Added,int Enriched,int Archived,int Protected,int FieldsFilled,string? Backup) { public int Written=>Added+Enriched; }

public static class CatalogReconciliation {
 public const string FingerprintSql="SELECT count(*)::text||':'||coalesce(md5(string_agg(row_to_json(v)::text,'' ORDER BY variant_id)),'empty') FROM public.catalog_variants v";
 static string Key(string repo,string path,string id)=>repo+"|"+path+"|"+id;
 static string Key(SourceRecord r)=>Key(r.Repository,r.Path,r.Id);
 static string Text(JsonObject c,string key)=>c[key]?.GetValue<string>()??"";
 static string N(string? s)=>Regex.Replace((s??"").Normalize(NormalizationForm.FormKC).ToLowerInvariant(),@"[^\p{L}\p{N}]+","");
 static string Name(JsonObject c)=>N(Regex.Replace(Text(c,"title"),@"\s*\((?:\d+(?:st|nd|rd|th)\s+colou?r|first\s+colou?r)\)\s*$","",RegexOptions.IgnoreCase));
 static string Series(JsonObject c)=>N(Regex.Replace(Text(c,"series_name"),@"\b(?:19|20)\d{2}\b",""));
 static string Wheels(JsonObject c)=>N(Regex.Match(Text(c,"wheel_types"),@"^[\p{L}\p{N}-]+").Value);
 static (int Year,string Sku,string Segment) Group(JsonObject c)=>(c["release_year"]!.GetValue<int>(),N(Text(c,"sku")),Text(c,"segment"));
 public static bool HasValue(JsonNode? n)=>n is not null&&(n is not JsonValue v||!v.TryGetValue<string>(out var s)||!string.IsNullOrWhiteSpace(s))&&(n is not JsonArray a||a.Count>0);
 static bool SameKnown(string a,string b)=>a.Length==0||b.Length==0||a==b;
 static bool Compatible(JsonObject old,JsonObject source)=>Name(old)==Name(source)&&SameKnown(Series(old),Series(source))&&SameKnown(N(Text(old,"body_color")),N(Text(source,"body_color")))&&SameKnown(Wheels(old),Wheels(source))&&SameKnown(N(Text(old,"rarity")),N(Text(source,"rarity")));
 static JsonObject Merge(JsonObject old,JsonObject source){var result=CatalogFields.Project(source);foreach(var key in CatalogFields.Selected)if(!HasValue(result[key])&&HasValue(old[key]))result[key]=old[key]!.DeepClone();return result;}
 public static CatalogReconciliationPlan Plan(IReadOnlyList<ExistingCatalog> existing,IReadOnlyList<SourceRecord> sources,IReadOnlySet<Guid> referenced,string fingerprint){
  if(sources.Count==0||sources.Any(r=>r.Repository!="danyjoy/diecastDb"||r.Commit!=SnapshotClient.Commit))throw new InvalidDataException("Yalnız sabit diecastDb kaynağı birleştirilebilir.");
  if(sources.Select(Key).Distinct().Count()!=sources.Count)throw new InvalidDataException("Tekrarlanan kaynak anahtarı.");
  foreach(var r in sources){var year=r.Raw["release_year"]?.GetValue<int>();if(year is null or <1968 or >2027||string.IsNullOrWhiteSpace(r.Id)||string.IsNullOrWhiteSpace(r.Title))throw new InvalidDataException("Geçersiz diecastDb kaydı.");}
  var keys=existing.Select(e=>Key(e.Repository,e.Path,e.SourceId)).ToHashSet(StringComparer.Ordinal);
  var legacy=existing.Where(e=>e.Repository==FandomClient.Repository).ToList();
  var groups=sources.Where(r=>HasValue(r.Raw["sku"])).GroupBy(r=>Group(r.Raw)).ToDictionary(g=>g.Key,g=>g.ToList());
  var candidates=new Dictionary<Guid,List<SourceRecord>>();
  foreach(var row in legacy){var options=HasValue(row.Catalog["sku"])&&groups.TryGetValue(Group(row.Catalog),out var found)?found:[];candidates[row.Id]=options.Where(r=>Compatible(row.Catalog,r.Raw)).ToList();}
  var reverse=candidates.Values.Where(c=>c.Count==1).GroupBy(c=>Key(c[0])).ToDictionary(g=>g.Key,g=>g.Count());
  var promotions=new List<CatalogPromotion>();var retired=new List<ExistingCatalog>();var keep=new List<ExistingCatalog>();var claimed=new HashSet<string>(StringComparer.Ordinal);
  foreach(var row in legacy){var options=candidates[row.Id];
   if(options.Count==1&&reverse[Key(options[0])]==1&&!keys.Contains(Key(options[0]))){var source=options[0];promotions.Add(new(row,source,Merge(row.Catalog,source.Raw)));claimed.Add(Key(source));}
   else if(referenced.Contains(row.Id))keep.Add(row);else retired.Add(row);
  }
  var insertions=sources.Where(r=>!keys.Contains(Key(r))&&!claimed.Contains(Key(r))).ToList();
  return new(fingerprint,existing,sources,promotions,insertions,retired,keep);
 }
 public static async Task<CatalogReconciliationPlan> Preview(string cs,IReadOnlyList<SourceRecord> rows,CancellationToken ct=default){
  await using var db=new NpgsqlConnection(cs);await db.OpenAsync(ct);await using var tx=await db.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead,ct);
  var existing=new List<ExistingCatalog>();var referenced=new HashSet<Guid>();
  await using(var exists=new NpgsqlCommand("SELECT to_regclass('public.catalog_variants') IS NOT NULL",db,tx))if(!(bool)(await exists.ExecuteScalarAsync(ct))!)return Plan(existing,rows,referenced,"missing");
  await using(var cmd=new NpgsqlCommand("SELECT variant_id,source_repository,source_path,source_id,source_commit,source_url,catalog::text,source_tracking::text,imported_at FROM public.catalog_variants",db,tx)){
   await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct))existing.Add(new(r.GetGuid(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),JsonNode.Parse(r.GetString(6))!.AsObject(),JsonNode.Parse(r.GetString(7))!.AsObject(),r.GetFieldValue<DateTimeOffset>(8)));
  }
  var foreignKeys=new List<(string Schema,string Table,string Column)>();
  await using(var cmd=new NpgsqlCommand("SELECT n.nspname,t.relname,a.attname FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid JOIN pg_namespace n ON n.oid=t.relnamespace JOIN pg_attribute a ON a.attrelid=t.oid AND a.attnum=c.conkey[1] WHERE c.contype='f' AND c.confrelid='public.catalog_variants'::regclass",db,tx)){
   await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct))foreignKeys.Add((r.GetString(0),r.GetString(1),r.GetString(2)));
  }
  var quote=new NpgsqlCommandBuilder();foreach(var fk in foreignKeys){
   var table=quote.QuoteIdentifier(fk.Schema)+"."+quote.QuoteIdentifier(fk.Table);var col=quote.QuoteIdentifier(fk.Column);
   await using var cmd=new NpgsqlCommand($"SELECT DISTINCT t.{col} FROM {table} t JOIN public.catalog_variants v ON v.variant_id=t.{col} WHERE v.source_repository=@repo",db,tx);cmd.Parameters.AddWithValue("repo",FandomClient.Repository);
   await using var r=await cmd.ExecuteReaderAsync(ct);while(await r.ReadAsync(ct))referenced.Add(r.GetGuid(0));
  }
  await using var hash=new NpgsqlCommand(FingerprintSql,db,tx);var fingerprint=(string)(await hash.ExecuteScalarAsync(ct))!;await tx.CommitAsync(ct);return Plan(existing,rows,referenced,fingerprint);
 }
 public static async Task<CatalogReconciliationResult> Apply(string cs,CatalogReconciliationPlan plan,Func<CancellationToken,Task<string>> backup,CancellationToken ct=default){
  if(plan.Changes==0)return new(0,0,0,plan.Protected.Count,0,null);
  if(plan.Fingerprint=="missing")await new CatalogStore(cs).SaveAsync([],ct,insertOnly:true);
  await using var db=new NpgsqlConnection(cs);await db.OpenAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
  await using(var guard=new NpgsqlCommand("LOCK TABLE public.catalog_variants IN SHARE ROW EXCLUSIVE MODE",db,tx))await guard.ExecuteNonQueryAsync(ct);
  await using(var hash=new NpgsqlCommand(FingerprintSql,db,tx)){
   var current=(string)(await hash.ExecuteScalarAsync(ct))!;
   if(current!=plan.Fingerprint&&!(plan.Fingerprint=="missing"&&current=="0:empty"))throw new InvalidOperationException("Katalog önizlemeden sonra değişti; kaynakları yeniden okuyun.");
  }
  // Lock retiring identities before checking references: FK inserts require a
  // conflicting key-share lock, including constraints with ON DELETE CASCADE.
  if(plan.Retirements.Count>0){
   var ids=plan.Retirements.Select(r=>r.Id).ToArray();
   await using(var rows=new NpgsqlCommand("SELECT variant_id FROM public.catalog_variants WHERE variant_id=ANY(@ids) FOR UPDATE",db,tx)){rows.Parameters.AddWithValue("ids",ids);await using var reader=await rows.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct)){} }
   var references=new List<(string Schema,string Table,string Column)>();
   await using(var keys=new NpgsqlCommand("SELECT n.nspname,t.relname,a.attname FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid JOIN pg_namespace n ON n.oid=t.relnamespace JOIN pg_attribute a ON a.attrelid=t.oid AND a.attnum=c.conkey[1] WHERE c.contype='f' AND c.confrelid='public.catalog_variants'::regclass",db,tx)){
    await using var reader=await keys.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct))references.Add((reader.GetString(0),reader.GetString(1),reader.GetString(2)));
   }
   var quote=new NpgsqlCommandBuilder();foreach(var reference in references){
    var table=quote.QuoteIdentifier(reference.Schema)+"."+quote.QuoteIdentifier(reference.Table);var column=quote.QuoteIdentifier(reference.Column);
    await using var check=new NpgsqlCommand($"SELECT EXISTS(SELECT 1 FROM {table} WHERE {column}=ANY(@ids))",db,tx);check.Parameters.AddWithValue("ids",ids);
    if((bool)(await check.ExecuteScalarAsync(ct))!)throw new InvalidOperationException("Önizlemeden sonra eski kayda kullanıcı verisi bağlandı; kaynakları yeniden okuyun.");
   }
  }
  string? directory=null;if(plan.Existing.Count>0)directory=await backup(ct);
  if(directory is not null&&!File.Exists(Path.Combine(directory,"fandom-original-records.json"))){var json=System.Text.Json.JsonSerializer.Serialize(plan.Existing.Where(e=>e.Repository==FandomClient.Repository));await File.WriteAllTextAsync(Path.Combine(directory,"fandom-original-records.json"),json,ct);}
  static JsonObject Tracking(SourceRecord source){var t=new JsonObject{["file_metadata"]=source.FileMetadata?.DeepClone()};foreach(var key in new[]{"id","sku_variation","created_at","updated_at"})if(source.Raw.ContainsKey(key))t[key]=source.Raw[key]?.DeepClone();return t;}
  foreach(var promotion in plan.Promotions){
   var tracking=Tracking(promotion.Source);tracking["reconciliation"]=new JsonObject{["strategy"]="diecast-primary-preserve-id",["previous_source"]=System.Text.Json.JsonSerializer.SerializeToNode(promotion.Previous),["source_commit"]=SnapshotClient.Commit};
   await using var cmd=new NpgsqlCommand("UPDATE public.catalog_variants SET source_repository=@repo,source_path=@path,source_id=@sid,source_commit=@commit,source_url=@url,catalog=@catalog::jsonb,source_tracking=@tracking::jsonb WHERE variant_id=@id AND source_repository=@previous",db,tx);
   Bind(cmd,promotion.Source,promotion.Catalog,tracking,promotion.Previous.Id);cmd.Parameters.AddWithValue("previous",FandomClient.Repository);if(await cmd.ExecuteNonQueryAsync(ct)!=1)throw new InvalidOperationException("Birleştirilecek kayıt değişti.");
  }
  foreach(var source in plan.Insertions){await using var cmd=new NpgsqlCommand("INSERT INTO public.catalog_variants(variant_id,source_repository,source_path,source_id,source_commit,source_url,catalog,source_tracking) VALUES(@id,@repo,@path,@sid,@commit,@url,@catalog::jsonb,@tracking::jsonb)",db,tx);Bind(cmd,source,CatalogFields.Project(source.Raw),Tracking(source),Guid.NewGuid());await cmd.ExecuteNonQueryAsync(ct);}
  foreach(var row in plan.Retirements){
   if(directory is null)throw new InvalidOperationException("Arşiv yedeği olmadan eski kayıt kaldırılamaz.");
   await using var cmd=new NpgsqlCommand("DELETE FROM public.catalog_variants WHERE variant_id=@id AND source_repository=@repo",db,tx);cmd.Parameters.AddWithValue("id",row.Id);cmd.Parameters.AddWithValue("repo",FandomClient.Repository);if(await cmd.ExecuteNonQueryAsync(ct)!=1)throw new InvalidOperationException("Arşivlenecek kayıt değişti.");
  }
  ct.ThrowIfCancellationRequested();await tx.CommitAsync(ct);return new(plan.Insertions.Count,plan.Promotions.Count,plan.Retirements.Count,plan.Protected.Count,plan.FieldsFilled,directory);
 }
 static void Bind(NpgsqlCommand cmd,SourceRecord source,JsonObject catalog,JsonObject tracking,Guid id){foreach(var (key,value) in new (string,object)[]{("id",id),("repo",source.Repository),("path",source.Path),("sid",source.Id),("commit",source.Commit),("url",source.Url),("catalog",catalog.ToJsonString()),("tracking",tracking.ToJsonString())})cmd.Parameters.AddWithValue(key,value);}
}
