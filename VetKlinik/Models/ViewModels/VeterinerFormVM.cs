using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace VetKlinik.Models.ViewModels;

// Veteriner ekleme/düzenleme formu.
// Entity'yi doğrudan forma bağlamak yerine ViewModel kullanıyoruz çünkü form;
// checkbox listeleri, haftalık müsaitlik tablosu ve hesap bilgisi (e-posta/şifre)
// gibi entity'de birebir karşılığı olmayan alanlar içeriyor.
public class VeterinerFormVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = "";

    [StringLength(30, ErrorMessage = "Unvan en fazla 30 karakter olabilir.")]
    [Display(Name = "Unvan")]
    public string? Unvan { get; set; }

    // --- Sisteme giriş hesabı (isteğe bağlı) ---
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [Display(Name = "Giriş E-postası")]
    public string? Email { get; set; }

    [DataType(DataType.Password)]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Şifre en az {2} karakter olmalıdır.")]
    [Display(Name = "Şifre")]
    public string? Sifre { get; set; }

    // Düzenlemede: veterinerin zaten bir hesabı var mı?
    public string? MevcutEmail { get; set; }

    // --- Çoka-çok seçimler (checkbox) ---
    public List<int> SeciliUzmanlikIdleri { get; set; } = new();
    public List<int> SeciliHizmetIdleri { get; set; } = new();

    // --- Haftalık müsaitlik (her gün için 1 satır) ---
    public List<GunMusaitlikVM> Gunler { get; set; } = new();

    // --- Sadece ekranda göstermek için (formdan gelmez, doğrulanmaz) ---
    [ValidateNever] public List<Uzmanlik> TumUzmanliklar { get; set; } = new();
    [ValidateNever] public List<Hizmet> TumHizmetler { get; set; } = new();

    // Pazartesi'den başlayan gün sırası
    public static readonly DayOfWeek[] GunSirasi =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    };

    public static string GunAdi(DayOfWeek gun) =>
        CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetDayName(gun);

    public static string GunKisa(DayOfWeek gun) =>
        CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetAbbreviatedDayName(gun);
}

public class GunMusaitlikVM
{
    public DayOfWeek Gun { get; set; }
    public bool Aktif { get; set; }
    public TimeOnly Baslangic { get; set; } = new(9, 0);
    public TimeOnly Bitis { get; set; } = new(17, 0);
}
