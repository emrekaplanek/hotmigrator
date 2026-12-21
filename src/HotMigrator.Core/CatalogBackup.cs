using System.Diagnostics;
using System.Text.Json;
using Npgsql;
namespace HotMigrator;
public static class CatalogBackup {
 public static async Task<string> Create(string connection,CancellationToken ct=default){
  var b=new NpgsqlConnectionStringBuilder(connection);
  if(Environment.GetEnvironmentVariable("HOTMIGRATOR_PREPARED_BACKUP") is {Length:>0} prepared){
   using var manifest=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(prepared,"manifest.json"),ct));var m=manifest.RootElement;
   if(!m.GetProperty("complete").GetBoolean()||m.GetProperty("database").GetString()!=b.Database)throw new InvalidOperationException("Önceden alınan yedek hedefle uyuşmuyor.");
   await using var archive=File.OpenRead(Path.Combine(prepared,"hotmigrator.dump"));var hash=Convert.ToHexStringLower(await System.Security.Cryptography.SHA256.HashDataAsync(archive,ct));
   if(hash!=m.GetProperty("dump_sha256").GetString()||!File.Exists(Path.Combine(prepared,"fandom-original-records.json")))throw new InvalidOperationException("Yedek bütünlüğü doğrulanamadı.");
   await using var db=new NpgsqlConnection(connection);await db.OpenAsync(ct);await using var cmd=new NpgsqlCommand(CatalogReconciliation.FingerprintSql,db);
   if((string)(await cmd.ExecuteScalarAsync(ct))! !=m.GetProperty("catalog_fingerprint").GetString())throw new InvalidOperationException("Yedekten sonra katalog değişmiş; yeniden yedek alın.");return prepared;
  }
  if(b.Host is not ("localhost" or "127.0.0.1")||b.Port!=54329)throw new InvalidOperationException("Otomatik yedek yalnız yerel Compose hedefini destekler; bu hedef için yedek adaptörü gerekli.");
  var info=new ProcessStartInfo(OperatingSystem.IsWindows()?"python":"python3"){WorkingDirectory=CatalogWorkspace.Root,RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true};
  info.Environment["PYTHONUTF8"]="1";foreach(var arg in new[]{"scripts/backup-catalog.py","--database",b.Database!})info.ArgumentList.Add(arg);
  using var process=Process.Start(info)??throw new InvalidOperationException("Yedek süreci başlatılamadı.");using var registration=ct.Register(()=>{try{process.Kill(true);}catch(InvalidOperationException){}});
  var output=process.StandardOutput.ReadToEndAsync(ct);var error=process.StandardError.ReadToEndAsync(ct);await process.WaitForExitAsync(ct);var text=await output;await error;
  if(process.ExitCode!=0)throw new InvalidOperationException("Veritabanı/fotoğraf yedeği tamamlanamadı; katalog değiştirilmedi. Fotoğraf indiricisini duraklatıp tekrar deneyin.");
  using var j=JsonDocument.Parse(text.Trim());var directory=j.RootElement.GetProperty("directory").GetString()!;
  if(!j.RootElement.GetProperty("complete").GetBoolean()||!File.Exists(Path.Combine(directory,"manifest.json")))throw new InvalidOperationException("Yedek doğrulanamadı.");return directory;
 }
}
