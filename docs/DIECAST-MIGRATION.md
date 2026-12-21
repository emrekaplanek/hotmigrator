# diecastDb tam kapsam ve eski Fandom kayıtlarından geçiş

20–21 Aralık 2026 kullanıcı talimatıyla HotMigrator’ın katalog/fotoğraf sihirbazı diecastDb’ye geçirildi. Varsayılan aralık 1968–2027; başlangıç ekranında 2010–2027 de seçilebilir. Yeni kurulum Fandom API’sini çağırmaz. HotCollect kodu, katalog şeması ve fiyat pilotunun 2026 kapsamı değiştirilmez.

## Kaynak

Sabit commit `3528f69990f948099944a7bccf1050f7afce99fc`, [kaynak manifesti](https://github.com/danyjoy/diecastDb/blob/3528f69990f948099944a7bccf1050f7afce99fc/data/index.json).

| Kategori | Mevcut yıllar | Kayıt |
|---|---|---:|
| Mainline | 1968–2027 | 14.538 |
| Premium | 2012–2027 | 1.991 |
| Silver Series | 2009 ve 2012–2027 | 1.411 |
| Toplam | 93 dosya | 17.940 |

2027 kısmi. Olmayan kategori/yıl dosyası istenmez. Manifest ve 93 dosyanın SHA-256 değerleri Core içindeki `diecast-checksums.json` kaynağında sabittir; önbellek bozulursa yeniden indirilir. Önbellek `.diecast-cache/<commit>` altında; grafik/host dosyaları bulunmayan CLI konteynerinde yazılabilir geçici dizindedir. Kaynakta olmayan alan veya fotoğraf uydurulmaz.

## Nasıl kullanılır?

```sh
python3 scripts/run-local.py
```

Başlangıç → Kaynakları okuma → Kataloğu hazırlama → Fotoğraflar. Önizlemede yeni kayıt, aynı kimlikle birleştirme, arşiv ve korunacak ilişkili kayıt sayıları görünür. Veri ve fotoğrafları hazırla bunları uygular ve fotoğraf indirmesini başlatır. Yeni makinede mevcut koleksiyonun kimlikleri gerekiyorsa önce veritabanı/fotoğraf yedeğini geri yükleyin. Boş kurulum yeni kalıcı kimlikler üretir.

Grafiksiz kullanım:

```sh
python3 scripts/run-cli.py --all-years inspect
python3 scripts/run-cli.py --all-years plan
python3 scripts/run-cli.py --all-years import --yes
python3 scripts/setup-catalog.py --photos-only --background-download
```

`inspect` ve `plan` katalog verisini değiştirmez; `plan` mevcut yerel DB’yi salt okunur karşılaştırır. `import` açık `--yes` gerektirir. Eski `inspect/import` komutları `--all-years` verilmezse 2015–2027 dar snapshot uyumluluğunu korur. Docker CLI’de `--docker --all-years` kullanılabilir; mevcut veri varsa host başlatıcı yedeği önceden hazırlayıp doğrulanmış salt okunur arşivi konteynere bağlar. Docker-only `catalog import` doğrudan çalıştırılırken mevcut veriye geçiş için doğrulanmış yedek gerekir; yedeksiz değişiklik reddedilir.

## Veri ve kimlik güvenliği

- Aynı kaynak anahtarına sahip mevcut diecastDb kaydı aynen bırakılır; kullanıcıdaki 2015–2027 verisi üzerine yazılmaz.
- Fandom eşleşmesinin başlangıcı yıl/SKU/kategoridir. Model adı ve bilinen seri/renk/jant/nadirlik de karşılaştırılır. Hem kaynak hem eski kayıt yönünde tek eşleşme gerekir. Aynı SKU’ya sahip farklı renk/jantlar ilk adaya bağlanmaz.
- Güvenli eşleşmede `variant_id` ve `imported_at` korunur. Kaynak alanları diecastDb’den gelir; kaynakta boş olan ancak eski kayıtta dolu kalan alanlar korunabilir. Yeni fotoğraf varsa kaynak fotoğrafları kullanılır; yoksa doğru eşleşmiş eski fotoğraf korunabilir. Eski kayıt `source_tracking.reconciliation.previous_source` içinde saklanır.
- Belirsiz/karşılıksız Fandom kaydı herhangi bir yabancı anahtarla kullanılıyorsa silinmez. Kullanıcı verisine bağlı olmayan kayıtlar, doğrulanmış yedekten sonra aktif katalogdan arşive alınır. Böylece eksik genel Fandom kayıtları yeni renk/jant varyantlarıyla mükerrer hale gelmez.
- Önizleme parmak izi yazımdan önce tablo kilidi altında tekrar kontrol edilir. Yedek başarısızsa yazılmaz. Birleştirme/ekleme/arşivleme tek transaction’dır. Yeni referans, iptal veya hata bütün değişimi geri alır.
- Tekrar çalıştırma aynı kaynak anahtarlarını yeniden oluşturmaz; değişiklik yoksa yeni yedek veya SQL yazımı yapılmaz.

## Yedek ve geri dönüş

`scripts/backup-catalog.py` yerel Compose hedefinin PostgreSQL custom dump’ını, SHA-256 dosyasını, tam katalog fotoğraf arşivini ve Fandom özgün kayıt JSON’unu `backups/before-diecast-<UTC>` altında hazırlar. `manifest.json` yalnız bütünlük kontrolü tamamlanırsa `complete=true` olur. Fotoğraf indirici çalışıyorsa önce duraklatılmalıdır. Sağlam eski fotoğraf dosyaları geçişte silinmez. Yedekler, parolalar ve kaynak önbelleği Git’e girmez.

Geri dönüş için dump’ı **ayrı boş bir veritabanına** `pg_restore --single-transaction --exit-on-error --no-owner --no-privileges` ile yükleyip kimlik/parmak izini doğrulayın; eski fotoğraf klasörünü ve photos.sqlite eşlemesini birlikte kullanın. Mevcut kullanıcı verisi üzerine `--clean`, `DROP`, volume silme veya kontrolsüz geri yükleme yapmayın. Eski arşivdeki kayıtları yeni katalog içine doğrudan topluca tekrar import etmeyin; mükerrerlik oluşturabilir.

## Bu makinedeki geçiş

Önceki katalog 11.979 kayıt: 8.587 diecastDb + 3.392 Fandom. 1.193 Fandom kaydı aynı kimlikle tamamlandı; 10.034 boş alan doldu. 8.160 yeni kaynak kaydı eklendi; hiçbir tabloda kullanılmayan 2.199 eski Fandom kaydı yedek arşive alındı. Son katalog 17.940 kayıt ve 17.940 ayrı kalıcı kimliktir. Aktif Fandom satırı kalmadı. Modern 8.587 kayıt tüm alanları ve kimlikleriyle değişmedi.

Saf kaynak 53.366 fotoğraf bağlantısı verir. İki eşleşmiş eski fotoğraf bağlantısı da korundu; aktif katalog toplamı 53.368 bağlantıdır. Kaynakta 1.315 araç için fotoğraf yoktur. Fotoğraflar mevcut CDN klasöründe tutulur, aynı anda en fazla 20 indirilir; sağlam yerel dosyalar tekrar indirilmez. 401/403/429/503 veya erişim kısıtı aşılmaz; son durum ekranda görünür.

## Doğrulama

```sh
python3 scripts/test-reconciliation.py
python3 scripts/test-postgres.py
# cdn içinde:
node --test
```

Geçiş önce tam yedekten oluşturulan ayrı deneme DB’sinde uygulandı: 17.940 son kayıt, 1.193 korunmuş kimlik, 8.587 değişmemiş modern kayıt. Deneme öncesi/sonrası katalog şeması ve 22 HotCollect tablosunun içeriği aynı kaldı. Son tüm yerel .NET çalıştırmasında 55 test, CDN tarafında 9 test geçti. Hata/iptal/yedek hatası/eski önizleme, eşleşmeyen referanslı kaydı koruma, aynı kodlu farklı renk/jantlar, tekrar çalıştırmada sıfır değişiklik ve Fandom’a gitmeyen manifest okuyucu test edildi. Canlı katalog son kontrolleri `work/catalog-reconcile/production-validation.json` içindedir.
