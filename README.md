# HotMigrator

HotCollect'ten bağımsız katalog çekme uygulaması. C# / .NET 10, Avalonia masaüstü arayüzü, grafik bağımlılığı olmayan CLI ve PostgreSQL (Docker Compose). Windows, Linux ve macOS için kaynak koddan çalıştırılır. Ana HotCollect'e bağlantı, Showcase, scraper ve piyasa değerlemesi yoktur.

**Yeni bilgisayarda veya Codex ile devam etmek için:** önce [AGENTS.md](AGENTS.md) ve [yerel kurulum / çalışma devri rehberini](docs/LOCAL-SETUP.md) okuyun. Rehber sıfırdan kurulum, güvenli parola üretimi, ayrı SQL testi ve kalıcı varyant ID'lerini koruyarak veritabanı taşıma adımlarını içerir. Git pull veritabanını ve `.env` dosyasını taşımaz.

**Hazır veritabanı yedeğiyle evde kurulum:** kullanıcıdan/Drive'dan ZIP paketini alıp [doğrudan geri yükleme rehberini](docs/RESTORE-BACKUP.md) uygulayın. Yedek tüm mevcut kalıcı ID'leri korur; GitHub'a eklenmez.

HotCollect için [PostgreSQL, NGINX ve Varnish kurulumunu](cdn/README.md) izleyin.

## Grafik arayüzü olmayan sunucu

[Sunucu rehberi](docs/SERVER.md): Docker ile host üzerinde .NET veya grafik paketleri kurmadan CLI çalıştırabilirsiniz. Önce yerel ortamı oluşturup PostgreSQL'i başlatın; mevcut ID'ler gerekiyorsa hazır yedeği ilk importtan önce yükleyin.

```sh
python3 scripts/init-local.py
docker compose up -d --wait
docker compose build cli
python3 scripts/run-cli.py --docker inspect
# Yerel hotmigrator veritabanına yazmak için:
python3 scripts/run-cli.py --docker import --yes
```

`inspect` SQL'e yazmaz. `import --yes`, aynı ortak katalog koduyla tek transaction kullanır. Komut tamamlanıp çıkar; web servisi açılmaz. .NET SDK kuruluysa `dotnet run --project src/HotMigrator.Cli -- inspect` de kullanılabilir.

## Çalıştırma

.NET 10 SDK, Docker Compose ve Python 3 gereklidir. Repo kökünde:

```sh
python3 scripts/init-local.py
docker compose up -d --wait
python3 scripts/run-local.py
```

Windows PowerShell'de `python3` yerine `python` kullanın. Elle başlatma için uygulama `HOTMIGRATOR_DB` ortam değişkenini okur; bağlantı şablonu `Host=localhost;Port=54329;Database=hotmigrator;Username=hotmigrator;Password=<yerel parola>` olur. Sırları komut geçmişine veya Git'e yazmayın.
Masaüstü sürümü için Linux'ta grafik oturumu ve Avalonia'nın yerel X11/font bağımlılıkları gerekir. Varsayılan Compose servisi veritabanıdır; isteğe bağlı `cli` servisi grafik gerektirmez. Masaüstü uygulaması host üzerinde çalışır.

### Yerel Mac ortamı

SDK kullanıcı dizinine (`~/.dotnet`) kuruluysa terminalde `export PATH="$HOME/.dotnet:$PATH"` kullanın. `dotnet --info` çıktısında .NET 10 ve Mac mimarinize uygun SDK görünmelidir. Cloud'a özgü `DOTNET_CLI_HOME` veya `NUGET_PACKAGES` ayarları gerekmez.

Mevcut `.env` dosyasını koruyun. Compose veritabanını başlattıktan sonra Python 3 ile bağlantıyı yalnız uygulama sürecine aktarabilirsiniz; parola ekrana veya komut satırı argümanlarına yazılmaz:

```sh
docker compose up -d --wait
python3 scripts/run-local.py
```

Bu komut `hotmigrator` veritabanını hedefler; snapshot inceleme SQL'e yazmaz. Durdurmak için `docker compose stop` kullanın. Kalıcı veriyi korumak için `docker compose down -v` çalıştırmayın. Mevcut volume üzerinde `.env` parolasını değiştirmek PostgreSQL kullanıcısının parolasını değiştirmez.

1. **Snapshot'ı incele** 39 sabit JSON dosyasını okur, dosya ve kategori toplamlarını doğrular. SQL'e yazmaz.
2. Arama kutusuyla model, kaynak ID/SKU, yıl veya kategori ara; kayıt seçerek onaylı alanları gör.
3. **Yerel SQL kataloğuna kaydet** seçili snapshot'ın bütün kayıtlarını tek transaction ile yerel veritabanına yazar. İlk kullanımda tablo oluşur. Tekrarda kaynak kimliğine göre günceller, kalıcı varyant ID'lerini korur. Kayıt silmez.
4. İptal veya hata tamamlanmamış SQL transaction'ını geri alır. Çalışan ağ isteği zaman aşımı 60 saniyedir.

Katalog yalnız fotoğraf adreslerini saklar. Ayrı yerel CDN görselleri indirip sunabilir. Kullanım hakları doğrulanmış değildir. Veritabanı JSONB sütunları, PostgreSQL SQL tablosu içinde seçilmiş alanların tür ve boşluklarını korur.

## Doğrulama

```sh
dotnet build src/HotMigrator
# SQL dahil tüm testler; ayrı yerel hotmigrator_test gerekirse oluşturulur:
python3 scripts/test-postgres.py
# HOTMIGRATOR_TEST_DB olmayan bir süreçte SQL testi atlanır:
dotnet test tests/HotMigrator.Tests
```

[Veri modeli ve kararlar](docs/DATA-MODEL.md) · [Sabit kaynaklar](docs/SOURCES.md)

[Tam gerçek kayıt örnekleri](docs/EXAMPLES.md) · [Doğrulama sonuçları](docs/VALIDATION.md)
