using AuBot.Data;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Pages.Yemekler;

public class DetayModel : PageModel
{
    private readonly AuBotDbContext _context;
    private readonly YemekPuanServisi _puanServisi;

    public DetayModel(AuBotDbContext context, YemekPuanServisi puanServisi)
    {
        _context = context;
        _puanServisi = puanServisi;
    }

    public Yemek SeciliYemek { get; set; } = new();
    public double? OrtalamaPuan { get; set; }
    public int DegerlendirmeSayisi { get; set; }
    public Dictionary<int, int> PuanDagilimi { get; set; } = new();
    public List<Degerlendirme> OnayliYorumlar { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var yemek = await _context.Yemekler
            .AsNoTracking()
            .Include(y => y.Kategori)
            .FirstOrDefaultAsync(y => y.Id == id);

        if (yemek == null)
        {
            return NotFound();
        }

        SeciliYemek = yemek;

        var (ortalama, sayi, dagilim) = await _puanServisi.YemekPuanDetayGetirAsync(id);
        OrtalamaPuan = ortalama;
        DegerlendirmeSayisi = sayi;
        PuanDagilimi = dagilim;

        OnayliYorumlar = await _context.Degerlendirmeler
            .AsNoTracking()
            .Include(d => d.Menu)
            .Where(d => d.YemekId == id && d.Onaylandi)
            .OrderByDescending(d => d.Tarih)
            .ThenByDescending(d => d.Id)
            .Take(20)
            .ToListAsync();

        return Page();
    }
}
