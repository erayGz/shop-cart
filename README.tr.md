# Shop Cart · Paylaşımlı Alışveriş Listesi

[English](README.md)

İki kişinin ortak kullanabileceği bir alışveriş listesi. Biri evden ürün eklerken diğeri markette aldığı ürünleri işaretleyebilir.

Tarayıcı önizlemesi Blazor, ASP.NET Core API ve SQLite kullanıyor. Projede Android için .NET MAUI Hybrid hedefi de var. APK derlemesi ve iki cihazlı Android testi bekliyor.

## Hızlı başlangıç

.NET 10 SDK ile repo kökünde şu komutu çalıştır.

```sh
dotnet run --project Frontend
```

[Yerel önizlemeyi](http://127.0.0.1:5187/) aç. **Lists** menüsünden yeni liste oluştur. İkinci tarayıcı oturumunda **Join with an invite code** alanına davet kodunu gir. Bir oturumda ürün ekle, diğerinde alındı olarak işaretle. Açık liste yaklaşık iki saniyede bir güncellenir.

Uygulama ilk çalıştırmada yerel SQLite veritabanını ve `EV2026` kodlu örnek listeyi oluşturur. Ürün eklemek için adı yeterlidir. **Item details** bölümünde gramaj veya miktar, birim, marka ve alışveriş notu yazılabilir.

## Kaldırma ve bağlantı kesintisi

Ürün satırındaki **×** ürünü kaldırır. Son kaldırdığın ürünü **Undo** ile 10 saniye içinde, detayları ve alındı durumuyla birlikte geri getirebilirsin.

API'ye ulaşılamadığında ürün işlemleri sıraya alınır. Bağlantı geri geldiğinde bekleyen işlemler yeniden gönderilir. Aynı ürün kimliğiyle tekrarlanan ekleme veritabanında tek kayıt bırakır. Tarayıcı önizlemesi kuyruğu sekme oturumunda saklar. Tarayıcı ile Blazor sunucusu arasındaki bağlantı koparsa yeni işlemler için bağlantının dönmesini bekler.

## Android geliştirme

MAUI Android iş yükü, Android SDK ve JDK kurulu olduğunda `dotnet build Frontend -p:NativeAndroid=true -c Debug` komutuyla Debug APK'yı derle. Yerel sunucuyu 5187 portunda açık bırak. Her emülatör veya USB ile bağlı cihaz için portu yönlendir.

```powershell
adb devices
adb -s CIHAZ_KIMLIGI reverse tcp:5187 tcp:5187
```

Debug APK'yı iki cihaza yükle. Birinde liste oluştur ve diğerinde davet koduyla katıl. Bağlantı testinde bir cihazda port yönlendirmesini geçici olarak kaldır, ürün ekle ve yönlendirmeyi geri aç. Ürünün diğer cihazda bir kez göründüğünü kontrol et.

## Tarayıcıda doğrulanan akışlar

- Davet koduyla katılma ve iki oturum arasında ürün değişikliklerini paylaşma.
- Ürün detaylarının sayfa yenileme, kaldırma ve geri alma sonrasında korunması.
- API kesintisinde işlemin kuyrukta kalması ve bağlantı dönünce ürünün bir kez kaydedilmesi.
