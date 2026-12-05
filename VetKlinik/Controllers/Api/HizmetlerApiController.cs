using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Dtos;

namespace VetKlinik.Controllers.Api;

// [ApiController]: model doğrulaması hatalıysa otomatik 400 Bad Request döner
[ApiController]
[Route("api/hizmetler")]
public class HizmetlerApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public HizmetlerApiController(ApplicationDbContext db) => _db = db;

    // GET /api/hizmetler  → 200 OK + liste
    [HttpGet]
    public async Task<ActionResult<List<HizmetDto>>> Listele()
    {
        var liste = await _db.Hizmetler
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.SureDakika, h.Ucret, h.Aciklama))   // entity → DTO
            .ToListAsync();
        return Ok(liste);
    }

    // GET /api/hizmetler/5  → 200 OK  |  404 Not Found
    [HttpGet("{id:int}")]
    public async Task<ActionResult<HizmetDto>> Getir(int id)
    {
        var h = await _db.Hizmetler.FindAsync(id);
        if (h is null) return NotFound(new { mesaj = $"{id} numaralı hizmet bulunamadı." });

        return Ok(new HizmetDto(h.Id, h.Ad, h.SureDakika, h.Ucret, h.Aciklama));
    }

    // POST /api/hizmetler  (sadece Admin)  → 201 Created  |  400 Bad Request
    [HttpPost]
    [Authorize(Roles = DbSeeder.RolAdmin)]
    public async Task<ActionResult<HizmetDto>> Ekle(HizmetOlusturDto dto)
    {
        // Attribute kuralları [ApiController] tarafından zaten kontrol edildi.
        // Ek iş kuralı: aynı isimde hizmet olmasın
        if (await _db.Hizmetler.AnyAsync(h => h.Ad.ToLower() == dto.Ad.Trim().ToLower()))
            return BadRequest(new { mesaj = "Bu isimde bir hizmet zaten var." });

        var hizmet = new Hizmet
        {
            Ad = dto.Ad.Trim(),
            SureDakika = dto.SureDakika,
            Ucret = dto.Ucret,
            Aciklama = dto.Aciklama
        };
        _db.Hizmetler.Add(hizmet);
        await _db.SaveChangesAsync();

        var sonuc = new HizmetDto(hizmet.Id, hizmet.Ad, hizmet.SureDakika, hizmet.Ucret, hizmet.Aciklama);
        // 201 + Location: /api/hizmetler/{yeniId}
        return CreatedAtAction(nameof(Getir), new { id = hizmet.Id }, sonuc);
    }
}
