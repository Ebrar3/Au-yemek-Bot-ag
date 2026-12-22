using System.Globalization;
using System.Text;
using AuBot.Data;
using AuBot.Dtos;
using AuBot.Models;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Services;

/// <summary>
/// Seçenek / buton tabanlı Aü Bot akış motoru.
/// Varsayılan Bugün Öğle açılışı, aynı gün Öğle/Akşam/Vejetaryen geçişleri,
/// Ertesi Gün Öğle ve ileri tarihe geçildikten sonra aktifleşen Önceki Gün Öğle geçişlerini yönetir.
/// Hem Web sohbet arayüzü (/api/bot/adim) hem de Telegram Bot (8. hafta) tarafından ortak kullanılır.
/// </summary>
public class BotServisi
{
    private static readonly CultureInfo TrKultur = new("tr-TR");
    private const string VarsayilanDestekEposta = "aubot.destek@ankara.edu.tr";

    private readonly AuBotDbContext _db;
    private readonly YemekPuanServisi _puanServisi;
    private readonly DegerlendirmeServisi _degerlendirmeServisi;
    private readonly IConfiguration _configuration;

    public BotServisi(
        AuBotDbContext db,
        YemekPuanServisi puanServisi,
        DegerlendirmeServisi degerlendirmeServisi,
        IConfiguration configuration)
    {
        _db = db;
        _puanServisi = puanServisi;
        _degerlendirmeServisi = degerlendirmeServisi;
        _configuration = configuration;
    }

    /// <summary>
    /// Verilen seçenek kodu ve mevcut tarih/öğün durumuna göre botun bir sonraki adımını hesaplar.
    /// </summary>
    /// <param name="istek">Tıklanan buton kodu ve mevcut tarih/öğün.</param>
    /// <param name="kullaniciId">Puanı kaydedecek kullanıcı (Web: e-posta, Telegram: "telegram:{chatId}"). Giriş yoksa null.</param>
    /// <param name="ct">İptal belirteci.</param>
    public async Task<BotAdimYanitDto> AdimIsleAsync(
        BotAdimIstegiDto? istek,
        string? kullaniciId = null,
        CancellationToken ct = default)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var mevcutTarih = istek?.Tarih ?? bugun;
        var mevcutOgun = istek?.Ogun ?? OgunTuru.Ogle;

        // Hızlı puanlama butonları: "puanla_12" (yıldız seç) veya "puan_12_5" (puanı kaydet)
        var hamKod = istek?.Secenek?.Trim().ToLowerInvariant() ?? string.Empty;
        if (hamKod.StartsWith(BotSecenekKodu.YemekSec) || hamKod.StartsWith(BotSecenekKodu.PuanVer))
        {
            return await HizliPuanlamaAsync(hamKod, mevcutTarih, mevcutOgun, kullaniciId, ct);
        }

        var secenek = SecenegiNormalizeEt(istek?.Secenek);

        if (secenek == BotSecenekKodu.Yardim)
        {
            return YardimYanitiOlustur(bugun, mevcutTarih, mevcutOgun);
        }

        var (hedefTarih, hedefOgun) = DurumGecisiniHesapla(secenek, bugun, mevcutTarih, mevcutOgun);
        var formatliTarih = TarihFormatla(hedefTarih);
        var ogunAdi = MenuIslemleri.OgunAdi(hedefOgun);
        var bugunMu = hedefTarih == bugun;
        var ileriTarihteMi = hedefTarih > bugun;

        var menuDto = await MenuGetirAsync(hedefTarih, hedefOgun, formatliTarih, ogunAdi, ct);

        if (secenek == BotSecenekKodu.Puanlama)
        {
            return PuanlamaYanitiOlustur(hedefTarih, formatliTarih, hedefOgun, ogunAdi, bugunMu, ileriTarihteMi, menuDto);
        }

        var baslik = $"{formatliTarih} – {ogunAdi} Menüsü";
        var mesaj = MenuMesajiOlustur(menuDto);
        var butonlar = MenuButonlariniOlustur(bugun, hedefTarih, hedefOgun, menuDto);

        return new BotAdimYanitDto(
            secenek,
            hedefTarih,
            formatliTarih,
            hedefOgun,
            ogunAdi,
            bugunMu,
            ileriTarihteMi,
            baslik,
            mesaj,
            menuDto,
            butonlar);
    }

    /// <summary>
    /// Gelen seçenek koduna göre hedef tarih ve hedef öğün geçişini belirler.
    /// </summary>
    private static (DateOnly HedefTarih, OgunTuru HedefOgun) DurumGecisiniHesapla(
        string secenek,
        DateOnly bugun,
        DateOnly mevcutTarih,
        OgunTuru mevcutOgun)
    {
        return secenek switch
        {
            BotSecenekKodu.BugunOgle => (bugun, OgunTuru.Ogle),
            BotSecenekKodu.Ogle => (mevcutTarih, OgunTuru.Ogle),
            BotSecenekKodu.Aksam => (mevcutTarih, OgunTuru.Aksam),
            BotSecenekKodu.Vejetaryen => (mevcutTarih, OgunTuru.Vejetaryen),
            BotSecenekKodu.ErtesiGunOgle => (mevcutTarih.AddDays(1), OgunTuru.Ogle),
            BotSecenekKodu.OncekiGunOgle => (mevcutTarih.AddDays(-1), OgunTuru.Ogle),
            BotSecenekKodu.TarihSec => (mevcutTarih, mevcutOgun),
            BotSecenekKodu.Puanlama => (mevcutTarih, mevcutOgun),
            _ => (bugun, OgunTuru.Ogle)
        };
    }

    private async Task<BotMenuDto> MenuGetirAsync(
        DateOnly tarih,
        OgunTuru ogun,
        string formatliTarih,
        string ogunAdi,
        CancellationToken ct)
    {
        var menu = await _db.Menuler
            .AsNoTracking()
            .Include(m => m.MenuYemekleri.OrderBy(my => my.Sira))
                .ThenInclude(my => my.Yemek)
                    .ThenInclude(y => y!.Kategori)
            .FirstOrDefaultAsync(m => m.Tarih == tarih && m.Ogun == ogun, ct);

        if (menu is null)
        {
            return new BotMenuDto(
                null,
                tarih,
                formatliTarih,
                ogun,
                ogunAdi,
                null,
                false,
                null,
                false,
                new List<BotYemekDto>());
        }

        var puanlar = await _puanServisi.TumOrtalamaPuanlariGetirAsync(ct);

        var yemekler = menu.MenuYemekleri
            .OrderBy(my => my.Sira)
            .Where(my => my.Yemek != null)
            .Select(my =>
            {
                var y = my.Yemek!;
                var puanVar = puanlar.TryGetValue(y.Id, out var p);
                return new BotYemekDto(
                    y.Id,
                    y.Ad,
                    y.Kategori?.Ad ?? "Diğer",
                    my.Sira,
                    y.Kalori,
                    puanVar ? p.Ortalama : null,
                    puanVar ? p.Sayi : 0);
            })
            .ToList();

        return new BotMenuDto(
            menu.Id,
            menu.Tarih,
            formatliTarih,
            menu.Ogun,
            ogunAdi,
            menu.ToplamKalori,
            menu.TatilMi,
            menu.Aciklama,
            true,
            yemekler);
    }

    private static string MenuMesajiOlustur(BotMenuDto menu)
    {
        var sb = new StringBuilder();
        var ikon = menu.Ogun switch
        {
            OgunTuru.Aksam => "🌙",
            OgunTuru.Vejetaryen => "🥗",
            _ => "☀️"
        };

        sb.AppendLine($"{ikon} {menu.FormatliTarih} – {menu.OgunAdi} Menüsü");

        if (!menu.MenuBulundu)
        {
            sb.AppendLine("Bu tarih ve öğün için henüz kayıtlı bir menü bulunamadı.");
            return sb.ToString().TrimEnd();
        }

        if (menu.TatilMi)
        {
            var aciklama = string.IsNullOrWhiteSpace(menu.Aciklama)
                ? "Resmi Tatil / Yemekhane Hizmet Dışı"
                : menu.Aciklama;
            sb.AppendLine($"📅 {aciklama}");
            return sb.ToString().TrimEnd();
        }

        sb.AppendLine();
        foreach (var y in menu.Yemekler)
        {
            var kaloriMetni = y.Kalori.HasValue ? $" ({y.Kalori} kkal)" : string.Empty;
            var puanMetni = y.OrtalamaPuan.HasValue
                ? $" — ⭐ {y.OrtalamaPuan.Value.ToString("0.0", TrKultur)}/5 ({y.DegerlendirmeSayisi} oy)"
                : string.Empty;
            sb.AppendLine($"• {y.Ad}{kaloriMetni}{puanMetni}");
        }

        if (menu.ToplamKalori.HasValue)
        {
            sb.AppendLine();
            sb.AppendLine($"🔥 Toplam Enerji: {menu.ToplamKalori.Value} kkal");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Aktif tarih ve öğüne göre bir sonraki tıklanabilir seçenek butonlarını oluşturur.
    /// İleri tarihe geçildiğinde (tarih &gt; bugün) "⏮️ Önceki Günün Öğle Yemeği" butonu otomatik eklenir.
    /// </summary>
    private static List<BotButonDto> MenuButonlariniOlustur(
        DateOnly bugun,
        DateOnly seciliTarih,
        OgunTuru seciliOgun,
        BotMenuDto menu)
    {
        var butonlar = new List<BotButonDto>();

        if (menu.MenuBulundu && !menu.TatilMi && menu.Yemekler.Count > 0)
        {
            butonlar.Add(new BotButonDto(BotSecenekKodu.Puanlama, "⭐ Puanlama"));
        }

        // Aynı günün diğer öğünlerine geçiş butonları
        if (seciliOgun != OgunTuru.Ogle)
        {
            butonlar.Add(new BotButonDto(BotSecenekKodu.Ogle, "☀️ Öğle Yemeği"));
        }

        if (seciliOgun != OgunTuru.Aksam)
        {
            butonlar.Add(new BotButonDto(BotSecenekKodu.Aksam, "🌙 Akşam Yemeği"));
        }

        if (seciliOgun != OgunTuru.Vejetaryen)
        {
            butonlar.Add(new BotButonDto(BotSecenekKodu.Vejetaryen, "🥗 Vejetaryen Menü"));
        }

        // İleri tarihe geçildiyse önceki günün öğle menüsüne dönüş butonu aktifleşir
        if (seciliTarih > bugun)
        {
            butonlar.Add(new BotButonDto(BotSecenekKodu.OncekiGunOgle, "⏮️ Önceki Günün Öğle Yemeği"));
        }

        // Ertesi günün öğle menüsüne geçiş
        butonlar.Add(new BotButonDto(BotSecenekKodu.ErtesiGunOgle, "⏭️ Ertesi Günün Öğle Yemeği"));

        // Bugünden farklı bir tarihte ise tek tıkla bugüne dönüş
        if (seciliTarih != bugun)
        {
            butonlar.Add(new BotButonDto(BotSecenekKodu.BugunOgle, "📅 Bugünün Öğle Menüsü"));
        }

        butonlar.Add(new BotButonDto(BotSecenekKodu.Yardim, "🆘 Yardım"));

        return butonlar;
    }

    private static BotAdimYanitDto PuanlamaYanitiOlustur(
        DateOnly tarih,
        string formatliTarih,
        OgunTuru ogun,
        string ogunAdi,
        bool bugunMu,
        bool ileriTarihteMi,
        BotMenuDto menu)
    {
        var mesaj = menu.MenuBulundu && !menu.TatilMi && menu.Yemekler.Count > 0
            ? $"⭐ {formatliTarih} ({ogunAdi}) menüsünden puanlamak istediğiniz yemeğe tıklayın, ardından 1–5 yıldız seçin."
            : $"Bu tarih ({formatliTarih} – {ogunAdi}) için puanlanabilecek aktif bir menü bulunamadı.";

        var donusKodu = ogun switch
        {
            OgunTuru.Aksam => BotSecenekKodu.Aksam,
            OgunTuru.Vejetaryen => BotSecenekKodu.Vejetaryen,
            _ => BotSecenekKodu.Ogle
        };

        // Menüdeki her yemek için bir buton: tıklanınca 1–5 yıldız seçenekleri açılır
        var butonlar = new List<BotButonDto>();
        if (menu.MenuBulundu && !menu.TatilMi)
        {
            butonlar.AddRange(menu.Yemekler.Select(y =>
                new BotButonDto($"{BotSecenekKodu.YemekSec}{y.YemekId}", $"🍽️ {y.Ad}")));
        }

        butonlar.Add(new(donusKodu, $"↩️ {ogunAdi} Menüsüne Dön"));
        butonlar.Add(new(BotSecenekKodu.Yardim, "🆘 Yardım"));

        return new BotAdimYanitDto(
            BotSecenekKodu.Puanlama,
            tarih,
            formatliTarih,
            ogun,
            ogunAdi,
            bugunMu,
            ileriTarihteMi,
            $"⭐ Yemek Puanlama – {formatliTarih} ({ogunAdi})",
            mesaj,
            menu,
            butonlar);
    }

    /// <summary>
    /// Sohbet içinden hızlı puanlama: önce yemeğe 1–5 yıldız butonları gösterilir,
    /// yıldıza tıklanınca puan Degerlendirmeler tablosuna kaydedilir.
    /// </summary>
    private async Task<BotAdimYanitDto> HizliPuanlamaAsync(
        string kod,
        DateOnly tarih,
        OgunTuru ogun,
        string? kullaniciId,
        CancellationToken ct)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var formatliTarih = TarihFormatla(tarih);
        var ogunAdi = MenuIslemleri.OgunAdi(ogun);
        var menu = await MenuGetirAsync(tarih, ogun, formatliTarih, ogunAdi, ct);

        // kod: "puanla_12" -> ["puanla", "12"]   |   "puan_12_5" -> ["puan", "12", "5"]
        var parcalar = kod.Split('_');
        int.TryParse(parcalar.ElementAtOrDefault(1), out var yemekId);
        var yemek = menu.Yemekler.FirstOrDefault(y => y.YemekId == yemekId);

        var donusKodu = ogun switch
        {
            OgunTuru.Aksam => BotSecenekKodu.Aksam,
            OgunTuru.Vejetaryen => BotSecenekKodu.Vejetaryen,
            _ => BotSecenekKodu.Ogle
        };

        var butonlar = new List<BotButonDto>();
        string baslik;
        string mesaj;

        if (yemek is null || menu.MenuId is null)
        {
            baslik = "⭐ Hızlı Puanlama";
            mesaj = "Bu yemek seçili menüde bulunamadı.";
        }
        else if (string.IsNullOrWhiteSpace(kullaniciId))
        {
            baslik = "🔒 Giriş Gerekli";
            mesaj = "Puan verebilmek için önce giriş yapmalısınız: /Hesap/Giris";
        }
        else if (parcalar[0] + "_" == BotSecenekKodu.YemekSec)
        {
            // 1. adım: yıldız butonlarını göster
            baslik = $"⭐ {yemek.Ad}";
            mesaj = $"\"{yemek.Ad}\" yemeğine kaç yıldız veriyorsunuz?";
            for (var puan = 5; puan >= 1; puan--)
            {
                butonlar.Add(new BotButonDto(
                    $"{BotSecenekKodu.PuanVer}{yemek.YemekId}_{puan}",
                    new string('⭐', puan)));
            }
        }
        else
        {
            // 2. adım: puanı kaydet (aynı kullanıcı aynı yemeği tekrar puanlarsa güncellenir)
            int.TryParse(parcalar.ElementAtOrDefault(2), out var puan);
            puan = Math.Clamp(puan, 1, 5);

            var eskiKayit = await _degerlendirmeServisi.KullaniciDegerlendirmesiniGetirAsync(
                menu.MenuId.Value, yemek.YemekId, kullaniciId, ct);
            var (guncellendi, _) = await _degerlendirmeServisi.KaydetVeyaGuncelleAsync(
                menu.MenuId.Value, yemek.YemekId, kullaniciId, puan, eskiKayit?.Yorum, ct);

            baslik = "✅ Puanınız Kaydedildi";
            mesaj = guncellendi
                ? $"\"{yemek.Ad}\" için puanınız {puan} ⭐ olarak güncellendi. Teşekkürler!"
                : $"\"{yemek.Ad}\" yemeğine {puan} ⭐ verdiniz. Teşekkürler!";
        }

        butonlar.Add(new BotButonDto(BotSecenekKodu.Puanlama, "⭐ Başka Yemek Puanla"));
        butonlar.Add(new BotButonDto(donusKodu, $"↩️ {ogunAdi} Menüsüne Dön"));
        butonlar.Add(new BotButonDto(BotSecenekKodu.Yardim, "🆘 Yardım"));

        return new BotAdimYanitDto(
            BotSecenekKodu.Puanlama,
            tarih,
            formatliTarih,
            ogun,
            ogunAdi,
            tarih == bugun,
            tarih > bugun,
            baslik,
            mesaj,
            null,
            butonlar);
    }

    private BotAdimYanitDto YardimYanitiOlustur(DateOnly bugun, DateOnly mevcutTarih, OgunTuru mevcutOgun)
    {
        var eposta = _configuration["Bot:DestekEposta"];
        if (string.IsNullOrWhiteSpace(eposta))
            eposta = VarsayilanDestekEposta;

        var formatliTarih = TarihFormatla(mevcutTarih);
        var ogunAdi = MenuIslemleri.OgunAdi(mevcutOgun);

        var mesaj =
            $"🆘 AÜ Yemekhane Asistanı (Aü Bot) Yardım\n\n" +
            $"Butonları kullanarak bugünün öğle/akşam/vejetaryen menülerine, sonraki ve önceki günlerin menülerine geçebilir, yemekleri 1–5 arası puanlayabilirsiniz.\n\n" +
            $"📧 Hata bildirimi ve önerileriniz için ekip iletişim e-posta adresimiz: {eposta}";

        var donusKodu = mevcutOgun switch
        {
            OgunTuru.Aksam => BotSecenekKodu.Aksam,
            OgunTuru.Vejetaryen => BotSecenekKodu.Vejetaryen,
            _ => BotSecenekKodu.Ogle
        };

        var butonlar = new List<BotButonDto>
        {
            new(donusKodu, $"↩️ {ogunAdi} Menüsüne Dön"),
            new(BotSecenekKodu.BugunOgle, "☀️ Bugünün Öğle Menüsü")
        };

        return new BotAdimYanitDto(
            BotSecenekKodu.Yardim,
            mevcutTarih,
            formatliTarih,
            mevcutOgun,
            ogunAdi,
            mevcutTarih == bugun,
            mevcutTarih > bugun,
            "🆘 Yardım ve İletişim",
            mesaj,
            null,
            butonlar);
    }

    private static string SecenegiNormalizeEt(string? secenek)
    {
        if (string.IsNullOrWhiteSpace(secenek))
            return BotSecenekKodu.BugunOgle;

        return secenek.Trim().ToLowerInvariant() switch
        {
            BotSecenekKodu.BugunOgle => BotSecenekKodu.BugunOgle,
            BotSecenekKodu.Ogle => BotSecenekKodu.Ogle,
            BotSecenekKodu.Aksam => BotSecenekKodu.Aksam,
            BotSecenekKodu.Vejetaryen => BotSecenekKodu.Vejetaryen,
            BotSecenekKodu.ErtesiGunOgle => BotSecenekKodu.ErtesiGunOgle,
            BotSecenekKodu.OncekiGunOgle => BotSecenekKodu.OncekiGunOgle,
            BotSecenekKodu.TarihSec => BotSecenekKodu.TarihSec,
            BotSecenekKodu.Puanlama => BotSecenekKodu.Puanlama,
            BotSecenekKodu.Yardim => BotSecenekKodu.Yardim,
            _ => BotSecenekKodu.BugunOgle
        };
    }

    private static string TarihFormatla(DateOnly tarih) =>
        tarih.ToDateTime(TimeOnly.MinValue).ToString("dd MMMM yyyy, dddd", TrKultur);
}
