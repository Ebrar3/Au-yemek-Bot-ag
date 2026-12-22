using AuBot.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AuBot.Pages.Sohbet;

/// <summary>
/// Seçenek/buton tabanlı Aü Bot etkileşimli web sohbet arayüzü.
/// İstemci tarafı (wwwroot/js/sohbet.js), JavaScript fetch API ile /api/bot/adim uç noktasına bağlanır.
/// </summary>
public class IndexModel : PageModel
{
    private readonly TelegramBotServisi _telegramBot;

    public IndexModel(TelegramBotServisi telegramBot)
    {
        _telegramBot = telegramBot;
    }

    public string BugunIso { get; private set; } = string.Empty;
    public bool TelegramAktifMi { get; private set; }
    public string? TelegramKullaniciAdi { get; private set; }
    public string? TelegramLink { get; private set; }

    public void OnGet()
    {
        BugunIso = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");
        TelegramAktifMi = _telegramBot.AktifMi;
        TelegramKullaniciAdi = _telegramBot.BotKullaniciAdi;
        TelegramLink = _telegramBot.TelegramLink;
    }
}
