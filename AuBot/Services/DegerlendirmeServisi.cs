using System.Globalization;
using AuBot.Data;
using AuBot.Models;
using Microsoft.EntityFrameworkCore;

namespace AuBot.Services;

/// <summary>
/// Menü seçimi listelerinde gösterilecek özet menü kaydı.
/// </summary>
public record MenuSecenekBilgisi(
    int MenuId,
    DateOnly Tarih,
    OgunTuru Ogun,
    string GorunenAd);

/// <summary>
/// Öğrencilerin yemeklere 1–5 arası puan verme ve yorum ekleme, güncelleme,
/// silme işlemlerini merkezi olarak doğrulayıp yöneten servis.
/// </summary>
public class DegerlendirmeServisi
{
    private static readonly CultureInfo TrKultur = new("tr-TR");
    private readonly AuBotDbContext _db;

    public DegerlendirmeServisi(AuBotDbContext db)
    {
        _db = db;
    }

    public async Task<(bool Gecerli, string? HataMesaji, Menu? Menu, Yemek? Yemek)> MenuYemegiDogrulaAsync(
        int menuId,
        int yemekId,
        CancellationToken ct = default)
    {
        var menu = await _db.Menuler
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == menuId, ct);

        if (menu is null)
            return (false, "Seçilen menü bulunamadı.", null, null);

        if (menu.TatilMi)
            return (false, "Resmi tatil / hizmet dışı menüler için değerlendirme yapılamaz.", menu, null);

        var yemek = await _db.Yemekler
            .AsNoTracking()
            .Include(y => y.Kategori)
            .FirstOrDefaultAsync(y => y.Id == yemekId, ct);

        if (yemek is null)
            return (false, "Seçilen yemek bulunamadı.", menu, null);

        var menudeVarMi = await _db.MenuYemekleri
            .AnyAsync(my => my.MenuId == menuId && my.YemekId == yemekId, ct);

        if (!menudeVarMi)
            return (false, "Seçilen yemek bu menüde yer almıyor.", menu, yemek);

        return (true, null, menu, yemek);
    }

    public Task<Degerlendirme?> KullaniciDegerlendirmesiniGetirAsync(
        int menuId,
        int yemekId,
        string kullaniciId,
        CancellationToken ct = default)
    {
        return _db.Degerlendirmeler
            .AsNoTracking()
            .FirstOrDefaultAsync(
                d => d.MenuId == menuId && d.YemekId == yemekId && d.KullaniciId == kullaniciId,
                ct);
    }

    public async Task<(bool GuncellendiMi, Degerlendirme Kayit)> KaydetVeyaGuncelleAsync(
        int menuId,
        int yemekId,
        string kullaniciId,
        int puan,
        string? yorum,
        CancellationToken ct = default)
    {
        var temizYorum = string.IsNullOrWhiteSpace(yorum) ? null : yorum.Trim();

        var mevcut = await _db.Degerlendirmeler.FirstOrDefaultAsync(
            d => d.MenuId == menuId && d.YemekId == yemekId && d.KullaniciId == kullaniciId,
            ct);

        if (mevcut is not null)
        {
            mevcut.Puan = puan;
            mevcut.Yorum = temizYorum;
            mevcut.Tarih = DateTime.Now;
            await _db.SaveChangesAsync(ct);
            return (true, mevcut);
        }

        var yeni = new Degerlendirme
        {
            KullaniciId = kullaniciId,
            MenuId = menuId,
            YemekId = yemekId,
            Puan = puan,
            Yorum = temizYorum,
            Tarih = DateTime.Now,
            Onaylandi = true
        };

        _db.Degerlendirmeler.Add(yeni);
        await _db.SaveChangesAsync(ct);
        return (false, yeni);
    }

    public async Task<(bool Basarili, bool Yetkisiz, Degerlendirme? Silinen)> SilAsync(
        int degerlendirmeId,
        string kullaniciId,
        bool yoneticiMi,
        CancellationToken ct = default)
    {
        var kayit = await _db.Degerlendirmeler.FirstOrDefaultAsync(d => d.Id == degerlendirmeId, ct);
        if (kayit is null)
            return (false, false, null);

        if (!yoneticiMi && !string.Equals(kayit.KullaniciId, kullaniciId, StringComparison.OrdinalIgnoreCase))
            return (false, true, null);

        _db.Degerlendirmeler.Remove(kayit);
        await _db.SaveChangesAsync(ct);
        return (true, false, kayit);
    }

    public async Task<List<MenuSecenekBilgisi>> YemeginMenuleriniGetirAsync(
        int yemekId,
        CancellationToken ct = default)
    {
        var menuler = await _db.MenuYemekleri
            .AsNoTracking()
            .Where(my => my.YemekId == yemekId && my.Menu != null && !my.Menu.TatilMi)
            .Select(my => my.Menu!)
            .OrderByDescending(m => m.Tarih)
            .ThenBy(m => m.Ogun)
            .Take(30)
            .ToListAsync(ct);

        return menuler
            .Select(m => new MenuSecenekBilgisi(m.Id, m.Tarih, m.Ogun, MenuGorunenAdi(m)))
            .ToList();
    }

    public async Task<List<MenuSecenekBilgisi>> SonAktifMenuleriGetirAsync(
        int adet = 60,
        CancellationToken ct = default)
    {
        var menuler = await _db.Menuler
            .AsNoTracking()
            .Where(m => !m.TatilMi && m.MenuYemekleri.Any())
            .OrderByDescending(m => m.Tarih)
            .ThenBy(m => m.Ogun)
            .Take(adet)
            .ToListAsync(ct);

        return menuler
            .Select(m => new MenuSecenekBilgisi(m.Id, m.Tarih, m.Ogun, MenuGorunenAdi(m)))
            .ToList();
    }

    public static string MenuGorunenAdi(Menu menu)
    {
        var tarihMetni = menu.Tarih.ToDateTime(TimeOnly.MinValue).ToString("dd MMMM yyyy, ddd", TrKultur);
        return $"{tarihMetni} – {MenuIslemleri.OgunAdi(menu.Ogun)}";
    }

    public static string PuanMetni(int puan) => puan switch
    {
        1 => "1 / 5 – Çok Kötü",
        2 => "2 / 5 – Kötü",
        3 => "3 / 5 – Orta",
        4 => "4 / 5 – İyi",
        5 => "5 / 5 – Çok İyi",
        _ => "Puan seçiniz"
    };

    public static string PuanRozetSinifi(int puan) => puan switch
    {
        >= 4 => "bg-success",
        3 => "bg-info text-dark",
        2 => "bg-warning text-dark",
        _ => "bg-danger"
    };
}
