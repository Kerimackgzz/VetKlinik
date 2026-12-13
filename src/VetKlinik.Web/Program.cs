using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.Extensions.WebEncoders;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Api;
using VetKlinik.Web.Data;
using VetKlinik.Web.Helpers;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Mcp;
using VetKlinik.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Veritabanı (EF Core Code First + SQLite) ----------
// Bağlantı dizesi servis çözümlenirken okunur; böylece testler kendi veritabanı dosyasını verebilir.
builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
    options.UseSqlite(sp.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")
                      ?? "Data Source=vetklinik.db"));

// ---------- Kimlik (ASP.NET Core Identity + roller) ----------
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        // Ödevde admin şifresi "sau" olarak istendiği için şifre kuralları gevşetildi.
        options.Password.RequiredLength = 3;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<TurkceIdentityHataAciklayici>();

// ---------- API anahtarı (Bearer) ile kimlik doğrulama ve API yetki politikaları ----------
builder.Services.AddAuthentication()
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ApiAnahtariHandler>(ApiAnahtari.Sema, null);
builder.Services.AddAuthorization(o =>
{
    // Okuma: tarayıcı oturumu (çerez) veya API anahtarı
    o.AddPolicy(ApiAnahtari.OkumaPolitikasi, p => p
        .AddAuthenticationSchemes(IdentityConstants.ApplicationScheme, ApiAnahtari.Sema)
        .RequireAuthenticatedUser());
    // Yazma ve MCP: yalnızca API anahtarı
    o.AddPolicy(ApiAnahtari.AnahtarPolitikasi, p => p
        .AddAuthenticationSchemes(ApiAnahtari.Sema)
        .RequireAuthenticatedUser());
});

// ---------- MCP sunucusu (Streamable HTTP, /mcp) ----------
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer(o =>
    {
        o.ServerInfo = new() { Name = "VetKlinik", Version = "1.0.0" };
        o.ServerInstructions = "Veteriner kliniği asistanı: hizmetleri listeler, uygun saatleri bulur, aşı takvimini gösterir ve randevu talebi oluşturur. Tarihler yyyy-MM-dd, saatler HH:mm biçimindedir.";
    })
    .WithHttpTransport(o => o.Stateless = true)   // her istek bağımsız; kullanıcı her istekte API anahtarıyla doğrulanır
    // Araç cevaplarında Türkçe karakterler (ş, ğ, İ...) kaçış kodu olmadan, okunur şekilde gönderilir
    .WithTools<VetKlinikAraclari>(new System.Text.Json.JsonSerializerOptions(ModelContextProtocol.McpJsonUtilities.DefaultOptions)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    });

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Hesap/Giris";
    options.LogoutPath = "/Hesap/Cikis";
    options.AccessDeniedPath = "/Hesap/ErisimEngellendi";
    options.SlidingExpiration = true;

    // API ve MCP uçları yönlendirme yerine 401/403 durum kodu döndürmelidir.
    options.Events.OnRedirectToLogin = ctx =>
    {
        if (ApiIstegiMi(ctx.Request)) ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ApiIstegiMi(ctx.Request)) ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        else ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// ---------- Servis katmanı (MVC, REST API ve MCP aynı servisleri kullanır) ----------
builder.Services.AddScoped<EvcilHayvanServisi>();
builder.Services.AddScoped<FotografServisi>();
builder.Services.AddScoped<RandevuServisi>();
builder.Services.AddSingleton(TimeProvider.System);   // şimdiki zaman (testlerde değiştirilebilir)

// Tüm POST formlarında anti-forgery (CSRF) token kontrolü otomatik yapılır.
builder.Services.AddControllersWithViews(o =>
{
    o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    // Mesajı yazılmamış doğrulama kuralları için Türkçe mesajlar.
    o.ModelMetadataDetailsProviders.Add(new TurkceDogrulamaMesajlari());

    // decimal alanlar: "4,5" ve "4.5" ikisi de 4,5 olarak okunur.
    o.ModelBinderProviders.Insert(0, new OndalikModelBinderProvider());

    // Model bağlama (ör. sayı alanına harf girilmesi) hata mesajları Türkçeleştirilir.
    var m = o.ModelBindingMessageProvider;
    m.SetValueMustNotBeNullAccessor(_ => "Bu alan zorunludur.");
    m.SetMissingBindRequiredValueAccessor(alan => $"{alan} zorunludur.");
    m.SetMissingKeyOrValueAccessor(() => "Bu alan zorunludur.");
    m.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"'{deger}' değeri {alan} için geçerli değil.");
    m.SetUnknownValueIsInvalidAccessor(alan => $"{alan} için geçerli bir değer giriniz.");
    m.SetValueIsInvalidAccessor(deger => $"'{deger}' geçerli bir değer değil.");
    m.SetValueMustBeANumberAccessor(alan => $"{alan} alanına sayı giriniz.");
    m.SetNonPropertyAttemptedValueIsInvalidAccessor(deger => $"'{deger}' geçerli bir değer değil.");
    m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Geçerli bir değer giriniz.");
    m.SetNonPropertyValueMustBeANumberAccessor(() => "Sayı giriniz.");
});

// Türkçe karakterlerin (ş, ğ, ı...) HTML çıktısında &#x..; olarak kodlanmasını engeller.
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

var app = builder.Build();

// ---------- Türkçe kültür (tarih, para birimi, ondalık ayırıcı) ----------
var tr = new CultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(tr),
    SupportedCultures = new[] { tr },
    SupportedUICultures = new[] { tr }
});

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
// 404/403 gibi durumlarda Türkçe hata sayfası gösterilir; API ve MCP uçları ham durum kodunu döndürür.
app.UseWhen(ctx => !ApiIstegiMi(ctx.Request), b => b.UseStatusCodePagesWithReExecute("/Home/Durum/{0}"));
// Çalışma anında yüklenen dosyalar (evcil hayvan fotoğrafları) MapStaticAssets ile sunulmaz.
app.UseStaticFiles(new StaticFileOptions
{
    // Tarayıcı dosya türünü tahmin etmeye çalışmasın (resim kılığındaki HTML çalıştırılamaz).
    OnPrepareResponse = ctx => ctx.Context.Response.Headers["X-Content-Type-Options"] = "nosniff"
});
app.UseRouting();

// Önce kimlik doğrulama (kim?), sonra yetkilendirme (ne yapabilir?).
app.UseAuthentication();
app.UseAuthorization();

// Derleme anında bilinen dosyalar (css, js, kütüphaneler)
app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Panel}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

// Migration'ları uygular, rolleri, admin hesabını ve demo verilerini ekler.
// MCP ucu: yalnızca geçerli API anahtarıyla erişilebilir
app.MapMcp("/mcp").RequireAuthorization(ApiAnahtari.AnahtarPolitikasi);

await DbSeeder.SeedAsync(app.Services);

app.Run();

static bool ApiIstegiMi(HttpRequest request) =>
    request.Path.StartsWithSegments("/api") || request.Path.StartsWithSegments("/mcp");

// Entegrasyon testlerinin (WebApplicationFactory) Program sınıfına erişebilmesi için.
public partial class Program { }
