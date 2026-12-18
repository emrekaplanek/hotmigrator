# HotMigrator — Codex çalışma devri

Bu repo HotCollect'ten bağımsız katalog çekme masaüstü uygulamasıdır. C# / .NET 10, Avalonia 12.2.1, Docker Compose üzerinde PostgreSQL 17 kullanır. Ana HotCollect reposuna dokunma. Piyasa değerlemesi, Showcase, scraper ve canlı API entegrasyonu kapsam dışıdır.

Grafiksiz sunucu için `src/HotMigrator.Cli`, ortak veri kodu için `src/HotMigrator.Core` vardır. Masaüstü ve CLI aynı Core projesini kullanır; kaynak modelini iki yerde çoğaltma. Sunucu kurulumu ve komutları için `docs/SERVER.md` oku. CLI'ye Avalonia/Skia bağımlılığı ekleme.

## Önce oku

1. `README.md`
2. `docs/LOCAL-SETUP.md` — yeni bilgisayarda kurulum, test, iki bilgisayar arasında devam etme ve veri taşıma
   - Evde hazır yedek kullanılacak: `docs/RESTORE-BACKUP.md`. ZIP'i kullanıcı Drive'dan sağlar; Git'te yoktur. Önce checksum'u ve boş hedefi kontrol et, yedeği geri yükleyip ID parmak izini doğrula. Yedek sağlanmadan aynı kimlikleri koruyormuş gibi sıfırdan katalog üretme.
3. `docs/DATA-MODEL.md` — tam kaynak modeli ve onaylanan alanlar
4. `docs/SOURCES.md`, `docs/EXAMPLES.md`, `docs/VALIDATION.md`
5. `compose.yaml`, `global.json`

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

Masaüstü uygulamasının SQL hedefi `localhost:54329 / hotmigrator` olur; parola yalnız uygulama sürecine `HOTMIGRATOR_DB` üzerinden aktarılır. Masaüstü tek kurulum sihirbazıdır: Başlangıç → Kaynakları okuma → Kataloğu hazırlama → Fotoğraflar. Önce kaynakları okuma/önizleme ve görünür kaynak/kayıt konumlarını kontrol et. Ayrı onay kutuları veya eski snapshot/SQL sekmeleri ekleme. Kataloğa yazmadan önce kullanılacak veritabanını açıkça belirt. Headless testi gerçek grafik oturumu doğrulaması sayma.

Veriyi korumak için `docker compose stop` kullan; `docker compose down -v` çalıştırma. Kayıt silme özelliği ekleme.

## Veri değişmezleri

- Kullanıcının onayladığı ek kaynak: Fandom MediaWiki API, yalnız 2010–2014. `docs/FANDOM.md` ve `FandomClient.Sources` kapsamını izle. `catalog import --yes`/2010–2027 Kurulum INSERT-only; mevcut kayıtları/kimlikleri/tarihleri güncelleme. Yeni şema ekleme. Silver eski seriler için uyumluluk grubudur, SQL'de mevcut `Silver Series` değerini kullan. 2015–2027 Fandom zenginleştirmesi henüz uygulanmaz.

- Sabit kaynak commit'i: `3528f69990f948099944a7bccf1050f7afce99fc`; 2015–2027, 39 dosya, 8587 satır (5544 Mainline, 1717 Premium, 1326 Silver). 2027 kısmi. Yeni kaynak veya commit'e kendiliğinden geçme.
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
