using AuBot.Models;

namespace AuBot.Dtos;

/// <summary>
/// Seçenek/buton tabanlı sohbet botu (Web + Telegram) için standart eylem kodları.
/// </summary>
public static class BotSecenekKodu
{
    public const string BugunOgle = "bugun_ogle";
    public const string Ogle = "ogle";
    public const string Aksam = "aksam";
    public const string Vejetaryen = "vejetaryen";
    public const string ErtesiGunOgle = "ertesi_gun_ogle";
    public const string OncekiGunOgle = "onceki_gun_ogle";
    public const string TarihSec = "tarih_sec";
    public const string Puanlama = "puanlama";
    public const string Yardim = "yardim";

    // Hızlı puanlama (Hafta 7 – Yılmaz): "puanla_{yemekId}" yıldızları açar, "puan_{yemekId}_{1-5}" puanı kaydeder
    public const string YemekSec = "puanla_";
    public const string PuanVer = "puan_";
}

/// <summary>
/// İstemcinin (Web sohbet arayüzü veya Telegram botu) bir sonraki bot adımını istemek için gönderdiği DTO.
/// İstemci son yanıttaki <c>seciliTarih</c> ve <c>seciliOgun</c> değerlerini tıklanan butonun <c>kod</c> değeriyle geri gönderir.
/// </summary>
public class BotAdimIstegiDto
{
    /// <summary>
    /// Kullanıcının tıkladığı seçenek kodu (ör. "bugun_ogle", "aksam", "ogle", "vejetaryen", "ertesi_gun_ogle", "onceki_gun_ogle", "tarih_sec", "puanlama", "yardim").
    /// Boş bırakılırsa varsayılan olarak "bugun_ogle" uygulanır.
    /// </summary>
    public string? Secenek { get; set; } = BotSecenekKodu.BugunOgle;

    /// <summary>
    /// Kullanıcının mevcut bot oturumunda görüntülediği tarih. Belirtilmezse bugünün tarihi kullanılır.
    /// </summary>
    public DateOnly? Tarih { get; set; }

    /// <summary>
    /// Kullanıcının mevcut bot oturumunda görüntülediği öğün. Belirtilmezse Öğle (Ogle) kullanılır.
    /// </summary>
    public OgunTuru? Ogun { get; set; }
}

/// <summary>
/// Sohbet ekranında veya Telegram Inline Keyboard üzerinde gösterilecek tıklanabilir seçenek butonu.
/// </summary>
public record BotButonDto(
    string Kod,
    string Etiket);

/// <summary>
/// Bot yanıtında gösterilen tekil yemek bilgisi (kalori ve onaylı ortalama puan dahil).
/// </summary>
public record BotYemekDto(
    int YemekId,
    string Ad,
    string KategoriAdi,
    int Sira,
    int? Kalori,
    double? OrtalamaPuan,
    int DegerlendirmeSayisi);

/// <summary>
/// Bot yanıtında dönen günlük menü detayı.
/// </summary>
public record BotMenuDto(
    int? MenuId,
    DateOnly Tarih,
    string FormatliTarih,
    OgunTuru Ogun,
    string OgunAdi,
    int? ToplamKalori,
    bool TatilMi,
    string? Aciklama,
    bool MenuBulundu,
    List<BotYemekDto> Yemekler);

/// <summary>
/// Seçenek tabanlı sohbet botunun tek bir adımda ürettiği yanıt, menü verisi ve sonraki seçenek butonları.
/// </summary>
public record BotAdimYanitDto(
    string Secenek,
    DateOnly SeciliTarih,
    string FormatliTarih,
    OgunTuru SeciliOgun,
    string SeciliOgunAdi,
    bool BugunMu,
    bool IleriTarihteMi,
    string Baslik,
    string Mesaj,
    BotMenuDto? Menu,
    List<BotButonDto> SecenekButonlari);
