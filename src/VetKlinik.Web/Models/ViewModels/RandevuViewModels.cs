using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Models.ViewModels;

/// <summary>Randevu alma / değiştirme formu.</summary>
public class RandevuFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan seçiniz.")]
    [Display(Name = "Evcil Hayvan")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Hizmet seçiniz.")]
    [Display(Name = "Hizmet")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "Hekim seçiniz.")]
    [Display(Name = "Veteriner Hekim")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Tarih seçiniz.")]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "Saat seçiniz.")]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    [StringLength(500, ErrorMessage = "Not en fazla {1} karakter olabilir.")]
    [Display(Name = "Not (şikâyet, istek vb.)")]
    public string? SahipNotu { get; set; }

    // Form seçenekleri
    public SelectList? Hayvanlar { get; set; }
    public List<Hizmet> Hizmetler { get; set; } = new();
    public List<Veteriner> Hekimler { get; set; } = new();
}

/// <summary>Veteriner/Admin: reddetme ve muayene notu formları.</summary>
public class RandevuIslemViewModel
{
    public Randevu Randevu { get; set; } = null!;

    [StringLength(4000, ErrorMessage = "Muayene notu en fazla {1} karakter olabilir.")]
    [Display(Name = "Muayene Notu")]
    public string? MuayeneNotu { get; set; }

    /// <summary>Hekimin muayene sırasında görmesi için hayvanın aşı geçmişi.</summary>
    public List<AsiKaydi> AsiGecmisi { get; set; } = new();

    /// <summary>Aynı hayvanın önceki muayeneleri.</summary>
    public List<Randevu> OncekiMuayeneler { get; set; } = new();
}

public class VeterinerPanelViewModel
{
    public Veteriner? Hekim { get; set; }
    public List<Randevu> Bekleyenler { get; set; } = new();
    public List<Randevu> Bugun { get; set; } = new();
    public List<Randevu> Yaklasan { get; set; } = new();
    public List<Randevu> Gecmis { get; set; } = new();
}
