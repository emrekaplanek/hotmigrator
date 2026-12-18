namespace HotMigrator;

public static class CatalogWorkspace
{
 public static string Root {
  get {
   var dir=new DirectoryInfo(AppContext.BaseDirectory);
   while(dir!=null && !File.Exists(Path.Combine(dir.FullName,"cdn","control.mjs")))dir=dir.Parent;
   return dir?.FullName ?? Environment.CurrentDirectory;
  }
 }
 public static string FandomCache => Path.Combine(Directory.Exists(Path.Combine(Root,"cdn")) ? Root : Path.GetTempPath(),".fandom-cache");
 public static async Task<List<SourceRecord>> LoadAllAsync(HttpClient http,IProgress<string>? progress=null,CancellationToken ct=default,bool refresh=false) {
  var old=await new SnapshotClient(http).LoadAsync(progress,ct);
  var historical=await new FandomClient(http,FandomCache).LoadAsync(progress,ct,refresh);
  return [..historical.Records,..old];
 }
}
