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
    private readonly DegerlendirmeServisi _degerlendirmeServisi;

    public DetayModel(
        AuBotDbContext context,
        YemekPuanServisi puanServisi,
        DegerlendirmeServisi degerlendirmeServisi)
    {
        _context = context;
        _puanServisi = puanServisi;
        _degerlendirmeServisi = degerlendirmeServisi;
    }

    public Yemek SeciliYemek { get; set; } = new();
    public double? OrtalamaPuan { get; set; }
    public int DegerlendirmeSayisi { get; set; }
    public Dictionary<int, int> PuanDagilimi { get; set; } = new();
    public List<Degerlendirme> OnayliYorumlar { get; set; } = new();

    public List<MenuSecenekBilgisi> YemeginMenuleri { get; set; } = new();
    public Degerlendirme? KullaniciMevcutDegerlendirmesi { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? MenuId { get; set; }

    [BindProperty]
    public int SeciliMenuId { get; set; }

    [BindProperty]
    public DegerlendirmeFormInput Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var yuklendi = await SayfaVerileriniYukleAsync(id, formAlanlariniDoldur: true);
        if (!yuklendi)
            return NotFound();

        return Page();
    }

    public async Task<IActionResult> OnPostDegerlendirAsync(int id)
    {
        var kullaniciId = User.Identity?.Name;
        if (User.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(kullaniciId))
            return Challenge();

        var (gecerli, hataMesaji, _, yemek) = await _degerlendirmeServisi.MenuYemegiDogrulaAsync(SeciliMenuId, id);
        if (!gecerli || yemek is null)
        {
            ModelState.AddModelError(string.Empty, hataMesaji ?? "Geçersiz menü veya yemek seçimi.");
        }

        if (!ModelState.IsValid)
        {
            MenuId = SeciliMenuId;
            var yuklendi = await SayfaVerileriniYukleAsync(id, formAlanlariniDoldur: false);
            if (!yuklendi)
                return NotFound();
            return Page();
        }

        var (guncellendiMi, _) = await _degerlendirmeServisi.KaydetVeyaGuncelleAsync(
            SeciliMenuId,
            id,
            kullaniciId,
            Input.Puan,
            Input.Yorum);

        TempData["Basari"] = guncellendiMi
            ? $"\"{yemek!.Ad}\" yemeğine ait değerlendirmeniz {Input.Puan}/5 puan olarak güncellendi."
            : $"\"{yemek!.Ad}\" yemeğine {Input.Puan}/5 puanlı değerlendirmeniz eklendi.";

        return RedirectToPage(new { id, menuId = SeciliMenuId });
    }

    public async Task<IActionResult> OnPostDegerlendirmeSilAsync(int id, int degerlendirmeId)
    {
        var kullaniciId = User.Identity?.Name;
        if (User.Identity?.IsAuthenticated != true || string.IsNullOrWhiteSpace(kullaniciId))
            return Challenge();

        var (basarili, yetkisiz, _) = await _degerlendirmeServisi.SilAsync(
            degerlendirmeId,
            kullaniciId,
            User.IsInRole("Yonetici"));

        if (yetkisiz)
            return Forbid();

        if (basarili)
            TempData["Basari"] = "Değerlendirmeniz başarıyla silindi.";

        return RedirectToPage(new { id });
    }

    private async Task<bool> SayfaVerileriniYukleAsync(int id, bool formAlanlariniDoldur)
    {
        var yemek = await _context.Yemekler
            .AsNoTracking()
            .Include(y => y.Kategori)
            .FirstOrDefaultAsync(y => y.Id == id);

        if (yemek == null)
            return false;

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

        YemeginMenuleri = await _degerlendirmeServisi.YemeginMenuleriniGetirAsync(id);

        if (YemeginMenuleri.Any())
        {
            var bugun = DateOnly.FromDateTime(DateTime.Today);
            var hedefMenu = MenuId.HasValue
                ? YemeginMenuleri.FirstOrDefault(m => m.MenuId == MenuId.Value)
                : null;

            hedefMenu ??= YemeginMenuleri.FirstOrDefault(m => m.Tarih <= bugun)
                          ?? YemeginMenuleri.First();

            SeciliMenuId = hedefMenu.MenuId;

            var kullaniciId = User.Identity?.Name;
            if (User.Identity?.IsAuthenticated == true && !string.IsNullOrWhiteSpace(kullaniciId))
            {
                KullaniciMevcutDegerlendirmesi = await _degerlendirmeServisi.KullaniciDegerlendirmesiniGetirAsync(
                    SeciliMenuId,
                    id,
                    kullaniciId);

                if (formAlanlariniDoldur && KullaniciMevcutDegerlendirmesi != null)
                {
                    Input.Puan = KullaniciMevcutDegerlendirmesi.Puan;
                    Input.Yorum = KullaniciMevcutDegerlendirmesi.Yorum;
                }
            }
        }

        return true;
    }
}
