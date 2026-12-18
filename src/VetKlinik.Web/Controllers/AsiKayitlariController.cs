using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

/// <summary>
/// Aşı kaydı CRUD işlemleri. Kayıtlar hayvanın detay sayfasında listelenir.
/// Yalnızca hayvanın sahibi (veya admin) ekleyip düzenleyebilir.
/// </summary>
[Authorize(Roles = Roller.Uye + "," + Roller.Admin)]
public class AsiKayitlariController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly EvcilHayvanServisi _servis;
    private readonly TimeProvider _saat;

    public AsiKayitlariController(ApplicationDbContext db, EvcilHayvanServisi servis, TimeProvider saat)
    {
        _db = db;
        _servis = servis;
        _saat = saat;
    }

    public async Task<IActionResult> Create(int hayvanId)
    {
        var hayvan = await _servis.GetirAsync(hayvanId, User.Baglam());
        if (hayvan is null) return NotFound();
        return View(new AsiKaydiFormViewModel
        {
            EvcilHayvanId = hayvan.Id,
            HayvanAdi = hayvan.Ad,
            YapildigiTarih = DateOnly.FromDateTime(_saat.GetLocalNow().Date)
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(AsiKaydiFormViewModel model)
    {
        // Hayvanın kullanıcıya ait olduğu her POST'ta yeniden kontrol edilir (gizli alan değiştirilebilir).
        var hayvan = await _servis.GetirAsync(model.EvcilHayvanId, User.Baglam());
        if (hayvan is null) return NotFound();

        model.HayvanAdi = hayvan.Ad;
        if (!ModelState.IsValid) return View(model);

        var kayit = new AsiKaydi { EvcilHayvanId = hayvan.Id };
        AlanlariKopyala(model, kayit);
        _db.AsiKayitlari.Add(kayit);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{hayvan.Ad} için {kayit.AsiAdi} kaydı eklendi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = hayvan.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var kayit = await _servis.AsiKaydiGetirAsync(id, User.Baglam());
        if (kayit is null) return NotFound();
        return View(new AsiKaydiFormViewModel
        {
            Id = kayit.Id, EvcilHayvanId = kayit.EvcilHayvanId, HayvanAdi = kayit.EvcilHayvan!.Ad,
            AsiAdi = kayit.AsiAdi, YapildigiTarih = kayit.YapildigiTarih, SonrakiDozTarihi = kayit.SonrakiDozTarihi, Notlar = kayit.Notlar
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, AsiKaydiFormViewModel model)
    {
        var kayit = await _servis.AsiKaydiGetirAsync(id, User.Baglam());
        if (kayit is null) return NotFound();

        model.Id = id;
        model.EvcilHayvanId = kayit.EvcilHayvanId;   // kayıt başka hayvana taşınamaz
        model.HayvanAdi = kayit.EvcilHayvan!.Ad;
        if (!ModelState.IsValid) return View(model);

        AlanlariKopyala(model, kayit);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{kayit.AsiAdi} kaydı güncellendi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var kayit = await _servis.AsiKaydiGetirAsync(id, User.Baglam());
        return kayit is null ? NotFound() : View(kayit);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var kayit = await _servis.AsiKaydiGetirAsync(id, User.Baglam());
        if (kayit is null) return NotFound();

        _db.AsiKayitlari.Remove(kayit);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{kayit.AsiAdi} kaydı silindi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = kayit.EvcilHayvanId });
    }

    private static void AlanlariKopyala(AsiKaydiFormViewModel model, AsiKaydi kayit)
    {
        kayit.AsiAdi = model.AsiAdi.Trim();
        kayit.YapildigiTarih = model.YapildigiTarih!.Value;
        kayit.SonrakiDozTarihi = model.SonrakiDozTarihi;
        kayit.Notlar = model.Notlar;
    }
}
