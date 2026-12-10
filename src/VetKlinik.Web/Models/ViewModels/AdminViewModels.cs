using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Models.ViewModels;

/// <summary>
/// Haftalık plan formundaki tek bir gün (kliniğin çalışma saati ya da hekimin müsaitliği için ortak).
/// </summary>
public class GunlukSaatViewModel : IValidatableObject
{
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Açık")]
    public bool Acik { get; set; }

    [Display(Name = "Başlangıç")]
    public TimeOnly? Baslangic { get; set; }

    [Display(Name = "Bitiş")]
    public TimeOnly? Bitis { get; set; }

    /// <summary>Sunucu tarafı doğrulama: açık işaretlenen günde iki saat de girilmeli ve bitiş başlangıçtan sonra olmalı.</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Acik) yield break;
        if (Baslangic is null || Bitis is null)
            yield return new ValidationResult("Açık günler için başlangıç ve bitiş saati girilmelidir.", new[] { nameof(Baslangic) });
        else if (Bitis <= Baslangic)
            yield return new ValidationResult("Bitiş saati başlangıç saatinden sonra olmalıdır.", new[] { nameof(Bitis) });
    }

    /// <summary>Pazartesiden başlayan 7 günlük boş plan oluşturur.</summary>
    public static List<GunlukSaatViewModel> BosHafta() =>
        Enumerable.Range(1, 7).Select(i => new GunlukSaatViewModel { Gun = (DayOfWeek)(i % 7) }).ToList();
}

public class KlinikFormViewModel
{
    public Klinik Klinik { get; set; } = new();

    /// <summary>Pazartesi–Pazar çalışma saatleri.</summary>
    public List<GunlukSaatViewModel> Saatler { get; set; } = GunlukSaatViewModel.BosHafta();
}

public class HizmetFormViewModel
{
    public Hizmet Hizmet { get; set; } = new() { Aktif = true, SureDakika = 30 };

    public SelectList? Klinikler { get; set; }
}

public class VeterinerFormViewModel
{
    public Veteriner Veteriner { get; set; } = new() { Aktif = true };

    [Display(Name = "Uzmanlık Alanları")]
    public List<int> SeciliUzmanliklar { get; set; } = new();

    [Display(Name = "Verebildiği Hizmetler")]
    public List<int> SeciliHizmetler { get; set; } = new();

    /// <summary>Pazartesi–Pazar müsaitlik saatleri.</summary>
    public List<GunlukSaatViewModel> Musaitlikler { get; set; } = GunlukSaatViewModel.BosHafta();

    /// <summary>Hekimin sisteme giriş yapacağı hesap (isteğe bağlı). Doluysa Veteriner rolüyle kullanıcı açılır.</summary>
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta giriniz.")]
    [Display(Name = "Giriş E-postası")]
    public string? HesapEmail { get; set; }

    [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az {2} karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string? HesapSifre { get; set; }

    /// <summary>Düzenlemede hekimin mevcut hesabı varsa e-postası (yalnızca gösterim).</summary>
    public string? MevcutHesapEmail { get; set; }

    // Form seçenekleri (yalnızca görünüm için doldurulur)
    public SelectList? Klinikler { get; set; }
    public List<Uzmanlik> TumUzmanliklar { get; set; } = new();
    public List<Hizmet> TumHizmetler { get; set; } = new();
}
