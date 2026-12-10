using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Helpers;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;

namespace VetKlinik.Web.Areas.Admin.Controllers;

/// <summary>Klinik CRUD işlemleri ve kliniğin haftalık çalışma saatleri.</summary>
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public class KliniklerController : Controller
{
    private readonly ApplicationDbContext _db;

    public KliniklerController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var klinikler = await _db.Klinikler.AsNoTracking()
            .Include(k => k.CalismaSaatleri)
            .Include(k => k.Hizmetler)
            .Include(k => k.Veterinerler)
            .OrderBy(k => k.Ad)
            .ToListAsync();
        return View(klinikler);
    }

    public async Task<IActionResult> Details(int id)
    {
        var klinik = await _db.Klinikler.AsNoTracking()
            .Include(k => k.CalismaSaatleri)
            .Include(k => k.Hizmetler)
            .Include(k => k.Veterinerler).ThenInclude(v => v.Uzmanliklar)
            .FirstOrDefaultAsync(k => k.Id == id);
        return klinik is null ? NotFound() : View(klinik);
    }

    public IActionResult Create()
    {
        // Yeni klinik için varsayılan olarak hafta içi 09:00–18:00 önerilir.
        var model = new KlinikFormViewModel();
        foreach (var g in model.Saatler.Where(g => g.Gun is not (DayOfWeek.Saturday or DayOfWeek.Sunday)))
            (g.Acik, g.Baslangic, g.Bitis) = (true, new TimeOnly(9, 0), new TimeOnly(18, 0));
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(KlinikFormViewModel model)
    {
        if (!model.Saatler.Any(g => g.Acik))
            ModelState.AddModelError(string.Empty, "Klinik en az bir gün açık olmalıdır.");
        if (!ModelState.IsValid) return View(model);

        // Overposting'e karşı yalnızca formdaki alanlarla yeni nesne oluşturulur.
        var klinik = new Klinik
        {
            Ad = model.Klinik.Ad.Trim(),
            Adres = model.Klinik.Adres,
            Telefon = model.Klinik.Telefon,
            Email = model.Klinik.Email,
            Aktif = model.Klinik.Aktif
        };
        foreach (var saat in HaftalikPlan.CalismaSaatlerine(model.Saatler))
            klinik.CalismaSaatleri.Add(saat);

        _db.Klinikler.Add(klinik);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{klinik.Ad} eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var klinik = await _db.Klinikler.Include(k => k.CalismaSaatleri).FirstOrDefaultAsync(k => k.Id == id);
        if (klinik is null) return NotFound();
        return View(new KlinikFormViewModel { Klinik = klinik, Saatler = HaftalikPlan.CalismaSaatlerinden(klinik.CalismaSaatleri) });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, KlinikFormViewModel model)
    {
        var klinik = await _db.Klinikler.Include(k => k.CalismaSaatleri).FirstOrDefaultAsync(k => k.Id == id);
        if (klinik is null) return NotFound();

        if (!model.Saatler.Any(g => g.Acik))
            ModelState.AddModelError(string.Empty, "Klinik en az bir gün açık olmalıdır.");

        // Yeni çalışma saatleri, kliniğin hekimlerinin mevcut müsaitliklerini dışarıda bırakamaz.
        if (ModelState.IsValid)
        {
            var yeniSaatler = HaftalikPlan.CalismaSaatlerine(model.Saatler).ToList();
            var hekimler = await _db.Veterinerler.Include(v => v.Musaitlikler).Where(v => v.KlinikId == id).ToListAsync();
            foreach (var hekim in hekimler)
            {
                var plan = HaftalikPlan.Musaitliklerden(hekim.Musaitlikler);
                foreach (var (_, mesaj) in HaftalikPlan.KlinikSaatleriDisindakiler(plan, yeniSaatler))
                    ModelState.AddModelError(string.Empty, $"{hekim.AdSoyad}: {mesaj} Önce hekimin müsaitliğini düzenleyin.");
            }
        }

        if (!ModelState.IsValid)
        {
            model.Klinik.Id = id;
            return View(model);
        }

        // Yalnızca formdaki alanlar güncellenir (overposting'e karşı).
        klinik.Ad = model.Klinik.Ad.Trim();
        klinik.Adres = model.Klinik.Adres;
        klinik.Telefon = model.Klinik.Telefon;
        klinik.Email = model.Klinik.Email;
        klinik.Aktif = model.Klinik.Aktif;

        // Çalışma saatleri baştan yazılır.
        _db.CalismaSaatleri.RemoveRange(klinik.CalismaSaatleri);
        foreach (var saat in HaftalikPlan.CalismaSaatlerine(model.Saatler))
            klinik.CalismaSaatleri.Add(saat);

        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{klinik.Ad} güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var klinik = await _db.Klinikler.AsNoTracking()
            .Include(k => k.Hizmetler).Include(k => k.Veterinerler)
            .FirstOrDefaultAsync(k => k.Id == id);
        return klinik is null ? NotFound() : View(klinik);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var klinik = await _db.Klinikler.FindAsync(id);
        if (klinik is null) return NotFound();

        // Hizmeti veya hekimi olan klinik silinemez; önce onlar taşınmalı/silinmeli ya da klinik pasif yapılmalı.
        if (await _db.Hizmetler.AnyAsync(h => h.KlinikId == id) || await _db.Veterinerler.AnyAsync(v => v.KlinikId == id))
        {
            TempData["Hata"] = $"{klinik.Ad} kliniğine bağlı hizmet veya hekim bulunduğu için silinemez. Kliniği pasif yapabilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        _db.Klinikler.Remove(klinik);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{klinik.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }
}
