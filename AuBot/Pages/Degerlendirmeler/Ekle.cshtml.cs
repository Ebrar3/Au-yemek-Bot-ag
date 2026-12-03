using AuBot.Data;
using AuBot.Models;
using AuBot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Pages.Degerlendirmeler;

/// <summary>
/// Öğrencilerin seçili bir menüdeki yemeğe 1–5 arası puan vermesini ve yorum eklemesini sağlar.
/// Aynı menü ve yemek için daha önce değerlendirme yapılmışsa mevcut kaydı günceller.
/// </summary>
[Authorize]
public class EkleModel : PageModel
{
    private readonly AuBotDbContext _context;
    private readonly DegerlendirmeServisi _degerlendirmeServisi;

    public EkleModel(AuBotDbContext context, DegerlendirmeServisi degerlendirmeServisi)
    {
        _context = context;
        _degerlendirmeServisi = degerlendirmeServisi;
    }

    [BindProperty(SupportsGet = true)]
    public int? MenuId { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? YemekId { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    [BindProperty]
    public int SeciliMenuId { get; set; }

    [BindProperty]
    public int SeciliYemekId { get; set; }

    [BindProperty]
    public DegerlendirmeFormInput Input { get; set; } = new();

    public List<MenuSecenekBilgisi> MenuSecenekleri { get; set; } = new();
    public Menu? SeciliMenu { get; set; }
    public Yemek? SabitYemek { get; set; }
    public bool YemekSabitMi { get; set; }
    public Degerlendirme? MevcutDegerlendirme { get; set; }
    public Dictionary<int, int> KullaniciMenuPuanlari { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        await SayfaVerileriniHazirlaAsync(yemekIdOncelikli: YemekId, formAlanlariniDoldur: true);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var kullaniciId = User.Identity?.Name;
        if (string.IsNullOrWhiteSpace(kullaniciId))
            return Challenge();

        var (gecerli, hataMesaji, _, yemek) = await _degerlendirmeServisi.MenuYemegiDogrulaAsync(SeciliMenuId, SeciliYemekId);
        if (!gecerli || yemek is null)
        {
            ModelState.AddModelError(string.Empty, hataMesaji ?? "Geçersiz menü veya yemek seçimi.");
        }

        if (!ModelState.IsValid)
        {
            MenuId = SeciliMenuId;
            YemekId = SeciliYemekId;
            await SayfaVerileriniHazirlaAsync(yemekIdOncelikli: SeciliYemekId, formAlanlariniDoldur: false);
            return Page();
        }

        var (guncellendiMi, _) = await _degerlendirmeServisi.KaydetVeyaGuncelleAsync(
            SeciliMenuId,
            SeciliYemekId,
            kullaniciId,
            Input.Puan,
            Input.Yorum);

        TempData["Basari"] = guncellendiMi
            ? $"\"{yemek!.Ad}\" yemeğine ait değerlendirmeniz {Input.Puan}/5 puan olarak güncellendi."
            : $"\"{yemek!.Ad}\" yemeğine {Input.Puan}/5 puanlı değerlendirmeniz kaydedildi.";

        if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
            return LocalRedirect(ReturnUrl);

        return RedirectToPage("/Yemekler/Detay", new { id = SeciliYemekId });
    }

    private async Task SayfaVerileriniHazirlaAsync(int? yemekIdOncelikli, bool formAlanlariniDoldur)
    {
        MenuSecenekleri = await _degerlendirmeServisi.SonAktifMenuleriGetirAsync();

        var hedefMenuId = MenuId;
        if (!hedefMenuId.HasValue || hedefMenuId.Value <= 0)
        {
            var bugun = DateOnly.FromDateTime(DateTime.Today);
            var tercihEdilenOgun = DateTime.Now.Hour >= 15 ? OgunTuru.Aksam : OgunTuru.Ogle;
            var bugunSecenek = MenuSecenekleri.FirstOrDefault(m => m.Tarih == bugun && m.Ogun == tercihEdilenOgun)
                               ?? MenuSecenekleri.FirstOrDefault(m => m.Tarih == bugun);

            hedefMenuId = bugunSecenek?.MenuId ?? MenuSecenekleri.FirstOrDefault()?.MenuId;
        }

        if (!hedefMenuId.HasValue)
            return;

        SeciliMenu = await _context.Menuler
            .AsNoTracking()
            .Include(m => m.MenuYemekleri.OrderBy(my => my.Sira))
                .ThenInclude(my => my.Yemek)
                    .ThenInclude(y => y!.Kategori)
            .FirstOrDefaultAsync(m => m.Id == hedefMenuId.Value && !m.TatilMi);

        if (SeciliMenu is null)
            return;

        if (!MenuSecenekleri.Any(m => m.MenuId == SeciliMenu.Id))
        {
            MenuSecenekleri.Insert(0, new MenuSecenekBilgisi(
                SeciliMenu.Id,
                SeciliMenu.Tarih,
                SeciliMenu.Ogun,
                DegerlendirmeServisi.MenuGorunenAdi(SeciliMenu)));
        }

        SeciliMenuId = SeciliMenu.Id;

        var kullaniciId = User.Identity?.Name;
        if (!string.IsNullOrWhiteSpace(kullaniciId))
        {
            KullaniciMenuPuanlari = await _context.Degerlendirmeler
                .AsNoTracking()
                .Where(d => d.MenuId == SeciliMenu.Id && d.KullaniciId == kullaniciId)
                .ToDictionaryAsync(d => d.YemekId, d => d.Puan);
        }

        if (yemekIdOncelikli.HasValue)
        {
            var eslesen = SeciliMenu.MenuYemekleri
                .Select(my => my.Yemek)
                .FirstOrDefault(y => y != null && y.Id == yemekIdOncelikli.Value);

            if (eslesen != null)
            {
                SabitYemek = eslesen;
                SeciliYemekId = eslesen.Id;
                YemekSabitMi = MenuId.HasValue && YemekId.HasValue;

                if (!string.IsNullOrWhiteSpace(kullaniciId))
                {
                    MevcutDegerlendirme = await _degerlendirmeServisi.KullaniciDegerlendirmesiniGetirAsync(
                        SeciliMenu.Id,
                        eslesen.Id,
                        kullaniciId);

                    if (formAlanlariniDoldur && MevcutDegerlendirme != null)
                    {
                        Input.Puan = MevcutDegerlendirme.Puan;
                        Input.Yorum = MevcutDegerlendirme.Yorum;
                    }
                }
            }
        }
    }
}
