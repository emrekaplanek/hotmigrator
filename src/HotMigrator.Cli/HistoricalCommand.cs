using Npgsql;

namespace HotMigrator.Cli;

public static class HistoricalCommand
{
 public static async Task<int> RunAsync(string[] args,HttpClient http,TextWriter output,TextWriter error,Func<string?> readConnection,CancellationToken ct)
 {
  bool inspect=args is [_,"inspect"], save=args is ["catalog","import","--yes"];
  if(!inspect&&!save){await error.WriteLineAsync("Kullanım: catalog inspect | catalog import --yes | fandom inspect");return 2;}
  try {
   string? cs=null;
   if(save) {
    cs=readConnection();if(string.IsNullOrWhiteSpace(cs))throw new ArgumentException("HOTMIGRATOR_DB eksik.");
    var b=new NpgsqlConnectionStringBuilder(cs);
    await output.WriteLineAsync($"SQL hedefi: {b.Host}:{b.Port} / {b.Database} — yalnız yeni kayıtlar eklenir.");
   }
   var progress=new ProgressWriter(output);
   List<SourceRecord> rows;
   if(args[0]=="fandom") {
    var snapshot=await new FandomClient(http,CatalogWorkspace.FandomCache).LoadAsync(progress,ct);
    rows=snapshot.Records;
    foreach(var p in snapshot.Pages)await output.WriteLineAsync($"{p.Page} @ {p.Revision}: {p.Records} kayıt, {p.MissingPhotos} fotoğrafsız, {p.SkippedRows} kapsam dışı/belirsiz yıl.");
   } else rows=await CatalogWorkspace.LoadAllAsync(http,progress,ct);
   foreach(var group in rows.GroupBy(r=>(Year:r.Raw["release_year"]?.GetValue<int>(),Segment:r.Raw["segment"]?.GetValue<string>())).OrderBy(g=>g.Key.Year).ThenBy(g=>g.Key.Segment))
    await output.WriteLineAsync($"{group.Key.Year} {group.Key.Segment}: {group.Count()}");
   await output.WriteLineAsync($"Toplam {rows.Count} kayıt; {rows.Sum(r=>r.Raw["images"]?.AsArray().Count??0)} fotoğraf bağlantısı.");
   if(save) {var count=await new CatalogStore(cs!).SaveAsync(rows,ct,insertOnly:true);await output.WriteLineAsync($"{count} yeni kayıt eklendi; mevcut kayıtlar ve kimlikler değişmedi.");}
   else await output.WriteLineAsync("SQL'e yazılmadı.");
   return 0;
  } catch(OperationCanceledException)when(ct.IsCancellationRequested){await error.WriteLineAsync("İptal edildi; tamamlanmamış SQL işlemi geri alındı.");return 130;}
  catch(Exception ex){await error.WriteLineAsync(ex is HttpRequestException or InvalidDataException ? ex.Message : "Katalog işlemi başarısız; bağlantı ve kaynak yapılandırmasını kontrol edin.");return 1;}
 }
 sealed class ProgressWriter(TextWriter output):IProgress<string>{public void Report(string s)=>output.WriteLine(s);}
}
