using AuBot.Data;
using AuBot.Dtos;
using AuBot.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Controllers;

/// <summary>
/// Yemek havuzu, kategori listesi, ortalama puanlar ve en beğenilen/en az beğenilen yemek sıralamaları için Web API uç noktaları.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class YemeklerController : ControllerBase
{
    private readonly AuBotDbContext _db;
    private readonly YemekPuanServisi _puanServisi;

    public YemeklerController(AuBotDbContext db, YemekPuanServisi puanServisi)
    {
        _db = db;
        _puanServisi = puanServisi;
    }

    /// <summary>
    /// Yemekleri kategori, arama metni ve sıralama ölçütüne göre onaylı ortalama puanlarıyla listeler.
    /// </summary>
    // GET: api/yemekler?kategoriId=2&ara=kofte&siralama=puan_azalan
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<YemekOzetDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<YemekOzetDto>>> GetAll(
        [FromQuery] int? kategoriId,
        [FromQuery] string? ara,
        [FromQuery] string? siralama,
        CancellationToken ct)
    {
        var sorgu = _db.Yemekler
            .AsNoTracking()
            .Include(y => y.Kategori)
            .AsQueryable();

        if (kategoriId.HasValue)
            sorgu = sorgu.Where(y => y.KategoriId == kategoriId.Value);

        if (!string.IsNullOrWhiteSpace(ara))
        {
            var aranan = MetinYardimcisi.AramaAdiOlustur(ara);
            sorgu = sorgu.Where(y => y.Ad.Contains(ara.Trim()) || y.AramaAdi.Contains(aranan));
        }

        var yemekler = await sorgu.ToListAsync(ct);
        var puanSozlugu = await _puanServisi.TumOrtalamaPuanlariGetirAsync(ct);

        var sonuc = yemekler.Select(y =>
        {
            var puanVar = puanSozlugu.TryGetValue(y.Id, out var p);
            return new YemekOzetDto(
                y.Id,
                y.Ad,
                y.KategoriId,
                y.Kategori?.Ad ?? "Diğer",
                y.Kalori,
                puanVar ? p.Ortalama : null,
                puanVar ? p.Sayi : 0);
        });

        sonuc = siralama?.ToLowerInvariant() switch
        {
            "puan_azalan" => sonuc.OrderByDescending(x => x.OrtalamaPuan ?? -1).ThenByDescending(x => x.DegerlendirmeSayisi).ThenBy(x => x.Ad),
            "puan_artan" => sonuc.OrderBy(x => x.OrtalamaPuan ?? double.MaxValue).ThenByDescending(x => x.DegerlendirmeSayisi).ThenBy(x => x.Ad),
            "kalori_artan" => sonuc.OrderBy(x => x.Kalori ?? int.MaxValue).ThenBy(x => x.Ad),
            "kalori_azalan" => sonuc.OrderByDescending(x => x.Kalori ?? -1).ThenBy(x => x.Ad),
            _ => sonuc.OrderBy(x => x.Ad)
        };

        return Ok(sonuc.ToList());
    }

    /// <summary>
    /// Belirli bir yemeğin detay bilgisini, ortalama puanını, yıldız dağılımını ve son onaylı yorumlarını döndürür.
    /// </summary>
    // GET: api/yemekler/5
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(YemekDetayDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<YemekDetayDto>> GetById(int id, CancellationToken ct)
    {
        var yemek = await _db.Yemekler
            .AsNoTracking()
            .Include(y => y.Kategori)
            .FirstOrDefaultAsync(y => y.Id == id, ct);

        if (yemek is null)
            return NotFound(new { Mesaj = "Yemek bulunamadı." });

        var (ortalama, sayi, dagilim) = await _puanServisi.YemekPuanDetayGetirAsync(id, ct);

        var sonYorumKayitlari = await _db.Degerlendirmeler
            .AsNoTracking()
            .Include(d => d.Menu)
            .Where(d => d.YemekId == id && d.Onaylandi)
            .OrderByDescending(d => d.Tarih)
            .ThenByDescending(d => d.Id)
            .Take(20)
            .ToListAsync(ct);

        var sonYorumlar = sonYorumKayitlari
            .Select(d => new DegerlendirmeDto(
                d.Id,
                d.KullaniciId,
                d.MenuId,
                d.Menu?.Tarih,
                d.Menu?.Ogun,
                d.Menu != null ? MenuIslemleri.OgunAdi(d.Menu.Ogun) : null,
                d.YemekId,
                yemek.Ad,
                d.Puan,
                d.Yorum,
                d.Tarih,
                d.Onaylandi))
            .ToList();

        var dto = new YemekDetayDto(
            yemek.Id,
            yemek.Ad,
            yemek.AramaAdi,
            yemek.KategoriId,
            yemek.Kategori?.Ad ?? "Diğer",
            yemek.Kalori,
            ortalama,
            sayi,
            dagilim,
            sonYorumlar);

        return Ok(dto);
    }

    /// <summary>
    /// Onaylı öğrenci puanlarına göre en beğenilen ve en az beğenilen yemek listelerini döndürür.
    /// </summary>
    // GET: api/yemekler/siralama?kategoriId=2&adet=10&minOy=1
    [HttpGet("siralama")]
    [ProducesResponseType(typeof(YemekSiralamaSonucDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<YemekSiralamaSonucDto>> GetSiralama(
        [FromQuery] int? kategoriId,
        [FromQuery] int adet = 10,
        [FromQuery] int minOy = 1,
        CancellationToken ct = default)
    {
        if (adet is < 1 or > 50) adet = 10;
        if (minOy < 1) minOy = 1;

        var (enBegenilenler, enAzBegenilenler, _, ozet) =
            await _puanServisi.SiralamalariGetirAsync(kategoriId, adet, minOy, ct);

        static YemekOzetDto Esle(YemekPuanOzeti x) => new(
            x.YemekId,
            x.YemekAdi,
            x.KategoriId,
            x.KategoriAdi,
            x.Kalori,
            x.OrtalamaPuan,
            x.DegerlendirmeSayisi);

        var sonuc = new YemekSiralamaSonucDto(
            ozet.DegerlendirilenYemekSayisi,
            ozet.ToplamOnayliDegerlendirme,
            ozet.GenelOrtalamaPuan,
            enBegenilenler.Select(Esle).ToList(),
            enAzBegenilenler.Select(Esle).ToList());

        return Ok(sonuc);
    }

    /// <summary>
    /// Yemek kategorilerini sıra numarasına göre yemek sayılarıyla birlikte döndürür.
    /// </summary>
    // GET: api/yemekler/kategoriler
    [HttpGet("kategoriler")]
    [ProducesResponseType(typeof(IEnumerable<KategoriOzetDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<KategoriOzetDto>>> GetKategoriler(CancellationToken ct)
    {
        var kategoriler = await _db.Kategoriler
            .AsNoTracking()
            .OrderBy(k => k.Sira ?? 99)
            .ThenBy(k => k.Ad)
            .Select(k => new KategoriOzetDto(
                k.Id,
                k.Ad,
                k.Sira,
                k.Yemekler.Count))
            .ToListAsync(ct);

        return Ok(kategoriler);
    }
}
