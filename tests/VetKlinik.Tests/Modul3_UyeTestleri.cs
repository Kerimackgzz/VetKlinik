using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetKlinik.Tests.Altyapi;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

/// <summary>
/// Modül 3: evcil hayvan ve aşı kaydı CRUD, fotoğraf yükleme ve sahiplik yetkilendirmesi
/// ("bir üye adres çubuğunda id değiştirerek başkasının hayvanını göremez").
/// </summary>
public class Modul3_UyeTestleri : IClassFixture<TestUygulamasi>
{
    private readonly TestUygulamasi _app;

    public Modul3_UyeTestleri(TestUygulamasi app) => _app = app;

    // ------------------------------------------------------------ yardımcılar

    private async Task<T> DbAsync<T>(Func<ApplicationDbContext, Task<T>> islem)
    {
        using var scope = _app.Services.CreateScope();
        return await islem(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>Yeni bir üye oluşturur ve onunla giriş yapmış istemci döndürür.</summary>
    private async Task<(HttpClient Istemci, string Id)> YeniUyeAsync()
    {
        var email = $"uye{Guid.NewGuid():N}@ornek.com";
        string id;
        using (var scope = _app.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, AdSoyad = "Test Üye" };
            Assert.True((await um.CreateAsync(user, "abc")).Succeeded);
            await um.AddToRoleAsync(user, Roller.Uye);
            id = user.Id;
        }
        return (await _app.GirisYapmisIstemciAsync(email, "abc"), id);
    }

    private static async Task<string> TokenAsync(HttpClient istemci, string sayfa)
    {
        var html = await istemci.GetStringAsync(sayfa);
        return WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value);
    }

    /// <summary>Fotoğraf yüklemeli (multipart) form gönderir.</summary>
    private static async Task<HttpResponseMessage> HayvanFormuGonderAsync(HttpClient istemci, string url, string formSayfasi,
        Dictionary<string, string> alanlar, (string Ad, byte[] Icerik)? dosya = null)
    {
        var icerik = new MultipartFormDataContent { { new StringContent(await TokenAsync(istemci, formSayfasi)), "__RequestVerificationToken" } };
        foreach (var (k, v) in alanlar) icerik.Add(new StringContent(v), k);
        if (dosya is { } d)
        {
            var parca = new ByteArrayContent(d.Icerik);
            parca.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            icerik.Add(parca, "Fotograf", d.Ad);
        }
        return await istemci.PostAsync(url, icerik);
    }

    private static Dictionary<string, string> HayvanAlanlari(string ad, string kilo = "4,5", string dogum = "2022-03-15") => new()
    {
        ["Ad"] = ad, ["Tur"] = "Kedi", ["Irk"] = "Tekir", ["DogumTarihi"] = dogum, ["Kilo"] = kilo, ["Cinsiyet"] = "1"
    };

    // 1x1 piksel PNG
    private static readonly byte[] KucukPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    private async Task<int> HayvanOlusturAsync(HttpClient istemci, string ad)
    {
        var cevap = await HayvanFormuGonderAsync(istemci, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create", HayvanAlanlari(ad));
        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
        return int.Parse(cevap.Headers.Location!.OriginalString.Split('/').Last());
    }

    // ------------------------------------------------------------ yetkilendirme (IDOR)

    [Fact]
    public async Task BaskaUyeninHayvani_IdDegistirilerekGorulemezDuzenlenemezSilinemez()
    {
        var (a, _) = await YeniUyeAsync();
        var (b, _) = await YeniUyeAsync();
        var hayvanId = await HayvanOlusturAsync(a, "Minnoş");

        // GET: detay, düzenleme, silme sayfaları 404
        foreach (var url in new[] { $"/EvcilHayvanlar/Details/{hayvanId}", $"/EvcilHayvanlar/Edit/{hayvanId}",
                                    $"/EvcilHayvanlar/Delete/{hayvanId}", $"/AsiKayitlari/Create?hayvanId={hayvanId}" })
            Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync(url)).StatusCode);

        // POST: düzenleme ve silme 404, kayıt değişmez
        var duzenle = await HayvanFormuGonderAsync(b, $"/EvcilHayvanlar/Edit/{hayvanId}", "/EvcilHayvanlar/Create", HayvanAlanlari("Ele Geçirildi"));
        Assert.Equal(HttpStatusCode.NotFound, duzenle.StatusCode);
        var sil = await b.FormGonderAsync($"/EvcilHayvanlar/Delete/{hayvanId}", new Dictionary<string, string>(), "/EvcilHayvanlar/Create");
        Assert.Equal(HttpStatusCode.NotFound, sil.StatusCode);

        var hayvan = await DbAsync(db => db.EvcilHayvanlar.FirstOrDefaultAsync(e => e.Id == hayvanId));
        Assert.NotNull(hayvan);
        Assert.Equal("Minnoş", hayvan.Ad);

        // B'nin listesinde A'nın hayvanı görünmez
        Assert.DoesNotContain("Minnoş", await b.GetStringAsync("/EvcilHayvanlar"));
        Assert.Contains("Minnoş", await a.GetStringAsync("/EvcilHayvanlar"));
    }

    [Fact]
    public async Task BaskaUyeninHayvaninaAsiEklenemez_AsiKaydiDuzenlenemezSilinemez()
    {
        var (a, _) = await YeniUyeAsync();
        var (b, _) = await YeniUyeAsync();
        var aHayvan = await HayvanOlusturAsync(a, "Boncuk");
        var bHayvan = await HayvanOlusturAsync(b, "Zeytin");

        // B, gizli EvcilHayvanId alanını A'nın hayvanı yaparak aşı eklemeye çalışır
        var ekle = await b.FormGonderAsync("/AsiKayitlari/Create", new()
        {
            ["EvcilHayvanId"] = aHayvan.ToString(), ["AsiAdi"] = "Kuduz", ["YapildigiTarih"] = "2026-01-10"
        }, $"/AsiKayitlari/Create?hayvanId={bHayvan}");
        Assert.Equal(HttpStatusCode.NotFound, ekle.StatusCode);
        Assert.False(await DbAsync(db => db.AsiKayitlari.AnyAsync(x => x.EvcilHayvanId == aHayvan)));

        // A kendi hayvanına aşı ekler; B bu kaydı göremez/düzenleyemez/silemez
        await a.FormGonderAsync("/AsiKayitlari/Create", new()
        {
            ["EvcilHayvanId"] = aHayvan.ToString(), ["AsiAdi"] = "Karma Aşı", ["YapildigiTarih"] = "2026-01-10", ["SonrakiDozTarihi"] = "2027-01-10"
        }, $"/AsiKayitlari/Create?hayvanId={aHayvan}");
        var asiId = await DbAsync(db => db.AsiKayitlari.Where(x => x.EvcilHayvanId == aHayvan).Select(x => x.Id).SingleAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await b.GetAsync($"/AsiKayitlari/Edit/{asiId}")).StatusCode);
        var duzenle = await b.FormGonderAsync($"/AsiKayitlari/Edit/{asiId}", new()
        {
            ["EvcilHayvanId"] = bHayvan.ToString(), ["AsiAdi"] = "Değişti", ["YapildigiTarih"] = "2026-01-10"
        }, $"/AsiKayitlari/Create?hayvanId={bHayvan}");
        Assert.Equal(HttpStatusCode.NotFound, duzenle.StatusCode);
        var sil = await b.FormGonderAsync($"/AsiKayitlari/Delete/{asiId}", new Dictionary<string, string>(), $"/AsiKayitlari/Create?hayvanId={bHayvan}");
        Assert.Equal(HttpStatusCode.NotFound, sil.StatusCode);

        var kayit = await DbAsync(db => db.AsiKayitlari.SingleAsync(x => x.Id == asiId));
        Assert.Equal("Karma Aşı", kayit.AsiAdi);
        Assert.Equal(aHayvan, kayit.EvcilHayvanId);
    }

    [Fact]
    public async Task AsiKaydiDuzenlenirken_BaskaHayvanaTasinamaz()
    {
        var (a, _) = await YeniUyeAsync();
        var h1 = await HayvanOlusturAsync(a, "Bir");
        var h2 = await HayvanOlusturAsync(a, "İki");
        await a.FormGonderAsync("/AsiKayitlari/Create", new() { ["EvcilHayvanId"] = h1.ToString(), ["AsiAdi"] = "Kuduz", ["YapildigiTarih"] = "2026-02-01" },
            $"/AsiKayitlari/Create?hayvanId={h1}");
        var asiId = await DbAsync(db => db.AsiKayitlari.Where(x => x.EvcilHayvanId == h1).Select(x => x.Id).SingleAsync());

        await a.FormGonderAsync($"/AsiKayitlari/Edit/{asiId}", new() { ["EvcilHayvanId"] = h2.ToString(), ["AsiAdi"] = "Kuduz", ["YapildigiTarih"] = "2026-02-01" });

        Assert.Equal(h1, await DbAsync(db => db.AsiKayitlari.Where(x => x.Id == asiId).Select(x => x.EvcilHayvanId).SingleAsync()));
    }

    [Fact]
    public async Task Veteriner_UyeSayfalarinaErisemez_Admin_TumHayvanlariGorur()
    {
        var vet = await _app.GirisYapmisIstemciAsync(TestUygulamasi.VeterinerEmail);
        var cevap = await vet.GetAsync("/EvcilHayvanlar");
        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
        Assert.StartsWith("/Hesap/ErisimEngellendi", cevap.Headers.Location!.PathAndQuery);

        var anonim = await _app.Istemci().GetAsync("/EvcilHayvanlar");
        Assert.StartsWith("/Hesap/Giris", anonim.Headers.Location!.PathAndQuery);

        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);
        var html = await admin.GetStringAsync("/EvcilHayvanlar");
        Assert.Contains("Pamuk", html);
        Assert.Contains("Karabaş", html);
    }

    [Fact]
    public async Task Admin_HayvanEklerkenUyeSecmekZorunda()
    {
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);
        var adminId = await DbAsync(db => db.Users.Where(u => u.Email == TestUygulamasi.AdminEmail).Select(u => u.Id).FirstAsync());

        var alanlar = HayvanAlanlari("Sahipsiz");
        alanlar["SahipId"] = adminId;   // admin bir üye değildir
        var html = await (await HayvanFormuGonderAsync(admin, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create", alanlar)).Content.ReadAsStringAsync();
        Assert.Contains("Hayvan sahibi olarak bir üye seçiniz.", html);

        var uyeId = await DbAsync(db => db.Users.Where(u => u.Email == TestUygulamasi.UyeEmail).Select(u => u.Id).FirstAsync());
        alanlar["SahipId"] = uyeId;
        var cevap = await HayvanFormuGonderAsync(admin, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create", alanlar);
        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
        Assert.Equal(uyeId, await DbAsync(db => db.EvcilHayvanlar.Where(e => e.Ad == "Sahipsiz").Select(e => e.SahipId).FirstAsync()));
    }

    // ------------------------------------------------------------ CRUD ve doğrulama

    [Fact]
    public async Task Hayvan_VirgulluKiloIleEklenirDuzenlenirSilinir()
    {
        var (a, id) = await YeniUyeAsync();
        var hayvanId = await HayvanOlusturAsync(a, "Fındık");

        var hayvan = await DbAsync(db => db.EvcilHayvanlar.SingleAsync(e => e.Id == hayvanId));
        Assert.Equal(id, hayvan.SahipId);
        Assert.Equal(4.5m, hayvan.Kilo);
        Assert.Equal(new DateOnly(2022, 3, 15), hayvan.DogumTarihi);

        var alanlar = HayvanAlanlari("Fındık", kilo: "5,25");
        alanlar["Irk"] = "British Shorthair";
        var duzenle = await HayvanFormuGonderAsync(a, $"/EvcilHayvanlar/Edit/{hayvanId}", $"/EvcilHayvanlar/Edit/{hayvanId}", alanlar);
        Assert.Equal(HttpStatusCode.Redirect, duzenle.StatusCode);
        hayvan = await DbAsync(db => db.EvcilHayvanlar.SingleAsync(e => e.Id == hayvanId));
        Assert.Equal(5.25m, hayvan.Kilo);
        Assert.Equal("British Shorthair", hayvan.Irk);

        Assert.Contains("Fındık", await a.GetStringAsync($"/EvcilHayvanlar/Details/{hayvanId}"));

        await a.FormGonderAsync($"/EvcilHayvanlar/Delete/{hayvanId}", new Dictionary<string, string>());
        Assert.False(await DbAsync(db => db.EvcilHayvanlar.AnyAsync(e => e.Id == hayvanId)));
    }

    [Fact]
    public async Task Hayvan_SunucuDogrulamasi()
    {
        var (a, _) = await YeniUyeAsync();
        await HayvanOlusturAsync(a, "Tarçın");

        var gelecek = DateTime.Today.AddDays(5).ToString("yyyy-MM-dd");
        var html = WebUtility.HtmlDecode(await (await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create",
            new() { ["Ad"] = "", ["Tur"] = "", ["Irk"] = "", ["DogumTarihi"] = gelecek, ["Kilo"] = "0" })).Content.ReadAsStringAsync());
        Assert.Contains("Ad zorunludur.", html);
        Assert.Contains("Tür zorunludur.", html);
        Assert.Contains("Kilo 0,01-1000 kg arasında olmalıdır.", html);

        // Tarih kuralı (IValidatableObject) alan kuralları geçtikten sonra çalışır
        html = WebUtility.HtmlDecode(await (await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create",
            HayvanAlanlari("Gelecekli", dogum: gelecek))).Content.ReadAsStringAsync());
        Assert.Contains("Doğum tarihi gelecekte olamaz.", html);

        // Aynı üye aynı isimle ikinci hayvan ekleyemez (büyük/küçük harf duyarsız)
        html = await (await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create", HayvanAlanlari("tarçın"))).Content.ReadAsStringAsync();
        Assert.Contains("Bu isimde bir evcil hayvanınız zaten kayıtlı.", html);

        // Başka bir üye aynı ismi kullanabilir
        var (b, _) = await YeniUyeAsync();
        await HayvanOlusturAsync(b, "Tarçın");
    }

    [Fact]
    public async Task RandevusuOlanHayvan_Silinemez()
    {
        var uye = await _app.GirisYapmisIstemciAsync(TestUygulamasi.UyeEmail);
        var pamukId = await DbAsync(db => db.EvcilHayvanlar.Where(e => e.Ad == "Pamuk").Select(e => e.Id).FirstAsync());

        Assert.Contains("silinemez", await uye.GetStringAsync($"/EvcilHayvanlar/Delete/{pamukId}"));
        await uye.FormGonderAsync($"/EvcilHayvanlar/Delete/{pamukId}", new Dictionary<string, string>());
        Assert.True(await DbAsync(db => db.EvcilHayvanlar.AnyAsync(e => e.Id == pamukId)));
    }

    [Fact]
    public async Task AsiKaydi_EklenirDuzenlenirSilinir_TarihKurallariUygulanir()
    {
        var (a, _) = await YeniUyeAsync();
        var hayvanId = await HayvanOlusturAsync(a, "Pasha");
        var formSayfasi = $"/AsiKayitlari/Create?hayvanId={hayvanId}";

        var html = await (await a.FormGonderAsync("/AsiKayitlari/Create", new()
        {
            ["EvcilHayvanId"] = hayvanId.ToString(), ["AsiAdi"] = "Kuduz", ["YapildigiTarih"] = "2026-05-10", ["SonrakiDozTarihi"] = "2026-05-01"
        }, formSayfasi)).Content.ReadAsStringAsync();
        Assert.Contains("Sonraki doz tarihi, yapıldığı tarihten sonra olmalıdır.", html);

        html = await (await a.FormGonderAsync("/AsiKayitlari/Create", new()
        {
            ["EvcilHayvanId"] = hayvanId.ToString(), ["AsiAdi"] = "Kuduz", ["YapildigiTarih"] = DateTime.Today.AddDays(3).ToString("yyyy-MM-dd")
        }, formSayfasi)).Content.ReadAsStringAsync();
        Assert.Contains("Yapıldığı tarih gelecekte olamaz.", html);

        var ekle = await a.FormGonderAsync("/AsiKayitlari/Create", new()
        {
            ["EvcilHayvanId"] = hayvanId.ToString(), ["AsiAdi"] = "Kuduz", ["YapildigiTarih"] = "2026-05-10", ["SonrakiDozTarihi"] = "2027-05-10", ["Notlar"] = "Sol bacak"
        }, formSayfasi);
        Assert.Equal(HttpStatusCode.Redirect, ekle.StatusCode);
        var asi = await DbAsync(db => db.AsiKayitlari.SingleAsync(x => x.EvcilHayvanId == hayvanId));
        Assert.Equal(new DateOnly(2027, 5, 10), asi.SonrakiDozTarihi);

        await a.FormGonderAsync($"/AsiKayitlari/Edit/{asi.Id}", new()
        {
            ["EvcilHayvanId"] = hayvanId.ToString(), ["AsiAdi"] = "Kuduz", ["YapildigiTarih"] = "2026-05-10", ["SonrakiDozTarihi"] = "2027-06-01"
        });
        Assert.Equal(new DateOnly(2027, 6, 1), (await DbAsync(db => db.AsiKayitlari.SingleAsync(x => x.Id == asi.Id))).SonrakiDozTarihi);

        await a.FormGonderAsync($"/AsiKayitlari/Delete/{asi.Id}", new Dictionary<string, string>());
        Assert.False(await DbAsync(db => db.AsiKayitlari.AnyAsync(x => x.Id == asi.Id)));
    }

    [Fact]
    public async Task AsiTakvimi_PamukIcinYaklasanVeKarabasIcinGecikmisAsiGosterir()
    {
        var uye = await _app.GirisYapmisIstemciAsync(TestUygulamasi.UyeEmail);
        var html = await uye.GetStringAsync("/EvcilHayvanlar/AsiTakvimi");

        Assert.Contains("İç Parazit", html);   // Pamuk: 10 gün sonra
        Assert.Contains("Lyme", html);         // Karabaş: gecikmiş
        Assert.Contains("gün gecikti", html);
    }

    [Fact]
    public void AsiTakvimiHesabi_HerAsininEnSonDozunuEsasAlir()
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var hayvan = new EvcilHayvan
        {
            Ad = "X",
            AsiKayitlari =
            {
                // Eski kuduz dozu gecikmiş görünüyor ama sonra yenisi yapılmış → gecikmiş sayılmamalı
                new AsiKaydi { AsiAdi = "Kuduz", YapildigiTarih = bugun.AddYears(-2), SonrakiDozTarihi = bugun.AddYears(-1) },
                new AsiKaydi { AsiAdi = "kuduz ", YapildigiTarih = bugun.AddMonths(-1), SonrakiDozTarihi = bugun.AddMonths(11) },
                new AsiKaydi { AsiAdi = "Karma Aşı", YapildigiTarih = bugun.AddYears(-1), SonrakiDozTarihi = bugun.AddDays(-3) },
                new AsiKaydi { AsiAdi = "Parazit", YapildigiTarih = bugun.AddDays(-5) }   // sonraki doz yok
            }
        };

        var t = EvcilHayvanServisi.AsiTakvimiHesapla(hayvan);

        Assert.Equal(4, t.Gecmis.Count);
        Assert.Equal("kuduz ", Assert.Single(t.Yaklasan).AsiAdi);
        Assert.Equal("Karma Aşı", Assert.Single(t.Geciken).AsiAdi);
    }

    // ------------------------------------------------------------ fotoğraf

    [Fact]
    public async Task Fotograf_YuklenirSunulurVeHayvanSilinincekaldirilir()
    {
        var (a, _) = await YeniUyeAsync();
        var cevap = await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create", HayvanAlanlari("Fotolu"), ("kedi.png", KucukPng));
        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);

        var hayvan = await DbAsync(db => db.EvcilHayvanlar.SingleAsync(e => e.Ad == "Fotolu" && e.FotografYolu != null));
        Assert.Matches("^/uploads/hayvanlar/[0-9a-f]{32}\\.png$", hayvan.FotografYolu);

        var resim = await a.GetAsync(hayvan.FotografYolu);
        Assert.Equal(HttpStatusCode.OK, resim.StatusCode);
        Assert.Equal(KucukPng, await resim.Content.ReadAsByteArrayAsync());

        await a.FormGonderAsync($"/EvcilHayvanlar/Delete/{hayvan.Id}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync(hayvan.FotografYolu)).StatusCode);
    }

    [Theory]
    [InlineData("sahte.png", "bu bir resim degil", "Dosya geçerli bir resim değil.")]
    [InlineData("zararli.svg", "<svg onload=alert(1)>", "Yalnızca JPG, PNG veya WEBP fotoğraf yüklenebilir.")]
    [InlineData("sayfa.html", "<script>alert(1)</script>", "Yalnızca JPG, PNG veya WEBP fotoğraf yüklenebilir.")]
    public async Task Fotograf_GecersizDosyalarReddedilir(string dosyaAdi, string icerik, string beklenen)
    {
        var (a, _) = await YeniUyeAsync();
        var ad = "Reddedilen" + Guid.NewGuid().ToString("N")[..4];

        var html = await (await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create",
            HayvanAlanlari(ad), (dosyaAdi, System.Text.Encoding.UTF8.GetBytes(icerik)))).Content.ReadAsStringAsync();

        Assert.Contains(beklenen, html);
        Assert.False(await DbAsync(db => db.EvcilHayvanlar.AnyAsync(e => e.Ad == ad)));
    }

    [Fact]
    public async Task Fotograf_2MBdanBuyukseReddedilir()
    {
        var (a, _) = await YeniUyeAsync();
        var buyuk = new byte[FotografServisi.EnBuyukBoyut + 1];
        KucukPng.CopyTo(buyuk, 0);

        var html = await (await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create",
            HayvanAlanlari("Büyük"), ("buyuk.png", buyuk))).Content.ReadAsStringAsync();

        Assert.Contains("Fotoğraf en fazla 2 MB olabilir.", html);
    }

    // ------------------------------------------------------------ gözden geçirme regresyonları

    [Theory]
    [InlineData("Mia", "MIA")]
    [InlineData("Işık", "IŞIK")]
    [InlineData("İpek", "ipek")]
    public async Task AyniIsimKontrolu_TurkceBuyukKucukHarfeDuyarsizdir(string ilk, string ikinci)
    {
        var (a, _) = await YeniUyeAsync();
        await HayvanOlusturAsync(a, ilk);

        var html = await (await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create", HayvanAlanlari(ikinci))).Content.ReadAsStringAsync();

        Assert.Contains("Bu isimde bir evcil hayvanınız zaten kayıtlı.", html);
    }

    [Theory]
    [InlineData("4.5", 4.5)]
    [InlineData("4,5", 4.5)]
    [InlineData("12.75", 12.75)]
    [InlineData("1.000", 1000)]
    public async Task Kilo_NoktaVeVirgulIleDogruOkunur(string girilen, double beklenen)
    {
        var (a, _) = await YeniUyeAsync();
        var ad = "Kilolu" + Guid.NewGuid().ToString("N")[..4];

        var cevap = await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create", HayvanAlanlari(ad, kilo: girilen));

        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
        Assert.Equal((decimal)beklenen, await DbAsync(db => db.EvcilHayvanlar.Where(e => e.Ad == ad).Select(e => e.Kilo).FirstAsync()));
    }

    [Fact]
    public async Task Formlar_TarihKutusuVeTurkceUzunlukMesajiKullanir()
    {
        var (a, _) = await YeniUyeAsync();
        var form = await a.GetStringAsync("/EvcilHayvanlar/Create");
        Assert.Matches("<input[^>]*type=\"date\"[^>]*name=\"DogumTarihi\"|<input[^>]*name=\"DogumTarihi\"[^>]*type=\"date\"", form);
        Assert.DoesNotContain("must be a string", form);

        var html = WebUtility.HtmlDecode(await (await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create",
            new() { ["Ad"] = "Uzun", ["Tur"] = new string('x', 41), ["Irk"] = "x", ["DogumTarihi"] = "2020-01-01", ["Kilo"] = "3" })).Content.ReadAsStringAsync());
        Assert.Contains("Türü en fazla 40 karakter olabilir.", html);
    }

    [Fact]
    public async Task Fotograf_SahteWebpReddedilir_VeNosniffBasligiGonderilir()
    {
        var (a, _) = await YeniUyeAsync();
        var sahteWebp = "RIFF\0\0\0\0WAVE<script>"u8.ToArray();
        var html = await (await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create",
            HayvanAlanlari("Webp"), ("f.webp", sahteWebp))).Content.ReadAsStringAsync();
        Assert.Contains("Dosya geçerli bir resim değil.", html);

        await HayvanFormuGonderAsync(a, "/EvcilHayvanlar/Create", "/EvcilHayvanlar/Create", HayvanAlanlari("NosniffFoto"), ("k.png", KucukPng));
        var yol = await DbAsync(db => db.EvcilHayvanlar.Where(e => e.Ad == "NosniffFoto").Select(e => e.FotografYolu).FirstAsync());
        var resim = await a.GetAsync(yol);
        Assert.Equal("nosniff", resim.Headers.GetValues("X-Content-Type-Options").Single());

        var id = await DbAsync(db => db.EvcilHayvanlar.Where(e => e.Ad == "NosniffFoto").Select(e => e.Id).FirstAsync());
        await a.FormGonderAsync($"/EvcilHayvanlar/Delete/{id}", new Dictionary<string, string>());   // dosyayı temizle
    }
}
