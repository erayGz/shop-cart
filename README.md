# Sepet · Paylaşımlı Alışveriş Listesi

Aynı evde alışveriş yapan iki kişinin ortak bir listeyi düzenleyebildiği bir C# portföy projesi. Biri markette bir ürünü aldığını işaretlerken diğeri evden listeye yeni bir ürün ekleyebilir.

Arayüz Blazor, API ASP.NET Core, veri deposu SQLite. Yerel tarayıcı sürümü iki bağımsız oturumla test edildi. Projede .NET MAUI Hybrid Android hedefi de var. Android SDK gerektiren APK derlemesi ve iki cihazlı Android testi bekliyor.

## Hızlı başlangıç

.NET 10 SDK ile repo kökünde çalıştır:

```sh
dotnet run --project Frontend
```

[Yerel önizlemeyi](http://127.0.0.1:5187/) aç. **Listeler** menüsünden yeni bir liste oluştur. Kodu ikinci bir tarayıcı oturumunda **Davet koduyla katıl** alanına gir. Bir oturumda ürün ekleyip diğerinde alındı olarak işaretle. Açık liste yaklaşık iki saniyede bir güncellenir.

ASP.NET Core API listeleri SQLite'a kaydeder. Ürün ekleme isteği istemcinin ürettiği ürün kimliğini kullanır. Aynı listeye aynı kimlikle tekrar gönderilen ekleme tek kayıt bırakır. Örnek listenin kodu `EV2026`. Uygulama ilk çalıştırmada yerel veritabanını ve örnek listeyi oluşturur.

Ürün adı tek başına yeterli. **Ürün detayları** altında gramaj veya miktar, birim, marka ve alışveriş notu eklenebilir. Detaylar, ürün alındı olarak işaretlendiğinde de görünür.

## Ürün kaldırma ve bağlantı kesintisi

Ürün satırındaki **×** ürünü kaldırır. En son kaldırdığın ürünü 10 saniye içinde **Geri al** ile eski durumuna döndürebilirsin. Değişiklik ortak listeye yansır.

API'ye ulaşılamadığında ürün ekleme, alındı durumunu değiştirme ve kaldırma işlemleri sıraya alınır. Bağlantı gelince uygulama sırayı otomatik gönderir. Tarayıcı önizlemesi bekleyen işlemleri açık sekmede saklar ve tarayıcı ile Blazor sunucusu arasındaki bağlantı kesilirse yeniden bağlanmayı bekler. Android geliştirme sürümü bekleyen işlemleri uygulamanın yerel depolamasına yazar.

## İki Android cihazla geliştirme testi

MAUI Android iş yükü, Android SDK ve JDK hazır olduğunda Debug APK için `dotnet build Frontend -p:NativeAndroid=true -c Debug` çalıştır. Önizlemeyi bilgisayarda 5187 portunda açık bırak. Başlatılmış her emülatör veya USB hata ayıklaması yetkilendirilmiş her telefon için aşağıdaki port yönlendirmesini uygula:

```powershell
adb devices
adb -s CIHAZ_KIMLIGI reverse tcp:5187 tcp:5187
```

Debug APK'yı iki hedefe yükle. Birinde liste oluşturup diğerinde davet koduyla aç, ürün ekle ve alındı durumunu iki taraftan kontrol et. Ardından bir cihazdan yönlendirmeyi geçici kaldır, ürün ekle ve yönlendirmeyi geri aç. Ürünün diğer cihaza bir kez ulaştığını doğrula.

## Doğrulanan akışlar

- Davet koduyla iki tarayıcı oturumuna katılma ve ürün değişikliklerini iki tarafta görme.
- Ürün detaylarının yenileme, kaldırma ve geri alma sonrasında korunması.
- API kesintisinde işlemin beklemesi ve bağlantı dönünce eklemenin SQLite'a bir kez yazılması.
