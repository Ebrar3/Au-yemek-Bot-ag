using AuBot.Data;
using AuBot.Dtos;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Controllers;

/// <summary>
/// Günlük yemekhane menüleri için tam CRUD (GET, POST, PUT, DELETE) Web API uç noktaları.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class MenulerController : ControllerBase
{
    private readonly AuBotDbContext _db;
    private readonly YemekPuanServisi _puanServisi;

    public MenulerController(AuBotDbContext db, YemekPuanServisi puanServisi)
    {
        _db = db;
        _puanServisi = puanServisi;
    }

    /// <summary>
    /// Menüleri tarih, tarih aralığı, ay/yıl ve öğün türüne göre filtreleyerek listeler.
    /// </summary>
    // GET: api/menuler?tarih=2026-11-16&ogun=Ogle
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<MenuDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<MenuDto>>> GetAll(
        [FromQuery] DateOnly? tarih,
        [FromQuery] DateOnly? baslangic,
        [FromQuery] DateOnly? bitis,
        [FromQuery] int? yil,
        [FromQuery] int? ay,
        [FromQuery] OgunTuru? ogun,
        [FromQuery] bool tatilDahil = true,
        [FromQuery] int adet = 100,
        CancellationToken ct = default)
    {
        if (adet is < 1 or > 200)
            adet = 100;

        var sorgu = _db.Menuler
            .AsNoTracking()
            .Include(m => m.MenuYemekleri.OrderBy(my => my.Sira))
                .ThenInclude(my => my.Yemek)
                    .ThenInclude(y => y!.Kategori)
            .AsQueryable();

        if (tarih.HasValue)
            sorgu = sorgu.Where(m => m.Tarih == tarih.Value);

        if (baslangic.HasValue)
            sorgu = sorgu.Where(m => m.Tarih >= baslangic.Value);

        if (bitis.HasValue)
            sorgu = sorgu.Where(m => m.Tarih <= bitis.Value);

        if (yil.HasValue)
            sorgu = sorgu.Where(m => m.Tarih.Year == yil.Value);

        if (ay.HasValue)
            sorgu = sorgu.Where(m => m.Tarih.Month == ay.Value);

        if (ogun.HasValue)
            sorgu = sorgu.Where(m => m.Ogun == ogun.Value);

        if (!tatilDahil)
            sorgu = sorgu.Where(m => !m.TatilMi);

        var menuler = await sorgu
            .OrderBy(m => m.Tarih)
            .ThenBy(m => m.Ogun)
            .Take(adet)
            .ToListAsync(ct);

        var puanSozlugu = await _puanServisi.TumOrtalamaPuanlariGetirAsync(ct);
        var sonuc = menuler.Select(m => DtoyaCevir(m, puanSozlugu)).ToList();

        return Ok(sonuc);
    }

    /// <summary>
    /// Bugünün tarihine ait Öğle, Akşam ve Vejetaryen menülerini döndürür.
    /// </summary>
    // GET: api/menuler/bugun
    [HttpGet("bugun")]
    [ProducesResponseType(typeof(IEnumerable<MenuDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<MenuDto>>> GetBugun(CancellationToken ct)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        var menuler = await _db.Menuler
            .AsNoTracking()
            .Include(m => m.MenuYemekleri.OrderBy(my => my.Sira))
                .ThenInclude(my => my.Yemek)
                    .ThenInclude(y => y!.Kategori)
            .Where(m => m.Tarih == bugun)
            .OrderBy(m => m.Ogun)
            .ToListAsync(ct);

        var puanSozlugu = await _puanServisi.TumOrtalamaPuanlariGetirAsync(ct);
        return Ok(menuler.Select(m => DtoyaCevir(m, puanSozlugu)).ToList());
    }

    /// <summary>
    /// Belirli bir menüyü kimliğine (ID) göre yemek detaylarıyla birlikte döndürür.
    /// </summary>
    // GET: api/menuler/5
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(MenuDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MenuDto>> GetById(int id, CancellationToken ct)
    {
        var menu = await _db.Menuler
            .AsNoTracking()
            .Include(m => m.MenuYemekleri.OrderBy(my => my.Sira))
                .ThenInclude(my => my.Yemek)
                    .ThenInclude(y => y!.Kategori)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (menu is null)
            return NotFound(new { Mesaj = "Menü bulunamadı." });

        var puanSozlugu = await _puanServisi.TumOrtalamaPuanlariGetirAsync(ct);
        return Ok(DtoyaCevir(menu, puanSozlugu));
    }

    /// <summary>
    /// Yeni bir günlük menü oluşturur. Aynı tarih ve öğün türünde menü varsa 409 Conflict döndürür.
    /// </summary>
    // POST: api/menuler
    [HttpPost]
    [ProducesResponseType(typeof(MenuDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MenuDto>> Create([FromBody] MenuOlusturDto dto, CancellationToken ct)
    {
        var ayniMenuVarMi = await _db.Menuler
            .AnyAsync(m => m.Tarih == dto.Tarih && m.Ogun == dto.Ogun, ct);

        if (ayniMenuVarMi)
        {
            return Conflict(new
            {
                Mesaj = $"{dto.Tarih:dd.MM.yyyy} tarihi için {MenuIslemleri.OgunAdi(dto.Ogun)} menüsü zaten kayıtlı."
            });
        }

        var (gecerli, hataMesaji, siraliYemekler) = await YemekleriDogrulaVeSiralaAsync(
            dto.TatilMi,
            dto.YemekIdler,
            ct);

        if (!gecerli)
            return BadRequest(new { Mesaj = hataMesaji });

        var yeniMenu = new Menu
        {
            Tarih = dto.Tarih,
            Ogun = dto.Ogun,
            TatilMi = dto.TatilMi,
            Aciklama = string.IsNullOrWhiteSpace(dto.Aciklama) ? null : dto.Aciklama.Trim(),
            ToplamKalori = dto.TatilMi
                ? null
                : dto.ToplamKalori ?? KaloriToplamiHesapla(siraliYemekler)
        };

        if (!dto.TatilMi)
        {
            MenuIslemleri.YemekleriEsitle(yeniMenu, siraliYemekler);
        }

        _db.Menuler.Add(yeniMenu);
        await _db.SaveChangesAsync(ct);

        var puanSozlugu = await _puanServisi.TumOrtalamaPuanlariGetirAsync(ct);
        var sonucDto = DtoyaCevir(yeniMenu, puanSozlugu);

        return CreatedAtAction(nameof(GetById), new { id = yeniMenu.Id }, sonucDto);
    }

    /// <summary>
    /// Mevcut bir menünün tarih, öğün, tatil bilgisi ve yemek listesini tamamen günceller.
    /// </summary>
    // PUT: api/menuler/5
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(MenuDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MenuDto>> Update(int id, [FromBody] MenuGuncelleDto dto, CancellationToken ct)
    {
        var menu = await _db.Menuler
            .Include(m => m.MenuYemekleri)
                .ThenInclude(my => my.Yemek)
                    .ThenInclude(y => y!.Kategori)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

        if (menu is null)
            return NotFound(new { Mesaj = "Menü bulunamadı." });

        var cakisanVarMi = await _db.Menuler
            .AnyAsync(m => m.Id != id && m.Tarih == dto.Tarih && m.Ogun == dto.Ogun, ct);

        if (cakisanVarMi)
        {
            return Conflict(new
            {
                Mesaj = $"{dto.Tarih:dd.MM.yyyy} tarihi için {MenuIslemleri.OgunAdi(dto.Ogun)} menüsü zaten mevcut."
            });
        }

        var (gecerli, hataMesaji, siraliYemekler) = await YemekleriDogrulaVeSiralaAsync(
            dto.TatilMi,
            dto.YemekIdler,
            ct);

        if (!gecerli)
            return BadRequest(new { Mesaj = hataMesaji });

        menu.Tarih = dto.Tarih;
        menu.Ogun = dto.Ogun;
        menu.TatilMi = dto.TatilMi;
        menu.Aciklama = string.IsNullOrWhiteSpace(dto.Aciklama) ? null : dto.Aciklama.Trim();

        if (dto.TatilMi)
        {
            menu.MenuYemekleri.Clear();
            menu.ToplamKalori = null;
        }
        else
        {
            MenuIslemleri.YemekleriEsitle(menu, siraliYemekler);
            menu.ToplamKalori = dto.ToplamKalori ?? KaloriToplamiHesapla(siraliYemekler);
        }

        await _db.SaveChangesAsync(ct);

        var puanSozlugu = await _puanServisi.TumOrtalamaPuanlariGetirAsync(ct);
        return Ok(DtoyaCevir(menu, puanSozlugu));
    }

    /// <summary>
    /// Belirtilen menüyü ve ilişkili menü-yemek bağlantılarını kalıcı olarak siler.
    /// </summary>
    // DELETE: api/menuler/5
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var menu = await _db.Menuler.FindAsync(new object[] { id }, ct);
        if (menu is null)
            return NotFound(new { Mesaj = "Menü bulunamadı." });

        _db.Menuler.Remove(menu);
        await _db.SaveChangesAsync(ct);

        return NoContent();
    }

    private async Task<(bool Gecerli, string? HataMesaji, List<Yemek> Yemekler)> YemekleriDogrulaVeSiralaAsync(
        bool tatilMi,
        IReadOnlyCollection<int>? yemekIdler,
        CancellationToken ct)
    {
        if (tatilMi)
            return (true, null, new List<Yemek>());

        var tekilIdler = (yemekIdler ?? Array.Empty<int>())
            .Where(id => id > 0)
            .Distinct()
            .ToList();

        if (tekilIdler.Count == 0)
            return (false, "Tatil olmayan bir menüde en az bir geçerli yemek kimliği (YemekIdler) belirtilmelidir.", new List<Yemek>());

        var bulunanlar = await _db.Yemekler
            .Include(y => y.Kategori)
            .Where(y => tekilIdler.Contains(y.Id))
            .ToDictionaryAsync(y => y.Id, ct);

        var eksikIdler = tekilIdler.Where(id => !bulunanlar.ContainsKey(id)).ToList();
        if (eksikIdler.Count > 0)
        {
            return (false, $"Belirtilen yemek kimlikleri bulunamadı: {string.Join(", ", eksikIdler)}", new List<Yemek>());
        }

        var sirali = tekilIdler.Select(id => bulunanlar[id]).ToList();
        return (true, null, sirali);
    }

    private static int? KaloriToplamiHesapla(IReadOnlyCollection<Yemek> yemekler)
    {
        if (!yemekler.Any(y => y.Kalori.HasValue))
            return null;

        return yemekler.Sum(y => y.Kalori ?? 0);
    }

    private static MenuDto DtoyaCevir(
        Menu menu,
        IReadOnlyDictionary<int, (double Ortalama, int Sayi)> puanSozlugu)
    {
        var yemekler = menu.MenuYemekleri
            .OrderBy(my => my.Sira)
            .Select(my =>
            {
                var puanVar = puanSozlugu.TryGetValue(my.YemekId, out var p);
                return new MenuYemekDto(
                    my.YemekId,
                    my.Yemek?.Ad ?? $"Yemek #{my.YemekId}",
                    my.Yemek?.KategoriId,
                    my.Yemek?.Kategori?.Ad ?? "Diğer",
                    my.Yemek?.Kalori,
                    my.Sira,
                    puanVar ? p.Ortalama : null,
                    puanVar ? p.Sayi : 0);
            })
            .ToList();

        return new MenuDto(
            menu.Id,
            menu.Tarih,
            menu.Ogun,
            MenuIslemleri.OgunAdi(menu.Ogun),
            menu.ToplamKalori,
            menu.TatilMi,
            menu.Aciklama,
            menu.MenuYuklemeId,
            yemekler);
    }
}
