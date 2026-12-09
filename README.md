# VetKlinik — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | |
|---|---|
| **Öğrenci No** | OGRENCI_NO |
| **Ad Soyad** | AD SOYAD |
| **Ders Grubu** | GRUP |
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
| Admin | ogrencinumarasi@sakarya.edu.tr | sau |
| Veteriner | ayse.yilmaz@vetklinik.com | sau |
| Veteriner | mehmet.demir@vetklinik.com | sau |
| Üye | uye@vetklinik.com | sau |

## Roller

| Rol | Yetkiler |
|---|---|
| **Admin** | Klinik, hizmet, uzmanlık ve veteriner yönetimi; tüm randevuları onaylama/reddetme; raporlar |
| **Veteriner** | Kendi randevularını onaylama/reddetme, muayene notu girme |
| **Üye** | Evcil hayvan ve aşı kaydı yönetimi, randevu alma (yalnızca kendi verileri) |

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
