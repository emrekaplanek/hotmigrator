using System.Diagnostics;
using System.Text.Json;
using Npgsql;

namespace HotMigrator;

public sealed record PhotoDownloadStatus(int Total,int Ready,int Files,int Failed,DateTimeOffset? Time,
 string Phase,string? Id,bool Active,string? Folder);
public sealed record SetupEnvironment(string Database,long CatalogCount,string? PhotoFolder,PhotoDownloadStatus? Photos,IReadOnlyList<string> Problems);

public class CatalogSetupService
{
 public virtual async Task<SetupEnvironment> InspectAsync(CancellationToken ct)
 {
  var problems=new List<string>();long count=0;var target="localhost:54329 / hotmigrator";PhotoDownloadStatus? photos=null;
  try {
   var node=(await CaptureAsync("node",["--version"],ct)).Trim();
   if(!Version.TryParse(node.TrimStart('v'),out var version)||version.Major<24)throw new InvalidOperationException();
   photos=JsonSerializer.Deserialize<PhotoDownloadStatus>(await CaptureAsync("node",["control.mjs"],ct,Path.Combine(CatalogWorkspace.Root,"cdn")),JsonSerializerOptions.Web);
  } catch(Exception ex)when(ex is not OperationCanceledException){problems.Add("Node.js 24 ve npm kurulu olmalı; kurulumdan sonra uygulamayı yeniden açın.");}
  try {await CaptureAsync("docker",["info","--format","{{.ServerVersion}}"],ct);}
  catch(Exception ex)when(ex is not OperationCanceledException){problems.Add("Docker Desktop'ı açın ve çalışmaya hazır olmasını bekleyin.");}
  try {
   var cs=Environment.GetEnvironmentVariable("HOTMIGRATOR_DB");if(string.IsNullOrWhiteSpace(cs))throw new InvalidOperationException();
   var b=new NpgsqlConnectionStringBuilder(cs){Timeout=5};target=$"{b.Host}:{b.Port} / {b.Database}";
   await using var db=new NpgsqlConnection(b.ConnectionString);await db.OpenAsync(ct);
   await using var exists=new NpgsqlCommand("SELECT to_regclass('public.catalog_variants') IS NOT NULL",db);
   if((bool)(await exists.ExecuteScalarAsync(ct))!) {await using var cmd=new NpgsqlCommand("SELECT count(*) FROM public.catalog_variants",db);count=(long)(await cmd.ExecuteScalarAsync(ct))!;}
  }catch(Exception ex)when(ex is not OperationCanceledException){problems.Add("Yerel veritabanına ulaşılamadı. Docker'ı açıp uygulamayı scripts/run-local.py ile başlatın.");}
  return new(target,count,photos?.Folder,photos,problems);
 }
 public virtual async Task<List<SourceRecord>> LoadAsync(IProgress<string> progress,CancellationToken ct) {
  using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(60)};
  return await CatalogWorkspace.LoadAllAsync(http,progress,ct);
 }
 public virtual Task<int> SaveAsync(List<SourceRecord> rows,CancellationToken ct) {
  var cs=Environment.GetEnvironmentVariable("HOTMIGRATOR_DB")??throw new InvalidOperationException("Yerel veritabanı bağlantısı eksik.");
  return new CatalogStore(cs).SaveAsync(rows,ct,insertOnly:true);
 }
 public virtual async Task PreparePhotosAsync(IProgress<string> progress,CancellationToken ct) {
  progress.Report("Fotoğraf bileşenleri ve yerel servis hazırlanıyor…");
  await CaptureAsync(OperatingSystem.IsWindows()?"python":"python3",
   ["scripts/setup-catalog.py","--photos-only","--background-download"],ct);
  progress.Report("Fotoğraf indirmesi başlatıldı.");
 }
 static async Task<string> CaptureAsync(string executable,string[] args,CancellationToken ct,string? cwd=null,IProgress<string>? progress=null) {
  var info=new ProcessStartInfo(executable){WorkingDirectory=cwd??CatalogWorkspace.Root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  if(executable.StartsWith("python",StringComparison.OrdinalIgnoreCase))info.Environment["PYTHONUTF8"]="1";
  foreach(var arg in args)info.ArgumentList.Add(arg);
  using var process=Process.Start(info)??throw new InvalidOperationException("İşlem başlatılamadı.");
  using var registration=ct.Register(()=>{try{if(!process.HasExited)process.Kill(entireProcessTree:true);}catch(InvalidOperationException){}});
  var output=new List<string>();var error=new List<string>();
  async Task Read(StreamReader reader,List<string> lines){while(await reader.ReadLineAsync(ct) is {} line){lines.Add(line);if(!string.IsNullOrWhiteSpace(line))progress?.Report(line);}}
  await Task.WhenAll(Read(process.StandardOutput,output),Read(process.StandardError,error),process.WaitForExitAsync(ct));
  if(process.ExitCode!=0)throw new InvalidOperationException(error.LastOrDefault(s=>!string.IsNullOrWhiteSpace(s))??"İşlem tamamlanamadı.");
  return string.Join('\n',output);
 }
}
