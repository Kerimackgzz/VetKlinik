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
- ASP.NET Core Identity (rol bazlı yetkilendirme) + kişisel API anahtarı (Bearer)
- ModelContextProtocol.AspNetCore 2.4.1 (MCP C# SDK)
- Bootstrap 5, Bootstrap Icons, HTML5, CSS3, JavaScript, jQuery (+ jQuery Validation)
- xUnit + `Microsoft.AspNetCore.Mvc.Testing` (entegrasyon testleri)

## Proje Yapısı

```
VetKlinik/
├── src/VetKlinik.Web/
│   ├── Api/                  # DTO'lar, API anahtarı doğrulama
│   ├── Areas/Admin/          # Admin paneli (yalnızca Admin rolü)
│   ├── Controllers/          # MVC denetleyicileri
│   ├── Controllers/Api/      # REST API denetleyicileri
│   ├── Mcp/                  # MCP araçları
│   ├── Data/                 # DbContext, migration'lar, seed, roller
│   ├── Helpers/              # Görünüm yardımcıları
│   ├── Models/Entities/      # Veritabanı varlıkları
│   ├── Models/ViewModels/    # Form ve sayfa modelleri
│   ├── Services/             # İş kuralları (MVC, API ve MCP ortak kullanır)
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

### Randevu Sistemi
- **Randevu alma (Üye):** evcil hayvan, hizmet ve tarih seçilir; o gün boş olan hekim ve saatler jQuery/AJAX ile
  düğme olarak listelenir. Saat elle de girilebilir; uygun değilse sistem nedenini açıklayarak uyarır.
- **Çakışma kontrolü:** randevu `[başlangıç, başlangıç + hizmet süresi)` aralığı hekimin müsaitliğine ve kliniğin
  çalışma saatine sığmalı; hekimin ve hayvanın diğer aktif randevularıyla kesişmemelidir.
  Örnek uyarı: *"Ayşe Yılmaz 10:00–12:00 arasında başka bir randevuda. Seçtiğiniz aralık: 11:30–12:00."*
- **Onay mekanizması:** randevu **Bekliyor** durumunda oluşur; Admin veya ilgili veteriner **onaylar / reddeder**
  (red nedeni zorunlu). Üye onay beklerken randevusunu değiştirebilir, saati gelmeden iptal edebilir.
- **Veteriner paneli:** hekim yalnızca kendi randevularını görür; hastanın aşı geçmişi ve önceki muayeneleri
  eşliğinde **muayene notu** girer ve randevuyu tamamlar.
- **Saklanan bilgiler:** hizmet, süre, ücret (randevu anındaki değerler), hekim, evcil hayvan, tarih/saat, durum, notlar.
- Tüm kurallar tek bir serviste (`Services/RandevuServisi.cs`) yer alır; MVC sayfaları, REST API ve MCP araçları bu servisi kullanır.
  Aynı saate eş zamanlı iki istek gelirse yalnızca biri kabul edilir (kontrol ve kayıt tek seferde yapılır).

## REST API

Tüm uçlar entity yerine **DTO** döndürür; filtreleme **LINQ** sorgularıyla veritabanında yapılır.
Kimlik doğrulama: okuma uçlarında tarayıcı oturumu veya API anahtarı, yazma uçlarında **yalnızca API anahtarı**
(`Authorization: Bearer vk_...`). Anahtar, giriş yaptıktan sonra sağ üstteki menüden **API / MCP Anahtarım** sayfasında oluşturulur.

| Metot | Uç | Açıklama | Yetki | Durum kodları |
|---|---|---|---|---|
| GET | `/api/hizmetler?klinikId=` | Randevuya açık hizmetler | Herkes | 200 |
| GET | `/api/veterinerler?uzmanlik=&hizmetId=&klinikId=` | Tüm veteriner hekimler (filtreli) | Herkes | 200 |
| GET | `/api/veterinerler/{id}` | Hekim detayı | Herkes | 200, 404 |
| GET | `/api/veterinerler/uygun?hizmetId=&tarih=yyyy-MM-dd` | Belirli tarihte, seçilen hizmet için uygun hekimler ve boş saatler | Herkes | 200, 400, 404 |
| GET | `/api/evcilhayvanlar?tur=` | Kullanıcının hayvanları | Üye | 200, 401 |
| GET | `/api/evcilhayvanlar/{id}/asilar` | Aşı geçmişi, yaklaşan ve gecikmiş dozlar | Sahibi | 200, 401, 404 |
| GET | `/api/randevular?durum=&tarih=` | Kullanıcının randevuları | Giriş | 200, 401 |
| GET | `/api/randevular/{id}` | Randevu detayı | Sahibi / hekim / admin | 200, 401, 404 |
| POST | `/api/randevular` | Randevu oluştur ("Bekliyor") | API anahtarı | 201 + `Location`, 400, 401 |
| POST | `/api/randevular/{id}/iptal` | Randevu iptali | API anahtarı | 200, 400, 401, 404 |
| GET | `/api/raporlar/hizmetler?baslangic=&bitis=` | Hizmet türüne göre randevu sayısı ve ciro | Admin | 200, 400, 401, 403 |

**Örnek istek — bir evcil hayvanın aşı geçmişi ve yaklaşan aşıları**

```http
GET /api/evcilhayvanlar/1/asilar
Authorization: Bearer vk_...
```

```json
{
  "evcilHayvanId": 1,
  "hayvanAdi": "Pamuk",
  "gecmis": [
    { "id": 3, "asiAdi": "İç Parazit", "yapildigiTarih": "2026-10-13", "sonrakiDozTarihi": "2026-12-23", "notlar": null },
    { "id": 2, "asiAdi": "Kuduz", "yapildigiTarih": "2026-07-13", "sonrakiDozTarihi": "2027-07-13", "notlar": null },
    { "id": 1, "asiAdi": "Karma Aşı", "yapildigiTarih": "2026-01-13", "sonrakiDozTarihi": "2027-01-13", "notlar": null }
  ],
  "yaklasanDozlar": [
    { "id": 3, "asiAdi": "İç Parazit", "yapildigiTarih": "2026-10-13", "sonrakiDozTarihi": "2026-12-23", "notlar": null },
    { "id": 1, "asiAdi": "Karma Aşı", "yapildigiTarih": "2026-01-13", "sonrakiDozTarihi": "2027-01-13", "notlar": null },
    { "id": 2, "asiAdi": "Kuduz", "yapildigiTarih": "2026-07-13", "sonrakiDozTarihi": "2027-07-13", "notlar": null }
  ],
  "gecikmisDozlar": []
}
```

**Örnek istek — randevu oluşturma (çakışma durumunda 400)**

```http
POST /api/randevular
Authorization: Bearer vk_...
Content-Type: application/json

{ "evcilHayvanId": 1, "hizmetId": 1, "veterinerId": 1, "baslangic": "2026-12-21T10:30:00", "sahipNotu": "Öksürük" }
```

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "randevu": [ "Ayşe Yılmaz 10:00–12:00 arasında başka bir randevuda. Seçtiğiniz aralık: 10:30–11:00." ]
  }
}
```

## MCP Sunucusu (Model Context Protocol)

Uygulama, `/mcp` adresinde (Streamable HTTP) bir MCP sunucusu sunar (`ModelContextProtocol.AspNetCore`).
Bir yapay zekâ asistanı bu araçları çağırarak klinik verisine **kullanıcı adına** erişir.

| Araç | Parametreler | Açıklama |
|---|---|---|
| `hizmetleri_listele` | — | Randevu alınabilen hizmetler (id, süre, ücret) |
| `hayvanlarim` | — | Kullanıcının evcil hayvanları |
| `uygun_saatler` | `hizmetId`, `tarih` | O gün boş olan hekimler ve saatler |
| `asi_takvimi` | `hayvanAdi` | Hayvanın geçmiş, yaklaşan ve gecikmiş aşıları |
| `randevu_olustur` | `hayvanAdi`, `hizmetId`, `veterinerId`, `tarih`, `saat`, `not?` | **Veri yazar:** "Bekliyor" durumunda randevu oluşturur; uygun değilse nedenini açıklar |

- **Yetkilendirme:** `/mcp` ucu yalnızca geçerli API anahtarıyla çağrılabilir (anahtarsız istek **401**).
  Araçlar isteği yapan kullanıcının verisini döndürür; başka bir üye "Pamuk"u sorduğunda *bulunamadı* cevabı alır.
- **Ortak servis katmanı:** araçlar MVC sayfaları ve REST API ile aynı `RandevuServisi` ve `EvcilHayvanServisi`
  sınıflarını kullanır; iş kuralları tek yerdedir.
- **Bağlantı:** VS Code (`.vscode/mcp.json`), Claude Desktop ve MCP Inspector için hazır ayarlar uygulamadaki
  *API / MCP Anahtarım* sayfasında gösterilir. Test için: `npx @modelcontextprotocol/inspector`
  → Transport *Streamable HTTP*, URL `http://localhost:5298/mcp`, başlık `Authorization: Bearer vk_...`.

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
