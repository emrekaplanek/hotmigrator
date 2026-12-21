using Npgsql;

namespace HotMigrator.Cli;

public static class CliCommand
{
    const string Usage = """
        HotMigrator CLI — grafik oturumu gerektirmez.
        inspect       Sabit snapshot'ı doğrula; SQL'e yazma.
        import --yes  Snapshot'ı doğrula ve HOTMIGRATOR_DB hedefine kaydet.
        catalog inspect      1968–2027 diecastDb dosyalarını doğrula; SQL'e yazma.
        catalog plan         Mevcut Fandom kayıtlarıyla karşılaştır; SQL'e yazma.
        catalog import --yes Yedekle; diecastDb ile birleştir ve eksikleri ekle.
        fandom inspect       Fandom 2010–2014 Mainline/Premium/Silver önizlemesi.
        --help        Yardımı göster.
        Bağlantıyı ortam değişkeninde verin; parola argümanı desteklenmez.
        Çıkış: 0 başarılı, 1 işlem hatası, 2 kullanım/yapılandırma hatası, 130 iptal.
        """;

    public static async Task<int> RunAsync(string[] args, HttpClient http,
        TextWriter output, TextWriter error, Func<string?> readConnection,
        CancellationToken cancellationToken = default)
    {
        if (args.FirstOrDefault() is "catalog" or "fandom")
            return await HistoricalCommand.RunAsync(args,http,output,error,readConnection,cancellationToken);
        if (args.Length == 0 || args is ["--help"] or ["-h"])
        {
            await output.WriteLineAsync(Usage);
            return 0;
        }
        var inspect = args is ["inspect"];
        var import = args is ["import", "--yes"];
        if (!inspect && !import)
        {
            await error.WriteLineAsync("Geçersiz komut. SQL kaydı için 'import --yes' gerekir.");
            await error.WriteLineAsync(Usage);
            return 2;
        }

        NpgsqlConnectionStringBuilder? connection = null;
        if (import)
        {
            try
            {
                var value = readConnection();
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException();
                connection = new NpgsqlConnectionStringBuilder(value);
                if (string.IsNullOrWhiteSpace(connection.Host) ||
                    string.IsNullOrWhiteSpace(connection.Database) ||
                    string.IsNullOrWhiteSpace(connection.Username))
                    throw new ArgumentException();
            }
            catch (ArgumentException)
            {
                await error.WriteLineAsync("HOTMIGRATOR_DB geçersiz veya eksik; Host, Database ve Username gerekli. SQL'e yazılmadı.");
                return 2;
            }
            // Never echo credentials or complete connection strings.
            // JSON encoding prevents terminal control characters in the target label.
            await output.WriteLineAsync("SQL hedefi: " + System.Text.Json.JsonSerializer.Serialize(new
            {
                host = connection.Host, port = connection.Port, database = connection.Database
            }));
        }

        try
        {
            var rows = await new SnapshotClient(http).LoadAsync(new ConsoleProgress(output), cancellationToken);
            await output.WriteLineAsync($"39 dosya, {rows.Count} kaynak kaydı doğrulandı.");
            await output.WriteLineAsync("Mainline: 5544; Premium: 1717; Silver: 1326. 2027 kısmi.");
            if (inspect)
            {
                await output.WriteLineAsync("SQL'e yazılmadı.");
                return 0;
            }

            var count = await new CatalogStore(connection!.ConnectionString).SaveAsync(rows, cancellationToken);
            await output.WriteLineAsync($"{count} kayıt kaydedildi; mevcut kalıcı ID'ler korundu.");
            return 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await error.WriteLineAsync("İşlem iptal edildi; tamamlanmamış SQL transaction'ı geri alınır.");
            return 130;
        }
        catch (Exception exception)
        {
            // Exception messages may contain connection strings, server details or credentials.
            var reason = exception switch
            {
                OperationCanceledException => "Ağ isteği zaman aşımına uğradı.",
                HttpRequestException => "Kaynak dosyası indirilemedi.",
                InvalidDataException => "Snapshot doğrulaması başarısız.",
                System.Text.Json.JsonException => "Kaynak JSON okunamadı.",
                NpgsqlException => "PostgreSQL işlemi başarısız.",
                _ => "İşlem tamamlanamadı."
            };
            await error.WriteLineAsync(reason + " Tamamlanmamış SQL transaction'ı geri alınır.");
            return 1;
        }
    }

    sealed class ConsoleProgress(TextWriter output) : IProgress<string>
    {
        public void Report(string value) => output.WriteLine(value);
    }
}
