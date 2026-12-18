using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

/// <summary>
/// Evcil hayvan CRUD işlemleri. Üye yalnızca kendi hayvanlarını görür ve yönetir; admin tüm hayvanları yönetir.
/// Başkasına ait bir id adres çubuğuna yazılırsa 404 döner (servis katmanı kullanıcıya göre süzer).
/// </summary>
[Authorize(Roles = Roller.Uye + "," + Roller.Admin)]
public class EvcilHayvanlarController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly EvcilHayvanServisi _servis;
    private readonly FotografServisi _fotograf;
    private readonly UserManager<ApplicationUser> _userManager;

    public EvcilHayvanlarController(ApplicationDbContext db, EvcilHayvanServisi servis, FotografServisi fotograf,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _servis = servis;
        _fotograf = fotograf;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(string? ara)
    {
        ViewBag.Ara = ara;
        return View(await _servis.ListeleAsync(User.Baglam(), ara));
    }

    public async Task<IActionResult> Details(int id)
    {
        var k = User.Baglam();
        var takvim = await _servis.AsiTakvimiAsync(id, k);
        if (takvim is null) return NotFound();

        var hayvan = await _servis.Erisilebilir(k).AsNoTracking()
            .Include(e => e.Sahip)
            .Include(e => e.Randevular).ThenInclude(r => r.Hizmet)
            .Include(e => e.Randevular).ThenInclude(r => r.Veteriner)
            .FirstAsync(e => e.Id == id);

        return View(new EvcilHayvanDetayViewModel
        {
            Hayvan = hayvan,
            Takvim = takvim
        });
    }

    public async Task<IActionResult> Create() => View(await FormHazirlaAsync(new EvcilHayvanFormViewModel()));

    [HttpPost]
    [RequestSizeLimit(3_000_000)]   // 2 MB fotoğraf + form alanları
    public async Task<IActionResult> Create(EvcilHayvanFormViewModel model)
    {
        var k = User.Baglam();
        // Üye her zaman kendi adına ekler; admin formda sahip seçer.
        var sahipId = k.Admin ? model.SahipId : k.Id;
        if (k.Admin && (string.IsNullOrEmpty(sahipId) || !await UyeMiAsync(sahipId)))
            ModelState.AddModelError(nameof(model.SahipId), "Hayvan sahibi olarak bir üye seçiniz.");

        await OrtakKurallariDogrulaAsync(model, sahipId);
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        var hayvan = new EvcilHayvan { SahipId = sahipId! };
        AlanlariKopyala(model, hayvan);
        if (model.Fotograf is not null)
            hayvan.FotografYolu = await _fotograf.KaydetAsync(model.Fotograf);

        _db.EvcilHayvanlar.Add(hayvan);
        await _db.SaveChangesAsync();
        TempData["Basari"] = $"{hayvan.Ad} kaydedildi.";
        return RedirectToAction(nameof(Details), new { id = hayvan.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var hayvan = await _servis.GetirAsync(id, User.Baglam());
        if (hayvan is null) return NotFound();

        var model = new EvcilHayvanFormViewModel
        {
            Id = hayvan.Id, Ad = hayvan.Ad, Tur = hayvan.Tur, Irk = hayvan.Irk, DogumTarihi = hayvan.DogumTarihi,
            Kilo = hayvan.Kilo, Cinsiyet = hayvan.Cinsiyet, MevcutFotograf = hayvan.FotografYolu, SahipId = hayvan.SahipId
        };
        return View(await FormHazirlaAsync(model));
    }

    [HttpPost]
    [RequestSizeLimit(3_000_000)]
    public async Task<IActionResult> Edit(int id, EvcilHayvanFormViewModel model)
    {
        var hayvan = await _servis.GetirAsync(id, User.Baglam());
        if (hayvan is null) return NotFound();   // başkasının hayvanı: 404

        model.Id = id;
        model.MevcutFotograf = hayvan.FotografYolu;
        await OrtakKurallariDogrulaAsync(model, hayvan.SahipId);
        if (!ModelState.IsValid) return View(await FormHazirlaAsync(model));

        AlanlariKopyala(model, hayvan);
        var eskiFotograf = hayvan.FotografYolu;
        if (model.Fotograf is not null)
            hayvan.FotografYolu = await _fotograf.KaydetAsync(model.Fotograf);
        else if (model.FotografiKaldir)
            hayvan.FotografYolu = null;

        await _db.SaveChangesAsync();
        // Eski dosya ancak kayıt başarılı olduktan sonra silinir.
        if (eskiFotograf != hayvan.FotografYolu)
            _fotograf.Sil(eskiFotograf);
        TempData["Basari"] = $"{hayvan.Ad} güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var hayvan = await _servis.GetirAsync(id, User.Baglam());
        if (hayvan is null) return NotFound();
        ViewBag.RandevusuVar = await _servis.RandevusuVarMiAsync(id);
        return View(hayvan);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hayvan = await _servis.GetirAsync(id, User.Baglam());
        if (hayvan is null) return NotFound();

        if (await _servis.RandevusuVarMiAsync(id))
        {
            TempData["Hata"] = $"{hayvan.Ad} için randevu kaydı bulunduğundan silinemez (muayene geçmişi korunur).";
            return RedirectToAction(nameof(Details), new { id });
        }

        _db.EvcilHayvanlar.Remove(hayvan);   // aşı kayıtları cascade ile silinir
        await _db.SaveChangesAsync();
        _fotograf.Sil(hayvan.FotografYolu);
        TempData["Basari"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Üyenin tüm hayvanlarının aşı takvimi (yaklaşan ve gecikmiş dozlar).</summary>
    public async Task<IActionResult> AsiTakvimi()
    {
        var hayvanlar = await _servis.Erisilebilir(User.Baglam()).AsNoTracking()
            .Include(e => e.AsiKayitlari).Include(e => e.Sahip).OrderBy(e => e.Ad).ToListAsync();
        return View(new AsiTakvimiSayfasiViewModel
        {
            Takvimler = hayvanlar.Select(h => EvcilHayvanServisi.AsiTakvimiHesapla(h, _servis.Bugun)).ToList()
        });
    }

    // ---------------- Yardımcı metotlar ----------------

    private async Task OrtakKurallariDogrulaAsync(EvcilHayvanFormViewModel model, string? sahipId)
    {
        if (!Enum.IsDefined(model.Cinsiyet))
            ModelState.AddModelError(nameof(model.Cinsiyet), "Geçerli bir cinsiyet seçiniz.");
        if (model.Fotograf is not null && FotografServisi.Dogrula(model.Fotograf) is { } hata)
            ModelState.AddModelError(nameof(model.Fotograf), hata);

        if (!string.IsNullOrEmpty(sahipId) && !string.IsNullOrWhiteSpace(model.Ad)
            && await _servis.AyniIsimVarMiAsync(sahipId, model.Ad, model.Id))
            ModelState.AddModelError(nameof(model.Ad), "Bu isimde bir evcil hayvanınız zaten kayıtlı.");
    }

    private static void AlanlariKopyala(EvcilHayvanFormViewModel model, EvcilHayvan hayvan)
    {
        hayvan.Ad = model.Ad.Trim();
        hayvan.Tur = model.Tur.Trim();
        hayvan.Irk = model.Irk.Trim();
        hayvan.DogumTarihi = model.DogumTarihi!.Value;
        hayvan.Kilo = model.Kilo!.Value;
        hayvan.Cinsiyet = model.Cinsiyet;
    }

    private async Task<bool> UyeMiAsync(string kullaniciId)
    {
        var user = await _userManager.FindByIdAsync(kullaniciId);
        return user is not null && await _userManager.IsInRoleAsync(user, Roller.Uye);
    }

    private async Task<EvcilHayvanFormViewModel> FormHazirlaAsync(EvcilHayvanFormViewModel model)
    {
        if (User.IsInRole(Roller.Admin))
        {
            var uyeler = await _userManager.GetUsersInRoleAsync(Roller.Uye);
            model.Sahipler = new SelectList(uyeler.OrderBy(u => u.AdSoyad)
                .Select(u => new { u.Id, Ad = $"{u.AdSoyad} ({u.Email})" }), "Id", "Ad", model.SahipId);
        }
        return model;
    }
}
