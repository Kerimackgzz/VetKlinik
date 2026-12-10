using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;

namespace VetKlinik.Web.Helpers;

/// <summary>
/// Haftalık plan formu (7 gün) ile veritabanındaki CalismaSaati / Musaitlik kayıtları arasında dönüşüm yapar.
/// </summary>
public static class HaftalikPlan
{
    public static List<GunlukSaatViewModel> CalismaSaatlerinden(IEnumerable<CalismaSaati> saatler)
    {
        var hafta = GunlukSaatViewModel.BosHafta();
        foreach (var s in saatler)
        {
            var gun = hafta.First(g => g.Gun == s.Gun);
            (gun.Acik, gun.Baslangic, gun.Bitis) = (true, s.Acilis, s.Kapanis);
        }
        return hafta;
    }

    public static List<GunlukSaatViewModel> Musaitliklerden(IEnumerable<Musaitlik> musaitlikler)
    {
        var hafta = GunlukSaatViewModel.BosHafta();
        foreach (var m in musaitlikler)
        {
            var gun = hafta.First(g => g.Gun == m.Gun);
            (gun.Acik, gun.Baslangic, gun.Bitis) = (true, m.Baslangic, m.Bitis);
        }
        return hafta;
    }

    public static IEnumerable<CalismaSaati> CalismaSaatlerine(IEnumerable<GunlukSaatViewModel> hafta) =>
        hafta.Where(g => g.Acik && g.Baslangic.HasValue && g.Bitis.HasValue)
             .Select(g => new CalismaSaati { Gun = g.Gun, Acilis = g.Baslangic!.Value, Kapanis = g.Bitis!.Value });

    public static IEnumerable<Musaitlik> Musaitliklere(IEnumerable<GunlukSaatViewModel> hafta) =>
        hafta.Where(g => g.Acik && g.Baslangic.HasValue && g.Bitis.HasValue)
             .Select(g => new Musaitlik { Gun = g.Gun, Baslangic = g.Baslangic!.Value, Bitis = g.Bitis!.Value });

    /// <summary>
    /// Hekimin müsaitliği kliniğin çalışma saatleri dışına taşamaz. Kural ihlali varsa
    /// (gün indeksi, hata mesajı) çiftlerini döndürür.
    /// </summary>
    public static IEnumerable<(int Index, string Mesaj)> KlinikSaatleriDisindakiler(
        IList<GunlukSaatViewModel> musaitlik, IEnumerable<CalismaSaati> klinikSaatleri)
    {
        var klinik = klinikSaatleri.ToDictionary(c => c.Gun);
        for (var i = 0; i < musaitlik.Count; i++)
        {
            var g = musaitlik[i];
            if (!g.Acik || g.Baslangic is null || g.Bitis is null) continue;

            if (!klinik.TryGetValue(g.Gun, out var c))
                yield return (i, $"Klinik {g.Gun.TurkceAd()} günü kapalı.");
            else if (g.Baslangic < c.Acilis || g.Bitis > c.Kapanis)
                yield return (i, $"{g.Gun.TurkceAd()} müsaitliği klinik saatleri ({c.Acilis:HH\\:mm}–{c.Kapanis:HH\\:mm}) içinde olmalıdır.");
        }
    }
}
