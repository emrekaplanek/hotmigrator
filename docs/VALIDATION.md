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
