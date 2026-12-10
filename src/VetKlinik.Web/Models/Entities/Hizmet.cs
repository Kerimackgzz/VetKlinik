using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinik.Web.Models.Entities;

/// <summary>Kliniğin sunduğu hizmet (muayene, aşı, kısırlaştırma, diş temizliği, tıraş ve bakım...).</summary>
public class Hizmet
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik seçiniz.")]
    [Range(1, int.MaxValue, ErrorMessage = "Klinik seçiniz.")]
    [Display(Name = "Klinik")]
    public int KlinikId { get; set; }
    public Klinik? Klinik { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Hizmet adı {2}-{1} karakter olmalıdır.")]
    [Display(Name = "Hizmet Adı")]
    public string Ad { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "Açıklama")]
    public string? Aciklama { get; set; }

    [Required(ErrorMessage = "{0} zorunludur.")]
    [Range(5, 480, ErrorMessage = "Süre {1}-{2} dakika arasında olmalıdır.")]
    [Display(Name = "Süre (dk)")]
    public int SureDakika { get; set; }

    [Required(ErrorMessage = "{0} zorunludur.")]
    [Range(typeof(decimal), "0", "100000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "Ücret {1}-{2} arasında olmalıdır.")]
    [Column(TypeName = "decimal(10,2)")]
    [Display(Name = "Ücret (₺)")]
    public decimal Ucret { get; set; }

    [Display(Name = "Aktif")]
    public bool Aktif { get; set; } = true;

    /// <summary>Bu hizmeti verebilen veteriner hekimler (çoka-çok).</summary>
    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
}
