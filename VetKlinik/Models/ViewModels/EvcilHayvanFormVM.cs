using System.ComponentModel.DataAnnotations;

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

    public static readonly string[] Turler =
        { "Kedi", "Köpek", "Kuş", "Tavşan", "Hamster", "Balık", "Sürüngen", "Diğer" };

    // Sunucu tarafı iş kuralları (attribute ile ifade edilemeyenler)
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (DogumTarihi is { } d && d > DateOnly.FromDateTime(DateTime.Today))
            yield return new ValidationResult("Doğum tarihi gelecekte olamaz.", new[] { nameof(DogumTarihi) });

        if (!Turler.Contains(Tur))
            yield return new ValidationResult("Listeden geçerli bir tür seçiniz.", new[] { nameof(Tur) });
    }
}
