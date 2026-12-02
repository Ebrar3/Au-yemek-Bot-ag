using AuBot.Data;
using AuBot.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Pages.Yonetim;

/// <summary>
/// Yönetici panelinde öğrenci yorumlarını ve puanlarını onaylama, yayından kaldırma ve silme (moderasyon) ekranı.
/// </summary>
[Authorize(Roles = "Yonetici")]
public class YorumlarModel : PageModel
{
    private readonly AuBotDbContext _context;

    public YorumlarModel(AuBotDbContext context)
    {
        _context = context;
    }

    // Filtre parametreleri (URL üzerinden GET ile de çalışır)
    [BindProperty(SupportsGet = true)]
    public string? DurumFiltresi { get; set; } // "bekleyen", "onayli" veya null (tümü)

    [BindProperty(SupportsGet = true)]
    public int? PuanFiltresi { get; set; } // 1..5 veya null

    [BindProperty(SupportsGet = true)]
    public string? Arama { get; set; }

    // Özet KPI istatistikleri
    public int ToplamSayi { get; set; }
    public int OnayBekleyenSayi { get; set; }
    public int OnaylananSayi { get; set; }
    public double OrtalamaPuan { get; set; }

    // Listelenen değerlendirmeler
    public List<Degerlendirme> Degerlendirmeler { get; set; } = new();

    public async Task OnGetAsync()
    {
        // 1) Özet istatistikler (filtrelerden bağımsız genel tablo)
        var ozetler = await _context.Degerlendirmeler
            .AsNoTracking()
            .Select(d => new { d.Onaylandi, d.Puan })
            .ToListAsync();

        ToplamSayi = ozetler.Count;
        OnayBekleyenSayi = ozetler.Count(d => !d.Onaylandi);
        OnaylananSayi = ozetler.Count(d => d.Onaylandi);
        OrtalamaPuan = ozetler.Count > 0 ? Math.Round(ozetler.Average(d => d.Puan), 1) : 0;

        // 2) Filtreli liste sorgusu
        IQueryable<Degerlendirme> sorgu = _context.Degerlendirmeler
            .AsNoTracking()
            .Include(d => d.Yemek)
                .ThenInclude(y => y!.Kategori)
            .Include(d => d.Menu);

        if (string.Equals(DurumFiltresi, "bekleyen", StringComparison.OrdinalIgnoreCase))
        {
            sorgu = sorgu.Where(d => !d.Onaylandi);
        }
        else if (string.Equals(DurumFiltresi, "onayli", StringComparison.OrdinalIgnoreCase))
        {
            sorgu = sorgu.Where(d => d.Onaylandi);
        }

        if (PuanFiltresi is >= 1 and <= 5)
        {
            sorgu = sorgu.Where(d => d.Puan == PuanFiltresi.Value);
        }

        if (!string.IsNullOrWhiteSpace(Arama))
        {
            var aranan = Arama.Trim();
            sorgu = sorgu.Where(d =>
                (d.Yorum != null && d.Yorum.Contains(aranan)) ||
                (d.KullaniciId != null && d.KullaniciId.Contains(aranan)) ||
                (d.Yemek != null && d.Yemek.Ad.Contains(aranan)));
        }

        // Önce onay bekleyenler, ardından en yeni yorumlar üstte görünsün
        Degerlendirmeler = await sorgu
            .OrderBy(d => d.Onaylandi)
            .ThenByDescending(d => d.Tarih)
            .ThenByDescending(d => d.Id)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostOnaylaAsync(int id)
    {
        var kayit = await _context.Degerlendirmeler.FindAsync(id);
        if (kayit != null)
        {
            kayit.Onaylandi = true;
            await _context.SaveChangesAsync();
            TempData["Basari"] = $"#{id} numaralı öğrenci değerlendirmesi onaylandı ve yayına alındı.";
        }

        return RedirectToPage(new { DurumFiltresi, PuanFiltresi, Arama });
    }

    public async Task<IActionResult> OnPostOnayiKaldirAsync(int id)
    {
        var kayit = await _context.Degerlendirmeler.FindAsync(id);
        if (kayit != null)
        {
            kayit.Onaylandi = false;
            await _context.SaveChangesAsync();
            TempData["Basari"] = $"#{id} numaralı değerlendirmenin onayı kaldırıldı (onay bekliyor durumuna alındı).";
        }

        return RedirectToPage(new { DurumFiltresi, PuanFiltresi, Arama });
    }

    public async Task<IActionResult> OnPostSilAsync(int id)
    {
        var kayit = await _context.Degerlendirmeler.FindAsync(id);
        if (kayit != null)
        {
            _context.Degerlendirmeler.Remove(kayit);
            await _context.SaveChangesAsync();
            TempData["Basari"] = $"#{id} numaralı öğrenci yorumu kalıcı olarak silindi.";
        }

        return RedirectToPage(new { DurumFiltresi, PuanFiltresi, Arama });
    }

    public async Task<IActionResult> OnPostTumunuOnaylaAsync()
    {
        var bekleyenler = await _context.Degerlendirmeler
            .Where(d => !d.Onaylandi)
            .ToListAsync();

        if (bekleyenler.Count > 0)
        {
            foreach (var d in bekleyenler)
            {
                d.Onaylandi = true;
            }
            await _context.SaveChangesAsync();
            TempData["Basari"] = $"Onay bekleyen {bekleyenler.Count} öğrenci yorumu toplu olarak onaylandı.";
        }

        return RedirectToPage(new { DurumFiltresi, PuanFiltresi, Arama });
    }

    /// <summary>
    /// Moderasyon ekranını test edebilmek için mevcut menü ve yemeklere bağlı örnek öğrenci yorumları ekler.
    /// </summary>
    public async Task<IActionResult> OnPostOrnekYorumOlusturAsync()
    {
        var ornekMenuler = await _context.Menuler
            .Include(m => m.MenuYemekleri)
            .Where(m => !m.TatilMi && m.MenuYemekleri.Any())
            .OrderByDescending(m => m.Tarih)
            .Take(6)
            .ToListAsync();

        if (ornekMenuler.Count == 0)
        {
            TempData["Basari"] = "Örnek yorum oluşturmak için önce en az bir menü kaydı bulunmalıdır.";
            return RedirectToPage();
        }

        var sablonlar = new (string Kullanici, int Puan, string Yorum, bool Onaylandi, int SaatOnce)[]
        {
            ("ogrenci@aubot.edu.tr", 5, "Çorba sıcacık ve çok lezzetliydi, porsiyonlar gayet doyurucuydu.", false, 1),
            ("ayse.yilmaz@ankara.edu.tr", 4, "Ana yemek güzeldi ancak pilav biraz daha sıcak servis edilebilirdi.", false, 3),
            ("mehmet.kaya@ankara.edu.tr", 1, "Uygunsuz / test içerikli moderasyon kontrol yorumu (silinmeli).", false, 5),
            ("zeynep.demir@ankara.edu.tr", 5, "Vejetaryen menü seçeneğinin eklenmesi harika olmuş, teşekkürler!", true, 12),
            ("can.ozturk@ankara.edu.tr", 3, "Tadı ortalama ama kalori bilgilerinin görünmesi çok faydalı.", true, 24)
        };

        var yeniKayitlar = new List<Degerlendirme>();
        for (var i = 0; i < sablonlar.Length; i++)
        {
            var menu = ornekMenuler[i % ornekMenuler.Count];
            var yemek = menu.MenuYemekleri.OrderBy(my => my.Sira).ElementAt(i % menu.MenuYemekleri.Count);
            var s = sablonlar[i];

            yeniKayitlar.Add(new Degerlendirme
            {
                KullaniciId = s.Kullanici,
                MenuId = menu.Id,
                YemekId = yemek.YemekId,
                Puan = s.Puan,
                Yorum = s.Yorum,
                Onaylandi = s.Onaylandi,
                Tarih = DateTime.Now.AddHours(-s.SaatOnce)
            });
        }

        _context.Degerlendirmeler.AddRange(yeniKayitlar);
        await _context.SaveChangesAsync();

        TempData["Basari"] = $"{yeniKayitlar.Count} adet örnek öğrenci yorumu eklendi (3 onay bekleyen, 2 onaylı).";
        return RedirectToPage();
    }
}
