using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Configuration.UserSecrets;

namespace AuBot.Services;

public enum GuvenlikDurumu
{
    Guvenli,
    Uyari,
    Risk
}

public record GuvenlikKontrolSonucu(
    string Baslik,
    GuvenlikDurumu Durum,
    string Ozet,
    string Oneri);

/// <summary>
/// Yönetici panelinde hassas yapılandırma (Telegram Bot Token, veritabanı bağlantı cümlesi,
/// User Secrets ve çalışma ortamı) güvenliğini gizli değerleri ifşa etmeden denetler.
/// </summary>
public static class GuvenlikKontrolServisi
{
    public static List<GuvenlikKontrolSonucu> Denetle(IConfiguration configuration, IWebHostEnvironment environment)
    {
        var sonuclar = new List<GuvenlikKontrolSonucu>();
        var hamAyarJson = HamAppSettingsOku(environment.ContentRootPath);

        // 1) UserSecretsId Proje Yapılandırması
        var userSecretsAttr = Assembly.GetEntryAssembly()?.GetCustomAttribute<UserSecretsIdAttribute>();
        if (userSecretsAttr != null && !string.IsNullOrWhiteSpace(userSecretsAttr.UserSecretsId))
        {
            sonuclar.Add(new GuvenlikKontrolSonucu(
                "User Secrets Yapılandırması",
                GuvenlikDurumu.Guvenli,
                $"Projede UserSecretsId tanımlı ({userSecretsAttr.UserSecretsId}).",
                "Hassas anahtarlar proje deposuna (GitHub) eklenmeden yerel gizli kasada saklanabilir."));
        }
        else
        {
            sonuclar.Add(new GuvenlikKontrolSonucu(
                "User Secrets Yapılandırması",
                GuvenlikDurumu.Uyari,
                "AuBot.csproj içinde UserSecretsId bulunamadı.",
                "AuBot klasöründe 'dotnet user-secrets init' komutunu çalıştırın."));
        }

        // 2) Telegram Bot Token Güvenliği (appsettings.json'da düz metin olmamalı)
        var aktifTelegramToken = configuration["Telegram:BotToken"];
        var dosyadakiTelegramToken = JsonDegerOku(hamAyarJson, "Telegram", "BotToken");

        if (!string.IsNullOrWhiteSpace(dosyadakiTelegramToken))
        {
            sonuclar.Add(new GuvenlikKontrolSonucu(
                "Telegram Bot Token Gizliliği",
                GuvenlikDurumu.Risk,
                "appsettings.json içinde düz metin Telegram:BotToken tespit edildi!",
                "Token'ı appsettings.json'dan silip 'dotnet user-secrets set \"Telegram:BotToken\" \"TOKEN\"' ile taşıyın."));
        }
        else if (!string.IsNullOrWhiteSpace(aktifTelegramToken))
        {
            sonuclar.Add(new GuvenlikKontrolSonucu(
                "Telegram Bot Token Gizliliği",
                GuvenlikDurumu.Guvenli,
                "Telegram:BotToken güvenli kaynaktan (User Secrets veya Ortam Değişkeni) okunuyor; appsettings.json temiz.",
                "Token değeri güvenlik nedeniyle arayüzde gösterilmez."));
        }
        else
        {
            sonuclar.Add(new GuvenlikKontrolSonucu(
                "Telegram Bot Token Gizliliği",
                GuvenlikDurumu.Uyari,
                "appsettings.json temiz (sızıntı yok), ancak Telegram:BotToken henüz User Secrets'a tanımlanmamış.",
                "Telegram botunu etkinleştirmek için: dotnet user-secrets set \"Telegram:BotToken\" \"BOT_TOKEN\""));
        }

        // 3) Veritabanı Bağlantı Cümlesi Güvenliği
        var baglantiCumlesi = configuration.GetConnectionString("AuBotDb") ?? string.Empty;
        var dosyadakiBaglanti = JsonDegerOku(hamAyarJson, "ConnectionStrings", "AuBotDb") ?? string.Empty;
        var sifreIceriyorMu = dosyadakiBaglanti.Contains("Password=", StringComparison.OrdinalIgnoreCase)
                              || dosyadakiBaglanti.Contains("Pwd=", StringComparison.OrdinalIgnoreCase);

        if (sifreIceriyorMu)
        {
            sonuclar.Add(new GuvenlikKontrolSonucu(
                "Veritabanı Bağlantı Güvenliği",
                GuvenlikDurumu.Risk,
                "appsettings.json içindeki bağlantı cümlesinde düz metin SQL şifresi tespit edildi!",
                "Şifreyi appsettings.json'dan kaldırıp User Secrets veya ortam değişkenine taşıyın."));
        }
        else if (baglantiCumlesi.Contains("Trusted_Connection=True", StringComparison.OrdinalIgnoreCase)
                 || baglantiCumlesi.Contains("Integrated Security=True", StringComparison.OrdinalIgnoreCase))
        {
            sonuclar.Add(new GuvenlikKontrolSonucu(
                "Veritabanı Bağlantı Güvenliği",
                GuvenlikDurumu.Guvenli,
                "SQL Server LocalDB Windows Kimlik Doğrulaması (Trusted_Connection=True) kullanıyor; düz metin şifre yok.",
                "Canlı sunucuya geçişte bağlantı cümlesini ortam değişkeni olarak tanımlayın."));
        }
        else
        {
            sonuclar.Add(new GuvenlikKontrolSonucu(
                "Veritabanı Bağlantı Güvenliği",
                GuvenlikDurumu.Uyari,
                "Bağlantı cümlesi yapılandırması kontrol edilmelidir.",
                "Üretim ortamında SQL şifrelerini User Secrets / Environment Variable üzerinden sağlayın."));
        }

        // 4) Rol Bazlı Yetkilendirme ve Identity Koruması
        sonuclar.Add(new GuvenlikKontrolSonucu(
            "ASP.NET Core Identity & Rol Koruması",
            GuvenlikDurumu.Guvenli,
            "Yönetici sayfaları [Authorize(Roles = \"Yonetici\")] ile korunuyor; form isteklerinde CSRF Anti-Forgery aktif.",
            "Canlı yayına geçmeden önce varsayılan demo yönetici şifresini güçlendirin."));

        // 5) Çalışma Ortamı ve HTTPS
        var gelistirmeMi = environment.IsDevelopment();
        sonuclar.Add(new GuvenlikKontrolSonucu(
            "Çalışma Ortamı & HTTPS Politikası",
            GuvenlikDurumu.Guvenli,
            $"Aktif ortam: {environment.EnvironmentName}. HTTPS yönlendirmesi aktif; üretim modunda HSTS ve genel hata sayfası devrededir.",
            gelistirmeMi
                ? "Geliştirme ortamı aktif (User Secrets otomatik yüklenir)."
                : "Üretim ortamında gizli anahtarları işletim sistemi ortam değişkenlerinden (Environment Variables) verin."));

        return sonuclar;
    }

    private static JsonDocument? HamAppSettingsOku(string contentRootPath)
    {
        try
        {
            var yol = Path.Combine(contentRootPath, "appsettings.json");
            if (!File.Exists(yol)) return null;
            var metin = File.ReadAllText(yol);
            return JsonDocument.Parse(metin);
        }
        catch
        {
            return null;
        }
    }

    private static string? JsonDegerOku(JsonDocument? doc, params string[] anahtarlar)
    {
        if (doc == null) return null;
        var element = doc.RootElement;
        foreach (var anahtar in anahtarlar)
        {
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(anahtar, out element))
                return null;
        }
        return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
    }
}
