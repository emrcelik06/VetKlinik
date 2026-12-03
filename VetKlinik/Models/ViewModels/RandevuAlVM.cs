using VetKlinik.Services;

namespace VetKlinik.Models.ViewModels;

// "Randevu Al" sayfası: 1) hayvan + hizmet + tarih seçilir, 2) uygun saatler listelenir
public class RandevuAlVM
{
    public int? HayvanId { get; set; }
    public int? HizmetId { get; set; }
    public DateOnly? Tarih { get; set; }

    public List<EvcilHayvan> Hayvanlar { get; set; } = new();
    public List<Hizmet> Hizmetler { get; set; } = new();

    // Seçimler tamsa doldurulur
    public Hizmet? SecilenHizmet { get; set; }
    public List<RandevuServisi.HekimUygunluk> Uygunluklar { get; set; } = new();

    public bool SecimTamam => HayvanId is not null && HizmetId is not null && Tarih is not null;
}
