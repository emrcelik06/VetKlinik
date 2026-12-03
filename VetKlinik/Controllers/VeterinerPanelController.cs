using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// Hekim paneli: veteriner SADECE kendi randevularını görür, onaylar/reddeder, muayene notu girer.
// /VeterinerPanel
[Authorize(Roles = DbSeeder.RolVeteriner)]
public class VeterinerPanelController : Controller
{
    private readonly RandevuServisi _randevu;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinerPanelController(RandevuServisi randevu, UserManager<ApplicationUser> userManager)
    {
        _randevu = randevu;
        _userManager = userManager;
    }

    private string KullaniciId => _userManager.GetUserId(User)!;

    // GET /VeterinerPanel?durum=Bekliyor
    public async Task<IActionResult> Index(RandevuDurum? durum = RandevuDurum.Bekliyor, bool tumu = false)
    {
        var hekim = await _randevu.KullanicininHekimi(KullaniciId);
        if (hekim is null)
            return View("HekimYok");

        var secilen = tumu ? (RandevuDurum?)null : durum;
        ViewBag.Hekim = hekim;
        ViewBag.Durum = secilen;
        return View(await _randevu.HekiminRandevulari(hekim.Id, secilen));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Onayla(int id)
    {
        var sonuc = await _randevu.Onayla(id, KullaniciId, admin: false);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reddet(int id, string? neden)
    {
        var sonuc = await _randevu.Reddet(id, KullaniciId, admin: false, neden);
        TempData[sonuc.Basarili ? "Basari" : "Hata"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index));
    }

    // GET /VeterinerPanel/Muayene/5  → muayene notu formu
    public async Task<IActionResult> Muayene(int id)
    {
        var r = await _randevu.HekimIcinGetir(id, KullaniciId, admin: false);
        return r is null ? NotFound() : View(r);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Muayene(int id, string? muayeneNotu)
    {
        var sonuc = await _randevu.Tamamla(id, KullaniciId, admin: false, muayeneNotu);
        if (!sonuc.Basarili)
        {
            TempData["Hata"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Muayene), new { id });
        }
        TempData["Basari"] = sonuc.Mesaj;
        return RedirectToAction(nameof(Index), new { durum = RandevuDurum.Tamamlandi });
    }
}
