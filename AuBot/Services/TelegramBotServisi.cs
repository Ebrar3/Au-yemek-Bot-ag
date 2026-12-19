using AuBot.Data;
using AuBot.Dtos;
using AuBot.Models;
using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace AuBot.Services;

/// <summary>
/// Aü Bot Telegram botu (Hafta 8 – Yılmaz).
/// 1) Web sohbetindeki butonların aynısını Telegram'da Inline Keyboard olarak gösterir (BotServisi ortak kullanılır).
/// 2) Butonlarla yemek puanlama: puanlar "telegram:{chatId}" kullanıcısıyla Degerlendirmeler tablosuna kaydedilir.
/// 3) Günlük menü bildirimi aboneliği: abone olanlara her gün bildirim saatinde günün öğle menüsü gönderilir.
/// Token yoksa (User Secrets: Telegram:BotToken) bot sessizce kapalı kalır, web sitesi normal çalışır.
/// </summary>
public class TelegramBotServisi : BackgroundService
{
    private const string AboneOlKodu = "abone_ol";
    private const string AbonelikIptalKodu = "abone_iptal";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TelegramBotServisi> _logger;
    private TelegramBotClient? _bot;

    public TelegramBotServisi(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<TelegramBotServisi> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public bool AktifMi => _bot is not null;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var token = _configuration["Telegram:BotToken"];
        if (string.IsNullOrWhiteSpace(token))
        {
            _logger.LogWarning("Telegram:BotToken ayarlanmadı, Telegram botu kapalı.");
            return;
        }

        try
        {
            var bot = new TelegramBotClient(token, cancellationToken: stoppingToken);
            var ben = await bot.GetMe(stoppingToken);
            bot.OnMessage += MesajGeldiAsync;
            bot.OnUpdate += ButonaTiklandiAsync;
            bot.OnError += (ex, _) =>
            {
                _logger.LogError(ex, "Telegram hatası");
                return Task.CompletedTask;
            };
            _bot = bot;
            _logger.LogInformation("Telegram botu çalışıyor: @{Kullanici}", ben.Username);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Telegram botu başlatılamadı (token doğru mu?).");
            return;
        }

        // Günlük bildirim zamanlayıcısı: her 30 saniyede saati kontrol et
        var bildirimSaati = _configuration["Telegram:BildirimSaati"] ?? "10:30";
        DateOnly? sonGonderim = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var simdi = DateTime.Now;
            if (simdi.ToString("HH:mm") == bildirimSaati && sonGonderim != DateOnly.FromDateTime(simdi))
            {
                sonGonderim = DateOnly.FromDateTime(simdi);
                await GunlukBildirimGonderAsync(stoppingToken);
            }

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }

    /// <summary>
    /// Kullanıcı bota bir şey yazdığında (/start, /yardim vb.) bugünün öğle menüsünü butonlarla gönderir.
    /// </summary>
    private async Task MesajGeldiAsync(Message mesaj, UpdateType tur)
    {
        if (mesaj.Text is null) return;

        var kod = mesaj.Text.Trim().ToLowerInvariant() switch
        {
            "/yardim" or "/help" => BotSecenekKodu.Yardim,
            "/abone" => AboneOlKodu,
            "/iptal" => AbonelikIptalKodu,
            _ => BotSecenekKodu.BugunOgle
        };

        await AdimiIsleVeGonderAsync(mesaj.Chat, kod, null, null);
    }

    /// <summary>
    /// Inline Keyboard butonuna tıklandığında çalışır. Buton verisi: "kod|tarih|ogun".
    /// </summary>
    private async Task ButonaTiklandiAsync(Update guncelleme)
    {
        if (guncelleme.CallbackQuery is not { Message: not null } tiklama) return;

        await _bot!.AnswerCallbackQuery(tiklama.Id);

        var parcalar = (tiklama.Data ?? string.Empty).Split('|');
        DateOnly? tarih = DateOnly.TryParse(parcalar.ElementAtOrDefault(1), out var t) ? t : null;
        OgunTuru? ogun = Enum.TryParse<OgunTuru>(parcalar.ElementAtOrDefault(2), out var o) ? o : null;

        await AdimiIsleVeGonderAsync(tiklama.Message.Chat, parcalar[0], tarih, ogun);
    }

    private async Task AdimiIsleVeGonderAsync(Chat sohbet, string kod, DateOnly? tarih, OgunTuru? ogun)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AuBotDbContext>();

        // Abonelik butonları: sonra bugünün menüsünü göster
        if (kod == AboneOlKodu || kod == AbonelikIptalKodu)
        {
            var aktif = kod == AboneOlKodu;
            await AbonelikDegistirAsync(db, sohbet, aktif);
            var saat = _configuration["Telegram:BildirimSaati"] ?? "10:30";
            await _bot!.SendMessage(sohbet.Id, aktif
                ? $"🔔 Abone oldunuz! Her gün saat {saat}'da günün öğle menüsü size gönderilecek."
                : "🔕 Günlük menü bildirimi aboneliğiniz iptal edildi.");
            kod = BotSecenekKodu.BugunOgle;
        }

        var botServisi = scope.ServiceProvider.GetRequiredService<BotServisi>();
        var yanit = await botServisi.AdimIsleAsync(
            new BotAdimIstegiDto { Secenek = kod, Tarih = tarih, Ogun = ogun },
            kullaniciId: $"telegram:{sohbet.Id}");

        var aboneMi = await db.TelegramAboneleri.AnyAsync(a => a.ChatId == sohbet.Id && a.Aktif);
        await _bot!.SendMessage(sohbet.Id, MetinOlustur(yanit), replyMarkup: KlavyeOlustur(yanit, aboneMi));
    }

    private static async Task AbonelikDegistirAsync(AuBotDbContext db, Chat sohbet, bool aktif)
    {
        var abone = await db.TelegramAboneleri.FirstOrDefaultAsync(a => a.ChatId == sohbet.Id);
        if (abone is null)
        {
            abone = new TelegramAbone { ChatId = sohbet.Id, Ad = sohbet.FirstName ?? sohbet.Title };
            db.TelegramAboneleri.Add(abone);
        }

        abone.Aktif = aktif;
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Tüm aktif abonelere bugünün öğle menüsünü gönderir. Gönderilen kişi sayısını döndürür.
    /// </summary>
    public async Task<int> GunlukBildirimGonderAsync(CancellationToken ct = default)
    {
        if (_bot is null) return 0;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AuBotDbContext>();
        var botServisi = scope.ServiceProvider.GetRequiredService<BotServisi>();

        var yanit = await botServisi.AdimIsleAsync(new BotAdimIstegiDto(), ct: ct);
        var metin = "🔔 Günaydın! Bugünün menüsü:\n\n" + MetinOlustur(yanit);
        var aboneler = await db.TelegramAboneleri.Where(a => a.Aktif).Select(a => a.ChatId).ToListAsync(ct);

        var gonderilen = 0;
        foreach (var chatId in aboneler)
        {
            try
            {
                await _bot.SendMessage(chatId, metin, replyMarkup: KlavyeOlustur(yanit, aboneMi: true), cancellationToken: ct);
                gonderilen++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Bildirim gönderilemedi: {ChatId}", chatId);
            }
        }

        return gonderilen;
    }

    // Menü ve Yardım mesajları zaten başlık içerir; puanlama adımlarına başlığı biz ekleriz
    private static string MetinOlustur(BotAdimYanitDto yanit) =>
        yanit.Secenek == BotSecenekKodu.Puanlama ? $"{yanit.Baslik}\n\n{yanit.Mesaj}" : yanit.Mesaj;

    /// <summary>
    /// BotServisi'nin seçenek butonlarını Telegram Inline Keyboard'a çevirir (her satırda 2 buton).
    /// En alta abonelik durumuna göre "Abone Ol" veya "Aboneliği İptal Et" butonu eklenir.
    /// </summary>
    private static InlineKeyboardMarkup KlavyeOlustur(BotAdimYanitDto yanit, bool aboneMi)
    {
        var durum = $"|{yanit.SeciliTarih:yyyy-MM-dd}|{yanit.SeciliOgun}";

        var satirlar = yanit.SecenekButonlari
            .Select(b => InlineKeyboardButton.WithCallbackData(b.Etiket, b.Kod + durum))
            .Chunk(2)
            .Select(satir => satir.ToArray())
            .ToList();

        satirlar.Add(new[]
        {
            aboneMi
                ? InlineKeyboardButton.WithCallbackData("🔕 Bildirim Aboneliğini İptal Et", AbonelikIptalKodu)
                : InlineKeyboardButton.WithCallbackData("🔔 Günlük Menü Bildirimine Abone Ol", AboneOlKodu)
        });

        return new InlineKeyboardMarkup(satirlar);
    }
}
