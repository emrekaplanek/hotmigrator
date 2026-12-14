# HotMigrator

HotCollect'ten bağımsız katalog çekme masaüstü uygulaması. C# / .NET 10, Avalonia, PostgreSQL (Docker Compose). Windows, Linux ve macOS için kaynak koddan çalıştırılır. Ana HotCollect'e bağlantı, Showcase, scraper ve piyasa değerlemesi yoktur.

## Çalıştırma

.NET 10 SDK ve Docker Compose gereklidir. Repo kökünde:

```sh
cp .env.example .env
# .env içindeki parolayı yerel bir parola ile değiştirin.
docker compose up -d --wait
# Aşağıdaki parolayı .env ile eşleştirin; bağlantı bilgisini Git'e eklemeyin.
export HOTMIGRATOR_DB='Host=localhost;Port=54329;Database=hotmigrator;Username=hotmigrator;Password=YOUR_LOCAL_PASSWORD'
dotnet run --project src/HotMigrator
```

PowerShell: `$env:HOTMIGRATOR_DB = 'Host=localhost;Port=54329;Database=hotmigrator;Username=hotmigrator;Password=YOUR_LOCAL_PASSWORD'`.
Linux'ta grafik oturumu ve Avalonia'nın yerel X11/font bağımlılıkları gerekir. Docker yalnız veritabanını çalıştırır; masaüstü uygulaması host üzerinde çalışır.

1. **Snapshot'ı incele** 39 sabit JSON dosyasını okur, dosya ve kategori toplamlarını doğrular. SQL'e yazmaz.
2. Arama kutusuyla model, kaynak ID/SKU, yıl veya kategori ara; kayıt seçerek onaylı alanları gör.
3. **Yerel SQL kataloğuna kaydet** seçili snapshot'ın bütün kayıtlarını tek transaction ile yerel veritabanına yazar. İlk kullanımda tablo oluşur. Tekrarda kaynak kimliğine göre günceller, kalıcı varyant ID'lerini korur. Kayıt silmez.
4. İptal veya hata tamamlanmamış SQL transaction'ını geri alır. Çalışan ağ isteği zaman aşımı 60 saniyedir.

Fotoğraflar yalnız URL dizisi olarak tutulur; indirilmez, görsel olarak gösterilmez. Kullanım hakları doğrulanmış değildir. Veritabanı JSONB sütunları, PostgreSQL SQL tablosu içinde seçilmiş alanların tür ve boşluklarını korur.

## Doğrulama

```sh
dotnet build src/HotMigrator
dotnet test tests/HotMigrator.Tests
# Entegrasyon testi için ayrı, boş/test amaçlı PostgreSQL veritabanı kullanın:
HOTMIGRATOR_TEST_DB="$HOTMIGRATOR_DB" dotnet test tests/HotMigrator.Tests
```

[Veri modeli ve kararlar](docs/DATA-MODEL.md) · [Sabit kaynaklar](docs/SOURCES.md)

[Tam gerçek kayıt örnekleri](docs/EXAMPLES.md) · [Doğrulama sonuçları](docs/VALIDATION.md)
