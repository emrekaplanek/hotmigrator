using System.Diagnostics;
using System.Text.Json;
using Npgsql;

namespace HotMigrator;

public sealed record PhotoDownloadStatus(int Total,int Ready,int Files,int Failed,DateTimeOffset? Time,
 string Phase,string? Id,bool Active,string? Folder);
public sealed record SetupEnvironment(string Database,long CatalogCount,string? PhotoFolder,PhotoDownloadStatus? Photos,IReadOnlyList<string> Problems);

public class CatalogSetupService
{
 public int FirstYear {get;set;}=1968;
 public string YearRange=>$"{FirstYear}–2027";
 public CatalogReconciliationPlan? Plan {get;private set;}
 public CatalogReconciliationResult? Result {get;private set;}
 public string PlanDescription=>Plan is null?"Yalnız diecastDb verileri ve fotoğrafları hazırlanır.":$"{Plan.Insertions.Count:N0} yeni kayıt · {Plan.Promotions.Count:N0} kimliği korunarak birleştirme · {Plan.Retirements.Count:N0} eski Fandom kaydı yedek arşive · {Plan.Protected.Count:N0} ilişkili kayıt korunacak.";
 public string ResultDescription=>Result is null?"Katalog hazır.":$"{Result.Added:N0} yeni kayıt eklendi; {Result.Enriched:N0} kayıt aynı kimlikle tamamlandı; {Result.Archived:N0} eski Fandom kaydı yedek arşive taşındı. {Result.Protected:N0} ilişkili kayıt korundu.";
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
  var rows=await new SnapshotClient(http).LoadRangeAsync(FirstYear,2027,progress,ct);
  progress.Report("Mevcut Fandom kayıtları ve kalıcı kimlikler karşılaştırılıyor…");
  var cs=Environment.GetEnvironmentVariable("HOTMIGRATOR_DB")??throw new InvalidOperationException("Yerel veritabanı bağlantısı eksik.");
  Plan=await CatalogReconciliation.Preview(cs,rows,ct);return rows;
 }
 public virtual async Task<int> SaveAsync(List<SourceRecord> rows,CancellationToken ct) {
  var cs=Environment.GetEnvironmentVariable("HOTMIGRATOR_DB")??throw new InvalidOperationException("Yerel veritabanı bağlantısı eksik.");
  var plan=Plan??await CatalogReconciliation.Preview(cs,rows,ct);
  Result=await CatalogReconciliation.Apply(cs,plan,token=>CatalogBackup.Create(cs,token),ct);return Result.Added;
 }
 public virtual async Task PreparePhotosAsync(IProgress<string> progress,CancellationToken ct) {
  progress.Report("Fotoğraf bileşenleri ve yerel servis hazırlanıyor…");
  await CaptureAsync(OperatingSystem.IsWindows()?"python":"python3",
   ["scripts/setup-catalog.py","--photos-only","--background-download"],ct,environment:new Dictionary<string,string>{{"HOTMIGRATOR_CATALOG_DATABASE",new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("HOTMIGRATOR_DB")!).Database!}});
  progress.Report("Fotoğraf indirmesi başlatıldı.");
 }
 static async Task<string> CaptureAsync(string executable,string[] args,CancellationToken ct,string? cwd=null,IProgress<string>? progress=null,IReadOnlyDictionary<string,string>? environment=null) {
  var info=new ProcessStartInfo(executable){WorkingDirectory=cwd??CatalogWorkspace.Root,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  if(executable.StartsWith("python",StringComparison.OrdinalIgnoreCase))info.Environment["PYTHONUTF8"]="1";
  if(environment is not null)foreach(var (key,value) in environment)info.Environment[key]=value;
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
