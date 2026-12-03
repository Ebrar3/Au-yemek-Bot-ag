namespace AuBot.Dtos;

/// <summary>
/// Kategori listeleme uç noktasında döndürülen kategori özeti DTO'su.
/// </summary>
public record KategoriOzetDto(
    int Id,
    string Ad,
    int? Sira,
    int YemekSayisi);

/// <summary>
/// Yemek listeleme ve sıralama uç noktalarında kategori ve ortalama puan bilgisiyle döndürülen DTO.
/// </summary>
public record YemekOzetDto(
    int Id,
    string Ad,
    int? KategoriId,
    string KategoriAdi,
    int? Kalori,
    double? OrtalamaPuan,
    int DegerlendirmeSayisi);

/// <summary>
/// Tekil yemek detay sorgusunda puan dağılımı ve son onaylı öğrenci yorumlarıyla birlikte döndürülen DTO.
/// </summary>
public record YemekDetayDto(
    int Id,
    string Ad,
    string AramaAdi,
    int? KategoriId,
    string KategoriAdi,
    int? Kalori,
    double? OrtalamaPuan,
    int DegerlendirmeSayisi,
    Dictionary<int, int> PuanDagilimi,
    List<DegerlendirmeDto> SonDegerlendirmeler);

/// <summary>
/// En beğenilen ve en az beğenilen yemek sıralamalarını içeren API yanıt DTO'su.
/// </summary>
public record YemekSiralamaSonucDto(
    int DegerlendirilenYemekSayisi,
    int ToplamOnayliDegerlendirme,
    double GenelOrtalamaPuan,
    List<YemekOzetDto> EnBegenilenler,
    List<YemekOzetDto> EnAzBegenilenler);
