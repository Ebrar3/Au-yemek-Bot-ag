using System.ComponentModel.DataAnnotations;
using AuBot.Models;

namespace AuBot.Dtos;

/// <summary>
/// Bir menü içinde yer alan yemeğin sıra, kalori ve onaylı puan özetini temsil eden DTO.
/// </summary>
public record MenuYemekDto(
    int YemekId,
    string YemekAdi,
    int? KategoriId,
    string KategoriAdi,
    int? Kalori,
    int Sira,
    double? OrtalamaPuan,
    int DegerlendirmeSayisi);

/// <summary>
/// Günlük yemekhane menüsünü yemek listesiyle birlikte döndüren Web API DTO'su.
/// </summary>
public record MenuDto(
    int Id,
    DateOnly Tarih,
    OgunTuru Ogun,
    string OgunAdi,
    int? ToplamKalori,
    bool TatilMi,
    string? Aciklama,
    int? MenuYuklemeId,
    List<MenuYemekDto> Yemekler);

/// <summary>
/// Yeni menü oluşturma (POST /api/menuler) istek DTO'su.
/// </summary>
public class MenuOlusturDto
{
    [Required(ErrorMessage = "Menü tarihi zorunludur.")]
    public DateOnly Tarih { get; set; }

    [Required(ErrorMessage = "Öğün türü zorunludur.")]
    [EnumDataType(typeof(OgunTuru), ErrorMessage = "Geçerli bir öğün türü giriniz (Ogle, Aksam, Vejetaryen).")]
    public OgunTuru Ogun { get; set; } = OgunTuru.Ogle;

    public bool TatilMi { get; set; }

    [StringLength(200, ErrorMessage = "Açıklama en fazla 200 karakter olabilir.")]
    public string? Aciklama { get; set; }

    [Range(0, 10000, ErrorMessage = "Toplam kalori değeri 0 ile 10000 kkal arasında olmalıdır.")]
    public int? ToplamKalori { get; set; }

    /// <summary>
    /// Menüde yer alacak yemeklerin sırasıyla YemekId listesi (tatil değilse en az 1 yemek).
    /// </summary>
    public List<int> YemekIdler { get; set; } = new();
}

/// <summary>
/// Mevcut bir menüyü güncelleme (PUT /api/menuler/{id}) istek DTO'su.
/// </summary>
public class MenuGuncelleDto : MenuOlusturDto
{
}
