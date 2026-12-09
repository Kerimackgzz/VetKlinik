using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using VetKlinik.Tests.Altyapi;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Tests;

/// <summary>Modül 1: veritabanı, seed, kimlik doğrulama, roller ve temel sayfalar.</summary>
public class Modul1_AltyapiTestleri : IClassFixture<TestUygulamasi>
{
    private readonly TestUygulamasi _app;

    public Modul1_AltyapiTestleri(TestUygulamasi app) => _app = app;

    [Fact]
    public async Task Anasayfa_SeedVerileriyleAcilir()
    {
        var html = await _app.Istemci().GetStringAsync("/");

        Assert.Contains("Pati Veteriner Kliniği", html);
        Assert.Contains("Genel Muayene", html);
        Assert.Contains("Ayşe Yılmaz", html);
        Assert.Contains("Pazartesi", html);
    }

    [Fact]
    public async Task Seed_UcRolVeAdminHesabiniOlusturur()
    {
        using var scope = _app.Services.CreateScope();
        var roller = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var kullanicilar = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var rol in new[] { Roller.Admin, Roller.Veteriner, Roller.Uye })
            Assert.True(await roller.RoleExistsAsync(rol), $"{rol} rolü yok");

        var admin = await kullanicilar.FindByEmailAsync(TestUygulamasi.AdminEmail);
        Assert.NotNull(admin);
        Assert.True(await kullanicilar.IsInRoleAsync(admin, Roller.Admin));
        Assert.True(await kullanicilar.CheckPasswordAsync(admin, "sau"));
    }

    [Fact]
    public async Task AdminPaneli_AnonimKullaniciyiGiriseYonlendirir()
    {
        var cevap = await _app.Istemci().GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, cevap.StatusCode);
        Assert.StartsWith("/Hesap/Giris", cevap.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task Admin_GirisYapincaPaneliGorur()
    {
        var istemci = await _app.GirisYapmisIstemciAsync(TestUygulamasi.AdminEmail);

        var cevap = await istemci.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.OK, cevap.StatusCode);
        Assert.Contains("Admin Paneli", await cevap.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HataliSifre_GirisYapamaz()
    {
        var cevap = await _app.Istemci().FormGonderAsync("/Hesap/Giris",
            new() { ["Email"] = TestUygulamasi.AdminEmail, ["Sifre"] = "yanlis" });

        Assert.Equal(HttpStatusCode.OK, cevap.StatusCode);
        Assert.Contains("E-posta veya şifre hatalı.", await cevap.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Kayit_UyeRoluVerirVeAdminPanelineErisemez()
    {
        var istemci = _app.Istemci();
        var email = $"yeni{Guid.NewGuid():N}@ornek.com";

        var kayit = await istemci.FormGonderAsync("/Hesap/Kayit", new()
        {
            ["AdSoyad"] = "Yeni Üye", ["Email"] = email, ["Sifre"] = "abc", ["SifreTekrar"] = "abc"
        });
        Assert.Equal(HttpStatusCode.Redirect, kayit.StatusCode);

        using (var scope = _app.Services.CreateScope())
        {
            var kullanicilar = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await kullanicilar.FindByEmailAsync(email);
            Assert.NotNull(user);
            Assert.Equal(new[] { Roller.Uye }, await kullanicilar.GetRolesAsync(user));
        }

        var admin = await istemci.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.Redirect, admin.StatusCode);
        Assert.StartsWith("/Hesap/ErisimEngellendi", admin.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task Kayit_SunucuTarafiDogrulamaHatalariniGosterir()
    {
        var cevap = await _app.Istemci().FormGonderAsync("/Hesap/Kayit", new()
        {
            ["AdSoyad"] = "", ["Email"] = "gecersiz", ["Sifre"] = "a", ["SifreTekrar"] = "b"
        });
        var html = await cevap.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, cevap.StatusCode);
        Assert.Contains("Ad soyad zorunludur.", html);
        Assert.Contains("Geçerli bir e-posta giriniz.", html);
        Assert.Contains("Şifreler eşleşmiyor.", html);
    }

    [Fact]
    public async Task Kayit_AyniEpostaIkinciKezKullanilamaz()
    {
        var cevap = await _app.Istemci().FormGonderAsync("/Hesap/Kayit", new()
        {
            ["AdSoyad"] = "Kopya Üye", ["Email"] = TestUygulamasi.UyeEmail, ["Sifre"] = "abc", ["SifreTekrar"] = "abc"
        });

        Assert.Contains("zaten kayıtlı", await cevap.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task KayitFormu_IstemciTarafiDogrulamaNitelikleriniIcerir()
    {
        var html = await _app.Istemci().GetStringAsync("/Hesap/Kayit");

        Assert.Contains("data-val-required", html);
        Assert.Contains("data-val-equalto", html);
        Assert.Contains("jquery.validate.unobtrusive", html);
    }

    [Fact]
    public async Task OlmayanSayfa_Turkce404Gosterir()
    {
        var cevap = await _app.Istemci().GetAsync("/olmayan/sayfa");

        Assert.Equal(HttpStatusCode.NotFound, cevap.StatusCode);
        Assert.Contains("Sayfa bulunamadı", await cevap.Content.ReadAsStringAsync());
    }
}
