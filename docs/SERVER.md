# Grafik arayüzü olmayan sunucuda HotMigrator

Sunucuda **HotMigrator.Cli** kullanılır. Avalonia masaüstü uygulamasını, X11, Xvfb veya pencere yöneticisini çalıştırmak gerekmez. CLI; aynı `HotMigrator.Core` katalog okuma, doğrulama ve PostgreSQL transaction kodunu kullanır. Kaynak commit'i, veri alanları, SQL şeması ve kalıcı ID kuralları değişmez.

Bu, komutunu tamamlayıp çıkış kodu döndüren bir konsol uygulamasıdır; HTTP servisi veya web arayüzü açmaz. Varsayılan `docker compose up` yine yalnız PostgreSQL'i başlatır. CLI servisi `tools` profiline aittir ve `compose run` ile gerektiğinde çalışır.

## Docker ile kurulum

Gerekenler: Git, Python 3, Docker Engine/Desktop ve Docker Compose. Host üzerinde .NET SDK veya grafik paketleri gerekmez; resmi .NET 10 SDK/runtime imajları Docker build sırasında kullanılır. Scriptler Python standart kütüphanesiyle çalışır.

```sh
git clone https://github.com/emrekaplanek/hotmigrator.git
cd hotmigrator
python3 scripts/init-local.py
docker compose up -d --wait
docker compose build cli
```

Mevcut repo varsa yerel değişiklikleri koruyup temiz çalışma ağacında `git pull --ff-only origin main` kullan. `.env` ve mevcut volume'u koru. Sunucunun mimarisine uygun .NET imajını Docker seçer; Linux amd64 bu geliştirme ortamında doğrulandı, arm64 ayrıca doğrulanmalıdır.

CLI imajı yalnız Core/CLI dosyalarından oluşturulur. `.dockerignore`, `.env`, yedekler, `.git` ve masaüstü bağımlılıklarını build context'ine almaz. Çalışan CLI container'ı root olmayan kullanıcıyla çalışır ve dışarı port açmaz. PostgreSQL portu mevcut Compose ayarıyla yalnız host `127.0.0.1:54329` üzerindedir.

### Mevcut kataloğu yedekten taşıma

Başka bilgisayardaki kalıcı ID'leri koruyacaksan **önce** [RESTORE-BACKUP.md](RESTORE-BACKUP.md) içindeki checksum, boş hedef, `pg_restore` ve ID parmak izi kontrollerini uygula. Bu adımlar grafik oturumu istemez. Rehberin sonundaki masaüstünü açma adımı yerine bu dosyadaki CLI komutlarını kullan.

Yedek geri yüklenince katalog SQL'de zaten hazırdır. Tekrar import zorunlu değildir. Boş veritabanına yeniden import yeni rastgele ID'ler üretir; eski bilgisayarın kimliklerini getirmez. Yedek Git'te bulunmaz; kullanıcıdan/Drive'dan alınır.

## Yalnız snapshot'ı doğrula

```sh
python3 scripts/run-cli.py --docker inspect
```

39 sabit JSON dosyası ağdan okunur; toplam 8587, Mainline 5544, Premium 1717, Silver 1326 doğrulanır. SQL'e bağlanılmaz veya yazılmaz. Komut canlı API, fotoğraf veya yeni kaynak kullanmaz. Snapshot 2015–2027 aralığındadır; 2027 kısmi ve kayıt sayısı benzersiz araç modeli sayısı değildir.

Bu komutu doğrudan `docker compose run --rm -T cli inspect` ile de çalıştırabilirsin. Compose konfigürasyonunun çözümlenebilmesi için yerel `.env` yine gerekir; `inspect` kendisi veritabanı bağlantısı istemez.

## Kataloğu PostgreSQL'e kaydet

**Yazma hedefi: bu sunucunun yerel Compose `db` servisindeki `hotmigrator` veritabanı.** İşlem öncesi bu hedefi açıkça belirt. Mevcut katalog varsa upsert kalıcı ID'leri korur; kayıt silmez.

```sh
python3 scripts/run-cli.py --docker import --yes
```

`--yes` olmadan import reddedilir. Komut önce sır içermeyen host/port/database bilgisini gösterir, snapshot'ı doğrular ve bütün kayıtları tek transaction ile kaydeder. PostgreSQL sağlıklı olmalı; önce `docker compose up -d --wait` çalıştır.

`run-cli.py`, Compose parolasını bellekte okuyup bağlantıyı sadece child process ortamına aktarır. Docker'a `-e HOTMIGRATOR_DB` ile değişkenin **adı** verilir; bağlantı/parola argümanlara yazılmaz. Container bağlantısı `Host=db;Port=5432`, host bağlantısı `Host=localhost;Port=54329` olur. Script bilinçli olarak yerel `hotmigrator` kataloğunu hedefler; dışarıdan verilen farklı bağlantıyı kullanmaz.

Birden fazla importu aynı anda başlatma. Otomasyonda komutun bitişini ve çıkış kodunu kontrol et; çalışma sıklığı veya otomatik görev bu değişiklikle oluşturulmaz.

## Docker CLI imajı olmadan .NET ile

Host üzerinde mimariye uygun .NET 10 SDK varsa:

```sh
dotnet build src/HotMigrator.Cli
dotnet run --project src/HotMigrator.Cli -- inspect
python3 scripts/run-cli.py import --yes
```

Son komut yerel Compose parolasını güvenli şekilde aktarır. Doğrudan `dotnet run --project src/HotMigrator.Cli -- import --yes` kullanırken `HOTMIGRATOR_DB` değişkenini çalıştıran sürece güvenli biçimde sen sağlamalısın. CLI `.env` dosyasını kendiliğinden okumaz; parolayı komut satırına yazma. Uzak/farklı PostgreSQL için de doğrudan CLI ve güvenli `HOTMIGRATOR_DB` yapılandırmasını kullan; hedefi kontrol et.

Yardım:

```sh
dotnet run --project src/HotMigrator.Cli -- --help
```

## İptal ve hata yönetimi

| Çıkış kodu | Anlam |
|---|---|
| 0 | Başarılı / yardım |
| 1 | Ağ, kaynak doğrulama veya SQL işlem hatası |
| 2 | Geçersiz komut, eksik `--yes` veya geçersiz/eksik bağlantı |
| 130 | Ctrl+C veya SIGTERM ile iptal |

CLI Ctrl+C ve Unix SIGTERM sinyallerini CancellationToken'a aktarır. Tamamlanmamış SQL transaction'ı dispose sırasında rollback olur; daha önce commit edilmiş işlemler iptalle geri alınmaz. SIGKILL/power loss yakalanamaz; açık bağlantı/transaction kurtarması PostgreSQL tarafından ele alınır. Ağ isteği zaman aşımı dosya başına 60 saniyedir ve işlem hatası olarak döner.

Hata çıktısı ham exception/bağlantı bilgisini yazmaz. Bağlantı sorunu için Compose sağlığını, hedefi ve parola yapılandırmasını değerleri loglamadan kontrol et. `docker compose config` çıktısı sır içerir; terminale basma. Docker yönetim yetkisi olan kullanıcıların container ortamını okuyabildiğini dikkate al.

## Doğrulama ve masaüstü uyumluluğu

```sh
dotnet build src/HotMigrator.Cli
dotnet build src/HotMigrator
python3 scripts/test-postgres.py
```

Test scripti yalnız ayrı `hotmigrator_test` veritabanına yazar. CLI komut/konfigürasyon güvenliği, SQL yazmadan inceleme, sır içeren hata mesajlarını gizleme, iptal kodu ve gerçek SQL rollback testleri vardır. Masaüstü başlangıç testi de korunur. Testleri host üzerinde çalıştırmak için .NET SDK gerekir; Docker CLI imajı test projesini içermez.

Masaüstü kullanıcıları `python3 scripts/run-local.py` kullanmaya devam eder. Sunucuda gerçek GUI kontrolü yapılamadıysa bunu raporla; CLI'nin grafiksiz Linux container'ında doğrulanması masaüstü GUI testi olarak sunulmaz.

Veritabanını veri kaybetmeden durdurmak için `docker compose stop` kullan. `docker compose down -v` çalıştırma. Ana HotCollect reposuna bağlantı/yazma ve fotoğraf indirme/gösterim bu kapsamda yoktur.
# 1968–2027 tam diecastDb kataloğu

Yeni kurulum için `python3 scripts/run-cli.py --docker --all-years inspect` sabit manifestteki 93 dosyayı, 17.940 kaydı SQL’e yazmadan doğrular. `python3 scripts/run-cli.py --docker --all-years plan` mevcut katalogla salt okunur karşılaştırır. `python3 scripts/run-cli.py --docker --all-years import --yes` doğrulanmış tam yedekten sonra güvenli Fandom eşleşmelerini aynı kimlikle tamamlar, eksik diecastDb kayıtlarını ekler ve yalnız referanssız eski Fandom kayıtlarını arşivler. Fandom API’sine istek yapılmaz. Mevcut diecastDb satırları değiştirilmez.

Mevcut veride Docker başlatıcı yedeği host üzerinde hazırlayıp salt okunur bağlar; `python3 scripts/backup-catalog.py` için Python 3 ve çalışan Compose gerekir. Fotoğraf işçisi çalışıyorsa önce duraklatın. Node.js 24/npm ve CDN kurulumu ardından host üzerinde `python3 scripts/setup-catalog.py --photos-only --background-download` fotoğrafları indirir. Yalnız kurulu masaüstü uygulama kullanılan makinelerde `python3 scripts/run-local.py` aynı işi sihirbazdan sunar. Kapsam, kimlik güvenliği, yedek ve geri dönüş için [DIECAST-MIGRATION.md](DIECAST-MIGRATION.md) okuyun.
