using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Helpers;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

/// <summary>Bir hayvanın aşı durumu: geçmiş uygulamalar, yaklaşan ve gecikmiş dozlar.</summary>
public record AsiTakvimi(EvcilHayvan Hayvan, List<AsiKaydi> Gecmis, List<AsiKaydi> Yaklasan, List<AsiKaydi> Geciken);

/// <summary>
/// Evcil hayvan ve aşı kayıtlarıyla ilgili iş kuralları. Tüm sorgular kullanıcı bağlamıyla süzülür:
/// üye yalnızca kendi hayvanlarını, admin hepsini görür. Başkasına ait kayıt istendiğinde null döner
/// (controller bunu 404'e çevirir; kaydın var olduğu bile belli edilmez).
/// </summary>
public class EvcilHayvanServisi
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _saat;

    public EvcilHayvanServisi(ApplicationDbContext db, TimeProvider saat)
    {
        _db = db;
        _saat = saat;
    }

    /// <summary>Uygulamanın saatine göre bugünün tarihi.</summary>
    public DateOnly Bugun => DateOnly.FromDateTime(_saat.GetLocalNow().Date);

    /// <summary>Kullanıcının erişebildiği hayvanlar (yetkilendirme filtresi).</summary>
    public IQueryable<EvcilHayvan> Erisilebilir(KullaniciBaglami k) =>
        k.Admin ? _db.EvcilHayvanlar : _db.EvcilHayvanlar.Where(e => e.SahipId == k.Id);

    public Task<List<EvcilHayvan>> ListeleAsync(KullaniciBaglami k, string? ara = null)
    {
        var sorgu = Erisilebilir(k).AsNoTracking().Include(e => e.Sahip).Include(e => e.AsiKayitlari).AsQueryable();
        if (!string.IsNullOrWhiteSpace(ara))
            sorgu = sorgu.Where(e => EF.Functions.Like(e.Ad, $"%{ara.Trim()}%") || EF.Functions.Like(e.Tur, $"%{ara.Trim()}%"));
        return sorgu.OrderBy(e => e.Ad).ToListAsync();
    }

    public Task<EvcilHayvan?> GetirAsync(int id, KullaniciBaglami k) =>
        Erisilebilir(k).Include(e => e.Sahip).FirstOrDefaultAsync(e => e.Id == id);

    /// <summary>Hayvanı adıyla bulur (ör. MCP: "Pamuk'un aşısı ne zaman?"). Üye için ad, sahibine göre benzersizdir.</summary>
    public async Task<EvcilHayvan?> AdlaBulAsync(string ad, KullaniciBaglami k)
    {
        // Türkçe büyük/küçük harf eşleşmesi (I/ı, İ/i) bellekte yapılır; bir üyenin hayvan sayısı azdır.
        var adaylar = await Erisilebilir(k).Include(e => e.Sahip).ToListAsync();
        return adaylar.FirstOrDefault(e => Metin.AyniMi(e.Ad, ad));
    }

    /// <summary>Aynı sahibin aynı isimde başka hayvanı var mı?</summary>
    public async Task<bool> AyniIsimVarMiAsync(string sahipId, string ad, int haricId = 0)
    {
        var isimler = await _db.EvcilHayvanlar.Where(e => e.SahipId == sahipId && e.Id != haricId).Select(e => e.Ad).ToListAsync();
        return isimler.Any(i => Metin.AyniMi(i, ad));
    }

    /// <summary>Hayvanın randevusu var mı? (Randevusu olan hayvan silinemez; muayene geçmişi korunur.)</summary>
    public Task<bool> RandevusuVarMiAsync(int hayvanId) => _db.Randevular.AnyAsync(r => r.EvcilHayvanId == hayvanId);

    /// <summary>
    /// Aşı takvimi: her aşının en son uygulaması esas alınır. Sonraki doz tarihi bugünden önceyse "gecikmiş",
    /// bugün veya sonrasıysa "yaklaşan" sayılır.
    /// </summary>
    public async Task<AsiTakvimi?> AsiTakvimiAsync(int hayvanId, KullaniciBaglami k)
    {
        var hayvan = await Erisilebilir(k).AsNoTracking().Include(e => e.AsiKayitlari).FirstOrDefaultAsync(e => e.Id == hayvanId);
        return hayvan is null ? null : AsiTakvimiHesapla(hayvan, Bugun);
    }

    public static AsiTakvimi AsiTakvimiHesapla(EvcilHayvan hayvan, DateOnly? bugunTarihi = null)
    {
        var bugun = bugunTarihi ?? DateOnly.FromDateTime(DateTime.Today);
        var gecmis = hayvan.AsiKayitlari.OrderByDescending(a => a.YapildigiTarih).ToList();

        // Her aşı adı için en son yapılan doz (LINQ GroupBy)
        var sonDozlar = hayvan.AsiKayitlari
            .GroupBy(a => Metin.Sadelestir(a.AsiAdi))
            .Select(g => g.OrderByDescending(a => a.YapildigiTarih).First())
            .Where(a => a.SonrakiDozTarihi.HasValue)
            .ToList();

        var yaklasan = sonDozlar.Where(a => a.SonrakiDozTarihi >= bugun).OrderBy(a => a.SonrakiDozTarihi).ToList();
        var geciken = sonDozlar.Where(a => a.SonrakiDozTarihi < bugun).OrderBy(a => a.SonrakiDozTarihi).ToList();
        return new AsiTakvimi(hayvan, gecmis, yaklasan, geciken);
    }

    /// <summary>Kullanıcının erişebildiği aşı kaydı (hayvanın sahibi değilse null).</summary>
    public Task<AsiKaydi?> AsiKaydiGetirAsync(int id, KullaniciBaglami k) =>
        _db.AsiKayitlari.Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == id && (k.Admin || a.EvcilHayvan!.SahipId == k.Id));
}
