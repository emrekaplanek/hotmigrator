> Tarihsel belge: 20–21 Aralık 2026 itibarıyla yeni sihirbaz Fandom okumaz. Güncel 1968–2027 diecastDb kurulumu ve eski kayıtların güvenli geçişi için [DIECAST-MIGRATION.md](DIECAST-MIGRATION.md) okuyun. Aşağıdaki eski kaynak kapsamını yeni kurulum talimatı olarak kullanmayın.

# Fandom 2010–2014 ve taşınabilir 2010–2027 kurulum

## Kaynak ve erişim

Ana kaynak Hot Wheels Wiki (`hotwheels.fandom.com`). Normal HTML sayfaları bu Mac'te HTTP 403 döndürürken herkese açık **MediaWiki Action API** `action=parse`, `page`, `prop=text|revid` istekleri HTTP 200 döndürüyor. Uygulama API'yi kullanır; tarayıcı çerezi, oturum anahtarı, CAPTCHA çözümü, proxy veya sahte tarayıcı kimliği kullanmaz. API 403/429 verirse işlem durur. API belgesi: https://www.mediawiki.org/wiki/API:Parsing_wikitext

Kaynak yanıtları `.fandom-cache/` altında atomik dosyalarla saklanır ve Git dışında kalır. Varsayılan kurulum `FandomClient.Sources` içindeki **26 doğrulanmış revizyonu `oldid` ile ister**; yeni bilgisayar da aynı temel veri sürümünü alır. Önbelleğin revizyonu doğrulanır; bozuk/farklı revizyon tekrar indirilir. Sihirbaz doğrulanmış temel revizyonları kullanır. Yeni revizyon incelemesi geliştirici API'sindeki `refresh: true` seçeneğiyle ayrı yapılabilir; ana ekranda önbellek/teknik ayar kutusu yoktur. Önbellekte hata yanıtı saklanmaz; sıfır geçerli kayda düşen bir kaynak SQL kaydını engeller.

## Kategori ve seri kapsamı

`FandomClient.Sources` genişletilebilir açık kaynak listesidir:

| Katalog grubu | Kaynak sayfaları |
|---|---|
| Mainline | List of 2010, 2011, 2012, 2013, 2014 Hot Wheels |
| Premium | 2010/2011 Hot Wheels Garage, Dragstrip Demons, Speed Machines (2010 ve sayfanın 2013 tablosu), Hot Wheels Delivery, Vintage Racing Series (2011), Hot Wheels Racing Series (2012), Nostalgic Brands, 2012/2013 Hot Wheels Boulevard, 2013/2014 Pop Culture, 2013 Retro Entertainment, 2014 Hot Wheels Entertainment |
| Silver Series | The Hot Ones (2011/2012), Flying Customs (2013), Cool Classics (2013/2014), Fast & Furious (2013/2014), Cars of the Decades (2011/2012), Batman Vehicles Then and Now (2012), HW Road Trippin' (2014) |

**Silver Series burada mevcut uygulamanın uyumluluk grubudur.** Eski ürünlerin o yıllarda bu adla satıldığı iddia edilmez. Özgün seri adı `series_name`, kaynak açıklamaları `source_tracking.file_metadata.source_columns` içinde kalır. Bu kaynak listesinde 2010 için doğrulanmış Silver satırı yoktur; tahmini kayıt üretilmez. Kapsam Mainline ve listelenen özel serilerdir; tüm bölgesel sürümlerin, promosyonların ve her serinin eksiksiz olduğu varsayılmaz.

Yıl tablo sütunundan, en yakın üst yıl başlığından veya açıkça belirlenmiş yıl sayfasından alınır. Alt tema başlığı üst yıl bilgisini silmez. 2010–2014 dışında kalan/belirsiz yıllar kapsam dışı sayılır. 2015–2027 kayıtlarını Fandom verileriyle değiştirmek bu sürümün kapsamı dışındadır.

## Şema, kimlikler ve tekrar çalıştırma

Yeni tablo/sütun/index migration'ı yoktur. Mevcut `catalog_variants`, `catalog jsonb`, `source_tracking jsonb` ve `(source_repository,source_path,source_id)` kaynak anahtarı kullanılır. Fandom kaynağı `hotwheels.fandom.com`, commit alanı sayfa revizyon numarası, URL alanı `?oldid=` ile kaynak revizyonudur.

SKU tekil anahtar değildir. Kaynak satırının yılı, kategorisi, açıklama sütunları ve fotoğraf dosya kimliklerinden deterministik kaynak ID üretilir. Farklı renk/jant/paket/not/fotoğraf içeren satırlar ihtiyatlı biçimde ayrı tutulur; fiziksel olarak aynı varyant oldukları tahminle birleştirilmez. Fotoğraf URL'sinin thumbnail/revizyon eki kimliği etkilemez. Kaynak sayfaları arasında otomatik birleştirme yoktur. Kaynak açıklaması veya fotoğraf dosya adı gerçekten değişirse yeni aday doğabilir; ileride yapılacak zenginleştirmede bunlar inceleme gerektirir.

**2010–2027 kurulumu INSERT-only çalışır.** Önceden var olan satırların `variant_id`, içerik ve `imported_at` alanları dahi güncellenmez. İkinci çalıştırma aynı kaynak kayıtlarını atlar. Yeni kayıtlar tek transaction ile eklenir; hata/iptalde geri alınır. Önceki sabit snapshot upsert komutları CLI'de korunmuştur. Kaynakta olmayan onaylı alanlar JSON null, fotoğraf yoksa boş dizi olur. Bilinmeyen renk, ölçek, marka veya ülke tahmin edilmez; ertelenmiş alanlar katalog projeksiyonuna eklenmez.

Yeni makinede sıfırdan kurulum yeni yerel Guid üretir. **Mevcut HotCollect kullanıcıları/koleksiyonları taşınacaksa önce tam PostgreSQL yedeğini boş hedefe geri yükleyin.** Yalnız kod çekmek veriyi veya aynı kimlikleri taşımaz. Fotoğraf arşivi başka kimliklerle taşınmışsa senkronizasyon aynı URL'leri yeni yerel kimliklerle yeniden eşler; aynı isim/SKU ile kimlik aktarımı yapılmaz.

## Fotoğraf ve HotCollect bağlantısı

`scripts/setup-catalog.py` mevcut `.env`/volume'u korur; PostgreSQL'i açar, tüm kaynakları doğrulayıp yalnız eksik kayıtları ekler, gerekirse `npm ci` yapar ve CDN Compose servislerini açar. İndirici en fazla 20 paralel iş yürütür. Aynı arşivde çalışan indirici varsa ikinci iş açılmaz; katalog hazırlandıktan sonra sihirbazın Fotoğraflar adımından devam edilir.

Yalnız FindMyHW ve Fandom'un `static.wikia.nocookie.net/hotwheels/images/` adresleri kabul edilir. Gerçek otomobil fotoğrafı sütunu (`Real Car`) katalog minyatür fotoğrafı yerine alınmaz. Loose/carded sütunları ayrı URL'ler olarak korunur. JPEG/PNG dosyaları doğrulanır ve metadata taşınmadan WebP'ye dönüştürülür. Önceden inmiş WebP'nin baytları ve içerik hash'i değişmez. Yönlendirme, erişim reddi ve hız sınırında durma davranışı korunur.

`cdn/.env` içindeki isteğe bağlı `IMAGE_ROOT` hem Docker hem Node için aynıdır; varsayılan `cdn/data`. `public/` fotoğrafları, `photos.sqlite` URL/variant eşlemelerini tutar. Sırlar/SQLite/yedek/indirilen fotoğraflar Git'e eklenmez. Fotoğraf bağlantısı bulunması yeniden kullanım izninin doğrulandığı anlamına gelmez; kaynak ve fotoğraf bazındaki hak bilgileri korunmalıdır.

HotCollect aynı PostgreSQL'i kullanmalıdır (`public.catalog_variants`). HotCollect deposunun özel `.env` dosyasında:

```dotenv
# macOS / Linux
COMPOSE_FILE=compose.yaml:compose.images.yaml
HOTMIGRATOR_IMAGES=../hotmigrator/cdn/data
```

Windows'ta `COMPOSE_FILE=compose.yaml;compose.images.yaml` kullanın. Özel `IMAGE_ROOT` kullanıyorsanız `HOTMIGRATOR_IMAGES` aynı kökü göstermelidir. HotCollect deposundan `docker compose up -d --build --no-deps --wait app` çalıştırın; mevcut özel ayarları ve OAuth sırlarını koruyun. Arşiv salt okunur bağlanır; uygulama `host.docker.internal:8097` üzerinden CDN'e ulaşır. HotCollect görsel indeksini 30 saniyede bir yeniler; yeni Fandom satırları aynı `variant_id` eşlemesiyle görünür. Google OAuth/oturum kurulumu HotCollect README'sindeki ayrı adımdır.

## Masaüstü sihirbazı

Uygulama tek bir başlangıç ekranında açılır. **Başla · kaynakları oku** verileri yalnız önizler; ardından **Veri ve fotoğrafları hazırla** mevcut kayıtları koruyarak kataloğu kaydeder ve fotoğraf servisini hazırlar. Katalog önizlemesi ikinci kez indirilmez. Fotoğraf hazırlığı başarısızsa **Fotoğrafları hazırla** ile yalnız o adım tekrarlanır; katalog yeniden kaydedilmez. Kaynaklar ve gerçek kayıt konumları bütün adımlarda sabittir. Kayıt arama/JSON ayrıntıları isteğe bağlı **Kayıtları incele** alanındadır. Tamamlanan indirmede devam/duraklat/tekrar düğmeleri gizlenir; klasörü açma düğmesi kalır.

## Kaynak siteden tekrar indirmeden başka bilgisayara taşıma

Kaynak sitenin bir ağ/IP için erişimi reddetmesi, önceden hazırlanmış yerel katalog ve arşivin taşınmasını engellemez. İki parçayı birlikte taşıyın:

1. **Güncel tam PostgreSQL yedeği:** `public.catalog_variants` ile birlikte `hotcollect` şemasını ve kullanıcı kayıtlarını içeren `pg_dump -Fc` yedeği. Fandom aktarımından önce alınan 8.587 kayıtlık eski yedek yerine 11.979 kaydı içeren güncel yedek kullanılmalı. Aynı kalıcı `variant_id` değerleri bu yedekle korunur.
2. **Fotoğraf arşivinin tamamı:** varsayılan `cdn/data/` klasörü veya özel `IMAGE_ROOT`. `public/` ile **`photos.sqlite`** beraber taşınmalı; varsa `photos.sqlite-wal` ve `photos.sqlite-shm` dosyaları da aynı dizinde korunmalı. Yalnız `.webp` dosyalarını kopyalamak eşleme için yeterli değildir. Kopyalama sırasında indirici durmuş olmalı.

Hedefte veritabanı yedeğini **boş veritabanına** geri yükleyin; mevcut kullanıcı verisini silmeyin veya üzerine zorla geri yükleme yapmayın. Arşivi hedef `IMAGE_ROOT` dizinine yerleştirip CDN servislerini açın ve HotCollect'in `HOTMIGRATOR_IMAGES` ayarını bu dizine yönlendirin. Tam PostgreSQL taşıma komutları HotCollect README'sindeki **3B** adımındadır; yedek checksum'u ve kaynak/hedef kayıt/kimlik özetleri karşılaştırılmalıdır.

Geri yüklenen kurulumda yeniden katalog importu veya kaynak siteden fotoğraf indirme gerekmez. HotMigrator başlangıç ekranındaki **Fotoğraf durumunu görüntüle** yalnız yerel durumu açar. HotCollect yerel PostgreSQL ve CDN'den okur. Google girişi ve ilk Git/npm/Docker kurulumu gibi işlemler yine internet gerektirebilir; kaynak fotoğraf sunucusuna erişim gerekmez. Veritabanı yedeği, arşiv ve özel `.env` ayarları GitHub'a gönderilmez.

## Komutlar ve testler

```sh
python3 scripts/setup-catalog.py
python3 scripts/run-local.py
python3 scripts/run-cli.py --all-years inspect
python3 scripts/run-cli.py --all-years import --yes
python3 scripts/run-cli.py --docker --all-years inspect
dotnet run --project src/HotMigrator.Cli -- fandom inspect
python3 scripts/test-postgres.py
node --test cdn/worker.test.mjs cdn/image-codec.test.mjs
```

Windows'ta `python` kullanın. .NET SDK `PATH` üzerinde olmalı veya `DOTNET_CMD` ile seçilmeli. Docker CLI imajını yeni koddan `docker compose build cli` ile oluşturun. SQL testleri yalnız ayrı `hotmigrator_test` veritabanına yönlendirilir; gerçek kullanıcı kataloğuna yönlendirilmez.
