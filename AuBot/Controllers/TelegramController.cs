using AuBot.Data;
using AuBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Controllers;

/// <summary>
/// Telegram botunun durumu ve günlük menü bildiriminin sunumda elle tetiklenmesi için uç noktalar.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class TelegramController : ControllerBase
{
    private readonly TelegramBotServisi _telegram;
    private readonly AuBotDbContext _db;

    public TelegramController(TelegramBotServisi telegram, AuBotDbContext db)
    {
        _telegram = telegram;
        _db = db;
    }

    /// <summary>
    /// Telegram botunun çalışıp çalışmadığını ve aktif abone sayısını döndürür.
    /// </summary>
    // GET: api/telegram/durum
    [HttpGet("durum")]
    public async Task<IActionResult> Durum() => Ok(new
    {
        botAktif = _telegram.AktifMi,
        aktifAboneSayisi = await _db.TelegramAboneleri.CountAsync(a => a.Aktif)
    });

    /// <summary>
    /// Günlük menü bildirimini beklemeden hemen tüm abonelere gönderir (yalnızca Yönetici).
    /// </summary>
    // POST: api/telegram/bildirim-gonder
    [HttpPost("bildirim-gonder")]
    [Authorize(Roles = "Yonetici")]
    public async Task<IActionResult> BildirimGonder(CancellationToken ct)
    {
        var gonderilen = await _telegram.GunlukBildirimGonderAsync(ct);
        return Ok(new { gonderilenKisiSayisi = gonderilen });
    }
}
