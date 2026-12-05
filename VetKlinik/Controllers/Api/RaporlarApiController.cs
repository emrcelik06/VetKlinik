using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Dtos;

namespace VetKlinik.Controllers.Api;

[ApiController]
[Route("api/raporlar")]
[Authorize(Roles = DbSeeder.RolAdmin)]
public class RaporlarApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public RaporlarApiController(ApplicationDbContext db) => _db = db;

    // GET /api/raporlar/hizmetler
    // GET /api/raporlar/hizmetler?baslangic=2026-12-01&bitis=2026-12-31
    // Hizmet türüne göre randevu sayısı ve ciro
    //  - RandevuSayisi: reddedilen ve iptal edilenler hariç
    //  - Ciro: sadece tamamlanan randevuların ücret toplamı
    [HttpGet("hizmetler")]
    public async Task<ActionResult<List<HizmetRaporDto>>> HizmetRaporu(DateOnly? baslangic, DateOnly? bitis)
    {
        if (baslangic is not null && bitis is not null && bitis < baslangic)
            return BadRequest(new { mesaj = "Bitiş tarihi başlangıçtan önce olamaz." });

        // 1) Randevuları hizmet bilgisiyle birlikte veritabanından çek
        var randevular = await _db.Randevular
            .AsNoTracking()
            .Include(r => r.Hizmet)
            .ToListAsync();

        // 2) LINQ ile filtrele
        var filtreli = randevular
            .Where(r => r.Durum != RandevuDurum.Reddedildi && r.Durum != RandevuDurum.IptalEdildi);

        if (baslangic is not null)
            filtreli = filtreli.Where(r => DateOnly.FromDateTime(r.Baslangic) >= baslangic);

        if (bitis is not null)
            filtreli = filtreli.Where(r => DateOnly.FromDateTime(r.Baslangic) <= bitis);

        // 3) LINQ ile hizmet adına göre grupla, say ve topla
        var rapor = filtreli
            .GroupBy(r => r.Hizmet!.Ad)
            .Select(g => new HizmetRaporDto(
                g.Key,
                g.Count(),                                                    // toplam randevu
                g.Count(r => r.Durum == RandevuDurum.Tamamlandi),             // tamamlanan
                g.Where(r => r.Durum == RandevuDurum.Tamamlandi).Sum(r => r.Ucret)))   // ciro
            .OrderByDescending(x => x.RandevuSayisi)
            .ToList();

        return Ok(rapor);
    }
}
