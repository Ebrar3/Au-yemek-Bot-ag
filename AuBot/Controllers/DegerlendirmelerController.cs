using AuBot.Data;
using AuBot.Dtos;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Controllers;

/// <summary>
/// Yemek değerlendirmeleri (1–5 puan ve yorum) için okuma, puanlama, güncelleme ve silme Web API uç noktaları.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class DegerlendirmelerController : ControllerBase
{
    private readonly AuBotDbContext _db;
    private readonly YemekPuanServisi _puanServisi;

    public DegerlendirmelerController(AuBotDbContext db, YemekPuanServisi puanServisi)
    {
        _db = db;
        _puanServisi = puanServisi;
    }

    /// <summary>
    /// Değerlendirmeleri yemek ve/veya menü kimliğine göre filtreleyerek listeler.
    /// </summary>
    // GET: api/degerlendirmeler?yemekId=1&menuId=5&sadeceOnaylilar=true
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<DegerlendirmeDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<DegerlendirmeDto>>> GetAll(
        [FromQuery] int? yemekId,
        [FromQuery] int? menuId,
        [FromQuery] bool sadeceOnaylilar = true,
        CancellationToken ct = default)
    {
        var sorgu = _db.Degerlendirmeler
            .AsNoTracking()
            .Include(d => d.Yemek)
            .Include(d => d.Menu)
            .AsQueryable();

        if (yemekId.HasValue)
            sorgu = sorgu.Where(d => d.YemekId == yemekId.Value);

        if (menuId.HasValue)
            sorgu = sorgu.Where(d => d.MenuId == menuId.Value);

        if (sadeceOnaylilar || !User.IsInRole("Yonetici"))
            sorgu = sorgu.Where(d => d.Onaylandi);

        var kayitlar = await sorgu
            .OrderByDescending(d => d.Tarih)
            .ThenByDescending(d => d.Id)
            .Take(100)
            .ToListAsync(ct);

        var liste = kayitlar.Select(DtoyaCevir).ToList();

        return Ok(liste);
    }

    /// <summary>
    /// Tekil değerlendirme kaydını kimliğine göre döndürür.
    /// </summary>
    // GET: api/degerlendirmeler/5
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(DegerlendirmeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DegerlendirmeDto>> GetById(int id, CancellationToken ct)
    {
        var d = await _db.Degerlendirmeler
            .AsNoTracking()
            .Include(x => x.Yemek)
            .Include(x => x.Menu)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (d is null)
            return NotFound(new { Mesaj = "Değerlendirme bulunamadı." });

        if (!d.Onaylandi && !User.IsInRole("Yonetici"))
            return NotFound(new { Mesaj = "Değerlendirme bulunamadı." });

        return Ok(DtoyaCevir(d));
    }

    /// <summary>
    /// Belirli bir yemeğin onaylı ortalama puanını, toplam oy sayısını ve 1–5 puan dağılımını döndürür.
    /// </summary>
    // GET: api/degerlendirmeler/yemek/1/ozet
    [HttpGet("yemek/{yemekId:int}/ozet")]
    [ProducesResponseType(typeof(YemekPuanOzetiDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<YemekPuanOzetiDto>> GetYemekOzeti(int yemekId, CancellationToken ct)
    {
        var yemek = await _db.Yemekler
            .AsNoTracking()
            .FirstOrDefaultAsync(y => y.Id == yemekId, ct);

        if (yemek is null)
            return NotFound(new { Mesaj = "Yemek bulunamadı." });

        var (ortalama, sayi, dagilim) = await _puanServisi.YemekPuanDetayGetirAsync(yemekId, ct);

        return Ok(new YemekPuanOzetiDto(
            yemek.Id,
            yemek.Ad,
            ortalama,
            sayi,
            dagilim));
    }

    /// <summary>
    /// Bir menüdeki yemeğe 1–5 arası puan ve isteğe bağlı yorum ekler.
    /// </summary>
    // POST: api/degerlendirmeler
    [HttpPost]
    [ProducesResponseType(typeof(DegerlendirmeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DegerlendirmeDto>> Create([FromBody] DegerlendirmeOlusturDto dto, CancellationToken ct)
    {
        var menu = await _db.Menuler
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == dto.MenuId, ct);
        if (menu is null)
            return NotFound(new { Mesaj = "Belirtilen menü bulunamadı." });

        if (menu.TatilMi)
            return BadRequest(new { Mesaj = "Tatil / hizmet dışı menüler için puanlama yapılamaz." });

        var yemek = await _db.Yemekler
            .AsNoTracking()
            .FirstOrDefaultAsync(y => y.Id == dto.YemekId, ct);
        if (yemek is null)
            return NotFound(new { Mesaj = "Belirtilen yemek bulunamadı." });

        var menudeVarMi = await _db.MenuYemekleri
            .AnyAsync(my => my.MenuId == dto.MenuId && my.YemekId == dto.YemekId, ct);
        if (!menudeVarMi)
            return BadRequest(new { Mesaj = "Seçilen yemek belirtilen menüde yer almıyor." });

        var kullanici = User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(User.Identity.Name)
            ? User.Identity.Name
            : (!string.IsNullOrWhiteSpace(dto.KullaniciId) ? dto.KullaniciId.Trim() : "api-ogrenci@aubot.edu.tr");

        var ayniOyVarMi = await _db.Degerlendirmeler.AnyAsync(
            d => d.MenuId == dto.MenuId && d.YemekId == dto.YemekId && d.KullaniciId == kullanici,
            ct);
        if (ayniOyVarMi)
            return Conflict(new { Mesaj = "Bu menüdeki bu yemeği daha önce değerlendirdiniz. Güncellemek için PUT uç noktasını kullanın." });

        var kayit = new Degerlendirme
        {
            KullaniciId = kullanici,
            MenuId = dto.MenuId,
            YemekId = dto.YemekId,
            Puan = dto.Puan,
            Yorum = string.IsNullOrWhiteSpace(dto.Yorum) ? null : dto.Yorum.Trim(),
            Tarih = DateTime.Now,
            Onaylandi = true
        };

        _db.Degerlendirmeler.Add(kayit);
        await _db.SaveChangesAsync(ct);

        var sonuc = new DegerlendirmeDto(
            kayit.Id,
            kayit.KullaniciId,
            kayit.MenuId,
            menu.Tarih,
            menu.Ogun,
            MenuIslemleri.OgunAdi(menu.Ogun),
            kayit.YemekId,
            yemek.Ad,
            kayit.Puan,
            kayit.Yorum,
            kayit.Tarih,
            kayit.Onaylandi);

        return CreatedAtAction(nameof(GetById), new { id = kayit.Id }, sonuc);
    }

    /// <summary>
    /// Mevcut bir değerlendirmenin puanını ve yorumunu günceller.
    /// </summary>
    // PUT: api/degerlendirmeler/5
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(DegerlendirmeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DegerlendirmeDto>> Update(int id, [FromBody] DegerlendirmeGuncelleDto dto, CancellationToken ct)
    {
        var kayit = await _db.Degerlendirmeler
            .Include(d => d.Yemek)
            .Include(d => d.Menu)
            .FirstOrDefaultAsync(d => d.Id == id, ct);

        if (kayit is null)
            return NotFound(new { Mesaj = "Değerlendirme bulunamadı." });

        if (User.Identity?.IsAuthenticated == true
            && !User.IsInRole("Yonetici")
            && !string.Equals(kayit.KullaniciId, User.Identity.Name, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        kayit.Puan = dto.Puan;
        kayit.Yorum = string.IsNullOrWhiteSpace(dto.Yorum) ? null : dto.Yorum.Trim();
        kayit.Tarih = DateTime.Now;
        await _db.SaveChangesAsync(ct);

        return Ok(DtoyaCevir(kayit));
    }

    /// <summary>
    /// Belirtilen değerlendirme kaydını siler.
    /// </summary>
    // DELETE: api/degerlendirmeler/5
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var kayit = await _db.Degerlendirmeler.FindAsync(new object[] { id }, ct);
        if (kayit is null)
            return NotFound(new { Mesaj = "Değerlendirme bulunamadı." });

        if (User.Identity?.IsAuthenticated == true
            && !User.IsInRole("Yonetici")
            && !string.Equals(kayit.KullaniciId, User.Identity.Name, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        _db.Degerlendirmeler.Remove(kayit);
        await _db.SaveChangesAsync(ct);

        return NoContent();
    }

    private static DegerlendirmeDto DtoyaCevir(Degerlendirme d) => new(
        d.Id,
        d.KullaniciId,
        d.MenuId,
        d.Menu?.Tarih,
        d.Menu?.Ogun,
        d.Menu != null ? MenuIslemleri.OgunAdi(d.Menu.Ogun) : null,
        d.YemekId,
        d.Yemek?.Ad ?? $"Yemek #{d.YemekId}",
        d.Puan,
        d.Yorum,
        d.Tarih,
        d.Onaylandi);
}
