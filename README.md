# HotMigrator

## 2010–2027: yeni bilgisayarda katalog ve fotoğraflar

.NET 10 SDK, Node.js 24/npm, Python 3 ve çalışan Docker Compose kurulu olmalı. Mac/Windows/Linux'ta yollar repo konumundan türetilir; makineye özel yol koda gömülmez.

```sh
python3 scripts/run-local.py
```

Windows'ta `python3` yerine `python` kullanın. Başlatıcı mevcut `.env` dosyasını korur, yoksa güvenli şekilde oluşturur ve PostgreSQL'i başlatır. **Başlangıç** ekranında **Başla · kaynakları oku** düğmesini kullanın. Sihirbaz **Başlangıç → Kaynakları okuma → Kataloğu hazırlama → Fotoğraflar** adımlarını izler. Önizlemede **Veri ve fotoğrafları hazırla** ile yalnız eksik kayıtlar eklenir ve fotoğraflar arka planda indirilir. Veri/fotoğraf kaynakları, gerçek indirme klasörü ve veritabanı hedefi her adımda sağda görünür. Ayrı izin kutusu veya SQL onayı yoktur. Mevcut kurulum varsa **Fotoğraf durumunu görüntüle** ile kaynakları tekrar okumadan ilerlemeyi açabilirsiniz.

Masaüstü olmadan aynı hazırlık:

```sh
python3 scripts/setup-catalog.py
# Yalnız doğrulama; SQL'e yazmaz:
python3 scripts/run-cli.py --all-years inspect
# Yalnız eksik kayıtları ekle; fotoğraf indirmez:
python3 scripts/run-cli.py --all-years import --yes
```

Mevcut tablo yapısı ve kayıtlar değiştirilmez. Yeni bilgisayarda sıfırdan kurulan katalog yeni yerel `variant_id` değerleri üretir; **mevcut HotCollect koleksiyonunu taşırken önce tam veritabanı yedeğini geri yükleyin**. Aynı SKU farklı varyantları birleştirme gerekçesi değildir. 2027 kısmi; Fandom kapsamı onaylı seri listeleridir, bütün özel/bölgesel sürümlerin eksiksiz olduğu iddia edilmez.

Fotoğraflar varsayılan `cdn/data/public`, kaynak URL–kalıcı kimlik eşlemesi `cdn/data/photos.sqlite` içinde tutulur. Fandom JPEG/PNG fotoğrafları mevcut CDN için WebP'ye dönüştürülür. HotCollect'i aynı veritabanına ve bu arşive bağlamak için [Fandom ve HotCollect bağlantı rehberini](docs/FANDOM.md) izleyin. Google OAuth ve kişisel HotCollect ayarları Git ile taşınmaz.

HotCollect'ten bağımsız katalog çekme uygulaması. C# / .NET 10, Avalonia masaüstü arayüzü, grafik bağımlılığı olmayan CLI ve PostgreSQL (Docker Compose). Windows, Linux ve macOS için kaynak koddan çalıştırılır. HotCollect ortak PostgreSQL kataloğunu ve isteğe bağlı yerel CDN'i kullanır; bu uygulama HotCollect API'sine veri göndermez. Showcase ve piyasa değerlemesi yoktur.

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

1. **Başlangıç:** makine ve mevcut kurulum otomatik kontrol edilir. Yeni makinede **Başla · kaynakları oku** ile ilerleyin.
2. **Kaynakları okuma:** Fandom 2010–2014 ile sabit diecastDb 2015–2027 verileri SQL'e yazılmadan doğrulanır.
3. **Kataloğu hazırlama:** önizleme ve hedefler gösterilir. **Veri ve fotoğrafları hazırla** yalnız eksik kayıtları tek transaction ile ekler, ardından fotoğraf servisini hazırlar.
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
