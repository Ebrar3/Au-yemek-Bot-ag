using AuBot.Dtos;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Mvc;

namespace AuBot.Controllers;

/// <summary>
/// Seçenek/buton tabanlı Aü Bot sohbet akışı için Web API uç noktaları (/api/bot/adim).
/// Web sohbet arayüzü (JavaScript fetch) ve mobil/harici istemciler bu denetleyici üzerinden ilerler.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class BotController : ControllerBase
{
    private readonly BotServisi _botServisi;

    public BotController(BotServisi botServisi)
    {
        _botServisi = botServisi;
    }

    /// <summary>
    /// GET sorgu parametreleriyle botun bir sonraki adımını döndürür.
    /// Varsayılan açılışta (parametre verilmezse) bugünün Öğle menüsünü ve seçenek butonlarını getirir.
    /// </summary>
    // GET: api/bot/adim?secenek=bugun_ogle&tarih=2026-11-10&ogun=Ogle
    [HttpGet("adim")]
    [ProducesResponseType(typeof(BotAdimYanitDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BotAdimYanitDto>> GetAdim(
        [FromQuery] string? secenek = BotSecenekKodu.BugunOgle,
        [FromQuery] DateOnly? tarih = null,
        [FromQuery] OgunTuru? ogun = null,
        CancellationToken ct = default)
    {
        var istek = new BotAdimIstegiDto
        {
            Secenek = secenek,
            Tarih = tarih,
            Ogun = ogun
        };

        var yanit = await _botServisi.AdimIsleAsync(istek, GirisYapanKullanici(), ct);
        return Ok(yanit);
    }

    /// <summary>
    /// JSON gövdesiyle (JavaScript fetch POST) botun bir sonraki adımını işler.
    /// </summary>
    // POST: api/bot/adim
    [HttpPost("adim")]
    [ProducesResponseType(typeof(BotAdimYanitDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<BotAdimYanitDto>> PostAdim(
        [FromBody] BotAdimIstegiDto? istek,
        CancellationToken ct = default)
    {
        var yanit = await _botServisi.AdimIsleAsync(istek, GirisYapanKullanici(), ct);
        return Ok(yanit);
    }

    /// <summary>
    /// Hızlı puanlama için giriş yapmış kullanıcının adı (e-posta). Giriş yoksa null.
    /// </summary>
    private string? GirisYapanKullanici() =>
        User.Identity?.IsAuthenticated == true ? User.Identity.Name : null;
}
