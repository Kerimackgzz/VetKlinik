using VetKlinik.Web.Helpers;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Api;

/// <summary>Entity → DTO dönüşümleri (REST API ve MCP ortak kullanır).</summary>
public static class DtoDonusturucu
{
    public static EvcilHayvanDto Dto(this EvcilHayvan e) =>
        new(e.Id, e.Ad, e.Tur, e.Irk, e.DogumTarihi, e.Yas, e.Kilo, e.Cinsiyet.GorunenAd());

    public static AsiDto Dto(this AsiKaydi a) => new(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi, a.Notlar);

    public static AsiTakvimiDto Dto(this AsiTakvimi t) =>
        new(t.Hayvan.Id, t.Hayvan.Ad,
            t.Gecmis.Select(Dto).ToList(), t.Yaklasan.Select(Dto).ToList(), t.Geciken.Select(Dto).ToList());

    public static RandevuDto Dto(this Randevu r) =>
        new(r.Id, r.Baslangic, r.Bitis, r.SureDakika, r.Ucret, r.Durum.GorunenAd(),
            r.EvcilHayvanId, r.EvcilHayvan?.Ad ?? "", r.HizmetId, r.Hizmet?.Ad ?? "", r.VeterinerId, r.Veteriner?.AdSoyad ?? "",
            r.SahipNotu, r.RedNedeni, r.MuayeneNotu);

    public static UygunHekimDto Dto(this UygunHekim h) =>
        new(h.VeterinerId, h.AdSoyad, h.Unvan, h.KlinikAdi, h.Saatler.Select(s => s.ToString("HH\\:mm")).ToList());
}
