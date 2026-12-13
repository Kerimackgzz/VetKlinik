using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Api;

/// <summary>
/// Kişisel API anahtarı: REST API ve MCP istemcileri (Claude Desktop, MCP Inspector...) için
/// "Authorization: Bearer vk_..." başlığıyla kimlik doğrulama.
/// Anahtarın kendisi saklanmaz; yalnızca SHA-256 özeti Identity'nin AspNetUserTokens tablosunda tutulur.
/// </summary>
public static class ApiAnahtari
{
    public const string Sema = "ApiAnahtari";
    public const string Saglayici = "VetKlinik";
    public const string TokenAdi = "ApiAnahtari";

    /// <summary>Okuma uçları: tarayıcı oturumu (çerez) veya API anahtarı.</summary>
    public const string OkumaPolitikasi = "ApiOkuma";

    /// <summary>Yazma uçları ve MCP: yalnızca API anahtarı (çerezle gelen CSRF saldırılarına kapalı).</summary>
    public const string AnahtarPolitikasi = "ApiAnahtarZorunlu";

    public static string Ozet(string anahtar) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(anahtar)));

    /// <summary>Yeni anahtar üretir, özetini kaydeder ve anahtarı (yalnızca bir kez gösterilmek üzere) döndürür.</summary>
    public static async Task<string> OlusturAsync(UserManager<ApplicationUser> userManager, ApplicationUser user)
    {
        var anahtar = "vk_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        await userManager.SetAuthenticationTokenAsync(user, Saglayici, TokenAdi, Ozet(anahtar));
        return anahtar;
    }

    public static Task IptalEtAsync(UserManager<ApplicationUser> userManager, ApplicationUser user) =>
        userManager.RemoveAuthenticationTokenAsync(user, Saglayici, TokenAdi);

    public static async Task<bool> VarMiAsync(UserManager<ApplicationUser> userManager, ApplicationUser user) =>
        await userManager.GetAuthenticationTokenAsync(user, Saglayici, TokenAdi) is not null;
}

/// <summary>Bearer anahtarını doğrulayıp kullanıcıyı rolleriyle birlikte oturum açmış sayan kimlik doğrulama işleyicisi.</summary>
public class ApiAnahtariHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly ApplicationDbContext _db;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public ApiAnahtariHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
        ApplicationDbContext db, SignInManager<ApplicationUser> signInManager) : base(options, logger, encoder)
    {
        _db = db;
        _signInManager = signInManager;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var baslik = Request.Headers.Authorization.ToString();
        if (!baslik.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();

        var anahtar = baslik["Bearer ".Length..].Trim();
        if (!anahtar.StartsWith("vk_")) return AuthenticateResult.Fail("Geçersiz API anahtarı.");

        var ozet = ApiAnahtari.Ozet(anahtar);
        var kullaniciId = await _db.UserTokens
            .Where(t => t.LoginProvider == ApiAnahtari.Saglayici && t.Name == ApiAnahtari.TokenAdi && t.Value == ozet)
            .Select(t => t.UserId).FirstOrDefaultAsync();
        if (kullaniciId is null) return AuthenticateResult.Fail("Geçersiz API anahtarı.");

        var user = await _signInManager.UserManager.FindByIdAsync(kullaniciId);
        if (user is null) return AuthenticateResult.Fail("Kullanıcı bulunamadı.");

        // Rolleri içeren kimlik (Identity'nin normal giriş sırasında ürettiğiyle aynı)
        var principal = await _signInManager.CreateUserPrincipalAsync(user);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }
}
