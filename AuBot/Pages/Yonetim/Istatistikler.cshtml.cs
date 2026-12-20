using System.Text.Json;
using AuBot.Data;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Pages.Yonetim;

/// <summary>
/// Yönetici paneli için Chart.js puan/memnuniyet istatistik grafikleri ve User Secrets güvenlik denetim sayfası.
/// </summary>
[Authorize(Roles = "Yonetici")]
public class IstatistiklerModel : PageModel
{
    private readonly AuBotDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;

    public IstatistiklerModel(
        AuBotDbContext context,
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        _context = context;
        _configuration = configuration;
        _environment = environment;
    }

    // Üst KPI Özetleri
    public int ToplamDegerlendirme { get; set; }
    public int OnayliDegerlendirme { get; set; }
    public int BekleyenDegerlendirme { get; set; }
    public double GenelOrtalamaPuan { get; set; }
    public int DegerlendirilenYemekSayisi { get; set; }

    // Chart.js JSON Veri Dizileri
    public string PuanDagilimiJson { get; set; } = "[]";
    public string KategoriAdlariJson { get; set; } = "[]";
    public string KategoriOrtalamalariJson { get; set; } = "[]";
    public string EnBegenilenAdlarJson { get; set; } = "[]";
    public string EnBegenilenPuanlarJson { get; set; } = "[]";
    public string OgunAdlariJson { get; set; } = "[]";
    public string OgunMenuSayilariJson { get; set; } = "[]";
    public string OgunDegerlendirmeSayilariJson { get; set; } = "[]";

    // User Secrets ve Güvenlik Denetimi
    public List<GuvenlikKontrolSonucu> GuvenlikKontrolleri { get; set; } = new();
    public int GuvenliKontrolSayisi { get; set; }

    public async Task OnGetAsync()
    {
        // 1) Değerlendirmeleri çek (okuma amaçlı AsNoTracking)
        var degerlendirmeler = await _context.Degerlendirmeler
            .AsNoTracking()
            .Include(d => d.Yemek)
                .ThenInclude(y => y!.Kategori)
            .Include(d => d.Menu)
            .ToListAsync();

        ToplamDegerlendirme = degerlendirmeler.Count;
        var onaylilar = degerlendirmeler.Where(d => d.Onaylandi).ToList();
        OnayliDegerlendirme = onaylilar.Count;
        BekleyenDegerlendirme = ToplamDegerlendirme - OnayliDegerlendirme;
        GenelOrtalamaPuan = onaylilar.Count > 0 ? Math.Round(onaylilar.Average(d => d.Puan), 2) : 0;
        DegerlendirilenYemekSayisi = onaylilar.Select(d => d.YemekId).Distinct().Count();

        // 2) Grafik 1: 1–5 Yıldız Puan Dağılımı (Onaylı + Bekleyen tüm oylar)
        var puanSayilari = Enumerable.Range(1, 5)
            .Select(puan => degerlendirmeler.Count(d => d.Puan == puan))
            .ToList();
        PuanDagilimiJson = JsonSerializer.Serialize(puanSayilari);

        // 3) Grafik 2: Kategorilere Göre Ortalama Memnuniyet Puanı
        var kategoriler = await _context.Kategoriler
            .AsNoTracking()
            .OrderBy(k => k.Sira ?? 99)
            .ToListAsync();

        var katAdlari = new List<string>();
        var katOrtalamalari = new List<double>();
        foreach (var kat in kategoriler)
        {
            var katOylari = onaylilar.Where(d => d.Yemek?.KategoriId == kat.Id).ToList();
            katAdlari.Add(kat.Ad);
            katOrtalamalari.Add(katOylari.Count > 0 ? Math.Round(katOylari.Average(d => d.Puan), 2) : 0);
        }
        KategoriAdlariJson = JsonSerializer.Serialize(katAdlari);
        KategoriOrtalamalariJson = JsonSerializer.Serialize(katOrtalamalari);

        // 4) Grafik 3: En Çok Beğenilen İlk 8 Yemek (Yatay Çubuk Grafik)
        var enBegenilenler = onaylilar
            .Where(d => d.Yemek != null)
            .GroupBy(d => new { d.YemekId, d.Yemek!.Ad })
            .Select(g => new
            {
                Ad = g.Key.Ad,
                Ortalama = Math.Round(g.Average(x => x.Puan), 2),
                OySayisi = g.Count()
            })
            .OrderByDescending(x => x.Ortalama)
            .ThenByDescending(x => x.OySayisi)
            .Take(8)
            .ToList();

        EnBegenilenAdlarJson = JsonSerializer.Serialize(enBegenilenler.Select(x => $"{x.Ad} ({x.OySayisi} oy)"));
        EnBegenilenPuanlarJson = JsonSerializer.Serialize(enBegenilenler.Select(x => x.Ortalama));

        // 5) Grafik 4: Öğünlere Göre Menü ve Değerlendirme Dağılımı
        var menuler = await _context.Menuler
            .AsNoTracking()
            .Select(m => m.Ogun)
            .ToListAsync();

        var ogunler = new[] { OgunTuru.Ogle, OgunTuru.Aksam, OgunTuru.Vejetaryen };
        OgunAdlariJson = JsonSerializer.Serialize(new[] { "☀️ Öğle Yemeği", "🌙 Akşam Yemeği", "🥗 Vejetaryen Menü" });
        OgunMenuSayilariJson = JsonSerializer.Serialize(ogunler.Select(o => menuler.Count(m => m == o)));
        OgunDegerlendirmeSayilariJson = JsonSerializer.Serialize(ogunler.Select(o => degerlendirmeler.Count(d => d.Menu?.Ogun == o)));

        // 6) User Secrets ve Güvenlik Denetimi
        GuvenlikKontrolleri = GuvenlikKontrolServisi.Denetle(_configuration, _environment);
        GuvenliKontrolSayisi = GuvenlikKontrolleri.Count(x => x.Durum == GuvenlikDurumu.Guvenli);
    }
}
