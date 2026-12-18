using System.Net;
using System.Text.Json.Nodes;
using HotMigrator;
using Npgsql;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace HotMigrator.Tests;

public class FandomTests
{
 const string Image="https://static.wikia.nocookie.net/hotwheels/images/a/ab/Car.jpg/revision/latest?cb=1";
 static string Payload(string html,int revision=123)=>new JsonObject { ["parse"]=new JsonObject { ["title"]="Test series",["revid"]=revision,["text"]=new JsonObject{["*"]=html} } }.ToJsonString();
 static SourceRecord Record(string path,string name="Original")=>new(path,new JsonObject{
  ["id"]="fandom-test-1",["title"]=name,["sku"]="R0916",["release_year"]=2010,["segment"]="Mainline",["images"]=new JsonArray(Image.Split('?')[0])
 },new JsonObject{["source_page"]="Test"},FandomClient.Repository,"123","https://hotwheels.fandom.com/wiki/Test?oldid=123");

 [Fact] public void SameCodeColorsAndRowspansStaySeparateAndUnknownFieldsStayNull()
 {
  var html=$"""
   <table><tr><th>Toy #</th><th>Col.#</th><th>Model Name</th><th>Series</th><th>Series #</th><th>Photo</th></tr>
   <tr><td rowspan="2">R0916</td><td rowspan="2">001</td><td>Shelby GT500</td><td>New Models</td><td>1/44</td><td><a href="{Image}">photo</a></td></tr>
   <tr><td>Shelby GT500 (2nd Color)</td><td>New Models</td><td>1/44</td><td><a href="{Image.Replace("Car.jpg","Green.jpg")}">photo</a></td></tr></table>
   """;
  var rows=FandomClient.Parse(new("Test","Mainline","Mainline",2010),Payload(html)).Records;
  Assert.Equal(2,rows.Count);Assert.NotEqual(rows[0].Id,rows[1].Id);
  Assert.All(rows,r=>{Assert.Equal("R0916",r.Raw["sku"]!.GetValue<string>());Assert.Null(r.Raw["body_color"]);Assert.Null(r.Raw["scale"]);Assert.Equal("001",r.Raw["mainline_index"]!.GetValue<string>());});
  var refreshed=FandomClient.Parse(new("Test","Mainline","Mainline",2010),Payload(html.Replace("cb=1","cb=2"),456)).Records;
  Assert.Equal(rows.Select(r=>r.Id),refreshed.Select(r=>r.Id));
 }

 [Fact] public void ParentYearSurvivesNestedThemesAndOutOfScopeYearsAreSkipped()
 {
  string Table(string code)=>$"<table><tr><th>Toy #</th><th>Casting Name</th><th>Body Color</th><th>Wheel Type</th><th>Photo</th></tr><tr><td>{code}</td><td>Bus</td><td>Red</td><td>RR</td><td><a href='{Image}'>photo</a></td></tr></table>";
  var html="<h2>2009</h2>"+Table("OLD")+"<h2>2011</h2><h3>Theme A</h3>"+Table("ONE")+"<h3>Theme B</h3>"+Table("TWO")+"<h2>2025</h2>"+Table("FUTURE");
  var snapshot=FandomClient.Parse(new("Test","Premium","Nostalgic Brands"),Payload(html));
  Assert.Equal(2,snapshot.Records.Count);Assert.Equal(2,snapshot.Pages[0].SkippedRows);
  Assert.All(snapshot.Records,r=>Assert.Equal(2011,r.Raw["release_year"]!.GetValue<int>()));
 }

 [Fact] public void MultiplePhotosAreKeptButRealVehiclePhotosAndUnsafeLinksAreExcluded()
 {
  var html=$"<table><tr><th>Toy #</th><th>Model Name</th><th>Real Car</th><th>Model Car</th><th>Photo Carded</th></tr><tr><td>R1234</td><td>Car</td><td><a href='{Image.Replace("Car.jpg","Real.jpg")}'>real</a></td><td><a href='{Image}'>loose</a></td><td><a href='{Image.Replace("Car.jpg","Card.jpg")}'>card</a><a href='https://localhost/private.jpg'>bad</a></td></tr></table>";
  var row=Assert.Single(FandomClient.Parse(new("Test","Premium","Dragstrip Demons",2010),Payload(html)).Records);
  Assert.Equal(2,row.Raw["images"]!.AsArray().Count);Assert.DoesNotContain("Real.jpg",row.Raw["images"]!.ToJsonString());
  Assert.False(FandomClient.IsImage("https://static.wikia.nocookie.net.evil.test/hotwheels/images/a/ab/a.jpg",out _));
 }

 [Fact] public void NewSourceCannotModifyOutOfScopeYears()
 {
  var row=Record("test");row.Raw["release_year"]=2015;
  Assert.Throws<InvalidDataException>(()=>FandomClient.Validate(row));
 }

 [Fact] public void HistoricalSilverUsesTheExistingCatalogCategoryName()
 {
  var html=$"<table><tr><th>Toy #</th><th>Model Name</th><th>Photo</th></tr><tr><td>X1234</td><td>Car</td><td><a href='{Image}'>photo</a></td></tr></table>";
  var row=Assert.Single(FandomClient.Parse(new("Test","Silver","Flying Customs",2013),Payload(html)).Records);
  Assert.Equal("Silver Series",row.Raw["segment"]!.GetValue<string>());
  Assert.Equal("Flying Customs",row.Raw["series_name"]!.GetValue<string>());
 }

 [Fact] public async Task ApiRefusalStopsInsteadOfSilentlyImportingPartialCoverage()
 {
  using var http=new HttpClient(new Refused());
  var ex=await Assert.ThrowsAsync<HttpRequestException>(()=>new FandomClient(http).LoadAsync(ct:TestContext.Current.CancellationToken));
  Assert.Equal(HttpStatusCode.Forbidden,ex.StatusCode);
 }
 sealed class Refused:HttpMessageHandler {protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct){Assert.Contains("api.php?action=parse",r.RequestUri!.AbsoluteUri);return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));}}

 [Fact] public async Task FreshMachinesUsePinnedRevisionsAndDamagedOrWrongRevisionCachesAreRefetched()
 {
  var cache=Path.Combine(Path.GetTempPath(),"fandom-cache-test-"+Guid.NewGuid());var handler=new PinnedPages();
  using var http=new HttpClient(handler);var client=new FandomClient(http,cache);var ct=TestContext.Current.CancellationToken;
  try {
   var first=await client.LoadAsync(ct:ct);Assert.Equal(FandomClient.Sources.Length,handler.Requests);
   await client.LoadAsync(ct:ct);Assert.Equal(FandomClient.Sources.Length,handler.Requests);
   var file=Directory.GetFiles(cache,"*.json")[0];await File.WriteAllTextAsync(file,"{\"parse\":{\"revid\":1}}",ct);
   var second=await client.LoadAsync(ct:ct);Assert.Equal(FandomClient.Sources.Length+1,handler.Requests);
   Assert.Equal(first.Records.Select(r=>r.Id),second.Records.Select(r=>r.Id));
   await File.WriteAllTextAsync(file,"damaged",ct);await client.LoadAsync(ct:ct);Assert.Equal(FandomClient.Sources.Length+2,handler.Requests);
  } finally {Directory.Delete(cache,true);}
 }
 sealed class PinnedPages:HttpMessageHandler {
  public int Requests;
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){
   Requests++;var query=request.RequestUri!.Query;Assert.Contains("oldid=",query);
   var id=int.Parse(System.Text.RegularExpressions.Regex.Match(query,@"oldid=(\d+)").Groups[1].Value);
   var html=$"<h2>2010</h2><table><tr><th>Toy #</th><th>Model Name</th><th>Photo</th></tr><tr><td>{id}</td><td>Car</td><td><a href='{Image}'>photo</a></td></tr></table>";
   return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Payload(html,id))});
  }
 }

 [DatabaseFact] public async Task ReimportPreservesIdsAndContentsAndInvalidYearRollsBack()
 {
  var cs=Environment.GetEnvironmentVariable("HOTMIGRATOR_TEST_DB")!;var path="test/fandom/"+Guid.NewGuid();var store=new CatalogStore(cs);
  try {
   var row=Record(path);Assert.Equal(1,await store.SaveAsync([row],insertOnly:true));
   await using var db=new NpgsqlConnection(cs);await db.OpenAsync();
   async Task<string> Fingerprint(){await using var cmd=new NpgsqlCommand("SELECT variant_id::text || catalog::text || imported_at::text FROM catalog_variants WHERE source_repository=@repo AND source_path=@p",db);cmd.Parameters.AddWithValue("repo",FandomClient.Repository);cmd.Parameters.AddWithValue("p",path);return (string)(await cmd.ExecuteScalarAsync())!;}
   var first=await Fingerprint();Assert.Equal(0,await store.SaveAsync([Record(path,"Changed")],insertOnly:true));Assert.Equal(first,await Fingerprint());
   var valid=Record(path);valid.Raw["id"]="fandom-second";
   var invalid=Record(path);invalid.Raw["release_year"]=2015;
   await Assert.ThrowsAsync<InvalidDataException>(()=>store.SaveAsync([valid,invalid],insertOnly:true));
   await using var count=new NpgsqlCommand("SELECT count(*) FROM catalog_variants WHERE source_path=@p",db);count.Parameters.AddWithValue("p",path);Assert.Equal(1L,await count.ExecuteScalarAsync());
  } finally {
   await using var db=new NpgsqlConnection(cs);await db.OpenAsync();await using var cmd=new NpgsqlCommand("DELETE FROM catalog_variants WHERE source_repository=@repo AND source_path=@p",db);cmd.Parameters.AddWithValue("repo",FandomClient.Repository);cmd.Parameters.AddWithValue("p",path);await cmd.ExecuteNonQueryAsync();
  }
 }
}
