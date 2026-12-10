using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace VetKlinik.Web.Helpers;

/// <summary>
/// ASP.NET Core, int / decimal / bool / DateOnly gibi boş bırakılamayan alanları kendiliğinden "zorunlu" sayar
/// ve İngilizce "The X field is required." mesajı üretir. Bu sağlayıcı, mesajı belirtilmemiş bütün
/// zorunluluk kurallarına Türkçe mesaj verir (hem istemci hem sunucu doğrulamasında kullanılır).
/// </summary>
public class TurkceZorunluAlanSaglayici : IValidationMetadataProvider
{
    private const string Mesaj = "{0} zorunludur.";

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        if (context.Key.MetadataKind != ModelMetadataKind.Property) return;

        var zorunlu = context.ValidationMetadata.ValidatorMetadata.OfType<RequiredAttribute>().FirstOrDefault();
        if (zorunlu is not null)
        {
            if (zorunlu.ErrorMessage is null && zorunlu.ErrorMessageResourceName is null)
                zorunlu.ErrorMessage = Mesaj;
            return;
        }

        var tip = context.Key.ModelType;
        if (tip.IsValueType && Nullable.GetUnderlyingType(tip) is null)
            context.ValidationMetadata.ValidatorMetadata.Add(new RequiredAttribute { ErrorMessage = Mesaj });
    }
}
