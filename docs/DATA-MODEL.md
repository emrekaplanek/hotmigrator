> **Güncel akış:** Sihirbaz diecastDb 1968–2027 kapsamını kullanır. Eski Fandom kayıtları ayrı şema oluşturmadan, yedekli ve kimliği koruyan geçişle işlenir; bkz. [DIECAST-MIGRATION.md](DIECAST-MIGRATION.md). Aşağıdaki alan tipleri/projeksiyon değişmez.

# Tam kaynak modeli ve onaylanan kullanım

Bu alan envanteri mevcut diecastDb modelidir. Fandom 2010–2014 kayıtları aynı katalog alanlarına çevrilir; bulunmayan alanlar JSON null, fotoğraflar boş dizi olabilir. Şema değişmez. Fandom kaynak satırı, revizyonu ve varyant ayrıntıları mevcut `source_tracking.file_metadata` içinde korunur; [FANDOM.md](FANDOM.md) içindeki kapsam/kimlik kuralları uygulanır.

K: Kataloğa al; T: Sadece kaynak takibinde tut; İ: İlk sürüme alma.
Alan numaraları görüşmedeki numaralarla aynıdır. Kullanıcı diğer alan önerilerini ve #26 fotoğraf URL'lerini onayladı. Ertelenen alanlar burada belgelenmiştir; katalog projeksiyonuna aktarılmaz.

## cars[] tam alan envanteri

| No | JSON alanı | Anlam | Kullanım |
|---|---|---|---|
| 1 | `id` | Kaynak kimliği | T |
| 2 | `title` | Model adı | K |
| 3 | `sku` | Ürün kodu, tekil değil | K |
| 4 | `sku_variation` | Kaynak varyant eki | T |
| 5 | `release_year` | Yayın yılı | K |
| 6 | `series_name` | Seri adı | K |
| 7 | `assortment` | Ürün grubu | K |
| 8 | `segment` | Ana kategori | K |
| 9 | `rarity` | Nadirlik etiketi | K |
| 10 | `mainline_index` | Mainline koleksiyon numarası | K |
| 11 | `series_index` | Seri içi numara | K |
| 12 | `scale` | Ölçek | K |
| 13 | `casting_designer` | Model tasarımcısı | İ |
| 14 | `art_director` | Sanat yönetmeni | İ |
| 15 | `country_of_origin` | Üretim ülkesi | K |
| 16 | `body_color` | Gövde rengi | K |
| 17 | `base_material` | Taban malzemesi | K |
| 18 | `base_color` | Taban rengi | K |
| 19 | `wheel_types` | Jant tipi | K |
| 20 | `oem` | Araç markası | K |
| 21 | `interior_colors` | İç renk | K |
| 22 | `window_colors` | Cam rengi | İ |
| 23 | `casting_number` | Kalıp kodu | K |
| 24 | `created_at` | Kaynak oluşturulma zamanı | T |
| 25 | `updated_at` | Kaynak güncellenme zamanı | T |
| 26 | `images` | Fotoğraf URL dizisi (onaylandı) | K |

`release_year` sayı, `images` metin dizisi, diğer araç alanları metin/null şeklindedir. Mevcut snapshot'ta bütün araç anahtarları bulunur. Null, boş metin, eksik anahtar ve boş dizi birbirine dönüştürülmez. SKU ve numaralar metin olarak korunur.

## Dosya üst modeli

| No | Alan | Kullanım |
|---|---|---|
|27|source|T|
|28|segment|T; 2026–2027 dosyalarında eksik|
|29|collection|T|
|30|release_year|T|
|31|scraped_at|T|
|32|count|T; gerçek cars sayısıyla doğrulanır|
|33|cars|T; kayıt taşıyıcısı|

## index.json tam model

| No | JSON yolu | Kullanım |
|---|---|---|
|34|updated_at|T|
|35|default|İ|
|36|default.assortment|İ|
|37|file_pattern|T|
|38|assortments|T|
|39|assortments[].key|T|
|40|assortments[].label|T|
|41|assortments[].group_by|T|
|42|assortments[].group_label|İ|
|43|assortments[].subgroup_by|T|
|44|assortments[].subgroup_label|İ|
|45|assortments[].soft_chase|T|
|46|assortments[].years|T|

Dizin daha eski yılları da içerir; dar uyumluluk okuyucusu 2015–2027, yeni sihirbaz manifestteki tüm 1968–2027 kapsamını kullanır. Dosya metadatası SQL source_tracking.file_metadata içinde korunur; dizin metadatası bu belgede izlenir. `soft_chase` tekil kayda nadirlik atamak için kullanılmaz.

## SQL modeli ve değişmezler

`catalog_variants`: `variant_id uuid` bağımsız kalıcı PK; `source_repository`, `source_path`, `source_id` birleşik benzersiz kaynak eşlemesi; `source_commit`, `source_url`; `catalog jsonb` K alanları; `source_tracking jsonb` #1,4,24,25; `imported_at timestamptz` yerel kayıt zamanı.

- Guid rastgele üretilir; kaynak ID veya SKU'dan türetilmez. Upsert mevcut Guid'yi değiştirmez. Commit eşleme anahtarına dahil değildir; yeni snapshot'ta aynı kaynak kaydının kalıcı ID'si korunur.
- CFH97_1 ve CFH97_2: aynı SKU CFH97 ve Purple, jantlar sırasıyla MC5 Manson Cheung 5-Spoke ve PR5 Philip Riehlman 5-Spoke. İki ayrı varyanttır.
- HYX26_1 (2025): mainline_index null, series_index "2/10". Numara doldurulmaz, kayıt atılmaz.
- HWT05_1 (2024 Premium): scale "1/43", series_name "143". Ölçek varsayılmaz.
- HLK63_1 (2023 Silver): assortment ve series_name "Batman", series_index "15/20". Aynı değer iki alanı birleştirme gerekçesi değildir.
- 2015 Silver CFJ42_2 mainline_index "209" içerir; kaynak değeri korunur.
- window_colors ve updated_at snapshot'ta tamamen null. rarity 425 kayıtta dolu; düşük doluluk gereksizlik anlamına gelmez.
- images 8527 kayıtta dolu, 60 kayıtta []; URL'ler korunur. İndirme/görsel gösterim yok. Yeniden kullanım hakkı doğrulanmadı.
- Silme, fiyatlandırma, ana HotCollect'e aktarım yoktur.
