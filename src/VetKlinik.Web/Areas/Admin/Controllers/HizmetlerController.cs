using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Helpers;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;

namespace VetKlinik.Web.Areas.Admin.Controllers;

/// <summary>Hizmet (muayene, aşı, kısırlaştırma...) CRUD işlemleri: süre ve ücret tanımı.</summary>
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public class HizmetlerController : Controller
{
    private readonly ApplicationDbContext _db;

    public HizmetlerController(ApplicationDbContext db) => _db = db;

    /// <summary>Hizmet listesi; isme göre arama ve kliniğe göre filtreleme (LINQ).</summary>
    public async Task<IActionResult> Index(string? ara, int? klinikId)
    {
        var sorgu = _db.Hizmetler.AsNoTracking().Include(h => h.Klinik).Include(h => h.Veterinerler).AsQueryable();
        if (!string.IsNullOrWhiteSpace(ara))
            sorgu = sorgu.Where(h => EF.Functions.Like(h.Ad, $"%{ara.Trim()}%"));   // büyük/küçük harf duyarsız
        if (klinikId.HasValue)
            sorgu = sorgu.Where(h => h.KlinikId == klinikId);

        ViewBag.Ara = ara;
        ViewBag.Klinikler = new SelectList(await _db.Klinikler.OrderBy(k => k.Ad).ToListAsync(), "Id", "Ad", klinikId);
        return View(await sorgu.OrderBy(h => h.Klinik!.Ad).ThenBy(h => h.Ad).ToListAsync());
    }

    public async Task<IActionResult> Create() => View(await FormHazirlaAsync(new HizmetFormViewModel()));

    [HttpPost]
    public async Task<IActionResult> Create(HizmetFormViewModel model)
    {
        await AyniIsimKontrolAsync(model);
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        // Overposting'e karşı yalnızca formdaki alanlarla yeni nesne oluşturulur.
        var hizmet = new Hizmet
        {
            KlinikId = model.Hizmet.KlinikId,
            Ad = model.Hizmet.Ad.Trim(),
            Aciklama = model.Hizmet.Aciklama,
            SureDakika = model.Hizmet.SureDakika,
            Ucret = model.Hizmet.Ucret,
            Aktif = model.Hizmet.Aktif
        };
        _db.Hizmetler.Add(hizmet);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{hizmet.Ad} hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var hizmet = await _db.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();
        return View(await FormHazirlaAsync(new HizmetFormViewModel { Hizmet = hizmet }));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, HizmetFormViewModel model)
    {
        var hizmet = await _db.Hizmetler.Include(h => h.Veterinerler).FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null) return NotFound();

        model.Hizmet.Id = id;
        await AyniIsimKontrolAsync(model);
        // Hekimlere atanmış hizmet başka kliniğe taşınamaz (hekim yalnızca kendi kliniğinin hizmetini verebilir).
        if (hizmet.KlinikId != model.Hizmet.KlinikId && hizmet.Veterinerler.Any())
            ModelState.AddModelError("Hizmet.KlinikId", "Bu hizmet hekimlere atanmış olduğu için kliniği değiştirilemez.");
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        // Not: süre/ücret değişikliği mevcut randevuları etkilemez (randevuda alındığı andaki değerler saklıdır).
        hizmet.KlinikId = model.Hizmet.KlinikId;
        hizmet.Ad = model.Hizmet.Ad.Trim();
        hizmet.Aciklama = model.Hizmet.Aciklama;
        hizmet.SureDakika = model.Hizmet.SureDakika;
        hizmet.Ucret = model.Hizmet.Ucret;
        hizmet.Aktif = model.Hizmet.Aktif;

        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{hizmet.Ad} hizmeti güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking().Include(h => h.Klinik).FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null) return NotFound();
        ViewBag.RandevuSayisi = await _db.Randevular.CountAsync(r => r.HizmetId == id);
        return View(hizmet);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hizmet = await _db.Hizmetler.FindAsync(id);
        if (hizmet is null) return NotFound();

        // Randevularda kullanılmış hizmet silinmez (randevu geçmişi ve ciro raporu bozulmasın); pasif yapılır.
        if (await _db.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            TempData["Hata"] = $"{hizmet.Ad} hizmeti randevularda kullanıldığı için silinemez. Hizmeti pasif yapabilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        _db.Hizmetler.Remove(hizmet);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{hizmet.Ad} hizmeti silindi.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Aynı klinikte aynı isimde ikinci bir hizmet tanımlanamaz.</summary>
    private async Task AyniIsimKontrolAsync(HizmetFormViewModel model)
    {
        var h = model.Hizmet;
        var isimler = await _db.Hizmetler.Where(x => x.KlinikId == h.KlinikId && x.Id != h.Id).Select(x => x.Ad).ToListAsync();
        if (isimler.Any(i => Metin.AyniMi(i, h.Ad)))
            ModelState.AddModelError("Hizmet.Ad", "Bu klinikte aynı isimde bir hizmet zaten var.");
    }

    private async Task<HizmetFormViewModel> FormHazirlaAsync(HizmetFormViewModel model)
    {
        model.Klinikler = new SelectList(await _db.Klinikler.OrderBy(k => k.Ad).ToListAsync(), "Id", "Ad", model.Hizmet.KlinikId);
        return model;
    }
}
