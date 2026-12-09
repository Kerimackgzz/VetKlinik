using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Web.Models.Entities;

public class Klinik
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Klinik adı {2}-{1} karakter olmalıdır.")]
    [Display(Name = "Klinik Adı")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(250)]
    public string Adres { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon zorunludur.")]
    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(20)]
    public string Telefon { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz.")]
    [StringLength(100)]
    [Display(Name = "E-posta")]
    public string? Email { get; set; }

    /// <summary>Geçmiş randevuları olan kayıt silinmek yerine pasif yapılır.</summary>
    [Display(Name = "Aktif")]
    public bool Aktif { get; set; } = true;

    public ICollection<CalismaSaati> CalismaSaatleri { get; set; } = new List<CalismaSaati>();
    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();
    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
}
