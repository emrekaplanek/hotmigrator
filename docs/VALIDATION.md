# Doğrulama — 14 Aralık 2026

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
