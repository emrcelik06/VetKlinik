using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Dtos;

// DTO (Data Transfer Object): API'nin dışarıya döndürdüğü / dışarıdan aldığı veri şekli.
// Entity'yi doğrudan döndürmüyoruz çünkü:
//  - gereksiz/gizli alanlar (ör. SahipId, navigation'lar) dışarı sızmasın
//  - navigation property'ler sonsuz döngüye (JSON cycle) yol açmasın
//  - API'nin şekli veritabanı değişse bile sabit kalsın

// ---------- Hizmet ----------
public record HizmetDto(int Id, string Ad, int SureDakika, decimal Ucret, string? Aciklama);

// POST /api/hizmetler için gelen veri (doğrulama kuralları burada)
public class HizmetOlusturDto
{
    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100)]
    public string Ad { get; set; } = "";

    [Range(5, 480, ErrorMessage = "Süre 5-480 dakika arasında olmalıdır.")]
    public int SureDakika { get; set; }

    [Range(0, 100000, ErrorMessage = "Geçerli bir ücret giriniz.")]
    public decimal Ucret { get; set; }

    [StringLength(500)]
    public string? Aciklama { get; set; }
}

// ---------- Veteriner ----------
public record VeterinerDto(int Id, string AdSoyad, string? Unvan, List<string> Uzmanliklar, List<string> Hizmetler);

public record UygunHekimDto(int VeterinerId, string AdSoyad, List<string> UygunSaatler);

// ---------- Aşı ----------
public record AsiDto(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi, string Durum);

public record AsiTakvimiDto(int HayvanId, string HayvanAdi, List<AsiDto> Gecmis, List<AsiDto> Yaklasan);

// ---------- Rapor ----------
public record HizmetRaporDto(string Hizmet, int RandevuSayisi, int TamamlananSayisi, decimal Ciro);
