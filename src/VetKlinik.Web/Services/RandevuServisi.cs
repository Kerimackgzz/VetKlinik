using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Helpers;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

/// <summary>Randevu oluşturma/güncelleme isteği (MVC formu, REST API ve MCP aracı aynı nesneyi kullanır).</summary>
public record RandevuTalebi(int EvcilHayvanId, int HizmetId, int VeterinerId, DateTime Baslangic, string? SahipNotu = null);

/// <summary>Bir hekimin belirli bir gündeki boş saatleri.</summary>
public record UygunHekim(int VeterinerId, string AdSoyad, string? Unvan, string KlinikAdi, List<TimeOnly> Saatler);

/// <summary>İşlem sonucu: başarılıysa randevu, değilse kullanıcıya gösterilecek Türkçe nedenler.</summary>
public record RandevuSonucu(bool Basarili, Randevu? Randevu, List<string> Hatalar)
{
    public static RandevuSonucu Tamam(Randevu r) => new(true, r, new());
    public static RandevuSonucu Hata(params string[] hatalar) => new(false, null, hatalar.ToList());
}

/// <summary>
/// Randevu iş kuralları — uygulamanın tek doğruluk kaynağı:
/// • Randevu yalnızca hekimin müsaitlik saatleri ve kliniğin çalışma saatleri içinde alınabilir.
/// • Hizmet süresi çakışma hesabına dahildir: [başlangıç, başlangıç + süre) aralığı hekimin
///   (ve hayvanın) aktif randevularıyla kesişemez.
/// • Randevu "Bekliyor" durumunda oluşur; Admin veya ilgili veteriner onaylar ya da reddeder.
/// • Üye yalnızca kendi hayvanı için randevu alır ve yalnızca kendi randevularını görür.
/// </summary>
public class RandevuServisi
{
    /// <summary>Boş saat listesinde saatler bu aralıkla önerilir.</summary>
    public const int SlotDakika = 15;

    /// <summary>Çakışma hesabına giren (saati dolduran) durumlar.</summary>
    private static readonly RandevuDurumu[] AktifDurumlar = { RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi };

    /// <summary>Aynı anda iki kişinin aynı saati kapmasını engeller (kontrol + kayıt tek seferde yapılır).</summary>
    private static readonly SemaphoreSlim KayitKilidi = new(1, 1);

    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _saat;

    /// <param name="saat">Şimdiki zaman; testlerde sabit bir zaman verilebilir.</param>
    public RandevuServisi(ApplicationDbContext db, TimeProvider saat)
    {
        _db = db;
        _saat = saat;
    }

    private DateTime _simdi() => _saat.GetLocalNow().DateTime;

    // ====================================================================== Sorgular

    /// <summary>
    /// Kullanıcının görebildiği randevular (yetkilendirme filtresi):
    /// Admin hepsini, veteriner yalnızca kendisine ait olanları, üye yalnızca kendi hayvanlarınınkini görür.
    /// </summary>
    public IQueryable<Randevu> Erisilebilir(KullaniciBaglami k)
    {
        if (k.Admin) return _db.Randevular;
        if (k.Veteriner) return _db.Randevular.Where(r => r.Veteriner!.KullaniciId == k.Id);
        return _db.Randevular.Where(r => r.EvcilHayvan!.SahipId == k.Id);
    }

    private IQueryable<Randevu> Detayli(IQueryable<Randevu> sorgu) => sorgu
        .Include(r => r.EvcilHayvan).ThenInclude(e => e!.Sahip)
        .Include(r => r.Veteriner).ThenInclude(v => v!.Klinik)
        .Include(r => r.Hizmet);

    public Task<Randevu?> GetirAsync(int id, KullaniciBaglami k) =>
        Detayli(Erisilebilir(k)).FirstOrDefaultAsync(r => r.Id == id);

    public Task<List<Randevu>> ListeleAsync(KullaniciBaglami k, RandevuDurumu? durum = null, DateOnly? tarih = null, int? veterinerId = null)
    {
        var sorgu = Detayli(Erisilebilir(k)).AsNoTracking();
        if (durum.HasValue) sorgu = sorgu.Where(r => r.Durum == durum);
        if (veterinerId.HasValue) sorgu = sorgu.Where(r => r.VeterinerId == veterinerId);
        if (tarih.HasValue)
        {
            var gun = tarih.Value.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic >= gun && r.Baslangic < gun.AddDays(1));
        }
        return sorgu.OrderByDescending(r => r.Baslangic).ToListAsync();
    }

    /// <summary>Randevu alınabilecek hizmetler (aktif hizmet, aktif klinik, en az bir aktif hekim).</summary>
    public Task<List<Hizmet>> RandevuyaAcikHizmetlerAsync() =>
        _db.Hizmetler.AsNoTracking().Include(h => h.Klinik)
            .Where(h => h.Aktif && h.Klinik!.Aktif && h.Veterinerler.Any(v => v.Aktif))
            .OrderBy(h => h.Klinik!.Ad).ThenBy(h => h.Ad).ToListAsync();

    /// <summary>Hizmeti verebilen aktif hekimler.</summary>
    public Task<List<Veteriner>> HizmetiVerenHekimlerAsync(int hizmetId) =>
        _db.Veterinerler.AsNoTracking()
            .Where(v => v.Aktif && v.Klinik!.Aktif && v.Hizmetler.Any(h => h.Id == hizmetId))
            .OrderBy(v => v.AdSoyad).ToListAsync();

    /// <summary>
    /// Seçilen gün ve hizmet için boş olan hekimleri ve saatleri listeler (MCP: uygun_saatler).
    /// Her hekim için: müsaitlik aralığı ∩ klinik çalışma saati içinde, hizmet süresi sığan,
    /// mevcut randevularla çakışmayan ve geçmişte kalmayan başlangıç saatleri.
    /// </summary>
    /// <param name="evcilHayvanId">Verilirse hayvanın aynı gündeki diğer randevularıyla çakışan saatler de çıkarılır.</param>
    /// <param name="haricRandevuId">Düzenlenen randevu (kendi saati dolu sayılmaz).</param>
    public async Task<List<UygunHekim>> UygunSaatlerAsync(int hizmetId, DateOnly tarih, int? veterinerId = null,
        int? evcilHayvanId = null, int? haricRandevuId = null)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking().Include(h => h.Klinik)
            .FirstOrDefaultAsync(h => h.Id == hizmetId && h.Aktif && h.Klinik!.Aktif);
        if (hizmet is null) return new();

        var gun = tarih.DayOfWeek;
        var klinikSaati = await _db.CalismaSaatleri.AsNoTracking()
            .FirstOrDefaultAsync(c => c.KlinikId == hizmet.KlinikId && c.Gun == gun);
        if (klinikSaati is null) return new();   // klinik o gün kapalı

        var hekimler = await _db.Veterinerler.AsNoTracking()
            .Include(v => v.Musaitlikler)
            .Include(v => v.Klinik)
            .Where(v => v.Aktif && v.KlinikId == hizmet.KlinikId && v.Hizmetler.Any(h => h.Id == hizmetId))
            .Where(v => veterinerId == null || v.Id == veterinerId)
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();

        var gunBasi = tarih.ToDateTime(TimeOnly.MinValue);
        var hekimIdleri = hekimler.Select(h => h.Id).ToList();
        var doluAraliklar = await _db.Randevular.AsNoTracking()
            .Where(r => (hekimIdleri.Contains(r.VeterinerId) || r.EvcilHayvanId == evcilHayvanId)
                        && AktifDurumlar.Contains(r.Durum) && r.Id != (haricRandevuId ?? 0)
                        && r.Baslangic >= gunBasi && r.Baslangic < gunBasi.AddDays(1))
            .Select(r => new { r.VeterinerId, r.EvcilHayvanId, r.Baslangic, r.SureDakika })
            .ToListAsync();

        var simdi = _simdi();
        var sonuc = new List<UygunHekim>();
        foreach (var hekim in hekimler)
        {
            var saatler = new List<TimeOnly>();
            foreach (var m in hekim.Musaitlikler.Where(m => m.Gun == gun))
            {
                // Müsaitlik ile klinik saatinin kesişimi (gün başından itibaren dakika olarak)
                var basDk = (int)Math.Max(m.Baslangic.ToTimeSpan().TotalMinutes, klinikSaati.Acilis.ToTimeSpan().TotalMinutes);
                var bitDk = (int)Math.Min(m.Bitis.ToTimeSpan().TotalMinutes, klinikSaati.Kapanis.ToTimeSpan().TotalMinutes);

                // Hizmet süresinin tamamı aralığa sığmalı: [dk, dk + süre] ⊆ [basDk, bitDk]
                for (var dk = basDk; dk + hizmet.SureDakika <= bitDk; dk += SlotDakika)
                {
                    var baslangic = gunBasi.AddMinutes(dk);
                    var bitis = baslangic.AddMinutes(hizmet.SureDakika);
                    if (baslangic <= simdi) continue;
                    // Hekimin ya da hayvanın o aralıkta başka randevusu varsa saat önerilmez
                    var cakisiyor = doluAraliklar.Any(d => (d.VeterinerId == hekim.Id || d.EvcilHayvanId == evcilHayvanId)
                        && d.Baslangic < bitis && d.Baslangic.AddMinutes(d.SureDakika) > baslangic);
                    if (!cakisiyor) saatler.Add(TimeOnly.FromDateTime(baslangic));
                }
            }
            if (saatler.Count > 0)
                sonuc.Add(new UygunHekim(hekim.Id, hekim.AdSoyad, hekim.Unvan, hekim.Klinik!.Ad, saatler.Distinct().OrderBy(s => s).ToList()));
        }
        return sonuc;
    }

    // ====================================================================== Oluşturma ve güncelleme

    /// <summary>"Bekliyor" durumunda randevu oluşturur; uygun değilse nedenleri döner (MCP: randevu_olustur).</summary>
    public async Task<RandevuSonucu> OlusturAsync(RandevuTalebi talep, KullaniciBaglami k)
    {
        await KayitKilidi.WaitAsync();
        try
        {
            var (hatalar, hizmet) = await UygunlukKontrolAsync(talep, k, haricRandevuId: null);
            if (hatalar.Count > 0) return new RandevuSonucu(false, null, hatalar);

            var randevu = new Randevu
            {
                EvcilHayvanId = talep.EvcilHayvanId,
                VeterinerId = talep.VeterinerId,
                HizmetId = talep.HizmetId,
                Baslangic = talep.Baslangic,
                SureDakika = hizmet!.SureDakika,   // hizmetin o anki süresi ve ücreti randevuya kopyalanır
                Ucret = hizmet.Ucret,
                Durum = RandevuDurumu.Bekliyor,
                SahipNotu = string.IsNullOrWhiteSpace(talep.SahipNotu) ? null : talep.SahipNotu.Trim(),
                OlusturmaTarihi = _simdi()
            };
            _db.Randevular.Add(randevu);
            await _db.SaveChangesAsync();
            return RandevuSonucu.Tamam(randevu);
        }
        finally
        {
            KayitKilidi.Release();
        }
    }

    /// <summary>
    /// Üye, henüz onaylanmamış (Bekliyor) randevusunun hizmetini/hekimini/saatini değiştirebilir.
    /// Admin ayrıca onaylanmış randevuyu da yeniden planlayabilir (ör. telefonla gelen değişiklik talebi).
    /// </summary>
    public async Task<RandevuSonucu> GuncelleAsync(int id, RandevuTalebi talep, KullaniciBaglami k)
    {
        await KayitKilidi.WaitAsync();
        try
        {
            var randevu = await Erisilebilir(k).FirstOrDefaultAsync(r => r.Id == id);
            if (randevu is null) return RandevuSonucu.Hata("Randevu bulunamadı.");
            var degistirilebilir = randevu.Durum == RandevuDurumu.Bekliyor || (k.Admin && randevu.Durum == RandevuDurumu.Onaylandi);
            if (!degistirilebilir)
                return RandevuSonucu.Hata(k.Admin
                    ? "Yalnızca bekleyen veya onaylanmış randevular değiştirilebilir."
                    : "Yalnızca onay bekleyen randevular değiştirilebilir.");

            var (hatalar, hizmet) = await UygunlukKontrolAsync(talep, k, haricRandevuId: id);
            if (hatalar.Count > 0) return new RandevuSonucu(false, null, hatalar);

            randevu.EvcilHayvanId = talep.EvcilHayvanId;
            randevu.VeterinerId = talep.VeterinerId;
            randevu.HizmetId = talep.HizmetId;
            randevu.Baslangic = talep.Baslangic;
            randevu.SureDakika = hizmet!.SureDakika;
            randevu.Ucret = hizmet.Ucret;
            randevu.SahipNotu = string.IsNullOrWhiteSpace(talep.SahipNotu) ? null : talep.SahipNotu.Trim();
            await _db.SaveChangesAsync();
            return RandevuSonucu.Tamam(randevu);
        }
        finally
        {
            KayitKilidi.Release();
        }
    }

    /// <summary>
    /// Talebin tüm kurallara uyup uymadığını kontrol eder. Uygun değilse kullanıcıya gösterilecek nedenleri döndürür
    /// (ör. "Dr. X bu saatte 10:00–10:30 arasında başka bir randevuda.").
    /// </summary>
    public async Task<(List<string> Hatalar, Hizmet? Hizmet)> UygunlukKontrolAsync(RandevuTalebi talep, KullaniciBaglami k, int? haricRandevuId)
    {
        var hatalar = new List<string>();

        // 1) Hayvan bu kullanıcıya ait mi? (Admin herkes adına alabilir)
        var hayvan = await _db.EvcilHayvanlar.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == talep.EvcilHayvanId && (k.Admin || e.SahipId == k.Id));
        if (hayvan is null) hatalar.Add("Evcil hayvan bulunamadı.");

        // 2) Hizmet ve hekim geçerli mi?
        var hizmet = await _db.Hizmetler.AsNoTracking().Include(h => h.Klinik).FirstOrDefaultAsync(h => h.Id == talep.HizmetId);
        var hekim = await _db.Veterinerler.AsNoTracking()
            .Include(v => v.Musaitlikler).Include(v => v.Hizmetler)
            .FirstOrDefaultAsync(v => v.Id == talep.VeterinerId);

        if (hizmet is null || !hizmet.Aktif || !hizmet.Klinik!.Aktif)
            hatalar.Add("Seçilen hizmet şu anda randevuya açık değil.");
        if (hekim is null || !hekim.Aktif)
            hatalar.Add("Seçilen hekim şu anda randevu kabul etmiyor.");
        if (hatalar.Count > 0) return (hatalar, hizmet);

        if (!hekim!.Hizmetler.Any(h => h.Id == hizmet!.Id) || hekim.KlinikId != hizmet!.KlinikId)
            return (new() { $"{hekim.AdSoyad} \"{hizmet!.Ad}\" hizmetini vermiyor." }, hizmet);

        var baslangic = talep.Baslangic;
        var bitis = baslangic.AddMinutes(hizmet!.SureDakika);
        var tarih = DateOnly.FromDateTime(baslangic);
        var bas = TimeOnly.FromDateTime(baslangic);
        var bit = TimeOnly.FromDateTime(bitis);

        // 3) Geçmiş bir zaman olamaz; dakika 5'in katı olmalı
        if (baslangic <= _simdi())
            hatalar.Add("Geçmiş bir tarih/saat için randevu alınamaz.");
        if (baslangic.Minute % 5 != 0 || baslangic.TimeOfDay.Ticks % TimeSpan.TicksPerMinute != 0)
            hatalar.Add("Randevu saati 5 dakikanın katı olmalıdır (ör. 10:00, 10:15).");
        if (bitis.Date != baslangic.Date)
            hatalar.Add("Randevu gün içinde bitmelidir.");

        // 4) Klinik o gün ve saatte açık mı?
        var klinikSaati = await _db.CalismaSaatleri.AsNoTracking()
            .FirstOrDefaultAsync(c => c.KlinikId == hizmet.KlinikId && c.Gun == tarih.DayOfWeek);
        if (klinikSaati is null)
            hatalar.Add($"Klinik {tarih.DayOfWeek.TurkceAd()} günleri kapalıdır.");
        else if (bas < klinikSaati.Acilis || bit > klinikSaati.Kapanis || bitis.Date != baslangic.Date)
            hatalar.Add($"Randevu klinik çalışma saatleri ({klinikSaati.Acilis:HH\\:mm}–{klinikSaati.Kapanis:HH\\:mm}) içinde olmalıdır.");

        // 5) Hekim müsait mi? (hizmet süresinin tamamı müsaitlik aralığına sığmalı)
        var gunlukMusaitlik = hekim.Musaitlikler.Where(m => m.Gun == tarih.DayOfWeek).ToList();
        if (gunlukMusaitlik.Count == 0)
            hatalar.Add($"{hekim.AdSoyad} {tarih.DayOfWeek.TurkceAd()} günleri çalışmıyor.");
        else if (!gunlukMusaitlik.Any(m => bas >= m.Baslangic && bit <= m.Bitis && bitis.Date == baslangic.Date))
            hatalar.Add($"{hekim.AdSoyad} bu saatte müsait değil. Müsaitlik: " +
                        string.Join(", ", gunlukMusaitlik.Select(m => $"{m.Baslangic:HH\\:mm}–{m.Bitis:HH\\:mm}")) +
                        $" (hizmet süresi {hizmet.SureDakika} dk dahil).");

        // 6) Çakışma: hekimin aynı aralıkta başka aktif randevusu var mı? (hizmet süresi dahil)
        var hekimCakisma = await _db.Randevular.AsNoTracking()
            .Where(r => r.VeterinerId == hekim.Id && AktifDurumlar.Contains(r.Durum) && r.Id != (haricRandevuId ?? 0)
                        && r.Baslangic < bitis && r.Baslangic.AddMinutes(r.SureDakika) > baslangic)
            .OrderBy(r => r.Baslangic).FirstOrDefaultAsync();
        if (hekimCakisma is not null)
            hatalar.Add($"{hekim.AdSoyad} {hekimCakisma.Baslangic:HH\\:mm}–{hekimCakisma.Bitis:HH\\:mm} arasında başka bir randevuda. " +
                        $"Seçtiğiniz aralık: {bas:HH\\:mm}–{bit:HH\\:mm}.");

        // 7) Aynı hayvanın aynı saatte başka randevusu olamaz
        if (hayvan is not null)
        {
            var hayvanCakisma = await _db.Randevular.AsNoTracking()
                .AnyAsync(r => r.EvcilHayvanId == hayvan.Id && AktifDurumlar.Contains(r.Durum) && r.Id != (haricRandevuId ?? 0)
                               && r.Baslangic < bitis && r.Baslangic.AddMinutes(r.SureDakika) > baslangic);
            if (hayvanCakisma)
                hatalar.Add($"{hayvan.Ad} için bu saatlerde zaten bir randevu var.");
        }

        return (hatalar, hizmet);
    }

    // ====================================================================== Durum değişiklikleri

    /// <summary>Admin her randevuyu, veteriner yalnızca kendi randevusunu yönetebilir.</summary>
    private async Task<Randevu?> YonetilebilirAsync(int id, KullaniciBaglami k) =>
        (k.Admin || k.Veteriner) ? await Detayli(Erisilebilir(k)).FirstOrDefaultAsync(r => r.Id == id) : null;

    public async Task<RandevuSonucu> OnaylaAsync(int id, KullaniciBaglami k)
    {
        var r = await YonetilebilirAsync(id, k);
        if (r is null) return RandevuSonucu.Hata("Randevu bulunamadı.");
        if (r.Durum != RandevuDurumu.Bekliyor) return RandevuSonucu.Hata("Yalnızca onay bekleyen randevular onaylanabilir.");
        // Not: saati geçmiş bekleyen randevu da onaylanabilir (hasta gelmiş ve muayene edilmiş olabilir).

        r.Durum = RandevuDurumu.Onaylandi;
        await _db.SaveChangesAsync();
        return RandevuSonucu.Tamam(r);
    }

    public async Task<RandevuSonucu> ReddetAsync(int id, string? neden, KullaniciBaglami k)
    {
        var r = await YonetilebilirAsync(id, k);
        if (r is null) return RandevuSonucu.Hata("Randevu bulunamadı.");
        if (r.Durum is not (RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi))
            return RandevuSonucu.Hata("Bu randevu reddedilemez.");
        if (r.Durum == RandevuDurumu.Onaylandi && r.Baslangic <= _simdi())
            return RandevuSonucu.Hata("Saati geçmiş onaylı randevu reddedilemez; muayene notu girerek tamamlayınız.");
        if (string.IsNullOrWhiteSpace(neden)) return RandevuSonucu.Hata("Red nedeni yazılmalıdır.");

        r.Durum = RandevuDurumu.Reddedildi;
        r.RedNedeni = neden.Trim();
        await _db.SaveChangesAsync();
        return RandevuSonucu.Tamam(r);
    }

    /// <summary>Hekim muayeneyi tamamlar ve muayene notunu girer (tamamlanmış randevunun notu da güncellenebilir).</summary>
    public async Task<RandevuSonucu> TamamlaAsync(int id, string? muayeneNotu, KullaniciBaglami k)
    {
        var r = await YonetilebilirAsync(id, k);
        if (r is null) return RandevuSonucu.Hata("Randevu bulunamadı.");
        if (r.Durum is not (RandevuDurumu.Onaylandi or RandevuDurumu.Tamamlandi))
            return RandevuSonucu.Hata("Yalnızca onaylanmış randevular tamamlanabilir.");
        if (r.Durum == RandevuDurumu.Onaylandi && r.Baslangic > _simdi())
            return RandevuSonucu.Hata("Randevu saati gelmeden muayene tamamlanamaz.");
        if (string.IsNullOrWhiteSpace(muayeneNotu)) return RandevuSonucu.Hata("Muayene notu yazılmalıdır.");
        if (muayeneNotu.Length > 4000) return RandevuSonucu.Hata("Muayene notu en fazla 4000 karakter olabilir.");

        r.Durum = RandevuDurumu.Tamamlandi;
        r.MuayeneNotu = muayeneNotu.Trim();
        await _db.SaveChangesAsync();
        return RandevuSonucu.Tamam(r);
    }

    /// <summary>Üye, saati gelmemiş randevusunu iptal edebilir.</summary>
    public async Task<RandevuSonucu> IptalEtAsync(int id, KullaniciBaglami k)
    {
        var r = await Detayli(Erisilebilir(k)).FirstOrDefaultAsync(r => r.Id == id);
        if (r is null) return RandevuSonucu.Hata("Randevu bulunamadı.");
        if (r.Durum is not (RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi))
            return RandevuSonucu.Hata("Bu randevu iptal edilemez.");
        if (r.Baslangic <= _simdi()) return RandevuSonucu.Hata("Saati geçmiş randevu iptal edilemez.");

        r.Durum = RandevuDurumu.IptalEdildi;
        await _db.SaveChangesAsync();
        return RandevuSonucu.Tamam(r);
    }

    /// <summary>Admin randevu kaydını tamamen silebilir; muayene geçmişi korunsun diye tamamlanmış randevu silinemez.</summary>
    public async Task<RandevuSonucu> SilAsync(int id, KullaniciBaglami k)
    {
        if (!k.Admin) return RandevuSonucu.Hata("Randevu bulunamadı.");
        var r = await _db.Randevular.FirstOrDefaultAsync(r => r.Id == id);
        if (r is null) return RandevuSonucu.Hata("Randevu bulunamadı.");
        if (r.Durum == RandevuDurumu.Tamamlandi) return RandevuSonucu.Hata("Tamamlanmış randevu silinemez (muayene geçmişi korunur).");

        _db.Randevular.Remove(r);
        await _db.SaveChangesAsync();
        return RandevuSonucu.Tamam(r);
    }
}
