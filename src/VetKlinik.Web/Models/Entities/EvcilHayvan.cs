using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinik.Web.Models.Entities;

public class EvcilHayvan
{
    public int Id { get; set; }

    /// <summary>Hayvanın sahibi olan üye. Yetkilendirme bu alan üzerinden yapılır.</summary>
    [Required]
    public string SahipId { get; set; } = string.Empty;
    public ApplicationUser? Sahip { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, MinimumLength = 1)]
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

    [Required(ErrorMessage = "{0} zorunludur.")]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly DogumTarihi { get; set; }

    [Required(ErrorMessage = "{0} zorunludur.")]
    // Sınırlar kültürden bağımsız okunur; aksi halde tr-TR'de "0.01" ifadesi hata verir.
    [Range(typeof(decimal), "0.01", "1000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "Kilo {1}-{2} kg arasında olmalıdır.")]
    [Column(TypeName = "decimal(6,2)")]
    [Display(Name = "Kilo (kg)")]
    public decimal Kilo { get; set; }

    [Display(Name = "Cinsiyet")]
    public Cinsiyet Cinsiyet { get; set; }

    [StringLength(260)]
    public string? FotografYolu { get; set; }

    public ICollection<AsiKaydi> AsiKayitlari { get; set; } = new List<AsiKaydi>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();

    /// <summary>Hayvanın yaşı (yıl). Görünümlerde kullanılır, veritabanına yazılmaz.</summary>
    [NotMapped]
    public int Yas => (int)((DateOnly.FromDateTime(DateTime.Today).DayNumber - DogumTarihi.DayNumber) / 365.25);
}

public enum Cinsiyet
{
    [Display(Name = "Belirtilmemiş")] Belirtilmemis = 0,
    [Display(Name = "Dişi")] Disi = 1,
    [Display(Name = "Erkek")] Erkek = 2
}
