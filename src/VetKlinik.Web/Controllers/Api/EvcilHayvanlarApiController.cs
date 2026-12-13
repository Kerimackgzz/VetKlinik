using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Api;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

/// <summary>
/// Kullanıcının evcil hayvanları ve aşı takvimi. Üye yalnızca kendi hayvanlarını görür;
/// başkasına ait id istenirse 404 döner (yetki kontrolü EvcilHayvanServisi'nde).
/// </summary>
[ApiController]
[Route("api/evcilhayvanlar")]
[Authorize(Policy = ApiAnahtari.OkumaPolitikasi)]
[Produces("application/json")]
public class EvcilHayvanlarApiController : ControllerBase
{
    private readonly EvcilHayvanServisi _servis;

    public EvcilHayvanlarApiController(EvcilHayvanServisi servis) => _servis = servis;

    /// <summary>GET /api/evcilhayvanlar?tur=kedi</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<EvcilHayvanDto>>> Listele(string? tur)
    {
        var sorgu = _servis.Erisilebilir(User.Baglam()).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(tur))
            sorgu = sorgu.Where(e => EF.Functions.Like(e.Tur, tur.Trim()));
        var liste = await sorgu.OrderBy(e => e.Ad).ToListAsync();
        return Ok(liste.Select(e => e.Dto()));
    }

    /// <summary>GET /api/evcilhayvanlar/3</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<EvcilHayvanDto>> Getir(int id)
    {
        var hayvan = await _servis.GetirAsync(id, User.Baglam());
        return hayvan is null ? NotFound(new ProblemDetails { Status = 404, Title = "Evcil hayvan bulunamadı." }) : Ok(hayvan.Dto());
    }

    /// <summary>GET /api/evcilhayvanlar/3/asilar — aşı geçmişi, yaklaşan ve gecikmiş dozlar.</summary>
    [HttpGet("{id:int}/asilar")]
    public async Task<ActionResult<AsiTakvimiDto>> AsiTakvimi(int id)
    {
        var takvim = await _servis.AsiTakvimiAsync(id, User.Baglam());
        return takvim is null ? NotFound(new ProblemDetails { Status = 404, Title = "Evcil hayvan bulunamadı." }) : Ok(takvim.Dto());
    }
}
