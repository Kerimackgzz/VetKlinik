using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Api;
using VetKlinik.Web.Data;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

/// <summary>
/// Herkese açık katalog uçları: hizmetler, veteriner hekimler ve belirli bir günde uygun hekimler.
/// Filtreleme LINQ sorgularıyla veritabanında yapılır; entity yerine DTO döner.
/// </summary>
[ApiController]
[Route("api")]
[AllowAnonymous]
[Produces("application/json")]
public class KatalogApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly RandevuServisi _randevu;

    public KatalogApiController(ApplicationDbContext db, RandevuServisi randevu)
    {
        _db = db;
        _randevu = randevu;
    }

    /// <summary>GET /api/hizmetler?klinikId=1 — randevuya açık hizmetler.</summary>
    [HttpGet("hizmetler")]
    public async Task<ActionResult<IEnumerable<HizmetDto>>> Hizmetler(int? klinikId)
    {
        var sorgu = _db.Hizmetler.AsNoTracking().Where(h => h.Aktif && h.Klinik!.Aktif);
        if (klinikId.HasValue) sorgu = sorgu.Where(h => h.KlinikId == klinikId);

        return Ok(await sorgu
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret, h.KlinikId, h.Klinik!.Ad))
            .ToListAsync());
    }

    /// <summary>GET /api/veterinerler?uzmanlik=cerrahi&amp;hizmetId=3&amp;klinikId=1 — tüm veteriner hekimler (filtreli).</summary>
    [HttpGet("veterinerler")]
    public async Task<ActionResult<IEnumerable<VeterinerDto>>> Veterinerler(string? uzmanlik, int? hizmetId, int? klinikId)
    {
        var sorgu = _db.Veterinerler.AsNoTracking().Where(v => v.Aktif);
        if (!string.IsNullOrWhiteSpace(uzmanlik))
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => EF.Functions.Like(u.Ad, $"%{uzmanlik.Trim()}%")));
        if (hizmetId.HasValue)
            sorgu = sorgu.Where(v => v.Hizmetler.Any(h => h.Id == hizmetId));
        if (klinikId.HasValue)
            sorgu = sorgu.Where(v => v.KlinikId == klinikId);

        return Ok(await sorgu
            .OrderBy(v => v.AdSoyad)
            .Select(v => new VeterinerDto(v.Id, v.AdSoyad, v.Unvan, v.KlinikId, v.Klinik!.Ad,
                v.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
                v.Hizmetler.Where(h => h.Aktif).OrderBy(h => h.Ad).Select(h => h.Ad).ToList()))
            .ToListAsync());
    }

    /// <summary>GET /api/veterinerler/5</summary>
    [HttpGet("veterinerler/{id:int}")]
    public async Task<ActionResult<VeterinerDto>> Veteriner(int id)
    {
        var dto = await _db.Veterinerler.AsNoTracking()
            .Where(v => v.Id == id && v.Aktif)
            .Select(v => new VeterinerDto(v.Id, v.AdSoyad, v.Unvan, v.KlinikId, v.Klinik!.Ad,
                v.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
                v.Hizmetler.Where(h => h.Aktif).OrderBy(h => h.Ad).Select(h => h.Ad).ToList()))
            .FirstOrDefaultAsync();
        return dto is null ? NotFound(Sorun(404, "Veteriner bulunamadı.")) : Ok(dto);
    }

    /// <summary>
    /// GET /api/veterinerler/uygun?hizmetId=1&amp;tarih=2026-12-21 —
    /// belirli bir tarihte, seçilen hizmet için uygun hekimler ve boş saatleri.
    /// </summary>
    [HttpGet("veterinerler/uygun")]
    public async Task<ActionResult<IEnumerable<UygunHekimDto>>> UygunHekimler(int? hizmetId, string? tarih)
    {
        if (hizmetId is null || !DateOnly.TryParseExact(tarih, "yyyy-MM-dd", out var gun))
            return BadRequest(Sorun(400, "hizmetId ve tarih (yyyy-MM-dd) parametreleri zorunludur."));
        if (!await _db.Hizmetler.AnyAsync(h => h.Id == hizmetId && h.Aktif))
            return NotFound(Sorun(404, "Hizmet bulunamadı."));

        var liste = await _randevu.UygunSaatlerAsync(hizmetId.Value, gun);
        return Ok(liste.Select(h => h.Dto()));
    }

    private ProblemDetails Sorun(int kod, string mesaj) => new() { Status = kod, Title = mesaj, Instance = HttpContext.Request.Path };
}
