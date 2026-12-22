using AuBot.Data;
using AuBot.Dtos;
using AuBot.Models;
using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace AuBot.Services;

/// <summary>
/// Aü Bot Telegram botu (Hafta 8 – Efe &amp; Yılmaz).
/// 1) Inline Keyboard butonlarıyla Web sohbetindeki tüm seçenek akışını (Öğle/Akşam/Vejetaryen/Ertesi-Önceki Gün/Yardım)
///    ve "/" komutlarını sunar; buton tıklamalarında mesajı yerinde günceller (EditMessageText).
/// 2) Butonlarla yemek puanlama: puanlar "telegram:{chatId}" kullanıcısıyla Degerlendirmeler tablosuna kaydedilir.
/// 3) Günlük menü bildirimi aboneliği: abone olanlara her gün bildirim saatinde günün öğle menüsü gönderilir.
/// Token yoksa (User Secrets: Telegram:BotToken) bot sessizce kapalı kalır, web sitesi normal çalışır.
/// </summary>
public class TelegramBotServisi : BackgroundService
{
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
    public string? BotKullaniciAdi { get; private set; }
    public string? TelegramLink => string.IsNullOrWhiteSpace(BotKullaniciAdi) ? null : $"https://t.me/{BotKullaniciAdi}";
    public string BildirimSaati => _configuration["Telegram:BildirimSaati"] ?? "10:30";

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

            // Önceden tanımlı bir webhook varsa Long Polling çakışmasını önlemek için temizle
            await bot.DeleteWebhook(dropPendingUpdates: false, cancellationToken: stoppingToken);

            var ben = await bot.GetMe(stoppingToken);
            await bot.SetMyCommands(TelegramKlavyeYardimcisi.BotKomutlari, cancellationToken: stoppingToken);

            bot.OnMessage += MesajGeldiAsync;
            bot.OnUpdate += ButonaTiklandiAsync;
            bot.OnError += (ex, _) =>
            {
                _logger.LogError(ex, "Telegram hatası");
                return Task.CompletedTask;
            };

            _bot = bot;
            BotKullaniciAdi = ben.Username;
            _logger.LogInformation("Telegram botu çalışıyor: @{Kullanici}", ben.Username);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Telegram botu başlatılamadı (token doğru mu?).");
            return;
        }

        // Günlük bildirim zamanlayıcısı: her 30 saniyede saati kontrol et
        var bildirimSaati = BildirimSaati;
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
    /// Kullanıcı bota mesaj/komut yazdığında (/start, /menu, /ogle, /aksam, /vejetaryen, /yarin, /yardim, /abone, /iptal)
    /// ilgili menüyü Inline Keyboard butonlarıyla gönderir.
    /// </summary>
    private async Task MesajGeldiAsync(Message mesaj, UpdateType tur)
    {
        if (mesaj.Text is null) return;

        var kod = TelegramKlavyeYardimcisi.KomutuSecenegeCevir(mesaj.Text);
        await AdimiIsleVeGonderAsync(mesaj.Chat, kod, null, null, duzenlenecekMesajId: null);
    }

    /// <summary>
    /// Inline Keyboard butonuna tıklandığında çalışır ve aktif mesajı yerinde günceller (sohbet kirliliğini önler).
    /// </summary>
    private async Task ButonaTiklandiAsync(Update guncelleme)
    {
        if (guncelleme.CallbackQuery is not { Message: not null } tiklama) return;

        try
        {
            await _bot!.AnswerCallbackQuery(tiklama.Id);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "CallbackQuery yanıtlanırken uyarı oluştu.");
        }

        var (kod, tarih, ogun) = TelegramKlavyeYardimcisi.CallbackVerisiAyristir(tiklama.Data);
        await AdimiIsleVeGonderAsync(tiklama.Message.Chat, kod, tarih, ogun, tiklama.Message.MessageId);
    }

    private async Task AdimiIsleVeGonderAsync(
        Chat sohbet,
        string kod,
        DateOnly? tarih,
        OgunTuru? ogun,
        int? duzenlenecekMesajId)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AuBotDbContext>();

        // Abonelik butonları / komutları: durumu güncelle, bilgi ver, sonra bugünün menüsünü göster
        string? abonelikBilgisi = null;
        if (kod is TelegramKlavyeYardimcisi.AboneOlKodu or TelegramKlavyeYardimcisi.AbonelikIptalKodu)
        {
            var aktif = kod == TelegramKlavyeYardimcisi.AboneOlKodu;
            await AbonelikDegistirAsync(db, sohbet, aktif);
            abonelikBilgisi = aktif
                ? $"🔔 <b>Abone oldunuz!</b> Her gün saat <b>{BildirimSaati}</b>'da günün öğle menüsü size gönderilecek.\n\n"
                : "🔕 <b>Günlük menü bildirimi aboneliğiniz iptal edildi.</b>\n\n";
            kod = BotSecenekKodu.BugunOgle;
            tarih = null;
            ogun = null;
        }

        var botServisi = scope.ServiceProvider.GetRequiredService<BotServisi>();
        var yanit = await botServisi.AdimIsleAsync(
            new BotAdimIstegiDto { Secenek = kod, Tarih = tarih, Ogun = ogun },
            kullaniciId: $"telegram:{sohbet.Id}");

        var aboneMi = await db.TelegramAboneleri.AnyAsync(a => a.ChatId == sohbet.Id && a.Aktif);
        var metin = (abonelikBilgisi ?? string.Empty) + TelegramKlavyeYardimcisi.HtmlMetinOlustur(yanit);
        var klavye = TelegramKlavyeYardimcisi.InlineKlavyeOlustur(yanit, aboneMi);

        // Inline Keyboard tıklamasında mevcut mesajı yerinde güncelle; düzenlenemezse yeni mesaj gönder
        if (duzenlenecekMesajId.HasValue)
        {
            try
            {
                await _bot!.EditMessageText(
                    sohbet.Id,
                    duzenlenecekMesajId.Value,
                    metin,
                    parseMode: ParseMode.Html,
                    replyMarkup: klavye);
                return;
            }
            catch (ApiRequestException ex) when (ex.Message.Contains("message is not modified", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Telegram mesajı düzenlenemedi, yeni mesaj gönderiliyor.");
            }
        }

        await _bot!.SendMessage(sohbet.Id, metin, parseMode: ParseMode.Html, replyMarkup: klavye);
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
        var metin = "🔔 <b>Günaydın! Bugünün yemekhane menüsü:</b>\n\n" + TelegramKlavyeYardimcisi.HtmlMetinOlustur(yanit);
        var aboneler = await db.TelegramAboneleri.Where(a => a.Aktif).Select(a => a.ChatId).ToListAsync(ct);

        var gonderilen = 0;
        foreach (var chatId in aboneler)
        {
            try
            {
                await _bot.SendMessage(
                    chatId,
                    metin,
                    parseMode: ParseMode.Html,
                    replyMarkup: TelegramKlavyeYardimcisi.InlineKlavyeOlustur(yanit, aboneMi: true),
                    cancellationToken: ct);
                gonderilen++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Bildirim gönderilemedi: {ChatId}", chatId);
            }
        }

        return gonderilen;
    }
}
