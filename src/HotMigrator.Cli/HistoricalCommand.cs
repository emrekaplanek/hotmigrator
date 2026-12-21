using Npgsql;

namespace HotMigrator.Cli;

public static class HistoricalCommand
{
 public static async Task<int> RunAsync(string[] args,HttpClient http,TextWriter output,TextWriter error,Func<string?> readConnection,CancellationToken ct)
 {
  bool planOnly=args is ["catalog","plan"] or ["catalog","plan","--json"], inspect=args is [_,"inspect"], save=args is ["catalog","import","--yes"];
  if(!inspect&&!save&&!planOnly){await error.WriteLineAsync("Kullanım: catalog inspect | catalog plan [--json] | catalog import --yes | fandom inspect");return 2;}
  try {
   string? cs=null;
   if(save||planOnly) {
    cs=readConnection();if(string.IsNullOrWhiteSpace(cs))throw new ArgumentException("HOTMIGRATOR_DB eksik.");
    var b=new NpgsqlConnectionStringBuilder(cs);
    await output.WriteLineAsync($"SQL hedefi: {b.Host}:{b.Port} / {b.Database} — diecastDb; yedekli birleştirme ve kimlik koruma.");
   }
   var json=args.LastOrDefault()=="--json";var progress=new ProgressWriter(json?TextWriter.Null:output);
   List<SourceRecord> rows;
   if(args[0]=="fandom") {
    var snapshot=await new FandomClient(http,CatalogWorkspace.FandomCache).LoadAsync(progress,ct);
    rows=snapshot.Records;
    foreach(var p in snapshot.Pages)await output.WriteLineAsync($"{p.Page} @ {p.Revision}: {p.Records} kayıt, {p.MissingPhotos} fotoğrafsız, {p.SkippedRows} kapsam dışı/belirsiz yıl.");
   } else rows=await CatalogWorkspace.LoadAllAsync(http,progress,ct);
   foreach(var group in rows.GroupBy(r=>(Year:r.Raw["release_year"]?.GetValue<int>(),Segment:r.Raw["segment"]?.GetValue<string>())).OrderBy(g=>g.Key.Year).ThenBy(g=>g.Key.Segment))
    await output.WriteLineAsync($"{group.Key.Year} {group.Key.Segment}: {group.Count()}");
   await output.WriteLineAsync($"Toplam {rows.Count} kayıt; {rows.Sum(r=>r.Raw["images"]?.AsArray().Count??0)} fotoğraf bağlantısı.");
   if(save||planOnly){
    var plan=await CatalogReconciliation.Preview(cs!,rows,ct);
    await output.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(new{kind="reconciliation-plan",source_commit=SnapshotClient.Commit,sources=rows.Count,existing=plan.Existing.Count,added=plan.Insertions.Count,enriched=plan.Promotions.Count,archived=plan.Retirements.Count,protected_records=plan.Protected.Count,fields_filled=plan.FieldsFilled,promotions=plan.Promotions.Select(p=>new{variant_id=p.Previous.Id,path=p.Source.Path,source_id=p.Source.Id}),retired=plan.Retirements.Select(r=>r.Id)},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
    if(save){var result=await CatalogReconciliation.Apply(cs!,plan,token=>CatalogBackup.Create(cs!,token),ct);await output.WriteLineAsync(System.Text.Json.JsonSerializer.Serialize(new{kind="reconciliation-result",result.Added,result.Enriched,result.Archived,result.Protected,result.FieldsFilled,result.Backup}));}
    else await output.WriteLineAsync("SQL'e yazılmadı.");
   }
   else await output.WriteLineAsync("SQL'e yazılmadı.");
   return 0;
  } catch(OperationCanceledException)when(ct.IsCancellationRequested){await error.WriteLineAsync("İptal edildi; tamamlanmamış SQL işlemi geri alındı.");return 130;}
  catch(Exception ex){await error.WriteLineAsync(ex is HttpRequestException or InvalidDataException ? ex.Message : "Katalog işlemi başarısız; bağlantı ve kaynak yapılandırmasını kontrol edin.");return 1;}
 }
 sealed class ProgressWriter(TextWriter output):IProgress<string>{public void Report(string s)=>output.WriteLine(s);}
}
