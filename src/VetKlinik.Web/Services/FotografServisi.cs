namespace VetKlinik.Web.Services;

/// <summary>
/// Evcil hayvan fotoğraflarını wwwroot/uploads/hayvanlar klasörüne kaydeder.
/// Güvenlik: yalnızca JPG/PNG/WEBP, en fazla 2 MB; dosya içeriğinin ilk baytları (imza) da kontrol edilir
/// ve dosya adı rastgele üretilir (kullanıcının verdiği ad kullanılmaz).
/// </summary>
public class FotografServisi
{
    public const long EnBuyukBoyut = 2 * 1024 * 1024;
    private const string Klasor = "uploads/hayvanlar";

    private static readonly Dictionary<string, byte[][]> Imzalar = new()
    {
        [".jpg"] = new[] { new byte[] { 0xFF, 0xD8, 0xFF } },
        [".jpeg"] = new[] { new byte[] { 0xFF, 0xD8, 0xFF } },
        [".png"] = new[] { new byte[] { 0x89, 0x50, 0x4E, 0x47 } },
        [".webp"] = new[] { new byte[] { 0x52, 0x49, 0x46, 0x46 } }   // "RIFF"
    };

    private readonly IWebHostEnvironment _env;

    public FotografServisi(IWebHostEnvironment env) => _env = env;

    /// <summary>Dosyayı doğrular; sorun varsa Türkçe hata mesajı, yoksa null döner.</summary>
    public static string? Dogrula(IFormFile dosya)
    {
        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        if (!Imzalar.ContainsKey(uzanti))
            return "Yalnızca JPG, PNG veya WEBP fotoğraf yüklenebilir.";
        if (dosya.Length == 0)
            return "Fotoğraf dosyası boş.";
        if (dosya.Length > EnBuyukBoyut)
            return "Fotoğraf en fazla 2 MB olabilir.";

        using var akis = dosya.OpenReadStream();
        var bas = new byte[12];
        var okunan = akis.Read(bas, 0, bas.Length);
        if (!Imzalar[uzanti].Any(imza => okunan >= imza.Length && bas.Take(imza.Length).SequenceEqual(imza)))
            return "Dosya geçerli bir resim değil.";
        // WEBP: "RIFF" + 4 bayt boyut + "WEBP"
        if (uzanti == ".webp" && (okunan < 12 || !bas.Skip(8).Take(4).SequenceEqual("WEBP"u8.ToArray())))
            return "Dosya geçerli bir resim değil.";
        return null;
    }

    /// <summary>Fotoğrafı kaydeder ve tarayıcıdan erişilecek yolu ("/uploads/hayvanlar/xxx.jpg") döndürür.</summary>
    public async Task<string> KaydetAsync(IFormFile dosya)
    {
        var klasor = Path.Combine(_env.WebRootPath, Klasor);
        Directory.CreateDirectory(klasor);
        var ad = $"{Guid.NewGuid():N}{Path.GetExtension(dosya.FileName).ToLowerInvariant()}";
        await using (var hedef = File.Create(Path.Combine(klasor, ad)))
            await dosya.CopyToAsync(hedef);
        return $"/{Klasor}/{ad}";
    }

    public void Sil(string? yol)
    {
        if (string.IsNullOrEmpty(yol) || !yol.StartsWith($"/{Klasor}/")) return;
        var tamYol = Path.Combine(_env.WebRootPath, yol.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(tamYol)) File.Delete(tamYol);
    }
}
