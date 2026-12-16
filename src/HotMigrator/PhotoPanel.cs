using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace HotMigrator;

public sealed class PhotoPanel : StackPanel
{
    record Snapshot(int Total, int Ready, int Files, int Failed, DateTimeOffset? Time,
                    string Phase, string? Id, bool Active, string? Folder);

    readonly TextBlock status = Label("Durum okunuyor…", 18);
    readonly TextBlock counts = Label("", 16);
    readonly TextBlock updated = Label("", 13);
    readonly TextBlock notice = Label("", 14);
    readonly ProgressBar progress = new() { Height = 12 };
    readonly Button start = new() { Content = "İndirmeyi başlat", IsEnabled = false };
    readonly Button pause = new() { Content = "Duraklat", IsEnabled = false };
    readonly Button retry = new() { Content = "Hatalıları yeniden dene", IsEnabled = false };
    readonly Button openFolder = new() { Content = "İndirme konumuna git", IsEnabled = false };
    readonly CheckBox permission = new() { Content = "Kaynak iznini ve bekleme süresini kontrol ettim." };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
    Snapshot? current;
    bool busy;

    static TextBlock Label(string text, int size) =>
        new() { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };

    public PhotoPanel()
    {
        Margin = new Thickness(28);
        Spacing = 16;
        Children.Add(Label("Araç fotoğrafları", 27));
        Children.Add(Label("Yerel SQL kataloğundaki fotoğrafları indirir. Katalog kayıtları değişmez.", 15));
        Children.Add(status);
        Children.Add(progress);
        Children.Add(counts);
        Children.Add(updated);
        Children.Add(permission);
        Children.Add(new WrapPanel { Children = { start, pause, retry, openFolder } });
        foreach (var button in new[] {start,pause,retry,openFolder}) button.Margin = new Thickness(0,0,12,6);
        Children.Add(notice);
        Children.Add(Label("Aynı anda 20 fotoğraf indirilir. Pencereyi kapatsanız da sürer. Duraklatma, devam eden dosyalar işlendikten sonra uygulanır.",14));
        start.Click += async (_,_) => await Refresh("start");
        retry.Click += async (_,_) => await Refresh("retry");
        pause.Click += async (_,_) => await Refresh("pause");
        openFolder.Click += (_,_) => OpenFolder();
        permission.IsCheckedChanged += (_,_) => Buttons();
        timer.Tick += async (_,_) => await Refresh();
        AttachedToVisualTree += async (_,_) => { timer.Start(); await Refresh(); };
        DetachedFromVisualTree += (_,_) => Stop();
    }

    public void Stop() => timer.Stop();

    void OpenFolder()
    {
        if (current?.Folder is not { Length: > 0 } folder) return;
        try
        {
            Directory.CreateDirectory(folder);
            var info = new ProcessStartInfo {
                FileName = OperatingSystem.IsMacOS() ? "open" : OperatingSystem.IsWindows() ? "explorer.exe" : "xdg-open",
                UseShellExecute = false
            };
            info.ArgumentList.Add(folder);
            using var process = Process.Start(info);
        }
        catch { notice.Text = $"Klasör açılamadı: {folder}"; }
    }

    void Buttons()
    {
        start.IsEnabled = !busy && current is { Active:false } && permission.IsChecked == true;
        retry.IsEnabled = start.IsEnabled && current!.Failed > 0;
        pause.IsEnabled = !busy && current is { Active:true, Phase:"running", Id:not null };
        openFolder.IsEnabled = current?.Folder is { Length: > 0 };
    }

    static Process Run(bool read, params string[] args)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName,"cdn","control.mjs"))) dir = dir.Parent;
        if (dir == null) throw new FileNotFoundException();
        var info = new ProcessStartInfo("node") {
            WorkingDirectory = Path.Combine(dir.FullName,"cdn"), UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardOutput = read
        };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new InvalidOperationException();
    }

    async Task Refresh(string action = "")
    {
        if (busy) return;
        busy = true;
        Buttons();
        try
        {
            if (action is "start" or "retry")
            {
                permission.IsChecked = false;
                using var child = action == "retry" ? Run(false,"sync.mjs","--retry") : Run(false,"sync.mjs");
                await Task.Delay(600);
                if (child.HasExited && child.ExitCode != 0)
                    throw new InvalidOperationException();
            }
            using var control = action == "pause" ? Run(true,"control.mjs","pause",current!.Id!) : Run(true,"control.mjs");
            var output = await control.StandardOutput.ReadToEndAsync();
            await control.WaitForExitAsync();
            if (control.ExitCode != 0) throw new InvalidOperationException();
            var s = JsonSerializer.Deserialize<Snapshot>(output, JsonSerializerOptions.Web)
                    ?? throw new InvalidOperationException();
            current = s;
            var remaining = Math.Max(0,s.Total-s.Ready-s.Failed);
            status.Text = s.Phase switch {
                "running" => "İndirme ve dosya kontrolü sürüyor",
                "pausing" => "Duraklatılıyor…",
                "paused" => "Duraklatıldı",
                "interrupted" => "İşlem kesildi. Kaldığınız yerden devam edebilirsiniz.",
                "error" => "İşlem durdu. Docker, PostgreSQL ve disk alanını kontrol edin.",
                "HTTP 403" => "Durduruldu · Kaynak erişimi reddetti (HTTP 403)",
                "finished" when s.Total == s.Ready => "Tüm fotoğraflar hazır",
                "finished" => "İşlem sona erdi. Eksik fotoğraflar var.",
                _ when s.Phase.StartsWith("HTTP") => "Kaynak yanıtı nedeniyle durdu · " + s.Phase,
                _ => "Başlatılmadı"
            };
            progress.Maximum = Math.Max(1,s.Total);
            progress.Value = s.Ready;
            counts.Text = $"Hazır  {s.Ready:N0} / {s.Total:N0}    •    Başarısız  {s.Failed:N0}    •    Kalan  {remaining:N0}    •    Benzersiz dosya  {s.Files:N0}";
            updated.Text = s.Time is {} t ? $"Son ilerleme  {t.LocalDateTime:G}   ·   Kalan sayısına hatalar dahil değildir." : "İlk çalıştırmada adresler katalogdan okunur.";
            start.Content = s.Total == 0 ? "İndirmeyi başlat" : "Kaldığı yerden devam et";
            permission.IsVisible = !s.Active;
            notice.Text = s.Phase.StartsWith("HTTP") ? "Erişim izni doğrulanmadan yeniden denemeyin." : "";
        }
        catch
        {
            current = null;
            status.Text = "İşlem doğrulanamadı. Node.js 24, cdn klasörü, npm ci ve Docker kurulumunu kontrol edin.";
        }
        finally { busy = false; Buttons(); }
    }
}
