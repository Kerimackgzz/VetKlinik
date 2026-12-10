using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace VetKlinik.Tests.Altyapi;

/// <summary>
/// Uygulamayı bellekte ayağa kaldırır. Her test sınıfı kendi geçici SQLite dosyasını kullanır;
/// migration ve seed işlemleri gerçek uygulamadaki gibi çalışır.
/// </summary>
public class TestUygulamasi : WebApplicationFactory<Program>
{
    public const string AdminEmail = "b241200020@sakarya.edu.tr";
    public const string Sifre = "sau";
    public const string UyeEmail = "uye@vetklinik.com";
    public const string VeterinerEmail = "ayse.yilmaz@vetklinik.com";

    private readonly string _dbYolu = Path.Combine(Path.GetTempPath(), $"vetklinik-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbYolu};Pooling=False",
                ["Seed:AdminEmail"] = AdminEmail,
                ["Seed:AdminSifre"] = Sifre,
                ["Seed:DemoSifre"] = Sifre,
                ["Seed:DemoVeri"] = "true"
            });
        });
    }

    /// <summary>Yönlendirmeleri takip etmeyen, çerezleri saklayan istemci.</summary>
    public HttpClient Istemci() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    public async Task<HttpClient> GirisYapmisIstemciAsync(string email, string sifre = Sifre)
    {
        var istemci = Istemci();
        var cevap = await istemci.FormGonderAsync("/Hesap/Giris", new() { ["Email"] = email, ["Sifre"] = sifre });
        if (cevap.StatusCode != HttpStatusCode.Redirect)
            throw new InvalidOperationException($"{email} giriş yapamadı: {cevap.StatusCode}");
        return istemci;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        foreach (var dosya in new[] { _dbYolu, _dbYolu + "-shm", _dbYolu + "-wal" })
            try { File.Delete(dosya); } catch (IOException) { }
    }
}

public static partial class HttpIstemciUzantilari
{
    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();

    /// <summary>Formun bulunduğu sayfayı açar, anti-forgery token'ı alır ve formu gönderir.</summary>
    public static Task<HttpResponseMessage> FormGonderAsync(
        this HttpClient istemci, string url, Dictionary<string, string> alanlar, string? formSayfasi = null) =>
        istemci.FormListesiGonderAsync(url, alanlar.ToList(), formSayfasi);

    /// <summary>Aynı isimde birden çok değer (ör. checkbox listesi) gönderebilen sürüm.</summary>
    public static async Task<HttpResponseMessage> FormListesiGonderAsync(
        this HttpClient istemci, string url, List<KeyValuePair<string, string>> alanlar, string? formSayfasi = null)
    {
        var sayfa = await istemci.GetStringAsync(formSayfasi ?? url);
        var eslesme = TokenRegex().Match(sayfa);
        if (!eslesme.Success) throw new InvalidOperationException($"{formSayfasi ?? url} sayfasında form token'ı bulunamadı.");
        alanlar.Add(new("__RequestVerificationToken", WebUtility.HtmlDecode(eslesme.Groups[1].Value)));
        return await istemci.PostAsync(url, new FormUrlEncodedContent(alanlar));
    }
}
