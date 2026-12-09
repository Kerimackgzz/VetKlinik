using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetKlinik.Web.Models.Entities;

public class Randevu
{
    public int Id { get; set; }

    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    public int HizmetId { get; set; }
    public Hizmet? Hizmet { get; set; }

    [Display(Name = "Tarih / Saat")]
    public DateTime Baslangic { get; set; }

    /// <summary>Randevu alındığı andaki hizmet süresi (hizmet sonradan değişse de randevu korunur).</summary>
    [Display(Name = "Süre (dk)")]
    public int SureDakika { get; set; }

    /// <summary>Randevu alındığı andaki hizmet ücreti.</summary>
    [Column(TypeName = "decimal(10,2)")]
    [Display(Name = "Ücret (₺)")]
    public decimal Ucret { get; set; }

    [NotMapped]
    public DateTime Bitis => Baslangic.AddMinutes(SureDakika);

    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;

    [StringLength(500)]
    [Display(Name = "Sahip Notu")]
    public string? SahipNotu { get; set; }

    [StringLength(300)]
    [Display(Name = "Red Nedeni")]
    public string? RedNedeni { get; set; }

    /// <summary>Tamamlanan randevu için hekimin girdiği muayene notu.</summary>
    [StringLength(4000)]
    [Display(Name = "Muayene Notu")]
    public string? MuayeneNotu { get; set; }

    public DateTime OlusturmaTarihi { get; set; } = DateTime.Now;
}

public enum RandevuDurumu
{
    [Display(Name = "Bekliyor")] Bekliyor = 0,
    [Display(Name = "Onaylandı")] Onaylandi = 1,
    [Display(Name = "Reddedildi")] Reddedildi = 2,
    [Display(Name = "Tamamlandı")] Tamamlandi = 3,
    [Display(Name = "İptal Edildi")] IptalEdildi = 4
}
