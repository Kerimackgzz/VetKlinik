// VetKlinik MCP sunucusunu deneyen küçük bir MCP istemcisi (resmî ModelContextProtocol C# SDK'sı ile).
// Bir yapay zekâ asistanının yaptığını adım adım yapar: sunucuya bağlanır, araçları listeler ve araç çağırır.
//
// Kullanım (uygulama çalışırken):
//   dotnet run --project tools/VetKlinik.McpIstemci -- <api-anahtari> [hayvanAdi] [adres]
//   ör. dotnet run --project tools/VetKlinik.McpIstemci -- vk_abc123 Pamuk
//
// API anahtarı uygulamada "API / MCP Anahtarım" sayfasından alınır.

using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

if (args.Length == 0)
{
    Console.WriteLine("Kullanım: VetKlinik.McpIstemci <api-anahtari> [hayvanAdi=Pamuk] [adres=http://localhost:5298/mcp]");
    return 1;
}

var anahtar = args[0];
var hayvanAdi = args.Length > 1 ? args[1] : "Pamuk";
var adres = new Uri(args.Length > 2 ? args[2] : "http://localhost:5298/mcp");
var okunurJson = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine($"MCP sunucusuna bağlanılıyor: {adres}");

// Kimlik doğrulama: API anahtarı her istekte "Authorization: Bearer ..." başlığıyla gönderilir
var transport = new HttpClientTransport(new HttpClientTransportOptions
{
    Endpoint = adres,
    Name = "VetKlinik MCP İstemcisi",
    AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {anahtar}" }
});

await using var istemci = await McpClient.CreateAsync(transport);
Console.WriteLine($"Bağlandı: {istemci.ServerInfo?.Name} {istemci.ServerInfo?.Version}\n");

// 1) Sunucunun sunduğu araçlar
Console.WriteLine("── tools/list ─────────────────────────────────────────");
foreach (var arac in await istemci.ListToolsAsync())
    Console.WriteLine($"• {arac.Name,-20} {arac.Description}");

// 2) "Pamuk'un bir sonraki aşısı ne zaman?" → asi_takvimi aracı
Console.WriteLine($"\n── tools/call asi_takvimi(hayvanAdi: \"{hayvanAdi}\") ───────");
var sonuc = await istemci.CallToolAsync("asi_takvimi", new Dictionary<string, object?> { ["hayvanAdi"] = hayvanAdi });
var metin = ((TextContentBlock)sonuc.Content.First()).Text;
if (sonuc.IsError == true)
{
    Console.WriteLine($"Araç hata döndürdü: {metin}");
    return 2;
}
using var belge = JsonDocument.Parse(metin);
Console.WriteLine(JsonSerializer.Serialize(belge.RootElement, okunurJson));

// Asistanın kullanıcıya vereceği cevap
if (belge.RootElement.TryGetProperty("yaklasanDozlar", out var yaklasan) && yaklasan.GetArrayLength() > 0)
{
    var ilk = yaklasan[0];
    Console.WriteLine($"\n→ {hayvanAdi} için bir sonraki aşı: {ilk.GetProperty("asiAdi").GetString()}, " +
                      $"{DateOnly.Parse(ilk.GetProperty("sonrakiDozTarihi").GetString()!):d MMMM yyyy}");
}
return 0;
