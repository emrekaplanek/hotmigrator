> **21 Aralık 2026 güncellemesi:** Normal kurulum artık yalnız diecastDb, varsayılan 1968–2027 kapsamındadır. Fandom’a yeni veri isteği yapılmaz. Önce [güncel kaynak/geçiş rehberini](DIECAST-MIGRATION.md) okuyun; aşağıdaki eski Fandom/2010–2027 açıklamaları tarihsel kurulum davranışını anlatır.

# Yeni bilgisayarda kurulum ve Codex ile devam etme

**2010–2027 yeni kurulum akışı:** [Fandom ve taşınabilir kurulum](FANDOM.md) rehberini izleyin. Gereksinimler kurulu ve Docker çalışırken `python3 scripts/setup-catalog.py` katalog + CDN + fotoğraf akışını yürütür. Masaüstü için `python3 scripts/run-local.py` ve dört adımlı kurulum sihirbazı kullanılabilir. Aşağıdaki sabit 2015–2027 snapshot komutları önceki akışla uyumluluk için korunmuştur. Mevcut HotCollect verisini taşırken tam yedeği ilk importtan önce geri yükleme zorunluluğu değişmez.

Bu rehber evde sıfırdan kurulum ve iki bilgisayarda sırayla geliştirme içindir. İlk uygulama commit'i `48e644d`, ana dal `main`, repo `https://github.com/emrekaplanek/hotmigrator`.

**Grafik oturumu olmayan sunucu:** [SERVER.md](SERVER.md) dosyasındaki bağımsız CLI ve Docker akışını kullan. Veritabanı yedeği geri yükleme adımları aynıdır; masaüstü pencere kontrolü sunucuda gerekli değildir ve yapılmış gibi raporlanmamalıdır.

**Evde hazır yedekle devam et:** Drive'a taşınacak `hotmigrator-home-20261214T113353505390Z.zip` paketi hazırlandı ve ayrı veritabanına geri yüklenerek doğrulandı. Yeni bilgisayarda doğrudan [hazır yedekten kurulum rehberini](RESTORE-BACKUP.md) izle. Paket GitHub'da yoktur; ZIP'i Drive'dan indirip `backups/home-transfer/` dizinine aç. Kataloğu sıfırdan yeniden üretmek yerine yedeği boş `hotmigrator` veritabanına yükle; mevcut kalıcı ID'ler korunur.

HotCollect için yalnızca Docker servislerini kuracaksan [PostgreSQL ve CDN rehberini](../cdn/README.md) izle. Masaüstü kurulumu gerekmez.

## 1. Codex'e verilecek başlangıç talimatı

```text
Bu bilgisayarda HotMigrator geliştirmesine devam edeceğiz.
Repo: https://github.com/emrekaplanek/hotmigrator, ana dal main.
Önce AGENTS.md, README.md, docs/LOCAL-SETUP.md ve orada belirtilen
veri modeli/kaynak/doğrulama belgelerini oku. Git değişikliklerimi koru.
Bu makinenin mimarisini ve SDK/Docker/grafik ortamını kontrol et.
Gerekli yerel ortamı kur, build ve ayrı veritabanında testleri çalıştır,
masaüstü uygulamasını gerçek grafik oturumunda açıp inceleme akışını doğrula.
Mevcut .env ve PostgreSQL volume'unu koru; sırları gösterme veya Git'e ekleme.
Drive'dan indirdiğim hazır veritabanı yedeğini kullan. Önce
docs/RESTORE-BACKUP.md adımlarını izle; checksum'u doğrula, boş yerel
hotmigrator veritabanına yükle ve kalıcı ID parmak izini kontrol et.
ZIP bu bilgisayarda yoksa onu istemeden bağımsız yeni katalog üretme.
Ana HotCollect reposuna dokunma. Yeni özellik geliştirmeden önce durumunu raporla.
```

## 2. Gereksinimler ve makine kontrolü

- Git ve GitHub repo erişimi.
- **.NET 10 SDK**; yalnız runtime veya .NET 8 yeterli değildir. `global.json` SDK `10.0.100` ve `rollForward: latestFeature` kullanır; 10.0.405 ile doğrulandı. Dosyayı kurulu eski SDK'ya uydurmak için değiştirme.
- Çalışan Docker Desktop veya Docker Engine ve `docker compose`.
- Python 3; scriptler yalnız standart kütüphane kullanır, pip kurulumu gerekmez.
- Grafik masaüstü oturumu. macOS/Windows'ta uygulama host üzerinde açılır; Docker yalnız PostgreSQL içindir. Linux'ta Avalonia/Skia için dağıtıma uygun X11/font ve yerel grafik bağımlılıkları da gerekir. Headless/SSH ortamında GUI doğrulanmış sayılmaz.
- GitHub Raw ve NuGet'e ağ erişimi; snapshot yüklemesi sabit kaynak JSON'larını ağdan okur.

macOS/Linux terminalinde:

```sh
uname -m
dotnet --info
python3 --version
docker version
docker compose version
docker context show
```

Apple Silicon için arm64, Intel için x64 SDK kullan. Önceki Mac x64 idi; ev bilgisayarının aynı olduğunu varsayma. SDK `~/.dotnet` altına kurulduysa o terminal için `export PATH="$HOME/.dotnet:$PATH"` kullan. Cloud ortamının `/workspace` yollarını veya `DOTNET_CLI_HOME` / `NUGET_PACKAGES` ayarlarını kopyalama.

Windows PowerShell'de `dotnet --info`, `python --version`, `docker version`, `docker compose version` kullan; aşağıdaki Python komutlarında `python3` yerine `python` yaz. Python `os`/platform bilgisi ve .NET RID çıktısıyla mimariyi kontrol et. Repo için bilgisayarına uygun bir dizin seç; eski Mac'in mutlak dizinini kullanma.

## 3. Repo ve yerel parola

İlk kurulumda, kendi proje dizininde:

```sh
git clone https://github.com/emrekaplanek/hotmigrator.git
cd hotmigrator
git status --short --branch
```

Repo zaten varsa yeniden clone etme; önce durumunu incele. Çalışma ağacı temizken:

```sh
git switch main
git pull --ff-only origin main
```

Yerel değişiklik varsa pull öncesinde onları inceleyip uygun commit/branch ile koru. `reset --hard`, `clean -fd` veya force push ile çalışmaları silme.

Docker çalışırken, repo kökünde:

```sh
python3 scripts/init-local.py
```

Bu komut mevcut `.env` dosyasını değiştirmez. Dosya yoksa `.env.example` üzerinden güçlü rastgele parola üretir, parolayı göstermez; POSIX sistemlerde dosya izni 0600 olur. Varsayılan `hotmigrator_catalog-data` volume'u mevcut ama `.env` yoksa durur; eski veritabanına rastgele yeni parola atamaz.

Bu rehber varsayılan Compose proje adı `hotmigrator` içindir. Daha önce özel `COMPOSE_PROJECT_NAME`, `docker compose -p`, farklı Docker context'i veya elle belirlenmiş volume kullandıysan kurulum scriptinden önce bunları incele. Script yalnız varsayılan volume adını kontrol eder; özel volume'u otomatik tespit etmez.

**Mevcut volume varsa:** ona ait mevcut parolayı güvenli biçimde `.env` içine yerleştir. Başka bilgisayarda yeni/boş bir volume açıyorsan yeni yerel parola kullanabilirsin. `.env` dosyası veya parola Git üzerinden taşınmaz. Compose ortam değişkenleri `.env` değerlerini geçersiz kılabilir; terminalde eski `POSTGRES_PASSWORD` tanımlı olmadığını değerini yazdırmadan kontrol et.

`docker compose config` çıktısı sır içerir; terminale veya Codex çıktısına basma. Scriptler bu çıktıyı bellekte okuyarak parolayı yalnız gerekli sürece aktarır.

## 4. PostgreSQL'i başlat

```sh
docker compose up -d --wait
docker compose ps
```

Beklenen servis `db`, image `postgres:17`, durum healthy. Bağlantı:

| Alan | Değer |
|---|---|
| Host | `localhost` |
| Host portu | `54329` |
| Container portu | `5432` |
| Database / username | `hotmigrator` |
| Password | Yerel `.env` içindeki `POSTGRES_PASSWORD` |
| Kalıcı volume | Varsayılan projede `hotmigrator_catalog-data` |

Port yalnız `127.0.0.1` üzerinde yayınlanır. DBeaver için PostgreSQL bağlantısında bu değerleri kullan; yerel bağlantıda SSL gerekmez. Tablo ilk SQL kaydından sonra `public.catalog_variants` altında oluşur. Docker içindeki başka bir uygulama için `localhost` host Mac anlamına gelmez; ağ topolojisi ayrıca ele alınmalıdır.

54329 başka bir servis tarafından kullanılıyorsa o servisi körlemesine kapatma; önce çakışmayı belirle. Host portunu değiştirmen gerekirse Compose ve iki Python çalıştırıcısının bağlantı ayarlarını birlikte güncelle.

### 4a. Hazır yedeği uygulamadan önce yükle

Evde devam için [RESTORE-BACKUP.md](RESTORE-BACKUP.md) dosyasındaki checksum, boş hedef kontrolü, `pg_restore` ve ID doğrulama adımlarını bu noktada uygula. Bu işlemden önce uygulamadan SQL'e snapshot kaydetme. Aynı kaynak verisini boş veritabanına yeniden import etmek mevcut Mac'in kalıcı ID'lerini getirmez.

## 5. Build ve test

```sh
dotnet build src/HotMigrator
python3 scripts/test-postgres.py
```

Test scripti yerel Compose servisi içinde ayrı **`hotmigrator_test`** veritabanını gerekirse oluşturur. Bağlantıyı parola göstermeden yalnız test sürecine `HOTMIGRATOR_TEST_DB` olarak verir. Uygulamanın `hotmigrator` veritabanını hedeflemez. Test veritabanı/satırları sonrasında korunur; paylaşılan/üretim veritabanı olarak kullanma. Aynı test veritabanında eşzamanlı test turları başlatma.

Mevcut test envanteri 30 test içerir; gerçek sonuçları docs/VALIDATION.md üzerinden kontrol edin. SQL entegrasyonu gerçek 8587 kayıtlık snapshot'ı iki kez yazar; satır sayısı, kalıcı ID'ler, jant varyantları, null numara, fotoğraf URL dizileri ve 1/43 ölçekleri kontrol edilir. Ayrıca SQL transaction'ında hata/iptal sonrası rollback ve CLI davranışları test edilir. Testte 30 geçti / 0 atlanan sonucu beklenir; hata veya atlama varsa nedenini açıkça raporla. Yeni makinenin sonucu önceki doğrulamadan bağımsızdır.

Yalnız SQL olmadan test için, `HOTMIGRATOR_TEST_DB` tanımlı olmayan bir süreçte:

```sh
dotnet test tests/HotMigrator.Tests
```

Bu durumda 26 test geçer, 4 SQL testi atlanır; SQL doğrulaması yapılmış sayılmaz. Headless pencere testi de gerçek GUI kontrolü yerine geçmez.

Birden fazla SDK çalıştırıcısı varsa Python scriptlerine `DOTNET_CMD` ortam değişkeniyle uygun `dotnet` dosyasını seçebilirsin. Örneğin macOS/Linux'ta:

```sh
DOTNET_CMD="$HOME/.dotnet/dotnet" python3 scripts/test-postgres.py
```

## 6. Masaüstü uygulamasını aç

```sh
python3 scripts/run-local.py
```

Uygulama tek başlangıç ekranıyla açılır. Sihirbaz **Başlangıç → Kaynakları okuma → Kataloğu hazırlama → Fotoğraflar** adımlarını gösterir. Sağ sütunda her zaman veri/fotoğraf sağlayıcıları, gerçek indirme klasörü ve şifresiz veritabanı hedefi görünür.

1. Yeni makinede **Başla · kaynakları oku** ile önizleme yapın; SQL'e henüz yazılmaz.
2. **Kayıtları incele** alanı isteğe bağlı arama ve ayrıntıları açar. Ayrı önbellek veya onay kutusu yoktur.
3. **Veri ve fotoğrafları hazırla** yalnız eksikleri ekler, sonra fotoğraf servislerini hazırlayıp indirmeyi başlatır. Fotoğraf hazırlığı hata verirse **Fotoğrafları hazırla** ile yalnız o adım tekrarlanır.
4. Kurulum zaten varsa **Fotoğraf durumunu görüntüle** kaynakları okumadan ve SQL'e yazmadan son adıma gider. Tamamlanan indirmede gereksiz devam/tekrar düğmeleri gizlenir.

Hazır veritabanı yedeği gerekiyorsa ilk kurulumdan önce geri yükleyin. Mevcut kayıtlar/ID'ler değiştirilmez. 2027 kısmi; kapsam [FANDOM.md](FANDOM.md) içindedir.

Durdurma:

```sh
docker compose stop
```

Bu komut veriyi korur. **`docker compose down -v` kullanma.** `.env` parolasını değiştirmek mevcut PostgreSQL kullanıcısının parolasını değiştirmez.

## 7. İki bilgisayar arasında kod ve veri ayrımı

**Kod:** Çalışma sonunda ilgili değişiklikleri commit edip pushla. Diğer bilgisayarda çalışmaya başlamadan önce yerel değişiklikleri kontrol et, temiz ağaçta `git pull --ff-only origin main` çalıştır. Her bilgisayarda `.env`, SDK, Docker volume'u ve test sonuçları yereldir. Aynı anda iki makinede değişiklik yapıldıysa dal/merge ile uzlaştır; force push yapma.

**Veri:** Clone/pull, eski Mac'teki 8587 satırı veya `variant_id` değerlerini getirmez. Boş veritabanına snapshot'ı yeniden kaydetmek aynı kaynak kayıtlarına yeni rastgele Guid üretir. Varyant ID'leri başka uygulamalarda kullanılıyorsa bu yöntemle kimlik sürekliliği sağlanmaz. Aynı kimlikler için katalog yedeğini güvenli biçimde taşı ve boş hedef veritabanına geri yükle. İki bilgisayarın veritabanları otomatik eşitlenmez veya birleştirilmez.

### Yedek al ve güvenli biçimde taşı

Kaynak bilgisayarda `backups` dizini oluştur; aşağıdaki dosya adı daha önce kullanılmışsa yeni bir ad seç. Örnek macOS/Linux komutları:

```sh
mkdir -p backups
docker compose exec -T db pg_dump -U hotmigrator -d hotmigrator -Fc --no-owner --no-privileges -f /tmp/hotmigrator-transfer.dump
docker compose cp db:/tmp/hotmigrator-transfer.dump backups/hotmigrator-transfer.dump
```

PowerShell'de dizini `New-Item -ItemType Directory -Force backups` ile oluştur; Docker komutları aynıdır. Dump için shell binary yönlendirmesi kullanılmaz.

`backups/` ve `*.dump` Git tarafından yok sayılır. Yedeği Git'e eklemeden güvenli bir kanalla hedef bilgisayara taşı. Yedekler katalog verisini ve kimliklerini içerir; bu komut kullanıcı parolasını/rolleri dışa aktarmaz. Yerel `.env` parolası her bilgisayarda farklı olabilir.

### Boş hedefe geri yükle

Hedef bilgisayarda kendi `.env` dosyasını oluşturup Compose'u başlat. Henüz uygulamadan katalog kaydetme. Aşağıdaki salt okunur kontrolün sonucu null olmalı:

```sh
docker compose exec -T db psql -U hotmigrator -d hotmigrator -c "SELECT to_regclass('public.catalog_variants');"
```

Tablo zaten varsa **dur**; kullanıcı verisini silme veya üzerine zorla geri yükleme. Ayrı boş hedef/yedek planını netleştir. Boş hedefte:

```sh
docker compose cp backups/hotmigrator-transfer.dump db:/tmp/hotmigrator-transfer.dump
docker compose exec -T db pg_restore -U hotmigrator -d hotmigrator --single-transaction --exit-on-error --no-owner --no-privileges /tmp/hotmigrator-transfer.dump
docker compose exec -T db psql -U hotmigrator -d hotmigrator -c "SELECT count(*), count(DISTINCT variant_id) FROM public.catalog_variants;"
```

Mevcut tam snapshot yedeğinde iki sayı da 8587 olmalı; kaynak ve hedefte örnek `variant_id` değerlerinin aynı olduğunu ayrıca doğrula. Geri yükleme sonrası aynı snapshot'ın upsert'i mevcut ID'leri korur. Dump dosyalarını kullanıcı talimatı olmadan silme veya Git'e ekleme.

## 8. Oturum sonu raporu

Codex; commit/branch durumunu, makine/SDK mimarisini, build sonucunu, SQL testi dahil gerçek test sayısını, GUI gözlemini, kullanılan veritabanını ve kalan sorunları kısa raporlamalı. `docs/VALIDATION.md` içinde eski ortam sonuçlarını yeni ortam sonuçlarından ayırmalı. İlk yerel Mac doğrulaması orada kayıtlıdır.
