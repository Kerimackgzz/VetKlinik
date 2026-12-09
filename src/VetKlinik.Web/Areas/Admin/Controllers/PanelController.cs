using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;

namespace VetKlinik.Web.Areas.Admin.Controllers;

/// <summary>Admin paneli ana sayfası: sistem özet bilgileri.</summary>
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public class PanelController : Controller
{
    private readonly ApplicationDbContext _db;
    public PanelController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var bugun = DateTime.Today;
        var model = new AdminPanelViewModel
        {
            KlinikSayisi = await _db.Klinikler.CountAsync(),
            HizmetSayisi = await _db.Hizmetler.CountAsync(),
            VeterinerSayisi = await _db.Veterinerler.CountAsync(),
            UyeSayisi = await _db.UserRoles.CountAsync(ur => _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roller.Uye)),
            EvcilHayvanSayisi = await _db.EvcilHayvanlar.CountAsync(),
            BekleyenRandevuSayisi = await _db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor),
            BugunkuRandevuSayisi = await _db.Randevular.CountAsync(r => r.Baslangic >= bugun && r.Baslangic < bugun.AddDays(1))
        };
        return View(model);
    }
}
