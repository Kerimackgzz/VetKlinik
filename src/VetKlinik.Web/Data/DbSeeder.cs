using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Data;

/// <summary>
/// Uygulama ilk açıldığında migration'ları uygular; rolleri, admin hesabını ve demo verilerini ekler.
/// Hesap bilgileri appsettings.json içindeki "Seed" bölümünden okunur.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var config = sp.GetRequiredService<IConfiguration>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();

        await db.Database.MigrateAsync();

        foreach (var rol in Roller.Tumu)
        {
            if (!await roleManager.RoleExistsAsync(rol))
                await roleManager.CreateAsync(new IdentityRole(rol));
        }

        var adminEmail = config["Seed:AdminEmail"] ?? "ogrencinumarasi@sakarya.edu.tr";
        var adminSifre = config["Seed:AdminSifre"] ?? "sau";
        await KullaniciOlusturAsync(userManager, adminEmail, adminSifre, "Sistem Yöneticisi", Roller.Admin);

        if (config.GetValue("Seed:DemoVeri", true) && !await db.Klinikler.AnyAsync())
            await DemoVeriEkleAsync(db, userManager, config["Seed:DemoSifre"] ?? "sau");
    }

    private static async Task<ApplicationUser> KullaniciOlusturAsync(
        UserManager<ApplicationUser> userManager, string email, string sifre, string adSoyad, string rol)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, AdSoyad = adSoyad };
            var sonuc = await userManager.CreateAsync(user, sifre);
            if (!sonuc.Succeeded)
                throw new InvalidOperationException(
                    $"{email} oluşturulamadı: {string.Join(", ", sonuc.Errors.Select(e => e.Description))}");
        }
        if (!await userManager.IsInRoleAsync(user, rol))
            await userManager.AddToRoleAsync(user, rol);
        return user;
    }

    private static async Task DemoVeriEkleAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager, string sifre)
    {
        var uzmanliklar = new[] { "Küçük Hayvan", "Egzotik Hayvan", "Cerrahi", "Dermatoloji", "Dahiliye", "Diş Hekimliği" }
            .Select(ad => new Uzmanlik { Ad = ad }).ToList();
        db.Uzmanliklar.AddRange(uzmanliklar);

        var klinik = new Klinik
        {
            Ad = "Pati Veteriner Kliniği",
            Adres = "Kemalpaşa Mah. Üniversite Cad. No:12 Serdivan / Sakarya",
            Telefon = "0264 000 00 00",
            Email = "iletisim@patiklinik.example"
        };
        foreach (var gun in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday })
            klinik.CalismaSaatleri.Add(new CalismaSaati { Gun = gun, Acilis = new TimeOnly(9, 0), Kapanis = new TimeOnly(18, 0) });

        var muayene = new Hizmet { Klinik = klinik, Ad = "Genel Muayene", SureDakika = 30, Ucret = 500, Aciklama = "Genel sağlık kontrolü ve fiziksel muayene." };
        var asi = new Hizmet { Klinik = klinik, Ad = "Aşı Uygulaması", SureDakika = 15, Ucret = 350, Aciklama = "Karma, kuduz, parazit vb. aşı uygulamaları." };
        var kisir = new Hizmet { Klinik = klinik, Ad = "Kısırlaştırma", SureDakika = 120, Ucret = 3500, Aciklama = "Genel anestezi altında kısırlaştırma operasyonu." };
        var dis = new Hizmet { Klinik = klinik, Ad = "Diş Temizliği", SureDakika = 60, Ucret = 1500, Aciklama = "Diş taşı temizliği ve ağız bakımı." };
        var tiras = new Hizmet { Klinik = klinik, Ad = "Tıraş ve Bakım", SureDakika = 90, Ucret = 800, Aciklama = "Yıkama, tıraş, tırnak ve kulak bakımı." };
        var derma = new Hizmet { Klinik = klinik, Ad = "Dermatolojik Muayene", SureDakika = 45, Ucret = 700, Aciklama = "Deri ve tüy problemleri muayenesi." };
        db.Hizmetler.AddRange(muayene, asi, kisir, dis, tiras, derma);

        var ayseUser = await KullaniciOlusturAsync(userManager, "ayse.yilmaz@vetklinik.com", sifre, "Dr. Ayşe Yılmaz", Roller.Veteriner);
        var mehmetUser = await KullaniciOlusturAsync(userManager, "mehmet.demir@vetklinik.com", sifre, "Dr. Mehmet Demir", Roller.Veteriner);

        var ayse = new Veteriner
        {
            Klinik = klinik, AdSoyad = "Ayşe Yılmaz", Unvan = "Uzm. Vet. Hekim", Telefon = "0555 000 00 01",
            KullaniciId = ayseUser.Id, Biyografi = "Küçük hayvan hekimliği ve yumuşak doku cerrahisi.",
            Uzmanliklar = { uzmanliklar[0], uzmanliklar[2] },
            Hizmetler = { muayene, asi, kisir }
        };
        foreach (var gun in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
            ayse.Musaitlikler.Add(new Musaitlik { Gun = gun, Baslangic = new TimeOnly(9, 0), Bitis = new TimeOnly(17, 0) });

        var mehmet = new Veteriner
        {
            Klinik = klinik, AdSoyad = "Mehmet Demir", Unvan = "Vet. Hekim", Telefon = "0555 000 00 02",
            KullaniciId = mehmetUser.Id, Biyografi = "Egzotik hayvanlar ve dermatoloji.",
            Uzmanliklar = { uzmanliklar[1], uzmanliklar[3] },
            Hizmetler = { muayene, asi, dis, tiras, derma }
        };
        foreach (var gun in new[] { DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday })
            mehmet.Musaitlikler.Add(new Musaitlik { Gun = gun, Baslangic = new TimeOnly(10, 0), Bitis = new TimeOnly(18, 0) });

        db.Veterinerler.AddRange(ayse, mehmet);

        var uye = await KullaniciOlusturAsync(userManager, "uye@vetklinik.com", sifre, "Demo Üye", Roller.Uye);
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        var pamuk = new EvcilHayvan
        {
            SahipId = uye.Id, Ad = "Pamuk", Tur = "Kedi", Irk = "Van Kedisi", Cinsiyet = Cinsiyet.Disi,
            DogumTarihi = bugun.AddYears(-3).AddMonths(-2), Kilo = 4.2m,
            AsiKayitlari =
            {
                new AsiKaydi { AsiAdi = "Karma Aşı", YapildigiTarih = bugun.AddMonths(-11), SonrakiDozTarihi = bugun.AddMonths(1) },
                new AsiKaydi { AsiAdi = "Kuduz", YapildigiTarih = bugun.AddMonths(-5), SonrakiDozTarihi = bugun.AddMonths(7) },
                new AsiKaydi { AsiAdi = "İç Parazit", YapildigiTarih = bugun.AddMonths(-2), SonrakiDozTarihi = bugun.AddDays(10) }
            }
        };
        var karabas = new EvcilHayvan
        {
            SahipId = uye.Id, Ad = "Karabaş", Tur = "Köpek", Irk = "Kangal", Cinsiyet = Cinsiyet.Erkek,
            DogumTarihi = bugun.AddYears(-5), Kilo = 48.5m,
            AsiKayitlari =
            {
                new AsiKaydi { AsiAdi = "Kuduz", YapildigiTarih = bugun.AddMonths(-3), SonrakiDozTarihi = bugun.AddMonths(9) },
                new AsiKaydi { AsiAdi = "Lyme", YapildigiTarih = bugun.AddYears(-1).AddDays(-20), SonrakiDozTarihi = bugun.AddDays(-20), Notlar = "Dozu gecikmiş." }
            }
        };
        db.EvcilHayvanlar.AddRange(pamuk, karabas);

        // Geçmiş tarihli, tamamlanmış bir randevu (muayene notu ile) — demo amaçlı.
        var gecmis = SonrakiGun(DateTime.Today.AddDays(-14), DayOfWeek.Monday).AddHours(10);
        db.Randevular.Add(new Randevu
        {
            EvcilHayvan = pamuk, Veteriner = ayse, Hizmet = muayene, Baslangic = gecmis,
            SureDakika = muayene.SureDakika, Ucret = muayene.Ucret, Durum = RandevuDurumu.Tamamlandi,
            MuayeneNotu = "Genel durumu iyi. Kilo ideal aralıkta. Karma aşı hatırlatıldı.",
            OlusturmaTarihi = gecmis.AddDays(-3)
        });

        await db.SaveChangesAsync();
    }

    private static DateTime SonrakiGun(DateTime baslangic, DayOfWeek gun)
    {
        var fark = ((int)gun - (int)baslangic.DayOfWeek + 7) % 7;
        return baslangic.Date.AddDays(fark);
    }
}
