using AuBot.Data;
using AuBot.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Pages.Yemekler;

/// <summary>
/// Yemeklerin onaylı öğrenci değerlendirmelerine göre ortalama puanlarını hesaplayan,
/// en beğenilen ve en az beğenilen yemekleri sıralayan istatistik sayfası.
/// </summary>
public class SiralamaModel : PageModel
{
    private readonly AuBotDbContext _context;
    private readonly YemekPuanServisi _puanServisi;

    public SiralamaModel(AuBotDbContext context, YemekPuanServisi puanServisi)
    {
        _context = context;
        _puanServisi = puanServisi;
    }

    [BindProperty(SupportsGet = true)]
    public int? KategoriId { get; set; }

    [BindProperty(SupportsGet = true)]
    public int MinOySayisi { get; set; } = 1;

    [BindProperty(SupportsGet = true)]
    public int Adet { get; set; } = 10;

    public SelectList Kategoriler { get; set; } = default!;

    public List<YemekPuanOzeti> EnBegenilenler { get; set; } = new();
    public List<YemekPuanOzeti> EnAzBegenilenler { get; set; } = new();
    public List<YemekPuanOzeti> TumPuanliYemekler { get; set; } = new();
    public PuanIstatistikOzeti Ozet { get; set; } = new(0, 0, 0, null, null);

    public async Task OnGetAsync()
    {
        if (MinOySayisi < 1) MinOySayisi = 1;
        if (Adet is < 3 or > 50) Adet = 10;

        var (enBegenilenler, enAzBegenilenler, tumPuanlilar, ozet) =
            await _puanServisi.SiralamalariGetirAsync(KategoriId, Adet, MinOySayisi);

        EnBegenilenler = enBegenilenler;
        EnAzBegenilenler = enAzBegenilenler;
        TumPuanliYemekler = tumPuanlilar;
        Ozet = ozet;

        var kategoriler = await _context.Kategoriler
            .AsNoTracking()
            .OrderBy(k => k.Sira)
            .ThenBy(k => k.Ad)
            .ToListAsync();

        Kategoriler = new SelectList(kategoriler, "Id", "Ad");
    }

    public static string YildizMetni(double puan)
    {
        var dolu = (int)Math.Round(puan, MidpointRounding.AwayFromZero);
        dolu = Math.Clamp(dolu, 0, 5);
        return new string('★', dolu) + new string('☆', 5 - dolu);
    }

    public static string PuanRozetSinifi(double puan) => puan switch
    {
        >= 4.0 => "bg-success",
        >= 3.0 => "bg-info text-dark",
        >= 2.0 => "bg-warning text-dark",
        _ => "bg-danger"
    };
}
