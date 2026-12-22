using AuBot.Data;
using AuBot.Dtos;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Controllers;

/// <summary>
/// Telegram botunun çalışma durumu, Inline Keyboard akış önizlemesi ve
/// günlük menü bildiriminin elle tetiklenmesi için Web API uç noktaları.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class TelegramController : ControllerBase
{
    private readonly TelegramBotServisi _telegram;
    private readonly BotServisi _botServisi;
    private readonly AuBotDbContext _db;

    public TelegramController(
        TelegramBotServisi telegram,
        BotServisi botServisi,
        AuBotDbContext db)
    {
        _telegram = telegram;
        _botServisi = botServisi;
        _db = db;
    }

    /// <summary>
    /// Telegram botunun aktiflik durumunu, kullanıcı adını, komut listesini ve aktif abone sayısını döndürür.
    /// </summary>
    // GET: api/telegram/durum
    [HttpGet("durum")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Durum(CancellationToken ct) => Ok(new
    {
        botAktif = _telegram.AktifMi,
        botKullaniciAdi = _telegram.BotKullaniciAdi,
        telegramLink = _telegram.TelegramLink,
        bildirimSaati = _telegram.BildirimSaati,
        aktifAboneSayisi = await _db.TelegramAboneleri.CountAsync(a => a.Aktif, ct),
        desteklenenKomutlar = TelegramKlavyeYardimcisi.BotKomutlari.Select(k => new
        {
            komut = "/" + k.Command,
            aciklama = k.Description
        })
    });

    /// <summary>
    /// Verilen seçenek ve tarih/öğün için Telegram'da gösterilecek HTML mesajı ve Inline Keyboard buton düzenini önizler.
    /// Canlı Telegram token'ı olmadan Swagger üzerinden Inline Keyboard akışını doğrulamak için kullanılır.
    /// </summary>
    // GET: api/telegram/klavye-onizleme?secenek=bugun_ogle&tarih=2026-12-21&ogun=Ogle&aboneMi=false
    [HttpGet("klavye-onizleme")]
    [ProducesResponseType(typeof(TelegramKlavyeOnizlemeDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TelegramKlavyeOnizlemeDto>> KlavyeOnizleme(
        [FromQuery] string? secenek = BotSecenekKodu.BugunOgle,
        [FromQuery] DateOnly? tarih = null,
        [FromQuery] OgunTuru? ogun = null,
        [FromQuery] bool aboneMi = false,
        CancellationToken ct = default)
    {
        var yanit = await _botServisi.AdimIsleAsync(
            new BotAdimIstegiDto { Secenek = secenek, Tarih = tarih, Ogun = ogun },
            kullaniciId: "telegram:onizleme",
            ct: ct);

        return Ok(TelegramKlavyeYardimcisi.KlavyeOnizlemeOlustur(yanit, aboneMi));
    }

    /// <summary>
    /// Günlük menü bildirimini beklemeden hemen tüm abonelere gönderir (yalnızca Yönetici).
    /// </summary>
    // POST: api/telegram/bildirim-gonder
    [HttpPost("bildirim-gonder")]
    [Authorize(Roles = "Yonetici")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> BildirimGonder(CancellationToken ct)
    {
        var gonderilen = await _telegram.GunlukBildirimGonderAsync(ct);
        return Ok(new { gonderilenKisiSayisi = gonderilen });
    }
}
