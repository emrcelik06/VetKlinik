using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.ViewModels;

public class AsiKaydiFormVM : IValidatableObject
{
    public int Id { get; set; }

    public int EvcilHayvanId { get; set; }

    // Sadece başlıkta göstermek için
    public string? HayvanAdi { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(80, ErrorMessage = "Aşı adı en fazla 80 karakter olabilir.")]
    [Display(Name = "Aşı Adı")]
    public string AsiAdi { get; set; } = "";

    [Required(ErrorMessage = "Aşının yapıldığı tarih zorunludur.")]
    [DataType(DataType.Date)]
    [Display(Name = "Yapıldığı Tarih")]
    public DateOnly? YapildigiTarih { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Sonraki Doz Tarihi")]
    public DateOnly? SonrakiDozTarihi { get; set; }

    // Sık kullanılan aşılar (öneri listesi; serbest yazı da kabul edilir)
    public static readonly string[] OrnekAsilar =
        { "Kuduz", "Karma (DHPPi)", "Leptospiroz", "Bordetella", "Karma (FVRCP)", "Lösemi (FeLV)", "İç Parazit", "Dış Parazit" };

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        if (YapildigiTarih is { } y && y > bugun)
            yield return new ValidationResult("Yapıldığı tarih gelecekte olamaz.", new[] { nameof(YapildigiTarih) });

        if (YapildigiTarih is { } y2 && SonrakiDozTarihi is { } s && s <= y2)
            yield return new ValidationResult("Sonraki doz, yapıldığı tarihten sonra olmalıdır.", new[] { nameof(SonrakiDozTarihi) });
    }
}
