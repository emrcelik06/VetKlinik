using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

// Giriş yapmış üyenin KENDİ hayvanlarının aşı bilgileri
[ApiController]
[Route("api/hayvanlar")]
[Authorize(Roles = DbSeeder.RolUye)]
public class HayvanlarApiController : ControllerBase
{
    private readonly EvcilHayvanServisi _servis;
    private readonly UserManager<ApplicationUser> _userManager;

    public HayvanlarApiController(EvcilHayvanServisi servis, UserManager<ApplicationUser> userManager)
    {
        _servis = servis;
        _userManager = userManager;
    }

    // GET /api/hayvanlar/1/asilar  → 200 OK  |  401 (giriş yok)  |  404 (yok ya da başkasının)
    [HttpGet("{id:int}/asilar")]
    public async Task<ActionResult<AsiTakvimiDto>> AsiTakvimi(int id)
    {
        var kullaniciId = _userManager.GetUserId(User)!;
        var hayvan = await _servis.Getir(id, kullaniciId);     // servis SahipId ile filtreler
        if (hayvan is null) return NotFound(new { mesaj = "Evcil hayvan bulunamadı." });

        var bugun = DateOnly.FromDateTime(DateTime.Today);

        // Geçmiş: yapılmış tüm aşılar (yeniden eskiye)
        var gecmis = hayvan.AsiKayitlari
            .OrderByDescending(a => a.YapildigiTarih)
            .Select(Donustur)
            .ToList();

        // Yaklaşan: sonraki doz tarihi bugün veya ileride olanlar (yakından uzağa)
        var yaklasan = hayvan.AsiKayitlari
            .Where(a => a.SonrakiDozTarihi != null && a.SonrakiDozTarihi >= bugun)
            .OrderBy(a => a.SonrakiDozTarihi)
            .Select(Donustur)
            .ToList();

        return Ok(new AsiTakvimiDto(hayvan.Id, hayvan.Ad, gecmis, yaklasan));
    }

    private static AsiDto Donustur(AsiKaydi a) => new(
        a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi,
        EvcilHayvanServisi.Durum(a).ToString());
}
