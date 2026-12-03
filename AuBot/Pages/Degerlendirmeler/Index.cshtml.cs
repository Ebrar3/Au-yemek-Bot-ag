using AuBot.Data;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Pages.Degerlendirmeler;

/// <summary>
/// Giriş yapmış öğrencinin kendi verdiği puanları ve yazdığı yorumları
/// görüntüleyip düzenleyebildiği veya silebildiği kişisel değerlendirme listesi.
/// </summary>
[Authorize]
public class IndexModel : PageModel
{
    private readonly AuBotDbContext _context;
    private readonly DegerlendirmeServisi _degerlendirmeServisi;

    public IndexModel(AuBotDbContext context, DegerlendirmeServisi degerlendirmeServisi)
    {
        _context = context;
        _degerlendirmeServisi = degerlendirmeServisi;
    }

    [BindProperty(SupportsGet = true)]
    public int? PuanFiltresi { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Arama { get; set; }

    public int ToplamSayi { get; set; }
    public double OrtalamaPuan { get; set; }
    public int YayindaSayisi { get; set; }
    public int GizlenenSayisi { get; set; }

    public List<Degerlendirme> Degerlendirmeler { get; set; } = new();

    public async Task OnGetAsync()
    {
        var kullaniciId = User.Identity?.Name ?? string.Empty;

        var ozet = await _context.Degerlendirmeler
            .AsNoTracking()
            .Where(d => d.KullaniciId == kullaniciId)
            .Select(d => new { d.Puan, d.Onaylandi })
            .ToListAsync();

        ToplamSayi = ozet.Count;
        YayindaSayisi = ozet.Count(d => d.Onaylandi);
        GizlenenSayisi = ozet.Count(d => !d.Onaylandi);
        OrtalamaPuan = ozet.Count > 0 ? Math.Round(ozet.Average(d => d.Puan), 2) : 0;

        IQueryable<Degerlendirme> sorgu = _context.Degerlendirmeler
            .AsNoTracking()
            .Include(d => d.Yemek)
                .ThenInclude(y => y!.Kategori)
            .Include(d => d.Menu)
            .Where(d => d.KullaniciId == kullaniciId);

        if (PuanFiltresi is >= 1 and <= 5)
        {
            sorgu = sorgu.Where(d => d.Puan == PuanFiltresi.Value);
        }

        if (!string.IsNullOrWhiteSpace(Arama))
        {
            var aranan = Arama.Trim();
            sorgu = sorgu.Where(d =>
                (d.Yorum != null && d.Yorum.Contains(aranan)) ||
                (d.Yemek != null && d.Yemek.Ad.Contains(aranan)));
        }

        Degerlendirmeler = await sorgu
            .OrderByDescending(d => d.Tarih)
            .ThenByDescending(d => d.Id)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostSilAsync(int id)
    {
        var kullaniciId = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(kullaniciId))
            return Challenge();

        var (basarili, yetkisiz, silinen) = await _degerlendirmeServisi.SilAsync(
            id,
            kullaniciId,
            User.IsInRole("Yonetici"));

        if (yetkisiz)
            return Forbid();

        if (basarili && silinen != null)
        {
            TempData["Basari"] = $"#{id} numaralı değerlendirmeniz silindi.";
        }

        return RedirectToPage(new { PuanFiltresi, Arama });
    }
}
