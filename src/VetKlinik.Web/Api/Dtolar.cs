using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Web.Api;

// REST API ve MCP araçları entity yerine bu DTO'ları döndürür:
// veritabanı yapısı dışarı açılmaz, döngüsel ilişkiler ve hassas alanlar (SahipId, KullaniciId...) gönderilmez.

public record HizmetDto(int Id, string Ad, string? Aciklama, int SureDakika, decimal Ucret, int KlinikId, string KlinikAdi);

public record VeterinerDto(int Id, string AdSoyad, string? Unvan, int KlinikId, string KlinikAdi,
    IReadOnlyList<string> Uzmanliklar, IReadOnlyList<string> Hizmetler);

public record UygunHekimDto(int VeterinerId, string AdSoyad, string? Unvan, string KlinikAdi, IReadOnlyList<string> Saatler);

public record EvcilHayvanDto(int Id, string Ad, string Tur, string Irk, DateOnly DogumTarihi, int Yas, decimal Kilo, string Cinsiyet);

public record AsiDto(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi, string? Notlar);

public record AsiTakvimiDto(int EvcilHayvanId, string HayvanAdi, IReadOnlyList<AsiDto> Gecmis,
    IReadOnlyList<AsiDto> YaklasanDozlar, IReadOnlyList<AsiDto> GecikmisDozlar);

public record RandevuDto(int Id, DateTime Baslangic, DateTime Bitis, int SureDakika, decimal Ucret, string Durum,
    int EvcilHayvanId, string HayvanAdi, int HizmetId, string HizmetAdi, int VeterinerId, string VeterinerAdi,
    string? SahipNotu, string? RedNedeni, string? MuayeneNotu);

/// <summary>POST /api/randevular gövdesi.</summary>
public class RandevuOlusturDto
{
    [Required(ErrorMessage = "evcilHayvanId zorunludur.")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "hizmetId zorunludur.")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "veterinerId zorunludur.")]
    public int? VeterinerId { get; set; }

    /// <summary>Yerel saat, ör. "2026-12-21T10:30:00".</summary>
    [Required(ErrorMessage = "baslangic zorunludur.")]
    public DateTime? Baslangic { get; set; }

    [StringLength(500, ErrorMessage = "sahipNotu en fazla 500 karakter olabilir.")]
    public string? SahipNotu { get; set; }
}

/// <summary>Hizmet türüne göre randevu sayısı ve ciro raporunun bir satırı.</summary>
public record HizmetRaporDto(int HizmetId, string HizmetAdi, int ToplamRandevu, int Tamamlanan, int Bekleyen,
    int Onaylanan, int Reddedilen, int IptalEdilen, decimal Ciro);

public record RaporDto(DateOnly Baslangic, DateOnly Bitis, int ToplamRandevu, decimal ToplamCiro, IReadOnlyList<HizmetRaporDto> Hizmetler);
