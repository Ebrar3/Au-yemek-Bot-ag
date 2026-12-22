using System.ComponentModel.DataAnnotations;

namespace AuBot.Models;

/// <summary>
/// Telegram botundan "🔔 Günlük Menü Bildirimi" aboneliğini açan sohbetler.
/// Her sabah bildirim saatinde bu kişilere günün öğle menüsü gönderilir.
/// </summary>
public class TelegramAbone
{
    public int Id { get; set; }

    [Display(Name = "Telegram Sohbet No")]
    public long ChatId { get; set; }

    [StringLength(100)]
    [Display(Name = "Ad")]
    public string? Ad { get; set; }

    [Display(Name = "Aktif")]
    public bool Aktif { get; set; } = true;

    [Display(Name = "Kayıt Tarihi")]
    public DateTime KayitTarihi { get; set; } = DateTime.Now;
}
