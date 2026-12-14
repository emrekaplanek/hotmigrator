using System.Net;
using System.Text.Json;
using HotMigrator.Cli;
using Xunit;

namespace HotMigrator.Tests;

public class CliTests
{
    [Theory]
    [InlineData("import")]
    [InlineData("unknown")]
    [InlineData("--connection")]
    public async Task InvalidCommandsDoNotReadCredentialsOrDownload(string command)
    {
        using var http = NoNetwork();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var result = await CliCommand.RunAsync([command], http, output, error,
            () => throw new InvalidOperationException("Credentials must not be read"), TestContext.Current.CancellationToken);
        Assert.Equal(2, result);
        Assert.Contains("import --yes", error.ToString());
    }

    [Fact]
    public async Task HelpDoesNotRequireDatabaseOrNetwork()
    {
        using var http = NoNetwork();
        using var output = new StringWriter();
        var result = await CliCommand.RunAsync(["--help"], http, output, TextWriter.Null,
            () => throw new InvalidOperationException(), TestContext.Current.CancellationToken);
        Assert.Equal(0, result);
        Assert.Contains("inspect", output.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Password=top-secret")]
    [InlineData("Host=localhost;Port=top-secret")]
    public async Task InvalidDatabaseConfigurationIsRedactedBeforeDownload(string? connection)
    {
        using var http = NoNetwork();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var result = await CliCommand.RunAsync(["import", "--yes"], http, output, error, () => connection,
            TestContext.Current.CancellationToken);
        Assert.Equal(2, result);
        Assert.DoesNotContain("top-secret", output + error.ToString());
    }

    [Fact]
    public async Task InspectValidatesAllFilesWithoutReadingDatabaseConfiguration()
    {
        var requests = 0;
        using var http = new HttpClient(new Handler(request =>
        {
            requests++;
            var url = request.RequestUri!.ToString();
            Assert.StartsWith(SnapshotClient.BaseUrl, url);
            var path = url[SnapshotClient.BaseUrl.Length..];
            var count = path switch
            {
                "2015/mainline.json" => 5544,
                "2015/premium.json" => 1717,
                "2015/silver-series.json" => 1326,
                _ => 0
            };
            var json = JsonSerializer.Serialize(new
            {
                count,
                cars = Enumerable.Range(0, count).Select(i => new { id = $"fixture-{i}", title = "Fixture" })
            });
            return new(HttpStatusCode.OK) { Content = new StringContent(json) };
        }));
        using var output = new StringWriter();
        var result = await CliCommand.RunAsync(["inspect"], http, output, TextWriter.Null,
            () => throw new InvalidOperationException("Inspect must not read the database"), TestContext.Current.CancellationToken);
        Assert.Equal(0, result);
        Assert.Equal(39, requests);
        Assert.Contains("8587", output.ToString());
        Assert.Contains("SQL'e yazılmadı", output.ToString());
    }

    [Fact]
    public async Task InvalidSnapshotFailsWithoutWriting()
    {
        using var http = new HttpClient(new Handler(_ =>
            new(HttpStatusCode.OK) { Content = new StringContent("""{"count":1,"cars":[]}""") }));
        using var error = new StringWriter();
        var result = await CliCommand.RunAsync(["inspect"], http, TextWriter.Null, error, () => null,
            TestContext.Current.CancellationToken);
        Assert.Equal(1, result);
        Assert.Contains("doğrulaması başarısız", error.ToString());
    }

    [Fact]
    public async Task ErrorDetailsCannotLeakSecrets()
    {
        using var http = new HttpClient(new Handler(_ => throw new HttpRequestException("Password=top-secret")));
        using var output = new StringWriter();
        using var error = new StringWriter();
        var result = await CliCommand.RunAsync(["inspect"], http, output, error, () => null,
            TestContext.Current.CancellationToken);
        Assert.Equal(1, result);
        Assert.DoesNotContain("top-secret", output + error.ToString());
    }

    [Fact]
    public async Task CancellationReturnsDedicatedExitCode()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var http = NoNetwork();
        using var error = new StringWriter();
        var result = await CliCommand.RunAsync(["inspect"], http, TextWriter.Null, error,
            () => null, cancellation.Token);
        Assert.Equal(130, result);
        Assert.Contains("iptal", error.ToString());
    }

    static HttpClient NoNetwork() => new(new Handler(_ => throw new InvalidOperationException("Unexpected network access")));

    sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(respond(request));
        }
    }
}
