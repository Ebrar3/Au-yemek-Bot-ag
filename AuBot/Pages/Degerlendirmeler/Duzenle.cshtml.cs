using AuBot.Data;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Pages.Degerlendirmeler;

/// <summary>
/// Öğrencinin kendi değerlendirmesinin puanını ve yorumunu düzenleyebildiği sayfa.
/// </summary>
[Authorize]
public class DuzenleModel : PageModel
{
    private readonly AuBotDbContext _context;

    public DuzenleModel(AuBotDbContext context)
    {
        _context = context;
    }

    [BindProperty]
    public DegerlendirmeFormInput Input { get; set; } = new();

    public Degerlendirme Kayit { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var kayit = await _context.Degerlendirmeler
            .AsNoTracking()
            .Include(d => d.Yemek)
                .ThenInclude(y => y!.Kategori)
            .Include(d => d.Menu)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (kayit is null)
            return NotFound();

        if (!YetkiliMi(kayit))
            return Forbid();

        Kayit = kayit;
        Input = new DegerlendirmeFormInput
        {
            Puan = kayit.Puan,
            Yorum = kayit.Yorum
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var kayit = await _context.Degerlendirmeler
            .Include(d => d.Yemek)
                .ThenInclude(y => y!.Kategori)
            .Include(d => d.Menu)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (kayit is null)
            return NotFound();

        if (!YetkiliMi(kayit))
            return Forbid();

        if (!ModelState.IsValid)
        {
            Kayit = kayit;
            return Page();
        }

        kayit.Puan = Input.Puan;
        kayit.Yorum = string.IsNullOrWhiteSpace(Input.Yorum) ? null : Input.Yorum.Trim();
        kayit.Tarih = DateTime.Now;
        await _context.SaveChangesAsync();

        TempData["Basari"] = $"\"{kayit.Yemek?.Ad ?? "Yemek"}\" değerlendirmeniz {Input.Puan}/5 puan olarak güncellendi.";
        return RedirectToPage("/Degerlendirmeler/Index");
    }

    private bool YetkiliMi(Degerlendirme kayit) =>
        User.IsInRole("Yonetici")
        || string.Equals(kayit.KullaniciId, User.Identity?.Name, StringComparison.OrdinalIgnoreCase);
}
