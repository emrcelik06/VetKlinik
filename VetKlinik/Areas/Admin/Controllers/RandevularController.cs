using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Areas.Admin.Controllers;

// Admin: tüm randevular, durum filtresi, onay/ret
[Area("Admin")]
[Authorize(Roles = DbSeeder.RolAdmin)]
public class RandevularController : Controller
{
    private readonly RandevuServisi _randevu;
    private readonly UserManager<ApplicationUser> _userManager;

    public RandevularController(RandevuServisi randevu, UserManager<ApplicationUser> userManager)
    {
        _randevu = randevu;
        _userManager = userManager;
    }

    private string KullaniciId => _userManager.GetUserId(User)!;

    // GET /Admin/Randevular?durum=Bekliyor
    public async Task<IActionResult> Index(RandevuDurum? durum)
    {
        ViewBag.Durum = durum;
        return View(await _randevu.TumRandevular(durum));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Onayla(int id, RandevuDurum? durum)
    {
        var sonuc = await _randevu.Onayla(id, KullaniciId, admin: true);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index), new { durum });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reddet(int id, string? neden, RandevuDurum? durum)
    {
        var sonuc = await _randevu.Reddet(id, KullaniciId, admin: true, neden);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index), new { durum });
    }
}
