using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

/// <summary>
/// Admin: randevular için tam CRUD — listeleme/filtreleme, üye adına randevu ekleme (ör. telefonla gelen talep),
/// düzenleme, onay/red, tamamlama ve silme. Kurallar üye tarafındakiyle aynı RandevuServisi'nden gelir.
/// </summary>
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public class RandevularController : Controller
{
    private readonly RandevuServisi _randevu;
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _saat;

    public RandevularController(RandevuServisi randevu, ApplicationDbContext db, TimeProvider saat)
    {
        _randevu = randevu;
        _db = db;
        _saat = saat;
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

    public async Task<IActionResult> Create()
    {
        var yarin = _saat.GetLocalNow().Date.AddDays(1);
        if (yarin.DayOfWeek == DayOfWeek.Sunday) yarin = yarin.AddDays(1);
        return View(await FormHazirlaAsync(new RandevuFormViewModel { Tarih = DateOnly.FromDateTime(yarin) }));
    }

    [HttpPost]
    public async Task<IActionResult> Create(RandevuFormViewModel model)
    {
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        var sonuc = await _randevu.OlusturAsync(TalepOlustur(model), User.Baglam());
        if (!sonuc.Basarili)
        {
            foreach (var h in sonuc.Hatalar) ModelState.AddModelError(string.Empty, h);
            return View(await FormHazirlaAsync(model));
        }
        TempData["Basari"] = "Randevu \"Bekliyor\" durumunda oluşturuldu.";
        return RedirectToAction(nameof(Details), new { id = sonuc.Randevu!.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await _randevu.GetirAsync(id, User.Baglam());
        if (r is null) return NotFound();
        if (r.Durum is not (RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi))
        {
            TempData["Hata"] = "Yalnızca bekleyen veya onaylanmış randevular değiştirilebilir.";
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(await FormHazirlaAsync(new RandevuFormViewModel
        {
            Id = r.Id, EvcilHayvanId = r.EvcilHayvanId, HizmetId = r.HizmetId, VeterinerId = r.VeterinerId,
            Tarih = DateOnly.FromDateTime(r.Baslangic), Saat = TimeOnly.FromDateTime(r.Baslangic), SahipNotu = r.SahipNotu
        }));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, RandevuFormViewModel model)
    {
        if (await _randevu.GetirAsync(id, User.Baglam()) is null) return NotFound();
        model.Id = id;
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        var sonuc = await _randevu.GuncelleAsync(id, TalepOlustur(model), User.Baglam());
        if (!sonuc.Basarili)
        {
            foreach (var h in sonuc.Hatalar) ModelState.AddModelError(string.Empty, h);
            return View(await FormHazirlaAsync(model));
        }
        TempData["Basari"] = "Randevu güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>AJAX: formdaki "uygun saatler" listesi (üye formundaki uçla aynı servis).</summary>
    [HttpGet]
    public async Task<IActionResult> UygunSaatler(int hizmetId, DateOnly tarih, int? evcilHayvanId, int? randevuId)
    {
        var liste = await _randevu.UygunSaatlerAsync(hizmetId, tarih, null, evcilHayvanId, randevuId);
        return Json(liste.Select(h => new
        {
            veterinerId = h.VeterinerId,
            adSoyad = h.AdSoyad,
            unvan = h.Unvan,
            saatler = h.Saatler.Select(s => s.ToString("HH\\:mm"))
        }));
    }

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

    private static RandevuTalebi TalepOlustur(RandevuFormViewModel m) =>
        new(m.EvcilHayvanId!.Value, m.HizmetId!.Value, m.VeterinerId!.Value, m.Tarih!.Value.ToDateTime(m.Saat!.Value), m.SahipNotu);

    /// <summary>Form seçenekleri: admin tüm üyelerin hayvanlarını sahibinin adıyla görür.</summary>
    private async Task<RandevuFormViewModel> FormHazirlaAsync(RandevuFormViewModel model)
    {
        var hayvanlar = await _db.EvcilHayvanlar.AsNoTracking().Include(e => e.Sahip).OrderBy(e => e.Sahip!.AdSoyad).ThenBy(e => e.Ad).ToListAsync();
        model.Hayvanlar = new SelectList(hayvanlar.Select(e => new { e.Id, Ad = $"{e.Ad} ({e.Tur}) — {e.Sahip?.AdSoyad}" }), "Id", "Ad", model.EvcilHayvanId);
        model.Hizmetler = await _randevu.RandevuyaAcikHizmetlerAsync();
        model.Hekimler = await _db.Veterinerler.AsNoTracking().Include(v => v.Hizmetler).Where(v => v.Aktif).OrderBy(v => v.AdSoyad).ToListAsync();
        return model;
    }

    private IActionResult SonucuGoster(int id, RandevuSonucu sonuc, string basariMesaji)
    {
        if (!sonuc.Basarili && sonuc.Hatalar.Contains("Randevu bulunamadı.")) return NotFound();
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Basarili ? basariMesaji : string.Join(" ", sonuc.Hatalar);
        return RedirectToAction(nameof(Details), new { id });
    }
}
