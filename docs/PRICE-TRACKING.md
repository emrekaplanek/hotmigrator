# Fiyat Takibi — 2026 pilotu

18 Aralık 2026, yerel macOS üzerinde doğrulandı. Bu ekran yalnız HotMigrator’a aittir. HotCollect, katalog aktarım servisleri ve fotoğraf indirme akışı değiştirilmedi. Menüde Katalog ve fotoğraflar / Fiyat Takibi birbirinden ayrıdır.

## Başlatma

.NET 10 SDK, Python 3, Docker Compose ve mevcut katalog veritabanı gerekir. Yeni makinede kalıcı kimlikleri korumak için önce mevcut katalog yedeğini [geri yükleyin](RESTORE-BACKUP.md). Bu pilot katalog oluşturmaz veya kaynak kataloğa fiyat alanı eklemez.

```sh
docker compose up -d --wait
python3 scripts/price-pilot.py prepare
python3 scripts/price-pilot.py run
```

Windows’ta `python3` yerine `python` kullanılabilir. SDK PATH üzerinde değilse `DOTNET_CMD` seçilebilir. Parolalar Compose ayarlarından yalnız çocuk sürecin ortamına aktarılır; ekrana basılmaz. `prepare`, en fazla 20 gerçek `release_year=2026` kaydını kaynak kataloğa salt okunur bağlanarak seçer. Pilot için seçilmiş 17 kaydın kaynak kimlikleri fixture dosyasında bulunur. Aynı **kalıcı variant_id** ile ayrı `hotmigrator_prices_test.public.catalog_variants` kopyası oluşturulur. Fixture, canlı kaynak yerine geçirilmez; katalogda bulunamayan kayıt üretilmez. Yeniden prepare mevcut kopyayı veya geçmişi değiştirmez.

Fiyat bölümü `HOTMIGRATOR_PRICE_DB` kullanır. Normal masaüstü başlatıcısında bu değer yoksa `HOTMIGRATOR_DB` bağlantısının yalnız sunucu/kimlik bilgileri alınır, veritabanı adı **bağlanmadan önce** `hotmigrator_prices_test` olarak değiştirilir. Böylece prepare sonrası normal ana menüden de açılır; canlı katalog bağlantısıyla fiyat sorgusu/yazımı yapılmaz. `PriceStore`, yalnız localhost/127.0.0.1 üzerinde `hotmigrator_prices_local` veya `hotmigrator_prices_test*` veritabanlarını kabul eder. Canlı `hotmigrator` hedefi açıkça reddedilir. Şema kurulumu yalnız `prepare` içindeki açık `init` adımıyla yapılır; normal pencere açılışı şema oluşturmaz.

Pilot sonuçlarını başka makineye taşımak için katalog yedeğine ek olarak **ayrı fiyat veritabanının da** PostgreSQL yedeğini taşıyın; yalnız Git veya tekrar prepare fiyat geçmişini taşımaz. Hedefi ve kimlikleri kontrol ederek boş hedefe geri yükleyin. `.env`, yedekler, `.price-pilot/`, ham araştırma HTML’i ve build çıktıları Git’e dahil edilmez. Kayıt silme ve zamanlayıcı yoktur.

## Otomatik kaynak fiyatları — normal kullanım

Varsayılan görünüm **Kaynak fiyatları · aday**. Araçları işaretleyip Kaynak ara’ya basın; kamuya açık sayfalardan okunabilen TL/USD tutarları tabloya otomatik gelir. Form doldurmak veya kaynak onaylamak gerekmez. Araç adı/seri/kod/varyant bilgileri mevcut 2026 kataloğundan okunur; kaynakta eksik alanları sizin yeniden yazmanız istenmez.

Fiyat sütunları **kaynak adayı** olarak etiketlidir; bu tutarlar doğrulanmış varyant fiyatı veya gerçekleşmiş satış değildir. Tek adayda kaynak tutarı, birden fazla adayda fiyat aralığı ve aday sayısı gösterilir. İlk/en ucuz aday bağlanmaz. Bilinen set/lot/kartonetsiz veya açıkça stokta olmayan teklifler bu özetin dışında kalır; bilinmeyen kimlik/ambalaj bilgileri doğrulanmış hale getirilmez. Eski veya kaynak hatası olan veri eski olarak işaretlenir, kaynak gözlem tarihi ve bağlantıları görünür.

Araç/pazar/aday seçince katalog bilgileri ile kaynaktan okunan bilgileri salt okunur karşılaştırabilirsiniz. Kaynakta olmayan alanlar **kaynakta yok** olarak gösterilir. Normal görünümde manuel form, onay düğmeleri ve onaylı kaynak yenilemesi gizlidir.

Tam doğrulanmış fiyat gerektiğinde görünümü **Onaylı fiyatlar** olarak değiştirin; buradaki fiyatlar ve durumlar önceki sıkı eşleşme kurallarını kullanır. Aday fiyatı göstermek SQL onayı veya fiyat geçmişi gözlemi oluşturmaz. Onaylı sütunlar bilinmeyen fiyatlarda boş kalır. Kalıcı katalog ve şema değiştirilmedi; bu ek görünüm yalnız mevcut fiyat adaylarını okur.

## Onaylı fiyatlar için isteğe bağlı ekran akışı

1. Ana menüden Fiyat Takibi’ni açın; hedef veritabanı ve 2026 kapsamı üstte görünür. Araç satırını seçmek ayrıntıları, kutucukları işaretlemek araştırılacak araçları belirler.
2. Bir veya daha fazla aracı işaretleyip Kaynak ara’ya basın. Yalnız seçilen en fazla 20 araç için TL ve USD ayrı aranır. Katalog aktarımı veya fotoğraf indirmesi çağrılmaz. İşlemi iptal et, tamamlanmamış ağ isteğini durdurur; tamamlanmış adaylar korunur.
3. Araç ve pazar seçin, bütün aday bağlantılarını inceleyin. İlk sonuç otomatik bağlanmaz; aynı koda sahip farklı araçlar kalıcı ID’leriyle ayrı kalır. Renk, jant, seri, katalog çıkış yılı, normal/Chase/TH/STH ve ambalaj koşulları ayrı doğrulanır.
4. Kamuya açık sayfa gerekli veriyi vermiyorsa Doğrulanmış kaynağı elle gir’i açın. Son işlem için Kaydet ve onayla kullanın; yalnız eksik bilgileri saklamak için Taslak kaydet vardır. Kaynak URL’sini, sayfada gerçekten gördüğünüz kimlik alanlarını ve kanıt notunu girin. Tutar bilinmiyorsa boş bırakın; araç kodu, renk, seri, yıl, nadirlik veya ambalaj bilinmiyorsa tahmin etmeyin. Mağaza için güncel stok kanıtı gerekir. Akakçe kullanırken önce DiecastTakip’te geçerli eşleşme olmadığını doğrulayın.
5. Onaylanamayan kaynakta bütün eksik/uyumsuz alanlar, kaynak kartının sabit uyarı alanında birlikte gösterilir. Kaynak bilgilerini tamamla, yalnız adayda gerçekten bulunan alanları forma taşır; eksikler ve doğrulanmamış ambalaj kutuları boş kalır. Kaynakta doğruladığınız bilgileri tamamlayın. Taslak kaydet yalnız Onay bekliyor oluşturur. Kaydet ve onayla, geçerli formu kaydedip aynı pazardaki kaynak ve fiyatı onaylar; ikinci onay istemez. Form açıkken Kaynağı onayla da formdaki güncel bilgileri kullanır. Eksik/uyumsuz kimlik, set/kartonetsiz/lot/koli/rastgele/koruma kabıyla paket, stok yokluğu veya boş tutar onayı engeller. Aynı URL elle yeniden incelenebilir: eski onay kaldırılıp tekrar onay bekler, fiyat geçmişi korunur. Otomatik arama reddedilmiş kaynağı yeniden açmaz.
6. Onaylı kaynakları yenile yalnız onaylı URL’leri kontrol eder. Ürün kimliği değişirse veya artık tam doğrulanamıyorsa yeni fiyat yazılmaz; tekrar onaya düşer. HTTP hatasında son geçerli tutar ve gözlem tarihi silinmez, eski olarak gösterilir. Stok yokluğu güncel mağaza teklifi sayılmaz. Fiyat geçmişini göster ile eski gözlemler görülebilir.

Her pazarın Onay bekliyor, Onaylı, Bulunamadı, Belirsiz ve Kaynak hatası durumları bağımsızdır. Türkiye sütunu mağaza teklifidir; gerçekleşmiş satış değildir. USD sütunu rehber değeridir; tekil satış kaydı değildir. TRY ve USD arasında kur dönüşümü yoktur. Gönderim bedeli için doğrulanmış alan bulunmadığından tutara varsayımsal kargo eklenmez; elle kontrolde kapsamını kanıt notunda belirtin.

## Kaynak erişimi ve sınırlar

| Kaynak | Doğrulanan erişim | Bu pilotta sınır |
|---|---|---|
| [HWPriceGuide](https://hwpriceguide.com/category/mainlines/) | Kamuya açık HTML arama ve ürün sayfaları; bazı sayfalarda gerçek rehber tutarı okunuyor | Kategori sayfasındaki Upgrade to View Price aşılmadı. Açık ürün sayfasında SKU, jant, ambalaj ve normal/Chase ayrımı çoğunlukla tam değil; otomatik fiyat onayı yapılmadı. |
| [DiecastTakip](https://diecasttakip.com/) | Kamuya açık sitemap üzerinden seçili SKU’ya ait ürün adresleri; ürünün AggregateOffer ve açık fiyat kartı | İlk HTML aramasının sorguya göre süzülmediği saptandı ve düzeltildi. Şimdi seçili SKU’ya ait ürün sayfasından açık TRY tutarı ve belirtilmiş stok okunur; katalog yılı/seri/jant/ambalaj doğrulanmadan onaylanmaz. |
| [Akakçe](https://www.akakce.com/) | Elle kontrol bağlantısı sunuluyor | Doğrudan otomatik okuma doğrulanmadı; otomatik adaptör varmış gibi sunulmuyor. Kullanıcı doğrulanmış URL/tutarı elle kaydedebilir. |

HTML erişiminde tanımlı User-Agent, en az bir saniye aralık, 18 saniye HTTP zaman aşımı ve 2 MB sınır vardır. Önce robots.txt okunur; doğrulanamazsa otomatik erişim durur. DiecastTakip `/api/` yolu kullanılmaz. HTTP 401/403/429, yönlendirme, CAPTCHA veya üyelik engeli aşılmaz. Çerez, giriş, tarayıcı taklidi ve özel API kullanılmaz. Kaynak linkleri yalnız belirtilen HTTPS alan adlarından kabul edilir.

Örneğin [2026 yeşil Civic rehber sayfasında](https://hwpriceguide.com/item/2026-mainlines-2018-honda-civic-type-r-metalflake-dark-green/) kamuya açık 3 USD görüldü; bu, katalogdaki aracın jant/ürün kodu/ambalajıyla tam eşleşme kanıtı değildir. Bu yüzden onaylı fiyat hanesi boş bırakıldı. Araştırmada Toyota Supra için birden fazla rehber adayı bulundu; ilk veya en ucuz sonuç bağlanmadı. Serinin “Collector Set” olması nedeniyle aynı JHW42 kodlu iki farklı araç kapsam dışı kontrol örneği olarak tutuldu, fiyat araştırması yapılmadı.

Önemli sınırlama: otomatik okuyucu eksik kimlik alanlarını önceden elle onaylanmış kayıttan kopyalayarak doldurmaz. Bu nedenle manuel tamamlama gerektiren bir URL’nin sonraki otomatik yenilemesi yeniden onay isteyebilir. Akakçe yenilemesi otomatik desteklenmediği için Kaynak hatası üretir ve son fiyatı korur; yeniden elle kontrol gerekir.

## İlk gerçek araştırma sonucu

17 gerçek katalog varyantı: 6 Mainline, 6 Silver Series, 5 Premium. 2026 filtresi yalnız `catalog.release_year` üzerinden uygulanır; araç adındaki 1993/2016/2018 gibi model yılları veya üretim/telif yılları filtre değildir.

| Doğrulanmış güncel sonuç | Araç sayısı |
|---|---:|
| Türkiye mağaza fiyatı · TL | 0 |
| Yurt dışı rehber fiyatı · USD | 0 |
| İkisi birden | 0 |

19 aday bağlantısı (18 HWPriceGuide, 1 DiecastTakip), 13 araçta en az bir aday bulundu. Hiçbiri tam varyant ve açılmamış kartonetli tekli ürün koşullarıyla doğrulanmadı. Aday tutarları gözlem geçmişine veya onaylı tablodaki fiyat hanesine yazılmadı. “Bulunamadı” ile “otomatik doğrulanamadı” aynı sayılmadı; sonuçlar Onay bekliyor / Belirsiz olarak saklandı. Aşağıdaki fiyat alanları bu nedenle boştur.

| Kod | Araç | Kategori | Ayrım | Aday bağlantısı | Onaylı TL | Onaylı USD |
|---|---|---|---|---:|---|---|
| JJH88 | 2018 HONDA CIVIC TYPE R | Mainline | Normal | 1 | — | — |
| JJK35 | Nissan Skyline GT-R (BNR34) | Mainline | Normal | 1 | — | — |
| JJK51 | '94 Toyota Supra | Mainline | Normal | 1 | — | — |
| JJK87 | 2018 Honda Civic Type R | Mainline | Normal | 1 | — | — |
| JJM05 | 2016 FORD GT RACE | Mainline | Treasure Hunt | 1 | — | — |
| JJM25 | '94 Toyota Supra | Mainline | Super Treasure Hunt | 1 | — | — |
| JHW34 | 2021 Toyota GR Supra | Premium | Normal | 0 | — | — |
| JHW42 | Meyers Manx | Premium | Normal | 0 | — | — |
| JHW42 | Toyota Land Cruiser FJ43 | Premium | Normal | 0 | — | — |
| JHW71 | 1995 Mazda RX-7 | Premium | Chase | 1 | — | — |
| JKF36 | LB-ER34 Super Silhouette Nissan Skyline | Premium | Chase | 1 | — | — |
| JKX20 | 1993 Honda Civic Coupé EX EJ1 | Silver Series | Normal | 0 | — | — |
| JKX23 | 1995 Mazda RX-7 | Silver Series | Normal | 1 | — | — |
| JKX24 | Toyota Supra | Silver Series | Normal | 7 | — | — |
| JKX56 | '15 Mazda MX-5 Miata | Silver Series | Normal | 1 | — | — |
| JKX58 | 12 Ford Fiesta | Silver Series | Normal | 1 | — | — |
| JKY10 | '06 Pontiac GTO | Silver Series | Normal | 1 | — | — |

## Veri modeli

`HotMigrator.Core/Prices/schema.sql` yalnız ayrı fiyat hedefinde şu tabloları oluşturur:

- `price_tracking.matches`: variant_id FK, pazar, kaynak URL’si, aday kanıt JSON’u, bağımsız onay/red durumu, onaylanan ürün kimliği özeti, kontrol zamanı ve açıklama. Aynı variant_id/pazar/URL tek eşleşmedir.
- `price_tracking.market_checks`: variant_id ve pazara göre son kontrolün durumu/zamanı; aday yokluğu veya ağ hatası da fiyat kaydından ayrı tutulur.
- `price_tracking.observations`: eşleşme ve variant_id FK, pazar, StoreOffer/GuideValue türü, TRY/USD para birimi, tutar, kaynak adı/URL, gözlem zamanı, Automatic/Manual yöntemi ve tekil observation_key.

Gözlem anahtarı eşleşme, ürün kimliği, aynı gözlem zamanı, tutar ve para biriminden türetilir. Aynı onay/gözlem tekrar işlenirse ikinci satır oluşmaz. Yeni zamandaki gerçek gözlem tarihçede ayrı tutulur. Onay ve gözlem yazımı tek transaction ve aday kilidiyle yapılır; arada değişen aday sessizce onaylanmaz. Araç kaydına fiyat sütunu eklenmez; mevcut şema ve kayıtlar değişmez.

## Doğrulama

```sh
python3 scripts/price-pilot.py test
# Mevcut sihirbazın bağımsız regresyonu:
dotnet test tests/HotMigrator.Tests --filter FullyQualifiedName~HotMigrator.Tests.DesktopTests
# Ağ isteği olmadan mevcut gerçek araştırma raporu:
python3 scripts/price-pilot.py report
# Ekrandaki seçili arama yerine yalnız bu 17 kayıt için elle başlatılan araştırma:
python3 scripts/price-pilot.py research
```

16 fiyat testi: gerçek 2026 kapsamı/kalıcı kimlikler; kamuya açık tutar ayrıştırma; varyant ve ambalaj reddi; kaynak URL/robots/canlı hedef koruması; idempotent geçmiş ve pazar ayrımı; kaynak hatası, kimlik değişimi ve stok yokluğunda son fiyatı koruma; yalnız onaylı URL yenileme; manuel tekrar inceleme; üç gerçek Avalonia kontrol akışı; eksik kanıtta belirgin uyarı → aday bilgilerini forma taşıma → elle tamamlama → yeniden onay ile fiyatın kaydedilmesi. Mevcut sihirbaz için ayrıca 4 regresyon testi çalıştırıldı. UI testleri gerçek düğme/alan olayları ve yerel fiyat veritabanı kullanır; kaynak HTTP hatası kontrollü sahte taşıyıcıyla üretilir.

Testlerde kullanılan araçlar gerçek 2026 katalog kayıtlarıdır. 3 USD açık rehber tutarı ve 10 Eylül 2026 tarihli Akakçe indeks kaydındaki 296,01 TL tarihsel tutar gerçek kaynak örnekleridir; testte kimlik/ambalaj/stok kullanıcı teyitleri **simüledir**. Eski TL tutarı güncel teklif değildir. Simüle onaylar rastgele isimli ayrı test şemalarına yazılır, gerçek araştırma sayısına katılmaz. Kaynak ve tarih bilgisi `tests/HotMigrator.Tests/Fixtures/Prices/provenance.json` içindedir.

macOS üzerinde yerel Avalonia penceresi açıldı; 17 kayıt, ayrı pazar seçimi, gerçek USD adayı ve eksik ürün kodu uyarısı gözlendi. Headless testler yerel pencere kontrolünün yerine sayılmadı. Windows/Linux yerel grafik doğrulaması yapılmadı. `.price-pilot/catalog-proof.json` hazırlık öncesi/sonrası canlı katalog parmak izinin eşit olduğunu kaydeder. Canlı veritabanında fiyat şeması oluşturulmadı.


## TL araması düzeltmesi — 18 Aralık 2026

DiecastTakip `/modeller/?q=...` sayfası sorguya göre süzülmüş HTML sunmuyordu; tarayıcıdaki arama istemci tarafında çalışıyordu. Önceki kod bu sayfayı arama sonucu sanıyordu. Ayrıca ürünler `AggregateOffer.lowPrice` yayınladığı halde okuyucu yalnız `offers.price` kabul ediyordu. İki eksik düzeltildi.

Kaynağın robots.txt içinde duyurduğu kamuya açık sitemap bir kez okunup önbelleğe alınır; yalnız seçili 2026 katalog araçlarının SKU’sunu tam belirteç olarak içeren en fazla 8 ürün URL’si araç başına kontrol edilir. Bütün ürün sayfaları taranmaz. Yasaklı `/api/` yolları çağrılmaz. Yeni `research-tl` komutu yalnız pilotun TL pazarını kontrol eder, USD eşleşmelerini yenilemez.

Fiyat yalnız ana ürünün eşleşen JSON-LD Product/AggregateOffer verisinden veya `.fiyat-kutu .buyuk-fiyat` alanından okunur. İkisi çelişirse tutar boş kalır. Grafik geçmişi/benzer ürün tutarları kullanılmaz. Ürün başlığında açık tek SKU varsa okunur; birden fazla kodda seçim yapılmaz. Stok yalnız ürünün kendi Mağaza alanından alınır. Takip başlangıcı veya araç model yılı katalog çıkış yılına çevrilmez. Kaynağın fiyat başlığındaki tarih kanıt notunda saklanır; gözlem zamanı sayfanın kontrol zamanıdır.

Gerçek ikinci kontrolde **4 araç için 6 TL fiyat adayı** bulundu. Onaylı TL/USD/ikisi sayıları yine **0/0/0**: tam varyant ve açılmamış kartonetli tekli koşulları birlikte doğrulanmadı. Üst kartlarda onaylı fiyat sayısı ile fiyat adayı bulunan araç sayısı ayrı yazılır.

| Katalog kodu | Açık sayfadaki TL adayı | Kaynak |
|---|---:|---|
| JJK87 · Civic | 337,50 TL | [DiecastTakip](https://diecasttakip.com/urun/hot-wheels-2018-honda-civic-type-r-yesil-1-64-jjk87-da23f9/) |
| JJK35 · Skyline | 827,10 TL | [DiecastTakip](https://diecasttakip.com/urun/hotwheels-nissan-skyline-gt-r-bnr34-jjk35-n521-3d9e68/) |
| JKX58 · Fiesta | 275 TL | [DiecastTakip](https://diecasttakip.com/urun/hot-wheels-silver-series-compact-kings-ford-fiesta-jkx58-358717/) |
| JKY10 · Pontiac | 260 / 270 / 399,90 TL | Üç farklı aday; seri/başlık farklılıkları var. İlk veya en düşük sonuç otomatik bağlanmadı. |

Bu tutarlar kaynakta görülen adaylardır; güncel tam varyant doğrulaması veya kullanıcı adına onay değildir. Akakçe’nin otomatik erişimi hâlâ doğrulanmadı, manuel kalır. İki yeni test, gerçek Civic HTML kesitiyle AggregateOffer/ana fiyat/stok okumasını ve çelişkide boş tutarı; sadece seçili SKU’ya ait ürün URL’sinin alınıp `/api/` veya süzülmeyen HTML araması çağrılmadığını doğrular. Ayrı test veritabanında son fiyat testleri **12/12** geçti.


## Elle onayı bitirme düzeltmesi

Elle kayıt eylemleri artık iki açık seçenektir: **Kaydet ve onayla** (ana düğme) ve **Taslak kaydet**. Ana düğme tüm alanları doğrulayıp kaynağı ve fiyatı aynı kullanıcı eylemi içinde onaylar, tablo/geçmişi yeniler ve formu kapatır. Taslak kaydı onaylanmış gibi sunulmaz; eksik alanların hepsi listelenir. Form açıkken üstteki Kaynağı onayla düğmesi formdaki güncel bilgileri esas alır. Değişmemiş onaylı formun tekrar gönderimi ikinci gözlem oluşturmaz.

Kaynakta ürün kodu, jant, nadirlik veya kartonet/açılmamış/tekli kanıtları yoksa onay verilmez; bu kontroller kaldırılmadı. Kaynakta gerçekten doğrulanabilen HW J-Imports / HW J-Import ve Aero Styles / Aerostyles seri yazımları eşdeğer kabul edilir; katalog değerleri değiştirilmez. Araç/pazar değiştirildiğinde form taslakları oturum içinde kendi araç/pazarında tutulur; USD tutarı/URL’si TL formuna taşınmaz. Taslakların uygulama kapandıktan sonra korunması için Taslak kaydet kullanılmalıdır.

Son Avalonia regresyonu eksiklerin topluca görünmesi, tek Kaydet ve onayla tıklamasıyla Onaylı durum/fiyat geçmişi, ikinci gönderimde mükerrer gözlem oluşmaması ve pazarlar arasında taslakların ayrılmasını doğrular. Test kullanıcı teyitleri gerçek araştırma onayı değildir. Son test sonucu **14/14**.

Ayrıca Kaynak ara işleminin önceden onaylanmış bir pazarı tekrar Pending durumuna düşürmesi engellendi. Keşif onayı korur; onaylı URL’nin güncel durumunu yalnız ilgili yenileme belirler. Ayrı DB regresyonu, manuel onay sonrası tekrar aramada Onaylı durumun ve tek fiyat gözleminin korunduğunu doğrular.


Otomatik aday görünümü için iki ek test: gerçek kaynak tutarlarını/aralığı tek aday seçmeden gösterme, reddedilmiş/stok dışı teklifleri dışarıda tutma; gerçek Avalonia ekranında varsayılan aday tutarının görünmesi, manuel form ve onay düğmelerinin gizlenmesi, salt okunur karşılaştırma ve Onaylı görünümüne geçince doğrulanmamış tutarın boş kalması. Son fiyat testleri **16/16** geçti. Görünüm değiştirmek katalog aktarımı/fotoğraf çağrısı veya fiyat onayı üretmez.

Eski manuel taslaklardaki işaretlenmemiş kutular “uygun değil/stok yok” kanıtı olarak yorumlanmaz; bu tutarlar açıkça Elle girilen aday olarak görünür ve onaylı teklif sayılmaz. Yeni form kayıtlarında teyit edilmemiş kutular null saklanır. Otomatik kaynaktaki açık stok/ambalaj olumsuzluğu ve kapsam dışı ürünler özetten dışlanır. Bu ayrım da regresyon testinde doğrulandı.
