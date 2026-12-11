# VetKlinik — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | |
|---|---|
| **Öğrenci No** | b241200020 |
| **Ad Soyad** | Kerim Açıkgöz |
| **Ders Grubu** | A |
| **GitHub** | https://github.com/Kerimackgzz/VetKlinik |

## Proje Hakkında

ASP.NET Core MVC (.NET 10) ile geliştirilen bu uygulama; veteriner kliniklerinin hizmetlerini,
veteriner hekimlerin uzmanlık alanlarını ve müsaitliklerini, evcil hayvanların muayene ve aşı
geçmişini ve hayvan sahiplerinin randevularını yönetir.

Uygulama ayrıca işlevlerini bir yapay zekâ asistanının çağırabileceği araçlar olarak sunan bir
**MCP (Model Context Protocol)** sunucusu içerir. Örneğin asistana *"Pamuk'un bir sonraki aşısı ne zaman?"*
diye sorulduğunda cevap doğrudan bu uygulamadan alınır.

## Kullanılan Teknolojiler

- ASP.NET Core MVC (.NET 10), C#
- Entity Framework Core 10 (Code First, Migration), LINQ — SQLite
- ASP.NET Core Identity (rol bazlı yetkilendirme)
- Bootstrap 5, Bootstrap Icons, HTML5, CSS3, JavaScript, jQuery (+ jQuery Validation)
- xUnit + `Microsoft.AspNetCore.Mvc.Testing` (entegrasyon testleri)

## Proje Yapısı

```
VetKlinik/
├── src/VetKlinik.Web/
│   ├── Areas/Admin/          # Admin paneli (yalnızca Admin rolü)
│   ├── Controllers/          # MVC denetleyicileri
│   ├── Data/                 # DbContext, migration'lar, seed, roller
│   ├── Helpers/              # Görünüm yardımcıları
│   ├── Models/Entities/      # Veritabanı varlıkları
│   ├── Models/ViewModels/    # Form ve sayfa modelleri
│   ├── Views/                # Razor görünümleri
│   └── wwwroot/              # CSS, JS, kütüphaneler
└── tests/VetKlinik.Tests/    # Entegrasyon testleri
```

## Kurulum ve Çalıştırma

```bash
git clone https://github.com/Kerimackgzz/VetKlinik.git
cd VetKlinik
dotnet run --project src/VetKlinik.Web
```

Uygulama ilk açılışta migration'ları otomatik uygular ve demo verilerini ekler (`vetklinik.db`).
Testleri çalıştırmak için: `dotnet test`

### Demo Hesapları

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | b241200020@sakarya.edu.tr | sau |
| Veteriner | ayse.yilmaz@vetklinik.com | sau |
| Veteriner | mehmet.demir@vetklinik.com | sau |
| Üye | uye@vetklinik.com | sau |

## Roller

| Rol | Yetkiler |
|---|---|
| **Admin** | Klinik, hizmet, uzmanlık ve veteriner yönetimi; tüm randevuları onaylama/reddetme; raporlar |
| **Veteriner** | Kendi randevularını onaylama/reddetme, muayene notu girme |
| **Üye** | Evcil hayvan ve aşı kaydı yönetimi, randevu alma (yalnızca kendi verileri) |

## Özellikler

### Admin Paneli (`/Admin`)
- **Klinikler:** ekleme, listeleme, detay, düzenleme, silme; haftanın her günü için çalışma saatleri
- **Hizmetler:** klinik, süre (dk) ve ücret tanımı; isim ve kliniğe göre arama/filtreleme; pasif yapma
- **Uzmanlık alanları:** ekleme, düzenleme, silme (aynı isim engellenir)
- **Veteriner hekimler:** uzmanlıklar ve verebildiği hizmetler (çoka-çok), haftalık müsaitlik saatleri,
  isteğe bağlı giriş hesabı (Veteriner rolü); isim, klinik ve uzmanlığa göre filtreleme

**İş kuralları**
- Hekimin müsaitliği kliniğin çalışma saatleri dışına taşamaz; klinik saatleri de hekim müsaitliğini dışarıda bırakacak şekilde daraltılamaz.
- Hekim yalnızca kendi kliniğinin hizmetlerini verebilir.
- Randevularda kullanılmış hizmet / hekim ve bağlı kaydı olan klinik silinemez, pasif yapılır (geçmiş korunur).
- Formlarda hem istemci (jQuery Validation) hem sunucu (DataAnnotations + iş kuralları) doğrulaması vardır; mesajlar Türkçedir.

### Üye (Hayvan Sahibi)
- **Evcil hayvanlarım:** ekleme, listeleme, detay, düzenleme, silme; tür, ırk, doğum tarihi, kilo, cinsiyet ve isteğe bağlı fotoğraf
- **Aşı kayıtları:** aşı adı, yapıldığı tarih, sonraki doz tarihi; hayvan detayında geçmiş, yaklaşan ve gecikmiş dozlar
- **Aşı takvimi:** tüm hayvanların yaklaşan/gecikmiş aşıları tarih sırasıyla

**Yetkilendirme ve güvenlik**
- Üye yalnızca kendi hayvanlarını ve aşı kayıtlarını görür. Adres çubuğunda başka bir id yazılırsa **404** döner;
  sahiplik kontrolü servis katmanında (`EvcilHayvanServisi`) tek yerde yapılır ve her POST'ta yeniden doğrulanır.
- Fotoğraf yükleme: yalnızca JPG/PNG/WEBP, en fazla 2 MB, dosya imzası kontrolü, rastgele dosya adı, `nosniff` başlığı.
- Randevusu olan hayvan silinemez (muayene geçmişi korunur).

## Veritabanı Modeli

| Varlık | Açıklama |
|---|---|
| `Klinik` | Klinik bilgileri; çalışma saatleri, hizmetler ve hekimler kliniğe bağlıdır |
| `CalismaSaati` | Kliniğin haftanın her günü için açılış/kapanış saati |
| `Hizmet` | Muayene, aşı, kısırlaştırma vb.; süre (dk) ve ücret |
| `Uzmanlik` | Hekim uzmanlık alanları (küçük hayvan, egzotik, cerrahi, dermatoloji...) |
| `Veteriner` | Hekim; uzmanlıkları ve verebildiği hizmetler (çoka-çok), giriş hesabı |
| `Musaitlik` | Hekimin haftalık müsaitlik aralıkları |
| `EvcilHayvan` | Tür, ırk, doğum tarihi, kilo, fotoğraf; bir üyeye aittir |
| `AsiKaydi` | Aşı adı, yapıldığı tarih, sonraki doz tarihi |
| `Randevu` | Hayvan, hekim, hizmet, tarih/saat, süre, ücret, durum (Bekliyor/Onaylandı/Reddedildi/Tamamlandı/İptal), muayene notu |

> ER diyagramı, ekran görüntüleri, REST API uçları ve MCP araçları geliştirme tamamlandıkça bu dosyaya eklenecektir.
