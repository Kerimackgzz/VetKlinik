using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace VetKlinik.Web.Helpers;

/// <summary>
/// decimal alanlar için hem Türkçe ("4,5" / "1.250,75") hem nokta ondalıklı ("4.5") girişi doğru okur.
/// Varsayılan tr-TR bağlayıcı "4.5" değerini binlik ayırıcı sanıp 45 okur; bu bağlayıcı yalnızca
/// noktadan sonra tam 3 rakam varsa ("1.250") noktayı binlik ayırıcı kabul eder.
/// </summary>
public class OndalikModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext ctx)
    {
        var deger = ctx.ValueProvider.GetValue(ctx.ModelName);
        if (deger == ValueProviderResult.None) return Task.CompletedTask;
        ctx.ModelState.SetModelValue(ctx.ModelName, deger);

        var metin = deger.FirstValue?.Trim();
        if (string.IsNullOrEmpty(metin)) return Task.CompletedTask;   // boşsa [Required] kuralı devreye girer

        if (!metin.Contains(',') && metin.Count(c => c == '.') == 1 && metin.Length - metin.IndexOf('.') - 1 != 3)
            metin = metin.Replace('.', ',');   // "4.5" -> "4,5"

        if (decimal.TryParse(metin, NumberStyles.Number, new CultureInfo("tr-TR"), out var sonuc))
            ctx.Result = ModelBindingResult.Success(sonuc);
        else
            ctx.ModelState.TryAddModelError(ctx.ModelName,
                ctx.ModelMetadata.ModelBindingMessageProvider.AttemptedValueIsInvalidAccessor(deger.FirstValue!, ctx.ModelMetadata.GetDisplayName()));
        return Task.CompletedTask;
    }
}

public class OndalikModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.UnderlyingOrModelType == typeof(decimal) ? new OndalikModelBinder() : null;
}
