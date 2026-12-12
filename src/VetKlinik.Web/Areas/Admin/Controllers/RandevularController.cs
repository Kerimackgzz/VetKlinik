using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

/// <summary>Admin: tüm randevuları listeler, filtreler, onaylar/reddeder, tamamlar ve siler.</summary>
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public class RandevularController : Controller
{
    private readonly RandevuServisi _randevu;
    private readonly ApplicationDbContext _db;

    public RandevularController(RandevuServisi randevu, ApplicationDbContext db)
    {
        _randevu = randevu;
        _db = db;
    }

    /// <summary>Durum, hekim ve tarihe göre filtreleme (LINQ).</summary>
    public async Task<IActionResult> Index(RandevuDurumu? durum, int? veterinerId, DateOnly? tarih)
    {
        ViewBag.Durum = durum;
        ViewBag.Tarih = tarih;
        ViewBag.Hekimler = new SelectList(await _db.Veterinerler.OrderBy(v => v.AdSoyad).ToListAsync(), "Id", "AdSoyad", veterinerId);
        return View(await _randevu.ListeleAsync(User.Baglam(), durum, tarih, veterinerId));
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await _randevu.GetirAsync(id, User.Baglam());
        if (r is null) return NotFound();
        return View(new RandevuIslemViewModel { Randevu = r, MuayeneNotu = r.MuayeneNotu });
    }

    [HttpPost]
    public async Task<IActionResult> Onayla(int id) =>
        SonucuGoster(id, await _randevu.OnaylaAsync(id, User.Baglam()), "Randevu onaylandı.");

    [HttpPost]
    public async Task<IActionResult> Reddet(int id, string? redNedeni) =>
        SonucuGoster(id, await _randevu.ReddetAsync(id, redNedeni, User.Baglam()), "Randevu reddedildi.");

    [HttpPost]
    public async Task<IActionResult> Tamamla(int id, RandevuIslemViewModel model) =>
        SonucuGoster(id, await _randevu.TamamlaAsync(id, model.MuayeneNotu, User.Baglam()), "Randevu tamamlandı.");

    public async Task<IActionResult> Delete(int id)
    {
        var r = await _randevu.GetirAsync(id, User.Baglam());
        return r is null ? NotFound() : View(r);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var sonuc = await _randevu.SilAsync(id, User.Baglam());
        if (!sonuc.Basarili)
        {
            if (sonuc.Hatalar.Contains("Randevu bulunamadı.")) return NotFound();
            TempData["Hata"] = sonuc.Hatalar.First();
            return RedirectToAction(nameof(Details), new { id });
        }
        TempData["Basari"] = "Randevu silindi.";
        return RedirectToAction(nameof(Index));
    }

    private IActionResult SonucuGoster(int id, RandevuSonucu sonuc, string basariMesaji)
    {
        if (!sonuc.Basarili && sonuc.Hatalar.Contains("Randevu bulunamadı.")) return NotFound();
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Basarili ? basariMesaji : string.Join(" ", sonuc.Hatalar);
        return RedirectToAction(nameof(Details), new { id });
    }
}
