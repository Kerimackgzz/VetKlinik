using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Models.ViewModels;

/// <summary>
/// Evcil hayvan ekleme/düzenleme formu. Entity yerine ayrı model kullanılır; böylece SahipId gibi
/// alanlar formdan gönderilerek değiştirilemez (overposting koruması).
/// </summary>
public class EvcilHayvanFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    [Display(Name = "Adı")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(40)]
    [Display(Name = "Türü")]
    public string Tur { get; set; } = string.Empty;

    [Required(ErrorMessage = "Irk zorunludur.")]
    [StringLength(60)]
    [Display(Name = "Irkı")]
    public string Irk { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(typeof(decimal), "0.01", "1000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "Kilo {1}-{2} kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal? Kilo { get; set; }

    [Display(Name = "Cinsiyet")]
    public Cinsiyet Cinsiyet { get; set; }

    [Display(Name = "Fotoğraf")]
    public IFormFile? Fotograf { get; set; }

    [Display(Name = "Mevcut fotoğrafı kaldır")]
    public bool FotografiKaldir { get; set; }

    /// <summary>Yalnızca admin başka bir üye adına hayvan eklerken kullanılır.</summary>
    [Display(Name = "Sahibi")]
    public string? SahipId { get; set; }

    public string? MevcutFotograf { get; set; }
    public SelectList? Sahipler { get; set; }

    public static readonly string[] Turler = { "Kedi", "Köpek", "Kuş", "Tavşan", "Hamster", "Balık", "Kaplumbağa", "Sürüngen", "Diğer" };

    /// <summary>Sunucu tarafı tarih kuralları.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        if (DogumTarihi > bugun)
            yield return new ValidationResult("Doğum tarihi gelecekte olamaz.", new[] { nameof(DogumTarihi) });
        else if (DogumTarihi < bugun.AddYears(-60))
            yield return new ValidationResult("Doğum tarihi en fazla 60 yıl önce olabilir.", new[] { nameof(DogumTarihi) });
    }
}

/// <summary>Aşı kaydı ekleme/düzenleme formu.</summary>
public class AsiKaydiFormViewModel : IValidatableObject
{
    public int Id { get; set; }

    public int EvcilHayvanId { get; set; }
    public string? HayvanAdi { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(80, ErrorMessage = "Aşı adı en fazla {1} karakter olabilir.")]
    [Display(Name = "Aşı Adı")]
    public string AsiAdi { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")]
    [Display(Name = "Yapıldığı Tarih")]
    public DateOnly? YapildigiTarih { get; set; }

    [Display(Name = "Sonraki Doz Tarihi")]
    public DateOnly? SonrakiDozTarihi { get; set; }

    [StringLength(500)]
    [Display(Name = "Notlar")]
    public string? Notlar { get; set; }

    public static readonly string[] YayginAsilar = { "Karma Aşı", "Kuduz", "İç Parazit", "Dış Parazit", "Lösemi (FeLV)", "Bronşin", "Lyme", "Corona", "Leptospiroz" };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (YapildigiTarih > DateOnly.FromDateTime(DateTime.Today))
            yield return new ValidationResult("Yapıldığı tarih gelecekte olamaz.", new[] { nameof(YapildigiTarih) });
        if (YapildigiTarih < new DateOnly(1980, 1, 1))
            yield return new ValidationResult("Yapıldığı tarih 1980'den önce olamaz.", new[] { nameof(YapildigiTarih) });
        if (SonrakiDozTarihi.HasValue && YapildigiTarih.HasValue && SonrakiDozTarihi <= YapildigiTarih)
            yield return new ValidationResult("Sonraki doz tarihi, yapıldığı tarihten sonra olmalıdır.", new[] { nameof(SonrakiDozTarihi) });
    }
}

public class EvcilHayvanDetayViewModel
{
    public EvcilHayvan Hayvan { get; set; } = null!;
    public AsiTakvimi Takvim { get; set; } = null!;
}

/// <summary>Üyenin tüm hayvanlarının yaklaşan/gecikmiş aşıları.</summary>
public class AsiTakvimiSayfasiViewModel
{
    public List<AsiTakvimi> Takvimler { get; set; } = new();
}
