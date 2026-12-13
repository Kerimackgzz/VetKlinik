using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Api;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

/// <summary>
/// Randevu uçları. Okuma: oturum çerezi veya API anahtarı. Yazma: yalnızca API anahtarı
/// (çerezle yapılan istekler CSRF'e açık olabileceği için kabul edilmez).
/// İş kuralları RandevuServisi'nde (MVC sayfaları ve MCP aracı ile aynı kod).
/// </summary>
[ApiController]
[Route("api/randevular")]
// Not: politika sınıf yerine her metotta ayrı verilir. Sınıf ve metot seviyesindeki [Authorize] politikaları
// birleştirildiğinde kimlik şemaları da birleşir; bu durumda yazma uçları çerezle de çağrılabilirdi.
[IgnoreAntiforgeryToken]   // yazma uçları yalnızca Bearer API anahtarı kabul eder; çerez gönderilmediği için CSRF riski yoktur
[Produces("application/json")]
public class RandevularApiController : ControllerBase
{
    private readonly RandevuServisi _servis;

    public RandevularApiController(RandevuServisi servis) => _servis = servis;

    /// <summary>GET /api/randevular?durum=Bekliyor&amp;tarih=2026-12-21</summary>
    [HttpGet]
    [Authorize(Policy = ApiAnahtari.OkumaPolitikasi)]
    public async Task<ActionResult<IEnumerable<RandevuDto>>> Listele(RandevuDurumu? durum, DateOnly? tarih)
    {
        var liste = await _servis.ListeleAsync(User.Baglam(), durum, tarih);
        return Ok(liste.Select(r => r.Dto()));
    }

    /// <summary>GET /api/randevular/12</summary>
    [HttpGet("{id:int}")]
    [Authorize(Policy = ApiAnahtari.OkumaPolitikasi)]
    public async Task<ActionResult<RandevuDto>> Getir(int id)
    {
        var r = await _servis.GetirAsync(id, User.Baglam());
        return r is null ? NotFound(new ProblemDetails { Status = 404, Title = "Randevu bulunamadı." }) : Ok(r.Dto());
    }

    /// <summary>
    /// POST /api/randevular — "Bekliyor" durumunda randevu oluşturur.
    /// 201 Created + Location başlığı; uygun değilse 400 ve nedenler.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = ApiAnahtari.AnahtarPolitikasi)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<RandevuDto>> Olustur(RandevuOlusturDto dto)
    {
        var talep = new RandevuTalebi(dto.EvcilHayvanId!.Value, dto.HizmetId!.Value, dto.VeterinerId!.Value, dto.Baslangic!.Value, dto.SahipNotu);
        var sonuc = await _servis.OlusturAsync(talep, User.Baglam());
        if (!sonuc.Basarili)
        {
            foreach (var h in sonuc.Hatalar) ModelState.AddModelError("randevu", h);
            return ValidationProblem(ModelState);   // 400 + hata listesi
        }

        var olusan = await _servis.GetirAsync(sonuc.Randevu!.Id, User.Baglam());
        return CreatedAtAction(nameof(Getir), new { id = olusan!.Id }, olusan.Dto());
    }

    /// <summary>POST /api/randevular/12/iptal — saati gelmemiş randevuyu iptal eder.</summary>
    [HttpPost("{id:int}/iptal")]
    [Authorize(Policy = ApiAnahtari.AnahtarPolitikasi)]
    public async Task<ActionResult<RandevuDto>> IptalEt(int id)
    {
        if (await _servis.GetirAsync(id, User.Baglam()) is null)
            return NotFound(new ProblemDetails { Status = 404, Title = "Randevu bulunamadı." });

        var sonuc = await _servis.IptalEtAsync(id, User.Baglam());
        if (!sonuc.Basarili)
            return BadRequest(new ProblemDetails { Status = 400, Title = sonuc.Hatalar.First() });
        return Ok(sonuc.Randevu!.Dto());
    }
}
