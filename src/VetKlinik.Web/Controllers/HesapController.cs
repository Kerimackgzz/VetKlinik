using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;

namespace VetKlinik.Web.Controllers;

/// <summary>Kayıt, giriş ve çıkış işlemleri.</summary>
public class HesapController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public HesapController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [HttpGet]
    public IActionResult Giris(string? returnUrl = null) => View(new GirisViewModel { ReturnUrl = returnUrl });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Giris(GirisViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        // Arka arkaya hatalı denemelerde hesap geçici olarak kilitlenir (kaba kuvvet saldırısına karşı).
        var sonuc = await _signInManager.PasswordSignInAsync(model.Email, model.Sifre, model.BeniHatirla, lockoutOnFailure: true);
        if (!sonuc.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "E-posta veya şifre hatalı.");
            return View(model);
        }

        // Yalnızca site içi adreslere dönülür (açık yönlendirme açığını engeller).
        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return LocalRedirect(model.ReturnUrl);

        var user = await _userManager.FindByEmailAsync(model.Email);
        return await RoleGoreYonlendirAsync(user!);
    }

    [HttpGet]
    public IActionResult Kayit() => View(new KayitViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Kayit(KayitViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            AdSoyad = model.AdSoyad,
            PhoneNumber = model.Telefon
        };
        var sonuc = await _userManager.CreateAsync(user, model.Sifre);
        if (!sonuc.Succeeded)
        {
            // E-posta aynı zamanda kullanıcı adı olduğundan "kullanıcı adı alınmış" hatası tekrar gösterilmez.
            foreach (var hata in sonuc.Errors.Where(e => e.Code != "DuplicateUserName"))
                ModelState.AddModelError(string.Empty, hata.Description);
            return View(model);
        }

        // Kayıt olan herkes "Üye" (hayvan sahibi) rolünü alır.
        var rolSonuc = await _userManager.AddToRoleAsync(user, Roller.Uye);
        if (!rolSonuc.Succeeded)
            throw new InvalidOperationException("Üye rolü atanamadı.");
        await _signInManager.SignInAsync(user, isPersistent: false);
        TempData["Basari"] = $"Hoş geldiniz {user.AdSoyad}! Kaydınız oluşturuldu.";
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> Cikis()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult ErisimEngellendi() => View();

    // ---------------- Kişisel API anahtarı (REST API ve MCP istemcileri için) ----------------

    [HttpGet, Authorize]
    public async Task<IActionResult> ApiAnahtari()
    {
        var user = await _userManager.GetUserAsync(User);
        ViewBag.AnahtarVar = await VetKlinik.Web.Api.ApiAnahtari.VarMiAsync(_userManager, user!);
        ViewBag.YeniAnahtar = TempData["YeniAnahtar"] as string;   // yalnızca oluşturulduğu an bir kez gösterilir
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> ApiAnahtariOlustur()
    {
        var user = await _userManager.GetUserAsync(User);
        TempData["YeniAnahtar"] = await VetKlinik.Web.Api.ApiAnahtari.OlusturAsync(_userManager, user!);   // eski anahtar geçersiz olur
        return RedirectToAction(nameof(ApiAnahtari));
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize]
    public async Task<IActionResult> ApiAnahtariIptal()
    {
        var user = await _userManager.GetUserAsync(User);
        await VetKlinik.Web.Api.ApiAnahtari.IptalEtAsync(_userManager, user!);
        TempData["Basari"] = "API anahtarınız iptal edildi.";
        return RedirectToAction(nameof(ApiAnahtari));
    }

    private async Task<IActionResult> RoleGoreYonlendirAsync(ApplicationUser user)
    {
        if (await _userManager.IsInRoleAsync(user, Roller.Admin))
            return RedirectToAction("Index", "Panel", new { area = "Admin" });
        if (await _userManager.IsInRoleAsync(user, Roller.Veteriner))
            return RedirectToAction("Index", "VeterinerPanel");
        return RedirectToAction("Index", "Home");
    }
}
