using System.Globalization;
using AuBot.Data;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Pages.Yemekler;

public class IndexModel : PageModel
{
    private readonly AuBotDbContext _context;
    private readonly YemekPuanServisi _puanServisi;

    public IndexModel(AuBotDbContext context, YemekPuanServisi puanServisi)
    {
        _context = context;
        _puanServisi = puanServisi;
    }

    public List<Yemek> Yemekler { get; set; } = new();
    public Dictionary<int, (double Ortalama, int Sayi)> YemekPuanlari { get; set; } = new();
    public SelectList Kategoriler { get; set; } = default!;

    [BindProperty(SupportsGet = true)]
    public string? Arama { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? KategoriId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Siralama { get; set; }

    public async Task OnGetAsync()
    {
        IQueryable<Yemek> sorgu = _context.Yemekler.Include(y => y.Kategori);

        if (!string.IsNullOrWhiteSpace(Arama))
        {
            var arananBuyuk = Arama.Trim().ToUpper(new CultureInfo("tr-TR"));
            sorgu = sorgu.Where(y => y.Ad.Contains(Arama) || y.AramaAdi.Contains(arananBuyuk));
        }

        if (KategoriId != null)
        {
            sorgu = sorgu.Where(y => y.KategoriId == KategoriId);
        }

        YemekPuanlari = await _puanServisi.TumOrtalamaPuanlariGetirAsync();

        if (Siralama is "puan_azalan" or "puan_artan")
        {
            var tumYemekler = await sorgu.ToListAsync();
            Yemekler = Siralama == "puan_azalan"
                ? tumYemekler
                    .OrderByDescending(y => YemekPuanlari.TryGetValue(y.Id, out var p) ? p.Ortalama : -1)
                    .ThenByDescending(y => YemekPuanlari.TryGetValue(y.Id, out var p) ? p.Sayi : 0)
                    .ThenBy(y => y.Ad)
                    .ToList()
                : tumYemekler
                    .OrderBy(y => YemekPuanlari.TryGetValue(y.Id, out var p) ? p.Ortalama : double.MaxValue)
                    .ThenByDescending(y => YemekPuanlari.TryGetValue(y.Id, out var p) ? p.Sayi : 0)
                    .ThenBy(y => y.Ad)
                    .ToList();
        }
        else
        {
            sorgu = Siralama switch
            {
                "kalori_artan" => sorgu.OrderBy(y => y.Kalori).ThenBy(y => y.Ad),
                "kalori_azalan" => sorgu.OrderByDescending(y => y.Kalori).ThenBy(y => y.Ad),
                _ => sorgu.OrderBy(y => y.Ad)
            };

            Yemekler = await sorgu.ToListAsync();
        }

        var kategoriler = await _context.Kategoriler
            .OrderBy(k => k.Sira)
            .ThenBy(k => k.Ad)
            .ToListAsync();
        Kategoriler = new SelectList(kategoriler, "Id", "Ad");
    }
}
