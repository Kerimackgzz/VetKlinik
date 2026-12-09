using System.ComponentModel.DataAnnotations;
using System.Reflection;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Helpers;

public static class EnumExtensions
{
    /// <summary>Enum değerinin [Display(Name=...)] etiketini döndürür.</summary>
    public static string GorunenAd(this Enum deger) =>
        deger.GetType().GetMember(deger.ToString()).FirstOrDefault()
            ?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? deger.ToString();

    private static readonly string[] Gunler = { "Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi" };

    public static string TurkceAd(this DayOfWeek gun) => Gunler[(int)gun];

    /// <summary>Randevu durumu için Bootstrap rozet rengi.</summary>
    public static string RozetSinifi(this RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Bekliyor => "text-bg-warning",
        RandevuDurumu.Onaylandi => "text-bg-success",
        RandevuDurumu.Reddedildi => "text-bg-danger",
        RandevuDurumu.Tamamlandi => "text-bg-primary",
        _ => "text-bg-secondary"
    };
}
