using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace VetKlinik.Models.ViewModels;

// Evcil hayvan ekleme/düzenleme formu.
// SahipId formda YOK: sahibi her zaman giriş yapmış kullanıcıdır (sunucu belirler).
// Böylece kullanıcı formu kurcalayıp hayvanı başkasının adına kaydedemez.
public class EvcilHayvanFormVM : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Hayvanın adı zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla 50 karakter olabilir.")]
    [Display(Name = "Adı")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Tür seçiniz.")]
    [StringLength(30)]
    [Display(Name = "Tür")]
    public string Tur { get; set; } = "";

    [StringLength(50, ErrorMessage = "Irk en fazla 50 karakter olabilir.")]
    [Display(Name = "Irk")]
    public string? Irk { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(0.01, 200, ErrorMessage = "Kilo 0,01 ile 200 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal? Kilo { get; set; }

    // Fotoğraf (isteğe bağlı). IFormFile = formdan yüklenen dosya
    [Display(Name = "Fotoğraf")]
    public IFormFile? Fotograf { get; set; }

    // Düzenlemede mevcut fotoğrafı göstermek için (kaydederken veritabanındaki değer esas alınır)
    public string? MevcutFotograf { get; set; }

    public static readonly string[] IzinliUzantilar = { ".jpg", ".jpeg", ".png", ".webp" };
    public const long MaksFotografBoyutu = 2 * 1024 * 1024;   // 2 MB

    public static readonly string[] Turler =
        { "Kedi", "Köpek", "Kuş", "Tavşan", "Hamster", "Balık", "Sürüngen", "Diğer" };

    // Sunucu tarafı iş kuralları (attribute ile ifade edilemeyenler)
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (DogumTarihi is { } d && d > DateOnly.FromDateTime(DateTime.Today))
            yield return new ValidationResult("Doğum tarihi gelecekte olamaz.", new[] { nameof(DogumTarihi) });

        if (!Turler.Contains(Tur))
            yield return new ValidationResult("Listeden geçerli bir tür seçiniz.", new[] { nameof(Tur) });

        // Fotoğraf: sadece resim uzantıları ve en fazla 2 MB
        if (Fotograf is not null)
        {
            var uzanti = Path.GetExtension(Fotograf.FileName).ToLowerInvariant();
            if (!IzinliUzantilar.Contains(uzanti))
                yield return new ValidationResult("Fotoğraf JPG, PNG veya WEBP olmalıdır.", new[] { nameof(Fotograf) });
            if (Fotograf.Length > MaksFotografBoyutu)
                yield return new ValidationResult("Fotoğraf en fazla 2 MB olabilir.", new[] { nameof(Fotograf) });
        }
    }
}
