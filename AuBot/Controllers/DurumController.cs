using AuBot.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Controllers;

/// <summary>
/// Aü Bot Web API sağlık kontrolü ve genel veritabanı özet uç noktası.
/// Swagger UI üzerinden API bağlantısını ve canlı veri sayılarını doğrulamak için kullanılır.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class DurumController : ControllerBase
{
    private readonly AuBotDbContext _context;

    public DurumController(AuBotDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// API servisinin çalışma durumunu ve veritabanındaki güncel kayıt sayılarını döndürür.
    /// </summary>
    /// <returns>Sistem durumu ve temel istatistikler.</returns>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetirAsync()
    {
        var ozet = new
        {
            uygulama = "AÜ Yemekhane Asistanı (Aü Bot) Web API",
            surum = "v1",
            durum = "Aktif",
            sunucuZamani = DateTime.Now,
            istatistikler = new
            {
                toplamMenu = await _context.Menuler.CountAsync(),
                toplamYemek = await _context.Yemekler.CountAsync(),
                toplamKategori = await _context.Kategoriler.CountAsync(),
                toplamDegerlendirme = await _context.Degerlendirmeler.CountAsync(),
                onayliDegerlendirme = await _context.Degerlendirmeler.CountAsync(d => d.Onaylandi)
            }
        };

        return Ok(ozet);
    }
}
