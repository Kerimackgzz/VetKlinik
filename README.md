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
├── tests/VetKlinik.Tests/    # Entegrasyon testleri
└── tools/VetKlinik.McpIstemci/  # MCP sunucusunu deneyen örnek istemci (C# MCP SDK)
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

## CRUD İşlemleri

| Varlık | Oluşturma | Listeleme / Detay | Güncelleme | Silme |
|---|---|---|---|---|
| Klinik (+ çalışma saatleri) | Admin | Admin, herkes (anasayfa) | Admin | Admin (bağlı kaydı yoksa) |
| Hizmet | Admin | Admin, herkes | Admin | Admin (randevuda kullanılmadıysa; aksi hâlde pasif) |
| Uzmanlık | Admin | Admin | Admin | Admin |
| Veteriner (+ uzmanlık, hizmet, müsaitlik) | Admin | Admin, herkes | Admin | Admin (randevusu yoksa; aksi hâlde pasif) |
| Evcil Hayvan | Üye (kendi), Admin | Üye (kendi), Admin | Üye (kendi), Admin | Üye (kendi), Admin (randevusu yoksa) |
| Aşı Kaydı | Üye (kendi hayvanı), Admin | Üye, Admin | Üye, Admin | Üye, Admin |
| Randevu | Üye (kendi hayvanı), Admin (üye adına) | Üye (kendi), Veteriner (kendi), Admin | Üye (onay beklerken), Admin; Veteriner/Admin: onay, red, muayene notu | Admin (tamamlanmamışsa); Üye: iptal |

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
- **Admin randevu yönetimi:** admin tüm randevuları filtreler; üye adına randevu oluşturabilir (ör. telefonla gelen talep),
  bekleyen veya onaylanmış randevuyu yeniden planlayabilir, silebilir. Aynı çakışma kuralları geçerlidir.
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
| GET | `/api/evcilhayvanlar/{id}` | Evcil hayvan detayı | Sahibi | 200, 401, 404 |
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

Karabaş için 09:00'da 120 dakikalık kısırlaştırma istenir; Ayşe Yılmaz'ın 10:00'da muayenesi olduğundan hizmet süresi çakışır:

```http
POST /api/randevular
Authorization: Bearer vk_...
Content-Type: application/json

{ "evcilHayvanId": 2, "hizmetId": 3, "veterinerId": 1, "baslangic": "2026-12-21T09:00:00" }
```

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "randevu": [ "Ayşe Yılmaz 10:00–10:30 arasında başka bir randevuda. Seçtiğiniz aralık: 09:00–11:00." ]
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
- **Bağlantı:** VS Code (`.vscode/mcp.json`), Claude Desktop ve MCP Inspector için kopyalanmaya hazır ayar örnekleri
  uygulamadaki *API / MCP Anahtarım* sayfasında, kullanıcının adresi ve anahtarıyla doldurulmuş olarak gösterilir
  (anahtar kişiye özel olduğundan bu dosyalar depoda yer almaz). Test için: `npx @modelcontextprotocol/inspector`
  → Transport *Streamable HTTP*, URL `http://localhost:5298/mcp`, başlık `Authorization: Bearer vk_...`.
- **Örnek istemci:** depodaki `tools/VetKlinik.McpIstemci` konsol uygulaması bir asistanın yaptığını adım adım yapar
  (bağlan → araçları listele → `asi_takvimi` çağır). Uygulama çalışırken:
  `dotnet run --project tools/VetKlinik.McpIstemci -- vk_ANAHTARINIZ Pamuk`

## Testler

`dotnet test` komutu **99 otomatik testi** çalıştırır. Testler uygulamayı bellekte ayağa kaldırır
(`WebApplicationFactory`), her test sınıfı için geçici bir SQLite veritabanı oluşturur ve sayfalara gerçek HTTP
istekleri gönderir (anti-forgery token dahil). MCP testleri, resmî C# SDK'nın istemcisiyle `/mcp` ucuna bağlanır.

| Test sınıfı | Sayı | Kapsam |
|---|---|---|
| `Modul1_AltyapiTestleri` | 10 | Seed verisi, 3 rol, admin hesabı, kayıt/giriş, rol bazlı erişim, sunucu/istemci doğrulaması, 404 sayfası |
| `DogrulamaTestleri` | 3 | Türkçe kültürde ondalık sayı doğrulaması |
| `Modul2_AdminPaneliTestleri` | 21 | Klinik, hizmet, uzmanlık, veteriner CRUD; müsaitlik ve klinik saati kuralları; silme kuralları |
| `Modul2_GuvenlikVeKuralTestleri` | 6 | Overposting koruması, Türkçe hata mesajları, büyük/küçük harf duyarsız isim kontrolü |
| `Modul3_UyeTestleri` | 25 | Evcil hayvan ve aşı CRUD, **başka üyenin verisine id ile erişilememesi**, fotoğraf yükleme güvenliği |
| `Modul4_RandevuTestleri` | 22 | Uygun saatler, hizmet süresiyle çakışma, onay/red/tamamlama kuralları, hekim yetkisi, eş zamanlı istekler, admin randevu ekleme/düzenleme |
| `Modul5_ApiVeMcpTestleri` | 12 | API durum kodları (200/201/400/401/403/404), DTO, LINQ filtreleri, ciro raporu, MCP yetkilendirmesi ve araçlar |

Zamana bağlı kurallar (ör. "randevu saati gelmeden muayene tamamlanamaz") için uygulama `TimeProvider` kullanır;
testler saati ileri alarak bu kuralları doğrular.

## Veritabanı Modeli (ER Diyagramı)

Entity Framework Core **Code First** ile oluşturulmuştur (`Data/ApplicationDbContext.cs`, `Data/Migrations`).
Identity tabloları (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserTokens`...) diyagramda yalnızca `ApplicationUser` olarak gösterilmiştir.

```mermaid
erDiagram
    ApplicationUser ||--o{ EvcilHayvan : "sahibidir"
    ApplicationUser |o--o| Veteriner : "giriş hesabı"
    Klinik ||--o{ CalismaSaati : "çalışma saatleri"
    Klinik ||--o{ Hizmet : "sunar"
    Klinik ||--o{ Veteriner : "çalıştırır"
    Veteriner }o--o{ Uzmanlik : "VeterinerUzmanliklari"
    Veteriner }o--o{ Hizmet : "VeterinerHizmetleri"
    Veteriner ||--o{ Musaitlik : "müsaitlik"
    EvcilHayvan ||--o{ AsiKaydi : "aşı kayıtları"
    EvcilHayvan ||--o{ Randevu : "randevular"
    Veteriner ||--o{ Randevu : "randevular"
    Hizmet ||--o{ Randevu : "randevular"

    ApplicationUser {
        string Id PK
        string Email
        string AdSoyad
        string PhoneNumber
        datetime KayitTarihi
    }
    Klinik {
        int Id PK
        string Ad
        string Adres
        string Telefon
        string Email
        bool Aktif
    }
    CalismaSaati {
        int Id PK
        int KlinikId FK
        int Gun "UK (KlinikId, Gun)"
        time Acilis
        time Kapanis
    }
    Hizmet {
        int Id PK
        int KlinikId FK
        string Ad "UK (KlinikId, Ad)"
        string Aciklama
        int SureDakika
        decimal Ucret
        bool Aktif
    }
    Uzmanlik {
        int Id PK
        string Ad UK
    }
    Veteriner {
        int Id PK
        int KlinikId FK
        string KullaniciId FK "UK, null olabilir"
        string AdSoyad
        string Unvan
        string Telefon
        string Biyografi
        bool Aktif
    }
    Musaitlik {
        int Id PK
        int VeterinerId FK
        int Gun
        time Baslangic
        time Bitis
    }
    EvcilHayvan {
        int Id PK
        string SahipId FK
        string Ad "UK (SahipId, Ad)"
        string Tur
        string Irk
        date DogumTarihi
        decimal Kilo
        int Cinsiyet
        string FotografYolu
    }
    AsiKaydi {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi
        string Notlar
    }
    Randevu {
        int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        datetime Baslangic
        int SureDakika "randevu anındaki süre"
        decimal Ucret "randevu anındaki ücret"
        string Durum "Bekliyor/Onaylandi/Reddedildi/Tamamlandi/IptalEdildi"
        string SahipNotu
        string RedNedeni
        string MuayeneNotu
        datetime OlusturmaTarihi
    }
```

**Silme kuralları:** Klinik silinince çalışma saatleri, hekim silinince müsaitlikleri ve çoka-çok bağlantıları, hayvan silinince
aşı kayıtları birlikte silinir (Cascade). Randevusu olan hayvan, hekim ve hizmet silinemez (Restrict); geçmiş korunur, kayıt pasif yapılır.

### Tablolar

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

## Ekran Görüntüleri

**Anasayfa (ziyaretçi): hizmetler, hekimler ve çalışma saatleri**

![Anasayfa (ziyaretçi): hizmetler, hekimler ve çalışma saatleri](docs/ekranlar/01-anasayfa.png)

**Üye olma sayfası: istemci tarafı doğrulama mesajları**

![Üye olma sayfası: istemci tarafı doğrulama mesajları](docs/ekranlar/02-kayit-dogrulama.png)

**Üye: evcil hayvanlarım**

![Üye: evcil hayvanlarım](docs/ekranlar/03-hayvanlarim.png)

**Hayvan detayı: aşı takvimi (yaklaşan dozlar), aşı geçmişi ve muayene geçmişi**

![Hayvan detayı: aşı takvimi (yaklaşan dozlar), aşı geçmişi ve muayene geçmişi](docs/ekranlar/04-hayvan-detay-asi-takvimi.png)

**Tüm hayvanların aşı takvimi**

![Tüm hayvanların aşı takvimi](docs/ekranlar/05-asi-takvimi.png)

**Randevu alma: hizmet ve tarihe göre uygun hekim/saatler (AJAX)**

![Randevu alma: hizmet ve tarihe göre uygun hekim/saatler (AJAX)](docs/ekranlar/06-randevu-al-uygun-saatler.png)

**Randevu "Bekliyor" durumunda oluşturuldu**

![Randevu "Bekliyor" durumunda oluşturuldu](docs/ekranlar/07-randevu-olusturuldu.png)

**Çakışma uyarısı: hizmet süresi (120 dk) hekimin başka randevusuyla kesişiyor**

![Çakışma uyarısı: hizmet süresi (120 dk) hekimin başka randevusuyla kesişiyor](docs/ekranlar/08-cakisma-uyarisi.png)

**Üye: randevularım (duruma göre filtre)**

![Üye: randevularım (duruma göre filtre)](docs/ekranlar/09-randevularim.png)

**API / MCP anahtarı sayfası ve istemci bağlantı ayarları**

![API / MCP anahtarı sayfası ve istemci bağlantı ayarları](docs/ekranlar/10-api-mcp-anahtari.png)

**Veteriner paneli: onay bekleyen, bugünkü, yaklaşan ve geçmiş randevular**

![Veteriner paneli: onay bekleyen, bugünkü, yaklaşan ve geçmiş randevular](docs/ekranlar/11-veteriner-paneli.png)

**Veteriner: randevu onay/red ekranı, hastanın aşı geçmişi ve önceki muayeneleri**

![Veteriner: randevu onay/red ekranı, hastanın aşı geçmişi ve önceki muayeneleri](docs/ekranlar/12-veteriner-randevu-onay.png)

**Admin paneli özeti**

![Admin paneli özeti](docs/ekranlar/13-admin-panel.png)

**Admin: veteriner hekimler (arama, klinik ve uzmanlık filtresi)**

![Admin: veteriner hekimler (arama, klinik ve uzmanlık filtresi)](docs/ekranlar/14-admin-veterinerler.png)

**Admin: hekim düzenleme — uzmanlıklar, hizmetler, haftalık müsaitlik, giriş hesabı**

![Admin: hekim düzenleme — uzmanlıklar, hizmetler, haftalık müsaitlik, giriş hesabı](docs/ekranlar/15-admin-veteriner-duzenle.png)

**Admin: klinik düzenleme ve çalışma saatleri**

![Admin: klinik düzenleme ve çalışma saatleri](docs/ekranlar/16-admin-klinik-calisma-saatleri.png)

**Admin: hizmetler (süre ve ücret)**

![Admin: hizmetler (süre ve ücret)](docs/ekranlar/17-admin-hizmetler.png)

**Admin: tüm randevular (durum, hekim, tarih filtresi)**

![Admin: tüm randevular (durum, hekim, tarih filtresi)](docs/ekranlar/18-admin-randevular.png)

**REST API: /api/veterinerler (DTO, JSON)**

![REST API: /api/veterinerler (DTO, JSON)](docs/ekranlar/19-api-veterinerler-json.png)

**MCP istemcisinden araç çağrısı:** resmî C# MCP SDK'sıyla yazılmış istemci (`tools/VetKlinik.McpIstemci`) sunucuya API anahtarıyla
bağlanır, araçları listeler (`tools/list`) ve "Pamuk'un bir sonraki aşısı ne zaman?" sorusu için `asi_takvimi` aracını çağırır (`tools/call`).

![MCP istemcisinden asi_takvimi çağrısı](docs/ekranlar/20-mcp-istemci.png)

