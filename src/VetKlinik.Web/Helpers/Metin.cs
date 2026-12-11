using System.Globalization;

namespace VetKlinik.Web.Helpers;

public static class Metin
{
    private static readonly CultureInfo Tr = new("tr-TR");

    /// <summary>
    /// İsim karşılaştırması için metni sadeleştirir: boşlukları kırpar, Türkçe kurala göre küçültür ve
    /// "ı"yı "i" yapar. Böylece "MIA" = "Mia", "IŞIK" = "Işık", "İPEK" = "ipek" kabul edilir.
    /// (SQLite'ın lower() fonksiyonu yalnızca İngilizce harfleri küçülttüğü için karşılaştırma bellekte yapılır.)
    /// </summary>
    public static string Sadelestir(string? metin) =>
        (metin ?? string.Empty).Trim().ToLower(Tr).Replace('ı', 'i');

    public static bool AyniMi(string? a, string? b) => Sadelestir(a) == Sadelestir(b);
}
