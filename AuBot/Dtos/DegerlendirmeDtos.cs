using System.ComponentModel.DataAnnotations;
using AuBot.Models;

namespace AuBot.Dtos;

/// <summary>
/// Öğrenci değerlendirmesini (puan ve yorum) dış istemcilere aktaran DTO.
/// </summary>
public record DegerlendirmeDto(
    int Id,
    string? Kullanici,
    int MenuId,
    DateOnly? MenuTarihi,
    OgunTuru? MenuOgun,
    string? MenuOgunAdi,
    int YemekId,
    string YemekAdi,
    int Puan,
    string? Yorum,
    DateTime Tarih,
    bool Onaylandi);

/// <summary>
/// Yeni yemek puanlama / yorum ekleme (POST /api/degerlendirmeler) istek DTO'su.
/// </summary>
public class DegerlendirmeOlusturDto
{
    [Required(ErrorMessage = "Menü seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir menü kimliği (MenuId) giriniz.")]
    public int MenuId { get; set; }

    [Required(ErrorMessage = "Yemek seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Geçerli bir yemek kimliği (YemekId) giriniz.")]
    public int YemekId { get; set; }

    [Required(ErrorMessage = "Puan zorunludur.")]
    [Range(1, 5, ErrorMessage = "Puan 1 ile 5 arasında olmalıdır.")]
    public int Puan { get; set; }

    [StringLength(500, ErrorMessage = "Yorum en fazla 500 karakter olabilir.")]
    public string? Yorum { get; set; }

    /// <summary>
    /// Oturum açık değilken API istemcisi / Swagger testi sırasında isteğe bağlı kullanıcı e-posta/kimlik bilgisi.
    /// Oturum açıksa kimliği doğrulanmış kullanıcı adı önceliklidir.
    /// </summary>
    [StringLength(150, ErrorMessage = "Kullanıcı bilgisi en fazla 150 karakter olabilir.")]
    public string? KullaniciId { get; set; }
}

/// <summary>
/// Mevcut bir değerlendirmenin puan veya yorumunu güncelleme (PUT /api/degerlendirmeler/{id}) istek DTO'su.
/// </summary>
public class DegerlendirmeGuncelleDto
{
    [Required(ErrorMessage = "Puan zorunludur.")]
    [Range(1, 5, ErrorMessage = "Puan 1 ile 5 arasında olmalıdır.")]
    public int Puan { get; set; }

    [StringLength(500, ErrorMessage = "Yorum en fazla 500 karakter olabilir.")]
    public string? Yorum { get; set; }
}

/// <summary>
/// Belirli bir yemeğin onaylı ortalama puanını ve 1–5 yıldız dağılımını döndüren özet DTO.
/// </summary>
public record YemekPuanOzetiDto(
    int YemekId,
    string YemekAdi,
    double? OrtalamaPuan,
    int ToplamDegerlendirme,
    Dictionary<int, int> PuanDagilimi);
