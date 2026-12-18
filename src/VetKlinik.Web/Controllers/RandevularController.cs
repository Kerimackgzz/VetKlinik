using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

/// <summary>
/// Üyenin randevu işlemleri: randevu alma, değiştirme (onay beklerken), iptal ve listeleme.
/// Tüm kurallar RandevuServisi'nde; controller yalnızca formu servise iletir ve sonucu gösterir.
/// </summary>
[Authorize(Roles = Roller.Uye)]
public class RandevularController : Controller
{
    private readonly RandevuServisi _randevu;
    private readonly EvcilHayvanServisi _hayvan;
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _saat;

    public RandevularController(RandevuServisi randevu, EvcilHayvanServisi hayvan, ApplicationDbContext db, TimeProvider saat)
    {
        _randevu = randevu;
        _hayvan = hayvan;
        _db = db;
        _saat = saat;
    }

    public async Task<IActionResult> Index(RandevuDurumu? durum)
    {
        ViewBag.Durum = durum;
        return View(await _randevu.ListeleAsync(User.Baglam(), durum));
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await _randevu.GetirAsync(id, User.Baglam());
        return r is null ? NotFound() : View(r);
    }

    public async Task<IActionResult> Create(int? hayvanId, int? hizmetId)
    {
        // Varsayılan tarih: yarın; pazara denk gelirse pazartesi
        var yarin = _saat.GetLocalNow().Date.AddDays(1);
        if (yarin.DayOfWeek == DayOfWeek.Sunday) yarin = yarin.AddDays(1);
        var model = new RandevuFormViewModel { EvcilHayvanId = hayvanId, HizmetId = hizmetId, Tarih = DateOnly.FromDateTime(yarin) };
        await FormHazirlaAsync(model);
        if (model.Hayvanlar is null || !model.Hayvanlar.Any())
        {
            TempData["Hata"] = "Randevu alabilmek için önce bir evcil hayvan kaydetmelisiniz.";
            return RedirectToAction("Create", "EvcilHayvanlar");
        }
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(RandevuFormViewModel model)
    {
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        var sonuc = await _randevu.OlusturAsync(TalepOlustur(model), User.Baglam());
        if (!sonuc.Basarili)
        {
            // Uygun değilse kullanıcı nedenleriyle uyarılır (müsaitlik, çakışma, klinik saati...).
            foreach (var h in sonuc.Hatalar) ModelState.AddModelError(string.Empty, h);
            return View(await FormHazirlaAsync(model));
        }

        TempData["Basari"] = "Randevu talebiniz alındı. Hekim onayladığında durum \"Onaylandı\" olacaktır.";
        return RedirectToAction(nameof(Details), new { id = sonuc.Randevu!.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await _randevu.GetirAsync(id, User.Baglam());
        if (r is null) return NotFound();
        if (r.Durum != RandevuDurumu.Bekliyor)
        {
            TempData["Hata"] = "Yalnızca onay bekleyen randevular değiştirilebilir.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var model = new RandevuFormViewModel
        {
            Id = r.Id, EvcilHayvanId = r.EvcilHayvanId, HizmetId = r.HizmetId, VeterinerId = r.VeterinerId,
            Tarih = DateOnly.FromDateTime(r.Baslangic), Saat = TimeOnly.FromDateTime(r.Baslangic), SahipNotu = r.SahipNotu
        };
        return View(await FormHazirlaAsync(model));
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

    [HttpPost]
    public async Task<IActionResult> Iptal(int id)
    {
        if (await _randevu.GetirAsync(id, User.Baglam()) is null) return NotFound();
        var sonuc = await _randevu.IptalEtAsync(id, User.Baglam());
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Basarili ? "Randevu iptal edildi." : sonuc.Hatalar.First();
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>
    /// AJAX (jQuery): seçilen hizmet ve gün için boş hekim/saatleri JSON döndürür.
    /// Formda "uygun saatler" düğmeleri bu veriyle oluşturulur.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> UygunSaatler(int hizmetId, DateOnly tarih, int? evcilHayvanId, int? randevuId)
    {
        // Hayvan ve düzenlenen randevu yalnızca kullanıcıya aitse hesaba katılır
        if (evcilHayvanId.HasValue && await _hayvan.GetirAsync(evcilHayvanId.Value, User.Baglam()) is null) evcilHayvanId = null;
        if (randevuId.HasValue && await _randevu.GetirAsync(randevuId.Value, User.Baglam()) is null) randevuId = null;

        var liste = await _randevu.UygunSaatlerAsync(hizmetId, tarih, null, evcilHayvanId, randevuId);
        return Json(liste.Select(h => new
        {
            veterinerId = h.VeterinerId,
            adSoyad = h.AdSoyad,
            unvan = h.Unvan,
            saatler = h.Saatler.Select(s => s.ToString("HH\\:mm"))
        }));
    }

    // ---------------- Yardımcı metotlar ----------------

    private static RandevuTalebi TalepOlustur(RandevuFormViewModel m) =>
        new(m.EvcilHayvanId!.Value, m.HizmetId!.Value, m.VeterinerId!.Value, m.Tarih!.Value.ToDateTime(m.Saat!.Value), m.SahipNotu);

    private async Task<RandevuFormViewModel> FormHazirlaAsync(RandevuFormViewModel model)
    {
        var hayvanlar = await _hayvan.Erisilebilir(User.Baglam()).OrderBy(e => e.Ad).ToListAsync();
        model.Hayvanlar = new SelectList(hayvanlar.Select(e => new { e.Id, Ad = $"{e.Ad} ({e.Tur})" }), "Id", "Ad", model.EvcilHayvanId);
        model.Hizmetler = await _randevu.RandevuyaAcikHizmetlerAsync();
        model.Hekimler = await _db.Veterinerler.AsNoTracking().Include(v => v.Hizmetler)
            .Where(v => v.Aktif).OrderBy(v => v.AdSoyad).ToListAsync();
        return model;
    }
}
