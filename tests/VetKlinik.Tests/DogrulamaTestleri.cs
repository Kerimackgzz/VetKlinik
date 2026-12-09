using System.ComponentModel.DataAnnotations;
using System.Globalization;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Tests;

/// <summary>Model doğrulama kurallarının Türkçe kültürde doğru çalıştığını kontrol eder.</summary>
public class DogrulamaTestleri
{
    private static List<ValidationResult> Dogrula(object model)
    {
        var sonuclar = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), sonuclar, validateAllProperties: true);
        return sonuclar;
    }

    [Theory]
    [InlineData(4.2, true)]
    [InlineData(0, false)]
    [InlineData(1500, false)]
    public void EvcilHayvanKilosu_TurkceKulturdeDogrulanir(double kilo, bool gecerliMi)
    {
        var onceki = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
        try
        {
            var hayvan = new EvcilHayvan { SahipId = "x", Ad = "Pamuk", Tur = "Kedi", Irk = "Van", Kilo = (decimal)kilo };

            var hatalar = Dogrula(hayvan);

            Assert.Equal(gecerliMi, !hatalar.Any(h => h.MemberNames.Contains(nameof(EvcilHayvan.Kilo))));
        }
        finally
        {
            CultureInfo.CurrentCulture = onceki;
        }
    }
}
