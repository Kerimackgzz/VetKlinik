using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Api;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Controllers.Api;

/// <summary>Raporlama (yalnızca Admin): hizmet türüne göre randevu sayısı ve ciro.</summary>
[ApiController]
[Route("api/raporlar")]
[Authorize(Policy = ApiAnahtari.OkumaPolitikasi, Roles = Roller.Admin)]
[Produces("application/json")]
public class RaporlarApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _saat;

    public RaporlarApiController(ApplicationDbContext db, TimeProvider saat)
    {
        _db = db;
        _saat = saat;
    }

    /// <summary>
    /// GET /api/raporlar/hizmetler?baslangic=2026-12-01&amp;bitis=2026-12-31
    /// Ciro yalnızca tamamlanan randevuların ücretlerinin toplamıdır.
    /// </summary>
    [HttpGet("hizmetler")]
    public async Task<ActionResult<RaporDto>> HizmetRaporu(DateOnly? baslangic, DateOnly? bitis)
    {
        var bugun = DateOnly.FromDateTime(_saat.GetLocalNow().Date);
        var bas = baslangic ?? new DateOnly(bugun.Year, bugun.Month, 1);
        var bit = bitis ?? bas.AddMonths(1).AddDays(-1);
        if (bit < bas)
            return BadRequest(new ProblemDetails { Status = 400, Title = "bitis tarihi baslangic tarihinden önce olamaz." });

        var basZaman = bas.ToDateTime(TimeOnly.MinValue);
        var bitZaman = bit.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // LINQ GroupBy: veritabanında hizmete göre gruplanır, durum bazında sayılır ve ciro toplanır
        var satirlar = await _db.Randevular.AsNoTracking()
            .Where(r => r.Baslangic >= basZaman && r.Baslangic < bitZaman)
            .GroupBy(r => new { r.HizmetId, r.Hizmet!.Ad })
            .Select(g => new HizmetRaporDto(
                g.Key.HizmetId,
                g.Key.Ad,
                g.Count(),
                g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                g.Count(r => r.Durum == RandevuDurumu.Bekliyor),
                g.Count(r => r.Durum == RandevuDurumu.Onaylandi),
                g.Count(r => r.Durum == RandevuDurumu.Reddedildi),
                g.Count(r => r.Durum == RandevuDurumu.IptalEdildi),
                g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => r.Ucret)))
            .ToListAsync();

        var sirali = satirlar.OrderByDescending(s => s.Ciro).ThenByDescending(s => s.ToplamRandevu).ToList();
        return Ok(new RaporDto(bas, bit, sirali.Sum(s => s.ToplamRandevu), sirali.Sum(s => s.Ciro), sirali));
    }
}
