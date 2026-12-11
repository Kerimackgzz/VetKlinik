using System.Security.Claims;
using VetKlinik.Web.Data;

namespace VetKlinik.Web.Services;

/// <summary>
/// Servis katmanına "işlemi kim yapıyor" bilgisini taşır. MVC, REST API ve MCP aynı nesneyi kullanır;
/// böylece "üye yalnızca kendi verisini görür" kuralı tek yerde uygulanır.
/// </summary>
public record KullaniciBaglami(string Id, bool Admin, bool Veteriner)
{
    public static KullaniciBaglami Olustur(ClaimsPrincipal user) => new(
        user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new InvalidOperationException("Kullanıcı girişi yok."),
        user.IsInRole(Roller.Admin),
        user.IsInRole(Roller.Veteriner));
}

public static class KullaniciBaglamiUzantilari
{
    public static KullaniciBaglami Baglam(this ClaimsPrincipal user) => KullaniciBaglami.Olustur(user);
}
