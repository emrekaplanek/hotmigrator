# HotCollect için yerel görsel servisi

2010–2027 tek hazırlık akışı: repo kökünden `python3 scripts/setup-catalog.py` veya masaüstünde kurulum sihirbazı. Fandom JPEG/PNG/WebP fotoğrafları da aynı `public/*.webp` ve `photos.sqlite` eşlemesini kullanır. Ayrıntılar: [Fandom ve taşınabilir kurulum](../docs/FANDOM.md).

Docker Compose v2, Linux konteynerleri, Python 3 ve Node.js 24 kullanın. Kurulum için .NET gerekmez. Komutları `hotmigrator` adlı depo klasöründen başlatın. Windows'ta gerekirse `python3` yerine `py -3` kullanın.

## 1. PostgreSQL 17

Mevcut araç kimliklerini korumak için [yedek rehberinin](../docs/RESTORE-BACKUP.md) ilk beş adımını uygulayın. Yedek yoksa kullanıcıdan isteyin. Boş veritabanına yeniden import farklı kimlikler üretir. Mevcut kurulumu açmak için aşağıdaki komutlar yeterlidir.

```sh
python3 scripts/init-local.py
docker compose up -d --wait db
docker compose exec -T db psql -U hotmigrator -d hotmigrator -c "SELECT count(*) FROM catalog_variants;"
```

Beklenen katalog 8.587 satırdır. PostgreSQL yalnızca 127.0.0.1:54329 üzerinden yayımlanır. İndirici Docker üzerinden `hotmigrator-db-1` konteynerini okur. Compose proje adını değiştirmeyin. Parolayı ve volume'u koruyun.

## 2. NGINX ve Varnish

Varsayılan depolama klasörü `cdn/data` olur. Başka bir disk için ilk çalıştırmadan önce **cdn/.env** dosyasında `IMAGE_ROOT=D:/HotMigratorImages` gibi mutlak bir yol belirleyin. Kök dizindeki PostgreSQL .env dosyasını değiştirmeyin. Eski makineden taşıyorsanız indirme durmuşken public klasörünü ve photos.sqlite dosyasını varsa WAL ve SHM dosyalarıyla birlikte aynı dizine kopyalayın. Bunlar Git'te bulunmaz.

```sh
cd cdn
npm ci
docker compose up -d
docker compose ps
```

### Masaüstünden yönetim

[Uygulamayı açın](../docs/LOCAL-SETUP.md). Yeni kurulumda **Başla · kaynakları oku**, ardından **Veri ve fotoğrafları hazırla** ile ilerleyin. Mevcut kurulumda **Fotoğraf durumunu görüntüle** doğrudan Fotoğraflar adımını açar. Durum üç saniyede bir yenilenir. Ayrı izin/onay kutusu yoktur; veri önizlemesi indirme başlatmaz.

- **İndirmeyi başlat / Kaldığı yerden devam et** geçerli dosyaları atlar, eksikleri ve hataları işler.
- **Duraklat** mevcut dosyanın işlenmesini bekler. Pencereyi kapatmak indirmeyi durdurmaz.
- **Hatalıları yeniden dene** yalnızca hata kaydı olan adreslere gider. HTTP 403 durumunda önce erişim iznini doğrulayın.
- **İndirme konumuna git** fotoğrafların kaydedildiği `public` klasörünü açar; `IMAGE_ROOT` ayarını da izler.

İndirici aynı anda en fazla 20 fotoğraf işler; istekler arasında sabit bekleme yoktur. Duraklatıldığında yeni istek başlatmaz ve devam eden dosyaların işlenmesini bekler. Erişim reddi veya hız sınırı yanıtında da yeni istekler durur; devam eden işler bitmeden indirme kilidi bırakılmaz.

Terminalde eşdeğer komutlar cdn klasöründe `node sync.mjs` ve `node sync.mjs --retry` olur. Terminalden başlatılan güncel sürüm de Fotoğraflar adımından duraklatılabilir. Aynı depolama alanında ikinci indirmeyi SQLite kilidi engeller. Önceki sürümün kilitsiz işi hâlâ çalışıyorsa bitmesini bekleyin.

Yalnızca indirme izniniz olan katalogda çalıştırın. Görsellerin yeniden kullanım hakları doğrulanmadı. Tek bir indirme işlemi çalıştırın. Kesintiden sonra aynı komut sağlam dosyaları atlar ve eksikleri yeniden dener. Erişim reddi, yönlendirme veya hız sınırında durur. Yeniden denemeden önce sağlayıcının koşullarını ve bekleme süresini kontrol edin. Docker yeniden başlayınca indirici kendiliğinden başlamaz.

## 3. Kontrol ve eşleme

[Durum](http://127.0.0.1:8097/status.json) ilk senkronizasyondan sonra açılır. Her 5 başarıda yaklaşık bir kez güncellenir. `ready` doğrulanan URL, `files` benzersiz içerik, `failed` hata sayısıdır. Tam kapsam için ready ve total eşit, failed sıfır olmalıdır.

İkinci terminalde cdn klasöründe çalıştırın.

```sh
node verify.mjs
node verify.mjs --export > mapping.jsonl
```

İlk komut hazır dosyaları HTTP ile okuyup SHA-256 değerlerini ve iki Varnish düğümüne dağılımı denetler. İkinci komut yerel SQLite eşlemesini dışa aktarır. Her satırda variant_id, 1 tabanlı sıra, özgün URL, yol, hata ve yerel adres bulunur. Henüz inmeyenlerde local null olur. Bu dosyayı paylaşmayın.

NGINX yönlendiricisi yalnızca 127.0.0.1:8097 üzerinde dinler. İki Varnish düğümü ve salt okunur NGINX kaynağı aynı makinededir. Diğer konteynerlerde 127.0.0.1 o konteynerin kendisidir. HotCollect bağlantısı ayrı yapılandırılır. Servisleri durdurmak için ilgili Compose klasöründe `docker compose stop` kullanın.
