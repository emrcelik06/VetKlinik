using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

[ApiController]
[Route("api/veterinerler")]
public class VeterinerlerApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly RandevuServisi _randevu;

    public VeterinerlerApiController(ApplicationDbContext db, RandevuServisi randevu)
    {
        _db = db;
        _randevu = randevu;
    }

    // GET /api/veterinerler
    // GET /api/veterinerler?uzmanlik=Cerrahi   → LINQ ile uzmanlığa göre filtre
    [HttpGet]
    public async Task<ActionResult<List<VeterinerDto>>> Listele(string? uzmanlik)
    {
        var sorgu = _db.Veterinerler.AsQueryable();

        if (!string.IsNullOrWhiteSpace(uzmanlik))
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => u.Ad.ToLower() == uzmanlik.ToLower()));

        var liste = await sorgu
            .OrderBy(v => v.AdSoyad)
            .Select(v => new VeterinerDto(
                v.Id,
                v.AdSoyad,
                v.Unvan,
                v.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
                v.Hizmetler.OrderBy(h => h.Ad).Select(h => h.Ad).ToList()))
            .ToListAsync();

        return Ok(liste);
    }

    // GET /api/veterinerler/uygun?hizmetId=1&tarih=2026-12-08
    // Belirli bir tarihte, seçilen hizmet için uygun hekimler ve boş saatleri
    [HttpGet("uygun")]
    public async Task<ActionResult<List<UygunHekimDto>>> UygunHekimler(int? hizmetId, DateOnly? tarih)
    {
        if (hizmetId is null || tarih is null)
            return BadRequest(new { mesaj = "hizmetId ve tarih (yyyy-MM-dd) parametreleri zorunludur." });

        if (tarih < DateOnly.FromDateTime(DateTime.Today))
            return BadRequest(new { mesaj = "Geçmiş bir tarih sorgulanamaz." });

        if (!await _db.Hizmetler.AnyAsync(h => h.Id == hizmetId))
            return NotFound(new { mesaj = $"{hizmetId} numaralı hizmet bulunamadı." });

        // Hesaplama servis katmanında (MVC sayfası ve MCP aracı da aynı metodu kullanıyor)
        var uygunluklar = await _randevu.UygunSaatler(hizmetId.Value, tarih.Value);

        var sonuc = uygunluklar
            .Where(h => h.Saatler.Count > 0)                       // sadece boş saati olan hekimler
            .Select(h => new UygunHekimDto(
                h.VeterinerId,
                h.AdSoyad,
                h.Saatler.Select(s => s.ToString("HH:mm")).ToList()))
            .ToList();

        return Ok(sonuc);
    }
}
