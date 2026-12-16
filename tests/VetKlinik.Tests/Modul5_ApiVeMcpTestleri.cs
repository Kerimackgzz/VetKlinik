using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using VetKlinik.Tests.Altyapi;
using VetKlinik.Web.Api;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Tests;

/// <summary>
/// Modül 5: REST API (DTO, LINQ filtreleme, HTTP durum kodları) ve MCP sunucusu
/// (yetkilendirme, kullanıcıya özel veri, servis katmanının ortak kullanımı).
/// </summary>
public class Modul5_ApiVeMcpTestleri : IClassFixture<TestUygulamasi>
{
    private readonly TestUygulamasi _app;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Modul5_ApiVeMcpTestleri(TestUygulamasi app) => _app = app;

    // ------------------------------------------------------------ yardımcılar

    private async Task<T> DbAsync<T>(Func<ApplicationDbContext, Task<T>> islem)
    {
        using var scope = _app.Services.CreateScope();
        return await islem(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>Kullanıcı için API anahtarı üretir (Hesap/ApiAnahtari sayfasının yaptığı işlem).</summary>
    private async Task<string> AnahtarAsync(string email)
    {
        using var scope = _app.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return await ApiAnahtari.OlusturAsync(um, (await um.FindByEmailAsync(email))!);
    }

    private HttpClient BearerIstemci(string anahtar)
    {
        var istemci = _app.Istemci();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", anahtar);
        return istemci;
    }

    private async Task<(string Email, int HayvanId)> YeniUyeAsync(string hayvanAdi)
    {
        var email = $"api{Guid.NewGuid():N}@ornek.com";
        using var scope = _app.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = new ApplicationUser { UserName = email, Email = email, AdSoyad = "API Üyesi" };
        await um.CreateAsync(user, "abc");
        await um.AddToRoleAsync(user, Roller.Uye);
        var h = new EvcilHayvan { SahipId = user.Id, Ad = hayvanAdi, Tur = "Köpek", Irk = "Golden", DogumTarihi = new DateOnly(2020, 5, 5), Kilo = 30 };
        db.EvcilHayvanlar.Add(h);
        await db.SaveChangesAsync();
        return (email, h.Id);
    }

    private static DateOnly SonrakiPazartesi(int hafta) =>
        DateOnly.FromDateTime(DateTime.Today.AddDays(7 + ((int)DayOfWeek.Monday - (int)DateTime.Today.DayOfWeek + 7) % 7 + 7 * hafta));

    private Task<int> HizmetIdAsync(string ad) => DbAsync(db => db.Hizmetler.Where(h => h.Ad == ad).Select(h => h.Id).FirstAsync());
    private Task<int> HekimIdAsync(string ad) => DbAsync(db => db.Veterinerler.Where(v => v.AdSoyad == ad).Select(v => v.Id).FirstAsync());

    /// <summary>Test sunucusuna bağlanan gerçek MCP istemcisi (SDK'nın HTTP istemcisiyle).</summary>
    private async Task<McpClient> McpIstemcisiAsync(string anahtar)
    {
        var http = BearerIstemci(anahtar);
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(http.BaseAddress!, "/mcp"),
            Name = "VetKlinik Test"
        }, http, ownsHttpClient: true);
        return await McpClient.CreateAsync(transport);
    }

    private static JsonElement Icerik(CallToolResult sonuc) =>
        JsonDocument.Parse(((TextContentBlock)sonuc.Content.First()).Text).RootElement;

    // ------------------------------------------------------------ REST API: katalog (LINQ + DTO)

    [Fact]
    public async Task Veterinerler_DtoDonerVeLinqIleFiltrelenir()
    {
        var istemci = _app.Istemci();

        var hepsi = await istemci.GetFromJsonAsync<List<VeterinerDto>>("/api/veterinerler", Json);
        Assert.True(hepsi!.Count >= 2);
        var ayse = hepsi.Single(v => v.AdSoyad == "Ayşe Yılmaz");
        Assert.Contains("Cerrahi", ayse.Uzmanliklar);
        Assert.Contains("Kısırlaştırma", ayse.Hizmetler);

        var cerrahi = await istemci.GetFromJsonAsync<List<VeterinerDto>>("/api/veterinerler?uzmanlik=cerrahi", Json);
        Assert.Equal("Ayşe Yılmaz", Assert.Single(cerrahi!).AdSoyad);

        var disci = await istemci.GetFromJsonAsync<List<VeterinerDto>>($"/api/veterinerler?hizmetId={await HizmetIdAsync("Diş Temizliği")}", Json);
        Assert.Equal("Mehmet Demir", Assert.Single(disci!).AdSoyad);

        // Entity alanları dışarı sızmaz
        var ham = await istemci.GetStringAsync("/api/veterinerler");
        Assert.DoesNotContain("kullaniciId", ham, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("musaitlikler", ham, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UygunHekimler_TarihVeHizmeteGore_400ve404Kodlari()
    {
        var istemci = _app.Istemci();
        var muayene = await HizmetIdAsync("Genel Muayene");
        var sali = SonrakiPazartesi(0).AddDays(1);

        var cevap = await istemci.GetAsync($"/api/veterinerler/uygun?hizmetId={muayene}&tarih={sali:yyyy-MM-dd}");
        Assert.Equal(HttpStatusCode.OK, cevap.StatusCode);
        var liste = await cevap.Content.ReadFromJsonAsync<List<UygunHekimDto>>(Json);
        Assert.Equal(2, liste!.Count);   // Salı: Ayşe ve Mehmet
        Assert.Contains("10:00", liste.Single(h => h.AdSoyad == "Mehmet Demir").Saatler);

        Assert.Equal(HttpStatusCode.BadRequest, (await istemci.GetAsync("/api/veterinerler/uygun?hizmetId=1&tarih=21.12.2026")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await istemci.GetAsync("/api/veterinerler/uygun")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await istemci.GetAsync($"/api/veterinerler/uygun?hizmetId=99999&tarih={sali:yyyy-MM-dd}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await istemci.GetAsync("/api/veterinerler/99999")).StatusCode);
    }

    // ------------------------------------------------------------ REST API: yetkilendirme

    [Fact]
    public async Task KorunanUclar_KimlikYoksa401_YetkiYoksa403Doner()
    {
        var anonim = _app.Istemci();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.GetAsync("/api/evcilhayvanlar")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.GetAsync("/api/randevular")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonim.GetAsync("/api/raporlar/hizmetler")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await BearerIstemci("vk_gecersiz").GetAsync("/api/evcilhayvanlar")).StatusCode);

        var uye = BearerIstemci(await AnahtarAsync(TestUygulamasi.UyeEmail));
        Assert.Equal(HttpStatusCode.Forbidden, (await uye.GetAsync("/api/raporlar/hizmetler")).StatusCode);
    }

    [Fact]
    public async Task EvcilHayvanlarVeAsiTakvimi_YalnizcaSahibineDoner()
    {
        var uye = BearerIstemci(await AnahtarAsync(TestUygulamasi.UyeEmail));
        var hayvanlar = await uye.GetFromJsonAsync<List<EvcilHayvanDto>>("/api/evcilhayvanlar", Json);
        Assert.Equal(new[] { "Karabaş", "Pamuk" }, hayvanlar!.Select(h => h.Ad).OrderBy(x => x).ToArray());

        var pamuk = hayvanlar!.Single(h => h.Ad == "Pamuk");
        var takvim = await uye.GetFromJsonAsync<AsiTakvimiDto>($"/api/evcilhayvanlar/{pamuk.Id}/asilar", Json);
        Assert.Equal(3, takvim!.Gecmis.Count);
        Assert.Equal("İç Parazit", takvim.YaklasanDozlar.First().AsiAdi);

        var kediler = await uye.GetFromJsonAsync<List<EvcilHayvanDto>>("/api/evcilhayvanlar?tur=kedi", Json);
        Assert.Equal("Pamuk", Assert.Single(kediler!).Ad);

        // Başka üye Pamuk'u göremez → 404
        var (digerEmail, _) = await YeniUyeAsync("Rex");
        var diger = BearerIstemci(await AnahtarAsync(digerEmail));
        Assert.Equal(HttpStatusCode.NotFound, (await diger.GetAsync($"/api/evcilhayvanlar/{pamuk.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await diger.GetAsync($"/api/evcilhayvanlar/{pamuk.Id}/asilar")).StatusCode);
        Assert.DoesNotContain("Pamuk", await diger.GetStringAsync("/api/evcilhayvanlar"));
    }

    [Fact]
    public async Task RandevuOlustur_201VeLocation_CakismadaVeHataliGirdide400()
    {
        var (email, hayvanId) = await YeniUyeAsync("Apiköpek");
        var uye = BearerIstemci(await AnahtarAsync(email));
        var govde = new
        {
            evcilHayvanId = hayvanId,
            hizmetId = await HizmetIdAsync("Genel Muayene"),
            veterinerId = await HekimIdAsync("Ayşe Yılmaz"),
            baslangic = SonrakiPazartesi(1).ToDateTime(new TimeOnly(10, 0)),
            sahipNotu = "API ile"
        };

        var cevap = await uye.PostAsJsonAsync("/api/randevular", govde);
        Assert.Equal(HttpStatusCode.Created, cevap.StatusCode);
        var dto = await cevap.Content.ReadFromJsonAsync<RandevuDto>(Json);
        Assert.Equal("Bekliyor", dto!.Durum);
        Assert.Equal(500m, dto.Ucret);
        Assert.EndsWith($"/api/randevular/{dto.Id}", cevap.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await uye.GetAsync(cevap.Headers.Location)).StatusCode);

        // Aynı saat → 400 ve çakışma nedeni
        var cakisma = await uye.PostAsJsonAsync("/api/randevular", govde with { baslangic = govde.baslangic.AddMinutes(15) });
        Assert.Equal(HttpStatusCode.BadRequest, cakisma.StatusCode);
        Assert.Contains("başka bir randevuda", await cakisma.Content.ReadAsStringAsync());

        // Eksik alan → 400 (DataAnnotations)
        var eksik = await uye.PostAsJsonAsync("/api/randevular", new { evcilHayvanId = hayvanId });
        Assert.Equal(HttpStatusCode.BadRequest, eksik.StatusCode);
        Assert.Contains("hizmetId zorunludur.", await eksik.Content.ReadAsStringAsync());

        // İptal → 200, ikinci iptal → 400
        Assert.Equal(HttpStatusCode.OK, (await uye.PostAsync($"/api/randevular/{dto.Id}/iptal", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await uye.PostAsync($"/api/randevular/{dto.Id}/iptal", null)).StatusCode);
    }

    [Fact]
    public async Task RandevuApi_BaskasininRandevusuIcin404_CerezleYazmaKabulEdilmez()
    {
        var (email, hayvanId) = await YeniUyeAsync("Çerezli");
        var anahtar = await AnahtarAsync(email);
        var olustur = await BearerIstemci(anahtar).PostAsJsonAsync("/api/randevular", new
        {
            evcilHayvanId = hayvanId, hizmetId = await HizmetIdAsync("Aşı Uygulaması"),
            veterinerId = await HekimIdAsync("Ayşe Yılmaz"), baslangic = SonrakiPazartesi(2).ToDateTime(new TimeOnly(11, 0))
        });
        var id = (await olustur.Content.ReadFromJsonAsync<RandevuDto>(Json))!.Id;

        var (digerEmail, _) = await YeniUyeAsync("Diğer");
        var diger = BearerIstemci(await AnahtarAsync(digerEmail));
        Assert.Equal(HttpStatusCode.NotFound, (await diger.GetAsync($"/api/randevular/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await diger.PostAsync($"/api/randevular/{id}/iptal", null)).StatusCode);

        // Tarayıcı oturumuyla (çerez) okuma yapılabilir ama yazma yapılamaz
        var cerezli = await _app.GirisYapmisIstemciAsync(email, "abc");
        Assert.Equal(HttpStatusCode.OK, (await cerezli.GetAsync($"/api/randevular/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cerezli.PostAsync($"/api/randevular/{id}/iptal", null)).StatusCode);
    }

    [Fact]
    public async Task HizmetRaporu_RandevuSayisiVeCiroyuHizmeteGoreVerir()
    {
        var admin = BearerIstemci(await AnahtarAsync(TestUygulamasi.AdminEmail));
        var bas = DateOnly.FromDateTime(DateTime.Today.AddDays(-30));
        var bit = DateOnly.FromDateTime(DateTime.Today);

        var rapor = await admin.GetFromJsonAsync<RaporDto>($"/api/raporlar/hizmetler?baslangic={bas:yyyy-MM-dd}&bitis={bit:yyyy-MM-dd}", Json);

        // Demo verisi: 14 gün önce tamamlanmış 1 genel muayene (500 ₺)
        var muayene = rapor!.Hizmetler.Single(h => h.HizmetAdi == "Genel Muayene");
        Assert.True(muayene.Tamamlanan >= 1);
        Assert.True(muayene.Ciro >= 500m);
        Assert.Equal(rapor.Hizmetler.Sum(h => h.Ciro), rapor.ToplamCiro);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.GetAsync($"/api/raporlar/hizmetler?baslangic={bit:yyyy-MM-dd}&bitis={bas:yyyy-MM-dd}")).StatusCode);
    }

    // ------------------------------------------------------------ API anahtarı yönetimi

    [Fact]
    public async Task ApiAnahtari_SayfadanOlusturulur_OzetiSaklanir_YenisiEskisiniGecersizKilar()
    {
        var (email, _) = await YeniUyeAsync("Anahtarlı");
        var istemci = await _app.GirisYapmisIstemciAsync(email, "abc");

        await istemci.FormGonderAsync("/Hesap/ApiAnahtariOlustur", new Dictionary<string, string>(), "/Hesap/ApiAnahtari");
        var sayfa = await istemci.GetStringAsync("/Hesap/ApiAnahtari");
        var anahtar1 = Regex.Match(sayfa, "value=\"(vk_[0-9a-f]+)\"").Groups[1].Value;
        Assert.StartsWith("vk_", anahtar1);

        // Veritabanında anahtarın kendisi değil SHA-256 özeti durur
        var saklanan = await DbAsync(db => db.UserTokens.Where(t => t.Name == ApiAnahtari.TokenAdi && t.Value == ApiAnahtari.Ozet(anahtar1)).CountAsync());
        Assert.Equal(1, saklanan);
        Assert.False(await DbAsync(db => db.UserTokens.AnyAsync(t => t.Value == anahtar1)));

        // Anahtar sayfayı yenileyince tekrar gösterilmez
        Assert.DoesNotContain(anahtar1, await istemci.GetStringAsync("/Hesap/ApiAnahtari"));

        Assert.Equal(HttpStatusCode.OK, (await BearerIstemci(anahtar1).GetAsync("/api/evcilhayvanlar")).StatusCode);
        await istemci.FormGonderAsync("/Hesap/ApiAnahtariOlustur", new Dictionary<string, string>(), "/Hesap/ApiAnahtari");
        Assert.Equal(HttpStatusCode.Unauthorized, (await BearerIstemci(anahtar1).GetAsync("/api/evcilhayvanlar")).StatusCode);
    }

    // ------------------------------------------------------------ MCP sunucusu

    [Fact]
    public async Task Mcp_AnahtarsizIstek401Alir()
    {
        var cevap = await _app.Istemci().PostAsync("/mcp", new StringContent(
            """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, cevap.StatusCode);

        // Tarayıcı oturumu (çerez) MCP için yeterli değildir
        var cerezli = await _app.GirisYapmisIstemciAsync(TestUygulamasi.UyeEmail);
        var cerezCevap = await cerezli.PostAsync("/mcp", new StringContent(
            """{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.Unauthorized, cerezCevap.StatusCode);
    }

    [Fact]
    public async Task Mcp_BesAraciListeler_BiriVeriYazar()
    {
        await using var mcp = await McpIstemcisiAsync(await AnahtarAsync(TestUygulamasi.UyeEmail));

        var araclar = await mcp.ListToolsAsync();

        Assert.Equal(new[] { "asi_takvimi", "hayvanlarim", "hizmetleri_listele", "randevu_olustur", "uygun_saatler" },
            araclar.Select(a => a.Name).OrderBy(x => x).ToArray());
        Assert.True(araclar.Single(a => a.Name == "asi_takvimi").ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.NotEqual(true, araclar.Single(a => a.Name == "randevu_olustur").ProtocolTool.Annotations?.ReadOnlyHint);
    }

    [Fact]
    public async Task Mcp_AsiTakvimi_PamukIcinSonrakiAsiyiVerir_BaskaKullaniciyaVermez()
    {
        await using var sahibi = await McpIstemcisiAsync(await AnahtarAsync(TestUygulamasi.UyeEmail));

        // "Pamuk'un bir sonraki aşısı ne zaman?"
        var sonuc = Icerik(await sahibi.CallToolAsync("asi_takvimi", new Dictionary<string, object?> { ["hayvanAdi"] = "pamuk" }));
        Assert.Equal("Pamuk", sonuc.GetProperty("hayvanAdi").GetString());

        // Türkçe karakterler kaçış kodsuz gelir (asistan ve MCP Inspector ekranında okunur)
        var hamMetin = ((TextContentBlock)(await sahibi.CallToolAsync("asi_takvimi", new Dictionary<string, object?> { ["hayvanAdi"] = "Pamuk" })).Content.First()).Text;
        Assert.Contains("İç Parazit", hamMetin);
        var sonraki = sonuc.GetProperty("yaklasanDozlar")[0];
        Assert.Equal("İç Parazit", sonraki.GetProperty("asiAdi").GetString());
        Assert.Equal(DateTime.Today.AddDays(10).ToString("yyyy-MM-dd"), sonraki.GetProperty("sonrakiDozTarihi").GetString());

        // Başka bir üye aynı soruyu sorarsa Pamuk bulunamaz
        var (digerEmail, _) = await YeniUyeAsync("Max");
        await using var diger = await McpIstemcisiAsync(await AnahtarAsync(digerEmail));
        var digerSonuc = Icerik(await diger.CallToolAsync("asi_takvimi", new Dictionary<string, object?> { ["hayvanAdi"] = "Pamuk" }));
        Assert.Contains("bulunamadı", digerSonuc.GetProperty("hata").GetString());
    }

    [Fact]
    public async Task Mcp_UygunSaatlerVeRandevuOlustur_ServisKurallariniKullanir()
    {
        var (email, hayvanId) = await YeniUyeAsync("Mcpköpek");
        await using var mcp = await McpIstemcisiAsync(await AnahtarAsync(email));
        var muayene = await HizmetIdAsync("Genel Muayene");
        var ayse = await HekimIdAsync("Ayşe Yılmaz");
        var gun = SonrakiPazartesi(3).ToString("yyyy-MM-dd");

        var uygun = Icerik(await mcp.CallToolAsync("uygun_saatler", new Dictionary<string, object?> { ["hizmetId"] = muayene, ["tarih"] = gun }));
        Assert.Equal("Pazartesi", uygun.GetProperty("gun").GetString());
        Assert.Equal(ayse, uygun.GetProperty("hekimler")[0].GetProperty("veterinerId").GetInt32());

        // Veri yazan araç: "Bekliyor" durumunda randevu oluşturur
        var arguman = new Dictionary<string, object?>
        {
            ["hayvanAdi"] = "Mcpköpek", ["hizmetId"] = muayene, ["veterinerId"] = ayse, ["tarih"] = gun, ["saat"] = "14:00", ["not"] = "Asistan üzerinden"
        };
        var sonuc = Icerik(await mcp.CallToolAsync("randevu_olustur", arguman));
        Assert.True(sonuc.GetProperty("basarili").GetBoolean());
        var id = sonuc.GetProperty("randevu").GetProperty("id").GetInt32();
        var kayit = await DbAsync(db => db.Randevular.SingleAsync(r => r.Id == id));
        Assert.Equal(RandevuDurumu.Bekliyor, kayit.Durum);
        Assert.Equal(hayvanId, kayit.EvcilHayvanId);

        // Aynı saat tekrar istenirse çakışma nedenini açıklar
        var cakisma = Icerik(await mcp.CallToolAsync("randevu_olustur", arguman));
        Assert.False(cakisma.GetProperty("basarili").GetBoolean());
        Assert.Contains("14:00–14:30 arasında başka bir randevuda", cakisma.GetProperty("nedenler")[0].GetString());

        // Ayşe pazar çalışmaz / klinik kapalı → neden açıklanır
        arguman["tarih"] = SonrakiPazartesi(3).AddDays(-1).ToString("yyyy-MM-dd");
        var pazar = Icerik(await mcp.CallToolAsync("randevu_olustur", arguman));
        Assert.Contains(pazar.GetProperty("nedenler").EnumerateArray(), n => n.GetString()!.Contains("kapalıdır"));
    }
}
