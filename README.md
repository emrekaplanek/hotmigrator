# HotMigrator

## 1968–2027: yeni bilgisayarda diecastDb kataloğu ve fotoğraflar

.NET 10 SDK, Node.js 24/npm, Python 3 ve çalışan Docker Compose kurulu olmalı. Mac/Windows/Linux'ta yollar repo konumundan türetilir; makineye özel yol koda gömülmez.

```sh
python3 scripts/run-local.py
```

Windows'ta `python3` yerine `python` kullanın. Başlatıcı mevcut `.env` dosyasını korur, yoksa güvenli şekilde oluşturur ve PostgreSQL'i başlatır. **Başlangıç** ekranında **Başla · kaynakları oku** düğmesini kullanın. Sihirbaz **Başlangıç → Kaynakları okuma → Kataloğu hazırlama → Fotoğraflar** adımlarını izler. Varsayılan tüm diecastDb kapsamı **1968–2027**’dir; istenirse 2010–2027 seçilebilir. Önizlemede eklenecek/birleştirilecek/arşivlenecek sayılar görünür. **Veri ve fotoğrafları hazırla**, önce mevcut veri ve fotoğrafları yedekler; güvenli Fandom eşleşmelerinde kimlikleri korur, ilişkisiz eski kayıtları arşivler ve diecastDb eksiklerini ekler. Fotoğraflar mevcut CDN’e arka planda indirilir. Veri/fotoğraf kaynakları, gerçek indirme klasörü ve veritabanı hedefi her adımda sağda görünür. Ayrı izin kutusu veya SQL onayı yoktur. Mevcut kurulum varsa **Fotoğraf durumunu görüntüle** ile kaynakları tekrar okumadan ilerlemeyi açabilirsiniz.

Masaüstü olmadan aynı hazırlık:

```sh
python3 scripts/setup-catalog.py
# Yalnız doğrulama; SQL'e yazmaz:
python3 scripts/run-cli.py --all-years inspect
# Yedekli diecastDb birleştirmesi; fotoğraf indirmez:
python3 scripts/run-cli.py --all-years import --yes
```

Mevcut tablo yapısı korunur. Var olan diecastDb kayıtları değiştirilmez; Fandom kayıtları [yedekli geçiş kurallarıyla](docs/DIECAST-MIGRATION.md) birleştirilir veya arşivlenir. Yeni bilgisayarda sıfırdan kurulan katalog yeni yerel `variant_id` değerleri üretir; **mevcut HotCollect koleksiyonunu taşırken önce tam veritabanı yedeğini geri yükleyin**. Aynı SKU farklı varyantları birleştirme gerekçesi değildir. Mainline 1968–2027, Premium 2012–2027, Silver 2009 ve 2012–2027 yıllarını içerir. 2027 kısmi; kaynakta bulunmayan kayıt/alan/fotoğraf üretilmez.

Fotoğraflar varsayılan `cdn/data/public`, kaynak URL–kalıcı kimlik eşlemesi `cdn/data/photos.sqlite` içinde tutulur. Yeni fotoğraflar diecastDb’de kayıtlı Find My Hot Wheels adreslerinden alınır. Birleştirmede korunan eski JPEG/PNG fotoğraflar varsa mevcut CDN için WebP’ye dönüştürülür. HotCollect'i aynı veritabanına ve bu arşive bağlamak için [diecastDb geçiş rehberini](docs/DIECAST-MIGRATION.md) ve [HotCollect CDN bağlantı rehberini](cdn/README.md) izleyin. Google OAuth ve kişisel HotCollect ayarları Git ile taşınmaz.

HotCollect'ten bağımsız katalog çekme uygulaması. C# / .NET 10, Avalonia masaüstü arayüzü, grafik bağımlılığı olmayan CLI ve PostgreSQL (Docker Compose). Windows, Linux ve macOS için kaynak koddan çalıştırılır. HotCollect ortak PostgreSQL kataloğunu ve isteğe bağlı yerel CDN'i kullanır; bu uygulama HotCollect API'sine veri göndermez. Showcase yoktur. Bağımsız Fiyat Takibi ekranı yalnız 2026 için ayrı yerel pilot veritabanını kullanır; HotCollect’e fiyat aktarmaz.

**Yeni bilgisayarda veya Codex ile devam etmek için:** önce [AGENTS.md](AGENTS.md) ve [yerel kurulum / çalışma devri rehberini](docs/LOCAL-SETUP.md) okuyun. Rehber sıfırdan kurulum, güvenli parola üretimi, ayrı SQL testi ve kalıcı varyant ID'lerini koruyarak veritabanı taşıma adımlarını içerir. Git pull veritabanını ve `.env` dosyasını taşımaz.

**Hazır veritabanı yedeğiyle evde kurulum:** kullanıcıdan/Drive'dan ZIP paketini alıp [doğrudan geri yükleme rehberini](docs/RESTORE-BACKUP.md) uygulayın. Yedek tüm mevcut kalıcı ID'leri korur; GitHub'a eklenmez.

HotCollect için [PostgreSQL, NGINX ve Varnish kurulumunu](cdn/README.md) izleyin.

## Fiyat Takibi · bağımsız 2026 pilotu

Ana menüde **Fiyat Takibi** bulunur. Mevcut 2026 kataloğundan seçilen 17 gerçek varyant üzerinde TL mağaza teklifleri ve USD rehber değerleri ayrı izlenir. Katalog aktarımı ve fotoğraf indirmesi başlatılmaz; canlı veritabanına yazılmaz.

Mevcut katalog veya kimlikleri koruyan yedek hazırken:

```sh
python3 scripts/price-pilot.py prepare
python3 scripts/price-pilot.py run
# Yalnız fiyat testleri, ayrı yerel test veritabanında:
python3 scripts/price-pilot.py test
```

Yeni makinede önce .NET 10 SDK, Docker Compose ve mevcut katalog/yedek gerekir. `prepare` kaynak kataloğu salt okunur açıp gerçek `variant_id` değerlerini ayrı `hotmigrator_prices_test` veritabanına taşır; eksik katalog oluşturmaz. Mevcut pilot geçmişini taşıma ve kullanım ayrıntıları [Fiyat Takibi rehberinde](docs/PRICE-TRACKING.md).

Kaynak ara → adayları incele → her pazar için ayrı onayla/reddet. Otomatik okuma doğrulanamıyorsa URL ve doğrulanmış tutar elle kaydedilir; yine kaynak onayı gerekir. Açılmamış kartonetli tekli ürün ve tam varyant kanıtı olmadan fiyat onaylanmaz. Son gerçek araştırmada **TL 0, USD 0, ikisi 0** doğrulandı; bulunan rehber tutarları henüz adaydır.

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

1. **Başlangıç:** makine ve mevcut kurulum otomatik kontrol edilir. Yeni makinede **Başla · kaynakları oku** ile ilerleyin.
2. **Kaynakları okuma:** Sabit diecastDb manifestindeki 1968–2027 dosyaları SHA-256 ile doğrulanır ve mevcut kayıtlarla SQL’e yazmadan karşılaştırılır.
3. **Kataloğu hazırlama:** önizleme ve hedefler gösterilir. **Veri ve fotoğrafları hazırla** yedek aldıktan sonra kimliği koruyan birleştirme, eksik kayıt ekleme ve ilişkisiz Fandom arşivlemesini tek transaction ile yapar; ardından fotoğraf servisini hazırlar.
4. **Fotoğraflar:** ilerleme, hata/eksik sayısı ve klasörü açma gösterilir. Devam/duraklat/tekrar düğmeleri yalnız ilgili durumda görünür. Tamamlanmış dosyalar korunur.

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
