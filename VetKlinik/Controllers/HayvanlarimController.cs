using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// Üyenin (hayvan sahibinin) kendi evcil hayvanları: /Hayvanlarim
// Tüm veri erişimi EvcilHayvanServisi üzerinden; servis her sorguyu
// giriş yapan kullanıcının id'siyle filtreler.
[Authorize(Roles = DbSeeder.RolUye)]
public class HayvanlarimController : Controller
{
    private readonly EvcilHayvanServisi _servis;
    private readonly UserManager<ApplicationUser> _userManager;

    public HayvanlarimController(EvcilHayvanServisi servis, UserManager<ApplicationUser> userManager)
    {
        _servis = servis;
        _userManager = userManager;
    }

    // Giriş yapan kullanıcının id'si (cookie'deki kimlikten okunur, formdan DEĞİL)
    private string KullaniciId => _userManager.GetUserId(User)!;

    // GET /Hayvanlarim
    public async Task<IActionResult> Index() =>
        View(await _servis.SahibinHayvanlari(KullaniciId));

    // GET /Hayvanlarim/Detay/5
    public async Task<IActionResult> Detay(int id)
    {
        var hayvan = await _servis.Getir(id, KullaniciId);
        // Başkasının hayvanıysa da "bulunamadı" deriz: varlığını bile belli etmeyiz
        return hayvan is null ? NotFound() : View(hayvan);
    }

    // ---------------- CREATE ----------------
    public IActionResult Create() => View(new EvcilHayvanFormVM());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EvcilHayvanFormVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var hayvan = await _servis.Ekle(vm, KullaniciId);
        TempData["Basari"] = $"{hayvan.Ad} kaydedildi.";
        return RedirectToAction(nameof(Detay), new { id = hayvan.Id });
    }

    // ---------------- UPDATE ----------------
    public async Task<IActionResult> Edit(int id)
    {
        var hayvan = await _servis.Getir(id, KullaniciId);
        return hayvan is null ? NotFound() : View(EvcilHayvanServisi.FormaAktar(hayvan));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EvcilHayvanFormVM vm)
    {
        if (id != vm.Id) return BadRequest();
        if (!ModelState.IsValid) return View(vm);

        if (!await _servis.Guncelle(id, vm, KullaniciId)) return NotFound();

        TempData["Basari"] = $"{vm.Ad} güncellendi.";
        return RedirectToAction(nameof(Detay), new { id });
    }

    // ---------------- DELETE ----------------
    public async Task<IActionResult> Delete(int id)
    {
        var hayvan = await _servis.Getir(id, KullaniciId);
        return hayvan is null ? NotFound() : View(hayvan);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hayvan = await _servis.Getir(id, KullaniciId);
        if (hayvan is null) return NotFound();

        var hata = await _servis.Sil(id, KullaniciId);
        if (hata is not null)
        {
            TempData["Hata"] = hata;
            return RedirectToAction(nameof(Detay), new { id });
        }

        TempData["Basari"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }
}
