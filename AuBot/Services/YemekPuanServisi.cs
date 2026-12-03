using AuBot.Data;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Services;

/// <summary>
/// Bir yemeğin onaylı öğrenci değerlendirmelerinden hesaplanan ortalama puan ve oy özeti.
/// </summary>
public record YemekPuanOzeti(
    int YemekId,
    string YemekAdi,
    int? KategoriId,
    string KategoriAdi,
    int? Kalori,
    double OrtalamaPuan,
    int DegerlendirmeSayisi,
    int BesYildizSayisi,
    int BirYildizSayisi);

/// <summary>
/// Sistemdeki tüm onaylı değerlendirmelerin genel istatistik özeti.
/// </summary>
public record PuanIstatistikOzeti(
    int DegerlendirilenYemekSayisi,
    int ToplamOnayliDegerlendirme,
    double GenelOrtalamaPuan,
    YemekPuanOzeti? EnYuksekYemek,
    YemekPuanOzeti? EnDusukYemek);

/// <summary>
/// Yemeklerin onaylı öğrenci puanlarından ortalama puan hesaplama,
/// en beğenilen ve en az beğenilen yemek sıralamalarını üretme servisi.
/// </summary>
public class YemekPuanServisi
{
    private readonly AuBotDbContext _db;

    public YemekPuanServisi(AuBotDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Onaylı değerlendirmesi bulunan tüm yemeklerin (Ortalama, OySayisi) sözlüğünü döndürür.
    /// </summary>
    public async Task<Dictionary<int, (double Ortalama, int Sayi)>> TumOrtalamaPuanlariGetirAsync(
        CancellationToken ct = default)
    {
        var ozetler = await _db.Degerlendirmeler
            .AsNoTracking()
            .Where(d => d.Onaylandi)
            .GroupBy(d => d.YemekId)
            .Select(g => new
            {
                YemekId = g.Key,
                Ortalama = g.Average(x => (double)x.Puan),
                Sayi = g.Count()
            })
            .ToListAsync(ct);

        return ozetler.ToDictionary(
            x => x.YemekId,
            x => (Math.Round(x.Ortalama, 2), x.Sayi));
    }

    /// <summary>
    /// Tek bir yemeğin onaylı ortalama puanını, oy sayısını ve 1–5 yıldız dağılımını döndürür.
    /// </summary>
    public async Task<(double? Ortalama, int Sayi, Dictionary<int, int> PuanDagilimi)> YemekPuanDetayGetirAsync(
        int yemekId,
        CancellationToken ct = default)
    {
        var puanlar = await _db.Degerlendirmeler
            .AsNoTracking()
            .Where(d => d.YemekId == yemekId && d.Onaylandi)
            .Select(d => d.Puan)
            .ToListAsync(ct);

        var dagilim = new Dictionary<int, int>
        {
            [5] = 0,
            [4] = 0,
            [3] = 0,
            [2] = 0,
            [1] = 0
        };

        foreach (var p in puanlar)
        {
            if (dagilim.ContainsKey(p))
                dagilim[p]++;
        }

        if (puanlar.Count == 0)
            return (null, 0, dagilim);

        return (Math.Round(puanlar.Average(), 2), puanlar.Count, dagilim);
    }

    /// <summary>
    /// Belirtilen kategori ve minimum oy filtresine göre puanlı yemeklerin özet listesini döndürür.
    /// </summary>
    public async Task<List<YemekPuanOzeti>> PuanliYemekleriGetirAsync(
        int? kategoriId = null,
        int minOySayisi = 1,
        CancellationToken ct = default)
    {
        if (minOySayisi < 1)
            minOySayisi = 1;

        var sorgu = _db.Degerlendirmeler
            .AsNoTracking()
            .Where(d => d.Onaylandi);

        if (kategoriId.HasValue)
        {
            sorgu = sorgu.Where(d => d.Yemek != null && d.Yemek.KategoriId == kategoriId.Value);
        }

        var gruplar = await sorgu
            .GroupBy(d => d.YemekId)
            .Select(g => new
            {
                YemekId = g.Key,
                Ortalama = g.Average(x => (double)x.Puan),
                Sayi = g.Count(),
                BesYildiz = g.Count(x => x.Puan == 5),
                BirYildiz = g.Count(x => x.Puan == 1)
            })
            .Where(x => x.Sayi >= minOySayisi)
            .ToListAsync(ct);

        if (gruplar.Count == 0)
            return new List<YemekPuanOzeti>();

        var yemekIdler = gruplar.Select(g => g.YemekId).ToList();
        var yemekSozluk = await _db.Yemekler
            .AsNoTracking()
            .Include(y => y.Kategori)
            .Where(y => yemekIdler.Contains(y.Id))
            .ToDictionaryAsync(y => y.Id, ct);

        var sonuc = new List<YemekPuanOzeti>(gruplar.Count);
        foreach (var g in gruplar)
        {
            if (!yemekSozluk.TryGetValue(g.YemekId, out var yemek))
                continue;

            sonuc.Add(new YemekPuanOzeti(
                yemek.Id,
                yemek.Ad,
                yemek.KategoriId,
                yemek.Kategori?.Ad ?? "Diğer",
                yemek.Kalori,
                Math.Round(g.Ortalama, 2),
                g.Sayi,
                g.BesYildiz,
                g.BirYildiz));
        }

        return sonuc;
    }

    /// <summary>
    /// En beğenilenler, en az beğenilenler ve genel istatistik özetini birlikte hesaplar.
    /// </summary>
    public async Task<(List<YemekPuanOzeti> EnBegenilenler, List<YemekPuanOzeti> EnAzBegenilenler, List<YemekPuanOzeti> TumPuanlilar, PuanIstatistikOzeti Ozet)> SiralamalariGetirAsync(
        int? kategoriId = null,
        int adet = 10,
        int minOySayisi = 1,
        CancellationToken ct = default)
    {
        if (adet < 1)
            adet = 10;

        var puanlilar = await PuanliYemekleriGetirAsync(kategoriId, minOySayisi, ct);

        var yuksektenDusuge = puanlilar
            .OrderByDescending(x => x.OrtalamaPuan)
            .ThenByDescending(x => x.DegerlendirmeSayisi)
            .ThenBy(x => x.YemekAdi)
            .ToList();

        var dusuktenYuksege = puanlilar
            .OrderBy(x => x.OrtalamaPuan)
            .ThenByDescending(x => x.DegerlendirmeSayisi)
            .ThenBy(x => x.YemekAdi)
            .ToList();

        var enBegenilenler = yuksektenDusuge.Take(adet).ToList();
        var enAzBegenilenler = dusuktenYuksege.Take(adet).ToList();

        var toplamOy = puanlilar.Sum(x => x.DegerlendirmeSayisi);
        var genelOrtalama = toplamOy > 0
            ? Math.Round(puanlilar.Sum(x => x.OrtalamaPuan * x.DegerlendirmeSayisi) / toplamOy, 2)
            : 0;

        var ozet = new PuanIstatistikOzeti(
            puanlilar.Count,
            toplamOy,
            genelOrtalama,
            yuksektenDusuge.FirstOrDefault(),
            dusuktenYuksege.FirstOrDefault());

        return (enBegenilenler, enAzBegenilenler, yuksektenDusuge, ozet);
    }
}
