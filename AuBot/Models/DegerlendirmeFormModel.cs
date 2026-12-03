using System.ComponentModel.DataAnnotations;

namespace AuBot.Models;

/// <summary>
/// Öğrenci puanlama (1–5) ve yorum ekleme/güncelleme formlarının ortak girdi modeli.
/// </summary>
public class DegerlendirmeFormInput
{
    [Required(ErrorMessage = "Lütfen 1 ile 5 arasında bir puan seçiniz.")]
    [Range(1, 5, ErrorMessage = "Puan 1 ile 5 arasında olmalıdır.")]
    [Display(Name = "Puan (1–5)")]
    public int Puan { get; set; }

    [StringLength(500, ErrorMessage = "Yorum en fazla 500 karakter olabilir.")]
    [Display(Name = "Yorum")]
    public string? Yorum { get; set; }
}

/// <summary>
/// Yıldız puanlama ve yorum form alanları kısmi görünümü (partial view) modeli.
/// </summary>
public class DegerlendirmeAlanlariViewModel
{
    public int Puan { get; set; }
    public string? Yorum { get; set; }
    public string AlanOnEki { get; set; } = "degerlendirme";
    public string PuanInputAdi { get; set; } = "Input.Puan";
    public string YorumInputAdi { get; set; } = "Input.Yorum";
}

/// <summary>
/// Ana sayfadaki Öğle / Akşam / Vejetaryen menü sekmesi içeriği için görünüm modeli.
/// </summary>
public class GunlukMenuSekmesiViewModel
{
    public Menu? Menu { get; set; }
    public string Baslik { get; set; } = string.Empty;
    public string BosMesaj { get; set; } = string.Empty;
    public string KapaliMesaj { get; set; } = string.Empty;
    public string ReturnUrl { get; set; } = "/";
    public Dictionary<int, (double Ortalama, int Sayi)> YemekPuanlari { get; set; } = new();
    public Dictionary<(int MenuId, int YemekId), int> KullaniciPuanlari { get; set; } = new();
}
