using System.ComponentModel;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetKlinik.Web.Api;
using VetKlinik.Web.Data;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Mcp;

/// <summary>
/// MCP (Model Context Protocol) araçları: bir yapay zekâ asistanı (Claude Desktop, VS Code, MCP Inspector)
/// bu metotları "araç" olarak çağırır. Örn. "Pamuk'un bir sonraki aşısı ne zaman?" → asi_takvimi("Pamuk").
///
/// • Uç (/mcp) API anahtarıyla korunur; araçlar isteği yapan kullanıcının verisini döndürür.
/// • Araçlar MVC sayfaları ve REST API ile AYNI servisleri (RandevuServisi, EvcilHayvanServisi) kullanır;
///   iş kuralları tek yerdedir.
/// </summary>
[McpServerToolType]
public class VetKlinikAraclari
{
    private readonly RandevuServisi _randevu;
    private readonly EvcilHayvanServisi _hayvan;
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _http;

    public VetKlinikAraclari(RandevuServisi randevu, EvcilHayvanServisi hayvan, ApplicationDbContext db, IHttpContextAccessor http)
    {
        _randevu = randevu;
        _hayvan = hayvan;
        _db = db;
        _http = http;
    }

    /// <summary>İsteği yapan kullanıcı (API anahtarından çözülür).</summary>
    private KullaniciBaglami Kullanici =>
        (_http.HttpContext?.User ?? throw new InvalidOperationException("Oturum bulunamadı.")).Baglam();

    [McpServerTool(Name = "hizmetleri_listele", ReadOnly = true, Idempotent = true)]
    [Description("Klinikte randevu alınabilen hizmetleri (id, ad, süre, ücret) listeler. Diğer araçlarda kullanılacak hizmetId buradan alınır.")]
    public async Task<IReadOnlyList<HizmetDto>> HizmetleriListele() =>
        (await _randevu.RandevuyaAcikHizmetlerAsync())
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret, h.KlinikId, h.Klinik!.Ad))
            .ToList();

    [McpServerTool(Name = "hayvanlarim", ReadOnly = true, Idempotent = true)]
    [Description("Kullanıcının kayıtlı evcil hayvanlarını listeler.")]
    public async Task<IReadOnlyList<EvcilHayvanDto>> Hayvanlarim()
    {
        var liste = await _hayvan.Erisilebilir(Kullanici).AsNoTracking().OrderBy(e => e.Ad).ToListAsync();
        return liste.Select(e => e.Dto()).ToList();
    }

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true, Idempotent = true)]
    [Description("Belirtilen gün ve hizmet için boş olan veteriner hekimleri ve başlangıç saatlerini listeler.")]
    public async Task<object> UygunSaatler(
        [Description("Hizmet numarası (hizmetleri_listele aracından)")] int hizmetId,
        [Description("Tarih, yyyy-MM-dd biçiminde (ör. 2026-12-21)")] string tarih)
    {
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            return new { hata = "Tarih yyyy-MM-dd biçiminde olmalıdır." };

        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId && h.Aktif);
        if (hizmet is null) return new { hata = $"{hizmetId} numaralı hizmet bulunamadı." };

        var hekimler = (await _randevu.UygunSaatlerAsync(hizmetId, gun)).Select(h => h.Dto()).ToList();
        return new
        {
            hizmet = hizmet.Ad,
            sureDakika = hizmet.SureDakika,
            tarih = gun.ToString("yyyy-MM-dd"),
            gun = gun.ToString("dddd", new CultureInfo("tr-TR")),
            hekimler,
            mesaj = hekimler.Count == 0 ? "Bu gün için uygun saat yok; başka bir gün deneyiniz." : null
        };
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true, Idempotent = true)]
    [Description("Kullanıcının evcil hayvanının geçmiş aşılarını, yaklaşan ve gecikmiş dozlarını döndürür.")]
    public async Task<object> AsiTakvimi([Description("Evcil hayvanın adı (ör. Pamuk)")] string hayvanAdi)
    {
        var hayvan = await _hayvan.AdlaBulAsync(hayvanAdi, Kullanici);
        if (hayvan is null) return new { hata = $"'{hayvanAdi}' adında bir evcil hayvanınız bulunamadı." };

        var takvim = await _hayvan.AsiTakvimiAsync(hayvan.Id, Kullanici);
        return takvim!.Dto();
    }

    [McpServerTool(Name = "randevu_olustur", Destructive = false, Idempotent = false)]
    [Description("Evcil hayvan için 'Bekliyor' durumunda randevu oluşturur. Saat uygun değilse (müsaitlik, çakışma, klinik saati) nedenini açıklar.")]
    public async Task<object> RandevuOlustur(
        [Description("Evcil hayvanın adı")] string hayvanAdi,
        [Description("Hizmet numarası (hizmetleri_listele)")] int hizmetId,
        [Description("Veteriner hekim numarası (uygun_saatler)")] int veterinerId,
        [Description("Tarih, yyyy-MM-dd")] string tarih,
        [Description("Saat, HH:mm (ör. 10:30)")] string saat,
        [Description("İsteğe bağlı not (şikâyet vb.)")] string? not = null)
    {
        var hayvan = await _hayvan.AdlaBulAsync(hayvanAdi, Kullanici);
        if (hayvan is null) return new { basarili = false, nedenler = new[] { $"'{hayvanAdi}' adında bir evcil hayvanınız bulunamadı." } };

        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun) ||
            !TimeOnly.TryParseExact(saat, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var zaman))
            return new { basarili = false, nedenler = new[] { "Tarih yyyy-MM-dd, saat HH:mm biçiminde olmalıdır." } };

        var sonuc = await _randevu.OlusturAsync(new RandevuTalebi(hayvan.Id, hizmetId, veterinerId, gun.ToDateTime(zaman), not), Kullanici);
        if (!sonuc.Basarili)
            return new { basarili = false, nedenler = sonuc.Hatalar };

        var randevu = await _randevu.GetirAsync(sonuc.Randevu!.Id, Kullanici);
        return new
        {
            basarili = true,
            mesaj = "Randevu talebi oluşturuldu; hekim onayladığında kesinleşecek.",
            randevu = randevu!.Dto()
        };
    }
}
