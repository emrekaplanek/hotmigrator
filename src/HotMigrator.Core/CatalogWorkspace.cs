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
  return await new SnapshotClient(http).LoadRangeAsync(1968,2027,progress,ct);
 }
}
