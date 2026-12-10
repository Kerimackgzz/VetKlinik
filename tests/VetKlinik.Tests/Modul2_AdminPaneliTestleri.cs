using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetKlinik.Tests.Altyapi;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Tests;

/// <summary>Modül 2: Admin paneli — Klinik, Hizmet, Uzmanlık ve Veteriner CRUD işlemleri ve iş kuralları.</summary>
public class Modul2_AdminPaneliTestleri : IClassFixture<TestUygulamasi>
{
    private readonly TestUygulamasi _app;

    public Modul2_AdminPaneliTestleri(TestUygulamasi app) => _app = app;

    private Task<HttpClient> AdminAsync() => _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);

    private async Task<T> DbAsync<T>(Func<ApplicationDbContext, Task<T>> islem)
    {
        using var scope = _app.Services.CreateScope();
        return await islem(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private Task<int> PatiKlinikIdAsync() => DbAsync(db => db.Klinikler.Where(k => k.Ad == "Pati Veteriner Kliniği").Select(k => k.Id).FirstAsync());

    /// <summary>Haftalık plan form alanları: verilen günler belirtilen saatlerle açık, diğerleri kapalı.</summary>
    private static IEnumerable<KeyValuePair<string, string>> Plan(string onEk, string bas, string bit, params DayOfWeek[] acikGunler)
    {
        var gunler = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };
        for (var i = 0; i < gunler.Length; i++)
        {
            yield return new($"{onEk}[{i}].Gun", gunler[i].ToString());
            if (acikGunler.Contains(gunler[i]))
            {
                yield return new($"{onEk}[{i}].Acik", "true");
                yield return new($"{onEk}[{i}].Baslangic", bas);
                yield return new($"{onEk}[{i}].Bitis", bit);
            }
        }
    }

    // ------------------------------------------------------------ Yetkilendirme

    [Theory]
    [InlineData("/Admin/Klinikler")]
    [InlineData("/Admin/Hizmetler")]
    [InlineData("/Admin/Uzmanliklar")]
    [InlineData("/Admin/Veterinerler")]
    [InlineData("/Admin/Veterinerler/Create")]
    public async Task UyeVeVeteriner_AdminSayfalarinaErisemez(string url)
    {
        foreach (var email in new[] { TestUygulamasi.UyeEmail, TestUygulamasi.VeterinerEmail })
        {
            var istemci = await _app.GirisYapmisIstemciAsync(email);
            var cevap = await istemci.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
            Assert.StartsWith("/Hesap/ErisimEngellendi", cevap.Headers.Location!.PathAndQuery);
        }
    }

    [Fact]
    public async Task Admin_TumListeSayfalariniAcar()
    {
        var admin = await AdminAsync();
        foreach (var url in new[] { "/Admin/Klinikler", "/Admin/Hizmetler", "/Admin/Uzmanliklar", "/Admin/Veterinerler",
                                    "/Admin/Klinikler/Create", "/Admin/Hizmetler/Create", "/Admin/Uzmanliklar/Create", "/Admin/Veterinerler/Create" })
        {
            var cevap = await admin.GetAsync(url);
            Assert.True(cevap.StatusCode == HttpStatusCode.OK, $"{url} -> {cevap.StatusCode}");
        }
    }

    [Fact]
    public async Task OlmayanKayit_404Doner()
    {
        var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/Admin/Klinikler/Edit/99999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/Admin/Veterinerler/Details/99999")).StatusCode);
    }

    // ------------------------------------------------------------ Klinik

    [Fact]
    public async Task Klinik_EklenirDuzenlenirSilinir()
    {
        var admin = await AdminAsync();
        var ad = "Test Kliniği " + Guid.NewGuid().ToString("N")[..6];

        var form = new List<KeyValuePair<string, string>>
        {
            new("Klinik.Ad", ad), new("Klinik.Adres", "Test Mah. No:1"), new("Klinik.Telefon", "0264 111 11 11"), new("Klinik.Aktif", "true")
        };
        form.AddRange(Plan("Saatler", "08:30", "17:30", DayOfWeek.Monday, DayOfWeek.Wednesday));
        var ekle = await admin.FormListesiGonderAsync("/Admin/Klinikler/Create", form);
        Assert.Equal(HttpStatusCode.Redirect, ekle.StatusCode);

        var klinik = await DbAsync(db => db.Klinikler.Include(k => k.CalismaSaatleri).FirstAsync(k => k.Ad == ad));
        Assert.Equal(2, klinik.CalismaSaatleri.Count);
        Assert.Contains(klinik.CalismaSaatleri, c => c.Gun == DayOfWeek.Wednesday && c.Acilis == new TimeOnly(8, 30) && c.Kapanis == new TimeOnly(17, 30));

        // Düzenleme: ad değişir, çalışma günleri yeniden yazılır
        var duzenle = new List<KeyValuePair<string, string>>
        {
            new("Klinik.Ad", ad + " (Yeni)"), new("Klinik.Adres", "Yeni adres"), new("Klinik.Telefon", "0264 222 22 22"), new("Klinik.Aktif", "true")
        };
        duzenle.AddRange(Plan("Saatler", "10:00", "16:00", DayOfWeek.Friday));
        var guncelle = await admin.FormListesiGonderAsync($"/Admin/Klinikler/Edit/{klinik.Id}", duzenle);
        Assert.Equal(HttpStatusCode.Redirect, guncelle.StatusCode);

        var guncel = await DbAsync(db => db.Klinikler.Include(k => k.CalismaSaatleri).FirstAsync(k => k.Id == klinik.Id));
        Assert.Equal(ad + " (Yeni)", guncel.Ad);
        Assert.Single(guncel.CalismaSaatleri);
        Assert.Equal(DayOfWeek.Friday, guncel.CalismaSaatleri.First().Gun);

        // Silme (hizmeti ve hekimi olmayan klinik)
        var sil = await admin.FormGonderAsync($"/Admin/Klinikler/Delete/{klinik.Id}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, sil.StatusCode);
        Assert.False(await DbAsync(db => db.Klinikler.AnyAsync(k => k.Id == klinik.Id)));
        Assert.False(await DbAsync(db => db.CalismaSaatleri.AnyAsync(c => c.KlinikId == klinik.Id)));
    }

    [Fact]
    public async Task Klinik_SunucuDogrulamasi_HataliSaatVeKapaliHaftayiReddeder()
    {
        var admin = await AdminAsync();

        var form = new List<KeyValuePair<string, string>>
        {
            new("Klinik.Ad", ""), new("Klinik.Adres", "x"), new("Klinik.Telefon", "abc")
        };
        form.AddRange(Plan("Saatler", "18:00", "09:00", DayOfWeek.Monday));   // bitiş başlangıçtan önce
        var html = await (await admin.FormListesiGonderAsync("/Admin/Klinikler/Create", form)).Content.ReadAsStringAsync();

        Assert.Contains("Klinik adı zorunludur.", html);
        Assert.Contains("Geçerli bir telefon numarası giriniz.", html);
        Assert.Contains("Bitiş saati başlangıç saatinden sonra olmalıdır.", html);

        var kapali = new List<KeyValuePair<string, string>> { new("Klinik.Ad", "Kapalı Klinik"), new("Klinik.Adres", "x"), new("Klinik.Telefon", "0264 000 00 00") };
        kapali.AddRange(Plan("Saatler", "09:00", "17:00"));
        html = await (await admin.FormListesiGonderAsync("/Admin/Klinikler/Create", kapali)).Content.ReadAsStringAsync();
        Assert.Contains("Klinik en az bir gün açık olmalıdır.", html);
    }

    [Fact]
    public async Task Klinik_HizmetiVarsaSilinemez()
    {
        var admin = await AdminAsync();
        var id = await PatiKlinikIdAsync();

        await admin.FormGonderAsync($"/Admin/Klinikler/Delete/{id}", new Dictionary<string, string>(), $"/Admin/Klinikler/Edit/{id}");

        Assert.True(await DbAsync(db => db.Klinikler.AnyAsync(k => k.Id == id)));
    }

    // ------------------------------------------------------------ Hizmet

    [Fact]
    public async Task Hizmet_VirgulluUcretleEklenirVeGuncellenir()
    {
        var admin = await AdminAsync();
        var klinikId = await PatiKlinikIdAsync();
        var ad = "Mikroçip " + Guid.NewGuid().ToString("N")[..6];

        var ekle = await admin.FormGonderAsync("/Admin/Hizmetler/Create", new()
        {
            ["Hizmet.KlinikId"] = klinikId.ToString(), ["Hizmet.Ad"] = ad, ["Hizmet.SureDakika"] = "20",
            ["Hizmet.Ucret"] = "750,50", ["Hizmet.Aktif"] = "true"
        });
        Assert.Equal(HttpStatusCode.Redirect, ekle.StatusCode);

        var hizmet = await DbAsync(db => db.Hizmetler.FirstAsync(h => h.Ad == ad));
        Assert.Equal(750.50m, hizmet.Ucret);
        Assert.Equal(20, hizmet.SureDakika);

        // Düzenleme formu ücreti Türkçe biçimde gösterir ve aynı değer geri gönderilebilir.
        var duzenleSayfasi = await admin.GetStringAsync($"/Admin/Hizmetler/Edit/{hizmet.Id}");
        Assert.Contains("value=\"750,50\"", duzenleSayfasi);

        var guncelle = await admin.FormGonderAsync($"/Admin/Hizmetler/Edit/{hizmet.Id}", new()
        {
            ["Hizmet.KlinikId"] = klinikId.ToString(), ["Hizmet.Ad"] = ad, ["Hizmet.SureDakika"] = "25",
            ["Hizmet.Ucret"] = "1.250,75", ["Hizmet.Aktif"] = "false"
        });
        Assert.Equal(HttpStatusCode.Redirect, guncelle.StatusCode);
        hizmet = await DbAsync(db => db.Hizmetler.FirstAsync(h => h.Id == hizmet.Id));
        Assert.Equal(1250.75m, hizmet.Ucret);
        Assert.False(hizmet.Aktif);

        // Silme (randevuda kullanılmamış)
        await admin.FormGonderAsync($"/Admin/Hizmetler/Delete/{hizmet.Id}", new Dictionary<string, string>());
        Assert.False(await DbAsync(db => db.Hizmetler.AnyAsync(h => h.Id == hizmet.Id)));
    }

    [Fact]
    public async Task Hizmet_DogrulamaVeAyniIsimKurali()
    {
        var admin = await AdminAsync();
        var klinikId = await PatiKlinikIdAsync();

        var html = await (await admin.FormGonderAsync("/Admin/Hizmetler/Create", new()
        {
            ["Hizmet.KlinikId"] = "", ["Hizmet.Ad"] = "", ["Hizmet.SureDakika"] = "1", ["Hizmet.Ucret"] = "-5"
        })).Content.ReadAsStringAsync();
        Assert.Contains("Klinik seçiniz.", html);
        Assert.Contains("Hizmet adı zorunludur.", html);
        Assert.Contains("Süre 5-480 dakika arasında olmalıdır.", html);
        Assert.Contains("Ücret 0-100000 arasında olmalıdır.", html);

        html = await (await admin.FormGonderAsync("/Admin/Hizmetler/Create", new()
        {
            ["Hizmet.KlinikId"] = klinikId.ToString(), ["Hizmet.Ad"] = "Genel Muayene", ["Hizmet.SureDakika"] = "30", ["Hizmet.Ucret"] = "100"
        })).Content.ReadAsStringAsync();
        Assert.Contains("Bu klinikte aynı isimde bir hizmet zaten var.", html);
    }

    [Fact]
    public async Task Hizmet_RandevudaKullanildiysaSilinemez()
    {
        var admin = await AdminAsync();
        var id = await DbAsync(db => db.Hizmetler.Where(h => h.Ad == "Genel Muayene").Select(h => h.Id).FirstAsync());

        var sayfa = await admin.GetStringAsync($"/Admin/Hizmetler/Delete/{id}");
        Assert.Contains("randevuda kullanılmış", sayfa);

        await admin.FormGonderAsync($"/Admin/Hizmetler/Delete/{id}", new Dictionary<string, string>());
        Assert.True(await DbAsync(db => db.Hizmetler.AnyAsync(h => h.Id == id)));
    }

    [Fact]
    public async Task HizmetListesi_AramaIleFiltrelenir()
    {
        var admin = await AdminAsync();
        var html = await admin.GetStringAsync("/Admin/Hizmetler?ara=Diş");

        Assert.Contains("Diş Temizliği", html);
        Assert.DoesNotContain("Kısırlaştırma", html);
    }

    // ------------------------------------------------------------ Uzmanlık

    [Fact]
    public async Task Uzmanlik_EklenirDuzenlenirSilinir_AyniIsimEngellenir()
    {
        var admin = await AdminAsync();
        var ad = "Ortopedi " + Guid.NewGuid().ToString("N")[..6];

        await admin.FormGonderAsync("/Admin/Uzmanliklar/Create", new() { ["Ad"] = ad });
        var uzm = await DbAsync(db => db.Uzmanliklar.FirstAsync(u => u.Ad == ad));

        var tekrar = await (await admin.FormGonderAsync("/Admin/Uzmanliklar/Create", new() { ["Ad"] = ad })).Content.ReadAsStringAsync();
        Assert.Contains("Bu isimde bir uzmanlık zaten var.", tekrar);

        await admin.FormGonderAsync($"/Admin/Uzmanliklar/Edit/{uzm.Id}", new() { ["Ad"] = ad + "X" });
        Assert.Equal(ad + "X", (await DbAsync(db => db.Uzmanliklar.FirstAsync(u => u.Id == uzm.Id))).Ad);

        await admin.FormGonderAsync($"/Admin/Uzmanliklar/Delete/{uzm.Id}", new Dictionary<string, string>());
        Assert.False(await DbAsync(db => db.Uzmanliklar.AnyAsync(u => u.Id == uzm.Id)));
    }

    // ------------------------------------------------------------ Veteriner

    private async Task<List<KeyValuePair<string, string>>> VeterinerFormuAsync(string adSoyad, string? email = null, string? sifre = null)
    {
        var klinikId = await PatiKlinikIdAsync();
        var hizmetIdleri = await DbAsync(db => db.Hizmetler.Where(h => h.KlinikId == klinikId && (h.Ad == "Genel Muayene" || h.Ad == "Aşı Uygulaması")).Select(h => h.Id).ToListAsync());
        var uzmanlikId = await DbAsync(db => db.Uzmanliklar.Where(u => u.Ad == "Dahiliye").Select(u => u.Id).FirstAsync());

        var form = new List<KeyValuePair<string, string>>
        {
            new("Veteriner.KlinikId", klinikId.ToString()), new("Veteriner.AdSoyad", adSoyad), new("Veteriner.Unvan", "Vet. Hekim"),
            new("Veteriner.Aktif", "true"), new("SeciliUzmanliklar", uzmanlikId.ToString())
        };
        form.AddRange(hizmetIdleri.Select(id => new KeyValuePair<string, string>("SeciliHizmetler", id.ToString())));
        form.AddRange(Plan("Musaitlikler", "09:00", "13:00", DayOfWeek.Monday, DayOfWeek.Thursday));
        if (email is not null)
        {
            form.Add(new("HesapEmail", email));
            form.Add(new("HesapSifre", sifre ?? "abc"));
        }
        return form;
    }

    [Fact]
    public async Task Veteriner_HesabiylaEklenir_GirisYapabilir_DuzenlenirVeSilinir()
    {
        var admin = await AdminAsync();
        var email = $"vet{Guid.NewGuid():N}@vetklinik.com";

        var ekle = await admin.FormListesiGonderAsync("/Admin/Veterinerler/Create", await VeterinerFormuAsync("Zeynep Kaya", email, "gizli1"));
        Assert.Equal(HttpStatusCode.Redirect, ekle.StatusCode);

        var vet = await DbAsync(db => db.Veterinerler
            .Include(v => v.Hizmetler).Include(v => v.Uzmanliklar).Include(v => v.Musaitlikler).Include(v => v.Kullanici)
            .FirstAsync(v => v.Kullanici!.Email == email));
        Assert.Equal(2, vet.Hizmetler.Count);
        Assert.Single(vet.Uzmanliklar);
        Assert.Equal(2, vet.Musaitlikler.Count);

        // Hesap "Veteriner" rolündedir ve giriş yapabilir.
        using (var scope = _app.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True(await um.IsInRoleAsync((await um.FindByEmailAsync(email))!, Roller.Veteriner));
        }
        await _app.GirisYapmisIstemciAsync(email, "gizli1");

        // Düzenleme: tek hizmet, tek gün; uzmanlık kaldırılır
        var form = (await VeterinerFormuAsync("Zeynep Kaya Demir")).Where(kv => kv.Key != "SeciliUzmanliklar").ToList();
        var ilkHizmet = form.First(kv => kv.Key == "SeciliHizmetler");
        form.RemoveAll(kv => kv.Key == "SeciliHizmetler" || kv.Key.StartsWith("Musaitlikler"));
        form.Add(ilkHizmet);
        form.AddRange(Plan("Musaitlikler", "14:00", "17:00", DayOfWeek.Friday));
        var guncelle = await admin.FormListesiGonderAsync($"/Admin/Veterinerler/Edit/{vet.Id}", form);
        Assert.Equal(HttpStatusCode.Redirect, guncelle.StatusCode);

        var guncel = await DbAsync(db => db.Veterinerler
            .Include(v => v.Hizmetler).Include(v => v.Uzmanliklar).Include(v => v.Musaitlikler)
            .FirstAsync(v => v.Id == vet.Id));
        Assert.Equal("Zeynep Kaya Demir", guncel.AdSoyad);
        Assert.Single(guncel.Hizmetler);
        Assert.Empty(guncel.Uzmanliklar);
        Assert.Equal(DayOfWeek.Friday, Assert.Single(guncel.Musaitlikler).Gun);

        // Silme: randevusu olmayan hekim silinir, giriş hesabı da kaldırılır.
        await admin.FormGonderAsync($"/Admin/Veterinerler/Delete/{vet.Id}", new Dictionary<string, string>());
        Assert.False(await DbAsync(db => db.Veterinerler.AnyAsync(v => v.Id == vet.Id)));
        Assert.False(await DbAsync(db => db.Users.AnyAsync(u => u.Email == email)));
    }

    [Fact]
    public async Task Veteriner_MusaitlikKlinikSaatleriDisindaOlamaz()
    {
        var admin = await AdminAsync();
        var form = (await VeterinerFormuAsync("Saat Dışı Hekim")).Where(kv => !kv.Key.StartsWith("Musaitlikler")).ToList();
        form.AddRange(Plan("Musaitlikler", "07:00", "12:00", DayOfWeek.Monday));   // klinik 09:00'da açılıyor
        form.AddRange(Plan("Musaitlikler", "10:00", "12:00", DayOfWeek.Sunday).Where(kv => kv.Key.StartsWith("Musaitlikler[6]") && !kv.Key.EndsWith(".Gun")));

        var html = await (await admin.FormListesiGonderAsync("/Admin/Veterinerler/Create", form)).Content.ReadAsStringAsync();

        Assert.Contains("Pazartesi müsaitliği klinik saatleri (09:00–18:00) içinde olmalıdır.", html);
        Assert.Contains("Klinik Pazar günü kapalı.", html);
        Assert.False(await DbAsync(db => db.Veterinerler.AnyAsync(v => v.AdSoyad == "Saat Dışı Hekim")));
    }

    [Fact]
    public async Task Veteriner_BaskaKlinigeAitHizmetSecilemez()
    {
        var admin = await AdminAsync();

        // İkinci bir klinik ve ona ait hizmet oluşturulur.
        var digerHizmetId = await DbAsync(async db =>
        {
            var k = new Klinik { Ad = "Diğer Klinik " + Guid.NewGuid().ToString("N")[..4], Adres = "x", Telefon = "0264 333 33 33" };
            var h = new Hizmet { Klinik = k, Ad = "Özel Hizmet", SureDakika = 30, Ucret = 100 };
            db.Hizmetler.Add(h);
            await db.SaveChangesAsync();
            return h.Id;
        });

        var form = await VeterinerFormuAsync("Yanlış Hizmetli Hekim");
        form.Add(new("SeciliHizmetler", digerHizmetId.ToString()));
        var html = await (await admin.FormListesiGonderAsync("/Admin/Veterinerler/Create", form)).Content.ReadAsStringAsync();

        Assert.Contains("Seçilen hizmetler hekimin kliniğine ait olmalıdır.", html);
    }

    [Fact]
    public async Task Veteriner_RandevusuVarsaSilinemez()
    {
        var admin = await AdminAsync();
        var id = await DbAsync(db => db.Veterinerler.Where(v => v.AdSoyad == "Ayşe Yılmaz").Select(v => v.Id).FirstAsync());

        await admin.FormGonderAsync($"/Admin/Veterinerler/Delete/{id}", new Dictionary<string, string>());

        Assert.True(await DbAsync(db => db.Veterinerler.AnyAsync(v => v.Id == id)));
    }

    [Fact]
    public async Task VeterinerListesi_UzmanligaGoreFiltrelenir()
    {
        var admin = await AdminAsync();
        var dermatolojiId = await DbAsync(db => db.Uzmanliklar.Where(u => u.Ad == "Dermatoloji").Select(u => u.Id).FirstAsync());

        var html = await admin.GetStringAsync($"/Admin/Veterinerler?uzmanlikId={dermatolojiId}");

        Assert.Contains("Mehmet Demir", html);
        Assert.DoesNotContain("Ayşe Yılmaz", html);
    }

    [Fact]
    public async Task VeterinerFormu_IstemciDogrulamasiVeHizmetSuzmeKoduIcerir()
    {
        var admin = await AdminAsync();
        var html = await admin.GetStringAsync("/Admin/Veterinerler/Create");

        Assert.Contains("data-val-required", html);
        Assert.Contains("data-klinik=", html);
        Assert.Contains("vk-plan-acik", html);
        Assert.Contains("type=\"time\"", html);
    }
}

/// <summary>Modül 2 gözden geçirmesinde bulunan açıklar için regresyon testleri.</summary>
public class Modul2_GuvenlikVeKuralTestleri : IClassFixture<TestUygulamasi>
{
    private readonly TestUygulamasi _app;

    public Modul2_GuvenlikVeKuralTestleri(TestUygulamasi app) => _app = app;

    private async Task<T> DbAsync<T>(Func<ApplicationDbContext, Task<T>> islem)
    {
        using var scope = _app.Services.CreateScope();
        return await islem(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private static IEnumerable<KeyValuePair<string, string>> TekGun(string onEk, DayOfWeek gun, string bas, string bit)
    {
        var gunler = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };
        for (var i = 0; i < 7; i++)
        {
            yield return new($"{onEk}[{i}].Gun", gunler[i].ToString());
            if (gunler[i] == gun)
            {
                yield return new($"{onEk}[{i}].Acik", "true");
                yield return new($"{onEk}[{i}].Baslangic", bas);
                yield return new($"{onEk}[{i}].Bitis", bit);
            }
        }
    }

    [Fact]
    public async Task VeterinerCreate_KullaniciIdDisaridanGonderilemez()
    {
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);
        var adminId = await DbAsync(db => db.Users.Where(u => u.Email == TestUygulamasi.AdminEmail).Select(u => u.Id).FirstAsync());
        var klinikId = await DbAsync(db => db.Klinikler.Select(k => k.Id).FirstAsync());
        var hizmetId = await DbAsync(db => db.Hizmetler.Where(h => h.KlinikId == klinikId).Select(h => h.Id).FirstAsync());

        var form = new List<KeyValuePair<string, string>>
        {
            new("Veteriner.KlinikId", klinikId.ToString()), new("Veteriner.AdSoyad", "Saldırgan Hekim"),
            new("Veteriner.KullaniciId", adminId),                       // overposting denemesi
            new("Veteriner.Musaitlikler[0].Gun", "Sunday"),               // navigasyon üzerinden kayıt ekleme denemesi
            new("SeciliHizmetler", hizmetId.ToString())
        };
        form.AddRange(TekGun("Musaitlikler", DayOfWeek.Monday, "10:00", "12:00"));
        await admin.FormListesiGonderAsync("/Admin/Veterinerler/Create", form);

        var vet = await DbAsync(db => db.Veterinerler.Include(v => v.Musaitlikler).FirstAsync(v => v.AdSoyad == "Saldırgan Hekim"));
        Assert.Null(vet.KullaniciId);
        Assert.Equal(DayOfWeek.Monday, Assert.Single(vet.Musaitlikler).Gun);
    }

    [Fact]
    public async Task HizmetCreate_NavigasyonUzerindenHekimEklenemez()
    {
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);
        var klinikId = await DbAsync(db => db.Klinikler.Select(k => k.Id).FirstAsync());
        var onceki = await DbAsync(db => db.Veterinerler.CountAsync());

        await admin.FormGonderAsync("/Admin/Hizmetler/Create", new()
        {
            ["Hizmet.KlinikId"] = klinikId.ToString(), ["Hizmet.Ad"] = "Overposting Hizmeti", ["Hizmet.SureDakika"] = "30", ["Hizmet.Ucret"] = "100",
            ["Hizmet.Veterinerler[0].AdSoyad"] = "Sahte Hekim", ["Hizmet.Veterinerler[0].KlinikId"] = klinikId.ToString()
        });

        Assert.True(await DbAsync(db => db.Hizmetler.AnyAsync(h => h.Ad == "Overposting Hizmeti")));
        Assert.Equal(onceki, await DbAsync(db => db.Veterinerler.CountAsync()));
    }

    [Fact]
    public async Task KlinikSaatleri_HekimMusaitliginiDisaridaBirakacakSekildeDaraltilamaz()
    {
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);
        var klinik = await DbAsync(db => db.Klinikler.FirstAsync(k => k.Ad == "Pati Veteriner Kliniği"));

        // Ayşe Yılmaz hafta içi 09:00-17:00 müsait; klinik yalnızca Pazartesi 12:00-14:00 açık yapılmak isteniyor.
        var form = new List<KeyValuePair<string, string>>
        {
            new("Klinik.Ad", klinik.Ad), new("Klinik.Adres", klinik.Adres), new("Klinik.Telefon", klinik.Telefon), new("Klinik.Aktif", "true")
        };
        form.AddRange(TekGun("Saatler", DayOfWeek.Monday, "12:00", "14:00"));
        var html = await (await admin.FormListesiGonderAsync($"/Admin/Klinikler/Edit/{klinik.Id}", form)).Content.ReadAsStringAsync();

        Assert.Contains("Ayşe Yılmaz:", html);
        Assert.Equal(6, await DbAsync(db => db.CalismaSaatleri.CountAsync(c => c.KlinikId == klinik.Id)));
    }

    [Fact]
    public async Task HekimeAtanmisHizmet_BaskaKlinigeTasinamaz()
    {
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);
        var hizmet = await DbAsync(db => db.Hizmetler.FirstAsync(h => h.Ad == "Kısırlaştırma"));
        var yeniKlinikId = await DbAsync(async db =>
        {
            var k = new Klinik { Ad = "Taşıma Kliniği", Adres = "x", Telefon = "0264 444 44 44" };
            db.Klinikler.Add(k);
            await db.SaveChangesAsync();
            return k.Id;
        });

        var html = await (await admin.FormGonderAsync($"/Admin/Hizmetler/Edit/{hizmet.Id}", new()
        {
            ["Hizmet.KlinikId"] = yeniKlinikId.ToString(), ["Hizmet.Ad"] = hizmet.Ad, ["Hizmet.SureDakika"] = "120", ["Hizmet.Ucret"] = "3500"
        })).Content.ReadAsStringAsync();

        Assert.Contains("kliniği değiştirilemez", html);
        Assert.Equal(hizmet.KlinikId, await DbAsync(db => db.Hizmetler.Where(h => h.Id == hizmet.Id).Select(h => h.KlinikId).FirstAsync()));
    }

    [Fact]
    public async Task AyniIsimKontrolu_BuyukKucukHarfVeBoslukDuyarsizdir()
    {
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);
        var html = await (await admin.FormGonderAsync("/Admin/Uzmanliklar/Create", new() { ["Ad"] = " cerrahi " })).Content.ReadAsStringAsync();
        Assert.Contains("Bu isimde bir uzmanlık zaten var.", html);
    }

    [Fact]
    public async Task DogrulamaMesajlari_TurkcedirVePlanIstemciDogrulamasiVardir()
    {
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);

        var form = await admin.GetStringAsync("/Admin/Hizmetler/Create");
        Assert.DoesNotContain("field is required", form);
        Assert.DoesNotContain("must be a number", form);

        var html = await (await admin.FormGonderAsync("/Admin/Hizmetler/Create", new()
        {
            ["Hizmet.KlinikId"] = "1", ["Hizmet.Ad"] = "X Hizmeti", ["Hizmet.SureDakika"] = "abc", ["Hizmet.Ucret"] = ""
        })).Content.ReadAsStringAsync();
        html = WebUtility.HtmlDecode(html);
        Assert.Contains("'abc' değeri Süre (dk) için geçerli değil.", html);
        Assert.DoesNotContain("is invalid", html);

        var vetForm = await admin.GetStringAsync("/Admin/Veterinerler/Create");
        Assert.Contains("data-val-vkplangerekli", vetForm);
        Assert.Contains("data-val-vkplansonra", vetForm);
    }
}
