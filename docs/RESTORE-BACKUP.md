# Evde hazır veritabanı yedeğinden kurulum

Bu işlem mevcut Mac'in `hotmigrator` kataloğunu bütün kalıcı `variant_id` değerleriyle yeni bilgisayara taşır. Snapshot'ı yeniden indirip boş veritabanına kaydetmek yerine hazır yedeği geri yükle.

Grafiksiz sunucuda da aynı yedek/SQL adımları geçerlidir. Son aşamadaki masaüstünü açma adımı yerine [SERVER.md](SERVER.md) dosyasındaki CLI komutlarını kullan. Daha önce verilen ZIP içindeki `RESTORE.md`, paket oluşturulduğu tarihteki kopyadır; güncel sunucu talimatları bu repodadır.

## Yedek paketi

14 Aralık 2026'da hazırlanan `hotmigrator-home-20261214T113353505390Z.zip` paketi şu dizini içerir:

```text
home-transfer/
  hotmigrator.dump
  hotmigrator.dump.sha256
  manifest.json
  RESTORE.md
```

- Kaynak: PostgreSQL 17.12, `hotmigrator` veritabanı.
- Biçim: PostgreSQL custom archive (`pg_dump -Fc`); `pg_restore` ile açılır.
- 8587 kayıt, 8587 ayrı kalıcı ID, 39 kaynak dosya.
- Dump SHA-256: `09fce7ac9332045b6d3b9e41f86e129114974f609222222b90be131a285ebe0e`.
- Kalıcı ID listesi MD5: `75bfec180d319eb437a24dfee74f2c0a` (kimlik eşleşmesini kontrol etmek için).
- Paket alınırken ayrı bir veritabanına gerçek geri yükleme yapıldı; tüm katalog satırları ve ID'ler kaynakla birebir eşleşti. Bu doğrulama ev bilgisayarında henüz yapılmış değildir.
- Parola, `.env` dosyası ve PostgreSQL rol parolaları dahil değildir. Evde ayrı bir yerel parola oluşturulur.
- Yedek GitHub'da bulunmaz. Kullanıcının Drive'a koyduğu ZIP'i indir. Güncel başka bir paket kullanılıyorsa onun `manifest.json` ve checksum değerlerini esas al.

## 1. Repo ve dosyalar

Git, .NET 10 SDK, Python 3 ve çalışan Docker/Compose gerekli. Mimari ve ayrıntılı kurulum için `docs/LOCAL-SETUP.md` dosyasını oku. Repo yoksa:

```sh
git clone https://github.com/emrekaplanek/hotmigrator.git
cd hotmigrator
```

Repo zaten varsa önce `git status --short --branch` ile yerel çalışmaları koru; temiz çalışma ağacında `git pull --ff-only origin main` kullan.

ZIP'i repo kökündeki `backups` dizinine aç. Sonuç **`backups/home-transfer/hotmigrator.dump`** olmalı. `backups` yoksa oluştur. İç içe iki `home-transfer` dizini oluşmadığından emin ol. Drive'dan indirilen ZIP'i ve yedeği Git'e ekleme.

## 2. Yedek bütünlüğünü doğrula

Repo kökünde, macOS/Linux/Windows için aynı Python kodu:

```sh
python3 -c "from pathlib import Path; import hashlib,json; p=Path('backups/home-transfer'); m=json.loads((p/'manifest.json').read_text()); actual=hashlib.sha256((p/'hotmigrator.dump').read_bytes()).hexdigest(); expected=(p/'hotmigrator.dump.sha256').read_text().split()[0]; assert actual == expected == m['dump_sha256'], 'Yedek checksum uyusmuyor'; print('SHA-256 OK')"
```

Windows'ta `python3` yerine `python` kullan. Bu belirli pakette hesaplanan değer yukarıdaki dump SHA-256 değeriyle de aynı olmalı. Kontrol başarısızsa geri yüklemeyi başlatma; dosyayı tekrar indir.

## 3. Yeni yerel parolayla PostgreSQL'i aç

```sh
python3 scripts/init-local.py
docker compose up -d --wait
docker compose ps
```

Script mevcut `.env` dosyasını korur. `.env` yok fakat mevcut volume varsa durur; o volume'un parolasını çözmeden yeni parola üretme. Eski Mac'in parolasına gerek yoktur: yeni/boş volume bu bilgisayarın `.env` parolasıyla başlatılır. Varsayılan proje adı `hotmigrator` içindir; özel Compose proje adı/volume/context kullanılmışsa önce bunları incele.

**Uygulamadan henüz SQL'e snapshot kaydetme.** Önce hedefin boş olduğunu doğrula:

```sh
docker compose exec -T db psql -X -U hotmigrator -d hotmigrator -v ON_ERROR_STOP=1 -c "SELECT tablename FROM pg_tables WHERE schemaname='public';"
```

Sonuç **0 satır** olmalı. Tablo varsa dur: `DROP`, `TRUNCATE`, `pg_restore --clean`, volume silme veya mevcut veri üzerine zorla yükleme yapma. Ayrı boş hedef/yedek planını kullanıcıyla netleştir.

## 4. Hazır kataloğu geri yükle

Hedef: **bu bilgisayarın yerel Compose servisindeki `hotmigrator` veritabanı**. Host bağlantısı `localhost:54329`, kullanıcı `hotmigrator`.

```sh
docker compose cp backups/home-transfer/hotmigrator.dump db:/tmp/hotmigrator-home-import.dump
docker compose exec -T db pg_restore -U hotmigrator -d hotmigrator --single-transaction --exit-on-error --no-owner --no-privileges /tmp/hotmigrator-home-import.dump
```

Bu komutların başarıyla bitmesini bekle. Tek transaction kullanılır; hata halinde kısmi yükleme commit edilmez. Parola komut satırına yazılmaz. macOS, Windows PowerShell ve Linux'ta aynı Docker komutları kullanılabilir; binary dosya shell yönlendirmesiyle taşınmaz.

## 5. Veriyi ve kalıcı kimlikleri kontrol et

```sh
docker compose exec -T db psql -X -U hotmigrator -d hotmigrator -v ON_ERROR_STOP=1 -c "SELECT count(*) AS rows, count(DISTINCT variant_id) AS variant_ids, count(DISTINCT source_path) AS files, md5(string_agg(variant_id::text, E'\n' ORDER BY variant_id)) AS variant_id_md5 FROM public.catalog_variants;"
```

Bu pakette beklenen: **8587 / 8587 / 39 / `75bfec180d319eb437a24dfee74f2c0a`**. ID listesi parmak izi `manifest.json` içindeki `catalog.variant_id_md5` ile de eşleşmeli.

```sh
docker compose exec -T db psql -X -U hotmigrator -d hotmigrator -c "SELECT source_id, catalog->>'wheel_types' AS wheels, catalog->'mainline_index' AS mainline_index, catalog->>'series_index' AS series_index FROM public.catalog_variants WHERE source_id IN ('CFH97_1','CFH97_2','HYX26_1') ORDER BY source_id;"
```

CFH97 kayıtları iki ayrı jant varyantı kalmalı. HYX26 kaydında `mainline_index` JSON null ve `series_index` `2/10` olmalı. Başarısız kontrolde veriyi silme veya yeni importla sorunu gizleme; sonucu raporla.

## 6. Uygulamaya bağlan

```sh
dotnet build src/HotMigrator
python3 scripts/test-postgres.py
python3 scripts/run-local.py
```

SQL testleri ayrı `hotmigrator_test` veritabanına yazar; geri yüklenen `hotmigrator` kataloğunu hedeflemez. DBeaver'da host `localhost`, port `54329`, database/username `hotmigrator`, password **bu bilgisayarın** `.env` dosyasındaki değerdir.

Uygulama mevcut SQL kataloğunu başlangıçta okuyup listelemez: liste ekranı “Snapshot'ı incele” ile sabit JSON kaynağından doldurulur. Geri yüklenen kayıtlar SQL tüketicileri ve DBeaver için hemen hazırdır; uygulamadan tekrar “kaydet” yapmak zorunlu değildir. Snapshot inceleme SQL'e yazmaz; ileride yeniden kaydetmek mevcut kaynak eşlemesine ait kalıcı ID'leri korur.

Durdurmak için `docker compose stop` kullan. `docker compose down -v` çalıştırma. Kurulum, build/test ve veri doğrulama sonucunu yeni bilgisayarın kendi sonucu olarak raporla.
