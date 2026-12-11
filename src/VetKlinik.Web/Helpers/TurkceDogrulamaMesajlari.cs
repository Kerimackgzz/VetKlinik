using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace VetKlinik.Web.Helpers;

/// <summary>
/// Mesajı belirtilmemiş doğrulama kurallarına Türkçe mesaj verir (hem istemci hem sunucu tarafında).
/// Ayrıca int / decimal / DateOnly gibi boş bırakılamayan alanlar için ASP.NET Core'un kendiliğinden eklediği
/// İngilizce "The X field is required." kuralı yerine Türkçe "zorunludur" kuralı ekler.
/// </summary>
public class TurkceDogrulamaMesajlari : IValidationMetadataProvider
{
    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        if (context.Key.MetadataKind != ModelMetadataKind.Property) return;

        var kurallar = context.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>().ToList();
        foreach (var kural in kurallar.Where(k => k.ErrorMessage is null && k.ErrorMessageResourceName is null))
        {
            kural.ErrorMessage = kural switch
            {
                RequiredAttribute => "{0} zorunludur.",
                StringLengthAttribute s when s.MinimumLength > 0 => "{0} {2}-{1} karakter olmalıdır.",
                StringLengthAttribute => "{0} en fazla {1} karakter olabilir.",
                RangeAttribute => "{0} {1}-{2} arasında olmalıdır.",
                EmailAddressAttribute => "Geçerli bir e-posta adresi giriniz.",
                PhoneAttribute => "Geçerli bir telefon numarası giriniz.",
                CompareAttribute => "{0} alanı {1} ile eşleşmiyor.",
                _ => kural.ErrorMessage
            };
        }

        var tip = context.Key.ModelType;
        if (!kurallar.OfType<RequiredAttribute>().Any() && tip.IsValueType && Nullable.GetUnderlyingType(tip) is null)
            context.ValidationMetadata.ValidatorMetadata.Add(new RequiredAttribute { ErrorMessage = "{0} zorunludur." });
    }
}
