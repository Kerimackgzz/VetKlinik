using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Helpers;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;

namespace VetKlinik.Web.Areas.Admin.Controllers;

/// <summary>
/// Veteriner hekim CRUD işlemleri: uzmanlık alanları, verebildiği hizmetler,
/// haftalık müsaitlik saatleri ve hekimin giriş hesabı.
/// </summary>
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public class VeterinerlerController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinerlerController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    /// <summary>Hekim listesi; isim araması, kliniğe ve uzmanlığa göre filtreleme (LINQ).</summary>
    public async Task<IActionResult> Index(string? ara, int? klinikId, int? uzmanlikId)
    {
        var sorgu = _db.Veterinerler.AsNoTracking()
            .Include(v => v.Klinik)
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Kullanici)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(ara))
            sorgu = sorgu.Where(v => EF.Functions.Like(v.AdSoyad, $"%{ara.Trim()}%"));   // büyük/küçük harf duyarsız
        if (klinikId.HasValue)
            sorgu = sorgu.Where(v => v.KlinikId == klinikId);
        if (uzmanlikId.HasValue)
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => u.Id == uzmanlikId));

        ViewBag.Ara = ara;
        ViewBag.Klinikler = new SelectList(await _db.Klinikler.OrderBy(k => k.Ad).ToListAsync(), "Id", "Ad", klinikId);
        ViewBag.Uzmanliklar = new SelectList(await _db.Uzmanliklar.OrderBy(u => u.Ad).ToListAsync(), "Id", "Ad", uzmanlikId);
        return View(await sorgu.OrderBy(v => v.AdSoyad).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var vet = await _db.Veterinerler.AsNoTracking()
            .Include(v => v.Klinik)
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        return vet is null ? NotFound() : View(vet);
    }

    public async Task<IActionResult> Create()
    {
        var model = new VeterinerFormViewModel();
        // Varsayılan müsaitlik önerisi: hafta içi 09:00–17:00
        foreach (var g in model.Musaitlikler.Where(g => g.Gun is not (DayOfWeek.Saturday or DayOfWeek.Sunday)))
            (g.Acik, g.Baslangic, g.Bitis) = (true, new TimeOnly(9, 0), new TimeOnly(17, 0));
        return View(await FormHazirlaAsync(model));
    }

    [HttpPost]
    public async Task<IActionResult> Create(VeterinerFormViewModel model)
    {
        await FormKurallariniDogrulaAsync(model, mevcutKullaniciId: null);
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        // Overposting'e karşı yalnızca formdaki alanlarla yeni nesne oluşturulur
        // (ör. KullaniciId dışarıdan gönderilip başka bir hesaba bağlanamaz).
        var vet = new Veteriner
        {
            KlinikId = model.Veteriner.KlinikId,
            AdSoyad = model.Veteriner.AdSoyad.Trim(),
            Unvan = model.Veteriner.Unvan,
            Telefon = model.Veteriner.Telefon,
            Biyografi = model.Veteriner.Biyografi,
            Aktif = model.Veteriner.Aktif
        };
        await IliskileriUygulaAsync(vet, model);

        // Hekim kaydı ve giriş hesabı tek işlemde (transaction) oluşturulur; biri başarısız olursa ikisi de geri alınır.
        await using var islem = await _db.Database.BeginTransactionAsync();

        // E-posta girildiyse hekim için "Veteriner" rolünde giriş hesabı açılır.
        if (!string.IsNullOrWhiteSpace(model.HesapEmail))
        {
            var (kullanici, hatalar) = await HesapOlusturAsync(model.HesapEmail, model.HesapSifre!, vet.AdSoyad);
            if (kullanici is null)
            {
                foreach (var h in hatalar) ModelState.AddModelError(nameof(model.HesapEmail), h);
                return View(await FormHazirlaAsync(model));
            }
            vet.KullaniciId = kullanici.Id;
        }

        _db.Veterinerler.Add(vet);
        await _db.SaveChangesAsync();
        await islem.CommitAsync();
        TempData["Basari"] = $"{vet.AdSoyad} eklendi.";
        return RedirectToAction(nameof(Details), new { id = vet.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var vet = await _db.Veterinerler
            .Include(v => v.Uzmanliklar).Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler).Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null) return NotFound();

        var model = new VeterinerFormViewModel
        {
            Veteriner = vet,
            SeciliUzmanliklar = vet.Uzmanliklar.Select(u => u.Id).ToList(),
            SeciliHizmetler = vet.Hizmetler.Select(h => h.Id).ToList(),
            Musaitlikler = HaftalikPlan.Musaitliklerden(vet.Musaitlikler),
            MevcutHesapEmail = vet.Kullanici?.Email
        };
        return View(await FormHazirlaAsync(model));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, VeterinerFormViewModel model)
    {
        var vet = await _db.Veterinerler
            .Include(v => v.Uzmanliklar).Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler).Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null) return NotFound();

        model.Veteriner.Id = id;
        model.MevcutHesapEmail = vet.Kullanici?.Email;
        await FormKurallariniDogrulaAsync(model, vet.KullaniciId);
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        // Tüm değişiklikler tek işlemde kaydedilir (UserManager da aynı DbContext'i kullanır).
        await using var islem = await _db.Database.BeginTransactionAsync();

        // Yalnızca formdaki alanlar güncellenir (overposting'e karşı).
        vet.KlinikId = model.Veteriner.KlinikId;
        vet.AdSoyad = model.Veteriner.AdSoyad.Trim();
        vet.Unvan = model.Veteriner.Unvan;
        vet.Telefon = model.Veteriner.Telefon;
        vet.Biyografi = model.Veteriner.Biyografi;
        vet.Aktif = model.Veteriner.Aktif;

        vet.Uzmanliklar.Clear();
        vet.Hizmetler.Clear();
        _db.Musaitlikler.RemoveRange(vet.Musaitlikler);
        await IliskileriUygulaAsync(vet, model);

        if (vet.Kullanici is null && !string.IsNullOrWhiteSpace(model.HesapEmail))
        {
            // Hesabı olmayan hekime hesap açılır.
            var (kullanici, hatalar) = await HesapOlusturAsync(model.HesapEmail, model.HesapSifre!, vet.AdSoyad);
            if (kullanici is null)
            {
                foreach (var h in hatalar) ModelState.AddModelError(nameof(model.HesapEmail), h);
                return View(await FormHazirlaAsync(model));
            }
            vet.KullaniciId = kullanici.Id;
        }
        else if (vet.Kullanici is not null && !string.IsNullOrWhiteSpace(model.HesapSifre))
        {
            // Mevcut hesabın şifresi admin tarafından sıfırlanır.
            var token = await _userManager.GeneratePasswordResetTokenAsync(vet.Kullanici);
            var sonuc = await _userManager.ResetPasswordAsync(vet.Kullanici, token, model.HesapSifre);
            if (!sonuc.Succeeded)
            {
                foreach (var h in sonuc.Errors) ModelState.AddModelError(nameof(model.HesapSifre), h.Description);
                return View(await FormHazirlaAsync(model));
            }
        }

        // Hekimin adı değiştiyse giriş hesabındaki ad da güncellenir.
        if (vet.Kullanici is not null)
            vet.Kullanici.AdSoyad = "Dr. " + vet.AdSoyad;

        await _db.SaveChangesAsync();
        await islem.CommitAsync();
        TempData["Basari"] = $"{vet.AdSoyad} güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var vet = await _db.Veterinerler.AsNoTracking()
            .Include(v => v.Klinik).Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null) return NotFound();
        ViewBag.RandevuSayisi = await _db.Randevular.CountAsync(r => r.VeterinerId == id);
        return View(vet);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var vet = await _db.Veterinerler.Include(v => v.Kullanici).FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null) return NotFound();

        // Randevusu olan hekim silinmez (geçmiş kayıtlar korunur); pasif yapılarak yeni randevu alması engellenir.
        if (await _db.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            TempData["Hata"] = $"{vet.AdSoyad} hekimine ait randevular bulunduğu için silinemez. Hekimi pasif yapabilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        var kullanici = vet.Kullanici;
        await using var islem = await _db.Database.BeginTransactionAsync();
        _db.Veterinerler.Remove(vet);   // müsaitlikler ve ara tablo kayıtları cascade ile silinir
        await _db.SaveChangesAsync();
        if (kullanici is not null)
        {
            var sonuc = await _userManager.DeleteAsync(kullanici);   // hekimin giriş hesabı da kaldırılır
            if (!sonuc.Succeeded)
            {
                TempData["Hata"] = "Hekimin giriş hesabı silinemedi.";
                return RedirectToAction(nameof(Index));   // işlem geri alınır
            }
        }
        await islem.CommitAsync();

        TempData["Basari"] = $"{vet.AdSoyad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- Yardımcı metotlar ----------------

    /// <summary>Formun veritabanına bağlı iş kurallarını sunucu tarafında doğrular.</summary>
    private async Task FormKurallariniDogrulaAsync(VeterinerFormViewModel model, string? mevcutKullaniciId)
    {
        var klinikId = model.Veteriner.KlinikId;
        var klinikSaatleri = await _db.CalismaSaatleri.Where(c => c.KlinikId == klinikId).ToListAsync();

        // 1) Seçilen hizmetler hekimin kliniğine ait olmalı.
        if (model.SeciliHizmetler.Count > 0)
        {
            var gecerliSayisi = await _db.Hizmetler.CountAsync(h => model.SeciliHizmetler.Contains(h.Id) && h.KlinikId == klinikId);
            if (gecerliSayisi != model.SeciliHizmetler.Distinct().Count())
                ModelState.AddModelError(nameof(model.SeciliHizmetler), "Seçilen hizmetler hekimin kliniğine ait olmalıdır.");
        }
        else
        {
            ModelState.AddModelError(nameof(model.SeciliHizmetler), "Hekimin verebildiği en az bir hizmet seçiniz.");
        }

        // 2) Müsaitlik saatleri kliniğin çalışma saatleri içinde olmalı.
        if (klinikId > 0)
        {
            foreach (var (i, mesaj) in HaftalikPlan.KlinikSaatleriDisindakiler(model.Musaitlikler, klinikSaatleri))
                ModelState.AddModelError($"Musaitlikler[{i}].Baslangic", mesaj);
        }

        // 3) Hesap bilgileri: yeni hesap için e-posta ve şifre birlikte girilmeli.
        if (mevcutKullaniciId is null && string.IsNullOrWhiteSpace(model.HesapEmail) && !string.IsNullOrWhiteSpace(model.HesapSifre))
            ModelState.AddModelError(nameof(model.HesapEmail), "Hesap açmak için e-posta giriniz.");
        if (mevcutKullaniciId is null && !string.IsNullOrWhiteSpace(model.HesapEmail))
        {
            if (string.IsNullOrWhiteSpace(model.HesapSifre))
                ModelState.AddModelError(nameof(model.HesapSifre), "Hesap açmak için şifre giriniz.");
            if (await _userManager.FindByEmailAsync(model.HesapEmail) is not null)
                ModelState.AddModelError(nameof(model.HesapEmail), "Bu e-posta ile kayıtlı bir kullanıcı zaten var.");
        }
    }

    /// <summary>Formda seçilen uzmanlık, hizmet ve müsaitlikleri hekime bağlar.</summary>
    private async Task IliskileriUygulaAsync(Veteriner vet, VeterinerFormViewModel model)
    {
        foreach (var u in await _db.Uzmanliklar.Where(u => model.SeciliUzmanliklar.Contains(u.Id)).ToListAsync())
            vet.Uzmanliklar.Add(u);
        foreach (var h in await _db.Hizmetler.Where(h => model.SeciliHizmetler.Contains(h.Id)).ToListAsync())
            vet.Hizmetler.Add(h);
        foreach (var m in HaftalikPlan.Musaitliklere(model.Musaitlikler))
            vet.Musaitlikler.Add(m);
    }

    private async Task<(ApplicationUser? Kullanici, IEnumerable<string> Hatalar)> HesapOlusturAsync(string email, string sifre, string adSoyad)
    {
        var kullanici = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, AdSoyad = "Dr. " + adSoyad };
        var sonuc = await _userManager.CreateAsync(kullanici, sifre);
        if (!sonuc.Succeeded)
            return (null, sonuc.Errors.Where(e => e.Code != "DuplicateUserName").Select(e => e.Description));

        var rolSonuc = await _userManager.AddToRoleAsync(kullanici, Roller.Veteriner);
        if (!rolSonuc.Succeeded)
            return (null, rolSonuc.Errors.Select(e => e.Description));
        return (kullanici, Array.Empty<string>());
    }

    private async Task<VeterinerFormViewModel> FormHazirlaAsync(VeterinerFormViewModel model)
    {
        model.Klinikler = new SelectList(await _db.Klinikler.OrderBy(k => k.Ad).ToListAsync(), "Id", "Ad", model.Veteriner.KlinikId);
        model.TumUzmanliklar = await _db.Uzmanliklar.AsNoTracking().OrderBy(u => u.Ad).ToListAsync();
        model.TumHizmetler = await _db.Hizmetler.AsNoTracking().Include(h => h.Klinik).OrderBy(h => h.Ad).ToListAsync();
        return model;
    }
}
