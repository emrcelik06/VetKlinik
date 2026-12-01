using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// Aşı kaydı CRUD. Listeleme hayvanın detay sayfasında yapılır.
// /AsiKayitlari/Create?hayvanId=5 , /AsiKayitlari/Edit/12 , /AsiKayitlari/Delete/12
[Authorize(Roles = DbSeeder.RolUye)]
public class AsiKayitlariController : Controller
{
    private readonly EvcilHayvanServisi _servis;
    private readonly UserManager<ApplicationUser> _userManager;

    public AsiKayitlariController(EvcilHayvanServisi servis, UserManager<ApplicationUser> userManager)
    {
        _servis = servis;
        _userManager = userManager;
    }

    private string KullaniciId => _userManager.GetUserId(User)!;

    // ---------------- CREATE ----------------
    public async Task<IActionResult> Create(int hayvanId)
    {
        var hayvan = await _servis.Getir(hayvanId, KullaniciId);
        if (hayvan is null) return NotFound();

        return View(new AsiKaydiFormVM
        {
            EvcilHayvanId = hayvan.Id,
            HayvanAdi = hayvan.Ad,
            YapildigiTarih = DateOnly.FromDateTime(DateTime.Today)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AsiKaydiFormVM vm)
    {
        if (!ModelState.IsValid)
        {
            vm.HayvanAdi = (await _servis.Getir(vm.EvcilHayvanId, KullaniciId))?.Ad;
            return View(vm);
        }

        if (!await _servis.AsiEkle(vm, KullaniciId)) return NotFound();

        TempData["Basari"] = $"{vm.AsiAdi} aşısı eklendi.";
        return RedirectToAction("Detay", "Hayvanlarim", new { id = vm.EvcilHayvanId });
    }

    // ---------------- UPDATE ----------------
    public async Task<IActionResult> Edit(int id)
    {
        var asi = await _servis.AsiGetir(id, KullaniciId);
        if (asi is null) return NotFound();

        return View(new AsiKaydiFormVM
        {
            Id = asi.Id,
            EvcilHayvanId = asi.EvcilHayvanId,
            HayvanAdi = asi.EvcilHayvan?.Ad,
            AsiAdi = asi.AsiAdi,
            YapildigiTarih = asi.YapildigiTarih,
            SonrakiDozTarihi = asi.SonrakiDozTarihi
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AsiKaydiFormVM vm)
    {
        if (id != vm.Id) return BadRequest();
        if (!ModelState.IsValid)
        {
            vm.HayvanAdi = (await _servis.Getir(vm.EvcilHayvanId, KullaniciId))?.Ad;
            return View(vm);
        }

        if (!await _servis.AsiGuncelle(id, vm, KullaniciId)) return NotFound();

        TempData["Basari"] = $"{vm.AsiAdi} aşısı güncellendi.";
        return RedirectToAction("Detay", "Hayvanlarim", new { id = vm.EvcilHayvanId });
    }

    // ---------------- DELETE ----------------
    public async Task<IActionResult> Delete(int id)
    {
        var asi = await _servis.AsiGetir(id, KullaniciId);
        return asi is null ? NotFound() : View(asi);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hayvanId = await _servis.AsiSil(id, KullaniciId);
        if (hayvanId is null) return NotFound();

        TempData["Basari"] = "Aşı kaydı silindi.";
        return RedirectToAction("Detay", "Hayvanlarim", new { id = hayvanId });
    }
}
