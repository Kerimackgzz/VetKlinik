using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

/// <summary>
/// Veteriner paneli: hekim yalnızca kendi randevularını görür, onaylar/reddeder ve muayene notu girer.
/// Başka hekimin randevusu istenirse servis null döner ve 404 gösterilir.
/// </summary>
[Authorize(Roles = Roller.Veteriner)]
public class VeterinerPanelController : Controller
{
    private readonly RandevuServisi _randevu;
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _saat;

    public VeterinerPanelController(RandevuServisi randevu, ApplicationDbContext db, TimeProvider saat)
    {
        _randevu = randevu;
        _db = db;
        _saat = saat;
    }

    public async Task<IActionResult> Index()
    {
        var k = User.Baglam();
        var simdi = _saat.GetLocalNow().DateTime;
        var bugun = simdi.Date;
        var hepsi = await _randevu.ListeleAsync(k);

        return View(new VeterinerPanelViewModel
        {
            Hekim = await _db.Veterinerler.AsNoTracking().Include(v => v.Klinik).FirstOrDefaultAsync(v => v.KullaniciId == k.Id),
            Bekleyenler = hepsi.Where(r => r.Durum == RandevuDurumu.Bekliyor).OrderBy(r => r.Baslangic).ToList(),
            Bugun = hepsi.Where(r => r.Baslangic.Date == bugun && r.Durum is RandevuDurumu.Onaylandi or RandevuDurumu.Tamamlandi)
                         .OrderBy(r => r.Baslangic).ToList(),
            Yaklasan = hepsi.Where(r => r.Baslangic.Date > bugun && r.Durum == RandevuDurumu.Onaylandi).OrderBy(r => r.Baslangic).Take(20).ToList(),
            Gecmis = hepsi.Where(r => r.Baslangic.Date < bugun).OrderByDescending(r => r.Baslangic).Take(20).ToList()
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var r = await _randevu.GetirAsync(id, User.Baglam());
        if (r is null) return NotFound();
        return View(await IslemModeliAsync(r));
    }

    [HttpPost]
    public async Task<IActionResult> Onayla(int id) =>
        SonucuGoster(id, await _randevu.OnaylaAsync(id, User.Baglam()), "Randevu onaylandı.");

    [HttpPost]
    public async Task<IActionResult> Reddet(int id, string? redNedeni) =>
        SonucuGoster(id, await _randevu.ReddetAsync(id, redNedeni, User.Baglam()), "Randevu reddedildi.");

    [HttpPost]
    public async Task<IActionResult> Tamamla(int id, RandevuIslemViewModel model) =>
        SonucuGoster(id, await _randevu.TamamlaAsync(id, model.MuayeneNotu, User.Baglam()), "Muayene notu kaydedildi, randevu tamamlandı.");

    private IActionResult SonucuGoster(int id, RandevuSonucu sonuc, string basariMesaji)
    {
        if (!sonuc.Basarili && sonuc.Hatalar.Contains("Randevu bulunamadı.")) return NotFound();
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Basarili ? basariMesaji : string.Join(" ", sonuc.Hatalar);
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Muayene ekranı: randevu + hayvanın aşı geçmişi + önceki muayeneleri (yalnızca bu hekimin erişebildiği randevu üzerinden).</summary>
    private async Task<RandevuIslemViewModel> IslemModeliAsync(Randevu r) => new()
    {
        Randevu = r,
        MuayeneNotu = r.MuayeneNotu,
        AsiGecmisi = await _db.AsiKayitlari.AsNoTracking().Where(a => a.EvcilHayvanId == r.EvcilHayvanId)
            .OrderByDescending(a => a.YapildigiTarih).ToListAsync(),
        OncekiMuayeneler = await _db.Randevular.AsNoTracking().Include(x => x.Hizmet).Include(x => x.Veteriner)
            .Where(x => x.EvcilHayvanId == r.EvcilHayvanId && x.Id != r.Id && x.Durum == RandevuDurumu.Tamamlandi)
            .OrderByDescending(x => x.Baslangic).Take(10).ToListAsync()
    };
}
