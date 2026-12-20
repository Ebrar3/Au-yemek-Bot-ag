using System.Globalization;
using System.Net;
using System.Text;
using AuBot.Dtos;
using AuBot.Models;
using Telegram.Bot.Types;
using Telegram.Bot.Types.ReplyMarkups;

namespace AuBot.Services;

/// <summary>
/// Telegram Inline Keyboard önizleme uç noktası için satır içi buton modeli.
/// </summary>
public record TelegramButonOnizlemeDto(string Etiket, string CallbackVerisi);

/// <summary>
/// Telegram Bot API'ye gönderilecek mesaj ve Inline Keyboard yapısının Swagger/API önizleme modeli.
/// </summary>
public record TelegramKlavyeOnizlemeDto(
    string Secenek,
    DateOnly SeciliTarih,
    string SeciliOgun,
    string ParseMode,
    string MesajHtml,
    List<List<TelegramButonOnizlemeDto>> InlineKlavyeSatirlari);

/// <summary>
/// BotServisi adımlarını Telegram Bot API Inline Keyboard butonlarına, callback verilerine
/// ve HTML biçimli mesajlara dönüştüren yardımcı sınıf (Hafta 8 – Efe).
/// </summary>
public static class TelegramKlavyeYardimcisi
{
    public const string AboneOlKodu = "abone_ol";
    public const string AbonelikIptalKodu = "abone_iptal";

    private static readonly CultureInfo TrKultur = new("tr-TR");

    /// <summary>
    /// Telegram uygulamasında "/" yazıldığında otomatik önerilecek bot komut listesi.
    /// </summary>
    public static BotCommand[] BotKomutlari { get; } =
    [
        new() { Command = "start", Description = "Botu başlat ve bugünün öğle menüsünü göster" },
        new() { Command = "menu", Description = "Bugünün öğle menüsünü göster" },
        new() { Command = "ogle", Description = "Bugünün öğle yemeği menüsü" },
        new() { Command = "aksam", Description = "Bugünün akşam yemeği menüsü" },
        new() { Command = "vejetaryen", Description = "Bugünün vejetaryen menüsü" },
        new() { Command = "yarin", Description = "Ertesi günün öğle yemeği menüsü" },
        new() { Command = "abone", Description = "Günlük menü bildirimine abone ol" },
        new() { Command = "iptal", Description = "Günlük menü bildirim aboneliğini iptal et" },
        new() { Command = "yardim", Description = "Yardım ve ekip iletişim bilgileri" }
    ];

    /// <summary>
    /// Telegram'ın 64 bayt callback_data sınırına uygun "kod|yyyy-MM-dd|Ogun" verisi üretir.
    /// </summary>
    public static string CallbackVerisiOlustur(string kod, DateOnly tarih, OgunTuru ogun)
    {
        var ham = $"{kod}|{tarih:yyyy-MM-dd}|{(int)ogun}";
        return Encoding.UTF8.GetByteCount(ham) <= 64 ? ham : kod;
    }

    /// <summary>
    /// Telegram CallbackQuery verisini (kod, tarih, öğün) üçlüsüne ayrıştırır.
    /// Hem sayısal (1/2/3) hem metin (Ogle/Aksam/Vejetaryen) öğün biçimlerini destekler.
    /// </summary>
    public static (string Kod, DateOnly? Tarih, OgunTuru? Ogun) CallbackVerisiAyristir(string? veri)
    {
        if (string.IsNullOrWhiteSpace(veri))
            return (BotSecenekKodu.BugunOgle, null, null);

        var parcalar = veri.Split('|');
        var kod = string.IsNullOrWhiteSpace(parcalar[0]) ? BotSecenekKodu.BugunOgle : parcalar[0].Trim();
        DateOnly? tarih = DateOnly.TryParse(parcalar.ElementAtOrDefault(1), out var t) ? t : null;

        OgunTuru? ogun = null;
        var ogunMetin = parcalar.ElementAtOrDefault(2);
        if (!string.IsNullOrWhiteSpace(ogunMetin))
        {
            if (int.TryParse(ogunMetin, out var ogunSayi) && Enum.IsDefined(typeof(OgunTuru), ogunSayi))
                ogun = (OgunTuru)ogunSayi;
            else if (Enum.TryParse<OgunTuru>(ogunMetin, ignoreCase: true, out var ogunEnum))
                ogun = ogunEnum;
        }

        return (kod, tarih, ogun);
    }

    /// <summary>
    /// Kullanıcının yazdığı Telegram slash komutunu ("/aksam", "/yarin@AuBot" vb.) BotServisi seçenek koduna çevirir.
    /// </summary>
    public static string KomutuSecenegeCevir(string? mesajMetni)
    {
        if (string.IsNullOrWhiteSpace(mesajMetni))
            return BotSecenekKodu.BugunOgle;

        var ilkKelime = mesajMetni.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        var etIndeks = ilkKelime.IndexOf('@');
        if (etIndeks > 0)
            ilkKelime = ilkKelime[..etIndeks];

        return ilkKelime.ToLowerInvariant() switch
        {
            "/start" or "/menu" or "/ogle" => BotSecenekKodu.BugunOgle,
            "/aksam" => BotSecenekKodu.Aksam,
            "/vejetaryen" => BotSecenekKodu.Vejetaryen,
            "/yarin" => BotSecenekKodu.ErtesiGunOgle,
            "/onceki" => BotSecenekKodu.OncekiGunOgle,
            "/puanla" or "/puanlama" => BotSecenekKodu.Puanlama,
            "/yardim" or "/help" => BotSecenekKodu.Yardim,
            "/abone" => AboneOlKodu,
            "/iptal" => AbonelikIptalKodu,
            _ => BotSecenekKodu.BugunOgle
        };
    }

    /// <summary>
    /// BotServisi yanıtını Telegram HTML (ParseMode.Html) biçiminde okunaklı mesaja dönüştürür.
    /// </summary>
    public static string HtmlMetinOlustur(BotAdimYanitDto yanit)
    {
        static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

        // Menü gösterimi adımı: yemekler, kaloriler, ortalama puanlar ve tatil durumu zengin biçimlendirilir
        if (yanit.Menu is { } menu && yanit.Secenek != BotSecenekKodu.Puanlama)
        {
            var ikon = menu.Ogun switch
            {
                OgunTuru.Aksam => "🌙",
                OgunTuru.Vejetaryen => "🥗",
                _ => "☀️"
            };

            var sb = new StringBuilder();
            sb.AppendLine($"{ikon} <b>{H(menu.FormatliTarih)} – {H(menu.OgunAdi)} Menüsü</b>");

            if (!menu.MenuBulundu)
            {
                sb.AppendLine();
                sb.AppendLine("<i>Bu tarih ve öğün için henüz kayıtlı bir menü bulunamadı.</i>");
                return sb.ToString().TrimEnd();
            }

            if (menu.TatilMi)
            {
                var aciklama = string.IsNullOrWhiteSpace(menu.Aciklama)
                    ? "Resmi Tatil / Yemekhane Hizmet Dışı"
                    : menu.Aciklama;
                sb.AppendLine();
                sb.AppendLine($"📅 <b>{H(aciklama)}</b>");
                return sb.ToString().TrimEnd();
            }

            sb.AppendLine();
            foreach (var y in menu.Yemekler)
            {
                var kalori = y.Kalori.HasValue ? $" <i>({y.Kalori} kkal)</i>" : string.Empty;
                var puan = y.OrtalamaPuan.HasValue
                    ? $" — ⭐ <b>{y.OrtalamaPuan.Value.ToString("0.0", TrKultur)}</b>/5 ({y.DegerlendirmeSayisi} oy)"
                    : string.Empty;
                sb.AppendLine($"• {H(y.Ad)}{kalori}{puan}");
            }

            if (menu.ToplamKalori.HasValue)
            {
                sb.AppendLine();
                sb.AppendLine($"🔥 <b>Toplam Enerji:</b> {menu.ToplamKalori.Value} kkal");
            }

            return sb.ToString().TrimEnd();
        }

        // Puanlama veya Yardım adımları
        return $"<b>{H(yanit.Baslik)}</b>\n\n{H(yanit.Mesaj)}";
    }

    /// <summary>
    /// BotServisi seçenek butonlarını Telegram Inline Keyboard satırlarına anlamsal olarak gruplar:
    /// Puanlama / Öğün geçişleri / Gün geçişleri / Yardım / Bildirim Aboneliği.
    /// </summary>
    public static InlineKeyboardMarkup InlineKlavyeOlustur(BotAdimYanitDto yanit, bool aboneMi)
    {
        var satirlar = SatirVerileriniOlustur(yanit, aboneMi)
            .Select(satir => satir
                .Select(b => InlineKeyboardButton.WithCallbackData(b.Etiket, b.CallbackVerisi))
                .ToArray())
            .ToList();

        return new InlineKeyboardMarkup(satirlar);
    }

    /// <summary>
    /// Swagger veya Web API üzerinden Telegram Inline Keyboard düzenini canlı incelemek için önizleme nesnesi üretir.
    /// </summary>
    public static TelegramKlavyeOnizlemeDto KlavyeOnizlemeOlustur(BotAdimYanitDto yanit, bool aboneMi = false) =>
        new(
            yanit.Secenek,
            yanit.SeciliTarih,
            yanit.SeciliOgunAdi,
            "HTML",
            HtmlMetinOlustur(yanit),
            SatirVerileriniOlustur(yanit, aboneMi));

    private static List<List<TelegramButonOnizlemeDto>> SatirVerileriniOlustur(BotAdimYanitDto yanit, bool aboneMi)
    {
        var satirlar = new List<List<TelegramButonOnizlemeDto>>();
        TelegramButonOnizlemeDto Buton(BotButonDto b) =>
            new(b.Etiket, CallbackVerisiOlustur(b.Kod, yanit.SeciliTarih, yanit.SeciliOgun));

        // 1) Yemek seçimi (puanla_{id}) — uzun yemek isimleri mobil ekranda kesilmesin diye tek sütun
        var yemekButonlari = yanit.SecenekButonlari
            .Where(b => b.Kod.StartsWith(BotSecenekKodu.YemekSec, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var yb in yemekButonlari)
            satirlar.Add([Buton(yb)]);

        // 2) Yıldız puanı butonları (puan_{id}_{1-5}) — 2'şerli/3'erli kompakt satırlar
        var yildizButonlari = yanit.SecenekButonlari
            .Where(b => b.Kod.StartsWith(BotSecenekKodu.PuanVer, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var grup in yildizButonlari.Chunk(2))
            satirlar.Add(grup.Select(Buton).ToList());

        // 3) Puanlama ana butonu
        var puanlamaButonu = yanit.SecenekButonlari.FirstOrDefault(b => b.Kod == BotSecenekKodu.Puanlama);
        if (puanlamaButonu is not null)
            satirlar.Add([Buton(puanlamaButonu)]);

        // 4) Aynı gün öğün geçiş butonları (Öğle / Akşam / Vejetaryen)
        var ogunButonlari = yanit.SecenekButonlari
            .Where(b => b.Kod is BotSecenekKodu.Ogle or BotSecenekKodu.Aksam or BotSecenekKodu.Vejetaryen)
            .ToList();
        if (ogunButonlari.Count > 0)
            satirlar.Add(ogunButonlari.Select(Buton).ToList());

        // 5) Gün geçiş butonları (Önceki Gün / Ertesi Gün)
        var gunButonlari = yanit.SecenekButonlari
            .Where(b => b.Kod is BotSecenekKodu.OncekiGunOgle or BotSecenekKodu.ErtesiGunOgle)
            .ToList();
        if (gunButonlari.Count > 0)
            satirlar.Add(gunButonlari.Select(Buton).ToList());

        // 6) Bugüne dönüş ve Yardım butonları
        var altButonlar = yanit.SecenekButonlari
            .Where(b => b.Kod is BotSecenekKodu.BugunOgle or BotSecenekKodu.Yardim)
            .ToList();
        if (altButonlar.Count > 0)
            satirlar.Add(altButonlar.Select(Buton).ToList());

        // 7) En altta günlük bildirim abonelik yönetimi butonu
        satirlar.Add(
        [
            aboneMi
                ? new TelegramButonOnizlemeDto("🔕 Bildirim Aboneliğini İptal Et", AbonelikIptalKodu)
                : new TelegramButonOnizlemeDto("🔔 Günlük Menü Bildirimine Abone Ol", AboneOlKodu)
        ]);

        return satirlar;
    }
}
