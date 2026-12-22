using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AuBot.Pages.Sohbet;

/// <summary>
/// Seçenek/buton tabanlı Aü Bot etkileşimli web sohbet arayüzü.
/// İstemci tarafı (wwwroot/js/sohbet.js), JavaScript fetch API ile /api/bot/adim uç noktasına bağlanır.
/// </summary>
public class IndexModel : PageModel
{
    public string BugunIso { get; private set; } = string.Empty;

    public void OnGet()
    {
        BugunIso = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");
    }
}
