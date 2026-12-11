using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Helpers;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Areas.Admin.Controllers;

/// <summary>Uzmanlık alanları (küçük hayvan, egzotik, cerrahi, dermatoloji...) CRUD işlemleri.</summary>
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public class UzmanliklarController : Controller
{
    private readonly ApplicationDbContext _db;

    public UzmanliklarController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index() =>
        View(await _db.Uzmanliklar.AsNoTracking().Include(u => u.Veterinerler).OrderBy(u => u.Ad).ToListAsync());

    public IActionResult Create() => View(new Uzmanlik());

    [HttpPost]
    public async Task<IActionResult> Create(Uzmanlik model)
    {
        await AyniIsimKontrolAsync(model);
        if (!ModelState.IsValid) return View(model);

        // Overposting'e karşı yalnızca ad alınır.
        var uzmanlik = new Uzmanlik { Ad = model.Ad.Trim() };
        _db.Uzmanliklar.Add(uzmanlik);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{uzmanlik.Ad} uzmanlığı eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var uzmanlik = await _db.Uzmanliklar.FindAsync(id);
        return uzmanlik is null ? NotFound() : View(uzmanlik);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, Uzmanlik model)
    {
        var uzmanlik = await _db.Uzmanliklar.FindAsync(id);
        if (uzmanlik is null) return NotFound();

        model.Id = id;
        await AyniIsimKontrolAsync(model);
        if (!ModelState.IsValid) return View(model);

        uzmanlik.Ad = model.Ad.Trim();
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{uzmanlik.Ad} uzmanlığı güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var uzmanlik = await _db.Uzmanliklar.AsNoTracking().Include(u => u.Veterinerler).FirstOrDefaultAsync(u => u.Id == id);
        return uzmanlik is null ? NotFound() : View(uzmanlik);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var uzmanlik = await _db.Uzmanliklar.FindAsync(id);
        if (uzmanlik is null) return NotFound();

        // Hekimlerle olan bağlantılar (ara tablo) otomatik silinir; hekim kayıtları etkilenmez.
        _db.Uzmanliklar.Remove(uzmanlik);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{uzmanlik.Ad} uzmanlığı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task AyniIsimKontrolAsync(Uzmanlik model)
    {
        var isimler = await _db.Uzmanliklar.Where(u => u.Id != model.Id).Select(u => u.Ad).ToListAsync();
        if (isimler.Any(i => Metin.AyniMi(i, model.Ad)))
            ModelState.AddModelError(nameof(Uzmanlik.Ad), "Bu isimde bir uzmanlık zaten var.");
    }
}
