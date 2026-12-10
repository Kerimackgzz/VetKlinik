using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Web.Models.Entities;

public class Veteriner
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik seçiniz.")]
    [Range(1, int.MaxValue, ErrorMessage = "Klinik seçiniz.")]
    [Display(Name = "Klinik")]
    public int KlinikId { get; set; }
    public Klinik? Klinik { get; set; }

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Ad soyad {2}-{1} karakter olmalıdır.")]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = string.Empty;

    [StringLength(50)]
    [Display(Name = "Unvan")]
    public string? Unvan { get; set; }

    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(20)]
    public string? Telefon { get; set; }

    [StringLength(1000)]
    [Display(Name = "Hakkında")]
    public string? Biyografi { get; set; }

    /// <summary>Hekimin giriş yapabilmesi için bağlı Identity kullanıcısı (Veteriner rolü).</summary>
    public string? KullaniciId { get; set; }
    public ApplicationUser? Kullanici { get; set; }

    /// <summary>Geçmiş randevuları olan kayıt silinmek yerine pasif yapılır.</summary>
    [Display(Name = "Aktif")]
    public bool Aktif { get; set; } = true;

    public ICollection<Uzmanlik> Uzmanliklar { get; set; } = new List<Uzmanlik>();
    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();
    public ICollection<Musaitlik> Musaitlikler { get; set; } = new List<Musaitlik>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
