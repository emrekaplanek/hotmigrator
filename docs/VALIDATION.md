# Doğrulama — 14 Aralık 2026

## 18 Aralık 2026 — sade masaüstü kurulum sihirbazı

- Sekmeli ve tekrarlayan kurulum/SQL ekranları tek akışa dönüştürüldü: **Başlangıç → Kaynakları okuma → Kataloğu hazırlama → Fotoğraflar**. Yeni makinede tek başlangıç düğmesi, önizlemeden sonra tek hazırlama düğmesi var. Ayrı izin/onay ve önbellek kutuları kaldırıldı; eski snapshot upsert komutları CLI'de kaldı.
- Veri ve fotoğraf sağlayıcıları, gerçek çözümlenen fotoğraf klasörü ve parolasız veritabanı hedefi her adımda sabit sağ sütunda gösterilir. Mevcut kurulumun katalog/fotoğraf sayıları başlangıçta otomatik okunur. Hazır kurulumda indirme durumu doğrudan açılabilir; tamamlanmış işte gereksiz devam/tekrar/duraklat düğmeleri gizlenir.
- Önizleme verisi tekrar indirilmeden INSERT-only kayda verilir. Ardından `setup-catalog.py --photos-only --background-download` yalnız fotoğraf bileşenlerini/servisini hazırlar. Fotoğraf hazırlığı hata verirse tekrar SQL kaydı yapılmadan yalnız fotoğraf adımı tekrar denenir. Yeni veri aktarımı ya da şema değişikliği bu UI çalışmasında yapılmadı.
- Dört Avalonia/Skia headless akış testi geçti: yeni makine başlangıcı ve görünür kaynak/hedefler, önizlemenin yazmaması, fotoğraf hatası/tekrarında kataloğun bir kez kaydedilmesi, mevcut indirmeyi kaynak okumadan açma, kaynak hatasında kaydı engelleyip tekrar sunma. 1240×850 ve 960×700 görünümü render edilip incelendi. Derlemede hata/uyarı yok; Python sözdizimi ve `git diff --check` başarılı. Veritabanı kodu değiştirilmediğinden SQL entegrasyon paketi tekrar çalıştırılmadı.
- Gerçek makinenin salt okunur ortam kontrolü: localhost:54329 / hotmigrator, 11.979 kayıt, 41.436 / 41.436 fotoğraf hazır, 0 hata, Node/Docker/DB sorunu yok; gerçek klasör doğru çözümlendi. Bu bilgilerle render edilen yeni arayüz incelendi ve masaüstü uygulaması yeni sürümle yeniden başlatıldı. Native pencere etkileşimi ayrıca doğrulanmadı.

## 18 Aralık 2026 — Fandom 2010–2014 ve taşınabilir 2010–2027 kurulum

- macOS x64, .NET SDK 10.0.405, Node.js 24.21.0, Docker PostgreSQL 17. Normal Fandom HTML adresi 403, public MediaWiki `action=parse` hem `page` hem `oldid` ile 200 verdi. Oturum/çerez/proxy kullanılmadı. 26 kaynak sayfasının doğrulanan temel revizyonu koda sabitlendi; başka makine aynı temel revizyonları isteyebilir. API önbelleği Git dışında ve revizyon kontrollü.
- Gerçek Fandom önizlemesi: **3.392 kaynak kaydı** (2.167 Mainline, 827 Premium, 398 Silver Series), 4.595 fotoğraf bağlantısı; beş kaynak kaydında fotoğraf yok. Silver eski özel seriler için mevcut uygulamanın uyumluluk grubudur; 2010 Silver kaydı üretilmedi. Kaynak listesi/kapsam sınırları `docs/FANDOM.md` içindedir; eksiksiz tüm özel/bölgesel sürüm iddiası yoktur.
- Mevcut kullanıcı veritabanının tam PostgreSQL custom yedeği `backups/before-fandom-20261218T092816Z.dump` olarak alındı (Git dışında). SHA-256: `9db47c82e2e65f0aea23ab0820a67be137e41a6d23c43f8edbba1db0a4a2c391`.
- `scripts/setup-catalog.py --background-download` gerçek yerel ortamda PostgreSQL, birleşik katalog, Node bağımlılıkları, CDN ve fotoğraf akışını yürüttü. **3.392 yeni kayıt eklendi, toplam 11.979 kayıt**. 2015–2027'deki mevcut 8.587 kaydın tam satır (kimlik/içerik/imported_at dahil) MD5 özeti işlem öncesi/sonrası `922dc87784d5c67f26a3ab204d567044` olarak aynı. Kalıcı ID özeti `fbe40f9ac3e255670e49dcbbbc30e2ea`; public/hotcollect sütun ve indeks özetleri de değişmedi. Yeni tablo/sütun/index eklenmedi.
- Tam `--all-years import --yes` ikinci kez çalıştırıldı: **0 yeni kayıt**; mevcut kimlik/içerik/tarih/şema özetleri yine aynı. Fandom yeni kayıtlarında kaynak satırı ayrıntıları ve revizyonu mevcut JSONB metadata'sında tutuldu. Bilinmeyen alanlar null kaldı; SKU'ya göre birleştirme yapılmadı.
- Fotoğraflar tamamlandı: **41.436 / 41.436 hazır URL, 40.449 benzersiz dosya, 0 hata**. İlk turdaki üç ağ zaman aşımı seçici `--retry` ile düzeldi. Yeni Fandom adresleri 4.293 benzersiz URL / 4.292 dosya; 3.387 Fandom kaydı için 4.595 fotoğraf bağlantısı hazır. Yeni Fandom dosyalarının tamamının içerik hash'i yerelde doğrulandı. Mainline/Premium/Silver örnekleri CDN HTTP 200 ve geçerli WebP verdi. Önceki WebP dosyaları yeniden kodlanmadı.
- Çalışan HotCollect aynı salt okunur SQLite/CDN arşivini kullanarak otomatik **11.914 görselli katalog kimliği** indeksledi (eski 60 + yeni 5 fotoğrafsız kayıt dışında). HotCollect uygulama kodu veya özel `.env` dosyası değiştirilmedi. Yeni makinedeki arşiv bağlantısı ve OAuth ayrımı `docs/FANDOM.md` içinde belgelendi.
- Masaüstü ve CLI derlemeleri 0 hata, 0 uyarı. İlk tam SQL turu: **25 geçti / 0 atlanan**; sonraki Fandom revizyon/önbellek/Silver ve masaüstü kontrolleri ayrı test veritabanıyla **10 geçti / 0 atlanan**. Test envanteri 28 teste çıktı. `node --test cdn/worker.test.mjs cdn/image-codec.test.mjs`: **9 geçti**. Python dosyaları derlendi; `git diff --check` başarılı. SQL testleri yalnız `hotmigrator_test` üzerinde; iptal/hata rollback, kalıcı ID ve INSERT-only tekrar kontrol edildi.
- Linux amd64 CLI Docker imajı oluşturuldu. Boş container önbelleğiyle `--docker --all-years inspect` gerçek ağdan 11.979 kaydı doğruladı, SQL'e yazmadı. Revizyon sabitlemesi sonrası yeniden oluşturulan container, 26 `oldid` kaynağını boş önbellekle indirerek 3.392 Fandom kaydını ayrıca doğruladı. Windows/arm64 ve yeni fiziksel bilgisayar üzerinde gerçek kurulum yapılmadı. Masaüstü başlatıldı; bilgisayar kontrol aracı zaman aşımı verdiğinden yeni sekmenin gerçek pencere tıklaması doğrulanamadı; başlangıç/izin düğmeleri headless testte kontrol edildi.

## 16 Aralık 2026 — macOS 20 paralel indirme ve klasör düğmesi

- İndirme 288 hazır URL'de güvenli biçimde duraklatıldı. Sabit 500 ms bekleme ve hata sonrası yapay bekleme kaldırıldı; en fazla 20 işi eşzamanlı yürüten tüketiciler eklendi. Duraklatma/erişim reddi sonrası yeni işler alınmıyor; mevcut işler bitince son durum yayınlanıp SQLite iş kilidi bırakılıyor. Sağlam dosyaları atlama, içerik tekilleştirme ve yalnız hatalıları yeniden deneme korundu.
- `node --test worker.test.mjs`: 7 geçti. Geçici depolamada 45 URL ile 20 eşzamanlı istek sınırı, tamamlama, 20 devam eden iş varken duraklatma, 403 sonrası yeni istek başlatmama, mevcut istekleri tamamlama, tekrar ve içerik tekilleştirme doğrulandı. `node --check sync.mjs` ve `git diff --check` başarılı.
- Masaüstü Fotoğraf indirme sekmesine **İndirme konumuna git** eklendi. `control.mjs` çözümlenen `IMAGE_ROOT/public` yolunu iletir; düğme işletim sisteminin dosya yöneticisini ayrı argümanla açar. macOS/Windows/Linux komutları seçilir; Windows/Linux üzerinde gerçek UI doğrulanmadı.
- macOS x64 .NET 10.0.405: masaüstü build 0 hata, 0 uyarı. Mevcut masaüstü başlangıç testi 1 geçti. Gerçek uygulama yeniden başlatıldı; bilgisayar kontrol aracı uygulamayı seçemediği için düğmenin gerçek pencerede tıklanması doğrulanamadı.
- Güncellenen indirici devam ettirildi; gerçek hazır URL sayısı 288'den 799'a çıktı, iş aktif. İlk kontrolde hata sıfırdı; sonraki kontrolde iki istek 25 saniyelik ağ zaman aşımına uğradı ve yeniden deneme için kaydedildi. Tam indirme henüz tamamlanmadı. SQL katalog verisi değişmedi; SQL testleri bu UI/indirici değişikliği için tekrar çalıştırılmadı.

## 16 Aralık 2026 — macOS fotoğraf indirme HTTP 403 düzeltmesi

- macOS x64, Node.js 24.21.0: eksik yerel CDN bağımlılıkları `npm ci` ile kuruldu; Sharp 0.35.6 ve Node SQLite yüklemesi doğrulandı.
- Aynı `BD024_2_1.webp` adresi, aynı makinede `HotMigratorLocalCache/1.0` User-Agent ile CloudFront `403 Request blocked`, Node.js varsayılan User-Agent ile HTTP 200 döndürdü. Sunucu tarafındaki kesin kural bilinmiyor; IP engeli sonucu çıkarılmadı.
- `sync.mjs` özel User-Agent yerine Node.js fetch varsayılanını kullanıyor. İstek zaman aşımı, yönlendirme yasağı, erişim reddinde durma ve dosya doğrulamaları korundu.
- Gerçek yanıt HTTP 200, image/webp, 35.792 bayt; WebP başlığı, uzunluğu ve Sharp içerik kontrolü geçti. `node --test worker.test.mjs`: 4 geçti; `node --check sync.mjs` başarılı. .NET kodu değişmedi, .NET testleri tekrar çalıştırılmadı.
- Yerel indirme tekrar başlatıldı; çalışan işte ilk fotoğraf hazır, hata sayısı sıfır olarak doğrulandı. Tam 37.143 URL'nin tamamlandığı anlamına gelmez. Katalog kayıtlarına yazılmadı.

## Yerel Mac doğrulaması

- macOS 26.2, x64; kullanıcı dizininde .NET SDK 10.0.405, `global.json` değişmeden kullanıldı. Cloud yol/önbellek ayarları taşınmadı.
- `dotnet build src/HotMigrator`: 0 hata, 0 uyarı.
- `dotnet test tests/HotMigrator.Tests`: 6 geçti, 0 başarısız, 0 atlanan. `HOTMIGRATOR_TEST_DB` yalnız ayrı `hotmigrator_test` veritabanına yönlendirildi. Gerçek snapshot iki kez yazılarak kalıcı ID ve veri kontrolleri yerelde doğrulandı.
- Docker Desktop üzerinde PostgreSQL 17.12 sağlıklı; port yalnız `127.0.0.1:54329`, kalıcı volume `hotmigrator_catalog-data`.
- Gerçek Mac grafik oturumunda başlangıçta SQL düğmesinin devre dışı olduğu, 39 dosyalık incelemenin 8587 kaydı doğruladığı, arama ve kayıt ayrıntıları kontrol edildi. Grafik araç erişimi için yalnız yok sayılan build dizininde geçici `.app` sarmalayıcısı oluşturuldu.
- Kullanıcının masaüstü uygulamasından kaydettiği yerel `hotmigrator` kataloğunda 8587 ayrı kalıcı ID, 39 kaynak dosya, 8527 dolu fotoğraf URL dizisi ve 36 adet 1/43 ölçek doğrulandı. CFH97 varyantlarının jantları ayrı; HYX26 koleksiyon numarası JSON null ve seri numarası `2/10` kaldı.
- Arama değişince önceki seçimin ayrıntısının kalması düzeltildi; yeniden başlatılan gerçek arayüzde ayrıntının temizlendiği ve yeni kaydın seçilebildiği doğrulandı. xUnit özel test özniteliğinin kaynak konumu uyarısı giderildi.
- README entegrasyon testi örneği ayrı veritabanını kullanacak şekilde düzeltildi. `scripts/run-local.py`, Compose parolasını göstermeden `HOTMIGRATOR_DB` üzerinden yalnız uygulama sürecine aktarır.
- Yeni `.env` rastgele güçlü parola ile 0600 izinlerinde oluşturuldu, Git tarafından yok sayılıyor. Sırlar kayda veya belgelere yazılmadı. Ana HotCollect reposuna dokunulmadı.
- SQL sırasında iptal/hata ile rollback ayrıca çalışma zamanında zorlanmadı; mevcut altı test bu senaryoları kapsamıyor.

### İki bilgisayarlı geliştirme devri için ek kontrol

- `AGENTS.md` ve `docs/LOCAL-SETUP.md` eklendi; sıfırdan kurulum, Codex başlangıç talimatı, Git akışı ve kalıcı ID'leri koruyarak yedek taşıma açıklandı. Başka bir bilgisayarda henüz kurulum yapılmadı; Windows/arm64 doğrulaması olarak sunulmaz.
- `scripts/init-local.py`: mevcut gerçek `.env` değiştirilmeden çalıştı. Geçici dizin ve simüle Docker çıktısıyla yeni parola üretimi, 0600 izni, mevcut `.env` koruması ve `.env` yokken mevcut volume'a parola üretmeme davranışı kontrol edildi.
- `scripts/run-local.py` / `scripts/test-postgres.py`: süreç ortamına parola aktarımı, bağlantı dizgesinde özel karakter tırnaklaması ve ayrı test veritabanını oluşturma/koruma dalları simüle süreç çağrılarıyla kontrol edildi. Parola komut argümanlarına yazılmadı.
- `DOTNET_CMD` ile yerel SDK seçilerek yeni `test-postgres.py` gerçek Docker PostgreSQL'e karşı çalıştırıldı: 6 geçti, 0 başarısız, 0 atlanan. Öncesindeki build: 0 hata, 0 uyarı.
- `.env`, yerel parola, veritabanı yedekleri, `.DS_Store` ve build çıktıları gönderim dışında kontrol edildi. Yedek/geri yükleme komutları bu oturumda gerçek kullanıcı verisine uygulanmadı.

### Ev bilgisayarına taşınacak hazır yedek

- 14 Aralık 2026, 11:33 UTC: gerçek yerel `hotmigrator` veritabanı PostgreSQL custom archive olarak yedeklendi. ZIP: `hotmigrator-home-20261214T113353505390Z.zip`; dump adı paket içinde `home-transfer/hotmigrator.dump`.
- Dump 960591 bayt; SHA-256 `09fce7ac9332045b6d3b9e41f86e129114974f609222222b90be131a285ebe0e`.
- Boş `hotmigrator_restorecheck_20261214t113353505390z` veritabanına gerçek `pg_restore --single-transaction` yapıldı. 8587 satır, 8587 ayrı ID, 39 dosya eşleşti. Kalıcı ID listesi MD5 `75bfec180d319eb437a24dfee74f2c0a`.
- Sıralı tüm katalog satırlarının SHA-256 değeri kaynakta ve geri yüklenen veritabanında `e8cd38c88d3a87bbb7419558733bc32170928e12d0029580221ef9542d62089b` olarak eşleşti. Yedekleme sırasında kaynak değişmediği yeniden kontrol edildi. Kaynak kataloğa yazılmadı.
- ZIP içeriği ve CRC kontrolü, dump SHA-256 ile paket manifest/checksum eşleşmesi doğrulandı. ZIP 916820 bayt; SHA-256 `77e3a99aa19e2e877249a79e435bd438adb5e9cc7e73d9cceb6438181aa4fa5a`.
- Paket yalnız dump, dump checksum'u, manifest ve kurulum MD dosyasını içerir; `.env`/rol parolaları dahil değildir. Drive'a yükleme kullanıcıya bırakıldı; paket Git dışında `backups/` altında korunuyor. Doğrulama veritabanı da silinmedi.
- `docs/RESTORE-BACKUP.md`, yerel kurulum rehberi ve Codex çalışma devri hazır yedeği ilk SQL kaydından önce yükleyecek şekilde güncellendi. Ev bilgisayarında henüz çalıştırılmadı.

## Grafiksiz sunucu / CLI doğrulaması

- Ortak `Catalog.cs`, davranışı değiştirilmeden `HotMigrator.Core` projesine taşındı; önceki dosyayla byte karşılaştırması yapıldı. Masaüstü ve yeni `HotMigrator.Cli` bu projeyi kullanıyor. SQL şeması/kaynak commit'i değişmedi.
- macOS x64 üzerinde masaüstü ve CLI build'leri: 0 hata, 0 uyarı. CLI bağımlılık manifestinde Avalonia, Skia veya HarfBuzz bulunmadığı kontrol edildi.
- `Dockerfile.cli` resmi .NET 10 SDK/runtime imajlarıyla Linux amd64 olarak derlendi. Build context'i yalnız Core/CLI/global.json içerir; `.env` ve yedekler dışarıda. Runtime root olmayan kullanıcıyla çalışır.
- `python3 scripts/run-cli.py --docker inspect` gerçek grafiksiz Linux container'ında 39 sabit dosyayı okuyup 8587 kaydı doğruladı ve 0 ile çıktı; SQL'e yazmadı.
- Gerçek CLI importu yalnız ayrı `hotmigrator_cli_check_20261214114725` veritabanında iki kez çalıştırıldı. Her turda 8587 satır ve aynı kalıcı ID listesi doğrulandı.
- Aynı izole veritabanında test amaçlı trigger ile SQL işlemi duraklatıldı ve çalışan CLI container'ına SIGTERM gönderildi. Süreç 130 ile çıktı; iptal öncesi/sonrası bütün satır içerikleri ve imported_at değerlerinin parmak izi aynı kaldı. Test trigger'ı kaldırıldı; doğrulama veritabanı korundu.
- Asıl `hotmigrator` veritabanının tüm satır parmak izi kontrollerden önce/sonra aynı kaldı; CLI testleri kullanıcı kataloğuna yazmadı.
- Son `scripts/test-postgres.py` turu: **19 geçti, 0 başarısız, 0 atlanan**, derlemede uyarı yok. CLI kullanım/konfigürasyon/inceleme/hata gizleme/iptal testleri ile ilk SQL satırı yazıldıktan sonra hata/iptal rollback testleri eklendi. SQL testleri ayrı `hotmigrator_test` üzerinde çalıştı.
- Bu turda gerçek masaüstü penceresi yeniden açılmadı; mevcut headless başlangıç testi geçti. Windows/arm64 sunucu ve gerçek uzak sunucu kurulumu ayrıca doğrulanmalıdır.
- Yeni sunucu rehberi `docs/SERVER.md`; hazır veritabanı yedeği ve geri yükleme şeması aynı kalır. Daha önce teslim edilen ZIP değiştirilmedi.

## Önceki Cloud doğrulaması

- .NET SDK 10.0.405 ile uygulama ve test projeleri derlendi.
- 6 test geçti, 0 başarısız, 0 atlanan (HOTMIGRATOR_TEST_DB verilerek).
- Avalonia headless testi pencereyi açıp başlangıç düğmelerini doğruladı. Gerçek Windows/Linux grafik oturumunda görsel/kullanıcı etkileşim testi yapılmadı.
- Gerçek sabit snapshot'ın 39 dosyası okundu; toplam 8587 ve kategori toplamları doğrulandı.
- Docker PostgreSQL 17 sağlıklı; yalnız 127.0.0.1:54329 üzerinde yayınlanıyor.
- Yerel geliştirme veritabanında 8587 kayıt var. İki kayıt turu sonrasında satır sayısı değişmedi, CFH97_1/CFH97_2 kalıcı ID'leri korundu ve farklı jant değerleri SQL'de doğrulandı.
- HYX26_1 mainline_index JSON null ve series_index "2/10" kaldı.
- SQL'de 8527 dolu fotoğraf URL dizisi ve 36 adet 1/43 ölçekli kayıt doğrulandı.
- URL'lerin görselleri indirilmedi, erişilebilirliği veya yeniden kullanım hakkı doğrulanmadı.
- .env yerel rastgele veritabanı parolasını içerir ve Git tarafından yok sayılır. Değerler belgelere veya çıktılara yazılmadı.
- Ana HotCollect reposuna bağlantı veya yazma işlemi yoktur.

Test komutları README'dedir. Entegrasyon testini paylaşılan/üretim veritabanına yönlendirmeyin; gerçek snapshot'ı test veritabanına yazar. HOTMIGRATOR_TEST_DB yoksa yalnız entegrasyon testi atlanır; bu durum SQL doğrulaması değildir.

Cloud makinesinde SDK /workspace/.dotnet altına kuruldu. DOTNET_CLI_HOME=/workspace/.dotnet-cli ve NUGET_PACKAGES=/workspace/.nuget kullanıldı. Sandbox named mutex erişimini engellediğinden .NET test komutu onaylı genişletilmiş izinle çalıştırıldı. Kendi bilgisayarında standart SDK kurulumu yeterlidir.

### 16 Aralık 2026 — Windows Docker Desktop yerel CDN

Ayrı cdn Compose projesinde 127.0.0.1:8097 üzerinden altı farklı WebP için ardışık GET istekleri 200 MISS ve 200 HIT verdi. node verify.mjs ilk 51 dosyanın SHA-256 değerini HTTP üzerinden doğruladı (23 ve 28). 37.143 URL'nin indirilmesi test sırasında devam ediyordu. 8.587 kaydın 60 tanesinde URL yok. .NET kodu değişmedi, .NET testleri çalıştırılmadı.
Temiz klasörde npm ci, Sharp yükleme, Node sözdizimi ve Compose yapılandırması doğrulandı. Mevcut sunucuda 333 hazır URL için 312 benzersiz dosya HTTP doğrulamasından geçti. Yeni makinede tam geri yükleme denenmedi.

### 16 Aralık 2026 — Windows masaüstü fotoğraf sekmesi

.NET 10.0.405 ile masaüstü ve CLI derlendi. Eski Debug penceresinin dosya kilidi giderildikten sonra scripts/test-postgres.py ile ayrı hotmigrator_test üzerinde 19 test geçti, atlanan yok. Node 24 ile cdn içinde node --test worker.test.mjs çalıştırıldı. Dört test geçti. Kilit, kesinti, duraklatma, eski durum, HTTP 403, seçici tekrar, devam ve içerik tekilleştirme geçici dizinlerde sınandı.

Gerçek Avalonia penceresinde Fotoğraf indirme sekmesi açıldı. Yerel sayaçlar, HTTP 403 ve onay öncesi pasif kontroller doğrulandı. Gerçek sağlayıcıya indirme başlatılmadı.


## 18 Aralık 2026 — bağımsız Fiyat Takibi pilotu / yerel macOS

Kullanıcının açık isteğiyle yalnız HotMigrator’da 2026 katalog çıkış yılı kapsamlı ayrı ekran eklendi. Ayrıntılı kaynak araştırması, kullanım, sınırlar ve 17 gerçek varyant tablosu: [PRICE-TRACKING.md](PRICE-TRACKING.md).

- Yerel .NET SDK 10.0.405 x64; masaüstü build: 0 hata, 0 uyarı. Test projesi mevcut grafik bağımsız CLI’yi de derledi.
- `scripts/price-pilot.py test`: **9 geçti, 0 başarısız, 0 atlandı**. Ayrı `hotmigrator_prices_test` veritabanında her DB/UI testi benzersiz test şemasını kullanır; gerçek araştırma şemasındaki fiyat onaylarına karışmaz. Test kataloğu yalnız gerçek 2026 kayıtlarıdır.
- Var olan `HotMigrator.Tests.DesktopTests`: **4 geçti, 0 başarısız, 0 atlandı**. Yeni fiyat ekranının UI testleri ayrıca katalog Load/Save/PreparePhotos çağrı sayılarının sıfır kaldığını doğrular.
- Gerçek Avalonia kontrol akışında elle URL/alan girişi, USD kaydı ve ayrı onay, TL fiyatının boş kalması, onaylı yenilemede 403 ile eski tutarın korunması test edildi. İkinci akış aynı kodlu farklı araçların/set ve kartonetsiz adayların onaylanamadığını ve red işlemini doğruladı.
- Kalıcı kimlikler korunarak 17 kayıt ayrı DB’ye kopyalandı (6 Mainline, 6 Silver, 5 Premium). Hazırlık öncesi/sonrası kaynak katalog parmak izi eşit. Son salt okunur kontrolde canlı katalog **11.979 kayıt**, canlı DB’de `price_tracking` şeması **yok**; pilotta **17 adet 2026 kayıt**, gerçek araştırma gözlem sayısı **0**.
- Gerçek sınırlı araştırmada 19 aday bağlantısı (18 rehber, 1 DiecastTakip) bulundu. Doğrulanmış güncel TL **0**, USD **0**, ikisi **0**. Kamuya açık bazı rehber tutarları okunabildi ancak SKU/jant/ambalaj gibi zorunlu kanıtlar tamamlanamadı. DiecastTakip geçerli fiyat/stok eşleşmesi ve Akakçe otomatik okuma doğrulanamadı. Manuel giriş desteği sunuldu; testte simüle edilmiş teyitler araştırma sonucu sayılmadı.
- Yerel macOS grafik oturumunda ayrı pilot penceresi açıldı; 17 kayıt, TL/USD seçimi, gerçek USD adayı, Onay bekliyor durumu ve eksik ürün kodu uyarısı gözlendi. Windows/Linux grafik oturumu bu çalışmada denenmedi.
- HotCollect’e, kaynak katalog şemasına, katalog aktarım servisine ve fotoğraf indirme uygulamasına dokunulmadı. Zamanlayıcı/toplu katalog taraması/canlı fiyat şeması yok. HTTP engelleri aşılmadı.


### Fiyat Takibi görsel uyumu — yerel macOS

Kullanıcının isteğiyle Fiyat Takibi, katalog/fotoğraf ekranının renk ve kart düzenine uyarlandı: HOTMIGRATOR başlığı, 2026 rozeti, beyaz yuvarlatılmış kartlar, lacivert etkin menü ve mavi ana eylemler. Dört özet kartı, araç seçimi/araştırma kartı, ayrı kaynak inceleme ve kaynak bilgisi kartları eklendi. Tablo başlıkları/hücreleri hizalandı; uzun metinlerde tam içerik ipucu, fiyat durumlarına renk ve seçili araç sayısı eklendi. Manuel alanlar ve geçmiş görünümü sadeleştirildi; seçili araç bilgileri okunabilir başlık/alt bilgi olarak ayrıldı.

Yalnız masaüstü sunumu ve ortak menü görünümü değişti; fiyat kaynakları, eşleşme kuralları, veritabanı ve katalog/fotoğraf servisleri değiştirilmedi. Masaüstü build 0 hata/0 uyarı; son fiyat testleri **9/9**, mevcut sihirbaz testleri **4/4** geçti. Gerçek macOS penceresi son derlemeyle yeniden açıldı ve yeni kart/tablo düzeni ekran görüntüsünden kontrol edildi. Uygulama Fiyat Takibi ekranında açık bırakıldı.


### Fiyat kaynağı onayında görünür sonuç / yerel macOS

Kullanıcının “onay veriyorum, hiçbir şey olmuyor” bildirimi canlı masaüstü durumundan incelendi: seçili JKF36 Skyline adayı ürün kodu eksikliği nedeniyle doğru biçimde reddedilmiş, fakat açıklama yalnız pencerenin altındaki küçük durum satırında kalmıştı. Kaynak kartında kaydırmadan bağımsız, belirgin hata/başarı alanı eklendi. Onaylanamama nedeni ve sonraki adım burada açıklanır. Geçerli onay fiyatın tablo ve geçmişe yazıldığını bildirir. Kaynak bilgilerini tamamla düğmesi yalnız adayın mevcut kaynak kanıtını forma taşır; katalogdan SKU/jant/ambalaj tahmin etmez. Elle kayıt sonrası aday seçili kalır ve ayrıca onaylanabilir.

Yeni Avalonia regresyonu, gerçek 2026 Civic açık HTML örneğiyle eksik ürün kodu nedeniyle onaylanamama/boş geçmiş, görünür uyarı, forma doğru kaynak aktarımı ve eksik alanların boş kalması, test kullanıcı teyitleriyle manuel tamamlama, yeniden onayda tek fiyat kaydı ve Onaylı durumu akışını doğruladı. Ayrı fiyat veritabanında **10 test geçti, 0 başarısız, 0 atlandı**. Test kullanıcı teyitleri gerçek araştırma onaylarına dahil edilmedi; kaynak eşleşme kuralları ve katalog şeması değişmedi.


### TL kaynak keşfi ve fiyat okuyucu düzeltmesi / yerel macOS

DiecastTakip HTML arama sorgusunun sunucu tarafında uygulanmadığı ve asıl ürünlerde AggregateOffer.lowPrice kullanıldığı gerçek kamuya açık sayfalardan doğrulandı. Seçili SKU’lar için kaynak sitemap’inden ürün URL’si bulma ve ana ürünün açık fiyat kartı/AggregateOffer tutarını okuma eklendi. Stok, SKU ve kaynak fiyat tarihi yalnız açık alanlardan okunur; katalog çıkış yılı tahmin edilmez. Yanlış fiyat/benzer ürün/grafik geçmişi karışmasını ve fiyat çelişkisini engelleyen kontroller vardır. `/api/` çağrılmadı; 2026 pilotundaki 17 seçili kayıt için yalnız 6 eşleşen ürün sayfası okundu, kaynak katalog ürünleri topluca taranmadı.

Gerçek TL kontrolü: **4 araçta 6 tutarlı fiyat adayı**, onaylı fiyat sayıları **TL 0 / USD 0 / ikisi 0**. Civic JJK87 337,50 TL, Skyline JJK35 827,10 TL ve Fiesta JKX58 275 TL kaynakta okundu. Pontiac JKY10 için üç aday seri/başlık ayrımı nedeniyle ayrı tutuldu. UI özetleri aday bulunan araç sayısını da gösterir. Test fixture’ı gerçek 18 Aralık 2026 Civic HTML kesitidir; yıl/ambalaj kanıtı uydurulmadı. Fiyat testleri **12 geçti, 0 başarısız, 0 atlandı**. Canlı katalog ve şema değiştirilmedi; gözlemler onay verilmeden geçmişe yazılmadı. Akakçe doğrudan otomatik okuması doğrulanamadığı için manuel kaldı. Ayrıntılar PRICE-TRACKING.md içindedir.


### Elle kayıt/onay döngüsünü bitirme / yerel macOS

Canlı pencerede kullanıcının elle kaydının Pending taslak olduğu, SKU/jant/nadirlik ve ambalaj teyitlerinin hâlâ boş olduğu görüldü. Tekrar ayrıca onay isteme akışı yerine ana Kaydet ve onayla eylemi ve ayrı Taslak kaydet getirildi. Form açıkken üstteki Kaynağı onayla eski aday verisini kullanmak yerine düzenlenen formu onaylar. Bütün eksik alanlar aynı anda gösterilir; geçersiz form fiyat geçmişine yazılmaz. Onay sonrası form kapanır ve tablo Onaylı olur; aynı onaylı formu tekrar gönderme mükerrer gözlem üretmez. Araç/pazar başına oturumluk taslaklar ayrıldı; USD/TL form verileri karışmaz. Bilinen HW J-Imports/HW J-Import ve Aero Styles/Aerostyles seri yazım farkları açık eşdeğerliklerle çözüldü; katalog kayıtları değişmedi.

Yeni/güncellenmiş testler eksik alan listesini, seri yazım eşdeğerliğini, tek eylemde başarılı kayıt/onayı, tekrarlı gönderimde tek gözlemi ve pazar değişiminde taslakların ayrılmasını doğruluyor. Ayrı fiyat test veritabanında **14 geçti, 0 başarısız, 0 atlandı**. Kaynak doğrulama, 2026 kapsamı ve ambalaj kuralları gevşetilmedi; test simülasyonları gerçek onay sayısına eklenmedi.

Ayrıca Kaynak ara işleminin önceden onaylanmış bir pazarı tekrar Pending durumuna düşürmesi engellendi. Keşif onayı korur; onaylı URL’nin güncel durumunu yalnız ilgili yenileme belirler. Ayrı DB regresyonu, manuel onay sonrası tekrar aramada Onaylı durumun ve tek fiyat gözleminin korunduğunu doğrular.


### Zorunlu elle veri girişini kaldıran aday görünümü / yerel macOS

Kullanıcı her aday için eksik kod/seri/renk/jant/ambalaj bilgilerini tek tek giremeyeceğini belirtti. Varsayılan Kaynak fiyatları · aday görünümü eklendi. Mevcut 2026 katalog bilgileri hazır gösterilir; kaynakta okunmuş tutarlar, aday sayısı/aralık, gözlem tarihi ve bağlantılar onay gerektirmeden görünür. Kaynaktaki eksikler katalogdan doğrulanmış veri gibi kopyalanmaz. Salt okunur katalog/kaynak karşılaştırması vardır. Bu görünüm onay/manuel form gerektirmez; tam doğrulanmış fiyatlar ayrı Onaylı fiyatlar görünümünde kalır. İlk/en ucuz aday seçilmez, açıkça kapsam dışı veya stokta olmayan teklif özetlenmez; eski tutarlar eski olarak işaretlenir.

PriceQuote okuma modeli fiyat onayı veya geçmiş satırı oluşturmaz, mevcut kayıtları değiştirmez. 2 yeni regresyon testinde gerçek kaynak tutarı/aralık gösterimi, dışlama, varsayılan UI, manuel kontrollerin gizlenmesi, kaynak/katalog karşılaştırması, onaylı sütunun boş kalması ve katalog/fotoğraf servisi çağrılarının sıfır olması doğrulandı. Fiyat testleri **16 geçti, 0 başarısız, 0 atlandı**. Önceki 14 onay/yenileme testi de aynı çalıştırmada geçti.

Eski manuel taslaklardaki işaretlenmemiş kutular “uygun değil/stok yok” kanıtı olarak yorumlanmaz; bu tutarlar açıkça Elle girilen aday olarak görünür ve onaylı teklif sayılmaz. Yeni form kayıtlarında teyit edilmemiş kutular null saklanır. Otomatik kaynaktaki açık stok/ambalaj olumsuzluğu ve kapsam dışı ürünler özetten dışlanır. Bu ayrım da regresyon testinde doğrulandı.


### 21 Aralık 2026 · diecastDb 1968–2027 geçişinin tamamlanması / yerel macOS

Katalog/fotoğraf sihirbazı yalnız sabit diecastDb manifestini okur. 93 dosya: Mainline 14.538, Premium 1.991, Silver 1.411; toplam 17.940 kayıt. 2027 kısmi; olmayan yıllar ve alanlar uydurulmaz. Manifest ve kaynak dosyaları SHA-256 ile doğrulanır. Yeni kurulumda Fandom isteği yoktur. Katalog şemasına veya HotCollect koduna alan eklenmedi.

Canlı geçiş 20 Aralık’ta tamamlandı; 21 Aralık’ta tekrar doğrulandı: 1.193 Fandom kaydı aynı variant_id/imported_at ile birleştirildi, 10.034 boş alan dolduruldu; 8.160 yeni kaynak kaydı eklendi, hiçbir FK referansı olmayan 2.199 eski kayıt tam yedek arşive alındı. Son katalog 17.940 ayrı kimlik, sıfır aktif Fandom satırı. Önceki 8.587 diecastDb satırının tüm satır parmak izi değişmedi. `production-validation.json` ve yeniden çalıştırmada sıfır değişiklik üreten `final-plan.log`, Git dışındaki work/catalog-reconcile altında. Aynı tam yedekten deneme/baseline karşılaştırmasında şema ve 22 HotCollect tablosu değişmedi. Canlı sistemde başka HotCollect çalışmaları devam ettiği için bu deneme sonucunu sonradan oluşan tüm tabloların genel karşılaştırması olarak sunmuyoruz.

Canlı öncesi tam yedek: `/Users/takimbase/Projects/hotmigrator/backups/before-diecast-20261220T124940690865Z`. Manifest complete=true, dump SHA-256 ve fotoğraf arşivi bu oturumda tekrar doğrulandı. Önizlemeden sonra kullanıcı bağlantısı eklenmesini arşiv öncesinde tekrar kontrol eden satır kilidi eklendi; ON DELETE CASCADE dahil kullanıcı referansı varsa işlem yazmadan reddedilir. Referanslı belirsiz kayıt korunur. İptal sonrası rollback, yedek hatası ve değişmiş önizleme de test edilir.

Son tam regresyon: **55 geçti, 0 başarısız, 0 atlandı**; katalog SQL ve fiyat testleri ayrı yerel veritabanlarında. CDN: **9 geçti, 0 başarısız**. Python sözdizimi ve git diff --check temiz. Gerçek macOS penceresi son derlemeyle açıldı: 1968–2027, 17.940 önizleme, sıfır yeni/birleşen/arşivlenecek kayıt, diecastDb/FindMyHW kaynak bilgileri ve gerçek indirme yolu görüldü. Uygulama fotoğraf ilerleme ekranında açık.

Fotoğraf indirmesi **arka planda sürüyor**, tamamlandı sayılmadı. Son gözlem `2026-12-21T04:48:33.646Z`: **44,876 / 53,368 hazır**, 0 hatalı, 20 paralel işçi. 42.242 hazır fiziksel dosyanın SHA-256’sı ve 5 yerel CDN HTTP yanıtı ayrıca doğrulandı; bu sayı tüm indirme bitmiş gibi sunulmaz. Canlı durum uygulamadan ve `node cdn/control.mjs` ile izlenir. Aktif katalogda 53.368 bağlantı var (53.366 kaynak + 2 korunmuş eski fotoğraf). 1.315 araçta kaynak fotoğrafı yok; bunlar indirme hatası değildir. Erişim kısıtı aşılmaz. Yeni makinede aynı kalıcı kimlikler gerekiyorsa Git koduyla birlikte DB/fotoğraf yedeği ayrıca taşınmalıdır. GitHub’a push yapılmadı.
