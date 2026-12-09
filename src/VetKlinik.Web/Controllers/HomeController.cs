using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.ViewModels;

namespace VetKlinik.Web.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var model = new AnasayfaViewModel
        {
            Klinikler = await _db.Klinikler.AsNoTracking()
                .Include(k => k.CalismaSaatleri)
                .OrderBy(k => k.Ad).ToListAsync(),
            Hizmetler = await _db.Hizmetler.AsNoTracking()
                .Where(h => h.Aktif)
                .OrderBy(h => h.Ad).ToListAsync(),
            Veterinerler = await _db.Veterinerler.AsNoTracking()
                .Include(v => v.Uzmanliklar)
                .Include(v => v.Klinik)
                .OrderBy(v => v.AdSoyad).ToListAsync()
        };
        return View(model);
    }

    /// <summary>404, 403 gibi durum kodları için kullanıcı dostu sayfa.</summary>
    [Route("Home/Durum/{kod:int}")]
    public IActionResult Durum(int kod)
    {
        ViewData["Kod"] = kod;
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
