# HotMigrator — Codex çalışma devri

Bu repo HotCollect'ten bağımsız katalog çekme masaüstü uygulamasıdır. C# / .NET 10, Avalonia 12.2.1, Docker Compose üzerinde PostgreSQL 17 kullanır. Ana HotCollect reposuna dokunma. Showcase ve canlı API entegrasyonu kapsam dışıdır. Kullanıcının açık talimatıyla yalnız 2026 katalog çıkış yılı için bağımsız Fiyat Takibi pilotu eklendi; fiyat kaynaklarına erişim sınırları ve ayrı yerel tablolar için `docs/PRICE-TRACKING.md` oku. Bu istisna katalog aktarımına veya HotCollect’e genişletilemez.

Grafiksiz sunucu için `src/HotMigrator.Cli`, ortak veri kodu için `src/HotMigrator.Core` vardır. Masaüstü ve CLI aynı Core projesini kullanır; kaynak modelini iki yerde çoğaltma. Sunucu kurulumu ve komutları için `docs/SERVER.md` oku. CLI'ye Avalonia/Skia bağımlılığı ekleme.

## Önce oku

1. `README.md`
2. `docs/LOCAL-SETUP.md` — yeni bilgisayarda kurulum, test, iki bilgisayar arasında devam etme ve veri taşıma
   - Evde hazır yedek kullanılacak: `docs/RESTORE-BACKUP.md`. ZIP'i kullanıcı Drive'dan sağlar; Git'te yoktur. Önce checksum'u ve boş hedefi kontrol et, yedeği geri yükleyip ID parmak izini doğrula. Yedek sağlanmadan aynı kimlikleri koruyormuş gibi sıfırdan katalog üretme.
3. `docs/DIECAST-MIGRATION.md` — 20–21 Aralık 2026 kullanıcı talimatıyla diecastDb’ye tam geçiş, yedek/arşiv ve kimlik koruma
4. `docs/DATA-MODEL.md` — tam kaynak modeli ve onaylanan alanlar
5. `docs/SOURCES.md`, `docs/EXAMPLES.md`, `docs/VALIDATION.md`
6. `compose.yaml`, `global.json`

## Çalışma düzeni

- Önce `git status --short --branch` ve mevcut diff'i incele; kullanıcı değişikliklerini koru. Ana dal `main`.
- Yeni bilgisayarda önce mimariyi, .NET 10 SDK'yı, Docker/Compose'u ve gerçek grafik oturumunu kontrol et. Önceki makinenin test sonucunu yeni makinenin sonucu olarak sunma.
- `global.json`: SDK `10.0.100`, `rollForward: latestFeature`. Yerel Mac'te 10.0.405 x64 doğrulandı; ev bilgisayarında aynı mimariyi varsayma.
- Makineye özel mutlak yolları veya Cloud'a özgü `DOTNET_CLI_HOME` / `NUGET_PACKAGES` ayarlarını taşıma. Scriptler repo konumunu kendileri bulur; `dotnet` PATH üzerinde olmalı. Gerekirse scriptler için `DOTNET_CMD` ile SDK çalıştırıcısı seçilebilir.
- `.env` varsa koru. Yoksa `python3 scripts/init-local.py` ile oluştur. Mevcut PostgreSQL volume'u varsa önce onun parolasını veya yedeğini belirle; yeni parola mevcut kullanıcı parolasını değiştirmez.
- Sırları, bağlantı parolasını, `.env` içeriğini, SQL yedeklerini ve build çıktılarını Git'e veya loglara ekleme. `docker compose config` çıktısı parola içerir; terminale basma.
- Git yalnız kodu taşır. `.env`, Docker volume'u ve veritabanı kayıtları bilgisayarlar arasında kendiliğinden eşitlenmez. Yeniden import yeni bilgisayarda yeni `variant_id` üretir; kimlikleri korumak için veritabanı yedeği gerekir.

## Çalıştırma ve doğrulama

```sh
docker compose up -d --wait
dotnet build src/HotMigrator
dotnet build src/HotMigrator.Cli
python3 scripts/test-postgres.py
python3 scripts/run-local.py
```

`test-postgres.py` yalnız yerel Compose servisini ve ayrı `hotmigrator_test` veritabanını kullanır; gerekirse test veritabanını oluşturur ve test verisini korur. Gerçek snapshot iki kez yazılır. Normal `dotnet test tests/HotMigrator.Tests` komutunda `HOTMIGRATOR_TEST_DB` yoksa SQL testi atlanır.

Grafiksiz sunucuda `docker compose build cli` ardından `python3 scripts/run-cli.py --docker inspect` kullan. SQL yazımı açıkça `import --yes` ister ve yerel Compose kataloğunu hedefler. `inspect` SQL'e yazmaz. Doğrudan CLI bağlantıyı `HOTMIGRATOR_DB` üzerinden okur; Ctrl+C/SIGTERM iptal kodu 130'dur. CLI Docker build context'ine `.env`/yedekleri alma.

Masaüstü uygulamasının SQL hedefi `localhost:54329 / hotmigrator` olur; parola yalnız uygulama sürecine `HOTMIGRATOR_DB` üzerinden aktarılır. Katalog/fotoğraf bölümü tek kurulum sihirbazıdır: Başlangıç → Kaynakları okuma → Kataloğu hazırlama → Fotoğraflar. Önce kaynakları okuma/önizleme ve görünür kaynak/kayıt konumlarını kontrol et. Katalog sihirbazına ayrı onay kutuları veya eski snapshot/SQL sekmeleri ekleme. Ana menüdeki bağımsız Fiyat Takibi bölümünün kaynak onayları bu kuraldan ayrıdır. Kataloğa yazmadan önce kullanılacak veritabanını açıkça belirt. Headless testi gerçek grafik oturumu doğrulaması sayma.

Veriyi korumak için `docker compose stop` kullan; `docker compose down -v` çalıştırma. Genel kayıt silme özelliği ekleme. Kullanıcının 20 Aralık 2026 talimatıyla yalnız Fandom geçişinde, doğrulanmış tam yedekten sonra ve hiçbir yabancı anahtar referansı yoksa eski Fandom kayıtlarını aktif katalogdan arşive alma yetkilidir. Başka kaynak/kullanıcı kaydını silme.

## Veri değişmezleri

- Güncel sihirbaz varsayılanı **1968–2027, yalnız diecastDb**. Mainline 1968–2027, Premium 2012–2027, Silver 2009 ve 2012–2027; olmayan kategori/yıl dosyasını isteme. `CatalogWorkspace.LoadAllAsync` ve `SnapshotClient.LoadRangeAsync` bu kaynağı kullanır; Fandom otomatik okunmaz.
- Sabit commit `3528f69990f948099944a7bccf1050f7afce99fc`: 93 dosya, **17.940 kayıt** (14.538 Mainline, 1.991 Premium, 1.411 Silver), 53.366 kaynak fotoğraf URL’si. `diecast-checksums.json` manifest ve dosya SHA-256 değerlerini sabitler; bozuk önbellek yeniden okunur. 2027 kısmi. Commit’i kendiliğinden değiştirme. Dar `SnapshotClient.LoadAsync` / eski CLI `inspect` 2015–2027, 39 dosya, 8587 kayıt davranışını uyumluluk için korur; tam kurulum `catalog` komutlarıdır.
- `CatalogReconciliation`: yıl+SKU+kategori+model ve bilinen seri/renk/jant/nadirlik ile tek ve iki yönlü benzersiz eşleşme gerekir. Aynı kodlu farklı renk/jantı rastgele eşleme. Eşleşen Fandom kaydı aynı kalıcı ID ve imported_at ile diecastDb kaynağına geçirilir; eski kayıt source_tracking.reconciliation.previous_source içinde korunur. Kaynakta boş kalan dolu eski alanlar ve gerektiğinde eski fotoğraf korunabilir.
- Arşivlenecek Fandom kaydı hiçbir tablodan referans almamalıdır. Referanslı belirsiz kayıt aynen korunur. Uygulama önizlemeyi kilit altında yeniden doğrular; yedek başarısızsa yazmaz. Tüm katalog değişimi tek transaction; yeni referans/iptal/hatada tamamı geri alınır. Yeni katalog şeması ekleme.
- 20 Aralık canlı geçişi: 1.193 kayıt aynı kimlikle birleştirildi, 8.160 eklendi, 2.199 eski Fandom kaydı yedek arşive alındı; 10.034 boş alan dolduruldu. 2015–2027’deki 8587 kayıt tüm alanları ve kimlikleriyle korundu. Son katalog 17.940 diecastDb kaydı. Ayrıntılı doğrulama work/catalog-reconcile içinde; güncel özet docs/VALIDATION.md.
- `FandomClient` ve `fandom inspect` yalnız eski veriyi inceleme/uyumluluk için kalır. Yeni kurulumda tekrar Fandom import etme. Fiyat pilotu yalnız ayrı yerel veritabanında 2026 ile sınırlı kalır; bu kaynak geçişi onu genişletmez.

- `variant_id` bağımsız kalıcı Guid; SKU tekil değil. Eşleme anahtarı `(source_repository, source_path, source_id)`; `source_commit` anahtara dahil değil. Upsert mevcut Guid'yi korur.
- Aynı SKU/renk kayıtlarını birleştirme. `CFH97_1` ve `CFH97_2` farklı jant varyantlarıdır.
- `HYX26_1`: `mainline_index` JSON null, `series_index` `"2/10"`. Alanları birleştirme veya eksik numarayı doldurma.
- Ölçeği 1/64 varsayma; 1/43 kayıtlar var. Kaynakta olmayan marka/nadirlik tahmin etme.
- Null, eksik anahtar, boş metin ve boş dizi ayrımını koru.
- Katalog yalnız fotoğraf adreslerini saklar. Ayrı yerel CDN kurulumu için cdn/README.md dosyasını izle. Yeniden kullanım hakları doğrulanmadı.
- Ertelenen `casting_designer`, `art_director`, `window_colors` alanlarını tam model belgelerinden silme.
- SQL yazımı tek transaction; iptal/hata tamamlanmamış işlemi geri almalıdır. SQL testleri artık ilk satır yazıldıktan sonra hata/iptal durumunda rollback'i de kontrol eder.

## Sonraki oturuma devretme

Değişiklikten sonra ilgili build/testleri çalıştır; gerçek sonuçları ve kalan sorunları `docs/VALIDATION.md` içinde makine/tarih bağlamıyla kaydet. Yalnız bu repoya ait dosyaları commit et. Kullanıcının push talimatı varsa push sonrası uzak dalın commit'ini doğrula; force push kullanma.

## Fiyat Takibi · 2026 pilotu

- `python3 scripts/price-pilot.py prepare`: mevcut katalogdan en fazla 20 gerçek 2026 kaydının kalıcı kimliklerini ayrı yerel fiyat veritabanına kopyalar; katalog salt okunur. `run`, `research`, `report`, `test` komutları aynı ayrı hedefi kullanır. Önce mevcut katalog/yedek hazır olmalıdır; bu komut katalog import etmez.
- Ortak fiyat kodu `HotMigrator.Core/Prices`, grafik bağımsız yardımcı `HotMigrator.PricePilot`, bağımsız ekran `PriceTrackingPanel` içindedir. Var olan CLI’ye grafik bağımlılığı ekleme.
- Pazarlar ve kaynak onayları bağımsızdır. İlk arama sonucu bağlanmaz. Kaynakta bilinmeyen kimlik/ambalaj/stok/tutarı tahmin etme; manuel giriş de ayrı onay gerektirir.
- Fiyat alanını araç kaydına ekleme; eşleşme ve gözlemler kalıcı `variant_id` üzerinden ayrı tablolarda kalır. HTTP kısıtlarını aşma; yalnız kamuya açık HTML ve elle kontrol kullan.
- Fiyat testleri ayrı veritabanında, yalnız gerçek 2026 varyantlarıyla yürür; simüle kullanıcı teyitlerini gerçek doğrulanmış pilot fiyat sayısına dahil etme. Zamanlayıcı veya katalog çapında tarama ekleme.
