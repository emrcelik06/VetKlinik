using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetKlinik.Data;
using VetKlinik.Services;

namespace VetKlinik.Mcp;

// Yapay zekâ asistanının çağırabileceği araçlar.
// Her araç, MVC sayfalarının ve REST API'nin kullandığı AYNI servisleri çağırır
// (iş kuralları tek yerde: RandevuServisi, EvcilHayvanServisi).
// Araçlar düz Türkçe metin döner; asistan bu metni okuyup kullanıcıya cevap verir.
[McpServerToolType]
public class VetKlinikMcpAraclari
{
    private readonly RandevuServisi _randevu;
    private readonly EvcilHayvanServisi _hayvan;
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _http;

    public VetKlinikMcpAraclari(RandevuServisi randevu, EvcilHayvanServisi hayvan,
                                ApplicationDbContext db, IHttpContextAccessor http)
    {
        _randevu = randevu;
        _hayvan = hayvan;
        _db = db;
        _http = http;
    }

    // McpAnahtarMiddleware'in işaretlediği kullanıcının id'si
    private string KullaniciId => _http.HttpContext!.User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // ---------------------------------------------------------------
    // 1) Hizmetleri listele (diğer araçlar için hizmet id'sini öğrenmeye yarar)
    // ---------------------------------------------------------------
    [McpServerTool(Name = "hizmetleri_listele")]
    [Description("Klinikteki hizmetleri id, süre ve ücret bilgisiyle listeler.")]
    public async Task<string> HizmetleriListele()
    {
        var hizmetler = await _db.Hizmetler.OrderBy(h => h.Ad).ToListAsync();

        var sb = new StringBuilder("Hizmetler:\n");
        foreach (var h in hizmetler)
            sb.AppendLine($"- id={h.Id}: {h.Ad}, {h.SureDakika} dk, {h.Ucret:N2} TL");
        return sb.ToString();
    }

    // ---------------------------------------------------------------
    // 2) uygun_saatler(hizmetId, tarih)
    // ---------------------------------------------------------------
    [McpServerTool(Name = "uygun_saatler")]
    [Description("Verilen tarihte, seçilen hizmet için boş olan hekimleri ve saatleri listeler.")]
    public async Task<string> UygunSaatler(
        [Description("Hizmet id'si (hizmetleri_listele aracından öğrenilir)")] int hizmetId,
        [Description("Tarih, yyyy-MM-dd biçiminde. Örnek: 2026-12-08")] string tarih)
    {
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", out var gun))
            return "Tarih yyyy-MM-dd biçiminde olmalı. Örnek: 2026-12-08";

        var hizmet = await _db.Hizmetler.FindAsync(hizmetId);
        if (hizmet is null)
            return $"{hizmetId} numaralı hizmet bulunamadı.";

        var hekimler = await _randevu.UygunSaatler(hizmetId, gun);
        var bosOlanlar = hekimler.Where(h => h.Saatler.Count > 0).ToList();

        var gunMetni = gun.ToString("d MMMM yyyy dddd", CultureInfo.GetCultureInfo("tr-TR"));
        if (bosOlanlar.Count == 0)
            return $"{gunMetni} için \"{hizmet.Ad}\" hizmetinde boş saat yok.";

        var sb = new StringBuilder($"{gunMetni} – {hizmet.Ad} ({hizmet.SureDakika} dk) için uygun saatler:\n");
        foreach (var h in bosOlanlar)
            sb.AppendLine($"- {h.AdSoyad} (veterinerId={h.VeterinerId}): " +
                          string.Join(", ", h.Saatler.Select(s => s.ToString("HH:mm"))));
        return sb.ToString();
    }

    // ---------------------------------------------------------------
    // 3) asi_takvimi(hayvanAdi)
    // ---------------------------------------------------------------
    [McpServerTool(Name = "asi_takvimi")]
    [Description("Kullanıcının evcil hayvanının geçmiş ve yaklaşan aşılarını döner.")]
    public async Task<string> AsiTakvimi(
        [Description("Evcil hayvanın adı. Örnek: Pamuk")] string hayvanAdi)
    {
        // Servis sadece BU kullanıcının hayvanlarında arar
        var bulunanlar = await _hayvan.AdaGoreBul(hayvanAdi, KullaniciId);
        if (bulunanlar.Count == 0)
            return $"\"{hayvanAdi}\" adında bir evcil hayvanınız bulunamadı.";

        var hayvan = bulunanlar[0];
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        var sb = new StringBuilder($"{hayvan.Ad} ({hayvan.Tur}) aşı bilgileri:\n");

        var yaklasan = hayvan.AsiKayitlari
            .Where(a => a.SonrakiDozTarihi != null && a.SonrakiDozTarihi >= bugun)
            .OrderBy(a => a.SonrakiDozTarihi)
            .ToList();
        sb.AppendLine("Yaklaşan aşılar:");
        if (yaklasan.Count == 0) sb.AppendLine("- Yok");
        foreach (var a in yaklasan)
            sb.AppendLine($"- {a.AsiAdi}: {a.SonrakiDozTarihi:dd.MM.yyyy}");

        var geciken = hayvan.AsiKayitlari
            .Where(a => a.SonrakiDozTarihi != null && a.SonrakiDozTarihi < bugun)
            .ToList();
        if (geciken.Count > 0)
        {
            sb.AppendLine("Geciken aşılar:");
            foreach (var a in geciken)
                sb.AppendLine($"- {a.AsiAdi}: {a.SonrakiDozTarihi:dd.MM.yyyy} (gecikti)");
        }

        sb.AppendLine("Geçmiş aşılar:");
        if (hayvan.AsiKayitlari.Count == 0) sb.AppendLine("- Kayıt yok");
        foreach (var a in hayvan.AsiKayitlari.OrderByDescending(a => a.YapildigiTarih))
            sb.AppendLine($"- {a.AsiAdi}: {a.YapildigiTarih:dd.MM.yyyy}");

        return sb.ToString();
    }

    // ---------------------------------------------------------------
    // 4) randevu_olustur(...)  → VERİ YAZAN araç
    // ---------------------------------------------------------------
    [McpServerTool(Name = "randevu_olustur")]
    [Description("'Bekliyor' durumunda randevu oluşturur. Saat uygun değilse nedenini ve uygun saatleri açıklar.")]
    public async Task<string> RandevuOlustur(
        [Description("Evcil hayvanın adı. Örnek: Pamuk")] string hayvanAdi,
        [Description("Hizmet id'si (hizmetleri_listele aracından)")] int hizmetId,
        [Description("Veteriner id'si (uygun_saatler aracından)")] int veterinerId,
        [Description("Tarih, yyyy-MM-dd. Örnek: 2026-12-08")] string tarih,
        [Description("Saat, HH:mm. Örnek: 10:30")] string saat)
    {
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", out var gun))
            return "Tarih yyyy-MM-dd biçiminde olmalı.";
        if (!TimeOnly.TryParseExact(saat, "HH:mm", out var zaman))
            return "Saat HH:mm biçiminde olmalı. Örnek: 10:30";

        var bulunanlar = await _hayvan.AdaGoreBul(hayvanAdi, KullaniciId);
        if (bulunanlar.Count == 0)
            return $"\"{hayvanAdi}\" adında bir evcil hayvanınız bulunamadı.";

        // Bütün kontroller (müsaitlik, çakışma, geçmiş saat...) serviste: MVC'deki ile aynı kurallar
        var sonuc = await _randevu.Olustur(KullaniciId, bulunanlar[0].Id, hizmetId, veterinerId, gun.ToDateTime(zaman));

        return sonuc.Basarili
            ? $"Başarılı: {sonuc.Mesaj}"
            : $"Randevu oluşturulamadı: {sonuc.Mesaj}";
    }
}
