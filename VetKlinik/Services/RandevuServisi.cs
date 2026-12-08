using System.Globalization;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Randevu ile ilgili TÜM iş kuralları burada (tek yer):
//   - uygun saatlerin hesaplanması
//   - randevu oluştururken müsaitlik + çakışma kontrolü (hizmet süresi dahil)
//   - onay / ret / tamamlama (muayene notu) / iptal durum geçişleri
// MVC sayfaları, REST API ve MCP araçları bu servisi çağırır.
public class RandevuServisi
{
    private readonly ApplicationDbContext _db;
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    // Uygun saatler bu aralıklarla listelenir (09:00, 09:15, 09:30 ...)
    public const int SlotDakika = 15;

    public RandevuServisi(ApplicationDbContext db) => _db = db;

    // İşlem sonucu: başarılı mı + kullanıcıya gösterilecek mesaj
    public record IslemSonucu(bool Basarili, string Mesaj, Randevu? Randevu = null);

    // Bir hekimin o gün için uygun başlangıç saatleri
    public record HekimUygunluk(int VeterinerId, string AdSoyad, string? Unvan, List<TimeOnly> Saatler);

    // =================================================================
    // UYGUN SAATLER
    // =================================================================
    public async Task<List<HekimUygunluk>> UygunSaatler(int hizmetId, DateOnly tarih)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null) return new();

        var gun = tarih.DayOfWeek;
        var sure = TimeSpan.FromMinutes(hizmet.SureDakika);

        // Bu hizmeti veren hekimler + sadece o günün müsaitlikleri
        var hekimler = await _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.Musaitlikler.Where(m => m.Gun == gun))
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();

        // Klinik o gün kapalıysa kimseye saat önerme
        var klinik = await _db.CalismaSaatleri.AsNoTracking().FirstOrDefaultAsync(c => c.Gun == gun);
        var klinikAcik = klinik is not null && !klinik.KapaliMi;

        var dolu = await DoluAraliklar(hekimler.Select(h => h.Id).ToList(), tarih);
        var simdi = DateTime.Now;
        var sonuc = new List<HekimUygunluk>();

        foreach (var hekim in hekimler)
        {
            var saatler = new List<TimeOnly>();
            foreach (var m in hekim.Musaitlikler.OrderBy(m => m.Baslangic))
            {
                // Hizmet süresi müsaitlik aralığına sığdığı sürece 15 dk'lık adımlarla dene
                for (var t = m.Baslangic.ToTimeSpan(); t + sure <= m.Bitis.ToTimeSpan(); t += TimeSpan.FromMinutes(SlotDakika))
                {
                    var bas = tarih.ToDateTime(TimeOnly.FromTimeSpan(t));
                    var bit = bas + sure;
                    if (!klinikAcik) continue;                                          // klinik kapalı
                    if (TimeOnly.FromTimeSpan(t) < klinik!.Acilis ||
                        TimeOnly.FromTimeSpan(t + sure) > klinik.Kapanis) continue;     // klinik saatleri dışı
                    if (bas <= simdi) continue;                                         // geçmiş saat
                    if (dolu.Any(d => d.VeterinerId == hekim.Id && Cakisir(bas, bit, d.Baslangic, d.Bitis))) continue;
                    saatler.Add(TimeOnly.FromTimeSpan(t));
                }
            }
            sonuc.Add(new HekimUygunluk(hekim.Id, hekim.AdSoyad, hekim.Unvan, saatler));
        }
        return sonuc;
    }

    // =================================================================
    // RANDEVU OLUŞTUR  (durum: Bekliyor)
    // =================================================================
    public async Task<IslemSonucu> Olustur(string sahipId, int hayvanId, int hizmetId, int veterinerId, DateTime baslangic)
    {
        // 1) Hayvan bu kullanıcının mı?
        var hayvan = await _db.EvcilHayvanlar.AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == hayvanId && h.SahipId == sahipId);
        if (hayvan is null)
            return new(false, "Evcil hayvan bulunamadı.");

        // 2) Hizmet ve hekim var mı, hekim bu hizmeti veriyor mu?
        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId);
        if (hizmet is null)
            return new(false, "Hizmet bulunamadı.");

        var gun = baslangic.DayOfWeek;
        var hekim = await _db.Veterinerler.AsNoTracking()
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler.Where(m => m.Gun == gun))
            .FirstOrDefaultAsync(v => v.Id == veterinerId);
        if (hekim is null)
            return new(false, "Hekim bulunamadı.");
        if (!hekim.Hizmetler.Any(h => h.Id == hizmetId))
            return new(false, $"{hekim.AdSoyad} \"{hizmet.Ad}\" hizmetini vermiyor.");

        // 3) Zaman kontrolleri
        baslangic = new DateTime(baslangic.Year, baslangic.Month, baslangic.Day, baslangic.Hour, baslangic.Minute, 0);
        var bitis = baslangic.AddMinutes(hizmet.SureDakika);
        var tarih = DateOnly.FromDateTime(baslangic);
        var gunAdi = Tr.DateTimeFormat.GetDayName(gun);

        if (baslangic <= DateTime.Now)
            return new(false, "Geçmiş bir tarih/saate randevu alınamaz.");

        var klinik = await _db.CalismaSaatleri.AsNoTracking().FirstOrDefaultAsync(c => c.Gun == gun);
        if (klinik is null || klinik.KapaliMi)
            return new(false, $"Klinik {gunAdi} günleri kapalıdır.");
        if (bitis.Date != baslangic.Date ||
            TimeOnly.FromDateTime(baslangic) < klinik.Acilis || TimeOnly.FromDateTime(bitis) > klinik.Kapanis)
            return new(false, $"Klinik {gunAdi} günü {klinik.Acilis:HH\\:mm}–{klinik.Kapanis:HH\\:mm} arası açıktır.");

        // 4) Hekimin müsaitliği: [başlangıç, başlangıç + hizmet süresi] tamamen bir müsaitlik aralığına sığmalı
        var bas = TimeOnly.FromDateTime(baslangic);
        var bit = TimeOnly.FromDateTime(bitis);
        var sigiyor = bitis.Date == baslangic.Date &&
                      hekim.Musaitlikler.Any(m => m.Baslangic <= bas && bit <= m.Bitis);
        if (!sigiyor)
        {
            if (hekim.Musaitlikler.Count == 0)
                return new(false, $"{hekim.AdSoyad} {gunAdi} günleri çalışmıyor.");

            var araliklar = string.Join(", ", hekim.Musaitlikler.OrderBy(m => m.Baslangic)
                .Select(m => $"{m.Baslangic:HH\\:mm}–{m.Bitis:HH\\:mm}"));
            return new(false,
                $"{hekim.AdSoyad} {gunAdi} günü {araliklar} arasında müsait. " +
                $"\"{hizmet.Ad}\" {hizmet.SureDakika} dk sürdüğü için {bas:HH\\:mm}–{bit:HH\\:mm} aralığı bu saatlere sığmıyor." +
                await OneriMetni(hizmetId, tarih, veterinerId));
        }

        // 5) Çakışma: hekimin bekleyen/onaylı randevularıyla üst üste biniyor mu?
        var cakisan = await _db.Randevular.AsNoTracking()
            .Where(r => r.VeterinerId == veterinerId &&
                        (r.Durum == RandevuDurum.Bekliyor || r.Durum == RandevuDurum.Onaylandi) &&
                        r.Baslangic < bitis && r.Bitis > baslangic)
            .OrderBy(r => r.Baslangic)
            .FirstOrDefaultAsync();
        if (cakisan is not null)
            return new(false,
                $"{hekim.AdSoyad} {cakisan.Baslangic:HH\\:mm}–{cakisan.Bitis:HH\\:mm} arasında başka bir randevuda. " +
                $"\"{hizmet.Ad}\" {hizmet.SureDakika} dk sürdüğü için {bas:HH\\:mm}–{bit:HH\\:mm} aralığı çakışıyor." +
                await OneriMetni(hizmetId, tarih, veterinerId));

        // 6) Aynı hayvanın aynı saatte başka randevusu olmasın
        var hayvanMesgul = await _db.Randevular.AnyAsync(r =>
            r.EvcilHayvanId == hayvanId &&
            (r.Durum == RandevuDurum.Bekliyor || r.Durum == RandevuDurum.Onaylandi) &&
            r.Baslangic < bitis && r.Bitis > baslangic);
        if (hayvanMesgul)
            return new(false, $"{hayvan.Ad} için bu saatlerde zaten bir randevu var.");

        // 7) Kaydet — süre ve ücret o anki hizmetten kopyalanır
        var randevu = new Randevu
        {
            EvcilHayvanId = hayvanId,
            VeterinerId = veterinerId,
            HizmetId = hizmetId,
            Baslangic = baslangic,
            Bitis = bitis,
            SureDakika = hizmet.SureDakika,
            Ucret = hizmet.Ucret,
            Durum = RandevuDurum.Bekliyor,
            OlusturmaTarihi = DateTime.Now
        };
        _db.Randevular.Add(randevu);
        await _db.SaveChangesAsync();

        return new(true,
            $"{hayvan.Ad} için {baslangic.ToString("dd MMMM yyyy dddd HH:mm", Tr)} tarihli \"{hizmet.Ad}\" randevusu oluşturuldu. " +
            "Hekim onayı bekleniyor.", randevu);
    }

    // =================================================================
    // LİSTELER
    // =================================================================
    private IQueryable<Randevu> Detayli() => _db.Randevular.AsNoTracking()
        .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
        .Include(r => r.Hizmet)
        .Include(r => r.Veteriner);

    public Task<List<Randevu>> SahibinRandevulari(string sahipId) =>
        Detayli().Where(r => r.EvcilHayvan!.SahipId == sahipId)
                 .OrderByDescending(r => r.Baslangic).ToListAsync();

    // Giriş yapan kullanıcı bir veterinere bağlı mı?
    public Task<Veteriner?> KullanicininHekimi(string kullaniciId) =>
        _db.Veterinerler.AsNoTracking().FirstOrDefaultAsync(v => v.KullaniciId == kullaniciId);

    public Task<List<Randevu>> HekiminRandevulari(int veterinerId, RandevuDurum? durum) =>
        Detayli().Where(r => r.VeterinerId == veterinerId && (durum == null || r.Durum == durum))
                 .OrderBy(r => r.Baslangic).ToListAsync();

    public Task<List<Randevu>> TumRandevular(RandevuDurum? durum) =>
        Detayli().Where(r => durum == null || r.Durum == durum)
                 .OrderByDescending(r => r.Baslangic).ToListAsync();

    public Task<Randevu?> HekimIcinGetir(int randevuId, string kullaniciId, bool admin) =>
        Detayli().FirstOrDefaultAsync(r => r.Id == randevuId && (admin || r.Veteriner!.KullaniciId == kullaniciId));

    // =================================================================
    // DURUM GEÇİŞLERİ
    //   Bekliyor  → Onaylandi | Reddedildi   (hekimin kendisi veya Admin)
    //   Bekliyor/Onaylandi → IptalEdildi     (hayvan sahibi, randevu saatinden önce)
    //   Onaylandi → Tamamlandi + muayene notu (hekimin kendisi veya Admin)
    // =================================================================

    // admin=false ise sadece kendi randevusuna işlem yapabilir
    private Task<Randevu?> YetkiliRandevu(int id, string kullaniciId, bool admin) =>
        _db.Randevular
           .Include(r => r.Veteriner)
           .Include(r => r.EvcilHayvan)
           .FirstOrDefaultAsync(r => r.Id == id && (admin || r.Veteriner!.KullaniciId == kullaniciId));

    public async Task<IslemSonucu> Onayla(int id, string kullaniciId, bool admin)
    {
        var r = await YetkiliRandevu(id, kullaniciId, admin);
        if (r is null) return new(false, "Randevu bulunamadı.");
        if (r.Durum != RandevuDurum.Bekliyor) return new(false, "Sadece bekleyen randevular onaylanabilir.");

        r.Durum = RandevuDurum.Onaylandi;
        await _db.SaveChangesAsync();
        return new(true, $"{r.EvcilHayvan?.Ad} – {r.Baslangic:dd.MM.yyyy HH\\:mm} randevusu onaylandı.", r);
    }

    public async Task<IslemSonucu> Reddet(int id, string kullaniciId, bool admin, string? neden)
    {
        var r = await YetkiliRandevu(id, kullaniciId, admin);
        if (r is null) return new(false, "Randevu bulunamadı.");
        if (r.Durum != RandevuDurum.Bekliyor) return new(false, "Sadece bekleyen randevular reddedilebilir.");

        r.Durum = RandevuDurum.Reddedildi;
        r.RedNedeni = string.IsNullOrWhiteSpace(neden) ? null : neden.Trim()[..Math.Min(neden.Trim().Length, 250)];
        await _db.SaveChangesAsync();
        return new(true, $"{r.EvcilHayvan?.Ad} – {r.Baslangic:dd.MM.yyyy HH\\:mm} randevusu reddedildi.", r);
    }

    public async Task<IslemSonucu> Tamamla(int id, string kullaniciId, bool admin, string? muayeneNotu)
    {
        var r = await YetkiliRandevu(id, kullaniciId, admin);
        if (r is null) return new(false, "Randevu bulunamadı.");
        if (r.Durum is not (RandevuDurum.Onaylandi or RandevuDurum.Tamamlandi))
            return new(false, "Sadece onaylanmış randevular tamamlanabilir.");
        if (r.Baslangic.Date > DateTime.Today)
            return new(false, "İleri tarihli bir randevu henüz tamamlanamaz.");
        if (string.IsNullOrWhiteSpace(muayeneNotu))
            return new(false, "Muayene notu boş olamaz.");

        r.Durum = RandevuDurum.Tamamlandi;
        r.MuayeneNotu = muayeneNotu.Trim();
        await _db.SaveChangesAsync();
        return new(true, $"{r.EvcilHayvan?.Ad} randevusu tamamlandı, muayene notu kaydedildi.", r);
    }

    // Admin: kaydı tamamen sil.
    // İş kuralı: sadece reddedilmiş / iptal edilmiş randevular silinebilir;
    // bekleyen, onaylı ve tamamlanmış randevular kayıt ve ciro raporu için saklanır.
    public async Task<IslemSonucu> Sil(int id)
    {
        var r = await _db.Randevular.Include(x => x.EvcilHayvan).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null) return new(false, "Randevu bulunamadı.");
        if (r.Durum is not (RandevuDurum.Reddedildi or RandevuDurum.IptalEdildi))
            return new(false, "Sadece reddedilmiş veya iptal edilmiş randevular silinebilir.");

        _db.Randevular.Remove(r);
        await _db.SaveChangesAsync();
        return new(true, $"{r.EvcilHayvan?.Ad} – {r.Baslangic:dd.MM.yyyy HH\\:mm} randevusu silindi.");
    }

    public async Task<IslemSonucu> IptalEt(int id, string sahipId)
    {
        var r = await _db.Randevular.Include(x => x.EvcilHayvan)
            .FirstOrDefaultAsync(x => x.Id == id && x.EvcilHayvan!.SahipId == sahipId);
        if (r is null) return new(false, "Randevu bulunamadı.");
        if (r.Durum is not (RandevuDurum.Bekliyor or RandevuDurum.Onaylandi))
            return new(false, "Bu randevu iptal edilemez.");
        if (r.Baslangic <= DateTime.Now)
            return new(false, "Saati geçmiş bir randevu iptal edilemez.");

        r.Durum = RandevuDurum.IptalEdildi;
        await _db.SaveChangesAsync();
        return new(true, $"{r.EvcilHayvan?.Ad} – {r.Baslangic:dd.MM.yyyy HH\\:mm} randevusu iptal edildi.", r);
    }

    // =================================================================
    // YARDIMCILAR
    // =================================================================

    // İki zaman aralığı çakışıyor mu?  [a1, a2) ile [b1, b2)
    public static bool Cakisir(DateTime a1, DateTime a2, DateTime b1, DateTime b2) => a1 < b2 && a2 > b1;

    private record DoluAralik(int VeterinerId, DateTime Baslangic, DateTime Bitis);

    // Hekimlerin o günkü bekleyen/onaylı randevuları
    private async Task<List<DoluAralik>> DoluAraliklar(List<int> hekimIdleri, DateOnly tarih)
    {
        var gunBas = tarih.ToDateTime(TimeOnly.MinValue);
        var gunSon = gunBas.AddDays(1);
        return await _db.Randevular.AsNoTracking()
            .Where(r => hekimIdleri.Contains(r.VeterinerId) &&
                        (r.Durum == RandevuDurum.Bekliyor || r.Durum == RandevuDurum.Onaylandi) &&
                        r.Baslangic < gunSon && r.Bitis > gunBas)
            .Select(r => new DoluAralik(r.VeterinerId, r.Baslangic, r.Bitis))
            .ToListAsync();
    }

    // Hata mesajına "o gün için ilk uygun saatler" önerisini ekler
    private async Task<string> OneriMetni(int hizmetId, DateOnly tarih, int veterinerId)
    {
        var uygun = (await UygunSaatler(hizmetId, tarih)).FirstOrDefault(h => h.VeterinerId == veterinerId);
        if (uygun is null || uygun.Saatler.Count == 0) return " Bu hekimin o gün için boş saati kalmadı.";
        return " Uygun saatler: " + string.Join(", ", uygun.Saatler.Take(6).Select(s => s.ToString("HH:mm"))) +
               (uygun.Saatler.Count > 6 ? " ..." : "");
    }

    public static string DurumMetni(RandevuDurum d) => d switch
    {
        RandevuDurum.Bekliyor => "Bekliyor",
        RandevuDurum.Onaylandi => "Onaylandı",
        RandevuDurum.Reddedildi => "Reddedildi",
        RandevuDurum.Tamamlandi => "Tamamlandı",
        RandevuDurum.IptalEdildi => "İptal Edildi",
        _ => d.ToString()
    };
}
