using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.ViewModels;

namespace VetKlinik.Services;

// Evcil hayvan ve aşı kayıtlarıyla ilgili TÜM iş kuralları burada.
//
// En önemli kural (yetkilendirme): Her metot "sahipId" alır ve sorgular
// daima "h.SahipId == sahipId" ile filtrelenir. Böylece bir üye, adres
// çubuğunda id değiştirse bile başkasının hayvanına/aşısına ulaşamaz:
// kayıt yoksa da, başkasınınsa da sonuç aynıdır → null (404).
//
// MVC controller'ları, ileride REST API ve MCP araçları da bu servisi kullanacak.
public class EvcilHayvanServisi
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;   // wwwroot klasörünün yolunu verir

    public EvcilHayvanServisi(ApplicationDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    // ======================= Evcil Hayvan =======================

    public Task<List<EvcilHayvan>> SahibinHayvanlari(string sahipId) =>
        _db.EvcilHayvanlar
            .AsNoTracking()
            .Include(h => h.AsiKayitlari)
            .Where(h => h.SahipId == sahipId)
            .OrderBy(h => h.Ad)
            .ToListAsync();

    public Task<EvcilHayvan?> Getir(int id, string sahipId) =>
        _db.EvcilHayvanlar
            .AsNoTracking()
            .Include(h => h.AsiKayitlari)
            .FirstOrDefaultAsync(h => h.Id == id && h.SahipId == sahipId);

    // MCP için: "Pamuk'un aşıları" → ada göre (büyük/küçük harf duyarsız), yine sadece kendi hayvanları
    public Task<List<EvcilHayvan>> AdaGoreBul(string ad, string sahipId) =>
        _db.EvcilHayvanlar
            .AsNoTracking()
            .Include(h => h.AsiKayitlari)
            .Where(h => h.SahipId == sahipId && h.Ad.ToLower() == ad.Trim().ToLower())
            .ToListAsync();

    public async Task<EvcilHayvan> Ekle(EvcilHayvanFormVM vm, string sahipId)
    {
        var hayvan = new EvcilHayvan { SahipId = sahipId };
        Aktar(vm, hayvan);
        if (vm.Fotograf is not null)
            hayvan.FotografYolu = await FotografKaydet(vm.Fotograf);
        _db.EvcilHayvanlar.Add(hayvan);
        await _db.SaveChangesAsync();
        return hayvan;
    }

    public async Task<bool> Guncelle(int id, EvcilHayvanFormVM vm, string sahipId)
    {
        var hayvan = await _db.EvcilHayvanlar.FirstOrDefaultAsync(h => h.Id == id && h.SahipId == sahipId);
        if (hayvan is null) return false;

        Aktar(vm, hayvan);
        if (vm.Fotograf is not null)
        {
            FotografSil(hayvan.FotografYolu);                       // eski fotoğraf diskten silinir
            hayvan.FotografYolu = await FotografKaydet(vm.Fotograf);
        }
        await _db.SaveChangesAsync();
        return true;
    }

    // Dönüş: null = başarılı, metin = neden silinemediği
    public async Task<string?> Sil(int id, string sahipId)
    {
        var hayvan = await _db.EvcilHayvanlar.FirstOrDefaultAsync(h => h.Id == id && h.SahipId == sahipId);
        if (hayvan is null) return "Kayıt bulunamadı.";

        if (await _db.Randevular.AnyAsync(r => r.EvcilHayvanId == id))
            return $"{hayvan.Ad} adına randevu kayıtları olduğu için silinemez.";

        _db.EvcilHayvanlar.Remove(hayvan);   // aşı kayıtları da silinir (cascade)
        await _db.SaveChangesAsync();
        FotografSil(hayvan.FotografYolu);
        return null;
    }

    public static EvcilHayvanFormVM FormaAktar(EvcilHayvan h) => new()
    {
        Id = h.Id,
        Ad = h.Ad,
        Tur = h.Tur,
        Irk = h.Irk,
        DogumTarihi = h.DogumTarihi,
        Kilo = h.Kilo,
        MevcutFotograf = h.FotografYolu
    };

    private static void Aktar(EvcilHayvanFormVM vm, EvcilHayvan h)
    {
        h.Ad = vm.Ad.Trim();
        h.Tur = vm.Tur;
        h.Irk = string.IsNullOrWhiteSpace(vm.Irk) ? null : vm.Irk.Trim();
        h.DogumTarihi = vm.DogumTarihi;
        h.Kilo = vm.Kilo ?? 0;
    }

    // ======================= Fotoğraf =======================

    // Dosyayı wwwroot/uploads/hayvanlar klasörüne benzersiz bir adla kaydeder,
    // veritabanına yazılacak adresi döner. Örn: /uploads/hayvanlar/3f2a...e1.jpg
    private async Task<string> FotografKaydet(IFormFile dosya)
    {
        var klasor = Path.Combine(_env.WebRootPath, "uploads", "hayvanlar");
        Directory.CreateDirectory(klasor);   // yoksa oluşturur

        // Kullanıcının dosya adını kullanmıyoruz: çakışma ve zararlı ad riskine karşı GUID
        var dosyaAdi = Guid.NewGuid().ToString("N") + Path.GetExtension(dosya.FileName).ToLowerInvariant();

        using var akis = new FileStream(Path.Combine(klasor, dosyaAdi), FileMode.Create);
        await dosya.CopyToAsync(akis);

        return "/uploads/hayvanlar/" + dosyaAdi;
    }

    private void FotografSil(string? yol)
    {
        if (string.IsNullOrEmpty(yol)) return;
        var tamYol = Path.Combine(_env.WebRootPath, yol.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(tamYol)) File.Delete(tamYol);
    }

    // ======================= Aşı Kayıtları =======================

    // Aşının sahibi kontrolü, bağlı olduğu hayvan üzerinden yapılır
    public Task<AsiKaydi?> AsiGetir(int asiId, string sahipId) =>
        _db.AsiKayitlari
            .AsNoTracking()
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == asiId && a.EvcilHayvan!.SahipId == sahipId);

    public async Task<bool> AsiEkle(AsiKaydiFormVM vm, string sahipId)
    {
        var sahibiMi = await _db.EvcilHayvanlar.AnyAsync(h => h.Id == vm.EvcilHayvanId && h.SahipId == sahipId);
        if (!sahibiMi) return false;

        _db.AsiKayitlari.Add(new AsiKaydi
        {
            EvcilHayvanId = vm.EvcilHayvanId,
            AsiAdi = vm.AsiAdi.Trim(),
            YapildigiTarih = vm.YapildigiTarih!.Value,
            SonrakiDozTarihi = vm.SonrakiDozTarihi
        });
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> AsiGuncelle(int asiId, AsiKaydiFormVM vm, string sahipId)
    {
        var asi = await _db.AsiKayitlari
            .FirstOrDefaultAsync(a => a.Id == asiId && a.EvcilHayvan!.SahipId == sahipId);
        if (asi is null) return false;

        asi.AsiAdi = vm.AsiAdi.Trim();
        asi.YapildigiTarih = vm.YapildigiTarih!.Value;
        asi.SonrakiDozTarihi = vm.SonrakiDozTarihi;
        await _db.SaveChangesAsync();
        return true;
    }

    // Dönüş: silinen aşının hayvan id'si (geri yönlendirme için); yoksa null
    public async Task<int?> AsiSil(int asiId, string sahipId)
    {
        var asi = await _db.AsiKayitlari
            .FirstOrDefaultAsync(a => a.Id == asiId && a.EvcilHayvan!.SahipId == sahipId);
        if (asi is null) return null;

        _db.AsiKayitlari.Remove(asi);
        await _db.SaveChangesAsync();
        return asi.EvcilHayvanId;
    }

    // ======================= Yardımcılar =======================

    public enum AsiDurumu { Tamamlandi, Yaklasiyor, Gecikti, Planli }

    // Aşı satırının durumu: sonraki doz geçmiş mi, 30 gün içinde mi?
    public static AsiDurumu Durum(AsiKaydi a)
    {
        if (a.SonrakiDozTarihi is null) return AsiDurumu.Tamamlandi;
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        if (a.SonrakiDozTarihi < bugun) return AsiDurumu.Gecikti;
        if (a.SonrakiDozTarihi <= bugun.AddDays(30)) return AsiDurumu.Yaklasiyor;
        return AsiDurumu.Planli;
    }

    public static string Yas(DateOnly? dogum)
    {
        if (dogum is null) return "-";
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        int ay = (bugun.Year - dogum.Value.Year) * 12 + bugun.Month - dogum.Value.Month;
        if (bugun.Day < dogum.Value.Day) ay--;
        if (ay < 1) return "1 aydan küçük";
        return ay < 12 ? $"{ay} aylık" : $"{ay / 12} yaş" + (ay % 12 > 0 ? $" {ay % 12} ay" : "");
    }
}
