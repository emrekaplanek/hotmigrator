using System.Runtime.InteropServices;

namespace HotMigrator.Cli;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler interrupt = (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += interrupt;
        using var terminate = OperatingSystem.IsWindows() ? null :
            PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
            {
                context.Cancel = true;
                cancellation.Cancel();
            });
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            return await CliCommand.RunAsync(args, http, Console.Out, Console.Error,
                () => Environment.GetEnvironmentVariable("HOTMIGRATOR_DB"), cancellation.Token);
        }
        finally
        {
            Console.CancelKeyPress -= interrupt;
        }
    }
}
