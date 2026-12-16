using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetKlinik.Tests.Altyapi;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

/// <summary>
/// Modül 4: randevu sistemi — müsaitlik, hizmet süresine göre çakışma, onay mekanizması,
/// muayene notu ve randevu yetkilendirmesi.
/// Demo verisi: Ayşe Yılmaz Pzt–Cum 09–17 (Muayene 30 dk, Aşı 15 dk, Kısırlaştırma 120 dk),
/// Mehmet Demir Sal–Cmt 10–18; klinik Pzt–Cmt 09–18.
/// </summary>
public class Modul4_RandevuTestleri : IClassFixture<TestUygulamasi>
{
    private readonly TestUygulamasi _app;

    public Modul4_RandevuTestleri(TestUygulamasi app) => _app = app;

    // ------------------------------------------------------------ yardımcılar

    /// <summary>En az 7 gün sonraki pazartesiden itibaren n hafta sonrasının istenen günü (testler birbirinin saatine çakışmasın diye).</summary>
    private static DateOnly Gun(int hafta, DayOfWeek gun)
    {
        var bugun = DateTime.Today.AddDays(7);
        var pazartesi = bugun.AddDays(((int)DayOfWeek.Monday - (int)bugun.DayOfWeek + 7) % 7);
        return DateOnly.FromDateTime(pazartesi.AddDays(7 * hafta + ((int)gun + 6) % 7));
    }

    private async Task<T> DbAsync<T>(Func<ApplicationDbContext, Task<T>> islem)
    {
        using var scope = _app.Services.CreateScope();
        return await islem(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    private async Task<T> ServisAsync<T>(Func<RandevuServisi, Task<T>> islem)
    {
        using var scope = _app.Services.CreateScope();
        return await islem(scope.ServiceProvider.GetRequiredService<RandevuServisi>());
    }

    private Task<int> HizmetIdAsync(string ad) => DbAsync(db => db.Hizmetler.Where(h => h.Ad == ad).Select(h => h.Id).FirstAsync());
    private Task<int> HekimIdAsync(string ad) => DbAsync(db => db.Veterinerler.Where(v => v.AdSoyad == ad).Select(v => v.Id).FirstAsync());

    /// <summary>Yeni üye + bir hayvan oluşturur.</summary>
    private async Task<(KullaniciBaglami Baglam, string Email, int HayvanId)> UyeVeHayvanAsync(string hayvanAdi = "Test")
    {
        var email = $"r{Guid.NewGuid():N}@ornek.com";
        using var scope = _app.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = new ApplicationUser { UserName = email, Email = email, AdSoyad = "Randevu Üyesi" };
        await um.CreateAsync(user, "abc");
        await um.AddToRoleAsync(user, Roller.Uye);
        var hayvan = new EvcilHayvan { SahipId = user.Id, Ad = hayvanAdi, Tur = "Kedi", Irk = "Tekir", DogumTarihi = new DateOnly(2021, 1, 1), Kilo = 4 };
        db.EvcilHayvanlar.Add(hayvan);
        await db.SaveChangesAsync();
        return (new KullaniciBaglami(user.Id, false, false), email, hayvan.Id);
    }

    private async Task<RandevuSonucu> OlusturAsync(KullaniciBaglami k, int hayvanId, string hizmet, string hekim, DateOnly gun, int saat, int dakika = 0) =>
        await ServisAsync(async s => await s.OlusturAsync(
            new RandevuTalebi(hayvanId, await HizmetIdAsync(hizmet), await HekimIdAsync(hekim), gun.ToDateTime(new TimeOnly(saat, dakika))), k));

    private static readonly KullaniciBaglami Admin = new("admin", true, false);

    // ------------------------------------------------------------ uygun saatler

    [Fact]
    public async Task UygunSaatler_HekimMusaitligineVeHizmetSuresineGoreHesaplanir()
    {
        var pazartesi = Gun(0, DayOfWeek.Monday);
        var muayene = await HizmetIdAsync("Genel Muayene");

        var liste = await ServisAsync(s => s.UygunSaatlerAsync(muayene, pazartesi));

        // Pazartesi yalnızca Ayşe çalışır (Mehmet Sal–Cmt); 09:00–16:30 arası 15 dk aralıkla 31 başlangıç saati
        var ayse = Assert.Single(liste);
        Assert.Equal("Ayşe Yılmaz", ayse.AdSoyad);
        Assert.Equal(new TimeOnly(9, 0), ayse.Saatler.First());
        Assert.Equal(new TimeOnly(16, 30), ayse.Saatler.Last());   // 16:30 + 30 dk = 17:00 sığar
        Assert.Equal(31, ayse.Saatler.Count);

        // Kısırlaştırma 120 dk: en geç 15:00'te başlayabilir
        var kisir = await ServisAsync(async s => await s.UygunSaatlerAsync(await HizmetIdAsync("Kısırlaştırma"), pazartesi));
        Assert.Equal(new TimeOnly(15, 0), Assert.Single(kisir).Saatler.Last());

        // Salı her iki hekim de muayene verir
        Assert.Equal(2, (await ServisAsync(s => s.UygunSaatlerAsync(muayene, Gun(0, DayOfWeek.Tuesday)))).Count);

        // Pazar klinik kapalı
        Assert.Empty(await ServisAsync(s => s.UygunSaatlerAsync(muayene, Gun(0, DayOfWeek.Sunday))));
    }

    [Fact]
    public async Task UygunSaatler_DoluSaatleriHizmetSuresiyleBirlikteDisarinda_Birakir()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var gun = Gun(1, DayOfWeek.Monday);
        Assert.True((await OlusturAsync(k, hayvan, "Kısırlaştırma", "Ayşe Yılmaz", gun, 10)).Basarili);   // 10:00–12:00

        var saatler = Assert.Single(await ServisAsync(async s => await s.UygunSaatlerAsync(await HizmetIdAsync("Genel Muayene"), gun))).Saatler;

        Assert.Contains(new TimeOnly(9, 30), saatler);       // 09:30–10:00 bitişik, uygun
        Assert.DoesNotContain(new TimeOnly(9, 45), saatler); // 09:45–10:15 çakışır
        Assert.DoesNotContain(new TimeOnly(11, 45), saatler);
        Assert.Contains(new TimeOnly(12, 0), saatler);       // 12:00 bitişik, uygun
    }

    // ------------------------------------------------------------ oluşturma ve çakışma

    [Fact]
    public async Task Randevu_BekliyorDurumundaVeHizmetinSureVeUcretiyleOlusur()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var sonuc = await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", Gun(2, DayOfWeek.Monday), 9);

        Assert.True(sonuc.Basarili, string.Join(" ", sonuc.Hatalar));
        var r = await DbAsync(db => db.Randevular.SingleAsync(x => x.Id == sonuc.Randevu!.Id));
        Assert.Equal(RandevuDurumu.Bekliyor, r.Durum);
        Assert.Equal(30, r.SureDakika);
        Assert.Equal(500m, r.Ucret);
    }

    [Fact]
    public async Task Cakisma_HizmetSuresiDahilHesaplanirVeNedeniAciklanir()
    {
        var (k1, _, h1) = await UyeVeHayvanAsync();
        var (k2, _, h2) = await UyeVeHayvanAsync();
        var gun = Gun(3, DayOfWeek.Monday);

        Assert.True((await OlusturAsync(k1, h1, "Kısırlaştırma", "Ayşe Yılmaz", gun, 10)).Basarili);   // 10:00–12:00

        var cakisan = await OlusturAsync(k2, h2, "Genel Muayene", "Ayşe Yılmaz", gun, 11, 30);         // 11:30–12:00
        Assert.False(cakisan.Basarili);
        Assert.Contains(cakisan.Hatalar, h => h.Contains("10:00–12:00 arasında başka bir randevuda"));

        // Bitişik saat (12:00) uygundur; 09:45 başlayan muayene (10:15'e kadar) çakışır
        Assert.True((await OlusturAsync(k2, h2, "Genel Muayene", "Ayşe Yılmaz", gun, 12)).Basarili);
        Assert.False((await OlusturAsync(k2, h2, "Aşı Uygulaması", "Ayşe Yılmaz", gun, 9, 50)).Basarili);
    }

    [Fact]
    public async Task AyniHayvan_AyniSaatteIkiHekimdeRandevuAlamaz()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var sali = Gun(4, DayOfWeek.Tuesday);
        Assert.True((await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", sali, 11)).Basarili);

        var ikinci = await OlusturAsync(k, hayvan, "Genel Muayene", "Mehmet Demir", sali, 11, 15);

        Assert.Contains(ikinci.Hatalar, h => h.Contains("için bu saatlerde zaten bir randevu var"));
    }

    [Theory]
    [InlineData(DayOfWeek.Saturday, 10, 0, "Genel Muayene", "Cumartesi günleri çalışmıyor")]    // Ayşe cumartesi çalışmaz
    [InlineData(DayOfWeek.Monday, 16, 45, "Genel Muayene", "bu saatte müsait değil")]           // 16:45–17:15, müsaitlik 17:00'de biter
    [InlineData(DayOfWeek.Sunday, 10, 0, "Genel Muayene", "Klinik Pazar günleri kapalıdır")]
    [InlineData(DayOfWeek.Monday, 10, 7, "Genel Muayene", "5 dakikanın katı")]
    [InlineData(DayOfWeek.Monday, 10, 0, "Diş Temizliği", "hizmetini vermiyor")]
    public async Task UygunOlmayanTalep_NedeniyleReddedilir(DayOfWeek gun, int saat, int dakika, string hizmet, string beklenen)
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var sonuc = await OlusturAsync(k, hayvan, hizmet, "Ayşe Yılmaz", Gun(5, gun), saat, dakika);

        Assert.False(sonuc.Basarili);
        Assert.Contains(sonuc.Hatalar, h => h.Contains(beklenen));
    }

    [Fact]
    public async Task GecmisSaateVeBaskasininHayvaninaRandevuAlinamaz()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var (_, _, baskasininHayvani) = await UyeVeHayvanAsync();

        var gecmis = await ServisAsync(async s => await s.OlusturAsync(new RandevuTalebi(hayvan, await HizmetIdAsync("Genel Muayene"),
            await HekimIdAsync("Ayşe Yılmaz"), DateTime.Today.AddDays(-7).AddHours(10)), k));
        Assert.Contains(gecmis.Hatalar, h => h.Contains("Geçmiş bir tarih/saat"));

        var baskasi = await OlusturAsync(k, baskasininHayvani, "Genel Muayene", "Ayşe Yılmaz", Gun(6, DayOfWeek.Monday), 10);
        Assert.Contains("Evcil hayvan bulunamadı.", baskasi.Hatalar);
    }

    [Fact]
    public async Task PasifHekimeRandevuAlinamaz()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var mehmetId = await HekimIdAsync("Mehmet Demir");
        await DbAsync(async db => { await db.Veterinerler.Where(v => v.Id == mehmetId).ExecuteUpdateAsync(x => x.SetProperty(v => v.Aktif, false)); return 0; });
        try
        {
            var sonuc = await OlusturAsync(k, hayvan, "Genel Muayene", "Mehmet Demir", Gun(7, DayOfWeek.Tuesday), 11);
            Assert.Contains(sonuc.Hatalar, h => h.Contains("randevu kabul etmiyor"));
            Assert.DoesNotContain(await ServisAsync(async s => await s.UygunSaatlerAsync(await HizmetIdAsync("Genel Muayene"), Gun(7, DayOfWeek.Tuesday))),
                h => h.VeterinerId == mehmetId);
        }
        finally
        {
            await DbAsync(async db => { await db.Veterinerler.Where(v => v.Id == mehmetId).ExecuteUpdateAsync(x => x.SetProperty(v => v.Aktif, true)); return 0; });
        }
    }

    // ------------------------------------------------------------ onay mekanizması ve muayene notu

    [Fact]
    public async Task OnayReddetVeTamamlama_DurumKurallarinaUyar()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var gun = Gun(8, DayOfWeek.Monday);
        var r1 = (await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", gun, 10)).Randevu!.Id;

        // Onaylanmadan tamamlanamaz
        Assert.False((await ServisAsync(s => s.TamamlaAsync(r1, "not", Admin))).Basarili);
        Assert.True((await ServisAsync(s => s.OnaylaAsync(r1, Admin))).Basarili);
        Assert.False((await ServisAsync(s => s.OnaylaAsync(r1, Admin))).Basarili);   // ikinci kez onaylanamaz

        // Randevu saati gelmeden tamamlanamaz
        var erken = await ServisAsync(s => s.TamamlaAsync(r1, "Genel durum iyi.", Admin));
        Assert.Contains("Randevu saati gelmeden muayene tamamlanamaz.", erken.Hatalar);

        // Reddedilen randevu saati boşaltır
        var r2 = (await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", gun, 14)).Randevu!.Id;
        Assert.False((await ServisAsync(s => s.ReddetAsync(r2, "", Admin))).Basarili);   // neden zorunlu
        Assert.True((await ServisAsync(s => s.ReddetAsync(r2, "Hekim izinli", Admin))).Basarili);
        Assert.True((await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", gun, 14)).Basarili);

        // Üye onaylayamaz
        var r3 = (await OlusturAsync(k, hayvan, "Aşı Uygulaması", "Ayşe Yılmaz", gun, 15)).Randevu!.Id;
        Assert.False((await ServisAsync(s => s.OnaylaAsync(r3, k))).Basarili);

        // Zaman randevu gününe ilerletilir (saat 13:00): 10:00'daki randevu artık geçmişte
        _app.Saat.Ayarla(gun.ToDateTime(new TimeOnly(13, 0)));
        try
        {
            Assert.False((await ServisAsync(s => s.TamamlaAsync(r1, "  ", Admin))).Basarili);   // not boş olamaz
            Assert.Contains("Saati geçmiş onaylı randevu reddedilemez; muayene notu girerek tamamlayınız.",
                (await ServisAsync(s => s.ReddetAsync(r1, "gelmedi", Admin))).Hatalar);
            Assert.True((await ServisAsync(s => s.TamamlaAsync(r1, "Genel durum iyi.", Admin))).Basarili);
            Assert.True((await ServisAsync(s => s.TamamlaAsync(r1, "Not güncellendi.", Admin))).Basarili);   // not sonradan düzeltilebilir
            Assert.False((await ServisAsync(s => s.ReddetAsync(r1, "geç", Admin))).Basarili);   // tamamlanan reddedilemez

            // Saati geçmiş ama bekleyen randevu yine de onaylanabilir (hasta gelmiş olabilir)
            var gecmisBekleyen = await DbAsync(async db =>
            {
                var r = new Randevu { EvcilHayvanId = hayvan, VeterinerId = await HekimIdAsync("Ayşe Yılmaz"), HizmetId = await HizmetIdAsync("Aşı Uygulaması"),
                                      Baslangic = gun.ToDateTime(new TimeOnly(11, 0)), SureDakika = 15, Ucret = 350 };
                db.Randevular.Add(r);
                await db.SaveChangesAsync();
                return r.Id;
            });
            Assert.True((await ServisAsync(s => s.OnaylaAsync(gecmisBekleyen, Admin))).Basarili);
        }
        finally
        {
            _app.Saat.Sifirla();
        }
    }

    [Fact]
    public async Task Veteriner_YalnizcaKendiRandevusunuGorurVeOnaylar_NotuSahibiGorur()
    {
        var (k, email, hayvan) = await UyeVeHayvanAsync("Muayeneli");
        var id = (await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", Gun(9, DayOfWeek.Monday), 10)).Randevu!.Id;

        // Mehmet (başka hekim) bu randevuyu göremez ve onaylayamaz
        var mehmet = await _app.GirisYapmisIstemciAsync("mehmet.demir@vetklinik.com");
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.GetAsync($"/VeterinerPanel/Details/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await mehmet.FormGonderAsync($"/VeterinerPanel/Onayla/{id}", new Dictionary<string, string>(), "/VeterinerPanel")).StatusCode);

        // Ayşe görür, onaylar ve muayene notunu girer
        var ayse = await _app.GirisYapmisIstemciAsync(TestUygulamasi.VeterinerEmail);
        Assert.Contains("Muayeneli", await ayse.GetStringAsync("/VeterinerPanel"));
        await ayse.FormGonderAsync($"/VeterinerPanel/Onayla/{id}", new Dictionary<string, string>(), $"/VeterinerPanel/Details/{id}");
        Assert.Equal(RandevuDurumu.Onaylandi, await DbAsync(db => db.Randevular.Where(r => r.Id == id).Select(r => r.Durum).FirstAsync()));

        _app.Saat.Ayarla(Gun(9, DayOfWeek.Monday).ToDateTime(new TimeOnly(10, 40)));   // muayene saati geldi
        try
        {
            // Kimlik çerezi de uygulamanın saatine göre değerlendirildiğinden yeniden giriş yapılır
            ayse = await _app.GirisYapmisIstemciAsync(TestUygulamasi.VeterinerEmail);
            await ayse.FormGonderAsync($"/VeterinerPanel/Tamamla/{id}", new() { ["MuayeneNotu"] = "Kulak enfeksiyonu, damla verildi." }, $"/VeterinerPanel/Details/{id}");
        }
        finally
        {
            _app.Saat.Sifirla();
        }
        var r = await DbAsync(db => db.Randevular.SingleAsync(x => x.Id == id));
        Assert.Equal(RandevuDurumu.Tamamlandi, r.Durum);

        // Hayvan sahibi notu hem randevu detayında hem hayvanın geçmişinde görür
        var uye = await _app.GirisYapmisIstemciAsync(email, "abc");
        Assert.Contains("Kulak enfeksiyonu, damla verildi.", await uye.GetStringAsync($"/Randevular/Details/{id}"));
        Assert.Contains("Kulak enfeksiyonu, damla verildi.", await uye.GetStringAsync($"/EvcilHayvanlar/Details/{hayvan}"));
    }

    // ------------------------------------------------------------ MVC akışı ve yetkilendirme

    [Fact]
    public async Task Uye_FormdanRandevuAlir_CakismadaUyarilir_IptalEder()
    {
        var (_, email, hayvan) = await UyeVeHayvanAsync("Formlu");
        var uye = await _app.GirisYapmisIstemciAsync(email, "abc");
        var gun = Gun(10, DayOfWeek.Monday).ToString("yyyy-MM-dd");
        Dictionary<string, string> Form(string saat) => new()
        {
            ["EvcilHayvanId"] = hayvan.ToString(), ["HizmetId"] = HizmetIdAsync("Genel Muayene").Result.ToString(),
            ["VeterinerId"] = HekimIdAsync("Ayşe Yılmaz").Result.ToString(), ["Tarih"] = gun, ["Saat"] = saat, ["SahipNotu"] = "Öksürük"
        };

        var cevap = await uye.FormGonderAsync("/Randevular/Create", Form("10:00"));
        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
        var id = int.Parse(cevap.Headers.Location!.OriginalString.Split('/').Last());

        // Aynı saat tekrar: sunucu kullanıcıyı nedeniyle uyarır
        var html = await (await uye.FormGonderAsync("/Randevular/Create", Form("10:15"))).Content.ReadAsStringAsync();
        Assert.Contains("başka bir randevuda", html);

        // AJAX uygun saatler: 10:00 ve 10:15 artık listede yok
        var json = await uye.GetStringAsync($"/Randevular/UygunSaatler?hizmetId={await HizmetIdAsync("Genel Muayene")}&tarih={gun}");
        var saatler = JsonDocument.Parse(json).RootElement[0].GetProperty("saatler").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.DoesNotContain("10:00", saatler);
        Assert.DoesNotContain("10:15", saatler);
        Assert.Contains("10:30", saatler);

        // İptal
        await uye.FormGonderAsync($"/Randevular/Iptal/{id}", new Dictionary<string, string>(), $"/Randevular/Details/{id}");
        Assert.Equal(RandevuDurumu.IptalEdildi, await DbAsync(db => db.Randevular.Where(r => r.Id == id).Select(r => r.Durum).FirstAsync()));
    }

    [Fact]
    public async Task Uye_BekleyenRandevusunuDegistirebilir()
    {
        var (k, email, hayvan) = await UyeVeHayvanAsync();
        var id = (await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", Gun(11, DayOfWeek.Monday), 10)).Randevu!.Id;
        var uye = await _app.GirisYapmisIstemciAsync(email, "abc");

        var cevap = await uye.FormGonderAsync($"/Randevular/Edit/{id}", new()
        {
            ["EvcilHayvanId"] = hayvan.ToString(), ["HizmetId"] = (await HizmetIdAsync("Dermatolojik Muayene")).ToString(),
            ["VeterinerId"] = (await HekimIdAsync("Mehmet Demir")).ToString(), ["Tarih"] = Gun(11, DayOfWeek.Tuesday).ToString("yyyy-MM-dd"), ["Saat"] = "14:00"
        });

        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
        var r = await DbAsync(db => db.Randevular.Include(x => x.Hizmet).SingleAsync(x => x.Id == id));
        Assert.Equal("Dermatolojik Muayene", r.Hizmet!.Ad);
        Assert.Equal(45, r.SureDakika);
        Assert.Equal(700m, r.Ucret);
    }

    [Fact]
    public async Task BaskaUyeninRandevusu_IdDegistirilerekGorulemezIptalEdilemez()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var id = (await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", Gun(12, DayOfWeek.Monday), 10)).Randevu!.Id;
        var (_, digerEmail, _) = await UyeVeHayvanAsync();
        var diger = await _app.GirisYapmisIstemciAsync(digerEmail, "abc");

        Assert.Equal(HttpStatusCode.NotFound, (await diger.GetAsync($"/Randevular/Details/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await diger.GetAsync($"/Randevular/Edit/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await diger.FormGonderAsync($"/Randevular/Iptal/{id}", new Dictionary<string, string>(), "/Randevular/Create")).StatusCode);
        Assert.Equal(RandevuDurumu.Bekliyor, await DbAsync(db => db.Randevular.Where(r => r.Id == id).Select(r => r.Durum).FirstAsync()));

        // Üye veteriner paneline ve admin randevularına giremez
        Assert.StartsWith("/Hesap/ErisimEngellendi", (await diger.GetAsync("/VeterinerPanel")).Headers.Location!.PathAndQuery);
        Assert.StartsWith("/Hesap/ErisimEngellendi", (await diger.GetAsync("/Admin/Randevular")).Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task Admin_TumRandevulariFiltrelerOnaylarVeSiler()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync("AdminTest");
        var gun = Gun(13, DayOfWeek.Monday);
        var id = (await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", gun, 10)).Randevu!.Id;
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);

        var liste = await admin.GetStringAsync($"/Admin/Randevular?durum=Bekliyor&tarih={gun:yyyy-MM-dd}");
        Assert.Contains("AdminTest", liste);

        await admin.FormGonderAsync($"/Admin/Randevular/Onayla/{id}", new Dictionary<string, string>(), $"/Admin/Randevular/Details/{id}");
        Assert.Equal(RandevuDurumu.Onaylandi, await DbAsync(db => db.Randevular.Where(r => r.Id == id).Select(r => r.Durum).FirstAsync()));

        await admin.FormGonderAsync($"/Admin/Randevular/Delete/{id}", new Dictionary<string, string>());
        Assert.False(await DbAsync(db => db.Randevular.AnyAsync(r => r.Id == id)));

        // Tamamlanmış (demo) randevu silinemez
        var tamamlanan = await DbAsync(db => db.Randevular.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Select(r => r.Id).FirstAsync());
        await admin.FormGonderAsync($"/Admin/Randevular/Delete/{tamamlanan}", new Dictionary<string, string>(), $"/Admin/Randevular/Details/{tamamlanan}");
        Assert.True(await DbAsync(db => db.Randevular.AnyAsync(r => r.Id == tamamlanan)));
    }

    [Fact]
    public async Task EsZamanliIstekler_AyniSaatiIkiKezVermez()
    {
        var gun = Gun(14, DayOfWeek.Monday);
        var uyeler = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => UyeVeHayvanAsync()));

        var sonuclar = await Task.WhenAll(uyeler.Select(u => OlusturAsync(u.Baglam, u.HayvanId, "Genel Muayene", "Ayşe Yılmaz", gun, 11)));

        Assert.Equal(1, sonuclar.Count(s => s.Basarili));
    }

    // ------------------------------------------------------------ gözden geçirme regresyonları

    [Fact]
    public async Task UygunSaatler_HayvaninDigerRandevusunuVeDuzenlenenRandevuyuHesabaKatar()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var sali = Gun(15, DayOfWeek.Tuesday);
        var muayene = await HizmetIdAsync("Genel Muayene");
        var randevu = (await OlusturAsync(k, hayvan, "Genel Muayene", "Ayşe Yılmaz", sali, 11)).Randevu!.Id;   // 11:00–11:30

        // Hayvan Ayşe'de randevulu iken Mehmet'in 11:00 / 11:15 saatleri de önerilmez
        var liste = await ServisAsync(s => s.UygunSaatlerAsync(muayene, sali, null, hayvan));
        var mehmet = liste.Single(h => h.AdSoyad == "Mehmet Demir").Saatler;
        Assert.DoesNotContain(new TimeOnly(11, 0), mehmet);
        Assert.Contains(new TimeOnly(11, 30), mehmet);

        // Randevu düzenlenirken kendi saati boş görünür
        var duzenleme = await ServisAsync(s => s.UygunSaatlerAsync(muayene, sali, null, hayvan, randevu));
        Assert.Contains(new TimeOnly(11, 0), duzenleme.Single(h => h.AdSoyad == "Ayşe Yılmaz").Saatler);
    }

    [Fact]
    public async Task SaniyeVeMilisaniyeliSaatReddedilir()
    {
        var (k, _, hayvan) = await UyeVeHayvanAsync();
        var sonuc = await ServisAsync(async s => await s.OlusturAsync(new RandevuTalebi(hayvan, await HizmetIdAsync("Genel Muayene"),
            await HekimIdAsync("Ayşe Yılmaz"), Gun(16, DayOfWeek.Monday).ToDateTime(new TimeOnly(10, 0, 0, 500))), k));

        Assert.Contains(sonuc.Hatalar, h => h.Contains("5 dakikanın katı"));
    }

    // ------------------------------------------------------------ Admin: randevu ekleme ve düzenleme (tam CRUD)

    [Fact]
    public async Task Admin_UyeAdinaRandevuOlusturur_OnayliRandevuyuYenidenPlanlar()
    {
        var (_, _, hayvan) = await UyeVeHayvanAsync("Telefonla");
        var admin = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);
        var gun = Gun(17, DayOfWeek.Monday);
        var muayene = (await HizmetIdAsync("Genel Muayene")).ToString();
        var ayse = (await HekimIdAsync("Ayşe Yılmaz")).ToString();
        Dictionary<string, string> Form(string saat) => new()
        {
            ["EvcilHayvanId"] = hayvan.ToString(), ["HizmetId"] = muayene, ["VeterinerId"] = ayse,
            ["Tarih"] = gun.ToString("yyyy-MM-dd"), ["Saat"] = saat
        };

        // Form sayfası tüm üyelerin hayvanlarını sahibinin adıyla listeler; uygun saatler admin alanından gelir
        var sayfa = await admin.GetStringAsync("/Admin/Randevular/Create");
        Assert.Contains("Telefonla (Kedi) — Randevu Üyesi", sayfa);
        Assert.Contains("data-url=\"/Admin/Randevular/UygunSaatler\"", sayfa);
        var json = await admin.GetStringAsync($"/Admin/Randevular/UygunSaatler?hizmetId={muayene}&tarih={gun:yyyy-MM-dd}");
        Assert.Contains("\"09:00\"", json);

        var olustur = await admin.FormGonderAsync("/Admin/Randevular/Create", Form("10:00"));
        Assert.Equal(HttpStatusCode.Redirect, olustur.StatusCode);
        var id = int.Parse(olustur.Headers.Location!.OriginalString.Split('/').Last());
        Assert.Equal(RandevuDurumu.Bekliyor, await DbAsync(db => db.Randevular.Where(r => r.Id == id).Select(r => r.Durum).FirstAsync()));

        // Çakışan saat: aynı kurallar admin için de geçerli
        var cakisma = await (await admin.FormGonderAsync("/Admin/Randevular/Create", Form("10:15"))).Content.ReadAsStringAsync();
        Assert.Contains("başka bir randevuda", cakisma);

        // Onaylanmış randevu admin tarafından yeniden planlanabilir; durum korunur
        Assert.True((await ServisAsync(s => s.OnaylaAsync(id, Admin))).Basarili);
        var duzenle = await admin.FormGonderAsync($"/Admin/Randevular/Edit/{id}", Form("14:00"));
        Assert.Equal(HttpStatusCode.Redirect, duzenle.StatusCode);
        var r = await DbAsync(db => db.Randevular.SingleAsync(x => x.Id == id));
        Assert.Equal(new TimeOnly(14, 0), TimeOnly.FromDateTime(r.Baslangic));
        Assert.Equal(RandevuDurumu.Onaylandi, r.Durum);
    }
}
